using CivilDynamoTools.QA.Core.Lines;
using static CivilDynamoTools.QA.Core.Tests.Models.Make;

namespace CivilDynamoTools.QA.Core.Tests.Models;

public class DimensionedLineTests
{
    // Mistakes by the calling code are rejected.

    [Fact]
    public void Malformed_points_are_rejected()
    {
        static DimensionedLine With(params LinePoint[] points) => DimensionedLine.Create("L", points, []);

        Assert.Throws<ArgumentException>(() => With(At(0, 0)));
        Assert.Throws<ArgumentException>(() => With(At(0, 0), At(1, 50), At(0, 100)));
        Assert.Throws<ArgumentException>(() => With(At(0, 0), At(1, 50), At(2, 49.999)));
        Assert.Throws<ArgumentException>(() => With(At(0, 0), null!));
        Assert.Throws<ArgumentNullException>(() => DimensionedLine.Create("L", null!, []));
        Assert.Throws<ArgumentNullException>(() => DimensionedLine.Create("L", Points, null!));
        Assert.Throws<ArgumentException>(() => DimensionedLine.Create(" ", Points, []));
    }

    [Fact]
    public void An_extent_or_anchor_on_a_missing_point_is_rejected()
    {
        Assert.Throws<ArgumentException>(() => Line(Label("1", 0, 9, 50m)));
        Assert.Throws<ArgumentException>(() => Line(new Dimension(
            Source("1"), Between(0, 1), LineSide.A, Measured(50m), anchor: new Anchor(P(0), P(9)))));
    }

    [Fact]
    public void A_source_cannot_be_both_usable_and_unusable() =>
        Assert.Throws<ArgumentException>(() => DimensionedLine.Create(
            "L", Points, [Label("1", 0, 1, 50m)], [new(Source("1"), UnusableReason.TextNotUnderstood)]));

    // Defects in the drawing are kept.

    [Fact]
    public void Contradicting_labels_are_both_kept()
    {
        var line = Line(Label("1", 1, 2, 60.01m), Label("2", 1, 2, 60.02m));

        Assert.Equal([60.01m, 60.02m], line.Dimensions.Select(d => d.Measured!.Displayed.Value));
        Assert.Empty(line.ConflictingRecords);
    }

    [Fact]
    public void Imperfect_labels_do_not_cost_the_whole_line()
    {
        var meters = new MeasuredValue(new DisplayedValue(15.24m, 2, LengthUnit.Meters, "15.24 m"), MeasuredMarking.Inferred);
        var line = DimensionedLine.Create("L", Points,
        [
            Label("1", 0, 1, 50m),
            new(Source("2"), Between(0, 1), LineSide.B, meters),
            new(Source("3"), Extent.Unknown("Spans several pieces"), LineSide.A, Measured(60.01m)),
            new(Source("4"), Between(2, 3), LineSide.A, measured: null, platted: Feet(75.02m)),
        ],
        [new(Source("5"), UnusableReason.TextNotUnderstood, "SEE NOTE 3")]);

        Assert.Equal(4, line.Dimensions.Length);
        Assert.Equal("SEE NOTE 3", Assert.Single(line.UnusableAnnotations).OriginalText);
    }

    [Theory]
    [InlineData(110.01)]
    [InlineData(110.0000001)]
    [InlineData(110.0)]
    public void Points_that_are_close_or_coincide_are_never_merged(double station)
    {
        var line = DimensionedLine.Create("L", [At(0, 0), At(1, 110), At(2, station), At(3, 225)],
            [Label("1", 0, 1, 110m), Label("2", 0, 2, 110m)]);

        Assert.Equal(4, line.Points.Length);
        Assert.NotEqual(line.Dimensions[0].Extent, line.Dimensions[1].Extent);
    }

    [Fact]
    public void A_short_segment_is_kept_but_an_extent_without_length_is_rejected()
    {
        LinePoint[] close = [At(0, 0), At(1, 0.003)];
        LinePoint[] same = [At(0, 0), At(1, 0)];

        Assert.Single(DimensionedLine.Create("L", close, [Label("1", 0, 1, 0.00m)]).Dimensions);
        Assert.Throws<ArgumentException>(() => DimensionedLine.Create("L", same, [Label("1", 0, 1, 0.00m)]));
    }

