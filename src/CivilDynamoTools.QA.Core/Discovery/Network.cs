using System.Collections.Immutable;
using System.Numerics;

namespace CivilDynamoTools.QA.Core.Discovery;

/// <summary>
/// The lengths that a chain may use at one step of the search: one side, or all established lengths. Points are
/// positions along the line. A chain exists only where lengths meet at the same point, so a gap is never crossed.
/// </summary>
internal sealed class Network
{
    private readonly record struct Link(int Start, ChainLength One, ChainLength Other);

    private readonly List<ChainLength>?[] _leaving;
    private readonly List<ChainLength>?[] _arriving;
    private readonly List<Link>?[] _links;
    private readonly Func<ChainLength, bool> _needsChoice;
    private ulong[]?[]? _reachable;

    /// <param name="points">Number of points on the line.</param>
    /// <param name="known">
    /// Pairs of chains whose difference is known, or known to be unresolved. Only those that this network could make
    /// itself count. Otherwise the proof of the start rule would not hold.
    /// </param>
    /// <param name="needsChoice">Whether using a length here means choosing between different values.</param>
    public Network(int points, IReadOnlyCollection<ChainLength> lengths, IEnumerable<PairOfChains> known, Func<ChainLength, bool> needsChoice)
    {
        Points = points;
        _needsChoice = needsChoice;
        _leaving = new List<ChainLength>?[points];
        _arriving = new List<ChainLength>?[points];
        _links = new List<Link>?[points];
        foreach (var length in lengths)
        {
            (_leaving[length.From] ??= []).Add(length);
            (_arriving[length.To] ??= []).Add(length);
        }

        var own = lengths.ToHashSet();
        foreach (var pair in known)
            if (pair.Lengths.All(own.Contains))
                AddLink(pair);
    }

    public int Points { get; }

    public IReadOnlyList<ChainLength> Leaving(int point) => _leaving[point] ?? [];

    public IReadOnlyList<ChainLength> Arriving(int point) => _arriving[point] ?? [];

    public bool NeedsChoice(ChainLength length) => _needsChoice(length);

    public ChainLength? Between(int start, int end) => _leaving[start]?.Find(l => l.To == end);

    /// <summary>The difference between two chains is known, so their last lengths are linked from that start.</summary>
    public void AddLink(PairOfChains pair) =>
        (_links[pair.End] ??= []).Add(new Link(pair.Start, pair.One[^1], pair.Other[^1]));

    /// <summary>
    /// Divides the lengths that arrive at a point, coming from one start, into groups that are linked, and returns
    /// the best length of each group. The best of all comes first.
    /// </summary>
    public IReadOnlyList<ChainLength> BestOfEachGroup(ChainTree tree, int point)
    {
        var arriving = Arriving(point).Where(l => tree.Reaches(l.From)).OrderBy(tree.CostThrough).ThenBy(l => l.Order).ToList();
        if (arriving.Count < 2 || _links[point] is not { } links) return arriving;

        var placeOf = arriving.Select((length, place) => (length, place)).ToDictionary(p => p.length, p => p.place);
        // For each length a better one of its group, or itself if it is the best.
        var better = Enumerable.Range(0, arriving.Count).ToArray();
        foreach (var link in links)
        {
            // The start rule: a link counts only if its start can be reached from here.
            if (!tree.Reaches(link.Start)) continue;
            var (one, other) = (BestOf(placeOf[link.One]), BestOf(placeOf[link.Other]));
            better[Math.Max(one, other)] = Math.Min(one, other);
        }
        return arriving.Where((_, place) => better[place] == place).ToList();

        int BestOf(int place)
        {
            while (better[place] != place) place = better[place] = better[better[place]];
            return place;
        }
    }
    /// <summary>The best chain from one point to every point up to the end given.</summary>
    public ChainTree ChainsFrom(int start, int end) => new(this, start, end, stopWhereAllMeet: false);

    /// <summary>
    /// The same, but only as far as the first point that every chain has to pass. What lies beyond it is the same as
    /// seen from that point.
    /// </summary>
    public ChainTree ChainsUntilAllMeet(int start) => new(this, start, Points - 1, stopWhereAllMeet: true);

    /// <summary>One bit for every point that a chain leads to, for each start.</summary>
    public ulong[]? ReachableFrom(int start) => (_reachable ??= FindReachable())[start];

