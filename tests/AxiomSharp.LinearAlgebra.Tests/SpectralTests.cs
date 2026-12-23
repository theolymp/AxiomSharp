using System.Collections.Immutable;
using System.Numerics;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using Vector = AxiomSharp.LinearAlgebra.Vector;

namespace AxiomSharp.LinearAlgebra.Tests;

/// <summary>
/// Eigenvalues (real and complex), diagonalisation, definiteness, principal axes, Jordan form, matrix exponential, SVD,
/// pseudo-inverse and linear systems. Exact results are checked against their defining equations ($Av = \lambda v$,
/// $AP = PJ$, Moore-Penrose conditions) or values derived by hand in the comments.
/// </summary>
public class SpectralTests
{
    private static readonly Rational Tol = new(1, BigInteger.Pow(10, 20));
    private static readonly EvaluationContext Ctx = EvaluationContext.Empty.WithDigits(40);

    private static Expression C(int n) => Expression.Constant(new Rational(n));

    private static Matrix M(int[,] a)
    {
        var e = new Expression[a.GetLength(0), a.GetLength(1)];
        for (int i = 0; i < e.GetLength(0); i++)
        {
            for (int j = 0; j < e.GetLength(1); j++)
            {
                e[i, j] = C(a[i, j]);
            }
        }

        return new Matrix(e);
    }

    private static Vector V(params int[] a) => new([.. a.Select(C)]);
    private static Rational Val(Expression e) => e.Evaluate(Ctx);
    private static Rational Val(Expression e, EvaluationContext ctx) => e.Evaluate(ctx);

    private static AlgebraicNumber[] Mul(int[,] a, ImmutableArray<AlgebraicNumber> v)
    {
        var r = new AlgebraicNumber[a.GetLength(0)];
        for (int i = 0; i < r.Length; i++)
        {
            var s = AlgebraicNumber.Zero;
            for (int j = 0; j < v.Length; j++)
            {
                s += new Rational(a[i, j]) * v[j];
            }

            r[i] = s;
        }
        return r;
    }

    /// <summary>$Av = \lambda v$ exactly in $\mathbb{Q}(\sqrt d, i)$.</summary>
    private static void AssertEigenpairs(int[,] a, EigenSystem sys)
    {
        foreach (var e in sys.Eigenvalues.Where(x => x.IsExact))
        {
            Assert.Equal(e.GeometricMultiplicity, e.ExactEigenvectors.Length);
            foreach (var v in e.ExactEigenvectors)
            {
                Assert.Contains(v, x => !x.IsZero);
                var av = Mul(a, v);
                for (int i = 0; i < av.Length; i++)
                {
                    Assert.Equal(e.Exact!.Value * v[i], av[i]);
                }
            }
        }
    }

    private static void AssertClose(Matrix expected, Matrix actual, Rational? tol = null)
    {
        Assert.Equal(expected.Rows, actual.Rows);
        Assert.Equal(expected.Columns, actual.Columns);
        for (int i = 0; i < expected.Rows; i++)
        {
            for (int j = 0; j < expected.Columns; j++)
            {
                Assert.True(Rational.Abs(Val(expected[i, j]) - Val(actual[i, j])) < (tol ?? Tol), $"entry ({i},{j}): {Val(expected[i, j])} vs {Val(actual[i, j])}");
            }
        }
    }

    // ---- eigenvalues ------------------------------------------------------------------------------------

    [Fact]
    public void Eigen_RotationHasConjugateEigenvalues()
    {
        // chi = lambda^2 + 1 => lambda = -i, i; for i: (A - iI)v = 0 gives v_1 = i v_2, so v = (i, 1)
        int[,] a = { { 0, -1 }, { 1, 0 } };
        var sys = Spectral.Eigen(M(a));
        Assert.Equal(2, sys.Eigenvalues.Length);
        Assert.Equal(-AlgebraicNumber.I, sys.Eigenvalues[0].Exact);
        Assert.Equal(AlgebraicNumber.I, sys.Eigenvalues[1].Exact);
        Assert.Equal([AlgebraicNumber.I, AlgebraicNumber.One], sys.Eigenvalues[1].ExactEigenvectors[0].ToArray());
        AssertEigenpairs(a, sys);
        Assert.True(sys.IsDiagonalizable);
    }

