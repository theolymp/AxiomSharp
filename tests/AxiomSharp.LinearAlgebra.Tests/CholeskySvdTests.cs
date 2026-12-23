using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.LinearAlgebra.Tests;

/// <summary>Generic LDLT / Cholesky and SVD of Matrix&lt;T&gt;. Expected values are worked by hand (see comments).</summary>
public class CholeskySvdTests
{
    private static Matrix<Rational> Q(params Rational[][] rows) => Matrix<Rational>.FromRows(rows);
    private static Matrix<double> D(params double[][] rows) => Matrix<double>.FromRows(rows);

    private static void AssertClose(Matrix<double> expected, Matrix<double> actual, double tol = 1e-12)
    {
        Assert.Equal((expected.Rows, expected.Columns), (actual.Rows, actual.Columns));
        for (int i = 0; i < expected.Rows; i++)
        {
            for (int j = 0; j < expected.Columns; j++)
            {
                Assert.True(Math.Abs(expected[i, j] - actual[i, j]) <= tol, $"[{i},{j}] {expected[i, j]} vs {actual[i, j]}");
            }
        }
    }

    private static void AssertValues(double[] expected, IEnumerable<double> actual)
    {
        var a = actual.ToArray();
        Assert.Equal(expected.Length, a.Length);
        for (int i = 0; i < a.Length; i++)
        {
            Assert.Equal(expected[i], a[i], 1e-12);
        }
    }

    [Fact]
    public void RationalLdltOfTextbookMatrix()
    {
        // The classic Cholesky example A = [[4,12,-16],[12,37,-43],[-16,-43,98]] has L_chol = [[2,0,0],[6,1,0],[-8,5,3]];
        // L_chol = L diag(sqrt d): d = diag(L_chol)^2 = (4, 1, 9), unit L = columns of L_chol divided by the diagonal.
        var a = Q([4, 12, -16], [12, 37, -43], [-16, -43, 98]);
        var f = a.Ldlt();
        Assert.Equal(Q([1, 0, 0], [3, 1, 0], [-4, 5, 1]), f.L);
        Assert.Equal<Rational[]>([4, 1, 9], [.. f.D]);
        Assert.True(f.IsPositiveDefinite);
        Assert.True(a.IsPositiveDefinite);
        Assert.Equal(a, f.L * f.DiagonalMatrix * f.L.T);
    }

    [Fact]
    public void RationalCholeskyIsExact()
    {
        // Perfect square pivots (4, 1, 9): L = unit L times diag(2, 1, 3) is rational.
        var l = Q([4, 12, -16], [12, 37, -43], [-16, -43, 98]).Cholesky();
        Assert.Equal(AxiomSharp.LinearAlgebra.Matrix.Parse("[[2, 0, 0], [6, 1, 0], [-8, 5, 3]]"), l);

        // [[2,1],[1,2]]: d = (2, 3/2) and l21 = 1/2, so L = [[sqrt 2, 0], [sqrt 2 / 2, sqrt(3/2)]].
        var s = Q([2, 1], [1, 2]).Cholesky();
        var root2 = Expression.Sqrt(Expression.Constant(new Rational(2)));
        Assert.Equal(root2, s[0, 0]);
        Assert.Equal(Expression.Constant(Rational.Zero), s[0, 1]);
        Assert.Equal(Expression.Constant(new Rational(1, 2)) * root2, s[1, 0]);
        Assert.Equal(Expression.Sqrt(Expression.Constant(new Rational(3, 2))), s[1, 1]);
    }

    [Fact]
    public void RationalCholeskyRejectsOtherMatrices()
    {
        Assert.Throws<InvalidOperationException>(() => Q([1, 2], [2, 1]).Cholesky());   // indefinite
        Assert.Throws<InvalidOperationException>(() => Q([1, 1], [1, 1]).Cholesky());   // semidefinite
        Assert.Throws<InvalidOperationException>(() => Q([0, 1], [1, 0]).Cholesky());   // 2 x 2 pivot block
        Assert.Throws<ArgumentException>(() => Q([1, 2], [3, 4]).Cholesky());           // not symmetric
    }

    [Fact]
    public void RationalLdltKeepsFractions()
    {
        // [[4,2],[2,3]]: d1 = 4, l21 = 2/4 = 1/2, d2 = 3 - (1/2)^2 * 4 = 2.
        var f = Q([4, 2], [2, 3]).Ldlt();
        Assert.Equal(Q([1, 0], [new Rational(1, 2), 1]), f.L);
        Assert.Equal<Rational[]>([4, 2], [.. f.D]);
    }

