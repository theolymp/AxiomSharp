namespace AxiomSharp.Calculus;

/// <summary>A stationary point of a function of several variables (with Lagrange multipliers for constrained problems).</summary>
/// <param name="Coordinates">The point $(x_1, \dots, x_n)$.</param>
/// <param name="Value">The function value at the point.</param>
/// <param name="Type">Classification by the (bordered) Hesse matrix.</param>
/// <param name="Multipliers">The Lagrange multipliers $\lambda_j$ (empty without constraints).</param>
public sealed partial record StationaryPoint(IReadOnlyList<RealValue> Coordinates, RealValue Value, CriticalPointType Type, IReadOnlyList<RealValue> Multipliers);

/// <summary>The stationary points of an extremum problem.</summary>
/// <param name="Points">The stationary points, sorted lexicographically.</param>
/// <param name="IsComplete">True if the system $\nabla f = 0$ (or the Lagrange system) was solved completely by elimination;
/// false if solutions may be missing (a continuum of solutions or equations the elimination cannot handle).</param>
public sealed partial record ExtremaResult(IReadOnlyList<StationaryPoint> Points, bool IsComplete);

/// <summary>
/// Exact local extrema of functions $f(x_1, \dots, x_n)$, without and with equality constraints.
/// </summary>
/// <remarks>
/// <para><b>Free extrema.</b> The stationary points solve $\nabla f = 0$. For polynomial (and rational) systems they are found
/// exactly by elimination (univariate equations, case splits $w\,G = 0$, solving linear equations, resultants). A
/// stationary point is classified by the Hesse matrix $H = (f_{x_i x_j})$ and its leading principal minors $D_k$
/// (Sylvester's criterion): all $D_k \gt 0$ — positive definite, local minimum; $(-1)^k D_k \gt 0$ — negative definite,
/// local maximum; $\det H \ne 0$ otherwise — indefinite, saddle point. If $\det H = 0$ the point is a saddle point when
/// two diagonal entries have opposite signs or a principal $2\times2$ minor is negative (indefinite); otherwise $H$ is only
/// semidefinite and the second-order test does not decide (<see cref="CriticalPointType.Inconclusive"/>).</para>
/// <para><b>Lagrange multipliers.</b> For $f$ under $g_1 = \dots = g_m = 0$ the stationary points of the Lagrangian
/// $L = f - \sum_j \lambda_j g_j$ solve $\nabla_x L = 0$, $g_j = 0$. They are classified with the bordered Hesse matrix
/// $\bar H = \begin{pmatrix} 0 &amp; J \\ J^{T} &amp; H_L \end{pmatrix}$ ($J$ the Jacobian of the constraints, $H_L$ the Hesse matrix of $L$
/// in $x$): with the leading principal minors $\bar D_k$, $k = 2m+1, \dots, m+n$, the point is a constrained local minimum if
/// $(-1)^m \bar D_k \gt 0$ for all these $k$, a maximum if $(-1)^{k-m} \bar D_k \gt 0$ for all of them, a saddle point if
/// all are non-zero without either pattern, and undecided if one of them vanishes.</para>
/// </remarks>
public static class MultivariableExtrema
{
    /// <summary>The stationary points of $f$ with their classification (see <see cref="MultivariableExtrema"/>).</summary>
    public static ExtremaResult CriticalPoints(Expression f, params Expression[] variables)
    {
        ArgumentNullException.ThrowIfNull(f);
        var vars = variables.Select(VariableNames.Of).ToArray();
        var grad = vars.Select(v => Antiderivatives.Quiet(() => f.Differentiate(v)).Tidy()).ToArray();
        Steps.AddFormula("Necessary condition: the gradient vanishes",
            $"\\nabla f = \\left({string.Join(", ", grad.Select(g => PolynomialSystems.Normal(g).ToLatex()))}\\right) = \\mathbf{{0}}", "necessary condition");
        var system = PolynomialSystems.SolveNamed(grad, vars);
        var hessian = new Expression[vars.Length, vars.Length];
        for (int i = 0; i < vars.Length; i++)
        {
            for (int j = 0; j < vars.Length; j++)
            {
                hessian[i, j] = Antiderivatives.Quiet(() => grad[i].Differentiate(vars[j])).Tidy();
            }
        }

        var points = new List<StationaryPoint>();
        foreach (var p in system.Solutions)
        {
            using (Steps.Section($"Stationary point ({string.Join(", ", p.Select(v => v.ToString()))})"))
            {
                var h = At(hessian, vars, p);
                var type = ClassifyHessian(h);
                var value = Value(f, vars, p);
                Steps.AddFormula("Function value", $"f = {value.ToLatex()}");
                points.Add(new StationaryPoint(p, value, type, []));
            }
        }
        if (!system.Complete)
        {
            Steps.Add("The elimination did not finish: further stationary points may exist", null);
        }

        return new ExtremaResult(points, system.Complete);
    }

