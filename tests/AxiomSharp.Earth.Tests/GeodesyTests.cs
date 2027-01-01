using AxiomSharp.AdvancedFunctions;

namespace AxiomSharp.Earth.Tests;

public class GeodesyTests
{
    private static readonly Ellipsoid Wgs = Ellipsoid.Wgs84;
    private static readonly Ellipsoid Unit = Ellipsoid.Sphere(1);

    private static GeodeticPoint At(decimal latitude, decimal longitude) => new(Deg(latitude), Deg(longitude));

    private static Expression Deg(decimal value) => Expression.Constant(Rational.FromDecimal(value) / 180) * Expression.Pi;

    private static double D(Expression e) => e.Evaluate(30).ToDouble();

    private static void Close(Expression expected, Expression actual, int decimals) =>
        Assert.True(Rational.Abs(expected.Evaluate(60) - actual.Evaluate(60)) < new Rational(1, System.Numerics.BigInteger.Pow(10, decimals)),
            $"expected {D(expected)}, actual {D(actual)}");

    // the same angle up to whole turns
    private static void SameAngle(Expression expected, Expression actual, double tolerance) =>
        Assert.Equal(0, Math.IEEERemainder(D(expected) - D(actual), 2 * Math.PI), tolerance);

    [Fact]
    public void DerivedValuesAreExact()
    {
        // a = 3, b = 2: f = 1/3, e^2 = 1 - 4/9, n = (a-b)/(a+b)
        var e = Ellipsoid.FromAxes(3, 2);
        Assert.Equal(new Rational(1, 3), e.Flattening);
        Assert.Equal(new Rational(5, 9), e.EccentricitySquared);
        Assert.Equal(new Rational(5, 4), e.SecondEccentricitySquared);
        Assert.Equal(new Rational(1, 5), e.ThirdFlattening);
        Assert.Equal(new Rational(2), e.SemiMinorAxis.Evaluate());
        // M at the equator is b^2/a, at the pole a^2/b; N is a and a^2/b
        Close(Expression.Constant(new Rational(4, 3)), e.MeridianRadius(0).Value, 25);
        Close(Expression.Constant(new Rational(9, 2)), e.MeridianRadius(Deg(90)).Value, 25);
        Close(Expression.Constant(3), e.PrimeVerticalRadius(0).Value, 25);
    }

    [Fact]
    public void MisuseIsRefused()
    {
        var beyond = Assert.Throws<ArgumentOutOfRangeException>(() => new GeodeticPoint(48, 11));
        Assert.Contains("beyond a pole", beyond.Message);
        Assert.Throws<ArgumentOutOfRangeException>(() => new Ellipsoid(-1, Rational.Zero));
        Assert.Throws<ArgumentOutOfRangeException>(() => new Ellipsoid(1, Rational.One));
        Assert.Throws<ArgumentOutOfRangeException>(() => Wgs.Geodesic(At(0, 0), At(1, 1), 101));
        Assert.Throws<ArgumentOutOfRangeException>(() => Wgs.Geodesic(At(0, 0), At(1, 1), 0));
        Assert.Throws<NotSupportedException>(() => new Ellipsoid(1, new Rational(-1, 100)).Geodesic(At(0, 0), At(1, 1)));
        Assert.Throws<NotSupportedException>(() => Wgs.GreatCircle(At(0, 0), At(1, 1)));
    }

    [Fact]
    public void LongitudeIsReducedExactly()
    {
        var p = At(0, 540);
        Assert.Equal(Math.PI, D(p.Longitude.Value), 1e-12);
        Assert.Equal(D(Deg(-170)), D(At(0, 190).Longitude.Value), 1e-12);
    }

