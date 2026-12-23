using System.Numerics;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.LinearAlgebra.Tests;

/// <summary>
/// Eigenvalues that are roots of irreducible factors of degree $\ge 3$: eigenspaces, Jordan chains and orthonormal bases are
/// computed exactly over $\mathbb{Q}(\theta)$ and mapped to the approximate roots. The checks use the defining equations
/// ($Av = \lambda v$, $AP = PJ$, $Q^{\mathsf T}Q = I$) evaluated with the approximations.
/// </summary>
public class NumberFieldSpectralTests
{
    private static readonly Rational Tol = new(1, BigInteger.Pow(10, 20));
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

    /// <summary>Companion matrix of $\lambda^n + c_{n-1}\lambda^{n-1} + \dots + c_0$; its characteristic polynomial is that polynomial.</summary>
    private static int[,] Companion(params int[] c)
    {
        int n = c.Length;
        var a = new int[n, n];
        for (int i = 1; i < n; i++)
        {
            a[i, i - 1] = 1;
        }

        for (int i = 0; i < n; i++)
        {
            a[i, n - 1] = -c[i];
        }

        return a;
    }

    private static int[,] BlockDiagonal(int[,] b, int copies)
    {
        int k = b.GetLength(0);
        var a = new int[k * copies, k * copies];
        for (int c = 0; c < copies; c++)
        {
            for (int i = 0; i < k; i++)
            {
                for (int j = 0; j < k; j++)
                {
                    a[c * k + i, c * k + j] = b[i, j];
                }
            }
        }

        return a;
    }

    /// <summary>An entry $x$ or $x + y\,i$ (linear in the variable <c>i</c>) as a rational complex number.</summary>
    private static ComplexOf<Rational> ToComplex(Expression e)
    {
        if (e.GetVariables().Count == 0)
        {
            return new ComplexOf<Rational>(e.Evaluate(Ctx));
        }

        var re = e.Evaluate(Ctx.With("i", Rational.Zero));
        var im = e.Evaluate(Ctx.With("i", Rational.One)) - re;
        return new ComplexOf<Rational>(re, im);
    }

    private static Rational Size(ComplexOf<Rational> z) => Rational.Abs(z.Re) + Rational.Abs(z.Im);

    [Fact]
    public void Cubic_eigenvalues_have_closed_forms_and_exact_field_eigenvectors()
    {
        // companion matrix of lambda^3 - 2: roots 2^(1/3) and 2^(1/3) * (-1/2 +- (sqrt3/2) i)
        var a = Companion(-2, 0, 0);
        var sys = Spectral.Eigen(M(a), EvaluationContext.Empty.WithDigits(30));
        var cbrt2 = RationalMath.Root(2, 3, 45);
        var sqrt3 = RationalMath.Sqrt(3, 45);
        var expected = new[] { new ComplexOf<Rational>(cbrt2), new ComplexOf<Rational>(-cbrt2 / 2, cbrt2 * sqrt3 / 2), new ComplexOf<Rational>(-cbrt2 / 2, -cbrt2 * sqrt3 / 2) };
        Assert.Equal(3, sys.Eigenvalues.Length);
        foreach (var e in sys.Eigenvalues)
        {
            Assert.True(e.IsClosedForm);
            Assert.False(e.IsExact);   // not in a field Q(sqrt d, i)
            Assert.Equal(new Rational[] { -2, 0, 0, 1 }, e.MinimalPolynomial.ToArray());
            // the closed form evaluates to one of the known roots
            var value = ToComplex(e.Value);
            Assert.Contains(expected, z => Size(z - value) < Tol);

            // exact check over K = Q(theta): A v = theta v componentwise in Q[x]/(x^3 - 2)
            var k = e.Field!;
            var v = Assert.Single(e.FieldEigenvectors);
            for (int i = 0; i < 3; i++)
            {
                var av = k.Zero;
                for (int j = 0; j < 3; j++)
                {
                    av += new Rational(a[i, j]) * v[j];
                }

                Assert.Equal(k.Generator * v[i], av);
            }
            // the closed-form eigenvector satisfies A v = lambda v at the closed-form lambda
            var w = Assert.Single(e.ClosedFormEigenvectors).Elements.Select(ToComplex).ToArray();
            for (int i = 0; i < 3; i++)
            {
                var aw = ComplexOf<Rational>.Zero;
                for (int j = 0; j < 3; j++)
                {
                    aw += new ComplexOf<Rational>(new Rational(a[i, j])) * w[j];
                }

                Assert.True(Size(aw - value * w[i]) < Tol);
            }
        }
    }

