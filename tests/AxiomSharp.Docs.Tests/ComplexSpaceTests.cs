using System.Collections.Immutable;
using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Solving;
using AxiomSharp.FunctionalAnalysis;

namespace AxiomSharp.Docs.Tests;

/// <summary>
/// Complex inner product spaces: Hermitian inner product, Gram–Schmidt, adjoints, unitary/Hermitian/normal operators and the
/// spectral theorem. Reference values are computed by hand in the comments or checked through the defining equations.
/// </summary>
public class ComplexSpaceTests
{
    private static ComplexOf<Rational> Z(int re, int im = 0) => new(re, im);
    private static ImmutableArray<ComplexOf<Rational>> V(params ComplexOf<Rational>[] c) => [.. c];
    private static ComplexMatrixOperator Op(ComplexOf<Rational>[,] a) => new(a);
    private static readonly Rational Tol = new(1, BigInteger.Pow(10, 20));

    [Fact]
    public void Hermitian_inner_product_is_conjugate_symmetric()
    {
        var h = new ComplexHilbertSpace(2);
        var x = V(Z(1, 1), Z(2));
        var y = V(Z(0, 1), Z(1, -1));
        // <x, y> = (1+i)(-i) + 2(1+i) = 1 - i + 2 + 2i = 3 + i
        Assert.Equal(Z(3, 1), h.InnerProduct(x, y));
        Assert.Equal(Z(3, -1), h.InnerProduct(y, x));
        // ||x||^2 = |1+i|^2 + 4 = 6
        Assert.Equal(new Rational(6), h.NormSquared(x));
        Assert.True(h.VerifyInnerProductAxioms(x, y, V(Z(2, -3), Z(0, 5)), Z(1, 2)));
        Assert.True(h.VerifyCauchySchwarz(x, y));   // |3+i|^2 = 10 <= 6 * 3 = 18
    }

    [Fact]
    public void Gram_Schmidt_over_Q_i()
    {
        var h = new ComplexHilbertSpace(2);
        // w1 = (1, i); <(1,0), w1> = 1, ||w1||^2 = 2, so w2 = (1, 0) - (1/2)(1, i) = (1/2, -i/2)
        var w = h.GramSchmidtOrthogonal([V(Z(1), Z(0, 1)), V(Z(1), Z(0)), V(Z(2), Z(0, 2))]);
        Assert.Equal(2, w.Length);   // the third vector is 2 w1 and is dropped
        Assert.Equal(V(new ComplexOf<Rational>(new Rational(1, 2)), new ComplexOf<Rational>(Rational.Zero, new Rational(-1, 2))).ToArray(), w[1].ToArray());
        Assert.True(h.AreOrthogonal(w[0], w[1]));
        // e1 = (1, i)/sqrt2 = (sqrt2/2, i sqrt2/2); ||w2||^2 = 1/2, e2 = w2 * sqrt2 = (sqrt2/2, -i sqrt2/2)
        var e = h.GramSchmidt([V(Z(1), Z(0, 1)), V(Z(1), Z(0))]);
        var half = new Rational(1, 2);
        Assert.Equal(AlgebraicNumber.Make(0, half, 0, 0, 2), e[0][0]);
        Assert.Equal(AlgebraicNumber.Make(0, 0, 0, half, 2), e[0][1]);
        Assert.Equal(AlgebraicNumber.Make(0, 0, 0, -half, 2), e[1][1]);
        // Fourier coefficients of u = (1, 1): <u, w1>/2 = (1 - i)/2, <u, w2>/(1/2) = 2 (1/2 + i/2) = 1 + i
        var c = h.FourierCoefficients(V(Z(1), Z(1)), w);
        Assert.Equal(new ComplexOf<Rational>(half, -half), c[0]);
        Assert.Equal(Z(1, 1), c[1]);
    }

