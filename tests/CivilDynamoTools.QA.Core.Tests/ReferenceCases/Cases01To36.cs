using CivilDynamoTools.QA.Core.Lines;
using CivilDynamoTools.QA.Core.Results;
using static CivilDynamoTools.QA.Core.Results.ArithmeticOutcome;
using static CivilDynamoTools.QA.Core.Results.CoverageLimitationKind;
using static CivilDynamoTools.QA.Core.Results.DifferenceStatus;
using static CivilDynamoTools.QA.Core.Results.EvaluationCoverage;
using static CivilDynamoTools.QA.Core.Tests.ReferenceCases.Notation;

namespace CivilDynamoTools.QA.Core.Tests.ReferenceCases;

internal static partial class Cases
{
    // Layouts and the base line, as named in the document.
    private static (int, double)[] Base => At(0, 50, 110.006, 185.006, 225.006);
    private static (int, double)[] BaseToP3 => At(0, 50, 110.006, 185.006);
    private static (int, double)[] BaseToP2 => At(0, 50, 110.006);
    private static (int, double)[] Thirds => At(0, 33.3349, 66.6698, 100.0047);
    private static (int, double)[] TwoSides => At(0, 50, 80, 110.006, 185.006, 225.006);
    private static (int, double)[] Single => At(0, 100);

    private static CaseLabel[] BaseLabels => [.. Lots("50.00", "60.01", "75.00", "40.00"), B(0, 4, "225.01")];
    private const string FourLots = "A0-1 A1-2 A2-3 A3-4";

    private static readonly ReferenceCase Case3 = new("3", "One lot off by 0.01")
    {
        Points = Base,
        Labels = [.. Lots("50.00", "60.01", "75.01", "40.00"), B(0, 4, "225.01")],
        Comparisons = [Rounding(0, 4, FourLots, "B0-4", 225.02m, 225.01m, 0.01m, 0.025m)],
        Coverage = Full, Differences = Found, AgreesWithoutReservation = false,
        Why = "A typing error that looks like rounding.",
    };

    private static readonly ReferenceCase Case4 = new("4", "Clear override error")
    {
        Points = Base,
        Labels = [.. Lots("50.00", "60.01", "75.01", "45.00"), B(0, 4, "225.01")],
        Comparisons = [TooLarge(0, 4, FourLots, "B0-4", 230.02m, 225.01m, 5.01m, 0.025m)],
        Coverage = Full, Differences = Found, AgreesWithoutReservation = false,
        Consistency = Impossible(new Conflict(FourLots, "B0-4")),
        Why = "A clear override error.",
    };

    private static readonly ReferenceCase Case6 = new("6", "Subtotals between lots and overall")
    {
        Points = Base,
        Labels = [.. BaseLabels, B(0, 2, "110.01"), B(2, 4, "115.00")],
        Comparisons =
        [
            Agree(0, 2, "A0-1 A1-2", "B0-2", 110.01m, 0.015m),
            Agree(2, 4, "A2-3 A3-4", "B2-4", 115.00m, 0.015m),
            Agree(0, 4, "B0-2 B2-4", "B0-4", 225.01m, 0.015m),
        ],
        Coverage = Full, Differences = NoneFound, AgreesWithoutReservation = true,
        Consistency = PossibleAt(0m, 50m, 110.006m, 185.006m, 225.006m),
        Why = "Subtotals sit between lots and overall.",
    };

