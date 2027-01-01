using CivilDynamoTools.QA.Core.Results;
using static CivilDynamoTools.QA.Core.Results.ArithmeticOutcome;
using static CivilDynamoTools.QA.Core.Results.CoverageLimitationKind;
using static CivilDynamoTools.QA.Core.Results.DifferenceStatus;
using static CivilDynamoTools.QA.Core.Results.EvaluationCoverage;
using static CivilDynamoTools.QA.Core.Tests.ReferenceCases.Notation;

namespace CivilDynamoTools.QA.Core.Tests.ReferenceCases;

internal static partial class Cases
{
    // The two lines that guard the defect found in step 5. AdversarialLineTests has them as well, because the deliberate
    // mistakes in production are matched to those tests by name.
    private static readonly ReferenceCase[] DisputesAndAssumptions =
    [
        new("69", "A contradiction next to an assumed chain on the same side")
        {
            Points = At(0, 37, 93, 181),
            Labels =
            [
                A(0, 2, "93.40"), A(2, 3, "87.39"), U(0, 3, "180.79"), B(0, 3, "180.79"), B(0, 3, "180.80", "B0-3b"),
                B(0, 1, "37.01").Assumed(), B(1, 3, "143.88"),
            ],
            Comparisons =
            [
                Contradiction(0, 3, ["B0-3", "B0-3b", "U0-3"], [180.79m, 180.80m, 180.79m], 0.01m, 0.01m, MidpointUncertain) with
                {
                    DecidingPair = "B0-3 B0-3b", Blockers = AdjustmentBlockers.Contradiction | AdjustmentBlockers.UnknownSide,
                },
                Agree(0, 3, "A0-2 A2-3", "U0-3", 180.79m, 0.015m) with { Blockers = AdjustmentBlockers.UnknownSide },
                TooLarge(0, 3, "A0-2 A2-3", "B0-1 B1-3", 180.79m, 180.89m, 0.10m, 0.02m) with
                {
                    Severity = Severity.Warning, Choice = Choice.OrEquivalent,
                    Confidence = RelationshipConfidence.Low, Blockers = AdjustmentBlockers.AssumedExtent,
                },
            ],
            Limitations = [new(AssumedExtent, "B0-1")],
            Coverage = Partial, Differences = Found, ReliesOnAssumedExtents = true, AgreesWithoutReservation = false,
            Issues = 2, SuggestedReview = "B0-3b",
            EquivalentList =
            [
                Contradiction(0, 3, ["B0-3", "B0-3b", "U0-3"], [180.79m, 180.80m, 180.79m], 0.01m, 0.01m, MidpointUncertain) with
                {
                    DecidingPair = "B0-3 B0-3b", Blockers = AdjustmentBlockers.Contradiction | AdjustmentBlockers.UnknownSide,
                },
                Agree(0, 3, "A0-2 A2-3", "U0-3", 180.79m, 0.015m) with { Blockers = AdjustmentBlockers.UnknownSide },
                TooLarge(0, 3, "B0-1 B1-3", "U0-3", 180.89m, 180.79m, 0.10m, 0.015m) with
                {
                    Severity = Severity.Warning,
                    Confidence = RelationshipConfidence.Low,
                    Blockers = AdjustmentBlockers.AssumedExtent | AdjustmentBlockers.UnknownSide,
                },
            ],
            Why = "That the disputed overalls of B are known says nothing about B 0-1 and 1-3, which still have to be compared.",
        },
        new("70", "A contradiction next to an assumed chain against a label of unknown side")
        {
            Points = At(0, 50, 80, 100, 140),
            Labels =
            [
                A(0, 1, "50.00"), A(0, 1, "50.01", "A0-1b"), A(1, 4, "90.00"), A(2, 4, "60.00"), A(3, 4, "40.00"),
                B(0, 1, "50.00"), B(1, 2, "30.00"), U(0, 2, "80.00"), U(0, 4, "140.00"), A(0, 3, "100.10").Assumed(),
            ],
            Comparisons =
            [
                Contradiction(0, 1, ["A0-1", "A0-1b", "B0-1"], [50.00m, 50.01m, 50.00m], 0.01m, 0.01m, MidpointUncertain) with
                {
                    DecidingPair = "A0-1 A0-1b",
                },
                Agree(0, 2, "B0-1 B1-2", "U0-2", 80.00m, 0.015m) with { Blockers = AdjustmentBlockers.UnknownSide },
                Agree(1, 4, "B1-2 A2-4", "A1-4", 90.00m, 0.015m) with { Mixed = true },
                Agree(0, 4, "U0-2 A2-4", "U0-4", 140.00m, 0.015m) with
                {
                    Mixed = true, Blockers = AdjustmentBlockers.UnknownSide,
                },
                TooLarge(0, 4, "A0-3 A3-4", "U0-4", 140.10m, 140.00m, 0.10m, 0.015m) with
                {
                    Severity = Severity.Warning,
                    Confidence = RelationshipConfidence.Low,
                    Blockers = AdjustmentBlockers.AssumedExtent | AdjustmentBlockers.UnknownSide,
                },
            ],
            Limitations = [new(AssumedExtent, "A0-3")],
            Coverage = Partial, Differences = Found, ReliesOnAssumedExtents = true, AgreesWithoutReservation = false,
            Issues = 2, SuggestedReview = "A0-1b",
            Why = "That A 0-1 and 1-4 agree with U 0-4 follows from the other comparisons. It says nothing about A 0-3 and 3-4.",
        },
    ];

