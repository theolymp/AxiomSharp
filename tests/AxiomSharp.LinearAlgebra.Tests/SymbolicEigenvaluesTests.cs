using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.LinearAlgebra.Tests;

/// <summary>Eigenvalues of symbolic matrices larger than 3x3: block structure and factors of the characteristic polynomial.</summary>
public class SymbolicEigenvaluesTests
{
    private static Expression V(string n) => Expression.Variable(n);
    private static Expression C(int n) => Expression.Constant(new Rational(n));

    private static List<Rational> At(Decompositions.SymbolicSpectrum s, params (string, Rational)[] values)
        => [.. s.Eigenvalues.Select(e => e.Evaluate(values.ToDictionary(x => x.Item1, x => x.Item2))).Order()];

    private static void Close(Rational expected, Rational actual) => Assert.True(Rational.Abs(expected - actual) < Rational.Pow(10, -15), $"{expected} vs {actual}");

    [Fact]
    public void SymmetricTridiagonal4x4_IsShiftedFibonacciLike()
    {
        var a = V("a");
        // A = a I + T with T the path graph P4 (adjacency); its characteristic polynomial is mu^4 - 3 mu^2 + 1 = (mu^2 - mu - 1)(mu^2 + mu - 1),
        // so the eigenvalues are a + (±1 ± sqrt5)/2: a + 1.618.., a + 0.618.., a - 0.618.., a - 1.618..
        var m = new Matrix(new[,] { { a, C(1), C(0), C(0) }, { C(1), a, C(1), C(0) }, { C(0), C(1), a, C(1) }, { C(0), C(0), C(1), a } });
        var s = Decompositions.SymbolicEigenvalues(m);
        Assert.True(s.IsComplete);
        var v = At(s, ("a", new Rational(5)));
        var r5 = RationalMath.Sqrt(5, 40);
        Close(5 - (1 + r5) / 2, v[0]);
        Close(5 - (r5 - 1) / 2, v[1]);
        Close(5 + (r5 - 1) / 2, v[2]);
        Close(5 + (1 + r5) / 2, v[3]);
    }

    [Fact]
    public void BlockDiagonal_UsesTheDiagonalBlocks()
    {
        var (a, b, c, d) = (V("a"), V("b"), V("c"), V("d"));
        // [[a,b],[b,a]] has eigenvalues a ± b, [[c,1],[0,d]] is triangular with eigenvalues c and d; at a=2,b=3,c=7,d=11: -1, 5, 7, 11
        var m = new Matrix(new[,] { { a, b, C(0), C(0) }, { b, a, C(0), C(0) }, { C(0), C(0), c, C(1) }, { C(0), C(0), C(0), d } });
        var s = Decompositions.SymbolicEigenvalues(m);
        Assert.True(s.IsComplete);
        Assert.Equal<Rational>([-1, 5, 7, 11], At(s, ("a", 2), ("b", 3), ("c", 7), ("d", 11)));
    }

    [Fact]
    public void BlockTriangular_WithAFullBlockOnTheOffDiagonal()
    {
        var (a, b, x, y) = (V("a"), V("b"), V("x"), V("y"));
        // the upper right 2x2 block is arbitrary and does not change the spectrum: a, a, b, b + 1 at b=4 ... here [[a,1],[0,a]] and [[b,y],[0,b]]
        var m = new Matrix(new[,] { { a, C(1), x, y }, { C(0), a, y, x }, { C(0), C(0), b, y }, { C(0), C(0), C(0), b } });
        var s = Decompositions.SymbolicEigenvalues(m);
        Assert.True(s.IsComplete);
        Assert.Equal<Rational>([3, 3, 8, 8], At(s, ("a", 3), ("b", 8), ("x", 5), ("y", 7)));
    }

    [Fact]
    public void TriangularWithLetters_GivesTheDiagonal()
    {
        var (a, b, c, d, x) = (V("a"), V("b"), V("c"), V("d"), V("x"));
        // an upper triangular matrix: the eigenvalues are the diagonal entries
        var m = new Matrix(new[,] { { a, x, x, x }, { C(0), b, x, x }, { C(0), C(0), c, x }, { C(0), C(0), C(0), d } });
        var s = Decompositions.SymbolicEigenvalues(m);
        Assert.True(s.IsComplete);
        Assert.Equal<Rational>([1, 2, 3, 4], At(s, ("a", 3), ("b", 1), ("c", 4), ("d", 2), ("x", 9)));
    }

    [Fact]
    public void RootRationalInTheParameters_IsDividedOff()
    {
        var (a, b) = (V("a"), V("b"));
        // [[a,b,0,0],[b,a,0,0],[0,0,a,0],[0,0,0,a]] is block diagonal; to force one irreducible block use a path with a loop on top:
        // the vector (1,1,1,1) is an eigenvector of this circulant-like matrix with row sums a + b + b' = a + 2b, so lambda = a + 2b is a root
        var m = new Matrix(new[,] { { a, b, b, C(0) }, { b, a, C(0), b }, { b, C(0), a, b }, { C(0), b, b, a } });
        // eigenvalues of aI + b(adjacency of the 4-cycle 1-2-4-3): a + 2b, a, a, a - 2b
        var s = Decompositions.SymbolicEigenvalues(m);
        Assert.True(s.IsComplete);
        Assert.Equal<Rational>([-1, 3, 3, 7], At(s, ("a", 3), ("b", 2)));
    }

    [Fact]
    public void NothingSplits_ReturnsTheRemainder()
    {
        // a directed 5-cycle with distinct diagonal: p(lambda) = (l-a)(l-b)(l-c)(l-d)(l-f) - 1 has no root rational in the parameters, and there
        // is no formula in radicals for degree 5
        var s = Decompositions.SymbolicEigenvalues(FiveCycle());
        Assert.False(s.IsComplete);
        Assert.Empty(s.Eigenvalues);
        Assert.Equal(new Rational(31), s.Remainder.Evaluate(("a", 0), ("b", 0), ("c", 0), ("d", 0), ("f", 0), ("lambda", 2)));   // lambda^5 - 1 at 2
    }

