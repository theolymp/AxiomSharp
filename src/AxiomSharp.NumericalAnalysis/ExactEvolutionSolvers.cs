using System.Collections.Immutable;
using System.Runtime.CompilerServices;
using AxiomSharp.Calculus;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.NumericalAnalysis;

public static partial class ParabolicEquations
{
    /// <summary>
    /// The problem $u_t = a u_{xx} + b u_x + c u + f$ with the difference scheme of the <c>double</c> overload (four backward Euler
    /// quarter steps, then Crank–Nicolson) in rational arithmetic. Every operation is rounded to <paramref name="digits"/> plus ten guard
    /// places, the returned values to <paramref name="digits"/>; the error against the differential equation is the discretisation error of the grid.
    /// </summary>
    /// <remarks>
    /// <para>Passing <c>digits</c> (for example <c>digits: 30</c>) selects this overload; a call without it returns the <c>double</c> grid.
    /// The defaults differ: 20 cells and 20 steps here, 100 and 100 in the <c>double</c> overload.</para>
    /// <para>The other parameters are those of the <c>double</c> overload. A variable <c>unknown</c> stands for $u$ in the source $f$ (nonlinear) and in $a$
    /// (diffusion $a(x, t, u)$ in flux form). Each step is then solved by Newton's method (a fixed-point iteration in
    /// $a$, only linearly convergent) until the change is below $10^{-(\text{digits}+3)}$ relative to the solution. Without rounding the digits would double with every step. With it the work is proportional to cells × steps (times the
    /// iterations) on numbers of about <paramref name="digits"/> + 10 decimals: far slower than the <c>double</c> overload, so keep grids to some hundred
    /// cells and steps.</para></remarks>
    /// <exception cref="ArithmeticException">The iteration of a nonlinear step does not converge.</exception>
    [OverloadResolutionPriority(-1)]
    public static RationalGridSolution Solve(VariableExpression x, VariableExpression t, Rational from, Rational to, Rational until, Expression initial,
        EndCondition left, EndCondition right, Expression? a = null, Expression? b = null, Expression? c = null, Expression? f = null,
        int cells = 20, int steps = 20, VariableExpression? unknown = null, int digits = RationalMath.DefaultDigits)
    {
        var grid = new ExactDifferenceGrid(x, t, from, to, until, initial, left, right, digits, a, b, c, f, cells, steps, unknown);
        var u = grid.Values(initial);

        // one θ-step from s to s + τ: (I - θτ L¹) u¹ - θτ f¹(u¹) = (I + (1-θ)τ L⁰) u⁰ + (1-θ)τ f⁰(u⁰) + τ(θ q¹ + (1-θ) q⁰)
        void Step(Rational s, Rational tau, Rational theta)
        {
            var op0 = grid.Operator(s, u);
            var op1 = grid.Operator(s + tau, u);
            var lu = op0.Apply(u);
            var f0 = grid.Source(s, u);
            Rational[] rhs = [.. u.Select((ui, i) => ui + (1 - theta) * tau * (lu[i] + op0.Load[i] + f0[i]) + theta * tau * op1.Load[i])];
            u = grid.Solve(u, v => grid.StateDependent ? grid.Operator(s + tau, v) : op1, -theta * tau, rhs, s + tau);
        }

        var dt = until / steps;
        var values = ImmutableArray.CreateBuilder<ImmutableArray<Rational>>(steps + 1);
        values.Add(grid.Rounded(u));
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

            values.Add(grid.Rounded(u));
        }

        return grid.Result(values.MoveToImmutable());
    }
}

