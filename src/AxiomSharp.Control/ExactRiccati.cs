#nullable enable

using System.Collections.Immutable;
using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Core.Solving;
using AxiomSharp.LinearAlgebra;

namespace AxiomSharp.Control;

/// <summary>Rational solution of a Riccati equation, exact or to a requested accuracy: cost matrix $P$ and gain $K$.</summary>
public sealed record RationalLqrResult(Matrix P, Matrix K);

/// <summary>Riccati solvers in rational arithmetic with rounding: doubling (discrete) and matrix sign function (continuous).</summary>
internal static class ExactRiccati
{
    /// <summary>The stabilising solution of $X = A^{T}X(I+GX)^{-1}A + Q$, $G = BR^{-1}B^{T}$, to about <paramref name="digits"/> places.</summary>
    public static Rational[,] Solve(Rational[,] a, Rational[,] b, Rational[,] q, Rational[,] r, int digits)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(digits);
        int work = 2 * digits + 20;
        var ri = RMat.Inverse(r) ?? throw new ArgumentException("R must be invertible.", nameof(r));
        var g = Round(RMat.Mul(RMat.Mul(b, ri), RMat.Transpose(b)), work);
        var h = q;
        var ak = a;
        var tolerance = Rational.Pow(new Rational(1, 10), digits + 3);
        for (int iteration = 0; iteration < 60; iteration++)
        {
            var w = RMat.Inverse(RMat.Add(RMat.Identity(a.GetLength(0)), RMat.Mul(g, h)))
                ?? throw new InvalidOperationException("The doubling iteration broke down: no stabilising Riccati solution.");
            var aw = RMat.Mul(ak, Round(w, work));
            var next = Round(RMat.Add(h, RMat.Mul(RMat.Mul(RMat.Transpose(ak), h), RMat.Mul(Round(w, work), ak))), work);
            g = Round(RMat.Add(g, RMat.Mul(RMat.Mul(aw, g), RMat.Transpose(ak))), work);
            ak = Round(RMat.Mul(aw, ak), work);
            bool done = RMat.Add(next, h, subtract: true).Cast<Rational>().All(x => Rational.Abs(x) < tolerance);
            h = next;
            if (done)
            {
                return Round(RMat.Scale(RMat.Add(h, RMat.Transpose(h)), new Rational(1, 2)), digits);
            }

            if (h.Cast<Rational>().Any(x => Rational.Abs(x) > 1_000_000_000_000))
            {
                break;
            }
        }