    private static Expression Normalize(Expression e)
    {
        for (int i = 0; i < 4; i++)
        {
            e = e.Expand().Simplify();
        }

        return e;
    }

    /// <summary>A·v = λ·v for every column, checked symbolically (the difference must simplify to 0).</summary>
    private static void AssertEigenpairs(Matrix m, Decompositions.EigenDecomposition e)
    {
        int n = m.Rows;
        for (int k = 0; k < n; k++)
        {
            var lambda = e.Eigenvalues[k];
            bool nonzero = false;
            for (int i = 0; i < n; i++)
            {
                Expression sum = C(0);
                for (int j = 0; j < n; j++)
                {
                    sum += m[i, j] * e.Eigenvectors[j, k];
                }

                Assert.True(Normalize(sum - lambda * e.Eigenvectors[i, k]).IsZero, $"row {i}, column {k}");
                nonzero |= !e.Eigenvectors[i, k].Simplify().IsZero;
            }
            Assert.True(nonzero);
        }
    }

    [Fact]
    public void Eigenvectors_Tridiagonal4x4()
    {
        var a = V("a");
        // eigenvalues a + (±1 ± sqrt5)/2 (see above); each A v = lambda v is verified symbolically
        var m = new Matrix(new[,] { { a, C(1), C(0), C(0) }, { C(1), a, C(1), C(0) }, { C(0), C(1), a, C(1) }, { C(0), C(0), C(1), a } });
        AssertEigenpairs(m, Decompositions.Eigenvalues(m));
    }

    [Fact]
    public void Eigenvectors_UpperTriangular4x4()
    {
        var (a, b, c, d) = (V("a"), V("b"), V("c"), V("d"));
        // triangular with distinct diagonal a, b, c, d: eigenvalues are the diagonal, each with a one-dimensional eigenspace
        var m = new Matrix(new[,] { { a, C(1), C(2), C(3) }, { C(0), b, C(1), C(1) }, { C(0), C(0), c, C(1) }, { C(0), C(0), C(0), d } });
        AssertEigenpairs(m, Decompositions.Eigenvalues(m));
    }

    [Fact]
    public void Eigenvectors_BlockDiagonal()
    {
        var (a, b, c, d) = (V("a"), V("b"), V("c"), V("d"));
        // blocks [[a,b],[1,a]] (characteristic polynomial (l-a)^2 - b, eigenvalues a +- sqrt b) and [[c,1],[0,d]] (eigenvalues c, d)
        var m = new Matrix(new[,] { { a, b, C(0), C(0) }, { C(1), a, C(0), C(0) }, { C(0), C(0), c, C(1) }, { C(0), C(0), C(0), d } });
        AssertEigenpairs(m, Decompositions.Eigenvalues(m));
    }

    [Fact]
    public void Eigenvectors_IncompleteSpectrumStillThrows()
    {
        Assert.Throws<NotSupportedException>(() => Decompositions.Eigenvalues(FiveCycle()));
    }

    private static Matrix FiveCycle() => new(new[,]
    {
        { V("a"), C(1), C(0), C(0), C(0) }, { C(0), V("b"), C(1), C(0), C(0) }, { C(0), C(0), V("c"), C(1), C(0) },
        { C(0), C(0), C(0), V("d"), C(1) }, { C(1), C(0), C(0), C(0), V("f") },
    });

    /// <summary>|det(A - lambda I)| for the numeric matrix at the given eigenvalue (real part at i = 0, imaginary part from the coefficient of i).</summary>
    private static double Residual(Matrix m, Expression lambda, params (string, Rational)[] values)
    {
        var env = values.ToDictionary(x => x.Item1, x => x.Item2);
        env["i"] = Rational.Zero;
        var re = lambda.Evaluate(env).ToDouble();
        env["i"] = Rational.One;
        var z = new System.Numerics.Complex(re, lambda.Evaluate(env).ToDouble() - re);
        int n = m.Rows;
        var w = new System.Numerics.Complex[n, n];
        for (int r = 0; r < n; r++)
        {
            for (int c = 0; c < n; c++)
            {
                env["i"] = Rational.Zero;
                w[r, c] = m[r, c].Evaluate(env).ToDouble() - (r == c ? z : 0);
            }
        }

        var det = System.Numerics.Complex.One;
        for (int c = 0; c < n; c++)
        {
            int piv = Enumerable.Range(c, n - c).MaxBy(r => System.Numerics.Complex.Abs(w[r, c]));
            if (System.Numerics.Complex.Abs(w[piv, c]) < 1e-300)
            {
                return 0;
            }

            if (piv != c) { for (int j = 0; j < n; j++) { (w[c, j], w[piv, j]) = (w[piv, j], w[c, j]); } det = -det; }
            det *= w[c, c];
            for (int r = c + 1; r < n; r++)
            {
                var f = w[r, c] / w[c, c];
                for (int j = c; j < n; j++)
                {
                    w[r, j] -= f * w[c, j];
                }
            }
        }
        return System.Numerics.Complex.Abs(det);
    }

