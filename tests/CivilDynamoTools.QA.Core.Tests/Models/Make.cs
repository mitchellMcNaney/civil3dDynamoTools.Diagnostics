using CivilDynamoTools.QA.Core.Lines;

namespace CivilDynamoTools.QA.Core.Tests.Models;

/// <summary>Short ways to create synthetic input. Each test changes only what it is about.</summary>
internal static class Make
{
    public static PointId P(int number) => new($"P{number}");

    public static LinePoint At(int number, double station) => new(P(number), station);

    /// <summary>Four points: P0 at 0, P1 at 50, P2 at 110.006 and P3 at 185.006.</summary>
    public static LinePoint[] Points => [At(0, 0), At(1, 50), At(2, 110.006), At(3, 185.006)];

    public static SourceId Source(string objectId) => new("EXAMPLE-DRAWING", objectId, "Distance");

    public static DisplayedValue Feet(decimal value, int decimalPlaces = 2) =>
        new(value, decimalPlaces, LengthUnit.Feet, $"{value}'");

    public static MeasuredValue Measured(decimal value, int decimalPlaces = 2) =>
        new(Feet(value, decimalPlaces), MeasuredMarking.Inferred);

    public static Extent Between(int one, int other) => Extent.Established(P(one), P(other), "Synthetic");

    public static Dimension Label(string objectId, int from, int to, decimal value, LineSide side = LineSide.A) =>
        new(Source(objectId), Between(from, to), side, Measured(value));

    public static DimensionedLine Line(params Dimension[] dimensions) =>
        DimensionedLine.Create("EXAMPLE-LINE", Points, dimensions);

    /// <summary>
    /// Compares item by item. Assert.Equal alone does not work here: two immutable arrays count as equal only
    /// if they share the same storage.
    /// </summary>
    public static void AssertSameItems<T>(IEnumerable<T> expected, IEnumerable<T> actual) =>
        Assert.Equal(expected.ToList(), actual.ToList());
}
