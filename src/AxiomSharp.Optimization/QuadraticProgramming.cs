using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.LinearAlgebra;
using static AxiomSharp.Optimization.OptimizationHelpers;

namespace AxiomSharp.Optimization;

/// <summary>
/// Convex quadratic programs in exact rational arithmetic: minimise $\tfrac12x^{\top}Qx+c^{\top}x$ subject to $Ax\le b$ and $Ex=d$.
/// </summary>
/// <remarks>
/// For positive semidefinite $Q$ a point is a minimum exactly if there are multipliers $\lambda\ge0$ and $\mu$ with
/// $Qx+c+A^{\top}\lambda+E^{\top}\mu=0$ and $\lambda_i(b-Ax)_i=0$. These conditions form a linear complementarity problem, which Lemke's pivoting method
/// solves in finitely many exact steps; the lexicographic ratio test excludes cycles. The number of pivots can grow exponentially with the size in the worst case.
/// </remarks>
public static partial class QuadraticProgramming
{
    /// <summary>The result of a quadratic program.</summary>
    /// <param name="Status">"Optimal", "Infeasible" (no point satisfies the constraints) or "Unbounded".</param>
    /// <param name="Solution">A minimum point, which is unique for positive definite $Q$; the zero vector without an optimum.</param>
    /// <param name="ObjectiveValue">The minimal value, 0 without an optimum.</param>
    /// <param name="Multipliers">The multipliers $\lambda\ge0$ of $Ax\le b$: the minimal value changes by $-\lambda_i$ per unit of $b_i$ where it is differentiable.</param>
    /// <param name="EqualityMultipliers">The multipliers $\mu$ of $Ex=d$.</param>
    /// <param name="Iterations">The number of pivots.</param>
    public sealed partial record QPResult(
        ProgramStatus Status, Vector Solution, Rational ObjectiveValue, IReadOnlyList<Rational> Multipliers, IReadOnlyList<Rational> EqualityMultipliers, int Iterations)
    {
        /// <summary>Whether a minimum exists.</summary>
        public bool Optimal => Status == ProgramStatus.Optimal;

        /// <summary>The solution as exact numbers.</summary>
        public Rational[] Point => ToArray(Solution, null);
    }

    /// <summary>Minimises $\tfrac12x^{\top}Qx+c^{\top}x$ subject to $Ax\le b$ and $Ex=d$; the unknowns may be negative.</summary>
    /// <param name="Q">A positive semidefinite matrix; only its symmetric part counts.</param>
    /// <param name="c">The linear part of the objective.</param>
    /// <param name="A">The matrix of the inequalities, or <c>null</c>.</param>
    /// <param name="b">The right-hand sides of the inequalities, or <c>null</c>.</param>
    /// <param name="E">The matrix of the equations, or <c>null</c>.</param>
    /// <param name="d">The right-hand sides of the equations, or <c>null</c>.</param>
    /// <exception cref="ArgumentException">The sizes do not match, or $Q$ is not positive semidefinite, so that the problem is not convex.</exception>
    public static QPResult Minimize(Matrix Q, Vector c, Matrix? A = null, Vector? b = null, Matrix? E = null, Vector? d = null) =>
        Minimize(Read(Q, c, A, b, E, d));

    private static Program Read(Matrix Q, Vector c, Matrix? A, Vector? b, Matrix? E, Vector? d)
    {
        ArgumentNullException.ThrowIfNull(Q);
        ArgumentNullException.ThrowIfNull(c);
        var cost = ToArray(c, null);
        int n = cost.Length;
        return Checked(ToArray(Q, null), cost, Rows(A, n), Side(b), Rows(E, n), Side(d), Rational.Zero);

        static Rational[,] Rows(Matrix? m, int n) => m is null ? new Rational[0, n] : ToArray(m, null);
        static Rational[] Side(Vector? v) => v is null ? [] : ToArray(v, null);
    }

