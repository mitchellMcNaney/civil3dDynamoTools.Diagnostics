using System.Collections.Immutable;
using System.Globalization;
using CivilDynamoTools.QA.Core.Lines;
using CivilDynamoTools.QA.Core.Tests.ReferenceCases;

namespace CivilDynamoTools.QA.Core.Tests.Reference;

/// <summary>A generated line, in the same notation as the hand-worked cases.</summary>
internal sealed record TestLine(ImmutableArray<(int Number, double Station)> Points, ImmutableArray<CaseLabel> Labels)
{
    /// <summary>Annotations from which no length could be taken.</summary>
    public ImmutableArray<string> Unusable { get; init; } = [];

    public static TestLine Of(ReferenceCase c) =>
        new([.. c.Points], [.. c.Labels]) { Unusable = [.. c.Unusable.Split(' ', StringSplitOptions.RemoveEmptyEntries)] };

    public DimensionedLine ToLine() => DimensionedLine.Create(
        "EXAMPLE-LINE",
        Points.Select(p => new LinePoint(CaseLabel.PointOf(p.Number), p.Station)),
        Labels.Select(l => l.ToDimension()),
        CaseLabel.ToUnusable(Unusable));

    /// <summary>Can be copied into the reference case document.</summary>
    public override string ToString() => string.Create(CultureInfo.InvariantCulture,
        $"Points {string.Join(", ", Points.Select(p => string.Create(CultureInfo.InvariantCulture, $"P{p.Number} at {p.Station}")))}. ")
        + string.Join(", ", Labels.Select(l => $"{l.Key} {l.Shown}{(l.Unit == LengthUnit.Meters ? " m" : "")}{(l.PlattedOnly ? " (P)" : "")}{(l.ExtentUnknown ? " (extent unknown)" : l.Status == ExtentStatus.Assumed ? " (assumed)" : "")}").Concat(Unusable.Select(u => $"{u} unusable"))) + ".";

    /// <summary>
    /// Removes labels, then points, one at a time for as long as the problem stays. What is left cannot lose any
    /// single label without the problem disappearing.
    /// </summary>
    public TestLine Reduce(Func<TestLine, bool> hasProblem)
    {
        var smallest = this;
        bool Try(TestLine candidate)
        {
            if (!hasProblem(candidate)) return false;
            smallest = candidate;
            return true;
        }

        while (smallest.Labels.Any(label => Try(smallest with { Labels = smallest.Labels.Remove(label) }))) { }
        while (smallest.Unusable.Any(key => Try(smallest with { Unusable = smallest.Unusable.Remove(key) }))) { }
        while (smallest.Points.Any(point =>
            smallest.Points.Length > 2
            && !smallest.Labels.Any(l => l.From == point.Number || l.To == point.Number)
            && Try(smallest with { Points = smallest.Points.Remove(point) }))) { }
        return smallest;
    }

    /// <summary>
    /// Fails with the first line that has a problem, together with its smallest version. The name has to be enough
    /// to generate the line again.
    /// </summary>
    public static void AssertNone(IEnumerable<(string Name, TestLine Line)> lines, Func<TestLine, string?> problemIn)
    {
        var first = lines.AsParallel().AsOrdered().FirstOrDefault(l => problemIn(l.Line) is not null);
        if (first.Line is null) return;

        var smallest = first.Line.Reduce(line => problemIn(line) is not null);
        Assert.Fail($"""
            {first.Name}: {problemIn(first.Line)}
            Original: {first.Line}
            Smallest: {smallest}
            There:    {problemIn(smallest)}
            """);
    }
}

/// <summary>Repeatable numbers. The same seed gives the same line on every computer and .NET version.</summary>
internal sealed class Dice(int seed)
{
    private ulong _state = (ulong)seed * 0x9E3779B97F4A7C15 + 0x1234567;

    /// <summary>From 0 up to, not including, <paramref name="limit"/>.</summary>
    public int Next(int limit)
    {
        // SplitMix64.
        var z = _state += 0x9E3779B97F4A7C15;
        z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9;
        z = (z ^ (z >> 27)) * 0x94D049BB133111EB;
        return (int)((z ^ (z >> 31)) % (ulong)limit);
    }

