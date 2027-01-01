#nullable enable

using System.Collections.Immutable;
using System.Numerics;

namespace AxiomSharp.LinearAlgebra;

/// <summary>Numerical eigenvalues and eigenvectors of a square matrix that need not be symmetric.</summary>
/// <param name="Values">The eigenvalues with multiplicity, by real part, then by imaginary part.</param>
/// <param name="Vectors">The eigenvectors as columns of length 1, in the order of the values. A defective matrix has fewer independent eigenvectors than
/// columns: the columns of a multiple eigenvalue then agree up to rounding and sign.</param>
public sealed partial record NumericalEigenSystem(ImmutableArray<Complex> Values, Matrix<Complex> Vectors)
{
    /// <summary>The largest absolute value of an eigenvalue, $\rho(A)$.</summary>
    public double SpectralRadius => Values.IsEmpty ? 0 : Values.Max(Complex.Abs);
}

/// <summary>The complex Schur form $A = Q T Q^{*}$ with $Q$ unitary and $T$ upper triangular; the diagonal of $T$ holds the eigenvalues.</summary>
/// <param name="Q">The unitary factor.</param>
/// <param name="T">The upper triangular factor.</param>
public sealed record SchurFactorization(Matrix<Complex> Q, Matrix<Complex> T);

/// <summary>Numerical eigenvalues of general matrices by the QR algorithm.</summary>
public static class MatrixNumericalEigenExtensions
{
    extension<T>(Matrix<T> m) where T : IFloatingPointIeee754<T>
    {
        /// <summary>Eigenvalues and eigenvectors, real or complex, by the shifted QR algorithm. For a symmetric matrix <c>SymmetricEigen()</c>
        /// gives real, orthonormal results.</summary>
        /// <exception cref="InvalidOperationException">The matrix is not square, or the iteration did not converge (entries that are not finite).</exception>
        public NumericalEigenSystem Eigen() => QrAlgorithm.Eigen(m.Map(x => new Complex(double.CreateTruncating(x), 0)), real: true);

        /// <summary>The complex Schur form $A = Q T Q^{*}$.</summary>
        /// <exception cref="InvalidOperationException">The matrix is not square, or the iteration did not converge (entries that are not finite).</exception>
        public SchurFactorization Schur() => QrAlgorithm.Schur(m.Map(x => new Complex(double.CreateTruncating(x), 0)));
    }

    extension(Matrix<Complex> m)
    {
        /// <summary>Eigenvalues and eigenvectors by the shifted QR algorithm.</summary>
        /// <exception cref="InvalidOperationException">The matrix is not square, or the iteration did not converge (entries that are not finite).</exception>
        public NumericalEigenSystem Eigen() => QrAlgorithm.Eigen(m, real: false);

        /// <summary>The complex Schur form $A = Q T Q^{*}$.</summary>
        /// <exception cref="InvalidOperationException">The matrix is not square, or the iteration did not converge (entries that are not finite).</exception>
        public SchurFactorization Schur() => QrAlgorithm.Schur(m);
    }
}

/// <summary>Hessenberg reduction and the QR algorithm with Wilkinson shifts in complex arithmetic.</summary>
internal static class QrAlgorithm
{
    private const double Eps = 2.220446049250313e-16;

