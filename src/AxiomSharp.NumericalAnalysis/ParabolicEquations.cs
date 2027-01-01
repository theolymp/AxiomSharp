using System.Collections.Immutable;
using AxiomSharp.Calculus;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.NumericalAnalysis;

/// <summary>
/// Values $u(x_i, t_k)$ of a finite-difference solution on an equidistant grid.
/// </summary>
/// <param name="X">The nodes $x_0 = a, \dots, x_N = b$.</param>
/// <param name="T">The times $t_0 = 0, \dots, t_K$.</param>
/// <param name="Values">Row $k$ holds $u(x_i, t_k)$ for all $i$.</param>
public sealed partial record GridSolution(ImmutableArray<double> X, ImmutableArray<double> T, ImmutableArray<ImmutableArray<double>> Values)
{
    /// <summary>$u(x, t)$ by linear interpolation in $x$ and $t$ between the grid values.</summary>
    /// <exception cref="ArgumentOutOfRangeException">$(x, t)$ lies outside the grid.</exception>
    public double At(double x, double t)
    {
        var (i, s) = Cell(X, x, nameof(x));
        var (k, r) = Cell(T, t, nameof(t));
        double Row(int k) => Values[k][i] + s * (Values[k][i + 1] - Values[k][i]);
        return Row(k) + r * (Row(k + 1) - Row(k));
    }

    /// <summary>The values at the last time $t_K$.</summary>
    public ImmutableArray<double> Final => Values[^1];

    internal static (int Index, double Fraction) Cell(ImmutableArray<double> nodes, double v, string name)
    {
        if (!(v >= nodes[0] - 1e-12 && v <= nodes[^1] + 1e-12))
        {
            throw new ArgumentOutOfRangeException(name, v, "The point lies outside the grid.");
        }

        if (nodes.Length == 1)
        {
            return (0, 0);
        }

        int i = Math.Clamp((int)((v - nodes[0]) / (nodes[1] - nodes[0])), 0, nodes.Length - 2);
        return (i, (v - nodes[i]) / (nodes[i + 1] - nodes[i]));
    }
}

