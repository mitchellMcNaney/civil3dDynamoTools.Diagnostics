namespace CivilDynamoTools.QA.Core.Lines;

/// <summary>
/// Identity of a point on a line. Two dimensions connect only if they refer to the same identity, never
/// because their points are close together.
/// </summary>
public sealed record PointId : IComparable<PointId>
{
    public PointId(string value) => Value = Guard.Text(value, nameof(value));

    public string Value { get; }

    public int CompareTo(PointId? other) => string.CompareOrdinal(Value, other?.Value);

    public override string ToString() => Value;
}

/// <summary>
/// A point and its distance along the line. The station gives the order of the points, and nothing else:
/// it is never compared with a displayed value.
/// </summary>
public sealed record LinePoint
{
    /// <summary>At this distance a double still resolves about a ten-millionth of a unit.</summary>
    public const double MaximumStation = 1_000_000_000;

    public LinePoint(PointId id, double station)
    {
        // Written so that NaN fails as well.
        if (!(Math.Abs(station) <= MaximumStation))
            throw new ArgumentOutOfRangeException(nameof(station), station,
                $"A station must be a finite number within ±{MaximumStation}.");

        Id = Guard.NotNull(id, nameof(id));
        Station = station;
    }

    public PointId Id { get; }

    public double Station { get; }
}

/// <summary>
/// Two different points, without a direction: 0–4 and 4–0 are the same pair. They are kept in order of
/// identity, so the result does not depend on the direction in which something was drawn.
/// </summary>
public sealed record PointPair
{
    public PointPair(PointId one, PointId other)
    {
        Guard.NotNull(one, nameof(one));
        Guard.NotNull(other, nameof(other));
        if (one == other)
            throw new ArgumentException("The two points must be different.", nameof(other));

        (First, Second) = one.CompareTo(other) < 0 ? (one, other) : (other, one);
    }

    /// <summary>The point with the lower identity. Not necessarily the first one along the line.</summary>
    public PointId First { get; }

    public PointId Second { get; }

    public override string ToString() => $"{First}–{Second}";
}
