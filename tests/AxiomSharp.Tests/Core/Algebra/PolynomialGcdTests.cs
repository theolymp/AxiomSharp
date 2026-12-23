using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.NumberSystems;
using Xunit;

namespace AxiomSharp.Tests.Core.Algebra;

public class PolynomialGcdTests
{
    [Fact]
    public void RationalGcd_AgreesWithExtendedEuclid()
    {
        var random = new Random(7);
        Polynomial<Rational> Next(int degree) => Polynomial.Of(Enumerable.Range(0, degree + 1)
            .Select(_ => new Rational(random.Next(-6, 7), random.Next(1, 5))).ToArray());

        for (int i = 0; i < 400; i++)
        {
            var common = Next(random.Next(0, 4));
            var a = Next(random.Next(0, 7)) * common;
            var b = Next(random.Next(0, 7)) * common;
            // The extended algorithm runs on rational coefficients and serves as independent reference.
            Assert.Equal(PolyMath.ExtendedGcd(a, b).Gcd, PolyMath.Gcd(a, b));
        }
    }

    [Fact]
    public void RationalGcd_CoefficientsDivisibleByTheTestPrime()
    {
        // p = 2^31 - 1 divides a leading coefficient, or makes coprime polynomials coincide modulo p.
        var p = new Rational(int.MaxValue);
        var x = Polynomial.X;

        Assert.Equal(x + 1, PolyMath.Gcd((p * x + 1) * (x + 1), (x + 2) * (x + 1)));
        Assert.Equal(Polynomial.Of(Rational.One), PolyMath.Gcd(x + 1, x + 1 + p));
    }
}
