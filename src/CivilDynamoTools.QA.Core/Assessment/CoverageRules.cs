using System.Collections.Immutable;
using CivilDynamoTools.QA.Core.Discovery;
using CivilDynamoTools.QA.Core.Lines;
using CivilDynamoTools.QA.Core.Results;

namespace CivilDynamoTools.QA.Core.Assessment;

/// <summary>
/// Says how much of a line was checked, and names everything that was not. Coverage is full only if there is nothing to name.
/// </summary>
internal static class CoverageRules
{
    /// <param name="line">In the direction in which it was searched.</param>
    public static LineAssessment Assess(DimensionedLine line, ComparisonSearch search, ReviewSettings settings)
    {
        var labels = UsableLabel.ReadAll(line);
        var evaluated = search.Comparisons.Where(c => c.Evaluation is ArithmeticResult).ToList();

        var limitations = FromAnnotations(line, labels)
            .Concat(WithoutLabel(line, labels))
            .Concat(search.Limitations)
            .Concat(Unresolved(search))
            .ToList();
        // If the search stopped early, a label may be left over for that reason only. Then nothing says why it does not fit.
        if (search.IsComplete)
        {
            limitations.AddRange(ThatDoNotFit(line, labels, search));
            if (RestsOnAssumption(line, labels, evaluated))
                limitations.Add(new CoverageLimitation(CoverageLimitationKind.AssumedExtent, labels.Where(l => !l.IsEstablished).Select(l => l.Dimension.Source)));
        }

        int PositionOf(CoverageLimitation limitation, Func<int, int, int> which) => limitation.Stretch is { } stretch
            ? which(line.PositionOf(stretch.First), line.PositionOf(stretch.Second)) : -1;
        return new LineAssessment(
            evaluated.Count == 0 ? EvaluationCoverage.None : limitations.Count == 0 ? EvaluationCoverage.Full : EvaluationCoverage.Partial,
            evaluated.Count == 0 ? DifferenceStatus.NotTested
                : evaluated.Any(c => c.Evaluation is ArithmeticResult { Difference: > 0 }) ? DifferenceStatus.Found
                : DifferenceStatus.NoneFound,
            reliesOnAssumedExtents: evaluated.Any(c => Issue.BasisOf(c) == IssueBasis.Assumption),
            // The sort keeps the order in which they were found where these are equal.
            limitations.OrderBy(l => l.Kind).ThenBy(l => PositionOf(l, Math.Min)).ThenBy(l => PositionOf(l, Math.Max)).ThenBy(l => l.Sources.FirstOrDefault()),
            closePoints: Enumerable.Range(0, line.Points.Length - 1)
                .Where(i => line.Points[i + 1].Station - line.Points[i].Station <= settings.ClosePointDistance).Select(i => Between(line, i, i + 1)));
    }

    private static PointPair Between(DimensionedLine line, int from, int to) => new(line.Points[from].Id, line.Points[to].Id);

    private static IEnumerable<CoverageLimitation> FromAnnotations(DimensionedLine line, ImmutableArray<UsableLabel> labels)
    {
        // One annotation can be unusable for several reasons. The line keeps them.
        foreach (var source in line.UnusableAnnotations.Select(u => u.Source).Distinct())
            yield return new CoverageLimitation(CoverageLimitationKind.UnusableAnnotation, [source]);
        foreach (var conflict in line.ConflictingRecords)
            yield return new CoverageLimitation(CoverageLimitationKind.ConflictingRecords, [conflict.Source]);

        foreach (var dimension in line.Dimensions)
        {
            if (dimension.Extent is not SpanExtent { Ends: var ends })
                yield return new CoverageLimitation(CoverageLimitationKind.UnknownExtent, [dimension.Source]);
            // An assumption cannot complete the coverage, so an assumed label does not take the place of this one.
            else if (dimension.Measured is null && !line.WithExtent(ends).Any(d => d is { Measured: not null, Extent: SpanExtent { IsEstablished: true } }))
                yield return new CoverageLimitation(CoverageLimitationKind.PlattedValueOnly, [dimension.Source], ends);
        }

        if (labels.DistinctBy(l => l.Value.Unit).Count() > 1)
            yield return new CoverageLimitation(CoverageLimitationKind.DifferentUnits, labels.Select(l => l.Dimension.Source));
    }

