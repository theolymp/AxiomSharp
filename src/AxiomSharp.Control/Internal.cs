using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.LinearAlgebra;

namespace AxiomSharp.Control;

/// <summary>Small exact matrix helpers over $\mathbb{Q}$ (dimension limited by <see cref="Limit"/>).</summary>
internal static class RMat
{
    public const int Limit = 8;

    public static Rational[,] From(Matrix m)
    {
        if (m.Rows > 16 || m.Columns > 16)
        {
            throw new ArgumentException("Matrices larger than 16 are not supported.", nameof(m));
        }

        var r = new Rational[m.Rows, m.Columns];
        var empty = new Dictionary<string, Rational>();
        for (int i = 0; i < m.Rows; i++)
        {
            for (int j = 0; j < m.Columns; j++)
            {
                try { r[i, j] = m[i, j].Evaluate(empty); }
                catch (Exception e) when (e is not OutOfMemoryException) { throw new NotSupportedException($"Entry ({i}, {j}) = {m[i, j]} is not a rational constant.", e); }
            }
        }

        return r;
    }

    public static Matrix ToMatrix(Rational[,] r)
    {
        var e = new Expression[r.GetLength(0), r.GetLength(1)];
        for (int i = 0; i < e.GetLength(0); i++)
        {
            for (int j = 0; j < e.GetLength(1); j++)
            {
                e[i, j] = Expression.Constant(r[i, j]);
            }
        }

        return new Matrix(e);
    }

    public static Rational[,] Identity(int n)
    {
        var r = new Rational[n, n];
        for (int i = 0; i < n; i++)
        {
            r[i, i] = Rational.One;
        }

        return r;
    }

    public static Rational[,] Mul(Rational[,] x, Rational[,] y)
    {
        int n = x.GetLength(0), m = y.GetLength(1), k = x.GetLength(1);
        var r = new Rational[n, m];
        for (int i = 0; i < n; i++)
        {
            for (int j = 0; j < m; j++)
            {
                Rational v = Rational.Zero;
                for (int l = 0; l < k; l++)
                {
                    v += x[i, l] * y[l, j];
                }

                r[i, j] = v;
            }
        }

        return r;
    }

    public static Rational[,] Add(Rational[,] x, Rational[,] y, bool subtract = false)
    {
        var r = new Rational[x.GetLength(0), x.GetLength(1)];
        for (int i = 0; i < r.GetLength(0); i++)
        {
            for (int j = 0; j < r.GetLength(1); j++)
            {
                r[i, j] = subtract ? x[i, j] - y[i, j] : x[i, j] + y[i, j];
            }
        }

        return r;
    }

    public static Rational[,] Scale(Rational[,] x, Rational k)
    {
        var r = new Rational[x.GetLength(0), x.GetLength(1)];
        for (int i = 0; i < r.GetLength(0); i++)
        {
            for (int j = 0; j < r.GetLength(1); j++)
            {
                r[i, j] = k * x[i, j];
            }
        }

        return r;
    }

    public static Rational[,] Transpose(Rational[,] x)
    {
        var r = new Rational[x.GetLength(1), x.GetLength(0)];
        for (int i = 0; i < r.GetLength(0); i++)
        {
            for (int j = 0; j < r.GetLength(1); j++)
            {
                r[i, j] = x[j, i];
            }
        }

        return r;
    }

    /// <summary>The inverse by Gauss–Jordan elimination, or <c>null</c> when the matrix is singular.</summary>
    public static Rational[,]? Inverse(Rational[,] x)
    {
        int n = x.GetLength(0);
        var a = (Rational[,])x.Clone();
        var inv = Identity(n);
        for (int c = 0; c < n; c++)
        {
            int p = -1;
            for (int i = c; i < n; i++)
            {
                if (!a[i, c].IsZero) { p = i; break; }
            }

            if (p < 0)
            {
                return null;
            }

            if (p != c)
            {
                for (int j = 0; j < n; j++) { (a[c, j], a[p, j]) = (a[p, j], a[c, j]); (inv[c, j], inv[p, j]) = (inv[p, j], inv[c, j]); }
            }

            var d = Rational.One / a[c, c];
            for (int j = 0; j < n; j++) { a[c, j] *= d; inv[c, j] *= d; }
            for (int i = 0; i < n; i++)
            {
                if (i == c || a[i, c].IsZero)
                {
                    continue;
                }

                var f = a[i, c];
                for (int j = 0; j < n; j++) { a[i, j] -= f * a[c, j]; inv[i, j] -= f * inv[c, j]; }
            }
        }
        return inv;
    }

