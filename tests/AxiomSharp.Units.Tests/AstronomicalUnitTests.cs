using Xunit;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Units.Core;
using AxiomSharp.Units.Quantities;

namespace AxiomSharp.Units.Tests;

public class AstronomicalUnitTests
{
    // 1 au = 149597870700 m by definition; 1 yr = 365.25 * 86400 s; 1 ly = c * 1 yr
    private static readonly Rational Au = new(149_597_870_700);
    private static readonly Rational Year = new(31_557_600);
    private static readonly Rational LightYearInMetres = new(9_460_730_472_580_800);

    private static Expression Si<TKind>(Si<TKind> value) where TKind : ISiKind => value.Value;

    private static Expression Number(Rational value) => Expression.Constant(value);

    [Fact]
    public void TheDefinedFactorsAreExact()
    {
        Assert.Equal(Au, PhysicalUnit.AstronomicalUnit.Factor);
        Assert.Equal(Year, PhysicalUnit.JulianYear.Factor);
        Assert.Equal(LightYearInMetres, PhysicalUnit.LightYear.Factor);
        Assert.Equal(new Rational(299_792_458) * Year, PhysicalUnit.LightYear.Factor);
        Assert.Equal(Au * new Rational(2), new Length<Rational>(2, LengthUnit.AstronomicalUnit).Meters);
        Assert.Equal(9.4607304725808e15, 1.LightYears().Meters, 1.0);
        Assert.Equal(Au * new Rational(3), Rational.One.AstronomicalUnits().Meters * new Rational(3));
        Assert.Equal(Year, Rational.One.JulianYears().Seconds);
        Assert.Equal(Number(Au * new Rational(2)), Si<Length>(2.AstronomicalUnits()));
        Assert.Equal(Number(Year), Si<Duration>(1.JulianYears()));
        Assert.Equal(Number(Year * new Rational(1_000_000_000)), Si<Duration>(new Quantity(1, "Gyr")));
    }

    [Fact]
    public void TheParsecCarriesAPowerOfPiAndIsExact()
    {
        // 648000/pi au
        var parsec = (Number(new Rational(648_000) * Au) / Expression.Pi).Simplify();
        Assert.Equal(-1, PhysicalUnit.Parsec.PiPower);
        Assert.Equal(0.0, (Si<Length>(1.Parsecs()) - parsec).Evaluate(40).ToDouble(), 1e-12);
        Assert.Equal(PhysicalUnit.Parse("Mpc").Factor, PhysicalUnit.Parsec.Factor * new Rational(1_000_000));
        // one parsec is about 3.26 light years
        Assert.Equal(3.26156, new Quantity(1, "pc").ConvertTo("ly").Value.ToDouble(), 1e-4);
    }

    [Fact]
    public void AHubbleRateIsAFrequencyAndNoAngularVelocity()
    {
        var hubble = new Quantity(70, "km/s/Mpc");
        Assert.Equal(1, hubble.Unit.PiPower);
        // H = 70 km/s/Mpc = 70000 pi / (10^6 * 648000 au) per second, about 2.27e-18
        var expected = Number(new Rational(70_000) / (new Rational(648_000_000_000) * Au)) * Expression.Pi;
        Assert.Equal(0.0, ((Si<Frequency>(hubble) - expected) / expected).Evaluate(40).ToDouble(), 1e-30);
        var error = Assert.Throws<ArgumentException>(() => Si<AngularFrequency>(hubble));
        Assert.Contains("angular frequency", error.Message);
        Assert.Throws<ArgumentException>(() => Si<Frequency>(new Quantity(1, "°/s")));
    }

    [Fact]
    public void ARatioOfAstronomicalLengthsIsNoAngle()
    {
        foreach (var unit in new[] { "au/pc", "ly/pc", "au/kpc" })
        {
            var ratio = new Quantity(1, unit);
            Assert.Equal(1, ratio.Unit.PiPower);
            Assert.Throws<ArgumentException>(() => Si<Angle>(ratio));
        }

        // degrees stay angles, also times a ratio of lengths
        Assert.Equal((Expression.Pi / 2).Simplify(), Si<Angle>(90.Degrees()));
        Assert.Equal((Expression.Pi / 2).Simplify(), Si<Angle>(new Quantity(90, "deg")));
        Assert.Equal(Number(Rational.One), Si<Angle>(new Quantity(1, "rad")));
        Assert.Equal(-2, PhysicalUnit.Parsec.Pow(2).PiPower);
        Assert.Throws<ArgumentException>(() => Si<Angle>(new Quantity(1, "au^2/pc^2")));
    }

    [Fact]
    public void TheNewKindsNameTheirUnits()
    {
        Assert.Equal("5 m^3/s^2", new SiResult<GravitationalParameter>(5).ToString());
        Assert.Equal(new SiResult<GravitationalConstant>(2).ToQuantity(), new Quantity(2, "m^3/(kg*s^2)"));
        Assert.Equal("5 J/kg", new SiResult<SpecificEnergy>(5).ToString());
        Assert.Equal("5 m^2/s", new SiResult<SpecificAngularMomentum>(5).ToString());
        Assert.Equal(Number(3), Si<GravitationalParameter>(new Quantity(3, "m^3/s^2")));
        Assert.Equal(Number(1_000_000), Si<SpecificEnergy>(new Quantity(1, "km^2/s^2")));
        Assert.Throws<ArgumentException>(() => Si<SpecificAngularMomentum>(new Quantity(1, "J/kg")));
        Assert.Equal(new SiResult<GravitationalParameter>(2).ToQuantity(), new Quantity(2, "m^3/s^2"));
    }
}
