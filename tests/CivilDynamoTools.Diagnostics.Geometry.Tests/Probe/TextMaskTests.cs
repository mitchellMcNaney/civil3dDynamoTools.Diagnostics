using System.Text;
using System.Text.RegularExpressions;
using CivilDynamoTools.Development.Probe;

namespace CivilDynamoTools.Diagnostics.Geometry.Tests.Probe;

public class TextMaskTests
{
    private static string Mask(string? text) => TextMask.Mask(text).ToString();

    [Theory]
    [InlineData("John Smith", "A A")]
    [InlineData("EXAMPLE HOLDINGS, LLC", "A A, A")]
    [InlineData("LOT 12A", "A 99A")]
    public void Names_become_one_letter_per_word(string text, string expected) => Assert.Equal(expected, Mask(text));

    [Fact]
    public void Word_length_is_not_revealed() => Assert.Equal(Mask("Al"), Mask("Alexandria"));

    [Fact]
    public void File_paths_lose_their_separators_and_names()
        => Assert.Equal("A?A?A 9999?A.A", Mask(@"C:\Projects\Job 2024\Plat.dwg"));

    [Theory]
    [InlineData("125.00'", "999.99'")]
    [InlineData("1,250.00'", "9,999.99'")]
    [InlineData("50.0", "99.9")]
    public void Digits_keep_their_layout(string text, string expected) => Assert.Equal(expected, Mask(text));

    [Fact]
    public void Coordinates_do_not_reveal_their_size()
        => Assert.Equal("9999.9999, 9999.9999", Mask("13812345.123456, 2345678.987654"));

    [Theory]
    [InlineData("first line\r\nsecond", "A A | A")]
    [InlineData("one\n\n\ntwo", "A | A")]
    public void Line_breaks_become_a_fixed_separator(string text, string expected) => Assert.Equal(expected, Mask(text));

    [Theory]
    [InlineData(@"{\fSecretFont|b0|i0;125.00}", "?A?A9?A9?999.99?")]
    [InlineData(@"\A1;50.00\P60.00", "?A9?99.99?A99.99")]
    [InlineData("12%%d", "99°")]
    public void Formatting_codes_are_neutralized(string text, string expected) => Assert.Equal(expected, Mask(text));

    [Theory]
    [InlineData("\u540D\u524D", "?")]                 // CJK letters
    [InlineData("\u0661\u0662\u0663", "?")]           // Arabic-Indic digits are not treated as digits
    [InlineData("\uFF11\uFF12", "?")]                 // full-width digits
    [InlineData("Jos\u00E9", "A?")]
    [InlineData("\uD83D\uDE00", "?")]                 // surrogate pair
    [InlineData("50\u200B.00", "99?.99")]             // zero-width space
    [InlineData("a\0b", "A?A")]
    public void Unexpected_unicode_becomes_unknown(string text, string expected) => Assert.Equal(expected, Mask(text));

    [Fact]
    public void Exception_message_text_is_masked()
        => Assert.Equal("A A A A 'A?A.A'.", Mask("Could not open file 'X:\\Client.dwg'."));

    [Theory]
    [InlineData("N 12°34'56\" E 125.00'", "A 99°99'99\" A 999.99'")]
    [InlineData("S89°12'34\"W  60.00'", "A99°99'99\"A 99.99'")]
    [InlineData("N 12°34'56\" E\n125.00' (M)", "A 99°99'99\" A | 999.99' (M)")]
    public void Bearing_and_distance_keep_their_structure(string text, string expected) => Assert.Equal(expected, Mask(text));

    [Theory]
    [InlineData("125.03' (M) 125.00' (P)", "999.99' (M) 999.99' (P)")]
    [InlineData("50.00' (r)", "99.99' (R)")]
    [InlineData("(X)", "(A)")]
    [InlineData("(PLAT)", "(A)")]
    [InlineData("(M", "(A")]
    [InlineData("M", "A")]
    public void Only_the_three_known_markers_survive(string text, string expected) => Assert.Equal(expected, Mask(text));

    [Fact]
    public void Long_text_is_cut_and_marked()
    {
        string masked = Mask(string.Join(" ", Enumerable.Repeat("word", 500)));

        Assert.EndsWith("~", masked);
        Assert.InRange(masked.Length, 1, 90);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Nothing_in_nothing_out(string? text) => Assert.Equal("", Mask(text));

    [Fact]
    public void Any_input_produces_only_allowlisted_output()
    {
        var allowed = new Regex(@"\A(?:\([PMR]\)|[9A°'"".,()\-+=±|? ~])*\z");
        var random = new Random(20260101);

        for (int run = 0; run < 5000; run++)
        {
            var text = new StringBuilder();
            int length = random.Next(0, 120);
            for (int i = 0; i < length; i++)
                text.Append((char)(random.Next(3) == 0 ? random.Next(0, 0x10000) : random.Next(1, 0x100)));

            string masked = Mask(text.ToString());
            Assert.True(allowed.IsMatch(masked), $"Run {run} produced '{masked}'.");
        }
    }
}
