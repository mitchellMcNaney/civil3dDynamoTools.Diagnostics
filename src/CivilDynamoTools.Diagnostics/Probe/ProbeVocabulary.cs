using System.Text.RegularExpressions;

namespace CivilDynamoTools.Diagnostics.Probe;

// Fixed vocabularies used in probe results. Shareable output is built only from these names,
// numbers and masked text, so nothing read from a drawing can reach it as a free-form string.

internal enum AnnotationCategory
{
    ParcelSegmentLabel,
    GeneralSegmentLabel,
    MText,
    Dimension,
    MultiLeader,

    // Counted but not read in Milestone 0.
    OtherCivilLabel,
    Table,
    PlainText,
}

/// <summary>What the probe is doing; used for timing, failures and change-audit entries.</summary>
internal enum ProbeStep
{
    Starting,
    CountBlocks,
    LockDocument,
    Classify,
    ReadCommon,
    ReadLayer,
    ReadLabelProperties,
    ReadLabelStyle,
    ReadTextComponents,
    ReadLabeledObject,
    ReadSegmentPieces,
    ExplodeLabel,
    ExplodeNestedBlock,
    ReadNestedBlockDefinition,
    ReadExplodedPiece,
    DisposePieces,
    CheckActiveDrawing,
    LoadDatabase,
    FindLabels,
    SwitchWorkingDatabase,
    ReadGeometry,
    DisposeDatabase,
    ReadMText,
    ReadMTextFieldCodes,
    ReadDimension,
    ReadDimensionBlock,
    ReadMultiLeader,
    Closing,
}

/// <summary>Where a displayed-text candidate came from. None of these is proven to match the screen.</summary>
internal enum CandidateSource
{
    ExplodedLabel,

    /// <summary>Read from the definition of a block produced by exploding; positions are block-local.</summary>
    ExplodedLabelBlockDefinition,
    MTextPlainText,
    DimensionBlock,
    MultiLeaderMText,
}

internal enum ProbeFlag
{
    ComponentOverridden,
    OverrideIsLiteralText,
    OverrideContainsFieldCode,
    MultipleTextComponents,
    HiddenComponent,
    SpanningComponent,
    TagMode,
    Dragged,
    SplitSegment,
    EntityNotVisible,
    LayerNotVisible,
    Annotative,
    ExternalReference,
    ExplodeSkippedAfterChange,
    NoCandidateText,
}

/// <summary>An exception reduced to names defined in .NET or Autodesk assemblies. Never contains the message.</summary>
internal readonly record struct FailureKind
{
    public string Name { get; }

    private FailureKind(string name) => Name = name;

    /// <param name="exception">Only its type is used.</param>
    /// <param name="status">Optional status code, e.g. AutoCAD's ErrorStatus; ignored unless it is a defined enum name.</param>
    public static FailureKind From(Exception exception, Enum? status = null)
    {
        Type type = exception.GetType();
        if (!KnownTypes.IsKnown(type))
            return new FailureKind("OtherException");

        return new FailureKind(status is not null && Enum.IsDefined(status.GetType(), status)
            ? $"{type.Name}:{status}"
            : type.Name);
    }

    public override string ToString() => Name;
}

/// <summary>The name of a .NET or Autodesk type. Types from anywhere else are not named.</summary>
internal readonly record struct RuntimeTypeName
{
    private readonly string? _name;

    private RuntimeTypeName(string name) => _name = name;

    public static RuntimeTypeName From(Type type) => new(KnownTypes.IsKnown(type) ? type.Name : "OtherType");

    public override string ToString() => _name ?? "OtherType";
}

internal static class KnownTypes
{
    public static bool IsKnown(Type type)
    {
        string ns = type.Namespace ?? string.Empty;
        bool known = ns == "System" || ns.StartsWith("System.", StringComparison.Ordinal)
            || ns.StartsWith("Microsoft.CSharp.", StringComparison.Ordinal)
            || ns.StartsWith("Autodesk.", StringComparison.Ordinal);
        return known && Regex.IsMatch(type.Name, @"\A[A-Za-z0-9]{1,60}\z");
    }
}
