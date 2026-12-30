namespace CivilDynamoTools.Development.Probe;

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

/// <summary>One call to Explode, or a record that it was not made.</summary>
internal sealed record ExplodeAttempt
{
    private ExplodeAttempt() { }

    /// <summary>Not called, because the active drawing had already changed.</summary>
    public static ExplodeAttempt NotCalled { get; } = new() { Outcome = ExplodeOutcome.NotAttempted };

    public required ExplodeOutcome Outcome { get; init; }

    /// <summary>The collection's Count, read straight after the call. Null when Explode was not called.</summary>
    public int? ReturnedCount { get; init; }

    /// <summary>What enumerating the collection produced. The total should equal ReturnedCount.</summary>
    public IReadOnlyDictionary<RuntimeTypeName, int> Types { get; init; } = new Dictionary<RuntimeTypeName, int>();

    /// <summary>Returned objects that already belong to a drawing. Expected to be 0 for an in-memory explosion.</summary>
    public int AlreadyInDrawing { get; init; }

    public FailureKind? Failure { get; init; }
    public double Milliseconds { get; init; }

    public bool CountsAgree => ReturnedCount is null || ReturnedCount == Types.Values.Sum();

    public static ExplodeAttempt Called(
        int returnedCount, IReadOnlyDictionary<RuntimeTypeName, int> types, int alreadyInDrawing,
        FailureKind? failure, double milliseconds) => new()
    {
        Outcome = failure is not null ? ExplodeOutcome.Failed
            : returnedCount == 0 ? ExplodeOutcome.ReturnedNothing
            : ExplodeOutcome.ReturnedObjects,
        ReturnedCount = returnedCount,
        Types = types,
        AlreadyInDrawing = alreadyInDrawing,
        Failure = failure,
        Milliseconds = milliseconds,
    };

    /// <summary>Contains only fixed names and numbers, so it is safe to share.</summary>
    public string Describe()
    {
        if (Outcome == ExplodeOutcome.NotAttempted)
            return $"{Outcome}: the active drawing had already changed";

        string text = FormattableString.Invariant($"{Outcome}, count {ReturnedCount}, {Milliseconds:F1} ms");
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
