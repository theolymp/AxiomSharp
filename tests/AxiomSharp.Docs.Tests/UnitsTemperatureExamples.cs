using AxiomSharp.Units.Quantities;

namespace AxiomSharp.Docs.Tests;

/// <summary>Sample for the arithmetic of absolute temperatures in docs/modules/units.md.</summary>
public class UnitsTemperatureExamples
{
    [Fact]
    public void AbsoluteTemperatureArithmetic()
    {
        #region AbsoluteTemperatureArithmetic
        var t1 = Temperature<Rational>.FromCelsius(20);   // 293.15 K
        var t2 = Temperature<Rational>.FromCelsius(10);   // 283.15 K

        // + acts on the absolute (kelvin) values; the result is in kelvin
        Temperature<Rational> sum = t1 + t2;                        // 576.3 K, not 30 °C
        Temperature<Rational> mean = (t1 + t2) / 2;   // 288.15 K = 15 °C: correct mean temperature
        Rational ratio = t1 / t2;                                   // 293.15/283.15 (Carnot-type ratios)

        // shifting a temperature needs an interval
        Temperature<Rational> warmer = t2 + TemperatureInterval<Rational>.FromKelvins(20);  // 30 °C
        #endregion

        Assert.Equal(new Rational(5763, 10), sum.Kelvin);
        Assert.Equal(TemperatureUnit.Kelvin, sum.Unit);
        Assert.Equal(new Rational(15), mean.Celsius);
        Assert.Equal(new Rational(29315, 28315), ratio);
        Assert.Equal(new Rational(30), warmer.Value);
        Assert.Equal(TemperatureUnit.Celsius, warmer.Unit);
    }
}
