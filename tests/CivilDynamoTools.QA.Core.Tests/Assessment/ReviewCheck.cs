using CivilDynamoTools.QA.Core.Assessment;
using CivilDynamoTools.QA.Core.Discovery;
using CivilDynamoTools.QA.Core.Lines;
using CivilDynamoTools.QA.Core.Results;
using CivilDynamoTools.QA.Core.Tests.Discovery;
using CivilDynamoTools.QA.Core.Tests.Reference;

namespace CivilDynamoTools.QA.Core.Tests.Assessment;

/// <summary>
/// Compares how production judges a line with the reference implementation, and its issues with the written rules, applied
/// here in the simplest way. Each check returns a problem, or null.
/// </summary>
internal static class ReviewCheck
{
    private static readonly ReferenceEngine Reference = new();

    public sealed class Counts
    {
        public long Lines, Full, Issues, High, WithLocation, ComparedWithReference, Related, Unresolved, Overlaps, AssumedExtent;

        public override string ToString() => FormattableString.Invariant(
            $"{Lines:N0} lines, {Full:N0} with full coverage: {Issues:N0} issues, {High:N0} High and established, {WithLocation:N0} of them with a location ({ComparedWithReference:N0} High ones compared with the complete list), {Related:N0} refer to others. {Unresolved:N0} unresolved. Reasons: {Overlaps:N0} overlaps, {AssumedExtent:N0} assumed extents");
    }

    public static string? Problem(TestLine testLine, Counts? counts = null)
    {
        var line = testLine.ToLine();
        var review = LineReviewer.Review(line);
        var analysis = Reference.Analyze(line);
        var expected = Reference.Assess(analysis);

        if (Line(line, review, analysis, expected) is { } first) return first;
        if (Issues(line, review) is { } second) return second;
        if (Locations(review) is { } third) return third;

        var established = review.Issues.Where(i => i.Basis == IssueBasis.Established).ToList();
        var high = established.Where(i => i.Severity == Severity.High).ToList();
        var canCompare = established.Count == 1 && high.Count == 1;
        if (canCompare && !high[0].SuggestedReviewLocations.SequenceEqual(expected.SuggestedReview.Order()))
            return $"locations {Names(high[0].SuggestedReviewLocations)} instead of {Names(expected.SuggestedReview)}";

        if (counts is null) return null;
        Interlocked.Increment(ref counts.Lines);
        Interlocked.Add(ref counts.Full, review.Assessment.Coverage == EvaluationCoverage.Full ? 1 : 0);
        Interlocked.Add(ref counts.Issues, review.Issues.Length);
        Interlocked.Add(ref counts.High, high.Count);
        Interlocked.Add(ref counts.WithLocation, high.Count(i => !i.SuggestedReviewLocations.IsEmpty));
        Interlocked.Add(ref counts.ComparedWithReference, canCompare ? 1 : 0);
        Interlocked.Add(ref counts.Related, review.Issues.Count(i => !i.Related.IsEmpty));
        Interlocked.Add(ref counts.Unresolved, review.Unresolved.Length);
        Interlocked.Add(ref counts.Overlaps, review.Assessment.Limitations.Count(l => l.Kind == CoverageLimitationKind.LabelsDoNotFitTogether));
        Interlocked.Add(ref counts.AssumedExtent, review.Assessment.Limitations.Count(l => l.Kind == CoverageLimitationKind.AssumedExtent));
        return null;
    }

    private static string Names(IEnumerable<SourceId> sources) => string.Join(" ", sources.Select(s => s.ObjectId));

    // The line, against the reference

