using System.Diagnostics;
using CivilDynamoTools.QA.Core.Lines;
using CivilDynamoTools.QA.Core.Tests.Reference;
using CivilDynamoTools.QA.Core.Tests.ReferenceCases;
using Xunit.Abstractions;

namespace CivilDynamoTools.QA.Core.Tests.Discovery;

/// <summary>
/// The production finder on every generated line, against the complete list of the reference implementation. For every
/// stretch: nothing false, nothing lost, and no hidden difference.
/// </summary>
[Trait("Category", "Exhaustive")]
public class GeneratedDiscoveryTests(ITestOutputHelper output)
{
    private static readonly decimal[] Exact = [0m, 31.27m, 58.90m, 97.41m, 140.06m];
    private static readonly decimal[] Rounded = [0m, 31.2746m, 58.9029m, 97.4138m, 140.0583m];

    private void Check(string what, IEnumerable<(string, TestLine)> lines)
    {
        var counts = new DiscoveryCheck.Counts();
        var watch = Stopwatch.StartNew();
        TestLine.AssertNone(lines, line => DiscoveryCheck.Problem(line, counts));
        output.WriteLine($"{what}. {counts}. {watch.Elapsed.TotalSeconds:F1} s");
    }

    private static IEnumerable<(string, TestLine)> FivePoints(decimal[] positions, params decimal[] errors) =>
        Enumerable.Range(0, Layouts.FivePointCount).Select(i =>
        {
            var line = Layouts.FivePoints(i);
            var all = new decimal[Math.Max(line.Labels.Length, 1)];
            for (var j = 0; j < errors.Length; j++) all[(i + j * 3) % all.Length] += errors[j];
            return ($"Five points, layout {i}", line.Show(positions, all));
        });

    [Fact]
    public void Every_five_point_layout_with_five_sets_of_values()
    {
        Check("Exact", FivePoints(Exact));
        Check("Rounded", FivePoints(Rounded));
        Check("One error", FivePoints(Exact, 0.50m));
        Check("Two errors", FivePoints(Exact, 0.50m, 0.03m));
        Check("Cancelling errors", FivePoints(Exact, 0.10m, -0.10m));
    }

    [Fact]
    public void Every_four_point_layout_with_agreeing_and_contradicting_sides()
    {
        IEnumerable<(string, TestLine)> Lines(decimal difference) => Enumerable.Range(0, Layouts.FourPointCount).Select(i =>
        {
            var line = Layouts.FourPoints(i);
            return ($"Four points, layout {i}", line.Show(Exact[..4], [.. line.Labels.Select(l => l.Side == LineSide.B
                && line.Labels.Any(o => o.Side == LineSide.A && (o.From, o.To) == (l.From, l.To)) ? difference : 0m)]));
        });
        Check("Agreeing", Lines(0m));
        Check("Contradicting", Lines(0.01m));
    }

    [Fact]
    public void Every_random_line_in_one_and_in_two_units()
    {
        var lines = Enumerable.Range(0, Layouts.RandomCount).Select(seed => (Name: $"Seed {seed}", Layouts.Random(seed).Line)).ToList();
        Check("Random", lines);
        Check("Random, two units", lines.Select(l => (l.Name + " in two units", l.Line with
        {
            Labels = [.. l.Line.Labels.Select((label, i) => i % 3 == 2 ? label with { Unit = LengthUnit.Meters } : label)],
        })));
    }

    [Fact]
    public void Every_crowded_line() =>
        Check("Crowded", Enumerable.Range(0, Layouts.CrowdedCount).Select(seed => ($"Crowded, seed {seed}", Layouts.Crowded(seed))));
}
