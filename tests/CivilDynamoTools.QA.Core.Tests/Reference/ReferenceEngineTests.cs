using CivilDynamoTools.QA.Core.Lines;
using CivilDynamoTools.QA.Core.Results;
using CivilDynamoTools.QA.Core.Tests.ReferenceCases;
using static CivilDynamoTools.QA.Core.Tests.ReferenceCases.Notation;

namespace CivilDynamoTools.QA.Core.Tests.Reference;

/// <summary>
/// The reference implementation against results that were worked out without it. These tests say nothing about a
/// production engine: there is none yet.
/// </summary>
public class ReferenceEngineTests
{
    private static readonly ReferenceEngine Engine = new();

    public static TheoryData<string> Ids => [.. Cases.All.Select(c => c.Id)];

    private static ReferenceCase Get(string id) => Cases.All.Single(c => c.Id == id);

    private static Analysis Analyze(double[] stations, params CaseLabel[] labels) =>
        Engine.Analyze(new ReferenceCase("test", "test")
        {
            Points = At(stations), Labels = labels, Why = "test",
            Coverage = default, Differences = default, AgreesWithoutReservation = false,
        }.ToLine());

    [Theory]
    [MemberData(nameof(Ids))]
    public void It_agrees_with_the_hand_worked_case(string id)
    {
        var analysis = Engine.Analyze(Get(id).ToLine());

        Assert.Empty(HandCaseCheck.Differences(Get(id), analysis, Engine.Assess(analysis)));
    }

    [Fact]
    public void Only_the_five_known_cases_pass_here_although_their_labels_cannot_all_be_right() =>
        Assert.Equal(["59a", "59b", "59c", "59d", "63b"], Cases.All
            .Where(c => Engine.Assess(Engine.Analyze(c.ToLine())).PassesLocalChecks && !c.AgreesWithoutReservation)
            .Select(c => c.Id));

    // Complete lists, written out by hand. The cases above need only some of the comparisons to be listed.

    [Fact]
    public void Case_41a_has_exactly_these_two_comparisons() =>
        AssertSame(["A0-2 A2-4 = B0-3 B3-4", "A1-2 A2-4 = B1-3 B3-4"], Engine.Analyze(Get("41a").ToLine()).Pairs);

    [Fact]
    public void Case_49_has_exactly_these_three_comparisons() =>
        // The two longer mixed routes share A0-1 and A3-4, so they are not compared with each other.
        AssertSame(
            ["A1-2 B2-3 = B1-3", "A0-1 A1-2 B2-3 A3-4 = B0-4", "A0-1 B1-3 A3-4 = B0-4"],
            Engine.Analyze(Get("49").ToLine()).Pairs);

    [Fact]
    public void Every_level_is_listed_when_totals_are_nested()
    {
        // Each half can be read as lots or as a subtotal. That gives 4 ways to the overall, each compared with it,
        // and 2 pairs among them that share no label.
        var analysis = Analyze([0, 10, 20, 30, 40],
            A(0, 1, "10.00"), A(1, 2, "10.00"), A(2, 3, "10.00"), A(3, 4, "10.00"),
            A(0, 2, "20.00"), A(2, 4, "20.00"), A(0, 4, "40.00"));

        AssertSame(
            [
                "A0-1 A1-2 = A0-2", "A2-3 A3-4 = A2-4",
                "A0-1 A1-2 A2-3 A3-4 = A0-2 A2-4", "A0-1 A1-2 A2-4 = A0-2 A2-3 A3-4",
                "A0-1 A1-2 A2-3 A3-4 = A0-4", "A0-1 A1-2 A2-4 = A0-4", "A0-2 A2-3 A3-4 = A0-4", "A0-2 A2-4 = A0-4",
            ],
            analysis.Evaluated);
        Assert.Equal(3, RowSpan.RankOf(analysis.Evaluated.Select(p => p.Row)));
        Assert.Equal(3, ReferenceEngine.IndependentLoops(analysis.Labels));
    }

    /// <summary>The same comparisons, in any order and with either route first.</summary>
    private static void AssertSame(string[] expected, IEnumerable<PairOfRoutes> pairs)
    {
        static IEnumerable<string> Sorted(IEnumerable<string> texts) => texts
            .Select(text => string.Join(" = ", text.Split(" = ").Order(StringComparer.Ordinal))).Order(StringComparer.Ordinal);
        Assert.Equal(Sorted(expected), Sorted(pairs.Select(ReportChecker.Describe)));
    }
    // Rules that no hand-worked case covers in full

