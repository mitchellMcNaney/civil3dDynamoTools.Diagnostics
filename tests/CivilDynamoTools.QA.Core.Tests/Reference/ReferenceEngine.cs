using System.Collections.Immutable;
using CivilDynamoTools.QA.Core.Lines;
using CivilDynamoTools.QA.Core.Results;

namespace CivilDynamoTools.QA.Core.Tests.Reference;

// The exhaustive reference implementation: slow, simple, and only for tests. It never ships.
//
// It lists EVERY comparison that the written rules allow, instead of choosing some of them. The future
// production engine must be checked against it, so neither may use code of the other. Both use the input models.
//
// Do not make this faster or cleverer. Its value is that it can be checked by reading it.

/// <summary>One label with a measured value and a known extent. From and To are positions along the line.</summary>
/// <param name="Column">Its place in the coefficient rows.</param>
internal sealed record Label(
    int Column, SourceId Source, int From, int To, LineSide Side, bool Established, LengthUnit Unit, decimal Value, int Places);

/// <summary>
/// One length that a route can use. If one side shows the same extent several times, those labels are one length,
/// so that a route cannot count it twice.
/// </summary>
/// <param name="Shown">The label whose value and precision count.</param>
/// <param name="Disputed">The labels show different values, so using one would be a choice.</param>
internal sealed record Length(Label Shown, ImmutableArray<Label> Labels, bool Disputed)
{
    public int From => Shown.From;
    public int To => Shown.To;
}

internal enum Verdict
{
    Evaluated = 1,
    /// <summary>Allowed, but it would need a choice between different values.</summary>
    Unresolved,
    /// <summary>
    /// It would need such a choice too, but its result already follows from evaluated comparisons in the same stretch.
    /// So nothing is left open. In case 10, both contradictions together give the result of every mixed comparison.
    /// </summary>
    AlreadyKnown,
    /// <summary>Not allowed: a mixed comparison with an assumed extent.</summary>
    Ineligible,
}

internal sealed record Arithmetic(
    decimal LeftTotal, decimal RightTotal, decimal Limit, ArithmeticOutcome Outcome, Severity Severity, bool Contradiction)
{
    public decimal Difference => Math.Abs(LeftTotal - RightTotal);
}

/// <summary>Two routes with the same start and end.</summary>
/// <param name="Row">One coefficient per label: +1 on the left, -1 on the right, 0 if it takes no part.</param>
/// <param name="Arithmetic">Only if evaluated.</param>
/// <param name="Disputed">Only if unresolved: all labels that would have to be chosen from.</param>
internal sealed record PairOfRoutes(
    int Start, int End, ImmutableArray<Label> Left, ImmutableArray<Label> Right, int[] Row,
    Verdict Verdict, bool Mixed, Arithmetic? Arithmetic, ImmutableArray<Label> Disputed)
{
    public IEnumerable<Label> Labels => Left.Concat(Right);

    public bool SameExtent => Left.Length == 1 && Right.Length == 1;

    public bool Fails => Arithmetic is { Difference: > 0 };

    /// <summary>Low confidence, whatever the numbers show.</summary>
    public bool ReliesOnAssumedExtent => Labels.Any(l => !l.Established);

    public bool UsesUnknownSide => Labels.Any(l => l.Side == LineSide.Unknown);
    public bool IsInside(int start, int end) => start <= Start && End <= end;
}

/// <summary>Everything found on one line.</summary>
internal sealed record Analysis(
    DimensionedLine Line, ImmutableArray<Label> Labels, ImmutableArray<Length> Lengths, ImmutableArray<PairOfRoutes> Pairs)
{
    public IEnumerable<PairOfRoutes> Evaluated => Pairs.Where(p => p.Verdict == Verdict.Evaluated);

    public IEnumerable<PairOfRoutes> Unresolved => Pairs.Where(p => p.Verdict == Verdict.Unresolved);

    public IEnumerable<PairOfRoutes> Ineligible => Pairs.Where(p => p.Verdict == Verdict.Ineligible);

    /// <summary>Every piece of the line between two points, from the first to the last position.</summary>
    public IEnumerable<(int Start, int End)> Stretches =>
        from start in Enumerable.Range(0, Line.Points.Length)
        from end in Enumerable.Range(start + 1, Line.Points.Length - start - 1)
        select (start, end);
}

/// <remarks>
/// Each rule is one small method. Tests replace them one at a time with a known mistake, to show that the
/// mistake would be noticed.
/// </remarks>
internal partial class ReferenceEngine
{
    /// <summary>Between two points. All pairs of them are listed, so more would take far too long.</summary>
    private const int MaximumRoutes = 256;

