using System.Collections.Immutable;
using CivilDynamoTools.QA.Core.Lines;
using CivilDynamoTools.QA.Core.Results;

namespace CivilDynamoTools.QA.Core.Assessment;

/// <summary>Groups comparisons that differ into issues, and puts them in order.</summary>
/// <remarks>
/// Established comparisons are grouped as if no others existed. Those that rely on an assumption are grouped separately, and only
/// refer to established issues. So a guess never changes, connects or hides an established finding.
/// </remarks>
internal static class IssueGrouping
{
    /// <param name="Place">In the search. It is the same for the same line, so it decides where nothing else does.</param>
    private sealed record Failing(Comparison Comparison, int Place, int Start, int End, SourceId LowestSource)
    {
        public Severity Severity => ((ArithmeticResult)Comparison.Evaluation).Severity;

        public ComparisonKind Kind => ComparisonIdentity.KindOf(Comparison);
    }

    /// <param name="line">In the direction in which it was searched.</param>
    public static ImmutableArray<Issue> Group(DimensionedLine line, ComparisonSearch search)
    {
        var failing = search.Comparisons
            .Select((c, place) => (Comparison: c, Place: place))
            .Where(c => c.Comparison.Evaluation is ArithmeticResult { Difference: > 0 })
            .Select(c => new Failing(c.Comparison, c.Place, line.PositionOf(c.Comparison.Start), line.PositionOf(c.Comparison.End),
                c.Comparison.Dimensions.Min(d => d.Source)!))
            .ToLookup(f => Issue.BasisOf(f.Comparison));

        var locations = new ReviewLocations(search);
        var issues = new List<(Failing First, Issue Issue)>();
        var establishedIssueOf = new Dictionary<SourceId, Issue>();
        foreach (var group in ThatShareLabels(failing[IssueBasis.Established]))
        {
            var comparisons = group.Select(f => f.Comparison).ToList();
            var issue = new Issue(line.Id, IssueBasis.Established, comparisons,
                group.Any(f => f.Severity == Severity.High) ? locations.For(comparisons) : [], related: []);
            issues.Add((group[0], issue));
            foreach (var label in comparisons.SelectMany(c => c.Dimensions)) establishedIssueOf[label.Source] = issue;
        }

        var established = InOrder(issues).ToList();
        foreach (var group in ThatShareLabels(failing[IssueBasis.Assumption]))
        {
            var related = group.SelectMany(f => f.Comparison.Dimensions)
                .Select(d => establishedIssueOf.GetValueOrDefault(d.Source)).OfType<Issue>().ToHashSet();
            issues.Add((group[0], new Issue(line.Id, IssueBasis.Assumption, group.Select(f => f.Comparison), [], established.Where(related.Contains))));
        }
        return [.. InOrder(issues)];
    }

    private static IEnumerable<Issue> InOrder(IEnumerable<(Failing First, Issue Issue)> issues) => issues
        .OrderByDescending(i => i.Issue.Severity)
        .ThenBy(i => i.First.Start).ThenBy(i => i.First.End).ThenBy(i => i.First.Kind).ThenBy(i => i.First.LowestSource)
        .ThenBy(i => i.Issue.Basis).ThenBy(i => i.First.Place)
        .Select(i => i.Issue);

    /// <summary>Each group with its smallest stretch first. That never depends on severity, which an edit can change.</summary>
    private static IEnumerable<List<Failing>> ThatShareLabels(IEnumerable<Failing> failing)
    {
        // The number of points passed, not the length, because lengths can be equal except for the last bit.
        var all = failing.OrderBy(f => f.End - f.Start).ThenBy(f => f.Start).ThenBy(f => f.Kind).ThenBy(f => f.LowestSource).ThenBy(f => f.Place).ToList();
        var groups = new Groups(all.Count);
        var usedBy = new Dictionary<SourceId, int>();
        for (var i = 0; i < all.Count; i++)
            foreach (var label in all[i].Comparison.Dimensions)
                if (!usedBy.TryAdd(label.Source, i)) groups.Join(i, usedBy[label.Source]);
        return all.Select((f, i) => (Failing: f, Group: groups.Of(i))).GroupBy(f => f.Group, f => f.Failing).Select(g => g.ToList());
    }
}
