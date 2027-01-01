using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Earth;
using AxiomSharp.Units;
using Xunit;

namespace AxiomSharp.Earth.Tests;

public class ApproximateTextTests
{
    private static RhumbPath Path() => Ellipsoid.Wgs84.Rhumb(new(50.Degrees(), 5.Degrees()), new(58.Degrees(), 40.Degrees()), digits: 6);

    [Fact]
    public void A_rounded_distance_is_printed_as_an_approximate_decimal()
    {
        var distance = Path().Distance;
        var text = distance.ToString();
        Assert.StartsWith("≈ ", text);
        Assert.EndsWith(" m", text);
        Assert.DoesNotContain("/", text);
        // the text is the value to six decimals; value and equality are those of the number
        var printed = decimal.Parse(text[2..^2], System.Globalization.CultureInfo.InvariantCulture);
        Assert.Equal(distance.Evaluate().ToDouble(), (double)printed, 1e-5);
        Assert.True(distance.Equals(Expression.Constant(distance.Evaluate())));
        var quantity = distance.ToQuantity();
        Assert.True(quantity.IsApproximate);
        Assert.Equal(text, quantity.ToString());
        Assert.StartsWith("≈ ", (2 * quantity).ToString());
    }

    [Fact]
    public void Exact_quantities_keep_their_fraction()
    {
        var third = new AxiomSharp.Units.Core.Quantity(new Rational(1, 3), "m");
        Assert.False(third.IsApproximate);
        Assert.Equal("1/3 m", third.ToString());
        Assert.Equal("2 m", new AxiomSharp.Units.Core.Quantity(4, "m^2").Sqrt().ToString());
        Assert.StartsWith("≈ 1.41421356", new AxiomSharp.Units.Core.Quantity(2, "m^2").Sqrt().ToString());
    }

    // the decimals of a rounding count from the unit it was computed in; in a far larger unit the value must not read as 0
    [Fact]
    public void A_tiny_approximation_does_not_read_as_zero()
    {
        var root = new AxiomSharp.Units.Core.Quantity(2, "m^2").Sqrt();
        var tiny = root * new AxiomSharp.Units.Core.Quantity(new Rational(1, System.Numerics.BigInteger.Pow(10, 30)), "1");
        Assert.Equal("≈ 1.41421E-30 m", tiny.ToString());
        Assert.StartsWith(@"\approx 1.41421 \cdot 10^{-30}", tiny.ToLatex());
        Assert.StartsWith("≈ -1.41421E-30", (-1 * tiny).ToString());
    }
}
