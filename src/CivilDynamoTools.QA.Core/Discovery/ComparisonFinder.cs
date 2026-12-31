using CivilDynamoTools.QA.Core.Lines;
using CivilDynamoTools.QA.Core.Results;

namespace CivilDynamoTools.QA.Core.Discovery;

/// <summary>
/// Finds which displayed dimensions along one straight line describe the same length, and compares them.
/// </summary>
/// <remarks>
/// <para>The choice depends on where the labels are, not on whether they agree. The one exception is a dispute: labels
/// of the same extent that show different values. A chain that would have to choose between them is unresolved.</para>
/// <para>It lists enough comparisons to carry the information of every allowed one, in every stretch of the line, and not all
/// of them. It never lists all chains, because their number grows exponentially.</para>
/// </remarks>
public static class ComparisonFinder
{
    public static ComparisonSearch Find(DimensionedLine line) => Find(line, SearchLimits.Default);

    internal static ComparisonSearch Find(DimensionedLine line, SearchLimits limits)
    {
        Guard.NotNull(line, nameof(line));
        // Always read from the same end, so the direction in which a line was drawn has no effect.
        var (first, last) = (line.Points[0].Id, line.Points[^1].Id);
        if (first.CompareTo(last) > 0)
        {
            line = line.Reversed();
            (first, last) = (last, first);
        }

        var labels = UsableLabel.ReadAll(line);
        var budget = new SearchBudget(limits);
        var units = labels.GroupBy(l => l.Value.Unit).OrderBy(g => g.Key).Select(g => new UnitSearch(line, g, budget)).ToList();
        var limitations = new List<CoverageLimitation>();

        // Established labels of every unit first. If a limit is reached, assumed ones must not be the reason that
        // something established is missing.
        var isComplete = line.Points.Length <= limits.Points
            && units.All(u => u.FindEstablished())
            && units.All(u => u.FindAssumed())
            && units.All(u => u.FindUnchecked(limitations));
        if (!isComplete)
            limitations.Add(new CoverageLimitation(CoverageLimitationKind.ResourceLimit, [], new PointPair(first, last)));

        var comparisons = units.SelectMany(u => u.Comparisons).ToList();
        var compared = comparisons.SelectMany(c => c.Dimensions).Select(d => d.Source)
            .Concat(comparisons.Select(c => c.Evaluation).OfType<UnresolvedResult>().SelectMany(u => u.DisputedSources))
            .ToHashSet();
        var usable = labels.Select(l => l.Dimension.Source).ToHashSet();
        return new ComparisonSearch(
            comparisons,
            notCompared: labels.Select(l => l.Dimension.Source).Where(s => !compared.Contains(s)),
            notUsable: line.Dimensions.Select(d => d.Source).Where(s => !usable.Contains(s)),
            limitations);
    }
}