    [Fact]
    public void Eigen_ThreeByThreeWithComplexPair()
    {
        // block [[1,-2],[2,1]]: lambda^2 - 2 lambda + 5 = 0 => 1 +- 2i; and the separate eigenvalue 3
        int[,] a = { { 1, -2, 0 }, { 2, 1, 0 }, { 0, 0, 3 } };
        var sys = Spectral.Eigen(M(a));
        Assert.Equal(AlgebraicNumber.Gaussian(1, -2), sys.Eigenvalues[0].Exact);
        Assert.Equal(AlgebraicNumber.Gaussian(1, 2), sys.Eigenvalues[1].Exact);
        Assert.Equal(AlgebraicNumber.Of(3), sys.Eigenvalues[2].Exact);
        AssertEigenpairs(a, sys);
    }

    [Fact]
    public void Eigen_GoldenRatioAndBiquadraticField()
    {
        // [[1,1],[1,0]]: lambda^2 - lambda - 1 = 0 => (1 +- sqrt5)/2
        int[,] fib = { { 1, 1 }, { 1, 0 } };
        var sys = Spectral.Eigen(M(fib));
        Assert.Equal(new AlgebraicNumber(new Rational(1, 2), new Rational(-1, 2), 0, 0, 5), sys.Eigenvalues[0].Exact);
        Assert.Equal(new AlgebraicNumber(new Rational(1, 2), new Rational(1, 2), 0, 0, 5), sys.Eigenvalues[1].Exact);
        AssertEigenpairs(fib, sys);

        // companion matrix of x^4 - 2x^2 + 9 (its characteristic polynomial): eigenvalues +-sqrt2 +- i
        // ((sqrt2 + i)^2 = 1 + 2 sqrt2 i, (1 + 2 sqrt2 i)^2 = -7 + 4 sqrt2 i, and -7 + 4 sqrt2 i - 2 - 4 sqrt2 i + 9 = 0)
        int[,] comp = { { 0, 0, 0, -9 }, { 1, 0, 0, 0 }, { 0, 1, 0, 2 }, { 0, 0, 1, 0 } };
        var q = Spectral.Eigen(M(comp));
        Assert.Equal(4, q.Eigenvalues.Length);
        Assert.True(q.IsExact);
        foreach (var (sr, si) in new[] { (1, 1), (1, -1), (-1, 1), (-1, -1) })
        {
            Assert.Contains(q.Eigenvalues, e => e.Exact == new AlgebraicNumber(0, sr, si, 0, 2));
        }

        AssertEigenpairs(comp, q);
    }

    [Fact]
    public void Eigen_AlgebraicAndGeometricMultiplicity()
    {
        // [[2,1,0],[0,2,0],[0,0,2]]: chi = (lambda - 2)^3, rank(A - 2I) = 1 => geometric multiplicity 3 - 1 = 2
        int[,] a = { { 2, 1, 0 }, { 0, 2, 0 }, { 0, 0, 2 } };
        var sys = Spectral.Eigen(M(a));
        var e = Assert.Single(sys.Eigenvalues);
        Assert.Equal(3, e.AlgebraicMultiplicity);
        Assert.Equal(2, e.GeometricMultiplicity);
        Assert.True(e.IsDefective);
        Assert.False(sys.IsDiagonalizable);
        AssertEigenpairs(a, sys);
        Assert.Throws<InvalidOperationException>(() => Spectral.Diagonalize(M(a)));
    }