    private static string? Line(DimensionedLine line, LineReview review, Analysis analysis, Reference.Assessment expected)
    {
        var found = review.Assessment;
        if (found.Coverage != expected.Coverage) return $"coverage {found.Coverage} instead of {expected.Coverage}: {string.Join(", ", expected.Reasons.Select(r => $"{r.Kind} {Names(r.Sources)}"))}";
        if (found.Differences != expected.Differences) return $"differences {found.Differences} instead of {expected.Differences}";
        if (found.ReliesOnAssumedExtents != expected.ReliesOnAssumedExtents) return "relies on assumed extents";
        if (found.AgreesWithoutReservation || !found.Reservations.Contains(LineReservation.ConsistencyNotChecked)) return "nothing may pass before step 6B";

        (int, int) Positions(PointPair pair)
        {
            var (one, other) = (line.PositionOf(pair.First), line.PositionOf(pair.Second));
            return (Math.Min(one, other), Math.Max(one, other));
        }
        if (!found.ClosePoints.Select(Positions).Order().SequenceEqual(expected.ClosePoints.Order())) return "close points";

        foreach (var kind in Enum.GetValues<CoverageLimitationKind>())
        {
            var own = found.Limitations.Where(l => l.Kind == kind)
                .Select(l => $"{(l.Stretch is { } s ? Positions(s) : null)} {Names(l.Sources)}").Order(StringComparer.Ordinal).ToList();
            if (own.Distinct().Count() != own.Count) return $"{kind} is reported twice: {string.Join(", ", own)}";
            var reasons = expected.Reasons.Where(r => r.Kind == kind).ToList();
            var other = kind switch
            {
                CoverageLimitationKind.StretchNotDimensioned => MissingStretches(line, analysis, expected),
                CoverageLimitationKind.LabelsDoNotFitTogether => Runs(reasons),
                _ => reasons.Select(r => $"{r.Stretch} {Names(r.Sources)}"),
            };
            var isSame = kind is CoverageLimitationKind.UnresolvedComparison or CoverageLimitationKind.MixedNeedsEstablishedExtents
                // The reference lists all of them, production enough of them. ReasonsAreEnoughTests shows that it is enough.
                ? own.Count > 0 == reasons.Count > 0 && (kind == CoverageLimitationKind.MixedNeedsEstablishedExtents || !own.Except(other).Any())
                : own.SequenceEqual(other.Order(StringComparer.Ordinal));
            if (!isSame) return $"{kind}: {string.Join(", ", own)} instead of {string.Join(", ", other)}";
        }
        return null;
    }

    /// <summary>Which labels span a stretch without a part there. Without labels if nothing covers the stretch at all.</summary>
    private static IEnumerable<string> MissingStretches(DimensionedLine line, Analysis analysis, Reference.Assessment expected)
    {
        static bool Spans(Label label, int start) => label.From <= start && start < label.To;
        for (var start = 0; start < line.Points.Length - 1; start++)
        {
            var wholes = analysis.Labels.Where(w => expected.NotCompared.Contains(w.Source) && Spans(w, start)).Where(w =>
            {
                var parts = analysis.Labels.Where(l => l.Unit == w.Unit && w.From <= l.From && l.To <= w.To && (l.From, l.To) != (w.From, w.To)).ToList();
                return parts.Count > 0 && !parts.Any(l => Spans(l, start));
            }).ToList();
            // Each unit has its own parts.
            foreach (var unit in wholes.GroupBy(w => w.Unit)) yield return $"{(start, start + 1)} {Names(unit.Select(w => w.Source).Order())}";
            if (!analysis.Labels.Any(l => Spans(l, start))) yield return $"{(start, start + 1)} ";
        }
    }

    /// <summary>The reference names every pair of labels that overlap. Pairs with a common label belong together.</summary>
    private static List<string> Runs(List<Reason> pairs)
    {
        var runs = new List<List<Reason>>();
        foreach (var pair in pairs)
        {
            var touching = runs.Where(r => r.Any(p => p.Sources.Intersect(pair.Sources).Any())).ToList();
            runs.RemoveAll(touching.Contains);
            runs.Add([.. touching.SelectMany(r => r), pair]);
        }
        return [.. runs.Select(r => $"{(r.Min(p => p.Stretch!.Value.Start), r.Max(p => p.Stretch!.Value.End))} {Names(r.SelectMany(p => p.Sources).Distinct().Order())}")];
    }

    // Issues, against the written rules

    private static HashSet<SourceId> LabelsOf(Issue issue) => [.. issue.Comparisons.SelectMany(c => c.Dimensions).Select(d => d.Source)];

    private static bool ShareLabel(Comparison one, Comparison other) => one.Dimensions.Select(d => d.Source).Intersect(other.Dimensions.Select(d => d.Source)).Any();

