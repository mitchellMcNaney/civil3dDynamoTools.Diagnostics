using System.Collections.Immutable;
using CivilDynamoTools.QA.Core.Lines;

namespace CivilDynamoTools.QA.Core.Results;

// These types hold and protect results. They do not choose comparisons or calculate anything: that is
// proposed in docs/milestone-1-proposal.md and not implemented yet.

/// <summary>A chain of measured dimensions, each starting where the previous one ends.</summary>
public sealed class Route
{
    private Route(PointId start, PointId end, ImmutableArray<Dimension> dimensions)
    {
        Start = start;
        End = end;
        Dimensions = dimensions;
    }

    public PointId Start { get; }

    public PointId End { get; }

    public ImmutableArray<Dimension> Dimensions { get; }

    /// <summary>
    /// True if the chain cannot be attributed to one known side. A single dimension is never mixed, even if
    /// its side is unknown.
    /// </summary>
    public bool IsMixed => Dimensions.Length > 1
        && (Dimensions[0].Side == LineSide.Unknown || Dimensions.Any(d => d.Side != Dimensions[0].Side));

    /// <summary>
    /// Checks that the dimensions run along the line from <paramref name="start"/> without a gap or an
    /// overlap. That needs no judgment about which chains are worth comparing.
    /// </summary>
    public static Route Create(DimensionedLine line, PointId start, IEnumerable<Dimension> dimensions)
    {
        Guard.NotNull(line, nameof(line));
        var chain = Guard.Items(dimensions, nameof(dimensions));
        if (chain.IsEmpty)
            throw new ArgumentException("A route needs at least one dimension.", nameof(dimensions));

        var position = line.PositionOf(start);
        foreach (var dimension in chain)
        {
            if (!line.Has(dimension))
                throw new ArgumentException($"{dimension.Source} is not a dimension of the line.", nameof(dimensions));
            if (dimension.Measured is null)
                throw new ArgumentException($"{dimension.Source} has no measured value.", nameof(dimensions));
            if (dimension.Measured.Displayed.Unit != chain[0].Measured?.Displayed.Unit)
                throw new ArgumentException("Different units cannot be added.", nameof(dimensions));
            if (dimension.Extent is not SpanExtent span)
                throw new ArgumentException($"The extent of {dimension.Source} is unknown.", nameof(dimensions));

            var one = line.PositionOf(span.Ends.First);
            var other = line.PositionOf(span.Ends.Second);
            if (Math.Min(one, other) != position)
                throw new ArgumentException(
                    $"{dimension.Source} does not start where the previous dimension ends.", nameof(dimensions));
            position = Math.Max(one, other);
        }

        return new Route(start, line.Points[position].Id, chain);
    }
}

/// <summary>How far the physical relationships behind a comparison can be trusted.</summary>
public enum RelationshipConfidence
{
    /// <summary>At least one extent is only assumed.</summary>
    Low = 1,
    /// <summary>Every extent is established.</summary>
    Normal = 2,
}

/// <summary>
/// Reasons why a comparison can never support a recommendation to change a label.
/// </summary>
[Flags]
public enum AdjustmentBlockers
{
    /// <summary>
    /// This comparison gives no reason against it. That is NOT permission to adjust anything: protected
    /// dimensions and other comparisons have not been considered.
    /// </summary>
    NoneInThisComparison = 0,
    AssumedExtent = 1,
    UnknownSide = 2,
    Contradiction = 4,
    Unresolved = 8,
}

/// <summary>
/// Two or more routes between the same two points, and what comparing them gave. Every contributing
/// dimension stays available as evidence.
/// </summary>
public sealed class Comparison
{
    private Comparison(ImmutableArray<Route> routes, Evaluation evaluation)
    {
        Routes = routes;
        Evaluation = evaluation;
    }

    public PointId Start => Routes[0].Start;

    public PointId End => Routes[0].End;

    public ImmutableArray<Route> Routes { get; }

    public Evaluation Evaluation { get; }

    public IEnumerable<Dimension> Dimensions => Routes.SelectMany(route => route.Dimensions);

    public bool IsMixed => Routes.Any(route => route.IsMixed);

    // Derived from the evidence, so a caller cannot state more confidence than the evidence supports.
    public RelationshipConfidence Confidence =>
        Dimensions.All(IsEstablished) ? RelationshipConfidence.Normal : RelationshipConfidence.Low;

    public AdjustmentBlockers AdjustmentBlockers
    {
        get
        {
            var blockers = AdjustmentBlockers.NoneInThisComparison;
            if (Confidence == RelationshipConfidence.Low) blockers |= AdjustmentBlockers.AssumedExtent;
            if (Dimensions.Any(d => d.Side == LineSide.Unknown)) blockers |= AdjustmentBlockers.UnknownSide;
            if (Evaluation is ArithmeticResult { IsContradiction: true }) blockers |= AdjustmentBlockers.Contradiction;
            if (Evaluation is UnresolvedResult) blockers |= AdjustmentBlockers.Unresolved;
            return blockers;
        }
    }

    /// <summary>
    /// Checks the rules that every comparison must meet, whatever chose it.
    /// </summary>
    public static Comparison Create(IEnumerable<Route> routes, Evaluation evaluation)
    {
        var all = Guard.Items(routes, nameof(routes));
        Guard.NotNull(evaluation, nameof(evaluation));

        if (all.Length < 2)
            throw new ArgumentException("A comparison needs at least two routes.", nameof(routes));
        if (all.Any(r => r.Start != all[0].Start || r.End != all[0].End))
            throw new ArgumentException("All routes must have the same start and end.", nameof(routes));
        if (all.Length > 2 && all.Any(r => r.Dimensions.Length > 1))
            throw new ArgumentException(
                "Only single dimensions with the same extent can be compared as a group.", nameof(routes));

        var dimensions = all.SelectMany(r => r.Dimensions).ToList();
        if (dimensions.DistinctBy(d => d.Source).Count() != dimensions.Count)
            throw new ArgumentException("A label cannot confirm itself: it occurs twice.", nameof(routes));
        if (dimensions.DistinctBy(d => d.Measured?.Displayed.Unit).Count() > 1)
            throw new ArgumentException("Different units cannot be compared.", nameof(routes));
        if (all.Any(r => r.IsMixed) && !dimensions.All(IsEstablished))
            throw new ArgumentException("A mixed comparison needs established extents.", nameof(routes));

        switch (evaluation)
        {
            case ArithmeticResult { IsContradiction: true }
                when all.Any(r => r.Dimensions.Length > 1) || !dimensions.All(IsEstablished):
                throw new ArgumentException(
                    "A contradiction needs single labels on the same established extent.", nameof(evaluation));
            case ArithmeticResult { IsContradiction: true }
                when !dimensions.GroupBy(d => d.Measured?.Displayed.DecimalPlaces)
                    .Any(g => g.DistinctBy(d => d.Measured?.Displayed.Value).Count() > 1):
                throw new ArgumentException(
                    "A contradiction needs different values with the same precision.", nameof(evaluation));
            case UnresolvedResult unresolved
                when !dimensions.Any(d => unresolved.DisputedSources.Contains(d.Source)):
                throw new ArgumentException(
                    "An unresolved comparison must use one of the disputed labels.", nameof(evaluation));
        }

        return new Comparison(all, evaluation);
    }

    private static bool IsEstablished(Dimension dimension) => dimension.Extent is SpanExtent { IsEstablished: true };
}
