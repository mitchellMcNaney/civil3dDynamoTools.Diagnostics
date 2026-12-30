using System.Text;

namespace CivilDynamoTools.Diagnostics.Probe;

/// <summary>Why an isolated-database test ended early.</summary>
internal enum IsolatedStop
{
    /// <summary>It ran to the end. This does not mean that every label gave text.</summary>
    None,
    DrawingNeverSaved,
    NotALocalFile,
    UnsavedChanges,
    HasExternalReferences,
    ActiveDrawingUnreadable,
    LoadFailed,

    /// <summary>The loaded database, or something created in it, was not separate from the active drawing.</summary>
    NotIsolated,
    LabelNotFound,
    NotACivilLabel,
    ActiveDrawingChanged,
    SourceFileChanged,
    WorkingDatabaseChanged,

    /// <summary>Civil 3D should be closed without saving.</summary>
    WorkingDatabaseNotRestored,
    UnexpectedError,
}

internal enum IsolatedPhase
{
    CheckActiveDrawing,
    LoadFile,
    CloseFile,
    FindLabels,
    ExtractText,
    ReadProperties,
    ReadGeometry,
    DisposeDatabase,
}

internal enum MemoryPoint
{
    BeforeLoad,
    AfterLoad,
    AfterExtraction,
    AfterDispose,
}

/// <summary>Which database a COM object's own ObjectID belongs to.</summary>
internal enum ComOwner
{
    IsolatedDatabase,
    ActiveDrawing,
    Neither,
    CouldNotRead,
}

/// <summary>Signs that the loaded file and the open drawing are the same revision. Null = could not be compared.</summary>
internal sealed record RevisionEvidence(
    bool? SameFingerprint, bool? SameVersionId, bool? SameUpdateTime, bool? SameHandleSeed, int LabelsCompared, int LabelsIdentical);

internal sealed record DatabaseContents(int ModelSpaceObjects, int Proxies, int CivilLabels, int UnsupportedLabels);

internal sealed record GeometryFacts
{
    /// <summary>Whether reading ObjectID through COM gave the right answer for an active-drawing parcel. If not, the owners below mean nothing.</summary>
    public required bool? OwnerTestWorksOnActiveDrawing { get; init; }
    public required IReadOnlyDictionary<ComOwner, int> ParcelOwners { get; init; }
    public required IReadOnlyDictionary<ComOwner, int> SegmentOwners { get; init; }
    public required int ActiveParcels { get; init; }
    public required int IsolatedParcels { get; init; }
    public required int IsolatedElements { get; init; }

    /// <summary>Parcels, loops, elements, coordinates, lengths and reference counts are all equal.</summary>
    public required bool SameTopologyAsActive { get; init; }
    public IReadOnlyDictionary<FitKind, int> Fits { get; init; } = new Dictionary<FitKind, int>();
}

/// <summary>Everything about one isolated-database test that is safe to share: fixed names and numbers only.</summary>
internal sealed record IsolatedReport
{
    public required IsolatedStop Stop { get; init; }
    public required ContextFacts Context { get; init; }
    public IReadOnlyDictionary<VersionOf, Version?> Versions { get; init; } = new Dictionary<VersionOf, Version?>();
    public SaveState? SaveState { get; init; }
    public int? ExternalReferences { get; init; }
    public bool? DatabaseIsSeparate { get; init; }
    public bool? SourceFileUnchanged { get; init; }
    public RevisionEvidence? Evidence { get; init; }
    public DatabaseContents? Contents { get; init; }

    public bool SwitchRequested { get; init; }
    public bool SwitchMade { get; init; }

    /// <summary>The working database at the end is the one that was set at the start.</summary>
    public bool? WorkingDatabaseSameAtEnd { get; init; }

    public int LabelsSelected { get; init; }
    public int LabelsAttempted { get; init; }
    public int LabelsWithText { get; init; }
    public IReadOnlyDictionary<(int Level, ExplodeOutcome Outcome), int> Explosions { get; init; } = new Dictionary<(int, ExplodeOutcome), int>();
    public IReadOnlyDictionary<(int Level, RuntimeTypeName Type), int> ReturnedTypes { get; init; } = new Dictionary<(int, RuntimeTypeName), int>();
    public IReadOnlyDictionary<RuntimeTypeName, int> DefinitionTypes { get; init; } = new Dictionary<RuntimeTypeName, int>();
    public IReadOnlyDictionary<CandidateSource, int> TextSources { get; init; } = new Dictionary<CandidateSource, int>();

