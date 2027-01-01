using System.Collections.Immutable;
using System.Runtime.CompilerServices;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.NumericalAnalysis;

/// <summary>Grid values of a solution $u(x, y, t)$ at equidistant times as rational numbers.</summary>
/// <param name="T">The times $t_0 = 0, \dots, t_K$.</param>
/// <param name="Frames">The grid values at each time.</param>
public sealed partial record RationalPlaneEvolution(ImmutableArray<Rational> T, ImmutableArray<RationalPlaneGridSolution> Frames)
{
    /// <summary>$u(x, y, t)$, bilinear in space and linear in time between the grid values (exact).</summary>
    /// <exception cref="ArgumentOutOfRangeException">The point lies outside the grid.</exception>
    public Rational At(Rational x, Rational y, Rational t)
    {
        var (k, r) = RationalGridSolution.Cell(T, t, nameof(t));
        var now = Frames[k].At(x, y);
        return now + r * (Frames[k + 1].At(x, y) - now);
    }

    /// <summary>The values at the last time.</summary>
    public RationalPlaneGridSolution Final => Frames[^1];
}

public static partial class ParabolicEquations
{
    /// <summary>
    /// The alternating direction scheme of the plane <c>double</c> overload for $u_t = \nabla\cdot(a\,\nabla u) + f$ in rational arithmetic. Every
    /// operation is rounded to <paramref name="digits"/> plus ten guard places, the returned values to <paramref name="digits"/>.
    /// </summary>
    /// <remarks>
    /// <para>Passing <c>digits</c> (for example <c>digits: 30</c>) selects this overload; a call without it returns the <c>double</c> grid.
    /// The defaults differ: 20 cells and 20 steps here, 50 and 50 in the <c>double</c> overload.</para>
    /// <para>The other parameters are those of the <c>double</c> overload. A variable <c>unknown</c> in $f$ or $a$ is treated as there (explicit in $f$,
    /// $a$ frozen at the extrapolated middle of the step), so no iteration is needed. Each step costs about $(\text{cells})^2$ rational operations and as many evaluations when $a$ or $f$ depend on $u$, many times
    /// the <c>double</c> cost: keep to about 50 cells and steps.</para></remarks>
    /// <exception cref="ArgumentException">A range is empty, $a$ depends on $t$ without <paramref name="unknown"/>, or $a \le 0$ at a grid point.</exception>
    [OverloadResolutionPriority(-1)]
    public static RationalPlaneEvolution Solve(VariableExpression x, VariableExpression y, VariableExpression t, (Rational From, Rational To) xRange,
        (Rational From, Rational To) yRange, Rational until, Expression initial, Expression boundary, Expression? a = null, Expression? f = null,
        int cells = 20, int steps = 20, VariableExpression? unknown = null, int digits = RationalMath.DefaultDigits)
    {
        ArgumentNullException.ThrowIfNull(initial);
        bool nonlinear = unknown is not null && f is not null && f.GetVariables().Contains(unknown.Name);
        bool quasilinear = unknown is not null && a is not null && a.GetVariables().Contains(unknown.Name);
        var g = new ExactPlaneGrid(x, y, t, xRange, yRange, until, boundary, digits, quasilinear ? null : a, nonlinear ? null : f, cells, steps);
        var cau = quasilinear ? a!.Compile(g.Context, x.Name, y.Name, t.Name, unknown!.Name) : null;
        var cfu = nonlinear ? f!.Compile(g.Context, x.Name, y.Name, t.Name, unknown!.Name) : null;
        Rational[,]? older = null;
        var c0 = initial.Compile(g.Context, x.Name, y.Name);
        var u = g.Grid((i, j) => g.Round(c0.Invoke(g.X(2 * i), g.Y(2 * j))));
        var frames = new List<RationalPlaneGridSolution> { g.Frame(u) };
        var (h, half, threeHalves) = (g.Dt / 2, new Rational(1, 2), new Rational(3, 2));
        for (int k = 0; k < steps; k++)
        {
            var (g0, g1) = (g.Boundary(k), g.Boundary(k + 1));
            var (now, before, middle) = (u, older ?? u, g.Dt * k + h);
            var fh = cfu is null
                ? g.Source(middle)
                : g.Grid((i, j) => g.Edge(i, j) ? Rational.Zero
                    : g.Round(cfu.Invoke(g.X(2 * i), g.Y(2 * j), middle, threeHalves * now[i, j] - half * before[i, j])));
            if (cau is not null)
            {
                g.UpdateFlux(cau, middle, g.Grid((i, j) => threeHalves * now[i, j] - half * before[i, j]));
            }

            older = u;
            var dg = g.Grid((i, j) => g1[i, j] - g0[i, j]);
            var edge = g.Grid((i, j) => (g0[i, j] + g1[i, j]) / 2 - (j > 0 && j < g.N ? g.Dt / 4 * g.Ay(dg, i, j) : Rational.Zero));
            var star = g.SweepX(h, edge, (i, j) => now[i, j] + h * (g.Ay(now, i, j) + fh[i, j]));
            u = g.SweepY(h, g1, (i, j) => star[i, j] + h * (g.Ax(star, i, j) + fh[i, j]));
            frames.Add(g.Frame(u));
        }

        return g.Result(frames);
    }
}

