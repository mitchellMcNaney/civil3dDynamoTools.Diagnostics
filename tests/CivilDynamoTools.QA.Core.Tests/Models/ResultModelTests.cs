using CivilDynamoTools.QA.Core.Lines;
using CivilDynamoTools.QA.Core.Results;
using static CivilDynamoTools.QA.Core.Tests.Models.Make;

namespace CivilDynamoTools.QA.Core.Tests.Models;

/// <summary>
/// The result types must refuse misleading results, whatever later produces them. Nothing here calculates.
/// </summary>
public class ResultModelTests
{
    private static readonly ArithmeticResult Agreement = new(0m, 0.015m, ArithmeticOutcome.Agrees, Severity.None);

    private static Dimension Assumed(string id, int from, int to, decimal value, LineSide side) =>
        new(Source(id), Extent.Assumed(P(from), P(to), "Synthetic"), side, Measured(value));

    private static Route Chain(DimensionedLine line, int start, params string[] ids) =>
        Route.Create(line, P(start), ids.Select(id => line.Dimensions.Single(d => d.Source.ObjectId == id)));

    [Fact]
    public void A_route_has_no_gaps_overlaps_or_steps_back()
    {
        var line = Line(Label("a", 0, 1, 50m), Label("b", 1, 2, 60.01m), Label("c", 2, 3, 75m), Label("ab", 0, 2, 110.01m));

        Assert.Equal(P(3), Chain(line, 0, "a", "b", "c").End);
        Assert.Throws<ArgumentException>(() => Chain(line, 0, "a", "c"));
        Assert.Throws<ArgumentException>(() => Chain(line, 0, "ab", "b"));
        Assert.Throws<ArgumentException>(() => Chain(line, 0, "ab", "b", "c"));
        Assert.Throws<ArgumentException>(() => Chain(line, 1, "a"));
        Assert.Throws<ArgumentException>(() => Chain(line, 0));
    }

    [Fact]
    public void A_route_uses_only_measured_labels_of_its_line_with_known_extents_in_one_unit()
    {
        var meters = new MeasuredValue(new DisplayedValue(18.29m, 2, LengthUnit.Meters, "18.29 m"), MeasuredMarking.Inferred);
        var line = Line(
            Label("a", 0, 1, 50m),
            new Dimension(Source("p"), Between(1, 2), LineSide.A, measured: null, platted: Feet(60.01m)),
            new Dimension(Source("m"), Between(1, 2), LineSide.A, meters),
            new Dimension(Source("u"), Extent.Unknown("Not shown"), LineSide.A, Measured(60.01m)));

        Assert.Throws<ArgumentException>(() => Chain(line, 0, "a", "p"));
        Assert.Throws<ArgumentException>(() => Chain(line, 0, "a", "m"));
        Assert.Throws<ArgumentException>(() => Chain(line, 0, "u"));
        Assert.Throws<ArgumentException>(() => Route.Create(line, P(0), [Label("other", 0, 1, 50m)]));
    }

    [Fact]
    public void A_label_cannot_confirm_itself()
    {
        var line = Line(Label("a", 0, 1, 50m));

        Assert.Throws<ArgumentException>(() => Comparison.Create([Chain(line, 0, "a"), Chain(line, 0, "a")], Agreement));
        Assert.Throws<ArgumentException>(() => Comparison.Create([Chain(line, 0, "a")], Agreement));
    }

    [Fact]
    public void Routes_must_describe_the_same_length()
    {
        var line = Line(Label("a", 0, 1, 50m), Label("b", 0, 2, 110.01m));

        Assert.Throws<ArgumentException>(() => Comparison.Create([Chain(line, 0, "a"), Chain(line, 0, "b")], Agreement));
    }

    [Fact]
    public void Confidence_and_blockers_follow_from_the_evidence()
    {
        var line = Line(
            Label("a", 0, 1, 50m), Label("b", 1, 2, 60.01m),
            Label("known", 0, 2, 110.01m, LineSide.B),
            Label("unknown", 0, 2, 110.01m, LineSide.Unknown),
            Assumed("assumed", 0, 2, 110.01m, LineSide.B));
        Comparison Against(string id) => Comparison.Create([Chain(line, 0, "a", "b"), Chain(line, 0, id)], Agreement);

        Assert.Equal((RelationshipConfidence.Normal, AdjustmentBlockers.NoneInThisComparison),
            (Against("known").Confidence, Against("known").AdjustmentBlockers));
        Assert.Equal((RelationshipConfidence.Normal, AdjustmentBlockers.UnknownSide),
            (Against("unknown").Confidence, Against("unknown").AdjustmentBlockers));
        Assert.Equal((RelationshipConfidence.Low, AdjustmentBlockers.AssumedExtent),
            (Against("assumed").Confidence, Against("assumed").AdjustmentBlockers));
        Assert.False(Against("unknown").IsMixed);
    }

    [Theory]
    [InlineData(LineSide.A, false)]
    [InlineData(LineSide.B, true)]
    [InlineData(LineSide.Unknown, true)]
    public void A_mixed_comparison_is_marked_and_refuses_assumed_extents(LineSide second, bool mixed)
    {
        var line = Line(
            Label("a", 0, 1, 50m), Label("b", 1, 2, 60.01m, second),
            Label("whole", 0, 2, 110.01m, LineSide.B), Assumed("assumed", 0, 2, 110.01m, LineSide.B));

        Assert.Equal(mixed, Comparison.Create([Chain(line, 0, "a", "b"), Chain(line, 0, "whole")], Agreement).IsMixed);

        var error = Record.Exception(
            () => Comparison.Create([Chain(line, 0, "a", "b"), Chain(line, 0, "assumed")], Agreement));
        Assert.Equal(mixed, error is ArgumentException);
    }

