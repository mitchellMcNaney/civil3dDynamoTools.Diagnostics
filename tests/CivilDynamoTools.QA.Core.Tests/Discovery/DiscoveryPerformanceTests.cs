using System.Diagnostics;
using System.Globalization;
using CivilDynamoTools.QA.Core.Discovery;
using CivilDynamoTools.QA.Core.Lines;
using CivilDynamoTools.QA.Core.Results;
using CivilDynamoTools.QA.Core.Tests.Reference;
using CivilDynamoTools.QA.Core.Tests.ReferenceCases;
using Xunit.Abstractions;
using static CivilDynamoTools.QA.Core.Tests.ReferenceCases.Notation;

namespace CivilDynamoTools.QA.Core.Tests.Discovery;

/// <summary>
/// Large lines, without the reference implementation. The number of comparisons is worked out by hand and checked. Times
/// are printed, and only a very generous limit fails: a slow computer must not break the tests.
/// </summary>
[Trait("Category", "Exhaustive")]
public class DiscoveryPerformanceTests(ITestOutputHelper output)
{
    private static string Shown(double feet) => feet.ToString("F2", CultureInfo.InvariantCulture);

    /// <summary>Points 10 ft apart. Every label shows its exact length.</summary>
    internal static DimensionedLine LineOf(int points, IEnumerable<(LineSide Side, int From, int To)> labels) =>
        new TestLine([.. Enumerable.Range(0, points).Select(i => (i, 10.0 * i))],
            [.. labels.Select((l, i) => new CaseLabel($"{l.Side}{l.From}-{l.To}#{i}", l.Side, l.From, l.To, Shown(10.0 * (l.To - l.From))))]).ToLine();

    internal static IEnumerable<(LineSide, int, int)> Row(LineSide side, int count, int each = 1) =>
        Enumerable.Range(0, count).Select(i => (side, i * each, (i + 1) * each));

    internal static IEnumerable<(LineSide, int, int)> EveryExtent(LineSide side, int points) =>
        from start in Enumerable.Range(0, points) from end in Enumerable.Range(start + 1, points - start - 1) select (side, start, end);

    private ComparisonSearch Measure(string what, DimensionedLine line)
    {
        ComparisonSearch search = null!;
        double first = 0, best = double.MaxValue;
        long allocated = 0;
        for (var run = 0; run < 3; run++)
        {
            var before = GC.GetAllocatedBytesForCurrentThread();
            var watch = Stopwatch.StartNew();
            search = ComparisonFinder.Find(line);
            var time = watch.Elapsed.TotalMilliseconds;
            allocated = GC.GetAllocatedBytesForCurrentThread() - before;
            if (run == 0) first = time;
            best = Math.Min(best, time);
        }
        output.WriteLine(string.Create(CultureInfo.InvariantCulture,
            $"{what} | {line.Points.Length:N0} | {line.Dimensions.Length:N0} | {search.Comparisons.Length:N0} | {search.Comparisons.Count(c => c.Evaluation is UnresolvedResult):N0} | {first:N1} | {best:N1} | {allocated / 1_048_576.0:N1}"));
        Assert.True(best < 60_000, $"{what} takes {best} ms");
        return search;
    }

    [Fact]
    public void Large_lines()
    {
        // The first call includes loading and compiling.
        Measure("Cold start: 10 lots and an overall", LineOf(11, [.. Row(LineSide.A, 10), (LineSide.B, 0, 10)]));

        void Expect(int comparisons, string what, DimensionedLine line)
        {
            var search = Measure(what, line);
            Assert.True(search.IsComplete);
            Assert.Equal(comparisons, search.Comparisons.Length);
            // Every label shows its true length.
            Assert.All(search.Comparisons, c => Assert.Equal(0, ((ArithmeticResult)c.Evaluation).Difference));
        }

        foreach (var lots in new[] { 100, 1_000, 10_000 })
            Expect(1, $"{lots:N0} lots and an overall", LineOf(lots + 1, [.. Row(LineSide.A, lots), (LineSide.B, 0, lots)]));

        // Lots of 20 ft against lots of 30 ft: they meet every 60 ft.
        foreach (var size in new[] { 100, 1_000 })
            Expect(size, $"Opposing rows that meet {size:N0} times", LineOf(6 * size + 1, [.. Row(LineSide.A, 3 * size, 2), .. Row(LineSide.B, 2 * size, 3)]));

        // Each subtotal is the one before it and one lot.
        foreach (var lots in new[] { 100, 1_000, 3_000 })
            Expect(lots - 1, $"{lots:N0} lots with a running total at each", LineOf(lots + 1, [.. Row(LineSide.A, lots), .. Enumerable.Range(2, lots - 1).Select(i => (LineSide.A, 0, i))]));

        // The mirror image. Many labels then arrive at one point, which is different work.
        foreach (var lots in new[] { 100, 300, 1_000 })
            Expect(lots - 1, $"{lots:N0} lots with a remaining total at each", LineOf(lots + 1, [.. Row(LineSide.A, lots), .. Enumerable.Range(0, lots - 1).Select(i => (LineSide.A, i, lots))]));

        Expect(111, "1,000 lots in groups of 10, 100 and 1,000", LineOf(1_001,
            [.. Row(LineSide.A, 1_000), .. Row(LineSide.A, 100, 10), .. Row(LineSide.A, 10, 100), (LineSide.B, 0, 1_000)]));

        // Every extent on one side: labels - points + 1.
        foreach (var points in new[] { 30, 60, 120 })
            Expect((points - 1) * (points - 2) / 2, $"Every extent of {points} points on one side", LineOf(points, EveryExtent(LineSide.A, points)));
        Expect(1_770 + 2 * 1_711, "Every extent of 60 points on both sides", LineOf(60, [.. EveryExtent(LineSide.A, 60), .. EveryExtent(LineSide.B, 60)]));

        // 2 to the power of 1,000 chains. Each pair of lots can be passed in two ways.
        Expect(1_000, "1,000 places with two ways around", LineOf(3_001, Enumerable.Range(0, 1_000).SelectMany(i => new[]
        {
            (LineSide.A, 3 * i, 3 * i + 1), (LineSide.A, 3 * i + 1, 3 * i + 3), (LineSide.A, 3 * i, 3 * i + 2), (LineSide.A, 3 * i + 2, 3 * i + 3),
        })));

        foreach (var count in new[] { 10_000, 100_000 })
            Expect(1, $"{count:N0} labels on one extent", LineOf(2, Enumerable.Repeat((LineSide.A, 0, 1), count)));

        // Starts that do not lead to each other. Every pair of a start and an end needs its own comparison.
        foreach (var size in new[] { 30, 60, 120 })
            Expect(size * size, $"{size} starts and {size} ends through the same two points", LineOf(2 * size + 2, StartsAndEnds(size)));
    }

