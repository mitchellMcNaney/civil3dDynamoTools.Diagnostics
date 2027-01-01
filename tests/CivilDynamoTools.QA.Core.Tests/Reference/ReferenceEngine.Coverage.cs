using System.Collections.Immutable;
using CivilDynamoTools.QA.Core.Lines;
using CivilDynamoTools.QA.Core.Results;

namespace CivilDynamoTools.QA.Core.Tests.Reference;

/// <summary>Why something was not checked. The wording of the production result may combine several of these.</summary>
internal sealed record Reason(CoverageLimitationKind Kind, ImmutableArray<SourceId> Sources, (int Start, int End)? Stretch = null);

/// <param name="NotCompared">Every label that takes part in no evaluated or unresolved comparison.</param>
/// <param name="PassesLocalChecks">
/// NOT "the line passes". Whether all labels can be right at once is step 6B, and is not checked here. Cases 59a to
/// 59d and 63b are impossible and still reach this.
/// </param>
/// <param name="SuggestedReview">
/// Labels whose correction alone would make every established comparison on the line agree. Meaningful only with one established
/// issue: in case 71, the complete list also compares the lots of both sides, which connects two separate errors. Whether anything
/// is High is not considered.
/// </param>
internal sealed record Assessment(
    EvaluationCoverage Coverage,
    DifferenceStatus Differences,
    bool ReliesOnAssumedExtents,
    ImmutableArray<SourceId> NotCompared,
    ImmutableArray<Reason> Reasons,
    ImmutableArray<(int, int)> ClosePoints,
    bool PassesLocalChecks,
    ImmutableArray<SourceId> SuggestedReview);

internal partial class ReferenceEngine
{
    private const double CloseDistance = 0.05;

    public Assessment Assess(Analysis analysis)
    {
        var line = analysis.Line;
        var evaluated = analysis.Evaluated.ToList();
        var compared = evaluated.SelectMany(p => p.Labels).ToHashSet();
        var measured = line.Dimensions.Where(d => ValueOf(d) is not null).ToList();

        var full = line.UnusableAnnotations.IsEmpty
            && line.ConflictingRecords.IsEmpty
            && measured.Count == analysis.Labels.Length // Otherwise an extent is unknown.
            && line.Dimensions.Except(measured).All(d => HasMeasuredCounterpart(d, measured))
            && analysis.Labels.All(compared.Contains)
            && analysis.Labels.Select(l => l.Unit).Distinct().Count() == 1
            && !analysis.Unresolved.Any()
            && NeighborStretches(line).All(s => analysis.Labels.Any(l => Covers(l, s)))
            && EveryLoopIsChecked(analysis)
            && !DependsOnAssumedExtents(analysis);
        var coverage = evaluated.Count == 0 ? EvaluationCoverage.None
            : full ? EvaluationCoverage.Full
            : EvaluationCoverage.Partial;

        var differences = evaluated.Count == 0 ? DifferenceStatus.NotTested
            : evaluated.Any(p => p.Fails) ? DifferenceStatus.Found
            : DifferenceStatus.NoneFound;
        var assumed = compared.Any(l => !l.Established);
        var close = NeighborStretches(line)
            .Where(s => line.Points[s.End].Station - line.Points[s.Start].Station <= CloseDistance).ToImmutableArray();

        var accounted = compared.Concat(analysis.Unresolved.SelectMany(p => p.Labels.Concat(p.Disputed))).Select(l => l.Source);
        return new Assessment(
            coverage, differences, assumed,
            [.. line.Dimensions.Select(d => d.Source).Except(accounted)],
            Reasons(analysis, accounted.ToHashSet(), measured),
            close,
            coverage == EvaluationCoverage.Full && differences == DifferenceStatus.NoneFound && !assumed && close.IsEmpty,
            SuggestedReview(analysis.Labels, [.. evaluated.Where(p => !p.ReliesOnAssumedExtent)]));
    }

