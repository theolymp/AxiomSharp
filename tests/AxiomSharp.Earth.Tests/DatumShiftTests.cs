namespace AxiomSharp.Earth.Tests;

public class DatumShiftTests
{
    // two datums and parameters made up for the tests
    private static readonly Datum Old = new("old test datum", Ellipsoid.Bessel1841);
    private static readonly HelmertParameters Parameters = new(520.25m, -80.5m, 400, 0.3m.ArcSeconds(), 0.11m.ArcSeconds(),
        -2.2m.ArcSeconds(), 5.4m.PartsPerMillion());

    private static readonly HelmertShift Shift =
        new(Old, Datum.Wgs84, Parameters, RotationConvention.PositionVector, 2.Meters());

    private static double D(Expression value) => value.Evaluate(40).ToDouble();

    private static double ArcSec(decimal seconds) => (double)seconds * Math.PI / 648_000;

    // the formula written out in doubles
    [Fact]
    public void ForwardFollowsTheFormula()
    {
        var (x, y, z) = (3_900_000.0, 900_000.0, 4_900_000.0);
        var (rx, ry, rz, m) = (ArcSec(0.3m), ArcSec(0.11m), ArcSec(-2.2m), 1 + 5.4e-6);
        var result = new GeocentricSystem(Old).At(3_900_000, 900_000, 4_900_000).To(GeocentricSystem.Wgs84, 6, Shift).Position;
        Assert.Equal(520.25 + (m * (x - (rz * y) + (ry * z))), D(result.X.Value), 1e-5 + 0.5);
        Assert.Equal(-80.5 + (m * ((rz * x) + y - (rx * z))), D(result.Y.Value), 1e-5 + 0.5);
        Assert.Equal(400 + (m * ((rx * y) - (ry * x) + z)), D(result.Z.Value), 1e-5 + 0.5);
        Assert.Equal(2, D(result.Accuracy!.Value));

        // with an accuracy of 2 m no decimal of a metre is shown
        Assert.True(D(result.X.Value) == Math.Round(D(result.X.Value)));
    }

    // the way back is the inverse: the start comes back to the digits computed, not only to the size of r squared
    [Fact]
    public void TheInverseIsTheTrueInverse()
    {
        var large = new HelmertShift(Old, Datum.Wgs84,
            new HelmertParameters(100, 200, 300, new Rational(1, 100), new Rational(1, 200), new Rational(-1, 300), new Rational(1, 1000)),
            RotationConvention.CoordinateFrame, new Rational(1, 1_000_000_000));
        var start = new GeocentricSystem(Old).At(3_900_000, 900_000, 4_900_000);
        var back = start.To(GeocentricSystem.Wgs84, 12, large).Position.To(new GeocentricSystem(Old), 12, large).Position;
        Assert.Equal(3_900_000, D(back.X.Value), 1e-8);
        Assert.Equal(900_000, D(back.Y.Value), 1e-8);
        Assert.Equal(4_900_000, D(back.Z.Value), 1e-8);
    }

    // a shift stated as exact to a nanometre shows enough decimals to see that the way back is the start
    [Fact]
    public void RoundTripsAtTenThousandPoints()
    {
        var sharp = new HelmertShift(Old, Datum.Wgs84, Parameters, RotationConvention.PositionVector, new Rational(1, 1_000_000_000));
        Assert.InRange(ReferenceSystemTests.RoundTrip(ReferenceSystemTests.Points(10_000, 2), new GeographicSystem(Old),
            p => p.To(GeographicSystem.Wgs84, 10, sharp).Position, sharp), 0, 1e-6);
    }

    // the coordinate frame convention is the position vector one with the signs of the rotations turned
    [Fact]
    public void ConventionsDifferInTheSignsOnly()
    {
        var turned = new HelmertShift(Old, Datum.Wgs84,
            new HelmertParameters(520.25m, -80.5m, 400, -0.3m.ArcSeconds(), -0.11m.ArcSeconds(), 2.2m.ArcSeconds(), 5.4m.PartsPerMillion()),
            RotationConvention.CoordinateFrame, 2.Meters());
        var start = new GeographicSystem(Old).At(48.Degrees(), 11.Degrees(), 100);
        Assert.Equal(start.To(GeographicSystem.Wgs84, 4, Shift).Position.Point, start.To(GeographicSystem.Wgs84, 4, turned).Position.Point);
    }

    [Fact]
    public void AreasChainsAndEpochs()
    {
        var area = new AreaOfUse(47.Degrees(), 55.Degrees(), 5.Degrees(), 15.Degrees());
        var local = HelmertShift.Translation(Old, Datum.Etrs89, 1, 2, 3, new Rational(1, 10), area);
        var wide = HelmertShift.Translation(Datum.Etrs89, Datum.Wgs84, 0, 0, 0, 1);
        var inside = new GeographicSystem(Old).At(48.Degrees(), 11.Degrees()).To(GeographicSystem.Wgs84, 6, wide, local);
        Assert.Equal(ConversionStatus.Converted, inside.Status);
        Assert.Equal(1.1, D(inside.Position.Accuracy!.Value), 1e-12);
        Assert.Equal(2, inside.Position.Shifts.Count);
        var outside = new GeographicSystem(Old).At(40.Degrees(), 11.Degrees()).To(GeographicSystem.Wgs84, 6, wide, local);
        Assert.Equal(ConversionStatus.OutsideAreaOfUse, outside.Status);
        Assert.True(outside.Position.IsOutsideAreaOfUse);
        Assert.Null(outside.Position.Accuracy);

        // rates: after 10 years the translation has grown by ten times the yearly one
        var moving = new TimeDependentHelmert(Datum.Etrs89, Datum.Wgs84, new HelmertParameters(1, 2, 3),
            new HelmertParameters(new Rational(1, 100), 0, 0, scale: new Rational(1, 1_000_000_000)), new Epoch(2000),
            RotationConvention.PositionVector, 1);
        var later = moving.At(new Epoch(2010));
        Assert.Equal(1.1, D(later.Parameters.Tx.Value), 1e-12);
        Assert.Equal(new Rational(1, 100_000_000), later.Parameters.Scale.Value);
        Assert.Throws<ArgumentOutOfRangeException>(() => new Epoch(0));
    }

