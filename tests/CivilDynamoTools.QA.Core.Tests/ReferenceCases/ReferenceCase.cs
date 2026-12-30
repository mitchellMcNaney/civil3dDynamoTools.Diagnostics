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
}

/// <summary>A comparison that must be reported as unresolved, and the labels it would have to choose from.</summary>
internal sealed record ExpectedUnresolved(int Start, int End, string[] Routes, string Disputed)
{
    public bool Mixed { get; init; }
}

/// <summary>A reason that must be reported for incomplete coverage. Others may be reported as well.</summary>
internal sealed record ExpectedLimitation(CoverageLimitationKind Kind, string Labels, (int, int)? Stretch = null);

internal sealed record ReferenceCase(string Id, string Title)
{
    /// <summary>Point numbers and stations, in order along the line.</summary>
    public required (int Number, double Station)[] Points { get; init; }

    public required CaseLabel[] Labels { get; init; }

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

    /// <summary>Number of issues after grouping, where the case is about grouping.</summary>
    public int? Issues { get; init; }

    /// <summary>
    /// Suggested review locations, where the case is about them. Empty means that there must be none.
    /// </summary>
    public string? SuggestedReview { get; init; }

    /// <summary>The case whose complete result, including identities, must be reproduced.</summary>
    public string? SameResultAs { get; init; }

    /// <summary>Set if the expected result still needs a decision or shows a known weakness.</summary>
    public string? OpenQuestion { get; init; }

    /// <summary>Engineering justification.</summary>
    public required string Why { get; init; }

    public DimensionedLine ToLine() => ToLine(Labels);

    /// <summary>The same line with the labels supplied in another order.</summary>
    public DimensionedLine ToLine(IEnumerable<CaseLabel> labels) => DimensionedLine.Create(
        "EXAMPLE-LINE",
        Points.Select(p => new LinePoint(CaseLabel.PointOf(p.Number), p.Station)),
        labels.Select(label => label.ToDimension()));

    public override string ToString() => $"{Id}: {Title}";
}