    public static SchurFactorization Schur(Matrix<Complex> m)
    {
        if (!m.IsSquare)
        {
            throw new InvalidOperationException("Eigenvalues need a square matrix.");
        }

        int n = m.Rows;
        var h = m.AsSpan().ToArray();
        var q = Matrix<Complex>.ZeroArray(n * n);
        for (int i = 0; i < n; i++)
        {
            q[i * n + i] = Complex.One;
        }

        Hessenberg(h, q, n);
        double norm = Math.Sqrt(h.Sum(SquaredAbs));
        if (!double.IsFinite(norm))
        {
            throw new InvalidOperationException("The entries must be finite and not too large.");
        }

        var cosines = new double[n];
        var sines = new Complex[n];
        int high = n - 1, iterations = 0;
        while (high > 0)
        {
            int low = high;
            for (; low > 0; low--)
            {
                double near = Complex.Abs(h[(low - 1) * n + low - 1]) + Complex.Abs(h[low * n + low]);
                if (Complex.Abs(h[low * n + low - 1]) > Eps * (near == 0 ? norm : near))
                {
                    continue;
                }

                h[low * n + low - 1] = Complex.Zero;
                break;
            }
            if (low == high) { high--; iterations = 0; continue; }
            if (++iterations > 300)
            {
                throw new InvalidOperationException("The QR algorithm did not converge.");
            }

            var shift = iterations % 10 == 0
                ? h[high * n + high] + Complex.Abs(h[high * n + high - 1])      // breaks cycles
                : Wilkinson(h[(high - 1) * n + high - 1], h[(high - 1) * n + high], h[high * n + high - 1], h[high * n + high]);
            for (int i = low; i <= high; i++)
            {
                h[i * n + i] -= shift;
            }
            // H - s I = G R with Givens rotations, then R G + s I
            for (int k = low; k < high; k++)
            {
                Complex a = h[k * n + k], b = h[(k + 1) * n + k];
                double size = Math.Sqrt(SquaredAbs(a) + SquaredAbs(b)), abs = Complex.Abs(a);
                if (size == 0) { (cosines[k], sines[k]) = (1, Complex.Zero); continue; }
                double c = abs / size;
                var s = abs == 0 ? Complex.One : a / abs * Complex.Conjugate(b) / size;
                (cosines[k], sines[k]) = (c, s);
                for (int j = k; j < n; j++)
                {
                    Complex x = h[k * n + j], y = h[(k + 1) * n + j];
                    h[k * n + j] = c * x + s * y;
                    h[(k + 1) * n + j] = c * y - Complex.Conjugate(s) * x;
                }
                h[(k + 1) * n + k] = Complex.Zero;
            }
            for (int k = low; k < high; k++)
            {
                double c = cosines[k];
                var s = sines[k];
                Rotate(h, k, Math.Min(k + 1, high) + 1);
                Rotate(q, k, n);

                void Rotate(Complex[] a, int column, int rows)
                {
                    for (int i = 0; i < rows; i++)
                    {
                        Complex x = a[i * n + column], y = a[i * n + column + 1];
                        a[i * n + column] = c * x + Complex.Conjugate(s) * y;
                        a[i * n + column + 1] = c * y - s * x;
                    }
                }
            }
            for (int i = low; i <= high; i++)
            {
                h[i * n + i] += shift;
            }
        }
        return new(Matrix<Complex>.Wrap(n, n, q), Matrix<Complex>.Wrap(n, n, h));
    }

    private static double SquaredAbs(Complex z) => z.Real * z.Real + z.Imaginary * z.Imaginary;

    // the eigenvalue of [[a, b], [c, d]] that is closer to d
    private static Complex Wilkinson(Complex a, Complex b, Complex c, Complex d)
    {
        var half = (a - d) / 2;
        var root = Complex.Sqrt(half * half + b * c);
        var sum = SquaredAbs(half + root) >= SquaredAbs(half - root) ? half + root : half - root;
        return sum == Complex.Zero ? d : d - b * c / sum;
    }

    // Householder reflections clear everything below the subdiagonal
    private static void Hessenberg(Complex[] h, Complex[] q, int n)
    {
        var v = new Complex[n];
        for (int k = 0; k < n - 2; k++)
        {
            double size = 0, rest = 0;
            for (int i = k + 1; i < n; i++)
            {
                size += SquaredAbs(h[i * n + k]);
            }

            for (int i = k + 2; i < n; i++)
            {
                rest += SquaredAbs(h[i * n + k]);
            }

            if (rest == 0)
            {
                continue;
            }

            size = Math.Sqrt(size);
            var first = h[(k + 1) * n + k];
            var phase = first == Complex.Zero ? Complex.One : first / Complex.Abs(first);
            for (int i = k + 1; i < n; i++)
            {
                v[i] = h[i * n + k];
            }

            v[k + 1] += phase * size;
            double vv = 0;
            for (int i = k + 1; i < n; i++)
            {
                vv += SquaredAbs(v[i]);
            }

            for (int j = k; j < n; j++)
            {
                var s = Complex.Zero;
                for (int i = k + 1; i < n; i++)
                {
                    s += Complex.Conjugate(v[i]) * h[i * n + j];
                }

                s *= 2 / vv;
                for (int i = k + 1; i < n; i++)
                {
                    h[i * n + j] -= s * v[i];
                }
            }
            foreach (var a in new[] { h, q })
            {
                for (int i = 0; i < n; i++)
                {
                    var s = Complex.Zero;
                    for (int j = k + 1; j < n; j++)
                    {
                        s += a[i * n + j] * v[j];
                    }

                    s *= 2 / vv;
                    for (int j = k + 1; j < n; j++)
                    {
                        a[i * n + j] -= s * Complex.Conjugate(v[j]);
                    }
                }
            }

            for (int i = k + 2; i < n; i++)
            {
                h[i * n + k] = Complex.Zero;
            }
        }
    }

