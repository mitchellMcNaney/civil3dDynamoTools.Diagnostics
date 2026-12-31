using System.Diagnostics;
using CivilDynamoTools.QA.Core.Lines;
using CivilDynamoTools.QA.Core.Results;
using Xunit.Abstractions;

namespace CivilDynamoTools.QA.Core.Tests.Reference;

/// <summary>
/// The reference implementation on every small layout, and on random larger ones. "Every" means every layout under
/// the restrictions named in docs/testing.md, not every combination of values.
/// </summary>
[Trait("Category", "Exhaustive")]
public class GeneratedLineTests(ITestOutputHelper output)
{
    private static readonly ReferenceEngine Engine = new();

    // No difference between two of these lies halfway between two hundredths.
    private static readonly decimal[] ExactPositions = [0m, 31.27m, 58.90m, 97.41m, 140.06m];
    private static readonly decimal[] RoundedPositions = [0m, 31.2746m, 58.9029m, 97.4138m, 140.0583m];

    private static IEnumerable<(string, TestLine)> FivePoints(Func<int, TestLine, TestLine> values) =>
        Enumerable.Range(0, Layouts.FivePointCount).Select(i => ($"Five points, layout {i}", values(i, Layouts.FivePoints(i))));

    private static IEnumerable<(string, TestLine)> FourPoints(Func<int, TestLine, TestLine> values) =>
        Enumerable.Range(0, Layouts.FourPointCount).Select(i => ($"Four points, layout {i}", values(i, Layouts.FourPoints(i))));

    private static IEnumerable<(string, TestLine)> RandomLines =>
        Enumerable.Range(0, Layouts.RandomCount).Select(seed => ($"Seed {seed}", Layouts.Random(seed).Line));

    private void Timed(string what, Action action)
    {
        var watch = Stopwatch.StartNew();
        action();
        output.WriteLine($"{what}: {watch.Elapsed.TotalSeconds:F1} s");
    }

    // Layouts

    [Fact]
    public void The_exhaustive_sets_contain_every_layout_once()
    {
        static string Layout(TestLine line) => string.Join(" ", line.Labels.Select(l => l.Key));

        Assert.Equal(59_049, Enumerable.Range(0, Layouts.FivePointCount).Select(i => Layout(Layouts.FivePoints(i))).Distinct().Count());
        Assert.Equal(4_096, Enumerable.Range(0, Layouts.FourPointCount).Select(i => Layout(Layouts.FourPoints(i))).Distinct().Count());
        Assert.Equal((10, 12), (Layouts.FivePoints(Layouts.FivePointCount - 1).Labels.Length, Layouts.FourPoints(Layouts.FourPointCount - 1).Labels.Length));
    }

    [Fact]
    public void Every_five_point_layout_agrees_with_the_second_method() => Timed("59,049 layouts, 590,490 stretches", () =>
        TestLine.AssertNone(FivePoints((_, line) => line.Show(ExactPositions)), line => LineChecks.AgreesWithSecondMethod(line)));

    [Fact]
    public void Every_four_point_layout_agrees_with_the_second_method() => Timed("4,096 layouts twice, 24,576 stretches each", () =>
    {
        TestLine.AssertNone(FourPoints((_, line) => line.Show(ExactPositions)), line => LineChecks.AgreesWithSecondMethod(line));
        // Where both sides show an extent, B shows 0.01 more. That disputes it for every mixed route.
        TestLine.AssertNone(FourPoints((_, line) => Contradicting(line)), line => LineChecks.AgreesWithSecondMethod(line));
    });

    private static TestLine Contradicting(TestLine line) => line.Show(ExactPositions, [.. line.Labels.Select(l =>
        l.Side == LineSide.B && line.Labels.Any(o => o.Side == LineSide.A && (o.From, o.To) == (l.From, l.To)) ? 0.01m : 0m)]);

    [Fact]
    public void Coverage_is_incomplete_exactly_when_there_is_a_reason() => Timed("67,241 lines", () =>
    {
        TestLine.AssertNone(FivePoints((_, line) => line.Show(ExactPositions)), line => LineChecks.CoverageHasReasons(line));
        TestLine.AssertNone(FourPoints((_, line) => line.Show(ExactPositions)), line => LineChecks.CoverageHasReasons(line));
        TestLine.AssertNone(FourPoints((_, line) => Contradicting(line)), line => LineChecks.CoverageHasReasons(line));
    });