    /// <summary>
    /// Stationary points of $f$ under the constraints $g_j = 0$ by Lagrange multipliers, classified with the bordered Hesse
    /// matrix (see <see cref="MultivariableExtrema"/>).
    /// </summary>
    public static ExtremaResult Lagrange(Expression f, Expression[] variables, params Expression[] constraints)
    {
        ArgumentNullException.ThrowIfNull(f);
        ArgumentNullException.ThrowIfNull(constraints);
        var vars = variables.Select(VariableNames.Of).ToArray();
        int n = vars.Length, m = constraints.Length;
        if (m == 0 || m >= n)
        {
            throw new ArgumentException("Between 1 and n - 1 constraints are required.", nameof(constraints));
        }

        string[] names = ["lambda", "mu", "nu", "kappa"];
        var lambdas = Enumerable.Range(0, m).Select(j => m <= names.Length ? names[j] : $"lambda{j + 1}").ToArray();
        Expression lagrangian = f;
        for (int j = 0; j < m; j++)
        {
            lagrangian -= Expression.Variable(lambdas[j]) * constraints[j];
        }

        Steps.AddFormula("Lagrange function", $"L = {lagrangian.Tidy().ToLatex()}", "Lagrange multipliers");
        var dL = vars.Select(v => Antiderivatives.Quiet(() => lagrangian.Differentiate(v)).Tidy()).ToList();
        var equations = dL.Concat(constraints.Select(c => c.Tidy())).ToList();
        Steps.AddFormula("Stationarity of L", string.Join(", \\quad ", equations.Select(e => $"{PolynomialSystems.Normal(e).ToLatex()} = 0")), "necessary condition");
        var system = PolynomialSystems.SolveNamed(equations, [.. vars, .. lambdas]);

        var hl = new Expression[n, n];
        for (int i = 0; i < n; i++)
        {
            for (int k = 0; k < n; k++)
            {
                hl[i, k] = Antiderivatives.Quiet(() => dL[i].Differentiate(vars[k])).Tidy();
            }
        }

        var jac = new Expression[m, n];
        for (int j = 0; j < m; j++)
        {
            for (int i = 0; i < n; i++)
            {
                jac[j, i] = Antiderivatives.Quiet(() => constraints[j].Differentiate(vars[i])).Tidy();
            }
        }

        var allVars = vars.Concat(lambdas).ToArray();
        var points = new List<StationaryPoint>();
        foreach (var p in system.Solutions)
        {
            var x = p.Take(n).ToArray();
            var lam = p.Skip(n).ToArray();
            using (Steps.Section($"Stationary point ({string.Join(", ", x.Select(v => v.ToString()))}), multipliers ({string.Join(", ", lam.Select(v => v.ToString()))})"))
            {
                var size = m + n;
                var bordered = new Expression[size, size];
                for (int r = 0; r < size; r++)
                {
                    for (int c = 0; c < size; c++)
                    {
                        bordered[r, c] = r < m && c < m ? Expression.Constant(Rational.Zero)
                            : r < m ? jac[r, c - m]
                            : c < m ? jac[c, r - m]
                            : hl[r - m, c - m];
                    }
                }

                var b = At(bordered, allVars, p);
                var type = ClassifyBordered(b, m, n);
                var value = Value(f, vars, x);
                Steps.AddFormula("Function value", $"f = {value.ToLatex()}");
                points.Add(new StationaryPoint(x, value, type, lam));
            }
        }
        if (!system.Complete)
        {
            Steps.Add("The elimination did not finish: further stationary points may exist", null);
        }

        return new ExtremaResult(points, system.Complete);
    }

    private static Expression[,] At(Expression[,] m, IReadOnlyList<string> vars, IReadOnlyList<RealValue> p)
    {
        int r = m.GetLength(0), c = m.GetLength(1);
        var result = new Expression[r, c];
        for (int i = 0; i < r; i++)
        {
            for (int j = 0; j < c; j++)
            {
                var e = m[i, j];
                for (int k = 0; k < vars.Count; k++)
                {
                    if (e.GetVariables().Contains(vars[k]))
                    {
                        e = e.Substitute(vars[k], p[k].Value);
                    }
                }

                result[i, j] = PolynomialSystems.Normal(e);
            }
        }

        return result;
    }

    private static RealValue Value(Expression f, IReadOnlyList<string> vars, IReadOnlyList<RealValue> p)
    {
        var e = f;
        for (int k = 0; k < vars.Count; k++)
        {
            e = e.Substitute(vars[k], p[k].Value);
        }

        var n = PolynomialSystems.Normal(e);
        if (p.All(v => v.IsExact))
        {
            return RealValue.Of(n);
        }

        return RealValue.Approximate(LimitAlgebra.Approximate(n) ?? Rational.Zero);
    }

