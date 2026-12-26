using System.Numerics;
using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Solving;

namespace AxiomSharp.AlgebraicStructures.Tests;

/// <summary>
/// The modular computation over Q against hand-derived bases and against the exact algorithm, which runs while a worked
/// solution is recorded (<see cref="Steps.Capture{T}(Func{T})"/>).
/// </summary>
public class GroebnerModularTests
{
    private static IReadOnlyList<MultivariatePolynomial<Rational>> Modular(params MultivariatePolynomial<Rational>[] f)
    {
        Assert.True(Groebner.TryModularBasis((MultivariatePolynomialRing<Rational>)f[0].Ring, f, GroebnerAlgorithm.Buchberger, out var basis));
        Assert.Equal(basis, Groebner.Basis(f, GroebnerAlgorithm.Modular));
        return basis;
    }

    [Fact]
    public void UnluckyPrime_IsOutvoted()
    {
        // (x + y) - (x + (p + 1) y) = -p y with p = 2^31 - 1, the first prime tried: over Q the ideal is <x, y>, but modulo p
        // both generators coincide and the image is <x + y>
        var ring = new MultivariatePolynomialRing("x", "y");
        var (x, y) = (ring.Variable("x"), ring.Variable("y"));
        Assert.Equal(new[] { y, x }, Modular(x + y, x + (new Rational(int.MaxValue) + 1) * y));
    }

    [Fact]
    public void LargeCoefficients_NeedSeveralPrimes()
    {
        // the leading monomials x and y^2 are coprime, so the generators are the reduced basis (the tail of x - c y has no
        // term divisible by y^2); 10^40 / 3 needs more than 8 primes of 31 bits to be reconstructed
        var ring = new MultivariatePolynomialRing("x", "y");
        var (x, y) = (ring.Variable("x"), ring.Variable("y"));
        var large = new Rational(BigInteger.Pow(10, 40), 3);
        Assert.Equal(new[] { x - large * y, y * y - new Rational(7, 11) }, Modular(x - large * y, y * y - new Rational(7, 11)));
    }

    [Fact]
    public void WholeRing_IsOne()
    {
        // (xy - 1) - (xy - 2) = 1
        var ring = new MultivariatePolynomialRing("x", "y");
        var (x, y) = (ring.Variable("x"), ring.Variable("y"));
        Assert.Equal(new[] { ring.One }, Modular(x * y - 1, x * y - 2));
    }

    [Theory]
    [InlineData("grevlex")]
    [InlineData("grlex")]
    [InlineData("lex")]                    // not degree-compatible: the request falls back to the exact algorithm
    [InlineData("elimination")]
    public void SameBasisAsTheExactAlgorithm(string order)
    {
        var o = order switch
        {
            "grevlex" => MonomialOrder.GradedReverseLex,
            "grlex" => MonomialOrder.GradedLex,
            "lex" => MonomialOrder.Lex,
            _ => MonomialOrder.Elimination(1),
        };
        var ring = new MultivariatePolynomialRing(o, "x", "y", "z");
        var (x, y, z) = (ring.Variable("x"), ring.Variable("y"), ring.Variable("z"));
        MultivariatePolynomial<Rational>[][] systems =
        [
            [x + y + z, x * y + y * z + z * x, x * y * z - 1],          // cyclic, three variables
            [x * x + 2 * y * y + 2 * z * z - x, 2 * x * y + 2 * y * z - y, x + 2 * y + 2 * z - 1],   // Katsura-like
            [3 * x * y - new Rational(5, 7) * z, x * z - y * y + 4],    // positive dimension, not homogeneous
            [x * x - y * z, x * y - z * z],                             // homogeneous
        ];
        foreach (var f in systems)
        {
            var exact = Steps.Capture(() => Groebner.Basis(f)).Value;
            Assert.Equal(exact, Groebner.Basis(f, GroebnerAlgorithm.Modular));
            if (order is "grevlex" or "grlex")
            {
                Assert.Equal(exact, Modular(f));
            }

            Assert.True(Groebner.IsGroebnerBasis(exact));
        }
    }
}
