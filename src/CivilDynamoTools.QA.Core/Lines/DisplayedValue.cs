using System.Globalization;

namespace CivilDynamoTools.QA.Core.Lines;

/// <summary>
/// The unit a label is displayed in. International and US survey feet are not told apart: a label does
/// not say which one it uses, and one drawing uses only one. Values are never converted.
/// </summary>
public enum LengthUnit
{
    // There is no zero value, so a unit that was never set is rejected.
    Feet = 1,
    Meters = 2,
}

/// <summary>How the text of a number came to be on the label.</summary>
public enum TextOrigin
{
    Unknown = 0,
    /// <summary>Typed by a person. It does not follow the geometry.</summary>
    Typed,
    /// <summary>Produced by the drawing software from the geometry.</summary>
    Evaluated,
}

/// <summary>
/// A length exactly as a label shows it. 225.0 and 225.00 have the same <see cref="Value"/>, but they are
/// not equal, because the precision shown is evidence too.
/// </summary>
/// <remarks>
/// There is deliberately no way to create one from a <see cref="double"/>. Measured geometry must never
/// pass for something the drawing displays.
/// </remarks>
public sealed record DisplayedValue
{
    public const int MaximumDecimalPlaces = 8;

    /// <summary>With at most 8 decimals, sums of billions of values this large are still exact.</summary>
    public const decimal MaximumValue = 1_000_000_000m;

    /// <exception cref="ArgumentException">
    /// The value has more digits than <paramref name="decimalPlaces"/>. It is never rounded to fit.
    /// </exception>
    public DisplayedValue(
        decimal value,
        int decimalPlaces,
        LengthUnit unit,
        string originalText,
        TextOrigin origin = TextOrigin.Unknown)
    {
        if (decimalPlaces is < 0 or > MaximumDecimalPlaces)
            throw new ArgumentOutOfRangeException(nameof(decimalPlaces), decimalPlaces,
                $"The number of decimal places must be from 0 to {MaximumDecimalPlaces}.");

        // Zero is allowed: a very short segment can really be labeled 0.00.
        if (value is < 0m or > MaximumValue)
            throw new ArgumentOutOfRangeException(nameof(value), value,
                $"A displayed length must be from 0 to {MaximumValue}.");

        if (decimal.Round(value, decimalPlaces) != value)
            throw new ArgumentException(
                $"The value has more than the stated {decimalPlaces} decimal places.", nameof(value));

        Value = value;
        DecimalPlaces = decimalPlaces;
        Unit = Guard.Defined(unit, nameof(unit));
        OriginalText = Guard.Text(originalText, nameof(originalText));
        Origin = Guard.Defined(origin, nameof(origin));
    }

    public decimal Value { get; }

    /// <summary>Decimals shown on the label, including trailing zeros.</summary>
    public int DecimalPlaces { get; }

    public LengthUnit Unit { get; }

    /// <summary>The text this value was read from, unchanged.</summary>
    public string OriginalText { get; }

    public TextOrigin Origin { get; }

    /// <summary>For diagnostics. Does not depend on regional settings.</summary>
    public override string ToString() => string.Create(CultureInfo.InvariantCulture,
        $"{Value.ToString("F" + DecimalPlaces, CultureInfo.InvariantCulture)} {Unit} ({Origin}: \"{OriginalText}\")");
}

/// <summary>Why a value counts as measured.</summary>
public enum MeasuredMarking
{
    // There is no zero value, so the caller has to say which one it is.
    /// <summary>The label says so, for example with (M).</summary>
    Marked = 1,
    /// <summary>The label has no marker. Unmarked lengths count as measured.</summary>
    Inferred = 2,
}

/// <summary>A displayed length that counts as measured. Only these take part in arithmetic.</summary>
public sealed record MeasuredValue
{
    public MeasuredValue(DisplayedValue displayed, MeasuredMarking marking)
    {
        Displayed = Guard.NotNull(displayed, nameof(displayed));
        Marking = Guard.Defined(marking, nameof(marking));
    }

    public DisplayedValue Displayed { get; }

    public MeasuredMarking Marking { get; }
}
