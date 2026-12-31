using System.Collections.Immutable;
using CivilDynamoTools.QA.Core.Discovery;
using CivilDynamoTools.QA.Core.Lines;
using CivilDynamoTools.QA.Core.Results;
using CivilDynamoTools.QA.Core.Tests.Reference;
using CivilDynamoTools.QA.Core.Tests.ReferenceCases;

namespace CivilDynamoTools.QA.Core.Tests.Discovery;

/// <summary>
/// Changes to a line, and exactly what they must leave unchanged in the result of the finder. Each runs on every hand-worked
/// case and on every random line. No expected result is needed.
/// </summary>
[Trait("Category", "Exhaustive")]
public class UnchangedFindingsTests
{
    private static IEnumerable<(string Name, TestLine Line)> Lines =>
    [
        .. Cases.All.Select(c => ($"Case {c.Id}", new TestLine([.. c.Points], [.. c.Labels]))),
        .. Enumerable.Range(0, Layouts.RandomCount).Select(seed => ($"Seed {seed}", Layouts.Random(seed).Line)),
    ];

    private static ImmutableArray<Comparison> Find(DimensionedLine line) => ComparisonFinder.Find(line).Comparisons;

    private static string? Difference(IReadOnlyCollection<string> before, IReadOnlyCollection<string> after) =>
        before.SequenceEqual(after) ? null
        : $"lost {string.Join(" | ", before.Except(after))}; new {string.Join(" | ", after.Except(before))}";

    // Assumed labels

    private static bool IsAssumed(CaseLabel label) => label.Status == ExtentStatus.Assumed;

    /// <summary>Same routes, evidence, numbers, severity, confidence and order.</summary>
    private static string? EstablishedDiffer(TestLine without, TestLine with) => Difference(
        Findings.Exact(Find(without.ToLine())),
        Findings.Exact(Find(with.ToLine()).Where(c => !Findings.ReliesOnAssumed(c))));

    [Fact]
    public void Removing_every_assumed_label_leaves_the_established_comparisons_exactly_as_they_were() => TestLine.AssertNone(Lines, line =>
        EstablishedDiffer(line with { Labels = [.. line.Labels.Where(l => !IsAssumed(l))] }, line));

    [Fact]
    public void Adding_assumed_labels_leaves_the_established_comparisons_exactly_as_they_were() => TestLine.AssertNone(Lines, line =>
        EstablishedDiffer(line with { Labels = [.. line.Labels.Where(l => !IsAssumed(l))] }, line with { Labels = [.. line.Labels, .. MoreAssumed(line)] }));

    /// <summary>On top of existing labels and elsewhere: equal, slightly different, far off, and with other precision.</summary>
    private static IEnumerable<CaseLabel> MoreAssumed(TestLine line)
    {
        var dice = new Dice(line.Labels.Length + (int)(line.Points[^1].Station * 100));
        for (var i = 0; i < 6; i++)
        {
            var (from, to) = (line.Points[dice.Next(line.Points.Length)].Number, line.Points[dice.Next(line.Points.Length)].Number);
            var shown = $"{1 + dice.Next(300)}.{dice.Next(10)}";
            if (line.Labels.Length > 0 && dice.Chance(70))
            {
                var like = line.Labels[dice.Next(line.Labels.Length)];
                (from, to) = (like.From, like.To);
                shown = dice.Next(4) switch
                {
                    0 => like.Shown,
                    1 => FormattableString.Invariant($"{like.Value + 0.01m}"),
                    2 => FormattableString.Invariant($"{decimal.Round(like.Value, 1) + 0.1m:0.0}"),
                    _ => FormattableString.Invariant($"{like.Value + 50m}"),
                };
            }
            if (from != to) yield return new CaseLabel($"X{i}", (LineSide)dice.Next(3), from, to, shown) { Status = ExtentStatus.Assumed };
        }
    }

    [Fact]
    public void The_sides_are_covered_when_a_random_one_is_chosen() =>
        // MoreAssumed relies on these numbers.
        Assert.Equal([0, 1, 2], Enum.GetValues<LineSide>().Select(s => (int)s).Order());

    // Displayed values

    /// <summary>
    /// Every extent gets another length, so nothing that agreed still does. Labels of one extent keep their differences.
    /// If a value had any influence on the choice, other than through a dispute, another route would appear.
    /// </summary>
    [Fact]
    public void Other_values_give_the_same_choice_of_comparisons() => TestLine.AssertNone(Lines, line =>
    {
        // Whole feet, so the text keeps its decimals.
        static int Shift(CaseLabel l) => new Dice((Math.Min(l.From, l.To) * 1000) + Math.Max(l.From, l.To)).Next(700);
        var other = line with
        {
            Labels = [.. line.Labels.Select(l => l with { Shown = (l.Value + Shift(l)).ToString("F" + l.DecimalPlaces, System.Globalization.CultureInfo.InvariantCulture) })],
        };
        static List<string> Choice(TestLine line) => [.. Find(line.ToLine()).Select(c =>
            string.Join(" = ", c.Routes.Select(r => string.Join(" ", r.Dimensions.Select(d => d.Source.ObjectId)))) + (c.Evaluation is UnresolvedResult ? " unresolved" : ""))];
        return Difference(Choice(line), Choice(other));
    });

    // The way in which the line is supplied: the complete result stays the same

    private static void AssertExact(Func<TestLine, DimensionedLine> change) => TestLine.AssertNone(Lines, line =>
        Difference(Findings.Exact(Find(line.ToLine())), Findings.Exact(Find(change(line)))));

