using System.Diagnostics;
using CivilDynamoTools.QA.Core.Arithmetic;
using CivilDynamoTools.QA.Core.Lines;
using CivilDynamoTools.QA.Core.Results;
using CivilDynamoTools.QA.Core.Tests.Reference;
using Xunit.Abstractions;

namespace CivilDynamoTools.QA.Core.Tests.Arithmetic;

/// <summary>
/// The production arithmetic against the reference implementation, on every comparison of every generated line. The
/// reference supplies the routes. The two share no arithmetic, limit, outcome or severity code.
/// </summary>
[Trait("Category", "Exhaustive")]
public class GeneratedArithmeticTests(ITestOutputHelper output)
{
    private static readonly ReferenceEngine Reference = new();

    private sealed class Counts
    {
        public long Lines, Evaluated, Unresolved, Refused, Groups;

        public override string ToString() =>
            $"{Lines:N0} lines: {Evaluated:N0} evaluated, {Unresolved:N0} unresolved, {Refused:N0} refused, {Groups:N0} groups";
    }

    /// <summary>The first difference between the two, or null.</summary>
    private static string? Disagreement(TestLine line, Counts counts)
    {
        var input = line.ToLine();
        var analysis = Reference.Analyze(input);
        Interlocked.Increment(ref counts.Lines);

        foreach (var pair in analysis.Pairs)
        {
            var name = ReportChecker.Describe(pair);
            var routes = HandCaseCheck.ToRoutes(input, pair);
            if (pair.Verdict == Verdict.Ineligible)
            {
                Interlocked.Increment(ref counts.Refused);
                if (Record.Exception(() => ComparisonArithmetic.Evaluate(input, routes)) is not ArgumentException) return $"{name}: not refused";
                continue;
            }

            var comparison = ComparisonArithmetic.Evaluate(input, routes);
            var reversed = ComparisonArithmetic.Evaluate(input, routes.Reverse());
            if (comparison.IsMixed != pair.Mixed) return $"{name}: mixed";

            if (pair.Arithmetic is not { } expected)
            {
                Interlocked.Increment(ref counts.Unresolved);
                if (comparison.Evaluation is not UnresolvedResult unresolved) return $"{name}: evaluated, but needs a choice";
                if (!unresolved.DisputedSources.SequenceEqual(pair.Disputed.Select(l => l.Source).Order())) return $"{name}: other disputed labels";
                continue;
            }

            Interlocked.Increment(ref counts.Evaluated);
            if (comparison.Evaluation is not ArithmeticResult result) return $"{name}: not evaluated";
            var numbers = (expected.LeftTotal - expected.RightTotal, expected.Limit, expected.Outcome, expected.Severity, expected.Contradiction);
            var actual = (result.SignedDifference, result.RoundingLimit, result.Outcome, result.Severity, result.IsContradiction);
            if (numbers != actual) return $"{name}: {actual} instead of {numbers}";
            if ((comparison.Confidence == RelationshipConfidence.Low) != pair.ReliesOnAssumedExtent) return $"{name}: confidence";
            if (comparison.AdjustmentBlockers.HasFlag(AdjustmentBlockers.AssumedExtent) != pair.ReliesOnAssumedExtent
                || comparison.AdjustmentBlockers.HasFlag(AdjustmentBlockers.UnknownSide) != pair.UsesUnknownSide) return $"{name}: blockers";

            var other = (ArithmeticResult)reversed.Evaluation;
            if ((-other.SignedDifference, other.RoundingLimit, other.Outcome, other.Severity, other.IsContradiction) != actual)
                return $"{name}: different when reversed";
        }

        // All labels of one extent as one group.
        foreach (var group in analysis.Labels.GroupBy(l => (l.From, l.To, l.Unit)).Where(g => g.Count() > 1))
        {
            Interlocked.Increment(ref counts.Groups);
            var pairs = analysis.Pairs.Where(p => p.SameExtent && group.Contains(p.Left[0])).ToList();
            var numbers = pairs.Select(p => p.Arithmetic!).ToList();
            var result = (ArithmeticResult)ComparisonArithmetic.Evaluate(input, group.Select(l => Route.Create(
                input, input.Points[l.From].Id, [input.Dimensions.Single(d => d.Source == l.Source)]))).Evaluation;

            var worst = numbers.Max(n => (n.Severity, n.Outcome));
            if ((result.Severity, result.Outcome) != worst || result.IsContradiction != numbers.Any(n => n.Contradiction)
                || !numbers.Any(n => (n.Severity, n.Outcome, n.Difference, n.Limit) == (result.Severity, result.Outcome, result.Difference, result.RoundingLimit)))
                return $"group {group.Key}: {result.Severity} {result.Outcome} {result.Difference}";
        }
        return null;
    }

