using System.Diagnostics;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.Civil.ApplicationServices;
using Autodesk.Civil.DatabaseServices;
using CivilDynamoTools.Diagnostics.Interop;
using CivilDynamoTools.Diagnostics.Models;
using CivilEntity = Autodesk.Civil.DatabaseServices.Entity;
using DBObject = Autodesk.AutoCAD.DatabaseServices.DBObject;
using Label = Autodesk.Civil.DatabaseServices.Label;

namespace CivilDynamoTools.Diagnostics.Probe;

/// <param name="Handle">One label, or null for up to MaxLabels labels from model space.</param>
internal sealed record IsolatedOptions(
    Handle? Handle, int MaxLabels, bool ReadGeometry, bool SwitchWorkingDatabase, bool IncludeTextShapes);

/// <summary>One label read from the isolated database. Holds drawing content.</summary>
internal sealed class IsolatedLabel
{
    public required ObjectId Id { get; init; }
    public required string Handle { get; init; }
    public ExplodeTrace? Explosion { get; set; }
    public AnnotationResult? Properties { get; set; }

    /// <summary>Null = the open drawing had no label to compare with.</summary>
    public bool? IdenticalToActive { get; set; }
    public double ExplodeMilliseconds { get; set; }
    public double RollbackMilliseconds { get; set; }
    public List<ProbeFailure> Failures { get; } = new();

    public bool HasText => Explosion is not null && Explosion.Texts.Any(t => !string.IsNullOrWhiteSpace(t.Text));
}

/// <param name="Digest">Changes if any extracted text or position changes, for comparing repeated runs.</param>
internal sealed record IsolatedRun(
    IsolatedReport Report, IReadOnlyList<IsolatedLabel> Labels, IReadOnlyList<ProbeFailure> Failures, string Digest);

/// <summary>
/// Loads the active drawing's saved file into a separate in-memory database and explodes labels there.
/// The active drawing is only read, is never locked, and is watched throughout: any change to it ends the
/// test. The isolated database is never saved, and every transaction in it is discarded as well.
/// </summary>
internal sealed class IsolatedExtraction
{
    /// <summary>Keeps the garbage collector from disposing a database that is still the working one.</summary>
    private static readonly List<Database> StillInUse = new();

    private readonly Document _document;
    private readonly Database _active;
    private readonly IsolatedOptions _options;

    private readonly List<ProbeFailure> _failures = new();
    private readonly List<IsolatedLabel> _labels = new();
    private readonly Dictionary<IsolatedPhase, double> _times = new();
    private readonly Dictionary<MemoryPoint, long> _memory = new();

    /// <summary>Each active label's handle, with everything about it that should match the saved file.</summary>
    private readonly Dictionary<Handle, string> _activeLabels = new();

    private ChangeAudit _guard = null!; // set at the start of Execute
    private IsolatedStop _stop;
    private SaveState? _saveState;
    private int? _externalReferences;
    private bool? _separate;
    private bool _switchMade, _switchedNow;
    private RevisionEvidence? _evidence;
    private DatabaseContents? _contents;
    private BlockCensus? _isolatedBefore, _isolatedAfter;
    private AuditSnapshot? _isolatedAudit;
    private long? _isolatedHandles;
    private long? _loadedSeed;
    private GeometryFacts? _geometry;

    private IsolatedExtraction(Document document, IsolatedOptions options)
    {
        _document = document;
        _active = document.Database;
        _options = options;
    }

    public static IsolatedRun Run(Document document, IsolatedOptions options) => new IsolatedExtraction(document, options).Execute();

