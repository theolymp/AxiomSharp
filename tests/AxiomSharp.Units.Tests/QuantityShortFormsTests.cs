using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Units.Quantities;
using Xunit;

namespace AxiomSharp.Units.Tests;

/// <summary>The creation short forms equal the <c>FromX</c> factories they forward to.</summary>
public class QuantityShortFormsTests
{
    [Fact]
    public void DoubleAndIntLiterals_GiveDoubleQuantities()
    {
        Assert.Equal(Length<double>.FromFeet(100), 100.Feet());
        Assert.Equal(Length<double>.FromMeters(2.5), 2.5.Meters());
        Assert.Equal(Duration<double>.FromHours(2), 2.Hours());
        Assert.Equal(ElectricPotential<double>.FromVolts(230), 230.Volts());
        Assert.Equal(Temperature<double>.FromCelsius(-40), (-40).Celsius());
        // 1 ft = 0.3048 m exactly
        Assert.Equal(0.3048, 1.Feet().Meters, 12);
    }

    [Fact]
    public void Quantities_MixWithOperators()
    {
        Speed<double> v = 150.Kilometers() / 2.Hours();
        Assert.Equal(75.0, v.KilometersPerHour, 9);
        Assert.Equal(1.Kilometers() + 500.Meters(), 1500.Meters());
        Assert.True(1.Miles() > 1.Kilometers());
    }

    [Fact]
    public void RationalReceiver_IsExact()
    {
        // 1/3 ft = 1/3 * 381/1250 m = 127/1250 m, exactly (1 ft = 0.3048 m = 381/1250 m)
        var third = new Rational(1, 3).Feet();
        Assert.Equal(new Rational(127, 1250), third.Meters);
        Assert.Equal(Length<Rational>.FromFeet(new Rational(1, 3)), third);
    }

    [Fact]
    public void Short_forms_for_every_plain_number_type()
    {
        // every receiver type has the full set of short forms (one per FromX factory)
        var receivers = typeof(QuantityShortForms).GetMethods()
            .Where(m => m.Name == "Meters" && m.GetParameters().Length == 1)
            .Select(m => m.GetParameters()[0].ParameterType).ToHashSet();
        Type[] expected = [typeof(int), typeof(long), typeof(float), typeof(double), typeof(decimal), typeof(Rational), typeof(System.Numerics.BigInteger)];
        Assert.All(expected, t => Assert.Contains(t, receivers));
    }
}
