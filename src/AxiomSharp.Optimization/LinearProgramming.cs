using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.LinearAlgebra;
using static AxiomSharp.Optimization.OptimizationHelpers;

namespace AxiomSharp.Optimization;

/// <summary>
/// Linear programming: simplex, dual simplex, revised simplex and interior-point methods in exact rational arithmetic.
/// </summary>
/// <remarks>
/// Standard form: minimise $c^{\top}x$ subject to $Ax=b$, $x\ge0$ (add slack variables for inequalities, see
/// <see cref="SolveInequalityForm"/>; maximise by negating $c$). Dual problem: maximise $b^{\top}y$ subject to $A^{\top}y\le c$. At an optimal basis $B$ the dual variables are $y=B^{-\top}c_B$ and the reduced costs
/// $r_N=c_N-N^{\top}y\ge0$. The simplex methods compute exactly (no tolerances, no round-off) and use Dantzig's rule with Bland's rule as safeguard against cycling.
/// Two-phase: Phase I minimises the sum of artificial variables to find a feasible basis (or proves infeasibility). Every pivot is reported through <see cref="Steps"/>.
/// </remarks>
public static partial class LinearProgramming
{
    /// <summary>
    /// Result of linear programming
    /// </summary>
    /// <remarks>
    /// <c>Optimal</c> is true if the optimality test (all reduced costs $\ge0$) was met; <c>Status</c> is "Optimal", "Infeasible", "Unbounded" or "Max iterations reached".
    /// For infeasible or unbounded problems <c>Solution</c> is the zero vector. <c>DualVariables</c> are the multipliers $y$ of the equality constraints (shadow prices).
    /// </remarks>
    public partial record LPResult(
        Vector Solution,
        Rational ObjectiveValue,
        Vector DualVariables,
        int Iterations,
        bool Optimal,
        ProgramStatus Status)
    {
        /// <summary>The solution as exact numbers.</summary>
        public Rational[] Point => ToArray(Solution, null);
    }

    private enum Outcome { Optimal, Unbounded, MaxIterations }

    private static LPResult Failure(int n, int m, int it, ProgramStatus status) =>
        new(Vector.Zero(n), Rational.Zero, Vector.Zero(m), it, false, status);

    private static string Var(int j, int n) => j < n ? $"x_{{{j + 1}}}" : $"a_{{{j - n + 1}}}";

    // ------------------------------------------------------------------ tableau primal simplex

    private sealed class Tableau
    {
        public Rational[,] T = null!;   // m rows, N columns + rhs
        public int[] Basis = null!;
        public int M, N;

        public void Pivot(int r, int c)
        {
            // only the columns with an entry in the pivot row change
            var p = T[r, c];
            var columns = new List<int>(N + 1);
            for (int j = 0; j <= N; j++)
            {
                if (!T[r, j].IsZero)
                {
                    T[r, j] /= p;
                    columns.Add(j);
                }
            }

            for (int i = 0; i < M; i++)
            {
                if (i == r || T[i, c].IsZero)
                {
                    continue;
                }

                var f = T[i, c];
                foreach (int j in columns)
                {
                    T[i, j] -= f * T[r, j];
                }
            }

            Basis[r] = c;
        }

        public Rational Objective(Rational[] cost)
        {
            var z = Rational.Zero;
            for (int i = 0; i < M; i++)
            {
                z += cost[Basis[i]] * T[i, N];
            }

            return z;
        }

        public Rational Reduced(Rational[] cost, int j)
        {
            var r = cost[j];
            for (int i = 0; i < M; i++)
            {
                r -= cost[Basis[i]] * T[i, j];
            }

            return r;
        }
    }