    [Fact]
    public void BlockTriangular_WithAnIrreducibleCubicBlock_IsComplete()
    {
        var (a, b, c, d, x) = (V("a"), V("b"), V("c"), V("d"), V("x"));
        // the 3x3 block [[0,1,0],[0,0,1],[a,b,c]] is a companion matrix with characteristic polynomial l^3 - c l^2 - b l - a (no root rational in
        // the parameters), the 1x1 block is d and x couples them: the spectrum is d and the three roots of the cubic (Cardano form)
        var m = new Matrix(new[,] { { C(0), C(1), C(0), x }, { C(0), C(0), C(1), C(0) }, { a, b, c, C(0) }, { C(0), C(0), C(0), d } });
        var s = Decompositions.SymbolicEigenvalues(m);
        Assert.True(s.IsComplete);
        Assert.Equal(4, s.Eigenvalues.Length);
        // at a=5, b=1, c=2 the discriminant q^2/4 + p^3/27 of the depressed cubic is positive (one real root, a complex pair)
        var v = new (string, Rational)[] { ("a", 5), ("b", 1), ("c", 2), ("d", 7), ("x", 3) };
        foreach (var e in s.Eigenvalues)
        {
            Assert.True(Residual(m, e, v) < 1e-8, e.ToString());
        }
    }

    [Fact]
    public void IrreducibleFourByFour_LinearFactorTimesIrreducibleCubic_IsComplete()
    {
        var (a, b, c, e, f) = (V("a"), V("b"), V("c"), V("e"), V("f"));
        // every row sums to a, so (1,1,1,1) is an eigenvector for the eigenvalue a (also the diagonal entry A[0,0]): det(lambda I - A) =
        // (lambda - a) * (cubic with coefficients in b, c, e, f whose roots are not rational in the parameters); the matrix is strongly connected
        var m = new Matrix(new[,]
        {
            { a, C(1), C(-1), C(0) },
            { C(0), b, c, a - b - c },
            { e, C(0), f, a - e - f },
            { C(1), C(1), C(1), a - C(3) },
        });
        var s = Decompositions.SymbolicEigenvalues(m);
        Assert.True(s.IsComplete, s.Remainder + " / " + string.Join(";", s.Eigenvalues));
        Assert.Equal(4, s.Eigenvalues.Length);
        var v = new (string, Rational)[] { ("a", 2), ("b", 3), ("c", 1), ("e", 1), ("f", -1) };
        foreach (var l in s.Eigenvalues)
        {
            Assert.True(Residual(m, l, v) < 1e-8, l.ToString());
        }
    }

    [Fact]
    public void SymmetricFourByFour_WithAnIrreducibleCubic_UsesTheTrigonometricFormAndRealEigenvalues()
    {
        var (a, b, c, f) = (V("a"), V("b"), V("c"), V("f"));
        // symmetric, every row sums to a, so (1,1,1,1) is an eigenvector for the eigenvalue a (also the diagonal entry A[0,0]); the other three
        // eigenvalues are the roots of a cubic that is irreducible over the parameters. A real symmetric matrix has three real roots (casus
        // irreducibilis), where Cardano's cube roots would be of non-real numbers: the result must be the real trigonometric form.
        var m = new Matrix(new[,]
        {
            { a, b, c, -b - c },
            { b, a - b - f - C(1), f, C(1) },
            { c, f, a - c - f - C(1), C(1) },
            { -b - c, C(1), C(1), a + b + c - C(2) },
        });
        var s = Decompositions.SymbolicEigenvalues(m);
        Assert.True(s.IsComplete, s.Remainder + " / " + string.Join(";", s.Eigenvalues));
        Assert.Equal(4, s.Eigenvalues.Length);
        Assert.Contains(s.Eigenvalues, e => e.ToString().Contains("arccos"));
        Assert.DoesNotContain(s.Eigenvalues, e => e.ToString().Contains("cbrt"));
        foreach (var v in new[] { new (string, Rational)[] { ("a", 2), ("b", 3), ("c", 1), ("f", -1) },
                                  new (string, Rational)[] { ("a", -1), ("b", 1), ("c", 2), ("f", 3) },
                                  new (string, Rational)[] { ("a", 0), ("b", -2), ("c", 5), ("f", 1) } })
        {
            foreach (var l in s.Eigenvalues)
            {
                var env = v.ToDictionary(x => x.Item1, x => x.Item2);
                env["i"] = Rational.One;
                Assert.False(double.IsNaN(l.Evaluate(env).ToDouble()), l.ToString());
                Assert.True(Residual(m, l, v) < 1e-8, l.ToString());
            }
        }
    }

    /// <summary>Checks A v = lambda v numerically for every real eigenvalue of the decomposition at the given parameter values; returns how many were checked.</summary>
    private static int CheckRealEigenpairs(Matrix m, Decompositions.EigenDecomposition e, params (string, Rational)[] values)
    {
        var env = values.ToDictionary(x => x.Item1, x => x.Item2);
        env["i"] = Rational.Zero;
        int n = m.Rows, checkedCount = 0;
        for (int k = 0; k < n; k++)
        {
            double lambda, lambdaI;
            double[] v;
            try
            {
                lambda = e.Eigenvalues[k].Evaluate(env).ToDouble();
                v = Enumerable.Range(0, n).Select(r => e.Eigenvectors[r, k].Evaluate(env).ToDouble()).ToArray();
                var envI = new Dictionary<string, Rational>(env) { ["i"] = Rational.One };
                lambdaI = e.Eigenvalues[k].Evaluate(envI).ToDouble();
            }
            catch (ArgumentOutOfRangeException) { continue; }   // the real-part evaluation of a complex radical is not real
            if (double.IsNaN(lambda) || v.Any(double.IsNaN) || Math.Abs(lambda - lambdaI) > 1e-12)
            {
                continue;   // complex eigenvalue at these values
            }

            Assert.True(v.Any(x => Math.Abs(x) > 1e-12), "zero eigenvector");
            double scale = Math.Max(1, v.Max(Math.Abs));
            for (int r = 0; r < n; r++)
            {
                double av = 0;
                for (int c = 0; c < n; c++)
                {
                    av += m[r, c].Evaluate(env).ToDouble() * v[c];
                }

                Assert.True(Math.Abs(av - lambda * v[r]) < 1e-8 * scale * Math.Max(1, Math.Abs(lambda)), $"row {r}, lambda {lambda}");
            }
            checkedCount++;
        }
        return checkedCount;
    }

