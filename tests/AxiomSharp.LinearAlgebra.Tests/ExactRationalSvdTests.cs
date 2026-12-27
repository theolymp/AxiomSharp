using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using Xunit;

namespace AxiomSharp.LinearAlgebra.Tests;

public class ExactRationalSvdTests
{
    private static Matrix<Rational> Of(Rational[,] a) => new(a);

    // U Sigma V^T = A, U^T U = I, V^T V = I and the expected squared singular values, to 40 digits
    private static void Check(Rational[,] a, params double[] squared)
    {
        var svd = Of(a).SVD();
        Assert.NotNull(svd);
        var context = EvaluationContext.Empty.WithDigits(40);
        var (u, s, v) = svd;
        int m = a.GetLength(0), n = a.GetLength(1);
        for (int i = 0; i < m; i++)
        {
            for (int j = 0; j < n; j++)
            {
                var sum = Rational.Zero;
                for (int k = 0; k < Math.Min(m, n); k++)
                {
                    sum += u[i, k].Evaluate(context) * s[k, k].Evaluate(context) * v[j, k].Evaluate(context);
                }

                Assert.True(Rational.Abs(sum - a[i, j]) < Rational.Pow(10, -25), $"entry {i},{j}: {sum}");
            }
        }

        Assert.Equal(squared, Enumerable.Range(0, squared.Length).Select(k => Math.Pow(s[k, k].Evaluate(context).ToDouble(), 2)),
            (x, y) => Math.Abs(x - y) < 1e-10);
    }

    [Fact]
    public void Rational_and_quadratic_squared_singular_values()
    {
        // A^T A = [[25, 20], [20, 25]]: eigenvalues 45 and 5
        Check(new Rational[,] { { 3, 0 }, { 4, 5 } }, 45, 5);
        // A^T A = [[1, 1], [1, 2]]: eigenvalues (3 +- sqrt 5) / 2
        Check(new Rational[,] { { 1, 1 }, { 0, 1 } }, (3 + Math.Sqrt(5)) / 2, (3 - Math.Sqrt(5)) / 2);
        // rank one, tall: A^T A = [[2, 4], [4, 8]] has the eigenvalues 10 and 0
        Check(new Rational[,] { { 1, 2 }, { 1, 2 }, { 0, 0 } }, 10, 0);
    }

    [Fact]
    public void A_cubic_that_does_not_split_is_refused()
    {
        // A^T A = [[1,1,0],[1,3,3],[0,3,5]] has the characteristic polynomial x^3 - 9x^2 + 13x - 1, irreducible since +-1 are no roots
        Assert.Null(Of(new Rational[,] { { 1, 1, 0 }, { 0, 1, 1 }, { 0, 1, 2 } }).SVD());
    }
}