    public bool Chance(int percent) => Next(100) < percent;
}

/// <summary>
/// Generated layouts. Where the labels are never depends on what they show: values are assigned afterwards, from
/// true positions and errors.
/// </summary>
internal static class Layouts
{
    /// <summary>Every extent of five points has no label, one on A, or one on B.</summary>
    public const int FivePointCount = 59_049;

    /// <summary>Every extent of four points has no label, one on A, one on B, or one on each.</summary>
    public const int FourPointCount = 4_096;

    public static TestLine FivePoints(int number) => Create(5, number, choices: 3);

    public static TestLine FourPoints(int number) => Create(4, number, choices: 4);

    /// <summary>The digits of the number say what each extent has: 0 nothing, 1 A, 2 B, 3 both.</summary>
    private static TestLine Create(int points, int number, int choices)
    {
        var labels = ImmutableArray.CreateBuilder<CaseLabel>();
        for (var from = 0; from < points; from++)
            for (var to = from + 1; to < points; to++, number /= choices)
            {
                var digit = number % choices;
                if ((digit & 1) != 0) labels.Add(Notation.A(from, to, "1.00"));
                if ((digit & 2) != 0) labels.Add(Notation.B(from, to, "1.00"));
            }
        return new TestLine([.. Enumerable.Range(0, points).Select(i => (i, 10.0 * i))], labels.ToImmutable());
    }

    /// <summary>Shows each length as its true length plus an error, rounded to the places of the label.</summary>
    public static TestLine Show(this TestLine line, decimal[] positions, params decimal[] errors) => line with
    {
        Points = [.. line.Points.Select((p, i) => (p.Number, (double)positions[i]))],
        Labels = [.. line.Labels.Select((label, i) =>
        {
            var length = positions[label.To] - positions[label.From] + (i < errors.Length ? errors[i] : 0);
            var shown = Math.Round(Math.Abs(length), label.DecimalPlaces, MidpointRounding.AwayFromZero);
            return label with { Shown = shown.ToString("F" + label.DecimalPlaces, CultureInfo.InvariantCulture) };
        })],
    };

    public const int RandomCount = 5_000;

    /// <summary>What the values of a random line are like. Every kind gets the same number of lines.</summary>
    public enum Values { Rounded, OneError, SeveralErrors, CancellingErrors, LastPlaceErrors, EqualLengths }

    public static Values KindOf(int seed) => (Values)(seed % 6);

    /// <summary>
    /// 6 to 8 points and 4 to 14 labels, with what the exhaustive sets leave out: unknown sides, assumed extents,
    /// several labels on one side and extent, different precision, and separate groups.
    /// </summary>
    public static (TestLine Line, decimal[] Positions) Random(int seed)
    {
        var layout = new Dice(seed);
        var points = 6 + layout.Next(3);
        var count = 4 + layout.Next(11);
        // Every fifth line has two groups without a shared point.
        var border = seed % 5 == 0 ? points / 2 : 0;

        var labels = ImmutableArray.CreateBuilder<CaseLabel>();
        while (labels.Count < count)
        {
            int from, to;
            if (labels.Count > 0 && layout.Chance(20))
                (from, to) = (labels[layout.Next(labels.Count)].From, labels[layout.Next(labels.Count)].To);
            else
            {
                from = layout.Next(points - 1);
                // Short lengths are more common, as on a plat. They also give more and longer chains.
                to = from + 1 + Math.Min(layout.Next(points - from - 1), layout.Next(points));
            }
            if (from >= to || (from < border && to >= border)) continue;

            var side = layout.Chance(10) ? LineSide.Unknown : layout.Chance(50) ? LineSide.A : LineSide.B;
            var name = $"{(side == LineSide.Unknown ? "U" : side)}{from}-{to}";
            var same = labels.Count(l => l.Key.StartsWith(name, StringComparison.Ordinal));
            var places = layout.Chance(80) ? "0.00" : layout.Chance(75) ? "0.0" : "0.000";
            labels.Add(new CaseLabel(same == 0 ? name : $"{name}{(char)('a' + same)}", side, from, to, places)
            {
                Status = layout.Chance(12) ? ExtentStatus.Assumed : ExtentStatus.Established,
            });
        }
        var line = new TestLine([.. Enumerable.Range(0, points).Select(i => (i, 0.0))], labels.ToImmutable());

        // A separate series for the values, so that they cannot influence the layout.
        var values = new Dice(seed + 1_000_000);
        var positions = new decimal[points];
        for (var i = 1; i < points; i++)
            positions[i] = positions[i - 1] + (KindOf(seed) == Values.EqualLengths ? 50m : 5m + values.Next(100_000) / 1000m);

        var errors = new decimal[count];
        decimal Error() => (1 + values.Next(200)) / 100m * (values.Chance(50) ? 1 : -1);
        switch (KindOf(seed))
        {
            case Values.OneError:
                errors[values.Next(count)] = Error();
                break;
            case Values.SeveralErrors:
                for (var i = 0; i < 3; i++) errors[values.Next(count)] = Error();
                break;
            case Values.CancellingErrors:
                var (one, other, error) = (values.Next(count), values.Next(count - 1), Error());
                errors[one] = error;
                errors[other < one ? other : other + 1] = -error;
                break;
            case Values.LastPlaceErrors:
                for (var i = 0; i < count; i++)
                    if (values.Chance(25)) errors[i] = values.Chance(50) ? 0.01m : -0.01m;
                break;
        }
        return (line.Show(positions, errors), positions);
    }

