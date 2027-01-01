using CivilDynamoTools.QA.Core.Arithmetic;
using CivilDynamoTools.QA.Core.Lines;
using CivilDynamoTools.QA.Core.Results;
using static CivilDynamoTools.QA.Core.Tests.Models.Make;

namespace CivilDynamoTools.QA.Core.Tests.Models;

/// <summary>A review must refuse to lose, repeat or misplace a comparison, whatever later produces it.</summary>
public class LineReviewTests
{
    // 50.00 and 50.01 on 0-1 contradict each other. 60.01 on 1-2 agrees. The assumed 50.05 differs from 50.00.
    private static readonly DimensionedLine OneLine = Line(
        Label("a", 0, 1, 50.00m), Label("b", 0, 1, 50.01m, LineSide.B), Label("c", 1, 2, 60.01m), Label("d", 1, 2, 60.01m, LineSide.B),
        new Dimension(Source("x"), Extent.Assumed(P(0), P(1), "Synthetic"), LineSide.Unknown, Measured(50.05m)),
        Label("whole", 0, 2, 110.01m, LineSide.Unknown));

    private static Comparison Compare(params string[] routes) => ComparisonArithmetic.Evaluate(OneLine, routes.Select(route =>
    {
        var labels = route.Split(' ').Select(id => OneLine.Dimensions.Single(d => d.Source.ObjectId == id)).ToList();
        return Route.Create(OneLine, labels[0].Extent is SpanExtent { Ends: var ends } ? ends.First : P(0), labels);
    }));

    private static readonly Comparison Contradiction = Compare("a", "b");
    private static readonly Comparison Agreement = Compare("c", "d");
    private static readonly Comparison WithAssumed = Compare("a", "x");
    private static readonly Comparison Unresolved = ComparisonArithmetic.Evaluate(
        Line([.. OneLine.Dimensions, Label("a2", 0, 1, 50.02m)]),
        [
            Route.Create(Line([.. OneLine.Dimensions, Label("a2", 0, 1, 50.02m)]), P(0), OneLine.Dimensions.Where(d => d.Source.ObjectId is "a" or "c")),
            Route.Create(OneLine, P(0), OneLine.Dimensions.Where(d => d.Source.ObjectId == "whole")),
        ]);

    private static Issue IssueOf(IssueBasis basis, IEnumerable<Comparison> comparisons, IEnumerable<SourceId>? locations = null, IEnumerable<Issue>? related = null) =>
        new("EXAMPLE-LINE", basis, comparisons, locations ?? [], related ?? []);

    private static readonly Issue Established = IssueOf(IssueBasis.Established, [Contradiction], [Source("a")]);
    private static readonly Issue Assumption = IssueOf(IssueBasis.Assumption, [WithAssumed], related: [Established]);

    private static LineAssessment AssessmentWith(params CoverageLimitation[] limitations) => new(
        limitations.Length == 0 ? EvaluationCoverage.Full : EvaluationCoverage.Partial, DifferenceStatus.Found, true, limitations, []);

    private static LineReview Create(IEnumerable<Comparison> found, IEnumerable<Issue> issues, IEnumerable<Comparison> agreements,
        IEnumerable<UnresolvedFinding>? unresolved = null, CoverageLimitation? searchStopped = null, CoverageLimitation? reported = null) => new(
        "EXAMPLE-LINE", new ComparisonSearch(found, [], [], searchStopped is null ? [] : [searchStopped]),
        reported is null ? AssessmentWith() : AssessmentWith(reported), issues, unresolved ?? [], agreements);

    [Fact]
    public void Every_comparison_has_exactly_one_place()
    {
        Comparison[] found = [Contradiction, WithAssumed, Agreement];
        var review = Create(found, [Established, Assumption], [Agreement]);

        Assert.Equal(Severity.High, review.HighestListedSeverity);
        // One is missing, twice there, was never found, or is replaced by an equal copy.
        Assert.Throws<ArgumentException>(() => Create(found, [Established, Assumption], []));
        Assert.Throws<ArgumentException>(() => Create(found, [Established], [Agreement]));
        Assert.Throws<ArgumentException>(() => Create(found, [Established, Assumption], [Agreement, Agreement]));
        Assert.Throws<ArgumentException>(() => Create([Contradiction, WithAssumed], [Established, Assumption], [Agreement]));
        Assert.Throws<ArgumentException>(() => Create(found, [Established, Assumption], [Compare("c", "d")]));
    }

