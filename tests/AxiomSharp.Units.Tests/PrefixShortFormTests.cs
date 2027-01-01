using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Units.Quantities;
using Xunit;

namespace AxiomSharp.Units.Tests;

public class PrefixShortFormTests
{
    [Fact]
    public void The_prefixed_short_forms_have_their_powers_of_ten()
    {
        var one = Rational.One;

        // each value in the coherent SI unit is the power of ten of its prefix; 1 Wh = 3600 J
        Assert.Equal(Quantity(5, 1_000_000_000), 5 * one.Nanocoulombs().ToQuantity().Value);
        Assert.Equal(Quantity(1, 1000), one.Millicoulombs().ToQuantity().Value);
        Assert.Equal(Quantity(1, 1_000_000), one.Microcoulombs().ToQuantity().Value);
        Assert.Equal(1000, one.Kiloamperes().ToQuantity().Value);
        Assert.Equal(Quantity(1, 1_000_000_000_000), one.Picoamperes().ToQuantity().Value);
        Assert.Equal(Quantity(1, 1_000_000), one.Microvolts().ToQuantity().Value);
        Assert.Equal(1_000_000_000, one.Gigaohms().ToQuantity().Value);
        Assert.Equal(Quantity(1, 1000), one.Millifarads().ToQuantity().Value);
        Assert.Equal(1_000_000, one.Megawatts().ToQuantity().Value);
        Assert.Equal(3600, one.WattHours().ToQuantity().Value);
        Assert.Equal(100, one.Millibars().ToQuantity().Value);
        Assert.Equal(Quantity(1, 1000), one.Millihertz().ToQuantity().Value);
        Assert.Equal(new Rational(3, 2), new Rational(3, 2).PerSecond().ToQuantity().Value);
        Assert.Equal(Quantity(1, 1_000_000), one.Milligrams().ToQuantity().Value);
        Assert.Equal(1_000_000, one.SquareKilometers().ToQuantity().Value);
        Assert.Equal(Quantity(1, 1_000_000_000), one.CubicMillimeters().ToQuantity().Value);

        static Rational Quantity(long numerator, long denominator) => new(numerator, denominator);
    }

    [Fact]
    public void Whole_numbers_give_double_quantities_and_rationals_stay_exact()
    {
        ElectricCharge<double> charge = 5.Nanocoulombs();
        Frequency<decimal> rate = 2.5m.PerSecond();

        Assert.Equal(5, charge.As(ElectricChargeUnit.Nanocoulomb));
        Assert.Equal(2.5m, rate.As(FrequencyUnit.Hertz));
    }
}