    private static readonly ReferenceCase[] WholeAndParts =
    [
        new("1", "Correct line")
        {
            Points = Base,
            Labels = BaseLabels,
            Comparisons = [Agree(0, 4, FourLots, "B0-4", 225.01m, 0.025m)],
            Coverage = Full, Differences = NoneFound, AgreesWithoutReservation = true,
            Consistency = PossibleAt(0m, 50m, 110.006m, 185.006m, 225.006m),
            Why = "The ordinary correct line.",
        },
        new("2", "Correct labels that do not add up")
        {
            Points = Thirds,
            Labels = [.. Lots("33.33", "33.33", "33.33"), B(0, 3, "100.00")],
            Comparisons = [Rounding(0, 3, "A0-1 A1-2 A2-3", "B0-3", 99.99m, 100.00m, 0.01m, 0.02m)],
            Coverage = Full, Differences = Found, AgreesWithoutReservation = false,
            Why = "All labels are right and still do not add up.",
        },
        Case3,
        Case4,
        new("5", "Digits out of place")
        {
            Points = Base,
            Labels = [.. Lots("50.00", "61.00", "75.00", "40.00"), B(0, 4, "225.01")],
            Comparisons = [TooLarge(0, 4, FourLots, "B0-4", 226.00m, 225.01m, 0.99m, 0.025m)],
            Coverage = Full, Differences = Found, AgreesWithoutReservation = false,
            Why = "Digits out of place.",
        },
        Case6,
        new("7", "One wrong lot below three levels of totals")
        {
            Points = At(0, 10, 20, 30, 40, 50, 60, 70, 80),
            Labels =
            [
                .. Lots("10.00", "10.10", "10.00", "10.00", "10.00", "10.00", "10.00", "10.00"),
                B(0, 2, "20.00"), B(2, 4, "20.00"), B(4, 6, "20.00"), B(6, 8, "20.00"),
                B(0, 4, "40.00"), B(4, 8, "40.00"), B(0, 8, "80.00"),
            ],
            Comparisons =
            [
                TooLarge(0, 2, "A0-1 A1-2", "B0-2", 20.10m, 20.00m, 0.10m, 0.015m),
                Agree(2, 4, "A2-3 A3-4", "B2-4", 20.00m, 0.015m),
                Agree(4, 6, "A4-5 A5-6", "B4-6", 20.00m, 0.015m),
                Agree(6, 8, "A6-7 A7-8", "B6-8", 20.00m, 0.015m),
                Agree(0, 4, "B0-2 B2-4", "B0-4", 40.00m, 0.015m),
                Agree(4, 8, "B4-6 B6-8", "B4-8", 40.00m, 0.015m),
                Agree(0, 8, "B0-4 B4-8", "B0-8", 80.00m, 0.015m) with { Choice = Choice.OrEquivalent },
            ],
            Coverage = Full, Differences = Found, AgreesWithoutReservation = false,
            Why = "One wrong lot is reported once, not at every level.",
        },
        new("8", "Errors that cancel")
        {
            Points = At(0, 74.9985, 150.0036, 224.9985, 300.0034),
            Labels =
            [
                .. Lots("75.00", "75.01", "74.99", "75.00"),
                B(0, 2, "150.00"), B(2, 4, "150.00"), B(0, 4, "300.00"),
            ],
            Comparisons =
            [
                Rounding(0, 2, "A0-1 A1-2", "B0-2", 150.01m, 150.00m, 0.01m, 0.015m),
                Rounding(2, 4, "A2-3 A3-4", "B2-4", 149.99m, 150.00m, 0.01m, 0.015m),
                Agree(0, 4, "B0-2 B2-4", "B0-4", 300.00m, 0.015m),
            ],
            Coverage = Full, Differences = Found, AgreesWithoutReservation = false,
            Issues = 2,
            Consistency = PossibleAt(0m, 74.9985m, 150.0036m, 224.9985m, 300.0034m),
            Why = "Errors that cancel must both show.",
        },
        new("9", "Several real errors")
        {
            Points = Base,
            Labels =
            [
                .. Lots("50.10", "60.01", "75.00", "40.10"),
                B(0, 2, "110.01"), B(2, 4, "115.00"), B(0, 4, "225.10"),
            ],
            Comparisons =
            [
                TooLarge(0, 2, "A0-1 A1-2", "B0-2", 110.11m, 110.01m, 0.10m, 0.015m),
                TooLarge(2, 4, "A2-3 A3-4", "B2-4", 115.10m, 115.00m, 0.10m, 0.015m),
                TooLarge(0, 4, "B0-2 B2-4", "B0-4", 225.01m, 225.10m, 0.09m, 0.015m),
            ],
            Coverage = Full, Differences = Found, AgreesWithoutReservation = false,
            Issues = 1,
            Why = "Several real errors at once.",
        },
    ];