    [Fact]
    public void Casus_irreducibilis_eigenvalues_are_cosines()
    {
        // lambda^3 - 3 lambda + 1 has the three real roots 2 cos(2 pi k / 9), k = 1, 2, 4
        // (with lambda = 2 cos t: 8cos^3 t - 6 cos t = 2 cos 3t = -1, so 3t = 2pi/3 + 2 pi m)
        var a = Companion(1, -3, 0);
        var sys = Spectral.Eigen(M(a), EvaluationContext.Empty.WithDigits(30));
        var pi = RationalMath.Pi(45);
        var expected = new[] { 8, 4, 2 }.Select(k => 2 * RationalMath.Cos(new Rational(k, 9) * pi, 45)).ToArray();   // ascending
        Assert.Equal(3, sys.Eigenvalues.Length);
        for (int r = 0; r < 3; r++)
        {
            var e = sys.Eigenvalues[r];
            Assert.True(e.IsClosedForm && e.IsReal);
            // the arccos argument is -1/2, so arccos(-1/2) = 2π/3 and the roots are 2cos with an exact multiple of π
            Assert.Contains("cos", e.Value.ToString());
            Assert.True(Rational.Abs(e.Value.Evaluate(Ctx) - expected[r]) < Tol);
            var w = e.ClosedFormEigenvectors[0].Elements.Select(x => x.Evaluate(Ctx)).ToArray();
            for (int i = 0; i < 3; i++)
            {
                var aw = Rational.Zero;
                for (int j = 0; j < 3; j++)
                {
                    aw += new Rational(a[i, j]) * w[j];
                }

                Assert.True(Rational.Abs(aw - expected[r] * w[i]) < Tol);
            }
        }
    }

    [Fact]
    public void Quintic_eigenvalues_keep_the_field_representation()
    {
        // lambda^5 - lambda - 1 is irreducible (no closed form by radicals); the eigenvectors are still exact over Q(theta)
        var a = Companion(-1, -1, 0, 0, 0);
        var sys = Spectral.Eigen(M(a), EvaluationContext.Empty.WithDigits(30));
        Assert.Equal(5, sys.Eigenvalues.Length);
        foreach (var e in sys.Eigenvalues)
        {
            Assert.False(e.IsClosedForm);
            Assert.Empty(e.ClosedFormEigenvectors);
            var k = e.Field!;
            Assert.Equal(5, k.Degree);
            var v = Assert.Single(e.FieldEigenvectors);
            for (int i = 0; i < 5; i++)
            {
                var av = k.Zero;
                for (int j = 0; j < 5; j++)
                {
                    av += new Rational(a[i, j]) * v[j];
                }

                Assert.Equal(k.Generator * v[i], av);
            }
        }
    }

    [Fact]
    public void Eigenspace_OfRepeatedCubicRoots_HasFullDimension()
    {
        // two copies of the companion block of lambda^3 - 2: every root has algebraic and geometric multiplicity 2,
        // and now two independent eigenvectors are returned for each (approximate) root
        var a = BlockDiagonal(Companion(-2, 0, 0), 2);
        var sys = Spectral.Eigen(M(a), EvaluationContext.Empty.WithDigits(30));
        Assert.Equal(3, sys.Eigenvalues.Length);
        foreach (var e in sys.Eigenvalues)
        {
            Assert.False(e.IsExact);
            Assert.Equal((2, 2), (e.AlgebraicMultiplicity, e.GeometricMultiplicity));
            Assert.Equal(2, e.Eigenvectors.Length);
            var vs = e.Eigenvectors.Select(v => v.Elements.Select(ToComplex).ToArray()).ToArray();
            foreach (var v in vs)
            {
                for (int i = 0; i < 6; i++)
                {
                    var av = ComplexOf<Rational>.Zero;
                    for (int j = 0; j < 6; j++)
                    {
                        av += new ComplexOf<Rational>(new Rational(a[i, j])) * v[j];
                    }

                    Assert.True(Size(av - e.Approximation * v[i]) < Tol);
                }
            }
            // independent: the first block carries one vector, the second block the other (supports are disjoint)
            Assert.True(vs.Any(v => v.Take(3).Any(x => !x.IsZero)) && vs.Any(v => v.Skip(3).Any(x => !x.IsZero)));
        }
        Assert.True(Spectral.Diagonalize(M(a)).P.Columns == 6);
    }