    private ulong[]?[] FindReachable()
    {
        var reachable = new ulong[]?[Points];
        for (var start = Points - 1; start >= 0; start--)
        {
            if (_leaving[start] is not { } leaving) continue;
            var own = reachable[start] = new ulong[Points / 64 + 1];
            foreach (var length in leaving)
            {
                Bits.Set(own, length.To);
                if (reachable[length.To] is { } further) Bits.Include(own, further);
            }
        }
        return reachable;
    }
}

/// <summary>The best chain from one start to every point it leads to. No other chain is ever listed.</summary>
/// <remarks>
/// Best means: as few assumed lengths as possible, then as few disputed ones, then as few labels. The rest is decided
/// by a fixed order. Displayed values play no part, so a chain is never chosen because it agrees.
/// </remarks>
internal sealed class ChainTree
{
    // One number instead of three: a line would need two million labels before they could run into each other.
    private const long Assumed = 1L << 42;
    private const long Disputed = 1L << 21;
    private const long NotReached = long.MaxValue;

    private readonly Network _network;
    private readonly int _start;
    private long[] _cost;
    private ChainLength?[] _last;

    public ChainTree(Network network, int start, int end, bool stopWhereAllMeet)
    {
        _network = network;
        _start = start;
        // From the start only, since nothing leads backwards. Grows as needed, because most chains are short.
        _cost = [0];
        _last = [null];
        Farthest = start;

        for (var point = start; point <= Farthest; point++)
        {
            if (!Reaches(point)) continue;
            // No length found so far goes beyond this point.
            if (stopWhereAllMeet && point == Farthest && point > start) break;
            foreach (var next in network.Leaving(point))
            {
                if (next.To > end) continue;
                var (cost, at) = (CostThrough(next), next.To - start);
                if (at >= _cost.Length) Grow(at + 1);
                if (cost > _cost[at] || (cost == _cost[at] && next.Order > _last[at]!.Order)) continue;
                (_cost[at], _last[at]) = (cost, next);
                Farthest = Math.Max(Farthest, next.To);
            }
        }
    }

    private void Grow(int needed)
    {
        var before = _cost.Length;
        Array.Resize(ref _cost, Math.Max(needed, 2 * before));
        Array.Resize(ref _last, _cost.Length);
        Array.Fill(_cost, NotReached, before, _cost.Length - before);
    }

    public int Farthest { get; }

    public bool Reaches(int point) => point >= _start && point - _start < _cost.Length && _cost[point - _start] != NotReached;

    /// <summary>Of the best chain that ends with this length.</summary>
    public long CostThrough(ChainLength last) => _cost[last.From - _start] + 1
        + (last.IsEstablished ? 0 : Assumed)
        + (_network.NeedsChoice(last) ? Disputed : 0);

    public long CostTo(int point) => _cost[point - _start];

    public ImmutableArray<ChainLength> ChainTo(int point)
    {
        var chain = ImmutableArray.CreateBuilder<ChainLength>();
        for (; point > _start; point = chain[^1].From) chain.Add(_last[point - _start]!);
        chain.Reverse();
        return chain.ToImmutable();
    }

    public ImmutableArray<ChainLength> ChainThrough(ChainLength last) => ChainTo(last.From).Add(last);
}

internal static class Bits
{
    public static void Set(ulong[] bits, int position) => bits[position >> 6] |= 1UL << (position & 63);

    public static bool Has(ulong[] bits, int position) => (bits[position >> 6] & (1UL << (position & 63))) != 0;

    public static void Include(ulong[] bits, ulong[] others)
    {
        for (var i = 0; i < bits.Length; i++) bits[i] |= others[i];
    }

    public static ulong[] InBoth(ulong[] one, ulong[] other)
    {
        var both = new ulong[one.Length];
        for (var i = 0; i < both.Length; i++) both[i] = one[i] & other[i];
        return both;
    }

    /// <summary>In ascending order.</summary>
    public static IEnumerable<int> Positions(ulong[] bits)
    {
        for (var i = 0; i < bits.Length; i++)
            for (var rest = bits[i]; rest != 0; rest &= rest - 1)
                yield return (i << 6) + BitOperations.TrailingZeroCount(rest);
    }
}
