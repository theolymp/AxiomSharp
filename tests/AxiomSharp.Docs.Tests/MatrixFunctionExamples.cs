using System.Numerics;
using AxiomSharp.LinearAlgebra;

namespace AxiomSharp.Docs.Tests;

/// <summary>Samples for docs/modules/linear-algebra.md: matrix sine, cosine, square root, powers and logarithm.</summary>
public class MatrixFunctionExamples
{
    private static readonly EvaluationContext Ctx = EvaluationContext.Empty.WithDigits(40);
    private static readonly Rational Tol = new(1, BigInteger.Pow(10, 25));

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

    [Fact]
    public void MatrixFunctionsSample()
    {
        #region MatrixFunctions
        var t = Expression.Variable("t");
        var a = M(new[,] { { 0, 1 }, { -1, 0 } });           // A^2 = -I, eigenvalues +-i
        Matrix cos = MatrixFunctions.Cos(a, t);              // cosh(t) I
        Matrix sin = MatrixFunctions.Sin(a, t);              // sinh(t) A

        Matrix root = MatrixFunctions.Sqrt(M(new[,] { { 5, 4 }, { 4, 5 } }));    // [[2, 1], [1, 2]]
        Matrix block = MatrixFunctions.Sqrt(M(new[,] { { 4, 1 }, { 0, 4 } }));   // [[2, 1/4], [0, 2]]
        Matrix log = MatrixFunctions.Log(M(new[,] { { 1, 1 }, { 0, 1 } }));      // [[0, 1], [0, 0]]
        Matrix inverse = MatrixFunctions.Power(M(new[,] { { 2, 1 }, { 1, 1 } }), -1);  // [[1, -1], [-1, 2]]
        Matrix quarterTurn = MatrixFunctions.Log(a);         // [[0, pi/2], [-pi/2, 0]]
        #endregion

        var ctx = Ctx.With("t", new Rational(1, 2));
        var cosh = RationalMath.Cosh(new Rational(1, 2), 40);
        var sinh = RationalMath.Sinh(new Rational(1, 2), 40);
        Assert.True(Rational.Abs(cos[0, 0].Evaluate(ctx) - cosh) < Tol);
        Assert.True(Rational.Abs(cos[0, 1].Evaluate(ctx)) < Tol);
        Assert.True(Rational.Abs(sin[0, 1].Evaluate(ctx) - sinh) < Tol);
        Assert.Equal(new Rational(1), root[0, 1].Evaluate(Ctx));
        Assert.Equal(new Rational(2), root[1, 1].Evaluate(Ctx));
        Assert.Equal(new Rational(1, 4), block[0, 1].Evaluate(Ctx));
        Assert.Equal(new Rational(1), log[0, 1].Evaluate(Ctx));
        Assert.Equal(Rational.Zero, log[0, 0].Evaluate(Ctx));
        Assert.Equal(new Rational(-1), inverse[0, 1].Evaluate(Ctx));
        Assert.Equal(new Rational(2), inverse[1, 1].Evaluate(Ctx));
        // [[0,1],[-1,0]] is the rotation by -90 degrees = e^{(pi/2) B} with B = [[0,1],[-1,0]] itself
        Assert.True(Rational.Abs(quarterTurn[0, 1].Evaluate(Ctx) - RationalMath.Pi(40) / 2) < Tol);
    }

    [Fact]
    public void Denesting()
    {
        #region Denesting
        // A^T A = [[1, 2], [2, 5]] has the eigenvalues 3 +- 2 sqrt2
        var svd = Decompositions.SingularValueDecomposition(M(new[,] { { 1, 2 }, { 0, 1 } }));
        Expression sigma1 = svd.Sigma[0, 0];     // 1 + sqrt2 instead of sqrt(3 + 2 sqrt2)
        Expression sigma2 = svd.Sigma[1, 1];     // sqrt2 - 1
        #endregion

        var sqrt2 = RationalMath.Sqrt(2, 40);
        Assert.True(Rational.Abs(sigma1.Evaluate(Ctx) - (1 + sqrt2)) < Tol);
        Assert.True(Rational.Abs(sigma2.Evaluate(Ctx) - (sqrt2 - 1)) < Tol);
        Assert.DoesNotContain("sqrt{3", LatexFormatter.Format(sigma1));
    }
}