    public Analysis Analyze(DimensionedLine line)
    {
        var labels = ReadLabels(line);
        var lengths = CombineRepeatedLengths(labels);
        var pairs = ImmutableArray.CreateBuilder<PairOfRoutes>();

        // Labels with the same extent: every pair, whatever their side, precision or status.
        foreach (var one in labels)
            foreach (var other in labels.Where(l => l.Column > one.Column && SameLength(one, l)))
                pairs.Add(Evaluate(one.From, one.To, [one], [other], mixed: false, labels.Length));

        // Chains: every pair of routes between every two points.
        foreach (var unit in labels.Select(l => l.Unit).Distinct().Order())
            for (var start = 0; start < line.Points.Length; start++)
                for (var end = start + 1; end < line.Points.Length; end++)
                {
                    var routes = Routes([.. lengths.Where(l => l.Shown.Unit == unit)], start, end);
                    for (var i = 0; i < routes.Count; i++)
                        for (var j = i + 1; j < routes.Count; j++)
                        {
                            // Two single labels have been compared above.
                            if (routes[i].Length == 1 && routes[j].Length == 1) continue;
                            if (!MayCompare(routes[i], routes[j])) continue;
                            pairs.Add(Compare(start, end, routes[i], routes[j], labels));
                        }
                }

        return new Analysis(line, labels, lengths, [.. pairs.Select(p => IsAlreadyKnown(p, pairs) ? p with { Verdict = Verdict.AlreadyKnown } : p)]);
    }

    /// <summary>
    /// What is unresolved between established labels stays so, even if an assumed label would give the answer. Otherwise
    /// adding an assumption would settle something established.
    /// </summary>
    private bool IsAlreadyKnown(PairOfRoutes pair, IEnumerable<PairOfRoutes> all)
    {
        if (pair.Verdict != Verdict.Unresolved) return false;
        var known = new RowSpan();
        foreach (var other in all.Where(p => p.Verdict == Verdict.Evaluated && p.IsInside(pair.Start, pair.End) && MaySettle(p, pair)))
            known.Add(other.Row);
        return known.Contains(pair.Row);
    }

    protected virtual bool MaySettle(PairOfRoutes known, PairOfRoutes pair) => pair.ReliesOnAssumedExtent || !known.ReliesOnAssumedExtent;

    // Input

    private ImmutableArray<Label> ReadLabels(DimensionedLine line)
    {
        var labels = ImmutableArray.CreateBuilder<Label>();
        foreach (var dimension in line.Dimensions)
        {
            if (dimension.Extent is not SpanExtent span || ValueOf(dimension) is not { } value) continue;
            var one = line.PositionOf(span.Ends.First);
            var other = line.PositionOf(span.Ends.Second);
            labels.Add(new Label(labels.Count, dimension.Source, Math.Min(one, other), Math.Max(one, other),
                SideOf(dimension), span.IsEstablished, value.Unit, value.Value, value.DecimalPlaces));
        }
        return labels.ToImmutable();
    }

    /// <summary>A (P) value is never used for arithmetic.</summary>
    protected virtual DisplayedValue? ValueOf(Dimension dimension) => dimension.Measured?.Displayed;

    protected virtual LineSide SideOf(Dimension dimension) => dimension.Side;

    private static bool SameLength(Label one, Label other) =>
        (one.From, one.To, one.Unit) == (other.From, other.To, other.Unit);

    private ImmutableArray<Length> CombineRepeatedLengths(ImmutableArray<Label> labels) =>
        [.. labels.GroupBy(l => (l.Unit, l.From, l.To, l.Side)).Select(group =>
        {
            var used = LabelsForChains([.. group]);
            var disputed = AreDisputed(used);
            return new Length(disputed ? used[0] : Representative(used), used, disputed);
        })];

    /// <summary>
    /// An assumed label does not replace or dispute an established one on the same side. It is then only compared
    /// directly. If all of them are assumed, the same rules apply among them.
    /// </summary>
    protected virtual ImmutableArray<Label> LabelsForChains(ImmutableArray<Label> sameSideAndExtent) =>
        sameSideAndExtent.Any(l => l.Established) ? [.. sameSideAndExtent.Where(l => l.Established)] : sameSideAndExtent;

    protected virtual bool AreDisputed(ImmutableArray<Label> labels) => labels.Select(l => l.Value).Distinct().Count() > 1;

    /// <summary>Of equal values, the one with the finest precision. Labels are in order of source.</summary>
    protected virtual Label Representative(ImmutableArray<Label> equalValues) =>
        equalValues.OrderByDescending(l => l.Places).First();

    // Routes

    /// <summary>Every chain of lengths from start to end, each beginning where the previous one ends.</summary>
    private List<ImmutableArray<Length>> Routes(ImmutableArray<Length> lengths, int start, int end)
    {
        var found = new List<ImmutableArray<Length>>();
        Extend([], start);
        return found;

        void Extend(ImmutableArray<Length> route, int position)
        {
            if (position == end)
            {
                if (found.Count == MaximumRoutes)
                    throw new InvalidOperationException("This line is too large for the reference implementation.");
                found.Add(route);
                return;
            }
            foreach (var next in lengths.Where(l => l.To <= end && Continues(l, position, route.IsEmpty)))
                Extend(route.Add(next), next.To);
        }
    }

