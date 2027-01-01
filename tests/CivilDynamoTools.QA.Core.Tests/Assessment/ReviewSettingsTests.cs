using CivilDynamoTools.QA.Core.Assessment;
using CivilDynamoTools.QA.Core.Lines;
using CivilDynamoTools.QA.Core.Results;
using CivilDynamoTools.QA.Core.Tests.Discovery;
using CivilDynamoTools.QA.Core.Tests.Reference;
using CivilDynamoTools.QA.Core.Tests.ReferenceCases;
using static CivilDynamoTools.QA.Core.Tests.ReferenceCases.Notation;

namespace CivilDynamoTools.QA.Core.Tests.Assessment;

/// <summary>When two points count as suspiciously close.</summary>
public class ReviewSettingsTests
{
    /// <summary>A line whose second and third point are this far apart. The stations do not start at 0.</summary>
    private static DimensionedLine WithGap(double gap, LengthUnit unit = LengthUnit.Feet) => new TestLine([.. At(100, 150, 150 + gap, 210)],
        [.. new[] { A(0, 1, "50.00"), A(1, 3, "60.00"), B(0, 3, "110.00") }.Select(l => l with { Unit = unit })]).ToLine();

    private static bool IsClose(DimensionedLine line, double? distance = null)
    {
        var review = distance is { } own ? LineReviewer.Review(line, new ReviewSettings(own)) : LineReviewer.Review(line);
        var isReported = review.Assessment.Reservations.Contains(LineReservation.ClosePoints);
        Assert.Equal(isReported ? [new PointPair(line.Points[1].Id, line.Points[2].Id)] : [], review.Assessment.ClosePoints.ToList());
        return isReported;
    }

    [Fact]
    public void The_default_is_five_hundredths()
    {
        Assert.Equal(0.05, ReviewSettings.Default.ClosePointDistance);
        Assert.Equal(0.05, new ReviewSettings().ClosePointDistance);
        Assert.True(IsClose(WithGap(0.049)));
        Assert.False(IsClose(WithGap(0.051)));
    }

    [Fact]
    public void Another_distance_takes_the_place_of_the_default()
    {
        Assert.True(IsClose(WithGap(0.2), 0.25));
        Assert.False(IsClose(WithGap(0.3), 0.25));
        // Smaller than the default.
        Assert.False(IsClose(WithGap(0.02), 0.01));
    }

    [Fact]
    public void Points_exactly_at_the_distance_are_close()
    {
        // 0.25 is exact as a double, also as the difference of these stations. 0.05 is not.
        Assert.True(IsClose(WithGap(0.25), 0.25));
        Assert.False(IsClose(WithGap(0.25), Math.BitDecrement(0.25)));
        Assert.True(IsClose(WithGap(0.25).Reversed(), 0.25));
    }

    [Fact]
    public void With_a_distance_of_zero_only_points_at_the_same_station_are_close()
    {
        Assert.True(IsClose(WithGap(0), 0));
        Assert.False(IsClose(WithGap(0.001), 0));
    }

    [Theory]
    [InlineData(-0.01)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(double.NegativeInfinity)]
    public void A_distance_that_makes_no_sense_is_refused(double distance) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new ReviewSettings(distance));

    [Fact]
    public void Missing_settings_are_refused() => Assert.Throws<ArgumentNullException>(() => LineReviewer.Review(WithGap(1), (ReviewSettings)null!));

    /// <summary>The distance is in the unit of the stations. What the labels show has no effect on it.</summary>
    [Fact]
    public void The_unit_of_the_labels_does_not_matter()
    {
        foreach (var unit in new[] { LengthUnit.Feet, LengthUnit.Meters })
        {
            Assert.True(IsClose(WithGap(0.049, unit)));
            Assert.False(IsClose(WithGap(0.051, unit)));
            Assert.True(IsClose(WithGap(0.25, unit), 0.25));
        }
    }

    [Fact]
    public void It_adds_a_reservation_and_changes_nothing_else()
    {
        var line = new TestLine([.. At(0, 50, 50.2, 110)], [A(0, 1, "50.00"), A(1, 3, "60.00"), B(0, 3, "110.05")]).ToLine();
        var (without, with) = (LineReviewer.Review(line), LineReviewer.Review(line, new ReviewSettings(0.25)));

        Assert.Equal([LineReservation.ClosePoints], with.Assessment.Reservations.Except(without.Assessment.Reservations));
        Assert.Equal(without.Assessment.Coverage, with.Assessment.Coverage);
        Assert.Equal(Findings.Exact(Assert.Single(without.Issues).Comparisons), Findings.Exact(Assert.Single(with.Issues).Comparisons));
        Assert.Equal(without.Issues[0].SuggestedReviewLocations.ToList(), with.Issues[0].SuggestedReviewLocations.ToList());
    }
}
