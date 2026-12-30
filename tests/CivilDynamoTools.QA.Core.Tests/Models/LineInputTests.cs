using CivilDynamoTools.QA.Core.Lines;
using static CivilDynamoTools.QA.Core.Tests.Models.Make;

namespace CivilDynamoTools.QA.Core.Tests.Models;

/// <summary>Points, extents, anchors and sources.</summary>
public class LineInputTests
{
    [Theory]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(double.NegativeInfinity)]
    [InlineData(1_000_000_001)]
    [InlineData(-1_000_000_001)]
    public void Stations_must_be_finite_and_in_range(double station) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => At(0, station));

    [Fact]
    public void Identities_are_compared_exactly()
    {
        Assert.Equal(new PointId("P1"), new PointId("P1"));
        Assert.NotEqual(new PointId("P1"), new PointId("p1"));
        Assert.Throws<ArgumentException>(() => new PointId(""));
        Assert.Throws<ArgumentException>(() => new SourceId("EXAMPLE-DRAWING", "", "Distance"));
    }

    [Fact]
    public void A_handle_does_not_identify_a_label_by_itself()
    {
        var label = new SourceId("EXAMPLE-1", "2F", "Distance");

        Assert.NotEqual(label, new SourceId("EXAMPLE-2", "2F", "Distance"));
        Assert.NotEqual(label, new SourceId("EXAMPLE-1", "2F", "Second distance"));
        Assert.Equal(label, new SourceId("EXAMPLE-1", "2F", "Distance"));
    }

    [Fact]
    public void An_extent_has_no_direction()
    {
        Assert.Equal(Between(0, 3), Between(3, 0));
        Assert.Throws<ArgumentException>(() => Between(1, 1));
    }

    [Fact]
    public void Established_assumed_and_unknown_extents_stay_apart_and_say_why()
    {
        var established = Extent.Established(P(0), P(1), "Same reason");
        var assumed = Extent.Assumed(P(0), P(1), "Same reason");
        var unknown = Extent.Unknown("The label spans several pieces");

        Assert.NotEqual(established, assumed);
        Assert.True(established.IsEstablished);
        Assert.False(assumed.IsEstablished);
        Assert.Equal("The label spans several pieces", unknown.Reason);
        Assert.Throws<ArgumentException>(() => Extent.Established(P(0), P(1), ""));
        Assert.Throws<ArgumentException>(() => Extent.Assumed(P(0), P(1), ""));
        Assert.Throws<ArgumentException>(() => Extent.Unknown(""));
    }

    [Fact]
    public void An_anchor_on_one_piece_does_not_change_or_supply_the_extent()
    {
        // The real situation behind this: a label attached to one lot line that shows the whole block.
        var spanning = new Dimension(
            Source("1"), Between(0, 3), LineSide.B, Measured(185.01m), anchor: new Anchor(P(1), P(2)));
        var unclear = new Dimension(
            Source("2"), Extent.Unknown("Not shown"), LineSide.B, Measured(60.01m), anchor: new Anchor(P(1), P(2)));

        Assert.Equal(new PointPair(P(0), P(3)), Assert.IsType<SpanExtent>(spanning.Extent).Ends);
        Assert.IsType<UnknownExtent>(unclear.Extent);
        Assert.Equal(new PointPair(P(1), P(2)), unclear.Anchor?.Piece);
    }

    [Fact]
    public void A_platted_value_stays_context_and_never_becomes_measured()
    {
        var both = new Dimension(Source("1"), Between(0, 1), LineSide.A,
            new MeasuredValue(Feet(225.00m), MeasuredMarking.Marked), platted: Feet(225.01m));
        var plattedOnly = new Dimension(Source("2"), Between(0, 1), LineSide.A, measured: null, platted: Feet(225.01m));

        Assert.Equal(225.00m, both.Measured?.Displayed.Value);
        Assert.Equal(225.01m, both.Platted?.Value);
        Assert.Null(plattedOnly.Measured);
    }

    [Fact]
    public void A_dimension_needs_a_value_and_all_required_parts()
    {
        Assert.Throws<ArgumentException>(() => new Dimension(Source("1"), Between(0, 1), LineSide.A, measured: null));
        Assert.Throws<ArgumentNullException>(() => new Dimension(null!, Between(0, 1), LineSide.A, Measured(50m)));
        Assert.Throws<ArgumentNullException>(() => new Dimension(Source("1"), null!, LineSide.A, Measured(50m)));
        Assert.Throws<ArgumentOutOfRangeException>(() => new Dimension(Source("1"), Between(0, 1), (LineSide)9, Measured(50m)));
        Assert.Throws<ArgumentOutOfRangeException>(() => new UnusableAnnotation(Source("1"), default));
    }
}