    [Fact]
    public void Eigen_CubeRootOfTwo_ApproximateWithBound()
    {
        // companion matrix of x^3 - 2: eigenvalues 2^(1/3) and 2^(1/3) (-1/2 +- sqrt3/2 i), not in any Q(sqrt d, i)
        int[,] a = { { 0, 0, 2 }, { 1, 0, 0 }, { 0, 1, 0 } };
        var sys = Spectral.Eigen(M(a), EvaluationContext.Empty.WithDigits(30));
        Assert.Equal(3, sys.Eigenvalues.Length);
        Assert.False(sys.IsExact);
        var real = Assert.Single(sys.Eigenvalues, e => e.IsReal);
        var cbrt2 = RationalMath.Root(2, 3, 40);
        Assert.True(Rational.Abs(real.Approximation.Re - cbrt2) <= real.ErrorBound + Tol);
        foreach (var e in sys.Eigenvalues)
        {
            Assert.Equal(1, e.GeometricMultiplicity);
            // |A v - lambda v| is small for the approximate eigenvector (exact complex arithmetic on the approximations)
            var v = e.Eigenvectors[0].Elements.Select(x => ToComplex(x)).ToArray();
            for (int i = 0; i < 3; i++)
            {
                ComplexOf<Rational> av = ComplexOf<Rational>.Zero;
                for (int j = 0; j < 3; j++)
                {
                    av += new ComplexOf<Rational>(new Rational(a[i, j])) * v[j];
                }

                var diff = av - e.Approximation * v[i];
                Assert.True(Rational.Abs(diff.Re) + Rational.Abs(diff.Im) < new Rational(1, BigInteger.Pow(10, 20)));
            }
        }

        // two copies of the companion block: every root has algebraic and geometric multiplicity 2 = (6 - rank f(A)) / 3
        var big = new int[6, 6];
        for (int i = 0; i < 3; i++)
        {
            for (int j = 0; j < 3; j++) { big[i, j] = a[i, j]; big[i + 3, j + 3] = a[i, j]; }
        }

        var twice = Spectral.Eigen(M(big));
        Assert.All(twice.Eigenvalues, e => Assert.Equal((2, 2), (e.AlgebraicMultiplicity, e.GeometricMultiplicity)));
    }

    /// <summary>An approximate complex entry $x$ or $x + y\,i$ as a rational complex number.</summary>
    private static ComplexOf<Rational> ToComplex(Expression e)
    {
        var vars = e.GetVariables();
        if (vars.Count == 0)
        {
            return new ComplexOf<Rational>(e.Evaluate(Ctx));
        }
        // e = re + im * i is linear in i
        var re = e.Evaluate(Ctx.With("i", Rational.Zero));
        var im = e.Evaluate(Ctx.With("i", Rational.One)) - re;
        return new ComplexOf<Rational>(re, im);
    }

    // ---- diagonalisation --------------------------------------------------------------------------------

    [Fact]
    public void Diagonalize_SatisfiesAPEqualsPD()
    {
        // [[4,1],[2,3]]: lambda^2 - 7 lambda + 10 = (lambda - 2)(lambda - 5)
        var a = M(new[,] { { 4, 1 }, { 2, 3 } });
        var d = Spectral.Diagonalize(a);
        Assert.True(d.IsExact);
        Assert.Equal(new Rational(2), Val(d.D[0, 0]));
        Assert.Equal(new Rational(5), Val(d.D[1, 1]));
        AssertClose(a * d.P, d.P * d.D, Rational.Zero + new Rational(1, BigInteger.Pow(10, 30)));
        Assert.NotEqual(Rational.Zero, Val(d.P.Determinant));
    }

    [Fact]
    public void OrthogonalDiagonalize_RepeatedEigenvalue()
    {
        // all-ones plus identity: eigenvalues 1 (twice, eigenspace x+y+z=0) and 4 (eigenvector (1,1,1))
        var a = M(new[,] { { 2, 1, 1 }, { 1, 2, 1 }, { 1, 1, 2 } });
        var od = Spectral.OrthogonalDiagonalize(a);
        Assert.True(od.IsExact);
        Assert.Equal(new Rational(1), Val(od.D[0, 0]));
        Assert.Equal(new Rational(1), Val(od.D[1, 1]));
        Assert.Equal(new Rational(4), Val(od.D[2, 2]));
        AssertClose(MatrixOperations.Identity(3), od.Q.Transpose() * od.Q);
        AssertClose(od.D, od.Q.Transpose() * a * od.Q);
    }

