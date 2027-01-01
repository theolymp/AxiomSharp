namespace AxiomSharp.Earth.Tests;

public class AtmosphereAndWaterTests
{
    private const double R = 8.31446261815324;
    private const double G = 9.80665;
    private static readonly Rational M = new(29, 1000);

    private static double D(Expression value) => value.Evaluate(30).ToDouble();

    private static AtmosphereLayer Layer(Rational lapse) => new(101_325, 288, Expression.Constant(lapse), Expression.Constant(M));

    [Theory]
    [InlineData(65, 10000)]
    [InlineData(0, 1)]
    [InlineData(-3, 1000)]
    public void TheLayerSolvesTheHydrostaticEquationAndEveryHeightComesBack(int numerator, int denominator)
    {
        var layer = Layer(new Rational(numerator, denominator));
        var lapse = (double)numerator / denominator;

        // RK4 for dp/dh = -p g M / (R (T_b - L h)) up to 5 km
        double Slope(double h, double p) => -p * G * 0.029 / (R * (288 - lapse * h));
        double pressure = 101_325, step = 10;
        for (int i = 0; i < 500; i++)
        {
            var h = i * step;
            var k1 = Slope(h, pressure);
            var k2 = Slope(h + step / 2, pressure + step / 2 * k1);
            var k3 = Slope(h + step / 2, pressure + step / 2 * k2);
            var k4 = Slope(h + step, pressure + step * k3);
            pressure += step / 6 * (k1 + 2 * k2 + 2 * k3 + k4);
        }

        Assert.Equal(pressure, D(layer.PressureAt(5000).Value), 1e-6);
        Assert.Equal(288 - lapse * 5000, D(layer.TemperatureAt(5000).Value), 1e-9);
        Assert.Equal(pressure * 0.029 / (R * (288 - lapse * 5000)), D(layer.DensityAt(5000).Value), 1e-9);
        Assert.Equal(5000, D(layer.HeightForPressure(layer.PressureAt(5000)).Value), 1e-9);
        Assert.Equal(5000, D(layer.HeightForDensity(layer.DensityAt(5000)).Value), 1e-9);
        if (numerator == 0)
        {
            Assert.Throws<InvalidOperationException>(() => layer.HeightForTemperature(280));
        }
        else
        {
            Assert.Equal(5000, D(layer.HeightForTemperature(layer.TemperatureAt(5000).Value).Value), 1e-9);
        }

        var above = layer.Above(2000, 0);
        Assert.Equal(D(layer.PressureAt(2000).Value), D(above.PressureAt(2000).Value), 1e-9);
    }

    [Fact]
    public void LettersStayLetters()
    {
        var h = Var.New();
        var layer = Layer(new Rational(65, 10000));
        var pressure = layer.PressureAt(h);

        Assert.Equal(D(layer.PressureAt(1000).Value), pressure.Value.Evaluate(30, (h.Name, 1000)).ToDouble(), 1e-9);
    }

    [Fact]
    public void AdiabaticQuantities()
    {
        var gamma = Atmosphere.DryAdiabaticLapseRate(Expression.Constant(M), 29);
        Assert.Equal(G * 0.029 / 29, D(gamma.Value), 1e-12);

        var theta = Atmosphere.PotentialTemperature(250, 50_000, 100_000, 29);
        Assert.Equal(250 * Math.Pow(2, R / 29), D(theta.Value), 1e-9);
        Assert.Equal(250, D(Atmosphere.TemperatureFromPotential(theta.Value, 50_000, 100_000, 29).Value), 1e-9);

        // a layer with the adiabatic lapse rate has the same potential temperature at every height
        var layer = new AtmosphereLayer(100_000, 300, gamma, Expression.Constant(M));
        var high = Atmosphere.PotentialTemperature(layer.TemperatureAt(3000).Value, layer.PressureAt(3000), 100_000, 29);
        Assert.Equal(300, D(high.Value), 1e-9);
    }