    private static Outcome RunPrimal(Tableau t, Rational[] cost, int allowed, int n, int maxIterations, ref int iteration, string phase)
    {
        int degenerate = 0;
        var reduced = new Rational[allowed];
        for (int j = 0; j < allowed; j++)
        {
            reduced[j] = t.Reduced(cost, j);
        }

        while (true)
        {
            int enter = -1;
            Rational best = Rational.Zero;
            bool bland = degenerate > t.M + 5;
            for (int j = 0; j < allowed; j++)
            {
                // zero for the basic variables
                var r = reduced[j];
                if (r >= Rational.Zero)
                {
                    continue;
                }

                if (bland) { enter = j; break; }
                if (enter < 0 || r < best) { enter = j; best = r; }
            }
            if (enter < 0)
            {
                return Outcome.Optimal;
            }

            if (iteration >= maxIterations)
            {
                return Outcome.MaxIterations;
            }

            int leave = -1;
            Rational minRatio = Rational.Zero;
            for (int i = 0; i < t.M; i++)
            {
                if (t.T[i, enter] <= Rational.Zero)
                {
                    continue;
                }

                var ratio = t.T[i, t.N] / t.T[i, enter];
                if (leave < 0 || ratio < minRatio || (ratio == minRatio && t.Basis[i] < t.Basis[leave])) { leave = i; minRatio = ratio; }
            }
            if (leave < 0)
            {
                return Outcome.Unbounded;
            }

            var leavingVar = t.Basis[leave];
            var enteringCost = reduced[enter];
            t.Pivot(leave, enter);
            for (int j = 0; j < allowed; j++)
            {
                if (!t.T[leave, j].IsZero)
                {
                    reduced[j] -= enteringCost * t.T[leave, j];
                }
            }

            iteration++;
            degenerate = minRatio.IsZero ? degenerate + 1 : 0;
            if (Steps.IsRecording)
            {
                using (Steps.Section($"Pivot {iteration} ({phase})"))
                {
                    Steps.AddFormula("Entering variable: most negative reduced cost", $"{Var(enter, n)}\\ \\text{{enters}},\\quad r = {Fmt(enteringCost)}", rule: "simplex pivot rule");
                    Steps.AddFormula("Leaving variable: minimum ratio test", $"{Var(leavingVar, n)}\\ \\text{{leaves}},\\quad \\min \\frac{{b_i}}{{d_i}} = {Fmt(minRatio)}");
                    Value("Objective value", "z", t.Objective(cost));
                }
            }
        }
    }

    private static Tableau BuildPhaseOne(Rational[,] A, Rational[] b, out int[] rowSign, int n, int m)
    {
        rowSign = new int[m];
        var t = new Tableau { M = m, N = n + m, Basis = new int[m], T = Zeros(m, n + m + 1) };
        for (int i = 0; i < m; i++)
        {
            rowSign[i] = b[i].IsNegative ? -1 : 1;
            for (int j = 0; j < n; j++)
            {
                t.T[i, j] = A[i, j] * rowSign[i];
            }

            t.T[i, n + i] = Rational.One;
            t.T[i, n + m] = b[i] * rowSign[i];
            t.Basis[i] = n + i;
        }
        return t;
    }

    /// <summary>
    /// Simplex method for linear programming
    /// Solves: minimize c^T x subject to Ax = b, x >= 0
    /// </summary>
    /// <remarks>
    /// Primal simplex with two phases: Phase I minimises the sum of artificial variables (infeasible if the minimum is positive), Phase II repeats entering column $q$ with $r_q\lt0$ (Dantzig's rule; Bland's rule after many degenerate pivots),
    /// leaving row by the ratio test $\min_{d_i\gt0}\frac{(B^{-1}b)_i}{d_i}$ with $d=B^{-1}a_q$, and a Gauss-Jordan pivot until $r\ge0$ (optimal) or no $d_i\gt0$ exists (unbounded). All arithmetic is exact.
    /// </remarks>
    public static LPResult SimplexMethod(Vector c, Matrix A, Vector b, int maxIterations = 1000) =>
        SimplexCore(ToArray(c, null), ToArray(A, null), ToArray(b, null), maxIterations);

