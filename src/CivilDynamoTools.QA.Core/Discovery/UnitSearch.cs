using System.Collections.Immutable;
using CivilDynamoTools.QA.Core.Arithmetic;
using CivilDynamoTools.QA.Core.Lines;
using CivilDynamoTools.QA.Core.Results;

namespace CivilDynamoTools.QA.Core.Discovery;

/// <summary>
/// The search for the labels of one unit. It decides the order of the steps, and keeps what has been found.
/// </summary>
/// <remarks>
/// It runs twice: first with the established labels only, as if no assumed ones existed, and then with all. So assumed labels
/// can add results, but never change or replace one.
/// </remarks>
internal sealed class UnitSearch
{
    /// <summary>One comparison as a row of labels, by column, to find out what follows from it.</summary>
    private readonly record struct Row(int Start, int End, int[] One, int[] Other, bool IsEvaluated);

    private readonly DimensionedLine _line;
    private readonly SearchBudget _budget;
    private readonly ImmutableArray<UsableLabel> _labels;
    private readonly ImmutableArray<ChainLength> _lengths;
    private readonly Dictionary<UsableLabel, int> _columnOf;

    private readonly List<Comparison> _comparisons = [];
    private readonly List<PairOfChains> _settled = [];
    private readonly List<Row> _rows = [];
    // Whether they were compared without a disputed length. If not, that says nothing about other chains between the same
    // points, even if the result is known. They still have to be compared.
    private readonly Dictionary<(int Start, int End), bool> _betweenSides = [];
    private readonly Dictionary<ChainLength, bool> _singles = [];
    private (int Start, int End, int Rows, KnownRelations Relations)? _lastKnown;

    public UnitSearch(DimensionedLine line, IEnumerable<UsableLabel> labels, SearchBudget budget)
    {
        _line = line;
        _budget = budget;
        _labels = [.. labels];
        _lengths = ChainLength.Combine(_labels);
        // Long labels first in a row. They occur in few comparisons, which keeps the rows short.
        _columnOf = _labels.OrderBy(l => l.To - l.From).ThenBy(l => l.Index).Select((label, i) => (label, i)).ToDictionary(p => p.label, p => p.i);
    }

    public IReadOnlyList<Comparison> Comparisons => _comparisons;

    /// <returns>False if a resource limit was reached.</returns>
    public bool FindEstablished() => Find(withAssumed: false);

    /// <summary>Adds what only the assumed labels make possible. Call it after <see cref="FindEstablished"/>.</summary>
    /// <returns>False if a resource limit was reached.</returns>
    public bool FindAssumed() => _labels.All(l => l.IsEstablished) || Find(withAssumed: true);

    private bool Find(bool withAssumed) =>
        CompareSameExtents(withAssumed)
        && CompareChains(withAssumed, disputedToo: false)
        && CompareChains(withAssumed, disputedToo: true);

    // 5A: the same extent

    private bool CompareSameExtents(bool withAssumed)
    {
        var lengthsOf = _lengths.Where(l => withAssumed || l.IsEstablished).ToLookup(l => (l.From, l.To));
        foreach (var extent in _labels.GroupBy(l => (l.From, l.To)).OrderBy(g => g.Key))
        {
            var labels = extent.Where(l => withAssumed || l.IsEstablished).ToList();
            // In the second run, only pairs with an assumed label are new.
            if (labels.Count < 2 || (withAssumed && labels.All(l => l.IsEstablished))) continue;
            if (!_budget.TryUse(labels.Count)) return false;

            var (start, end) = extent.Key;
            var routes = labels.Select(l => RouteOf(start, [l]));
            _comparisons.Add(withAssumed ? ComparisonArithmetic.EvaluateAssumed(routes) : ComparisonArithmetic.Evaluate(_line, routes));

            foreach (var other in labels.Skip(1))
                _rows.Add(new Row(start, end, [_columnOf[labels[0]]], [_columnOf[other]], IsEvaluated: true));
            foreach (var other in lengthsOf[extent.Key].Skip(1))
                _settled.Add(new PairOfChains(start, end, [lengthsOf[extent.Key].First()], [other]));
        }
        return true;
    }

    // 5B to 5E: chains

    /// <param name="disputedToo">
    /// Step 5E. The same rules with the disputed lengths included, so that nothing that needs a choice is left out
    /// silently. What is new then cannot be evaluated.
    /// </param>
    private bool CompareChains(bool withAssumed, bool disputedToo)
    {
        var lengths = _lengths.Where(l => withAssumed || l.IsEstablished).ToList();
        if (disputedToo && !lengths.Any(l => l.IsDisputed || (!withAssumed && l.IsDisputedAcrossSides))) return true;

        // 5B: each side alone.
        var ofSides = lengths.Where(l => disputedToo || !l.IsDisputed).ToList();
        var a = SideNetwork(LineSide.A);
        if (!AddAll(SelectionRules.WithinNetwork(a), disputedToo)) return false;
        var b = SideNetwork(LineSide.B);
        if (!AddAll(SelectionRules.WithinNetwork(b), disputedToo)) return false;

        // 5C: opposing sides.
        if (!AddAll(SelectionRules.BetweenSides(a, b, (start, end) => IsSettled(_betweenSides, (start, end), disputedToo)), disputedToo,
            pair => _betweenSides[(pair.Start, pair.End)] = !disputedToo)) return false;
        var singles = ofSides.Where(l => l.Side == LineSide.Unknown && !IsSettled(_singles, l, disputedToo));
        if (!AddAll(SelectionRules.SingleLengths(singles, a, b), disputedToo,
            pair => _singles[pair.One[0]] = !disputedToo)) return false;

        // 5D: mixed. Never with an assumed length.
        if (withAssumed) return true;
        var mixed = NetworkOf(lengths.Where(l => disputedToo || !l.IsDisputedAcrossSides), l => l.IsDisputedAcrossSides);
        return AddAll(SelectionRules.WithinNetwork(mixed), disputedToo);

        Network SideNetwork(LineSide side) => NetworkOf(ofSides.Where(l => l.Side == side), l => l.IsDisputed);
    }

