using System.Collections.Immutable;
using AxiomSharp.FunctionalAnalysis;

namespace AxiomSharp.Docs.Tests;

/// <summary>
/// Spectral theorem for normal (not necessarily Hermitian) matrices: complex eigenvalues, orthogonal eigenspaces, exact
/// reconstruction. Expected eigenvalues are derived by hand in the comments; eigenvectors are checked through $Av = \lambda v$.
/// </summary>
public class NormalSpectralTests
{
    private static ComplexOf<Rational> Z(int re, int im = 0) => new(re, im);
    private static ComplexMatrixOperator Op(ComplexOf<Rational>[,] a) => new(a);

    [Fact]
    public void Rotation_has_eigenvalues_plus_minus_i()
    {
        // rotation by 90 degrees: chi = x^2 + 1, eigenvalues -i, i; for i the eigenvector (1, -i), P_i = v v*/2 = 1/2 [[1, i], [-i, 1]]
        var a = Op(new[,] { { Z(0), Z(-1) }, { Z(1), Z(0) } });
        Assert.False(a.IsHermitian);
        var s = a.NormalSpectralDecomposition();
        Assert.True(s.IsExact);
        Assert.Equal(2, s.Eigenvalues.Length);
        Assert.Equal(AlgebraicNumber.I, s.Eigenvalues[1].Exact);
        Assert.Equal(-AlgebraicNumber.I, s.Eigenvalues[0].Exact);
        var p = s.Eigenvalues[1].Projection;
        Assert.True((p[0][0] - new Rational(1, 2)).IsZero);
        Assert.True((p[0][1] - AlgebraicNumber.Gaussian(0, new Rational(1, 2))).IsZero);
        Assert.True((p[1][0] - AlgebraicNumber.Gaussian(0, new Rational(-1, 2))).IsZero);
        foreach (var e in s.Eigenvalues)
        {
            foreach (var v in e.Eigenvectors)
            {
                AssertEigen(a, e.Exact!.Value, v);
            }
        }

        AssertMatrix(Rows(a), s.Reconstruct(1));
        AssertMatrix(Identity(2), s.Reconstruct(0));
        // A^2 = -I
        AssertMatrix(Scale(Identity(2), Z(-1)), s.Reconstruct(2));
    }

    [Fact]
    public void Complex_symmetric_normal_matrix()
    {
        // A = [[1, i], [i, 1]]: A A* = A* A = 2I; eigenvalues 1 + i (vector (1, 1)) and 1 - i (vector (1, -1))
        var a = Op(new[,] { { Z(1), Z(0, 1) }, { Z(0, 1), Z(1) } });
        Assert.True(a.IsNormal);
        var s = a.NormalSpectralDecomposition();
        Assert.Equal([AlgebraicNumber.Gaussian(1, -1), AlgebraicNumber.Gaussian(1, 1)], s.Eigenvalues.Select(e => e.Exact!.Value));
        foreach (var e in s.Eigenvalues)
        {
            foreach (var v in e.Eigenvectors)
            {
                AssertEigen(a, e.Exact!.Value, v);
            }
        }

        AssertMatrix(Rows(a), s.Reconstruct(1));
    }

    [Fact]
    public void Cyclic_permutation_has_the_cube_roots_of_unity()
    {
        // the 3-cycle C e_k = e_{k+1}: chi = x^3 - 1, eigenvalues 1 and (-1 +- i sqrt 3)/2, orthogonal eigenvectors (1, w^-1, w^-2)
        var a = Op(new[,] { { Z(0), Z(0), Z(1) }, { Z(1), Z(0), Z(0) }, { Z(0), Z(1), Z(0) } });
        var s = a.NormalSpectralDecomposition();
        Assert.True(s.IsExact);
        Assert.Equal(3, s.Eigenvalues.Length);
        Assert.All(s.Eigenvalues, e => Assert.Equal(1, e.Multiplicity));
        foreach (var e in s.Eigenvalues)
        {
            Assert.True((e.Exact!.Value.Pow(3) - AlgebraicNumber.One).IsZero);
            AssertEigen(a, e.Exact.Value, Assert.Single(e.Eigenvectors));
        }
        // eigenvectors of different eigenvalues are orthogonal
        Assert.True(Inner(s.Eigenvalues[0].Eigenvectors[0], s.Eigenvalues[1].Eigenvectors[0]).IsZero);
        AssertMatrix(Rows(a), s.Reconstruct(1));
        AssertMatrix(Identity(3), s.Reconstruct(3));   // C^3 = I
    }