    [Fact]
    public void LdltDetectsIndefiniteAndSemidefinite()
    {
        // [[1,2],[2,1]]: d2 = 1 - 2^2 = -3 < 0 (eigenvalues 3 and -1).
        var indefinite = Q([1, 2], [2, 1]);
        Assert.Equal<Rational[]>([1, -3], [.. indefinite.Ldlt().D]);
        Assert.False(indefinite.IsPositiveDefinite);
        // [[1,1],[1,1]]: d2 = 1 - 1 = 0, positive semidefinite but not definite.
        var semi = Q([1, 1], [1, 1]);
        Assert.Equal<Rational[]>([1, 0], [.. semi.Ldlt().D]);
        Assert.False(semi.IsPositiveDefinite);
        // [[0,1],[1,0]] has no diagonal D: one 2x2 block, eigenvalues 1 and -1
        var swap = Q([0, 1], [1, 0]).Ldlt();
        Assert.Equal(Q([0, 1], [1, 0]), swap.DiagonalMatrix);
        Assert.Equal((1, 1, 0), swap.Inertia);
        Assert.False(swap.IsPositiveDefinite);
    }

    [Fact]
    public void PivotedLdltReproducesTheMatrix()
    {
        // random symmetric matrices with many zeros and low rank: P A P^T = L D L^T exactly, and the inertia agrees with the eigenvalues
        var random = new Random(5);
        for (int round = 0; round < 200; round++)
        {
            int n = random.Next(1, 7);
            var q = new Rational[n, n];
            var r = new double[n, n];
            for (int i = 0; i < n; i++)
            {
                for (int j = 0; j <= i; j++)
                {
                    int v = random.Next(3) == 0 ? random.Next(-3, 4) : 0;
                    if (i == j && round % 2 == 0)
                    {
                        v = 0;
                    }

                    (q[i, j], q[j, i], r[i, j], r[j, i]) = (v, v, v, v);
                }
            }

            Matrix<Rational> a = new(q);
            Matrix<double> b = new(r);
            var f = a.Ldlt();
            Assert.Equal(f.P * a * f.P.T, f.L * f.DiagonalMatrix * f.L.T);
            var g = b.Ldlt();
            var gap = g.P * b * g.P.T - g.L * g.DiagonalMatrix * g.L.T;
            Assert.All(gap.AsSpan().ToArray(), x => Assert.Equal(0, x, 1e-12));
            var values = b.SymmetricEigen().Values;
            Assert.Equal((values.Count(v => v > 1e-9), values.Count(v => v < -1e-9), values.Count(v => Math.Abs(v) <= 1e-9)), f.Inertia);
        }
    }

    [Fact]
    public void LdltRejectsNonSymmetricMatrices()
    {
        var a = Q([1, 2], [3, 4]);
        Assert.Throws<ArgumentException>(() => a.Ldlt());
        Assert.False(a.IsPositiveDefinite);
        Assert.Throws<ArgumentException>(() => D([1, 2], [3, 4]).Cholesky());
    }

    [Fact]
    public void NumericCholeskyMatchesTextbookFactor()
    {
        // Same matrix as above: L = [[2,0,0],[6,1,0],[-8,5,3]], checked by multiplying out: row 3 . row 3 = 64 + 25 + 9 = 98.
        var a = D([4, 12, -16], [12, 37, -43], [-16, -43, 98]);
        var l = a.Cholesky();
        AssertClose(D([2, 0, 0], [6, 1, 0], [-8, 5, 3]), l);
        AssertClose(a, l * l.T);
        var f = Matrix<float>.FromRows([4f, 2f], [2f, 3f]).Cholesky();       // [[2,0],[1,sqrt 2]]
        Assert.Equal(MathF.Sqrt(2), f[1, 1], 1e-6f);
    }

    [Fact]
    public void NumericCholeskyThrowsWhenNotPositiveDefinite()
    {
        var ex = Assert.Throws<InvalidOperationException>(() => D([1, 2], [2, 1]).Cholesky());
        Assert.Contains("positive definite", ex.Message);
        Assert.Throws<InvalidOperationException>(() => D([1, 1], [1, 1]).Cholesky());       // semidefinite
    }

    [Fact]
    public void SvdOfTriangularMatrix()
    {
        // A = [[3,0],[4,5]]: A^T A = [[25,20],[20,25]] has eigenvalues 45 and 5, so sigma = 3 sqrt 5, sqrt 5 (product = det = 15).
        var a = D([3, 0], [4, 5]);
        var svd = a.SVD();
        Assert.Equal(3 * Math.Sqrt(5), svd.S[0], 1e-12);
        Assert.Equal(Math.Sqrt(5), svd.S[1], 1e-12);
        AssertClose(a, svd.U * svd.Sigma * svd.V.T);
        AssertClose(Matrix<double>.Identity(2), svd.U.T * svd.U);
        AssertClose(Matrix<double>.Identity(2), svd.V.T * svd.V);
        Assert.Equal(3.0, svd.ConditionNumber, 1e-12);       // 3 sqrt5 / sqrt5
        Assert.Equal(3.0, a.ConditionNumber(), 1e-12);
        Assert.Equal(2, svd.Rank());
    }

