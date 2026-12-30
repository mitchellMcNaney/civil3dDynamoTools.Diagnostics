using System.Diagnostics;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using CivilDynamoTools.Diagnostics.Interop;
using CivilDynamoTools.Diagnostics.Probe;

namespace CivilDynamoTools.Diagnostics.Nodes;

/// <summary>
/// Temporary, read-only nodes for finding out what annotation information Civil 3D exposes. Results are
/// candidates to compare with the screen, not verified displayed text.
/// </summary>
public static class AnnotationProbe
{
    /// <summary>Shown in all output so it is clear which build is loaded. Increase it with every change to the probe.</summary>
    private const int Revision = ExplodeExperiment.Revision;

    private const int SampleHandles = 5;

    /// <summary>
    /// Counts the annotations in model space and reports what could be read from them. Read-only.
    /// "Shareable" holds a sanitized summary; every other output contains drawing content.
    /// </summary>
    /// <param name="refresh">Change this number to run the node again.</param>
    /// <param name="runExplode">Also explode labels in memory to look for displayed text. Leave off until experiment 1 has been done in a scratch drawing.</param>
    /// <param name="maxPerType">Most annotations to read of each type. 0 = all.</param>
    /// <param name="includeTextShapes">Add masked text patterns, such as A 99°99'99" A 999.99', to Shareable.</param>
    public static Dictionary<string, object?> Survey(
        int refresh = 0, bool runExplode = false, int maxPerType = 25, bool includeTextShapes = false)
    {
        if (maxPerType < 0)
            throw new ArgumentOutOfRangeException(nameof(maxPerType), maxPerType, "Use 0 for all, or a positive number.");

        return Execute(refresh, runExplode, includeTextShapes, (db, tr, reader) =>
        {
            var (ids, unreadable) = FindAnnotations(db, tr);
            var results = new List<AnnotationResult>();
            foreach (var (category, found) in ids)
            {
                if (AnnotationReader.IsSupported(category))
                    results.AddRange((maxPerType == 0 ? found : found.Take(maxPerType)).Select(reader.Read));
            }
            return (ids.ToDictionary(e => e.Key, e => e.Value.Count), results, unreadable);
        }, SurveyOutput);
    }

    /// <summary>
    /// Reports everything the probe can read from one annotation. Read-only. Output contains drawing
    /// content, except for "Shareable".
    /// </summary>
    /// <param name="annotation">A selected Civil 3D or AutoCAD annotation, or its handle as text.</param>
    /// <param name="refresh">Change this number to run the node again.</param>
    /// <param name="runExplode">Also explode the label in memory to look for displayed text.</param>
    /// <param name="includeTextShapes">Add masked text patterns to Shareable.</param>
    public static Dictionary<string, object?> Inspect(
        object annotation, int refresh = 0, bool runExplode = false, bool includeTextShapes = false)
        => Execute(refresh, runExplode, includeTextShapes, (db, _, reader) =>
        {
            AnnotationResult result = reader.Read(Resolve(db, annotation));
            var counts = new Dictionary<AnnotationCategory, int>();
            if (result.Category is AnnotationCategory category)
                counts[category] = 1;
            return (counts, new List<AnnotationResult> { result }, new List<ProbeFailure>());
        }, (_, results, _) => Detail(results[0]));

    /// <summary>
    /// Explodes one label in memory under several conditions to find out which of them matter. USE ONLY IN A
    /// DISPOSABLE SCRATCH DRAWING: whether Civil 3D itself writes to the drawing while exploding is part of
    /// the test. Output contains drawing content, except for "Shareable".
    /// </summary>
    /// <param name="annotation">The label's handle as text (preferred, so that Dynamo holds nothing open), or a selected label.</param>
    /// <param name="run">Nothing happens until this is true.</param>
    /// <param name="refresh">Change this number to run the node again.</param>
    /// <param name="includeTextShapes">Add masked text patterns to Shareable.</param>
    public static Dictionary<string, object?> ExplodeTest(
        object annotation, bool run = false, int refresh = 0, bool includeTextShapes = false)
    {
        if (!run)
            return new() { ["ProbeRevision"] = Revision, ["Status"] = "Not run. Set run to true, in a scratch drawing only.", ["Refresh"] = refresh };

        Document document = Application.DocumentManager.MdiActiveDocument
            ?? throw new InvalidOperationException("No active Civil 3D document is available.");
        ExplodeExperimentResult result = ExplodeExperiment.Run(
            document, Resolve(document.Database, annotation), ProbeHost.Dynamo, includeTextShapes);