/// <summary>
/// Finite differences for parabolic equations $u_t = a\,u_{xx} + b\,u_x + c\,u + f$ whose coefficients may depend on $x$ and $t$.
/// </summary>
/// <remarks>
/// <para>The method of lines replaces $u_{xx}$ and $u_x$ by central differences of order 2 on $N$ cells of width $h$; the resulting system
/// $\dot u = L(t)\,u + f(t)$ is stepped with the Crank-Nicolson rule
/// $\left(I - \tfrac{\tau}{2} L^{k+1}\right) u^{k+1} = \left(I + \tfrac{\tau}{2} L^{k}\right) u^k + \tfrac{\tau}{2}\left(f^k + f^{k+1}\right)$,
/// which is implicit (a tridiagonal system per step, solved by elimination in $O(N)$) and of order 2 in time. For $a \gt 0$ it is stable for every step size,
/// unlike the explicit rule, which needs $\tau \le h^2 / (2a)$. The first step is replaced by four backward Euler steps of a quarter step each: they damp the
/// high frequencies of a non-smooth initial value, which the Crank-Nicolson rule alone keeps as oscillations.</para>
/// <para>A Neumann end $u_x = g$ uses a mirror node outside the interval, $u_{-1} = u_1 - 2h\,g$, so the condition is of order 2 as well.</para>
/// </remarks>
public static partial class ParabolicEquations
{
    /// <summary>Solves $u_t = a\,u_{xx} + b\,u_x + c\,u + f$ on $[\text{from}, \text{to}] \times [0, \text{until}]$ with $u(x, 0)$ given.</summary>
    /// <param name="x">The space variable.</param>
    /// <param name="t">The time variable.</param>
    /// <param name="from">The left end $a$.</param>
    /// <param name="to">The right end $b \gt a$.</param>
    /// <param name="until">The last time $T \gt 0$.</param>
    /// <param name="initial">$u(x, 0)$.</param>
    /// <param name="left">The condition at $x = a$; its value may depend on $t$.</param>
    /// <param name="right">The condition at $x = b$; its value may depend on $t$.</param>
    /// <param name="a">The diffusion coefficient (default 1), positive.</param>
    /// <param name="b">The coefficient of $u_x$ (default 0).</param>
    /// <param name="c">The coefficient of $u$ (default 0).</param>
    /// <param name="f">The source term (default 0); with <paramref name="unknown"/> it may also depend on $u$.</param>
    /// <param name="cells">The number $N$ of cells in $x$.</param>
    /// <param name="steps">The number of time steps.</param>
    /// <param name="unknown">The variable that stands for $u$ in <paramref name="f"/>, for a nonlinear source such as $u(1 - u)$ or $-u^3$, and in
    /// <paramref name="a"/>: a diffusion coefficient $a(x, t, u)$ turns the term into $(a\,u_x)_x$, differenced with $a$ at the cell midpoints and
    /// iterated within each step.</param>
    /// <remarks>
    /// <para>With a source $f(x, t, u)$ each implicit step is a nonlinear system $v - \theta\tau\,(Lv + f(v)) = r$. Newton's method solves it: with
    /// $f_u$ the derivative in $u$, the next iterate solves the tridiagonal system
    /// $\left(I - \theta\tau\,(L + \operatorname{diag} f_u(v))\right)v' = r + \theta\tau\,(f(v) - f_u(v)\,v)$, started from the previous time level.</para>
    /// </remarks>
    /// <exception cref="ArgumentException">The interval is empty, or the diffusion coefficient is not positive at a grid point.</exception>
    /// <exception cref="ArithmeticException">Newton's method does not converge in a step (the solution blows up, or $\tau$ is too large).</exception>
    public static GridSolution Solve(VariableExpression x, VariableExpression t, Rational from, Rational to, Rational until, Expression initial,
        EndCondition left, EndCondition right, Expression? a = null, Expression? b = null, Expression? c = null, Expression? f = null, int cells = 100, int steps = 100,
        VariableExpression? unknown = null)
    {
        ArgumentNullException.ThrowIfNull(initial);
        ArgumentNullException.ThrowIfNull(left);
        ArgumentNullException.ThrowIfNull(right);
        ArgumentOutOfRangeException.ThrowIfLessThan(cells, 2);
        ArgumentOutOfRangeException.ThrowIfLessThan(steps, 1);
        if (to <= from)
        {
            throw new ArgumentException("The interval must not be empty.", nameof(to));
        }

        if (until <= Rational.Zero)
        {
            throw new ArgumentException("The last time must be positive.", nameof(until));
        }

        var (grid, nl) = FiniteDifferenceGrid.Create(x, t, from, to, cells, left, right, a, b, c, f, unknown);
        var u = grid.Values(initial);
        var rows = ImmutableArray.CreateBuilder<ImmutableArray<double>>(steps + 1);
        rows.Add([.. u]);

        // one θ-step from s to s + τ: (I - θτ L¹) u¹ = (I + (1-θ)τ L⁰) u⁰ + τ(θ f¹ + (1-θ) f⁰)
        void Step(Rational s, Rational tau, double theta)
        {
            double td = tau.ToDouble();
            var op0 = grid.Operator(s, u);
            var op1 = grid.Operator(s + tau, u);
            var lu = op0.Apply(u);
            var rhs = new double[u.Length];
            for (int i = 0; i < u.Length; i++)
            {
                rhs[i] = u[i] + (1 - theta) * td * (lu[i] + op0.Source[i]) + theta * td * op1.Source[i];
            }

            if (nl is null && !grid.StateDependent)
            {
                grid.SolveInto(u, op1, -theta * td, 1, rhs, s + tau);
                return;
            }
            if (nl is not null)
            {
                var f0 = nl.Value(s, u);
                for (int i = 0; i < u.Length; i++)
                {
                    rhs[i] += (1 - theta) * td * f0[i];
                }
            }
            grid.SolveNewton(u, v => grid.StateDependent ? grid.Operator(s + tau, v) : op1, -theta * td, rhs, s + tau, nl);
        }

        var dt = until / steps;
        var times = ImmutableArray.CreateBuilder<double>(steps + 1);
        times.Add(0);
        for (int k = 0; k < steps; k++)
        {
            var s = dt * k;
            if (k == 0)
            {
                for (int j = 0; j < 4; j++)
                {
                    Step(dt / 4 * j, dt / 4, 1);
                }
            }
            else
            {
                Step(s, dt, 0.5);
            }

            rows.Add([.. u]);
            times.Add((s + dt).ToDouble());
        }
        return grid.Result(times.MoveToImmutable(), rows.MoveToImmutable());
    }
}