    [Fact]
    public void CartesianAndBack()
    {
        var random = new Random(7);
        var points = new List<GeodeticPoint> { At(0, 180), At(90, 0), At(-90, 0), At(0, 0), At(45, -180) };
        for (int i = 0; i < 6; i++)
        {
            points.Add(new(Deg(random.Next(-8999, 8999) / 100m), Deg(random.Next(-17999, 17999) / 100m), random.Next(-5000, 9000)));
        }

        foreach (var p in points)
        {
            var back = Wgs.ToGeodetic(Wgs.ToCartesian(p), 20);
            Close(p.Latitude.Value, back.Point.Latitude.Value, 18);
            SameAngle(p.Longitude.Value, back.Point.Longitude.Value, 1e-12);
            Close(p.Height.Value, back.Point.Height.Value, 18);
        }
    }

    [Fact]
    public void CartesianSpecialPointsSayWhatIsNotUnique()
    {
        var e = Ellipsoid.FromAxes(5, 4);
        CartesianPoint P(Rational x, Rational z) => new(new(Expression.Constant(x)), new(Expression.Constant(0)), new(Expression.Constant(z)));
        Assert.Equal(CartesianStatus.PolarAxis, e.ToGeodetic(P(0, 7), 10).Status);
        Assert.Equal(new Rational(3), e.ToGeodetic(P(0, 7), 10).Point.Height.Evaluate());
        Assert.Equal(CartesianStatus.SeveralNearest, e.ToGeodetic(P(0, 0), 10).Status);
        // inside the evolute, a p/(a^2-b^2) = 5/9 is the cosine of the reduced latitude of the foot
        var inner = e.ToGeodetic(P(1, 0), 20);
        Assert.Equal(CartesianStatus.SeveralNearest, inner.Status);
        var cos = 5.0 / 9;
        var sin = Math.Sqrt(1 - cos * cos);
        Assert.Equal(-Math.Sqrt(Math.Pow(5 * cos - 1, 2) + Math.Pow(4 * sin, 2)), D(inner.Point.Height.Value), 1e-12);
        Assert.Throws<NotSupportedException>(() => Unit.ToGeodetic(P(0, 0), 10));
    }

    [Fact]
    public void MeridianArcAgreesWithTheEllipticIntegral()
    {
        // M(phi) = a (E(phi, e) - e^2 sin phi cos phi / sqrt(1 - e^2 sin^2 phi))
        var phi = RationalMath.Pi(50) / 5;
        var e = RationalMath.Sqrt(Wgs.EccentricitySquared, 50);
        var (s, c) = RationalMath.SinCos(phi, 50);
        var expected = 6378137 * (RationalSpecialFunctions.EllipticE(phi, e, 45)
            - Wgs.EccentricitySquared * s * c / RationalMath.Sqrt(1 - Wgs.EccentricitySquared * s * s, 50));
        var actual = Wgs.MeridianArc(Expression.Constant(phi), 30).Evaluate(40);
        Assert.True(Rational.Abs(actual - expected) < new Rational(1, System.Numerics.BigInteger.Pow(10, 28)), $"{actual.ToDouble()} {expected.ToDouble()}");
    }

    // Runge-Kutta for d(lat, lon, azimuth)/ds, the geodesic equations on the ellipsoid, in double
    private static (double Latitude, double Longitude, double Azimuth) Integrate(double latitude, double longitude, double azimuth, double length, int steps)
    {
        const double A = 6378137, F = 1 / 298.257223563, E2 = F * (2 - F);
        static (double, double, double) Slope((double Lat, double Lon, double Azi) y)
        {
            var w = Math.Sqrt(1 - E2 * Math.Pow(Math.Sin(y.Lat), 2));
            var m = A * (1 - E2) / (w * w * w);
            var n = A / w;
            return (Math.Cos(y.Azi) / m, Math.Sin(y.Azi) / (n * Math.Cos(y.Lat)), Math.Sin(y.Azi) * Math.Tan(y.Lat) / n);
        }

        var state = (latitude, longitude, azimuth);
        var h = length / steps;
        (double, double, double) Step((double a, double b, double c) y, (double a, double b, double c) k, double t) => (y.a + t * k.a, y.b + t * k.b, y.c + t * k.c);
        for (int i = 0; i < steps; i++)
        {
            var k1 = Slope(state);
            var k2 = Slope(Step(state, k1, h / 2));
            var k3 = Slope(Step(state, k2, h / 2));
            var k4 = Slope(Step(state, k3, h));
            state = Step(state, (k1.Item1 + 2 * k2.Item1 + 2 * k3.Item1 + k4.Item1, k1.Item2 + 2 * k2.Item2 + 2 * k3.Item2 + k4.Item2,
                k1.Item3 + 2 * k2.Item3 + 2 * k3.Item3 + k4.Item3), h / 6);
        }

        return state;
    }