    internal static LPResult SimplexCore(Rational[] c, Rational[,] A, Rational[] b, int maxIterations)
    {
        int m = A.GetLength(0), n = A.GetLength(1);
        var t = BuildPhaseOne(A, b, out var sign, n, m);
        var cost1 = Zeros(n + m);
        for (int i = 0; i < m; i++)
        {
            cost1[n + i] = Rational.One;
        }

        int iteration = 0;
        if (Steps.IsRecording)
        {
            Steps.Add("Phase I: minimise the sum of the artificial variables to find a feasible basis", rule: "two-phase simplex");
        }

        var o1 = RunPrimal(t, cost1, n + m, n, maxIterations, ref iteration, "Phase I");
        if (o1 == Outcome.MaxIterations)
        {
            return Failure(n, m, iteration, ProgramStatus.IterationLimit);
        }

        if (t.Objective(cost1) > Rational.Zero)
        {
            Steps.Add("The minimum of the artificial variables is positive: the constraints have no common point");
            return Failure(n, m, iteration, ProgramStatus.Infeasible);
        }
        for (int i = 0; i < m; i++)
        {
            if (t.Basis[i] < n)
            {
                continue;
            }

            for (int j = 0; j < n; j++)
            {
                if (!t.T[i, j].IsZero) { t.Pivot(i, j); break; }
            }
        }
        var cost2 = Zeros(n + m);
        for (int j = 0; j < n; j++)
        {
            cost2[j] = c[j];
        }

        if (Steps.IsRecording)
        {
            Steps.Add("Phase II: minimise the original objective from the feasible basis", rule: "two-phase simplex");
        }

        var o2 = RunPrimal(t, cost2, n, n, maxIterations, ref iteration, "Phase II");
        if (o2 == Outcome.Unbounded)
        {
            Steps.Add("No row limits the entering variable: the objective is unbounded");
            return Failure(n, m, iteration, ProgramStatus.Unbounded);
        }

        var x = Zeros(n);
        for (int i = 0; i < m; i++)
        {
            if (t.Basis[i] < n)
            {
                x[t.Basis[i]] = t.T[i, n + m];
            }
        }

        var y = new Rational[m];
        for (int i = 0; i < m; i++)
        {
            y[i] = -t.Reduced(cost2, n + i) * sign[i];
        }

        var obj = Dot(c, x);
        Value("Optimal value", @"c^{\top}x", obj);
        return new LPResult(ToVector(x), obj, ToVector(y), iteration, o2 == Outcome.Optimal, o2 == Outcome.Optimal ? ProgramStatus.Optimal : ProgramStatus.IterationLimit);
    }

    /// <summary>
    /// Maximise or minimise $c^{\top}x$ subject to $Ax\le b$, $x\ge0$.
    /// </summary>
    /// <remarks>
    /// Adds a slack variable per row and calls <see cref="SimplexMethod"/>; <c>Solution</c> contains only the original variables, <c>ObjectiveValue</c> is the value of $c^{\top}x$ (not negated for maximisation),
    /// and <c>DualVariables</c> are the shadow prices of the $\le$ constraints (non-negative for maximisation).
    /// Example: maximise $3x+5y$ s.t. $x\le4$, $2y\le12$, $3x+2y\le18$ gives $(2,6)$ with value $36$.
    /// </remarks>
    /// <param name="c">Objective coefficients.</param>
    /// <param name="A">Constraint matrix.</param>
    /// <param name="b">Right-hand sides.</param>
    /// <param name="maximize">Maximise (default) or minimise.</param>
    /// <param name="maxIterations">Pivot limit.</param>
    public static LPResult SolveInequalityForm(Vector c, Matrix A, Vector b, bool maximize = true, int maxIterations = 1000)
    {
        var cc = ToArray(c, null);
        var AA = ToArray(A, null);
        int m = AA.GetLength(0), n = AA.GetLength(1);
        var ext = Zeros(m, n + m);
        for (int i = 0; i < m; i++)
        {
            for (int j = 0; j < n; j++)
            {
                ext[i, j] = AA[i, j];
            }

            ext[i, n + i] = Rational.One;
        }
        var cost = Zeros(n + m);
        for (int j = 0; j < n; j++)
        {
            cost[j] = maximize ? -cc[j] : cc[j];
        }

        var r = SimplexCore(cost, ext, ToArray(b, null), maxIterations);
        if (!r.Optimal)
        {
            return Failure(n, m, r.Iterations, r.Status);
        }

        var xs = r.Point[..n];
        var duals = ToArray(r.DualVariables, null);
        if (maximize)
        {
            duals = Negate(duals);
        }

        return new LPResult(ToVector(xs), Dot(cc, xs), ToVector(duals), r.Iterations, true, ProgramStatus.Optimal);
    }