    internal static IEnumerable<(LineSide, int, int)> StartsAndEnds(int size) => Enumerable.Range(0, size).SelectMany(i => new[]
    {
        (LineSide.A, i, size), (LineSide.A, i, size + 1), (LineSide.A, size, size + 2 + i), (LineSide.A, size + 1, size + 2 + i),
    });

    /// <summary>A second label for the same extent, 0.01 longer.</summary>
    internal static Dimension Changed(Dimension d) => new(new SourceId("EXAMPLE-DRAWING", d.Source.ObjectId + "x", "Distance"), d.Extent, d.Side,
        new MeasuredValue(new DisplayedValue(d.Measured!.Displayed.Value + 0.01m, 2, LengthUnit.Feet, "changed"), MeasuredMarking.Inferred));

    internal static Dimension Assumed(Dimension d) => d.Extent is SpanExtent span
        ? new(d.Source, Extent.Assumed(span.Ends.First, span.Ends.Second, "Synthetic"), d.Side, d.Measured) : d;

    [Fact]
    public void Large_lines_with_disputes_and_assumptions()
    {
        DimensionedLine With(DimensionedLine line, Func<Dimension, int, IEnumerable<Dimension>> change) =>
            DimensionedLine.Create(line.Id, line.Points, line.Dimensions.SelectMany((d, i) => change(d, i)));
        void Run(string what, DimensionedLine line)
        {
            Assert.True(Measure($"{what}, every 10th disputed", With(line, (d, i) => i % 10 == 0 ? [d, Changed(d)] : [d])).IsComplete);
            Assert.True(Measure($"{what}, every 10th assumed", With(line, (d, i) => [i % 10 == 0 ? Assumed(d) : d])).IsComplete);
        }

        Run("1,000 lots with running totals", LineOf(1_001, [.. Row(LineSide.A, 1_000), .. Enumerable.Range(2, 999).Select(i => (LineSide.A, 0, i))]));
        Run("Every extent of 30 points on both sides", LineOf(30, [.. EveryExtent(LineSide.A, 30), .. EveryExtent(LineSide.B, 30)]));
        Run("Every extent of 60 points on both sides", LineOf(60, [.. EveryExtent(LineSide.A, 60), .. EveryExtent(LineSide.B, 60)]));
        Run("Opposing rows that meet 1,000 times", LineOf(6_001, [.. Row(LineSide.A, 3_000, 2), .. Row(LineSide.B, 2_000, 3)]));
    }

    [Fact]
    public void Lines_where_every_extent_is_disputed()
    {
        void Run(string what, DimensionedLine line) => Assert.True(Measure($"{what}, all disputed", DimensionedLine.Create(line.Id, line.Points,
            line.Dimensions.SelectMany(d => new[] { d, Changed(d) }))).IsComplete);

        foreach (var lots in new[] { 100, 300 })
            Run($"{lots} lots with running totals", LineOf(lots + 1, [.. Row(LineSide.A, lots), .. Enumerable.Range(2, lots - 1).Select(i => (LineSide.A, 0, i))]));
        foreach (var points in new[] { 10, 20, 30 })
            Run($"Every extent of {points} points on both sides", LineOf(points, [.. EveryExtent(LineSide.A, points), .. EveryExtent(LineSide.B, points)]));
        foreach (var size in new[] { 10, 30 })
            Run($"{size} starts and {size} ends", LineOf(2 * size + 2, StartsAndEnds(size)));
        Run("Opposing rows that meet 300 times", LineOf(1_801, [.. Row(LineSide.A, 900, 2), .. Row(LineSide.B, 600, 3)]));
    }

    [Fact]
    public void A_line_that_exceeds_the_limit()
    {
        var search = Measure("400 starts and 400 ends", LineOf(802, StartsAndEnds(400)));
        Assert.False(search.IsComplete);
        Assert.Equal(SearchLimits.Default.Comparisons, search.Comparisons.Length);
    }

    [Fact]
    public void An_ordinary_drawing()
    {
        var lines = Enumerable.Range(0, 2_000).Select(_ => LineOf(11, [.. Row(LineSide.A, 10), (LineSide.B, 0, 10)])).ToList();
        for (var run = 0; run < 2; run++)
        {
            var watch = Stopwatch.StartNew();
            var comparisons = lines.Sum(line => ComparisonFinder.Find(line).Comparisons.Length);
            output.WriteLine($"2,000 lines with 11 labels each: {watch.ElapsedMilliseconds} ms");
            Assert.Equal(2_000, comparisons);
        }
    }
}