        return new()
        {
            ["ProbeRevision"] = Revision,
            ["ActiveCommand"] = result.ActiveCommand,
            ["Variants"] = result.Variants.Select(v => new Dictionary<string, object?>
            {
                ["Variant"] = v.Report.Variant.ToString(),
                ["Run"] = v.Report.Run,
                ["ChangeObserved"] = v.Report.ChangeObserved,
                ["Explosion"] = ExplosionOutput(v.Trace),
                ["Failures"] = v.Failures.Select(f => $"{f.Step}: {f.Kind}: {f.LocalMessage}").ToList(),
            }).ToList(),
            ["Refresh"] = refresh,
            ["Shareable"] = result.Shareable(Revision),
        };
    }

    /// <summary>
    /// Loads the active drawing's SAVED file into a separate in-memory database, explodes labels there, and
    /// discards it. The active drawing is only read and is watched for changes; nothing is saved. Use only with
    /// the synthetic scratch drawing. Output contains drawing content, except for "Shareable".
    /// </summary>
    /// <param name="handle">One label's handle, such as 2A7F. Leave blank to read up to maxLabels labels from model space.</param>
    /// <param name="run">Nothing happens until this is true.</param>
    /// <param name="refresh">Change this number to run the node again.</param>
    /// <param name="maxLabels">Most labels to read when handle is blank, from 1 to 500.</param>
    /// <param name="readGeometry">Also test reading parcel geometry through COM from the isolated database.</param>
    /// <param name="switchWorkingDatabase">Experiment B only. Temporarily makes the isolated database Civil 3D's working database, then restores it.</param>
    /// <param name="includeTextShapes">Add masked text patterns to Shareable.</param>
    public static Dictionary<string, object?> IsolatedTest(
        string handle = "", bool run = false, int refresh = 0, int maxLabels = 25,
        bool readGeometry = false, bool switchWorkingDatabase = false, bool includeTextShapes = false)
    {
        if (!run)
            return new() { ["ProbeRevision"] = Revision, ["Status"] = "Not run. Set run to true, with the scratch drawing only.", ["Refresh"] = refresh };
        if (maxLabels is < 1 or > 500)
            throw new ArgumentOutOfRangeException(nameof(maxLabels), maxLabels, "Use a number from 1 to 500.");

        Handle? target = null;
        if (!string.IsNullOrWhiteSpace(handle))
        {
            target = IsolatedExtraction.TryParseHandle(handle, out Handle parsed)
                ? parsed
                : throw new ArgumentException($"'{handle}' is not a handle. Handles are hexadecimal, for example 2A7F.", nameof(handle));
        }

        Document document = Application.DocumentManager.MdiActiveDocument
            ?? throw new InvalidOperationException("No active Civil 3D document is available.");
        IsolatedRun result = IsolatedExtraction.Run(
            document, new IsolatedOptions(target, maxLabels, readGeometry, switchWorkingDatabase, includeTextShapes));

        return new()
        {
            ["ProbeRevision"] = Revision,
            ["Status"] = result.Report.Stop == IsolatedStop.None ? "Finished" : $"STOPPED: {result.Report.Stop}",
            ["ActiveDrawingChanged"] = result.Report.ActiveDrawingChanged,
            ["EvaluatedText"] = result.Labels.Select(l =>
                $"{l.Handle}: {(l.HasText ? string.Join(" || ", l.Explosion!.Texts.Select(t => t.Text.ReplaceLineEndings(" | "))) : "NO TEXT")}").ToList(),
            ["ResultDigest"] = result.Digest,
            ["Labels"] = result.Labels.Select(l => new Dictionary<string, object?>
            {
                ["Handle"] = l.Handle,
                ["Type"] = l.Properties?.RuntimeType,
                ["IdenticalToActive"] = l.IdenticalToActive,
                ["Explosion"] = ExplosionOutput(l.Explosion),
                ["TextSources(not displayed text)"] = l.Properties?.Components,
                ["Properties"] = l.Properties?.Properties,
                ["GeometryDerived(not displayed text)"] = l.Properties?.GeometryDerived,
                ["NumbersComparedWithGeometry"] = IsolatedExtraction.Fits(l).Select(f => $"{f.Number.Value}: {f.Fit.Kind}. {f.Fit.Explanation}").ToList(),
                ["ExplodeMilliseconds"] = l.ExplodeMilliseconds,
            }).ToList(),
            ["Failures"] = result.Failures.Select(f => $"{f.Step}: {f.Kind}: {f.LocalMessage}").ToList(),
            ["Refresh"] = refresh,
            ["Shareable"] = result.Report.Build(Revision),
        };
    }