    // ------------------------------------------------------------------ dual simplex

    /// <summary>
    /// Dual simplex method
    /// </summary>
    /// <remarks>
    /// Starts from a basis found by Gauss-Jordan elimination of $A$. If all reduced costs are $\ge0$ (dual feasible) it removes primal infeasibility: the row with the most negative basic value leaves, the entering column minimises $\frac{r_j}{-a_{ij}}$ over $a_{ij}\lt0$
    /// (no such column: the problem is infeasible). If that basis is not dual feasible, or $A$ does not have full row rank, the primal two-phase <see cref="SimplexMethod"/> is used instead (noted in the steps).
    /// </remarks>
    public static LPResult DualSimplex(Vector c, Matrix A, Vector b, int maxIterations = 1000)
    {
        var cc = ToArray(c, null);
        var AA = ToArray(A, null);
        var bb = ToArray(b, null);
        int m = AA.GetLength(0), n = AA.GetLength(1);
        var t = new Tableau { M = m, N = n, Basis = new int[m], T = Zeros(m, n + 1) };
        for (int i = 0; i < m; i++)
        {
            for (int j = 0; j < n; j++)
            {
                t.T[i, j] = AA[i, j];
            }

            t.T[i, n] = bb[i];
        }
        var used = new HashSet<int>();
        for (int r = 0; r < m; r++)
        {
            int pr = -1, pc = -1;
            for (int j = 0; j < n && pr < 0; j++)
            {
                if (used.Contains(j))
                {
                    continue;
                }

                for (int i = r; i < m; i++)
                {
                    if (!t.T[i, j].IsZero) { pr = i; pc = j; break; }
                }
            }
            if (pr < 0)
            {
                return Fallback("A does not have full row rank");
            }

            if (pr != r)
            {
                for (int j = 0; j <= n; j++)
                {
                    (t.T[r, j], t.T[pr, j]) = (t.T[pr, j], t.T[r, j]);
                }
            }

            used.Add(pc);
            t.Pivot(r, pc);
        }
        for (int j = 0; j < n; j++)
        {
            if (t.Reduced(cc, j) < Rational.Zero)
            {
                return Fallback("the start basis is not dual feasible");
            }
        }

        int iteration = 0;
        if (Steps.IsRecording)
        {
            Steps.Add("The start basis is dual feasible: restore primal feasibility with dual pivots", rule: "dual simplex method");
        }

        while (true)
        {
            int leave = -1;
            Rational worst = Rational.Zero;
            for (int i = 0; i < m; i++)
            {
                if (t.T[i, n] < worst || (t.T[i, n] < Rational.Zero && leave < 0)) { if (t.T[i, n] < worst || leave < 0) { worst = t.T[i, n]; leave = i; } }
            }

            if (leave < 0)
            {
                break;
            }

            if (iteration >= maxIterations)
            {
                return Failure(n, m, iteration, ProgramStatus.IterationLimit);
            }

            int enter = -1;
            Rational best = Rational.Zero;
            for (int j = 0; j < n; j++)
            {
                if (t.T[leave, j] >= Rational.Zero || t.Basis.Contains(j))
                {
                    continue;
                }

                var ratio = t.Reduced(cc, j) / -t.T[leave, j];
                if (enter < 0 || ratio < best) { enter = j; best = ratio; }
            }
            if (enter < 0) { Steps.Add("The leaving row has no negative entry: the constraints are infeasible"); return Failure(n, m, iteration, ProgramStatus.Infeasible); }
            var leavingVar = t.Basis[leave];
            t.Pivot(leave, enter);
            iteration++;
            if (Steps.IsRecording)
            {
                using (Steps.Section($"Dual pivot {iteration}"))
                {
                    Steps.AddFormula("Leaving variable: most negative basic value", $"{Var(leavingVar, n)}\\ \\text{{leaves}},\\quad b = {Fmt(worst)}");
                    Steps.AddFormula("Entering variable: minimum ratio $r_j/(-a_{ij})$", $"{Var(enter, n)}\\ \\text{{enters}},\\quad \\text{{ratio}} = {Fmt(best)}");
                    Value("Objective value", "z", t.Objective(cc));
                }
            }
        }
        var x = Zeros(n);
        for (int i = 0; i < m; i++)
        {
            x[t.Basis[i]] = t.T[i, n];
        }

        var y = Duals(AA, cc, t.Basis);
        var obj = Dot(cc, x);
        Value("Optimal value", @"c^{\top}x", obj);
        return new LPResult(ToVector(x), obj, ToVector(y), iteration, true, ProgramStatus.Optimal);

        LPResult Fallback(string why)
        {
            Steps.Add($"Dual simplex not applicable ({why}): using the primal two-phase simplex");
            return SimplexCore(cc, AA, bb, maxIterations);
        }
    }

