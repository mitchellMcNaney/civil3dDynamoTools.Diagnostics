using CivilDynamoTools.QA.Core.Discovery;
using CivilDynamoTools.QA.Core.Lines;
using CivilDynamoTools.QA.Core.Results;
using CivilDynamoTools.QA.Core.Tests.Reference;

namespace CivilDynamoTools.QA.Core.Tests.Discovery;

/// <summary>
/// Compares what the production finder lists with everything that the reference implementation allows, in every stretch of
/// a line.
/// </summary>
internal static class DiscoveryCheck
{
    private static readonly ReferenceEngine Reference = new();

    public sealed class Counts
    {
        public long Lines, Stretches, Allowed, Listed, Evaluated, Unresolved, Mixed, Repeated, Differences;

        public override string ToString() => FormattableString.Invariant(
            $"{Lines:N0} lines, {Stretches:N0} stretches: {Allowed:N0} allowed, {Listed:N0} listed ({Evaluated:N0} evaluated, {Unresolved:N0} unresolved, {Mixed:N0} mixed), {Repeated:N0} of them follow from others, {Differences:N0} differ");
    }

    public static string? Problem(TestLine line, Counts? counts = null) => Problem(line.ToLine(), counts);

    public static string? Problem(DimensionedLine line, Counts? counts = null)
    {
        var search = ComparisonFinder.Find(line);
        // Production reads a line from the end with the lower identity.
        var analysis = Reference.Analyze(line);
        if (!search.IsComplete) return "a resource limit was reached";
        if (ReportChecker.Check(analysis, search.Comparisons.Select(c => InDirectionOf(line, c))) is [var problem, ..]) return problem.ToString();
        if (WhatRemains(line, search, analysis) is { } wrong) return wrong;

        if (counts is null) return null;
        Interlocked.Increment(ref counts.Lines);
        Interlocked.Add(ref counts.Stretches, analysis.Stretches.Count());
        Interlocked.Add(ref counts.Allowed, analysis.Pairs.Count(p => p.Verdict is Verdict.Evaluated or Verdict.Unresolved));
        Interlocked.Add(ref counts.Listed, search.Comparisons.Length);
        Interlocked.Add(ref counts.Evaluated, search.Comparisons.Count(c => c.Evaluation is ArithmeticResult));
        Interlocked.Add(ref counts.Unresolved, search.Comparisons.Count(c => c.Evaluation is UnresolvedResult));
        Interlocked.Add(ref counts.Mixed, search.Comparisons.Count(c => c.IsMixed));
        Interlocked.Add(ref counts.Differences, search.Comparisons.Count(c => c.Evaluation is ArithmeticResult { Difference: > 0 }));
        var independent = RowSpan.RankOf(analysis.Pairs.Where(p => p.Verdict != Verdict.Ineligible).Select(p => p.Row));
        Interlocked.Add(ref counts.Repeated, search.Comparisons.Sum(c => c.Routes.Length - 1) - independent);
        return null;
    }

    /// <summary>What production says about labels and relationships that it does not check.</summary>
    private static string? WhatRemains(DimensionedLine line, ComparisonSearch search, Analysis analysis)
    {
        var expected = Reference.Assess(analysis);
        if (!search.NotCompared.Concat(search.NotUsable).Order().SequenceEqual(expected.NotCompared.Order()))
            return $"not compared: {string.Join(" ", search.NotCompared.Select(s => s.ObjectId))}";

        foreach (var kind in new[] { CoverageLimitationKind.NeedsSubtraction, CoverageLimitationKind.NothingToCompareWith })
        {
            static string Text(IEnumerable<SourceId> sources) => string.Join(" ", sources.Select(s => s.ObjectId));
            var own = search.Limitations.Where(l => l.Kind == kind).Select(l => Text(l.Sources)).Order().ToList();
            var other = expected.Reasons.Where(r => r.Kind == kind).Select(r => Text(r.Sources)).Order().ToList();
            if (!own.SequenceEqual(other)) return $"{kind}: {string.Join(", ", own)} instead of {string.Join(", ", other)}";
        }

        // The reference names every mixed comparison that is not allowed. Production names enough of them.
        const CoverageLimitationKind mixed = CoverageLimitationKind.MixedNeedsEstablishedExtents;
        var named = search.Limitations.Where(l => l.Kind == mixed).ToList();
        if (named.Count > 0 != expected.Reasons.Any(r => r.Kind == mixed)) return $"{mixed}: {named.Count}";
        // As physical lengths, because any label of one side and extent may stand for the others.
        var bySource = analysis.Labels.ToDictionary(l => l.Source);
        string Lengths(IEnumerable<SourceId> sources) =>
            string.Join(" ", sources.Select(s => bySource[s]).Select(l => $"{l.Side}{l.From}-{l.To}{l.Unit}").Order());
        var notAllowed = analysis.Ineligible.Select(p => Lengths(p.Labels.Select(l => l.Source))).ToHashSet();
        return named.Any(l => !notAllowed.Contains(Lengths(l.Sources))) ? $"{mixed}: names something that is allowed" : null;
    }

    /// <summary>The same comparison, read in the direction of this line.</summary>
    private static Comparison InDirectionOf(DimensionedLine line, Comparison comparison)
    {
        if (line.PositionOf(comparison.Start) < line.PositionOf(comparison.End)) return comparison;
        return Comparison.Create(comparison.Routes.Select(r => Route.Create(line, r.End, r.Dimensions.Reverse())), comparison.Evaluation);
    }
}