    [Fact]
    public void OrthogonalDiagonalize_IrrationalEigenvalues()
    {
        // [[1,1],[1,0]]: eigenvalues (1 -+ sqrt5)/2, the orthonormal eigenvectors contain nested square roots
        var a = M(new[,] { { 1, 1 }, { 1, 0 } });
        var od = Spectral.OrthogonalDiagonalize(a);
        AssertClose(MatrixOperations.Identity(2), od.Q.Transpose() * od.Q);
        AssertClose(od.D, od.Q.Transpose() * a * od.Q);
        Assert.Throws<ArgumentException>(() => Spectral.OrthogonalDiagonalize(M(new[,] { { 1, 2 }, { 0, 1 } })));
    }

    // ---- definiteness, quadratic forms ------------------------------------------------------------------

    [Fact]
    public void Definiteness_SylvesterAndInertia()
    {
        // tridiagonal (2, -1): minors 2, 3, 4 > 0 => positive definite
        var pd = Spectral.ClassifyDefiniteness(M(new[,] { { 2, -1, 0 }, { -1, 2, -1 }, { 0, -1, 2 } }));
        Assert.Equal(Definiteness.PositiveDefinite, pd.Kind);
        Assert.Equal(new Rational[] { 2, 3, 4 }, pd.LeadingMinors.ToArray());
        Assert.Equal((3, 0, 0), (pd.Positive, pd.Negative, pd.Zero));
        // negated: minors -2, 3, -4 alternate => negative definite
        Assert.Equal(Definiteness.NegativeDefinite, Spectral.ClassifyDefiniteness(M(new[,] { { -2, 1, 0 }, { 1, -2, 1 }, { 0, 1, -2 } })).Kind);
        // [[1,2],[2,1]]: eigenvalues 3 and -1
        var ind = Spectral.ClassifyDefiniteness(M(new[,] { { 1, 2 }, { 2, 1 } }));
        Assert.Equal(Definiteness.Indefinite, ind.Kind);
        Assert.Equal((1, 1, 0), (ind.Positive, ind.Negative, ind.Zero));
        // [[1,1],[1,1]]: eigenvalues 2 and 0; [[-1,0],[0,0]]: -1 and 0
        Assert.Equal(Definiteness.PositiveSemidefinite, Spectral.ClassifyDefiniteness(M(new[,] { { 1, 1 }, { 1, 1 } })).Kind);
        Assert.Equal(Definiteness.NegativeSemidefinite, Spectral.ClassifyDefiniteness(M(new[,] { { -1, 0 }, { 0, 0 } })).Kind);
    }

    [Fact]
    public void PrincipalAxes_OfAnEllipse()
    {
        // q = 5x^2 + 4xy + 2y^2: A = [[5,2],[2,2]], trace 7, det 6 => eigenvalues 1 and 6, so q = y1^2 + 6 y2^2
        var x = Expression.Variable("x");
        var y = Expression.Variable("y");
        var q = 5 * x * x + 4 * x * y + 2 * y * y;
        var pa = Spectral.PrincipalAxes(q, ["x", "y"]);
        Assert.Equal(new Rational(1), Val(pa.Coefficients[0]));
        Assert.Equal(new Rational(6), Val(pa.Coefficients[1]));
        Assert.Equal(Definiteness.PositiveDefinite, pa.Definiteness);
        // q(Q y) equals the normal form: check at y = (2, -3)
        var yv = new Vector(C(2), C(-3));
        var xv = pa.Q * yv;
        var lhs = q.Evaluate(Ctx.With("x", Val(xv[0])).With("y", Val(xv[1])));
        var rhs = pa.NormalForm.Evaluate(Ctx.With("y1", 2).With("y2", -3));
        Assert.Equal(new Rational(1 * 4 + 6 * 9), rhs);
        Assert.True(Rational.Abs(lhs - rhs) < Tol);
        Assert.Throws<ArgumentException>(() => Spectral.QuadraticFormMatrix(x * x + y, "x", "y"));
    }

    // ---- Jordan form ------------------------------------------------------------------------------------