    [Theory]
    [InlineData(10, 20, 50, 100)]
    [InlineData(50, 0, -30, 60)]
    [InlineData(-35, 150, -36, -170)]     // across the date line
    [InlineData(0, 0, 0.5, 179.5)]        // nearly antipodal
    [InlineData(-30, 0, 29.9, 179.8)]     // nearly antipodal
    [InlineData(0, 10, 0, -170.2)]        // on the equator, longer than (1 - f) pi: leaves it
    [InlineData(20, 30, -20, -149.9)]
    public void GeodesicAgreesWithTheIntegratedEquation(double lat1, double lon1, double lat2, double lon2)
    {
        var from = At((decimal)lat1, (decimal)lon1);
        var to = At((decimal)lat2, (decimal)lon2);
        var path = Wgs.Geodesic(from, to, 20);
        Assert.NotEqual(GeodesicStatus.NotConverged, path.Status);
        var end = Integrate(D(from.Latitude.Value), D(from.Longitude.Value), D(path.InitialAzimuth!.Value), D(path.Distance!.Value), 100_000);
        Assert.Equal(D(to.Latitude.Value), end.Latitude, 1e-8);
        Assert.Equal(0, Math.IEEERemainder(D(to.Longitude.Value) - end.Longitude, 2 * Math.PI), 1e-8);
        SameAngle(path.FinalAzimuth!.Value, Expression.Constant(Rational.FromDouble(end.Azimuth)), 1e-7);
        // no path along a meridian or the equator is shorter
        Assert.True(D(path.Distance.Value) <= 20_003_932);
    }

    [Fact]
    public void GeodesicDirectAndInverseAgreeAtHighPrecision()
    {
        var random = new Random(3);
        var pairs = new List<(GeodeticPoint, GeodeticPoint)>
        {
            (At(0, 0), At(0.001m, 179.999m)), (At(-40, 20), At(40.0001m, -160.0001m)), (At(89.9999m, 0), At(-12, 100)),
            (At(-90, 0), At(33, 40)), (At(90, 25), At(33, 40)), (At(33, 40), At(90, 25)), (At(5, 5), At(5, 5.0000001m)),
            (At(-10, 0), At(70, 0)), (At(-10, 0), At(-20, 180)), (At(45, 179), At(46, -179)),
        };
        for (int i = 0; i < 8; i++)
        {
            pairs.Add((At(random.Next(-89, 89), random.Next(-179, 179)), At(random.Next(-89, 89), random.Next(-179, 179))));
        }

        foreach (var (p, q) in pairs)
        {
            var path = Wgs.Geodesic(p, q, 30);
            Assert.Equal(GeodesicStatus.Unique, path.Status);
            var end = Wgs.Destination(p, path.InitialAzimuth!.Value, path.Distance!.Value, 30);
            Close(q.Latitude.Value, end.Point.Latitude.Value, 24);
            if (Math.Abs(D(q.Latitude.Value)) < Math.PI / 2 - 1e-9)
            {
                Assert.True(Math.Abs(Math.IEEERemainder(D(q.Longitude.Value) - D(end.Point.Longitude.Value), 2 * Math.PI)) < 1e-12
                    && Math.Abs(Math.IEEERemainder(D(path.FinalAzimuth!.Value) - D(end.FinalAzimuth.Value), 2 * Math.PI)) < 1e-9,
                    $"{p.Latitude} {p.Longitude} -> {q.Latitude} {q.Longitude}: lon {D(end.Point.Longitude.Value)} az {D(path.InitialAzimuth!.Value)} {D(path.FinalAzimuth!.Value)} {D(end.FinalAzimuth.Value)}");
            }
        }
    }