    [Fact]
    public void A_difference_cannot_be_listed_as_an_agreement_or_the_other_way_around()
    {
        Assert.Throws<ArgumentException>(() => Create([Contradiction], [], [Contradiction]));
        Assert.Throws<ArgumentException>(() => IssueOf(IssueBasis.Established, [Agreement]));
        Assert.Throws<ArgumentException>(() => IssueOf(IssueBasis.Established, []));
    }

    [Fact]
    public void Established_and_assumed_comparisons_never_share_an_issue()
    {
        Assert.Throws<ArgumentException>(() => IssueOf(IssueBasis.Established, [Contradiction, WithAssumed]));
        Assert.Throws<ArgumentException>(() => IssueOf(IssueBasis.Assumption, [Contradiction, WithAssumed]));
        // An established issue does not mention assumptions, and assumptions refer only to established ones.
        Assert.Throws<ArgumentException>(() => IssueOf(IssueBasis.Established, [Contradiction], related: [Assumption]));
        Assert.Throws<ArgumentException>(() => IssueOf(IssueBasis.Assumption, [WithAssumed], related: [Assumption]));
        Assert.Throws<ArgumentException>(() => Create([WithAssumed], [Assumption], []));
    }

    [Fact]
    public void Only_a_high_issue_of_a_complete_search_suggests_a_location()
    {
        Assert.Throws<ArgumentException>(() => IssueOf(IssueBasis.Assumption, [WithAssumed], [Source("a")]));

        var limit = new CoverageLimitation(CoverageLimitationKind.ResourceLimit, [], new PointPair(P(0), P(3)));
        Assert.Throws<ArgumentException>(() => Create([Contradiction], [Established], [], searchStopped: limit, reported: limit));
        var without = IssueOf(IssueBasis.Established, [Contradiction]);
        Assert.NotNull(Create([Contradiction], [without], [], searchStopped: limit, reported: limit));
        Assert.Throws<ArgumentException>(() => Create([Contradiction], [without], [], searchStopped: limit));
    }

    [Fact]
    public void Something_unresolved_names_the_issue_behind_it()
    {
        Assert.IsType<UnresolvedResult>(Unresolved.Evaluation);
        Assert.NotNull(Create([Contradiction, Unresolved], [Established], [], [new UnresolvedFinding(Unresolved, [Established])]));
        Assert.Throws<ArgumentException>(() => new UnresolvedFinding(Unresolved, []));
        Assert.Throws<ArgumentException>(() => new UnresolvedFinding(Agreement, [Established]));
        Assert.Throws<ArgumentException>(() => Create([Unresolved], [], [], [new UnresolvedFinding(Unresolved, [Established])]));
    }

    [Fact]
    public void An_identity_depends_on_the_place_and_the_labels_only()
    {
        var identity = ComparisonIdentity.Of("EXAMPLE-LINE", Contradiction);

        Assert.Equal(identity, ComparisonIdentity.Of("EXAMPLE-LINE", Compare("b", "a")));
        Assert.NotEqual(identity, ComparisonIdentity.Of("ANOTHER-LINE", Contradiction));
        Assert.NotEqual(identity, ComparisonIdentity.Of("EXAMPLE-LINE", WithAssumed));
        Assert.Equal(ComparisonKind.SameExtent, identity.Kind);

        // Another value, and the line read from the other end.
        var changed = Line(Label("a", 0, 1, 51.00m), Label("b", 0, 1, 50.01m, LineSide.B)).Reversed();
        Assert.Equal(identity, ComparisonIdentity.Of("EXAMPLE-LINE", ComparisonArithmetic.Evaluate(changed, changed.Dimensions.Select(d => Route.Create(changed, P(1), [d])))));
    }

    [Fact]
    public void Identities_of_sources_with_unusual_characters_stay_apart()
    {
        // Written one after the other without care, both would read the same.
        ComparisonIdentity Of(string one, string other)
        {
            var line = Line(Label(one, 0, 1, 50m), Label(other, 0, 1, 50m, LineSide.B));
            return ComparisonIdentity.Of("EXAMPLE-LINE", ComparisonArithmetic.Evaluate(line, line.Dimensions.Select(d => Route.Create(line, P(0), [d]))));
        }
        Assert.NotEqual(Of("1", "2|3"), Of("1|2", "3"));
        Assert.NotEqual(Of("1", "1:2"), Of("1:1", "2"));
    }
}
