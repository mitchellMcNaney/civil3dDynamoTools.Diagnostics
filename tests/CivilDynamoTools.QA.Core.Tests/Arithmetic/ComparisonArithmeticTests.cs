using System.Globalization;
using System.Numerics;
using CivilDynamoTools.QA.Core.Arithmetic;
using CivilDynamoTools.QA.Core.Lines;
using CivilDynamoTools.QA.Core.Results;
using CivilDynamoTools.QA.Core.Tests.Reference;
using CivilDynamoTools.QA.Core.Tests.ReferenceCases;
using static CivilDynamoTools.QA.Core.Tests.ReferenceCases.Notation;

namespace CivilDynamoTools.QA.Core.Tests.Arithmetic;

/// <summary>The rules one by one, with the exact values where the answer changes.</summary>
public class ComparisonArithmeticTests
{
    /// <summary>Compares two routes from the first point. Each is a list of label keys.</summary>
    private static Comparison Compare(CaseLabel[] labels, string one, string other)
    {
        var line = new TestLine([.. Enumerable.Range(0, labels.Max(l => l.To) + 1).Select(i => (i, 100.0 * i))], [.. labels]).ToLine();
        var byKey = line.Dimensions.ToDictionary(d => d.Source.ObjectId);
        return ComparisonArithmetic.Evaluate(line, new[] { one, other }.Select(keys => Route.Create(
            line, line.Points[0].Id, keys.Split(' ').Select(key => byKey[key]))));
    }

    private static ArithmeticResult Result(CaseLabel[] labels, string one, string other) =>
        Assert.IsType<ArithmeticResult>(Compare(labels, one, other).Evaluation);

    private static string Text(decimal value, int places) => value.ToString("F" + places, CultureInfo.InvariantCulture);

    // Sign

    [Fact]
    public void The_difference_is_first_minus_second()
    {
        CaseLabel[] labels = [.. Lots("50.00", "60.01"), B(0, 2, "110.05")];
        var one = Result(labels, "A0-1 A1-2", "B0-2");
        var other = Result(labels, "B0-2", "A0-1 A1-2");

        Assert.Equal((-0.04m, 0.04m), (one.SignedDifference, one.Difference));
        Assert.Equal((0.04m, 0.04m), (other.SignedDifference, other.Difference));
        Assert.Equal((one.RoundingLimit, one.Outcome, one.Severity), (other.RoundingLimit, other.Outcome, other.Severity));
        // The same for two single labels.
        Assert.Equal(-0.01m, Result([A(0, 1, "60.01"), B(0, 1, "60.02")], "A0-1", "B0-1").SignedDifference);
        Assert.Equal(0.01m, Result([A(0, 1, "60.01"), B(0, 1, "60.02")], "B0-1", "A0-1").SignedDifference);
    }

    // Around the limit

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    [InlineData(7)]
    [InlineData(8)]
    public void The_outcome_changes_exactly_at_the_limit_for_every_precision(int places)
    {
        // Three lots and an overall: four values, so the limit is two of the last place.
        var last = decimal.Parse(places == 0 ? "1" : "0." + new string('0', places - 1) + "1", CultureInfo.InvariantCulture);
        ArithmeticResult OffBy(int steps) => Result(
            [.. Lots(Text(30, places), Text(30, places), Text(30, places)), B(0, 3, Text(90 + steps * last, places))], "A0-1 A1-2 A2-3", "B0-3");

        Assert.Equal((0m, ArithmeticOutcome.Agrees, Severity.None), (OffBy(0).Difference, OffBy(0).Outcome, OffBy(0).Severity));
        foreach (var direction in new[] { 1, -1 })
        {
            Assert.Equal(2 * last, OffBy(direction).RoundingLimit);
            Assert.Equal((last, ArithmeticOutcome.CompatibleWithRounding, Severity.Warning),
                (OffBy(direction).Difference, OffBy(direction).Outcome, OffBy(direction).Severity));
            Assert.Equal((2 * last, ArithmeticOutcome.MidpointUncertain, Severity.Warning),
                (OffBy(2 * direction).Difference, OffBy(2 * direction).Outcome, OffBy(2 * direction).Severity));
            Assert.Equal((3 * last, ArithmeticOutcome.NotExplainedByRounding, Severity.High),
                (OffBy(3 * direction).Difference, OffBy(3 * direction).Outcome, OffBy(3 * direction).Severity));
        }
    }

