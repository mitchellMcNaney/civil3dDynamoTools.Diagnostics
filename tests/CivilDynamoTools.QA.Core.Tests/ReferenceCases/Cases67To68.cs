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
    /// <summary>The key of a label in meters ends in m.</summary>
    private static CaseLabel InMeters(this CaseLabel label) => label with { Key = label.Key + "m", Unit = LengthUnit.Meters };

    // Exactly: 50 ft = 15.24 m, 60.006 ft = 18.2898288 m and 110.006 ft = 33.5298288 m.
    private static CaseLabel[] BothUnits =>
    [
        A(0, 1, "50.00"), A(1, 2, "60.01"), B(0, 2, "110.01"),
        A(0, 1, "15.24").InMeters(), A(1, 2, "18.29").InMeters(), B(0, 2, "33.53").InMeters(),
    ];

    private const string AllInBothUnits = "A0-1 A1-2 B0-2 A0-1m A1-2m B0-2m";

    private static readonly ReferenceCase[] UnitsAndAssumptions =
    [
        // 67: feet and meters on one line. Each unit is compared with itself. See also case 25.
        new("67a", "Both units complete and correct")
        {
            Points = BaseToP2,
            Labels = BothUnits,
            Comparisons =
            [
                Agree(0, 2, "A0-1 A1-2", "B0-2", 110.01m, 0.015m),
                Agree(0, 2, "A0-1m A1-2m", "B0-2m", 33.53m, 0.015m),
            ],
            Limitations = [new(DifferentUnits, AllInBothUnits)],
            Coverage = Partial, Differences = NoneFound, AgreesWithoutReservation = false,
            Why = "Nobody checked that 110.01 ft and 33.53 m are the same length.",
        },
        new("67b", "Error in one unit")
        {
            Points = BaseToP2,
            Labels = [.. BothUnits[..5], B(0, 2, "33.63").InMeters()],
            Comparisons =
            [
                Agree(0, 2, "A0-1 A1-2", "B0-2", 110.01m, 0.015m),
                TooLarge(0, 2, "A0-1m A1-2m", "B0-2m", 33.53m, 33.63m, 0.10m, 0.015m),
            ],
            Limitations = [new(DifferentUnits, AllInBothUnits)],
            Coverage = Partial, Differences = Found, AgreesWithoutReservation = false,
            Why = "The agreement in feet must not hide the error in meters.",
        },
        new("67c", "The same number in different units")
        {
            Points = Single,
            Labels = [A(0, 1, "100.00"), B(0, 1, "100.00").InMeters()],
            Unchecked = "A0-1 B0-1m",
            Limitations = [new(DifferentUnits, "A0-1 B0-1m")],
            Coverage = None, Differences = NotTested, AgreesWithoutReservation = false,
            Why = "Equal numbers are not an agreement: 100.00 m is 328.08 ft.",
        },
        new("67d", "Contradiction next to another unit")
        {
            Points = Single,
            Labels = [A(0, 1, "60.01"), B(0, 1, "60.02"), A(0, 1, "18.29").InMeters()],
            Comparisons = [Contradiction(0, 1, ["A0-1", "B0-1"], [60.01m, 60.02m], 0.01m, 0.01m, MidpointUncertain)],
            Unchecked = "A0-1m",
            Limitations = [new(DifferentUnits, "A0-1 B0-1 A0-1m"), new(NothingToCompareWith, "A0-1m")],
            Coverage = Partial, Differences = Found, AgreesWithoutReservation = false,
            Why = "The label in meters neither joins nor weakens the contradiction.",
        },
        new("67e", "A chain that would need both units")
        {
            Points = BaseToP2,
            Labels = [A(0, 1, "50.00"), A(1, 2, "18.29").InMeters(), B(0, 2, "110.01")],
            Unchecked = "A0-1 A1-2m B0-2",
            Limitations = [new(DifferentUnits, "A0-1 A1-2m B0-2")],
            Coverage = None, Differences = NotTested, AgreesWithoutReservation = false,
            Why = "Converting 18.29 m would give 60.01 ft, but nothing is converted silently.",
        },
        new("67f", "Another unit does not dispute a value")
        {
            Points = BaseToP2,
            Labels = [.. BothUnits[..3], A(1, 2, "18.29").InMeters()],
            Comparisons = [Agree(0, 2, "A0-1 A1-2", "B0-2", 110.01m, 0.015m)],
            Unchecked = "A1-2m",
            Limitations = [new(DifferentUnits, "A0-1 A1-2 B0-2 A1-2m"), new(NothingToCompareWith, "A1-2m")],
            Coverage = Partial, Differences = NoneFound, AgreesWithoutReservation = false,
            Why = "60.01 ft and 18.29 m are different numbers, not different values. The chain in feet is still compared.",
        },

        // 68: assumed extents.
        new("68a", "A large difference that relies on an assumed extent")
        {
            Points = Base,
            Labels = [.. Lots("50.00", "60.01", "75.00", "40.00"), B(0, 4, "275.01").Assumed()],
            Comparisons =
            [
                TooLarge(0, 4, FourLots, "B0-4", 225.01m, 275.01m, 50.00m, 0.025m) with
                {
                    Severity = Severity.Warning,
                    Confidence = RelationshipConfidence.Low, Blockers = AdjustmentBlockers.AssumedExtent,
                },
            ],
            Limitations = [new(AssumedExtent, "B0-4")],
            Coverage = Partial, Differences = Found, ReliesOnAssumedExtents = true, AgreesWithoutReservation = false,
            Why = "A Warning like case 31, but there the difference is 0.01 and rounding can explain it. Both facts stay visible.",
        },
        new("68b", "An assumed label next to a contradiction")
        {
            Points = Single,
            Labels = [A(0, 1, "60.01"), B(0, 1, "60.02"), A(0, 1, "110.01", "A0-1b").Assumed()],
            Comparisons =
            [
                Contradiction(0, 1, ["A0-1", "B0-1"], [60.01m, 60.02m], 0.01m, 0.01m, MidpointUncertain),
                TooLarge(0, 1, "A0-1", "A0-1b", 60.01m, 110.01m, 50.00m, 0.01m) with
                {
                    Severity = Severity.Warning,
                    Confidence = RelationshipConfidence.Low, Blockers = AdjustmentBlockers.AssumedExtent,
                },
                TooLarge(0, 1, "B0-1", "A0-1b", 60.02m, 110.01m, 49.99m, 0.01m) with
                {
                    Severity = Severity.Warning,
                    Confidence = RelationshipConfidence.Low, Blockers = AdjustmentBlockers.AssumedExtent,
                },
            ],
            Coverage = Full, Differences = Found, ReliesOnAssumedExtents = true, AgreesWithoutReservation = false,
            Why = "The contradiction stays High with normal confidence, although the assumed label is much further off.",
        },
        new("68c", "Two equal assumed labels on one side")
        {
            Points = BaseToP2,
            Labels = [A(0, 1, "50.00"), A(1, 2, "60.01").Assumed(), A(1, 2, "60.01", "A1-2b").Assumed(), B(0, 2, "110.01")],
            Comparisons =
            [
                Agree(1, 2, "A1-2", "A1-2b", 60.01m, 0.01m) with
                {
                    Confidence = RelationshipConfidence.Low, Blockers = AdjustmentBlockers.AssumedExtent,
                },
                Agree(0, 2, "A0-1 A1-2", "B0-2", 110.01m, 0.015m) with
                {
                    Confidence = RelationshipConfidence.Low, Blockers = AdjustmentBlockers.AssumedExtent,
                },
            ],
            Duplicates = "A1-2 A1-2b",
            Limitations = [new(AssumedExtent, "A1-2 A1-2b")],
            Coverage = Partial, Differences = NoneFound, ReliesOnAssumedExtents = true, AgreesWithoutReservation = false,
            Why = "Two assumptions that agree are still assumptions. They count once.",
        },
        new("68d", "Two different assumed labels on one side")
        {
            Points = BaseToP2,
            Labels = [A(0, 1, "50.00"), A(1, 2, "60.01").Assumed(), A(1, 2, "60.10", "A1-2b").Assumed(), B(0, 2, "110.01")],
            Comparisons =
            [
                TooLarge(1, 2, "A1-2", "A1-2b", 60.01m, 60.10m, 0.09m, 0.01m) with
                {
                    Severity = Severity.Warning,
                    Confidence = RelationshipConfidence.Low, Blockers = AdjustmentBlockers.AssumedExtent,
                },
            ],
            Unresolved = [new(0, 2, ["A0-1 A1-2", "B0-2"], "A1-2 A1-2b")],
            Limitations = [new(UnresolvedComparison, "A1-2 A1-2b", (0, 2))],
            Coverage = Partial, Differences = Found, ReliesOnAssumedExtents = true, AgreesWithoutReservation = false,
            Why = "60.01 would fit the overall. Choosing it for that reason is not allowed. It is no contradiction, because " +
                "neither extent is established.",
        },
    ];
}