    private static IEnumerable<CoverageLimitation> WithoutLabel(DimensionedLine line, IEnumerable<UsableLabel> labels) =>
        StretchesWithout(line, labels).Select(i => new CoverageLimitation(CoverageLimitationKind.StretchNotDimensioned, [], Between(line, i, i + 1)));

    /// <summary>The positions where a stretch starts that no label covers.</summary>
    private static List<int> StretchesWithout(DimensionedLine line, IEnumerable<UsableLabel> labels)
    {
        var change = new int[line.Points.Length];
        foreach (var label in labels)
        {
            change[label.From]++;
            change[label.To]--;
        }
        var missing = new List<int>();
        for (int i = 0, covering = 0; i < line.Points.Length - 1; i++)
            if ((covering += change[i]) == 0) missing.Add(i);
        return missing;
    }

    /// <summary>Several comparisons can need the same choice on the same stretch. That is one reason.</summary>
    private static IEnumerable<CoverageLimitation> Unresolved(ComparisonSearch search) => search.Comparisons
        .Where(c => c.Evaluation is UnresolvedResult)
        .GroupBy(c => new PointPair(c.Start, c.End))
        .SelectMany(stretch => stretch.Select(c => ((UnresolvedResult)c.Evaluation).DisputedSources).Distinct(new SameSources())
            .Select(disputed => new CoverageLimitation(CoverageLimitationKind.UnresolvedComparison, disputed, stretch.Key)));

    private sealed class SameSources : IEqualityComparer<ImmutableArray<SourceId>>
    {
        public bool Equals(ImmutableArray<SourceId> one, ImmutableArray<SourceId> other) => one.SequenceEqual(other);

        public int GetHashCode(ImmutableArray<SourceId> sources) => HashCode.Combine(sources.Length, sources[0], sources[^1]);
    }

    // Why labels that were not compared do not fit

    private static IEnumerable<CoverageLimitation> ThatDoNotFit(DimensionedLine line, ImmutableArray<UsableLabel> labels, ComparisonSearch search)
    {
        if (search.NotCompared.IsEmpty) yield break;
        var notCompared = search.NotCompared.ToHashSet();
        foreach (var unit in labels.GroupBy(l => l.Value.Unit).OrderBy(g => g.Key))
        {
            var all = unit.OrderBy(l => l.From).ThenBy(l => l.Index).ToList();
            var leftOver = all.Where(l => notCompared.Contains(l.Dimension.Source)).ToList();
            foreach (var limitation in MissingParts(line, all, leftOver).Concat(Overlaps(line, leftOver))) yield return limitation;
        }
    }

    /// <summary>Stretches that a label spans, but none of the labels within it.</summary>
    private static IEnumerable<CoverageLimitation> MissingParts(DimensionedLine line, List<UsableLabel> all, List<UsableLabel> leftOver)
    {
        // The first label that starts at each position or later.
        var firstFrom = new int[line.Points.Length];
        for (int position = 0, i = 0; position < firstFrom.Length; position++)
        {
            while (i < all.Count && all[i].From < position) i++;
            firstFrom[position] = i;
        }

        var wholesOf = new SortedDictionary<int, List<SourceId>>();
        foreach (var whole in leftOver)
        {
            var gaps = new List<(int From, int To)>();
            var reached = whole.From;
            var hasParts = false;
            for (var i = firstFrom[whole.From]; i < all.Count && all[i].From < whole.To; i++)
            {
                var part = all[i];
                if (part.To > whole.To || (part.From, part.To) == (whole.From, whole.To)) continue;
                hasParts = true;
                if (part.From > reached) gaps.Add((reached, part.From));
                reached = Math.Max(reached, part.To);
            }
            if (!hasParts) continue;
            foreach (var (from, to) in gaps.Append((reached, whole.To)))
                for (var i = from; i < to; i++)
                {
                    if (!wholesOf.TryGetValue(i, out var wholes)) wholesOf.Add(i, wholes = []);
                    wholes.Add(whole.Dimension.Source);
                }
        }
        return wholesOf.Select(w => new CoverageLimitation(CoverageLimitationKind.StretchNotDimensioned, w.Value, Between(line, w.Key, w.Key + 1)));
    }

