using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.LinearAlgebra;
using static AxiomSharp.Optimization.OptimizationHelpers;

namespace AxiomSharp.Optimization;

public static partial class QuadraticProgramming
{
    /// <summary>
    /// The global minimum of $\tfrac12x^{\top}Qx+c^{\top}x$ subject to $Ax\le b$ and $Ex=d$ for any $Q$, with a proof by exhaustive search. The set of feasible points must be
    /// bounded unless $Q$ is positive semidefinite.
    /// </summary>
    /// <remarks>
    /// A minimum satisfies $Qx+c+A^{\top}\lambda+E^{\top}\mu=0$ with $\lambda\ge0$ and $\lambda_i(b-Ax)_i=0$, and at every such point the objective is the linear function
    /// $\tfrac12(c^{\top}x-b^{\top}\lambda-d^{\top}\mu)$. Branch and bound decides for one inequality after the other whether $\lambda_i=0$ or $(b-Ax)_i=0$; exact linear programs, strengthened by linear
    /// bounds for the products $x_ix_j$, give the lower bounds. The problem is NP-hard: the time can double with every inequality.
    /// </remarks>
    /// <param name="Q">Any square matrix; only its symmetric part counts.</param>
    /// <param name="c">The linear part of the objective.</param>
    /// <param name="A">The matrix of the inequalities, or <c>null</c>.</param>
    /// <param name="b">The right-hand sides of the inequalities, or <c>null</c>.</param>
    /// <param name="E">The matrix of the equations, or <c>null</c>.</param>
    /// <param name="d">The right-hand sides of the equations, or <c>null</c>.</param>
    /// <param name="cancellationToken">Stops a search that takes too long.</param>
    /// <returns>A global minimum with multipliers; there can be several. <c>Iterations</c> counts the linear programs.</returns>
    /// <exception cref="ArgumentException">The sizes do not match, or $Q$ is not positive semidefinite and the feasible set is unbounded.</exception>
    public static QPResult MinimizeGlobally(
        Matrix Q, Vector c, Matrix? A = null, Vector? b = null, Matrix? E = null, Vector? d = null, CancellationToken cancellationToken = default) =>
        MinimizeGlobally(Read(Q, c, A, b, E, d), cancellationToken);

    /// <summary>The global minimum of a quadratic polynomial, convex or not, subject to linear constraints that leave a bounded set.</summary>
    /// <param name="objective">A polynomial of degree at most 2 in the variables.</param>
    /// <param name="constraints">Constraints with linear functions: $g(x)\le0$ or $h(x)=0$.</param>
    /// <param name="variables">The unknowns, in the order of the solution.</param>
    /// <param name="cancellationToken">Stops a search that takes too long.</param>
    /// <exception cref="ArgumentException">The objective is not quadratic, a constraint is not linear, or the feasible set is unbounded and the objective not convex.</exception>
    public static QPResult MinimizeGlobally(
        Expression objective, IReadOnlyList<ConstrainedOptimization.Constraint> constraints, Expression[] variables, CancellationToken cancellationToken = default) =>
        MinimizeGlobally(Read(objective, constraints, variables), cancellationToken);

