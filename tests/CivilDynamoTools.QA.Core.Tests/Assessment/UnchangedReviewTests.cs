using System.Globalization;
using CivilDynamoTools.QA.Core.Assessment;
using CivilDynamoTools.QA.Core.Discovery;
using CivilDynamoTools.QA.Core.Lines;
using CivilDynamoTools.QA.Core.Results;
using CivilDynamoTools.QA.Core.Tests.Discovery;
using CivilDynamoTools.QA.Core.Tests.Reference;
using CivilDynamoTools.QA.Core.Tests.ReferenceCases;

namespace CivilDynamoTools.QA.Core.Tests.Assessment;

/// <summary>
/// Changes to a line, and exactly what they must leave unchanged in its review. Each runs on every hand-worked case and on
/// random and crowded lines.
/// </summary>
[Trait("Category", "Exhaustive")]
public class UnchangedReviewTests
{
    private static IEnumerable<(string Name, TestLine Line)> Lines =>
    [
        .. Cases.All.Select(c => ($"Case {c.Id}", TestLine.Of(c))),
        .. Enumerable.Range(0, Layouts.RandomCount).Select(seed => ($"Unused labels, seed {seed}", Layouts.WithUnusedLabels(seed))),
        .. Enumerable.Range(0, Layouts.RandomCount).Select(seed => ($"Crowded, seed {seed}", Layouts.Crowded(seed))),
    ];

    private static LineReview Review(DimensionedLine line) => LineReviewer.Review(line);

    private static string Name(IssueIdentity identity) => $"{identity.Basis} {identity.First}";

    private static string Write(Issue issue) =>
        $"{Name(issue.Identity)} {issue.Severity} [{string.Join("; ", Findings.Exact(issue.Comparisons))}] at {string.Join(" ", issue.SuggestedReviewLocations.Select(s => s.ObjectId))}"
        + $" related to {string.Join(", ", issue.Related.Select(r => Name(r.Identity)))}";

    /// <summary>Everything in the result, in its order.</summary>
    private static List<string> Everything(LineReview review) =>
    [
        $"{review.LineId} {review.Assessment.Coverage} {review.Assessment.Differences} {string.Join(" ", review.Assessment.Reservations)} {review.HighestListedSeverity}",
        .. review.Assessment.Limitations.Select(l => $"{l.Kind} {l.Stretch} {string.Join(" ", l.Sources.Select(s => s.ObjectId))}"),
        .. review.Assessment.ClosePoints.Select(p => $"close {p}"),
        .. review.Issues.Select(Write),
        .. review.Unresolved.Select(u => $"{Findings.Exact([u.Comparison])[0]} because of {string.Join(", ", u.BecauseOf.Select(i => Name(i.Identity)))}"),
        .. Findings.Exact(review.Agreements),
    ];

    private static string? Difference(List<string> before, List<string> after) => before.SequenceEqual(after) ? null
        : $"lost {string.Join(" | ", before.Except(after))}; new {string.Join(" | ", after.Except(before))}";

    // Assumed labels

    /// <summary>The established issues with their evidence, locations, identities and order, and what is unresolved because of them.</summary>
    private static List<string> Established(LineReview review) =>
    [
        .. review.Issues.Where(i => i.Basis == IssueBasis.Established).Select(Write),
        .. review.Unresolved.Where(u => !Findings.ReliesOnAssumed(u.Comparison))
            .Select(u => $"{Findings.Exact([u.Comparison])[0]} because of {string.Join(", ", u.BecauseOf.Select(i => Name(i.Identity)))}"),
    ];

    /// <summary>
    /// Two versions of one record stay, even if one is assumed. Neither is used, and that is a problem with or without assumptions.
    /// </summary>
    private static DimensionedLine WithoutAssumed(TestLine line) => (line with
    {
        Labels = [.. line.Labels.Where(l => l.Status != ExtentStatus.Assumed || line.Labels.Count(o => o.Key == l.Key) > 1)],
    }).ToLine();

    [Fact]
    public void Removing_every_assumed_label_leaves_the_established_issues_exactly_as_they_were() => TestLine.AssertNone(Lines, line =>
        Difference(Established(Review(line.ToLine())), Established(Review(WithoutAssumed(line)))));