    /// <summary>$Ap_k = \lambda p_k + p_{k-1}$ inside each block (exact).</summary>
    private static void AssertJordan(int[,] a, JordanDecomposition j)
    {
        Assert.True(j.IsExact);
        int col = 0;
        foreach (var b in j.Blocks)
        {
            for (int k = 0; k < b.Size; k++)
            {
                var p = j.ExactColumns[col + k];
                var ap = Mul(a, p);
                for (int i = 0; i < ap.Length; i++)
                {
                    var expected = b.Exact!.Value * p[i] + (k > 0 ? j.ExactColumns[col + k - 1][i] : AlgebraicNumber.Zero);
                    Assert.Equal(expected, ap[i]);
                }
            }
            col += b.Size;
        }
        Assert.Equal(a.GetLength(0), col);
    }

    [Fact]
    public void Jordan_RationalWithOneTwoByTwoBlock()
    {
        // chi = (lambda - 1)(lambda - 2)(lambda - 4)^2 and rank(A - 4I) = 3, so 4 has a single block of size 2
        int[,] a = { { 5, 4, 2, 1 }, { 0, 1, -1, -1 }, { -1, -1, 3, 0 }, { 1, 1, -1, 2 } };
        var j = Spectral.Jordan(M(a));
        Assert.Equal(new[] { 1, 1, 2 }, j.Blocks.Select(b => b.Size).OrderBy(s => s).ToArray());
        AssertJordan(a, j);
        AssertClose(M(a) * j.P, j.P * j.J);
        Assert.NotEqual(Rational.Zero, Val(j.P.Determinant));
    }

    [Fact]
    public void Jordan_NilpotentAndComplexBlocks()
    {
        // shift matrix: N^3 = 0, rank N = 2, rank N^2 = 1 => one block of size 3
        int[,] n = { { 0, 1, 0 }, { 0, 0, 1 }, { 0, 0, 0 } };
        var jn = Spectral.Jordan(M(n));
        Assert.Equal(3, Assert.Single(jn.Blocks).Size);
        AssertJordan(n, jn);

        // [[R, I], [0, R]] with the rotation R: eigenvalues +-i, each with algebraic multiplicity 2 and
        // rank(A - iI) = 3 (geometric multiplicity 1) => blocks J_2(-i), J_2(i)
        int[,] a = { { 0, -1, 1, 0 }, { 1, 0, 0, 1 }, { 0, 0, 0, -1 }, { 0, 0, 1, 0 } };
        var j = Spectral.Jordan(M(a));
        Assert.Equal(2, j.Blocks.Length);
        Assert.All(j.Blocks, b => Assert.Equal(2, b.Size));
        AssertJordan(a, j);
    }

    // ---- matrix exponential -----------------------------------------------------------------------------

    /// <summary>$\sum_{k=0}^{K} (At)^k/k!$ exactly; the tail is below $10^{-30}$ for $\|At\| \le 2$ and $K = 60$.</summary>
    private static Rational[,] TaylorExp(int[,] a, Rational t)
    {
        int n = a.GetLength(0);
        var sum = new Rational[n, n];
        var term = new Rational[n, n];
        for (int i = 0; i < n; i++)
        {
            for (int j = 0; j < n; j++) { sum[i, j] = term[i, j] = i == j ? Rational.One : Rational.Zero; }
        }

        for (int k = 1; k <= 60; k++)
        {
            var next = new Rational[n, n];
            for (int i = 0; i < n; i++)
            {
                for (int j = 0; j < n; j++)
                {
                    var s = Rational.Zero;
                    for (int l = 0; l < n; l++)
                    {
                        s += term[i, l] * a[l, j];
                    }

                    next[i, j] = RationalMath.Round(s * t / k, 50);
                }
            }

            term = next;
            for (int i = 0; i < n; i++)
            {
                for (int j = 0; j < n; j++)
                {
                    sum[i, j] += term[i, j];
                }
            }
        }
        return sum;
    }

