#nullable enable

using System.Collections.Immutable;
using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Core.Solving;
using AxiomSharp.LinearAlgebra;

namespace AxiomSharp.Control;

/// <summary>Solution of a discrete Riccati equation to a requested accuracy: cost matrix $P$ and gain $K$.</summary>
public sealed record RationalLqrResult(Matrix P, Matrix K);

/// <summary>The structure-preserving doubling iteration in rational arithmetic with rounding.</summary>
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