    /// <summary>Minimises a convex quadratic polynomial subject to linear constraints, all given as expressions.</summary>
    /// <param name="objective">A polynomial of degree at most 2 in the variables.</param>
    /// <param name="constraints">Constraints with linear functions: $g(x)\le0$ or $h(x)=0$.</param>
    /// <param name="variables">The unknowns, in the order of the solution.</param>
    /// <exception cref="ArgumentException">The objective is not a convex quadratic polynomial, or a constraint is not linear.</exception>
    public static QPResult Minimize(Expression objective, IReadOnlyList<ConstrainedOptimization.Constraint> constraints, Expression[] variables) =>
        Minimize(Read(objective, constraints, variables));

    private static Program Read(Expression objective, IReadOnlyList<ConstrainedOptimization.Constraint> constraints, Expression[] variables)
    {
        ArgumentNullException.ThrowIfNull(objective);
        ArgumentNullException.ThrowIfNull(constraints);
        ArgumentNullException.ThrowIfNull(variables);
        int n = variables.Length;
        VariableExpression[] unknowns = [.. variables.Select(v => v as VariableExpression
            ?? throw new ArgumentException("The unknowns must be plain variables.", nameof(variables)))];
        if (unknowns.Select(v => v.Name).Distinct().Count() < n && unknowns.Distinct().Count() == n)
        {
            // unknowns with the same name get stand-ins; the program consists of numbers and needs no mapping back
            return SymbolIsolation.Distinct([objective, .. constraints.Select(g => g.Function)], [.. unknowns],
                (x, v) => Read(x[0], [.. constraints.Select((g, i) => g with { Function = x[i + 1] })], v));
        }

        var ring = new MultivariatePolynomialRing(VariableList.Of(unknowns));
        var (q, c, constant) = Form(objective, 2, "The objective is not a polynomial of degree at most 2.");
        var split = constraints.ToLookup(g => g.Type, g => Form(g.Function, 1, "The constraints must be linear."));
        var (a, b) = System([.. split[ConstrainedOptimization.ConstraintType.Inequality]]);
        var (e, d) = System([.. split[ConstrainedOptimization.ConstraintType.Equality]]);
        return Checked(q, c, a, b, e, d, constant);

        (Rational[,] Q, Rational[] C, Rational Constant) Form(Expression f, int degree, string message)
        {
            var p = ring.FromExpression(f);
            if (p.TotalDegree > degree)
            {
                throw new ArgumentException(message);
            }

            var (quadratic, linear, rest) = (Zeros(n, n), Zeros(n), Rational.Zero);
            foreach (var (m, value) in p.Terms)
            {
                int[] at = [.. Enumerable.Range(0, n).SelectMany(i => Enumerable.Repeat(i, m[i]))];
                switch (at.Length)
                {
                    case 0: rest = value; break;
                    case 1: linear[at[0]] = value; break;
                    default:
                        quadratic[at[0], at[1]] += value;
                        quadratic[at[1], at[0]] += value;
                        break;
                }
            }

            return (quadratic, linear, rest);
        }

        (Rational[,] Rows, Rational[] Side) System((Rational[,] Q, Rational[] C, Rational Constant)[] forms)
        {
            var rows = Zeros(forms.Length, n);
            for (int i = 0; i < forms.Length; i++)
            {
                for (int j = 0; j < n; j++)
                {
                    rows[i, j] = forms[i].C[j];
                }
            }

            return (rows, [.. forms.Select(f => -f.Constant)]);
        }
    }

    // minimise x'Qx/2 + c'x + Constant subject to Ax <= b and Ex = d, with symmetric Q
    private sealed record Program(Rational[,] Q, Rational[] C, Rational[,] A, Rational[] B, Rational[,] E, Rational[] D, Rational Constant)
    {
        public Rational Value(Rational[] x) => Dot(MatVec(Q, x), x) / 2 + Dot(C, x) + Constant;
    }

