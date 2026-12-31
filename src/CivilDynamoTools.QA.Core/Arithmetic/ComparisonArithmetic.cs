using System.Collections.Immutable;
using CivilDynamoTools.QA.Core.Lines;
using CivilDynamoTools.QA.Core.Results;

namespace CivilDynamoTools.QA.Core.Arithmetic;

/// <summary>
/// Does the arithmetic of one comparison that something else has chosen: totals, rounding limit, outcome and severity.
/// </summary>
/// <remarks>
/// <para>It does not look for comparisons, and a result is about this comparison only. "Compatible with rounding"
/// does not mean that the line is consistent, and an agreement does not mean that the line passes.</para>
/// <para>Everything is exact. A label shows at most 1,000,000,000 with 8 decimals, and a limit needs one decimal more.
/// A decimal holds 28 digits, so even two billion such values add up without rounding or overflow.</para>
/// </remarks>
public static class ComparisonArithmetic
{
    /// <summary>
    /// Compares two routes with the same ends, or two or more single labels with the same extent.
    /// </summary>
    /// <returns>
    /// The comparison with an <see cref="ArithmeticResult"/>, or with an <see cref="UnresolvedResult"/> if it would need
    /// a choice between different values.
    /// </returns>
    /// <exception cref="ArgumentException">
    /// The rules do not allow this comparison, whatever the labels show. That is a mistake by the calling code, and
    /// never becomes a result.
    /// </exception>
    public static Comparison Evaluate(DimensionedLine line, IEnumerable<Route> routes)
    {
        Guard.NotNull(line, nameof(line));
        var all = Guard.Items(routes, nameof(routes));
        if (all.SelectMany(r => r.Dimensions).FirstOrDefault(d => !line.Has(d)) is { } foreign)
            throw new ArgumentException($"{foreign.Source} is not a dimension of the line.", nameof(routes));
        Comparison.CheckRoutes(all);

        return Comparison.Create(all, all.All(r => r.Dimensions.Length == 1)
            ? SameExtentArithmetic.Compare([.. all.Select(r => r.Dimensions[0])])
            : CompareChains(line, all[0], all[1]));
    }

    /// <summary>
    /// Compares single labels with the same extent, but only the pairs in which at least one extent is assumed. For a
    /// group whose established labels are compared separately.
    /// </summary>
    internal static Comparison EvaluateAssumed(IEnumerable<Route> routes)
    {
        var all = routes.ToImmutableArray();
        Comparison.CheckRoutes(all);
        return Comparison.Create(all, SameExtentArithmetic.Compare([.. all.Select(r => r.Dimensions.Single())], onlyWithAssumed: true));
    }

    private static Evaluation CompareChains(DimensionedLine line, Route first, Route second)
    {
        var lengths = first.Dimensions.Concat(second.Dimensions).Select(used => new Length(used, line)).ToList();

        // One side always means its own values. A mixed chain could take them from either side, so there a different
        // value on another side is a dispute as well.
        var isMixed = first.IsMixed || second.IsMixed;
        var disputed = lengths
            .Select(length => isMixed ? length.OnAnySide : length.OnOwnSide)
            .Where(ShowDifferentValues)
            .SelectMany(labels => labels)
            .Select(label => label.Source).ToList();
        if (disputed.Count > 0) return new UnresolvedResult(disputed);

        var signedDifference = Total(first) - Total(second);
        var limit = lengths.Sum(length => Rounding.HalfOfLastPlace(length.FinestDecimalPlaces));
        var outcome = Rounding.Classify(signedDifference, limit);
        var isLimited = outcome == ArithmeticOutcome.NotExplainedByRounding && !lengths.All(length => IsEstablished(length.Used));
        var severity = signedDifference == 0 ? Severity.None
            : outcome == ArithmeticOutcome.NotExplainedByRounding && !isLimited ? Severity.High
            : Severity.Warning;

        var inUse = lengths.Select(length => length.Used.Source).ToHashSet();
        return new ArithmeticResult(signedDifference, limit, outcome, severity,
            severityLimitedByAssumption: isLimited,
            alsoShownBy: lengths.SelectMany(l => l.OnOwnSide).Select(d => d.Source).Where(s => !inUse.Contains(s)));
    }

    private static decimal Total(Route route) => route.Dimensions.Sum(d => ValueOf(d).Value);

    private static bool ShowDifferentValues(ImmutableArray<Dimension> labels) =>
        labels.Any(label => ValueOf(label).Value != ValueOf(labels[0]).Value);

    internal static DisplayedValue ValueOf(Dimension dimension) => dimension.Measured?.Displayed
        ?? throw new ArgumentException($"{dimension.Source} has no measured value.", nameof(dimension));

    internal static bool IsEstablished(Dimension dimension) => dimension.Extent is SpanExtent { IsEstablished: true };

    /// <summary>One length in a chain, with every label that shows it.</summary>
    private sealed class Length
    {
        public Length(Dimension used, DimensionedLine line)
        {
            Used = used;
            var sameLength = line.WithExtent(((SpanExtent)used.Extent).Ends)
                .Where(d => d.Measured is { } measured && measured.Displayed.Unit == ValueOf(used).Unit).ToList();
            OnAnySide = [.. sameLength.Where(IsEstablished)];

            // Assumed labels count only where nothing is established. Otherwise they neither dispute nor replace it.
            ImmutableArray<Dimension> established = [.. OnAnySide.Where(d => d.Side == used.Side)];
            if (!established.IsEmpty && !IsEstablished(used))
                throw new ArgumentException(
                    $"{used.Source} only has an assumed extent, but {established[0].Source} is established on the same side.", nameof(used));
            OnOwnSide = established.IsEmpty ? [.. sameLength.Where(d => d.Side == used.Side)] : established;
        }

        public Dimension Used { get; }

        /// <summary>The labels of the same side that count for this length, including the one used.</summary>
        public ImmutableArray<Dimension> OnOwnSide { get; }

        /// <summary>All established labels, on every side.</summary>
        public ImmutableArray<Dimension> OnAnySide { get; }

        /// <summary>Equal values say more if they show more decimals, whichever of them was supplied.</summary>
        public int FinestDecimalPlaces => OnOwnSide.Max(d => ValueOf(d).DecimalPlaces);
    }
}
