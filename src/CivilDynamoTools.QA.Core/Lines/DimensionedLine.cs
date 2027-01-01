using System.Collections.Frozen;
using System.Collections.Immutable;

namespace CivilDynamoTools.QA.Core.Lines;

/// <summary>
/// One source that was supplied more than once with different content. This is an extraction problem, not
/// two labels that disagree. None of the versions is used, because nothing shows which one is right.
/// </summary>
public sealed class ConflictingRecords
{
    internal ConflictingRecords(SourceId source, ImmutableArray<Dimension> versions)
    {
        Source = source;
        Versions = versions;
    }

    public SourceId Source { get; }

    public ImmutableArray<Dimension> Versions { get; }
}

/// <summary>
/// One straight line with its points and every annotation found on it. Input for all checks.
/// </summary>
/// <remarks>
/// Mistakes by the calling code are rejected with an exception. Defects in the drawing are not: labels that
/// contradict each other, use different units, have unknown extents or show only platted values all stay in
/// <see cref="Dimensions"/>, for the checks to report.
/// </remarks>
public sealed class DimensionedLine
{
    private readonly FrozenDictionary<PointId, int> _positions;
    private readonly FrozenDictionary<SourceId, Dimension> _bySource;
    private readonly ILookup<PointPair, Dimension> _byExtent;

    private DimensionedLine(
        string id,
        ImmutableArray<LinePoint> points,
        ImmutableArray<Dimension> dimensions,
        ImmutableArray<UnusableAnnotation> unusable,
        ImmutableArray<SourceId> repeated,
        ImmutableArray<ConflictingRecords> conflicting)
    {
        Id = id;
        Points = points;
        Dimensions = dimensions;
        UnusableAnnotations = unusable;
        RepeatedSources = repeated;
        ConflictingRecords = conflicting;
        _positions = points.Select((point, index) => (point.Id, index)).ToFrozenDictionary(p => p.Id, p => p.index);
        _bySource = dimensions.ToFrozenDictionary(dimension => dimension.Source);
        _byExtent = dimensions.Where(d => d.Extent is SpanExtent).ToLookup(d => ((SpanExtent)d.Extent).Ends);
    }

    public string Id { get; }

    /// <summary>In order along the line. Points at the same station keep the order in which they were supplied.</summary>
    public ImmutableArray<LinePoint> Points { get; }

    /// <summary>One entry per source, in order of source. The order of the input has no effect.</summary>
    public ImmutableArray<Dimension> Dimensions { get; }

    public ImmutableArray<UnusableAnnotation> UnusableAnnotations { get; }

    /// <summary>Sources supplied more than once with the same content. They are used once.</summary>
    public ImmutableArray<SourceId> RepeatedSources { get; }

    /// <summary>Sources supplied with different content. They are not in <see cref="Dimensions"/>.</summary>
    public ImmutableArray<ConflictingRecords> ConflictingRecords { get; }

    /// <param name="points">
    /// At least two, in order along the line. Two different points may have the same station: that is a
    /// drawing defect worth keeping. A decreasing station is a mistake.
    /// </param>
    public static DimensionedLine Create(
        string id,
        IEnumerable<LinePoint> points,
        IEnumerable<Dimension> dimensions,
        IEnumerable<UnusableAnnotation>? unusable = null)
    {
        Guard.Text(id, nameof(id));
        var linePoints = Guard.Items(points, nameof(points));
        var supplied = Guard.Items(dimensions, nameof(dimensions));
        var unusableItems = Guard.Items(unusable ?? [], nameof(unusable));

        var stations = CheckPoints(linePoints);
        foreach (var dimension in supplied)
            CheckReferences(dimension, stations);
        CheckUsedOnce(supplied, unusableItems);

        var accepted = new List<Dimension>();
        var repeated = new List<SourceId>();
        var conflicting = new List<ConflictingRecords>();
        foreach (var records in supplied.GroupBy(d => d.Source).OrderBy(g => g.Key))
        {
            var versions = records.Distinct().ToList();
            if (versions.Count > 1)
            {
                // Sorted by content, so the input order does not show in the result.
                versions.Sort((a, b) => string.CompareOrdinal(a.ToString(), b.ToString()));
                conflicting.Add(new ConflictingRecords(records.Key, [.. versions]));
                continue;
            }

            accepted.Add(versions[0]);
            if (records.Count() > 1)
                repeated.Add(records.Key);
        }

        return new DimensionedLine(
            id,
            linePoints,
            [.. accepted],
            [.. unusableItems.Distinct()
                .OrderBy(u => u.Source).ThenBy(u => u.Reason).ThenBy(u => u.OriginalText, StringComparer.Ordinal)],
            [.. repeated],
            [.. conflicting]);
    }

