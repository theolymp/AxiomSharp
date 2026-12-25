using AxiomSharp.Control;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Control.Tests;

public class DiscreteDigitsTests
{
    private static readonly Rational Tiny = Rational.Pow(new Rational(1, 10), 10);

    [Fact]
    public void FrequencyZeroIsExact()
    {
        // theta = 0 gives z = 1, so H(1) = 1/(1 + 2) = 1/3 exactly, not rounded to the digits
        var h = DiscreteTransferFunction.Of([1], [1, 2], new Rational(1, 7)).FrequencyResponseAt(0, 10);
        Assert.Equal(new Rational(1, 3), h.Re);
        Assert.True(h.Im.IsZero);
    }

    [Theory]
    [InlineData(12)]
    [InlineData(20)]
    public void DigitsHoldNextToAPole(int exponent)
    {
        // 1/(z - 1) at z = e^{j t}: e^{jt} - 1 = 2j sin(t/2) e^{jt/2}, so H = -1/2 - (j/2) cot(t/2) = -1/2 - j (1/t - t/12 - ...)
        var t = Rational.Pow(new Rational(1, 10), exponent);
        var h = DiscreteTransferFunction.Of([1], [1, -1], 1).FrequencyResponseAt(t, 10);
        Assert.True(Rational.Abs(h.Re + new Rational(1, 2)) < Tiny);
        Assert.True(Rational.Abs(h.Im + Rational.One / t - t / 12) < Tiny);
    }
}