public static partial class WaveEquations
{
    /// <summary>
    /// The factorised implicit scheme of the plane <c>double</c> overload for $u_{tt} = \nabla\cdot(a\,\nabla u) + f$ in rational arithmetic. Every
    /// operation is rounded to <paramref name="digits"/> plus ten guard places, the returned values to <paramref name="digits"/>.
    /// </summary>
    /// <remarks>
    /// <para>Passing <c>digits</c> (for example <c>digits: 30</c>) selects this overload; a call without it returns the <c>double</c> grid.
    /// The defaults differ: 20 cells and 20 steps here, 50 and 50 in the <c>double</c> overload.</para>
    /// <para>The other parameters are those of the <c>double</c> overload; a variable <c>unknown</c> in the source is explicit in $u$, as there. Each step costs about $(\text{cells})^2$ rational operations, many times the <c>double</c> cost: keep to about 50 cells and steps.</para></remarks>
    /// <exception cref="ArgumentException">A range is empty, $a$ depends on $t$, or $a \le 0$ at a grid point.</exception>
    [OverloadResolutionPriority(-1)]
    public static RationalPlaneEvolution Solve(VariableExpression x, VariableExpression y, VariableExpression t, (Rational From, Rational To) xRange,
        (Rational From, Rational To) yRange, Rational until, Expression initial, Expression velocity, Expression boundary, Expression? a = null,
        Expression? f = null, int cells = 20, int steps = 20, VariableExpression? unknown = null, int digits = RationalMath.DefaultDigits)
    {
        ArgumentNullException.ThrowIfNull(initial);
        ArgumentNullException.ThrowIfNull(velocity);
        bool nonlinear = unknown is not null && f is not null && f.GetVariables().Contains(unknown.Name);
        var g = new ExactPlaneGrid(x, y, t, xRange, yRange, until, boundary, digits, a, nonlinear ? null : f, cells, steps);
        var cfu = nonlinear ? f!.Compile(g.Context, x.Name, y.Name, t.Name, unknown!.Name) : null;
        Rational[,] Source(int k, Rational[,] level)
        {
            var time = g.Dt * k;
            return cfu is null
                ? g.Source(time)
                : g.Grid((i, j) => g.Edge(i, j) ? Rational.Zero : g.Round(cfu.Invoke(g.X(2 * i), g.Y(2 * j), time, level[i, j])));
        }

        var (c0, c1) = (initial.Compile(g.Context, x.Name, y.Name), velocity.Compile(g.Context, x.Name, y.Name));
        var tau = g.Dt;
        var (t2, q) = (tau * tau, tau * tau / 4);
        var previous = g.Grid((i, j) => g.Round(c0.Invoke(g.X(2 * i), g.Y(2 * j))));
        var f0 = Source(0, previous);
        var b1 = g.Boundary(1);
        var u = g.Grid((i, j) => g.Edge(i, j) ? b1[i, j]
            : g.Round(previous[i, j] + tau * c1.Invoke(g.X(2 * i), g.Y(2 * j)) + t2 / 2 * (g.Ax(previous, i, j) + g.Ay(previous, i, j) + f0[i, j])));
        var frames = new List<RationalPlaneGridSolution> { g.Frame(previous), g.Frame(u) };
        for (int k = 1; k < steps; k++)
        {
            var (gm, g0, gp) = (g.Boundary(k - 1), g.Boundary(k), g.Boundary(k + 1));
            var fk = Source(k, u);
            var wEdge = g.Grid((i, j) => gp[i, j] - 2 * g0[i, j] + gm[i, j]);
            var cur = u;
            var star = g.SweepX(q, wEdge, (i, j) => t2 * (g.Ax(cur, i, j) + g.Ay(cur, i, j) + fk[i, j]));
            var w = g.SweepY(q, wEdge, (i, j) => star[i, j]);
            var prev = previous;
            var next = g.Grid((i, j) => g.Edge(i, j) ? gp[i, j] : w[i, j] + 2 * cur[i, j] - prev[i, j]);
            (previous, u) = (u, next);
            frames.Add(g.Frame(u));
        }

        return g.Result(frames);
    }
}