    [Fact]
    public void Complete_and_reduced_reports_are_accepted_on_every_small_layout() => Timed("67,241 lines", () =>
    {
        TestLine.AssertNone(FivePoints((_, line) => line.Show(ExactPositions)), l => LineChecks.ReportsAreJudgedCorrectly(l, leaveOutEach: false));
        TestLine.AssertNone(FourPoints((_, line) => line.Show(ExactPositions)), l => LineChecks.ReportsAreJudgedCorrectly(l, leaveOutEach: true));
        TestLine.AssertNone(FourPoints((_, line) => Contradicting(line)), l => LineChecks.ReportsAreJudgedCorrectly(l, leaveOutEach: true));
    });

    // Values: representative ones on every layout

    [Fact]
    public void Correct_labels_agree_or_differ_only_by_rounding_on_every_layout() => Timed("59,049 layouts with 2 sets of values", () =>
    {
        TestLine.AssertNone(FivePoints((_, line) => line.Show(ExactPositions)), line =>
            Engine.Analyze(line.ToLine()).Evaluated.Any(p => p.Fails) ? "exact labels do not agree" : null);
        TestLine.AssertNone(FivePoints((_, line) => line.Show(RoundedPositions)), line =>
            Engine.Analyze(line.ToLine()).Evaluated.Any(p => p.Arithmetic!.Outcome > ArithmeticOutcome.CompatibleWithRounding)
                ? "correctly rounded labels are called wrong" : LineChecks.DifferencesComeFromErrors(line, RoundedPositions));
    });

    [Fact]
    public void Errors_show_exactly_in_the_comparisons_that_use_them_on_every_layout() => Timed("59,049 layouts with 3 sets of errors", () =>
    {
        // Which labels are wrong depends on the number of the layout, so that all of them get a turn.
        static TestLine WithErrors(int number, TestLine line, params decimal[] errors)
        {
            var all = new decimal[Math.Max(line.Labels.Length, 1)];
            for (var i = 0; i < errors.Length; i++) all[(number + i * 3) % all.Length] += errors[i];
            return line.Show(ExactPositions, all);
        }

        string? Check(TestLine line)
        {
            if (LineChecks.DifferencesComeFromErrors(line, ExactPositions) is { } problem) return problem;
            // With exact positions, a comparison without a wrong label has to agree.
            var wrong = line.Labels.Where(l => l.Value != ExactPositions[l.To] - ExactPositions[l.From]).Select(l => l.Key).ToHashSet();
            return Engine.Analyze(line.ToLine()).Evaluated.Any(p => p.Fails && !p.Labels.Any(l => wrong.Contains(l.Source.ObjectId)))
                ? "a comparison of correct labels fails" : null;
        }

        TestLine.AssertNone(FivePoints((i, line) => WithErrors(i, line, 0.50m)), Check);
        TestLine.AssertNone(FivePoints((i, line) => WithErrors(i, line, 0.50m, 0.03m)), Check);
        TestLine.AssertNone(FivePoints((i, line) => WithErrors(i, line, 0.10m, -0.10m)), Check);
    });

    // Random lines

    [Fact]
    public void Random_lines_agree_with_the_second_method() => Timed("5,000 lines", () =>
        TestLine.AssertNone(RandomLines, line => LineChecks.AgreesWithSecondMethod(line)));

    [Fact]
    public void Random_lines_have_a_reason_for_incomplete_coverage() => Timed("5,000 lines", () =>
        TestLine.AssertNone(RandomLines, line => LineChecks.CoverageHasReasons(line)));

    [Fact]
    public void Random_differences_come_only_from_errors() => Timed("5,000 lines", () =>
        Assert.All(Enumerable.Range(0, Layouts.RandomCount), seed =>
        {
            var (line, positions) = Layouts.Random(seed);
            Assert.Null(LineChecks.DifferencesComeFromErrors(line, positions));
        }));

    [Fact]
    public void Random_reports_are_accepted_until_something_is_left_out() => Timed("5,000 lines", () =>
        TestLine.AssertNone(RandomLines, line => LineChecks.ReportsAreJudgedCorrectly(line, leaveOutEach: true)));

