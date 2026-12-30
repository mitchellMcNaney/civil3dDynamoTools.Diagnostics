using CivilDynamoTools.Diagnostics.Probe;

namespace CivilDynamoTools.Diagnostics.Geometry.Tests.Probe;

public class NumberFitTests
{
    private static NumberFitResult Fit(string number, int? ratioPiece, params double[] lengths)
        => NumberFit.Compare(Assert.Single(NumberFit.FindDistances(number)), lengths, ratioPiece);

    [Theory]
    [InlineData("125.00'", "125.00")]
    [InlineData("1,250.50'", "1250.50")]
    [InlineData("125'", "125")]
    [InlineData(".50'", "0.50")]
    [InlineData("N 12°34'56\" E 125.00'", "125.00")]
    [InlineData("N12%%d34'56.7\"E 125.00", "125.00")]
    [InlineData("S 5° W 60.00'", "60.00")]
    [InlineData("125.03' (M)\n125.00' (P)", "125.03;125.00")]
    [InlineData("N12-34-56.5E 80.00", "80.00")]
    [InlineData("L1", "")]
    [InlineData("LOT 12", "")]
    [InlineData("12°34'56\"", "")]
    [InlineData("", "")]
    public void Finds_distances_but_not_angles_or_tags(string text, string expected)
        => Assert.Equal(expected, string.Join(";", NumberFit.FindDistances(text).Select(n => n.Value.ToString(System.Globalization.CultureInfo.InvariantCulture))));

    [Fact]
    public void Displayed_precision_is_kept()
        => Assert.Equal(new[] { 2, 1, 0 }, NumberFit.FindDistances("50.00 60.0 70'").Select(n => n.Decimals));

    // Worked by hand: 75.006 shows as 75.01.
    [Theory]
    [InlineData("75.01", 75.006, nameof(FitKind.OnlyPiece))]
    [InlineData("75.00", 75.006, nameof(FitKind.OneUnitOff))]
    [InlineData("57.00", 75.006, nameof(FitKind.NoMatch))]
    public void Single_piece_is_compared_at_the_displayed_precision(string text, double length, string expected)
        => Assert.Equal(expected, Fit(text, 0, length).Kind.ToString());

    // 6.065 lies exactly between 6.06 and 6.07, so either is a correct rounding.
    [Theory]
    [InlineData("6.06")]
    [InlineData("6.07")]
    public void Either_side_of_an_exact_midpoint_fits(string text) => Assert.Equal(FitKind.OnlyPiece, Fit(text, 0, 6.065).Kind);

    [Theory]
    [InlineData("50.00", 0, nameof(FitKind.RatioPiece))]
    [InlineData("50.00", 1, nameof(FitKind.OtherPiece))]
    [InlineData("75.00", 1, nameof(FitKind.RatioPiece))]
    [InlineData("155.00", 0, nameof(FitKind.WholeSegment))]
    [InlineData("125.00", 0, nameof(FitKind.RunOfPieces))]
    [InlineData("105.00", 0, nameof(FitKind.RunOfPieces))]   // pieces 1 and 2: 75 + 30
    [InlineData("80.00", 0, nameof(FitKind.NoMatch))]        // pieces 0 and 2 are not adjacent
    public void Several_pieces_are_told_apart(string text, int ratioPiece, string expected)
        => Assert.Equal(expected, Fit(text, ratioPiece, 50, 75, 30).Kind.ToString());

    [Fact]
    public void Ambiguous_matches_are_listed()
    {
        NumberFitResult fit = Fit("50.00", 1, 50, 50);

        Assert.Equal(FitKind.RatioPiece, fit.Kind);
        Assert.Contains("also piece 0", fit.Explanation);
    }

    [Fact]
    public void No_geometry_is_reported_rather_than_guessed() => Assert.Equal(FitKind.NoGeometry, Fit("50.00", null).Kind);
}
