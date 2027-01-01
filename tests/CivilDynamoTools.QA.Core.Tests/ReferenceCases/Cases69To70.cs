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
            // For the comparisons above. See the document for the other list, where both change.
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
}