    [Fact]
    public void FittingGivesBackKnownParameters()
    {
        var exact = new HelmertShift(Old, Datum.Wgs84, Parameters, RotationConvention.CoordinateFrame, new Rational(1, 1_000_000_000));
        var source = new GeocentricSystem(Old);
        var pairs = new[] { (48, 11), (53, 10), (51, 7), (50, 14), (52, 13) }
            .Select(p => new GeographicSystem(Old).At(p.Item1.Degrees(), p.Item2.Degrees(), 50).To(source, 20).Position)
            .Select(p => new CommonPoint(p, p.To(GeocentricSystem.Wgs84, 20, exact).Position))
            .ToList();
        var fit = HelmertFit.SevenParameters(pairs, RotationConvention.CoordinateFrame);
        Assert.Equal(520.25, D(fit.Parameters.Tx.Value), 1e-5);
        Assert.Equal(-80.5, D(fit.Parameters.Ty.Value), 1e-5);
        Assert.Equal(400, D(fit.Parameters.Tz.Value), 1e-5);
        Assert.Equal(ArcSec(0.3m), D(fit.Parameters.Rx.Value), 1e-12);
        Assert.Equal(ArcSec(-2.2m), D(fit.Parameters.Rz.Value), 1e-12);
        Assert.Equal(5.4e-6, fit.Parameters.Scale.Value.ToDouble(), 1e-12);
        Assert.Equal(8, fit.Redundancy);
        Assert.InRange(D(fit.RootMeanSquare.Value), 0, 1e-6);
        Assert.NotNull(fit.Shift(1.Meters()));

        // a translation cannot explain rotations and scale: the residuals say so and a finer accuracy is refused
        var three = HelmertFit.Translation(pairs);
        Assert.True(D(three.RootMeanSquare.Value) > 1);
        Assert.Throws<ArgumentOutOfRangeException>(() => three.Shift(1.Meters()));
    }

    [Fact]
    public void MisuseIsRefused()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new HelmertShift(Old, Datum.Wgs84, Parameters, default, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => HelmertShift.Translation(Old, Datum.Wgs84, 1, 2, 3, 0));
        Assert.Throws<ArgumentException>(() => HelmertShift.Translation(Old, Old, 1, 2, 3, 1));
        var on = new GeographicSystem(Old);
        var line = Enumerable.Range(1, 3).Select(i => new CommonPoint(on.At(0, 0, 1000 * i), GeographicSystem.Wgs84.At(0, 0, 1000 * i))).ToList();
        Assert.Contains("one line", Assert.Throws<ArgumentException>(
            () => HelmertFit.SevenParameters(line, RotationConvention.PositionVector)).Message, StringComparison.Ordinal);
        Assert.Throws<ArgumentException>(() => HelmertFit.SevenParameters(line[..2], RotationConvention.PositionVector));
    }

    [Fact]
    public void TheShippedShiftFromDhdnAgreesWithProj()
    {
        // PROJ 9.8.1 (pyproj 3.8.0): inverse tmerc on Bessel 1841 (lon_0 = 9, x_0 = 3500000), cart, the position-vector Helmert
        // step of EPSG 1776 and inverse cart on GRS 1980: E 3500000 N 5400000 in zone 3 is 48.7375392565 N 8.9989708200 E
        var grid = ProjectedSystem.GaussKrueger(3);
        var etrs = new GeographicSystem(Datum.Etrs89);
        var start = grid.At(easting: 3_500_000, northing: 5_400_000);

        var there = start.To(etrs, 12, HelmertShift.DhdnToEtrs89);
        var position = there.Position.Point!;

        // 3 m accuracy leaves whole metres, which is five decimals of a degree and rather more of a radian
        Assert.Equal(48.7375392565, position.Latitude.Value.Evaluate(20).ToDouble() * 180 / Math.PI, 5e-5);
        Assert.Equal(8.9989708200, position.Longitude.Value.Evaluate(20).ToDouble() * 180 / Math.PI, 5e-5);
        Assert.Equal(3.0, there.Position.Accuracy!.Value.Evaluate(20).ToDouble(), 1e-12);

        var back = there.Position.To(grid, 12, HelmertShift.DhdnToEtrs89).Position;
        Assert.Equal(3_500_000, back.Easting.Value.Evaluate(20).ToDouble(), 3.0);
        Assert.Equal(5_400_000, back.Northing.Value.Evaluate(20).ToDouble(), 3.0);
    }
}