public static partial class WaveEquations
{
    /// <summary>
    /// The <c>double</c> overload for $u_{tt} = a u_{xx} + b u_x + c u + f$ in rational arithmetic: the same three-level scheme, every operation rounded
    /// to <paramref name="digits"/> plus ten guard places and the returned values to <paramref name="digits"/>.
    /// </summary>
    /// <remarks>
    /// <para>Passing <c>digits</c> (for example <c>digits: 30</c>) selects this overload; a call without it returns the <c>double</c> grid.
    /// The defaults differ: 20 cells and 20 steps here, 100 and 100 in the <c>double</c> overload.</para>
    /// <para>The other parameters are those of the <c>double</c> overload; with <c>unknown</c> in the source each step is solved by Newton's method. The work is proportional to cells × steps (times the Newton iterations) on numbers of about <paramref name="digits"/> + 10
    /// decimals: far slower than the <c>double</c> overload, so keep grids to some hundred cells and steps.</para></remarks>
    /// <exception cref="ArgumentException">$a$ depends on <paramref name="unknown"/> or is not positive at a grid point.</exception>
    /// <exception cref="ArithmeticException">Newton's method does not converge in a step.</exception>
    [OverloadResolutionPriority(-1)]
    public static RationalGridSolution Solve(VariableExpression x, VariableExpression t, Rational from, Rational to, Rational until, Expression initial,
        Expression velocity, EndCondition left, EndCondition right, Expression? a = null, Expression? b = null, Expression? c = null,
        Expression? f = null, int cells = 20, int steps = 20, VariableExpression? unknown = null, int digits = RationalMath.DefaultDigits)
    {
        ArgumentNullException.ThrowIfNull(velocity);
        var grid = new ExactDifferenceGrid(x, t, from, to, until, initial, left, right, digits, a, b, c, f, cells, steps, unknown);
        if (grid.StateDependent)
        {
            throw new ArgumentException("The coefficient a may depend on u only in the heat equation.", nameof(a));
        }

        var dt = until / steps;
        var t2 = dt * dt;
        var (quarter, half) = (new Rational(1, 4), new Rational(1, 2));
        var previous = grid.Values(initial);
        var v = grid.Values(velocity);
        var opPrev = grid.Operator(Rational.Zero);
        var l0 = opPrev.Apply(previous);
        var n0 = grid.Source(Rational.Zero, previous);
        Rational[] current = [.. previous.Select((p, i) => grid.Round(p + dt * v[i] + t2 / 2 * (l0[i] + opPrev.Load[i] + n0[i])))];
        grid.ImposeDirichlet(current, dt);
        var rows = ImmutableArray.CreateBuilder<ImmutableArray<Rational>>(steps + 1);
        rows.Add(grid.Rounded(previous));
        rows.Add(grid.Rounded(current));
        var opCur = grid.Operator(dt);
        for (int k = 1; k < steps; k++)
        {
            var opNext = grid.Operator(dt * (k + 1));
            var (lp, lc) = (opPrev.Apply(previous), opCur.Apply(current));
            var (np, nc) = (grid.Source(dt * (k - 1), previous), grid.Source(dt * k, current));
            Rational[] rhs = [.. current.Select((ui, i) => 2 * ui - previous[i]
                + t2 * (half * (lc[i] + opCur.Load[i] + nc[i]) + quarter * (lp[i] + opPrev.Load[i] + np[i]) + quarter * opNext.Load[i]))];
            var next = grid.Solve(current, _ => opNext, -t2 / 4, rhs, dt * (k + 1));
            (previous, current, opPrev, opCur) = (current, next, opCur, opNext);
            rows.Add(grid.Rounded(current));
        }

        return grid.Result(rows.MoveToImmutable());
    }
}

// the rational twin of FiniteDifferenceGrid
internal sealed class ExactDifferenceGrid
{
    private readonly Rational[] _nodes, _midpoints;
    private readonly Rational _h, _until, _tolerance;
    private readonly int _digits, _work, _steps;
    private readonly EndCondition _left, _right;
    private readonly CompiledExpression _a, _b, _c, _f, _gl, _gr;
    private readonly CompiledExpression? _fu;
    private readonly EvaluationContext _context;
    private readonly string _x;
    private readonly bool _unknown;