    [Fact]
    public void IrreducibleCubicFactor_EigenvectorsComeFromTheCofactorsModuloTheFactor()
    {
        var (a, b, c, d) = (V("a"), V("b"), V("c"), V("d"));
        // block {1,2,3} has the characteristic polynomial lambda^3 - c lambda^2 - b lambda - a, irreducible over Q(a,b,c); its Cardano roots contain cube roots,
        // so the pivots of A - lambda I cannot be proven zero. The cofactor row of A - L I reduced modulo that cubic gives the eigenvector instead
        var m = new Matrix(new[,] { { C(0), C(1), C(0), C(1) }, { C(0), C(0), C(1), C(0) }, { a, b, c, C(0) }, { C(0), C(0), C(0), d } });
        Assert.True(Decompositions.SymbolicEigenvalues(m).IsComplete);
        var e = Decompositions.Eigenvalues(m);
        // at (a, b, c) = (1, 1, 1) and similar the cubic has one real root (discriminant > 0), plus d
        foreach (var v in new[] { new (string, Rational)[] { ("a", 1), ("b", 1), ("c", 1), ("d", 5) },
                                  new (string, Rational)[] { ("a", 2), ("b", 0), ("c", 1), ("d", -3) },
                                  new (string, Rational)[] { ("a", 3), ("b", 2), ("c", 0), ("d", 1) } })
        {
            Assert.Equal(2, CheckRealEigenpairs(m, e, v));   // exactly one real cubic root at each sample, plus d
        }
    }

    [Fact]
    public void IrreducibleQuartic_EigenvectorsComeFromTheCofactorsModuloTheFactor()
    {
        var a = V("a");
        // lambda^4 - (2a^2+1) lambda^2 + a^4 is biquadratic with four nested-radical roots; the zero test cannot decide the pivots, the cofactor path can
        var m = Companion(a * a * a * a, C(0), -(C(2) * a * a + C(1)), C(0));
        var e = Decompositions.Eigenvalues(m);
        foreach (var v in new[] { new (string, Rational)[] { ("a", 1) }, new (string, Rational)[] { ("a", 2) }, new (string, Rational)[] { ("a", -3) } })
        {
            Assert.Equal(4, CheckRealEigenpairs(m, e, v));
        }
    }

    [Fact]
    public void ShiftedRationalPolynomial_EigenvectorsComeFromTheCofactorsModuloTheFactor()
    {
        var a = V("a");
        // A = a I + companion of (x - 2)(x^3 - x - 1) = x^4 - 2x^3 - x^2 + x + 2: with lambda = a + mu the polynomial has rational coefficients in mu,
        // the cubic factor is irreducible over Q (no rational root), so its roots are not decided by the zero test; the factor q(lambda - a) is recorded
        var c = Companion(C(2), C(1), C(-1), C(-2));
        var m = new Matrix(new[,]
        {
            { c[0, 0] + a, c[0, 1], c[0, 2], c[0, 3] }, { c[1, 0], c[1, 1] + a, c[1, 2], c[1, 3] },
            { c[2, 0], c[2, 1], c[2, 2] + a, c[2, 3] }, { c[3, 0], c[3, 1], c[3, 2], c[3, 3] + a },
        });
        var e = Decompositions.Eigenvalues(m);
        foreach (var v in new[] { new (string, Rational)[] { ("a", 0) }, new (string, Rational)[] { ("a", 3) }, new (string, Rational)[] { ("a", -5) } })
        {
            Assert.Equal(2, CheckRealEigenpairs(m, e, v));   // the real eigenvalues a + 2 and a + (real root of x^3 - x - 1); also asserts that no eigenvector is zero
        }
    }

    [Fact]
    public void ShiftedIrreducibleQuartic_EigenvectorsComeFromTheCofactorsModuloTheFactor()
    {
        var a = V("a");
        // (lambda - a)^4 - 2 = lambda^4 - 4a lambda^3 + 6a^2 lambda^2 - 4a^3 lambda + a^4 - 2: irreducible over Q(a) with roots a ± 2^(1/4), a ± i 2^(1/4)
        var m = Companion((a * a * a * a - C(2)).Expand().Simplify(), (-C(4) * a * a * a), C(6) * a * a, -C(4) * a);
        var e = Decompositions.Eigenvalues(m);
        foreach (var v in new[] { new (string, Rational)[] { ("a", 0) }, new (string, Rational)[] { ("a", 3) }, new (string, Rational)[] { ("a", -5) } })
        {
            Assert.Equal(2, CheckRealEigenpairs(m, e, v));   // a + 2^(1/4) and a - 2^(1/4); also asserts that no eigenvector is zero
        }
    }

    /// <summary>Companion matrix of lambda^4 + c3 lambda^3 + c2 lambda^2 + c1 lambda + c0: its characteristic polynomial is exactly that polynomial.</summary>
    private static Matrix Companion(Expression c0, Expression c1, Expression c2, Expression c3) => new(new[,]
    {
        { C(0), C(0), C(0), -c0 }, { C(1), C(0), C(0), -c1 }, { C(0), C(1), C(0), -c2 }, { C(0), C(0), C(1), -c3 },
    });

