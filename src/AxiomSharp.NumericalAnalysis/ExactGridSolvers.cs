using System.Collections.Immutable;
using System.Runtime.CompilerServices;
using AxiomSharp.Calculus;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.NumericalAnalysis;

/// <summary>Values $u(x_i, t_k)$ of a finite-difference solution as rational numbers.</summary>
public sealed partial record RationalGridSolution(ImmutableArray<Rational> X, ImmutableArray<Rational> T, ImmutableArray<ImmutableArray<Rational>> Values)
{
    /// <summary>Bilinear interpolation between the grid values (exact).</summary>
    public Rational At(Rational x, Rational t)
    {
        var (i, s) = Cell(X, x, nameof(x));
        var (k, r) = Cell(T, t, nameof(t));
        Rational Row(int k) => Values[k][i] + s * (Values[k][i + 1] - Values[k][i]);
        return Row(k) + r * (Row(k + 1) - Row(k));
    }

    /// <summary>The values at the last time.</summary>
    public ImmutableArray<Rational> Final => Values[^1];

    internal static (int Index, Rational Fraction) Cell(ImmutableArray<Rational> nodes, Rational v, string name)
    {
        if (v < nodes[0] || v > nodes[^1])
        {
            throw new ArgumentOutOfRangeException(name, v, "The point lies outside the grid.");
        }

        var h = nodes[1] - nodes[0];
        int i = Math.Min((int)Rational.Floor((v - nodes[0]) / h).Numerator, nodes.Length - 2);
        return (i, (v - nodes[i]) / h);
    }
}

/// <summary>Values $u(x_i, y_j)$ on a rectangle as rational numbers; <c>Values[j][i]</c> belongs to $(x_i, y_j)$.</summary>
public sealed partial record RationalPlaneGridSolution(ImmutableArray<Rational> X, ImmutableArray<Rational> Y, ImmutableArray<ImmutableArray<Rational>> Values)
{
    /// <summary>Bilinear interpolation between the grid values (exact).</summary>
    public Rational At(Rational x, Rational y)
    {
        var (i, s) = RationalGridSolution.Cell(X, x, nameof(x));
        var (j, r) = RationalGridSolution.Cell(Y, y, nameof(y));
        Rational Row(int j) => Values[j][i] + s * (Values[j][i + 1] - Values[j][i]);
        return Row(j) + r * (Row(j + 1) - Row(j));
    }
}