    private static readonly ExpectedComparison[] TwoContradictions =
    [
        Contradiction(0, 1, ["A0-1", "B0-1"], [50.00m, 50.02m], 0.02m, 0.01m, NotExplainedByRounding),
        Contradiction(1, 2, ["A1-2", "B1-2"], [60.00m, 60.03m], 0.03m, 0.01m, NotExplainedByRounding),
    ];

    private static readonly ReferenceCase[] IssuesAndUnusedLabels =
    [
        new("71", "An assumed overall that touches two contradictions")
        {
            Points = At(0, 50, 110),
            Labels = [A(0, 1, "50.00"), A(1, 2, "60.00"), B(0, 1, "50.02"), B(1, 2, "60.03"), U(0, 2, "110.50").Assumed()],
            Comparisons =
            [
                .. TwoContradictions,
                TooLarge(0, 2, "A0-1 A1-2", "U0-2", 110.00m, 110.50m, 0.50m, 0.015m) with
                {
                    Severity = Severity.Warning, Choice = Choice.OrEquivalent,
                    Confidence = RelationshipConfidence.Low,
                    Blockers = AdjustmentBlockers.AssumedExtent | AdjustmentBlockers.UnknownSide,
                },
            ],
            Coverage = Full, Differences = Found, ReliesOnAssumedExtents = true, AgreesWithoutReservation = false,
            Issues = 3, SuggestedReview = "A0-1 A1-2 B0-1 B1-2",
            EquivalentList =
            [
                .. TwoContradictions,
                TooLarge(0, 2, "B0-1 B1-2", "U0-2", 110.05m, 110.50m, 0.45m, 0.015m) with
                {
                    Severity = Severity.Warning,
                    Confidence = RelationshipConfidence.Low,
                    Blockers = AdjustmentBlockers.AssumedExtent | AdjustmentBlockers.UnknownSide,
                },
            ],
            Why = "The assumed label shares labels with both contradictions. That must neither join them nor take away their review locations.",
        },
        new("72", "A (P) value next to an assumed label")
        {
            Points = At(0, 50, 110),
            Labels =
            [
                A(0, 1, "50.00"), A(1, 2, "60.00"), B(0, 1, "50.00"), B(1, 2, "60.00"),
                A(0, 2, "110.00").Assumed(), B(0, 2, "110.00") with { PlattedOnly = true },
            ],
            Comparisons =
            [
                Agree(0, 1, "A0-1", "B0-1", 50.00m, 0.01m),
                Agree(1, 2, "A1-2", "B1-2", 60.00m, 0.01m),
                Agree(0, 2, "A0-1 A1-2", "A0-2", 110.00m, 0.015m) with
                {
                    Confidence = RelationshipConfidence.Low, Blockers = AdjustmentBlockers.AssumedExtent,
                },
            ],
            Unchecked = "B0-2",
            Limitations = [new(PlattedValueOnly, "B0-2", (0, 2))],
            Coverage = Partial, Differences = NoneFound, ReliesOnAssumedExtents = true, AgreesWithoutReservation = false,
            Issues = 0,
            Why = "Only an assumed label shows a measured length where the (P) value is. An assumption cannot complete the coverage.",
        },
        new("73", "An annotation that was not understood")
        {
            Points = Base,
            Labels = BaseLabels,
            Unusable = "A-unreadable",
            Comparisons = [Agree(0, 4, FourLots, "B0-4", 225.01m, 0.025m)],
            Limitations = [new(UnusableAnnotation, "A-unreadable")],
            Coverage = Partial, Differences = NoneFound, AgreesWithoutReservation = false,
            Issues = 0,
            Why = "Everything that could be read agrees. What could not be read was not checked.",
        },
    ];
}
