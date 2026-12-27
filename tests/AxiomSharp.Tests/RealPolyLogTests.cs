using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Tests;

public class RealPolyLogTests
{
    private static void Near(Real expected, Real actual) => Assert.Equal(expected.ToString(35), actual.ToString(35));

    [Fact]
    public void KnownValuesOfTheDilogarithm()
    {
        // Euler: Li_2(1) = pi^2/6, Li_2(-1) = -pi^2/12, Li_2(1/2) = pi^2/12 - ln^2 2 / 2
        var piSquared = Real.Pi * Real.Pi;
        var ln2 = Real.Ln(2);
        Near(piSquared / 6, Real.PolyLog(2, 1));
        Near(-piSquared / 12, Real.PolyLog(2, -1));
        Near(piSquared / 12 - ln2 * ln2 / 2, Real.PolyLog(2, Real.One / 2));
    }

    [Fact]
    public void AnIrrationalArgumentUsesTheGoldenRatioValue()
    {
        // Landen: Li_2((3 - sqrt5)/2) = pi^2/15 - ln^2((1 + sqrt5)/2)
        var root5 = Real.Sqrt(5);
        var log = Real.Ln((1 + root5) / 2);
        Near(Real.Pi * Real.Pi / 15 - log * log, Real.PolyLog(2, (3 - root5) / 2));
    }

    [Fact]
    public void TheDuplicationFormulaHoldsForOrderThree()
    {
        // Li_3(x) + Li_3(-x) = Li_3(x^2) / 4 from the even terms of the series
        var x = Real.Sqrt(2) / 2;
        Near(Real.PolyLog(3, x * x) / 4, Real.PolyLog(3, x) + Real.PolyLog(3, -x));
    }

    [Fact]
    public void LowOrdersAreElementary()
    {
        // Li_1(1/2) = ln 2, Li_0(1/3) = 1/2, Li_-1(x) = x/(1-x)^2 gives 2 at 1/2 and -2/9 at -2
        Near(Real.Ln(2), Real.PolyLog(1, Real.One / 2));
        Near(Real.One / 2, Real.PolyLog(0, Real.One / 3));
        Near(2, Real.PolyLog(-1, Real.One / 2));
        Near(-Real.Of(new Rational(2)) / 9, Real.PolyLog(-1, -2));
    }

    [Fact]
    public void ArgumentsAboveOneAreRejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Real.PolyLog(2, Real.Sqrt(2)));
        Assert.Throws<ArgumentOutOfRangeException>(() => Real.PolyLog(1, 1));
    }

    [Fact]
    public void ExpressionsWithAPolylogarithmHaveARealValue()
    {
        var expression = Expression.PolyLog(2, Expression.Constant(new Rational(1, 3)));
        Near(Real.PolyLog(2, Real.One / 3), Real.FromExpression(expression));
    }
}
