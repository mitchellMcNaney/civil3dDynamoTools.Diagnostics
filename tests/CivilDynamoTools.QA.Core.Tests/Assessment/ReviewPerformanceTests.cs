using System.Diagnostics;
using System.Globalization;
using CivilDynamoTools.QA.Core.Assessment;
using CivilDynamoTools.QA.Core.Discovery;
using CivilDynamoTools.QA.Core.Lines;
using CivilDynamoTools.QA.Core.Results;
using Xunit.Abstractions;
using static CivilDynamoTools.QA.Core.Tests.Discovery.DiscoveryPerformanceTests;

namespace CivilDynamoTools.QA.Core.Tests.Assessment;

/// <summary>
/// What judging a large line adds to finding its comparisons. Times are printed, and only a very generous limit fails: a slow
/// computer must not break the tests.
/// </summary>
[Trait("Category", "Exhaustive")]
public class ReviewPerformanceTests(ITestOutputHelper output)
{
    private LineReview Measure(string what, DimensionedLine line)
    {
        LineReview review = null!;
        double finding = double.MaxValue, all = double.MaxValue;
        for (var run = 0; run < 3; run++)
        {
            var watch = Stopwatch.StartNew();
            ComparisonFinder.Find(line);
            finding = Math.Min(finding, watch.Elapsed.TotalMilliseconds);
            watch.Restart();
            review = LineReviewer.Review(line);
            all = Math.Min(all, watch.Elapsed.TotalMilliseconds);
        }
        output.WriteLine(string.Create(CultureInfo.InvariantCulture,
            $"{what} | {line.Dimensions.Length:N0} | {review.Issues.Sum(i => i.Comparisons.Length) + review.Unresolved.Length + review.Agreements.Length:N0} | {review.Issues.Length:N0} | {review.Assessment.Limitations.Length:N0} | {finding:N1} | {all:N1}"));
        Assert.True(all < 60_000, $"{what} takes {all} ms");
        return review;
    }

    private static DimensionedLine With(DimensionedLine line, Func<Dimension, int, IEnumerable<Dimension>> change) =>
        DimensionedLine.Create(line.Id, line.Points, line.Dimensions.SelectMany((d, i) => change(d, i)));

    [Fact]
    public void Large_lines()
    {
        var lots = LineOf(10_001, [.. Row(LineSide.A, 10_000), (LineSide.B, 0, 10_000)]);
        var totals = LineOf(1_001, [.. Row(LineSide.A, 1_000), .. Enumerable.Range(2, 999).Select(i => (LineSide.A, 0, i))]);
        var toTheEnd = LineOf(1_001, [.. Row(LineSide.A, 1_000), .. Enumerable.Range(0, 999).Select(i => (LineSide.A, i, 1_000))]);
        var dense = LineOf(60, [.. EveryExtent(LineSide.A, 60), .. EveryExtent(LineSide.B, 60)]);

        Assert.Equal(EvaluationCoverage.Full, Measure("10,000 lots and an overall", lots).Assessment.Coverage);
        Assert.Equal(EvaluationCoverage.Full, Measure("Every extent of 60 points, both sides", dense).Assessment.Coverage);

        // One wrong lot in each total after it: one issue with very many comparisons.
        var wrong = Measure("1,000 lots with a total to the end at each, lot 500 wrong", With(toTheEnd, (d, _) =>
            d.Extent is SpanExtent { Ends: var ends } && toTheEnd.PositionOf(ends.First) + toTheEnd.PositionOf(ends.Second) == 999 && d.Measured!.Displayed.Value == 10m ? [Changed(d)] : [d]));
        Assert.Equal(Severity.Warning, Assert.Single(wrong.Issues).Severity);

        foreach (var (name, line) in new[] { ("1,000 lots with a total from the start at each", totals), ("Every extent of 60 points, both sides", dense) })
        {
            Measure($"{name}, every 10th disputed", With(line, (d, i) => i % 10 == 0 ? [d, Changed(d)] : [d]));
            Measure($"{name}, every 10th assumed", With(line, (d, i) => [i % 10 == 0 ? Assumed(d) : d]));
            // Most comparisons fail, and share labels.
            Measure($"{name}, every 3rd off by 0.01", With(line, (d, i) => [i % 3 == 0 ? Changed(d) : d]));
        }

        var apart = Measure("2,000 pairs of labels that contradict each other", With(
            LineOf(2_001, [.. Row(LineSide.A, 2_000), .. Row(LineSide.B, 2_000)]), (d, _) => [d.Side == LineSide.B ? Changed(d) : d]));
        Assert.Equal(2_000, apart.Issues.Length);
        Assert.All(apart.Issues, i => Assert.Equal(2, i.SuggestedReviewLocations.Length));
    }

    /// <summary>Most work for the reasons: nothing is compared, and every label overlaps or contains many others.</summary>
    [Fact]
    public void Large_lines_where_nothing_fits()
    {
        var overlapping = Measure("3,000 labels, each over the start of the next 1,000", LineOf(4_001, Enumerable.Range(0, 3_000).Select(i => (LineSide.A, i, i + 1_000))));
        Assert.Single(overlapping.Assessment.Limitations, l => l.Kind == CoverageLimitationKind.LabelsDoNotFitTogether);

        var nested = Measure("3,000 labels inside each other", LineOf(6_001, Enumerable.Range(0, 3_000).Select(i => (LineSide.A, i, 6_000 - i))));
        Assert.Equal(EvaluationCoverage.None, nested.Assessment.Coverage);
    }

    [Fact]
    public void A_line_that_exceeds_the_limit()
    {
        var review = Measure("400 starts and 400 ends", LineOf(802, StartsAndEnds(400)));
        Assert.Contains(review.Assessment.Limitations, l => l.Kind == CoverageLimitationKind.ResourceLimit);
    }

    [Fact]
    public void An_ordinary_drawing()
    {
        // Every 20th line has an overall that is off.
        var lines = Enumerable.Range(0, 2_000).Select(i => LineOf(11, [.. Row(LineSide.A, 10), (LineSide.B, 0, 10)]))
            .Select((line, i) => i % 20 == 0 ? With(line, (d, _) => [d.Side == LineSide.B ? Changed(d) : d]) : line).ToList();
        for (var run = 0; run < 2; run++)
        {
            var watch = Stopwatch.StartNew();
            var issues = lines.Sum(line => LineReviewer.Review(line).Issues.Length);
            output.WriteLine($"2,000 lines with 11 labels each: {watch.ElapsedMilliseconds} ms");
            Assert.Equal(100, issues);
        }
    }
}