        throw new InvalidOperationException("The doubling iteration diverged: no stabilising Riccati solution.");
    }

    /// <summary>The stabilising solution of $A^{T}P + PA - PGP + Q = 0$, $G = BR^{-1}B^{T}$, and $K = R^{-1}B^{T}P$, both unrounded.</summary>
    public static (Rational[,] P, Rational[,] K) SolveContinuous(Rational[,] a, Rational[,] b, Rational[,] q, Rational[,] r, int digits)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(digits);
        int n = a.GetLength(0), work = 2 * digits + 20;
        var ri = RMat.Inverse(r) ?? throw new ArgumentException("R must be invertible.", nameof(r));
        var bt = RMat.Transpose(b);
        var g = RMat.Mul(RMat.Mul(b, ri), bt);
        var z = new Rational[2 * n, 2 * n];
        for (int i = 0; i < n; i++)
        {
            for (int j = 0; j < n; j++)
            {
                z[i, j] = a[i, j]; z[i, j + n] = -g[i, j]; z[i + n, j] = -q[i, j]; z[i + n, j + n] = -a[j, i];
            }
        }

        z = Round(z, work);
        var tolerance = Rational.Pow(new Rational(1, 10), digits + 5);
        var half = new Rational(1, 2);
        bool converged = false;
        for (int iteration = 0; iteration < 100 && !converged; iteration++)
        {
            var zi = RoundedInverse(z, work)
                ?? throw new InvalidOperationException("The Hamiltonian is singular: no stabilising Riccati solution.");
            var c = RationalMath.Sqrt(Norm(zi) / Norm(z), 8);
            if (c.IsZero)
            {
                c = Rational.One;
            }

            var next = Round(RMat.Scale(RMat.Add(RMat.Scale(z, c), RMat.Scale(zi, Rational.One / c)), half), work);
            converged = Norm(RMat.Add(next, z, subtract: true)) <= tolerance * Norm(next);
            z = next;
        }

        if (!converged)
        {
            throw new InvalidOperationException("The sign iteration did not converge: the Hamiltonian has eigenvalues on the imaginary axis (no stabilising solution).");
        }

        var m1 = new Rational[n, 2 * n];
        var m2 = new Rational[n, 2 * n];
        for (int i = 0; i < n; i++)
        {
            for (int j = 0; j < 2 * n; j++)
            {
                m1[i, j] = z[i, j] - (i == j ? Rational.One : Rational.Zero);
                m2[i, j] = z[i + n, j] - (i + n == j ? Rational.One : Rational.Zero);
            }
        }

        var m1t = RMat.Transpose(m1);
        var gram = RoundedInverse(Round(RMat.Mul(m1, m1t), work), work)
            ?? throw new InvalidOperationException("The stable subspace has no basis of the form [I; P]: no stabilising Riccati solution.");
        var p = Round(RMat.Mul(RMat.Mul(m2, m1t), gram), work);
        p = Round(RMat.Scale(RMat.Add(p, RMat.Transpose(p)), half), work);
        var k = Round(RMat.Mul(RMat.Mul(ri, bt), p), work);

        var residual = RMat.Add(RMat.Add(RMat.Mul(RMat.Transpose(a), p), RMat.Mul(p, a)),
            RMat.Add(q, RMat.Mul(RMat.Mul(p, g), p), subtract: true));
        var scale = 1 + Norm(q) + 2 * Norm(a) * Norm(p) + Norm(g) * Norm(p) * Norm(p);
        if (Norm(residual) > Rational.Pow(new Rational(1, 10), digits + 1) * scale)
        {
            throw new InvalidOperationException("The Riccati residual is too large: ask for more digits, or there is no stabilising solution.");
        }

        if (!Routh.Analyze(RMat.CharPoly(RMat.Add(a, RMat.Mul(b, k), subtract: true))).IsStable)
        {
            throw new InvalidOperationException("The closed loop is not stable: there is no stabilising Riccati solution.");
        }

        return (p, k);
    }

    private static Rational Norm(Rational[,] x) => x.Cast<Rational>().Aggregate(Rational.Zero, (s, v) => s + Rational.Abs(v));

    /// <summary>Gauss-Jordan with partial pivoting, every operation rounded; <c>null</c> when a pivot vanishes at the working accuracy.</summary>
    private static Rational[,]? RoundedInverse(Rational[,] x, int work)
    {
        int n = x.GetLength(0);
        var a = (Rational[,])x.Clone();
        var inv = RMat.Identity(n);
        var tiny = Rational.Pow(new Rational(1, 10), work - 5);
        for (int c = 0; c < n; c++)
        {
            int p = c;
            for (int i = c + 1; i < n; i++)
            {
                if (Rational.Abs(a[i, c]) > Rational.Abs(a[p, c])) { p = i; }
            }

            if (Rational.Abs(a[p, c]) <= tiny)
            {
                return null;
            }

            for (int j = 0; j < n; j++) { (a[c, j], a[p, j]) = (a[p, j], a[c, j]); (inv[c, j], inv[p, j]) = (inv[p, j], inv[c, j]); }
            var d = RationalMath.Round(Rational.One / a[c, c], work);
            for (int j = 0; j < n; j++)
            {
                a[c, j] = j == c ? Rational.One : RationalMath.Round(a[c, j] * d, work);
                inv[c, j] = RationalMath.Round(inv[c, j] * d, work);
            }

            for (int i = 0; i < n; i++)
            {
                if (i == c || a[i, c].IsZero)
                {
                    continue;
                }

                var f = a[i, c];
                for (int j = 0; j < n; j++)
                {
                    a[i, j] = RationalMath.Round(a[i, j] - f * a[c, j], work);
                    inv[i, j] = RationalMath.Round(inv[i, j] - f * inv[c, j], work);
                }
            }
        }

        return inv;
    }

    public static Rational[,] Round(Rational[,] x, int digits)
    {
        var y = new Rational[x.GetLength(0), x.GetLength(1)];
        for (int i = 0; i < y.GetLength(0); i++)
        {
            for (int j = 0; j < y.GetLength(1); j++)
            {
                y[i, j] = RationalMath.Round(x[i, j], digits);
            }
        }

        return y;
    }
}
