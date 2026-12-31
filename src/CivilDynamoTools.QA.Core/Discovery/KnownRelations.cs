using System.Numerics;

namespace CivilDynamoTools.QA.Core.Discovery;

/// <summary>
/// Answers whether the result of one comparison follows from others, by adding and subtracting them.
/// </summary>
/// <remarks>
/// <para>A comparison is a row: +1 for each label on one side of the equation and -1 for each on the other. Its difference is
/// that row times the displayed values. If the row is a combination of others, its difference is the same combination of
/// theirs. Displayed values are not needed to find out.</para>
/// <para>Whole numbers only, so the answer is exact. Rows are kept short: most comparisons have few labels.</para>
/// </remarks>
internal sealed class KnownRelations
{
    private readonly record struct Term(int Label, BigInteger Count);

    // By their first label. Every row starts with its highest one, so removing it leaves only lower ones.
    private readonly Dictionary<int, List<Term>> _rows = [];

    /// <summary>
    /// How many comparisons are independent of each other, among those that use only these labels. All labels of a row
    /// are connected, so if one belongs to a connected group, all do.
    /// </summary>
    public int CountStartingWith(HashSet<int> labels) => _rows.Keys.Count(labels.Contains);

    /// <returns>True if it did not follow from what was known.</returns>
    public bool Add(IEnumerable<int> one, IEnumerable<int> other)
    {
        var rest = Reduce(ToRow(one, other));
        if (rest.Count == 0) return false;
        _rows.Add(rest[0].Label, rest);
        return true;
    }

    public bool Contains(IEnumerable<int> one, IEnumerable<int> other) => Reduce(ToRow(one, other)).Count == 0;

    private static List<Term> ToRow(IEnumerable<int> one, IEnumerable<int> other) =>
        [.. one.Select(label => new Term(label, 1)).Concat(other.Select(label => new Term(label, -1))).OrderByDescending(t => t.Label)];

    /// <summary>Removes the highest label again and again, until no known row starts with it.</summary>
    private List<Term> Reduce(List<Term> row)
    {
        while (row.Count > 0 && _rows.TryGetValue(row[0].Label, out var known))
            row = Combine(row, known[0].Count, known, -row[0].Count);
        return row;
    }

    private static List<Term> Combine(List<Term> one, BigInteger timesOne, List<Term> other, BigInteger timesOther)
    {
        var divisor = BigInteger.GreatestCommonDivisor(timesOne, timesOther);
        (timesOne, timesOther) = (timesOne / divisor, timesOther / divisor);

        var result = new List<Term>(one.Count + other.Count);
        int i = 0, j = 0;
        while (i < one.Count || j < other.Count)
        {
            var label = Math.Max(i < one.Count ? one[i].Label : -1, j < other.Count ? other[j].Label : -1);
            var count = BigInteger.Zero;
            if (i < one.Count && one[i].Label == label) count += one[i++].Count * timesOne;
            if (j < other.Count && other[j].Label == label) count += other[j++].Count * timesOther;
            if (!count.IsZero) result.Add(new Term(label, count));
        }
        return result;
    }
}
