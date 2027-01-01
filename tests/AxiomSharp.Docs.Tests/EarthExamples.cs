using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Earth;
using AxiomSharp.Units.Quantities;
using Xunit;

namespace AxiomSharp.Docs.Tests;

public class EarthExamples
{
    [Fact]
    public void EllipsoidAndPoints()
    {
        #region Ellipsoid
        var wgs = Ellipsoid.Wgs84;
        var home = new GeodeticPoint(48.Degrees(), 11.Degrees(), 500.Meters());
        var xyz = wgs.ToCartesian(home);                                  // exact formulas
        var back = wgs.ToGeodetic(xyz, 12);                               // Unique, to 12 decimals
        var radius = wgs.AuthalicRadius.Evaluate();                       // sphere of the same area
        #endregion

        Assert.Equal(CartesianStatus.Unique, back.Status);
        Assert.Equal(500, back.Point.Height.Evaluate().ToDouble(), 1e-9);
        Assert.InRange(radius.ToDouble(), 6_371_000, 6_371_016);
    }

    [Fact]
    public void Geodesics()
    {
        #region Geodesic
        var wgs = Ellipsoid.Wgs84;
        var start = new GeodeticPoint(0.Degrees(), 0.Degrees());
        var end = new GeodeticPoint(0.5.Degrees(), 179.5.Degrees());      // nearly antipodal
        var path = wgs.Geodesic(start, end, 15);                          // Unique
        var there = wgs.Destination(start, path.InitialAzimuth!, path.Distance!, 15);
        var north = wgs.Destination(start, 0, 100.Kilometers(), 10);      // 100 km due north
        #endregion

        Assert.Equal(GeodesicStatus.Unique, path.Status);
        Assert.Equal(end.Latitude.Evaluate().ToDouble(), there.Point.Latitude.Evaluate().ToDouble(), 1e-12);
        // the meridian arc to the point reached is the distance travelled
        Assert.Equal(100_000, wgs.MeridianArc(north.Point.Latitude, 10).Evaluate().ToDouble(), 1e-2);
    }

    [Fact]
    public void Projections()
    {
        #region Projections
        var wgs = Ellipsoid.Wgs84;
        var home = new GeodeticPoint(48.Degrees(), 11.Degrees());
        var zone = UtmZone.Containing(home);                              // 32 north, band U
        var utm = zone.Projection(wgs);
        var place = utm.Forward(home, 3);                                 // easting and northing in metres
        var back = utm.Inverse(place, 8);
        var mercator = new MercatorProjection(wgs).Distortion(home);      // scale about 1.49, areas about 2.2 times
        #endregion

        Assert.Equal(32, zone.Number);
        Assert.Equal(UtmBand.U, UtmZone.Band(home));
        Assert.Equal(home.Longitude.Evaluate().ToDouble(), back.Longitude.Evaluate().ToDouble(), 1e-8);
        Assert.Equal(1.49, mercator.ParallelScale.ToDouble(), 2e-2);
        Assert.Equal(2.2, mercator.ArealScale.ToDouble(), 5e-2);
    }

    [Fact]
    public void AtmosphereLayers()
    {
        #region Atmosphere
        var molarMass = new Rational(29, 1000);                           // measured: from the caller, kg/mol
        var layer = new AtmosphereLayer(101_325, 288, 6.5m.KelvinsPerKilometer(), molarMass);
        var pressure = layer.PressureAt(5.Kilometers());                  // exact formula, about 540 hPa
        var height = layer.HeightForPressure(pressure);                   // 5000 m again
        var stratum = layer.Above(11.Kilometers(), 0);                    // isothermal from 11 km
        #endregion

        Assert.InRange(pressure.Evaluate().ToDouble(), 53_000, 55_000);
        Assert.Equal(5000, height.Evaluate().ToDouble(), 1e-9);
        Assert.True(stratum.IsIsothermal);
    }

    [Fact]
    public void WaterWaves()
    {
        #region Waves
        var wave = WaterWave.FromPeriod(10, 20.Meters(), digits: 12);     // length about 121 m
        var deep = wave.DeepWaterLimit(6);                                // 156 m: 29 % too long here
        var shallow = wave.ShallowWaterLimit(6);                          // 140 m: 15 % too long
        var group = wave.GroupSpeed;
        #endregion

        Assert.Equal(121.2, wave.Length.Evaluate().ToDouble(), 0.1);
        Assert.Equal(0.288, deep.RelativeError.ToDouble(), 2e-3);
        Assert.Equal(0.156, shallow.RelativeError.ToDouble(), 2e-3);
        Assert.InRange(group.Evaluate().ToDouble(), 6, wave.PhaseSpeed.Evaluate().ToDouble());
    }

    [Fact]
    public void Climate()
    {
        #region Balance
        // measured values come from the caller: albedo of ice and of open ground, emissivity, solar constant
        var albedo = Albedo.Ramp(new Rational(6, 10), new Rational(3, 10), 250.Kelvin(), 280.Kelvin());
        var planet = new EnergyBalance(1300, albedo, new Rational(61, 100));
        var climates = planet.Equilibria(10);                             // icy, unstable, warm
        var loop = planet.Hysteresis()!;                                  // the folds against the solar constant
        #endregion

        Assert.Equal([ClimateStability.Stable, ClimateStability.Unstable, ClimateStability.Stable], climates.Select(c => c.Stability));
        Assert.InRange(1300, loop.Lower.SolarConstant.Evaluate().ToDouble(), loop.Upper.SolarConstant.Evaluate().ToDouble());
    }

    [Fact]
    public void GreatCircles()
    {
        #region GreatCircle
        var sphere = Ellipsoid.Sphere(1000.Meters());
        var arc = sphere.GreatCircle(new(0.Degrees(), 0.Degrees()), new(0.Degrees(), 90.Degrees()));
        var length = arc.Distance;                                        // 500 pi m
        var bearing = arc.InitialBearing;                                 // pi/2, due east
        var halfway = arc.Midpoint;                                       // latitude 0, longitude 45 degrees
        var rhumb = sphere.Rhumb(arc.From, arc.To, 12);                   // the same line here
        #endregion

        Assert.Equal((500 * RationalMath.Pi(30)).ToDouble(), length.Evaluate().ToDouble(), 1e-9);
        Assert.Equal(Math.PI / 2, bearing.Evaluate().ToDouble(), 1e-12);
        Assert.Equal(Math.PI / 4, halfway.Longitude.Evaluate().ToDouble(), 1e-12);
        Assert.Equal(length.Evaluate().ToDouble(), rhumb.Distance.Evaluate().ToDouble(), 1e-9);
    }

    [Fact]
    public void ApproximateTexts()
    {
        #region ApproximateText
        var path = Ellipsoid.Wgs84.Rhumb(new(50.Degrees(), 5.Degrees()), new(58.Degrees(), 40.Degrees()), digits: 3);
        var text = path.Distance.ToString();                              // "≈ ... m", three decimals at most
        var quantity = path.Distance.ToQuantity();                        // the same mark: quantity.IsApproximate
        var third = new AxiomSharp.Units.Core.Quantity(new Rational(1, 3), "m");   // exact: "1/3 m"
        #endregion

        Assert.StartsWith("≈ ", text);
        Assert.DoesNotContain("/", text);
        Assert.Equal(text, quantity.ToString());
        Assert.Equal("1/3 m", third.ToString());
    }
}