    private static void AssertSolved(Matrix m, params (string, Rational)[][] valueSets)
    {
        var s = Decompositions.SymbolicEigenvalues(m);
        Assert.True(s.IsComplete, s.Remainder + " / " + string.Join(";", s.Eigenvalues));
        Assert.Equal(4, s.Eigenvalues.Length);
        foreach (var v in valueSets)
        {
            foreach (var l in s.Eigenvalues)
            {
                var env = v.ToDictionary(x => x.Item1, x => x.Item2);
                env["i"] = Rational.Zero;
                Assert.False(double.IsNaN(l.Evaluate(env).ToDouble()), l.ToString());
                Assert.True(Residual(m, l, v) < 1e-8, l.ToString());
            }
        }
    }

    [Fact]
    public void Quartic_Biquadratic_IsSolvedByNestedSquareRoots()
    {
        var a = V("a");
        // lambda^4 - (2a^2 + 1) lambda^2 + a^4: mu = lambda^2 solves mu^2 - (2a^2+1) mu + a^4 = 0, mu = (2a^2 + 1 ± sqrt(4a^2 + 1))/2 > 0,
        // so all four eigenvalues are ±sqrt(mu) and real
        var m = Companion(a * a * a * a, C(0), -(C(2) * a * a + C(1)), C(0));
        AssertSolved(m, [("a", 1)], [("a", 2)], [("a", 3)], [("a", -2)]);
    }

    [Fact]
    public void Quartic_ShiftedBiquadratic_IsSolvedAroundTheMean()
    {
        var (a, b) = (V("a"), V("b"));
        // (lambda - a)^4 - (2b^2+1)(lambda - a)^2 + b^4 expanded: the mean of the roots is a, and mu = lambda - a is biquadratic
        var c3 = -C(4) * a;
        var c2 = C(6) * a * a - (C(2) * b * b + C(1));
        var c1 = -C(4) * a * a * a + C(2) * a * (C(2) * b * b + C(1));
        var c0 = a * a * a * a - (C(2) * b * b + C(1)) * a * a + b * b * b * b;
        var m = Companion(c0.Expand().Simplify(), c1.Expand().Simplify(), c2.Expand().Simplify(), c3);
        AssertSolved(m, [("a", 2), ("b", 1)], [("a", -3), ("b", 2)], [("a", 0), ("b", 3)]);
    }

    [Fact]
    public void Quartic_Palindromic_IsSolvedThroughLambdaPlusInverse()
    {
        var (a, b) = (V("a"), V("b"));
        // lambda^4 + a lambda^3 + b lambda^2 + a lambda + 1: w = lambda + 1/lambda gives w^2 + a w + (b - 2) = 0, then lambda^2 - w lambda + 1 = 0;
        // at (a, b) = (5, 8): w in {-2, -3}; at (7, 12): w in {-2, -5}; at (6, 11): w = -3 twice (all real)
        var m = Companion(C(1), a, b, a);
        AssertSolved(m, [("a", 5), ("b", 8)], [("a", 7), ("b", 12)], [("a", 6), ("b", 11)]);
    }

    [Fact]
    public void Quartic_PalindromicAfterAShift_IsSolvedBySquareRoots()
    {
        var (a, b, c) = (V("a"), V("b"), V("c"));
        // a I + companion(mu^4 + b mu^3 + c mu^2 + b mu + 1): lambda = a + mu, so the roots are those of the previous test moved by a
        var companion = Companion(C(1), b, c, b);
        var entries = new Expression[4, 4];
        for (int i = 0; i < 4; i++)
        {
            for (int j = 0; j < 4; j++)
            {
                entries[i, j] = i == j ? (companion[i, j] + a).Simplify() : companion[i, j];
            }
        }

        var m = new Matrix(entries);

        AssertSolved(m, [("a", 3), ("b", 5), ("c", 8)], [("a", -2), ("b", 7), ("c", 12)]);
        // square roots only, no cube roots of Ferrari's formula
        Assert.DoesNotContain(Decompositions.SymbolicEigenvalues(m).Eigenvalues, e => e.ToString()!.Contains("cbrt"));
    }

    [Fact]
    public void Quartic_TwoIrreducibleQuadratics_AreFoundThroughTheResolventCubic()
    {
        var a = V("a");
        // (lambda^2 + a lambda + 2)(lambda^2 - a lambda + 3) = lambda^4 + (5 - a^2) lambda^2 + a lambda + 6; both quadratics are irreducible over Q(a).
        // depressed already (mean 0): p = 5 - a^2, q = a, r = 6; the resolvent cubic A^3 + 2p A^2 + (p^2 - 4r) A - q^2 has the root A = a^2
        // (alpha = a, alpha * (gamma - beta) = a * (3 - 2) = q); at a = 4, 5, 6 the discriminants a^2 - 8 and a^2 - 12 are positive
        var m = Companion(C(6), a, C(5) - a * a, C(0));
        AssertSolved(m, [("a", 4)], [("a", 5)], [("a", 6)]);
    }

    private static System.Numerics.Complex Num(Expression e, IReadOnlyDictionary<string, Rational> env)
    {
        switch (e)
        {
            case ConstantExpression c: return c.Value.ToDouble();
            case VariableExpression v: return v.Name == "i" ? System.Numerics.Complex.ImaginaryOne : env[v.Name].ToDouble();
            case AddExpression x: return Num(x.Left, env) + Num(x.Right, env);
            case SubtractExpression x: return Num(x.Left, env) - Num(x.Right, env);
            case MultiplyExpression x: return Num(x.Left, env) * Num(x.Right, env);
            case DivideExpression x: return Num(x.Left, env) / Num(x.Right, env);
            case NegateExpression x: return -Num(x.Operand, env);
            case PowerExpression x:
                // small integer powers by multiplication: Complex.Pow gives a real number a tiny imaginary part, which picks the wrong cube root
                var (b, n) = (Num(x.Base, env), Num(x.Exponent, env));
                return n.Imaginary == 0 && n.Real is >= 0 and < 64 && n.Real == Math.Floor(n.Real)
                    ? Enumerable.Range(0, (int)n.Real).Aggregate(System.Numerics.Complex.One, (acc, _) => acc * b)
                    : System.Numerics.Complex.Pow(b, n);
            case FunctionExpression { FunctionName: "cbrt" } f:
                var z = Num(f.Argument, env);
                return z.Imaginary == 0 ? Math.Cbrt(z.Real) : System.Numerics.Complex.Pow(z, 1.0 / 3);
            case FunctionExpression { FunctionName: "cos" } f: return System.Numerics.Complex.Cos(Num(f.Argument, env));
            case FunctionExpression { FunctionName: "arccos" } f: return System.Numerics.Complex.Acos(Num(f.Argument, env));
            case FunctionExpression { FunctionName: "pi" }: return Math.PI;
        }
        throw new NotSupportedException(e.ToString());
    }

