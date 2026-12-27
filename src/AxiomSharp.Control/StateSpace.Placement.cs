using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.LinearAlgebra;
using System.Numerics;

namespace AxiomSharp.Control;

/// <summary>How <see cref="StateSpace.PlacePoles(ReadOnlySpan{DesiredPole}, PlacementGain)"/> uses the freedom of a gain with several inputs.</summary>
public enum PlacementGain
{
    /// <summary>The preliminary feedback and one input of <see cref="StateSpace.PlacePoles(ReadOnlySpan{DesiredPole})"/>.</summary>
    Direct,

    /// <summary>A rational gain of small Frobenius norm, found by a local search; never larger in norm than the direct one.</summary>
    SmallNorm,
}

public sealed partial class StateSpace
{
    // one eigenvalue block of the real Jordan-like matrix L in A X - X L = B G; Previous is the block it is chained to, or -1
    private sealed record PoleBlock(Rational Re, Rational Im, int Column, int Previous)
    {
        public int Width => Im.IsZero ? 1 : 2;
    }

    /// <summary>
    /// Pole placement with a choice of the gain. With <see cref="PlacementGain.SmallNorm"/> and several inputs every gain is written as
    /// $F = F_1 + G X^{-1}$, where $X$ solves the Sylvester equation $(A - BF_1)X - X\Lambda = BG$ for a real matrix $\Lambda$ with the
    /// requested poles and a free $G$ ($F_1$ is zero unless a requested pole is an eigenvalue of $A$); then
    /// $A - BF = X\Lambda X^{-1}$. A repeated pole is tried both semisimple and as one Jordan chain. $G$ is chosen by a local
    /// (quasi-Newton, several fixed starts) search for a small $\lVert F\rVert_F$; the search is numerical, but $G$ is then rounded to
    /// rationals, $X$ and $F$ are computed exactly and $\det(sI - A + BF)$ is verified against $\varphi$. The result is the exact candidate of
    /// smallest norm, the direct gain included; it is not claimed to be the minimum. With one input the gain is unique and the choice has no effect.
    /// </summary>
    /// <param name="poles">The requested poles.</param>
    /// <param name="gain">How the free parameters are chosen.</param>
    /// <returns>The $m \times n$ gain $F$ for $u = -Fx$.</returns>
    /// <exception cref="ArgumentException">The poles do not match the order, or there are more than 16 states or inputs.</exception>
    /// <exception cref="InvalidOperationException">The model is not controllable.</exception>
    public Matrix PlacePoles(ReadOnlySpan<DesiredPole> poles, PlacementGain gain)
    {
        var direct = PlacePoles(poles);
        if (gain == PlacementGain.Direct || Inputs == 1)
        {
            return direct;
        }

        if (gain != PlacementGain.SmallNorm)
        {
            throw new ArgumentOutOfRangeException(nameof(gain), gain, "Unknown choice of the gain.");
        }

        using var section = Steps.Section("Pole placement with a gain of small norm");
        var phi = FromPoles(poles, States);
        var a = RMat.From(A); var b = RMat.From(B);
        var best = RMat.From(direct);
        var bestNorm = FrobeniusSquared(best);
        if (PreliminaryFeedback(a, b, phi) is not { } f1)
        {
            return direct;
        }

        var shifted = RMat.Add(a, RMat.Mul(b, f1), subtract: true);
        var requested = poles.ToArray();
        bool repeated = requested.Distinct().Count() < requested.Length;
        foreach (bool chain in repeated ? [false, true] : new[] { false })
        {
            var blocks = Blocks(requested, chain);
            foreach (var g in SearchParameters(shifted, b, f1, blocks))
            {
                // coarse roundings give short fractions; a finer one is taken only if it is clearly smaller
                foreach (int bits in (int[])[2, 6, 12, 24])
                {
                    if (ExactGain(shifted, b, f1, blocks, g, bits) is not { } f
                        || RMat.CharPoly(RMat.Add(a, RMat.Mul(b, f), subtract: true)) != phi)
                    {
                        continue;
                    }

                    var norm = FrobeniusSquared(f);
                    if (norm * new Rational(1001, 1000) < bestNorm)
                    {
                        (best, bestNorm) = (f, norm);
                    }
                }
            }
        }

        Steps.Add("F = F1 + G X^-1 with (A - B F1) X - X L = B G; characteristic polynomial of A - BF verified");
        return RMat.ToMatrix(best);
    }