    private static Program Checked(Rational[,] q, Rational[] c, Rational[,] a, Rational[] b, Rational[,] e, Rational[] d, Rational constant)
    {
        int n = c.Length;
        if (q.GetLength(0) != n || q.GetLength(1) != n || a.GetLength(1) != n || e.GetLength(1) != n || a.GetLength(0) != b.Length || e.GetLength(0) != d.Length)
        {
            throw new ArgumentException("The sizes of the matrices and vectors do not match.");
        }

        var s = Zeros(n, n);
        for (int i = 0; i < n; i++)
        {
            for (int j = 0; j < n; j++)
            {
                s[i, j] = (q[i, j] + q[j, i]) / 2;
            }
        }

        return new(s, c, a, b, e, d, constant);
    }

    private static QPResult Minimize(Program program)
    {
        var (s, c, a, b, e, d, _) = program;
        int n = c.Length;
        if (!IsPositiveSemidefinite(s))
        {
            throw new ArgumentException("The quadratic form is not positive semidefinite, so the problem is not convex; MinimizeGlobally solves such problems.");
        }

        if (Steps.IsRecording)
        {
            Steps.AddFormula("Conditions for a minimum", @"Qx+c+A^{\top}\lambda+E^{\top}\mu=0,\quad Ax\le b,\quad Ex=d,\quad \lambda\ge0,\quad \lambda^{\top}(b-Ax)=0",
                rule: "complementary pivoting");
        }

        var (z, pivots) = Solve(s, c, a, b, e, d);
        if (z is null)
        {
            // the conditions have no solution: without an objective they only ask for a point that satisfies the constraints
            var (point, more) = Solve(Zeros(n, n), Zeros(n), a, b, e, d);
            return new QPResult(point is null ? ProgramStatus.Infeasible : ProgramStatus.Unbounded, Vector.Zero(n), Rational.Zero, Zeros(b.Length), Zeros(d.Length), pivots + more);
        }

        var x = z[..n];
        var value = program.Value(x);
        Values("Minimum point", "x", x);
        Value("Minimal value", "f(x)", value);
        return new QPResult(ProgramStatus.Optimal, ToVector(x), value, z[n..(n + b.Length)], z[(n + b.Length)..], pivots);
    }

    // x, lambda and mu from the complementarity problem w = Mz + r, w, z >= 0, w'z = 0 with x = x' - x'' and mu = mu' - mu''
    private static (Rational[]? Z, int Pivots) Solve(Rational[,] q, Rational[] c, Rational[,] a, Rational[] b, Rational[,] e, Rational[] d)
    {
        int n = c.Length, m = b.Length, k = d.Length, size = 2 * n + m + 2 * k;
        var matrix = Zeros(size, size);
        var r = Zeros(size);
        for (int half = 0; half < 2; half++)
        {
            var sign = half == 0 ? Rational.One : Rational.NegativeOne;
            for (int i = 0; i < n; i++)
            {
                int row = half * n + i;
                r[row] = sign * c[i];
                for (int j = 0; j < n; j++)
                {
                    matrix[row, j] = sign * q[i, j];
                    matrix[row, n + j] = -sign * q[i, j];
                }

                for (int j = 0; j < m; j++)
                {
                    matrix[row, 2 * n + j] = sign * a[j, i];
                    matrix[2 * n + j, row] = -sign * a[j, i];
                }

                for (int j = 0; j < k; j++)
                {
                    for (int other = 0; other < 2; other++)
                    {
                        var entry = other == 0 ? sign * e[j, i] : -sign * e[j, i];
                        matrix[row, 2 * n + m + other * k + j] = entry;
                        matrix[2 * n + m + other * k + j, row] = -entry;
                    }
                }
            }
        }

        for (int j = 0; j < m; j++)
        {
            r[2 * n + j] = b[j];
        }

        for (int j = 0; j < k; j++)
        {
            r[2 * n + m + j] = d[j];
            r[2 * n + m + k + j] = -d[j];
        }

        var (z, pivots) = Lemke(matrix, r);
        if (z is null)
        {
            return (null, pivots);
        }

        var result = Zeros(n + m + k);
        for (int i = 0; i < n; i++)
        {
            result[i] = z[i] - z[n + i];
        }

        for (int j = 0; j < m; j++)
        {
            result[n + j] = z[2 * n + j];
        }

        for (int j = 0; j < k; j++)
        {
            result[n + m + j] = z[2 * n + m + j] - z[2 * n + m + k + j];
        }

        return (result, pivots);
    }