    [Theory]
    [InlineData("225.06999999", ArithmeticOutcome.NotExplainedByRounding)]
    [InlineData("225.05000001", ArithmeticOutcome.NotExplainedByRounding)] // Limit 0.050000005.
    [InlineData("225.05000000", ArithmeticOutcome.CompatibleWithRounding)]
    [InlineData("224.95000000", ArithmeticOutcome.CompatibleWithRounding)]
    [InlineData("224.94999999", ArithmeticOutcome.NotExplainedByRounding)]
    [InlineData("225.00000001", ArithmeticOutcome.CompatibleWithRounding)]
    [InlineData("225.00000000", ArithmeticOutcome.Agrees)]
    public void The_smallest_supported_step_decides_with_mixed_precision(string fine, ArithmeticOutcome outcome)
    {
        var result = Result([A(0, 1, "225.0"), B(0, 1, fine)], "A0-1", "B0-1");

        Assert.Equal((0.050000005m, outcome), (result.RoundingLimit, result.Outcome));
        Assert.False(result.IsContradiction);
    }

    [Fact]
    public void Every_label_of_a_chain_counts_with_its_own_precision()
    {
        // 0.5 + 0.05 + 0.005 + 0.0005.
        var result = Result([A(0, 1, "30"), A(1, 2, "30.0"), A(2, 3, "30.00"), B(0, 3, "90.555")], "A0-1 A1-2 A2-3", "B0-3");

        Assert.Equal((-0.555m, 0.5555m, ArithmeticOutcome.CompatibleWithRounding),
            (result.SignedDifference, result.RoundingLimit, result.Outcome));
    }

    // Small, large and long

    [Fact]
    public void A_displayed_zero_is_a_value_like_any_other()
    {
        Assert.Equal(ArithmeticOutcome.Agrees, Result([A(0, 1, "0.00"), B(0, 1, "0.00")], "A0-1", "B0-1").Outcome);
        Assert.Equal((0.055m, Severity.Informational),
            (Result([A(0, 1, "0.0"), B(0, 1, "0.00")], "A0-1", "B0-1").RoundingLimit, Result([A(0, 1, "0.0"), B(0, 1, "0.00")], "A0-1", "B0-1").Severity));
        Assert.True(Result([A(0, 1, "0.00"), B(0, 1, "0.01")], "A0-1", "B0-1").IsContradiction);

        // It adds nothing to the total, but its rounding counts: the short lot can be up to 0.005 long.
        var chain = Result([.. Lots("50.00", "0.00", "60.00"), B(0, 3, "110.01")], "A0-1 A1-2 A2-3", "B0-3");
        Assert.Equal((-0.01m, 0.02m, ArithmeticOutcome.CompatibleWithRounding), (chain.SignedDifference, chain.RoundingLimit, chain.Outcome));
    }

    [Fact]
    public void The_largest_values_with_the_most_decimals_stay_exact()
    {
        var result = Result([A(0, 1, "1000000000.00000000"), B(0, 1, "999999999.99999999")], "A0-1", "B0-1");

        Assert.Equal((0.00000001m, 0.00000001m, ArithmeticOutcome.MidpointUncertain, Severity.High),
            (result.SignedDifference, result.RoundingLimit, result.Outcome, result.Severity));
    }

    [Fact]
    public void A_long_chain_of_the_largest_values_stays_exact()
    {
        // 5,000 lots on each side. Only one of them differs, by the smallest possible step.
        const int count = 5_000;
        CaseLabel[] labels =
        [
            .. Enumerable.Range(0, count).Select(i => A(i, i + 1, "999999999.99999999")),
            .. Enumerable.Range(0, count).Select(i => B(i, i + 1, i == 1234 ? "999999999.99999998" : "999999999.99999999")),
        ];
        string Chain(string side) => string.Join(" ", Enumerable.Range(0, count).Select(i => $"{side}{i}-{i + 1}"));
        var result = Result(labels, Chain("A"), Chain("B"));

        Assert.Equal((0.00000001m, 0.00005m), (result.SignedDifference, result.RoundingLimit));
        // The total has 21 digits, more than a double can hold. In whole numbers of the last place: 5,000 * (10^17 - 1).
        Assert.Equal((BigInteger.Pow(10, 17) - 1) * count, (BigInteger)(labels.Take(count).Sum(l => l.Value) * 100_000_000m));
    }