/// <summary>
/// Finite differences for wave equations $u_{tt} = a\,u_{xx} + b\,u_x + c\,u + f$ whose coefficients may depend on $x$ and $t$.
/// </summary>
/// <remarks>
/// <para>Central differences in $x$ as for <see cref="ParabolicEquations"/> give $\ddot u = L(t)\,u + f(t)$. The step averages the right side over three
/// time levels with weights $\tfrac14, \tfrac12, \tfrac14$:
/// $u^{k+1} - 2u^k + u^{k-1} = \tau^2\left(\tfrac14 (Lu + f)^{k+1} + \tfrac12 (Lu + f)^{k} + \tfrac14 (Lu + f)^{k-1}\right)$.
/// For constant coefficients this rule keeps a discrete energy, so it is stable for every $\tau$ and does not damp the waves (the explicit rule with
/// the weights $0, 1, 0$ needs $\tau \le h / \sqrt a$). It is of order 2 in $h$ and $\tau$; each step solves one tridiagonal system. The first level comes
/// from the Taylor polynomial $u^1 = u^0 + \tau\,v + \tfrac{\tau^2}{2}\left(L u^0 + f\right)$ with the initial velocity $v$.</para>
/// </remarks>
public static partial class WaveEquations
{
    /// <summary>Solves $u_{tt} = a\,u_{xx} + b\,u_x + c\,u + f$ on $[\text{from}, \text{to}] \times [0, \text{until}]$ with $u(x, 0)$ and $u_t(x, 0)$ given.</summary>
    /// <param name="x">The space variable.</param>
    /// <param name="t">The time variable.</param>
    /// <param name="from">The left end.</param>
    /// <param name="to">The right end.</param>
    /// <param name="until">The last time $T \gt 0$.</param>
    /// <param name="initial">$u(x, 0)$.</param>
    /// <param name="velocity">$u_t(x, 0)$.</param>
    /// <param name="left">The condition at the left end; its value may depend on $t$.</param>
    /// <param name="right">The condition at the right end; its value may depend on $t$.</param>
    /// <param name="a">The squared wave speed (default 1), positive.</param>
    /// <param name="b">The coefficient of $u_x$ (default 0).</param>
    /// <param name="c">The coefficient of $u$ (default 0).</param>
    /// <param name="f">The source term (default 0); with <paramref name="unknown"/> it may also depend on $u$.</param>
    /// <param name="cells">The number of cells in $x$.</param>
    /// <param name="steps">The number of time steps.</param>
    /// <param name="unknown">The variable that stands for $u$ in <paramref name="f"/>, for a nonlinear source such as $-\sin u$ or $-u^3$; each step then
    /// solves $v - \tfrac{\tau^2}{4}(Lv + f(v)) = r$ by Newton's method, as for <see cref="ParabolicEquations"/>.</param>
    /// <exception cref="ArgumentException">The interval is empty, or $a$ is not positive at a grid point.</exception>
    /// <exception cref="ArithmeticException">Newton's method does not converge in a step.</exception>
    public static GridSolution Solve(VariableExpression x, VariableExpression t, Rational from, Rational to, Rational until, Expression initial, Expression velocity,
        EndCondition left, EndCondition right, Expression? a = null, Expression? b = null, Expression? c = null, Expression? f = null, int cells = 100, int steps = 100,
        VariableExpression? unknown = null)
    {
        ArgumentNullException.ThrowIfNull(initial);
        ArgumentNullException.ThrowIfNull(velocity);
        ArgumentNullException.ThrowIfNull(left);
        ArgumentNullException.ThrowIfNull(right);
        ArgumentOutOfRangeException.ThrowIfLessThan(cells, 2);
        ArgumentOutOfRangeException.ThrowIfLessThan(steps, 1);
        if (to <= from)
        {
            throw new ArgumentException("The interval must not be empty.", nameof(to));
        }

        if (until <= Rational.Zero)
        {
            throw new ArgumentException("The last time must be positive.", nameof(until));
        }

        var (grid, nl) = FiniteDifferenceGrid.Create(x, t, from, to, cells, left, right, a, b, c, f, unknown);
        if (grid.StateDependent)
        {
            throw new ArgumentException("The coefficient a may depend on u only in the heat equation.", nameof(a));
        }

        var dt = until / steps;
        double td = dt.ToDouble(), t2 = td * td;
        var previous = grid.Values(initial);
        var v = grid.Values(velocity);
        var op0 = grid.Operator(Rational.Zero);
        var l0 = op0.Apply(previous);
        var n0 = nl?.Value(Rational.Zero, previous) ?? new double[previous.Length];
        var current = new double[previous.Length];
        for (int i = 0; i < current.Length; i++)
        {
            current[i] = previous[i] + td * v[i] + t2 / 2 * (l0[i] + op0.Source[i] + n0[i]);
        }

        grid.ImposeDirichlet(current, dt);
        var rows = ImmutableArray.CreateBuilder<ImmutableArray<double>>(steps + 1);
        rows.Add([.. previous]);
        rows.Add([.. current]);
        var times = ImmutableArray.CreateBuilder<double>(steps + 1);
        times.Add(0);
        times.Add(td);
        var (opPrev, opCur) = (op0, grid.Operator(dt));
        for (int k = 1; k < steps; k++)
        {
            var opNext = grid.Operator(dt * (k + 1));
            var (lp, lc) = (opPrev.Apply(previous), opCur.Apply(current));
            var (np, nc) = nl is null ? (new double[current.Length], new double[current.Length]) : (nl.Value(dt * (k - 1), previous), nl.Value(dt * k, current));
            var rhs = new double[current.Length];
            for (int i = 0; i < rhs.Length; i++)
            {
                rhs[i] = 2 * current[i] - previous[i] + t2 * (0.5 * (lc[i] + opCur.Source[i] + nc[i]) + 0.25 * (lp[i] + opPrev.Source[i] + np[i]) + 0.25 * opNext.Source[i]);
            }

            var next = (double[])current.Clone();
            if (nl is null)
            {
                grid.SolveInto(next, opNext, -t2 / 4, 1, rhs, dt * (k + 1));
            }
            else
            {
                grid.SolveNewton(next, _ => opNext, -t2 / 4, rhs, dt * (k + 1), nl);
            }

            (previous, current, opPrev, opCur) = (current, next, opCur, opNext);
            rows.Add([.. current]);
            times.Add((dt * (k + 1)).ToDouble());
        }
        return grid.Result(times.MoveToImmutable(), rows.MoveToImmutable());
    }
}