    // Lemke's method for w - Mz - z0 (1, ..., 1) = r. The matrices here are positive semidefinite, for which a ray means that there is no solution.
    private static (Rational[]? Z, int Pivots) Lemke(Rational[,] matrix, Rational[] r)
    {
        // columns: w (0 .. n-1), z (n .. 2n-1), z0 (2n), right-hand side (2n+1); the w columns hold the inverse of the basis
        int n = r.Length, artificial = 2 * n, side = 2 * n + 1, pivots = 0;
        if (r.All(v => !v.IsNegative))
        {
            return (Zeros(n), 0);
        }

        var t = Zeros(n, side + 1);
        var basis = Enumerable.Range(0, n).ToArray();
        for (int i = 0; i < n; i++)
        {
            t[i, i] = Rational.One;
            t[i, artificial] = Rational.NegativeOne;
            t[i, side] = r[i];
            for (int j = 0; j < n; j++)
            {
                t[i, n + j] = -matrix[i, j];
            }
        }

        // the smallest side leaves; among equal ones the last row is the lexicographically smallest
        int row = 0;
        for (int i = 1; i < n; i++)
        {
            if (r[i] <= r[row])
            {
                row = i;
            }
        }

        int entering = artificial;
        while (true)
        {
            Pivot(row, entering);
            int left = basis[row];
            basis[row] = entering;
            pivots++;
            if (left == artificial)
            {
                var z = Zeros(n);
                for (int i = 0; i < n; i++)
                {
                    if (basis[i] >= n)
                    {
                        z[basis[i] - n] = t[i, side];
                    }
                }

                return (z, pivots);
            }

            entering = left < n ? left + n : left - n;
            row = -1;
            for (int i = 0; i < n; i++)
            {
                if (t[i, entering] > Rational.Zero && (row < 0 || Before(i, row)))
                {
                    row = i;
                }
            }

            if (row < 0)
            {
                return (null, pivots);
            }
        }

        bool Before(int i, int j)
        {
            var (p, q) = (t[i, entering], t[j, entering]);
            int order = (t[i, side] / p).CompareTo(t[j, side] / q);
            if (order == 0 && (basis[i] == artificial || basis[j] == artificial))
            {
                return basis[i] == artificial;
            }

            for (int k = 0; order == 0 && k < n; k++)
            {
                order = (t[i, k] / p).CompareTo(t[j, k] / q);
            }

            return order < 0;
        }

        void Pivot(int at, int column)
        {
            var p = t[at, column];
            for (int j = 0; j <= side; j++)
            {
                t[at, j] /= p;
            }

            for (int i = 0; i < n; i++)
            {
                var f = t[i, column];
                if (i == at || f.IsZero)
                {
                    continue;
                }

                for (int j = 0; j <= side; j++)
                {
                    if (!t[at, j].IsZero)
                    {
                        t[i, j] -= f * t[at, j];
                    }
                }
            }
        }
    }

    // symmetric elimination: no negative pivot, and a zero pivot only with a zero row
    private static bool IsPositiveSemidefinite(Rational[,] symmetric)
    {
        var s = (Rational[,])symmetric.Clone();
        int n = s.GetLength(0);
        for (int k = 0; k < n; k++)
        {
            if (s[k, k].IsNegative)
            {
                return false;
            }

            for (int i = k + 1; i < n; i++)
            {
                if (s[k, k].IsZero)
                {
                    if (!s[i, k].IsZero)
                    {
                        return false;
                    }

                    continue;
                }

                var f = s[i, k] / s[k, k];
                for (int j = k + 1; j < n; j++)
                {
                    s[i, j] -= f * s[k, j];
                }
            }
        }

        return true;
    }
}