    [Fact]
    public void Order_of_the_labels() => AssertExact(line =>
    {
        var dice = new Dice(line.Labels.Length);
        return (line with { Labels = [.. line.Labels.OrderBy(_ => dice.Next(1000))] }).ToLine();
    });

    [Fact]
    public void Direction_in_which_the_line_is_supplied() => AssertExact(line => line.ToLine().Reversed());

    [Fact]
    public void Labels_supplied_twice() => AssertExact(line => (line with { Labels = [.. line.Labels, .. line.Labels] }).ToLine());

    [Fact]
    public void Direction_and_marking_of_the_labels() => AssertExact(line => (line with
    {
        Labels = [.. line.Labels.Select(l => l with { From = l.To, To = l.From, Marked = !l.Marked })],
    }).ToLine());

    // The names of the sources: the same comparisons, but of two equal labels the other one may be the evidence

    [Fact]
    public void Names_of_the_sources() => TestLine.AssertNone(Lines, line =>
    {
        var names = line.Labels.Select(l => l.Key).Distinct().Order(StringComparer.Ordinal).Reverse().Select((key, i) => (key, i)).ToDictionary(p => p.key, p => $"N{p.i:000}");
        var renamed = (line with { Labels = [.. line.Labels.Select(l => l with { Key = names[l.Key] })] }).ToLine();
        var before = line.ToLine();
        return Difference(Findings.ByPlace(before, Find(before)), Findings.ByPlace(renamed, Find(renamed)));
    });

    // Changes after which another choice can be just as good. What the choice has to contain is then checked

    /// <summary>
    /// Direct comparisons, each side alone and side against side have no equally good alternative that depends on the name of
    /// the side. Mixed comparisons and labels of unknown side do, so for those only the completeness is checked.
    /// </summary>
    /// <remarks>
    /// If the sides show different values for one extent, the mixed step does without it. It can then list a comparison of one
    /// side again that already follows from others, and name either side where both would do. Found with seed 2232.
    /// </remarks>
    [Fact]
    public void Which_side_is_called_A() => TestLine.AssertNone(Lines, line =>
    {
        TestLine Swap(TestLine l) => l with
        {
            Labels = [.. l.Labels.Select(x => x with { Side = x.Side switch { LineSide.A => LineSide.B, LineSide.B => LineSide.A, _ => LineSide.Unknown } })],
        };
        static List<string> Definite(TestLine line, Func<Comparison, bool> which) => [.. Find(line.ToLine()).Where(which)
            .Select(c => string.Join(" = ", c.Routes.Select(r => string.Join(" ", r.Dimensions.Select(d => d.Source.ObjectId).Order())).Order()) + $" {c.Evaluation switch
            {
                ArithmeticResult a => FormattableString.Invariant($"{a.Difference} {a.RoundingLimit} {a.Severity}"),
                _ => "unresolved",
            }}").Order()];
        var sidesDiffer = line.Labels.Where(l => !IsAssumed(l)).GroupBy(l => (l.From, l.To))
            .Any(g => g.DistinctBy(l => l.Side).Count() > 1 && g.DistinctBy(l => l.Value).Count() > 1);
        bool Which(Comparison c) => c.Routes.All(r => r.Dimensions.Length == 1)
            || (!sidesDiffer && !c.IsMixed && c.Dimensions.All(d => d.Side != LineSide.Unknown));
        var swapped = Swap(line);
        return Difference(Definite(line, Which), Definite(swapped, Which)) ?? DiscoveryCheck.Problem(swapped);
    });

    /// <summary>
    /// The finder starts at the end with the lower identity. Renaming the points makes it start at the other end, and the
    /// result still has to be complete.
    /// </summary>
    [Fact]
    public void Which_end_has_the_lower_identity() => TestLine.AssertNone(Lines, line => DiscoveryCheck.Problem(new TestLine(
        [.. line.Points.Select(p => (900 - p.Number, p.Station))],
        [.. line.Labels.Select(l => l with { From = 900 - l.From, To = 900 - l.To })])));

    // More labels: what was there stays

    /// <summary>
    /// A second label like an existing one adds a direct comparison. Every chain stays the same, evaluated or unresolved.
    /// </summary>
    [Fact]
    public void More_labels_that_agree() => TestLine.AssertNone(Lines, line =>
    {
        var more = line with { Labels = [.. line.Labels, .. line.Labels.Where((_, i) => i % 2 == 0).Select(l => l with { Key = l.Key + "+" })] };
        static List<string> Chains(DimensionedLine line) => Findings.ByPlace(line, Find(line).Where(c => c.Routes.Any(r => r.Dimensions.Length > 1)));
        return Difference(Chains(line.ToLine()), Chains(more.ToLine()));
    });

    /// <summary>
    /// The complete result of the first unit, although labels of the other one lie on the same extents, close gaps, and show the
    /// same numbers.
    /// </summary>
    [Fact]
    public void Labels_in_another_unit() => TestLine.AssertNone(Lines.Where(l => l.Line.Labels.All(x => x.Unit == LengthUnit.Feet)), line =>
    {
        var meters = line.Labels.Where(l => !l.PlattedOnly && !l.ExtentUnknown).Select(l => l with { Key = l.Key + "m", Unit = LengthUnit.Meters })
            .Concat(line.Points.Zip(line.Points.Skip(1), (one, other) => new CaseLabel($"M{one.Number}", LineSide.A, one.Number, other.Number, "1.00") { Unit = LengthUnit.Meters }));
        var both = Find((line with { Labels = [.. line.Labels, .. meters] }).ToLine());
        return Difference(Findings.Exact(Find(line.ToLine())), Findings.Exact(both.Where(c => c.Dimensions.First().Measured!.Displayed.Unit == LengthUnit.Feet)));
    });
}
