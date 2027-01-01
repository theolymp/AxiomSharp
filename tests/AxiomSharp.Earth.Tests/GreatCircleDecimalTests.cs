using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Earth;
using AxiomSharp.Units;
using Xunit;

namespace AxiomSharp.Earth.Tests;

public class GreatCircleDecimalTests
{
    private static GreatCircle Arc(int longitude) =>
        Ellipsoid.Sphere(6371000.Meters()).GreatCircle(new(48.Degrees(), 11.Degrees()), new(35.Degrees(), longitude.Degrees()));

    [Fact]
    public void Decimal_waypoints_agree_with_the_exact_ones()
    {
        var arc = Arc(139);
        var tolerance = new Rational(1, 100_000_000);
        foreach (int i in new[] { 0, 1, 3, 4 })
        {
            var exact = arc.Waypoint(new Rational(i, 4));
            var rounded = arc.Waypoint(new Rational(i, 4), 10);

            Assert.True(Rational.Abs(exact.Latitude.Value.Evaluate(20) - rounded.Latitude.Value.Evaluate(20)) < tolerance);
            Assert.True(Rational.Abs(exact.Longitude.Value.Evaluate(20) - rounded.Longitude.Value.Evaluate(20)) < tolerance);
        }
    }

    [Fact]
    public void Coinciding_ends_give_the_start_and_antipodes_have_no_waypoint()
    {
        var sphere = Ellipsoid.Sphere(6371000.Meters());
        var start = new GeodeticPoint(48.Degrees(), 11.Degrees());

        Assert.Equal(start, sphere.GreatCircle(start, start).Waypoint(new Rational(1, 2), 6));
        Assert.Throws<InvalidOperationException>(
            () => sphere.GreatCircle(start, new(-48.Degrees(), -169.Degrees())).Waypoint(new Rational(1, 2), 6));
    }

    [Fact]
    public void An_arc_stays_equal_to_itself_after_it_has_been_solved()
    {
        var solved = Arc(139);
        _ = solved.Waypoint(new Rational(1, 2), 6);

        Assert.Equal(Arc(139), solved);
    }
}