    /// <summary>Checks that the four eigenvalues are roots of l^4 + c3 l^3 + c2 l^2 + c1 l + c0 (complex, tolerance 1e-9) and returns their sum and product.</summary>
    private static (System.Numerics.Complex Sum, System.Numerics.Complex Product) CheckQuartic(Decompositions.SymbolicSpectrum s, double[] c, params (string, Rational)[] values)
    {
        Assert.True(s.IsComplete, s.Remainder.ToString());
        Assert.Equal(4, s.Eigenvalues.Length);
        var env = values.ToDictionary(x => x.Item1, x => x.Item2);
        System.Numerics.Complex sum = 0, prod = 1;
        foreach (var e in s.Eigenvalues)
        {
            var z = Num(e, env);
            var res = (((z + c[3]) * z + c[2]) * z + c[1]) * z + c[0];
            Assert.True(System.Numerics.Complex.Abs(res) < 1e-9, $"{e}: residual {System.Numerics.Complex.Abs(res)}");
            sum += z;
            prod *= z;
        }
        return (sum, prod);
    }

    [Fact]
    public void Quartic_LambdaFourPlusLambdaPlusOne_HasFourClosedFormRoots()
    {
        // l^4 + l + 1 is irreducible over Q and has no biquadratic, palindromic or parametric two-quadratic form: Ferrari's formula applies.
        // Vieta: the roots sum to -c3 = 0 and multiply to c0 = 1.
        var s = Decompositions.SymbolicEigenvalues(Companion(C(1), C(1), C(0), C(0)));
        var (sum, prod) = CheckQuartic(s, [1, 1, 0, 0]);
        Assert.True(System.Numerics.Complex.Abs(sum) < 1e-9);
        Assert.True(System.Numerics.Complex.Abs(prod - 1) < 1e-9);
    }

    [Fact]
    public void Quartic_WithALetter_IsSolvedAtSeveralValues()
    {
        var a = V("a");
        // l^4 + a l + 1: at a = 2 the resolvent discriminant is positive, at a = 1/3 negative (three real resolvent roots, complex Cardano arithmetic)
        var s = Decompositions.SymbolicEigenvalues(Companion(C(1), a, C(0), C(0)));
        foreach (var v in new[] { new Rational(2), new Rational(1, 3) })
        {
            var (sum, prod) = CheckQuartic(s, [1, v.ToDouble(), 0, 0], ("a", v));
            Assert.True(System.Numerics.Complex.Abs(sum) < 1e-9);
            Assert.True(System.Numerics.Complex.Abs(prod - 1) < 1e-9);
        }
    }

    [Fact]
    public void Quartic_BiquadraticKeepsItsNicerForm()
    {
        // l^4 + 3 l^2 + 1 is biquadratic: nested square roots only, no cube roots from the resolvent cubic
        var s = Decompositions.SymbolicEigenvalues(Companion(C(1), C(0), C(3), C(0)));
        CheckQuartic(s, [1, 0, 3, 0]);
        Assert.DoesNotContain("cbrt", string.Join(";", s.Eigenvalues));
    }

    [Fact]
    public void Quartic_Ferrari_EigenvectorsSatisfyTheEquationNumerically()
    {
        // eigenvectors come from the cofactor path; checked numerically (complex) because the radicals are nested
        var m = Companion(C(1), C(1), C(0), C(0));
        var e = Decompositions.Eigenvalues(m);
        var env = new Dictionary<string, Rational>();
        for (int k = 0; k < 4; k++)
        {
            var lam = Num(e.Eigenvalues[k], env);
            var v = Enumerable.Range(0, 4).Select(i => Num(e.Eigenvectors[i, k], env)).ToArray();
            Assert.True(v.Any(x => System.Numerics.Complex.Abs(x) > 1e-6));
            for (int i = 0; i < 4; i++)
            {
                System.Numerics.Complex sum = 0;
                for (int j = 0; j < 4; j++)
                {
                    sum += Num(m[i, j], env) * v[j];
                }

                Assert.True(System.Numerics.Complex.Abs(sum - lam * v[i]) < 1e-8 * (1 + v.Max(System.Numerics.Complex.Abs)), $"k={k} row {i}");
            }
        }
    }

    /// <summary>Residual A v - lambda v of every column in exact rational arithmetic (cube roots to the default accuracy), below 1e-12.</summary>
    private static void AssertRealEigenpair(Matrix m, Decompositions.EigenDecomposition e, int k, params (string, Rational)[] values)
    {
        var env = values.ToDictionary(x => x.Item1, x => x.Item2);
        int n = m.Rows;
        var lambda = e.Eigenvalues[k].Evaluate(env);
        var v = Enumerable.Range(0, n).Select(i => e.Eigenvectors[i, k].Evaluate(env)).ToArray();
        Assert.Contains(v, x => Rational.Abs(x) > Rational.Pow(10, -6));
        var scale = 1 + v.Max(Rational.Abs);
        for (int i = 0; i < n; i++)
        {
            var sum = Rational.Zero;
            for (int j = 0; j < n; j++)
            {
                sum += m[i, j].Evaluate(env) * v[j];
            }

            Assert.True(Rational.Abs(sum - lambda * v[i]) < scale * Rational.Pow(10, -12), $"column {k}, row {i}");
        }
    }