    private static void AssertExpMatchesTaylor(int[,] a, Rational t)
    {
        var tv = Expression.Variable("t");
        var e = MatrixFunctions.Exp(M(a), tv);
        var taylor = TaylorExp(a, t);
        var ctx = Ctx.With("t", t);
        for (int i = 0; i < a.GetLength(0); i++)
        {
            for (int j = 0; j < a.GetLength(1); j++)
            {
                Assert.True(Rational.Abs(Val(e[i, j], ctx) - taylor[i, j]) < Tol, $"({i},{j}): {Val(e[i, j], ctx)} vs {taylor[i, j]}");
            }
        }
    }

    [Fact]
    public void Exp_RotationAndShear()
    {
        // e^{At} for A = [[0,1],[-1,0]] is [[cos t, sin t], [-sin t, cos t]]
        var t = Expression.Variable("t");
        var rot = MatrixFunctions.Exp(M(new[,] { { 0, 1 }, { -1, 0 } }), t);
        var half = new Rational(1, 2);
        var (s, c) = RationalMath.SinCos(half, 40);
        var ctx = Ctx.With("t", half);
        Assert.True(Rational.Abs(Val(rot[0, 0], ctx) - c) < Tol);
        Assert.True(Rational.Abs(Val(rot[0, 1], ctx) - s) < Tol);
        Assert.True(Rational.Abs(Val(rot[1, 0], ctx) + s) < Tol);
        // e^{At} for the shear [[1,1],[0,1]] = I + N is e^t (I + tN) = e^t [[1, t], [0, 1]]
        var shear = MatrixFunctions.Exp(M(new[,] { { 1, 1 }, { 0, 1 } }), t);
        var et = RationalMath.Exp(half, 40);
        Assert.True(Rational.Abs(Val(shear[0, 1], ctx) - half * et) < Tol);
        Assert.True(Rational.Abs(Val(shear[1, 0], ctx)) < Tol);
    }

    [Fact]
    public void Exp_MatchesTaylorSeries()
    {
        AssertExpMatchesTaylor(new[,] { { 1, 1 }, { 1, 0 } }, new Rational(1, 2));                       // eigenvalues (1 +- sqrt5)/2
        AssertExpMatchesTaylor(new[,] { { 1, -2, 0 }, { 2, 1, 0 }, { 0, 0, 3 } }, new Rational(1, 3));    // 1 +- 2i, 3
        AssertExpMatchesTaylor(new[,] { { 0, -1, 1, 0 }, { 1, 0, 0, 1 }, { 0, 0, 0, -1 }, { 0, 0, 1, 0 } }, new Rational(1, 2)); // J_2(+-i)
        AssertExpMatchesTaylor(new[,] { { 5, 4, 2, 1 }, { 0, 1, -1, -1 }, { -1, -1, 3, 0 }, { 1, 1, -1, 2 } }, new Rational(1, 5));
        AssertExpMatchesTaylor(new[,] { { 0, 0, 2 }, { 1, 0, 0 }, { 0, 1, 0 } }, new Rational(1, 2));       // roots of lambda^3 = 2 (approximate)
    }

    [Fact]
    public void SolveLinearOde_HarmonicOscillator()
    {
        // x'' = -x as x1' = x2, x2' = -x1 with x(0) = (1, 0): x1 = cos t, x2 = -sin t
        var t = Expression.Variable("t");
        var x = MatrixFunctions.SolveLinearOde(M(new[,] { { 0, 1 }, { -1, 0 } }), V(1, 0), t);
        var ctx = Ctx.With("t", 1);
        var (s, c) = RationalMath.SinCos(1, 40);
        Assert.True(Rational.Abs(Val(x[0], ctx) - c) < Tol);
        Assert.True(Rational.Abs(Val(x[1], ctx) + s) < Tol);
    }

    // ---- SVD and pseudo-inverse -------------------------------------------------------------------------

    private static void AssertSvd(Matrix a, Decompositions.SVDecomposition svd)
    {
        Assert.Equal((a.Rows, a.Rows), (svd.U.Rows, svd.U.Columns));
        Assert.Equal((a.Rows, a.Columns), (svd.Sigma.Rows, svd.Sigma.Columns));
        Assert.Equal((a.Columns, a.Columns), (svd.V.Rows, svd.V.Columns));
        AssertClose(a, svd.U * svd.Sigma * svd.V.Transpose());
        AssertClose(MatrixOperations.Identity(a.Rows), svd.U.Transpose() * svd.U);
        AssertClose(MatrixOperations.Identity(a.Columns), svd.V.Transpose() * svd.V);
    }