    /// <summary>Decision 3d, taken literally: remove them, and review the line again.</summary>
    [Fact]
    public void Coverage_is_full_only_if_it_is_also_full_without_the_assumed_labels() => TestLine.AssertNone(Lines, line =>
        Review(line.ToLine()).Assessment.Coverage == EvaluationCoverage.Full && Review(WithoutAssumed(line)).Assessment.Coverage != EvaluationCoverage.Full
            ? "full only because of an assumption" : null);

    /// <summary>One at a time, because several could cancel each other's effect.</summary>
    [Fact]
    public void Adding_an_assumed_label_anywhere_leaves_the_established_issues_exactly_as_they_were() => TestLine.AssertNone(Lines.Where((_, i) => i % 5 == 0), line =>
    {
        var before = Established(Review(line.ToLine()));
        for (var from = 0; from < line.Points.Length; from++)
            for (var to = from + 1; to < line.Points.Length; to++)
                foreach (var side in new[] { LineSide.A, LineSide.Unknown })
                {
                    if (line.Points[from].Station == line.Points[to].Station) continue;
                    var more = new CaseLabel("X", side, line.Points[from].Number, line.Points[to].Number, "77.77") { Status = ExtentStatus.Assumed };
                    if (Difference(before, Established(Review((line with { Labels = line.Labels.Add(more) }).ToLine()))) is { } problem) return $"{more}: {problem}";
                }
        return null;
    });


    // The way in which the line is supplied: the complete result stays the same

    private static void AssertExact(Func<TestLine, DimensionedLine> change) => TestLine.AssertNone(Lines, line =>
        Difference(Everything(Review(line.ToLine())), Everything(Review(change(line)))));

    [Fact]
    public void Order_of_the_labels() => AssertExact(line =>
    {
        var dice = new Dice(line.Labels.Length);
        return (line with { Labels = [.. line.Labels.OrderBy(_ => dice.Next(1000))] }).ToLine();
    });

    [Fact]
    public void Direction_in_which_the_line_is_supplied() => AssertExact(line => line.ToLine().Reversed());

    [Fact]
    public void Labels_supplied_twice() => AssertExact(line => (line with { Labels = [.. line.Labels, .. line.Labels] }).ToLine());

    [Fact]
    public void Direction_and_marking_of_the_labels() => AssertExact(line => (line with
    {
        Labels = [.. line.Labels.Select(l => l with { From = l.To, To = l.From, Marked = !l.Marked })],
    }).ToLine());

    // Values

    /// <summary>
    /// Every extent gets another length, and labels of one extent keep their differences. Then the same comparisons are listed,
    /// and each keeps its identity. So does every issue that still starts with the same comparison.
    /// </summary>
    [Fact]
    public void Other_values_change_no_identity() => TestLine.AssertNone(Lines, line =>
    {
        static int Shift(CaseLabel l) => new Dice((Math.Min(l.From, l.To) * 1000) + Math.Max(l.From, l.To)).Next(700);
        var (one, other) = (line.ToLine(), (line with
        {
            Labels = [.. line.Labels.Select(l => l with { Shown = (l.Value + Shift(l)).ToString("F" + l.DecimalPlaces, CultureInfo.InvariantCulture) })],
        }).ToLine());
        List<ComparisonIdentity> Identities(DimensionedLine l) => [.. ComparisonFinder.Find(l).Comparisons.Select(c => ComparisonIdentity.Of(l.Id, c))];
        var before = Identities(one);
        if (!before.SequenceEqual(Identities(other))) return "a comparison has another identity";
        if (before.Distinct().Count() != before.Count) return "two comparisons have the same identity";

        var issues = Review(one).Issues.ToDictionary(i => ComparisonIdentity.Of(one.Id, i.Comparisons[0]), i => i.Identity);
        return Review(other).Issues.Any(i => issues.TryGetValue(ComparisonIdentity.Of(other.Id, i.Comparisons[0]), out var was) && was != i.Identity)
            ? "an issue has another identity" : null;
    });
}
