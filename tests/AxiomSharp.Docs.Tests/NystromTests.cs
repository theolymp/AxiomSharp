using AxiomSharp.Core.Expressions;
using AxiomSharp.FunctionalAnalysis;

namespace AxiomSharp.Docs.Tests;

/// <summary>Nyström approximation of integral operators with non-polynomial kernels; exact values derived in the comments.</summary>
public class NystromTests
{
    private static readonly Expression X = Expression.Variable("x");
    private static readonly Expression Y = Expression.Variable("y");

    private static void Near(Rational expected, Rational actual, Rational tolerance) =>
        Assert.True(Rational.Abs(expected - actual) < tolerance, $"expected {expected.ToDouble()}, got {actual.ToDouble()}");

    [Fact]
    public void Rank_one_exponential_kernel()
    {
        // K = e^{x+y} = e^x e^y on [0, 1]: T f = <f, e^y> e^x, the only non-zero eigenvalue is ||e^x||^2 = (e^2 - 1)/2 = norm
        var t = new IntegralOperator(Expression.Exp(X + Y), 0, 1);
        Assert.False(t.IsDegenerate);
        var n = t.Nystrom(16);
        Assert.True(n.IsSymmetric);
        var expected = (RationalMath.Exp(2) - 1) / 2;
        var tol = new Rational(1, BigInteger.Pow(10, 20));
        Near(expected, n.Eigenvalues[0], tol);
        Near(0, n.Eigenvalues[1], tol);
        Near(expected, n.OperatorNorm, tol);
    }

    [Fact]
    public void Cosine_kernel_has_a_double_eigenvalue_pi()
    {
        // cos(x - y) = cos x cos y + sin x sin y on [-pi, pi]: T cos = pi cos, T sin = pi sin, all other eigenvalues 0
        var pi = RationalMath.Pi();
        var n = new IntegralOperator(Expression.Cos(X - Y), -pi, pi).Nystrom(24);
        var tol = new Rational(1, BigInteger.Pow(10, 12));
        Near(pi, n.Eigenvalues[0], tol);
        Near(pi, n.Eigenvalues[1], tol);
        Near(0, n.Eigenvalues[2], tol);
    }

    [Fact]
    public void Non_symmetric_kernel_gives_singular_values()
    {
        // K = e^x y on [0, 1] has rank one: ||T|| = ||e^x|| ||y|| = sqrt((e^2 - 1)/2) sqrt(1/3)
        var n = new IntegralOperator(Expression.Exp(X) * Y, 0, 1).Nystrom(16);
        Assert.False(n.IsSymmetric);
        Assert.Empty(n.Eigenvalues);
        var expected = RationalMath.Sqrt((RationalMath.Exp(2) - 1) / 6);
        Near(expected, n.OperatorNorm, new Rational(1, BigInteger.Pow(10, 20)));
    }
}
