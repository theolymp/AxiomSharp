namespace AxiomSharp.Earth.Tests;

public class ProjectionTests
{
    private static readonly Ellipsoid Wgs = Ellipsoid.Wgs84;
    private static readonly Ellipsoid Sphere = Ellipsoid.Sphere(1);

    private static GeodeticPoint At(int latitude, int longitude) => new(
        Expression.Constant(new Rational(latitude, 180)) * Expression.Pi,
        Expression.Constant(new Rational(longitude, 180)) * Expression.Pi);

    private static double D(Expression value) => value.Evaluate(30).ToDouble();

    private static MapProjection Projection(string name) => name switch
    {
        "mercator" => new MercatorProjection(Sphere, At(0, 10).Longitude),
        "mercator-wgs" => new MercatorProjection(Wgs),
        "tm" => new TransverseMercatorProjection(Sphere),
        "tm-wgs" => new TransverseMercatorProjection(Wgs, At(0, 9).Longitude, new Rational(9996, 10000), 500_000),
        "lambert" => new LambertConformalConicProjection(Sphere, At(30, 0).Latitude, At(60, 0).Latitude),
        "lambert-wgs" => new LambertConformalConicProjection(Wgs, At(35, 0).Latitude, At(65, 0).Latitude, At(52, 0).Latitude, At(0, 10).Longitude),
        "lambert-south" => new LambertConformalConicProjection(Wgs, At(-40, 0).Latitude, At(-40, 0).Latitude),
        "albers" => new AlbersEqualAreaProjection(Sphere, At(20, 0).Latitude, At(50, 0).Latitude),
        "albers-wgs" => new AlbersEqualAreaProjection(Wgs, At(29, 0).Latitude, At(45, 0).Latitude, At(23, 0).Latitude, At(0, -96).Longitude),
        "albers-south" => new AlbersEqualAreaProjection(Wgs, At(-18, 0).Latitude, At(-36, 0).Latitude),
        "equal-area" => new AzimuthalProjection(Sphere, AzimuthalKind.EqualArea, At(40, 10)),
        "equidistant" => new AzimuthalProjection(Sphere, AzimuthalKind.Equidistant, At(40, 10)),
        "stereographic" => new AzimuthalProjection(Sphere, AzimuthalKind.Stereographic, At(40, 10)),
        "polar" => new AzimuthalProjection(Sphere, AzimuthalKind.Stereographic, At(90, 0)),
        "sinusoidal" => new SinusoidalProjection(Sphere),
        _ => throw new ArgumentException(name),
    };

