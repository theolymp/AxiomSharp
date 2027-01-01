using System.Collections.Immutable;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.NumericalAnalysis;

/// <summary>Grid values of a solution $u(x, y, t)$ at equidistant times.</summary>
/// <param name="T">The times $t_0 = 0, \dots, t_K$.</param>
/// <param name="Frames">The grid values at each time.</param>
public sealed partial record PlaneEvolution(ImmutableArray<double> T, ImmutableArray<PlaneGridSolution> Frames)
{
    /// <summary>$u(x, y, t)$, bilinear in space and linear in time between the grid values.</summary>
    public double At(double x, double y, double t)
    {
        var (k, r) = GridSolution.Cell(T, t, nameof(t));
        return Frames[k].At(x, y) + r * (Frames[k + 1].At(x, y) - Frames[k].At(x, y));
    }

    /// <summary>The values at the last time.</summary>
    public PlaneGridSolution Final => Frames[^1];
}

public static partial class ParabolicEquations
{
    /// <summary>
    /// Solves $u_t = \nabla\cdot(a\,\nabla u) + f$ on a rectangle with $u(x, y, 0)$ given and $u = g$ on the boundary, by alternating directions.
    /// </summary>
    /// <remarks>
    /// <para>With $A_x$, $A_y$ the flux differences in $x$ and $y$ (as in <see cref="EllipticEquations"/>, with $a$ at midpoints), each step of the
    /// Peaceman-Rachford rule is implicit in one direction and explicit in the other:
    /// $\left(I - \tfrac{\tau}{2}A_x\right)u^{*} = \left(I + \tfrac{\tau}{2}A_y\right)u^k + \tfrac{\tau}{2}f^{k+1/2}$ and
    /// $\left(I - \tfrac{\tau}{2}A_y\right)u^{k+1} = \left(I + \tfrac{\tau}{2}A_x\right)u^{*} + \tfrac{\tau}{2}f^{k+1/2}$.
    /// Both halves solve only tridiagonal systems, one per grid line. For $a = a(x, y) \gt 0$ the rule is stable for every $\tau$ and of order 2 in $h$ and $\tau$;
    /// the intermediate $u^{*}$ takes the boundary values $\tfrac12(g^k + g^{k+1}) - \tfrac{\tau}{4}A_y(g^{k+1} - g^k)$ that keep this order.</para>
    /// </remarks>
    /// <param name="x">The first space variable.</param>
    /// <param name="y">The second space variable.</param>
    /// <param name="t">The time variable.</param>
    /// <param name="xRange">The interval in $x$.</param>
    /// <param name="yRange">The interval in $y$.</param>
    /// <param name="until">The last time $T \gt 0$.</param>
    /// <param name="initial">$u(x, y, 0)$.</param>
    /// <param name="boundary">$g(x, y, t)$ on the boundary.</param>
    /// <param name="a">The diffusion coefficient $a(x, y) \gt 0$ (default 1); it must not depend on $t$ unless it depends on <paramref name="unknown"/>.
    /// A coefficient $a(x, y, t, u)$, as in $u_t = \nabla\cdot(u^2\,\nabla u)$, is frozen in each step at $t^{k+1/2}$ and
    /// $u^{k+1/2} \approx \tfrac32 u^k - \tfrac12 u^{k-1}$ (the mean of the two values beside each face); the step stays linear and of order 2.</param>
    /// <param name="f">The source $f(x, y, t)$ (default 0); with <paramref name="unknown"/> it may also depend on $u$. It is taken at the middle of each
    /// step with $u^{k+1/2} \approx \tfrac32 u^k - \tfrac12 u^{k-1}$, which keeps order 2 but is explicit in $f$: for a steep $f_u$ take $\tau f_u$ small.</param>
    /// <param name="cells">The number of cells per direction.</param>
    /// <param name="steps">The number of time steps.</param>
    /// <param name="unknown">The variable that stands for $u$ in <paramref name="f"/>, for a nonlinear source such as $u(1 - u)$.</param>
    /// <exception cref="ArgumentException">A range is empty, $a$ depends on $t$, or $a \le 0$ at a grid point.</exception>
    public static PlaneEvolution Solve(VariableExpression x, VariableExpression y, VariableExpression t, (Rational From, Rational To) xRange, (Rational From, Rational To) yRange,
        Rational until, Expression initial, Expression boundary, Expression? a = null, Expression? f = null, int cells = 50, int steps = 50,
        VariableExpression? unknown = null)
    {
        ArgumentNullException.ThrowIfNull(initial);
        bool nonlinear = unknown is not null && f is not null && f.GetVariables().Contains(unknown.Name);
        bool quasilinear = unknown is not null && a is not null && a.GetVariables().Contains(unknown.Name);
        var g = new PlaneGrid(x, y, t, xRange, yRange, until, boundary, quasilinear ? null : a, nonlinear ? null : f, cells, steps, "diffusion coefficient");
        var cau = quasilinear ? a!.Compile(x, y, t, unknown!) : null;
        var cfu = nonlinear ? f!.Compile(x, y, t, unknown!) : null;
        double[,]? older = null;
        var c0 = initial.Compile(x, y);
        var u = g.Grid((i, j) => c0.Invoke(g.X(2 * i), g.Y(2 * j)).ToDouble());
        var frames = new List<PlaneGridSolution> { g.Frame(u) };
        double h = g.Tau / 2;
        for (int k = 0; k < steps; k++)
        {
            var (g0, g1) = (g.Boundary(k), g.Boundary(k + 1));
            var fh = g.Source(g.Dt * k + g.Dt / 2);
            if (cfu is not null)
            {
                var (now, before, middle) = (u, older ?? u, g.Dt * k + g.Dt / 2);
                fh = g.Grid((i, j) =>
                {
                    if (g.Edge(i, j))
                    {
                        return 0;
                    }

                    double half = 1.5 * now[i, j] - 0.5 * before[i, j];
                    return cfu.Invoke(g.X(2 * i), g.Y(2 * j), middle, Rational.FromDouble(half, 1e-14 * (1 + Math.Abs(half)))).ToDouble();
                });
            }
            if (cau is not null)
            {
                var (now, before) = (u, older ?? u);
                g.UpdateFlux(cau, g.Dt * k + g.Dt / 2, g.Grid((i, j) => 1.5 * now[i, j] - 0.5 * before[i, j]));
            }
            older = u;
            var dg = g.Grid((i, j) => g1[i, j] - g0[i, j]);
            // boundary of u*: (g^k + g^(k+1))/2 - (tau/4) A_y (g^(k+1) - g^k) keeps order 2
            var edge = g.Grid((i, j) => (g0[i, j] + g1[i, j]) / 2 - (j > 0 && j < g.N ? g.Tau / 4 * g.Ay(dg, i, j) : 0));
            var star = g.SweepX(h, edge, (i, j) => u[i, j] + h * (g.Ay(u, i, j) + fh[i, j]));
            u = g.SweepY(h, g1, (i, j) => star[i, j] + h * (g.Ax(star, i, j) + fh[i, j]));
            frames.Add(g.Frame(u));
        }
        return g.Result(frames);
    }
}