    private static string? Issues(DimensionedLine line, LineReview review)
    {
        var all = review.Issues.SelectMany(i => i.Comparisons).Concat(review.Unresolved.Select(u => u.Comparison)).Concat(review.Agreements);
        if (!Findings.Exact(all).Order().SequenceEqual(Findings.Exact(ComparisonFinder.Find(line).Comparisons).Order()))
            return "the comparisons are not those of the finder, each once";

        foreach (var issue in review.Issues)
        {
            var assumed = issue.Basis == IssueBasis.Assumption;
            if (issue.Comparisons.Any(c => Findings.ReliesOnAssumed(c) != assumed)) return "an issue mixes established and assumed comparisons";
            if (review.Issues.Any(i => i != issue && i.Basis == issue.Basis && LabelsOf(i).Overlaps(LabelsOf(issue)))) return "two issues share a label";

            var reached = new List<Comparison> { issue.Comparisons[0] };
            while (issue.Comparisons.FirstOrDefault(c => !reached.Contains(c) && reached.Any(r => ShareLabel(r, c))) is { } next) reached.Add(next);
            if (reached.Count != issue.Comparisons.Length) return "an issue is not connected";

            var related = review.Issues.Where(i => assumed && i.Basis == IssueBasis.Established && LabelsOf(i).Overlaps(LabelsOf(issue)));
            if (!issue.Related.SequenceEqual(related)) return "related issues";
            if (issue.Severity != issue.Comparisons.Max(c => ((ArithmeticResult)c.Evaluation).Severity)) return "severity of an issue";
        }

        foreach (var unresolved in review.Unresolved)
        {
            // An issue explains it if it holds a comparison between two of the disputed labels.
            var disputed = ((UnresolvedResult)unresolved.Comparison.Evaluation).DisputedSources;
            var expected = review.Issues.Where(i => (i.Basis == IssueBasis.Established || Findings.ReliesOnAssumed(unresolved.Comparison))
                && i.Comparisons.Any(c => c.Routes.All(r => r.Dimensions.Length == 1) && c.Dimensions.Where(d => disputed.Contains(d.Source)).DistinctBy(d => d.Measured!.Displayed.Value).Count() > 1)).ToList();
            // An assumed label can repeat an established dispute in an issue of its own. That one is not the reason.
            expected.RemoveAll(i => i.Basis == IssueBasis.Assumption && disputed.Where(LabelsOf(i).Contains).All(s => review.Issues.Any(e => e.Basis == IssueBasis.Established && LabelsOf(e).Contains(s))));
            if (!unresolved.BecauseOf.SequenceEqual(expected)) return $"{unresolved.BecauseOf.Length} issues explain something unresolved instead of {expected.Count}";
        }

        // As far as the order is written down. What is equal by these is put in order by the finder.
        var fixedLine = line.Points[0].Id.CompareTo(line.Points[^1].Id) < 0 ? line : line.Reversed();
        (int, int, int, int) Place(Comparison c) => (fixedLine.PositionOf(c.End) - fixedLine.PositionOf(c.Start), fixedLine.PositionOf(c.Start), c.Routes.Max(r => r.Dimensions.Length) > 1 ? 1 : 0, 0);
        var order = review.Issues.Select(i => (-(int)i.Severity, Place(i.Comparisons[0]).Item2, fixedLine.PositionOf(i.Comparisons[0].End), Place(i.Comparisons[0]).Item3)).ToList();
        if (!order.SequenceEqual(order.Order())) return "order of the issues";
        return review.Issues.Any(i => !i.Comparisons.Select(Place).SequenceEqual(i.Comparisons.Select(Place).Order())) ? "order within an issue" : null;
    }

    // Suggested review locations, by trying every label

    private static string? Locations(LineReview review)
    {
        foreach (var issue in review.Issues)
        {
            var expected = issue.Basis == IssueBasis.Established && issue.Severity == Severity.High
                ? LabelsOf(issue).Where(label => CorrectionsOf(label, issue, review).Any()).Order().ToList() : [];
            if (!issue.SuggestedReviewLocations.SequenceEqual(expected))
                return $"locations {Names(issue.SuggestedReviewLocations)} instead of {Names(expected)}";
        }
        return null;
    }

    /// <summary>Values that the label could show so that all routes of the issue agree. At most one.</summary>
    public static IEnumerable<decimal> CorrectionsOf(SourceId label, Issue issue, LineReview review)
    {
        if (review.Agreements.Any(c => !Findings.ReliesOnAssumed(c) && c.Dimensions.Any(d => d.Source == label))) return [];
        decimal Total(Route route, decimal corrected) => route.Dimensions.Sum(d => d.Source == label ? corrected : d.Measured!.Displayed.Value);

        // Whatever makes the first comparison agree: it is off by the difference of two of its routes, up or down.
        var first = issue.Comparisons[0];
        if (first.Dimensions.FirstOrDefault(d => d.Source == label) is not { } used) return [];
        var own = used.Measured!.Displayed.Value;
        var differences = first.Routes.SelectMany(one => first.Routes.Select(other => Total(one, own) - Total(other, own))).Distinct();
        return differences.Select(d => own + d).Where(value => value >= 0
            && issue.Comparisons.All(c => c.Dimensions.Any(d => d.Source == label) && c.Routes.Select(r => Total(r, value)).Distinct().Count() == 1)).ToList();
    }
}
