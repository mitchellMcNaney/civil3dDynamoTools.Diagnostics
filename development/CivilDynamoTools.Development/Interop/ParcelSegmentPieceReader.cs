using System.Collections;
using Autodesk.Civil.DatabaseServices;
using CivilDynamoTools.Diagnostics.Interop;

namespace CivilDynamoTools.Development.Interop;

/// <summary>One element of a parcel segment, in the order COM lists them.</summary>
internal sealed record SegmentPiece(string TypeName, double StartX, double StartY, double EndX, double EndY, double Length)
{
    public bool IsCurve => TypeName.Contains("Curve", StringComparison.OrdinalIgnoreCase);
}

/// <summary>Reads the elements of a single ParcelSegment through COM (IAeccParcelSegment is a collection of them).</summary>
internal static class ParcelSegmentPieceReader
{
    public static IReadOnlyList<SegmentPiece> Read(ParcelSegment segment)
    {
        var pieces = new List<SegmentPiece>();
        foreach (dynamic element in (IEnumerable)segment.AcadObject)
        {
            pieces.Add(new SegmentPiece(
                ComTypeInspector.GetComTypeName(element),
                (double)element.StartX, (double)element.StartY,
                (double)element.EndX, (double)element.EndY,
                (double)element.Length));
        }
        return pieces;
    }
}