    public static NumericalEigenSystem Eigen(Matrix<Complex> m, bool real)
    {
        var (q, t) = Schur(m);
        int n = m.Rows;
        double norm = Math.Sqrt(m.AsSpan().ToArray().Sum(SquaredAbs)), small = Math.Max(Eps * norm, double.Epsilon);
        var values = new Complex[n];
        var vectors = new Complex[n][];
        for (int k = 0; k < n; k++)
        {
            // (T - t_kk I) y = 0 by back substitution with y_k = 1
            var y = new Complex[n];
            y[k] = Complex.One;
            for (int i = k - 1; i >= 0; i--)
            {
                var s = Complex.Zero;
                for (int j = i + 1; j <= k; j++)
                {
                    s += t[i, j] * y[j];
                }

                var d = t[i, i] - t[k, k];
                y[i] = -s / (Complex.Abs(d) < small ? small : d);
                double large = Complex.Abs(y[i]);
                if (large > 1e100)
                {
                    for (int j = i; j <= k; j++)
                    {
                        y[j] /= large;
                    }
                }
            }
            var x = new Complex[n];
            for (int i = 0; i < n; i++)
            {
                for (int j = 0; j <= k; j++)
                {
                    x[i] += q[i, j] * y[j];
                }
            }
            // length 1, the largest component real and positive
            var lead = x.MaxBy(Complex.Abs);
            double length = Math.Sqrt(x.Sum(SquaredAbs));
            var factor = Complex.Conjugate(lead) / Complex.Abs(lead) / length;
            for (int i = 0; i < n; i++)
            {
                x[i] *= factor;
            }

            (values[k], vectors[k]) = (t[k, k], x);
        }
        if (real)
        {
            Pair(values, vectors, n * small);
        }

        var order = Enumerable.Range(0, n).OrderBy(i => values[i].Real).ThenBy(i => values[i].Imaginary).ToArray();
        // equal real parts up to rounding are ordered by the imaginary part
        Array.Sort(order, (i, j) => Math.Abs(values[i].Real - values[j].Real) > n * small ? values[i].Real.CompareTo(values[j].Real) : values[i].Imaginary.CompareTo(values[j].Imaginary));
        var columns = new Complex[n * n];
        for (int k = 0; k < n; k++)
        {
            for (int i = 0; i < n; i++)
            {
                columns[i * n + k] = vectors[order[k]][i];
            }
        }

        return new([.. order.Select(i => values[i])], Matrix<Complex>.Wrap(n, n, columns));
    }

    // a real matrix has real eigenvalues and conjugate pairs: rounding errors must not hide that
    private static void Pair(Complex[] values, Complex[][] vectors, double tolerance)
    {
        var open = new List<int>();
        for (int k = 0; k < values.Length; k++)
        {
            if (Math.Abs(values[k].Imaginary) > tolerance) { open.Add(k); continue; }
            values[k] = values[k].Real;
            if (vectors[k].All(x => Math.Abs(x.Imaginary) < 1e-8))
            {
                vectors[k] = Array.ConvertAll(vectors[k], x => new Complex(x.Real, 0));
            }
        }
        while (open.Count > 1)
        {
            int k = open[0];
            int partner = open.Skip(1).MinBy(j => Complex.Abs(values[j] - Complex.Conjugate(values[k])));
            open.Remove(k);
            open.Remove(partner);
            var mean = (values[k] + Complex.Conjugate(values[partner])) / 2;
            (values[k], values[partner]) = (mean, Complex.Conjugate(mean));
            vectors[partner] = Array.ConvertAll(vectors[k], Complex.Conjugate);
        }
    }
}
