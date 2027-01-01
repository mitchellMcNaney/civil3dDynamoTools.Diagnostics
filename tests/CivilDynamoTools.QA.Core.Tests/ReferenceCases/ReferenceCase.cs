using System.Globalization;
using CivilDynamoTools.QA.Core.Lines;
using CivilDynamoTools.QA.Core.Results;

namespace CivilDynamoTools.QA.Core.Tests.ReferenceCases;

// Input and hand-worked expected results for docs/milestone-1-reference-cases.md.
//
// These types only hold what was written down. Nothing here finds comparisons, adds up a route to obtain
// an expected answer, or decides a severity. Keep it that way: expected results that are calculated by the
// same reasoning as the engine would only show that the reasoning was applied twice.

/// <summary>One synthetic label, in the notation of the document: side, two points and the text shown.</summary>
/// <param name="Key">
/// Names the label in expected results, and is also its source. Two records with the same key are the same
/// label supplied twice.
/// </param>
internal sealed record CaseLabel(string Key, LineSide Side, int From, int To, string Shown)
{
    public ExtentStatus Status { get; init; } = ExtentStatus.Established;

    public bool ExtentUnknown { get; init; }

    /// <summary>The label carries (M).</summary>
    public bool Marked { get; init; }

    /// <summary><see cref="Shown"/> is a (P) value and there is no measured one.</summary>
    public bool PlattedOnly { get; init; }

    /// <summary>A (P) value shown next to the measured one.</summary>
    public string? AlsoPlatted { get; init; }

    public LengthUnit Unit { get; init; } = LengthUnit.Feet;

    public decimal Value => decimal.Parse(Shown, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture);

    public int DecimalPlaces => PlacesOf(Shown);

    public static SourceId SourceOf(string key) => new("EXAMPLE-DRAWING", key, "Distance");

    public Dimension ToDimension() => new(
        SourceOf(Key),
        ExtentUnknown ? Extent.Unknown("Synthetic: not shown which length is meant")
            : Status == ExtentStatus.Established ? Extent.Established(PointOf(From), PointOf(To), "Synthetic")
            : Extent.Assumed(PointOf(From), PointOf(To), "Synthetic"),
        Side,
        PlattedOnly ? null : new MeasuredValue(
            Displayed(Shown), Marked ? MeasuredMarking.Marked : MeasuredMarking.Inferred),
        PlattedOnly ? Displayed(Shown) : AlsoPlatted is null ? null : Displayed(AlsoPlatted));

    public static IEnumerable<UnusableAnnotation> ToUnusable(IEnumerable<string> keys) =>
        keys.Select(key => new UnusableAnnotation(SourceOf(key), UnusableReason.TextNotUnderstood, "Synthetic"));

    public static PointId PointOf(int number) => new($"P{number}");

    private DisplayedValue Displayed(string text) =>
        new(decimal.Parse(text, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture), PlacesOf(text), Unit, text);

    private static int PlacesOf(string text) => text.Contains('.') ? text.Length - text.IndexOf('.') - 1 : 0;
}

/// <summary>How strictly a result must match an expected comparison.</summary>
internal enum Choice
{
    /// <summary>
    /// Every correct result lists exactly these routes. If one side shows the same value twice for one extent,
    /// either label may stand for both.
    /// </summary>
    Required,

    /// <summary>
    /// Other routes between the same points would be just as valid, and the difference may then be another one.
    /// A correct result must give the same information within this stretch, not this comparison.
    /// </summary>
    OrEquivalent,
}

/// <summary>A comparison worked out by hand. Each route is a list of label keys, separated by spaces.</summary>
internal sealed record ExpectedComparison(
    int Start,
    int End,
    string[] Routes,
    decimal[] Totals,
    decimal Difference,
    decimal Limit,
    ArithmeticOutcome Outcome,
    Severity Severity)
{
    public bool Mixed { get; init; }

    public bool Contradiction { get; init; }

    public RelationshipConfidence Confidence { get; init; } = RelationshipConfidence.Normal;

    public AdjustmentBlockers Blockers { get; init; }

    public Choice Choice { get; init; } = Choice.Required;

    /// <summary>
    /// In a group of more than two labels: the most serious pair, to which the difference, limit and severity
    /// belong.
    /// </summary>
    public string? DecidingPair { get; init; }
}

/// <summary>A comparison that must be reported as unresolved, and the labels it would have to choose from.</summary>
internal sealed record ExpectedUnresolved(int Start, int End, string[] Routes, string Disputed)
{
    public bool Mixed { get; init; }
}

/// <summary>A reason that must be reported for incomplete coverage. Others may be reported as well.</summary>
internal sealed record ExpectedLimitation(CoverageLimitationKind Kind, string Labels, (int, int)? Stretch = null);