    private IsolatedRun Execute()
    {
        ContextFacts context = ExplodeExperiment.ReadContext(_document, ProbeHost.Dynamo).Facts;
        Database original = HostApplicationServices.WorkingDatabase;
        BlockCensus? activeBefore = ExplodeExperiment.CountBlocks(_active, _failures);
        bool? fileUnchanged = null;
        AuditSnapshot activeAudit;

        using (_guard = new ChangeAudit(_active))
        {
            try
            {
                if (Phase(IsolatedPhase.CheckActiveDrawing, ProbeStep.CheckActiveDrawing, CheckActiveDrawing) && _stop == IsolatedStop.None)
                {
                    string path = _document.Name;
                    (long, DateTime) before = Stamp(path);
                    LoadAndExtract(path, original);
                    fileUnchanged = Stamp(path) == before;
                }
                else
                {
                    Stop(IsolatedStop.ActiveDrawingUnreadable);
                }
            }
            catch (Exception ex)
            {
                _failures.Add(StepRunner.Describe(_guard.Current, ex));
                Stop(IsolatedStop.UnexpectedError);
            }
            _guard.Current = ProbeStep.Closing;
            activeAudit = _guard.Snapshot();
        }

        if (fileUnchanged == false)
            Stop(IsolatedStop.SourceFileChanged);

        IsolatedReport report = BuildReport(context, activeAudit, activeBefore, ExplodeExperiment.CountBlocks(_active, _failures),
            fileUnchanged, HostApplicationServices.WorkingDatabase == original);
        if (report.ActiveDrawingChanged == true && report.Stop != IsolatedStop.WorkingDatabaseNotRestored)
            report = report with { Stop = IsolatedStop.ActiveDrawingChanged };
        return new IsolatedRun(report, _labels, _failures.Concat(_labels.SelectMany(l => l.Failures)).ToList(), Digest());
    }

    /// <summary>The first reason is kept, because later ones usually follow from it.</summary>
    private void Stop(IsolatedStop reason)
    {
        if (_stop == IsolatedStop.None)
            _stop = reason;
    }

    private bool ActiveChanged()
    {
        // DBMOD is skipped while the working database is switched, because it might then describe the other database.
        bool changed = _guard.HasObservedChange || (!_switchedNow && _guard.DbmodNow != _guard.DbmodBefore);
        if (changed)
            Stop(IsolatedStop.ActiveDrawingChanged);
        return changed;
    }

    // ---- Before loading: may this drawing be used? ----

    private void CheckActiveDrawing()
    {
        string path = _document.Name;
        _saveState = DrawingChecks.FromDbmod(_guard.DbmodBefore);

        if (!_document.IsNamedDrawing)
            Stop(IsolatedStop.DrawingNeverSaved);
        else if (!DrawingChecks.IsLocalFile(path, root => new DriveInfo(root).DriveType) || !File.Exists(path))
            Stop(IsolatedStop.NotALocalFile);
        else if (_saveState == SaveState.UnsavedChanges)
            Stop(IsolatedStop.UnsavedChanges);
        if (_stop != IsolatedStop.None)
            return;

        // Loading might make AutoCAD or Civil 3D open referenced files. Until that is known, such drawings are refused.
        int references = 0;
        using Transaction tr = _active.TransactionManager.StartOpenCloseTransaction();
        foreach (ObjectId id in (BlockTable)tr.GetObject(_active.BlockTableId, OpenMode.ForRead))
        {
            if (((BlockTableRecord)tr.GetObject(id, OpenMode.ForRead)).IsFromExternalReference)
                references++;
        }
        foreach (DBObject obj in ModelSpace(_active, tr))
        {
            if (obj is CivilEntity { IsReferenceObject: true })
                references++;
            if (obj is GeneralSegmentLabel label)
                _activeLabels[label.Handle] = Describe(label);
        }
        _externalReferences = references;
        if (references > 0)
            Stop(IsolatedStop.HasExternalReferences);
    }

