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
        var route = Enumerable.Range(0, 25)                               // decimals, the arc solved once
            .Select(i => arc.Waypoint(new Rational(i, 24), digits: 6)).ToList();
        #endregion

        Assert.Equal((500 * RationalMath.Pi(30)).ToDouble(), length.Evaluate().ToDouble(), 1e-9);
        Assert.Equal(Math.PI / 2, bearing.Evaluate().ToDouble(), 1e-12);
        Assert.Equal(Math.PI / 4, halfway.Longitude.Evaluate().ToDouble(), 1e-12);
        Assert.Equal(Math.PI / 4, route[12].Longitude.Evaluate().ToDouble(), 1e-5);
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

    [Fact]
    public void Systems()
    {
        #region Systems
        var grid = new ProjectedSystem(Datum.Wgs84, new TransverseMercatorProjection(Ellipsoid.Wgs84, 9.Degrees()),
            new Rational(9996, 10000), 500.Kilometers());                 // scale and false easting
        var home = GeographicSystem.Wgs84.At(48.Degrees(), 11.Degrees(), 500.Meters());
        var onGrid = home.To(grid, 3).Position;                           // easting and northing to millimetres
        var back = onGrid.To(GeographicSystem.Wgs84, 3).Position;
        var elsewhere = home.To(GeographicSystem.Dhdn);                   // NoPath: no shift was given
        #endregion

        Assert.Equal(ConversionStatus.NoPath, elsewhere.Status);
        Assert.Equal(home.Latitude.Evaluate().ToDouble(), back.Latitude.Evaluate().ToDouble(), 1e-9);
        Assert.Equal(500, back.Height.Evaluate().ToDouble(), 1e-3);
        Assert.InRange(onGrid.Easting.Evaluate().ToDouble(), 600_000, 700_000);
    }

    [Fact]
    public void DatumShifts()
    {
        #region DatumShifts
        var local = new Datum("site datum", Ellipsoid.Bessel1841);        // parameters made up for the sample
        var parameters = new HelmertParameters(520.Meters(), 80.Meters(), 400.Meters(),
            0.3m.ArcSeconds(), 0.1m.ArcSeconds(), -2.2m.ArcSeconds(), 5.4m.PartsPerMillion());
        var shift = new HelmertShift(local, Datum.Wgs84, parameters, RotationConvention.PositionVector, accuracy: 3.Meters());

        var there = new GeographicSystem(local).At(50.Degrees(), 9.Degrees()).To(GeographicSystem.Wgs84, shift).Position;
        var accuracy = there.Accuracy;                                    // 3 m
        var back = there.To(new GeographicSystem(local), shift).Position;  // the inverse, not negated parameters

        var old = new GeographicSystem(Datum.Dhdn).At(50.Degrees(), 9.Degrees());                // the one shipped set:
        var modern = old.To(new GeographicSystem(Datum.Etrs89), HelmertShift.DhdnToEtrs89);      // EPSG 1776, 3 m
        #endregion

        Assert.Equal(3, accuracy!.Evaluate().ToDouble());
        Assert.Equal(50 * Math.PI / 180, back.Latitude.Evaluate().ToDouble(), 1e-6);
        Assert.Equal(ConversionStatus.Converted, modern.Status);
        Assert.Equal(3.0, modern.Position.Accuracy!.Value.Evaluate(20).ToDouble(), 1e-12);
    }

    [Fact]
    public void ReadySystems()
    {
        #region ReadySystems
        var place = GeographicSystem.Wgs84.At(50.Degrees(), 9.Degrees());
        var utm = place.To(ProjectedSystem.Utm(Datum.Wgs84, new(32, Hemisphere.North)), 3).Position;
        var web = ProjectedSystem.WebMercator;
        var scale = web.ScaleAt(GeographicSystem.Wgs84.At(0, 0).Point, 4);   // meridian 1.0067, parallel 1
        var ups = ProjectedSystem.Ups(Datum.Wgs84, Hemisphere.North);      // also CoordinateReferenceSystem.FromEpsg(32661)
        var polar = GeographicSystem.Wgs84.At(87.Degrees(), 30.Degrees()).To(ups, 3).Position;
        #endregion

        Assert.Equal(500_000, utm.Easting.Evaluate().ToDouble(), 1e-3);
        Assert.Equal(1.0067, scale.Meridian.ToDouble(), 1e-4);
        Assert.Equal(polar.Northing, polar.First);
    }

    [Fact]
    public void GridShift()
    {
        #region GridShift
        static Ntv2Grid Load(Stream file, Datum local) => Ntv2Grid.Read(file, local, Datum.Etrs89,
            GridAccuracyUnit.Metres, accuracyWhereUnstated: 1.Meters(), citation: "publisher and version of the file");
        // using var file = File.OpenRead("grid.gsb");
        // var result = place.To(GeographicSystem.Etrs89, Load(file, Datum.Dhdn));
        #endregion

        Assert.Throws<InvalidDataException>(() => Load(new MemoryStream([1, 2, 3]), Datum.Dhdn));
    }

    [Fact]
    public void Notations()
    {
        #region Notations
        var latitude = SexagesimalAngle.Parse("48°08'15\" N", AngleAxis.Latitude);
        var text = SexagesimalAngle.Format(latitude.Value, AngleNotation.DegreesMinutes, AngleAxis.Latitude, 2);  // 48°08.25' N

        var place = GeographicSystem.Wgs84.At(48.137222m.Degrees(), 11.575556m.Degrees());
        var square = MgrsSquare.At(place, MgrsPrecision.Metre);           // 32UPU9160734760
        var corner = MgrsSquare.Parse("32U PU 91 34").SouthWest;          // a 1 km square
        var cell = GeohashCell.At(place.Point, 6);                        // with South, North, West, East
        #endregion

        Assert.Equal("48°08.25' N", text);
        Assert.Equal("32UPU9160734760", square.Text);
        Assert.Equal(691_000, corner.Easting.Evaluate().ToDouble());
        Assert.Equal(6, cell.Text.Length);
    }

    [Fact]
    public void LocalFrameSample()
    {
        #region LocalFrame
        var station = new LocalFrame(GeographicSystem.Wgs84.At(48.Degrees(), 11.Degrees(), 500.Meters()));
        var mast = GeographicSystem.Wgs84.At(48.01m.Degrees(), 11.Degrees(), 800.Meters());
        var enu = station.ToEastNorthUp(mast, 3);                         // east 0, north and up in metres
        var look = station.LookAt(mast, 3);                               // azimuth, elevation, slant range
        #endregion

        Assert.Equal(0, enu.East.Evaluate().ToDouble(), 1e-3);
        Assert.Equal(0, look.Azimuth.Evaluate().ToDouble(), 1e-9);
        Assert.InRange(look.Range.Evaluate().ToDouble(), 1100, 1200);
    }

    [Fact]
    public void LayeredEarthTimes()
    {
        #region Layers
        var earth = LayeredEarth.Of(SeismicLayer.Of(30.Kilometers(), 3000, 1800), SeismicLayer.HalfSpace(5000, 2900));
        var direct = earth.Direct(100.Kilometers());
        var head = earth.HeadWave(100.Kilometers());                         // exact: 36 s
        var reflected = earth.Reflected(80.Kilometers());
        var crossover = earth.CrossoverDistance();                           // head wave first beyond 120 km
        var fit = TwoLayerFit.Of(SeismicPick.Direct(30_000, 10), SeismicPick.Head(150_000, 46),
            SeismicPick.Head(200_000, 56));                                  // the model back from the times
        #endregion

        Assert.Equal(new Rational(36), head.Time!.Value.Evaluate());
        Assert.Equal(SeismicPath.Direct, direct.Path);
        Assert.Equal(100.0 / 3, reflected.Time!.Value.Evaluate().ToDouble(), 1e-12);
        Assert.Equal(new Rational(120_000), crossover.Distance!.Value.Evaluate());
        Assert.Equal(TwoLayerStatus.Exact, fit.Status);
        Assert.Equal(30_000, fit.Thickness!.Value.Evaluate().ToDouble(), 1e-6);
    }

    [Fact]
    public void EpicentreAndMagnitude()
    {
        #region Epicentre
        var distance = Epicentre.DistanceFromDelay(10.Seconds(), 6000, 3500);   // 84 km from S minus P
        var found = Epicentre.FromDistances((SeismicStation.At(0, 0), 5), (SeismicStation.At(6, 0), 5),
            (SeismicStation.At(3, 10), 6));
        var line = Epicentre.FromDistances((SeismicStation.At(0, 0), 5), (SeismicStation.At(6, 0), 5),
            (SeismicStation.At(3, 0), 4));                                       // stations on a line: two places
        var moment = SeismicSource.Moment(Rational.Parse("30000000000"), 1000.SquareKilometers(), 1.Meters());
        var magnitude = SeismicSource.Magnitude(moment.Value);
        var energy = SeismicSource.EnergyRatio(7, 5);                            // 1000 times
        #endregion

        Assert.Equal(new Rational(84_000), distance.Value.Evaluate());
        Assert.Equal(EpicentreStatus.Exact, found.Status);
        Assert.Equal(new Rational(4), found.Solutions[0].Y.Value.Evaluate());
        Assert.Equal(EpicentreStatus.Ambiguous, line.Status);
        Assert.Equal(6.92, magnitude.Evaluate().ToDouble(), 1e-2);
        Assert.Equal(new Rational(1000), energy.Evaluate());
    }
}