/// <summary>
/// Whether all labels of a line can be right at once, if each is its own length rounded to the nearest place.
/// EXPECTED FUTURE BEHAVIOR (Milestone 1 step 6B). Nothing decides this yet.
/// </summary>
internal enum LineConsistency
{
    /// <summary>Possible, whatever the midpoint rule.</summary>
    Possible = 1,
    /// <summary>Possible only if some lengths lie exactly halfway and are rounded in a suitable direction.</summary>
    MidpointDependent,
    /// <summary>Not possible with any midpoint rule.</summary>
    Impossible,
}

/// <summary>
/// Labels that cannot all be right. The lengths in <paramref name="Needs"/> fit, without overlapping more
/// than allowed, inside the lengths in <paramref name="Allows"/>: every stretch is covered by the second set
/// at least as often as by the first. So the first true total cannot exceed the second, yet the displayed
/// totals say so by more than rounding can explain.
/// </summary>
internal sealed record Conflict(string Needs, string Allows);

/// <summary>An expected answer together with a proof that plain addition can check.</summary>
internal sealed record ExpectedConsistency(LineConsistency Status)
{
    /// <summary>
    /// For Possible and MidpointDependent: positions of the points for which every label is right.
    /// </summary>
    public decimal[] Witness { get; init; } = [];

    /// <summary>For MidpointDependent and Impossible: one entry per independent conflict.</summary>
    public Conflict[] Conflicts { get; init; } = [];

    /// <summary>For MidpointDependent: possible if every midpoint is rounded to an even last digit.</summary>
    public bool PossibleIfHalfToEven { get; init; }
}

internal sealed record ReferenceCase(string Id, string Title)
{
    /// <summary>Point numbers and stations, in order along the line.</summary>
    public required (int Number, double Station)[] Points { get; init; }

    public required CaseLabel[] Labels { get; init; }

    /// <summary>Annotations on the line from which no length could be taken.</summary>
    public string Unusable { get; init; } = "";

    public ExpectedComparison[] Comparisons { get; init; } = [];

    public ExpectedUnresolved[] Unresolved { get; init; } = [];

    /// <summary>Labels that must be reported as not compared with anything.</summary>
    public string Unchecked { get; init; } = "";

    public ExpectedLimitation[] Limitations { get; init; } = [];

    public required EvaluationCoverage Coverage { get; init; }

    public required DifferenceStatus Differences { get; init; }

    public bool ReliesOnAssumedExtents { get; init; }

    public required bool AgreesWithoutReservation { get; init; }

    public (int, int)[] ClosePoints { get; init; } = [];

    /// <summary>Labels to be noted as showing the same length twice on one side.</summary>
    public string Duplicates { get; init; } = "";

    public string RepeatedSources { get; init; } = "";

    public string ConflictingSources { get; init; } = "";

    /// <summary>Number of issues after grouping, where the case is about grouping. The same for an equivalent list.</summary>
    public int? Issues { get; init; }

    /// <summary>
    /// Suggested review locations of all issues together, where the case is about them. Empty means that there must be none. The
    /// same for an equivalent list.
    /// </summary>
    public string? SuggestedReview { get; init; }

    /// <summary>
    /// Another complete list of comparisons that carries the same information, to show what may differ.
    /// </summary>
    public ExpectedComparison[]? EquivalentList { get; init; }

    /// <summary>Consistency of the established labels. Given for every case that passes, and where it matters.</summary>
    public ExpectedConsistency? Consistency { get; init; }

    /// <summary>The same with the assumed labels included, where that changes the answer.</summary>
    public ExpectedConsistency? ConsistencyWithAssumed { get; init; }

    /// <summary>The case whose complete result, including identities, must be reproduced.</summary>
    public string? SameResultAs { get; init; }

    /// <summary>Set if the expected result still needs a decision.</summary>
    public string? OpenQuestion { get; init; }

    /// <summary>Engineering justification.</summary>
    public required string Why { get; init; }

    public DimensionedLine ToLine() => ToLine(Labels);

    /// <summary>The same line with the labels supplied in another order.</summary>
    public DimensionedLine ToLine(IEnumerable<CaseLabel> labels) => DimensionedLine.Create(
        "EXAMPLE-LINE",
        Points.Select(p => new LinePoint(CaseLabel.PointOf(p.Number), p.Station)),
        labels.Select(label => label.ToDimension()),
        CaseLabel.ToUnusable(Unusable.Split(' ', StringSplitOptions.RemoveEmptyEntries)));

    public override string ToString() => $"{Id}: {Title}";
}