    private static readonly ReferenceCase[] OppositeAndMixed =
    [
        new("10", "Contradictions with equal sums")
        {
            Points = At(0, 50, 110),
            Labels = [A(0, 1, "50.01"), A(1, 2, "60.00"), B(0, 1, "50.00"), B(1, 2, "60.01")],
            Comparisons =
            [
                Contradiction(0, 1, ["A0-1", "B0-1"], [50.01m, 50.00m], 0.01m, 0.01m, MidpointUncertain),
                Contradiction(1, 2, ["A1-2", "B1-2"], [60.00m, 60.01m], 0.01m, 0.01m, MidpointUncertain),
            ],
            Coverage = Full, Differences = Found, AgreesWithoutReservation = false,
            Issues = 2,
            Why = "Both sides total 110.01, which hides nothing.",
        },
        new("11", "Lot lines that do not line up")
        {
            Points = At(0, 39.996, 50.004, 110.012),
            Labels = [A(0, 2, "50.00"), A(2, 3, "60.01"), B(0, 1, "40.00"), B(1, 3, "70.02")],
            Comparisons = [Rounding(0, 3, "A0-2 A2-3", "B0-1 B1-3", 110.01m, 110.02m, 0.01m, 0.02m)],
            Coverage = Full, Differences = Found, AgreesWithoutReservation = false,
            Why = "Lot lines do not line up, and there is no overall.",
        },
        new("12", "Shortest shared stretches")
        {
            Points = TwoSides,
            Labels =
            [
                A(0, 1, "50.00"), A(1, 3, "60.01"), A(3, 4, "75.00"), A(4, 5, "40.00"),
                B(0, 2, "80.00"), B(2, 3, "30.01"), B(3, 5, "115.00"),
            ],
            Comparisons =
            [
                Agree(0, 3, "A0-1 A1-3", "B0-2 B2-3", 110.01m, 0.02m),
                Agree(3, 5, "A3-4 A4-5", "B3-5", 115.00m, 0.015m),
            ],
            Coverage = Full, Differences = NoneFound, AgreesWithoutReservation = true,
            Consistency = PossibleAt(0m, 50m, 80m, 110.006m, 185.006m, 225.006m),
            Why = "Compare over the shortest shared stretches.",
        },
        new("13", "Error in one shared stretch")
        {
            Points = TwoSides,
            Labels =
            [
                A(0, 1, "50.00"), A(1, 3, "60.01"), A(3, 4, "75.00"), A(4, 5, "40.00"),
                B(0, 2, "80.00"), B(2, 3, "31.01"), B(3, 5, "115.00"),
            ],
            Comparisons =
            [
                TooLarge(0, 3, "A0-1 A1-3", "B0-2 B2-3", 110.01m, 111.01m, 1.00m, 0.02m),
                Agree(3, 5, "A3-4 A4-5", "B3-5", 115.00m, 0.015m),
            ],
            Coverage = Full, Differences = Found, AgreesWithoutReservation = false,
            Why = "The error is placed in the right stretch.",
        },
        new("14", "Neither side is complete")
        {
            Points = Base,
            Labels = [A(0, 1, "50.00"), A(1, 2, "60.01"), B(2, 3, "75.00"), B(3, 4, "40.00"), B(0, 4, "225.01")],
            Comparisons = [Agree(0, 4, "A0-1 A1-2 B2-3 B3-4", "B0-4", 225.01m, 0.025m) with { Mixed = true }],
            Coverage = Full, Differences = NoneFound, AgreesWithoutReservation = true,
            Consistency = PossibleAt(0m, 50m, 110.006m, 185.006m, 225.006m),
            Why = "Neither side is complete.",
        },
        new("15", "Each side keeps its own value")
        {
            Points = Base,
            Labels =
            [
                .. Lots("50.00", "60.01", "75.00", "40.00"), A(0, 4, "225.01"),
                B(0, 1, "50.00"), B(1, 2, "60.02"), B(2, 3, "75.00"), B(3, 4, "40.00"),
            ],
            Comparisons =
            [
                Agree(0, 1, "A0-1", "B0-1", 50.00m, 0.01m),
                Contradiction(1, 2, ["A1-2", "B1-2"], [60.01m, 60.02m], 0.01m, 0.01m, MidpointUncertain),
                Agree(2, 3, "A2-3", "B2-3", 75.00m, 0.01m),
                Agree(3, 4, "A3-4", "B3-4", 40.00m, 0.01m),
                Agree(0, 4, FourLots, "A0-4", 225.01m, 0.025m),
            ],
            Coverage = Full, Differences = Found, AgreesWithoutReservation = false,
            Why = "Each side keeps its own value.",
        },
        new("16", "Contradiction inside a mixed chain")
        {
            Points = Base,
            Labels =
            [
                A(0, 1, "50.00"), A(1, 2, "60.01"),
                B(1, 2, "60.02"), B(2, 3, "75.00"), B(3, 4, "40.00"), B(0, 4, "225.01"),
            ],
            Comparisons = [Contradiction(1, 2, ["A1-2", "B1-2"], [60.01m, 60.02m], 0.01m, 0.01m, MidpointUncertain)],
            Unresolved = [new(0, 4, ["A0-1 A1-2 B2-3 B3-4", "B0-4"], "A1-2 B1-2") { Mixed = true }],
            Limitations = [new(UnresolvedComparison, "A1-2 B1-2", (0, 4))],
            Coverage = Partial, Differences = Found, AgreesWithoutReservation = false,
            Why = "A mixed chain would pass with 60.01 and fail with 60.02.",
        },
        new("17", "One lot in two comparisons")
        {
            Points = BaseToP3,
            Labels = [A(0, 2, "110.01"), A(1, 3, "135.01"), B(0, 1, "50.00"), B(1, 2, "60.01"), B(2, 3, "75.00")],
            Comparisons =
            [
                Agree(0, 2, "A0-2", "B0-1 B1-2", 110.01m, 0.015m),
                Agree(1, 3, "A1-3", "B1-2 B2-3", 135.01m, 0.015m),
            ],
            Coverage = Full, Differences = NoneFound, AgreesWithoutReservation = true,
            Consistency = PossibleAt(0m, 50m, 110.006m, 185.006m),
            Why = "One lot belongs to two valid comparisons.",
        },
        new("18", "An agreeing route does not end the search")
        {
            Points = BaseToP3,
            Labels = [A(0, 1, "50.00"), A(1, 3, "135.01"), A(0, 3, "185.01"), B(0, 2, "110.01"), B(2, 3, "75.10")],
            Comparisons =
            [
                Agree(0, 3, "A0-1 A1-3", "A0-3", 185.01m, 0.015m),
                TooLarge(0, 3, "A0-3", "B0-2 B2-3", 185.01m, 185.11m, 0.10m, 0.015m) with { Choice = Choice.OrEquivalent },
            ],
            Coverage = Full, Differences = Found, AgreesWithoutReservation = false,
            Why = "One agreeing route must not end the search.",
        },
    ];

