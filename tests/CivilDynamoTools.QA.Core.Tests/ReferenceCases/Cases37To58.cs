using CivilDynamoTools.QA.Core.Results;
using static CivilDynamoTools.QA.Core.Results.ArithmeticOutcome;
using static CivilDynamoTools.QA.Core.Results.CoverageLimitationKind;
using static CivilDynamoTools.QA.Core.Results.DifferenceStatus;
using static CivilDynamoTools.QA.Core.Results.EvaluationCoverage;
using static CivilDynamoTools.QA.Core.Tests.ReferenceCases.Notation;

namespace CivilDynamoTools.QA.Core.Tests.ReferenceCases;

internal static partial class Cases
{
    private const string TwelveLots = "A0-1 A1-2 A2-3 A3-4 A4-5 A5-6 A6-7 A7-8 A8-9 A9-10 A10-11 A11-12";

    private static readonly (int, double)[] TwelveStations = At(
        0, 50.11, 101.33, 153.66, 207.10, 261.65, 317.31, 374.08, 431.96, 490.95, 551.05, 612.26, 674.58);

    // Total 674.58.
    private static readonly CaseLabel[] TwelveDifferentLots = Lots(
        "50.11", "51.22", "52.33", "53.44", "54.55", "55.66", "56.77", "57.88", "58.99", "60.10", "61.21", "62.32");

    private static readonly ReferenceCase[] LongLinesAndLimits =
    [
        new("37", "Long line, 0.03 off")
        {
            Points = TwelveStations,
            Labels = [.. TwelveDifferentLots, B(0, 12, "674.61")],
            Comparisons = [Rounding(0, 12, TwelveLots, "B0-12", 674.58m, 674.61m, 0.03m, 0.065m)],
            Coverage = Full, Differences = Found, AgreesWithoutReservation = false,
            Why = "Compatible with rounding.",
        },
        new("38", "Long line, 0.05 off")
        {
            Points = TwelveStations,
            Labels = [.. TwelveDifferentLots, B(0, 12, "674.63")],
            Comparisons = [Rounding(0, 12, TwelveLots, "B0-12", 674.58m, 674.63m, 0.05m, 0.065m)],
            Coverage = Full, Differences = Found, AgreesWithoutReservation = false,
            Why = "Unusual, but not impossible. The size and limit are shown.",
        },
        new("39", "Twelve correct labels, 0.06 off")
        {
            Points = At(0, 33.3349, 66.6698, 100.0047, 133.3396, 166.6745, 200.0094, 233.3443, 266.6792, 300.0141,
                333.3490, 366.6839, 400.0188),
            Labels =
            [
                .. Lots("33.33", "33.33", "33.33", "33.33", "33.33", "33.33", "33.33", "33.33", "33.33", "33.33", "33.33", "33.33"),
                B(0, 12, "400.02"),
            ],
            Comparisons = [Rounding(0, 12, TwelveLots, "B0-12", 399.96m, 400.02m, 0.06m, 0.065m)],
            Coverage = Full, Differences = Found, AgreesWithoutReservation = false,
            Why = "Every label is right.",
        },
        new("40a", "Typed overall exactly at the limit")
        {
            Points = Thirds,
            Labels = [.. Lots("33.33", "33.33", "33.33"), B(0, 3, "100.01")],
            Comparisons = [Midpoint(0, 3, "A0-1 A1-2 A2-3", "B0-3", 99.99m, 100.01m, 0.02m, 0.02m)],
            Coverage = Full, Differences = Found, AgreesWithoutReservation = false,
            Consistency = new ExpectedConsistency(LineConsistency.MidpointDependent)
            {
                Witness = [0m, 33.335m, 66.670m, 100.005m], Conflicts = [new("B0-3", "A0-1 A1-2 A2-3")],
            },
            Why = "Exactly at the limit.",
        },
        new("40b", "Correct labels exactly at the limit")
        {
            Points = At(0, 33.335, 66.67, 100.005),
            Labels = [.. Lots("33.34", "33.34", "33.34"), B(0, 3, "100.00")],
            Comparisons = [Midpoint(0, 3, "A0-1 A1-2 A2-3", "B0-3", 100.02m, 100.00m, 0.02m, 0.02m)],
            Coverage = Full, Differences = Found, AgreesWithoutReservation = false,
            Consistency = new ExpectedConsistency(LineConsistency.MidpointDependent)
            {
                Witness = [0m, 33.335m, 66.670m, 100.005m], Conflicts = [new("A0-1 A1-2 A2-3", "B0-3")],
                PossibleIfHalfToEven = true,
            },
            Why = "Every label is right if midpoints round to even.",
        },
    ];