    [Fact]
    public void Comparisons_that_cannot_be_evaluated_are_told_apart()
    {
        var assumed = Analyze([0, 10, 20], A(0, 1, "10.00").Assumed(), B(1, 2, "10.00"), B(0, 2, "20.00"));
        var disputed = Analyze([0, 10, 20], A(0, 1, "10.00"), B(0, 1, "10.01"), A(1, 2, "10.00"), U(0, 2, "20.00"), B(1, 2, "10.00"));

        Assert.Equal(Verdict.Ineligible, Assert.Single(assumed.Pairs).Verdict);
        // Each side alone may be compared with the overall. Mixing them needs a choice, but then the result follows from
        // these two and the direct comparison of 10.00 with 10.01. Case 16 has one that does not follow.
        bool UsesOverall(PairOfRoutes p) => p.Labels.Any(l => l.Side == LineSide.Unknown);
        AssertSame(["A0-1 A1-2 = U0-2", "B0-1 B1-2 = U0-2"], disputed.Evaluated.Where(UsesOverall));
        AssertSame(["A0-1 B1-2 = U0-2", "B0-1 A1-2 = U0-2"],
            disputed.Pairs.Where(p => p.Verdict == Verdict.AlreadyKnown && UsesOverall(p)));
        Assert.Empty(disputed.Unresolved);
        Assert.NotEmpty(Engine.Analyze(Get("16").ToLine()).Unresolved);
    }

    [Fact]
    public void A_group_counts_as_a_contradiction_even_if_another_pair_is_further_off()
    {
        var line = Get("65") with { Labels = [A(0, 1, "60.01"), A(0, 1, "60.02", "A0-1b"), B(0, 1, "60.5")] };
        var analysis = Engine.Analyze(line.ToLine());

        Comparison Report(bool contradiction) => Comparison.Create(
            analysis.Line.Dimensions.Select(d => Route.Create(analysis.Line, CaseLabel.PointOf(0), [d])),
            new ArithmeticResult(0.49m, 0.055m, ArithmeticOutcome.NotExplainedByRounding, Severity.High, contradiction));

        Assert.Empty(ReportChecker.Check(analysis, [Report(true)]));
        Assert.Equal(Fault.WrongNumbers, Assert.Single(ReportChecker.Check(analysis, [Report(false)])).Fault);
    }

    [Fact]
    public void Lines_that_are_too_large_are_refused_instead_of_cut_short()
    {
        // Every extent of 11 points is labeled, which gives 2^9 ways from end to end.
        var labels = from start in Enumerable.Range(0, 11) from end in Enumerable.Range(start + 1, 10 - start) select A(start, end, "1.00");

        Assert.Throws<InvalidOperationException>(() => Analyze([.. Enumerable.Range(0, 11).Select(i => (double)i)], [.. labels]));
    }

    // Counting independent comparisons

    [Fact]
    public void Rank_counts_independent_rows_exactly()
    {
        Assert.Equal(0, RowSpan.RankOf([]));
        Assert.Equal(0, RowSpan.RankOf([[0, 0]]));
        Assert.Equal(1, RowSpan.RankOf([[1, -1], [-1, 1]]));
        Assert.Equal(2, RowSpan.RankOf([[1, -1, 0], [0, 1, -1], [1, 0, -1]]));
        // Not independent only because 2 x 3 = 6 exactly: rounding would be tempting here.
        Assert.Equal(2, RowSpan.RankOf([[2, 1, 0], [0, 3, 1], [2, 4, 1]]));
        Assert.Equal(3, RowSpan.RankOf([[2, 1, 0], [0, 3, 1], [2, 4, 2]]));
        Assert.Equal(3, RowSpan.RankOf([[1, 1, 0], [0, 1, 1], [1, 0, 1]]));
    }

    [Fact]
    public void Case_58_has_five_loops_but_only_four_independent_comparisons()
    {
        var analysis = Engine.Analyze(Get("58").ToLine());

        Assert.Equal(5, ReferenceEngine.IndependentLoops(analysis.Labels));
        Assert.Equal(4, RowSpan.RankOf(analysis.Evaluated.Select(p => p.Row)));
    }

    // Separation

    [Fact]
    public void The_reference_implementation_is_not_part_of_the_library() =>
        Assert.NotEqual(typeof(DimensionedLine).Assembly, typeof(ReferenceEngine).Assembly);
}