// the rational twin of PlaneGrid
internal sealed class ExactPlaneGrid
{
    private readonly (Rational From, Rational To) _xr, _yr;
    private readonly Rational _hx, _hy, _ix2, _iy2;
    private readonly Rational[,] _ex, _ey;
    private readonly CompiledExpression _g, _f;
    private readonly ImmutableArray<Rational> _xs, _ys;
    private readonly int _digits, _work, _steps;

    public ExactPlaneGrid(VariableExpression x, VariableExpression y, VariableExpression t, (Rational From, Rational To) xRange, (Rational From, Rational To) yRange,
        Rational until, Expression boundary, int digits, Expression? a, Expression? f, int cells, int steps)
    {
        ArgumentNullException.ThrowIfNull(x);
        ArgumentNullException.ThrowIfNull(y);
        ArgumentNullException.ThrowIfNull(t);
        ArgumentNullException.ThrowIfNull(boundary);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(digits);
        ArgumentOutOfRangeException.ThrowIfLessThan(cells, 2);
        ArgumentOutOfRangeException.ThrowIfLessThan(steps, 1);
        if (xRange.To <= xRange.From || yRange.To <= yRange.From)
        {
            throw new ArgumentException("The rectangle must not be empty.");
        }

        if (until <= Rational.Zero)
        {
            throw new ArgumentException("The last time must be positive.", nameof(until));
        }

        if (a is not null && a.GetVariables().Contains(t.Name))
        {
            throw new ArgumentException("The coefficient a must not depend on t here.", nameof(a));
        }

        (N, _steps, _xr, _yr, _digits, _work) = (cells, steps, xRange, yRange, digits, digits + 10);
        Context = EvaluationContext.Empty.WithDigits(_work);
        (_hx, _hy) = ((xRange.To - xRange.From) / cells, (yRange.To - yRange.From) / cells);
        (_ix2, _iy2) = (1 / (_hx * _hx), 1 / (_hy * _hy));
        Dt = until / steps;
        var ca = (a ?? 1).Compile(Context, x.Name, y.Name);
        _f = (f ?? 0).Compile(Context, x.Name, y.Name, t.Name);
        _g = boundary.Compile(Context, x.Name, y.Name, t.Name);
        Rational A(int i2, int j2)
        {
            var v = ca.Invoke(X(i2), Y(j2));
            return v > Rational.Zero ? v : throw new ArgumentException($"The coefficient a must be positive; it is {v} at a grid point.", nameof(a));
        }

        // flux weights: ex[i, j] between (i, j) and (i + 1, j), ey[i, j] between (i, j) and (i, j + 1)
        (_ex, _ey) = (new Rational[N, N + 1], new Rational[N + 1, N]);
        for (int i = 0; i < N; i++)
        {
            for (int j = 0; j <= N; j++)
            {
                _ex[i, j] = A(2 * i + 1, 2 * j) * _ix2;
                _ey[j, i] = A(2 * j, 2 * i + 1) * _iy2;
            }
        }

        _xs = [.. Enumerable.Range(0, N + 1).Select(i => X(2 * i))];
        _ys = [.. Enumerable.Range(0, N + 1).Select(j => Y(2 * j))];
    }

    public int N { get; }

    public Rational Dt { get; }

    public EvaluationContext Context { get; }

    public Rational X(int i2) => _xr.From + _hx * i2 / 2;

    public Rational Y(int j2) => _yr.From + _hy * j2 / 2;

    public bool Edge(int i, int j) => i == 0 || j == 0 || i == N || j == N;

    public Rational Round(Rational v) => RationalMath.Round(v, _work);

    public void UpdateFlux(CompiledExpression a, Rational time, Rational[,] u)
    {
        Rational At(int i2, int j2, Rational value)
        {
            var v = Round(a.Invoke(X(i2), Y(j2), time, value));
            return v > Rational.Zero ? v : throw new ArgumentException($"The diffusion coefficient a must be positive; it is {v} for u = {value}.", nameof(a));
        }

        for (int i = 0; i < N; i++)
        {
            for (int j = 0; j <= N; j++)
            {
                _ex[i, j] = At(2 * i + 1, 2 * j, (u[i, j] + u[i + 1, j]) / 2) * _ix2;
                _ey[j, i] = At(2 * j, 2 * i + 1, (u[j, i] + u[j, i + 1]) / 2) * _iy2;
            }
        }
    }