    /// <summary>
    /// Something counts as checked only because an extent was assumed: a label, a stretch or a relationship. An assumed
    /// label next to a line that is complete without it does no harm.
    /// </summary>
    protected virtual bool DependsOnAssumedExtents(Analysis analysis)
    {
        var all = analysis.Evaluated.ToList();
        var safe = all.Where(p => !p.ReliesOnAssumedExtent).ToList();
        var labels = analysis.Labels.Where(l => l.Established).ToList();

        return labels.Any(l => all.Any(p => p.Labels.Contains(l)) && !safe.Any(p => p.Labels.Contains(l)))
            || NeighborStretches(analysis.Line).Any(s => analysis.Labels.Any(l => Covers(l, s)) && !labels.Any(l => Covers(l, s)))
            || (RowSpan.RankOf(all.Select(p => p.Row)) == IndependentLoops(analysis.Labels)
                && RowSpan.RankOf(safe.Select(p => p.Row)) < IndependentLoops(labels));
    }

    /// <summary>
    /// A closed loop is a way around that returns to its start, in any direction along the line. Each is a
    /// relationship between labels. Those that need going backwards are not compared, so some may be left over.
    /// </summary>
    protected virtual bool EveryLoopIsChecked(Analysis analysis) =>
        RowSpan.RankOf(analysis.Evaluated.Select(p => p.Row)) == IndependentLoops(analysis.Labels);

    /// <summary>Labels minus points used plus connected groups, for each unit.</summary>
    public static int IndependentLoops(IEnumerable<Label> labels) => labels.GroupBy(l => l.Unit).Sum(unit =>
        unit.Count() - unit.SelectMany(l => new[] { l.From, l.To }).Distinct().Count() + Groups([.. unit]).Count);

    /// <summary>Labels that are connected through shared points.</summary>
    private static List<List<Label>> Groups(IReadOnlyCollection<Label> labels)
    {
        var groups = new List<List<Label>>();
        foreach (var label in labels)
        {
            var touching = groups.Where(g => g.Any(l => l.From == label.From || l.From == label.To || l.To == label.From || l.To == label.To)).ToList();
            groups.RemoveAll(touching.Contains);
            groups.Add([.. touching.SelectMany(g => g), label]);
        }
        return groups;
    }

    private static IEnumerable<(int Start, int End)> NeighborStretches(DimensionedLine line) =>
        Enumerable.Range(0, line.Points.Length - 1).Select(i => (i, i + 1));

    private static bool Covers(Label label, (int Start, int End) stretch) =>
        label.From <= stretch.Start && stretch.End <= label.To;

    /// <summary>An assumed extent cannot complete the coverage, so it does not count here either.</summary>
    protected virtual bool HasMeasuredCounterpart(Dimension platted, List<Dimension> measured) =>
        platted.Extent is SpanExtent own && measured.Any(d => d.Extent is SpanExtent { IsEstablished: true } other && other.Ends == own.Ends);