    [Fact]
    public void No_line_can_be_long_enough_for_a_decimal_to_round_or_overflow() =>
        // A list holds at most 2^31 items, and a limit has 9 decimals. Below this size a decimal keeps every digit.
        Assert.True((BigInteger)int.MaxValue * (BigInteger)DisplayedValue.MaximumValue * BigInteger.Pow(10, DisplayedValue.MaximumDecimalPlaces + 1)
            < (BigInteger)decimal.MaxValue);

    // Repeated evidence

    [Fact]
    public void The_same_evidence_on_both_routes_is_refused()
    {
        CaseLabel[] labels =
        [
            .. Lots("50.00", "60.01"), A(0, 1, "50.00", "A0-1b"), B(1, 2, "60.01"), B(0, 1, "50.00"),
        ];

        // One label in both routes. It would cancel in the difference, but add 0.01 to the limit.
        Assert.Throws<ArgumentException>(() => Compare(labels, "A0-1 A1-2", "A0-1 B1-2"));
        // Another label for the same length on the same side is the same evidence.
        Assert.Throws<ArgumentException>(() => Compare(labels, "A0-1 A1-2", "A0-1b B1-2"));
        // The other side is separate evidence.
        Assert.Equal(0.02m, Result(labels, "A0-1 A1-2", "B0-1 B1-2").RoundingLimit);
    }

    [Theory]
    [InlineData("A0-1")]
    [InlineData("A0-1b")]
    public void The_finest_of_equal_values_counts_whichever_was_supplied(string used)
    {
        var result = Result([A(0, 1, "50.0"), A(0, 1, "50.00", "A0-1b"), A(1, 2, "60.01"), B(0, 2, "110.05")], $"{used} A1-2", "B0-2");

        Assert.Equal((0.04m, 0.015m, Severity.High), (result.Difference, result.RoundingLimit, result.Severity));
        Assert.Equal([used == "A0-1" ? "A0-1b" : "A0-1"], result.AlsoShownBy.Select(s => s.ObjectId));
    }

    [Fact]
    public void A_finer_label_on_the_other_side_or_with_an_assumed_extent_does_not_count()
    {
        CaseLabel[] labels =
        [
            A(0, 1, "50.0"), A(0, 1, "50.00", "assumed").Assumed(), B(0, 1, "50.00"), A(1, 2, "60.01"), B(0, 2, "110.05"),
        ];

        Assert.Equal((0.06m, ArithmeticOutcome.CompatibleWithRounding),
            (Result(labels, "A0-1 A1-2", "B0-2").RoundingLimit, Result(labels, "A0-1 A1-2", "B0-2").Outcome));
        Assert.Empty(Result(labels, "A0-1 A1-2", "B0-2").AlsoShownBy);
    }

    // Disputes

    [Fact]
    public void Different_values_are_never_chosen_from()
    {
        CaseLabel[] labels = [A(0, 1, "50.0"), A(0, 1, "50.01", "A0-1b"), A(1, 2, "60.01"), B(0, 2, "110.02"), B(0, 1, "50.02"), B(1, 2, "60.00")];

        foreach (var used in new[] { "A0-1", "A0-1b" })
        {
            var comparison = Compare(labels, $"{used} A1-2", "B0-2");
            Assert.Equal(["A0-1", "A0-1b"], Assert.IsType<UnresolvedResult>(comparison.Evaluation).DisputedSources.Select(s => s.ObjectId));
            Assert.Equal(AdjustmentBlockers.Unresolved, comparison.AdjustmentBlockers);
        }
        // Side B does not dispute itself, so on its own it is compared.
        Assert.Equal(ArithmeticOutcome.Agrees, Result(labels, "B0-1 B1-2", "B0-2").Outcome);
        // A mixed chain could use the value of either side, so there every different value counts.
        Assert.Equal(["A0-1", "A0-1b", "A1-2", "B0-1", "B1-2"],
            Assert.IsType<UnresolvedResult>(Compare(labels, "B0-1 A1-2", "B0-2").Evaluation).DisputedSources.Select(s => s.ObjectId));
    }