    [Fact]
    public void A_contradiction_needs_the_same_established_extent_and_precision()
    {
        var line = Line(
            Label("1", 1, 2, 60.01m), Label("2", 1, 2, 60.02m, LineSide.B),
            new Dimension(Source("coarse"), Between(1, 2), LineSide.B, Measured(60.0m, 1)),
            Assumed("assumed", 1, 2, 60.02m, LineSide.B));
        var contradiction = new ArithmeticResult(0.01m, 0.01m, ArithmeticOutcome.MidpointUncertain, Severity.High, isContradiction: true);
        Comparison Against(string id) => Comparison.Create([Chain(line, 1, "1"), Chain(line, 1, id)], contradiction);

        Assert.Equal(AdjustmentBlockers.Contradiction, Against("2").AdjustmentBlockers);
        Assert.Throws<ArgumentException>(() => Against("coarse"));
        Assert.Throws<ArgumentException>(() => Against("assumed"));
    }

    [Fact]
    public void An_unresolved_comparison_names_all_disputed_labels()
    {
        var line = Line(
            Label("1", 1, 2, 60.01m), Label("2", 1, 2, 60.02m), Label("3", 2, 3, 75m), Label("4", 1, 3, 135.01m, LineSide.B));
        Route[] routes = [Chain(line, 1, "1", "3"), Chain(line, 1, "4")];

        var comparison = Comparison.Create(routes, new UnresolvedResult([Source("2"), Source("1")]));

        AssertSameItems([Source("1"), Source("2")], Assert.IsType<UnresolvedResult>(comparison.Evaluation).DisputedSources);
        Assert.Equal(AdjustmentBlockers.Unresolved, comparison.AdjustmentBlockers);
        Assert.Throws<ArgumentException>(() => new UnresolvedResult([Source("1"), Source("1")]));
        Assert.Throws<ArgumentException>(() => Comparison.Create(routes, new UnresolvedResult([Source("8"), Source("9")])));
    }

    [Theory]
    [InlineData(0.01, ArithmeticOutcome.Agrees, Severity.None)]
    [InlineData(0.01, ArithmeticOutcome.CompatibleWithRounding, Severity.None)]
    [InlineData(0.01, ArithmeticOutcome.CompatibleWithRounding, Severity.Informational)]
    [InlineData(5.01, ArithmeticOutcome.NotExplainedByRounding, Severity.Warning)]
    [InlineData(0.01, ArithmeticOutcome.CompatibleWithRounding, Severity.High)]
    [InlineData(0, ArithmeticOutcome.CompatibleWithRounding, Severity.Warning)]
    [InlineData(0, ArithmeticOutcome.Agrees, Severity.Warning)]
    public void A_difference_cannot_be_hidden_or_misstated(double difference, ArithmeticOutcome outcome, Severity severity) =>
        Assert.Throws<ArgumentException>(() => new ArithmeticResult((decimal)difference, 0.02m, outcome, severity));

    public static TheoryData<EvaluationCoverage, DifferenceStatus, bool, bool> EveryLineState()
    {
        var data = new TheoryData<EvaluationCoverage, DifferenceStatus, bool, bool>();
        foreach (var coverage in Enum.GetValues<EvaluationCoverage>())
            foreach (var differences in Enum.GetValues<DifferenceStatus>())
                foreach (var assumed in new[] { false, true })
                    foreach (var close in new[] { false, true })
                        data.Add(coverage, differences, assumed, close);
        return data;
    }

    [Theory]
    [MemberData(nameof(EveryLineState))]
    public void Every_reservation_is_named_and_no_line_agrees_without_one(
        EvaluationCoverage coverage, DifferenceStatus differences, bool assumed, bool close)
    {
        var possible = coverage == EvaluationCoverage.None
            ? differences == DifferenceStatus.NotTested && !assumed
            : differences != DifferenceStatus.NotTested;
        CoverageLimitation[] limitations = coverage == EvaluationCoverage.Full
            ? []
            : [new(CoverageLimitationKind.StretchNotDimensioned, [], new PointPair(P(1), P(2)))];
        PointPair[] closePoints = close ? [new(P(1), P(2))] : [];
        LineAssessment Create() => new(coverage, differences, assumed, limitations, closePoints);

        if (!possible)
        {
            Assert.Throws<ArgumentException>(Create);
            return;
        }

        // Step 6B adds the missing answer. Until then the last one is always there, also on the line that looks perfect.
        List<LineReservation> expected = [];
        if (coverage != EvaluationCoverage.Full) expected.Add(LineReservation.CoverageIncomplete);
        if (differences == DifferenceStatus.Found) expected.Add(LineReservation.DifferencesFound);
        if (assumed) expected.Add(LineReservation.ReliesOnAssumedExtents);
        if (close) expected.Add(LineReservation.ClosePoints);
        expected.Add(LineReservation.ConsistencyNotChecked);
        AssertSameItems(expected, Create().Reservations);
        Assert.False(Create().AgreesWithoutReservation);
    }

    [Fact]
    public void Incomplete_coverage_always_gives_a_reason()
    {
        Assert.Throws<ArgumentException>(
            () => new LineAssessment(EvaluationCoverage.Partial, DifferenceStatus.NoneFound, false, [], []));
        Assert.Throws<ArgumentException>(
            () => new LineAssessment(EvaluationCoverage.Full, DifferenceStatus.NoneFound, false,
                [new(CoverageLimitationKind.UnknownExtent, [Source("1")])], []));
        Assert.Throws<ArgumentException>(() => new CoverageLimitation(CoverageLimitationKind.UnknownExtent, []));
    }
}