    [Theory]
    [InlineData("mercator", 47, 33)]
    [InlineData("mercator", 0, -169)]
    [InlineData("mercator-wgs", -61, 179)]
    [InlineData("tm", 47, 33)]
    [InlineData("tm", 89, 150)]
    [InlineData("tm-wgs", 48, 11)]
    [InlineData("tm-wgs", -33, -20)]
    [InlineData("tm-wgs", 0, 30)]
    [InlineData("lambert", 47, 33)]
    [InlineData("lambert", -20, 179)]
    [InlineData("lambert-wgs", 48, 11)]
    [InlineData("lambert-south", -10, -100)]
    [InlineData("albers", 47, 33)]
    [InlineData("albers", -80, -179)]
    [InlineData("albers-wgs", 37, -100)]
    [InlineData("albers-south", -30, 25)]
    [InlineData("equal-area", -30, 140)]
    [InlineData("equidistant", -30, 140)]
    [InlineData("stereographic", -30, 140)]
    [InlineData("polar", 10, -75)]
    [InlineData("sinusoidal", -47, 133)]
    public void InverseUndoesForwardAndTheDistortionIsTheDerivative(string name, int latitude, int longitude)
    {
        var map = Projection(name);
        var point = At(latitude, longitude);
        var place = map.Forward(point, 30);
        var back = map.Inverse(place, 15);

        Assert.Equal(D(point.Latitude.Value), D(back.Latitude.Value), 1e-13);
        Assert.Equal(0, Math.IEEERemainder(D(point.Longitude.Value) - D(back.Longitude.Value), 2 * Math.PI), 1e-12);

        // difference quotients of the forward projection, divided by the radii of the ellipsoid
        var step = new Rational(1, 100_000_000);
        (double X, double Y) Difference(bool north)
        {
            GeodeticPoint Shift(Rational by) => new(
                point.Latitude.Value + Expression.Constant(north ? by : Rational.Zero),
                point.Longitude.Value + Expression.Constant(north ? Rational.Zero : by));
            var a = map.Forward(Shift(step), 30);
            var b = map.Forward(Shift(-step), 30);
            double Quotient(Expression plus, Expression minus) => ((plus.Evaluate(40) - minus.Evaluate(40)) / (2 * step)).ToDouble();
            return (Quotient(a.X.Value, b.X.Value), Quotient(a.Y.Value, b.Y.Value));
        }

        var meridian = D(map.Ellipsoid.MeridianRadius(point.Latitude).Value);
        var parallel = D(map.Ellipsoid.PrimeVerticalRadius(point.Latitude).Value) * Math.Cos(D(point.Latitude.Value));
        var (nx, ny) = Difference(true);
        var (ex, ey) = Difference(false);
        var h = Math.Sqrt(nx * nx + ny * ny) / meridian;
        var k = Math.Sqrt(ex * ex + ey * ey) / parallel;
        var area = Math.Abs(ex * ny - ey * nx) / (meridian * parallel);
        var distortion = map.Distortion(point, 20);

        Assert.Equal(h, distortion.MeridianScale.ToDouble(), 1e-7);
        Assert.Equal(k, distortion.ParallelScale.ToDouble(), 1e-7);
        Assert.Equal(area, distortion.ArealScale.ToDouble(), 1e-7);

        // Tissot: a^2 + b^2 = h^2 + k^2 and a b = areal scale
        var (major, minor) = (distortion.MajorScale.ToDouble(), distortion.MinorScale.ToDouble());
        Assert.Equal(h * h + k * k, major * major + minor * minor, 1e-6);
        Assert.Equal(area, major * minor, 1e-7);
        Assert.Equal(2 * Math.Asin((major - minor) / (major + minor)), D(distortion.AngularDeformation.Value), 1e-7);
        if (map.IsConformal)
        {
            Assert.Equal(h, k, 1e-7);
            Assert.Null(distortion.MajorAxisAzimuth);
        }
        else
        {
            // the scale in the direction of the major axis is the major semi-axis
            var azimuth = D(distortion.MajorAxisAzimuth!.Value);
            var (vx, vy) = (Math.Cos(azimuth) * nx / meridian + Math.Sin(azimuth) * ex / parallel,
                Math.Cos(azimuth) * ny / meridian + Math.Sin(azimuth) * ey / parallel);
            Assert.Equal(major, Math.Sqrt(vx * vx + vy * vy), 1e-6);
        }

        if (map.IsEqualArea)
        {
            Assert.Equal(1, area, 1e-7);
        }
    }

    [Fact]
    public void ConformalAndEqualAreaBySymbolicDerivativesOnTheSphere()
    {
        var phi = Var.New();
        var lambda = Var.New();
        var point = new GeodeticPoint(phi, lambda);
        foreach (var name in new[] { "mercator", "stereographic", "sinusoidal", "equal-area" })
        {
            var map = Projection(name);
            var place = map.Forward(point);
            Assert.True(place.IsExact);
            var (xp, yp) = (place.X.Value.Differentiate(phi), place.Y.Value.Differentiate(phi));
            var (xl, yl) = (place.X.Value.Differentiate(lambda), place.Y.Value.Differentiate(lambda));
            foreach (var (latitude, longitude) in new[] { (new Rational(1, 3), new Rational(7, 5)), (new Rational(-11, 10), new Rational(-2, 7)) })
            {
                double At(Expression e) => e.Evaluate(30, (phi.Name, latitude), (lambda.Name, longitude)).ToDouble();
                var cos = Math.Cos(latitude.ToDouble());
                if (map.IsConformal)
                {
                    // Cauchy-Riemann in latitude and longitude, for a map that keeps the orientation
                    Assert.Equal(At(yp) * cos, At(xl), 1e-12);
                    Assert.Equal(-At(xp) * cos, At(yl), 1e-12);
                }
                else
                {
                    Assert.Equal(cos, Math.Abs(At(xl) * At(yp) - At(yl) * At(xp)), 1e-12);
                }
            }
        }
    }