public static partial class WaveEquations
{
    /// <summary>
    /// Solves $u_{tt} = \nabla\cdot(a\,\nabla u) + f$ on a rectangle with $u$ and $u_t$ given at $t = 0$ and $u = g$ on the boundary.
    /// </summary>
    /// <remarks>
    /// <para>With $A = A_x + A_y$ the flux differences and $w = u^{k+1} - 2u^k + u^{k-1}$, the step
    /// $w = \tau^2 A\left(\tfrac14 u^{k+1} + \tfrac12 u^k + \tfrac14 u^{k-1}\right) + \tau^2 f^k$ reads $\left(I - \tfrac{\tau^2}{4}A\right)w = \tau^2(A u^k + f^k)$.
    /// The factor is replaced by $\left(I - \tfrac{\tau^2}{4}A_x\right)\left(I - \tfrac{\tau^2}{4}A_y\right)$, which differs by $O(\tau^4)$; each step then solves
    /// one tridiagonal system per grid line and direction. For $a = a(x, y) \gt 0$ the step is stable for every $\tau$ and of order 2. The first level comes
    /// from $u^1 = u^0 + \tau u_t + \tfrac{\tau^2}{2}(A u^0 + f^0)$.</para>
    /// </remarks>
    /// <param name="x">The first space variable.</param>
    /// <param name="y">The second space variable.</param>
    /// <param name="t">The time variable.</param>
    /// <param name="xRange">The interval in $x$.</param>
    /// <param name="yRange">The interval in $y$.</param>
    /// <param name="until">The last time $T \gt 0$.</param>
    /// <param name="initial">$u(x, y, 0)$.</param>
    /// <param name="velocity">$u_t(x, y, 0)$.</param>
    /// <param name="boundary">$g(x, y, t)$ on the boundary.</param>
    /// <param name="a">The coefficient $a(x, y) \gt 0$ (default 1, the squared speed); it must not depend on $t$.</param>
    /// <param name="f">The source $f(x, y, t)$ (default 0); with <paramref name="unknown"/> it may also depend on $u$. It enters the step at the
    /// current level as $f(x, y, t_k, u^k)$, which is the centred choice of the scheme and keeps order 2; it is explicit in $f$, so a steep $f_u$
    /// needs $\tau^2 |f_u|$ small.</param>
    /// <param name="cells">The number of cells per direction.</param>
    /// <param name="steps">The number of time steps.</param>
    /// <param name="unknown">The variable that stands for $u$ in <paramref name="f"/>, for a nonlinear source such as $-\sin u$ (sine-Gordon) or $-u^3$.</param>
    /// <exception cref="ArgumentException">A range is empty, $a$ depends on $t$, or $a \le 0$ at a grid point.</exception>
    public static PlaneEvolution Solve(VariableExpression x, VariableExpression y, VariableExpression t, (Rational From, Rational To) xRange, (Rational From, Rational To) yRange,
        Rational until, Expression initial, Expression velocity, Expression boundary, Expression? a = null, Expression? f = null, int cells = 50, int steps = 50,
        VariableExpression? unknown = null)
    {
        ArgumentNullException.ThrowIfNull(initial);
        ArgumentNullException.ThrowIfNull(velocity);
        bool nonlinear = unknown is not null && f is not null && f.GetVariables().Contains(unknown.Name);
        var g = new PlaneGrid(x, y, t, xRange, yRange, until, boundary, a, nonlinear ? null : f, cells, steps, "coefficient");
        var cfu = nonlinear ? f!.Compile(x, y, t, unknown!) : null;
        double[,] Source(int k, double[,] level)
        {
            if (cfu is null)
            {
                return g.Source(g.Dt * k);
            }

            var time = g.Dt * k;
            return g.Grid((i, j) => g.Edge(i, j) ? 0
                : cfu.Invoke(g.X(2 * i), g.Y(2 * j), time, Rational.FromDouble(level[i, j], 1e-14 * (1 + Math.Abs(level[i, j])))).ToDouble());
        }
        var (c0, c1) = (initial.Compile(x, y), velocity.Compile(x, y));
        double tau = g.Tau, q = tau * tau / 4;
        var previous = g.Grid((i, j) => c0.Invoke(g.X(2 * i), g.Y(2 * j)).ToDouble());
        var f0 = Source(0, previous);
        var b1 = g.Boundary(1);
        var u = g.Grid((i, j) => g.Edge(i, j) ? b1[i, j]
            : previous[i, j] + tau * c1.Invoke(g.X(2 * i), g.Y(2 * j)).ToDouble() + tau * tau / 2 * (g.Ax(previous, i, j) + g.Ay(previous, i, j) + f0[i, j]));
        var frames = new List<PlaneGridSolution> { g.Frame(previous), g.Frame(u) };
        for (int k = 1; k < steps; k++)
        {
            var (gm, g0, gp) = (g.Boundary(k - 1), g.Boundary(k), g.Boundary(k + 1));
            var fk = Source(k, u);
            var wEdge = g.Grid((i, j) => gp[i, j] - 2 * g0[i, j] + gm[i, j]);
            var cur = u;
            var star = g.SweepX(q, wEdge, (i, j) => tau * tau * (g.Ax(cur, i, j) + g.Ay(cur, i, j) + fk[i, j]));
            var w = g.SweepY(q, wEdge, (i, j) => star[i, j]);
            var prev = previous;
            var next = g.Grid((i, j) => g.Edge(i, j) ? gp[i, j] : w[i, j] + 2 * cur[i, j] - prev[i, j]);
            (previous, u) = (u, next);
            frames.Add(g.Frame(u));
        }
        return g.Result(frames);
    }
}