    private ImmutableArray<Reason> Reasons(Analysis analysis, HashSet<SourceId> accounted, List<Dimension> measured)
    {
        var line = analysis.Line;
        var labels = analysis.Labels;
        var reasons = ImmutableArray.CreateBuilder<Reason>();
        void Add(CoverageLimitationKind kind, IEnumerable<SourceId> sources, (int, int)? stretch = null) =>
            reasons.Add(new Reason(kind, [.. sources.Order()], stretch));

        foreach (var unusable in line.UnusableAnnotations) Add(CoverageLimitationKind.UnusableAnnotation, [unusable.Source]);
        foreach (var conflict in line.ConflictingRecords) Add(CoverageLimitationKind.ConflictingRecords, [conflict.Source]);
        foreach (var dimension in line.Dimensions)
        {
            var span = dimension.Extent as SpanExtent;
            if (span is null)
                Add(CoverageLimitationKind.UnknownExtent, [dimension.Source]);
            else if (!measured.Contains(dimension) && !HasMeasuredCounterpart(dimension, measured))
            {
                var ends = new[] { line.PositionOf(span.Ends.First), line.PositionOf(span.Ends.Second) };
                Add(CoverageLimitationKind.PlattedValueOnly, [dimension.Source], (ends.Min(), ends.Max()));
            }
        }
        if (labels.Select(l => l.Unit).Distinct().Count() > 1)
            Add(CoverageLimitationKind.DifferentUnits, labels.Select(l => l.Source));

        if (DependsOnAssumedExtents(analysis))
            Add(CoverageLimitationKind.AssumedExtent, labels.Where(l => !l.Established).Select(l => l.Source));

        foreach (var pair in analysis.Unresolved)
            Add(CoverageLimitationKind.UnresolvedComparison, pair.Disputed.Select(l => l.Source), (pair.Start, pair.End));

        var known = new RowSpan();
        foreach (var pair in analysis.Evaluated.Concat(analysis.Unresolved)) known.Add(pair.Row);
        foreach (var pair in analysis.Ineligible.Where(p => !known.Contains(p.Row)))
            Add(CoverageLimitationKind.MixedNeedsEstablishedExtents, pair.Labels.Select(l => l.Source), (pair.Start, pair.End));

        foreach (var group in labels.GroupBy(l => l.Unit).SelectMany(unit => Groups([.. unit])))
        {
            // A label is part of a loop if its two ends stay connected without it.
            var loops = IndependentLoops(group);
            var inLoop = group.Where(l => IndependentLoops(group.Where(other => other != l)) < loops).ToList();
            var forward = RowSpan.RankOf(analysis.Pairs.Where(p => p.Labels.All(group.Contains)).Select(p => p.Row));
            if (forward < loops)
                Add(CoverageLimitationKind.NeedsSubtraction, inLoop.Select(l => l.Source));
            foreach (var label in group.Except(inLoop))
                Add(CoverageLimitationKind.NothingToCompareWith, [label.Source]);
        }

        var missing = NeighborStretches(line).Where(s => !labels.Any(l => Covers(l, s))).ToHashSet();
        // A label in an unresolved comparison does add up to something, so "does not fit" would be wrong.
        var notCompared = labels.Where(l => !accounted.Contains(l.Source)).ToList();
        foreach (var whole in notCompared)
        {
            var parts = labels.Where(l => l.Unit == whole.Unit && Covers(whole, (l.From, l.To)) && !SameLength(l, whole)).ToList();
            if (parts.Count > 0)
                missing.UnionWith(NeighborStretches(line).Where(s => Covers(whole, s) && !parts.Any(l => Covers(l, s))));
            foreach (var other in notCompared.Where(l => l.Unit == whole.Unit && whole.From < l.From && l.From < whole.To && whole.To < l.To))
                Add(CoverageLimitationKind.LabelsDoNotFitTogether, [whole.Source, other.Source], (other.From, whole.To));
        }
        foreach (var stretch in missing.Order())
            Add(CoverageLimitationKind.StretchNotDimensioned, [], stretch);

        return reasons.ToImmutable();
    }

    private static ImmutableArray<SourceId> SuggestedReview(ImmutableArray<Label> labels, List<PairOfRoutes> evaluated)
    {
        if (!evaluated.Any(p => p.Fails)) return [];
        return [.. labels.Where(label =>
        {
            // The same correction must explain every difference, including those that are zero.
            var corrections = evaluated.Select(p =>
                (Needed: p.Arithmetic!.LeftTotal - p.Arithmetic.RightTotal, Share: p.Row[label.Column])).ToList();
            return corrections.All(c => c.Share != 0 || c.Needed == 0)
                && corrections.Where(c => c.Share != 0).Select(c => c.Needed * c.Share).Distinct().ToList() is [var error]
                // No label can be corrected to a negative length.
                && label.Value - error >= 0;
        }).Select(l => l.Source)];
    }
}