    [Fact]
    public void ThreeByThree_DoubleAndTripleEigenvalues_HaveIndependentEigenvectors()
    {
        var (a, b) = (V("a"), V("b"));
        // diag(a, a, b): a has the eigenspace spanned by e1, e2; a I: the whole space. Every A - lambda I of rank <= 1 has only
        // vanishing cross products of rows, so the vectors must come from the null space
        foreach (var m in new[]
        {
            new Matrix(new[,] { { a, C(0), C(0) }, { C(0), a, C(0) }, { C(0), C(0), b } }),
            new Matrix(new[,] { { a, C(0), C(0) }, { C(0), a, C(0) }, { C(0), C(0), a } }),
            // similar to diag(a, a, b): a I + (b - a) (1,1,1)^T (1,0,0); A - a I has rank 1
            new Matrix(new[,] { { b, C(0), C(0) }, { b - a, a, C(0) }, { b - a, C(0), a } }),
        })
        {
            var e = Decompositions.Eigenvalues(m);
            // exact rational arithmetic at two points: A v = lambda v, and the three vectors are independent (determinant not zero)
            foreach (var (av, bv) in new[] { (2, 5), (7, -3) })
            {
                var env = new Dictionary<string, Rational> { ["a"] = av, ["b"] = bv };
                var v = new Rational[3, 3];
                for (int i = 0; i < 3; i++)
                {
                    for (int j = 0; j < 3; j++)
                    {
                        v[i, j] = e.Eigenvectors[i, j].Evaluate(env);
                    }
                }

                for (int k = 0; k < 3; k++)
                {
                    var lambda = e.Eigenvalues[k].Evaluate(env);
                    for (int i = 0; i < 3; i++)
                    {
                        var sum = m[i, 0].Evaluate(env) * v[0, k] + m[i, 1].Evaluate(env) * v[1, k] + m[i, 2].Evaluate(env) * v[2, k];
                        Assert.Equal(lambda * v[i, k], sum);
                    }
                }

                var det = v[0, 0] * (v[1, 1] * v[2, 2] - v[1, 2] * v[2, 1]) - v[0, 1] * (v[1, 0] * v[2, 2] - v[1, 2] * v[2, 0])
                          + v[0, 2] * (v[1, 0] * v[2, 1] - v[1, 1] * v[2, 0]);
                Assert.False(det.IsZero);
            }
        }
    }

    [Fact]
    public void RepeatedCubicFactor_HasTwoEigenvectorsPerRoot()
    {
        var a = V("a");
        // two copies of the companion block of lambda^3 - lambda - a: every root is a double eigenvalue with a two-dimensional eigenspace,
        // so no cofactor of A - L I works (they all vanish); the null space over Q(a)[L]/(L^3 - L - a) does
        var m = new Matrix(new[,]
        {
            { C(0), C(1), C(0), C(0), C(0), C(0) }, { C(0), C(0), C(1), C(0), C(0), C(0) }, { a, C(1), C(0), C(0), C(0), C(0) },
            { C(0), C(0), C(0), C(0), C(1), C(0) }, { C(0), C(0), C(0), C(0), C(0), C(1) }, { C(0), C(0), C(0), a, C(1), C(0) },
        });
        var e = Decompositions.Eigenvalues(m);
        // at a = 6 the cubic is (l - 2)(l^2 + 2l + 3): one real root 2, twice
        var env = new Dictionary<string, Rational> { ["a"] = 6 };
        var real = new List<int>();
        for (int k = 0; k < 6; k++)
        {
            if (e.Eigenvalues[k].ToString() == e.Eigenvalues[0].ToString())
            {
                real.Add(k);
                AssertRealEigenpair(m, e, k, ("a", 6));
            }
        }

        Assert.Equal(2, real.Count);
        var u = Enumerable.Range(0, 6).Select(i => e.Eigenvectors[i, real[0]].Evaluate(env)).ToArray();
        var w = Enumerable.Range(0, 6).Select(i => e.Eigenvectors[i, real[1]].Evaluate(env)).ToArray();
        Assert.True(Enumerable.Range(0, 6).Any(i => Enumerable.Range(0, 6).Any(j => !(u[i] * w[j] - u[j] * w[i]).IsZero)), "dependent");
    }

    [Fact]
    public void QuarticWithThreeLetters_EigenvectorsNoLongerRunOutOfRange()
    {
        var (a, b, c) = (V("a"), V("b"), V("c"));
        // companion matrix of lambda^4 - a lambda^2 - b lambda - c; at (a, b, c) = (5, 0, -4) it is (l^2 - 1)(l^2 - 4)
        var m = Companion(-c, -b, -a, C(0));
        var e = Decompositions.Eigenvalues(m);
        var env = new Dictionary<string, Rational> { ["a"] = 1, ["b"] = 2, ["c"] = 3 };
        for (int k = 0; k < 4; k++)
        {
            var lambda = Num(e.Eigenvalues[k], env);
            var v = Enumerable.Range(0, 4).Select(i => Num(e.Eigenvectors[i, k], env)).ToArray();
            Assert.Contains(v, x => System.Numerics.Complex.Abs(x) > 1e-6);
            for (int i = 0; i < 4; i++)
            {
                System.Numerics.Complex sum = 0;
                for (int j = 0; j < 4; j++)
                {
                    sum += Num(m[i, j], env) * v[j];
                }

                Assert.True(System.Numerics.Complex.Abs(sum - lambda * v[i]) < 1e-8 * (1 + v.Max(System.Numerics.Complex.Abs)), $"k={k} row {i}");
            }
        }
    }