    private void Check(string what, IEnumerable<(string, TestLine)> lines, Func<Counts, bool> isWorthwhile)
    {
        var counts = new Counts();
        var watch = Stopwatch.StartNew();
        TestLine.AssertNone(lines, line => Disagreement(line, counts));
        output.WriteLine($"{what}. {counts}. {watch.Elapsed.TotalSeconds:F1} s");
        Assert.True(isWorthwhile(counts), $"{what} does not contain what it should: {counts}");
    }

    [Fact]
    public void Every_five_point_layout_with_five_sets_of_values()
    {
        decimal[] exact = [0m, 31.27m, 58.90m, 97.41m, 140.06m];
        decimal[] rounded = [0m, 31.2746m, 58.9029m, 97.4138m, 140.0583m];
        IEnumerable<(string, TestLine)> Lines(decimal[] positions, params decimal[] errors) =>
            Enumerable.Range(0, Layouts.FivePointCount).Select(i =>
            {
                var line = Layouts.FivePoints(i);
                var all = new decimal[Math.Max(line.Labels.Length, 1)];
                for (var j = 0; j < errors.Length; j++) all[(i + j * 3) % all.Length] += errors[j];
                return ($"Five points, layout {i}", line.Show(positions, all));
            });

        Check("Exact", Lines(exact), c => c.Evaluated > 100_000);
        Check("Rounded", Lines(rounded), c => c.Evaluated > 100_000);
        Check("One error", Lines(exact, 0.50m), c => c.Evaluated > 100_000);
        Check("Two errors", Lines(exact, 0.50m, 0.03m), c => c.Evaluated > 100_000);
        Check("Cancelling errors", Lines(exact, 0.10m, -0.10m), c => c.Evaluated > 100_000);
    }

    [Fact]
    public void Every_four_point_layout_with_agreeing_and_contradicting_sides()
    {
        decimal[] positions = [0m, 31.27m, 58.90m, 97.41m];
        IEnumerable<(string, TestLine)> Lines(decimal difference) => Enumerable.Range(0, Layouts.FourPointCount).Select(i =>
        {
            var line = Layouts.FourPoints(i);
            return ($"Four points, layout {i}", line.Show(positions, [.. line.Labels.Select(l => l.Side == LineSide.B
                && line.Labels.Any(o => o.Side == LineSide.A && (o.From, o.To) == (l.From, l.To)) ? difference : 0m)]));
        });

        Check("Agreeing", Lines(0m), c => c is { Evaluated: > 10_000, Groups: > 1_000 });
        Check("Contradicting", Lines(0.01m), c => c is { Unresolved: > 1_000, Groups: > 1_000 });
    }

    [Fact]
    public void Every_random_line_in_one_and_in_two_units()
    {
        var lines = Enumerable.Range(0, Layouts.RandomCount).Select(seed => (Name: $"Seed {seed}", Layouts.Random(seed).Line)).ToList();

        Check("Random", lines, c => c is { Evaluated: > 10_000, Unresolved: > 1_000, Refused: > 1_000, Groups: > 1_000 });
        // The same lines with every third label in meters. The numbers stay, so equal ones in different units occur too.
        Check("Random, two units", lines.Select(l => (l.Name + " in two units", l.Line with
        {
            Labels = [.. l.Line.Labels.Select((label, i) => i % 3 == 2 ? label with { Unit = LengthUnit.Meters } : label)],
        })), c => c is { Evaluated: > 5_000, Unresolved: > 100, Refused: > 100, Groups: > 500 });
    }
}