// the central differences of L u = a u_xx + b u_x + c u on an equidistant grid, with Neumann ends by mirror nodes
internal sealed class FiniteDifferenceGrid
{
    private readonly Rational[] _nodes;
    private readonly double _h;
    private readonly EndCondition _left, _right;
    private readonly Func<Rational, double[]> _a, _b, _c, _f;
    private readonly Func<Rational, double> _gl, _gr;
    private readonly VariableExpression _x;
    private Func<Rational, double[], double[]>? _aU;
    private Rational[]? _midpoints;

    public FiniteDifferenceGrid(VariableExpression x, VariableExpression t, Rational from, Rational to, int cells, EndCondition left, EndCondition right,
        Expression? a, Expression? b, Expression? c, Expression? f)
    {
        var h = (to - from) / cells;
        (_x, _h, _left, _right) = (x, h.ToDouble(), left, right);
        _nodes = [.. Enumerable.Range(0, cells + 1).Select(i => from + h * i)];
        Func<Rational, double[]> Field(Expression? e, Expression fallback)
        {
            var compiled = (e ?? fallback).Compile(x, t);
            return time => [.. _nodes.Select(xi => compiled.Invoke(xi, time).ToDouble())];
        }
        Func<Rational, double> End(Expression value)
        {
            var compiled = value.Compile(t);
            return time => compiled.Invoke(time).ToDouble();
        }
        (_a, _b, _c, _f) = (Field(a, 1), Field(b, 0), Field(c, 0), Field(f, 0));
        (_gl, _gr) = (End(left.Value), End(right.Value));
    }