    public IReadOnlyDictionary<IsolatedPhase, double> Milliseconds { get; init; } = new Dictionary<IsolatedPhase, double>();
    public TimingSummary? ExplodeTimes { get; init; }
    public TimingSummary? RollbackTimes { get; init; }
    public IReadOnlyDictionary<MemoryPoint, long> MemoryMegabytes { get; init; } = new Dictionary<MemoryPoint, long>();

    public AuditSnapshot? IsolatedAudit { get; init; }
    public BlockCensus? IsolatedBlocksBefore { get; init; }
    public BlockCensus? IsolatedBlocksAfter { get; init; }
    public long? IsolatedHandlesUsed { get; init; }

    public AuditSnapshot? ActiveAudit { get; init; }
    public BlockCensus? ActiveBlocksBefore { get; init; }
    public BlockCensus? ActiveBlocksAfter { get; init; }

    public GeometryFacts? Geometry { get; init; }
    public IReadOnlyList<(ProbeStep Step, FailureKind Kind)> Failures { get; init; } = [];

    /// <summary>Null when the user did not ask for text shapes.</summary>
    public IReadOnlyList<MaskedText>? Shapes { get; init; }

    /// <summary>Null when it could not be established, which must not be read as "unchanged".</summary>
    public bool? ActiveDrawingChanged
        => ActiveAudit is null ? null
            : ActiveAudit.ChangeObserved || (ActiveBlocksBefore is not null && ActiveBlocksAfter is not null && ActiveBlocksBefore != ActiveBlocksAfter) ? true
            : ActiveBlocksBefore is null || ActiveBlocksAfter is null ? null
            : false;

    public string Build(int probeRevision)
    {
        var text = new StringBuilder();
        text.AppendLine($"ISOLATED DATABASE TEST - SANITIZED (revision {probeRevision})");
        foreach (var (name, version) in Versions)
            text.AppendLine($"  {name}: {version?.ToString() ?? "unknown"}");
        text.AppendLine($"STOPPED EARLY: {(Stop == IsolatedStop.None ? "no" : Stop.ToString())}");
        text.AppendLine($"ACTIVE DRAWING CHANGED: {YesNo(ActiveDrawingChanged)}");
        AppendAudit(text, ActiveAudit, showDbmod: true);
        text.AppendLine($"  Block definitions before/after: {Census(ActiveBlocksBefore)} / {Census(ActiveBlocksAfter)}");
        text.AppendLine($"  Source file size and date unchanged: {YesNo(SourceFileUnchanged)}");
        text.AppendLine($"  Working database same at end: {YesNo(WorkingDatabaseSameAtEnd)}; switch requested: {YesNo(SwitchRequested)}, made: {YesNo(SwitchMade)}");

        text.AppendLine("CONTEXT");
        text.AppendLine($"  Application context: {YesNo(Context.ApplicationContext)}; active command: {Context.Command?.ToString() ?? "unknown"}");
        text.AppendLine($"  Transactions already active: {Number(Context.TransactionsAlreadyActive)}; working database is the active drawing: {YesNo(Context.WorkingDatabaseIsActiveDrawing)}");
        text.AppendLine($"  Save state: {SaveState?.ToString() ?? "unknown"}; external references: {Number(ExternalReferences)}");

        text.AppendLine("ISOLATED DATABASE");
        text.AppendLine($"  Separate from active drawing: {YesNo(DatabaseIsSeparate)}");
        if (Contents is DatabaseContents c)
            text.AppendLine($"  Model space objects: {c.ModelSpaceObjects}; proxies: {c.Proxies}; Civil labels: {c.CivilLabels}; unsupported label types: {c.UnsupportedLabels}");
        if (Evidence is RevisionEvidence e)
        {
            text.AppendLine($"  Same as active: fingerprint {YesNo(e.SameFingerprint)}, version id {YesNo(e.SameVersionId)}, update time {YesNo(e.SameUpdateTime)}, handle seed {YesNo(e.SameHandleSeed)}");
            text.AppendLine($"  Labels identical to active: {e.LabelsIdentical} of {e.LabelsCompared} compared");
        }
        text.AppendLine($"  Block definitions before/after: {Census(IsolatedBlocksBefore)} / {Census(IsolatedBlocksAfter)}; handles used: {IsolatedHandlesUsed?.ToString() ?? "unknown"}");
        AppendAudit(text, IsolatedAudit, showDbmod: false);

        text.AppendLine("LABELS");
        text.AppendLine($"  Selected: {LabelsSelected}; attempted: {LabelsAttempted}; with text: {LabelsWithText}");
        foreach (var (key, count) in Explosions.OrderBy(x => x.Key))
            text.AppendLine($"  level {key.Level} {key.Outcome}: {count}");
        foreach (var (key, count) in ReturnedTypes.OrderBy(x => x.Key.Level).ThenBy(x => x.Key.Type.ToString(), StringComparer.Ordinal))
            text.AppendLine($"  level {key.Level} returned {key.Type}: {count}");
        foreach (var (type, count) in DefinitionTypes.OrderBy(x => x.Key.ToString(), StringComparer.Ordinal))
            text.AppendLine($"  block definitions contain {type}: {count}");
        foreach (var (source, count) in TextSources.OrderBy(x => x.Key))
            text.AppendLine($"  texts from {source}: {count}");

        AppendGeometry(text);

        text.AppendLine("TIMES (ms)");
        foreach (var (phase, ms) in Milliseconds.OrderBy(x => x.Key))
            text.AppendLine(FormattableString.Invariant($"  {phase}: {ms:F1}"));
        AppendTimes(text, "Explode and read, per label", ExplodeTimes);
        AppendTimes(text, "Roll back, per label", RollbackTimes);
        text.AppendLine("PROCESS MEMORY (MB, all of Civil 3D)");
        foreach (var (point, megabytes) in MemoryMegabytes.OrderBy(x => x.Key))
            text.AppendLine($"  {point}: {megabytes}");

        text.AppendLine("FAILURES");
        if (Failures.Count == 0)
            text.AppendLine("  none");
        foreach (var group in Failures.GroupBy(f => f).OrderBy(g => g.Key.Step).ThenBy(g => g.Key.Kind.Name, StringComparer.Ordinal))
            text.AppendLine($"  {group.Key.Step} {group.Key.Kind}: {group.Count()}");

        foreach (var group in (Shapes ?? []).GroupBy(s => s.ToString()).OrderBy(g => g.Key, StringComparer.Ordinal))
            text.AppendLine($"  Shape x{group.Count()}: {group.Key}");
        return text.ToString().TrimEnd();
    }