    [Fact]
    public void Jordan_OfDefectiveCubicRoots()
    {
        // companion matrix of (lambda^3 - 2)^2: non-derogatory, so each of the three roots has one block of size 2
        var a = Companion(4, 0, 0, -4, 0, 0);
        var j = Spectral.Jordan(M(a), EvaluationContext.Empty.WithDigits(30));
        Assert.False(j.IsExact);
        Assert.Equal(new[] { 2, 2, 2 }, j.Blocks.Select(b => b.Size).ToArray());
        // A P = P J, checked entrywise with the approximate entries
        var p = new ComplexOf<Rational>[6, 6];
        var jj = new ComplexOf<Rational>[6, 6];
        for (int r = 0; r < 6; r++)
        {
            for (int c = 0; c < 6; c++)
            {
                p[r, c] = ToComplex(j.P[r, c]);
                jj[r, c] = ToComplex(j.J[r, c]);
            }
        }

        for (int r = 0; r < 6; r++)
        {
            for (int c = 0; c < 6; c++)
            {
                ComplexOf<Rational> ap = ComplexOf<Rational>.Zero, pj = ComplexOf<Rational>.Zero;
                for (int k = 0; k < 6; k++)
                {
                    ap += new ComplexOf<Rational>(new Rational(a[r, k])) * p[k, c];
                    pj += p[r, k] * jj[k, c];
                }
                Assert.True(Size(ap - pj) < Tol, $"({r},{c})");
            }
        }
        // the decomposition's column matrix is now complete (no zero columns)
        var dec = Decompositions.Eigenvalues(M(a));
        for (int c = 0; c < 6; c++)
        {
            Assert.Contains(Enumerable.Range(0, 6), r => !ToComplex(dec.Eigenvectors[r, c]).IsZero);
        }
    }

    [Fact]
    public void OrthogonalDiagonalize_RepeatedIrrationalCubic()
    {
        // B = [[0,1,0],[1,0,1],[0,1,1]] has chi = lambda^3 - lambda^2 - 2 lambda + 1 (no rational root: chi(1) = -1, chi(-1) = 1);
        // blockdiag(B, B) has three double eigenvalues; Q must still be orthogonal and diagonalise A
        var b = new[,] { { 0, 1, 0 }, { 1, 0, 1 }, { 0, 1, 1 } };
        var a = BlockDiagonal(b, 2);
        var od = Spectral.OrthogonalDiagonalize(M(a), EvaluationContext.Empty.WithDigits(30));
        Assert.False(od.IsExact);
        var q = new Rational[6, 6];
        var d = new Rational[6];
        for (int r = 0; r < 6; r++)
        {
            for (int c = 0; c < 6; c++)
            {
                q[r, c] = od.Q[r, c].Evaluate(Ctx);
            }

            d[r] = od.D[r, r].Evaluate(Ctx);
        }
        for (int r = 0; r < 6; r++)
        {
            for (int c = 0; c < 6; c++)
            {
                Rational qtq = Rational.Zero, qtaq = Rational.Zero;
                for (int k = 0; k < 6; k++)
                {
                    qtq += q[k, r] * q[k, c];
                    for (int l = 0; l < 6; l++)
                    {
                        qtaq += q[k, r] * a[k, l] * q[l, c];
                    }
                }
                Assert.True(Rational.Abs(qtq - (r == c ? 1 : 0)) < Tol);
                Assert.True(Rational.Abs(qtaq - (r == c ? d[r] : Rational.Zero)) < Tol);
            }
        }
    }

    [Fact]
    public void NumberField_Arithmetic()
    {
        // K = Q(theta), theta^3 = 2: (1 + theta)(1 - theta + theta^2) = 1 + theta^3 = 3, so 1/(1 + theta) = (1 - theta + theta^2)/3
        var k = new NumberField([new Rational(-2), Rational.Zero, Rational.Zero, Rational.One]);
        var t = k.Generator;
        var one = k.One;
        Assert.Equal(k.FromRational(2), t * t * t);
        var inv = (one + t).Reciprocal();
        Assert.Equal(new Rational(1, 3) * (one - t + t * t), inv);
        Assert.Equal(one, inv * (one + t));
        // evaluation at the real root 2^(1/3) is a homomorphism
        var root = new ComplexOf<Rational>(RationalMath.Root(2, 3, 40));
        var value = inv.Evaluate(root);
        Assert.True(Rational.Abs(value.Re * (1 + root.Re) - 1) < Tol);
        // a reducible modulus is detected at the first zero divisor: x^2 - 1, (x - 1)(x + 1) = 0
        var bad = new NumberField([Rational.NegativeOne, Rational.Zero, Rational.One]);
        Assert.Throws<ArithmeticException>(() => (bad.Generator - bad.One).Reciprocal());
    }
}