    private static readonly ReferenceCase[] DuplicatesAndPrecision =
    [
        new("19", "Identical second label")
        {
            Points = Base,
            Labels = [.. BaseLabels, A(1, 2, "60.01", "A1-2b")],
            Comparisons =
            [
                Agree(1, 2, "A1-2", "A1-2b", 60.01m, 0.01m),
                Agree(0, 4, FourLots, "B0-4", 225.01m, 0.025m),
            ],
            Duplicates = "A1-2 A1-2b",
            Coverage = Full, Differences = NoneFound, AgreesWithoutReservation = true,
            Consistency = PossibleAt(0m, 50m, 110.006m, 185.006m, 225.006m),
            Why = "Two labels, counted once.",
        },
        new("20", "One side contradicts itself")
        {
            Points = Base,
            Labels = [.. BaseLabels, A(1, 2, "60.02", "A1-2b")],
            Comparisons = [Contradiction(1, 2, ["A1-2", "A1-2b"], [60.01m, 60.02m], 0.01m, 0.01m, MidpointUncertain)],
            Unresolved = [new(0, 4, [FourLots, "B0-4"], "A1-2 A1-2b")],
            Limitations = [new(UnresolvedComparison, "A1-2 A1-2b", (0, 4))],
            Coverage = Partial, Differences = Found, AgreesWithoutReservation = false,
            Why = "One side contradicts itself.",
        },
        new("21a", "Same precision, 0.01 apart")
        {
            Points = Single,
            Labels = [A(0, 1, "60.01"), B(0, 1, "60.02")],
            Comparisons = [Contradiction(0, 1, ["A0-1", "B0-1"], [60.01m, 60.02m], 0.01m, 0.01m, MidpointUncertain)],
            Coverage = Full, Differences = Found, AgreesWithoutReservation = false,
            Why = "The contradiction rule comes before the midpoint rule.",
        },
        new("21b", "Equal value, different precision")
        {
            Points = Single,
            Labels = [A(0, 1, "225.0"), B(0, 1, "225.00")],
            Comparisons = [Agree(0, 1, "A0-1", "B0-1", 225.00m, 0.055m) with { Severity = Severity.Informational }],
            Coverage = Full, Differences = NoneFound, AgreesWithoutReservation = true,
            Consistency = PossibleAt(0m, 225.00m),
            Why = "Equal value, different precision.",
        },
        new("21c", "Explained by the coarser value")
        {
            Points = Single,
            Labels = [A(0, 1, "225.0"), B(0, 1, "225.01")],
            Comparisons = [Rounding(0, 1, "A0-1", "B0-1", 225.0m, 225.01m, 0.01m, 0.055m)],
            Coverage = Full, Differences = Found, AgreesWithoutReservation = false,
            Why = "Explained by the coarser value.",
        },
        new("21d", "Just possible")
        {
            Points = Single,
            Labels = [A(0, 1, "225.0"), B(0, 1, "225.05")],
            Comparisons = [Rounding(0, 1, "A0-1", "B0-1", 225.0m, 225.05m, 0.05m, 0.055m)],
            Coverage = Full, Differences = Found, AgreesWithoutReservation = false,
            Why = "Just possible.",
        },
        new("21e", "Just impossible")
        {
            Points = Single,
            Labels = [A(0, 1, "225.0"), B(0, 1, "225.06")],
            Comparisons = [TooLarge(0, 1, "A0-1", "B0-1", 225.0m, 225.06m, 0.06m, 0.055m)],
            Coverage = Full, Differences = Found, AgreesWithoutReservation = false,
            Why = "Just impossible.",
        },
        new("21f", "Large difference at low precision")
        {
            Points = Single,
            Labels = [A(0, 1, "225.0"), B(0, 1, "225.47")],
            Comparisons = [TooLarge(0, 1, "A0-1", "B0-1", 225.0m, 225.47m, 0.47m, 0.055m)],
            Coverage = Full, Differences = Found, AgreesWithoutReservation = false,
            Why = "Lower precision does not excuse a large difference.",
        },
        new("22", "Measured and platted in one label")
        {
            Points = Single,
            Labels = [A(0, 1, "100.00") with { Marked = true, AlsoPlatted = "100.02" }, B(0, 1, "100.00")],
            Comparisons = [Agree(0, 1, "A0-1", "B0-1", 100.00m, 0.01m)],
            Coverage = Full, Differences = NoneFound, AgreesWithoutReservation = true,
            Consistency = PossibleAt(0m, 100.00m),
            Why = "(M) is primary. (P) is kept as context.",
        },
        new("23", "Measured and platted in separate labels")
        {
            Points = Single,
            Labels = [A(0, 1, "100.00") with { Marked = true }, B(0, 1, "100.02") with { PlattedOnly = true }],
            Unchecked = "A0-1 B0-1",
            Limitations = [new(NothingToCompareWith, "A0-1")],
            Coverage = None, Differences = NotTested, AgreesWithoutReservation = false,
            Why = "(P) and (M) may differ legitimately.",
        },
        new("24", "Only a platted value for one lot")
        {
            Points = Base,
            Labels =
            [
                A(0, 1, "50.00"), A(1, 2, "60.01") with { PlattedOnly = true },
                A(2, 3, "75.00"), A(3, 4, "40.00"), B(0, 4, "225.01"),
            ],
            Unchecked = FourLots + " B0-4",
            Limitations = [new(PlattedValueOnly, "A1-2", (1, 2))],
            Coverage = None, Differences = NotTested, AgreesWithoutReservation = false,
            Why = "Using it would give exactly 225.01.",
        },
        new("25", "Different units")
        {
            Points = Single,
            Labels = [A(0, 1, "100.00"), B(0, 1, "30.48") with { Unit = LengthUnit.Meters }],
            Unchecked = "A0-1 B0-1",
            Limitations = [new(DifferentUnits, "A0-1 B0-1")],
            Coverage = None, Differences = NotTested, AgreesWithoutReservation = false,
            Why = "No silent conversion.",
        },
    ];

