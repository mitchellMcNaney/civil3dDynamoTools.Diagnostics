using System.Collections.Immutable;
using CivilDynamoTools.QA.Core.Lines;

namespace CivilDynamoTools.QA.Core.Results;

// These types hold and protect the result for a line. LineReviewer creates them.

public enum ComparisonKind
{
    /// <summary>Single labels that describe the same extent.</summary>
    SameExtent = 1,
    /// <summary>At least one route has several labels.</summary>
    Chain,
}

/// <summary>
/// Recognizes the same comparison again after the drawing was edited. It contains no values and no severity, so a corrected
/// number does not turn it into another comparison.
/// </summary>
/// <remarks>
/// It is only as stable as the identities of points and sources. Another label can also change which routes are listed.
/// </remarks>
public sealed record ComparisonIdentity
{
    private readonly string _routes;

    private ComparisonIdentity(string lineId, ComparisonKind kind, PointPair ends, string routes)
    {
        LineId = lineId;
        Kind = kind;
        Ends = ends;
        _routes = routes;
    }

    public string LineId { get; }

    public ComparisonKind Kind { get; }

    public PointPair Ends { get; }

    /// <summary>The direction of the line and the order of the routes have no effect.</summary>
    public static ComparisonIdentity Of(string lineId, Comparison comparison)
    {
        Guard.Text(lineId, nameof(lineId));
        Guard.NotNull(comparison, nameof(comparison));
        // The length before each text keeps different sources apart, whatever characters they contain.
        static string Write(string text) => FormattableString.Invariant($"{text.Length}:{text}");
        var routes = comparison.Routes
            .Select(r => string.Concat(r.Dimensions.Select(d => d.Source).Order().Select(s => Write(s.Drawing) + Write(s.ObjectId) + Write(s.Component))))
            .Order(StringComparer.Ordinal);
        return new ComparisonIdentity(lineId, KindOf(comparison), new PointPair(comparison.Start, comparison.End), string.Join('|', routes));
    }

    internal static ComparisonKind KindOf(Comparison comparison) =>
        comparison.Routes.All(r => r.Dimensions.Length == 1) ? ComparisonKind.SameExtent : ComparisonKind.Chain;
}

/// <summary>What an issue rests on.</summary>
public enum IssueBasis
{
    /// <summary>Every extent is established.</summary>
    Established = 1,
    /// <summary>Each of its comparisons uses an assumed extent. If that is wrong, there may be no issue.</summary>
    Assumption,
}

/// <summary>
/// The identity of the first comparison, with the basis. So an issue keeps its identity as long as the same comparison is its
/// first. It gets another one if a smaller stretch in it starts or stops to fail.
/// </summary>
public sealed record IssueIdentity
{
    internal IssueIdentity(ComparisonIdentity first, IssueBasis basis)
    {
        First = first;
        Basis = basis;
    }

    public ComparisonIdentity First { get; }

    public IssueBasis Basis { get; }
}

/// <summary>Comparisons that differ and share labels, so they may have one cause.</summary>
public sealed class Issue
{
    internal Issue(
        string lineId,
        IssueBasis basis,
        IEnumerable<Comparison> comparisons,
        IEnumerable<SourceId> suggestedReviewLocations,
        IEnumerable<Issue> related)
    {
        Basis = Guard.Defined(basis, nameof(basis));
        Comparisons = Guard.Items(comparisons, nameof(comparisons));
        SuggestedReviewLocations = [.. Guard.Items(suggestedReviewLocations, nameof(suggestedReviewLocations)).Distinct().Order()];
        Related = Guard.Items(related, nameof(related));

        if (Comparisons.IsEmpty || Comparisons.Any(c => c.Evaluation is not ArithmeticResult { Difference: > 0 }))
            throw new ArgumentException("An issue consists of comparisons that differ.", nameof(comparisons));
        if (Comparisons.Any(c => BasisOf(c) != basis))
            throw new ArgumentException("Established comparisons and those that rely on an assumption never form one issue.", nameof(comparisons));
        if (basis == IssueBasis.Established ? !Related.IsEmpty : Related.Any(i => i.Basis != IssueBasis.Established))
            throw new ArgumentException("Only an issue that relies on an assumption refers to others, and only to established ones.", nameof(related));

        Severity = Comparisons.Max(c => ((ArithmeticResult)c.Evaluation).Severity);
        Identity = new IssueIdentity(ComparisonIdentity.Of(lineId, Comparisons[0]), basis);

        // An issue that relies on an assumption is never High.
        if (!SuggestedReviewLocations.IsEmpty && Severity != Severity.High)
            throw new ArgumentException("With rounding differences, every label may be right.", nameof(suggestedReviewLocations));
    }

    public IssueIdentity Identity { get; }

    public IssueBasis Basis { get; }