    /// <summary>No gap and no overlap.</summary>
    protected virtual bool Continues(Length next, int position, bool isFirst) => next.From == position;

    // Which comparisons are allowed

    /// <summary>A label cannot confirm itself.</summary>
    protected virtual bool MayCompare(ImmutableArray<Length> left, ImmutableArray<Length> right) => !left.Intersect(right).Any();

    /// <summary>More than one label, and not all on one known side.</summary>
    private static bool IsMixed(ImmutableArray<Length> route) =>
        route.Length > 1 && (route.Any(l => l.Shown.Side == LineSide.Unknown) || route.Select(l => l.Shown.Side).Distinct().Count() > 1);

    protected virtual bool MayBeMixed(Length length) => length.Shown.Established;

    private PairOfRoutes Compare(
        int start, int end, ImmutableArray<Length> left, ImmutableArray<Length> right, ImmutableArray<Label> labels)
    {
        var used = left.Concat(right).ToList();
        var mixed = IsMixed(left) || IsMixed(right);
        ImmutableArray<Label> leftLabels = [.. left.SelectMany(LabelsToAdd)];
        ImmutableArray<Label> rightLabels = [.. right.SelectMany(LabelsToAdd)];

        if (mixed && !used.All(MayBeMixed))
            return new PairOfRoutes(start, end, leftLabels, rightLabels, RowOf(leftLabels, rightLabels, labels.Length),
                Verdict.Ineligible, mixed, null, []);

        // A route on one side takes the values of that side. A mixed one could take them from either, so there a
        // different value on another side is a dispute as well.
        var toChooseFrom = used
            .Select(length => mixed ? [.. labels.Where(l => l.Established && SameLength(l, length.Shown))] : length.Labels)
            .Where(AreDisputed)
            .SelectMany(choices => choices)
            .Distinct().OrderBy(l => l.Column).ToImmutableArray();
        return toChooseFrom.IsEmpty
            ? Evaluate(start, end, leftLabels, rightLabels, mixed, labels.Length)
            : new PairOfRoutes(start, end, leftLabels, rightLabels, RowOf(leftLabels, rightLabels, labels.Length),
                Verdict.Unresolved, mixed, null, toChooseFrom);
    }

    // Arithmetic

    /// <summary>Repeated labels count once.</summary>
    protected virtual IEnumerable<Label> LabelsToAdd(Length length) => [length.Shown];

    private PairOfRoutes Evaluate(
        int start, int end, ImmutableArray<Label> left, ImmutableArray<Label> right, bool mixed, int columns)
    {
        var leftTotal = left.Sum(l => l.Value);
        var rightTotal = right.Sum(l => l.Value);
        var difference = Math.Abs(leftTotal - rightTotal);
        var limit = left.Concat(right).Sum(l => HalfOfLastPlace(l.Places));

        var sameExtent = left.Length == 1 && right.Length == 1;
        var contradiction = sameExtent && difference > 0 && IsContradiction(left[0], right[0]);
        var outcome = OutcomeOf(difference, limit);
        var severity = contradiction ? Severity.High
            : outcome == ArithmeticOutcome.NotExplainedByRounding && MayBeHigh(left.Concat(right)) ? Severity.High
            : difference > 0 ? Severity.Warning
            : sameExtent && left[0].Places != right[0].Places ? Severity.Informational
            : Severity.None;

        return new PairOfRoutes(start, end, left, right, RowOf(left, right, columns), Verdict.Evaluated, mixed,
            new Arithmetic(leftTotal, rightTotal, limit, outcome, severity, contradiction), []);
    }

    protected virtual bool IsContradiction(Label one, Label other) =>
        one.Established && other.Established && one.Places == other.Places;

    /// <summary>
    /// If an extent is only assumed, a wrong assumption explains the difference at least as well as a wrong label.
    /// The outcome still says that rounding does not explain it.
    /// </summary>
    protected virtual bool MayBeHigh(IEnumerable<Label> labels) => labels.All(l => l.Established);

    protected virtual ArithmeticOutcome OutcomeOf(decimal difference, decimal limit) =>
        difference == 0 ? ArithmeticOutcome.Agrees
        : difference < limit ? ArithmeticOutcome.CompatibleWithRounding
        : difference == limit ? ArithmeticOutcome.MidpointUncertain
        : ArithmeticOutcome.NotExplainedByRounding;

    private static decimal HalfOfLastPlace(int places)
    {
        var half = 0.5m;
        for (var i = 0; i < places; i++) half /= 10;
        return half;
    }

    private static int[] RowOf(ImmutableArray<Label> left, ImmutableArray<Label> right, int columns)
    {
        var row = new int[columns];
        foreach (var label in left) row[label.Column]++;
        foreach (var label in right) row[label.Column]--;
        return row;
    }
}