    [Fact]
    public void SvdOfWideAndTallMatrices()
    {
        // A A^T = [[2,1],[1,2]] has eigenvalues 3 and 1, so sigma = sqrt 3, 1 (wide 2x3, thin form k = 2).
        var wide = D([1, 0, 1], [0, 1, 1]);
        var s = wide.SVD();
        AssertValues([Math.Sqrt(3), 1], s.S);
        Assert.Equal((2, 2), (s.U.Rows, s.U.Columns));
        Assert.Equal((3, 2), (s.V.Rows, s.V.Columns));
        AssertClose(wide, s.U * s.Sigma * s.V.T);
        AssertClose(Matrix<double>.Identity(2), s.V.T * s.V);
        // The transpose has the same singular values; U and V swap roles.
        var t = wide.T.SVD();
        AssertValues([Math.Sqrt(3), 1], t.S);
        AssertClose(wide.T, t.U * t.Sigma * t.V.T);
        AssertValues([Math.Sqrt(3), 1], wide.SingularValues());
    }

    [Fact]
    public void SvdOfRankDeficientMatrix()
    {
        // A = u v^T with u = (1,2,3), v = (1,2): the only non-zero singular value is |u||v| = sqrt 14 * sqrt 5 = sqrt 70.
        var a = D([1, 2], [2, 4], [3, 6]);
        var svd = a.SVD();
        Assert.Equal(Math.Sqrt(70), svd.S[0], 1e-12);
        Assert.Equal(0.0, svd.S[1], 1e-12);
        Assert.Equal(1, svd.Rank());
        Assert.Equal(double.PositiveInfinity, svd.ConditionNumber);
        AssertClose(a, svd.U * svd.Sigma * svd.V.T);
        AssertClose(Matrix<double>.Identity(2), svd.U.T * svd.U);          // the zero-sigma column is completed orthonormally
        Assert.Equal(2, svd.Rank(-1.0));                                    // a negative tolerance counts everything
    }

    [Fact]
    public void SvdSortsDescendingAndHandlesDiagonal()
    {
        // diag(2, -10, 4): singular values are the absolute values, sorted: 10, 4, 2.
        var d = D([2, 0, 0], [0, -10, 0], [0, 0, 4]);
        var svd = d.SVD();
        AssertValues([10, 4, 2], svd.S);
        Assert.Equal(5.0, svd.ConditionNumber, 1e-12);
        AssertClose(d, svd.U * svd.Sigma * svd.V.T);
        var f = Matrix<float>.FromRows([3f, 0f], [4f, 5f]).SVD();
        Assert.Equal(3f * MathF.Sqrt(5), f.S[0], 1e-4f);
    }

    [Fact]
    public void SquaredSingularValuesAreExactRationals()
    {
        // [[3,0],[4,5]]: A^T A = [[25,20],[20,25]], eigenvalues 25 +- 20 = 5, 45.
        var e = Q([3, 0], [4, 5]).SquaredSingularValues();
        Assert.Equal<Rational[]>([5, 45], [.. e.Values]);
        Assert.True(e.IsFullySplit);
        // [[1,1],[0,0]]: A^T A = [[1,1],[1,1]], eigenvalues 0 and 2 (rank 1).
        Assert.Equal<Rational[]>([0, 2], [.. Q([1, 1], [0, 0]).SquaredSingularValues().Values]);
        // [[1,0],[1,1]]: A^T A = [[2,1],[1,1]], char. poly l^2 - 3l + 1 has no rational root: sigma^2 = (3 +- sqrt 5)/2.
        var irr = Q([1, 0], [1, 1]).SquaredSingularValues();
        Assert.False(irr.IsFullySplit);
        Assert.Empty(irr.Eigenspaces);
    }

    [Fact]
    public void HalfIsIeeeFloatingPointSoCholeskyAndConditionNumberWork()
    {
        // Half is an IEEE 754 binary floating-point type, so the generic Cholesky and SVD members apply to it too.
        // A = [[4, 2], [2, 5]] has the exact factor L = [[2, 0], [1, 2]]: L L^T = [[4, 2], [2, 1 + 4]].
        var a = Matrix<Half>.FromRows([(Half)4.0, (Half)2.0], [(Half)2.0, (Half)5.0]);
        var l = a.Cholesky();
        Assert.Equal((double)2, (double)l[0, 0]);
        Assert.Equal((double)0, (double)l[0, 1]);
        Assert.Equal((double)1, (double)l[1, 0]);
        Assert.Equal((double)2, (double)l[1, 1]);

        // diag(4, 1) has singular values 4 and 1, so the condition number is 4 (Half is coarse: compare with a tolerance)
        var d = Matrix<Half>.FromRows([(Half)4.0, (Half)0.0], [(Half)0.0, (Half)1.0]);
        Assert.True(Math.Abs((double)d.ConditionNumber() - 4.0) < 0.01);
    }
}
