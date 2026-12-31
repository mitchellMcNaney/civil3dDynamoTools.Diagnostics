using System.Collections.Immutable;
using CivilDynamoTools.QA.Core.Lines;
using CivilDynamoTools.QA.Core.Results;

namespace CivilDynamoTools.QA.Core.Arithmetic;

/// <summary>Compares labels that describe the same extent directly with each other.</summary>
/// <remarks>
/// <para>Not every pair is looked at. Labels are divided by precision and by whether their extent is established.
/// For any two of these classes, all pairs have the same limit and the same rules. So the pair that is furthest
/// apart is the most serious one, and it consists of the smallest value of one class and the largest of the other.</para>
/// <para>There are at most 18 classes, so the work grows with the number of labels and not with its square.</para>
/// </remarks>
internal static class SameExtentArithmetic
{
    private enum Kind { Contradiction, Established, Assumed }

    private readonly record struct Candidate(Kind Kind, LabelPair Pair)
    {
        public decimal Excess => Pair.Result.Difference - Pair.Result.RoundingLimit;
    }

    /// <param name="onlyWithAssumed">Leaves out pairs in which both extents are established.</param>
    public static ArithmeticResult Compare(ImmutableArray<Dimension> labels, bool onlyWithAssumed = false)
    {
        var classes = new Dictionary<(int DecimalPlaces, bool IsEstablished), Extremes>();
        foreach (var label in labels)
        {
            var key = (ComparisonArithmetic.ValueOf(label).DecimalPlaces, ComparisonArithmetic.IsEstablished(label));
            if (!classes.TryGetValue(key, out var extremes)) classes.Add(key, extremes = new Extremes());
            extremes.Include(label);
        }

        // With two labels the sign follows the order of the routes. In a larger group the order must not matter, so
        // there it follows the order of the sources.
        var keepOrder = labels.Length == 2;
        var all = classes.ToList();
        var candidates = new List<Candidate>();
        for (var i = 0; i < all.Count; i++)
        {
            var (kind, values) = all[i];
            if (IsWanted(kind.IsEstablished) && values.FurthestApart is var (one, other)) candidates.Add(Create(one, other));
            for (var j = i + 1; j < all.Count; j++)
            {
                if (!IsWanted(kind.IsEstablished && all[j].Key.IsEstablished)) continue;
                candidates.Add(Create(values.Smallest, all[j].Value.Largest));
                candidates.Add(Create(values.Largest, all[j].Value.Smallest));
            }
        }

        bool IsWanted(bool bothEstablished) => !(onlyWithAssumed && bothEstablished);

        var mostSerious = candidates
            .OrderByDescending(c => c.Pair.Result.Severity)
            .ThenByDescending(c => c.Pair.Result.Outcome)
            .ThenByDescending(c => c.Excess)
            .ThenByDescending(c => c.Pair.Result.Difference)
            .ThenBy(c => Lower(c.Pair)).ThenBy(c => Higher(c.Pair))
            .ToList();
        var deciding = mostSerious[0];
        var others = mostSerious
            .Where(c => c.Kind != deciding.Kind && c.Pair.Result.Difference > 0)
            .DistinctBy(c => c.Kind);

        var result = deciding.Pair.Result;
        return new ArithmeticResult(result.SignedDifference, result.RoundingLimit, result.Outcome, result.Severity,
            // Another pair can be further off than the contradiction, but the group still contains one.
            isContradiction: candidates.Any(c => c.Kind == Kind.Contradiction),
            severityLimitedByAssumption: result.SeverityLimitedByAssumption,
            pairs: others.Prepend(deciding).Select(c => c.Pair),
            establishedPairsLeftOut: onlyWithAssumed && labels.Count(ComparisonArithmetic.IsEstablished) > 1);

        Candidate Create(Dimension one, Dimension other)
        {
            var swap = keepOrder ? labels[0] == other : one.Source.CompareTo(other.Source) > 0;
            return swap ? ComparePair(other, one) : ComparePair(one, other);
        }
    }

    private static Candidate ComparePair(Dimension first, Dimension second)
    {
        var (one, other) = (ComparisonArithmetic.ValueOf(first), ComparisonArithmetic.ValueOf(second));
        var signedDifference = one.Value - other.Value;
        var limit = Rounding.HalfOfLastPlace(one.DecimalPlaces) + Rounding.HalfOfLastPlace(other.DecimalPlaces);
        var outcome = Rounding.Classify(signedDifference, limit);
        var isEstablished = ComparisonArithmetic.IsEstablished(first) && ComparisonArithmetic.IsEstablished(second);

        // An engineering requirement, not a result of the rounding limit. It comes first, because 60.01 and 60.02 are
        // exactly at that limit.
        var isContradiction = isEstablished && signedDifference != 0 && one.DecimalPlaces == other.DecimalPlaces;
        var isLimited = outcome == ArithmeticOutcome.NotExplainedByRounding && !isEstablished;
        var severity = isContradiction ? Severity.High
            : signedDifference == 0 ? one.DecimalPlaces == other.DecimalPlaces ? Severity.None : Severity.Informational
            : outcome == ArithmeticOutcome.NotExplainedByRounding && !isLimited ? Severity.High
            : Severity.Warning;

        var kind = isContradiction ? Kind.Contradiction : isEstablished ? Kind.Established : Kind.Assumed;
        return new Candidate(kind, new LabelPair(first.Source, second.Source, !isEstablished,
            new ArithmeticResult(signedDifference, limit, outcome, severity, isContradiction, isLimited)));
    }

    private static SourceId Lower(LabelPair pair) => pair.First.CompareTo(pair.Second) < 0 ? pair.First : pair.Second;

    private static SourceId Higher(LabelPair pair) => pair.First.CompareTo(pair.Second) < 0 ? pair.Second : pair.First;

    /// <summary>
    /// The smallest and largest value of one class. Of equal values, the label with the lowest source, so the order
    /// of the input does not matter.
    /// </summary>
    private sealed class Extremes
    {
        private Dimension? _smallest;
        private Dimension? _largest;
        // The next label with the smallest value. Needed only if all values are equal.
        private Dimension? _equal;

        public Dimension Smallest => _smallest!;

        public Dimension Largest => _largest!;

        /// <summary>Two different labels, or null if there is only one.</summary>
        public (Dimension One, Dimension Other)? FurthestApart =>
            Compare(Smallest, Largest) != 0 ? (Smallest, Largest)
            : _equal is not null ? (Smallest, _equal)
            : null;

        public void Include(Dimension label)
        {
            if (_smallest is null || _largest is null)
            {
                _smallest = _largest = label;
                return;
            }

            var toSmallest = Compare(label, _smallest);
            if (toSmallest < 0) (_smallest, _equal) = (label, null);
            else if (toSmallest == 0 && IsBefore(label, _smallest)) (_smallest, _equal) = (label, _smallest);
            else if (toSmallest == 0 && (_equal is null || IsBefore(label, _equal))) _equal = label;

            var toLargest = Compare(label, _largest);
            if (toLargest > 0 || (toLargest == 0 && IsBefore(label, _largest))) _largest = label;
        }

        private static int Compare(Dimension one, Dimension other) =>
            ComparisonArithmetic.ValueOf(one).Value.CompareTo(ComparisonArithmetic.ValueOf(other).Value);

        private static bool IsBefore(Dimension one, Dimension other) => one.Source.CompareTo(other.Source) < 0;
    }
}
