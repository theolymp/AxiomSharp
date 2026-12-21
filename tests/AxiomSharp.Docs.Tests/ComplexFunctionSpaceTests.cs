using AxiomSharp.Core.Expressions;
using AxiomSharp.FunctionalAnalysis;

namespace AxiomSharp.Docs.Tests;

/// <summary>Complex function spaces and improper inner products; reference values are integrated by hand in the comments.</summary>
public class ComplexFunctionSpaceTests
{
    private static readonly Expression X = Expression.Variable("x");
    private static readonly Rational Tol = new(1, BigInteger.Pow(10, 25));

    private static Expression C(int n) => n;

    private static void Near(ComplexOf<Rational> expected, ComplexOf<Rational> actual)
    {
        var d = expected - actual;
        Assert.True((d * d.Conjugate()).Re < Tol * Tol, $"expected {expected}, got {actual}");
    }

    [Fact]
    public void Hermitian_inner_product_of_polynomials_is_exact()
    {
        // f = x + i x^2, g = 1 + i x on [0, 1]: f conj(g) = (x + i x^2)(1 - i x) = x + x^3, integral 1/2 + 1/4 = 3/4
        var h = new ComplexFunctionHilbertSpace("x", C(0), C(1));
        var f = new ComplexFunction(X, X * X);
        var g = new ComplexFunction(C(1), X);
        Assert.Equal(new ComplexOf<Rational>(new Rational(3, 4)), h.InnerProduct(f, g));
        // <i x, 1> = i/2 and <1, i x> = -i/2 (conjugate symmetry)
        var ix = new ComplexFunction(C(0), X);
        var one = ComplexFunction.FromReal(C(1));
        Assert.Equal(new ComplexOf<Rational>(Rational.Zero, new Rational(1, 2)), h.InnerProduct(ix, one));
        Assert.Equal(new ComplexOf<Rational>(Rational.Zero, new Rational(-1, 2)), h.InnerProduct(one, ix));
        // ||x + i x^2||^2 = int x^2 + x^4 = 1/3 + 1/5 = 8/15
        Assert.Equal(new Rational(8, 15), h.NormSquared(f));
    }

    [Fact]
    public void Gram_Schmidt_with_complex_coefficients()
    {
        // {1, x + i} on [0, 1]: <x + i, 1> = 1/2 + i, so w_1 = x + i - (1/2 + i) = x - 1/2
        var h = new ComplexFunctionHilbertSpace("x", C(0), C(1));
        var basis = h.GramSchmidtOrthogonal([ComplexFunction.FromReal(C(1)), new ComplexFunction(X, C(1))]);
        Assert.Equal(2, basis.Length);
        Assert.Equal(new ComplexOf<Rational>(new Rational(1, 2)), basis[1].Evaluate(("x", 1)));
        Assert.Equal(new ComplexOf<Rational>(new Rational(-1, 2)), basis[1].Evaluate(("x", 0)));
        Assert.True(h.AreOrthogonal(basis[0], basis[1]));
    }

    [Fact]
    public void Complex_exponentials_are_orthogonal_and_give_the_Fourier_coefficients_of_x()
    {
        // on [-pi, pi]: <e^{ikx}, e^{imx}> = 2 pi delta_km; c_k = (1/2pi) int x e^{-ikx} dx = i (-1)^k / k
        var h = new ComplexFunctionHilbertSpace("x", -Expression.Pi, Expression.Pi);
        var e1 = ComplexFunction.Exponential(1, X);
        var e2 = ComplexFunction.Exponential(2, X);
        Near(new ComplexOf<Rational>(2 * RationalMath.Pi()), h.InnerProduct(e1, e1));
        Near(ComplexOf<Rational>.Zero, h.InnerProduct(e1, e2));
        var c = h.FourierCoefficients(ComplexFunction.FromReal(X),
            [ComplexFunction.Exponential(1, X), ComplexFunction.Exponential(-1, X), ComplexFunction.Exponential(2, X)]);
        Near(new ComplexOf<Rational>(Rational.Zero, -1), c[0]);
        Near(new ComplexOf<Rational>(Rational.Zero, 1), c[1]);
        Near(new ComplexOf<Rational>(Rational.Zero, new Rational(1, 2)), c[2]);
    }

    [Fact]
    public void Improper_inner_products_with_the_Laguerre_weight()
    {
        // int_0^inf x^k e^{-x} dx = k!: <1, 1> = 1, <x, 1> = 1, <x, x> = 2
        var ip = new ExpressionInnerProduct("x", C(0), ExpressionInnerProduct.PositiveInfinity, Expression.Exp(-X));
        Assert.Equal(Rational.One, ip.Compute(C(1), C(1)));
        Assert.Equal(Rational.One, ip.Compute(X, C(1)));
        Assert.Equal(new Rational(2), ip.Compute(X, X));
        // int_{-inf}^0 e^{x} dx = 1
        var left = new ExpressionInnerProduct("x", ExpressionInnerProduct.NegativeInfinity, C(0), Expression.Exp(X));
        Assert.Equal(Rational.One, left.Compute(C(1), C(1)));
        // int_0^inf 1 dx diverges
        var divergent = new ExpressionInnerProduct("x", C(0), ExpressionInnerProduct.PositiveInfinity);
        Assert.Throws<ArgumentException>(() => divergent.Compute(C(1), C(1)));
    }
}