    private void AppendGeometry(StringBuilder text)
    {
        text.AppendLine("GEOMETRY THROUGH COM");
        if (Geometry is not GeometryFacts g)
        {
            text.AppendLine("  not read");
            return;
        }
        text.AppendLine($"  Owner test works on active drawing: {YesNo(g.OwnerTestWorksOnActiveDrawing)}");
        foreach (var (owner, count) in g.ParcelOwners.OrderBy(x => x.Key))
            text.AppendLine($"  isolated parcels whose COM object belongs to {owner}: {count}");
        foreach (var (owner, count) in g.SegmentOwners.OrderBy(x => x.Key))
            text.AppendLine($"  isolated segments whose COM object belongs to {owner}: {count}");
        text.AppendLine($"  Parcels active/isolated: {g.ActiveParcels} / {g.IsolatedParcels}; isolated elements: {g.IsolatedElements}");
        text.AppendLine($"  Topology identical to active: {YesNo(g.SameTopologyAsActive)}");
        foreach (var (fit, count) in g.Fits.OrderBy(x => x.Key))
            text.AppendLine($"  numbers in text, {fit}: {count} (diagnostic, not verification)");
    }

    private static void AppendAudit(StringBuilder text, AuditSnapshot? audit, bool showDbmod)
    {
        if (audit is null)
        {
            text.AppendLine("  Events: unknown");
            return;
        }
        if (audit.Observed.Count == 0)
            text.AppendLine("  Events: none");
        foreach (var (key, count) in audit.Observed.OrderBy(x => x.Key))
            text.AppendLine($"  {key.Event} during {key.During}: {count}");
        if (audit.ObjectTypes.Count > 0)
            text.AppendLine("  Types: " + string.Join(", ", audit.ObjectTypes.Select(t => t.ToString()).Order(StringComparer.Ordinal)));
        text.AppendLine($"  Handle seed changed: {YesNo(audit.HandleSeedChanged)}" + (showDbmod ? $"; DBMOD {audit.DbmodBefore} / {audit.DbmodAfter}" : ""));
    }

    private static void AppendTimes(StringBuilder text, string name, TimingSummary? t)
    {
        if (t is { Count: 1 })
            text.AppendLine(FormattableString.Invariant($"  {name}: {t.First:F1} for 1 label"));
        else if (t is not null)
            text.AppendLine(FormattableString.Invariant($"  {name}: first {t.First:F1}, others median {t.RestMedian:F1} max {t.RestMax:F1}, total {t.Total:F1} for {t.Count}"));
    }

    private static string Census(BlockCensus? c) => c is BlockCensus b ? $"{b.Total} ({b.Anonymous} anonymous)" : "unknown";

    private static string Number(int? value) => value?.ToString() ?? "unknown";

    private static string YesNo(bool? value) => value switch { true => "yes", false => "no", null => "unknown" };
}