public static partial class EllipticEquations
{
    /// <summary>
    /// The five-point scheme of the <c>double</c> overload for $-(a u_x)_x - (a u_y)_y + c u = f$ with Dirichlet values, solved by banded
    /// elimination in rational arithmetic with <paramref name="digits"/> plus guard places (no iteration tolerance).
    /// </summary>
    /// <remarks>
    /// <para>Passing <c>digits</c> (for example <c>digits: 30</c>) selects this overload; a call without it returns the <c>double</c> grid.
    /// The defaults differ: 20 cells here, 50 in the <c>double</c> overload.</para>
    /// </remarks>
    [OverloadResolutionPriority(-1)]
    public static RationalPlaneGridSolution Solve(VariableExpression x, VariableExpression y, (Rational From, Rational To) xRange,
        (Rational From, Rational To) yRange, Expression boundary, Expression? a = null, Expression? c = null, Expression? f = null, int cells = 20,
        int digits = RationalMath.DefaultDigits)
    {
        ArgumentNullException.ThrowIfNull(boundary);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(digits);
        ArgumentOutOfRangeException.ThrowIfLessThan(cells, 2);
        if (xRange.To <= xRange.From || yRange.To <= yRange.From)
        {
            throw new ArgumentException("The rectangle must not be empty.");
        }

        int n = cells, m = n - 1, size = m * m, work = digits + 10;
        var context = EvaluationContext.Empty.WithDigits(work);
        var (hx, hy) = ((xRange.To - xRange.From) / n, (yRange.To - yRange.From) / n);
        var (ix2, iy2) = (1 / (hx * hx), 1 / (hy * hy));

        // half indices give the midpoints
        Rational At(Expression e, int i2, int j2) => e
            .Substitute(x.Name, Expression.Constant(xRange.From + hx * i2 / 2))
            .Substitute(y.Name, Expression.Constant(yRange.From + hy * j2 / 2))
            .Evaluate(context);
        Rational Diffusion(int i2, int j2)
        {
            var v = At(a ?? 1, i2, j2);
            return v > Rational.Zero ? v : throw new ArgumentException($"The coefficient a must be positive; it is {v} at a grid point.", nameof(a));
        }

        var u = new Rational[n + 1, n + 1];
        for (int i = 0; i <= n; i++)
        {
            for (int j = 0; j <= n; j++)
            {
                if (i == 0 || j == 0 || i == n || j == n)
                {
                    u[i, j] = At(boundary, 2 * i, 2 * j);
                }
            }
        }

        // unknown k = (i-1) + m (j-1); band[k, d + m] is the entry in column k + d
        var band = new Rational[size, 2 * m + 1];
        var rhs = new Rational[size];
        for (int j = 1; j < n; j++)
        {
            for (int i = 1; i < n; i++)
            {
                int k = i - 1 + m * (j - 1);
                var (east, west) = (Diffusion(2 * i + 1, 2 * j) * ix2, Diffusion(2 * i - 1, 2 * j) * ix2);
                var (north, south) = (Diffusion(2 * i, 2 * j + 1) * iy2, Diffusion(2 * i, 2 * j - 1) * iy2);
                var cv = At(c ?? 0, 2 * i, 2 * j);
                if (cv < Rational.Zero)
                {
                    throw new ArgumentException($"The coefficient c must not be negative; it is {cv} at a grid point.", nameof(c));
                }

                band[k, m] = east + west + north + south + cv;
                rhs[k] = At(f ?? 0, 2 * i, 2 * j);
                if (i > 1) { band[k, m - 1] = -west; } else { rhs[k] += west * u[0, j]; }
                if (i < n - 1) { band[k, m + 1] = -east; } else { rhs[k] += east * u[n, j]; }
                if (j > 1) { band[k, 0] = -south; } else { rhs[k] += south * u[i, 0]; }
                if (j < n - 1) { band[k, 2 * m] = -north; } else { rhs[k] += north * u[i, n]; }
            }
        }

        // the matrix is symmetric positive definite: elimination without pivoting
        for (int k = 0; k < size; k++)
        {
            for (int row = k + 1; row <= Math.Min(size - 1, k + m); row++)
            {
                var factor = band[row, m + k - row] / band[k, m];
                if (factor.IsZero)
                {
                    continue;
                }

                for (int col = k + 1; col <= Math.Min(size - 1, k + m); col++)
                {
                    band[row, m + col - row] = RationalMath.Round(band[row, m + col - row] - factor * band[k, m + col - k], work);
                }

                rhs[row] = RationalMath.Round(rhs[row] - factor * rhs[k], work);
            }
        }

        var solution = new Rational[size];
        for (int k = size - 1; k >= 0; k--)
        {
            var s = rhs[k];
            for (int col = k + 1; col <= Math.Min(size - 1, k + m); col++)
            {
                s -= band[k, m + col - k] * solution[col];
            }

            solution[k] = RationalMath.Round(s / band[k, m], work);
        }

        for (int k = 0; k < size; k++)
        {
            u[1 + k % m, 1 + k / m] = solution[k];
        }

        return new RationalPlaneGridSolution(
            [.. Enumerable.Range(0, n + 1).Select(i => xRange.From + hx * i)],
            [.. Enumerable.Range(0, n + 1).Select(j => yRange.From + hy * j)],
            [.. Enumerable.Range(0, n + 1).Select(j => Enumerable.Range(0, n + 1).Select(i => RationalMath.Round(u[i, j], digits)).ToImmutableArray())]);
    }
}