    private static readonly ReferenceCase[] GapsAndUnknowns =
    [
        new("26", "Missing lot")
        {
            Points = Base,
            Labels = [A(0, 1, "50.00"), A(2, 3, "75.00"), A(3, 4, "40.00"), B(0, 4, "225.01")],
            Unchecked = "A0-1 A2-3 A3-4 B0-4",
            Limitations = [new(StretchNotDimensioned, "", (1, 2))],
            Coverage = None, Differences = NotTested, AgreesWithoutReservation = false,
            Why = "A gap is not a pass.",
        },
        new("27", "Missing lot with a matching sum")
        {
            Points = Base,
            Labels = [A(0, 1, "50.00"), A(1, 2, "60.01"), A(3, 4, "40.00"), B(0, 4, "150.01")],
            Unchecked = "A0-1 A1-2 A3-4 B0-4",
            Limitations = [new(StretchNotDimensioned, "", (2, 3))],
            Coverage = None, Differences = NotTested, AgreesWithoutReservation = false,
            Why = "The three lots add up to exactly 150.01.",
        },
        new("28", "Unknown extent")
        {
            Points = Base,
            Labels =
            [
                A(0, 1, "50.00"), A(1, 2, "60.01", "A-unclear") with { ExtentUnknown = true },
                A(2, 3, "75.00"), A(3, 4, "40.00"), B(0, 4, "225.01"),
            ],
            Unchecked = "A0-1 A-unclear A2-3 A3-4 B0-4",
            Limitations = [new(CoverageLimitationKind.UnknownExtent, "A-unclear")],
            Coverage = None, Differences = NotTested, AgreesWithoutReservation = false,
            Why = "Its number would fit, which proves nothing.",
        },
        new("29", "No overall")
        {
            Points = Base,
            Labels = Lots("50.00", "60.01", "75.00", "40.00"),
            Unchecked = FourLots,
            Limitations = [new(NothingToCompareWith, FourLots)],
            Coverage = None, Differences = NotTested, AgreesWithoutReservation = false,
            Why = "Unchecked is not correct.",
        },
        new("30", "Overlapping parts")
        {
            Points = Base,
            Labels = [A(0, 2, "110.01"), B(1, 4, "175.01"), B(0, 4, "225.01")],
            Unchecked = "A0-2 B1-4 B0-4",
            Limitations = [new(LabelsDoNotFitTogether, "A0-2 B1-4", (1, 2))],
            Coverage = None, Differences = NotTested, AgreesWithoutReservation = false,
            Why = "Parts must cover each stretch once.",
        },
        new("31", "Difference that relies on an assumed extent")
        {
            Points = Base,
            Labels = [.. Lots("50.00", "60.01", "75.01", "40.00"), B(0, 4, "225.01").Assumed()],
            Comparisons =
            [
                Rounding(0, 4, FourLots, "B0-4", 225.02m, 225.01m, 0.01m, 0.025m) with
                {
                    Confidence = RelationshipConfidence.Low, Blockers = AdjustmentBlockers.AssumedExtent,
                },
            ],
            Limitations = [new(AssumedExtent, "B0-4")],
            Coverage = Partial, Differences = Found, ReliesOnAssumedExtents = true, AgreesWithoutReservation = false,
            Why = "Evaluated, but not verified. The lots are checked only against an assumption.",
        },
    ];

