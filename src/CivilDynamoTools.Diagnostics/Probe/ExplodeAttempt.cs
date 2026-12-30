namespace CivilDynamoTools.Diagnostics.Probe;

// Results of exploding a label, with no Autodesk types so they can be unit-tested.

internal enum ExplodeOutcome
{
    NotAttempted,

    /// <summary>Explode threw. Any objects it had already returned are still counted.</summary>
    Failed,

    /// <summary>Explode reported success but returned no objects.</summary>
    ReturnedNothing,
    ReturnedObjects,
}

internal enum SkipReason
{
    /// <summary>Something changed earlier in the run, so nothing more is exploded.</summary>
    ChangeObserved,
    DepthLimit,

    /// <summary>The block's definition was read instead, so a further explosion was not needed.</summary>
    DefinitionReadInstead,
}

/// <summary>One call to Explode, or the reason there was none. Level 1 is the label itself.</summary>
internal sealed record ExplodeAttempt
{
    private ExplodeAttempt() { }

    public required int Level { get; init; }
    public required ExplodeOutcome Outcome { get; init; }

    /// <summary>The collection's Count, read straight after the call. Null when Explode was not called.</summary>
    public int? ReturnedCount { get; init; }

    /// <summary>What enumerating the collection produced. The total should equal ReturnedCount.</summary>
    public IReadOnlyDictionary<RuntimeTypeName, int> Types { get; init; } = new Dictionary<RuntimeTypeName, int>();

    /// <summary>Returned objects that already belong to a drawing. Expected to be 0 for an in-memory explosion.</summary>
    public int AlreadyInDrawing { get; init; }

    public FailureKind? Failure { get; init; }
    public SkipReason? Skipped { get; init; }
    public double Milliseconds { get; init; }

    public bool CountsAgree => ReturnedCount is null || ReturnedCount == Types.Values.Sum();

    public static ExplodeAttempt Called(
        int level, int returnedCount, IReadOnlyDictionary<RuntimeTypeName, int> types, int alreadyInDrawing,
        FailureKind? failure, double milliseconds) => new()
    {
        Level = level,
        Outcome = failure is not null ? ExplodeOutcome.Failed
            : returnedCount == 0 ? ExplodeOutcome.ReturnedNothing
            : ExplodeOutcome.ReturnedObjects,
        ReturnedCount = returnedCount,
        Types = types,
        AlreadyInDrawing = alreadyInDrawing,
        Failure = failure,
        Milliseconds = milliseconds,
    };

    public static ExplodeAttempt NotCalled(int level, SkipReason reason) => new()
    {
        Level = level,
        Outcome = ExplodeOutcome.NotAttempted,
        Skipped = reason,
    };

    /// <summary>Contains only fixed names and numbers, so it is safe to share.</summary>
    public string Describe()
    {
        if (Outcome == ExplodeOutcome.NotAttempted)
            return $"level {Level}: {Outcome} ({Skipped})";

        string text = FormattableString.Invariant($"level {Level}: {Outcome}, count {ReturnedCount}, {Milliseconds:F1} ms");
        if (Types.Count > 0)
            text += ", types " + string.Join(", ", Types.OrderBy(t => t.Key.ToString(), StringComparer.Ordinal).Select(t => $"{t.Key} {t.Value}"));
        if (Failure is not null)
            text += $", error {Failure}";
        if (AlreadyInDrawing > 0)
            text += $", ALREADY IN DRAWING {AlreadyInDrawing}";
        if (!CountsAgree)
            text += ", COUNT AND ENUMERATION DISAGREE";
        return text;
    }
}
