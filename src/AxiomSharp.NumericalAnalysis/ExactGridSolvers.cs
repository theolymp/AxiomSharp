using System.Collections.Immutable;
using AxiomSharp.Calculus;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.NumericalAnalysis;

/// <summary>Values $u(x_i, t_k)$ of a finite-difference solution as rational numbers.</summary>
public sealed record RationalGridSolution(ImmutableArray<Rational> X, ImmutableArray<Rational> T, ImmutableArray<ImmutableArray<Rational>> Values)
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
public sealed record RationalPlaneGridSolution(ImmutableArray<Rational> X, ImmutableArray<Rational> Y, ImmutableArray<ImmutableArray<Rational>> Values)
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

public static partial class ParabolicEquations
{
    /// <summary>
    /// The linear problem $u_t = a u_{xx} + b u_x + c u + f$ with the difference scheme of <c>Solve</c> (four backward Euler
    /// quarter steps, then Crank–Nicolson) in rational arithmetic. Each value is rounded to <paramref name="digits"/> plus guard
    /// places; the error against the differential equation is the discretisation error of the grid.
    /// </summary>
    public static RationalGridSolution SolveExact(VariableExpression x, VariableExpression t, Rational from, Rational to, Rational until, Expression initial,
        EndCondition left, EndCondition right, int digits, Expression? a = null, Expression? b = null, Expression? c = null, Expression? f = null,
        int cells = 20, int steps = 20)
    {
        ArgumentNullException.ThrowIfNull(initial);
        ArgumentNullException.ThrowIfNull(left);
        ArgumentNullException.ThrowIfNull(right);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(digits);
        ArgumentOutOfRangeException.ThrowIfLessThan(cells, 2);
        ArgumentOutOfRangeException.ThrowIfLessThan(steps, 1);
        if (to <= from || until <= Rational.Zero)
        {
            throw new ArgumentException("The interval and the time span must not be empty.");
        }

        int n = cells, work = digits + 10;
        var context = EvaluationContext.Empty.WithDigits(work);
        var h = (to - from) / n;
        var h2 = h * h;
        Rational[] nodes = [.. Enumerable.Range(0, n + 1).Select(i => from + h * i)];
        Rational At(Expression e, Rational xi, Rational s) => e.Substitute(x.Name, Expression.Constant(xi)).Substitute(t.Name, Expression.Constant(s)).Evaluate(context);
        var (ea, eb, ec, ef) = (a ?? 1, b ?? 0, c ?? 0, f ?? 0);

        // rows (lower, diagonal, upper, source) of L u + f at time s, Neumann ends by mirror nodes
        (Rational Lo, Rational Di, Rational Up, Rational F)[] Operator(Rational s) => [.. nodes.Select((xi, i) =>
        {
            var av = At(ea, xi, s);
            if (av <= Rational.Zero)
            {
                throw new ArgumentException($"The coefficient of u_xx must be positive; it is {av} at x = {xi}.", nameof(a));
            }

            var slope = At(eb, xi, s) / (2 * h);
            var (lo, di, up, source) = (av / h2 - slope, At(ec, xi, s) - 2 * av / h2, av / h2 + slope, At(ef, xi, s));
            if (i == 0 && left.Kind == BoundaryCondition.Neumann)
            {
                (up, source) = (up + lo, source - 2 * h * At(left.Value, from, s) * lo);
            }

            if (i == n && right.Kind == BoundaryCondition.Neumann)
            {
                (lo, source) = (lo + up, source + 2 * h * At(right.Value, to, s) * up);
            }

            return (i == 0 ? Rational.Zero : lo, di, i == n ? Rational.Zero : up, source);
        })];

        Rational[] u = [.. nodes.Select(xi => RationalMath.Round(At(initial, xi, 0), work))];
        void Step(Rational s, Rational tau, Rational theta)
        {
            var (op0, op1) = (Operator(s), Operator(s + tau));
            var rows = new (Rational Sub, Rational Diag, Rational Sup, Rational Rhs)[n + 1];
            for (int i = 0; i <= n; i++)
            {
                var (lo, di, up, source) = op0[i];
                var lu = di * u[i] + (i > 0 ? lo * u[i - 1] : Rational.Zero) + (i < n ? up * u[i + 1] : Rational.Zero);
                var w = theta * tau;
                rows[i] = (-w * op1[i].Lo, 1 - w * op1[i].Di, -w * op1[i].Up, u[i] + (1 - theta) * tau * (lu + source) + w * op1[i].F);
            }

            if (left.Kind == BoundaryCondition.Dirichlet)
            {
                rows[0] = (0, 1, 0, At(left.Value, from, s + tau));
            }

            if (right.Kind == BoundaryCondition.Dirichlet)
            {
                rows[n] = (0, 1, 0, At(right.Value, to, s + tau));
            }

            for (int i = 1; i <= n; i++)
            {
                var m = rows[i].Sub / rows[i - 1].Diag;
                rows[i].Diag = RationalMath.Round(rows[i].Diag - m * rows[i - 1].Sup, work);
                rows[i].Rhs = RationalMath.Round(rows[i].Rhs - m * rows[i - 1].Rhs, work);
            }

            u[n] = RationalMath.Round(rows[n].Rhs / rows[n].Diag, work);
            for (int i = n - 1; i >= 0; i--)
            {
                u[i] = RationalMath.Round((rows[i].Rhs - rows[i].Sup * u[i + 1]) / rows[i].Diag, work);
            }
        }

        var dt = until / steps;
        var values = ImmutableArray.CreateBuilder<ImmutableArray<Rational>>(steps + 1);
        values.Add([.. u.Select(v => RationalMath.Round(v, digits))]);
        for (int k = 0; k < steps; k++)
        {
            if (k == 0)
            {
                for (int j = 0; j < 4; j++)
                {
                    Step(dt / 4 * j, dt / 4, 1);
                }
            }
            else
            {
                Step(dt * k, dt, new Rational(1, 2));
            }

            values.Add([.. u.Select(v => RationalMath.Round(v, digits))]);
        }

        return new RationalGridSolution([.. nodes], [.. Enumerable.Range(0, steps + 1).Select(k => dt * k)], values.MoveToImmutable());
    }
}

public static partial class EllipticEquations
{
    /// <summary>
    /// The five-point scheme of <c>Solve</c> for $-(a u_x)_x - (a u_y)_y + c u = f$ with Dirichlet values, solved by banded
    /// elimination in rational arithmetic with <paramref name="digits"/> plus guard places (no iteration tolerance).
    /// </summary>
    public static RationalPlaneGridSolution SolveExact(VariableExpression x, VariableExpression y, (Rational From, Rational To) xRange,
        (Rational From, Rational To) yRange, Expression boundary, int digits, Expression? a = null, Expression? c = null, Expression? f = null, int cells = 20)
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
