using System.Numerics;
using AxiomSharp.Core.Algebra;

namespace AxiomSharp.Calculus;

/// <summary>
/// Exact real solutions of (mostly polynomial) systems $F_1 = \dots = F_k = 0$ in a few variables, by elimination:
/// an equation in one variable is solved exactly (<see cref="RealNumbers.RealRoots"/>) and its roots are substituted;
/// an equation of the form $w \cdot G = 0$ splits into the cases $w = 0$ and $G = 0$; an equation that is linear in a
/// variable ($a v + b = 0$) is solved for it (with the extra case $a = b = 0$ if $a$ is not constant); two equations that
/// are polynomial in a common variable are replaced by their resultant (Sylvester determinant). Every candidate is checked
/// in the original equations.
/// </summary>
internal static class PolynomialSystems
{
    private static readonly Rational CheckTolerance = new(1, BigInteger.Pow(10, 20));

    /// <summary>Result: the real solutions (values in the order of the variables) and whether the elimination finished.</summary>
    public sealed record Result(List<RealValue[]> Solutions, bool Complete);

    public static Result Solve(IReadOnlyList<Expression> equations, VariableList variables)
        => SolveNamed(equations, variables.Names);

    /// <summary>Solves for variables given by name (the shared symbols of those names).</summary>
    public static Result Solve(IReadOnlyList<Expression> equations, string[] variables) => SolveNamed(equations, variables);

    internal static Result SolveNamed(IReadOnlyList<Expression> equations, IReadOnlyList<string> variables)
    {
        var state = new State(variables);
        var found = state.Run([.. equations.Select(Normal)], [.. variables], new Dictionary<string, RealValue>(), 0);
        var verified = new List<RealValue[]>();
        foreach (var s in state.Solutions)
        {
            var values = variables.Select(v => s[v]).ToArray();
            if (!Satisfies(equations, variables, values))
            {
                continue;
            }

            if (verified.Any(o => o.Zip(values).All(p => p.First.SameAs(p.Second))))
            {
                continue;
            }

            verified.Add(values);
        }
        verified.Sort((a, b) =>
        {
            for (int i = 0; i < a.Length; i++)
            {
                int c = a[i].CompareTo(b[i]); if (c != 0)
                {
                    return c;
                }
            }
            return 0;
        });
        return new Result(verified, found && state.Complete);
    }

    internal static bool Satisfies(IReadOnlyList<Expression> equations, IReadOnlyList<string> variables, RealValue[] values)
    {
        var ctx = EvaluationContext.Empty.WithDigits(45);
        for (int i = 0; i < variables.Count; i++)
        {
            ctx = ctx.With(variables[i], values[i].Approximation);
        }

        foreach (var e in equations)
        {
            try
            {
                if (Rational.Abs(e.Evaluate(ctx)) > CheckTolerance)
                {
                    return false;
                }
            }
            catch (Exception ex) when (ex is ArithmeticException or ArgumentException or NotSupportedException or KeyNotFoundException) { return false; }
        }
        return true;
    }

    // the normal form is an exact algorithm: marked constants of approximate input pass through it as letters
    internal static Expression Normal(Expression e)
    {
        var tidy = e.Tidy();
        return Approximation.In(tidy)
            ? Approximation.Through(tidy, symbolic => TrigRationalNormalizer.Normalize(symbolic).Tidy())
            : TrigRationalNormalizer.Normalize(tidy).Tidy();
    }

    // numerator of a normalised expression: P/Q -> P (the zeros of P/Q are zeros of P where Q ≠ 0; checked at the end)
    private static Expression Numerator(Expression e) => e is DivideExpression d && d.GetType() == typeof(DivideExpression) ? Normal(d.Left) : e;