    [Fact]
    public void Svd_WideMatrix()
    {
        // A A^T = [[17, 8], [8, 17]] has eigenvalues 25 and 9, so the singular values are 5 and 3 (exactly)
        var a = M(new[,] { { 3, 2, 2 }, { 2, 3, -2 } });
        var svd = Decompositions.SingularValueDecomposition(a);
        Assert.Equal(new Rational(5), Val(svd.Sigma[0, 0]));
        Assert.Equal(new Rational(3), Val(svd.Sigma[1, 1]));
        AssertSvd(a, svd);
    }

    [Fact]
    public void Svd_RankDeficientAndZero()
    {
        // columns (1,2,3) and 2*(1,2,3): A^T A = [[14, 28], [28, 56]] with eigenvalues 70 and 0
        var a = M(new[,] { { 1, 2 }, { 2, 4 }, { 3, 6 } });
        var svd = Decompositions.SingularValueDecomposition(a);
        Assert.True(Rational.Abs(Val(svd.Sigma[0, 0]) - RationalMath.Sqrt(70, 40)) < Tol);
        Assert.Equal(Rational.Zero, Val(svd.Sigma[1, 1]));
        AssertSvd(a, svd);

        var zero = M(new[,] { { 0, 0 }, { 0, 0 } });
        AssertSvd(zero, Decompositions.SingularValueDecomposition(zero));
    }

    [Fact]
    public void PseudoInverse_MoorePenroseConditions()
    {
        // rank one A = a b^T with a = b = (1, 2): A^+ = b a^T / (|a|^2 |b|^2) = A / 25
        var a = M(new[,] { { 1, 2 }, { 2, 4 } });
        var p = Decompositions.PseudoInverse(a);
        Assert.Equal(new[] { new Rational(1, 25), new Rational(2, 25), new Rational(2, 25), new Rational(4, 25) },
            new[] { Val(p[0, 0]), Val(p[0, 1]), Val(p[1, 0]), Val(p[1, 1]) });

        // full column rank: A^+ = (A^T A)^{-1} A^T = (1/3)[[2,-1],[-1,2]] [[1,0,1],[0,1,1]] = (1/3)[[2,-1,1],[-1,2,1]]
        var tall = M(new[,] { { 1, 0 }, { 0, 1 }, { 1, 1 } });
        var pt = Decompositions.PseudoInverse(tall);
        Assert.Equal(new[] { new Rational(2, 3), new Rational(-1, 3), new Rational(1, 3) }, new[] { Val(pt[0, 0]), Val(pt[0, 1]), Val(pt[0, 2]) });

        // a 3x4 matrix of rank 2 (row 3 = row 1 + row 2): the four Moore-Penrose conditions hold exactly
        var b = M(new[,] { { 1, 2, 0, 1 }, { 0, 1, 1, -1 }, { 1, 3, 1, 0 } });
        var bp = Decompositions.PseudoInverse(b);
        AssertClose(b, b * bp * b, Rational.Zero + new Rational(1, BigInteger.Pow(10, 40)));
        AssertClose(bp, bp * b * bp, new Rational(1, BigInteger.Pow(10, 40)));
        var bbp = b * bp;
        AssertClose(bbp, bbp.Transpose(), new Rational(1, BigInteger.Pow(10, 40)));
        var bpb = bp * b;
        AssertClose(bpb, bpb.Transpose(), new Rational(1, BigInteger.Pow(10, 40)));
    }

    // ---- linear systems ---------------------------------------------------------------------------------