    public bool Contains(PointId point) => _positions.ContainsKey(point);

    internal bool Has(Dimension dimension) =>
        _bySource.TryGetValue(dimension.Source, out var found) && found == dimension;

    /// <summary>All dimensions with these ends, in order of source.</summary>
    internal IEnumerable<Dimension> WithExtent(PointPair ends) => _byExtent[ends];

    /// <summary>Position of a point along the line, starting at 0.</summary>
    public int PositionOf(PointId point) =>
        _positions.TryGetValue(Guard.NotNull(point, nameof(point)), out var position)
            ? position
            : throw new ArgumentException($"Point {point} is not on line {Id}.", nameof(point));

    /// <summary>
    /// The same line read from the other end. Identities, extents and sides do not change. Stations change
    /// sign, which is exact, so reversing twice gives back the original.
    /// </summary>
    public DimensionedLine Reversed() => new(
        Id,
        [.. Points.Reverse().Select(point => new LinePoint(point.Id, 0 - point.Station))],
        Dimensions,
        UnusableAnnotations,
        RepeatedSources,
        ConflictingRecords);

    /// <summary>
    /// The same line, always read from the end with the lower identity, so the direction in which it was drawn has no effect.
    /// </summary>
    internal DimensionedLine InFixedDirection() => Points[0].Id.CompareTo(Points[^1].Id) > 0 ? Reversed() : this;


    private static Dictionary<PointId, double> CheckPoints(ImmutableArray<LinePoint> points)
    {
        if (points.Length < 2)
            throw new ArgumentException("A line needs at least two points.", nameof(points));

        var stations = new Dictionary<PointId, double>();
        var previous = double.NegativeInfinity;
        foreach (var point in points)
        {
            if (!stations.TryAdd(point.Id, point.Station))
                throw new ArgumentException($"Point {point.Id} occurs more than once.", nameof(points));
            if (point.Station < previous)
                throw new ArgumentException($"Point {point.Id} is out of order along the line.", nameof(points));
            previous = point.Station;
        }
        return stations;
    }

    private static void CheckReferences(Dimension dimension, Dictionary<PointId, double> stations)
    {
        foreach (var pair in new[] { (dimension.Extent as SpanExtent)?.Ends, dimension.Anchor?.Piece })
        {
            if (pair is null) continue;
            foreach (var point in new[] { pair.First, pair.Second })
                if (!stations.ContainsKey(point))
                    throw new ArgumentException(
                        $"{dimension.Source} refers to point {point}, which is not on the line.", nameof(dimension));
        }

        if (dimension.Extent is SpanExtent span && stations[span.Ends.First] == stations[span.Ends.Second])
            throw new ArgumentException(
                $"The extent of {dimension.Source} has no length. If the drawing really shows this, " +
                "supply an unknown extent with that reason.", nameof(dimension));
    }

    private static void CheckUsedOnce(
        ImmutableArray<Dimension> dimensions, ImmutableArray<UnusableAnnotation> unusable)
    {
        var both = dimensions.Select(d => d.Source).Intersect(unusable.Select(u => u.Source)).FirstOrDefault();
        if (both is not null)
            throw new ArgumentException($"{both} is supplied both as a dimension and as unusable.", nameof(unusable));
    }
}