    public ExactDifferenceGrid(VariableExpression x, VariableExpression t, Rational from, Rational to, Rational until, Expression initial,
        EndCondition left, EndCondition right, int digits, Expression? a, Expression? b, Expression? c, Expression? f, int cells, int steps,
        VariableExpression? unknown)
    {
        ArgumentNullException.ThrowIfNull(x);
        ArgumentNullException.ThrowIfNull(t);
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

        (_x, _until, _steps, _left, _right, _digits, _work) = (x.Name, until, steps, left, right, digits, digits + 10);
        _tolerance = Rational.Pow(new Rational(1, 10), digits + 3);
        _context = EvaluationContext.Empty.WithDigits(_work);
        _h = (to - from) / cells;
        _nodes = [.. Enumerable.Range(0, cells + 1).Select(i => from + _h * i)];
        _midpoints = [.. _nodes.Zip(_nodes.Skip(1), (l, r) => (l + r) / 2)];

        bool nonlinear = unknown is not null && f is not null && f.GetVariables().Contains(unknown.Name);
        StateDependent = unknown is not null && a is not null && a.GetVariables().Contains(unknown.Name);
        string[] variables = unknown is null ? [x.Name, t.Name] : [x.Name, t.Name, unknown.Name];
        CompiledExpression Field(Expression? e, Rational fallback) => (e ?? Expression.Constant(fallback)).Compile(_context, variables);
        (_a, _b, _c, _f) = (Field(a, 1), Field(b, 0), Field(c, 0), Field(f, 0));
        _fu = nonlinear ? DifferentialCalculus.Differentiate(f!, unknown!).Compile(_context, variables) : null;
        IsNonlinear = nonlinear;
        _unknown = unknown is not null;
        (_gl, _gr) = (left.Value.Compile(_context, t.Name), right.Value.Compile(_context, t.Name));
    }

    public bool StateDependent { get; }

    private bool IsNonlinear { get; }

    public Rational Round(Rational v) => RationalMath.Round(v, _work);

    public ImmutableArray<Rational> Rounded(Rational[] u) => [.. u.Select(v => RationalMath.Round(v, _digits))];

    public Rational[] Values(Expression e)
    {
        var compiled = e.Compile(_context, _x);
        return [.. _nodes.Select(xi => Round(compiled.Invoke(xi)))];
    }

    private Rational At(CompiledExpression e, Rational xi, Rational s, Rational u) => _unknown ? e.Invoke(xi, s, u) : e.Invoke(xi, s);

    // f(x, t) goes into the load of the operator; f(x, t, u) is this source
    public Rational[] Source(Rational s, Rational[] v) =>
        IsNonlinear ? [.. v.Select((vi, i) => Round(At(_f, _nodes[i], s, vi)))] : [.. v.Select(_ => Rational.Zero)];

    public sealed record Op(Rational[] Lo, Rational[] Di, Rational[] Up, Rational[] Load)
    {
        public Rational[] Apply(Rational[] u)
        {
            int n = u.Length - 1;
            return [.. u.Select((ui, i) => Di[i] * ui + (i > 0 ? Lo[i] * u[i - 1] : Rational.Zero) + (i < n ? Up[i] * u[i + 1] : Rational.Zero))];
        }
    }

    public Op Operator(Rational s, Rational[]? state = null)
    {
        int n = _nodes.Length - 1;
        var (lo, di, up, load) = (new Rational[n + 1], new Rational[n + 1], new Rational[n + 1], new Rational[n + 1]);
        var (h2, twoH) = (_h * _h, 2 * _h);
        Rational[]? am = null;
        if (StateDependent)
        {
            var u = state ?? throw new InvalidOperationException("The operator needs the state.");
            am = [.. _midpoints.Select((m, i) => Positive(At(_a, m, s, Round((u[i] + u[i + 1]) / 2)), m))];
        }

        for (int i = 0; i <= n; i++)
        {
            var xi = _nodes[i];
            Rational west, east;
            if (am is not null)
            {
                (west, east) = (am[Math.Max(i - 1, 0)] / h2, am[Math.Min(i, n - 1)] / h2);
            }
            else
            {
                west = east = Positive(At(_a, xi, s, Rational.Zero), xi) / h2;
            }

            var slope = At(_b, xi, s, Rational.Zero) / twoH;
            (lo[i], di[i], up[i]) = (west - slope, At(_c, xi, s, Rational.Zero) - (west + east), east + slope);
            load[i] = IsNonlinear ? Rational.Zero : At(_f, xi, s, Rational.Zero);
        }

        // Neumann ends by mirror nodes
        if (_left.Kind == BoundaryCondition.Neumann) { load[0] -= twoH * _gl.Invoke(s) * lo[0]; up[0] += lo[0]; }
        if (_right.Kind == BoundaryCondition.Neumann) { load[n] += twoH * _gr.Invoke(s) * up[n]; lo[n] += up[n]; }
        lo[0] = Rational.Zero;
        up[n] = Rational.Zero;
        return new Op(lo, di, up, load);
    }