    /// <summary>One for each run of labels that overlap, and not for each pair, of which there can be very many.</summary>
    private static IEnumerable<CoverageLimitation> Overlaps(DimensionedLine line, List<UsableLabel> leftOver)
    {
        var groups = new Groups(leftOver.Count);
        var overlaps = new List<(int Label, int From, int To)>();
        for (var i = 0; i < leftOver.Count; i++)
        {
            int? from = null;
            for (var j = i + 1; j < leftOver.Count && leftOver[j].From < leftOver[i].To; j++)
            {
                if (leftOver[j].From == leftOver[i].From || leftOver[j].To <= leftOver[i].To) continue;
                groups.Join(i, j);
                from ??= leftOver[j].From;
            }
            if (from is { } start) overlaps.Add((i, start, leftOver[i].To));
        }

        var members = leftOver.Select((l, i) => (Label: l, Group: groups.Of(i))).ToLookup(l => l.Group, l => l.Label.Dimension.Source);
        return overlaps.GroupBy(o => groups.Of(o.Label)).Select(g => new CoverageLimitation(
            CoverageLimitationKind.LabelsDoNotFitTogether, members[g.Key], Between(line, g.Min(o => o.From), g.Max(o => o.To))));
    }

    // Assumed extents

    /// <summary>
    /// Something counts as checked only because an extent was assumed: a label, a stretch, or how the labels relate. An assumed
    /// label next to a line that is complete without it does no harm.
    /// </summary>
    /// <remarks>
    /// The finder lists the same established comparisons whether or not there are assumed labels. So those in the list are all
    /// that there would be without them, and no second search is needed.
    /// </remarks>
    private static bool RestsOnAssumption(DimensionedLine line, ImmutableArray<UsableLabel> labels, List<Comparison> evaluated)
    {
        ImmutableArray<UsableLabel> established = [.. labels.Where(l => l.IsEstablished)];
        if (established.Length == labels.Length) return false;

        var safe = evaluated.Where(c => Issue.BasisOf(c) == IssueBasis.Established).ToList();
        var inSafe = safe.SelectMany(c => c.Dimensions).Select(d => d.Source).ToHashSet();
        return evaluated.SelectMany(c => c.Dimensions).Any(d => d.Extent is SpanExtent { IsEstablished: true } && !inSafe.Contains(d.Source))
            || StretchesWithout(line, established).Count > StretchesWithout(line, labels).Count
            // An assumed label can also be the missing link between labels that are all compared. Then it needs a closer look.
            || (!EveryRelationshipIsChecked(established, safe) && EveryRelationshipIsChecked(labels, evaluated));
    }

    /// <summary>
    /// Every way around that returns to its start is a relationship between labels. All are checked if there are as many
    /// independent comparisons.
    /// </summary>
    private static bool EveryRelationshipIsChecked(ImmutableArray<UsableLabel> labels, List<Comparison> evaluated)
    {
        // Long labels first in a row. They occur in few comparisons, which keeps the rows short.
        var columnOf = labels.OrderBy(l => l.To - l.From).ThenBy(l => l.Index).Select((l, i) => (l.Dimension.Source, i)).ToDictionary(l => l.Source, l => l.i);
        IEnumerable<int> Columns(Route route) => route.Dimensions.Select(d => columnOf[d.Source]);
        var relations = new KnownRelations();
        var independent = evaluated.Sum(c => c.Routes.Skip(1).Count(other => relations.Add(Columns(c.Routes[0]), Columns(other))));
        return independent == labels.GroupBy(l => l.Value.Unit).Sum(unit => LabelLoops.Find([.. unit]).Sum(g => g.IndependentLoops));
    }
}