    /// <summary>The observer gain with a choice as in <see cref="PlacePoles(ReadOnlySpan{DesiredPole}, PlacementGain)"/>, by duality.</summary>
    /// <returns>The $n \times p$ gain $L$.</returns>
    /// <exception cref="InvalidOperationException">The model is not observable.</exception>
    public Matrix PlaceObserver(ReadOnlySpan<DesiredPole> poles, PlacementGain gain)
    {
        var dual = new StateSpace(A.Transpose(), C.Transpose(), B.Transpose());
        using var section = Steps.Section("Observer design by duality: place the poles of (A^T, C^T)");
        try { return dual.PlacePoles(poles, gain).Transpose(); }
        catch (InvalidOperationException e) when (e.Message.Contains("controllable", StringComparison.Ordinal))
        { throw new InvalidOperationException("The system is not observable, so the observer poles cannot be placed.", e); }
    }

    private static Rational FrobeniusSquared(Rational[,] f)
    {
        var sum = Rational.Zero;
        foreach (var v in f)
        {
            sum += v * v;
        }

        return sum;
    }

    // F1 such that no requested pole is an eigenvalue of A - B F1, that is phi(A - B F1) is invertible; zero if possible
    private static Rational[,]? PreliminaryFeedback(Rational[,] a, Rational[,] b, Polynomial<Rational> phi)
    {
        int n = a.GetLength(0), m = b.GetLength(1);
        var random = new Random(1);
        var f = new Rational[m, n];
        for (int attempt = 0; attempt < 40; attempt++)
        {
            var closed = RMat.Add(a, RMat.Mul(b, f), subtract: true);
            var value = new Rational[n, n];
            for (int k = phi.Degree; k >= 0; k--)
            {
                value = RMat.Add(RMat.Mul(value, closed), RMat.Scale(RMat.Identity(n), phi[k]));
            }

            if (RMat.Inverse(value) is not null)
            {
                return f;
            }

            for (int i = 0; i < m; i++)
            {
                for (int j = 0; j < n; j++)
                {
                    f[i, j] = random.Next(-2, 3);
                }
            }
        }

        return null;
    }

    private static PoleBlock[] Blocks(DesiredPole[] poles, bool chain)
    {
        var blocks = new PoleBlock[poles.Length];
        int column = 0;
        for (int i = 0; i < poles.Length; i++)
        {
            int previous = -1;
            for (int j = i - 1; chain && previous < 0 && j >= 0; j--)
            {
                if (poles[j] == poles[i])
                {
                    previous = j;
                }
            }

            blocks[i] = new PoleBlock(poles[i].Re, poles[i].Im, column, previous);
            column += blocks[i].Width;
        }

        return blocks;
    }

    // the matrix of x -> A x - x L on the columns of one block, stacked
    private static Rational[,] BlockOperator(Rational[,] a, PoleBlock p)
    {
        int n = a.GetLength(0);
        var m = new Rational[p.Width * n, p.Width * n];
        for (int c = 0; c < p.Width; c++)
        {
            for (int i = 0; i < n; i++)
            {
                for (int j = 0; j < n; j++)
                {
                    m[c * n + i, c * n + j] = a[i, j] - (i == j ? p.Re : Rational.Zero);
                }

                if (p.Width == 2)
                {
                    m[c * n + i, (1 - c) * n + i] = c == 0 ? p.Im : -p.Im;
                }
            }
        }

        return m;
    }

