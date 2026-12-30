namespace CivilDynamoTools.QA.Core.Lines;

/// <summary>
/// The physical length a label describes. This is not where the label is attached: see <see cref="Anchor"/>.
/// </summary>
public abstract record Extent
{
    private protected Extent() { }

    /// <summary>The length is supported by evidence that does not include the label's number.</summary>
    public static SpanExtent Established(PointId one, PointId other, string evidence) =>
        new(new PointPair(one, other), ExtentStatus.Established, evidence);

    /// <summary>The length is plausible but not shown. Results that use it have low confidence.</summary>
    public static SpanExtent Assumed(PointId one, PointId other, string assumption) =>
        new(new PointPair(one, other), ExtentStatus.Assumed, assumption);

    /// <summary>Nothing shows which length is meant. The label is kept, but takes no part in arithmetic.</summary>
    public static UnknownExtent Unknown(string reason) => new(reason);
}

public enum ExtentStatus
{
    Established = 1,
    Assumed = 2,
}

/// <summary>An extent between two points, either established or assumed.</summary>
public sealed record SpanExtent : Extent
{
    internal SpanExtent(PointPair ends, ExtentStatus status, string evidence)
    {
        Ends = ends;
        Status = status;
        Evidence = Guard.Text(evidence, nameof(evidence));
    }

    public PointPair Ends { get; }

    public ExtentStatus Status { get; }

    /// <summary>How the extent was established, or what was assumed.</summary>
    public string Evidence { get; }

    public bool IsEstablished => Status == ExtentStatus.Established;
}

public sealed record UnknownExtent : Extent
{
    internal UnknownExtent(string reason) => Reason = Guard.Text(reason, nameof(reason));

    public string Reason { get; }
}

/// <summary>
/// The piece of line a label is attached to. A label anchored on one piece can describe several pieces or
/// the whole line, so this is evidence only. Nothing in this library derives an extent from it.
/// </summary>
public sealed record Anchor
{
    public Anchor(PointId one, PointId other) => Piece = new PointPair(one, other);

    public PointPair Piece { get; }
}
