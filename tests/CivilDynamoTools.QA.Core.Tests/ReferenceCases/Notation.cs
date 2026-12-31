using CivilDynamoTools.QA.Core.Lines;
using CivilDynamoTools.QA.Core.Results;

namespace CivilDynamoTools.QA.Core.Tests.ReferenceCases;

/// <summary>
/// Keeps the cases as short as the document. Every number is passed in by the case. The method names state
/// the expected outcome, and only fill in the severity that the design gives to that outcome.
/// </summary>
internal static class Notation
{
    public static (int, double)[] At(params double[] stations) => [.. stations.Select((s, i) => (i, s))];

    // A label is named after its side and points, such as A1-2. A second label on the same side and extent
    // needs its own key. Otherwise it would be the same source supplied twice.
    public static CaseLabel A(int from, int to, string shown, string? key = null) =>
        new(key ?? $"A{from}-{to}", LineSide.A, from, to, shown);

    public static CaseLabel B(int from, int to, string shown, string? key = null) =>
        new(key ?? $"B{from}-{to}", LineSide.B, from, to, shown);

    /// <summary>A label whose side is unknown.</summary>
    public static CaseLabel U(int from, int to, string shown) =>
        new($"U{from}-{to}", LineSide.Unknown, from, to, shown);

    /// <summary>Consecutive labels on side A, starting at P0.</summary>
    public static CaseLabel[] Lots(params string[] shown) => [.. shown.Select((text, i) => A(i, i + 1, text))];

    public static CaseLabel Assumed(this CaseLabel label) => label with { Status = ExtentStatus.Assumed };

    public static ExpectedComparison Agree(int start, int end, string one, string other, decimal total, decimal limit) =>
        new(start, end, [one, other], [total, total], 0m, limit, ArithmeticOutcome.Agrees, Severity.None);

    public static ExpectedComparison Rounding(
        int start, int end, string one, string other, decimal oneTotal, decimal otherTotal, decimal difference, decimal limit) =>
        new(start, end, [one, other], [oneTotal, otherTotal], difference, limit,
            ArithmeticOutcome.CompatibleWithRounding, Severity.Warning);

    public static ExpectedComparison Midpoint(
        int start, int end, string one, string other, decimal oneTotal, decimal otherTotal, decimal difference, decimal limit) =>
        new(start, end, [one, other], [oneTotal, otherTotal], difference, limit,
            ArithmeticOutcome.MidpointUncertain, Severity.Warning);

    public static ExpectedComparison TooLarge(
        int start, int end, string one, string other, decimal oneTotal, decimal otherTotal, decimal difference, decimal limit) =>
        new(start, end, [one, other], [oneTotal, otherTotal], difference, limit,
            ArithmeticOutcome.NotExplainedByRounding, Severity.High);

    /// <summary>All labels are right if the points are at these positions.</summary>
    public static ExpectedConsistency PossibleAt(params decimal[] positions) =>
        new(LineConsistency.Possible) { Witness = positions };

    public static ExpectedConsistency Impossible(params Conflict[] conflicts) =>
        new(LineConsistency.Impossible) { Conflicts = conflicts };

    /// <summary>Different values on one established extent, with the same precision. High at any size.</summary>
    public static ExpectedComparison Contradiction(
        int start, int end, string[] labels, decimal[] values, decimal difference, decimal limit, ArithmeticOutcome outcome) =>
        new(start, end, labels, values, difference, limit, outcome, Severity.High)
        {
            Contradiction = true,
            Blockers = AdjustmentBlockers.Contradiction,
        };
}
