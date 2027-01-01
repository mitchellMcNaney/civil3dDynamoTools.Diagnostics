using CivilDynamoTools.QA.Core.Arithmetic;
using CivilDynamoTools.QA.Core.Lines;
using CivilDynamoTools.QA.Core.Results;

namespace CivilDynamoTools.QA.Core.Assessment;

/// <summary>
/// Finds the labels that could explain a whole issue: one and the same correction makes each of its comparisons agree, and no
/// established comparison that agrees would be disturbed.
/// </summary>
/// <remarks>The correction is needed only to answer that. It is never reported.</remarks>
internal sealed class ReviewLocations(ComparisonSearch search)
{
    private HashSet<SourceId>? _inAgreement;

    /// <param name="comparisons">All comparisons of an established issue.</param>
    public IEnumerable<SourceId> For(IReadOnlyList<Comparison> comparisons)
    {
        // If the search stopped early, an agreement that rules a label out may be missing.
        if (!search.IsComplete) return [];

        var corrections = Corrections(comparisons[0]);
        foreach (var comparison in comparisons.Skip(1))
        {
            if (corrections.Count == 0) return [];
            var others = Corrections(comparison);
            corrections = corrections.Where(c => others.TryGetValue(c.Key, out var value) && value == c.Value).ToDictionary();
        }

        _inAgreement ??= [.. search.Comparisons
            .Where(c => c.Evaluation is ArithmeticResult { Difference: 0 } && Issue.BasisOf(c) == IssueBasis.Established)
            .SelectMany(c => c.Dimensions).Select(d => d.Source)];
        return corrections.Keys.Where(source => !_inAgreement.Contains(source));
    }

    /// <summary>What each label would have to show, for this comparison to agree. Without labels that cannot achieve that.</summary>
    private static Dictionary<SourceId, decimal> Corrections(Comparison comparison)
    {
        static decimal Shown(Dimension label) => ComparisonArithmetic.ValueOf(label).Value;
        var corrections = new Dictionary<SourceId, decimal>();
        if (ComparisonIdentity.KindOf(comparison) == ComparisonKind.SameExtent)
        {
            // All others have to show one value. So there are two values, and only this label shows one of them.
            var byValue = comparison.Dimensions.GroupBy(Shown).ToList();
            if (byValue.Count == 2)
                foreach (var (own, other) in new[] { (byValue[0], byValue[1]), (byValue[1], byValue[0]) })
                    if (own.Count() == 1) corrections.Add(own.Single().Source, other.Key);
        }
        else
        {
            var excess = ((ArithmeticResult)comparison.Evaluation).SignedDifference;
            foreach (var label in comparison.Routes[0].Dimensions) corrections.Add(label.Source, Shown(label) - excess);
            foreach (var label in comparison.Routes[1].Dimensions) corrections.Add(label.Source, Shown(label) + excess);
        }
        // No label can be corrected to a negative length.
        return corrections.Where(c => c.Value >= 0).ToDictionary();
    }
}
