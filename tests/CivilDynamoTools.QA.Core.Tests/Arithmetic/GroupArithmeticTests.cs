using System.Diagnostics;
using CivilDynamoTools.QA.Core.Arithmetic;
using CivilDynamoTools.QA.Core.Lines;
using CivilDynamoTools.QA.Core.Results;
using CivilDynamoTools.QA.Core.Tests.Reference;
using CivilDynamoTools.QA.Core.Tests.ReferenceCases;
using Xunit.Abstractions;
using static CivilDynamoTools.QA.Core.Tests.ReferenceCases.Notation;

namespace CivilDynamoTools.QA.Core.Tests.Arithmetic;

/// <summary>
/// Groups of labels with the same extent. Production looks only at the smallest and largest values of each class, so
/// it is compared with a method that looks at every pair.
/// </summary>
public class GroupArithmeticTests(ITestOutputHelper output)
{
    private static Comparison Compare(IEnumerable<CaseLabel> labels)
    {
        var all = labels.ToList();
        var line = new TestLine([.. At(0, 100)], [.. all]).ToLine();
        var bySource = line.Dimensions.ToDictionary(d => d.Source.ObjectId);
        // In the order supplied. The line itself sorts them.
        return ComparisonArithmetic.Evaluate(line, all.Select(l => Route.Create(line, line.Points[0].Id, [bySource[l.Key]])));
    }

    /// <summary>The complete result as text, to compare results as a whole.</summary>
    private static string Describe(Comparison comparison)
    {
        var r = (ArithmeticResult)comparison.Evaluation;
        static string Numbers(ArithmeticResult r) =>
            FormattableString.Invariant($"{r.SignedDifference:F9} {r.RoundingLimit:F9} {r.Outcome} {r.Severity} {r.IsContradiction} {r.SeverityLimitedByAssumption}");
        return $"{Numbers(r)} {comparison.Confidence} {comparison.AdjustmentBlockers} | " +
            string.Join(" | ", r.Pairs.Select(p => $"{p.First.ObjectId} {p.Second.ObjectId} {p.ReliesOnAssumedExtent} {Numbers(p.Result)}"));
    }

    // Every pair, in whole billionths. Shares nothing with production or with the reference implementation.

    private sealed record Pair(CaseLabel First, CaseLabel Second)
    {
        private static long Billionths(decimal value) => (long)(value * 1_000_000_000m);
        private static long HalfPlace(CaseLabel l) => l.DecimalPlaces switch { 0 => 500_000_000, 1 => 50_000_000, 2 => 5_000_000, _ => 500_000 };

        public long Signed => Billionths(First.Value) - Billionths(Second.Value);
        public long Size => Math.Abs(Signed);
        public long Limit => HalfPlace(First) + HalfPlace(Second);
        public bool Assumed => First.Status == ExtentStatus.Assumed || Second.Status == ExtentStatus.Assumed;
        public bool Contradiction => !Assumed && Size > 0 && First.Shown.Length == Second.Shown.Length;
        public int Kind => Contradiction ? 0 : Assumed ? 2 : 1;
        public int Outcome => Size == 0 ? 1 : Size < Limit ? 2 : Size == Limit ? 3 : 4;
        public int Severity => Contradiction || (Outcome == 4 && !Assumed) ? 3 : Size > 0 ? 2 : First.Shown.Length != Second.Shown.Length ? 1 : 0;
        public bool Limited => Outcome == 4 && Assumed;
    }

    private static string DescribeByEveryPair(List<CaseLabel> labels)
    {
        var sorted = labels.OrderBy(l => l.Key, StringComparer.Ordinal).ToList();
        var order = labels.Count == 2 ? labels : sorted;
        var pairs = (from i in Enumerable.Range(0, order.Count) from j in Enumerable.Range(i + 1, order.Count - i - 1) select new Pair(order[i], order[j]))
            .OrderByDescending(p => p.Severity).ThenByDescending(p => p.Outcome).ThenByDescending(p => p.Size - p.Limit).ThenByDescending(p => p.Size)
            .ThenBy(p => sorted.IndexOf(p.First)).ThenBy(p => sorted.IndexOf(p.Second)).ToList();
        var deciding = pairs[0];
        var evidence = pairs.Where(p => p.Kind != deciding.Kind && p.Size > 0).DistinctBy(p => p.Kind).Prepend(deciding);

        static string Numbers(Pair p, bool contradiction) => FormattableString.Invariant(
            $"{p.Signed / 1_000_000_000m:F9} {p.Limit / 1_000_000_000m:F9} {(ArithmeticOutcome)p.Outcome} {(Severity)p.Severity} {contradiction} {p.Limited}");
        var contradiction = pairs.Any(p => p.Contradiction);
        var anyAssumed = labels.Any(l => l.Status == ExtentStatus.Assumed);
        var confidence = (deciding.Size > 0 ? deciding.Assumed : anyAssumed) ? RelationshipConfidence.Low : RelationshipConfidence.Normal;
        var blockers = (anyAssumed ? AdjustmentBlockers.AssumedExtent : 0) | (contradiction ? AdjustmentBlockers.Contradiction : 0);
        return $"{Numbers(deciding, contradiction)} {confidence} {blockers} | " +
            string.Join(" | ", evidence.Select(p => $"{p.First.Key} {p.Second.Key} {p.Assumed} {Numbers(p, p.Contradiction)}"));
    }