    private static Rational[] Duals(Rational[,] A, Rational[] c, int[] basis)
    {
        int m = basis.Length;
        var Bt = new Rational[m, m];
        var cB = new Rational[m];
        for (int i = 0; i < m; i++)
        {
            cB[i] = c[basis[i]];
            for (int j = 0; j < m; j++)
            {
                Bt[j, i] = A[j, basis[i]];   // transpose of B
            }
        }
        return Solve(Bt, cB) ?? Zeros(m);
    }

    // ------------------------------------------------------------------ revised simplex

    /// <summary>
    /// Revised simplex method
    /// </summary>
    /// <remarks>
    /// Keeps only the basis $B$ and computes, in every iteration, $x_B=B^{-1}b$, $y=B^{-\top}c_B$ (exact solves), the reduced costs $r_j=c_j-y^{\top}a_j$ of the non-basic columns, the direction $d=B^{-1}a_q$ of the entering column and the ratio test.
    /// Two phases with artificial variables as in <see cref="SimplexMethod"/>; same results, but the work per iteration does not involve the whole tableau (an advantage for many columns).
    /// </remarks>
    public static LPResult RevisedSimplex(Vector c, Matrix A, Vector b, int maxIterations = 1000)
    {
        var cc = ToArray(c, null);
        var AA = ToArray(A, null);
        var bb = ToArray(b, null);
        int m = AA.GetLength(0), n = AA.GetLength(1);
        var full = Zeros(m, n + m);
        var rhs = new Rational[m];
        var sign = new int[m];
        for (int i = 0; i < m; i++)
        {
            sign[i] = bb[i].IsNegative ? -1 : 1;
            for (int j = 0; j < n; j++)
            {
                full[i, j] = AA[i, j] * sign[i];
            }

            full[i, n + i] = Rational.One;
            rhs[i] = bb[i] * sign[i];
        }
        var basis = Enumerable.Range(n, m).ToArray();
        var cost1 = Zeros(n + m);
        for (int i = 0; i < m; i++)
        {
            cost1[n + i] = Rational.One;
        }

        int iteration = 0;

        Rational[] Column(int j) { var col = new Rational[m]; for (int i = 0; i < m; i++) { col[i] = full[i, j]; } return col; }
        Rational[,] BasisMatrix() { var B = new Rational[m, m]; for (int i = 0; i < m; i++) { for (int k = 0; k < m; k++) { B[i, k] = full[i, basis[k]]; } } return B; }
        Rational[,] BasisTranspose() { var B = new Rational[m, m]; for (int i = 0; i < m; i++) { for (int k = 0; k < m; k++) { B[k, i] = full[i, basis[k]]; } } return B; }

        Outcome Phase(Rational[] cost, int allowed, string phase)
        {
            int degenerate = 0;
            while (true)
            {
                var xB = Solve(BasisMatrix(), rhs)!;
                var cB = basis.Select(j => cost[j]).ToArray();
                var y = Solve(BasisTranspose(), cB)!;
                int enter = -1;
                Rational best = Rational.Zero;
                bool bland = degenerate > m + 5;
                for (int j = 0; j < allowed; j++)
                {
                    if (basis.Contains(j))
                    {
                        continue;
                    }

                    var r = cost[j] - Dot(y, Column(j));
                    if (r >= Rational.Zero)
                    {
                        continue;
                    }

                    if (bland) { enter = j; break; }
                    if (enter < 0 || r < best) { enter = j; best = r; }
                }
                if (enter < 0)
                {
                    return Outcome.Optimal;
                }

                if (iteration >= maxIterations)
                {
                    return Outcome.MaxIterations;
                }

                var d = Solve(BasisMatrix(), Column(enter))!;
                int leave = -1;
                Rational minRatio = Rational.Zero;
                for (int i = 0; i < m; i++)
                {
                    if (d[i] <= Rational.Zero)
                    {
                        continue;
                    }

                    var ratio = xB[i] / d[i];
                    if (leave < 0 || ratio < minRatio || (ratio == minRatio && basis[i] < basis[leave])) { leave = i; minRatio = ratio; }
                }
                if (leave < 0)
                {
                    return Outcome.Unbounded;
                }

                var leavingVar = basis[leave];
                basis[leave] = enter;
                iteration++;
                degenerate = minRatio.IsZero ? degenerate + 1 : 0;
                if (Steps.IsRecording)
                {
                    using (Steps.Section($"Iteration {iteration} ({phase})"))
                    {
                        Steps.AddFormula("Entering column: most negative reduced cost $r_j=c_j-y^{\\top}a_j$", $"{Var(enter, n)}\\ \\text{{enters}},\\quad r = {Fmt(best)}", rule: "revised simplex");
                        Steps.AddFormula("Leaving variable: ratio test on $x_B / d$", $"{Var(leavingVar, n)}\\ \\text{{leaves}},\\quad \\text{{ratio}} = {Fmt(minRatio)}");
                    }
                }
            }
        }

        if (Steps.IsRecording)
        {
            Steps.Add("Phase I: minimise the sum of the artificial variables", rule: "revised simplex");
        }

        var p1 = Phase(cost1, n + m, "Phase I");
        if (p1 == Outcome.MaxIterations)
        {
            return Failure(n, m, iteration, ProgramStatus.IterationLimit);
        }

        var xb1 = Solve(BasisMatrix(), rhs)!;
        var infeas = Rational.Zero;
        for (int i = 0; i < m; i++)
        {
            if (basis[i] >= n)
            {
                infeas += xb1[i];
            }
        }

        if (infeas > Rational.Zero)
        {
            return Failure(n, m, iteration, ProgramStatus.Infeasible);
        }

        for (int i = 0; i < m; i++)
        {
            if (basis[i] < n)
            {
                continue;
            }

            for (int j = 0; j < n; j++)
            {
                if (basis.Contains(j))
                {
                    continue;
                }

                var w = Solve(BasisMatrix(), Column(j))!;
                if (!w[i].IsZero) { basis[i] = j; break; }
            }
        }
        var cost2 = Zeros(n + m);
        for (int j = 0; j < n; j++)
        {
            cost2[j] = cc[j];
        }

        if (Steps.IsRecording)
        {
            Steps.Add("Phase II: minimise the original objective", rule: "revised simplex");
        }

        var p2 = Phase(cost2, n, "Phase II");
        if (p2 == Outcome.Unbounded)
        {
            return Failure(n, m, iteration, ProgramStatus.Unbounded);
        }

        var xB2 = Solve(BasisMatrix(), rhs)!;
        var x = Zeros(n);
        for (int i = 0; i < m; i++)
        {
            if (basis[i] < n)
            {
                x[basis[i]] = xB2[i];
            }
        }

        var y2 = Solve(BasisTranspose(), basis.Select(j => cost2[j]).ToArray())!;
        for (int i = 0; i < m; i++)
        {
            y2[i] *= sign[i];
        }

        return new LPResult(ToVector(x), Dot(cc, x), ToVector(y2), iteration, p2 == Outcome.Optimal, p2 == Outcome.Optimal ? ProgramStatus.Optimal : ProgramStatus.IterationLimit);
    }