    private static QPResult MinimizeGlobally(Program program, CancellationToken cancellationToken)
    {
        if (IsPositiveSemidefinite(program.Q))
        {
            return Minimize(program);
        }

        int n = program.C.Length, m = program.B.Length, k = program.D.Length, solved = 0;
        if (Box(program, ref solved) is not { } box)
        {
            return new QPResult(ProgramStatus.Infeasible, Vector.Zero(n), Rational.Zero, Zeros(m), Zeros(k), solved);
        }

        var (lower, width) = box;

        // with x = lower + y, 0 <= y <= width
        var gradient = MatVec(program.Q, lower);
        for (int i = 0; i < n; i++)
        {
            gradient[i] += program.C[i];
        }

        var shifted = program with
        {
            C = gradient,
            B = [.. program.B.Zip(MatVec(program.A, lower), (u, v) => u - v)],
            D = [.. program.D.Zip(MatVec(program.E, lower), (u, v) => u - v)],
            Constant = program.Value(lower),
        };

        var relaxation = new Relaxation(shifted, width);
        Rational? least = null;
        Rational[]? best = null;
        var open = new PriorityQueue<sbyte[], Rational>();
        open.Enqueue(new sbyte[m], Rational.Zero);
        while (open.TryDequeue(out var decisions, out var known))
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (Excluded(known))
            {
                continue;
            }

            solved++;
            if (relaxation.Solve(decisions) is not var (bound, z) || Excluded(bound))
            {
                continue;
            }

            // any feasible point limits the minimum from above
            var y = z[..n];
            var value = shifted.Value(y);
            if (least is not { } old || value < old)
            {
                (least, best) = (value, null);
            }

            int branch = -1;
            var largest = Rational.Zero;
            for (int i = 0; i < m; i++)
            {
                var product = z[n + i] * z[n + m + i];
                if (product > largest)
                {
                    (largest, branch) = (product, i);
                }
            }

            if (branch < 0)
            {
                // the conditions hold, so the bound is the value at this point
                if (value == least)
                {
                    best = z;
                }

                continue;
            }

            foreach (var decision in (ReadOnlySpan<sbyte>)[1, -1])
            {
                var child = (sbyte[])decisions.Clone();
                child[branch] = decision;
                open.Enqueue(child, bound);
            }
        }

        var solution = Enumerable.Range(0, n).Select(i => lower[i] + best![i]).ToArray();
        Values("Minimum point", "x", solution);
        Value("Global minimum", "f(x)", least!.Value);
        return new QPResult(ProgramStatus.Optimal, ToVector(solution), least.Value, best![(n + m)..(n + 2 * m)],
            [.. Enumerable.Range(n + 2 * m, k).Select(i => best[i] - best[i + k])], solved);

