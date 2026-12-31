using System.Collections.Immutable;
using CivilDynamoTools.QA.Core.Lines;
using CivilDynamoTools.QA.Core.Results;
using CivilDynamoTools.QA.Core.Tests.ReferenceCases;

namespace CivilDynamoTools.QA.Core.Tests.Reference;

/// <summary>
/// Changes to a line that must not change its result. No expected result is needed, so these can find mistakes
/// that nobody thought of. Each runs on every hand-worked case and on every random line.
/// </summary>
[Trait("Category", "Exhaustive")]
public class SameResultTests
{
    private static readonly ReferenceEngine Engine = new();

    private static IEnumerable<(string Name, TestLine Line)> Lines =>
    [
        .. Cases.All.Select(c => ($"Case {c.Id}", new TestLine([.. c.Points], [.. c.Labels]))),
        .. Enumerable.Range(0, Layouts.RandomCount).Select(seed => ($"Seed {seed}", Layouts.Random(seed).Line)),
    ];

    /// <summary>
    /// Everything about the comparisons, without the order of the routes or the direction of the line.
    /// </summary>
    private static ImmutableSortedSet<string> Comparisons(DimensionedLine line, Func<string, string>? rename = null)
    {
        rename ??= name => name;
        string Names(IEnumerable<Label> labels) => string.Join(" ", labels.Select(l => rename(l.Source.ObjectId)).Order(StringComparer.Ordinal));
        return Engine.Analyze(line).Pairs.Select(p =>
        {
            var routes = new[] { (Names(p.Left), p.Arithmetic?.LeftTotal), (Names(p.Right), p.Arithmetic?.RightTotal) }.Order();
            var a = p.Arithmetic;
            return $"{string.Join(" = ", routes)}: {p.Verdict} {p.Mixed} {p.ReliesOnAssumedExtent} {p.UsesUnknownSide} " +
                $"{a?.Difference} {a?.Limit} {a?.Outcome} {a?.Severity} {a?.Contradiction} {Names(p.Disputed)}";
        }).ToImmutableSortedSet(StringComparer.Ordinal);
    }

    /// <summary>The result for the whole line. Stretches are left out, because positions may change.</summary>
    private static string Overall(DimensionedLine line)
    {
        var a = Engine.Assess(Engine.Analyze(line));
        var reasons = a.Reasons.Where(r => r.Kind != CoverageLimitationKind.StretchNotDimensioned)
            .Select(r => $"{r.Kind} {string.Join(" ", r.Sources.Select(s => s.ObjectId))}").Order(StringComparer.Ordinal);
        return $"{a.Coverage} {a.Differences} {a.ReliesOnAssumedExtents} | {string.Join(" ", a.NotCompared.Select(s => s.ObjectId))} | " +
            $"{string.Join("; ", reasons)} | {string.Join(" ", a.SuggestedReview.Select(s => s.ObjectId))}";
    }

    private static void AssertSame(Func<TestLine, DimensionedLine> change) =>
        TestLine.AssertNone(Lines, line =>
        {
            var (before, after) = (line.ToLine(), change(line));
            if (!Comparisons(before).SetEquals(Comparisons(after))) return "different comparisons";
            return Overall(before) == Overall(after) ? null : $"{Overall(before)} became {Overall(after)}";
        });

    [Fact]
    public void Order_of_the_labels() => AssertSame(line =>
    {
        var dice = new Dice(line.Labels.Length);
        return (line with { Labels = [.. line.Labels.OrderBy(_ => dice.Next(1000))] }).ToLine();
    });

    [Fact]
    public void Direction_of_the_line() => AssertSame(line => line.ToLine().Reversed());

    [Fact]
    public void Which_side_is_called_A() => AssertSame(line => (line with
    {
        Labels = [.. line.Labels.Select(l => l with
        {
            Side = l.Side switch { LineSide.A => LineSide.B, LineSide.B => LineSide.A, _ => LineSide.Unknown },
        })],
    }).ToLine());

    [Fact]
    public void Position_of_the_line() => AssertSame(line => (line with
    {
        Points = [.. line.Points.Select(p => (p.Number, p.Station + 4_000_000))],
    }).ToLine());

    [Fact]
    public void Direction_and_marking_of_the_labels() => AssertSame(line => (line with
    {
        Labels = [.. line.Labels.Select(l => l with { From = l.To, To = l.From, Marked = !l.Marked })],
    }).ToLine());

    [Fact]
    public void Labels_supplied_twice() => AssertSame(line => (line with { Labels = [.. line.Labels, .. line.Labels] }).ToLine());

    [Fact]
    public void An_unused_point_between_others() => AssertSame(line =>
    {
        var middle = line.Points.Length / 2;
        var station = (line.Points[middle - 1].Station + line.Points[middle].Station) / 2;
        return (line with { Points = line.Points.Insert(middle, (99, station)) }).ToLine();
    });

    [Fact]
    public void An_unused_point_at_the_end_changes_only_the_coverage() => TestLine.AssertNone(Lines, line =>
    {
        var longer = line with { Points = line.Points.Add((99, line.Points[^1].Station + 100)) };
        if (!Comparisons(line.ToLine()).SetEquals(Comparisons(longer.ToLine()))) return "different comparisons";
        var assessment = Engine.Assess(Engine.Analyze(longer.ToLine()));
        return assessment.Coverage == EvaluationCoverage.Full ? "the new stretch has no label, but coverage is full" : null;
    });

    [Fact]
    public void Another_group_farther_along_the_line_changes_nothing()
    {
        var lines = Lines.ToList();
        for (var i = 0; i < lines.Count; i++)
        {
            var (one, other) = (lines[i].Line, lines[(i + 1) % lines.Count].Line);
            var shift = one.Points[^1].Station + 100 - other.Points[0].Station;
            var both = new TestLine(
                [.. one.Points, .. other.Points.Select(p => (p.Number + 100, p.Station + shift))],
                [.. one.Labels, .. other.Labels.Select(l => l with { Key = "Z" + l.Key, From = l.From + 100, To = l.To + 100 })]);

            var expected = Comparisons(one.ToLine()).Union(Comparisons(other.ToLine(), name => "Z" + name));
            Assert.True(expected.SetEquals(Comparisons(both.ToLine())), $"{lines[i].Name} together with the next line: {both}");
        }
    }
}