    [Fact]
    public void Solve_UnderdeterminedGeneralSolution()
    {
        // x + y + z = 6, x - y = 0: rank 2 = rank (A|b) < 3 unknowns => one free parameter;
        // with z = t: x = y = (6 - t)/2
        var a = M(new[,] { { 1, 1, 1 }, { 1, -1, 0 } });
        var s = LinearSystems.Solve(a, V(6, 0));
        Assert.Equal(LinearSystemKind.Infinite, s.Kind);
        Assert.Equal((2, 2), (s.Rank, s.AugmentedRank));
        var g = s.GeneralSolution("t")!;
        foreach (var t in new[] { 0, 4, -2 })
        {
            var ctx = Ctx.With("t", t);
            Assert.Equal(new Rational(6 - t, 2), Val(g[0], ctx));
            Assert.Equal(new Rational(6 - t, 2), Val(g[1], ctx));
            Assert.Equal(new Rational(t), Val(g[2], ctx));
        }
    }

    [Fact]
    public void Solve_OverdeterminedConsistentAndInconsistent()
    {
        // x + y = 3, x - y = 1, 2x + y = 5: x = 2, y = 1 satisfies all three
        var a = M(new[,] { { 1, 1 }, { 1, -1 }, { 2, 1 } });
        var ok = LinearSystems.Solve(a, V(3, 1, 5));
        Assert.Equal(LinearSystemKind.Unique, ok.Kind);
        Assert.Equal(new Rational[] { 2, 1 }, ok.Particular!.Elements.Select(e => Val(e)).ToArray());
        // changing the third right-hand side to 6 contradicts: rank A = 2 < rank (A|b) = 3
        var bad = LinearSystems.Solve(a, V(3, 1, 6));
        Assert.Equal(LinearSystemKind.Inconsistent, bad.Kind);
        Assert.Equal((2, 3), (bad.Rank, bad.AugmentedRank));
        Assert.Null(bad.GeneralSolution());
    }

    [Fact]
    public void Cramer_NumericAndSymbolic()
    {
        // 2x + y = 5, x - y = 1: D = -3, D_1 = -6, D_2 = -3 => x = 2, y = 1
        var x = LinearSystems.Cramer(M(new[,] { { 2, 1 }, { 1, -1 } }), V(5, 1));
        Assert.Equal(new Rational[] { 2, 1 }, x.Elements.Select(e => Val(e)).ToArray());

        // a x + b y = e, c x + d y = f: x = (e d - b f)/(a d - b c), y = (a f - e c)/(a d - b c)
        var (pa, pb, pc, pd, pe, pf) = (Expression.Variable("a"), Expression.Variable("b"), Expression.Variable("c"),
            Expression.Variable("d"), Expression.Variable("e"), Expression.Variable("f"));
        var sym = LinearSystems.Cramer(new Matrix(new[,] { { pa, pb }, { pc, pd } }), new Vector(pe, pf));
        var ctx = Ctx.With("a", 3).With("b", 1).With("c", 2).With("d", 5).With("e", 7).With("f", 1);
        Assert.Equal(new Rational(7 * 5 - 1 * 1, 3 * 5 - 1 * 2), Val(sym[0], ctx));
        Assert.Equal(new Rational(3 * 1 - 7 * 2, 3 * 5 - 1 * 2), Val(sym[1], ctx));

        Assert.Throws<InvalidOperationException>(() => LinearSystems.Cramer(M(new[,] { { 1, 2 }, { 2, 4 } }), V(1, 2)));
    }

    [Fact]
    public void LeastSquares_RegressionLine()
    {
        // points (0,1), (1,3), (2,4), model y = c + m x: normal equations 3c + 3m = 8, 3c + 5m = 11 => m = 3/2, c = 7/6
        var a = M(new[,] { { 1, 0 }, { 1, 1 }, { 1, 2 } });
        var x = LinearSystems.LeastSquares(a, V(1, 3, 4));
        Assert.Equal(new Rational(7, 6), Val(x[0]));
        Assert.Equal(new Rational(3, 2), Val(x[1]));
    }

    [Fact]
    public void Solve_ReportsRankCriterionAndTableau()
    {
        var run = Steps.Capture(() => LinearSystems.Solve(M(new[,] { { 1, 1 }, { 1, -1 } }), V(2, 0)));
        var text = run.Steps.ToMarkdown();
        Assert.Contains("Rouché–Capelli", text);
        Assert.Contains("Row 2 := row 2", text);
    }
}