    /// <summary>Coefficients of $e$ as a polynomial in $v$ (coefficients free of $v$), or <c>null</c>.</summary>
    internal static Dictionary<int, Expression>? Coefficients(Expression e, string v)
    {
        if (!e.GetVariables().Contains(v))
        {
            return new() { [0] = e };
        }

        switch (e)
        {
            case VariableExpression: return new() { [1] = Expression.Constant(Rational.One) };
            case NegateExpression n: return Coefficients(n.Operand, v) is { } c ? c.ToDictionary(p => p.Key, p => (Expression)(-p.Value)) : null;
            case AddExpression a when Coefficients(a.Left, v) is { } l && Coefficients(a.Right, v) is { } r: return Combine(l, r, 1);
            case SubtractExpression s when Coefficients(s.Left, v) is { } l && Coefficients(s.Right, v) is { } r: return Combine(l, r, -1);
            case MultiplyExpression m when Coefficients(m.Left, v) is { } l && Coefficients(m.Right, v) is { } r:
                {
                    var d = new Dictionary<int, Expression>();
                    foreach (var (i, a) in l)
                    {
                        foreach (var (j, b) in r)
                        {
                            d[i + j] = d.TryGetValue(i + j, out var old) ? old + a * b : a * b;
                        }
                    }

                    return d;
                }
            case DivideExpression dv when !dv.Right.GetVariables().Contains(v) && Coefficients(dv.Left, v) is { } l:
                return l.ToDictionary(p => p.Key, p => p.Value / dv.Right);
            case PowerExpression { Exponent: ConstantExpression { Value: var k } } p when k.IsInteger && k >= 0 && k <= 20:
                {
                    var b = Coefficients(p.Base, v);
                    if (b is null)
                    {
                        return null;
                    }

                    var acc = new Dictionary<int, Expression> { [0] = Expression.Constant(Rational.One) };
                    for (int i = 0; i < (int)k.Numerator; i++)
                    {
                        var d = new Dictionary<int, Expression>();
                        foreach (var (x, a) in acc)
                        {
                            foreach (var (y, bc) in b)
                            {
                                d[x + y] = d.TryGetValue(x + y, out var old) ? old + a * bc : a * bc;
                            }
                        }

                        acc = d;
                    }
                    return acc;
                }
            default: return null;
        }
    }

    private static Dictionary<int, Expression> Combine(Dictionary<int, Expression> l, Dictionary<int, Expression> r, int sign)
    {
        var d = new Dictionary<int, Expression>(l);
        foreach (var (k, c) in r)
        {
            d[k] = d.TryGetValue(k, out var old) ? (sign > 0 ? old + c : old - c) : (sign > 0 ? c : -c);
        }

        return d;
    }

    /// <summary>Trimmed coefficient list $c_0..c_n$ (normalised; zero coefficients dropped at the top).</summary>
    internal static List<Expression>? CoefficientList(Expression e, string v)
    {
        var d = Coefficients(e, v);
        if (d is null)
        {
            return null;
        }

        int n = d.Keys.DefaultIfEmpty(0).Max();
        var list = Enumerable.Range(0, n + 1).Select(k => d.TryGetValue(k, out var c) ? Normal(c) : Expression.Constant(Rational.Zero)).ToList();
        while (list.Count > 1 && IsZero(list[^1]))
        {
            list.RemoveAt(list.Count - 1);
        }

        return list;
    }

    internal static bool IsZero(Expression e) => e is ConstantExpression { Value.IsZero: true };

    /// <summary>Determinant by cofactor expansion (normalised); used for small Sylvester and Hesse matrices.</summary>
    internal static Expression Determinant(Expression[,] m)
    {
        int n = m.GetLength(0);
        if (n == 1)
        {
            return m[0, 0];
        }

        if (n == 2)
        {
            return Normal(m[0, 0] * m[1, 1] - m[0, 1] * m[1, 0]);
        }

        Expression det = Expression.Constant(Rational.Zero);
        for (int j = 0; j < n; j++)
        {
            if (IsZero(m[0, j]))
            {
                continue;
            }

            var minor = new Expression[n - 1, n - 1];
            for (int r = 1; r < n; r++)
            {
                for (int c = 0, cc = 0; c < n; c++)
                {
                    if (c != j)
                    {
                        minor[r - 1, cc++] = m[r, c];
                    }
                }
            }

            var term = m[0, j] * Determinant(minor);
            det = j % 2 == 0 ? det + term : det - term;
        }
        return Normal(det);
    }

