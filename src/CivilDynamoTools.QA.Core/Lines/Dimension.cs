namespace CivilDynamoTools.QA.Core.Lines;

/// <summary>
/// Which side of the line a label is on. A and B name the two physical sides. They do not mean left and
/// right, so they stay the same when the line is read in the other direction.
/// </summary>
public enum LineSide
{
    Unknown = 0,
    A,
    B,
}

/// <summary>
/// Where a value came from: one component of one object in one drawing. Two labels on the same piece of
/// line have different sources. The same source supplied twice is one label, not two.
/// </summary>
/// <remarks>
/// Texts are compared exactly, so the code that reads a drawing must always write a handle the same way.
/// </remarks>
public sealed record SourceId : IComparable<SourceId>
{
    /// <param name="drawing">
    /// Tells drawings apart, because an object handle is unique only within its own drawing. It appears in
    /// results, so it should not be a file path or a project name.
    /// </param>
    /// <param name="objectId">The object in that drawing, for example its handle.</param>
    /// <param name="component">The part of the object that shows the value.</param>
    public SourceId(string drawing, string objectId, string component)
    {
        Drawing = Guard.Text(drawing, nameof(drawing));
        ObjectId = Guard.Text(objectId, nameof(objectId));
        Component = Guard.Text(component, nameof(component));
    }

    public string Drawing { get; }

    public string ObjectId { get; }

    public string Component { get; }

    public int CompareTo(SourceId? other)
    {
        if (other is null) return 1;
        var order = string.CompareOrdinal(Drawing, other.Drawing);
        if (order == 0) order = string.CompareOrdinal(ObjectId, other.ObjectId);
        return order != 0 ? order : string.CompareOrdinal(Component, other.Component);
    }
}

/// <summary>One label component that shows a length, with everything known about it.</summary>
public sealed record Dimension
{
    /// <param name="measured">The measured length, or null if the label shows only a platted one.</param>
    /// <param name="platted">
    /// The platted (P) length. Kept as context: it never takes the place of a missing measured length, and a
    /// difference between the two is not a contradiction.
    /// </param>
    public Dimension(
        SourceId source,
        Extent extent,
        LineSide side,
        MeasuredValue? measured,
        DisplayedValue? platted = null,
        Anchor? anchor = null)
    {
        if (measured is null && platted is null)
            throw new ArgumentException(
                $"A dimension needs a value. Use {nameof(UnusableAnnotation)} for a label without one.", nameof(measured));

        Source = Guard.NotNull(source, nameof(source));
        Extent = Guard.NotNull(extent, nameof(extent));
        Side = Guard.Defined(side, nameof(side));
        Measured = measured;
        Platted = platted;
        Anchor = anchor;
    }

    public SourceId Source { get; }

    public Extent Extent { get; }

    public LineSide Side { get; }

    public MeasuredValue? Measured { get; }

    public DisplayedValue? Platted { get; }

    public Anchor? Anchor { get; }
}

/// <summary>Why no length could be taken from an annotation.</summary>
public enum UnusableReason
{
    // There is no zero value, so a reason is always given.
    NoLengthShown = 1,
    TextNotUnderstood,
    /// <summary>It is not clear which of its values is measured.</summary>
    AmbiguousValues,
    UnsupportedType,
}

/// <summary>
/// An annotation on the line that shows no usable length. Kept, so that the line is not reported as fully
/// checked. A label with a usable length but an unknown extent is a <see cref="Dimension"/>.
/// </summary>
public sealed record UnusableAnnotation
{
    public UnusableAnnotation(SourceId source, UnusableReason reason, string? originalText = null)
    {
        Source = Guard.NotNull(source, nameof(source));
        Reason = Guard.Defined(reason, nameof(reason));
        OriginalText = originalText;
    }

    public SourceId Source { get; }

    public UnusableReason Reason { get; }

    /// <summary>The text as found, or null if there was none.</summary>
    public string? OriginalText { get; }
}