    /// <summary>A grid for <paramref name="f"/>; when <paramref name="f"/> contains <paramref name="unknown"/>, the source $f(x, t, u)$ and its $u$-derivative.</summary>
    public static (FiniteDifferenceGrid Grid, Nonlinear? Source) Create(VariableExpression x, VariableExpression t, Rational from, Rational to, int cells,
        EndCondition left, EndCondition right, Expression? a, Expression? b, Expression? c, Expression? f, VariableExpression? unknown)
    {
        bool nonlinear = unknown is not null && f is not null && f.GetVariables().Contains(unknown.Name);
        bool stateDependent = unknown is not null && a is not null && a.GetVariables().Contains(unknown.Name);
        var grid = new FiniteDifferenceGrid(x, t, from, to, cells, left, right, stateDependent ? null : a, b, c, nonlinear ? null : f);
        if (stateDependent)
        {
            var ca = a!.Compile(x, t, unknown!);
            grid._midpoints = [.. grid._nodes.Zip(grid._nodes.Skip(1), (l, r) => (l + r) / 2)];
            grid._aU = (s, state) => [.. grid._midpoints.Select((m, i) =>
            {
                double mean = (state[i] + state[i + 1]) / 2;
                return ca.Invoke(m, s, Rational.FromDouble(mean, 1e-14 * (1 + Math.Abs(mean)))).ToDouble();
            })];
        }
        return (grid, nonlinear ? new Nonlinear(grid._nodes, f!.Compile(x, t, unknown!), DifferentialCalculus.Differentiate(f!, unknown!).Compile(x, t, unknown!)) : null);
    }

    /// <summary>A source $f(x, t, u)$ on the grid nodes with its derivative $f_u$.</summary>
    public sealed class Nonlinear(Rational[] nodes, CompiledExpression f, CompiledExpression fu)
    {
        private double[] Eval(CompiledExpression e, Rational s, double[] v) =>
            [.. v.Select((vi, i) => e.Invoke(nodes[i], s, Rational.FromDouble(vi, 1e-14 * (1 + Math.Abs(vi)))).ToDouble())];

        public double[] Value(Rational s, double[] v) => Eval(f, s, v);

        public double[] Slope(Rational s, double[] v) => Eval(fu, s, v);
    }

    // solves v + scale·(L(v) v + f(v)) = rhs from the values in v: Newton's method in f, (I + scale·(L + diag f_u)) v' = rhs - scale·(f(v) - f_u(v) v),
    // with L taken at the last iterate when the diffusion depends on u (a fixed-point iteration in a)
    public void SolveNewton(double[] v, Func<double[], Op> operatorAt, double scale, double[] rhs, Rational s, Nonlinear? source)
    {
        for (int iteration = 0; ; iteration++)
        {
            if (iteration == 60)
            {
                throw new ArithmeticException($"The iteration does not converge in the step to t = {s.ToDouble()}; take more steps.");
            }

            var op = operatorAt(v);
            var (fv, fu) = source is null ? (new double[v.Length], new double[v.Length]) : (source.Value(s, v), source.Slope(s, v));
            var di = (double[])op.Di.Clone();
            var r = new double[v.Length];
            for (int i = 0; i < v.Length; i++)
            {
                (di[i], r[i]) = (di[i] + fu[i], rhs[i] - scale * (fv[i] - fu[i] * v[i]));
            }

            var next = new double[v.Length];
            SolveInto(next, op with { Di = di }, scale, 1, r, s);
            double change = 0, size = 0;
            for (int i = 0; i < v.Length; i++)
            {
                (change, size) = (Math.Max(change, Math.Abs(next[i] - v[i])), Math.Max(size, Math.Abs(next[i])));
            }

            if (!double.IsFinite(change))
            {
                throw new ArithmeticException($"The iteration diverges in the step to t = {s.ToDouble()}; take more steps.");
            }

            Array.Copy(next, v, v.Length);
            if (change <= 1e-12 * (1 + size))
            {
                return;
            }
        }
    }

    public double[] Values(Expression e)
    {
        var compiled = e.Compile(_x);
        return [.. _nodes.Select(xi => compiled.Invoke(xi).ToDouble())];
    }

    public sealed record Op(double[] Lo, double[] Di, double[] Up, double[] Source)
    {
        public double[] Apply(double[] u)
        {
            int n = u.Length - 1;
            var r = new double[n + 1];
            for (int i = 0; i <= n; i++)
            {
                r[i] = Di[i] * u[i] + (i > 0 ? Lo[i] * u[i - 1] : 0) + (i < n ? Up[i] * u[i + 1] : 0);
            }

            return r;
        }
    }