    [Fact]
    public void DewPointAndHumidityAreInverse()
    {
        // sample coefficients, as a caller would give them
        var magnus = new MagnusCoefficients(new Rational(17), 240);
        var dew = magnus.DewPoint(293, Expression.Constant(new Rational(1, 2)));
        var t = 293 - 273.15;
        var gamma = Math.Log(0.5) + 17 * t / (240 + t);

        Assert.Equal(273.15 + 240 * gamma / (17 - gamma), D(dew.Value), 1e-9);
        Assert.Equal(0.5, D(magnus.RelativeHumidity(293, dew.Value)), 1e-12);
        Assert.Equal(293, D(magnus.DewPoint(293, 1).Value), 1e-9);
        Assert.Throws<ArgumentOutOfRangeException>(() => magnus.DewPoint(293, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => magnus.DewPoint(293, 2));
    }

    [Fact]
    public void GeostrophicBalance()
    {
        var omega = Expression.Constant(new Rational(729, 10_000_000));
        var latitude = Expression.Pi / 6;
        var wind = Atmosphere.GeostrophicWind(0, Expression.Constant(new Rational(-1, 1000)), 1, latitude, omega);

        // f = omega at 30 degrees; pressure falling to the north drives a west wind
        Assert.Equal(0.001 / 0.0000729, D(wind.East.Value), 1e-9);
        Assert.Equal(0, D(wind.North.Value));
        Assert.Empty(wind.Conditions);
        var gradient = Atmosphere.PressureGradientFor(wind.East, wind.North, 1, latitude, omega);
        Assert.Equal(-0.001, D(gradient.North.Value), 1e-15);
        var f = Atmosphere.CoriolisParameter(latitude, omega);
        Assert.Equal(Math.PI / 6, D(Atmosphere.LatitudeForCoriolisParameter(f.Value, omega).Value), 1e-12);
        Assert.Throws<ArgumentOutOfRangeException>(() => Atmosphere.GeostrophicWind(1, 1, 1, 0, omega));
        Assert.Throws<ArgumentOutOfRangeException>(() => Atmosphere.LatitudeForCoriolisParameter(1, omega));
        Assert.Single(Atmosphere.GeostrophicWind(1, 1, 1, Var.New(), omega).Conditions);
    }

    [Theory]
    [InlineData(10, 20)]
    [InlineData(5, 1000)]
    [InlineData(20, 2)]
    public void TheLengthFromThePeriodSolvesTheDispersionRelation(int period, int depth)
    {
        var wave = WaterWave.FromPeriod(period, depth, digits: 25);
        var k = 2 * Math.PI / D(wave.Length.Value);
        var omega = 2 * Math.PI / period;

        Assert.False(wave.IsExact);
        Assert.Equal(omega * omega, G * k * Math.Tanh(k * depth), 1e-12);

        var back = WaterWave.FromLength(wave.Length, depth);
        Assert.Equal(period, D(back.Period.Value), 1e-12);
        if (depth < 1000)
        {
            Assert.Equal(depth, D(WaterWave.DepthFor(period, wave.Length).Value), 1e-9);
        }

        // group speed = d omega / d k
        var dk = 1e-6;
        double Omega(double x) => Math.Sqrt(G * x * Math.Tanh(x * depth));
        Assert.Equal((Omega(k + dk) - Omega(k - dk)) / (2 * dk), D(wave.GroupSpeed.Value), 1e-6);
    }

    [Fact]
    public void TheLimitsStateTheirError()
    {
        var deep = WaterWave.FromPeriod(8, 500, digits: 20);
        Assert.True(Math.Abs(deep.DeepWaterLimit(20).RelativeError.ToDouble()) < 1e-15);
        Assert.Equal(G * 64 / (2 * Math.PI), D(deep.DeepWaterLimit().Length.Value), 1e-9);

        var shallow = WaterWave.FromPeriod(100, 1, digits: 20);
        var limit = shallow.ShallowWaterLimit(12);
        Assert.Equal(100 * Math.Sqrt(G) / D(shallow.Length.Value) - 1, limit.RelativeError.ToDouble(), 1e-9);
        Assert.InRange(limit.RelativeError.ToDouble(), 0, 1e-3);

        var exact = WaterWave.DeepFromPeriod(8);
        Assert.Equal(8, D(WaterWave.DeepFromLength(exact.Length).Period.Value), 1e-12);
        Assert.Equal(D(exact.PhaseSpeed.Value) / 2, D(exact.GroupSpeed.Value), 1e-12);
        Assert.Throws<InvalidOperationException>(() => exact.ShallowWaterLimit());
    }

    [Fact]
    public void MisuseIsRefused()
    {
        var molar = Expression.Constant(M);
        Assert.Throws<ArgumentOutOfRangeException>(() => new AtmosphereLayer(0, 288, 0, molar));
        Assert.Throws<ArgumentOutOfRangeException>(() => new AtmosphereLayer(1, -1, 0, molar));
        Assert.Throws<ArgumentOutOfRangeException>(() => Layer(new Rational(65, 10000)).TemperatureAt(50_000));
        Assert.Throws<ArgumentOutOfRangeException>(() => WaterWave.FromLength(10, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => WaterWave.DepthFor(1, 100));
        Assert.ThrowsAny<ArgumentException>(() => new AtmosphereLayer(1, 1, new AxiomSharp.Units.Core.Quantity(5, "m"), molar));
    }

    [Fact]
    public void LapseRatesWithUnits()
    {
        var layer = new AtmosphereLayer(101_325, 288, 6.5m.KelvinsPerKilometer(), Expression.Constant(M));

        Assert.Equal(0.0065, D(layer.LapseRate.Value), 1e-15);
    }
}