    private sealed class State(IReadOnlyList<string> variables)
    {
        public readonly List<Dictionary<string, RealValue>> Solutions = [];
        public bool Complete = true;
        private int _budget = 400;

        public bool Run(List<Expression> equations, List<string> vars, Dictionary<string, RealValue> assigned, int depth)
        {
            if (--_budget < 0 || depth > 16) { Complete = false; return false; }
            var eqs = new List<Expression>();
            foreach (var e in equations)
            {
                var n = Normal(Substitute(e, assigned));
                if (IsZero(n))
                {
                    continue;
                }

                if (!n.GetVariables().Any(vars.Contains))
                {
                    // a constant: contradiction unless it vanishes
                    if (LimitAlgebra.Approximate(n) is { } c && Rational.Abs(c) < LimitAlgebra.ZeroTolerance)
                    {
                        continue;
                    }

                    return true;
                }
                eqs.Add(n);
            }
            if (vars.Count == 0 || eqs.Count == 0)
            {
                if (vars.Count == 0)
                {
                    Solutions.Add(new(assigned));
                }
                else
                {
                    Complete = false;   // free variables: a continuum of solutions
                }

                return true;
            }

            // 1. an equation in a single variable
            foreach (var e in eqs)
            {
                var inVars = e.GetVariables().Where(vars.Contains).ToList();
                if (inVars.Count != 1)
                {
                    continue;
                }

                var v = inVars[0];
                var roots = UnivariateRoots(Numerator(e), v);
                if (roots is null)
                {
                    continue;
                }

                var rest = eqs.Where(o => !ReferenceEquals(o, e)).ToList();
                foreach (var r in roots)
                {
                    var next = new Dictionary<string, RealValue>(assigned) { [v] = r };
                    Run(rest, vars.Where(w => w != v).ToList(), next, depth + 1);
                }
                return true;
            }

            // 2. w · G = 0
            foreach (var e in eqs)
            {
                foreach (var v in vars)
                {
                    var c = CoefficientList(Numerator(e), v);
                    if (c is null || c.Count < 2 || !IsZero(c[0]))
                    {
                        continue;
                    }

                    int k = c.TakeWhile(IsZero).Count();
                    var g = Normal(c.Skip(k).Select((a, i) => i == 0 ? a : a * Expression.Pow(Expression.Variable(v), Expression.Constant(i))).Aggregate((a, b) => a + b));
                    var rest = eqs.Where(o => !ReferenceEquals(o, e)).ToList();
                    Steps.AddFormula($"Factor {v}", $"{e.ToLatex()} = {(k == 1 ? v : $"{v}^{{{k}}}")} \\cdot \\left({g.ToLatex()}\\right)", "case distinction");
                    Run(rest, vars.Where(w => w != v).ToList(), new Dictionary<string, RealValue>(assigned) { [v] = RealValue.Of(0) }, depth + 1);
                    Run([.. rest, g], vars, assigned, depth + 1);
                    return true;
                }
            }

            // 3. linear in a variable: a v + b = 0
            foreach (var e in eqs.OrderBy(ExpressionTidy.Size))
            {
                foreach (var v in vars)
                {
                    var c = CoefficientList(Numerator(e), v);
                    if (c is null || c.Count != 2)
                    {
                        continue;
                    }

                    var (b, a) = (c[0], c[1]);
                    var value = Normal(-b / a);
                    var rest = eqs.Where(o => !ReferenceEquals(o, e)).Select(o => Normal(o.Substitute(v, value))).ToList();
                    if (a.GetVariables().Any(vars.Contains))
                    {
                        Run([.. eqs.Where(o => !ReferenceEquals(o, e)), a, b], vars, assigned, depth + 1);
                    }
                    // solve the others, then recover v from the assignment
                    var before = Solutions.Count;
                    Run(rest, vars.Where(w => w != v).ToList(), assigned, depth + 1);
                    for (int i = before; i < Solutions.Count; i++)
                    {
                        var s = Solutions[i];
                        var val = Normal(Substitute(value, s));
                        if (LimitAlgebra.Approximate(val) is not { } approx) { Solutions.RemoveAt(i--); continue; }
                        s[v] = val is ConstantExpression cv ? RealValue.Of(cv.Value) : new RealValue(val, approx, s.Values.All(x => x.IsExact));
                    }
                    return true;
                }
            }

            // 4. resultant of two equations polynomial in a common variable
            if (eqs.Count >= 2)
            {
                foreach (var v in vars)
                {
                    var polys = eqs.Select(e => (e, c: CoefficientList(Numerator(e), v))).Where(p => p.c is { Count: >= 2 }).Take(2).ToList();
                    if (polys.Count < 2)
                    {
                        continue;
                    }

                    var res = Resultant(polys[0].c!, polys[1].c!);
                    if (res is null || IsZero(res))
                    {
                        continue;
                    }

                    Steps.AddFormula($"Eliminate {v} with the resultant", $"\\operatorname{{Res}}_{{{v}}} = {res.ToLatex()} = 0", "resultant");
                    // solve the resultant together with the remaining equations for the other variables, then v
                    var others = vars.Where(w => w != v).ToList();
                    var before = Solutions.Count;
                    var reduced = eqs.Where(o => !ReferenceEquals(o, polys[0].e) && !ReferenceEquals(o, polys[1].e)).Where(o => !o.GetVariables().Contains(v)).ToList();
                    var subSolver = new State(variables) { _budget = _budget };
                    subSolver.Run([.. reduced, res], others, assigned, depth + 1);
                    _budget = subSolver._budget;
                    Complete &= subSolver.Complete;
                    foreach (var partial in subSolver.Solutions)
                    {
                        Run(eqs, vars.Where(w => !partial.ContainsKey(w)).ToList(), partial, depth + 1);
                    }

                    return true;
                }
            }

            Complete = false;
            return false;
        }