    private static Dictionary<string, object?>? ExplosionOutput(ExplodeTrace? trace) => trace is null ? null : new()
    {
        ["Attempts"] = trace.Attempts.Select(a => a.Describe()).ToList(),
        ["Texts(unverified)"] = trace.Texts.Select(t => new Dictionary<string, object?>
        {
            ["Source"] = t.Source.ToString(),
            ["Level"] = t.Level,
            ["Kind"] = t.Kind,
            ["Text"] = t.Text,
            ["RawContents"] = t.RawContents,
            ["Position"] = $"{t.Position.X:F4}, {t.Position.Y:F4}",
            ["RotationDegrees"] = t.RotationDegrees,
            ["Height"] = t.Height,
            ["Attachment"] = t.Attachment,
            ["Layer"] = t.Layer,
            ["Visible"] = t.Visible,
        }).ToList(),
        ["Blocks"] = trace.Blocks.Select(b => new Dictionary<string, object?>
        {
            ["Level"] = b.Level,
            ["Name"] = b.Name,
            ["Anonymous"] = b.Anonymous,
            ["DefinitionHandle"] = b.Handle,
            ["CreatedDuringRun"] = b.CreatedDuringRun,
            ["InLabelDatabase"] = b.InLabelDatabase,
            ["Position"] = $"{b.Position.X:F4}, {b.Position.Y:F4}",
            ["RotationDegrees"] = b.RotationDegrees,
            ["Scale"] = $"{b.Scale.X}, {b.Scale.Y}, {b.Scale.Z}",
            ["DefinitionContains"] = b.DefinitionTypes.Select(d => $"{d.Key}: {d.Value}").ToList(),
        }).ToList(),
    };

    private delegate (Dictionary<AnnotationCategory, int> Found, List<AnnotationResult> Results, List<ProbeFailure> Unreadable)
        Extraction(Database db, Transaction tr, AnnotationReader reader);

    /// <summary>Runs an extraction inside a transaction that is always discarded, with the change audit around all of it.</summary>
    private static Dictionary<string, object?> Execute(
        int refresh, bool runExplode, bool includeTextShapes, Extraction extract,
        Func<Dictionary<AnnotationCategory, int>, List<AnnotationResult>, List<ProbeFailure>, Dictionary<string, object?>> format)
    {
        Document document = Application.DocumentManager.MdiActiveDocument
            ?? throw new InvalidOperationException("No active Civil 3D document is available.");
        Database db = document.Database;
        long start = Stopwatch.GetTimestamp();

        using var audit = new ChangeAudit(db);
        AnnotationReader reader;
        Dictionary<AnnotationCategory, int> found;
        List<AnnotationResult> results;
        List<ProbeFailure> unreadable;

        // Never committed: disposing the transaction discards anything done inside it.
        using (Transaction tr = db.TransactionManager.StartTransaction())
        {
            reader = new AnnotationReader(tr, audit, runExplode);
            (found, results, unreadable) = extract(db, tr, reader);
            audit.Current = ProbeStep.Closing;
        }

        double elapsed = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
        Dictionary<string, object?> output = format(found, results, unreadable);
        output["Refresh"] = refresh;
        output["ReadOnlyAudit"] = AuditOutput(audit);
        output["Shareable"] = BuildShareable(runExplode, includeTextShapes, found, results, unreadable, reader, audit, elapsed).Build();
        return output;
    }

    /// <summary>
    /// Finds annotations in model space. One object of each AutoCAD class is opened to learn its type;
    /// the rest of that class are then sorted without being opened.
    /// </summary>
    private static (SortedDictionary<AnnotationCategory, List<ObjectId>> Ids, List<ProbeFailure> Unreadable)
        FindAnnotations(Database db, Transaction tr)
    {
        var ids = new SortedDictionary<AnnotationCategory, List<ObjectId>>();
        var unreadable = new List<ProbeFailure>();
        var categories = new Dictionary<string, AnnotationCategory?>();
        var modelSpace = (BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db), OpenMode.ForRead);