    private static readonly ReferenceCase[] GeometryAndOrder =
    [
        new("32", "Very short lot")
        {
            Points = At(0, 50, 50.01, 110.01),
            Labels = [.. Lots("50.00", "0.01", "60.00"), B(0, 3, "110.01")],
            Comparisons = [Agree(0, 3, "A0-1 A1-2 A2-3", "B0-3", 110.01m, 0.02m)],
            ClosePoints = [(1, 2)],
            Coverage = Full, Differences = NoneFound, AgreesWithoutReservation = false,
            Why = "A short lot is kept, not cleaned up.",
        },
        new("33", "Nearly coincident points")
        {
            Points = At(0, 110.006, 110.009, 225.006),
            Labels = [A(0, 1, "110.01"), A(1, 3, "115.00"), B(0, 2, "110.01"), B(2, 3, "115.00")],
            Comparisons = [Agree(0, 3, "A0-1 A1-3", "B0-2 B2-3", 225.01m, 0.02m)],
            ClosePoints = [(1, 2)],
            Coverage = Full, Differences = NoneFound, AgreesWithoutReservation = false,
            Why = "Nearby points are not merged.",
        },
        Case4 with
        {
            Id = "34", Title = "Case 4 drawn from the other end",
            Points = [(4, 0), (3, 40), (2, 115), (1, 175.006), (0, 225.006)],
            SameResultAs = "4",
            Why = "Drawing direction has no meaning.",
        },
        Case3 with
        {
            Id = "35", Title = "Case 3 at large coordinates",
            Points = At(6_543_210.987, 6_543_260.987, 6_543_320.993, 6_543_395.993, 6_543_435.993),
            SameResultAs = "3",
            Why = "Civil coordinates are large.",
        },
        Case6 with
        {
            Id = "36", Title = "Case 6 in every input order",
            SameResultAs = "6",
            Why = "Extraction order has no meaning.",
        },
    ];
}