/// <summary>An equidistant grid on a rectangle with flux differences $A_x$, $A_y$ and line-by-line tridiagonal solves.</summary>
internal sealed class PlaneGrid
{
    private readonly (Rational From, Rational To) _xr, _yr;
    private readonly Rational _hx, _hy;
    private readonly double[,] _ex, _ey;
    private readonly double _ix2, _iy2;
    private readonly Func<Rational, Rational, Rational, Rational> _g, _f;
    private readonly ImmutableArray<double> _xs, _ys;
    private readonly double[] _sub, _diag, _sup, _rhs, _sol;

    public PlaneGrid(VariableExpression x, VariableExpression y, VariableExpression t, (Rational From, Rational To) xRange, (Rational From, Rational To) yRange,
        Rational until, Expression boundary, Expression? a, Expression? f, int cells, int steps, string coefficientName)
    {
        ArgumentNullException.ThrowIfNull(boundary);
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
            throw new ArgumentException($"The {coefficientName} must not depend on t here.", nameof(a));
        }

        (N, Steps, _xr, _yr) = (cells, steps, xRange, yRange);
        (_hx, _hy) = ((xRange.To - xRange.From) / cells, (yRange.To - yRange.From) / cells);
        Dt = until / steps;
        Tau = Dt.ToDouble();
        var ca = (a ?? 1).Compile(x, y);
        // the source and the boundary values are evaluated at every grid point of every step
        var cf = CompiledExpression.CompileCached(f ?? 0, x.Name, y.Name, t.Name);
        var cg = CompiledExpression.CompileCached(boundary, x.Name, y.Name, t.Name);
        (_f, _g) = ((p, r, s) => cf.Invoke(p, r, s), (p, r, s) => cg.Invoke(p, r, s));
        double A(int i2, int j2)
        {
            var v = ca.Invoke(X(i2), Y(j2)).ToDouble();
            return v > 0 ? v : throw new ArgumentException($"The coefficient a must be positive; it is {v} at a grid point.", nameof(a));
        }
        double ix2 = 1 / (_hx * _hx).ToDouble(), iy2 = 1 / (_hy * _hy).ToDouble();
        (_ix2, _iy2) = (ix2, iy2);
        // flux weights: ex[i, j] between (i, j) and (i + 1, j), ey[i, j] between (i, j) and (i, j + 1)
        (_ex, _ey) = (new double[N, N + 1], new double[N + 1, N]);
        for (int i = 0; i < N; i++)
        {
            for (int j = 0; j <= N; j++)
            {
                _ex[i, j] = A(2 * i + 1, 2 * j) * ix2;
            }
        }