    [Fact]
    public void TransverseMercatorOnTheCentralMeridianIsTheMeridianArc()
    {
        var map = new TransverseMercatorProjection(Wgs);
        foreach (var latitude in new[] { 1, 45, 89, 90 })
        {
            var point = At(latitude, 0);
            var place = map.Forward(point, 25);
            var arc = Wgs.MeridianArc(point.Latitude, 25);
            Assert.True(Math.Abs((place.Y.Value.Evaluate(40) - arc.Value.Evaluate(40)).ToDouble()) < 1e-20);
            Assert.Equal(0, D(place.X.Value), 1e-20);
        }

        Assert.Equal(90 * Math.PI / 180, D(map.Inverse(map.Forward(At(90, 0), 25), 12).Latitude.Value), 1e-10);
    }

    [Fact]
    public void TransverseMercatorOnTheSphereIsMercatorTurned()
    {
        var place = new TransverseMercatorProjection(Sphere).Forward(At(47, 33), 25);
        var (phi, lambda) = (47 * Math.PI / 180, 33 * Math.PI / 180);
        Assert.Equal(Math.Atanh(Math.Cos(phi) * Math.Sin(lambda)), D(place.X.Value), 1e-14);
        Assert.Equal(Math.Atan2(Math.Tan(phi), Math.Cos(lambda)), D(place.Y.Value), 1e-14);
    }

    [Fact]
    public void ConicsAreTrueOnTheirStandardParallels()
    {
        foreach (var name in new[] { "lambert-wgs", "albers-wgs" })
        {
            var map = (ConicProjection)Projection(name);
            foreach (var parallel in new[] { map.FirstParallel, map.SecondParallel })
            {
                var distortion = map.Distortion(new GeodeticPoint(parallel.Value, 0), 20);
                Assert.Equal(1, distortion.ParallelScale.ToDouble(), 1e-15);
                Assert.Equal(1, distortion.MeridianScale.ToDouble(), 1e-15);
            }
        }

        var cone = Projection("lambert-wgs");
        var pole = cone.Inverse(cone.Forward(At(90, 0), 20), 12);
        Assert.Equal(Math.PI / 2, D(pole.Latitude.Value), 1e-10);
        var albers = Projection("albers-wgs");
        Assert.Equal(-Math.PI / 2, D(albers.Inverse(albers.Forward(At(-90, 0), 25), 8).Latitude.Value), 1e-6);
    }