    [Fact]
    public void Adjoint_and_operator_classes()
    {
        // Pauli matrix sigma_y = [[0, -i], [i, 0]] is Hermitian and unitary
        var sy = Op(new[,] { { Z(0), Z(0, -1) }, { Z(0, 1), Z(0) } });
        Assert.True(sy.IsHermitian && sy.IsUnitary && sy.IsNormal);
        Assert.False(sy.IsSkewHermitian);
        // [[3/5, 4i/5], [4i/5, 3/5]]: U*U = I since 9/25 + 16/25 = 1 and (3/5)(4i/5) + (-4i/5)(3/5) = 0
        var f = new Rational(1, 5);
        var u = Op(new[,] { { new ComplexOf<Rational>(3 * f), new ComplexOf<Rational>(0, 4 * f) }, { new ComplexOf<Rational>(0, 4 * f), new ComplexOf<Rational>(3 * f) } });
        Assert.True(u.IsUnitary);
        Assert.False(u.IsHermitian);
        var x = V(Z(1, 2), Z(-3));
        var y = V(Z(0, 1), Z(2, 2));
        var h = new ComplexHilbertSpace(2);
        Assert.Equal(h.InnerProduct(x, y), h.InnerProduct(u.Apply(x), u.Apply(y)));   // unitary maps preserve <.,.>
        // a 2x3 operator: <Ax, y> = <x, A* y>
        var a = Op(new[,] { { Z(1, 1), Z(0, 2), Z(3) }, { Z(-1), Z(4, -1), Z(0, 1) } });
        Assert.True(a.VerifyAdjoint(V(Z(1), Z(2, 1), Z(0, -1)), V(Z(5, 1), Z(-2))));
        Assert.Equal(Z(1, -1), a.Adjoint()[0, 0]);
        Assert.Equal(Z(4, 1), a.Adjoint()[1, 1]);
        // [[0, 1], [-1, 0]] = i sigma_y is skew-Hermitian; [[1, 1], [-1, 1]] is normal (AA* = A*A = 2I), [[1, 1], [0, 1]] is not
        Assert.True(Op(new[,] { { Z(0), Z(1) }, { Z(-1), Z(0) } }).IsSkewHermitian);
        Assert.True(Op(new[,] { { Z(1), Z(1) }, { Z(-1), Z(1) } }).IsNormal);
        Assert.False(Op(new[,] { { Z(1), Z(1) }, { Z(0), Z(1) } }).IsNormal);
    }

    [Fact]
    public void Spectral_theorem_with_rational_eigenvalues()
    {
        // [[2, i], [-i, 2]]: chi = (l - 2)^2 - 1, eigenvalues 1 and 3; (A - 3I) v = 0 for v = (i, 1), P_3 = v v* / 2
        var a = Op(new[,] { { Z(2), Z(0, 1) }, { Z(0, -1), Z(2) } });
        var s = a.SpectralDecomposition();
        Assert.True(s.IsExact);
        Assert.Equal(new Rational[] { 3, -4, 1 }, s.CharacteristicPolynomial.ToArray());
        Assert.Equal(new Rational[] { 1, 3 }, s.Eigenvalues.Select(e => e.Approximation).ToArray());
        var p3 = s.Eigenvalues[1].Projection;
        var half = new Rational(1, 2);
        Assert.Equal(AlgebraicNumber.Of(half), p3[0][0]);
        Assert.Equal(AlgebraicNumber.Gaussian(0, half), p3[0][1]);
        Assert.Equal(AlgebraicNumber.Gaussian(0, -half), p3[1][0]);
        var v = s.Eigenvalues[1].Eigenvectors.Single();
        Assert.Equal(v[0], AlgebraicNumber.I * v[1]);   // proportional to (i, 1)
        AssertMatrix(Identity(2), s.Reconstruct(0));
        AssertMatrix(Rows(a), s.Reconstruct(1));
    }