        for (int i = 0; i <= N; i++)
        {
            for (int j = 0; j < N; j++)
            {
                _ey[i, j] = A(2 * i, 2 * j + 1) * iy2;
            }
        }

        _xs = [.. Enumerable.Range(0, N + 1).Select(i => X(2 * i).ToDouble())];
        _ys = [.. Enumerable.Range(0, N + 1).Select(j => Y(2 * j).ToDouble())];
        (_sub, _diag, _sup, _rhs, _sol) = (new double[N + 1], new double[N + 1], new double[N + 1], new double[N + 1], new double[N + 1]);
    }

    public int N { get; }

    public int Steps { get; }

    public Rational Dt { get; }

    public double Tau { get; }

    /// <summary>The coordinate at half-index <paramref name="i2"/> (grid nodes at even values, cell midpoints at odd ones).</summary>
    public Rational X(int i2) => _xr.From + _hx * i2 / 2;

    /// <summary>The coordinate at half-index <paramref name="j2"/>.</summary>
    public Rational Y(int j2) => _yr.From + _hy * j2 / 2;

    public bool Edge(int i, int j) => i == 0 || j == 0 || i == N || j == N;

    /// <summary>Recomputes the flux weights from $a(x, y, t, u)$ at the face midpoints, with $u$ there the mean of the two neighbouring values.</summary>
    public void UpdateFlux(CompiledExpression a, Rational time, double[,] u)
    {
        double At(int i2, int j2, double value)
        {
            var v = a.Invoke(X(i2), Y(j2), time, Rational.FromDouble(value, 1e-14 * (1 + Math.Abs(value)))).ToDouble();
            return v > 0 ? v : throw new ArgumentException($"The diffusion coefficient a must be positive; it is {v} for u = {value}.", nameof(a));
        }
        for (int i = 0; i < N; i++)
        {
            for (int j = 0; j <= N; j++)
            {
                _ex[i, j] = At(2 * i + 1, 2 * j, (u[i, j] + u[i + 1, j]) / 2) * _ix2;
            }
        }

        for (int i = 0; i <= N; i++)
        {
            for (int j = 0; j < N; j++)
            {
                _ey[i, j] = At(2 * i, 2 * j + 1, (u[i, j] + u[i, j + 1]) / 2) * _iy2;
            }
        }
    }

    public double Ax(double[,] u, int i, int j) => _ex[i, j] * (u[i + 1, j] - u[i, j]) - _ex[i - 1, j] * (u[i, j] - u[i - 1, j]);

    public double Ay(double[,] u, int i, int j) => _ey[i, j] * (u[i, j + 1] - u[i, j]) - _ey[i, j - 1] * (u[i, j] - u[i, j - 1]);

    public double[,] Grid(Func<int, int, double> value)
    {
        var g = new double[N + 1, N + 1];
        for (int i = 0; i <= N; i++)
        {
            for (int j = 0; j <= N; j++)
            {
                g[i, j] = value(i, j);
            }
        }

        return g;
    }

    /// <summary>The boundary values at step <paramref name="k"/>, zero inside.</summary>
    public double[,] Boundary(int k) => Grid((i, j) => Edge(i, j) ? _g(X(2 * i), Y(2 * j), Dt * k).ToDouble() : 0);

    /// <summary>The source at time <paramref name="s"/>, zero on the boundary.</summary>
    public double[,] Source(Rational s) => Grid((i, j) => Edge(i, j) ? 0 : _f(X(2 * i), Y(2 * j), s).ToDouble());

    /// <summary>Solves $(I - c A_x) v = r$ along every interior line $j$, with the values of <paramref name="edge"/> at $i = 0$ and $i = N$.</summary>
    public double[,] SweepX(double c, double[,] edge, Func<int, int, double> rhs)
    {
        var v = Grid((i, j) => Edge(i, j) ? edge[i, j] : 0);
        for (int j = 1; j < N; j++)
        {
            Line(c, (i, w) => _ex[i + w, j], edge[0, j], edge[N, j], i => rhs(i, j));
            for (int i = 1; i < N; i++)
            {
                v[i, j] = _sol[i];
            }
        }
        return v;
    }

    /// <summary>Solves $(I - c A_y) v = r$ along every interior line $i$, with the values of <paramref name="edge"/> on the boundary.</summary>
    public double[,] SweepY(double c, double[,] edge, Func<int, int, double> rhs)
    {
        var v = Grid((i, j) => Edge(i, j) ? edge[i, j] : 0);
        for (int i = 1; i < N; i++)
        {
            Line(c, (j, w) => _ey[i, j + w], edge[i, 0], edge[i, N], j => rhs(i, j));
            for (int j = 1; j < N; j++)
            {
                v[i, j] = _sol[j];
            }
        }
        return v;
    }

    /// <summary>Thomas algorithm for one line; <paramref name="weight"/>(m, -1) is the weight to the left of node m, (m, 0) to the right.</summary>
    private void Line(double c, Func<int, int, double> weight, double first, double last, Func<int, double> rhs)
    {
        (_sub[0], _diag[0], _sup[0], _rhs[0]) = (0, 1, 0, first);
        (_sub[N], _diag[N], _sup[N], _rhs[N]) = (0, 1, 0, last);
        for (int m = 1; m < N; m++)
        {
            double l = weight(m, -1), r = weight(m, 0);
            (_sub[m], _diag[m], _sup[m], _rhs[m]) = (-c * l, 1 + c * (l + r), -c * r, rhs(m));
        }
        for (int m = 1; m <= N; m++)
        {
            double factor = _sub[m] / _diag[m - 1];
            _diag[m] -= factor * _sup[m - 1];
            _rhs[m] -= factor * _rhs[m - 1];
        }
        _sol[N] = _rhs[N] / _diag[N];
        for (int m = N - 1; m >= 0; m--)
        {
            _sol[m] = (_rhs[m] - _sup[m] * _sol[m + 1]) / _diag[m];
        }
    }

    public PlaneGridSolution Frame(double[,] v) =>
        new(_xs, _ys, [.. Enumerable.Range(0, N + 1).Select(j => Enumerable.Range(0, N + 1).Select(i => v[i, j]).ToImmutableArray())]);

    public PlaneEvolution Result(List<PlaneGridSolution> frames) =>
        new([.. Enumerable.Range(0, Steps + 1).Select(k => (Dt * k).ToDouble())], [.. frames]);
}