    [Fact]
    public void PointsOutsideAreRefused()
    {
        void Refused(Action action) => Assert.Throws<ArgumentOutOfRangeException>(action);

        Refused(() => Projection("mercator").Forward(At(90, 0)));
        Refused(() => Projection("mercator").Inverse(4, 0));
        Refused(() => Projection("tm").Forward(At(0, 90)));
        Refused(() => Projection("tm-wgs").Forward(At(0, 80)));
        Refused(() => Projection("lambert").Forward(At(-90, 0)));
        Refused(() => Projection("lambert").Distortion(At(90, 0)));
        Refused(() => Projection("lambert").Inverse(0, 100));
        Refused(() => Projection("albers").Inverse(0, 100));
        Refused(() => Projection("equal-area").Forward(At(-40, -170)));
        Refused(() => Projection("equal-area").Inverse(3, 0));
        Refused(() => Projection("equidistant").Inverse(4, 0));
        Refused(() => Projection("sinusoidal").Inverse(3, 1));
        Refused(() => Projection("sinusoidal").Inverse(0, 2));
        Refused(() => UtmZone.Containing(At(85, 0)));
        Assert.Throws<NotSupportedException>(() => new SinusoidalProjection(Wgs));
        Assert.Throws<NotSupportedException>(() => new AzimuthalProjection(Wgs, AzimuthalKind.EqualArea, At(90, 0)));
        Assert.Throws<NotSupportedException>(() => new AzimuthalProjection(Wgs, AzimuthalKind.Stereographic, At(40, 0)));
        Refused(() => new AzimuthalProjection(Sphere, default, At(0, 0)));
        Refused(() => new UtmZone(1, default));
        Refused(() => new UtmZone(61, Hemisphere.North));
        Assert.Throws<ArgumentException>(() => new AlbersEqualAreaProjection(Wgs, At(30, 0).Latitude, At(-30, 0).Latitude));
    }

    [Theory]
    [InlineData("mercator-wgs")]
    [InlineData("tm-wgs")]
    [InlineData("lambert-wgs")]
    [InlineData("albers")]
    [InlineData("sinusoidal")]
    public void TheDatelineAndTheEquatorComeBack(string name)
    {
        var map = Projection(name);
        var longitude = name == "tm-wgs" ? 30 : 180;
        foreach (var latitude in new[] { 0, 20 })
        {
            var back = map.Inverse(map.Forward(At(latitude, longitude), 25), 10);
            Assert.Equal(latitude * Math.PI / 180, D(back.Latitude.Value), 1e-9);
            Assert.Equal(0, Math.IEEERemainder(D(back.Longitude.Value) - longitude * Math.PI / 180, 2 * Math.PI), 1e-9);
        }
    }

    [Fact]
    public void TheCentreOfAnAzimuthalMap()
    {
        foreach (var name in new[] { "equal-area", "equidistant", "stereographic" })
        {
            var map = Projection(name);
            var place = map.Forward(At(40, 10));
            Assert.Equal(0, D(place.X.Value));
            Assert.Equal(0, D(place.Y.Value));
            Assert.Equal(1, map.Distortion(At(40, 10)).MajorScale.ToDouble());
            Assert.Equal(40 * Math.PI / 180, D(map.Inverse(place, 12).Latitude.Value), 1e-11);
        }
    }

    [Theory]
    [InlineData(48, 11, 32, UtmBand.U)]
    [InlineData(0, -180, 1, UtmBand.N)]
    [InlineData(-1, 180, 1, UtmBand.M)]
    [InlineData(56, 3, 32, UtmBand.V)]
    [InlineData(55, 3, 31, UtmBand.U)]
    [InlineData(72, 8, 31, UtmBand.X)]
    [InlineData(78, 9, 33, UtmBand.X)]
    [InlineData(78, 21, 35, UtmBand.X)]
    [InlineData(84, 33, 37, UtmBand.X)]
    [InlineData(78, 42, 38, UtmBand.X)]
    [InlineData(-80, 0, 31, UtmBand.C)]
    public void ZonesAndBands(int latitude, int longitude, int zone, UtmBand band)
    {
        var point = At(latitude, longitude);
        Assert.Equal(zone, UtmZone.Containing(point).Number);
        Assert.Equal(band, UtmZone.Band(point));
    }

    [Fact]
    public void AZoneProjectsWithItsOffsets()
    {
        var zone = new UtmZone(32, Hemisphere.South);
        var map = zone.Projection(Wgs);
        var origin = map.Forward(At(0, 9), 12);

        Assert.Equal(500_000, D(origin.X.Value), 1e-9);
        Assert.Equal(10_000_000, D(origin.Y.Value), 1e-9);
        Assert.Equal(0.9996, map.Distortion(At(0, 9)).MajorScale.ToDouble(), 1e-14);
    }
}