    [Fact]
    public void ArrivingAtAPoleReportsTheMeridianItCameAlong()
    {
        // northwards along 40 E to the pole: the longitude stays, the direction of travel is north
        var toPole = Wgs.Geodesic(At(33, 40), At(90, 40), 25);
        var end = Wgs.Destination(At(33, 40), 0, toPole.Distance!.Value, 20);
        Close(Deg(90), end.Point.Latitude.Value, 19);
        SameAngle(Deg(40), end.Point.Longitude.Value, 1e-12);
        SameAngle(Deg(0), end.FinalAzimuth.Value, 1e-12);
    }

    [Fact]
    public void SpecialGeodesicsHaveTheirStatus()
    {
        var same = Wgs.Geodesic(At(10, 10), At(10, 370), 20);
        Assert.Equal(GeodesicStatus.Coincident, same.Status);
        Assert.Null(same.InitialAzimuth);
        Assert.Equal(GeodesicStatus.Coincident, Wgs.Geodesic(At(90, 0), At(90, 80), 20).Status);
        Assert.Equal(GeodesicStatus.Several, Wgs.Geodesic(At(90, 0), At(-90, 80), 20).Status);
        Assert.Equal(GeodesicStatus.Several, Wgs.Geodesic(At(30, 0), At(-30, 180), 20).Status);
        Assert.Equal(GeodesicStatus.Several, Wgs.Geodesic(At(0, 0), At(0, 180), 20).Status);
        Assert.Equal(GeodesicStatus.Unique, Wgs.Geodesic(At(30, 0), At(30, 180), 20).Status);
        // pole to pole is half a meridian, twice the quarter arc
        var quarter = Wgs.MeridianArc(Deg(90), 25).Value;
        Close(2 * quarter, Wgs.Geodesic(At(90, 0), At(-90, 0), 20).Distance!.Value, 19);
        Close(2 * quarter, Wgs.Geodesic(At(0, 0), At(0, 180), 20).Distance!.Value, 19);
        // short equatorial arc: a times the longitude difference
        var equator = Wgs.Geodesic(At(0, 0), At(0, 30), 25);
        Close(6378137 * Deg(30), equator.Distance!.Value, 24);
        Close(Deg(90), equator.InitialAzimuth!.Value, 24);
        // westwards
        Close(Deg(-90), Wgs.Geodesic(At(0, 0), At(0, -30), 25).InitialAzimuth!.Value, 24);
    }

    [Fact]
    public void NearlyAntipodalMirrorPairsAreReportedAsSeveral()
    {
        // opposite latitudes and a longitude difference close to half a turn: two mirrored paths
        var path = Wgs.Geodesic(At(-30, 0), At(30, 179.8m), 20);
        Assert.Equal(GeodesicStatus.Several, path.Status);
        var end = Wgs.Destination(At(-30, 0), path.InitialAzimuth!.Value, path.Distance!.Value, 20);
        Close(Deg(30), end.Point.Latitude.Value, 14);
    }

    [Fact]
    public void AStrongFlatteningStillSolves()
    {
        var flat = new Ellipsoid(1, new Rational(1, 10));
        var random = new Random(11);
        for (int i = 0; i < 12; i++)
        {
            var p = At(random.Next(-89, 89), 0);
            var q = At(random.Next(-89, 89), i % 2 == 0 ? random.Next(150, 180) : random.Next(0, 150));
            var path = flat.Geodesic(p, q, 15);
            Assert.NotEqual(GeodesicStatus.NotConverged, path.Status);
            var end = flat.Destination(p, path.InitialAzimuth!.Value, path.Distance!.Value, 15);
            Close(q.Latitude.Value, end.Point.Latitude.Value, 10);
            SameAngle(q.Longitude.Value, end.Point.Longitude.Value, 1e-9);
            // the shortest path is not longer than half the equator
            Assert.True(D(path.Distance.Value) <= Math.PI + 1e-9);
        }
    }