    public Rational Ax(Rational[,] u, int i, int j) => _ex[i, j] * (u[i + 1, j] - u[i, j]) - _ex[i - 1, j] * (u[i, j] - u[i - 1, j]);

    public Rational Ay(Rational[,] u, int i, int j) => _ey[i, j] * (u[i, j + 1] - u[i, j]) - _ey[i, j - 1] * (u[i, j] - u[i, j - 1]);

    public Rational[,] Grid(Func<int, int, Rational> value)
    {
        var g = new Rational[N + 1, N + 1];
        for (int i = 0; i <= N; i++)
        {
            for (int j = 0; j <= N; j++)
            {
                g[i, j] = value(i, j);
            }
        }

        return g;
    }

    public Rational[,] Boundary(int k) => Grid((i, j) => Edge(i, j) ? _g.Invoke(X(2 * i), Y(2 * j), Dt * k) : Rational.Zero);

    public Rational[,] Source(Rational s) => Grid((i, j) => Edge(i, j) ? Rational.Zero : _f.Invoke(X(2 * i), Y(2 * j), s));

    /// <summary>Solves $(I - c A_x) v = r$ along every interior line $j$.</summary>
    public Rational[,] SweepX(Rational c, Rational[,] edge, Func<int, int, Rational> rhs)
    {
        var v = Grid((i, j) => Edge(i, j) ? edge[i, j] : Rational.Zero);
        for (int j = 1; j < N; j++)
        {
            var line = Line(c, m => _ex[m, j], edge[0, j], edge[N, j], i => rhs(i, j));
            for (int i = 1; i < N; i++)
            {
                v[i, j] = line[i];
            }
        }

        return v;
    }

    /// <summary>Solves $(I - c A_y) v = r$ along every interior line $i$.</summary>
    public Rational[,] SweepY(Rational c, Rational[,] edge, Func<int, int, Rational> rhs)
    {
        var v = Grid((i, j) => Edge(i, j) ? edge[i, j] : Rational.Zero);
        for (int i = 1; i < N; i++)
        {
            var line = Line(c, m => _ey[i, m], edge[i, 0], edge[i, N], j => rhs(i, j));
            for (int j = 1; j < N; j++)
            {
                v[i, j] = line[j];
            }
        }

        return v;
    }

    // Thomas algorithm for one line; face(m) is the weight between the nodes m and m + 1
    private Rational[] Line(Rational c, Func<int, Rational> face, Rational first, Rational last, Func<int, Rational> rhs)
    {
        var (sub, diag, sup, r, sol) = (new Rational[N + 1], new Rational[N + 1], new Rational[N + 1], new Rational[N + 1], new Rational[N + 1]);
        (sub[0], diag[0], sup[0], r[0]) = (0, 1, 0, first);
        (sub[N], diag[N], sup[N], r[N]) = (0, 1, 0, last);
        for (int m = 1; m < N; m++)
        {
            var (west, east) = (face(m - 1), face(m));
            (sub[m], diag[m], sup[m], r[m]) = (-c * west, 1 + c * (west + east), -c * east, Round(rhs(m)));
        }

        for (int m = 1; m <= N; m++)
        {
            var factor = sub[m] / diag[m - 1];
            diag[m] = Round(diag[m] - factor * sup[m - 1]);
            r[m] = Round(r[m] - factor * r[m - 1]);
        }

        sol[N] = Round(r[N] / diag[N]);
        for (int m = N - 1; m >= 0; m--)
        {
            sol[m] = Round((r[m] - sup[m] * sol[m + 1]) / diag[m]);
        }

        return sol;
    }

    public RationalPlaneGridSolution Frame(Rational[,] v) =>
        new(_xs, _ys, [.. Enumerable.Range(0, N + 1).Select(j => Enumerable.Range(0, N + 1).Select(i => RationalMath.Round(v[i, j], _digits)).ToImmutableArray())]);

    public RationalPlaneEvolution Result(List<RationalPlaneGridSolution> frames) =>
        new([.. Enumerable.Range(0, _steps + 1).Select(k => Dt * k)], [.. frames]);
}
