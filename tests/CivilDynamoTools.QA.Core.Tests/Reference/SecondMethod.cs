using CivilDynamoTools.QA.Core.Lines;
using CivilDynamoTools.QA.Core.Tests.ReferenceCases;

namespace CivilDynamoTools.QA.Core.Tests.Reference;

/// <summary>
/// A second way to find out what the reference implementation should contain. It lists no routes and no pairs of
/// routes, and takes only the labels as input. A mistake would have to be made in both to go unnoticed.
/// </summary>
/// <remarks>
/// <para><b>Why the independent comparisons can be counted without listing them.</b> Choose one route from a start to
/// every point it can reach. For every other length that begins at such a point, compare "the chosen route there,
/// then this length" with the chosen route to its end. Any route is a series of lengths, so the comparison of any two
/// routes is a sum of these. So both sets of rows have the same rank.</para>
/// <para><b>What it shares with the reference implementation:</b> the meaning of the rules, which come from the same
/// document, and <see cref="RowSpan"/>. It handles only one unit per line.</para>
/// </remarks>
internal sealed class SecondMethod
{
    private readonly record struct Piece(int From, int To, int Column);

    private readonly int _columns;
    private readonly List<int[]> _sameExtent = [];
    private readonly List<(int Start, int End)> _sameExtentEnds = [];
    private readonly List<(CaseLabel[] Labels, Piece Piece)> _cells = [];
    private readonly CaseLabel[] _labels;

    public SecondMethod(TestLine line)
    {
        // The same columns as the reference: in order of source, which here is the order of keys.
        _labels = [.. line.Labels.OrderBy(l => l.Key, StringComparer.Ordinal)];
        _columns = _labels.Length;
        // A point can be left out of a line, so numbers are not positions.
        var position = line.Points.Select((p, i) => (p.Number, i)).ToDictionary(p => p.Number, p => p.i);
        Piece PieceOf(CaseLabel l) => new(position[l.From], position[l.To], Array.IndexOf(_labels, l));

        foreach (var extent in _labels.GroupBy(l => (l.From, l.To)))
        {
            foreach (var other in extent.Skip(1))
            {
                _sameExtent.Add(Row([PieceOf(extent.First())], [PieceOf(other)]));
                _sameExtentEnds.Add((position[extent.Key.From], position[extent.Key.To]));
            }
            foreach (var cell in extent.GroupBy(l => l.Side))
            {
                CaseLabel[] established = [.. cell.Where(l => l.Status == ExtentStatus.Established)];
                CaseLabel[] used = established.Length > 0 ? established : [.. cell];
                // The last label instead of the finest. Labels with equal values are linked by the rows above, so
                // the rank must not depend on this.
                _cells.Add((used, PieceOf(used[^1])));
            }
        }
    }

    /// <summary>
    /// Independent comparisons inside a stretch: those that can be evaluated or, with
    /// <paramref name="includeDisputed"/>, also those that need a choice between values.
    /// </summary>
    public int RankInside(int start, int end, bool includeDisputed)
    {
        var span = new RowSpan();
        for (var i = 0; i < _sameExtent.Count; i++)
            if (start <= _sameExtentEnds[i].Start && _sameExtentEnds[i].End <= end)
                span.Add(_sameExtent[i]);

        var inside = _cells.Where(c => start <= c.Piece.From && c.Piece.To <= end).ToList();
        bool IsClear(CaseLabel[] labels) => includeDisputed || labels.All(l => l.Value == labels[0].Value);
        List<Piece> OnSide(LineSide side) =>
            [.. inside.Where(c => c.Labels[0].Side == side && IsClear(c.Labels)).Select(c => c.Piece)];
        var (a, b, unknown) = (OnSide(LineSide.A), OnSide(LineSide.B), OnSide(LineSide.Unknown));
        List<Piece> mixed = [.. inside
            .Where(c => c.Labels[0].Status == ExtentStatus.Established && IsClear([.. _labels.Where(l =>
                l.Status == ExtentStatus.Established && (l.From, l.To) == (c.Labels[0].From, c.Labels[0].To))]))
            .Select(c => c.Piece)];

        for (var from = start; from < end; from++)
        {
            var onA = ChosenRoutes(a, from, span);
            var onB = ChosenRoutes(b, from, span);
            ChosenRoutes(mixed, from, span);
            foreach (var point in onA.Keys.Intersect(onB.Keys))
                span.Add(Row(onA[point], onB[point]));
            foreach (var single in unknown.Where(p => p.From == from))
            {
                if (onA.TryGetValue(single.To, out var route)) span.Add(Row([single], route));
                if (onB.TryGetValue(single.To, out route)) span.Add(Row([single], route));
            }
        }
        return span.Rank;
    }

    /// <summary>One route to every point that can be reached. Every other length is compared with these.</summary>
    private Dictionary<int, Piece[]> ChosenRoutes(List<Piece> pieces, int from, RowSpan span)
    {
        var chosen = new Dictionary<int, Piece[]> { [from] = [] };
        foreach (var piece in pieces.OrderBy(p => p.From))
        {
            if (!chosen.TryGetValue(piece.From, out var before)) continue;
            Piece[] route = [.. before, piece];
            if (!chosen.TryAdd(piece.To, route)) span.Add(Row(route, chosen[piece.To]));
        }
        return chosen;
    }

    private int[] Row(Piece[] left, Piece[] right)
    {
        var row = new int[_columns];
        foreach (var piece in left) row[piece.Column]++;
        foreach (var piece in right) row[piece.Column]--;
        return row;
    }

    /// <summary>
    /// How many pairs of routes share no length, over all starts and ends, without two single lengths.
    /// </summary>
    /// <remarks>
    /// Two people walk from the same start, and the one behind always takes the next step. If both use one length,
    /// they are at its start at the same time. So it is enough to forbid the same step from the same place.
    /// </remarks>
    public long PairsOfChains(int points)
    {
        var pieces = _cells.Select(c => c.Piece).ToList();
        long total = 0;
        for (var start = 0; start < points; start++)
            for (var end = start + 1; end < points; end++)
            {
                long Ways(int one, int other)
                {
                    if (one > end || other > end) return 0;
                    if (one == other && one == end) return 1;
                    if (one < other) return pieces.Where(p => p.From == one).Sum(p => Ways(p.To, other));
                    if (other < one) return pieces.Where(p => p.From == other).Sum(p => Ways(one, p.To));
                    return pieces.Where(p => p.From == one).Sum(p =>
                        pieces.Where(q => q.From == one && q != p).Sum(q => Ways(p.To, q.To)));
                }
                var singles = pieces.Count(p => (p.From, p.To) == (start, end));
                // Every pair was counted twice, once in each order.
                total += (Ways(start, start) - singles * (singles - 1)) / 2;
            }
        return total;
    }
}
