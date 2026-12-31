using System.Collections.Immutable;
using CivilDynamoTools.QA.Core.Arithmetic;
using CivilDynamoTools.QA.Core.Lines;

namespace CivilDynamoTools.QA.Core.Discovery;

/// <summary>A label that can take part in arithmetic: it has a measured value and a known extent.</summary>
/// <param name="Index">Its place among the usable labels of the line, in order of source.</param>
/// <param name="From">Position of its first point along the line.</param>
internal sealed record UsableLabel(int Index, Dimension Dimension, int From, int To)
{
    public bool IsEstablished => ComparisonArithmetic.IsEstablished(Dimension);

    public DisplayedValue Value => ComparisonArithmetic.ValueOf(Dimension);

    public static ImmutableArray<UsableLabel> ReadAll(DimensionedLine line)
    {
        var labels = ImmutableArray.CreateBuilder<UsableLabel>();
        foreach (var dimension in line.Dimensions)
        {
            if (dimension.Measured is null || dimension.Extent is not SpanExtent { Ends: var ends }) continue;
            var (one, other) = (line.PositionOf(ends.First), line.PositionOf(ends.Second));
            labels.Add(new UsableLabel(labels.Count, dimension, Math.Min(one, other), Math.Max(one, other)));
        }
        return labels.ToImmutable();
    }
}

/// <summary>
/// One length that a chain can use: an extent as one side shows it. Several labels of one side for one extent are one
/// length, so that a chain cannot count it twice.
/// </summary>
/// <remarks>
/// This is the only place where displayed values influence which comparisons are made. The question is always
/// whether labels of the SAME extent show different values, and never whether a total agrees.
/// </remarks>
internal sealed class ChainLength
{
    private ChainLength(int order, UsableLabel shown, bool isDisputed, bool isDisputedAcrossSides)
    {
        Order = order;
        Shown = shown;
        IsDisputed = isDisputed;
        IsDisputedAcrossSides = isDisputedAcrossSides;
    }

    /// <summary>Its place in the list of lengths. Decides between routes that are otherwise equally good.</summary>
    public int Order { get; }

    /// <summary>The label that stands for this length: of equal values the finest precision.</summary>
    public UsableLabel Shown { get; }

    public int From => Shown.From;

    public int To => Shown.To;

    public LineSide Side => Shown.Dimension.Side;

    /// <summary>False only if nothing on this side and extent is established.</summary>
    public bool IsEstablished => Shown.IsEstablished;

    /// <summary>Labels of this side show different values, so any chain that uses it needs a choice.</summary>
    public bool IsDisputed { get; }

    /// <summary>
    /// Established labels of any side show different values. A mixed chain could take the value from either side,
    /// so it would need a choice as well.
    /// </summary>
    public bool IsDisputedAcrossSides { get; }

    /// <param name="labels">All in one unit.</param>
    public static ImmutableArray<ChainLength> Combine(IEnumerable<UsableLabel> labels)
    {
        var lengths = ImmutableArray.CreateBuilder<ChainLength>();
        foreach (var extent in labels.GroupBy(l => (l.From, l.To)).OrderBy(g => g.Key))
        {
            var isDisputedAcrossSides = ShowDifferentValues(extent.Where(l => l.IsEstablished));
            foreach (var side in extent.GroupBy(l => l.Dimension.Side).OrderBy(g => g.Key))
            {
                // An assumed label neither replaces nor disputes an established one. It is still compared directly.
                var used = side.Any(l => l.IsEstablished) ? side.Where(l => l.IsEstablished).ToList() : side.ToList();
                lengths.Add(new ChainLength(
                    lengths.Count,
                    used.OrderByDescending(l => l.Value.DecimalPlaces).ThenBy(l => l.Index).First(),
                    ShowDifferentValues(used),
                    isDisputedAcrossSides));
            }
        }
        return lengths.ToImmutable();
    }

    private static bool ShowDifferentValues(IEnumerable<UsableLabel> labels) =>
        labels.Select(l => l.Value.Value).Distinct().Skip(1).Any();
}

/// <summary>Two chains with the same ends.</summary>
internal sealed record PairOfChains(int Start, int End, ImmutableArray<ChainLength> One, ImmutableArray<ChainLength> Other)
{
    public IEnumerable<ChainLength> Lengths => One.Concat(Other);
}