    /// <summary>The monic characteristic polynomial $\det(sI - A)$ (Faddeev–LeVerrier).</summary>
    public static Polynomial<Rational> CharPoly(Rational[,] a)
    {
        int n = a.GetLength(0);
        var coefficients = new Rational[n + 1];
        coefficients[n] = Rational.One;
        var nk = Identity(n);
        for (int k = 1; k <= n; k++)
        {
            var an = Mul(a, nk);
            Rational trace = Rational.Zero;
            for (int i = 0; i < n; i++)
            {
                trace += an[i, i];
            }

            var c = -trace / new Rational(k);
            coefficients[n - k] = c;
            for (int i = 0; i < n; i++)
            {
                an[i, i] += c;
            }

            nk = an;
        }
        return Polynomial.Of(coefficients);
    }

    public static void CheckSize(int n, string name, int limit = Limit)
    {
        if (n < 1 || n > limit)
        {
            throw new ArgumentException($"Exact computations support 1 to {limit} states.", name);
        }
    }
}

/// <summary>Small dense double-precision helpers for the numeric design routines (dimension at most 16).</summary>
internal static class DMat
{
    public const int Limit = 16;

    public static double[,] From(Matrix m)
    {
        if (m.Rows > Limit || m.Columns > Limit)
        {
            throw new ArgumentException($"Matrices larger than {Limit} are not supported.", nameof(m));
        }

        var r = new double[m.Rows, m.Columns];
        var empty = new Dictionary<string, Rational>();
        for (int i = 0; i < m.Rows; i++)
        {
            for (int j = 0; j < m.Columns; j++)
            {
                try { r[i, j] = m[i, j].Evaluate(empty).ToDouble(); }
                catch (Exception e) when (e is not OutOfMemoryException) { throw new NotSupportedException($"Entry ({i}, {j}) = {m[i, j]} is not a numeric constant.", e); }
            }
        }

        return r;
    }

    public static double[,] Identity(int n)
    {
        var r = new double[n, n];
        for (int i = 0; i < n; i++)
        {
            r[i, i] = 1;
        }

        return r;
    }

    public static double[,] Mul(double[,] x, double[,] y)
    {
        int n = x.GetLength(0), m = y.GetLength(1), k = x.GetLength(1);
        var r = new double[n, m];
        if (n == 0 || m == 0 || k == 0)
        {
            return r;
        }
        // the arrays are contiguous row-major: walk them as flat spans (no per-element bounds checks), same operation order
        var xs = Flat(x); var ys = Flat(y); var rs = Flat(r);
        for (int i = 0; i < n; i++)
        {
            var row = rs.Slice(i * m, m);
            for (int l = 0; l < k; l++)
            {
                double v = xs[i * k + l];
                if (v == 0)
                {
                    continue;
                }

                var yr = ys.Slice(l * m, m);
                for (int j = 0; j < row.Length; j++)
                {
                    row[j] += v * yr[j];
                }
            }
        }
        return r;
    }

    private static Span<double> Flat(double[,] a) =>
        System.Runtime.InteropServices.MemoryMarshal.CreateSpan(ref System.Runtime.CompilerServices.Unsafe.As<byte, double>(ref System.Runtime.InteropServices.MemoryMarshal.GetArrayDataReference(a)), a.Length);