    // Assumed extents

    [Theory]
    [InlineData("225.02", "0.01", ArithmeticOutcome.CompatibleWithRounding, false)]
    [InlineData("275.01", "50.00", ArithmeticOutcome.NotExplainedByRounding, true)]
    public void An_assumed_extent_limits_the_severity_but_not_the_facts(string overall, string difference, ArithmeticOutcome outcome, bool limited)
    {
        CaseLabel[] labels = [.. Lots("50.00", "60.01", "75.00", "40.00"), B(0, 4, overall).Assumed()];
        var comparison = Compare(labels, "A0-1 A1-2 A2-3 A3-4", "B0-4");
        var result = (ArithmeticResult)comparison.Evaluation;

        Assert.Equal((Severity.Warning, RelationshipConfidence.Low, AdjustmentBlockers.AssumedExtent),
            (result.Severity, comparison.Confidence, comparison.AdjustmentBlockers));
        Assert.Equal((decimal.Parse(difference, CultureInfo.InvariantCulture), 0.025m, outcome, limited),
            (result.Difference, result.RoundingLimit, result.Outcome, result.SeverityLimitedByAssumption));
    }

    [Fact]
    public void An_assumed_label_cannot_take_the_place_of_an_established_one()
    {
        CaseLabel[] labels = [.. Lots("50.00", "60.01"), A(1, 2, "61.00", "assumed").Assumed(), B(0, 2, "110.01")];

        Assert.Throws<ArgumentException>(() => Compare(labels, "A0-1 assumed", "B0-2"));
        // Nor does it dispute it.
        Assert.Equal((ArithmeticOutcome.Agrees, RelationshipConfidence.Normal),
            (Result(labels, "A0-1 A1-2", "B0-2").Outcome, Compare(labels, "A0-1 A1-2", "B0-2").Confidence));
    }

    [Fact]
    public void Mixed_chains_refuse_assumed_extents() =>
        Assert.Throws<ArgumentException>(() => Compare([A(0, 1, "50.00"), B(1, 2, "60.01").Assumed(), A(0, 2, "110.01")], "A0-1 B1-2", "A0-2"));

    // Mistakes by the calling code never become a result

    [Fact]
    public void Labels_of_another_line_and_different_units_are_refused()
    {
        CaseLabel[] labels = [A(0, 1, "100.00"), B(0, 1, "100.00") with { Unit = LengthUnit.Meters }];
        Assert.Throws<ArgumentException>(() => Compare(labels, "A0-1", "B0-1"));

        var line = new TestLine([.. At(0, 100)], [A(0, 1, "100.00"), B(0, 1, "100.00")]).ToLine();
        var other = new TestLine([.. At(0, 100)], [A(0, 1, "100.01"), B(0, 1, "100.00")]).ToLine();
        Assert.Throws<ArgumentException>(() => ComparisonArithmetic.Evaluate(line,
            other.Dimensions.Select(d => Route.Create(other, other.Points[0].Id, [d]))));
    }

    [Fact]
    public void Trailing_zeros_in_the_supplied_number_change_nothing()
    {
        var labels = new[] { 100.0000000000000000000000000m, 100.00m }.Select((value, i) => new Dimension(
            CaseLabel.SourceOf($"{i}"), Extent.Established(CaseLabel.PointOf(0), CaseLabel.PointOf(1), "Synthetic"), LineSide.A,
            new MeasuredValue(new DisplayedValue(value, 2, LengthUnit.Feet, "100.00"), MeasuredMarking.Inferred)));
        var line = DimensionedLine.Create("EXAMPLE-LINE", At(0, 100).Select(p => new LinePoint(CaseLabel.PointOf(p.Item1), p.Item2)), labels);
        var result = (ArithmeticResult)ComparisonArithmetic.Evaluate(line, line.Dimensions.Select(d => Route.Create(line, line.Points[0].Id, [d]))).Evaluation;

        Assert.Equal((ArithmeticOutcome.Agrees, Severity.None, 0.01m), (result.Outcome, result.Severity, result.RoundingLimit));
    }
}