    [Fact]
    public void TheLargestDigitsWork()
    {
        var path = Wgs.Geodesic(At(10, 0), At(-20, 120), 100);
        var end = Wgs.Destination(At(10, 0), path.InitialAzimuth!.Value, path.Distance!.Value, 100);
        Assert.True(Rational.Abs(end.Point.Latitude.Value.Evaluate(120) - Deg(-20).Evaluate(120)) < new Rational(1, System.Numerics.BigInteger.Pow(10, 90)));
    }

    [Fact]
    public void GreatCircleIsExactAndAgreesWithTheGeodesicOnTheSphere()
    {
        // on the unit sphere from (0, 0) to (0, 90 E): a quarter circle heading east
        var arc = Unit.GreatCircle(At(0, 0), At(0, 90));
        Close(Deg(90), arc.Distance.Value, 40);
        Close(Deg(90), arc.InitialBearing.Value, 40);
        Close(Deg(45), arc.Midpoint.Longitude.Value, 40);
        foreach (var (p, q) in new[] { (At(10, 20), At(-50, -170)), (At(90, 0), At(10, 30)), (At(-90, 40), At(0, 0)) })
        {
            var g = Unit.GreatCircle(p, q);
            var s = Unit.Geodesic(p, q, 30);
            Close(g.Distance.Value, s.Distance!.Value, 28);
            SameAngle(g.InitialBearing.Value, s.InitialAzimuth!.Value, 1e-12);
            SameAngle(g.FinalBearing.Value, s.FinalAzimuth!.Value, 1e-12);
            var half = Unit.GreatCircle(p, g.Midpoint);
            Close(g.Distance.Value / 2, half.Distance.Value, 30);
        }

        var opposite = Unit.GreatCircle(At(30, 0), At(-30, 180));
        Assert.Contains("antipodal", Assert.Throws<InvalidOperationException>(() => opposite.InitialBearing).Message);
        Assert.Throws<InvalidOperationException>(() => opposite.Midpoint);
        Close(Deg(180), opposite.Distance.Value, 40);
        Assert.Throws<InvalidOperationException>(() => Unit.GreatCircle(At(1, 1), At(1, 1)).InitialBearing);
    }

    [Fact]
    public void RhumbLines()
    {
        // along the equator and along a meridian the rhumb line is the geodesic
        Close(Wgs.Geodesic(At(0, 0), At(0, 40), 20).Distance!.Value, Wgs.Rhumb(At(0, 0), At(0, 40), 20).Distance.Value, 18);
        Close(Wgs.Geodesic(At(-20, 5), At(70, 5), 20).Distance!.Value, Wgs.Rhumb(At(-20, 5), At(70, 5), 20).Distance.Value, 18);
        // along the parallel of 60 degrees on the unit sphere: half the longitude difference
        var parallel = Unit.Rhumb(At(60, 0), At(60, 90), 20);
        Close(Deg(45), parallel.Distance.Value, 18);
        Close(Deg(90), parallel.Bearing!.Value, 18);
        // a slanting line: integrate dphi/ds = cos(a)/R, dlambda/ds = sin(a)/(R cos phi) on the unit sphere
        var line = Unit.Rhumb(At(10, 0), At(50, 70), 20);
        double bearing = D(line.Bearing!.Value), length = D(line.Distance.Value), phi = D(Deg(10)), lambda = 0;
        const int Steps = 100_000;
        for (int i = 0; i < Steps; i++)
        {
            var h = length / Steps;
            var mid = phi + h / 2 * Math.Cos(bearing);
            lambda += h * Math.Sin(bearing) / Math.Cos(mid);
            phi += h * Math.Cos(bearing);
        }

        Assert.Equal(D(Deg(50)), phi, 1e-8);
        Assert.Equal(D(Deg(70)), lambda, 1e-8);
        Assert.False(Unit.Rhumb(At(10, 0), At(20, 180), 10).IsUnique);
        Close(Deg(80), Unit.Rhumb(At(10, 0), At(90, 0), 20).Distance.Value, 18);
    }
}