    public static double[,] Add(double[,] x, double[,] y, double sign = 1)
    {
        var r = new double[x.GetLength(0), x.GetLength(1)];
        if (y.GetLength(0) != x.GetLength(0) || y.GetLength(1) != x.GetLength(1))
        {
            for (int i = 0; i < r.GetLength(0); i++)
            {
                for (int j = 0; j < r.GetLength(1); j++)
                {
                    r[i, j] = x[i, j] + sign * y[i, j];
                }
            }

            return r;
        }
        var xs = Flat(x); var ys = Flat(y); var rs = Flat(r);
        for (int i = 0; i < rs.Length; i++)
        {
            rs[i] = xs[i] + sign * ys[i];
        }

        return r;
    }

    public static double[,] Scale(double[,] x, double k)
    {
        var r = new double[x.GetLength(0), x.GetLength(1)];
        for (int i = 0; i < r.GetLength(0); i++)
        {
            for (int j = 0; j < r.GetLength(1); j++)
            {
                r[i, j] = k * x[i, j];
            }
        }

        return r;
    }

    public static double[,] T(double[,] x)
    {
        var r = new double[x.GetLength(1), x.GetLength(0)];
        for (int i = 0; i < r.GetLength(0); i++)
        {
            for (int j = 0; j < r.GetLength(1); j++)
            {
                r[i, j] = x[j, i];
            }
        }

        return r;
    }

    public static double Norm(double[,] x)
    {
        double s = 0;
        foreach (var v in x)
        {
            s += v * v;
        }

        return Math.Sqrt(s);
    }