    // Repeated records.

    [Fact]
    public void A_source_supplied_twice_is_one_label()
    {
        // The second record names the extent from the other end, which changes nothing.
        var line = Line(Label("1", 1, 2, 60.01m), Label("1", 2, 1, 60.01m));

        Assert.Single(line.Dimensions);
        AssertSameItems([Source("1")], line.RepeatedSources);
    }

    [Fact]
    public void Equal_labels_with_different_sources_are_two_labels()
    {
        var line = Line(Label("1", 1, 2, 60.01m), Label("2", 1, 2, 60.01m));

        Assert.Equal(2, line.Dimensions.Length);
        Assert.Empty(line.RepeatedSources);
    }

    [Fact]
    public void Conflicting_records_of_one_source_are_set_aside_whatever_their_order()
    {
        Dimension[] records = [Label("1", 1, 2, 60.01m), Label("2", 0, 1, 50m), Label("1", 1, 2, 60.10m), Label("1", 1, 2, 60.01m)];
        var line = Line(records);
        var shuffled = Line([.. records.Reverse()]);

        Assert.Equal([Source("2")], line.Dimensions.Select(d => d.Source));
        Assert.Empty(line.RepeatedSources);
        var conflict = Assert.Single(line.ConflictingRecords);
        Assert.Equal([60.01m, 60.10m], conflict.Versions.Select(v => v.Measured!.Displayed.Value));
        AssertSameItems(conflict.Versions, Assert.Single(shuffled.ConflictingRecords).Versions);
    }

    [Fact]
    public void The_same_text_at_different_precision_is_a_conflict_within_one_source()
    {
        var line = Line(
            new Dimension(Source("1"), Between(0, 1), LineSide.A, Measured(50.0m, 1)),
            new Dimension(Source("1"), Between(0, 1), LineSide.A, Measured(50.00m, 2)));

        Assert.Empty(line.Dimensions);
        Assert.Single(line.ConflictingRecords);
    }

    // Order, direction and coordinates.

    [Fact]
    public void Input_order_of_labels_has_no_effect()
    {
        Dimension[] labels = [Label("3", 0, 1, 50m), Label("1", 1, 2, 60.01m), Label("2", 0, 2, 110.01m, LineSide.B)];

        AssertSameItems(Line(labels).Dimensions, Line([.. labels.Reverse()]).Dimensions);
        Assert.Equal(["1", "2", "3"], Line(labels).Dimensions.Select(d => d.Source.ObjectId));
    }

    [Fact]
    public void Reversing_changes_only_the_direction()
    {
        var line = Line(Label("1", 0, 1, 50m), Label("2", 0, 3, 185.01m, LineSide.B));
        var reversed = line.Reversed();

        Assert.Equal(["P3", "P2", "P1", "P0"], reversed.Points.Select(p => p.Id.Value));
        Assert.Equal((0, 3), (reversed.PositionOf(P(3)), reversed.PositionOf(P(0))));
        AssertSameItems(line.Dimensions, reversed.Dimensions);
        AssertSameItems(line.Points, reversed.Reversed().Points);
    }

    [Fact]
    public void Large_coordinates_keep_the_order_of_close_points()
    {
        const double offset = 6_543_210.987;
        var line = DimensionedLine.Create("L", [At(0, offset), At(1, offset + 0.001), At(2, offset + 110.006)],
            [Label("1", 0, 1, 0.00m), Label("2", 1, 2, 110.01m)]);

        Assert.Equal([0, 1, 2], new[] { P(0), P(1), P(2) }.Select(line.PositionOf));
        Assert.Equal(110.01m, line.Dimensions[1].Measured?.Displayed.Value);
    }

    [Fact]
    public void Changing_the_callers_collections_afterwards_has_no_effect()
    {
        var points = Points.ToList();
        var labels = new List<Dimension> { Label("1", 0, 1, 50m) };
        var line = DimensionedLine.Create("L", points, labels);

        points.Clear();
        labels[0] = Label("9", 0, 1, 99m);
        labels.Add(Label("2", 1, 2, 60.01m));

        Assert.Equal(4, line.Points.Length);
        Assert.Equal(50m, Assert.Single(line.Dimensions).Measured?.Displayed.Value);
    }
}