    private static readonly ReferenceCase[] StructureAndEvidence =
    [
        new("41a", "Starts that do not lead to each other")
        {
            Points = At(0, 50, 100, 150, 200),
            Labels =
            [
                A(0, 2, "100.00"), A(1, 2, "50.00"), A(2, 4, "100.00"),
                B(0, 3, "150.01"), B(1, 3, "100.00"), B(3, 4, "50.00"),
            ],
            Comparisons =
            [
                Agree(1, 4, "A1-2 A2-4", "B1-3 B3-4", 150.00m, 0.02m),
                Rounding(0, 4, "A0-2 A2-4", "B0-3 B3-4", 200.00m, 200.01m, 0.01m, 0.02m),
            ],
            Coverage = Full, Differences = Found, AgreesWithoutReservation = false,
            Why = "The original counterexample. P0 and P1 do not lead to each other, so both must be used. " +
                "The first version of the algorithm compared only from P1 and found nothing.",
        },
        new("41b", "Case 41a on one side")
        {
            Points = At(0, 50, 100, 150, 200),
            Labels =
            [
                A(0, 2, "100.00"), A(1, 2, "50.00"), A(2, 4, "100.00"),
                A(0, 3, "150.01"), A(1, 3, "100.00"), A(3, 4, "50.00"),
            ],
            Comparisons =
            [
                Agree(1, 4, "A1-2 A2-4", "A1-3 A3-4", 150.00m, 0.02m),
                Rounding(0, 4, "A0-2 A2-4", "A0-3 A3-4", 200.00m, 200.01m, 0.01m, 0.02m),
            ],
            Coverage = Full, Differences = Found, AgreesWithoutReservation = false,
            Why = "Both starts must also be found within one side.",
        },
        new("41c", "Case 41a with unknown sides")
        {
            Points = At(0, 50, 100, 150, 200),
            Labels =
            [
                U(0, 2, "100.00"), U(1, 2, "50.00"), U(2, 4, "100.00"),
                U(0, 3, "150.01"), U(1, 3, "100.00"), U(3, 4, "50.00"),
            ],
            Comparisons =
            [
                Agree(1, 4, "U1-2 U2-4", "U1-3 U3-4", 150.00m, 0.02m) with
                {
                    Mixed = true, Blockers = AdjustmentBlockers.UnknownSide,
                },
                Rounding(0, 4, "U0-2 U2-4", "U0-3 U3-4", 200.00m, 200.01m, 0.01m, 0.02m) with
                {
                    Mixed = true, Blockers = AdjustmentBlockers.UnknownSide,
                },
            ],
            Coverage = Full, Differences = Found, AgreesWithoutReservation = false,
            Why = "Both starts must also be found across sides.",
        },
        new("42", "Contradiction where neither value fits")
        {
            Points = Base,
            Labels = [.. Lots("50.00", "60.01", "75.00", "40.00"), A(1, 2, "60.02", "A1-2b"), B(0, 4, "230.00")],
            Comparisons = [Contradiction(1, 2, ["A1-2", "A1-2b"], [60.01m, 60.02m], 0.01m, 0.01m, MidpointUncertain)],
            Unresolved = [new(0, 4, [FourLots, "B0-4"], "A1-2 A1-2b")],
            Limitations = [new(UnresolvedComparison, "A1-2 A1-2b", (0, 4))],
            Coverage = Partial, Differences = Found, AgreesWithoutReservation = false,
            Why = "It would fail with either value (225.01 or 225.02). The current rules do not claim that yet.",
        },
        new("43a", "Two groups with a gap between them")
        {
            Points = At(0, 50, 110.006, 150, 225, 265),
            Labels =
            [
                A(0, 1, "50.00"), A(1, 2, "60.01"), A(3, 4, "75.00"), A(4, 5, "40.00"),
                B(0, 2, "110.01"), B(3, 5, "115.01"),
            ],
            Comparisons =
            [
                Agree(0, 2, "A0-1 A1-2", "B0-2", 110.01m, 0.015m),
                Rounding(3, 5, "A3-4 A4-5", "B3-5", 115.00m, 115.01m, 0.01m, 0.015m),
            ],
            Limitations = [new(StretchNotDimensioned, "", (2, 3))],
            Coverage = Partial, Differences = Found, AgreesWithoutReservation = false,
            Why = "Separate groups are checked separately.",
        },
        new("43b", "Two overlapping groups without a shared point")
        {
            Points = At(0, 50, 100, 150),
            Labels = [A(0, 2, "100.00"), A(1, 3, "100.00"), B(0, 2, "100.01"), B(1, 3, "100.00")],
            Comparisons =
            [
                Contradiction(0, 2, ["A0-2", "B0-2"], [100.00m, 100.01m], 0.01m, 0.01m, MidpointUncertain),
                Agree(1, 3, "A1-3", "B1-3", 100.00m, 0.01m),
            ],
            Coverage = Full, Differences = Found, AgreesWithoutReservation = false,
            Why = "Groups can overlap physically and still be unconnected.",
        },
        new("44a", "Equal labels, errors that cancel")
        {
            Points = At(0, 50.004, 100.000, 150.001),
            Labels = [.. Lots("50.00", "50.00", "50.00"), B(0, 3, "150.00")],
            Comparisons = [Agree(0, 3, "A0-1 A1-2 A2-3", "B0-3", 150.00m, 0.02m)],
            Coverage = Full, Differences = NoneFound, AgreesWithoutReservation = true,
            Consistency = PossibleAt(0m, 50.004m, 100.000m, 150.001m),
            Why = "Equal displays, with errors of -0.004, +0.004 and -0.001.",
        },
        new("44b", "Equal labels, errors that add up")
        {
            Points = At(0, 50.004, 100.008, 150.012),
            Labels = [.. Lots("50.00", "50.00", "50.00"), B(0, 3, "150.01")],
            Comparisons = [Rounding(0, 3, "A0-1 A1-2 A2-3", "B0-3", 150.00m, 150.01m, 0.01m, 0.02m)],
            Coverage = Full, Differences = Found, AgreesWithoutReservation = false,
            Why = "The same lot labels as 44a. Equal labels say nothing about how the errors are distributed.",
        },
        new("45a", "Unknown side in a chain")
        {
            Points = Base,
            Labels = [A(0, 1, "50.00"), U(1, 2, "60.01"), A(2, 3, "75.00"), A(3, 4, "40.00"), B(0, 4, "225.01")],
            Comparisons =
            [
                Agree(0, 4, "A0-1 U1-2 A2-3 A3-4", "B0-4", 225.01m, 0.025m) with
                {
                    Mixed = true, Blockers = AdjustmentBlockers.UnknownSide,
                },
            ],
            Coverage = Full, Differences = NoneFound, AgreesWithoutReservation = true,
            Consistency = PossibleAt(0m, 50m, 110.006m, 185.006m, 225.006m),
            Why = "Allowed in a chain only as mixed.",
        },
        new("45b", "Unknown side, single label")
        {
            Points = Single,
            Labels = [A(0, 1, "60.01"), U(0, 1, "60.01")],
            Comparisons = [Agree(0, 1, "A0-1", "U0-1", 60.01m, 0.01m) with { Blockers = AdjustmentBlockers.UnknownSide }],
            Coverage = Full, Differences = NoneFound, AgreesWithoutReservation = true,
            Consistency = PossibleAt(0m, 60.01m),
            Why = "An individual comparison needs no side. It is not called a duplicate or an opposite side.",
        },
        new("45c", "Unknown side and assumed extent")
        {
            Points = Base,
            Labels =
            [
                A(0, 1, "50.00"), U(1, 2, "60.01"), A(2, 3, "75.00").Assumed(), A(3, 4, "40.00"), B(0, 4, "225.01"),
            ],
            Unchecked = "A0-1 U1-2 A2-3 A3-4 B0-4",
            Limitations = [new(MixedNeedsEstablishedExtents, "A0-1 U1-2 A2-3 A3-4 B0-4", (0, 4))],
            Coverage = None, Differences = NotTested, AgreesWithoutReservation = false,
            Why = "The two restrictions combine.",
        },
        new("45d", "Unknown side of the overall")
        {
            Points = Base,
            Labels = [.. Lots("50.00", "60.01", "75.00", "40.00"), U(0, 4, "225.01")],
            Comparisons =
            [
                Agree(0, 4, FourLots, "U0-4", 225.01m, 0.025m) with { Blockers = AdjustmentBlockers.UnknownSide },
            ],
            Coverage = Full, Differences = NoneFound, AgreesWithoutReservation = true,
            Consistency = PossibleAt(0m, 50m, 110.006m, 185.006m, 225.006m),
            Why = "One dimension against a complete side is not mixed.",
        },
        new("46", "Agreement that relies on an assumed extent")
        {
            Points = Base,
            Labels = [.. Lots("50.00", "60.01", "75.00", "40.00"), B(0, 4, "225.01").Assumed()],
            Comparisons =
            [
                Agree(0, 4, FourLots, "B0-4", 225.01m, 0.025m) with
                {
                    Confidence = RelationshipConfidence.Low, Blockers = AdjustmentBlockers.AssumedExtent,
                },
            ],
            Limitations = [new(AssumedExtent, "B0-4")],
            Coverage = Partial, Differences = NoneFound, ReliesOnAssumedExtents = true, AgreesWithoutReservation = false,
            Why = "A numerical match does not prove the relationship.",
        },
        new("47a", "One label supplied twice, alone")
        {
            Points = Single,
            Labels = [A(0, 1, "100.00"), A(0, 1, "100.00")],
            RepeatedSources = "A0-1",
            Unchecked = "A0-1",
            Limitations = [new(NothingToCompareWith, "A0-1")],
            Coverage = None, Differences = NotTested, AgreesWithoutReservation = false,
            Why = "A label cannot confirm itself.",
        },
        new("47b", "One lot supplied twice")
        {
            Points = Base,
            Labels = [.. BaseLabels, A(1, 2, "60.01")],
            RepeatedSources = "A1-2",
            Comparisons = [Agree(0, 4, FourLots, "B0-4", 225.01m, 0.025m)],
            Coverage = Full, Differences = NoneFound, AgreesWithoutReservation = true,
            Consistency = PossibleAt(0m, 50m, 110.006m, 185.006m, 225.006m),
            Why = "Counting it twice would give 285.02.",
        },
        new("47c", "One lot supplied with two values")
        {
            Points = Base,
            Labels = [.. BaseLabels, A(1, 2, "60.10")],
            ConflictingSources = "A1-2",
            Unchecked = "A0-1 A2-3 A3-4 B0-4",
            Limitations = [new(ConflictingRecords, "A1-2")],
            Coverage = None, Differences = NotTested, AgreesWithoutReservation = false,
            Why = "One label cannot display two values.",
        },
        new("48", "Three different values")
        {
            Points = Base,
            Labels = [.. BaseLabels, A(1, 2, "60.02", "A1-2b"), B(1, 2, "60.03")],
            Comparisons =
            [
                Contradiction(1, 2, ["A1-2", "A1-2b", "B1-2"], [60.01m, 60.02m, 60.03m], 0.02m, 0.01m, NotExplainedByRounding) with
                {
                    DecidingPair = "A1-2 B1-2",
                },
            ],
            Unresolved = [new(0, 4, [FourLots, "B0-4"], "A1-2 A1-2b")],
            Limitations = [new(UnresolvedComparison, "A1-2 A1-2b", (0, 4))],
            Coverage = Partial, Differences = Found, AgreesWithoutReservation = false,
            Why = "One group, not three pairs.",
        },
        new("49", "Two mixed routes with different totals")
        {
            Points = Base,
            Labels =
            [
                A(0, 1, "50.00"), A(1, 2, "60.01"), A(3, 4, "40.00"),
                B(2, 3, "75.00"), B(1, 3, "135.10"), B(0, 4, "225.01"),
            ],
            Comparisons =
            [
                TooLarge(1, 3, "A1-2 B2-3", "B1-3", 135.01m, 135.10m, 0.09m, 0.015m) with { Mixed = true },
                TooLarge(0, 4, "A0-1 B1-3 A3-4", "B0-4", 225.10m, 225.01m, 0.09m, 0.02m) with
                {
                    Mixed = true, Choice = Choice.OrEquivalent,
                },
            ],
            Coverage = Full, Differences = Found, AgreesWithoutReservation = false,
            Issues = 1, SuggestedReview = "B1-3",
            EquivalentList =
            [
                TooLarge(1, 3, "A1-2 B2-3", "B1-3", 135.01m, 135.10m, 0.09m, 0.015m) with { Mixed = true },
                Agree(0, 4, "A0-1 A1-2 B2-3 A3-4", "B0-4", 225.01m, 0.025m) with { Mixed = true },
            ],
            Consistency = Impossible(new Conflict("B1-3", "A1-2 B2-3")),
            Why = "Another route gives exactly 225.01. It must not hide the error.",
        },
        new("50a", "One wrong subtotal")
        {
            Points = Base,
            Labels = [.. BaseLabels, B(0, 2, "110.11"), B(2, 4, "115.00")],
            Comparisons =
            [
                TooLarge(0, 2, "A0-1 A1-2", "B0-2", 110.01m, 110.11m, 0.10m, 0.015m),
                Agree(2, 4, "A2-3 A3-4", "B2-4", 115.00m, 0.015m),
                TooLarge(0, 4, "B0-2 B2-4", "B0-4", 225.11m, 225.01m, 0.10m, 0.015m),
            ],
            Coverage = Full, Differences = Found, AgreesWithoutReservation = false,
            Issues = 1, SuggestedReview = "B0-2",
            Consistency = Impossible(new Conflict("B0-2", "A0-1 A1-2")),
            Why = "One label, two failures.",
        },
        new("50b", "Two errors that share a subtotal")
        {
            Points = Base,
            Labels =
            [
                .. Lots("50.10", "60.01", "75.00", "40.00"),
                B(0, 2, "110.01"), B(2, 4, "115.00"), B(0, 4, "225.51"),
            ],
            Comparisons =
            [
                TooLarge(0, 2, "A0-1 A1-2", "B0-2", 110.11m, 110.01m, 0.10m, 0.015m),
                Agree(2, 4, "A2-3 A3-4", "B2-4", 115.00m, 0.015m),
                TooLarge(0, 4, "B0-2 B2-4", "B0-4", 225.01m, 225.51m, 0.50m, 0.015m),
            ],
            Coverage = Full, Differences = Found, AgreesWithoutReservation = false,
            Issues = 1, SuggestedReview = "",
            Why = "Looks like 50a, but one correction cannot fix both.",
        },
        new("51", "Two roundings that exclude each other")
        {
            Points = At(0, 25, 50, 100),
            Labels = [A(0, 2, "50.00"), A(2, 3, "50.00"), B(0, 1, "24.99"), B(1, 2, "25.00"), B(0, 3, "100.01")],
            Comparisons =
            [
                Rounding(0, 2, "A0-2", "B0-1 B1-2", 50.00m, 49.99m, 0.01m, 0.015m),
                Rounding(0, 3, "A0-2 A2-3", "B0-3", 100.00m, 100.01m, 0.01m, 0.015m),
            ],
            Coverage = Full, Differences = Found, AgreesWithoutReservation = false,
            Consistency = new ExpectedConsistency(LineConsistency.MidpointDependent)
            {
                Witness = [0m, 24.995m, 50.000m, 100.005m], Conflicts = [new("B0-3", "B0-1 B1-2 A2-3")],
            },
            Why = "The lots need the first 50 ft to be shorter than 50.000. The overall needs it to be longer.",
        },
        new("52", "Only a mixed comparison finds the error")
        {
            Points = Base,
            Labels = [A(0, 4, "225.01"), A(0, 2, "110.01"), A(2, 4, "115.00"), A(3, 4, "40.00"), B(0, 3, "185.10")],
            Comparisons =
            [
                Agree(0, 4, "A0-2 A2-4", "A0-4", 225.01m, 0.015m),
                TooLarge(0, 4, "A0-4", "B0-3 A3-4", 225.01m, 225.10m, 0.09m, 0.015m) with
                {
                    Mixed = true, Choice = Choice.OrEquivalent,
                },
            ],
            Coverage = Full, Differences = Found, AgreesWithoutReservation = false,
            Consistency = Impossible(new Conflict("B0-3 A3-4", "A0-4")),
            Why = "A is complete, but only a mixed comparison checks B 0-3.",
        },
        new("53", "Needs subtraction")
        {
            Points = BaseToP3,
            Labels = [A(0, 2, "110.01"), A(0, 3, "185.01"), B(1, 2, "60.01"), B(1, 3, "135.01")],
            Unchecked = "A0-2 A0-3 B1-2 B1-3",
            Limitations = [new(NeedsSubtraction, "A0-2 A0-3 B1-2 B1-3")],
            Coverage = None, Differences = NotTested, AgreesWithoutReservation = false,
            Consistency = PossibleAt(0m, 50m, 110.006m, 185.006m),
            Why = "Can be checked only by subtracting, which is deferred.",
        },
        new("54", "Two complete sides with different overalls")
        {
            Points = Base,
            Labels =
            [
                .. Lots("50.00", "60.01", "75.00", "40.00"), A(0, 4, "225.01"),
                B(0, 1, "50.00"), B(1, 2, "60.01"), B(2, 3, "75.00"), B(3, 4, "40.00"), B(0, 4, "225.02"),
            ],
            Comparisons =
            [
                Agree(0, 1, "A0-1", "B0-1", 50.00m, 0.01m),
                Agree(1, 2, "A1-2", "B1-2", 60.01m, 0.01m),
                Agree(2, 3, "A2-3", "B2-3", 75.00m, 0.01m),
                Agree(3, 4, "A3-4", "B3-4", 40.00m, 0.01m),
                Contradiction(0, 4, ["A0-4", "B0-4"], [225.01m, 225.02m], 0.01m, 0.01m, MidpointUncertain),
                Agree(0, 4, FourLots, "A0-4", 225.01m, 0.025m),
                Rounding(0, 4, "B0-1 B1-2 B2-3 B3-4", "B0-4", 225.01m, 225.02m, 0.01m, 0.025m),
            ],
            Coverage = Full, Differences = Found, AgreesWithoutReservation = false,
            Issues = 1, SuggestedReview = "B0-4",
            Why = "The contradiction must appear as High, not only as a Warning.",
        },
        new("55a", "Equal values, different precision, in a chain")
        {
            Points = BaseToP2,
            Labels = [A(0, 1, "50.0"), A(0, 1, "50.00", "A0-1b"), A(1, 2, "60.01"), B(0, 2, "110.05")],
            Comparisons =
            [
                Agree(0, 1, "A0-1", "A0-1b", 50.00m, 0.055m) with { Severity = Severity.Informational },
                TooLarge(0, 2, "A0-1b A1-2", "B0-2", 110.01m, 110.05m, 0.04m, 0.015m),
            ],
            Coverage = Full, Differences = Found, AgreesWithoutReservation = false,
            Consistency = Impossible(new Conflict("B0-2", "A0-1b A1-2")),
            Why = "Counted once, with the finest precision. With 50.0 the limit would be 0.06, and this would be a Warning.",
        },
        new("55b", "Different values and precision, in a chain")
        {
            Points = BaseToP2,
            Labels = [A(0, 1, "50.0"), A(0, 1, "50.01", "A0-1b"), A(1, 2, "60.01"), B(0, 2, "110.02")],
            Comparisons = [Rounding(0, 1, "A0-1", "A0-1b", 50.0m, 50.01m, 0.01m, 0.055m)],
            Unresolved = [new(0, 2, ["A0-1 A1-2", "B0-2"], "A0-1 A0-1b")],
            Limitations = [new(UnresolvedComparison, "A0-1 A0-1b", (0, 2))],
            Coverage = Partial, Differences = Found, AgreesWithoutReservation = false,
            Why = "50.01 would give exactly 110.02. Choosing it for that reason is not allowed.",
        },
        new("56", "Three small steps in one direction")
        {
            Points = At(0, 10, 20, 30, 40),
            Labels =
            [
                .. Lots("10.00", "10.00", "10.00", "10.00"), A(0, 2, "20.01"), A(0, 3, "30.02"), A(0, 4, "40.03"),
            ],
            Comparisons =
            [
                Rounding(0, 2, "A0-1 A1-2", "A0-2", 20.00m, 20.01m, 0.01m, 0.015m),
                Rounding(0, 3, "A0-2 A2-3", "A0-3", 30.01m, 30.02m, 0.01m, 0.015m) with { Choice = Choice.OrEquivalent },
                Rounding(0, 4, "A0-3 A3-4", "A0-4", 40.02m, 40.03m, 0.01m, 0.015m) with { Choice = Choice.OrEquivalent },
            ],
            Coverage = Full, Differences = Found, AgreesWithoutReservation = false,
            Issues = 1,
            Consistency = Impossible(new Conflict("A0-4", FourLots)),
            Why = "Each step is compatible with rounding. All of them together are not: the four lots against 40.03 " +
                "differ by 0.03, above the limit of 0.025. That comparison follows from the three listed, so it is not shown.",
        },
        new("57", "Assumed label against an established one")
        {
            Points = Base,
            Labels = [.. BaseLabels, A(1, 2, "60.02", "A1-2b").Assumed()],
            Comparisons =
            [
                Midpoint(1, 2, "A1-2", "A1-2b", 60.01m, 60.02m, 0.01m, 0.01m) with
                {
                    Confidence = RelationshipConfidence.Low, Blockers = AdjustmentBlockers.AssumedExtent,
                },
                Agree(0, 4, FourLots, "B0-4", 225.01m, 0.025m),
            ],
            Coverage = Full, Differences = Found, ReliesOnAssumedExtents = true, AgreesWithoutReservation = false,
            Consistency = PossibleAt(0m, 50m, 110.006m, 185.006m, 225.006m),
            Why = "An assumed label does not dispute an established one, and the contradiction rule does not apply to it.",
        },
        new("58", "Agreeing pairs that hide a subtraction error")
        {
            Points = BaseToP3,
            Labels =
            [
                A(0, 2, "110.01"), A(0, 3, "190.01"), A(1, 2, "60.01"), A(1, 3, "135.01"),
                B(0, 2, "110.01"), B(0, 3, "190.01"), B(1, 2, "60.01"), B(1, 3, "135.01"),
            ],
            Comparisons =
            [
                Agree(0, 2, "A0-2", "B0-2", 110.01m, 0.01m),
                Agree(0, 3, "A0-3", "B0-3", 190.01m, 0.01m),
                Agree(1, 2, "A1-2", "B1-2", 60.01m, 0.01m),
                Agree(1, 3, "A1-3", "B1-3", 135.01m, 0.01m),
            ],
            Limitations = [new(NeedsSubtraction, "A0-2 A0-3 A1-2 A1-3 B0-2 B0-3 B1-2 B1-3")],
            Coverage = Partial, Differences = NoneFound, AgreesWithoutReservation = false,
            Consistency = Impossible(new Conflict("A0-3 A1-2", "A0-2 A1-3")),
            Why = "110.01 + 135.01 - 60.01 = 185.01, not 190.01. Agreeing pairs must not become a pass.",
        },
    ];

    /// <summary>All cases, in the order of the document.</summary>
    public static IReadOnlyList<ReferenceCase> All =>
    [
        .. WholeAndParts, .. OppositeAndMixed, .. DuplicatesAndPrecision, .. GapsAndUnknowns, .. GeometryAndOrder,
        .. LongLinesAndLimits, .. StructureAndEvidence, .. ConsistencyAndRepetition, .. UnitsAndAssumptions,
        .. DisputesAndAssumptions, .. IssuesAndUnusedLabels,
    ];
}