    public static bool IsFinite(double[,] x)
    {
        foreach (var v in x)
        {
            if (!double.IsFinite(v))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>The inverse by Gauss–Jordan elimination with partial pivoting.</summary>
    /// <exception cref="InvalidOperationException">The matrix is (numerically) singular.</exception>
    public static double[,] Inv(double[,] x)
    {
        int n = x.GetLength(0);
        var a = (double[,])x.Clone();
        var inv = Identity(n);
        double scale = Math.Max(Norm(x), 1e-300);
        for (int c = 0; c < n; c++)
        {
            int p = c;
            for (int i = c + 1; i < n; i++)
            {
                if (Math.Abs(a[i, c]) > Math.Abs(a[p, c]))
                {
                    p = i;
                }
            }

            if (!(Math.Abs(a[p, c]) > 1e-14 * scale))
            {
                throw new InvalidOperationException("The matrix is singular to working precision.");
            }

            if (p != c)
            {
                for (int j = 0; j < n; j++) { (a[c, j], a[p, j]) = (a[p, j], a[c, j]); (inv[c, j], inv[p, j]) = (inv[p, j], inv[c, j]); }
            }

            double d = 1 / a[c, c];
            for (int j = 0; j < n; j++) { a[c, j] *= d; inv[c, j] *= d; }
            for (int i = 0; i < n; i++)
            {
                if (i == c || a[i, c] == 0)
                {
                    continue;
                }

                double f = a[i, c];
                for (int j = 0; j < n; j++) { a[i, j] -= f * a[c, j]; inv[i, j] -= f * inv[c, j]; }
            }
        }
        return inv;
    }

    /// <summary>The matrix exponential by scaling and squaring with a Taylor series.</summary>
    public static double[,] Expm(double[,] m)
    {
        int n = m.GetLength(0);
        double norm = Norm(m);
        int s = norm > 0.5 ? (int)Math.Min(60, Math.Ceiling(Math.Log2(norm / 0.5))) : 0;
        var x = Scale(m, Math.Pow(2, -s));
        var result = Identity(n);
        var term = Identity(n);
        for (int k = 1; k <= 24; k++)
        {
            term = Scale(Mul(term, x), 1.0 / k);
            result = Add(result, term);
        }
        for (int i = 0; i < s; i++)
        {
            result = Mul(result, result);
        }

        return result;
    }

    /// <summary>The characteristic polynomial coefficients (ascending, monic) by Faddeev–LeVerrier.</summary>
    /// <summary>The singular values of a real matrix, descending, by one-sided (Hestenes) Jacobi rotations on the columns.</summary>
    public static double[] SingularValues(double[,] a)
    {
        int rows = a.GetLength(0), cols = a.GetLength(1);
        var u = (double[,])a.Clone();
        for (int sweep = 0; sweep < 60; sweep++)
        {
            double largest = 0;
            for (int p = 0; p < cols - 1; p++)
            {
                for (int q = p + 1; q < cols; q++)
                {
                    double alpha = 0, beta = 0, gamma = 0;
                    for (int i = 0; i < rows; i++)
                    {
                        alpha += u[i, p] * u[i, p];
                        beta += u[i, q] * u[i, q];
                        gamma += u[i, p] * u[i, q];
                    }
                    if (alpha == 0 || beta == 0 || gamma == 0)
                    {
                        continue;
                    }

                    double correlation = Math.Abs(gamma) / Math.Sqrt(alpha * beta);
                    if (correlation <= 1e-15)
                    {
                        continue;
                    }

                    largest = Math.Max(largest, correlation);
                    double zeta = (beta - alpha) / (2 * gamma);
                    double t = zeta >= 0 ? 1 / (zeta + Math.Sqrt(1 + zeta * zeta)) : -1 / (-zeta + Math.Sqrt(1 + zeta * zeta));
                    double c = 1 / Math.Sqrt(1 + t * t), s = c * t;
                    for (int i = 0; i < rows; i++)
                    {
                        double up = u[i, p], uq = u[i, q];
                        u[i, p] = c * up - s * uq;
                        u[i, q] = s * up + c * uq;
                    }
                }
            }

            if (largest <= 1e-15)
            {
                break;
            }
        }
        var sv = new double[cols];
        for (int j = 0; j < cols; j++)
        {
            double sum = 0;
            for (int i = 0; i < rows; i++)
            {
                sum += u[i, j] * u[i, j];
            }

            sv[j] = Math.Sqrt(sum);
        }
        Array.Sort(sv);
        Array.Reverse(sv);
        return sv;
    }

    public static double[] CharPoly(double[,] a)
    {
        int n = a.GetLength(0);
        var c = new double[n + 1];
        c[n] = 1;
        var nk = Identity(n);
        for (int k = 1; k <= n; k++)
        {
            var an = Mul(a, nk);
            double trace = 0;
            for (int i = 0; i < n; i++)
            {
                trace += an[i, i];
            }

            c[n - k] = -trace / k;
            for (int i = 0; i < n; i++)
            {
                an[i, i] += c[n - k];
            }

            nk = an;
        }
        return c;
    }

    /// <summary>The eigenvalues of <paramref name="a"/> as roots of the characteristic polynomial (Durand–Kerner iteration).</summary>
    public static System.Numerics.Complex[] Eigenvalues(double[,] a)
    {
        var c = CharPoly(a);
        int n = a.GetLength(0);
        var z = new System.Numerics.Complex[n];
        double radius = 1;
        for (int i = 0; i < n; i++)
        {
            radius = Math.Max(radius, 1 + Math.Abs(c[i]));
        }

        radius = Math.Min(radius, 1e6);
        var seed = new System.Numerics.Complex(0.4, 0.9);
        var p = System.Numerics.Complex.One;
        for (int i = 0; i < n; i++) { z[i] = p * Math.Min(radius, 2); p *= seed; }
        for (int iter = 0; iter < 2000; iter++)
        {
            double change = 0;
            for (int i = 0; i < n; i++)
            {
                var value = System.Numerics.Complex.One;
                for (int k = n - 1; k >= 0; k--)
                {
                    value = value * z[i] + c[k];
                }

                var d = System.Numerics.Complex.One;
                for (int j = 0; j < n; j++)
                {
                    if (j != i)
                    {
                        d *= z[i] - z[j];
                    }
                }

                if (d == System.Numerics.Complex.Zero)
                {
                    d = 1e-12;
                }

                var step = value / d;
                z[i] -= step;
                change = Math.Max(change, step.Magnitude);
            }
            if (change < 1e-14 * radius)
            {
                break;
            }
        }
        return z;
    }
}