    private static IEnumerable<DBObject> ModelSpace(Database db, Transaction tr)
    {
        var space = (BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db), OpenMode.ForRead);
        foreach (ObjectId id in space)
            yield return tr.GetObject(id, OpenMode.ForRead);
    }

    private static string Describe(GeneralSegmentLabel label)
    {
        var parts = new List<string>
        {
            label.GetType().Name,
            FormattableString.Invariant($"{label.Ratio:R} {label.LabelLocation.X:R} {label.LabelLocation.Y:R}"),
            $"{label.Flipped} {label.Reversed} {label.Dragged}",
            $"{label.FeatureId.Handle} {label.LineLabelStyleId.Handle} {label.CurveLabelStyleId.Handle}",
        };
        foreach (ObjectId component in label.GetTextComponentIds())
        {
            if (label.IsTextComponentOverriden(component))
                parts.Add($"{component.Handle} {label.GetTextComponentOverride(component)}");
        }
        return string.Join("\n", parts);
    }

    private static (long Length, DateTime Written) Stamp(string path)
    {
        var file = new FileInfo(path);
        return (file.Length, file.LastWriteTimeUtc);
    }

    // ---- The isolated database ----

    private void LoadAndExtract(string path, Database original)
    {
        Remember(MemoryPoint.BeforeLoad);
        // noDocument keeps the new database unattached to the open drawing.
        var isolated = new Database(buildDefaultDrawing: false, noDocument: true);
        ChangeAudit? own = null;
        try
        {
            if (!Phase(IsolatedPhase.LoadFile, ProbeStep.LoadDatabase, () => isolated.ReadDwgFile(path, FileOpenMode.OpenForReadAndAllShare, true, string.Empty)))
                Stop(IsolatedStop.LoadFailed);
            if (ActiveChanged() || _stop != IsolatedStop.None)
                return;
            if (!Phase(IsolatedPhase.CloseFile, ProbeStep.LoadDatabase, () => isolated.CloseInput(true)))
            {
                Stop(IsolatedStop.LoadFailed);
                return;
            }
            Remember(MemoryPoint.AfterLoad);

            _loadedSeed = isolated.Handseed.Value;
            _separate = isolated != _active;
            if (_separate != true)
                Stop(IsolatedStop.NotIsolated);
            if (HostApplicationServices.WorkingDatabase != original)
                Stop(IsolatedStop.WorkingDatabaseChanged);
            if (ActiveChanged() || _stop != IsolatedStop.None)
                return;

            _isolatedBefore = ExplodeExperiment.CountBlocks(isolated, _failures);
            own = new ChangeAudit(isolated);
            var steps = new StepRunner(_guard, own);

            List<ObjectId>? ids = null;
            if (!Phase(IsolatedPhase.FindLabels, ProbeStep.FindLabels, () => ids = FindLabels(isolated)))
                Stop(IsolatedStop.UnexpectedError);
            if (ids is null || ActiveChanged() || _stop != IsolatedStop.None)
                return;

            if (!Phase(IsolatedPhase.ExtractText, ProbeStep.ExplodeLabel, () => ExtractText(isolated, own, steps, ids, original)))
                Stop(IsolatedStop.UnexpectedError);
            if (HostApplicationServices.WorkingDatabase != original)
                Stop(IsolatedStop.WorkingDatabaseChanged);
            if (!ActiveChanged() && _stop == IsolatedStop.None)
                Phase(IsolatedPhase.ReadProperties, ProbeStep.ReadLabelProperties, () => ReadProperties(isolated, own, readPieces: false));
            CompareRevisions(isolated);
            if (_options.ReadGeometry && !ActiveChanged() && _stop == IsolatedStop.None)
                Phase(IsolatedPhase.ReadGeometry, ProbeStep.ReadGeometry, () => ReadGeometry(isolated, own, steps));
        }
        finally
        {
            try
            {
                Remember(MemoryPoint.AfterExtraction);
                if (own is not null)
                {
                    using (own)
                    {
                        _isolatedAudit = own.Snapshot();
                        _isolatedHandles = own.HandlesAssigned;
                    }
                    _isolatedAfter = ExplodeExperiment.CountBlocks(isolated, _failures);
                }
            }
            finally
            {
                Discard(isolated, original);
            }
            Remember(MemoryPoint.AfterDispose);
        }
    }

    private List<ObjectId>? FindLabels(Database isolated)
    {
        var labels = new List<ObjectId>();
        int objects = 0, proxies = 0, unsupported = 0;
        using Transaction tr = isolated.TransactionManager.StartOpenCloseTransaction();
        foreach (DBObject obj in ModelSpace(isolated, tr))
        {
            objects++;
            if (obj is ProxyEntity)
                proxies++;
            else if (obj is Label)
                labels.Add(obj.ObjectId);
            else if (obj is LabelBase)
                unsupported++;
        }
        _contents = new DatabaseContents(objects, proxies, labels.Count, unsupported);

        if (_options.Handle is not Handle handle)
            return labels.Take(_options.MaxLabels).ToList();

        if (!isolated.TryGetObjectId(handle, out ObjectId id) || !id.IsValid || id.IsErased)
        {
            Stop(IsolatedStop.LabelNotFound);
            return null;
        }
        if (id.Database != isolated)
        {
            Stop(IsolatedStop.NotIsolated);
            return null;
        }
        if (tr.GetObject(id, OpenMode.ForRead) is not Label)
        {
            Stop(IsolatedStop.NotACivilLabel);
            return null;
        }
        return [id];
    }

    private void ExtractText(Database isolated, ChangeAudit own, StepRunner steps, List<ObjectId> ids, Database original)
    {
        _labels.AddRange(ids.Select(id => new IsolatedLabel { Id = id, Handle = id.Handle.ToString() }));
        try
        {
            if (_options.SwitchWorkingDatabase)
            {
                _guard.Current = ProbeStep.SwitchWorkingDatabase;
                _switchedNow = true;
                HostApplicationServices.WorkingDatabase = isolated;
                _switchMade = true;
            }
            foreach (IsolatedLabel label in _labels)
            {
                if (ActiveChanged() || _stop != IsolatedStop.None)
                    break;
                ExplodeOne(isolated, own, steps, label);
            }
        }
        finally
        {
            if (_switchedNow)
            {
                _guard.Current = ProbeStep.SwitchWorkingDatabase;
                HostApplicationServices.WorkingDatabase = original;
                _switchedNow = false;
            }
        }
    }

    /// <summary>One transaction per label, with only that label open: the conditions under which exploding is known to work.</summary>
    private void ExplodeOne(Database isolated, ChangeAudit own, StepRunner steps, IsolatedLabel label)
    {
        long start = Stopwatch.GetTimestamp();
        using (Transaction tr = isolated.TransactionManager.StartTransaction())
        {
            Label? opened = steps.Run(ProbeStep.Classify, label.Failures, () => (Label)tr.GetObject(label.Id, OpenMode.ForRead));
            if (opened is not null && opened.Database != isolated)
            {
                Stop(IsolatedStop.NotIsolated);
            }
            else if (opened is not null)
            {
                label.Explosion = new LabelExploder(tr, _guard, steps, own, explodeBlocks: false).Explode(opened);
                label.Failures.AddRange(label.Explosion.Failures);
                if (label.Explosion.Blocks.Any(b => !b.InLabelDatabase))
                    Stop(IsolatedStop.NotIsolated);
            }
            label.ExplodeMilliseconds = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
            steps.SetCurrent(ProbeStep.Closing);
            start = Stopwatch.GetTimestamp();
        }
        label.RollbackMilliseconds = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
    }

    private void ReadProperties(Database isolated, ChangeAudit own, bool readPieces)
    {
        foreach (IsolatedLabel label in _labels)
        {
            if (ActiveChanged())
                return;
            using Transaction tr = isolated.TransactionManager.StartTransaction();
            label.Properties = new AnnotationReader(tr, own, explode: false, readPieces).Read(label.Id);
            label.Failures.AddRange(label.Properties.Failures.Except(label.Failures).ToList()); // this can run twice
            if (_activeLabels.TryGetValue(label.Id.Handle, out string? active) && tr.GetObject(label.Id, OpenMode.ForRead) is GeneralSegmentLabel opened)
                label.IdenticalToActive = Describe(opened) == active;
        }
    }

    private void CompareRevisions(Database isolated)
    {
        static bool? Same<T>(Func<T> a, Func<T> b)
        {
            try { return Equals(a(), b()); }
            catch (Exception) { return null; } // reported as "unknown"
        }

        _evidence = new RevisionEvidence(
            Same(() => isolated.FingerprintGuid, () => _active.FingerprintGuid),
            Same(() => isolated.VersionGuid, () => _active.VersionGuid),
            Same(() => isolated.Tdupdate, () => _active.Tdupdate),
            // Exploding uses up handles in the isolated database, so the value from just after loading is compared.
            Same(() => _loadedSeed, () => (long?)_active.Handseed.Value),
            _labels.Count(l => l.IdenticalToActive is not null),
            _labels.Count(l => l.IdenticalToActive == true));
    }

    // ---- Geometry through COM ----

    private sealed record Topology(IReadOnlyList<ObjectId> Parcels, IReadOnlyList<string> Elements);

    private void ReadGeometry(Database isolated, ChangeAudit own, StepRunner steps)
    {
        // The active drawing is read the same way the existing Parcel nodes read it, as the reference.
        Topology? active = steps.Run(ProbeStep.ReadGeometry, _failures, () => ReadTopology(_active));
        if (active is null || ActiveChanged())
            return;
        Topology? loaded = steps.Run(ProbeStep.ReadGeometry, _failures, () => ReadTopology(isolated));
        if (loaded is null || ActiveChanged())
            return;

        bool? testWorks = active.Parcels.Count == 0 ? null : OwnerOf(active.Parcels[0], _active, isolated) == ComOwner.ActiveDrawing;
        Dictionary<ComOwner, int> parcelOwners = Tally(loaded.Parcels.Select(id => OwnerOf(id, isolated, isolated)));

        ReadProperties(isolated, own, readPieces: true);
        var segments = new HashSet<ObjectId>();
        using (Transaction tr = isolated.TransactionManager.StartTransaction())
        {
            foreach (IsolatedLabel label in _labels)
            {
                if (tr.GetObject(label.Id, OpenMode.ForRead) is GeneralSegmentLabel opened)
                    segments.Add(opened.FeatureId);
            }
        }

        _geometry = new GeometryFacts
        {
            OwnerTestWorksOnActiveDrawing = testWorks,
            ParcelOwners = parcelOwners,
            SegmentOwners = Tally(segments.Select(id => OwnerOf(id, isolated, isolated))),
            ActiveParcels = active.Parcels.Count,
            IsolatedParcels = loaded.Parcels.Count,
            IsolatedElements = loaded.Elements.Count,
            SameTopologyAsActive = active.Elements.SequenceEqual(loaded.Elements),
            Fits = Tally(_labels.Where(l => l.Properties is not null).SelectMany(l => Fits(l).Select(f => f.Fit.Kind))),
        };
    }

    private static Topology ReadTopology(Database db)
    {
        var parcels = new List<ObjectId>();
        var elements = new List<string>();
        using Transaction tr = db.TransactionManager.StartTransaction();
        foreach (ObjectId siteId in CivilDocument.GetCivilDocument(db).GetSiteIds())
        {
            if (siteId.Database != db)
                throw new InvalidOperationException("Civil 3D returned a site from a different database.");
            foreach (ParcelTopologyReader.SiteParcel parcel in ParcelTopologyReader.ReadSiteParcels(tr, (Site)tr.GetObject(siteId, OpenMode.ForRead)))
            {
                parcels.Add(parcel.ParcelId);
                foreach (ParcelSegmentElementData e in parcel.Loops.SelectMany(loop => loop))
                    elements.Add(FormattableString.Invariant(
                        $"{parcel.Handle} {e.LoopIndex} {e.ElementIndex} {e.ElementTypeName} {e.StartX:R} {e.StartY:R} {e.EndX:R} {e.EndY:R} {e.Length:R} {e.ParentSegmentIdentity} {e.ReferenceCount}"));
            }
        }
        return new Topology(parcels, elements);
    }

    /// <param name="openIn">The database that id belongs to.</param>
    private ComOwner OwnerOf(ObjectId id, Database openIn, Database isolated)
    {
        try
        {
            using Transaction tr = openIn.TransactionManager.StartTransaction();
            long com = ComObjectIdentity.ReadObjectId(tr.GetObject(id, OpenMode.ForRead));
            bool Matches(Database db) => db.TryGetObjectId(id.Handle, out ObjectId candidate) && ComObjectIdentity.ToComValue(candidate) == com;
            return Matches(isolated) ? ComOwner.IsolatedDatabase : Matches(_active) ? ComOwner.ActiveDrawing : ComOwner.Neither;
        }
        catch (Exception ex)
        {
            _failures.Add(StepRunner.Describe(ProbeStep.ReadGeometry, ex));
            return ComOwner.CouldNotRead;
        }
    }

    /// <summary>How numbers in the extracted text relate to segment lengths. Empty until geometry has been read.</summary>
    public static IEnumerable<(TextNumber Number, NumberFitResult Fit)> Fits(IsolatedLabel label)
        => label.Properties is not { PieceLengths.Count: > 0 } properties || label.Explosion is null ? []
            : label.Explosion.Texts.SelectMany(t => NumberFit.FindDistances(t.Text))
                .Select(n => (n, NumberFit.Compare(n, properties.PieceLengths, properties.RatioPiece)));

    // ---- Cleanup ----

    private void Discard(Database isolated, Database original)
    {
        try
        {
            if (HostApplicationServices.WorkingDatabase != original)
                HostApplicationServices.WorkingDatabase = original;
        }
        catch (Exception ex)
        {
            _failures.Add(StepRunner.Describe(ProbeStep.SwitchWorkingDatabase, ex));
        }

        if (HostApplicationServices.WorkingDatabase != original)
        {
            // Disposing a database that Civil 3D is still using could crash it, so it is kept until the session ends.
            StillInUse.Add(isolated);
            _stop = IsolatedStop.WorkingDatabaseNotRestored;
            return;
        }

        if (_options.ReadGeometry)
        {
            // The parcel reader leaves its COM objects to the garbage collector. Release them while their database still exists.
            GC.Collect();
            GC.WaitForPendingFinalizers();
        }
        Phase(IsolatedPhase.DisposeDatabase, ProbeStep.DisposeDatabase, isolated.Dispose);
    }

    // ---- Helpers ----

    /// <returns>False if the phase failed; the failure is recorded.</returns>
    private bool Phase(IsolatedPhase phase, ProbeStep step, Action action)
    {
        _guard.Current = step;
        long start = Stopwatch.GetTimestamp();
        try
        {
            action();
            return true;
        }
        catch (Exception ex)
        {
            _failures.Add(StepRunner.Describe(step, ex));
            return false;
        }
        finally
        {
            _times[phase] = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
        }
    }

    private void Remember(MemoryPoint point)
    {
        using Process process = Process.GetCurrentProcess();
        _memory[point] = process.PrivateMemorySize64 / (1024 * 1024);
    }

    private static Dictionary<T, int> Tally<T>(IEnumerable<T> items) where T : notnull
        => items.GroupBy(i => i).ToDictionary(g => g.Key, g => g.Count());

    private string Digest()
    {
        IEnumerable<string> lines = _labels.SelectMany(l => (l.Explosion?.Texts ?? []).Select(t => FormattableString.Invariant(
            $"{l.Handle}|{t.RawContents}|{t.Text}|{t.Position.X:F6}|{t.Position.Y:F6}|{t.RotationDegrees:F6}|{t.Height:F6}")));
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(string.Join("\n", lines))))[..12];
    }

    private IsolatedReport BuildReport(ContextFacts context, AuditSnapshot activeAudit, BlockCensus? activeBefore, BlockCensus? activeAfter,
        bool? fileUnchanged, bool workingDatabaseSame)
    {
        List<IsolatedLabel> attempted = _labels.Where(l => l.Explosion is not null || l.Failures.Count > 0).ToList();
        List<ExplodeTrace> traces = _labels.Select(l => l.Explosion).OfType<ExplodeTrace>().ToList();
        List<ExplodeAttempt> attempts = traces.SelectMany(t => t.Attempts).ToList();

        return new IsolatedReport
        {
            Stop = _stop,
            Context = context,
            Versions = ExplodeExperimentResult.Versions,
            SaveState = _saveState,
            ExternalReferences = _externalReferences,
            DatabaseIsSeparate = _separate,
            SourceFileUnchanged = fileUnchanged,
            Evidence = _evidence,
            Contents = _contents,
            SwitchRequested = _options.SwitchWorkingDatabase,
            SwitchMade = _switchMade,
            WorkingDatabaseSameAtEnd = workingDatabaseSame,
            LabelsSelected = _labels.Count,
            LabelsAttempted = attempted.Count,
            LabelsWithText = _labels.Count(l => l.HasText),
            Explosions = Tally(attempts.Select(a => (a.Level, a.Outcome))),
            ReturnedTypes = Sum(attempts.SelectMany(a => a.Types.Select(t => ((a.Level, t.Key), t.Value)))),
            DefinitionTypes = Sum(traces.SelectMany(t => t.Blocks).SelectMany(b => b.DefinitionTypes.Select(d => (d.Key, d.Value)))),
            TextSources = Tally(traces.SelectMany(t => t.Texts).Select(t => t.Source)),
            Milliseconds = _times,
            ExplodeTimes = TimingSummary.From(attempted.Select(l => l.ExplodeMilliseconds).ToList()),
            RollbackTimes = TimingSummary.From(attempted.Select(l => l.RollbackMilliseconds).ToList()),
            MemoryMegabytes = _memory,
            IsolatedAudit = _isolatedAudit,
            IsolatedBlocksBefore = _isolatedBefore,
            IsolatedBlocksAfter = _isolatedAfter,
            IsolatedHandlesUsed = _isolatedHandles,
            ActiveAudit = activeAudit,
            ActiveBlocksBefore = activeBefore,
            ActiveBlocksAfter = activeAfter,
            Geometry = _geometry,
            Failures = _failures.Concat(_labels.SelectMany(l => l.Failures)).Select(f => (f.Step, f.Kind)).ToList(),
            Shapes = _options.IncludeTextShapes
                ? traces.SelectMany(t => t.Texts).Select(t => TextMask.Mask(t.Text)).ToList() : null,
        };
    }

    private static Dictionary<TKey, int> Sum<TKey>(IEnumerable<(TKey Key, int Count)> items) where TKey : notnull
        => items.GroupBy(i => i.Key).ToDictionary(g => g.Key, g => g.Sum(i => i.Count));

    public static bool TryParseHandle(string text, out Handle handle)
    {
        bool ok = long.TryParse(text.Trim(), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out long value);
        handle = new Handle(value);
        return ok;
    }
}