    /// <summary>A v = lambda v in complex double arithmetic for every column with a nonzero vector (nested radicals).</summary>
    private static void AssertComplexEigenpairs(Matrix m, Decompositions.EigenDecomposition e, params (string, Rational)[] values)
    {
        var env = values.ToDictionary(x => x.Item1, x => x.Item2);
        int n = m.Rows;
        for (int k = 0; k < n; k++)
        {
            var lambda = Num(e.Eigenvalues[k], env);
            var v = Enumerable.Range(0, n).Select(i => Num(e.Eigenvectors[i, k], env)).ToArray();
            Assert.Contains(v, x => System.Numerics.Complex.Abs(x) > 1e-6);
            for (int i = 0; i < n; i++)
            {
                System.Numerics.Complex sum = 0;
                for (int j = 0; j < n; j++)
                {
                    sum += Num(m[i, j], env) * v[j];
                }

                Assert.True(System.Numerics.Complex.Abs(sum - lambda * v[i]) < 1e-8 * (1 + v.Max(System.Numerics.Complex.Abs)), $"k={k} row {i}");
            }
        }
    }

    [Fact]
    public void RationalCubicBlockInAParametricMatrix_HasClosedFormEigenpairs()
    {
        var (a, d) = (V("a"), V("d"));
        // block {1,2,3} is the companion matrix of lambda^3 - lambda - 1 (irreducible, one real root near 1.3247), coupled to the 1x1 block d
        var m = new Matrix(new[,] { { C(0), C(1), C(0), a }, { C(0), C(0), C(1), C(0) }, { C(1), C(1), C(0), C(0) }, { C(0), C(0), C(0), d } });
        var s = Decompositions.SymbolicEigenvalues(m);
        Assert.True(s.IsComplete);
        Assert.Contains("cbrt", string.Join(";", s.Eigenvalues));   // closed forms, not approximations
        AssertComplexEigenpairs(m, Decompositions.Eigenvalues(m), ("a", 2), ("d", 7));
    }

    [Fact]
    public void RationalQuarticMatrix_HasClosedFormEigenvalues()
    {
        // lambda^4 + lambda + 1: the roots are not in a field Q(sqrt d, i), so they are written with the radicals of Ferrari's formula
        var s = Decompositions.SymbolicEigenvalues(Companion(C(1), C(1), C(0), C(0)));
        Assert.Contains("cbrt", string.Join(";", s.Eigenvalues));
        var (sum, prod) = CheckQuartic(s, [1, 1, 0, 0]);
        Assert.True(System.Numerics.Complex.Abs(sum) < 1e-9);
        Assert.True(System.Numerics.Complex.Abs(prod - 1) < 1e-9);
    }

    [Fact]
    public void RationalQuarticWithARationalResolventRoot_UsesSquareRootsOnly()
    {
        // lambda^4 + 2 lambda^2 - 4 lambda + 2 = (lambda^2 + sqrt2 lambda + 2 + sqrt2)(lambda^2 - sqrt2 lambda + 2 - sqrt2): the resolvent cubic
        // A^3 + 4 A^2 - 4 A - 16 = (A + 4)(A - 2)(A + 2) has the positive rational root A = 2 = alpha^2
        var m = Companion(C(2), C(-4), C(2), C(0));
        var s = Decompositions.SymbolicEigenvalues(m);
        CheckQuartic(s, [2, -4, 2, 0]);
        Assert.DoesNotContain("cbrt", string.Join(";", s.Eigenvalues));
    }

    [Fact]
    public void GeneralQuarticWithFourLetters_IsSolvedWithEigenvectors()
    {
        var (a, b, c, d) = (V("a"), V("b"), V("c"), V("d"));
        // a directed 4-cycle with distinct diagonal: det(lambda I - A) = (l-a)(l-b)(l-c)(l-d) - 1, a quartic in four letters without any special form
        var m = new Matrix(new[,] { { a, C(1), C(0), C(0) }, { C(0), b, C(1), C(0) }, { C(0), C(0), c, C(1) }, { C(1), C(0), C(0), d } });
        var e = Decompositions.Eigenvalues(m);
        foreach (var values in new[]
        {
            new (string, Rational)[] { ("a", 1), ("b", 2), ("c", 3), ("d", 5) },
            new (string, Rational)[] { ("a", -2), ("b", 7), ("c", 1), ("d", new Rational(1, 3)) },
        })
        {
            AssertComplexEigenpairs(m, e, values);
            var env = values.ToDictionary(x => x.Item1, x => x.Item2);
            // Vieta: the four roots sum to the trace
            var sum = e.Eigenvalues.Elements.Aggregate(System.Numerics.Complex.Zero, (t, l) => t + Num(l, env));
            Assert.True(System.Numerics.Complex.Abs(sum - (double)env.Values.Aggregate(Rational.Zero, (t, x) => t + x).ToDouble()) < 1e-8);
        }
    }

    [Fact]
    public void QuarticWithLongCoefficients_IsSolvedWithEigenvectors()
    {
        var (a, b, c, d) = (V("a"), V("b"), V("c"), V("d"));
        // companion matrix: det(lambda I - A) = l^4 - (b-c) l^3 - (a+d^2) l^2 - (cd-3) l - (ab+c)
        var m = Companion(a * b + c, c * d - C(3), a + d * d, b - c);
        var e = Decompositions.Eigenvalues(m);
        AssertComplexEigenpairs(m, e, ("a", 1), ("b", 2), ("c", 3), ("d", 5));
        AssertComplexEigenpairs(m, e, ("a", -4), ("b", new Rational(1, 2)), ("c", -1), ("d", 2));
    }
}