    /// <summary>That of its most serious comparison.</summary>
    public Severity Severity { get; }

    /// <summary>Smallest stretch first. All their labels are evidence.</summary>
    public ImmutableArray<Comparison> Comparisons { get; }

    /// <summary>
    /// Each of these labels could, by being corrected alone, make all comparisons of the issue agree without disturbing an
    /// established one that does. A place to look first, NOT a confirmed error, and no value is suggested. Often empty.
    /// </summary>
    public ImmutableArray<SourceId> SuggestedReviewLocations { get; }

    /// <summary>For an issue that relies on an assumption: the established issues that hold one of its labels.</summary>
    public ImmutableArray<Issue> Related { get; }

    internal static IssueBasis BasisOf(Comparison comparison) =>
        comparison.Dimensions.All(d => d.Extent is SpanExtent { IsEstablished: true }) ? IssueBasis.Established : IssueBasis.Assumption;
}

/// <summary>A comparison that needs a choice between different values, and the issues about those values.</summary>
public sealed class UnresolvedFinding
{
    internal UnresolvedFinding(Comparison comparison, IEnumerable<Issue> becauseOf)
    {
        Comparison = Guard.NotNull(comparison, nameof(comparison));
        BecauseOf = Guard.Items(becauseOf, nameof(becauseOf));
        if (comparison.Evaluation is not UnresolvedResult)
            throw new ArgumentException("This comparison was evaluated.", nameof(comparison));
        if (BecauseOf.IsEmpty)
            throw new ArgumentException("Labels that show different values are always an issue themselves.", nameof(becauseOf));
    }

    public Comparison Comparison { get; }

    public ImmutableArray<Issue> BecauseOf { get; }
}

/// <summary>
/// Everything found on one line. Every comparison is in exactly one place: an issue, the unresolved ones or the agreements.
/// </summary>
public sealed class LineReview
{
    internal LineReview(
        string lineId,
        ComparisonSearch search,
        LineAssessment assessment,
        IEnumerable<Issue> issues,
        IEnumerable<UnresolvedFinding> unresolved,
        IEnumerable<Comparison> agreements)
    {
        LineId = Guard.Text(lineId, nameof(lineId));
        Guard.NotNull(search, nameof(search));
        Assessment = Guard.NotNull(assessment, nameof(assessment));
        Issues = Guard.Items(issues, nameof(issues));
        Unresolved = Guard.Items(unresolved, nameof(unresolved));
        Agreements = Guard.Items(agreements, nameof(agreements));

        if (Agreements.Any(c => c.Evaluation is not ArithmeticResult { Difference: 0 }))
            throw new ArgumentException("Only comparisons without a difference agree.", nameof(agreements));
        // Comparisons are told apart as objects, so an equal copy does not take the place of a missing one.
        var placed = Issues.SelectMany(i => i.Comparisons).Concat(Unresolved.Select(u => u.Comparison)).Concat(Agreements).ToList();
        if (placed.Count != search.Comparisons.Length || !placed.ToHashSet().SetEquals(search.Comparisons))
            throw new ArgumentException("Every comparison that was found needs exactly one place.", nameof(search));
        if (Issues.SelectMany(i => i.Related).Concat(Unresolved.SelectMany(u => u.BecauseOf)).Except(Issues).Any())
            throw new ArgumentException("An issue that is referred to must be listed.", nameof(issues));
        if (!search.IsComplete && Issues.Any(i => !i.SuggestedReviewLocations.IsEmpty))
            throw new ArgumentException("The search stopped early. An agreement that rules out a label may be missing.", nameof(issues));
        if (!search.IsComplete && assessment.Limitations.All(l => l.Kind != CoverageLimitationKind.ResourceLimit))
            throw new ArgumentException("The search stopped early, and the assessment does not say so.", nameof(assessment));
    }

    public string LineId { get; }

    public LineAssessment Assessment { get; }

    /// <summary>
    /// Most serious first, then by place along the line. To combine several lines, put them in order of their identity and sort
    /// by severity only: that keeps this order within each line.
    /// </summary>
    public ImmutableArray<Issue> Issues { get; }

    public ImmutableArray<UnresolvedFinding> Unresolved { get; }

    /// <summary>
    /// Comparisons without a difference. Two errors can cancel in one, so this does not say that its labels are right.
    /// </summary>
    public ImmutableArray<Comparison> Agreements { get; }

    /// <summary>
    /// The most serious comparison in this list, or null if nothing was compared. NOT the severity of the line: a comparison that
    /// is not listed can be worse. See <see cref="LineReservation.ConsistencyNotChecked"/>.
    /// </summary>
    public Severity? HighestListedSeverity => Issues.SelectMany(i => i.Comparisons).Concat(Agreements)
        .Max(c => (Severity?)((ArithmeticResult)c.Evaluation).Severity);
}