    private static int Sign(Expression e)
    {
        if (e is ConstantExpression c)
        {
            return c.Value.Numerator.Sign;
        }

        var a = LimitAlgebra.Approximate(e);
        return a is null || Rational.Abs(a.Value) < LimitAlgebra.ZeroTolerance ? 0 : a.Value.Numerator.Sign;
    }

    private static Expression[,] Leading(Expression[,] m, int k)
    {
        var r = new Expression[k, k];
        for (int i = 0; i < k; i++)
        {
            for (int j = 0; j < k; j++)
            {
                r[i, j] = m[i, j];
            }
        }

        return r;
    }

    internal static string MatrixLatex(Expression[,] m)
    {
        var rows = Enumerable.Range(0, m.GetLength(0))
            .Select(i => string.Join(" & ", Enumerable.Range(0, m.GetLength(1)).Select(j => m[i, j].ToLatex())));
        return $"\\begin{{pmatrix}} {string.Join(" \\\\ ", rows)} \\end{{pmatrix}}";
    }

    /// <summary>Classifies a stationary point by the Hesse matrix at the point (Sylvester's criterion).</summary>
    internal static CriticalPointType ClassifyHessian(Expression[,] h)
    {
        int n = h.GetLength(0);
        var minors = Enumerable.Range(1, n).Select(k => PolynomialSystems.Determinant(Leading(h, k))).ToList();
        var signs = minors.Select(Sign).ToList();
        Steps.AddFormula("Hesse matrix", $"H = {MatrixLatex(h)}", "second-order condition");
        Steps.AddFormula("Leading principal minors", string.Join(", \\quad ", minors.Select((d, k) => $"D_{k + 1} = {d.ToLatex()}")), "Sylvester's criterion");
        CriticalPointType type;
        string reason;
        if (signs.All(s => s > 0)) { type = CriticalPointType.LocalMinimum; reason = "all D_k > 0: positive definite, local minimum"; }
        else if (signs.Select((s, k) => (k % 2 == 0 ? -s : s)).All(s => s > 0)) { type = CriticalPointType.LocalMaximum; reason = "(-1)^k D_k > 0: negative definite, local maximum"; }
        else if (signs[^1] != 0) { type = CriticalPointType.SaddlePoint; reason = "det H ≠ 0 and not definite: indefinite, saddle point"; }
        else if (Indefinite(h)) { type = CriticalPointType.SaddlePoint; reason = "det H = 0, but H is indefinite: saddle point"; }
        else { type = CriticalPointType.Inconclusive; reason = "det H = 0 and H is semidefinite: the second-order test does not decide"; }
        Steps.Add(reason, null, "Sylvester's criterion");
        return type;
    }

    private static bool Indefinite(Expression[,] h)
    {
        int n = h.GetLength(0);
        var diag = Enumerable.Range(0, n).Select(i => Sign(h[i, i])).ToList();
        if (diag.Contains(1) && diag.Contains(-1))
        {
            return true;
        }

        for (int i = 0; i < n; i++)
        {
            for (int j = i + 1; j < n; j++)
            {
                if (Sign(PolynomialSystems.Normal(h[i, i] * h[j, j] - h[i, j] * h[j, i])) < 0)
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>Classifies a constrained stationary point with the bordered Hesse matrix ($m$ constraints, $n$ variables).</summary>
    internal static CriticalPointType ClassifyBordered(Expression[,] b, int m, int n)
    {
        Steps.AddFormula("Bordered Hesse matrix", $"\\bar H = {MatrixLatex(b)}", "second-order condition");
        var minors = Enumerable.Range(2 * m + 1, n - m).Select(k => (k, d: PolynomialSystems.Determinant(Leading(b, k)))).ToList();
        Steps.AddFormula("Leading principal minors", string.Join(", \\quad ", minors.Select(p => $"\\bar D_{{{p.k}}} = {p.d.ToLatex()}")), "bordered Hesse matrix");
        var signs = minors.Select(p => (p.k, s: Sign(p.d))).ToList();
        CriticalPointType type;
        string reason;
        if (signs.Any(p => p.s == 0)) { type = CriticalPointType.Inconclusive; reason = "a minor vanishes: the second-order test does not decide"; }
        else if (signs.All(p => (m % 2 == 0 ? p.s : -p.s) > 0)) { type = CriticalPointType.LocalMinimum; reason = "(-1)^m D_k > 0: constrained local minimum"; }
        else if (signs.All(p => ((p.k - m) % 2 == 0 ? p.s : -p.s) > 0)) { type = CriticalPointType.LocalMaximum; reason = "(-1)^(k-m) D_k > 0: constrained local maximum"; }
        else { type = CriticalPointType.SaddlePoint; reason = "the minors follow neither sign pattern: no extremum (saddle point)"; }
        Steps.Add(reason, null, "bordered Hesse matrix");
        return type;
    }
}
