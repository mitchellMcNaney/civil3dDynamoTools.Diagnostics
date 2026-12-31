using System.Diagnostics;
using CivilDynamoTools.QA.Core.Lines;
using CivilDynamoTools.QA.Core.Results;
using CivilDynamoTools.QA.Core.Tests.ReferenceCases;
using Xunit.Abstractions;
using static CivilDynamoTools.QA.Core.Tests.ReferenceCases.Notation;

namespace CivilDynamoTools.QA.Core.Tests.Reference;

/// <summary>
/// How large a line can be for the reference implementation. Times are only printed, because they depend on the
/// computer. They say nothing about the speed of a production engine.
/// </summary>
public class ReferenceLimitsTests(ITestOutputHelper output)
{
    private static readonly ReferenceEngine Engine = new();

    private Analysis Measure(string what, TestLine line)
    {
        var input = line.ToLine();
        var watch = Stopwatch.StartNew();
        var analysis = Engine.Analyze(input);
        output.WriteLine($"{what}: {line.Labels.Length} labels, {analysis.Pairs.Length} comparisons, {watch.ElapsedMilliseconds} ms");
        return analysis;
    }

    /// <summary>Generated, not worked out by hand. Case 65 is the hand-worked version.</summary>
    private static TestLine OneExtent(int labels) => new([.. At(0, 100)],
        [.. Enumerable.Range(0, labels).Select(i => A(0, 1, i % 100 == 7 ? "60.02" : i % 3 == 0 ? "60.0" : "60.01", $"L{i:D5}"))]);

    [Fact]
    public void Every_pair_in_a_group_of_200_labels_is_compared()
    {
        var analysis = Measure("One extent", OneExtent(200));

        Assert.Equal(200 * 199 / 2, analysis.Evaluated.Count());
        // Labels 7 and 107 show 60.02. Of the other 198, 67 show 60.0 and 131 show 60.01.
        Assert.Equal(2 * 131, analysis.Evaluated.Count(p => p.Arithmetic!.Contradiction));
        Assert.Equal(2 * 67 + 67 * 131, analysis.Evaluated.Count(p => p.Arithmetic!.Severity == Severity.Warning));
    }

    [Fact]
    public void The_models_keep_all_10000_labels_of_one_extent()
    {
        // The reference implementation would need 49,995,000 pairs here. See docs/milestone-1-proposal.md for a
        // way that needs none, which is not implemented.
        var watch = Stopwatch.StartNew();
        var line = OneExtent(10_000).ToLine();
        output.WriteLine($"10,000 labels read into the models: {watch.ElapsedMilliseconds} ms");

        Assert.Equal(10_000, line.Dimensions.Length);
        Assert.Equal(100, line.Dimensions.Count(d => d.Measured!.Displayed.Value == 60.02m));
    }

    [Theory]
    [InlineData(6)]
    [InlineData(7)]
    [InlineData(8)]
    [InlineData(9)]
    public void Lines_with_every_extent_labeled_on_one_side(int points)
    {
        var labels = from start in Enumerable.Range(0, points) from end in Enumerable.Range(start + 1, points - start - 1)
                     select A(start, end, $"{(end - start) * 10}.00");
        var analysis = Measure($"{points} points", new TestLine([.. At([.. Enumerable.Range(0, points).Select(i => i * 10.0)])], [.. labels]));

        // Every loop runs forward here, so all of them are checked: one for each label beyond a single chain.
        Assert.Equal((points - 1) * (points - 2) / 2, RowSpan.RankOf(analysis.Evaluated.Select(p => p.Row)));
        Assert.DoesNotContain(analysis.Evaluated, p => p.Fails);
    }
}