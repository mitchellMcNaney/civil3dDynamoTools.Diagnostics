using CivilDynamoTools.QA.Core.Results;
using static CivilDynamoTools.QA.Core.Results.ArithmeticOutcome;
using static CivilDynamoTools.QA.Core.Results.CoverageLimitationKind;
using static CivilDynamoTools.QA.Core.Results.DifferenceStatus;
using static CivilDynamoTools.QA.Core.Results.EvaluationCoverage;
using static CivilDynamoTools.QA.Core.Tests.ReferenceCases.Notation;

namespace CivilDynamoTools.QA.Core.Tests.ReferenceCases;

internal static partial class Cases
{
    private static readonly ReferenceCase[] ConsistencyAndRepetition =
    [
        // 59: every label agrees with its counterpart, but the labels do not fit into each other. No point
        // order allows it, so none of these may pass.
        new("59a", "A part longer than the whole")
        {
            Points = At(0, 25, 100),
            Labels = [A(0, 2, "100.00"), A(1, 2, "110.00"), B(0, 2, "100.00"), B(1, 2, "110.00")],
            Comparisons =
            [
                Agree(0, 2, "A0-2", "B0-2", 100.00m, 0.01m),
                Agree(1, 2, "A1-2", "B1-2", 110.00m, 0.01m),
            ],
            Coverage = Full, Differences = NoneFound, AgreesWithoutReservation = false,
            Consistency = Impossible(new Conflict("A1-2", "A0-2")),
            Why = "The first 25 ft would have a length of -10.00.",
        },
        new("59b", "Two parts too short for the whole they cover")
        {
            Points = At(0, 25, 50, 75),
            Labels =
            [
                A(0, 2, "50.00"), A(1, 3, "50.00"), A(0, 3, "120.00"),
                B(0, 2, "50.00"), B(1, 3, "50.00"), B(0, 3, "120.00"),
            ],
            Comparisons =
            [
                Agree(0, 2, "A0-2", "B0-2", 50.00m, 0.01m),
                Agree(1, 3, "A1-3", "B1-3", 50.00m, 0.01m),
                Agree(0, 3, "A0-3", "B0-3", 120.00m, 0.01m),
            ],
            Coverage = Full, Differences = NoneFound, AgreesWithoutReservation = false,
            Consistency = Impossible(new Conflict("A0-3", "A0-2 A1-3")),
            Why = "The overlap P1-P2 would be -20.00. No label is longer than one that contains it.",
        },
        new("59c", "Two separate parts longer than the whole")
        {
            Points = At(0, 45, 55, 100),
            Labels =
            [
                A(0, 1, "60.00"), A(2, 3, "60.00"), A(0, 3, "100.00"),
                B(0, 1, "60.00"), B(2, 3, "60.00"), B(0, 3, "100.00"),
            ],
            Comparisons =
            [
                Agree(0, 1, "A0-1", "B0-1", 60.00m, 0.01m),
                Agree(2, 3, "A2-3", "B2-3", 60.00m, 0.01m),
                Agree(0, 3, "A0-3", "B0-3", 100.00m, 0.01m),
            ],
            Coverage = Full, Differences = NoneFound, AgreesWithoutReservation = false,
            Consistency = Impossible(new Conflict("A0-1 A2-3", "A0-3")),
            Why = "The gap P1-P2 would be -20.00.",
        },
        new("59d", "A part longer than a whole it is not connected to")
        {
            Points = At(0, 10, 40, 50),
            Labels = [A(0, 3, "50.00"), A(1, 2, "60.00"), B(0, 3, "50.00"), B(1, 2, "60.00")],
            Comparisons =
            [
                Agree(0, 3, "A0-3", "B0-3", 50.00m, 0.01m),
                Agree(1, 2, "A1-2", "B1-2", 60.00m, 0.01m),
            ],
            Coverage = Full, Differences = NoneFound, AgreesWithoutReservation = false,
            Consistency = Impossible(new Conflict("A1-2", "A0-3")),
            Why = "The groups share no point. Only the order of the points relates them.",
        },

        // 60: looks like 59, but every label is right.
        new("60a", "A tiny step that rounds away")
        {
            Points = At(0, 0.003, 60.003),
            Labels = [A(0, 2, "60.00"), A(1, 2, "60.00"), B(0, 2, "60.00"), B(1, 2, "60.00")],
            Comparisons =
            [
                Agree(0, 2, "A0-2", "B0-2", 60.00m, 0.01m),
                Agree(1, 2, "A1-2", "B1-2", 60.00m, 0.01m),
            ],
            ClosePoints = [(0, 1)],
            Coverage = Full, Differences = NoneFound, AgreesWithoutReservation = false,
            Consistency = PossibleAt(0m, 0.003m, 60.003m),
            Why = "Different extents may show the same value. The reservation comes only from the close points.",
        },
        new("60b", "A larger step that rounds away at low precision")
        {
            Points = At(0, 0.3, 60.3),
            Labels = [A(0, 2, "60"), A(1, 2, "60"), B(0, 2, "60"), B(1, 2, "60")],
            Comparisons =
            [
                Agree(0, 2, "A0-2", "B0-2", 60m, 1m),
                Agree(1, 2, "A1-2", "B1-2", 60m, 1m),
            ],
            Coverage = Full, Differences = NoneFound, AgreesWithoutReservation = true,
            Consistency = PossibleAt(0m, 0.3m, 60.3m),
            Why = "No points are close, so nothing stands in the way of a pass.",
        },
        new("60c", "Correct parts that add up to more than the whole")
        {
            Points = At(0, 49.998, 49.9985, 100.0045),
            Labels =
            [
                A(0, 1, "50.00"), A(2, 3, "50.01"), A(0, 3, "100.00"),
                B(0, 1, "50.00"), B(2, 3, "50.01"), B(0, 3, "100.00"),
            ],
            Comparisons =
            [
                Agree(0, 1, "A0-1", "B0-1", 50.00m, 0.01m),
                Agree(2, 3, "A2-3", "B2-3", 50.01m, 0.01m),
                Agree(0, 3, "A0-3", "B0-3", 100.00m, 0.01m),
            ],
            ClosePoints = [(1, 2)],
            Coverage = Full, Differences = NoneFound, AgreesWithoutReservation = false,
            Consistency = PossibleAt(0m, 49.998m, 49.9985m, 100.0045m),
            Why = "50.00 + 50.01 is more than 100.00, but only by what rounding allows. Compare 59c.",
        },

        // 61: only an assumed label does not fit.
        new("61a", "An assumed label that cannot fit")
        {
            Points = BaseToP3,
            Labels = [A(0, 3, "185.01"), B(0, 3, "185.01"), A(1, 2, "190.00").Assumed()],
            Comparisons = [Agree(0, 3, "A0-3", "B0-3", 185.01m, 0.01m)],
            Unchecked = "A1-2",
            Limitations = [new(NothingToCompareWith, "A1-2")],
            Coverage = Partial, Differences = NoneFound, AgreesWithoutReservation = false,
            Consistency = PossibleAt(0m, 50m, 110.006m, 185.006m),
            ConsistencyWithAssumed = Impossible(new Conflict("A1-2", "A0-3")),
            Why = "The established labels stay consistent. The assumption is reported separately, with low confidence.",
        },
        new("61b", "An assumed subtotal that does not fit")
        {
            Points = Base,
            Labels = [.. BaseLabels, B(0, 2, "110.51").Assumed()],
            Comparisons =
            [
                TooLarge(0, 2, "A0-1 A1-2", "B0-2", 110.01m, 110.51m, 0.50m, 0.015m) with
                {
                    Confidence = RelationshipConfidence.Low, Blockers = AdjustmentBlockers.AssumedExtent,
                },
                Agree(0, 4, FourLots, "B0-4", 225.01m, 0.025m),
            ],
            Coverage = Full, Differences = Found, ReliesOnAssumedExtents = true, AgreesWithoutReservation = false,
            Consistency = PossibleAt(0m, 50m, 110.006m, 185.006m, 225.006m),
            ConsistencyWithAssumed = Impossible(new Conflict("B0-2", "A0-1 A1-2")),
            OpenQuestion = "The current rules give High with low confidence. A wrong assumption explains the difference " +
                "at least as well as a wrong label, so should this be a Warning instead?",
            Why = "The established labels agree. The difference exists only if the assumption is right.",
        },

        new("62", "Two separate groups that are each impossible")
        {
            Points = At(0, 10, 20, 30, 40, 60, 80, 95),
            Labels =
            [
                A(0, 1, "10.01"), A(1, 2, "10.03"), A(2, 3, "10.00"), A(0, 2, "20.0"), A(0, 3, "29.96"),
                A(4, 5, "20.02"), A(5, 6, "20.02"), A(6, 7, "15.00"), A(4, 6, "40.0"), A(4, 7, "54.96"),
            ],
            Comparisons =
            [
                Rounding(0, 2, "A0-1 A1-2", "A0-2", 20.04m, 20.0m, 0.04m, 0.06m),
                Rounding(0, 3, "A0-2 A2-3", "A0-3", 30.00m, 29.96m, 0.04m, 0.06m) with { Choice = Choice.OrEquivalent },
                Rounding(4, 6, "A4-5 A5-6", "A4-6", 40.04m, 40.0m, 0.04m, 0.06m),
                Rounding(4, 7, "A4-6 A6-7", "A4-7", 55.00m, 54.96m, 0.04m, 0.06m) with { Choice = Choice.OrEquivalent },
            ],
            Limitations = [new(StretchNotDimensioned, "", (3, 4))],
            Coverage = Partial, Differences = Found, AgreesWithoutReservation = false,
            Issues = 2,
            Consistency = Impossible(
                new Conflict("A0-1 A1-2 A2-3", "A0-3"),
                new Conflict("A4-5 A5-6 A6-7", "A4-7")),
            Why = "Finding one impossible group must not hide the other.",
        },

        // 63: on the boundary. See also 40a, 40b and 51.
        new("63a", "Possible only if midpoints round to even")
        {
            Points = At(0, 10.005, 20.03, 30.035),
            Labels = [.. Lots("10.00", "10.02", "10.00"), A(0, 2, "20.03"), A(0, 3, "30.04")],
            Comparisons =
            [
                Rounding(0, 2, "A0-1 A1-2", "A0-2", 20.02m, 20.03m, 0.01m, 0.015m),
                Rounding(0, 3, "A0-2 A2-3", "A0-3", 30.03m, 30.04m, 0.01m, 0.015m) with { Choice = Choice.OrEquivalent },
            ],
            Coverage = Full, Differences = Found, AgreesWithoutReservation = false,
            Consistency = new ExpectedConsistency(LineConsistency.MidpointDependent)
            {
                Witness = [0m, 10.005m, 20.03m, 30.035m], Conflicts = [new("A0-3", "A0-1 A1-2 A2-3")],
                PossibleIfHalfToEven = true,
            },
            Why = "Every label is right if midpoints round to even. If they always round up, or always down, it is impossible.",
        },
        new("63b", "At the limit, but impossible because of the order")
        {
            Points = At(0, 10, 70),
            Labels = [A(0, 2, "60.00"), A(1, 2, "60.01"), B(0, 2, "60.00"), B(1, 2, "60.01")],
            Comparisons =
            [
                Agree(0, 2, "A0-2", "B0-2", 60.00m, 0.01m),
                Agree(1, 2, "A1-2", "B1-2", 60.01m, 0.01m),
            ],
            Coverage = Full, Differences = NoneFound, AgreesWithoutReservation = false,
            Consistency = Impossible(new Conflict("A1-2", "A0-2")),
            Why = "The part is at least 60.005 and the whole at most 60.005, but the whole must be longer. No midpoint rule helps.",
        },

        // 64: which comparisons are listed changes the severities, but not the facts.
        new("64a", "Equivalent lists: Warnings, or a High")
        {
            Points = At(0, 10, 20, 30),
            Labels = [.. Lots("10.01", "10.03", "10.00"), A(0, 2, "20.0"), A(0, 3, "29.96")],
            Comparisons =
            [
                Rounding(0, 2, "A0-1 A1-2", "A0-2", 20.04m, 20.0m, 0.04m, 0.06m),
                Rounding(0, 3, "A0-2 A2-3", "A0-3", 30.00m, 29.96m, 0.04m, 0.06m) with { Choice = Choice.OrEquivalent },
            ],
            EquivalentList =
            [
                Rounding(0, 2, "A0-1 A1-2", "A0-2", 20.04m, 20.0m, 0.04m, 0.06m),
                TooLarge(0, 3, "A0-1 A1-2 A2-3", "A0-3", 30.04m, 29.96m, 0.08m, 0.02m),
            ],
            Coverage = Full, Differences = Found, AgreesWithoutReservation = false,
            Consistency = Impossible(new Conflict("A0-1 A1-2 A2-3", "A0-3")),
            Why = "The coarse subtotal hides how large the difference is. The line is impossible whichever list is shown.",
        },
        new("64b", "Equivalent lists: two Warnings, or a Warning and an agreement")
        {
            Points = At(0, 10, 20, 30),
            Labels = [.. Lots("10.01", "10.03", "10.00"), A(0, 2, "20.0"), A(0, 3, "30.04")],
            Comparisons =
            [
                Rounding(0, 2, "A0-1 A1-2", "A0-2", 20.04m, 20.0m, 0.04m, 0.06m),
                Rounding(0, 3, "A0-2 A2-3", "A0-3", 30.00m, 30.04m, 0.04m, 0.06m) with { Choice = Choice.OrEquivalent },
            ],
            EquivalentList =
            [
                Rounding(0, 2, "A0-1 A1-2", "A0-2", 20.04m, 20.0m, 0.04m, 0.06m),
                Agree(0, 3, "A0-1 A1-2 A2-3", "A0-3", 30.04m, 0.02m),
            ],
            Coverage = Full, Differences = Found, AgreesWithoutReservation = false,
            Consistency = PossibleAt(0m, 10.01m, 20.04m, 30.04m),
            Why = "Almost the same labels as 64a, but possible. The difference in 0-2 shows in either list.",
        },

        new("65", "Five labels on one extent")
        {
            Points = Single,
            Labels =
            [
                A(0, 1, "60.01"), A(0, 1, "60.01", "A0-1b"), A(0, 1, "60.0", "A0-1c"),
                B(0, 1, "60.01"), B(0, 1, "60.02", "B0-1b"),
            ],
            Comparisons =
            [
                Contradiction(0, 1, ["A0-1", "A0-1b", "A0-1c", "B0-1", "B0-1b"],
                    [60.01m, 60.01m, 60.0m, 60.01m, 60.02m], 0.01m, 0.01m, MidpointUncertain) with
                {
                    DecidingPair = "A0-1 B0-1b",
                },
            ],
            Duplicates = "A0-1 A0-1b",
            Coverage = Full, Differences = Found, AgreesWithoutReservation = false,
            Issues = 1,
            Why = "One finding that names all five. 60.0 and 60.02 are further apart, but 60.01 and 60.02 are the more serious pair.",
        },

        Case6 with
        {
            Id = "66", Title = "A subtotal used in two comparisons, supplied three times",
            Labels = [.. Case6.Labels, B(0, 2, "110.01"), B(0, 2, "110.01")],
            RepeatedSources = "B0-2",
            SameResultAs = "6",
            Why = "Repeated evidence adds no comparison, no coverage and no confidence.",
        },
    ];
}