    [Fact]
    public void The_short_way_equals_every_pair_for_all_small_groups()
    {
        // Values below, at and above the limits of three precisions, established and assumed.
        string[] shown = ["60", "61", "60.0", "60.1", "60.5", "60.00", "60.01", "60.05", "60.51"];
        CaseLabel[] choices = [.. shown.Select(text => A(0, 1, text)), .. shown.Select(text => A(0, 1, text).Assumed())];
        var checkedGroups = 0;

        // Every group of 2, 3 and 4, in every order. Keys follow the position, so all tie-breaks occur.
        foreach (var size in new[] { 2, 3, 4 })
        {
            var count = (int)Math.Pow(choices.Length, size);
            var wrong = Enumerable.Range(0, count).AsParallel().AsOrdered().Select(number =>
            {
                var group = Enumerable.Range(0, size).Select(i => choices[number / (int)Math.Pow(choices.Length, i) % choices.Length] with { Key = $"L{i}" }).ToList();
                var (expected, actual) = (DescribeByEveryPair(group), Describe(Compare(group)));
                return expected == actual ? null : $"{string.Join(", ", group.Select(l => $"{l.Shown} {l.Status}"))}\nExpected {expected}\nActual   {actual}";
            }).FirstOrDefault(problem => problem is not null);
            Assert.Null(wrong);
            checkedGroups += count;
        }
        output.WriteLine($"{checkedGroups} groups");
        Assert.Equal(324 + 5_832 + 104_976, checkedGroups);
    }

    [Fact]
    public void Larger_random_groups_equal_every_pair_in_any_order()
    {
        for (var seed = 0; seed < 2_000; seed++)
        {
            var dice = new Dice(seed);
            var group = Enumerable.Range(0, 5 + dice.Next(25)).Select(i =>
            {
                var places = dice.Next(4);
                var value = 60 + dice.Next(places == 0 ? 2 : 12) / (decimal)Math.Pow(10, places);
                var label = A(0, 1, value.ToString("F" + places, System.Globalization.CultureInfo.InvariantCulture), $"L{i:D2}");
                return dice.Chance(25) ? label.Assumed() : label;
            }).ToList();

            var expected = DescribeByEveryPair(group);
            Assert.Equal(expected, Describe(Compare(group)));
            Assert.Equal(expected, Describe(Compare(group.OrderBy(_ => dice.Next(1000)))));
        }
    }

    // Single rules, written out

    [Fact]
    public void An_assumed_label_never_weakens_an_established_contradiction_and_stays_visible()
    {
        var comparison = Compare([A(0, 1, "60.01", "1"), B(0, 1, "60.02", "2"), A(0, 1, "110.01", "3").Assumed()]);
        var result = (ArithmeticResult)comparison.Evaluation;

        Assert.Equal((Severity.High, true, 0.01m), (result.Severity, result.IsContradiction, result.Difference));
        Assert.Equal(RelationshipConfidence.Normal, comparison.Confidence);
        Assert.Equal(AdjustmentBlockers.Contradiction | AdjustmentBlockers.AssumedExtent, comparison.AdjustmentBlockers);
        // The 50.00 is not lost: it is the second pair, with its own limited severity.
        Assert.Equal((50.00m, Severity.Warning, true, true),
            (result.Pairs[1].Result.Difference, result.Pairs[1].Result.Severity, result.Pairs[1].Result.SeverityLimitedByAssumption, result.Pairs[1].ReliesOnAssumedExtent));
        Assert.Equal(2, result.Pairs.Length);
    }

    [Fact]
    public void A_contradiction_stays_one_when_another_pair_is_further_off()
    {
        var result = (ArithmeticResult)Compare([A(0, 1, "60.01", "1"), A(0, 1, "60.02", "2"), B(0, 1, "60.5", "3")]).Evaluation;

        Assert.Equal((0.49m, 0.055m, ArithmeticOutcome.NotExplainedByRounding, true),
            (result.Difference, result.RoundingLimit, result.Outcome, result.IsContradiction));
        Assert.Equal([false, true], result.Pairs.Select(p => p.Result.IsContradiction));
        Assert.Equal(("1", "2"), (result.Pairs[1].First.ObjectId, result.Pairs[1].Second.ObjectId));
    }

    [Fact]
    public void An_agreement_that_includes_an_assumed_label_has_low_confidence() =>
        Assert.Equal(RelationshipConfidence.Low,
            Compare([A(0, 1, "60.01", "1"), B(0, 1, "60.01", "2"), A(0, 1, "60.01", "3").Assumed()]).Confidence);

    // Size

    [Theory]
    [InlineData(1_000)]
    [InlineData(10_000)]
    [InlineData(100_000)]
    public void A_large_group_gives_one_result_in_any_order(int count)
    {
        // Case 65 repeated, with one label that is 0.01 off somewhere in the middle.
        var labels = Enumerable.Range(0, count).Select(i => A(0, 1, i == count / 2 ? "60.02" : i % 3 == 0 ? "60.0" : "60.01", $"L{i:D6}")).ToList();
        var line = new TestLine([.. At(0, 100)], [.. labels]).ToLine();
        var routes = line.Dimensions.Select(d => Route.Create(line, line.Points[0].Id, [d])).ToList();
        var dice = new Dice(count);
        var shuffled = routes.OrderBy(_ => dice.Next(int.MaxValue)).ToList();

        var watch = Stopwatch.StartNew();
        var comparison = ComparisonArithmetic.Evaluate(line, routes);
        output.WriteLine($"{count} labels: {watch.ElapsedMilliseconds} ms, instead of {(long)count * (count - 1) / 2} pairs");

        var result = (ArithmeticResult)comparison.Evaluation;
        Assert.Equal((Severity.High, true, 0.01m), (result.Severity, result.IsContradiction, result.Difference));
        Assert.Equal(("L000001", $"L{count / 2:D6}"), (result.Pairs[0].First.ObjectId, result.Pairs[0].Second.ObjectId));
        Assert.Equal(count, comparison.Routes.Length);
        Assert.Equal(Describe(comparison), Describe(ComparisonArithmetic.Evaluate(line, shuffled)));
    }
}
