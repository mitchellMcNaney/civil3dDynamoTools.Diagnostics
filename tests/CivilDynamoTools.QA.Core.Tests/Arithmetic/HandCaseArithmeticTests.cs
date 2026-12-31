using CivilDynamoTools.QA.Core.Arithmetic;
using CivilDynamoTools.QA.Core.Lines;
using CivilDynamoTools.QA.Core.Results;
using CivilDynamoTools.QA.Core.Tests.Reference;
using CivilDynamoTools.QA.Core.Tests.ReferenceCases;

namespace CivilDynamoTools.QA.Core.Tests.Arithmetic;

/// <summary>
/// The production arithmetic on the hand-worked cases. The comparisons are SUPPLIED by the cases. Nothing here
/// shows that production can find them, or that it can judge a line.
/// </summary>
public class HandCaseArithmeticTests
{
    public static TheoryData<string> Ids => [.. Cases.All.Select(c => c.Id)];

    private static ReferenceCase Get(string id) => Cases.All.Single(c => c.Id == id);

    private static string[] Keys(string text) => text.Split(' ', StringSplitOptions.RemoveEmptyEntries);

    [Theory]
    [MemberData(nameof(Ids))]
    public void Every_supplied_comparison_gives_the_hand_worked_result(string id)
    {
        var c = Get(id);
        var line = c.ToLine();

        foreach (var x in c.Comparisons.Concat(c.EquivalentList ?? []))
        {
            var comparison = ComparisonArithmetic.Evaluate(line, HandCaseCheck.RoutesOf(line, x.Start, x.End, x.Routes));
            var result = Assert.IsType<ArithmeticResult>(comparison.Evaluation);

            Assert.Equal((x.Difference, x.Limit, x.Outcome, x.Severity, x.Contradiction),
                (result.Difference, result.RoundingLimit, result.Outcome, result.Severity, result.IsContradiction));
            Assert.Equal((x.Mixed, x.Confidence, x.Blockers), (comparison.IsMixed, comparison.Confidence, comparison.AdjustmentBlockers));
            if (x.Totals.Length == 2)
                Assert.Equal(x.Totals[0] - x.Totals[1], result.SignedDifference);
            if (x.DecidingPair is not null)
                Assert.Equal(Keys(x.DecidingPair), new[] { result.Pairs[0].First.ObjectId, result.Pairs[0].Second.ObjectId });
        }

        foreach (var x in c.Unresolved)
        {
            var comparison = ComparisonArithmetic.Evaluate(line, HandCaseCheck.RoutesOf(line, x.Start, x.End, x.Routes));
            Assert.Equal(Keys(x.Disputed).Select(CaseLabel.SourceOf).Order(),
                Assert.IsType<UnresolvedResult>(comparison.Evaluation).DisputedSources.AsEnumerable());
        }
    }

    [Fact]
    public void The_cases_contain_comparisons_of_every_kind()
    {
        // Otherwise the test above could pass because it checks nothing.
        Assert.Equal(Enum.GetValues<ArithmeticOutcome>(), Cases.All.SelectMany(c => c.Comparisons).Select(x => x.Outcome).Distinct().Order());
        Assert.Equal(Enum.GetValues<Severity>(), Cases.All.SelectMany(c => c.Comparisons).Select(x => x.Severity).Distinct().Order());
        Assert.True(Cases.All.Count(c => c.Unresolved.Length > 0) >= 5);
    }

    // What this step cannot solve. See docs/milestone-1-consistency-design.md.

    /// <summary>
    /// These lines are impossible, or possible only with suitable midpoints. Not one allowed comparison is High, so
    /// no better choice of comparisons can show it either.
    /// </summary>
    [Theory]
    [InlineData("51")]
    [InlineData("59a")]
    [InlineData("59b")]
    [InlineData("59c")]
    [InlineData("59d")]
    [InlineData("63a")]
    [InlineData("63b")]
    public void No_single_comparison_shows_that_these_labels_cannot_all_be_right(string id)
    {
        var line = Get(id).ToLine();
        var comparisons = EveryAllowedComparison(line);

        Assert.NotEmpty(comparisons);
        Assert.NotEqual(LineConsistency.Possible, Get(id).Consistency!.Status);
        Assert.All(comparisons, c => Assert.NotEqual(Severity.High, ((ArithmeticResult)c.Evaluation).Severity));
    }

    /// <summary>
    /// Here one comparison is High, but it follows from the ones listed. Which are listed is not decided by the
    /// arithmetic, so the severity of the LINE is not either.
    /// </summary>
    [Theory]
    [InlineData("56", "A0-1 A1-2 A2-3 A3-4", "A0-4")]
    [InlineData("62", "A0-1 A1-2 A2-3", "A0-3")]
    [InlineData("64a", "A0-1 A1-2 A2-3", "A0-3")]
    public void In_these_cases_only_a_comparison_that_is_not_listed_shows_it(string id, string one, string other)
    {
        var c = Get(id);
        var line = c.ToLine();

        Assert.All(c.Comparisons, x => Assert.Equal(Severity.Warning, x.Severity));
        var direct = ComparisonArithmetic.Evaluate(line, new[] { one, other }.Select(route => Route.Create(
            line, CaseLabel.PointOf(0), Keys(route).Select(key => line.Dimensions.Single(d => d.Source.ObjectId == key)))));
        Assert.Equal(Severity.High, ((ArithmeticResult)direct.Evaluation).Severity);
    }

    private static List<Comparison> EveryAllowedComparison(DimensionedLine line) =>
        [.. new ReferenceEngine().Analyze(line).Evaluated.Select(p => ComparisonArithmetic.Evaluate(line, HandCaseCheck.ToRoutes(line, p)))];
}