        foreach (ObjectId id in modelSpace)
        {
            string className = id.ObjectClass.Name;
            if (!categories.TryGetValue(className, out AnnotationCategory? category))
            {
                try
                {
                    category = AnnotationReader.Categorize(tr.GetObject(id, OpenMode.ForRead));
                }
                catch (Exception ex)
                {
                    // Not remembered, so the next object of this class gets its own try.
                    unreadable.Add(StepRunner.Describe(ProbeStep.Classify, ex));
                    continue;
                }
                categories[className] = category;
            }

            if (category is not AnnotationCategory known)
                continue;
            if (!ids.TryGetValue(known, out List<ObjectId>? list))
                ids[known] = list = new List<ObjectId>();
            list.Add(id);
        }
        return (ids, unreadable);
    }

    private static ObjectId Resolve(Database db, object annotation)
    {
        if (annotation is not string text)
            return ParcelUnwrapper.ToObjectId(annotation, "annotation");

        if (!IsolatedExtraction.TryParseHandle(text, out Handle handle))
            throw new ArgumentException($"'{text}' is not a handle. Handles are hexadecimal, for example 2A7F.", nameof(annotation));
        return db.TryGetObjectId(handle, out ObjectId id) && id.IsValid && !id.IsErased
            ? id
            : throw new ArgumentException($"No object with handle '{text}' exists in the active drawing.", nameof(annotation));
    }

    // ---- Local output (contains drawing content) ----

    private static Dictionary<string, object?> SurveyOutput(
        Dictionary<AnnotationCategory, int> found, List<AnnotationResult> results, List<ProbeFailure> unreadable) => new()
    {
        ["ProbeRevision"] = Revision,
        ["Summary"] = found.Select(f =>
        {
            List<AnnotationResult> read = results.Where(r => r.Category == f.Key).ToList();
            return new Dictionary<string, object?>
            {
                ["Type"] = f.Key.ToString(),
                ["Found"] = f.Value,
                ["Processed"] = read.Count,
                ["Supported"] = AnnotationReader.IsSupported(f.Key),
                ["WithCandidateText"] = read.Count(HasCandidateText),
                ["WithFailures"] = read.Count(r => r.Failures.Count > 0),
                ["SampleHandles"] = read.Take(SampleHandles).Select(r => r.Handle).ToList(),
            };
        }).ToList(),
        ["Findings"] = results
            .SelectMany(r => r.Flags.Select(flag => (flag, r.Handle)))
            .GroupBy(x => x.flag).OrderBy(g => g.Key)
            .Select(g => new Dictionary<string, object?>
            {
                ["Finding"] = g.Key.ToString(),
                ["Count"] = g.Count(),
                ["SampleHandles"] = g.Take(SampleHandles).Select(x => x.Handle).ToList(),
            }).ToList(),
        ["Failures"] = results
            .SelectMany(r => r.Failures.Select(f => (Failure: f, r.Handle)))
            .Concat(unreadable.Select(f => (Failure: f, Handle: "not opened")))
            .GroupBy(x => (x.Failure.Step, x.Failure.Kind, x.Failure.LocalMessage))
            .Select(g => new Dictionary<string, object?>
            {
                ["Step"] = g.Key.Step.ToString(),
                ["Error"] = g.Key.Kind.ToString(),
                ["Message"] = g.Key.LocalMessage,
                ["Count"] = g.Count(),
                ["SampleHandles"] = g.Take(SampleHandles).Select(x => x.Handle).ToList(),
            }).ToList(),
    };

    private static Dictionary<string, object?> Detail(AnnotationResult r) => new()
    {
        ["ProbeRevision"] = Revision,
        ["Handle"] = r.Handle,
        ["Type"] = r.Category?.ToString() ?? "Not a known annotation type",
        ["RuntimeType"] = r.RuntimeType,
        ["DisplayedTextCandidates(unverified)"] = r.Candidates.Select(c => new Dictionary<string, object?>
        {
            ["Source"] = c.Source.ToString(),
            ["Text"] = c.Text,
            ["PieceVisible"] = c.PieceVisible,
            ["Position"] = $"{c.Position.X:F4}, {c.Position.Y:F4}",
        }).ToList(),
        ["TextComponents"] = r.Components,
        ["TextSources(not displayed text)"] = r.TextSources,
        ["GeometryDerived(not displayed text)"] = r.GeometryDerived,
        ["NumbersComparedWithGeometry"] = Fits(r).Select(f => $"{f.Number.Value}: {f.Fit.Kind}. {f.Fit.Explanation}").ToList(),
        ["Explosion"] = ExplosionOutput(r.Explosion),
        ["Properties"] = r.Properties,
        ["Findings"] = r.Flags.OrderBy(f => f).Select(f => f.ToString()).ToList(),
        ["Failures"] = r.Failures.Select(f => $"{f.Step}: {f.Kind}: {f.LocalMessage}").ToList(),
    };

    private static Dictionary<string, object?> AuditOutput(ChangeAudit audit) => new()
    {
        ["ChangeObserved"] = audit.HasObservedChange,
        ["Meaning"] = audit.HasObservedChange
            ? "Something changed or was opened for change while the probe ran. The step shows when, not why; another component may be responsible."
            : "No change was announced while the probe ran. This is not proof that nothing changed.",
        ["Events"] = audit.Observed.OrderBy(e => e.Key)
            .Select(e => $"{e.Key.Event} during {e.Key.During}: {e.Value}").ToList(),
        ["ObjectTypes"] = audit.ObjectTypes.Select(t => t.ToString()).ToList(),
        ["HandleSeedChanged"] = audit.HandleSeedChanged,
        ["DbmodBefore"] = audit.DbmodBefore,
        ["DbmodAfter"] = audit.DbmodNow,
    };

    private static bool HasCandidateText(AnnotationResult r) => r.Candidates.Any(c => !string.IsNullOrWhiteSpace(c.Text));

    private static IEnumerable<(TextNumber Number, NumberFitResult Fit)> Fits(AnnotationResult r)
        => r.Candidates
            .SelectMany(c => NumberFit.FindDistances(c.Text))
            .Select(n => (n, NumberFit.Compare(n, r.PieceLengths, r.RatioPiece)));

    // ---- Sanitized output ----

    private static ShareableReport BuildShareable(
        bool runExplode, bool includeTextShapes, Dictionary<AnnotationCategory, int> found, List<AnnotationResult> results,
        List<ProbeFailure> unreadable, AnnotationReader reader, ChangeAudit audit, double elapsed)
    {
        var report = new ShareableReport
        {
            ProbeRevision = Revision,
            ExplodeRequested = runExplode,
            HandleSeedChanged = audit.HandleSeedChanged,
            DbmodBefore = audit.DbmodBefore,
            DbmodAfter = audit.DbmodNow,
            TotalMilliseconds = elapsed,
            Shapes = includeTextShapes ? new() : null,
        };
        report.Versions[VersionOf.AutoCad] = typeof(Database).Assembly.GetName().Version;
        report.Versions[VersionOf.Civil3D] = typeof(Autodesk.Civil.DatabaseServices.Label).Assembly.GetName().Version;
        report.Versions[VersionOf.DotNet] = Environment.Version;

        foreach (var (category, count) in found)
        {
            List<AnnotationResult> read = results.Where(r => r.Category == category).ToList();
            report.Categories[category] = new(count, read.Count, read.Count(HasCandidateText));
        }
        foreach (var (step, s) in reader.Steps)
            report.Steps[step] = s;
        foreach (ProbeFailure f in results.SelectMany(r => r.Failures).Concat(unreadable))
            Increment(report.Failures, (f.Step, f.Kind));
        foreach (var (key, count) in audit.Observed)
            report.ObservedChanges[key] = count;

        foreach (AnnotationResult r in results)
        {
            if (r.Category is not AnnotationCategory category)
                continue;
            foreach (ExplodeAttempt attempt in r.Explosion?.Attempts ?? [])
            {
                Increment(report.Explosions, (attempt.Level, attempt.Outcome));
                foreach (var (type, count) in attempt.Types)
                    report.ExplodedTypes[(attempt.Level, type)] = report.ExplodedTypes.GetValueOrDefault((attempt.Level, type)) + count;
            }
            foreach (ProbeFlag flag in r.Flags)
                Increment(report.Flags, (category, flag));
            foreach (var (_, fit) in Fits(r))
                Increment(report.Fits, (category, fit.Kind));
            if (report.Shapes is not null)
            {
                foreach (TextCandidate c in r.Candidates)
                    Increment(report.Shapes, (category, c.Source, TextMask.Mask(c.Text)));
            }
        }
        return report;
    }

    private static void Increment<TKey>(Dictionary<TKey, int> counts, TKey key) where TKey : notnull
        => counts[key] = counts.GetValueOrDefault(key) + 1;
}