    /// <summary>A check on lines that never contain the difficult situation would prove nothing.</summary>
    [Fact]
    public void Random_lines_contain_every_situation_often()
    {
        var found = Enumerable.Range(0, Layouts.RandomCount).AsParallel()
            .Select(seed => (Seed: seed, Analysis: Engine.Analyze(Layouts.Random(seed).Line.ToLine()))).ToList();
        void Expect(string what, Func<Analysis, bool> occurs)
        {
            var count = found.Count(f => occurs(f.Analysis));
            output.WriteLine($"{what}: {count} lines");
            Assert.True(count >= 100, $"{what}: only {count} lines");
        }

        Expect("More than one label on a side and extent", a => a.Lengths.Any(l => l.Labels.Length > 1));
        Expect("Contradiction on one side", a => a.Evaluated.Any(p => p.Arithmetic!.Contradiction && p.Left[0].Side == p.Right[0].Side && p.Left[0].Side != LineSide.Unknown));
        Expect("Contradiction between sides", a => a.Evaluated.Any(p => p.Arithmetic!.Contradiction && p.Left[0].Side != p.Right[0].Side));
        Expect("Different precision in one comparison", a => a.Evaluated.Any(p => p.Labels.Select(l => l.Places).Distinct().Count() > 1));
        Expect("Unknown side in a comparison", a => a.Evaluated.Any(p => p.UsesUnknownSide));
        Expect("Assumed extent in a comparison", a => a.Evaluated.Any(p => p.ReliesOnAssumedExtent));
        Expect("Mixed comparison", a => a.Evaluated.Any(p => p.Mixed));
        Expect("Mixed comparison not allowed", a => a.Ineligible.Any());
        Expect("Unresolved", a => a.Unresolved.Any());
        Expect("Unresolved and mixed", a => a.Unresolved.Any(p => p.Mixed));
        Expect("Needs a disputed value, but already known", a => a.Pairs.Any(p => p.Verdict == Verdict.AlreadyKnown));
        Expect("Two or more failing comparisons", a => a.Evaluated.Count(p => p.Fails) > 1);
        Expect("Not explained by rounding", a => a.Evaluated.Any(p => p.Arithmetic!.Outcome == ArithmeticOutcome.NotExplainedByRounding));
        Expect("Exactly at the limit", a => a.Evaluated.Any(p => p.Arithmetic!.Outcome == ArithmeticOutcome.MidpointUncertain));
        Expect("Same value on different extents", a => a.Labels.GroupBy(l => l.Value).Any(g => g.Select(l => (l.From, l.To)).Distinct().Count() > 1));
        Expect("Relationship that needs subtraction", a => Engine.Assess(a).Reasons.Any(r => r.Kind == CoverageLimitationKind.NeedsSubtraction));

        output.WriteLine($"Largest line: {found.Max(f => f.Analysis.Pairs.Length)} pairs of routes");
        output.WriteLine($"All lines: {found.Sum(f => f.Analysis.Pairs.Length)} pairs of routes");
    }

    // The tools themselves

    [Fact]
    public void A_failing_line_is_reduced_and_printed_with_its_seed()
    {
        // Pretend that every mixed comparison is a problem.
        static string? Problem(TestLine line) => Engine.Analyze(line.ToLine()).Evaluated.Any(p => p.Mixed) ? "mixed" : null;

        var failure = Assert.ThrowsAny<Exception>(() => TestLine.AssertNone(RandomLines, Problem));

        Assert.Matches("Seed [0-9]+: mixed", failure.Message);
        Assert.Matches("Smallest: Points P[0-9]", failure.Message);
        var seed = int.Parse(System.Text.RegularExpressions.Regex.Match(failure.Message, "Seed ([0-9]+)").Groups[1].Value);
        var smallest = Layouts.Random(seed).Line.Reduce(l => Problem(l) is not null);
        Assert.Contains(smallest.ToString(), failure.Message);
        // The smallest mixed comparison is a chain of two against one label.
        Assert.Equal((3, 3), (smallest.Labels.Length, smallest.Points.Length));
    }

    [Fact]
    public void The_same_seed_gives_the_same_line()
    {
        Assert.Equal(Layouts.Random(17).Line.ToString(), Layouts.Random(17).Line.ToString());
        Assert.NotEqual(Layouts.Random(17).Line.ToString(), Layouts.Random(18).Line.ToString());
    }
}