    // F = F1 + G X^-1 for the parameters g (inputs x states) rounded to multiples of 2^-bits, or null if X is singular
    private static Rational[,]? ExactGain(Rational[,] a, Rational[,] b, Rational[,] f1, PoleBlock[] blocks, double[,] g, int bits)
    {
        int n = a.GetLength(0), m = b.GetLength(1);
        double largest = 0;
        foreach (var v in g)
        {
            largest = Math.Max(largest, Math.Abs(v));
        }

        if (!(largest > 0 && double.IsFinite(largest)))
        {
            return null;
        }

        var scale = BigInteger.One << bits;
        var exactG = new Rational[m, n];
        for (int i = 0; i < m; i++)
        {
            for (int j = 0; j < n; j++)
            {
                exactG[i, j] = new Rational(new BigInteger(Math.Round(g[i, j] / largest * Math.Pow(2, bits))), scale);
            }
        }

        var bg = RMat.Mul(b, exactG);
        var x = new Rational[n, n];
        foreach (var p in blocks)
        {
            var rhs = new Rational[p.Width * n, 1];
            for (int c = 0; c < p.Width; c++)
            {
                for (int i = 0; i < n; i++)
                {
                    rhs[c * n + i, 0] = bg[i, p.Column + c] + (p.Previous < 0 ? Rational.Zero : x[i, blocks[p.Previous].Column + c]);
                }
            }

            if (RMat.Inverse(BlockOperator(a, p)) is not { } inverse)
            {
                return null;
            }

            var solution = RMat.Mul(inverse, rhs);
            for (int c = 0; c < p.Width; c++)
            {
                for (int i = 0; i < n; i++)
                {
                    x[i, p.Column + c] = solution[c * n + i, 0];
                }
            }
        }

        return RMat.Inverse(x) is { } xi ? RMat.Add(f1, RMat.Mul(exactG, xi)) : null;
    }

    // local minima of ||F1 + G X(G)^-1||^2 in floating point, the best first; only a heuristic for the choice of G
    private static IEnumerable<double[,]> SearchParameters(Rational[,] a, Rational[,] b, Rational[,] f1, PoleBlock[] blocks)
    {
        int n = a.GetLength(0), m = b.GetLength(1), count = m * n;
        var bd = DMat.From(RMat.ToMatrix(b));
        var f1d = DMat.From(RMat.ToMatrix(f1));

        // X depends linearly on G: basis[k] is X for the k-th unit matrix
        var inverses = blocks.Select(p => DMat.Inv(DMat.From(RMat.ToMatrix(BlockOperator(a, p))))).ToArray();
        var basis = new double[count][,];
        for (int k = 0; k < count; k++)
        {
            int row = k / n, column = k % n;
            var x = new double[n, n];
            for (int q = 0; q < blocks.Length; q++)
            {
                var p = blocks[q];
                var rhs = new double[p.Width * n];
                for (int c = 0; c < p.Width; c++)
                {
                    for (int i = 0; i < n; i++)
                    {
                        rhs[c * n + i] = (p.Column + c == column ? bd[i, row] : 0) + (p.Previous < 0 ? 0 : x[i, blocks[p.Previous].Column + c]);
                    }
                }

                for (int c = 0; c < p.Width; c++)
                {
                    for (int i = 0; i < n; i++)
                    {
                        double sum = 0;
                        for (int j = 0; j < rhs.Length; j++)
                        {
                            sum += inverses[q][c * n + i, j] * rhs[j];
                        }

                        x[i, p.Column + c] = sum;
                    }
                }
            }

            basis[k] = x;
        }

        double Objective(double[] z, double[]? gradient)
        {
            var x = new double[n, n];
            for (int k = 0; k < count; k++)
            {
                for (int i = 0; i < n; i++)
                {
                    for (int j = 0; j < n; j++)
                    {
                        x[i, j] += z[k] * basis[k][i, j];
                    }
                }
            }

            double[,] xi;
            try { xi = DMat.Inv(x); }
            catch (InvalidOperationException) { return double.PositiveInfinity; }

            var g = new double[m, n];
            for (int k = 0; k < count; k++)
            {
                g[k / n, k % n] = z[k];
            }

            var f = DMat.Mul(g, xi);
            var total = DMat.Add(f1d, f);
            double value = 0;
            foreach (var v in total)
            {
                value += v * v;
            }

            if (gradient is not null)
            {
                // d(G X^-1) = (dG - F dX) X^-1
                var w = DMat.Mul(total, DMat.T(xi));
                var q = DMat.Mul(DMat.T(f), w);
                for (int k = 0; k < count; k++)
                {
                    double sum = 0;
                    for (int i = 0; i < n; i++)
                    {
                        for (int j = 0; j < n; j++)
                        {
                            sum += q[i, j] * basis[k][i, j];
                        }
                    }

                    gradient[k] = 2 * (w[k / n, k % n] - sum);
                }
            }

            return double.IsNaN(value) ? double.PositiveInfinity : value;
        }

        var random = new Random(7);
        var found = new List<(double Value, double[,] G)>();
        for (int start = 0; start < 6; start++)
        {
            var z = new double[count];
            for (int k = 0; k < count; k++)
            {
                z[k] = 2 * random.NextDouble() - 1;
            }

            var (value, point) = Minimise(z, Objective);
            if (double.IsFinite(value))
            {
                var g = new double[m, n];
                for (int k = 0; k < count; k++)
                {
                    g[k / n, k % n] = point[k];
                }

                found.Add((value, g));
            }
        }

        return found.OrderBy(c => c.Value).Take(2).Select(c => c.G);
    }