    /// <summary>
    /// The random line of this seed, to which things happened that occur on real drawings: text that was not understood, (P)
    /// values only, unknown extents, and two versions of one record. Chosen by a series of its own, so the other lines stay.
    /// </summary>
    public static TestLine WithUnusedLabels(int seed)
    {
        var dice = new Dice(seed + 3_000_000);
        var line = Random(seed).Line;
        var labels = ImmutableArray.CreateBuilder<CaseLabel>();
        foreach (var label in line.Labels)
        {
            labels.Add(dice.Next(20) switch
            {
                0 or 1 => label with { PlattedOnly = true },
                2 => label with { ExtentUnknown = true },
                _ => label,
            });
            if (dice.Chance(3)) labels.Add(labels[^1] with { Shown = "1.00" });
            // A (P) value next to a measured one, on the other side.
            if (dice.Chance(10)) labels.Add(label with { Key = label.Key + "P", Side = label.Side == LineSide.A ? LineSide.B : LineSide.A, PlattedOnly = true, Status = ExtentStatus.Established });
        }
        return line with { Labels = labels.ToImmutable(), Unusable = dice.Chance(15) ? ["X-unreadable"] : [] };
    }

    public const int CrowdedCount = 20_000;

    /// <summary>
    /// 4 to 6 points and 6 to 12 labels. Disputes, assumed extents and unknown sides often meet on one line, which is rare in
    /// <see cref="Random"/>. One label in five is off by 0.01.
    /// </summary>
    public static TestLine Crowded(int seed)
    {
        var dice = new Dice(seed + 2_000_000);
        var points = 4 + dice.Next(3);
        var count = 6 + dice.Next(7);
        var labels = ImmutableArray.CreateBuilder<CaseLabel>();
        while (labels.Count < count)
        {
            var from = dice.Next(points - 1);
            var to = from + 1 + dice.Next(points - from - 1);
            if (labels.Count > 0 && dice.Chance(30))
            {
                var like = labels[dice.Next(labels.Count)];
                (from, to) = (like.From, like.To);
            }
            var side = dice.Chance(15) ? LineSide.Unknown : dice.Chance(50) ? LineSide.A : LineSide.B;
            labels.Add(new CaseLabel($"{(side == LineSide.Unknown ? "U" : side)}{from}-{to}#{labels.Count}", side, from, to, "0.00")
            {
                Status = dice.Chance(30) ? ExtentStatus.Assumed : ExtentStatus.Established,
            });
        }

        var positions = new decimal[points];
        for (var i = 1; i < points; i++) positions[i] = positions[i - 1] + 5m + dice.Next(10_000) / 100m;
        return new TestLine([.. Enumerable.Range(0, points).Select(i => (i, 0.0))], labels.ToImmutable())
            .Show(positions, [.. labels.Select(_ => dice.Chance(20) ? dice.Chance(50) ? 0.01m : -0.01m : 0m)]);
    }
}
