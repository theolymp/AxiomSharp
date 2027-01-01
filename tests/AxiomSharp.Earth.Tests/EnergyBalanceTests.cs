namespace AxiomSharp.Earth.Tests;

public class EnergyBalanceTests
{
    // 2 pi^5 k^4 / (15 h^3 c^2) from the defined constants of the SI
    private static readonly double Sigma = 2 * Math.Pow(Math.PI, 5) * Math.Pow(1.380649e-23, 4)
        / (15 * Math.Pow(6.62607015e-34, 3) * Math.Pow(299_792_458, 2));

    private static readonly Albedo Ice = Albedo.Ramp(new Rational(6, 10), new Rational(3, 10), 250, 280);

    private static double D(Expression value) => value.Evaluate(30).ToDouble();

    private static double Net(double solar, double t) =>
        solar / 4 * (1 - (t <= 250 ? 0.6 : t >= 280 ? 0.3 : 0.6 - 0.01 * (t - 250))) - 0.61 * Sigma * Math.Pow(t, 4);

    private static EnergyBalance Planet(int solar) => new(solar, Ice, new Rational(61, 100));

    [Fact]
    public void AConstantAlbedoHasOneExactEquilibrium()
    {
        var only = Assert.Single(new EnergyBalance(1000, Albedo.Constant(new Rational(3, 10)), 1).Equilibria());

        Assert.True(only.IsExact);
        Assert.Equal(ClimateStability.Stable, only.Stability);
        Assert.Equal(Math.Pow(1000 * 0.7 / (4 * Sigma), 0.25), D(only.Temperature.Value), 1e-9);
        Assert.Equal(Sigma, D(EnergyBalance.StefanBoltzmannConstant), 1e-20);
    }

    [Fact]
    public void ARampHasThreeClimatesInsideItsHysteresisAndOneOutside()
    {
        var loop = Planet(1300).Hysteresis()!;
        var upper = D(loop.Upper.SolarConstant.Value);
        var lower = D(loop.Lower.SolarConstant.Value);
        Assert.Equal(4 * 0.61 * Sigma * Math.Pow(250, 4) / 0.4, upper, 1e-9);
        Assert.True(lower < upper);

        foreach (var solar in new[] { (int)lower - 20, (int)((lower + upper) / 2), (int)upper + 20 })
        {
            var found = Planet(solar).Equilibria(20);
            var inside = solar > lower && solar < upper;
            Assert.Equal(inside ? 3 : 1, found.Count);
            Assert.All(found, e => Assert.Equal(0, Net(solar, D(e.Temperature.Value)), 1e-9));
            Assert.All(found, e => Assert.Equal(
                Net(solar, D(e.Temperature.Value) + 1e-3) < 0 ? ClimateStability.Stable : ClimateStability.Unstable, e.Stability));
        }
    }

    [Fact]
    public void AWeakRampHasNoHysteresis()
    {
        var weak = new EnergyBalance(1300, Albedo.Ramp(new Rational(32, 100), new Rational(30, 100), 250, 280), 1);

        Assert.Null(weak.Hysteresis());
        Assert.Single(weak.Equilibria(10));
    }

    [Fact]
    public void MisuseIsRefused()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Albedo.Constant(1));
        Assert.Throws<ArgumentException>(() => Albedo.Ramp(new Rational(3, 10), new Rational(6, 10), 250, 280));
        Assert.Throws<ArgumentException>(() => Albedo.Ramp(new Rational(6, 10), new Rational(3, 10), 280, 250));
        Assert.Throws<ArgumentOutOfRangeException>(() => new EnergyBalance(0, Ice, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new EnergyBalance(1, Ice, 2));
    }
}