        private static Expression Substitute(Expression e, Dictionary<string, RealValue> assigned)
        {
            foreach (var (k, v) in assigned)
            {
                if (e.GetVariables().Contains(k))
                {
                    e = e.Substitute(k, v.Value);
                }
            }

            return e;
        }

        // exact real roots of a univariate equation: rational coefficients via RealRoots, otherwise the equation solver
        private List<RealValue>? UnivariateRoots(Expression e, string v)
        {
            if (RationalFunctions.TryParse(e, v, out var p, out var q))
            {
                if (p.IsZero)
                {
                    return null;
                }

                return RealNumbers.RealRoots(p).Select(r => r.Root).Where(r => !q.IsZero && RealNumbers.At(q.ToExpression(Expression.Variable(v)), v, r) is { Sign: not 0 }).ToList();
            }
            var coeffs = CoefficientList(e, v);
            if (coeffs is null || coeffs.Count > 3) { Complete = false; return null; }
            var list = new List<RealValue>();
            try
            {
                var sol = Antiderivatives.Quiet(() => new AxiomSharp.Core.Solving.EquationSolver().Solve(e, v));
                foreach (var s in sol.Solutions)
                {
                    if (s.GetVariables().Count > 0)
                    {
                        continue;
                    }

                    if (LimitAlgebra.Approximate(s) is not { } a)
                    {
                        continue;
                    }

                    list.Add(new RealValue(Normal(s), a, true));
                }
            }
            catch (Exception ex) when (ex is ArithmeticException or ArgumentException or NotSupportedException or InvalidOperationException)
            {
                Complete = false;
                return null;
            }
            return list;
        }

        // Sylvester resultant of two polynomials given by coefficient lists (low to high)
        private static Expression? Resultant(List<Expression> p, List<Expression> q)
        {
            int m = p.Count - 1, n = q.Count - 1;
            if (m + n > 7)
            {
                return null;
            }

            var s = new Expression[m + n, m + n];
            for (int i = 0; i < m + n; i++)
            {
                for (int j = 0; j < m + n; j++)
                {
                    s[i, j] = Expression.Constant(Rational.Zero);
                }
            }

            for (int i = 0; i < n; i++)
            {
                for (int k = 0; k <= m; k++)
                {
                    s[i, i + k] = p[m - k];
                }
            }

            for (int i = 0; i < m; i++)
            {
                for (int k = 0; k <= n; k++)
                {
                    s[n + i, i + k] = q[n - k];
                }
            }

            return Determinant(s);
        }
    }
}