    // BFGS with a backtracking line search
    private static (double Value, double[] Point) Minimise(double[] z, Func<double[], double[]?, double> objective)
    {
        int n = z.Length;
        var gradient = new double[n];
        double value = objective(z, gradient);
        var h = new double[n, n];
        for (int i = 0; i < n; i++)
        {
            h[i, i] = 1;
        }

        for (int iteration = 0; iteration < 200 && double.IsFinite(value); iteration++)
        {
            var direction = new double[n];
            double slope = 0;
            for (int i = 0; i < n; i++)
            {
                for (int j = 0; j < n; j++)
                {
                    direction[i] -= h[i, j] * gradient[j];
                }

                slope += direction[i] * gradient[i];
            }

            if (!(slope < -1e-12 * (1 + value)))
            {
                break;
            }

            var next = new double[n];
            double step = 1, nextValue = double.PositiveInfinity;
            for (int halving = 0; halving < 40; halving++, step /= 2)
            {
                for (int i = 0; i < n; i++)
                {
                    next[i] = z[i] + step * direction[i];
                }

                nextValue = objective(next, null);
                if (nextValue <= value + 1e-4 * step * slope)
                {
                    break;
                }
            }

            if (!(nextValue < value))
            {
                break;
            }

            var nextGradient = new double[n];
            objective(next, nextGradient);
            var s = new double[n];
            var y = new double[n];
            double sy = 0;
            for (int i = 0; i < n; i++)
            {
                s[i] = next[i] - z[i];
                y[i] = nextGradient[i] - gradient[i];
                sy += s[i] * y[i];
            }

            if (sy > 0)
            {
                var hy = new double[n];
                double yhy = 0;
                for (int i = 0; i < n; i++)
                {
                    for (int j = 0; j < n; j++)
                    {
                        hy[i] += h[i, j] * y[j];
                    }

                    yhy += y[i] * hy[i];
                }

                for (int i = 0; i < n; i++)
                {
                    for (int j = 0; j < n; j++)
                    {
                        h[i, j] += (sy + yhy) * s[i] * s[j] / (sy * sy) - (hy[i] * s[j] + s[i] * hy[j]) / sy;
                    }
                }
            }

            (z, value, gradient) = (next, nextValue, nextGradient);
        }

        return (value, z);
    }
}
