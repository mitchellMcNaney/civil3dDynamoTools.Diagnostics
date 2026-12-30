using System.Text;

namespace CivilDynamoTools.Diagnostics.Probe;

/// <summary>Where the explode test was started from.</summary>
internal enum ProbeHost
{
    Dynamo,

    /// <summary>An ordinary AutoCAD command, which runs in the document context.</summary>
    Command,

    /// <summary>An AutoCAD command with the Session flag, which runs in the application context.</summary>
    SessionCommand,
}

/// <summary>One way of exploding the same label. Listed in the order they run.</summary>
internal enum ExplodeVariant
{
    /// <summary>Only the label is opened, in a new transaction.</summary>
    Isolated,

    /// <summary>Only the label is opened, in an open/close transaction.</summary>
    IsolatedOpenClose,

    /// <summary>The label is exploded last, after everything else about it has been read, as in revision 1.</summary>
    ExistingOrder,
    IsolatedLocked,
    ExistingOrderLocked,
}

internal enum CommandState
{
    None,
    ProbeCommand,
    Other,
}

/// <summary>Conditions the test ran under. Null = could not be read.</summary>
internal sealed record ContextFacts(
    ProbeHost Host,
    bool? ApplicationContext,
    bool? EditorIdle,
    bool? WorkingDatabaseIsActiveDrawing,
    bool? ModelTabActive,
    int? TransactionsAlreadyActive,
    CommandState? Command,
    ApartmentState Apartment,
    int ManagedThreadId);

/// <summary>What the change audit saw, frozen so it can be reported after the audit has ended.</summary>
internal sealed record AuditSnapshot(
    IReadOnlyDictionary<(ProbeStep During, AuditEvent Event), int> Observed,
    IReadOnlyCollection<RuntimeTypeName> ObjectTypes,
    bool HandleSeedChanged,
    int DbmodBefore,
    int DbmodAfter)
{
    public bool ChangeObserved => Observed.Count > 0 || HandleSeedChanged || DbmodBefore != DbmodAfter;
}

/// <summary>Number of block definitions in the drawing, to show whether exploding leaves any behind.</summary>
internal readonly record struct BlockCensus(int Total, int Anonymous);

internal sealed record ExplodeVariantReport
{
    public required ExplodeVariant Variant { get; init; }

    /// <summary>False when an earlier variant changed something and this one was not run.</summary>
    public required bool Run { get; init; }

    /// <summary>The drawing's lock state while the label was exploded.</summary>
    public Enum? LockMode { get; init; }
    public IReadOnlyList<ExplodeAttempt> Attempts { get; init; } = [];
    public int TextsFromPieces { get; init; }
    public int TextsFromBlockDefinitions { get; init; }
    public int Blocks { get; init; }
    public int AnonymousBlocks { get; init; }

    /// <summary>Block definitions whose handle was assigned after this variant started.</summary>
    public int BlocksCreatedDuringRun { get; init; }
    public IReadOnlyList<(ProbeStep Step, FailureKind Kind)> Failures { get; init; } = [];
    public AuditSnapshot? Audit { get; init; }
    public BlockCensus? BlocksBefore { get; init; }
    public BlockCensus? BlocksAfter { get; init; }

    /// <summary>Null when the user did not ask for text shapes.</summary>
    public IReadOnlyList<MaskedText>? Shapes { get; init; }

    public bool ChangeObserved => Audit is { ChangeObserved: true } || BlocksBefore != BlocksAfter;
}

/// <summary>Sanitized text for one explode test. Like ShareableReport, it has no way to accept a plain string.</summary>
internal static class ExplodeReport
{
    public static string Build(
        int probeRevision, IReadOnlyDictionary<VersionOf, Version?> versions, ContextFacts context,
        IReadOnlyList<ExplodeVariantReport> variants)
    {
        var text = new StringBuilder();
        text.AppendLine($"EXPLODE TEST - SANITIZED (revision {probeRevision})");
        foreach (var (name, version) in versions)
            text.AppendLine($"  {name}: {version?.ToString() ?? "unknown"}");

        text.AppendLine("CONTEXT");
        text.AppendLine($"  Started from: {context.Host}");
        text.AppendLine($"  Application context: {YesNo(context.ApplicationContext)}");
        text.AppendLine($"  Active command: {context.Command?.ToString() ?? "unknown"}");
        text.AppendLine($"  Editor idle: {YesNo(context.EditorIdle)}");
        text.AppendLine($"  Transactions already active: {context.TransactionsAlreadyActive?.ToString() ?? "unknown"}");
        text.AppendLine($"  Working database is the active drawing: {YesNo(context.WorkingDatabaseIsActiveDrawing)}");
        text.AppendLine($"  Model tab active: {YesNo(context.ModelTabActive)}");
        text.AppendLine($"  Thread: {context.ManagedThreadId} {context.Apartment}");

        foreach (ExplodeVariantReport v in variants)
            AppendVariant(text, v);
        return text.ToString().TrimEnd();
    }

    private static void AppendVariant(StringBuilder text, ExplodeVariantReport v)
    {
        text.AppendLine($"VARIANT {v.Variant}");
        if (!v.Run)
        {
            text.AppendLine($"  {ExplodeOutcome.NotAttempted}: an earlier variant changed something");
            return;
        }

        text.AppendLine($"  Document lock: {v.LockMode?.ToString() ?? "unknown"}");
        if (v.Attempts.Count == 0)
            text.AppendLine($"  {ExplodeOutcome.NotAttempted}: not a line, curve or parcel segment label, or see errors");
        foreach (ExplodeAttempt attempt in v.Attempts)
            text.AppendLine($"  {attempt.Describe()}");
        text.AppendLine($"  Texts from exploded pieces: {v.TextsFromPieces}; from block definitions: {v.TextsFromBlockDefinitions}");
        text.AppendLine($"  Block references: {v.Blocks}; anonymous: {v.AnonymousBlocks}; created during this variant: {v.BlocksCreatedDuringRun}");
        foreach (var group in v.Failures.GroupBy(f => f).OrderBy(g => g.Key.Step))
            text.AppendLine($"  Error in {group.Key.Step}: {group.Key.Kind} x{group.Count()}");

        text.AppendLine($"  CHANGE OBSERVED: {YesNo(v.ChangeObserved)}");
        if (v.Audit is AuditSnapshot audit)
        {
            foreach (var (key, count) in audit.Observed.OrderBy(e => e.Key))
                text.AppendLine($"    {key.Event} during {key.During}: {count}");
            if (audit.ObjectTypes.Count > 0)
                text.AppendLine("    Types: " + string.Join(", ", audit.ObjectTypes.Select(t => t.ToString()).Order(StringComparer.Ordinal)));
            text.AppendLine($"    Handle seed changed: {YesNo(audit.HandleSeedChanged)}; DBMOD {audit.DbmodBefore} / {audit.DbmodAfter}");
        }
        text.AppendLine($"    Block definitions before/after: {Census(v.BlocksBefore)} / {Census(v.BlocksAfter)}");

        foreach (MaskedText shape in v.Shapes ?? [])
            text.AppendLine($"  Shape: {shape}");
    }

    private static string Census(BlockCensus? c) => c is BlockCensus b ? $"{b.Total} ({b.Anonymous} anonymous)" : "unknown";

    private static string YesNo(bool? value) => value switch { true => "yes", false => "no", null => "unknown" };
}