    /// <summary>What was compared through a disputed length is settled only for the step that includes those.</summary>
    private static bool IsSettled<T>(Dictionary<T, bool> compared, T key, bool disputedToo) where T : notnull =>
        compared.TryGetValue(key, out var withoutDispute) && (withoutDispute || disputedToo);

    private Network NetworkOf(IEnumerable<ChainLength> lengths, Func<ChainLength, bool> needsChoice) =>
        new(_line.Points.Length, lengths.ToList(), _settled, needsChoice);

    private bool AddAll(IEnumerable<PairOfChains> pairs, bool disputedToo, Action<PairOfChains>? record = null)
    {
        foreach (var pair in pairs)
        {
            if (!_budget.TryUse(pair.One.Length + pair.Other.Length)) return false;
            if (!disputedToo || !FollowsFromEvaluated(pair))
            {
                var comparison = ComparisonArithmetic.Evaluate(_line, [RouteOf(pair.Start, pair.One.Select(l => l.Shown)), RouteOf(pair.Start, pair.Other.Select(l => l.Shown))]);
                _comparisons.Add(comparison);
                _rows.Add(ToRow(pair, comparison.Evaluation is ArithmeticResult));
            }
            _settled.Add(pair);
            record?.Invoke(pair);
        }
        return true;
    }

    private Route RouteOf(int start, IEnumerable<UsableLabel> labels) =>
        Route.Create(_line, _line.Points[start].Id, labels.Select(l => l.Dimension));

    private Row ToRow(PairOfChains pair, bool isEvaluated) => new(pair.Start, pair.End,
        [.. pair.One.Select(l => _columnOf[l.Shown])], [.. pair.Other.Select(l => _columnOf[l.Shown])], isEvaluated);

    /// <summary>
    /// A comparison that needs a disputed value can still have a known result. If the two overalls contradict each other
    /// and one agrees with the lots, the other cannot agree with them. That needs no choice, so it is not unresolved.
    /// </summary>
    private bool FollowsFromEvaluated(PairOfChains pair)
    {
        if (_lastKnown is not { } last || (last.Start, last.End, last.Rows) != (pair.Start, pair.End, _rows.Count))
        {
            var relations = new KnownRelations();
            foreach (var row in _rows)
                if (row.IsEvaluated && pair.Start <= row.Start && row.End <= pair.End)
                    relations.Add(row.One, row.Other);
            _lastKnown = last = (pair.Start, pair.End, _rows.Count, relations);
        }
        var own = ToRow(pair, isEvaluated: false);
        return last.Relations.Contains(own.One, own.Other);
    }

    // What remains unchecked

    /// <summary>
    /// Names the relationships between usable labels that no comparison checks, and why. It never evaluates them.
    /// </summary>
    /// <returns>False if a resource limit was reached.</returns>
    public bool FindUnchecked(List<CoverageLimitation> limitations)
    {
        var relations = new KnownRelations();
        foreach (var row in _rows) relations.Add(row.One, row.Other);

        // Mixed chains with an assumed length are not allowed. The start rule finds what they would have checked.
        var notAllowed = new List<Row>();
        if (_lengths.Any(l => !l.IsEstablished))
            foreach (var pair in SelectionRules.WithinNetwork(NetworkOf(_lengths, l => l.IsDisputed || l.IsDisputedAcrossSides)))
            {
                if (!_budget.TryUse(pair.One.Length + pair.Other.Length)) return false;
                var row = ToRow(pair, isEvaluated: false);
                if (relations.Contains(row.One, row.Other)) continue;
                notAllowed.Add(row);
                limitations.Add(new CoverageLimitation(CoverageLimitationKind.MixedNeedsEstablishedExtents,
                    pair.Lengths.Select(l => l.Shown.Dimension.Source), new PointPair(_line.Points[pair.Start].Id, _line.Points[pair.End].Id)));
            }
        foreach (var row in notAllowed) relations.Add(row.One, row.Other);

        foreach (var group in LabelLoops.Find(_labels))
        {
            // Every independent loop is one relationship. Those left over need labels to be subtracted.
            var columns = group.InLoop.Select(l => _columnOf[l]).ToHashSet();
            if (relations.CountStartingWith(columns) < group.IndependentLoops)
                limitations.Add(new CoverageLimitation(CoverageLimitationKind.NeedsSubtraction, group.InLoop.Select(l => l.Dimension.Source)));
            foreach (var label in group.NotInLoop)
                limitations.Add(new CoverageLimitation(CoverageLimitationKind.NothingToCompareWith, [label.Dimension.Source]));
        }
        return true;
    }
}
