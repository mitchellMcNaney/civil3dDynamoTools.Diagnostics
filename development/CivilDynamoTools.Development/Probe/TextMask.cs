using System.Text;

namespace CivilDynamoTools.Development.Probe;

/// <summary>Text that has been through <see cref="TextMask"/>. Only TextMask can create a non-empty one.</summary>
internal readonly record struct MaskedText
{
    private readonly string? _value;

    internal MaskedText(TextMask.Key _, string value) => _value = value;

    public override string ToString() => _value ?? string.Empty;
}

/// <summary>
/// Reduces annotation text to its shape. Output is assembled only from an allowlist: '9' for a digit,
/// 'A' for a run of letters, the markers (P) (M) (R), a few punctuation marks, " | " for a line break,
/// and '?' for everything else. Input characters are never copied unless they are on that list.
/// </summary>
internal static class TextMask
{
    /// <summary>Proof that a MaskedText was built here.</summary>
    internal sealed class Key
    {
        private Key() { }
        internal static readonly Key Instance = new();
    }

    private const string AllowedPunctuation = "°'\".,()-+=±";
    private const string LineBreak = " | ";
    private const char Unknown = '?';
    private const char Truncated = '~';

    /// <summary>Longer digit runs are cut, so the size of a coordinate or ID is not revealed.</summary>
    private const int MaxDigitRun = 4;
    private const int MaxLength = 80;

    public static MaskedText Mask(string? text)
    {
        var output = new StringBuilder();
        text ??= string.Empty;

        int i = 0;
        while (i < text.Length && output.Length < MaxLength)
        {
            char c = text[i];

            if (TryReadMarker(text, i, out string marker))
            {
                output.Append(marker);
                i += 3;
            }
            else if (IsDegreeCode(text, i))
            {
                output.Append('°');
                i += 3;
            }
            else if (char.IsAsciiDigit(c))
            {
                int start = i;
                while (i < text.Length && char.IsAsciiDigit(text[i])) i++;
                output.Append('9', Math.Min(i - start, MaxDigitRun));
            }
            else if (char.IsAsciiLetter(c))
            {
                while (i < text.Length && char.IsAsciiLetter(text[i])) i++;
                output.Append('A');
            }
            else if (c is '\r' or '\n')
            {
                while (i < text.Length && text[i] is '\r' or '\n') i++;
                TrimTrailingSpace(output);
                output.Append(LineBreak);
            }
            else if (c is ' ' or '\t')
            {
                if (output.Length > 0 && output[^1] != ' ')
                    output.Append(' ');
                i++;
            }
            else if (AllowedPunctuation.Contains(c))
            {
                output.Append(c);
                i++;
            }
            else
            {
                if (output.Length == 0 || output[^1] != Unknown)
                    output.Append(Unknown);
                i++;
            }
        }

        string masked = output.ToString().Trim();
        return new MaskedText(Key.Instance, i < text.Length ? masked + Truncated : masked);
    }

    private static bool TryReadMarker(string text, int i, out string marker)
    {
        marker = string.Empty;
        if (i + 2 >= text.Length || text[i] != '(' || text[i + 2] != ')')
            return false;

        marker = text[i + 1] switch
        {
            'P' or 'p' => "(P)",
            'M' or 'm' => "(M)",
            'R' or 'r' => "(R)",
            _ => string.Empty,
        };
        return marker.Length > 0;
    }

    /// <summary>AutoCAD's %%d is a degree sign.</summary>
    private static bool IsDegreeCode(string text, int i)
        => i + 2 < text.Length && text[i] == '%' && text[i + 1] == '%' && text[i + 2] is 'd' or 'D';

    private static void TrimTrailingSpace(StringBuilder output)
    {
        while (output.Length > 0 && output[^1] == ' ')
            output.Length--;
    }
}
