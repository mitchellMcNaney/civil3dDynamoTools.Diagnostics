using System.Numerics;

namespace CivilDynamoTools.QA.Core.Tests.Reference;

/// <summary>
/// Counts how many comparisons are independent, meaning that none can be calculated from the others.
/// </summary>
/// <remarks>
/// <para>Each comparison is a row with +1 for a label on the left, -1 for one on the right and 0 for the rest. Its
/// difference is that row times the displayed values. So if a row is a combination of others, its difference is
/// the same combination of theirs, whatever the values are.</para>
/// <para>If a short list only holds rows of the complete list, and has the same rank, then every row of the complete
/// list is a combination of the short one. That is what "the same information" means.</para>
/// <para>Whole numbers only. Rows are multiplied instead of divided, so nothing is rounded and no tolerance is
/// needed. The numbers can grow, which <see cref="BigInteger"/> allows.</para>
/// </remarks>
internal sealed class RowSpan
{
    private readonly List<(int Pivot, BigInteger[] Row)> _basis = [];

    public int Rank => _basis.Count;

    public static int RankOf(IEnumerable<int[]> rows)
    {
        var span = new RowSpan();
        foreach (var row in rows) span.Add(row);
        return span.Rank;
    }

    /// <returns>True if the row is independent of the rows before it.</returns>
    public bool Add(int[] row)
    {
        var rest = Reduce(row);
        var pivot = Array.FindIndex(rest, value => !value.IsZero);
        if (pivot < 0) return false;
        _basis.Add((pivot, rest));
        return true;
    }

    /// <summary>True if the row is a combination of the rows added so far.</summary>
    public bool Contains(int[] row) => Array.TrueForAll(Reduce(row), value => value.IsZero);

    /// <summary>Removes from the row everything that the basis can express.</summary>
    private BigInteger[] Reduce(int[] row)
    {
        var rest = Array.ConvertAll(row, value => (BigInteger)value);
        // Each basis row is zero at the pivots before it, so one pass in this order is enough.
        foreach (var (pivot, basis) in _basis)
        {
            if (rest[pivot].IsZero) continue;
            var (own, others) = (basis[pivot], rest[pivot]);
            for (var i = 0; i < rest.Length; i++)
                rest[i] = rest[i] * own - basis[i] * others;
        }
        return rest;
    }
}