    [Fact]
    public void Spectral_theorem_with_a_repeated_eigenvalue()
    {
        // [[1, i, 0], [-i, 1, 0], [0, 0, 2]]: the 2x2 block has eigenvalues 0 and 2, so 2 has multiplicity 2
        var a = Op(new[,] { { Z(1), Z(0, 1), Z(0) }, { Z(0, -1), Z(1), Z(0) }, { Z(0), Z(0), Z(2) } });
        var s = a.SpectralDecomposition();
        var two = Assert.Single(s.Eigenvalues, e => e.Approximation == 2);
        Assert.Equal(2, two.Multiplicity);
        Assert.Equal(2, two.Eigenvectors.Length);
        var h = Hermitian(two.Eigenvectors[0], two.Eigenvectors[1]);
        Assert.True(h.IsZero);
        foreach (var v in two.Eigenvectors)
        {
            AssertEigen(a, AlgebraicNumber.Of(2), v);
        }

        AssertMatrix(Rows(a), s.Reconstruct(1));
    }

    [Fact]
    public void Spectral_theorem_with_quadratic_eigenvalues()
    {
        // [[1, i], [-i, 0]]: chi = l(l - 1) - 1 = l^2 - l - 1, eigenvalues (1 -+ sqrt5)/2
        var a = Op(new[,] { { Z(1), Z(0, 1) }, { Z(0, -1), Z(0) } });
        var s = a.SpectralDecomposition();
        Assert.True(s.IsExact);
        var half = new Rational(1, 2);
        Assert.Equal(AlgebraicNumber.Make(half, -half, 0, 0, 5), s.Eigenvalues[0].Exact);
        Assert.Equal(AlgebraicNumber.Make(half, half, 0, 0, 5), s.Eigenvalues[1].Exact);
        foreach (var e in s.Eigenvalues)
        {
            AssertEigen(a, e.Exact!.Value, e.Eigenvectors.Single());
        }
        // eigenvectors of different eigenvalues are orthogonal
        Assert.True(Hermitian(s.Eigenvalues[0].Eigenvectors[0], s.Eigenvalues[1].Eigenvectors[0]).IsZero);
        AssertMatrix(Rows(a), s.Reconstruct(1));
        AssertMatrix(Identity(2), s.Reconstruct(0));
    }

    [Fact]
    public void Spectral_theorem_with_an_irreducible_cubic()
    {
        // [[1, i, 0], [-i, 0, 1], [0, 1, 2]]: chi = (l-1)(l^2 - 2l - 1) - (l - 2) = l^3 - 3l^2 + 3 (Eisenstein at 3: irreducible)
        var a = Op(new[,] { { Z(1), Z(0, 1), Z(0) }, { Z(0, -1), Z(0), Z(1) }, { Z(0), Z(1), Z(2) } });
        var s = a.SpectralDecomposition(EvaluationContext.Empty.WithDigits(30));
        Assert.Equal(new Rational[] { 3, 0, -3, 1 }, s.CharacteristicPolynomial.ToArray());
        Assert.Equal(3, s.Eigenvalues.Length);
        Assert.False(s.IsExact);
        // the trace is the sum of the eigenvalues: 1 + 0 + 2 = 3
        Assert.True(Rational.Abs(s.Eigenvalues.Aggregate(Rational.Zero, (t, e) => t + e.Approximation) - 3) < Tol);
        var e0 = s.Eigenvalues[0];
        var k = e0.Field;
        Assert.Equal(3, k.Degree);
        // exact over K(i): A v = theta v, P^2 = P, P* = P
        var theta = new ComplexFieldElement(k.Generator, k.Zero);
        var v = e0.FieldEigenvectors.Single();
        for (int i = 0; i < 3; i++)
        {
            var av = new ComplexFieldElement(k.Zero, k.Zero);
            for (int j = 0; j < 3; j++)
            {
                av += Lift(k, a[i, j]) * v[j];
            }

            Assert.Equal(theta * v[i], av);
        }
        var p = e0.FieldProjection;
        for (int i = 0; i < 3; i++)
        {
            for (int j = 0; j < 3; j++)
            {
                var pp = new ComplexFieldElement(k.Zero, k.Zero);
                for (int t = 0; t < 3; t++)
                {
                    pp += p[i][t] * p[t][j];
                }

                Assert.Equal(p[i][j], pp);
                Assert.Equal(p[j][i].Conjugate(), p[i][j]);
            }
        }
        // closed form: three real roots, trigonometric form; it agrees with the approximation. The arccos argument here is
        // -1/2, so arccos(-1/2) = 2π/3 and the roots read 1 + 2cos(2π/9 - 2kπ/3) with an exact multiple of π
        foreach (var e in s.Eigenvalues)
        {
            Assert.Contains("cos", e.Value.ToString());
            Assert.True(Rational.Abs(e.Value.Evaluate(EvaluationContext.Empty.WithDigits(40)) - e.Approximation) < Tol);
        }
        AssertMatrix(Identity(3), s.Reconstruct(0));
        AssertMatrix(Rows(a), s.Reconstruct(1));
    }

