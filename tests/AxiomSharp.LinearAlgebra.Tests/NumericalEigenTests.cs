using System.Numerics;
using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.LinearAlgebra.Tests;

public class NumericalEigenTests
{
    private static void Same(Complex[] expected, IReadOnlyList<Complex> actual, double tolerance = 1e-12)
    {
        Assert.Equal(expected.Length, actual.Count);
        for (int i = 0; i < expected.Length; i++)
        {
            Assert.True(Complex.Abs(expected[i] - actual[i]) < tolerance, $"{expected[i]} and {actual[i]}");
        }
    }

    private static double Size(Matrix<Complex> m) => m.AsSpan().ToArray().Max(Complex.Abs);

    [Fact]
    public void Known_eigenvalues()
    {
        Matrix<double> rotation = [[0, -1], [1, 0]];
        Same([-Complex.ImaginaryOne, Complex.ImaginaryOne], rotation.Eigen().Values);
        // companion matrix of (x - 1)(x - 2)(x - 3) = x^3 - 6x^2 + 11x - 6
        Matrix<double> companion = [[0, 0, 6], [1, 0, -11], [0, 1, 6]];
        Same([1, 2, 3], companion.Eigen().Values);
        Assert.All(companion.Eigen().Values, v => Assert.Equal(0, v.Imaginary));
        // cyclic shift: the fourth roots of 1; unshifted QR steps would not change this matrix
        Matrix<double> shift = [[0, 0, 0, 1], [1, 0, 0, 0], [0, 1, 0, 0], [0, 0, 1, 0]];
        Same([-1, -Complex.ImaginaryOne, Complex.ImaginaryOne, 1], shift.Eigen().Values);
        // Jordan block: one eigenvector
        Matrix<double> jordan = [[2, 1], [0, 2]];
        var j = jordan.Eigen();
        Same([2, 2], j.Values);
        Assert.Equal(1, Complex.Abs(j.Vectors[0, 1]), 1e-12);
        Matrix<double> zero = [[0, 0], [0, 0]];
        Same([0, 0], zero.Eigen().Values);
        Assert.Throws<InvalidOperationException>(() => new Matrix<double>(new double[2, 3]).Eigen());
        Assert.Throws<InvalidOperationException>(() => new Matrix<double>(new[,] { { double.NaN, 1 }, { 1, 1 } }).Eigen());
    }

    [Fact]
    public void Random_matrices_satisfy_the_definitions()
    {
        var random = new Random(2);
        foreach (int n in new[] { 1, 2, 3, 5, 10, 40 })
        {
            var entries = new double[n, n];
            var complex = new Complex[n, n];
            for (int i = 0; i < n; i++)
            {
                for (int j = 0; j < n; j++)
                {
                    (entries[i, j], complex[i, j]) = (random.NextDouble() - 0.5, new(random.NextDouble() - 0.5, random.NextDouble() - 0.5));
                }
            }

            Matrix<double> real = new(entries);
            Check(real.Map(x => new Complex(x, 0)), real.Eigen(), real.Schur());
            Matrix<Complex> general = new(complex);
            Check(general, general.Eigen(), general.Schur());
            Assert.Equal(0, real.Eigen().Values.Sum(v => v.Imaginary), 1e-12);       // conjugate pairs
        }

        static void Check(Matrix<Complex> a, NumericalEigenSystem eigen, SchurFactorization schur)
        {
            int n = a.Rows;
            var adjoint = schur.Q.T.Map(Complex.Conjugate);
            Assert.True(Size(schur.Q * schur.T * adjoint - a) < 1e-13 * n);
            Assert.True(Size(schur.Q * adjoint - Matrix<Complex>.Identity(n)) < 1e-13 * n);
            for (int i = 0; i < n; i++)
            {
                for (int j = 0; j < i; j++)
                {
                    Assert.Equal(Complex.Zero, schur.T[i, j]);
                }
            }

            for (int k = 0; k < n; k++)
            {
                for (int i = 0; i < n; i++)
                {
                    var s = -eigen.Values[k] * eigen.Vectors[i, k];
                    for (int j = 0; j < n; j++)
                    {
                        s += a[i, j] * eigen.Vectors[j, k];
                    }

                    Assert.True(Complex.Abs(s) < 1e-12 * n);
                }
            }
        }
    }

    [Fact]
    public void Negative_powers()
    {
        Matrix<Rational> q = [[2, 1], [1, 1]];
        Assert.Equal(q.Inverse() * q.Inverse(), q.Pow(-2));
        Matrix<double> r = [[2, 0], [0, 4]];
        Assert.Equal(1.0 / 64, r.Pow(-3)[1, 1]);
        Matrix<GF<P7>> g = [[3, 0], [0, 2]];
        Assert.Equal((GF<P7>)5, g.Pow<ElementField<GF<P7>>>(-1)[0, 0]);          // 3 * 5 = 15 = 1 modulo 7
        Assert.Throws<NotSupportedException>(() => g.Pow(-1));
    }

    [Fact]
    public void Decimal_pivots_by_magnitude()
    {
        // without pivoting the tiny first pivot would lose all digits of the second row
        Matrix<decimal> a = [[1e-20m, 1], [1, 1]];
        var x = a.Solve<FieldOf<decimal>>([1m, 2m]).Particular!;
        Assert.Equal(1m, x[0], 18);
        Assert.Equal(1m, x[1], 18);
        // 1/3 is rounded, but the rank is still 1
        Matrix<decimal> b = [[3, 1], [9, 3]];
        Assert.Equal(1, b.RankOver<FieldOf<decimal>>());
        Matrix<decimal> c = [[1, 3], [1m / 3, 1]];
        Assert.Equal(1, c.RankOver<FieldOf<decimal>>());
    }
}
