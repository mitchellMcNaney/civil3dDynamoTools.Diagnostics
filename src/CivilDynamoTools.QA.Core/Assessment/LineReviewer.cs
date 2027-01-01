using CivilDynamoTools.QA.Core.Discovery;
using CivilDynamoTools.QA.Core.Lines;
using CivilDynamoTools.QA.Core.Results;

namespace CivilDynamoTools.QA.Core.Assessment;

/// <summary>
/// Checks one line: finds the comparisons, says how much they cover, and groups what differs into issues.
/// </summary>
/// <remarks>
/// It does not check whether all labels can be right at once. So no result says that a line is correct.
/// </remarks>
public static class LineReviewer
{
    public static LineReview Review(DimensionedLine line) => Review(line, ReviewSettings.Default);

    public static LineReview Review(DimensionedLine line, ReviewSettings settings)
    {
        Guard.NotNull(settings, nameof(settings));
        return Review(line, ComparisonFinder.Find(line), settings);
    }

    internal static LineReview Review(DimensionedLine line, SearchLimits limits) =>
        Review(line, ComparisonFinder.Find(line, limits));

    /// <summary>For comparisons that were chosen in another way, which tests need.</summary>
    internal static LineReview Review(DimensionedLine line, ComparisonSearch search, ReviewSettings? settings = null)
    {
        line = line.InFixedDirection();
        var assessment = CoverageRules.Assess(line, search, settings ?? ReviewSettings.Default);
        var issues = IssueGrouping.Group(line, search);

        var established = IssueOf(issues, IssueBasis.Established);
        var assumed = IssueOf(issues, IssueBasis.Assumption);
        var unresolved = search.Comparisons.Where(c => c.Evaluation is UnresolvedResult).Select(c =>
        {
            // Labels are disputed only among established ones, or among assumed ones where nothing is established. So each has one
            // issue that explains it. An established comparison never refers to an issue that relies on an assumption.
            var becauseOf = ((UnresolvedResult)c.Evaluation).DisputedSources
                .Select(s => established.GetValueOrDefault(s) ?? (Issue.BasisOf(c) == IssueBasis.Assumption ? assumed.GetValueOrDefault(s) : null))
                .OfType<Issue>().ToHashSet();
            return new UnresolvedFinding(c, issues.Where(becauseOf.Contains));
        });

        return new LineReview(line.Id, search, assessment, issues, unresolved,
            agreements: search.Comparisons.Where(c => c.Evaluation is ArithmeticResult { Difference: 0 }));
    }

    private static Dictionary<SourceId, Issue> IssueOf(IEnumerable<Issue> issues, IssueBasis basis)
    {
        var issueOf = new Dictionary<SourceId, Issue>();
        foreach (var issue in issues.Where(i => i.Basis == basis))
            foreach (var label in issue.Comparisons.SelectMany(c => c.Dimensions))
                issueOf[label.Source] = issue;
        return issueOf;
    }
}
