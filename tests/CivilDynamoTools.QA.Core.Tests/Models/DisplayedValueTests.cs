using System.Globalization;
using System.Reflection;
using CivilDynamoTools.QA.Core.Lines;
using static CivilDynamoTools.QA.Core.Tests.Models.Make;

namespace CivilDynamoTools.QA.Core.Tests.Models;

public class DisplayedValueTests
{
    [Fact]
    public void Trailing_zeros_are_evidence_and_the_number_is_still_equal()
    {
        var coarse = new DisplayedValue(225.0m, 1, LengthUnit.Feet, "225.0'");
        var fine = new DisplayedValue(225.00m, 2, LengthUnit.Feet, "225.00'");

        Assert.Equal(coarse.Value, fine.Value);
        Assert.NotEqual(coarse, fine);
        Assert.Equal((1, 2), (coarse.DecimalPlaces, fine.DecimalPlaces));
    }

    [Fact]
    public void Values_stay_exact_where_a_double_would_not()
    {
        // Added as doubles, 0.1 and 0.2 do not give 0.3.
        Assert.Equal(0.3m, Feet(0.1m, 1).Value + Feet(0.2m, 1).Value);

        // 17 digits. A double cannot tell this from its neighbor.
        Assert.Equal(999_999_999.12345678m, Feet(999_999_999.12345678m, 8).Value);
    }

    [Theory]
    [InlineData("60.005", 2)]
    [InlineData("60.01", 1)]
    [InlineData("60.5", 0)]
    public void Extra_digits_are_rejected_not_rounded(string value, int decimalPlaces) =>
        Assert.Throws<ArgumentException>(
            () => Feet(decimal.Parse(value, CultureInfo.InvariantCulture), decimalPlaces));

    [Fact]
    public void Out_of_range_input_is_rejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Feet(-0.01m));
        Assert.Throws<ArgumentOutOfRangeException>(() => Feet(1_000_000_000.01m));
        Assert.Throws<ArgumentOutOfRangeException>(() => Feet(1m, -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => Feet(1m, 9));
        Assert.Throws<ArgumentOutOfRangeException>(() => new DisplayedValue(1m, 2, default, "1.00"));
        Assert.Throws<ArgumentOutOfRangeException>(() => new DisplayedValue(1m, 2, LengthUnit.Feet, "1.00", (TextOrigin)99));
        Assert.Throws<ArgumentException>(() => new DisplayedValue(1m, 2, LengthUnit.Feet, " "));
    }

    [Fact]
    public void A_displayed_zero_is_possible() => Assert.Equal(0m, Feet(0.00m).Value);

    [Fact]
    public void Original_text_and_origin_are_kept_unchanged()
    {
        var value = new DisplayedValue(60.01m, 2, LengthUnit.Feet, "  60.01' (M) ", TextOrigin.Typed);

        Assert.Equal("  60.01' (M) ", value.OriginalText);
        Assert.Equal(TextOrigin.Typed, value.Origin);
    }

    [Fact]
    public void Marked_and_inferred_measured_values_differ_and_one_must_be_chosen()
    {
        Assert.NotEqual(
            new MeasuredValue(Feet(100m), MeasuredMarking.Marked),
            new MeasuredValue(Feet(100m), MeasuredMarking.Inferred));
        Assert.Throws<ArgumentOutOfRangeException>(() => new MeasuredValue(Feet(100m), default));
    }

    [Fact]
    public void No_public_member_turns_binary_geometry_into_a_displayed_value()
    {
        var members = new[] { typeof(DisplayedValue), typeof(MeasuredValue), typeof(Dimension) }
            .SelectMany(type => type.GetMembers(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static))
            .OfType<MethodBase>();

        Assert.DoesNotContain(members.SelectMany(m => m.GetParameters()),
            p => p.ParameterType == typeof(double) || p.ParameterType == typeof(float));
    }

    [Fact]
    public void Diagnostic_text_ignores_regional_settings()
    {
        var previous = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("de-DE");
            Assert.StartsWith("225.0 ", Feet(225m, 1).ToString());
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }
}
