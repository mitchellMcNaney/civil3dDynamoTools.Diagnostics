using System.Text;

namespace CivilDynamoTools.Diagnostics.Probe;

/// <summary>
/// The sanitized text block a user can send outside their machine. Every input is an enum, a number, a
/// Version, a FailureKind or MaskedText; there is deliberately no way to add a plain string.
/// </summary>
internal sealed class ShareableReport
{
    /// <summary>Limits how much of a drawing's annotation variety is described.</summary>
    private const int MaxShapes = 40;

    public sealed record CategoryCount(int Found, int Processed, int WithCandidateText);

    public int ProbeRevision { get; init; }
    public bool ExplodeRequested { get; init; }
    public Dictionary<Enum, Version?> Versions { get; } = new();
    public Dictionary<AnnotationCategory, CategoryCount> Categories { get; } = new();
    public Dictionary<ProbeStep, (int Attempts, int Failures, double Milliseconds)> Steps { get; } = new();
    public Dictionary<(ProbeStep Step, FailureKind Kind), int> Failures { get; } = new();
    public Dictionary<(AnnotationCategory Category, ProbeFlag Flag), int> Flags { get; } = new();
    public Dictionary<(AnnotationCategory Category, FitKind Fit), int> Fits { get; } = new();
    public Dictionary<(ProbeStep During, AuditEvent Event), int> ObservedChanges { get; } = new();

    /// <summary>Calls to Explode by level and result. Level 1 is the annotation itself.</summary>
    public Dictionary<(int Level, ExplodeOutcome Outcome), int> Explosions { get; } = new();
    public Dictionary<(int Level, RuntimeTypeName Type), int> ExplodedTypes { get; } = new();
    public bool HandleSeedChanged { get; set; }
    public int DbmodBefore { get; set; }
    public int DbmodAfter { get; set; }
    public double TotalMilliseconds { get; set; }

    /// <summary>Null when the user did not ask for text shapes.</summary>
    public Dictionary<(AnnotationCategory Category, CandidateSource Source, MaskedText Shape), int>? Shapes { get; init; }

    public string Build()
    {
        var text = new StringBuilder();
        text.AppendLine($"ANNOTATION PROBE - SANITIZED (revision {ProbeRevision})");
        text.AppendLine($"Explode requested: {YesNo(ExplodeRequested)}");
        foreach (var (name, version) in Versions)
            text.AppendLine($"  {name}: {version?.ToString() ?? "unknown"}");

        text.AppendLine("ANNOTATIONS (found / processed / with candidate text)");
        foreach (var (category, c) in Categories.OrderBy(e => e.Key))
            text.AppendLine($"  {category}: {c.Found} / {c.Processed} / {c.WithCandidateText}");

        text.AppendLine("FLAGS");
        foreach (var (key, count) in Flags.OrderBy(e => e.Key))
            text.AppendLine($"  {key.Category}.{key.Flag}: {count}");

        text.AppendLine("NUMBERS COMPARED WITH GEOMETRY (diagnostic, not verification)");
        foreach (var (key, count) in Fits.OrderBy(e => e.Key))
            text.AppendLine($"  {key.Category}.{key.Fit}: {count}");

        text.AppendLine("EXPLOSIONS (labels only)");
        if (Explosions.Count == 0)
            text.AppendLine($"  {ExplodeOutcome.NotAttempted}");
        foreach (var (key, count) in Explosions.OrderBy(e => e.Key))
            text.AppendLine($"  level {key.Level} {key.Outcome}: {count}");
        foreach (var (key, count) in ExplodedTypes.OrderBy(e => e.Key.Level).ThenBy(e => e.Key.Type.ToString(), StringComparer.Ordinal))
            text.AppendLine($"  level {key.Level} returned {key.Type}: {count}");

        text.AppendLine("STEPS (attempts / failures / ms)");
        foreach (var (step, s) in Steps.OrderBy(e => e.Key))
            text.AppendLine(FormattableString.Invariant($"  {step}: {s.Attempts} / {s.Failures} / {s.Milliseconds:F1}"));

        text.AppendLine("FAILURES");
        foreach (var (key, count) in Failures.OrderBy(e => e.Key.Step).ThenBy(e => e.Key.Kind.Name, StringComparer.Ordinal))
            text.AppendLine($"  {key.Step} {key.Kind}: {count}");

        text.AppendLine("CHANGES OBSERVED DURING THE RUN (cause not established)");
        foreach (var (key, count) in ObservedChanges.OrderBy(e => e.Key))
            text.AppendLine($"  {key.Event} during {key.During}: {count}");
        text.AppendLine($"  Handle seed changed: {YesNo(HandleSeedChanged)}");
        text.AppendLine($"  DBMOD before/after: {DbmodBefore} / {DbmodAfter}");

        if (Shapes is not null)
        {
            text.AppendLine("MASKED TEXT SHAPES (count: shape)");
            foreach (var (key, count) in Shapes
                .OrderByDescending(e => e.Value).ThenBy(e => e.Key.Shape.ToString(), StringComparer.Ordinal).Take(MaxShapes))
                text.AppendLine($"  {key.Category}/{key.Source} {count}: {key.Shape}");
            if (Shapes.Count > MaxShapes)
                text.AppendLine($"  ({Shapes.Count - MaxShapes} more not shown)");
        }

        text.Append(FormattableString.Invariant($"TOTAL MS: {TotalMilliseconds:F1}"));
        return text.ToString();
    }

    private static string YesNo(bool value) => value ? "yes" : "no";
}

internal enum AuditEvent
{
    ObjectAdded,
    ObjectAdditionUndone,
    ObjectModified,
    ObjectErased,
    ObjectOpenedForModify,
    SystemVariableChanged,
}

internal enum VersionOf
{
    AutoCad,
    Civil3D,
    DotNet,
}