    /// <summary>Whether the diffusion coefficient depends on $u$; the operator then needs the state and uses fluxes at the cell midpoints.</summary>
    public bool StateDependent => _aU is not null;

    public Op Operator(Rational s, double[]? state = null)
    {
        var (bv, cv, fv) = (_b(s), _c(s), _f(s));
        int n = _nodes.Length - 1;
        var (lo, di, up) = (new double[n + 1], new double[n + 1], new double[n + 1]);
        double h2 = _h * _h;
        if (_aU is not null)
        {
            // (a u_x)_x ≈ (a_{i+1/2}(u_{i+1} - u_i) - a_{i-1/2}(u_i - u_{i-1}))/h², a at the mean of the two neighbours; the mirror nodes repeat the end flux
            var am = _aU(s, state ?? throw new InvalidOperationException("The operator needs the state."));
            for (int m = 0; m < n; m++)
            {
                if (!(am[m] > 0))
                {
                    throw new ArgumentException($"The diffusion coefficient must be positive; it is {am[m]} at x = {_midpoints![m].ToDouble()}.", "a");
                }
            }

            for (int i = 0; i <= n; i++)
            {
                double left = am[Math.Max(i - 1, 0)] / h2, right = am[Math.Min(i, n - 1)] / h2;
                (lo[i], di[i], up[i]) = (left - bv[i] / (2 * _h), -(left + right) + cv[i], right + bv[i] / (2 * _h));
            }
        }
        else
        {
            var av = _a(s);
            for (int i = 0; i <= n; i++)
            {
                if (!(av[i] > 0))
                {
                    throw new ArgumentException($"The coefficient of u_xx must be positive; it is {av[i]} at x = {_nodes[i].ToDouble()}.", "a");
                }

                lo[i] = av[i] / h2 - bv[i] / (2 * _h);
                di[i] = -2 * av[i] / h2 + cv[i];
                up[i] = av[i] / h2 + bv[i] / (2 * _h);
            }
        }
        if (_left.Kind == BoundaryCondition.Neumann) { fv[0] -= 2 * _h * _gl(s) * lo[0]; up[0] += lo[0]; }
        if (_right.Kind == BoundaryCondition.Neumann) { fv[n] += 2 * _h * _gr(s) * up[n]; lo[n] += up[n]; }
        lo[0] = 0;
        up[n] = 0;
        return new Op(lo, di, up, fv);
    }

    // solves (identity·I + scale·L) u = rhs with the Dirichlet values at time s, by elimination for tridiagonal systems (Thomas)
    public void SolveInto(double[] u, Op op, double scale, double identity, double[] rhs, Rational s)
    {
        int n = u.Length - 1;
        var (sub, diag, sup) = (new double[n + 1], new double[n + 1], new double[n + 1]);
        for (int i = 0; i <= n; i++)
        {
            (sub[i], diag[i], sup[i]) = (scale * op.Lo[i], identity + scale * op.Di[i], scale * op.Up[i]);
        }

        if (_left.Kind == BoundaryCondition.Dirichlet)
        {
            (sub[0], diag[0], sup[0], rhs[0]) = (0, 1, 0, _gl(s));
        }

        if (_right.Kind == BoundaryCondition.Dirichlet)
        {
            (sub[n], diag[n], sup[n], rhs[n]) = (0, 1, 0, _gr(s));
        }

        for (int i = 1; i <= n; i++)
        {
            double m = sub[i] / diag[i - 1];
            diag[i] -= m * sup[i - 1];
            rhs[i] -= m * rhs[i - 1];
        }
        u[n] = rhs[n] / diag[n];
        for (int i = n - 1; i >= 0; i--)
        {
            u[i] = (rhs[i] - sup[i] * u[i + 1]) / diag[i];
        }
    }

    public void ImposeDirichlet(double[] u, Rational s)
    {
        if (_left.Kind == BoundaryCondition.Dirichlet)
        {
            u[0] = _gl(s);
        }

        if (_right.Kind == BoundaryCondition.Dirichlet)
        {
            u[^1] = _gr(s);
        }
    }

    public GridSolution Result(ImmutableArray<double> times, ImmutableArray<ImmutableArray<double>> rows) =>
        new([.. _nodes.Select(v => v.ToDouble())], times, rows);
}
