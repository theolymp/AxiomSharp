using AxiomSharp.Formulas.Calculus;

namespace AxiomSharp.Docs.Tests;

/// <summary>Samples for docs/modules/formulas.md (calculus facade: differentiation and integration).</summary>
public class FormulasExamples
{
    [Fact]
    public void ExtensionMethodDerivatives()
    {
        #region ExtensionMethodDerivatives
        var x = Expression.Variable("x");
        var y = Expression.Variable("y");

        // first derivative (power rule): (x^3)' = 3x^2
        Rational d1 = Expression.Pow(x, 3).DifferentiateStrict("x").Evaluate(x.Is(2));      // 12

        // fourth-order polynomial, second derivative: (x^4)'' = 12x^2
        Rational d2 = Expression.Pow(x, 4).DifferentiateStrict("x", 2).Evaluate(x.Is(2));   // 48

        // mixed partial derivative d^3/(dx dy^2) of x^2 y^3 = 2x * 6y = 72 at (2, 3)
        var mixed = (x * x * y * y * y)
            .PartialDerivative(new Dictionary<string, int> { ["x"] = 1, ["y"] = 2 });
        Rational d3 = mixed.Evaluate(("x", 2), ("y", 3));
        #endregion

        Assert.Equal(new Rational(12), d1);
        Assert.Equal(new Rational(48), d2);
        Assert.Equal(new Rational(72), d3);
    }

    [Fact]
    public void IndefiniteIntegralRoundTrip()
    {
        #region IndefiniteIntegralRoundTrip
        var x = Expression.Variable("x");

        // x^2 -> x^3/3 + C<n>; the constant of integration is a fresh variable
        Expression antiderivative = Expression.Pow(x, 2).IntegrateStrict("x");
        var constants = antiderivative.GetVariables().Where(v => v.StartsWith("C")).ToList();

        // differentiating again removes the constant: the round trip is x^2
        Expression back = antiderivative.DifferentiateStrict("x");
        Rational at3 = back.Evaluate(("x", 3));   // 9
        #endregion

        Assert.Single(constants);
        Assert.Equal(new Rational(9), at3);
    }

    [Fact]
    public void DefiniteIntegrals()
    {
        #region DefiniteIntegrals
        var x = Expression.Variable("x");

        // int_0^3 x^2 dx = 9
        Rational a = Expression.Pow(x, 2).DefiniteIntegral("x", 0, 3);

        // sums and constant factors: int_0^2 (3x^2 + 2x) dx = 8 + 4 = 12
        Rational b = (3 * Expression.Pow(x, 2) + 2 * x).DefiniteIntegral("x", 0, 2);

        // decimal bounds are converted to exact rationals: int_{1/2}^{3/2} 2x dx = 2
        var bounds = CalculusExtensions.Bounds("x", 0.5m, 1.5m);
        Rational c = (2 * x).DefiniteIntegral("x", bounds.LowerBound, bounds.UpperBound);
        #endregion

        Assert.Equal(new Rational(9), a);
        Assert.Equal(new Rational(12), b);
        Assert.Equal(new Rational(1, 2), bounds.LowerBound);
        Assert.Equal(new Rational(2), c);
    }

    [Fact]
    public void MultipleIntegralsAndLimits()
    {
        #region MultipleIntegralsAndLimits
        var x = Expression.Variable("x");
        var y = Expression.Variable("y");

        // iterated integral over x in [0,1], then y in [0,2]: int int x*y dx dy = (1/2) * 2 = 1
        Rational volume = (x * y).MultipleIntegral(
        [
            CalculusExtensions.Bounds("x", 0, 1),
            CalculusExtensions.Bounds("y", 0, 2),
        ]);

        // products and substitution: int_0^1 x e^(x^2) dx = (e - 1)/2
        Rational gauss = (x * Expression.Exp(x * x)).DefiniteIntegral("x", 0, 1);

        // a pole inside the interval is rejected: int_{-1}^{1} x^(-2) dx does not exist
        Action improper = () => Expression.Pow(x, -2).DefiniteIntegral("x", -1, 1);

        // a removable singularity is not a pole: (x^2 - 1)/(x - 1) = x + 1 for x != 1, so int_0^2 = 4
        Rational removable = ((x * x - 1) / (x - 1)).DefiniteIntegral("x", 0, 2);

        // no elementary antiderivative: the facade throws instead of returning a placeholder
        Action noRule = () => Expression.Sin(x * x).IntegrateStrict("x");

        // ... but an iterated integral falls back to adaptive Gauss-Kronrod quadrature for the remaining integrals:
        // int_0^1 int_0^1 sin(x^2) dx dy = int_0^1 sin(x^2) dx = 0.3102683017...
        Rational fresnel = Expression.Sin(x * x).MultipleIntegral(
        [
            CalculusExtensions.Bounds("x", 0, 1),
            CalculusExtensions.Bounds("y", 0, 1),
        ]);
        #endregion

        Assert.Equal(new Rational(1), volume);
        Assert.True(Rational.Abs(gauss - (RationalMath.E(30) - 1) / 2) < new Rational(1, 1_000_000_000_000_000_000));
        Assert.Throws<ArgumentException>(improper);
        Assert.Throws<NotSupportedException>(noRule);
        Assert.Equal(new Rational(4), removable);
        // sin(x^2) = sum (-1)^n x^(4n+2)/(2n+1)!, so int_0^1 = sum (-1)^n / ((2n+1)! (4n+3))
        double series = 0, factorial = 1;
        for (int n = 0; n < 15; n++)
        {
            factorial *= n == 0 ? 1 : (2 * n) * (2 * n + 1);
            series += (n % 2 == 0 ? 1 : -1) / (factorial * (4 * n + 3));
        }
        Assert.True(Math.Abs(fresnel.ToDouble() - series) < 1e-12);
    }
}
