using System.Globalization;
using System.Text.RegularExpressions;

namespace CivilDynamoTools.Development.Probe;

/// <summary>How a number found in annotation text relates to the lengths of the object it labels.</summary>
internal enum FitKind
{
    NoGeometry,

    /// <summary>The object has one piece, and the number is its rounded length.</summary>
    OnlyPiece,

    /// <summary>The number is the rounded length of the piece Ratio appears to point to.</summary>
    RatioPiece,
    OtherPiece,
    WholeSegment,
    RunOfPieces,

    /// <summary>One unit in the last displayed place away from a rounded length.</summary>
    OneUnitOff,
    NoMatch,
}

internal readonly record struct TextNumber(decimal Value, int Decimals);

internal readonly record struct NumberFitResult(FitKind Kind, string Explanation);

/// <summary>
/// Diagnostic only: helps explain what a label measures. It never produces or corrects a displayed
/// value, and it is not evidence that an annotation belongs to an object.
/// </summary>
internal static class NumberFit
{
    /// <summary>Absorbs floating-point noise at an exact rounding midpoint, in drawing units.</summary>
    private const decimal MidpointSlack = 0.000001m;

    /// <summary>Runs grow with the square of the piece count; labels on more pieces only get piece and whole tests.</summary>
    private const int MaxPiecesForRuns = 40;

    // Degrees, optionally with minutes and seconds. Removed first so that ' and " are not read as feet and inches.
    private static readonly Regex Angle = new(
        @"\d+(?:\.\d+)?\s*(?:°|%%[dD])(?:\s*\d+(?:\.\d+)?\s*['’′](?:\s*\d+(?:\.\d+)?\s*(?:[""”″]|''))?)?",
        RegexOptions.CultureInvariant);

    // A decimal number, or a whole number followed by a foot mark. Not part of a word such as "L1" or "12-34-56.7".
    private static readonly Regex Distance = new(
        @"(?<![\w.,\-])(?:(?<n>(?:[0-9]{1,3}(?:,[0-9]{3})+|[0-9]+)?\.[0-9]+)|(?<n>[0-9]{1,3}(?:,[0-9]{3})+|[0-9]+)(?=\s*['’′]))",
        RegexOptions.CultureInvariant);

    public static IReadOnlyList<TextNumber> FindDistances(string? text)
    {
        var numbers = new List<TextNumber>();
        foreach (Match match in Distance.Matches(Angle.Replace(text ?? string.Empty, " ")))
        {
            string digits = match.Groups["n"].Value.Replace(",", string.Empty);
            int point = digits.IndexOf('.');
            int decimals = point < 0 ? 0 : digits.Length - point - 1;
            if (decimals <= 10 && decimal.TryParse(digits, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out decimal value))
                numbers.Add(new TextNumber(value, decimals));
        }
        return numbers;
    }

    /// <param name="pieceLengths">Lengths of the labeled object's pieces, in order.</param>
    /// <param name="ratioPiece">Index of the piece the label's Ratio appears to point to, if known.</param>
    public static NumberFitResult Compare(TextNumber number, IReadOnlyList<double> pieceLengths, int? ratioPiece)
    {
        if (pieceLengths.Count == 0)
            return new NumberFitResult(FitKind.NoGeometry, "No lengths were available to compare with.");

        decimal unit = 1m;
        for (int i = 0; i < number.Decimals; i++)
            unit /= 10m;

        List<(FitKind Kind, string Name)> exact = FindFits(number.Value, unit / 2 + MidpointSlack, pieceLengths, ratioPiece);
        if (exact.Count > 0)
            return new NumberFitResult(exact[0].Kind, "Equals the rounded length of " + string.Join("; also ", exact.Select(f => f.Name)) + ".");

        List<(FitKind Kind, string Name)> near = FindFits(number.Value, unit * 1.5m + MidpointSlack, pieceLengths, ratioPiece);
        if (near.Count > 0)
            return new NumberFitResult(FitKind.OneUnitOff, "One unit in the last place from the rounded length of " + string.Join("; also ", near.Select(f => f.Name)) + ".");

        return new NumberFitResult(FitKind.NoMatch, "Does not match any piece, run of pieces or the whole object.");
    }

    private static List<(FitKind, string)> FindFits(decimal value, decimal tolerance, IReadOnlyList<double> lengths, int? ratioPiece)
    {
        bool Fits(double length) => Math.Abs(value - (decimal)length) <= tolerance;

        var fits = new List<(FitKind, string)>();
        int count = lengths.Count;
        if (count == 1)
        {
            if (Fits(lengths[0]))
                fits.Add((FitKind.OnlyPiece, "the only piece"));
            return fits;
        }

        if (ratioPiece is int r && r >= 0 && r < count && Fits(lengths[r]))
            fits.Add((FitKind.RatioPiece, $"piece {r}, where Ratio points"));

        for (int i = 0; i < count; i++)
        {
            if (i != ratioPiece && Fits(lengths[i]))
                fits.Add((FitKind.OtherPiece, $"piece {i}"));
        }

        if (Fits(lengths.Sum()))
            fits.Add((FitKind.WholeSegment, "the whole object"));

        if (count <= MaxPiecesForRuns)
        {
            for (int first = 0; first < count; first++)
            {
                double sum = lengths[first];
                for (int last = first + 1; last < count; last++)
                {
                    sum += lengths[last];
                    if (last - first + 1 < count && Fits(sum))
                        fits.Add((FitKind.RunOfPieces, $"pieces {first} to {last}"));
                }
            }
        }
        return fits;
    }
}
