using System.Collections.Immutable;

namespace CivilDynamoTools.QA.Core;

/// <summary>
/// Rejects mistakes made by the calling code. Defects in a drawing are never handled here: they are
/// represented as evidence instead (unknown extents, unusable annotations, conflicting labels).
/// </summary>
internal static class Guard
{
    public static string Text(string? value, string parameter)
    {
        if (string.IsNullOrWhiteSpace(value))
            throw new ArgumentException("A non-empty text is required.", parameter);
        return value;
    }

    public static T NotNull<T>(T? value, string parameter) where T : class =>
        value ?? throw new ArgumentNullException(parameter);

    public static T Defined<T>(T value, string parameter) where T : struct, Enum
    {
        if (!Enum.IsDefined(value))
            throw new ArgumentOutOfRangeException(parameter, value, $"Not a defined {typeof(T).Name}.");
        return value;
    }

    /// <summary>Copies the items, so later changes to the caller's collection have no effect.</summary>
    public static ImmutableArray<T> Items<T>(IEnumerable<T>? items, string parameter) where T : class
    {
        var copy = NotNull(items, parameter).ToImmutableArray();
        if (copy.Any(item => item is null))
            throw new ArgumentException("The collection contains a null item.", parameter);
        return copy;
    }
}