    private static Rational Positive(Rational a, Rational x) => a > Rational.Zero
        ? a
        : throw new ArgumentException($"The coefficient of u_xx must be positive; it is {a} at x = {x}.", nameof(a));

    // solves v + scale·(L(v) v + f(v)) = rhs, one solve for a linear problem and Newton's method otherwise
    public Rational[] Solve(Rational[] start, Func<Rational[], Op> operatorAt, Rational scale, Rational[] rhs, Rational s)
    {
        if (!IsNonlinear && !StateDependent)
        {
            return SolveLinear(operatorAt(start), scale, rhs, s);
        }

        var v = start;
        for (int iteration = 0; iteration < 60 + 4 * _digits; iteration++)
        {
            var op = operatorAt(v);
            var fv = Source(s, v);
            Rational[] fu = [.. v.Select((vi, i) => IsNonlinear ? Round(At(_fu!, _nodes[i], s, vi)) : Rational.Zero)];
            var next = SolveLinear(op with { Di = [.. op.Di.Select((d, i) => d + fu[i])] }, scale,
                [.. rhs.Select((ri, i) => ri - scale * (fv[i] - fu[i] * v[i]))], s);
            var (change, size) = (Rational.Zero, Rational.Zero);
            for (int i = 0; i < v.Length; i++)
            {
                change = Rational.Max(change, Rational.Abs(next[i] - v[i]));
                size = Rational.Max(size, Rational.Abs(next[i]));
            }

            v = next;
            if (change <= _tolerance * (1 + size))
            {
                return v;
            }

            if (size > 1_000_000_000_000_000_000)
            {
                break;
            }
        }

        throw new ArithmeticException($"The iteration does not converge in the step to t = {s}; take more steps.");
    }

    // (I + scale·L) u = rhs with the Dirichlet values at time s, by the Thomas algorithm
    private Rational[] SolveLinear(Op op, Rational scale, Rational[] rhs, Rational s)
    {
        int n = rhs.Length - 1;
        var rows = new (Rational Sub, Rational Diag, Rational Sup, Rational Rhs)[n + 1];
        for (int i = 0; i <= n; i++)
        {
            rows[i] = (scale * op.Lo[i], 1 + scale * op.Di[i], scale * op.Up[i], rhs[i]);
        }

        if (_left.Kind == BoundaryCondition.Dirichlet)
        {
            rows[0] = (0, 1, 0, _gl.Invoke(s));
        }

        if (_right.Kind == BoundaryCondition.Dirichlet)
        {
            rows[n] = (0, 1, 0, _gr.Invoke(s));
        }

        for (int i = 1; i <= n; i++)
        {
            var m = rows[i].Sub / rows[i - 1].Diag;
            rows[i].Diag = Round(rows[i].Diag - m * rows[i - 1].Sup);
            rows[i].Rhs = Round(rows[i].Rhs - m * rows[i - 1].Rhs);
        }

        var u = new Rational[n + 1];
        u[n] = Round(rows[n].Rhs / rows[n].Diag);
        for (int i = n - 1; i >= 0; i--)
        {
            u[i] = Round((rows[i].Rhs - rows[i].Sup * u[i + 1]) / rows[i].Diag);
        }

        return u;
    }

    public void ImposeDirichlet(Rational[] u, Rational s)
    {
        if (_left.Kind == BoundaryCondition.Dirichlet)
        {
            u[0] = _gl.Invoke(s);
        }

        if (_right.Kind == BoundaryCondition.Dirichlet)
        {
            u[^1] = _gr.Invoke(s);
        }
    }

    public RationalGridSolution Result(ImmutableArray<ImmutableArray<Rational>> rows)
    {
        var dt = _until / _steps;
        return new RationalGridSolution([.. _nodes], [.. Enumerable.Range(0, _steps + 1).Select(k => dt * k)], rows);
    }
}