    // ------------------------------------------------------------------ interior point

    /// <summary>
    /// Interior point method for linear programming
    /// </summary>
    /// <remarks>
    /// Primal-dual path following (infeasible start): Newton steps on $A^{\top}y+s=c$, $Ax=b$, $x_is_i=\sigma\mu$ with $\mu=x^{\top}s/n$, $\sigma=0.1$. The Newton system is reduced to the normal equations
    /// $A\,\mathrm{diag}(x_i/s_i)\,A^{\top}\Delta y=\dots$ and solved exactly; the primal and dual step lengths are $\min(1,0.99\alpha_{\max})$. Iterates are rounded to 128 bits to keep the fractions small, so the result is an approximation:
    /// <c>Optimal</c> means the residuals and the duality gap $x^{\top}s$ are below the tolerance (default $10^{-6}$). <paramref name="initialX"/> must be strictly positive if given.
    /// If the iteration does not converge (iteration limit, iterates growing beyond $10^{15}$, or singular normal equations because $A$ lacks full
    /// row rank), the problem is decided exactly by the two-phase <see cref="SimplexMethod(Vector, Matrix, Vector, int)"/>: the status is then
    /// "Infeasible" or "Unbounded" (a certificate from Phase I or an unbounded ray), or the exact simplex optimum is returned.
    /// </remarks>
    public static LPResult InteriorPointMethod(Vector c, Matrix A, Vector b, Vector initialX = null!, int maxIterations = 100, Rational tolerance = default)
    {
        var tol = Tol(tolerance);
        var cc = ToArray(c, null);
        var AA = ToArray(A, null);
        var bb = ToArray(b, null);
        int m = AA.GetLength(0), n = AA.GetLength(1);
        const int bits = 128;
        var x = initialX is null ? Enumerable.Repeat(Rational.One, n).ToArray() : ToArray(initialX, null);
        if (x.Any(v => v <= Rational.Zero))
        {
            throw new ArgumentException("The initial point must be strictly positive", nameof(initialX));
        }

        var s = Enumerable.Repeat(Rational.One, n).ToArray();
        var y = Zeros(m);
        var sigma = new Rational(1, 10);
        var AT = new Rational[n, m];
        for (int i = 0; i < m; i++)
        {
            for (int j = 0; j < n; j++)
            {
                AT[j, i] = AA[i, j];
            }
        }

        if (Steps.IsRecording)
        {
            Steps.AddFormula("Newton step towards the central path", @"A^{\top}y + s = c,\quad Ax = b,\quad x_i s_i = \sigma\mu", rule: "primal-dual interior point method");
        }

        for (int it = 0; it <= maxIterations; it++)
        {
            var rp = Add(bb, MatVec(AA, x), Rational.NegativeOne);
            var rd = Add(Add(cc, MatVec(AT, y), Rational.NegativeOne), s, Rational.NegativeOne);
            var gap = Dot(x, s);
            bool done = MaxAbs(rp) < tol && MaxAbs(rd) < tol && gap < tol;
            if (Steps.IsRecording)
            {
                using (Steps.Section($"Iteration {it}"))
                {
                    Value("Duality gap", @"x^{\top}s", gap);
                    Value("Primal residual", @"\|b-Ax\|_\infty", MaxAbs(rp));
                    Value("Dual residual", @"\|c-A^{\top}y-s\|_\infty", MaxAbs(rd));
                    Steps.AddFormula(done ? "Stopping criterion met" : "Stopping criterion not met", @"\text{residuals and gap} < \text{tol}");
                }
            }

            if (done)
            {
                return new LPResult(ToVector(x), Dot(cc, x), ToVector(y), it, true, ProgramStatus.Optimal);
            }

            if (it == maxIterations)
            {
                break;
            }

            var huge = new Rational(System.Numerics.BigInteger.Pow(10, 15));
            if (MaxAbs(x) > huge || MaxAbs(y) > huge || MaxAbs(s) > huge)
            {
                Steps.Add("The iterates diverge: the problem is infeasible or unbounded");
                break;
            }

            var mu = gap / n;
            var D = new Rational[n];
            for (int j = 0; j < n; j++)
            {
                D[j] = x[j] / s[j];
            }

            var M = Zeros(m, m);
            for (int i = 0; i < m; i++)
            {
                for (int k = 0; k < m; k++)
                {
                    var sum = Rational.Zero;
                    for (int j = 0; j < n; j++)
                    {
                        sum += AA[i, j] * D[j] * AA[k, j];
                    }

                    M[i, k] = sum;
                }
            }

            var t = new Rational[n];   // (sigma mu e - X S e - X rd) / S
            for (int j = 0; j < n; j++)
            {
                t[j] = (sigma * mu - x[j] * s[j] - x[j] * rd[j]) / s[j];
            }

            var rhs = Add(rp, MatVec(AA, t), Rational.NegativeOne);
            var dy = Solve(M, rhs);
            if (dy is null) { Steps.Add("The normal equations are singular (A does not have full row rank)"); break; }
            var ds = Add(rd, MatVec(AT, dy), Rational.NegativeOne);
            var dx = new Rational[n];
            for (int j = 0; j < n; j++)
            {
                dx[j] = t[j] + D[j] * MatVec(AT, dy)[j];
            }

            var ap = Rational.One;
            var ad = Rational.One;
            for (int j = 0; j < n; j++)
            {
                if (dx[j] < Rational.Zero)
                {
                    var a = new Rational(99, 100) * x[j] / -dx[j]; if (a < ap)
                    {
                        ap = a;
                    }
                }
                if (ds[j] < Rational.Zero)
                {
                    var a = new Rational(99, 100) * s[j] / -ds[j]; if (a < ad)
                    {
                        ad = a;
                    }
                }
            }
            x = Limit(Add(x, dx, ap), bits);
            s = Limit(Add(s, ds, ad), bits);
            y = Limit(Add(y, dy, ad), bits);
        }
        // no convergence: decide exactly with the two-phase simplex method
        using (Steps.Section("No convergence: exact decision by the simplex method"))
        {
            var exact = SimplexMethod(c, A, b, Math.Max(1000, 50 * (m + n)));
            if (exact.Status is ProgramStatus.Infeasible or ProgramStatus.Unbounded or ProgramStatus.Optimal)
            {
                return exact;
            }
        }
        return new LPResult(ToVector(x), Dot(cc, x), ToVector(y), maxIterations, false, ProgramStatus.IterationLimit);
    }
}
