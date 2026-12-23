using System.Numerics;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.LinearAlgebra.Tests;

/// <summary>Denesting of square roots $\sqrt{a + b\sqrt d}$ in singular values and orthonormal eigenvectors.</summary>
public class DenestingTests
{
    private static readonly Rational Tol = new(1, BigInteger.Pow(10, 25));
    private static readonly EvaluationContext Ctx = EvaluationContext.Empty.WithDigits(40);

    private static Matrix M(int[,] a)
    {
        var e = new Expression[a.GetLength(0), a.GetLength(1)];
        for (int i = 0; i < e.GetLength(0); i++)
        {
            for (int j = 0; j < e.GetLength(1); j++)
            {
                e[i, j] = Expression.Constant(new Rational(a[i, j]));
            }
        }

        return new Matrix(e);
    }

    /// <summary>Depth of nested square roots: sqrt(2) has depth 1, sqrt(1 + sqrt 2) depth 2.</summary>
    private static int RootDepth(Expression e) => e switch
    {
        PowerExpression p when p.Exponent is ConstantExpression { Value: var v } && !v.Denominator.IsOne
            => 1 + RootDepth(p.Base),
        BinaryExpression b => Math.Max(RootDepth(b.Left), RootDepth(b.Right)),
        NegateExpression n => RootDepth(n.Operand),
        FunctionExpression f => RootDepth(f.Argument),
        _ => 0,
    };

    [Fact]
    public void SingularValues_OfShear_AreDenested()
    {
        // A = [[1,2],[0,1]]: A^T A = [[1,2],[2,5]] has trace 6 and determinant 1, eigenvalues 3 +- 2 sqrt2.
        // sqrt(3 + 2 sqrt2) = 1 + sqrt2 since (1 + sqrt2)^2 = 3 + 2 sqrt2; likewise sqrt(3 - 2 sqrt2) = sqrt2 - 1.
        var svd = Decompositions.SingularValueDecomposition(M(new[,] { { 1, 2 }, { 0, 1 } }));
        var sqrt2 = RationalMath.Sqrt(2, 40);
        Assert.Equal(1, RootDepth(svd.Sigma[0, 0]));
        Assert.Equal(1, RootDepth(svd.Sigma[1, 1]));
        Assert.True(Rational.Abs(svd.Sigma[0, 0].Evaluate(Ctx) - (1 + sqrt2)) < Tol);
        Assert.True(Rational.Abs(svd.Sigma[1, 1].Evaluate(Ctx) - (sqrt2 - 1)) < Tol);
    }

    [Fact]
    public void SingularValues_OfFibonacciMatrix_AreTheGoldenRatioAndItsInverse()
    {
        // A = [[1,1],[1,0]] is symmetric with eigenvalues phi = (1 + sqrt5)/2 and -1/phi, so the singular values are
        // phi and 1/phi = (sqrt5 - 1)/2; A^T A has eigenvalues (3 +- sqrt5)/2 and (3/2)^2 - (1/2)^2 5 = 1 is a square.
        var svd = Decompositions.SingularValueDecomposition(M(new[,] { { 1, 1 }, { 1, 0 } }));
        var sqrt5 = RationalMath.Sqrt(5, 40);
        Assert.Equal(1, RootDepth(svd.Sigma[0, 0]));
        Assert.Equal(1, RootDepth(svd.Sigma[1, 1]));
        Assert.True(Rational.Abs(svd.Sigma[0, 0].Evaluate(Ctx) - (1 + sqrt5) / 2) < Tol);
        Assert.True(Rational.Abs(svd.Sigma[1, 1].Evaluate(Ctx) - (sqrt5 - 1) / 2) < Tol);
        // U Sigma V^T reproduces A
        var product = svd.U * svd.Sigma * svd.V.Transpose();
        for (int i = 0; i < 2; i++)
        {
            for (int j = 0; j < 2; j++)
            {
                Assert.True(Rational.Abs(product[i, j].Evaluate(Ctx) - (i + j < 2 ? 1 : 0)) < Tol);
            }
        }
    }
}