        // a minimum with multipliers is still wanted when only its value is known
        bool Excluded(Rational bound) => least is { } value && (bound > value || (bound == value && best is not null));
    }

    // the smallest box around the feasible set, or null if the set is empty
    private static (Rational[] Lower, Rational[] Width)? Box(Program program, ref int solved)
    {
        // x = u - v with u, v >= 0, slacks for the inequalities
        int n = program.C.Length, m = program.B.Length, k = program.D.Length;
        var rows = Zeros(m + k, 2 * n + m);
        for (int i = 0; i < m + k; i++)
        {
            for (int j = 0; j < n; j++)
            {
                rows[i, j] = i < m ? program.A[i, j] : program.E[i - m, j];
                rows[i, n + j] = -rows[i, j];
            }

            if (i < m)
            {
                rows[i, 2 * n + i] = Rational.One;
            }
        }

        var (lower, width) = (Zeros(n), Zeros(n));
        for (int j = 0; j < n; j++)
        {
            for (int side = 0; side < 2; side++)
            {
                var cost = Zeros(2 * n + m);
                cost[j] = side == 0 ? 1 : -1;
                cost[n + j] = -cost[j];
                solved++;
                var result = LinearProgramming.SimplexCore(cost, rows, [.. program.B, .. program.D], int.MaxValue);
                if (result.Status == ProgramStatus.Infeasible)
                {
                    return null;
                }

                if (!result.Optimal)
                {
                    throw new ArgumentException("The problem is not convex and the constraints leave an unbounded set.");
                }

                if (side == 0)
                {
                    lower[j] = result.ObjectiveValue;
                }
                else
                {
                    width[j] = -result.ObjectiveValue - lower[j];
                }
            }
        }

        return (lower, width);
    }

    // The conditions for a minimum without the products lambda_i s_i = 0, as a linear program in y, s, lambda, mu', mu'' and the products y_i y_j that occur in the objective.
    // The objective of the conditions is at least y'Qy/2 + c'y with every product replaced by its linear bounds on the box.
    private sealed class Relaxation
    {
        private readonly int _n, _m;
        private readonly Rational[,] _rows;
        private readonly Rational[] _side, _cost;
        private readonly Rational _constant;

        public Relaxation(Program program, Rational[] width)
        {
            var (q, c, a, b, e, d, constant) = program;
            (_n, _m, _constant) = (c.Length, b.Length, constant);
            int n = _n, m = _m, k = d.Length, basic = n + 2 * m + 2 * k;
            var products = (from i in Enumerable.Range(0, n) from j in Enumerable.Range(i, n - i) where !q[i, j].IsZero select (i, j)).ToArray();
            int bounds = products.Sum(p => (q[p.i, p.j].IsNegative && p.i != p.j) ? 2 : 1);
            int row = m + k + n;
            _rows = Zeros(row + bounds + 1, basic + products.Length + bounds + 1);
            _side = [.. b, .. d, .. c.Select(v => -v), .. Zeros(bounds + 1)];
            _cost = Zeros(_rows.GetLength(1));
            for (int j = 0; j < n; j++)
            {
                for (int i = 0; i < m; i++)
                {
                    _rows[i, j] = _rows[m + k + j, n + m + i] = a[i, j];
                }

                for (int i = 0; i < k; i++)
                {
                    _rows[m + i, j] = _rows[m + k + j, n + 2 * m + i] = e[i, j];
                    _rows[m + k + j, n + 2 * m + k + i] = -e[i, j];
                }

                for (int i = 0; i < n; i++)
                {
                    _rows[m + k + j, i] = q[j, i];
                }

                _cost[j] = c[j] / 2;
            }

            for (int i = 0; i < m; i++)
            {
                _rows[i, n + i] = Rational.One;
                _cost[n + m + i] = -b[i] / 2;
            }

            for (int i = 0; i < k; i++)
            {
                _cost[n + 2 * m + i] = -d[i] / 2;
                _cost[n + 2 * m + k + i] = d[i] / 2;
            }

            int slack = basic + products.Length, last = row + bounds;
            for (int p = 0; p < products.Length; p++)
            {
                var (i, j) = products[p];
                if (!q[i, j].IsNegative)
                {
                    // (w_i - y_i)(w_j - y_j) >= 0
                    _rows[row, i] += width[j];
                    _rows[row, j] += width[i];
                    _rows[row, basic + p] = Rational.NegativeOne;
                    _side[row] = width[i] * width[j];
                    _rows[row++, slack++] = Rational.One;
                }
                else
                {
                    // y_i (w_j - y_j) >= 0 and the same with i and j exchanged
                    foreach (var (u, v) in i == j ? [(i, j)] : new[] { (i, j), (j, i) })
                    {
                        _rows[row, u] = -width[v];
                        _rows[row, basic + p] = Rational.One;
                        _rows[row++, slack++] = Rational.One;
                    }
                }

                _rows[last, basic + p] = i == j ? -q[i, j] / 2 : -q[i, j];
            }

            for (int j = 0; j < basic; j++)
            {
                _rows[last, j] = _cost[j] - (j < n ? c[j] : Rational.Zero);
            }

            _rows[last, slack] = Rational.NegativeOne;
        }

        // decision 1: s_i = 0, decision -1: lambda_i = 0
        public (Rational Bound, Rational[] Point)? Solve(sbyte[] decisions)
        {
            var rows = (Rational[,])_rows.Clone();
            for (int i = 0; i < _m; i++)
            {
                if (decisions[i] != 0)
                {
                    int column = decisions[i] > 0 ? _n + i : _n + _m + i;
                    for (int r = 0; r < _side.Length; r++)
                    {
                        rows[r, column] = Rational.Zero;
                    }
                }
            }

            // a column of zeros must not lower the objective
            var cost = (Rational[])_cost.Clone();
            for (int i = 0; i < _m; i++)
            {
                if (decisions[i] < 0)
                {
                    cost[_n + _m + i] = Rational.Zero;
                }
            }

            var result = LinearProgramming.SimplexCore(cost, rows, (Rational[])_side.Clone(), int.MaxValue);
            return result.Optimal ? (result.ObjectiveValue + _constant, result.Point) : null;
        }
    }
}