    [Fact]
    public void Spectrum_of_an_irreducible_cubic_has_closed_forms()
    {
        // lambda^3 - 2: real root 2^(1/3), pair 2^(1/3)(-1/2 +- i sqrt3/2)
        var values = FiniteSpectrum.Roots(Polynomial.Of(-2, 0, 0, 1));
        var ctx = EvaluationContext.Empty.WithDigits(40);
        var c = RationalMath.Root(2, 3, 45);
        Assert.Equal(3, values.Length);
        foreach (var v in values)
        {
            Assert.NotNull(v.ExactReal);
            Assert.True(Rational.Abs(v.ExactReal!.Evaluate(ctx) - v.Value.Re) < Tol);
            Assert.True(Rational.Abs(v.ExactImaginary!.Evaluate(ctx) - v.Value.Im) < Tol);
        }
        Assert.True(Rational.Abs(Assert.Single(values, v => v.Value.Im.IsZero).ExactReal!.Evaluate(ctx) - c) < Tol);
    }

    [Fact]
    public void Non_hermitian_matrices_are_rejected()
        => Assert.Throws<InvalidOperationException>(() => Op(new[,] { { Z(1), Z(1) }, { Z(0), Z(1) } }).SpectralDecomposition());

    private static ComplexFieldElement Lift(NumberField k, ComplexOf<Rational> z) => new(k.FromRational(z.Re), k.FromRational(z.Im));

    private static AlgebraicNumber Hermitian(ImmutableArray<AlgebraicNumber> x, ImmutableArray<AlgebraicNumber> y)
    {
        var s = AlgebraicNumber.Zero;
        for (int i = 0; i < x.Length; i++)
        {
            s += x[i] * y[i].Conjugate();
        }

        return s;
    }

    private static void AssertEigen(ComplexMatrixOperator a, AlgebraicNumber lambda, ImmutableArray<AlgebraicNumber> v)
    {
        for (int i = 0; i < a.Rows; i++)
        {
            var s = AlgebraicNumber.Zero;
            for (int j = 0; j < a.Columns; j++)
            {
                s += AlgebraicNumber.Of(a[i, j]) * v[j];
            }

            Assert.Equal(lambda * v[i], s);
        }
    }

    private static void AssertMatrix(ImmutableArray<ImmutableArray<ComplexOf<Rational>>> expected, ImmutableArray<ImmutableArray<ComplexOf<Rational>>> actual)
        => Assert.Equal(expected.SelectMany(r => r).ToArray(), actual.SelectMany(r => r).ToArray());

    private static ImmutableArray<ImmutableArray<ComplexOf<Rational>>> Rows(ComplexMatrixOperator a)
        => [.. Enumerable.Range(0, a.Rows).Select(i => Enumerable.Range(0, a.Columns).Select(j => a[i, j]).ToImmutableArray())];

    private static ImmutableArray<ImmutableArray<ComplexOf<Rational>>> Identity(int n)
        => [.. Enumerable.Range(0, n).Select(i => Enumerable.Range(0, n).Select(j => i == j ? ComplexOf<Rational>.One : ComplexOf<Rational>.Zero).ToImmutableArray())];
}
