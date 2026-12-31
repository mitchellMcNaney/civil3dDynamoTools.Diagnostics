namespace CivilDynamoTools.QA.Core.Discovery;

/// <summary>
/// Decides which chains to compare. Each rule names only what does not follow from comparisons that are already known.
/// The proof is in docs/milestone-1-proposal.md, section 5.
/// </summary>
/// <remarks>
/// Results are produced one at a time, so the caller can stop at a resource limit.
/// </remarks>
internal static class SelectionRules
{
    /// <summary>
    /// The start rule, for chains within one network.
    /// </summary>
    /// <remarks>
    /// <para>At each point, go through the possible starts from nearest to farthest. Lengths that arrive there are
    /// already linked if they were compared from a start that THIS start leads to. If separate groups remain, compare
    /// one length of each, from here.</para>
    /// <para>"Nearest" alone would be wrong: an earlier start does not always lead to a later one, and then it
    /// needs its own comparison (reference case 41).</para>
    /// </remarks>
    public static IEnumerable<PairOfChains> WithinNetwork(Network network)
    {
        for (var start = network.Points - 1; start >= 0; start--)
        {
            // With only one way to go, everything from here has been compared from the next point.
            if (network.Leaving(start).Count < 2) continue;

            var tree = network.ChainsUntilAllMeet(start);
            for (var end = start + 1; end <= tree.Farthest; end++)
            {
                if (!tree.Reaches(end) || network.Arriving(end).Count < 2) continue;
                var separate = network.BestOfEachGroup(tree, end);
                foreach (var other in separate.Skip(1))
                {
                    var pair = new PairOfChains(start, end, tree.ChainThrough(separate[0]), tree.ChainThrough(other));
                    network.AddLink(pair);
                    yield return pair;
                }
            }
        }
    }

    /// <summary>
    /// One side against the other, wherever both cover a stretch from end to end. If both also meet at a point in between,
    /// the shorter stretches are compared instead.
    /// </summary>
    /// <param name="isKnown">True if the two sides have been compared over this stretch.</param>
    public static IEnumerable<PairOfChains> BetweenSides(Network one, Network other, Func<int, int, bool> isKnown)
    {
        // For each start, the points that both sides lead to.
        var shared = new ulong[]?[one.Points];
        for (var start = one.Points - 1; start >= 0; start--)
        {
            if (one.ReachableFrom(start) is not { } onOne || other.ReachableFrom(start) is not { } onOther) continue;
            shared[start] = Bits.InBoth(onOne, onOther);

            var ends = new List<int>();
            var throughAnother = new ulong[shared[start]!.Length];
            foreach (var end in Bits.Positions(shared[start]!))
            {
                if (Bits.Has(throughAnother, end)) continue;
                if (shared[end] is { } further) Bits.Include(throughAnother, further);

                // Two single labels were compared directly.
                if (one.Between(start, end) is not null && other.Between(start, end) is not null) continue;
                if (!isKnown(start, end)) ends.Add(end);
            }
            if (ends.Count == 0) continue;

            var (chainsOfOne, chainsOfOther) = (one.ChainsFrom(start, ends[^1]), other.ChainsFrom(start, ends[^1]));
            foreach (var end in ends)
                yield return new PairOfChains(start, end, chainsOfOne.ChainTo(end), chainsOfOther.ChainTo(end));
        }
    }

    /// <summary>
    /// A label whose side is unknown, against a side that covers its extent. One side is enough, because the two sides
    /// are compared with each other. A chain with such a label is always a mixed one.
    /// </summary>
    public static IEnumerable<PairOfChains> SingleLengths(IEnumerable<ChainLength> lengths, Network one, Network other)
    {
        foreach (var length in lengths)
        {
            var (start, end) = (length.From, length.To);
            // Compared directly with a label of that side.
            if (one.Between(start, end) is not null || other.Between(start, end) is not null) continue;

            var best = new[] { one, other }.Select(side => side.ChainsFrom(start, end)).Where(tree => tree.Reaches(end))
                .MinBy(tree => tree.CostTo(end));
            if (best is not null) yield return new PairOfChains(start, end, [length], best.ChainTo(end));
        }
    }
}