    [Fact]
    public void Repeated_complex_eigenvalue()
    {
        // block diag(rotation, i): eigenvalue i twice (vectors (1, -i, 0) and e_3), -i once; chi * conj(chi) = (x^2 + 1)^3
        var a = Op(new[,] { { Z(0), Z(-1), Z(0) }, { Z(1), Z(0), Z(0) }, { Z(0), Z(0), Z(0, 1) } });
        var s = a.NormalSpectralDecomposition();
        Assert.Equal([1, 2], s.Eigenvalues.Select(e => e.Multiplicity));
        Assert.Equal([Rational.One, Rational.Zero, Rational.One], s.AnnihilatingPolynomial.ToArray());
        var i = s.Eigenvalues[1];
        Assert.Equal(AlgebraicNumber.I, i.Exact);
        Assert.Equal(2, i.Eigenvectors.Length);
        Assert.True(Inner(i.Eigenvectors[0], i.Eigenvectors[1]).IsZero);
        foreach (var v in i.Eigenvectors)
        {
            AssertEigen(a, AlgebraicNumber.I, v);
        }

        AssertMatrix(Rows(a), s.Reconstruct(1));
    }

    [Fact]
    public void Five_cycle_eigenvalues_without_closed_form_are_certified()
    {
        // the 5-cycle has the fifth roots of unity; x^4 + x^3 + x^2 + x + 1 does not split over a field Q(sqrt d, i),
        // so the four primitive roots are approximations, while the reconstruction stays exact
        var c = new ComplexOf<Rational>[5, 5];
        for (int r = 0; r < 5; r++)
        {
            for (int col = 0; col < 5; col++)
            {
                c[r, col] = r == (col + 1) % 5 ? Z(1) : Z(0);
            }
        }

        var a = Op(c);
        var s = a.NormalSpectralDecomposition();
        Assert.Equal(5, s.Eigenvalues.Length);
        Assert.Equal(5, s.Eigenvalues.Sum(e => e.Multiplicity));
        var tol = new Rational(1, BigInteger.Pow(10, 20));
        foreach (var e in s.Eigenvalues)
        {
            var lambda = e.Approximation;
            // |lambda| = 1 and lambda^5 = 1
            Assert.True(Rational.Abs((lambda * lambda.Conjugate()).Re - 1) < tol);
            var v = Assert.Single(e.Eigenvectors);
            for (int r = 0; r < 5; r++)
            {
                var av = ComplexOf<Rational>.Zero;
                for (int col = 0; col < 5; col++)
                {
                    av += a[r, col] * v[col].Approximate();
                }

                var diff = av - lambda * v[r].Approximate();
                Assert.True((diff * diff.Conjugate()).Re < tol, $"A v != lambda v for lambda = {e.Value}");
            }
        }
        AssertMatrix(Rows(a), s.Reconstruct(1));
        AssertMatrix(Identity(5), s.Reconstruct(5));
    }

    [Fact]
    public void Non_normal_matrices_are_rejected()
        => Assert.Throws<InvalidOperationException>(() => Op(new[,] { { Z(1), Z(1) }, { Z(0), Z(1) } }).NormalSpectralDecomposition());

    private static AlgebraicNumber Inner(ImmutableArray<AlgebraicNumber> x, ImmutableArray<AlgebraicNumber> y)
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
        Assert.Contains(v, z => !z.IsZero);
        for (int i = 0; i < a.Rows; i++)
        {
            var s = AlgebraicNumber.Zero;
            for (int j = 0; j < a.Columns; j++)
            {
                s += AlgebraicNumber.Of(a[i, j]) * v[j];
            }

            Assert.True((lambda * v[i] - s).IsZero);
        }
    }

    private static void AssertMatrix(ImmutableArray<ImmutableArray<ComplexOf<Rational>>> expected, ImmutableArray<ImmutableArray<ComplexOf<Rational>>> actual)
        => Assert.Equal(expected.SelectMany(r => r).ToArray(), actual.SelectMany(r => r).ToArray());

    private static ImmutableArray<ImmutableArray<ComplexOf<Rational>>> Rows(ComplexMatrixOperator a)
        => [.. Enumerable.Range(0, a.Rows).Select(i => Enumerable.Range(0, a.Columns).Select(j => a[i, j]).ToImmutableArray())];

    private static ImmutableArray<ImmutableArray<ComplexOf<Rational>>> Identity(int n)
        => [.. Enumerable.Range(0, n).Select(i => Enumerable.Range(0, n).Select(j => i == j ? ComplexOf<Rational>.One : ComplexOf<Rational>.Zero).ToImmutableArray())];

    private static ImmutableArray<ImmutableArray<ComplexOf<Rational>>> Scale(ImmutableArray<ImmutableArray<ComplexOf<Rational>>> m, ComplexOf<Rational> c)
        => [.. m.Select(r => r.Select(z => z * c).ToImmutableArray())];
}
