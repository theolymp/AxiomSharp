using System.Collections.Immutable;
using AxiomSharp.AlgebraicStructures;
using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Solving;

namespace AxiomSharp.Calculus;

using Poly = MultivariatePolynomial<Rational>;

/// <summary>
/// Linear equations whose constant coefficients contain parameters: $m y'' + c y' + k y = g(x)$. The characteristic
/// polynomial is factored over $\mathbb{Q}$ in $\lambda$ and the parameters; factors of degree 1 and 2 give the solutions.
/// If the sign of a discriminant depends on the parameters, every sign is a case with its condition.
/// </summary>
internal sealed class ParametricLinearOde : ParameterField
{
    private readonly VariableExpression _x;
    private readonly List<Wave>? _right;                     // null: not a sum of x^n e^(ax) cos(bx) terms
    private readonly Expression[] _a;
    private readonly Expression _g;
    private readonly List<(string Title, Expression Result, string Rule)> _log = [];    // without the steps of the factorisations

    private readonly record struct Pair(Ratio Re, Ratio Im)
    {
        public static Pair operator +(Pair a, Pair b) => new(a.Re + b.Re, a.Im + b.Im);
        public static Pair operator -(Pair a, Pair b) => new(a.Re - b.Re, a.Im - b.Im);
        public static Pair operator *(Pair a, Pair b) => new(a.Re * b.Re - a.Im * b.Im, a.Re * b.Im + a.Im * b.Re);
        public static Pair operator /(Pair a, Pair b)
        {
            if (b.Im.IsZero)
            {
                return new(a.Re / b.Re, a.Im / b.Re);
            }

            var n = b.Re * b.Re + b.Im * b.Im;
            return new((a.Re * b.Re + a.Im * b.Im) / n, (a.Im * b.Re - a.Re * b.Im) / n);
        }
    }

    // the real part of sum c_j x^j e^((alpha + i beta) x)
    private sealed record Wave(Expression Alpha, Expression Beta, (Expression Re, Expression Im)[] C);

    // e^(alpha x) or, with Beta, e^(alpha x) cos(beta x) and e^(alpha x) sin(beta x); Count powers of x
    private sealed record Mode(Expression Alpha, Expression? Beta, int Count);

    // the operator Num(lambda) / Den is the equation itself, except where a discriminant is 0
    private sealed record Case(ImmutableArray<Requirement> Needs, ImmutableArray<Mode> Modes, ImmutableArray<Poly> Factors, Poly Num, Poly Den);

    // equation: gives the original symbols with their domains, because polynomials know names only
    private ParametricLinearOde(Expression[] a, Expression right, VariableExpression x, Expression equation) : base(x.Name, equation)
    {
        (_a, _g, _x) = (a, right, x);
        _right = Waves(right);
        foreach (var e in a)
        {
            Collect(e);
        }

        foreach (var w in _right ?? [])
        {
            Collect(w.Alpha);
            Collect(w.Beta);
            foreach (var (re, im) in w.C) { Collect(re); Collect(im); }
        }
        Close();
    }

    /// <summary>
    /// The solutions of $\sum a_k y^{(k)} = g$, one per case, or <c>null</c>. With <paramref name="euler"/> the coefficients
    /// belong to the equation in $t = \ln x$, and $g$ to the variable $x$.
    /// </summary>
    public static List<DifferentialSolution>? Solve(Expression[] a, Expression right, VariableExpression x, DifferentialSolution template, bool euler,
        Func<Expression, Expression?> variation)
    {
        // x = e^t, written with the same variable: x^n becomes e^(nt), ln x becomes t
        var solver = new ParametricLinearOde(a, euler ? right.Substitute(x.Name, Expression.Exp(x)).Tidy() : right, x, template.Equation);
        List<DifferentialSolution>? found;
        using (Steps.Suppress())
        {
            found = solver.Run(template, euler, right, variation);
        }

        if (found is not null)
        {
            foreach (var (title, result, rule) in solver._log)
            {
                Steps.Add(title, result, rule);
            }
        }

        return found;
    }

    private List<DifferentialSolution>? Run(DifferentialSolution template, bool euler, Expression given, Func<Expression, Expression?> variation)
    {
        var ratios = _a.Select(Parse).ToArray();
        var scale = _ring.One;
        foreach (var r in ratios)
        {
            scale = MultivariatePolynomials.Lcm(scale, r.D);
        }

        var lambda = _ring.Variable(Lambda);
        var p = _ring.Zero;
        for (int k = 0; k < ratios.Length; k++)
        {
            p += ratios[k].N * MultivariatePolynomials.DivideExact(scale, ratios[k].D) * lambda.Power(k);
        }

        _log.Add(("Characteristic polynomial", Show(p), euler ? "y = x^λ" : "y = e^(λx)"));

        var needs = new List<Requirement>();
        Need(needs, ratios[^1].N, "order of the equation");
        if (Cases(p, scale, needs) is not { } cases)
        {
            return null;
        }

        var results = new List<DifferentialSolution>();
        bool all = true;
        foreach (var c in cases)
        {
            var own = new List<Requirement>(c.Needs);
            if (own.Any(r => r.Condition is Condition.Constant { Value: false }))
            {
                continue;
            }

            var homogeneous = Homogeneous(c.Modes, euler);
            var particular = _g.IsZero ? Zero : Particular(c, own, euler) ?? variation(homogeneous);
            if (particular is null)
            {
                return null;
            }

            var y = (homogeneous + particular).Tidy();
            bool? ok = Check(y, c, own, euler, given);
            if (ok == false)
            {
                return null;
            }

            if (ok is null) { all = false; continue; }
            own.RemoveAll(r => r.Condition is Condition.Relation { Kind: RelationKind.NotEqual } n && own.Any(o =>
                o.Condition is Condition.Relation { Kind: RelationKind.Less or RelationKind.Greater } s && s.Left.Equals(n.Left) && s.Right.Equals(n.Right)));
            if (particular is { IsZero: false })
            {
                _log.Add(("Particular solution", particular, _right is not null ? "undetermined coefficients" : "variation of the constants"));
            }

            _log.Add((own.Count == 0 ? "General solution, checked by substitution" : $"General solution for {string.Join(", ", own.Select(r => r.Condition))}, checked by substitution", y, "linear equation"));
            results.Add(template with { Solutions = [y], Requirements = [.. own], Status = SolutionStatus.Complete });
        }
        if (results.Count == 0)
        {
            return null;
        }

        return all ? results : results.Select(r => r with { Status = SolutionStatus.Partial }).ToList();
    }

    // ---- characteristic equation ------------------------------------------------------------------------

    private List<Case>? Cases(Poly p, Poly scale, List<Requirement> needs)
    {
        var factors = Factors(p).Where(f => f.Factor.DegreeIn(0) > 0).ToList();
        var cases = new List<Case> { new([.. needs], [], [], p, scale) };
        foreach (var (factor, multiplicity) in factors.Select(f => (f.Factor, f.Multiplicity)))
        {
            if (factor.DegreeIn(0) > 2)
            {
                if (HigherModes(factor, multiplicity) is not { } kinds || cases.Count * kinds.Count > 9)
                {
                    return null;
                }

                cases = [.. cases.SelectMany(s => kinds.Select(k =>
                {
                    var own = new List<Requirement>(s.Needs);
                    foreach (var r in k.Needs) { if (!own.Any(o => o.Condition.Equals(r.Condition))) { own.Add(r); } } return s with { Needs = [.. own], Modes = s.Modes.AddRange(k.Modes), Factors = s.Factors.Add(factor) };
                }))];
                continue;
            }
            var (a, b, c) = (Coefficient(factor, 2), Coefficient(factor, 1), Coefficient(factor, 0));
            if (a.IsZero)
            {
                var root = Back(Ratio.Of(-c, b));
                cases = cases.Select(s => s with { Modes = s.Modes.Add(new(root, null, multiplicity)), Factors = s.Factors.Add(factor) }).ToList();
                continue;
            }
            var split = Discriminant(a, b, c);
            var (half, open, sign) = (split.Half, split.Open, split.Sign);
            Expression Root(int s) => split.Root(s);
            Mode[] Modes(int s) => s switch
            {
                > 0 => [new((half + Root(1)).Tidy(), null, multiplicity), new((half - Root(1)).Tidy(), null, multiplicity)],
                < 0 => [new(half, Root(-1), multiplicity)],
                _ => [new(half, null, 2 * multiplicity)],
            };
            var (distinct, signs) = (split.Distinct, split.Signs);
            if (cases.Count * signs.Length > 9)
            {
                return null;
            }

            var next = new List<Case>();
            foreach (var old in cases)
            {
                foreach (int s in signs)
                {
                    var own = new List<Requirement>(old.Needs);
                    if (!open.IsConstant)
                    {
                        Add(own, open, s == 0 ? RelationKind.Equal : s == sign ? RelationKind.Greater : RelationKind.Less, "discriminant");
                    }

                    if (s != 0)
                    {
                        foreach (var d in distinct)
                        {
                            if (!own.Any(o => o.Condition.Equals(d.Condition)))
                            {
                                own.Add(d);
                            }
                        }
                    }

                    var (num, den) = (old.Num, old.Den);
                    var shown = factor;
                    if (s == 0)
                    {
                        shown = a * 2 * _ring.Variable(Lambda) + b;
                        // a (lambda + b/2a)^2 instead of the factor: the same equation where D = 0
                        num = MultivariatePolynomials.DivideExact(num, factor.Power(multiplicity)) * shown.Power(2 * multiplicity);
                        den *= (a * 4).Power(multiplicity);
                    }
                    next.Add(new([.. own], old.Modes.AddRange(Modes(s)), old.Factors.Add(shown), num, den));
                }
            }

            cases = next;
        }
        // common roots of different factors would need more powers of x
        var separate = new List<Case>();
        foreach (var c in cases)
        {
            var own = new List<Requirement>(c.Needs);
            bool possible = true;
            for (int i = 0; i < c.Factors.Length; i++)
            {
                for (int j = 0; j < i; j++)
                {
                    var common = Resultant(c.Factors[i], c.Factors[j]);
                    if (common is null)
                    {
                        return null;
                    }

                    possible &= !common.IsZero;                      // two discriminants 0 with the same double root: excluded by the other cases
                    Need(own, common, "different roots");
                }
            }

            if (possible)
            {
                separate.Add(c with { Needs = [.. own] });
            }
        }
        return separate;
    }

    /// <summary>
    /// The modes of $a\lambda^3 + c$ and $a\lambda^4 + b\lambda^2 + c$ by the signs of the parameters. With $p = c/a$, $q = b/a$ and
    /// $D = b^2 - 4ac$ the squares $\mu = \lambda^2$ are real for $D \gt 0$; for $D \lt 0$ the roots are $\pm\alpha \pm i\beta$ with
    /// $\alpha^2 = \frac12(\sqrt p - \frac q2)$ and $\beta^2 = \frac12(\sqrt p + \frac q2)$. The values with $c = 0$ or $D = 0$ are excluded.
    /// </summary>
    private List<(List<Requirement> Needs, Mode[] Modes)>? HigherModes(Poly factor, int multiplicity)
    {
        int degree = factor.DegreeIn(0);
        if (degree > 4 || !Coefficient(factor, 1).IsZero || !Coefficient(factor, 3).IsZero && degree == 4 || !Coefficient(factor, 2).IsZero && degree == 3)
        {
            return null;
        }

        var (a, b, c) = (Coefficient(factor, degree), Coefficient(factor, 2), Coefficient(factor, 0));
        var basic = new List<Requirement>();
        Need(basic, c, "different roots");
        Expression p = Back(Ratio.Of(c, a)), q = Back(Ratio.Of(b, a));
        Expression Number(int n, int d = 1) => Expression.Constant(new Rational(n, d));
        Mode Real(Expression root) => new(root.Tidy(), null, multiplicity);
        Mode Wave(Expression re, Expression im) => new(re.Tidy(), im.Tidy(), multiplicity);
        if (degree == 3)
        {
            var r = Expression.Function("cbrt", (-p).Tidy());
            return [(basic, [Real(r), Wave(-r / 2, Expression.Sqrt(Number(3)) / 2 * r)])];
        }

        var d = b * b - a * c * 4;
        var found = new List<(List<Requirement>, Mode[])>();
        void Case(Mode[] modes, params (Poly P, int Sign)[] signs)
        {
            var needs = new List<Requirement>(basic);
            foreach (var (value, wanted) in signs)
            {
                var (sign, open) = SignParts(value);
                if (open.IsConstant)
                {
                    if (sign != wanted)
                    {
                        return;
                    }
                }
                else
                {
                    Add(needs, open, sign == wanted ? RelationKind.Greater : RelationKind.Less, "type of the roots");
                }
            }
            found.Add((needs, modes));
        }
        if (b.IsZero)
        {
            Expression side = Expression.Pow((p / 4).Tidy(), Number(1, 4)), r = Expression.Pow((-p).Tidy(), Number(1, 4));
            Case([Wave(side, side), Wave(-side, side)], (a * c, 1));
            Case([Real(r), Real(-r), Wave(Zero, r)], (a * c, -1));
            return found;
        }
        var w = Expression.Sqrt(Back(Ratio.Of(d, a * a * 4)));
        Expression upper = -q / 2 + w, lower = -q / 2 - w;           // the two values of mu
        Expression Root(Expression e) => Expression.Sqrt(e.Tidy());
        Case([Real(Root(upper)), Real(-Root(upper)), Wave(Zero, Root(-lower))], (a * c, -1));
        Case([Wave(Zero, Root(-upper)), Wave(Zero, Root(-lower))], (a * c, 1), (a * b, 1), (d, 1));
        Case([Real(Root(upper)), Real(-Root(upper)), Real(Root(lower)), Real(-Root(lower))], (a * c, 1), (a * b, -1), (d, 1));
        Expression alpha = Root((Expression.Sqrt(p) - q / 2) / 2), beta = Root((Expression.Sqrt(p) + q / 2) / 2);
        Case([Wave(alpha, beta), Wave(-alpha, beta)], (a * c, 1), (d, -1));
        return found;
    }

    // the sign of the factors with a known sign, and the product of the others with an odd exponent
    private (int Sign, Poly Open) SignParts(Poly p)
    {
        if (p.IsZero)
        {
            return (0, _ring.One);
        }

        var parts = MultivariatePolynomials.Factor(p);
        int sign = SignOf(parts.Unit);
        var open = _ring.One;
        foreach (var f in parts.Factors.Where(f => f.Multiplicity % 2 == 1))
        {
            if (Sign(f.Factor) is { } known)
            {
                sign *= known;
            }
            else
            {
                open *= f.Factor;
            }
        }

        return (sign, open);
    }

    // e^(alpha t) with t = x or t = ln x
    private Expression Growth(Expression alpha, bool euler)
        => alpha.IsZero ? One : euler ? Expression.Pow(_x, alpha) : Expression.Exp((alpha * _x).Tidy());

    private Expression Homogeneous(ImmutableArray<Mode> modes, bool euler)
    {
        int n = modes.Sum(m => m.Beta is null ? m.Count : 2 * m.Count), next = 0;
        Expression Constant() => Expression.Symbol(n == 1 ? "C" : $"C{++next}");
        Expression t = euler ? Expression.Ln(_x) : _x;
        Expression sum = Zero;
        foreach (var m in modes)
        {
            var growth = Growth(m.Alpha, euler);
            Expression inner = Zero;
            Expression Power(int j) => j == 0 ? One : j == 1 ? t : Expression.Pow(t, j);
            for (int j = 0; j < m.Count; j++)
            {
                if (m.Beta is null)
                {
                    inner += Constant() * Power(j);
                }
                else
                {
                    var angle = (m.Beta * t).Tidy();
                    inner += Power(j) * (Constant() * Expression.Cos(angle) + Constant() * Expression.Sin(angle));
                }
            }
            sum += growth * inner;
        }
        return sum.Tidy();
    }

    // ---- right-hand side ----------------------------------------------------------------------------------

    private List<Wave>? Waves(Expression g)
    {
        var list = new List<Wave>();
        foreach (var term in Terms(g))
        {
            if (term.IsZero)
            {
                continue;
            }

            Expression alpha = Zero, polynomial = One, constant = One;
            Expression? angle = null;
            bool sine = false;
            (Expression Rate, Expression Offset)? Line(Expression e)
                => PolynomialSystems.CoefficientList(e, _x.Name) is { Count: <= 2 } c ? (c.Count == 2 ? c[1] : Zero, c[0]) : null;
            foreach (var (part, below) in Product(term, false))
            {
                var factor = WithoutLogarithm(part);
                if (!factor.DependsOn(_x.Name))
                {
                    constant = below ? constant / factor : constant * factor;
                }
                else if (factor is FunctionExpression { FunctionName: KnownFunctions.Exp } e)
                {
                    if (Line(e.Argument) is not { } l)
                    {
                        return null;
                    }

                    alpha = below ? alpha - l.Rate : alpha + l.Rate;
                    if (!l.Offset.IsZero)
                    {
                        constant *= Expression.Exp(below ? -l.Offset : l.Offset);
                    }
                }
                else if (factor is PowerExpression { Base: FunctionExpression { FunctionName: KnownFunctions.Exp } root, Exponent: var n } && !n.DependsOn(_x.Name))
                {
                    if (Line(root.Argument) is not { } l || !l.Offset.IsZero)
                    {
                        return null;
                    }

                    alpha = below ? alpha - n * l.Rate : alpha + n * l.Rate;
                }
                else if (below)
                {
                    return null;
                }
                else if (factor is FunctionExpression { FunctionName: KnownFunctions.Cos or KnownFunctions.Sin } c && angle is null)
                {
                    (angle, sine) = (c.Argument, c.FunctionName == KnownFunctions.Sin);
                }
                else
                {
                    polynomial *= factor;
                }
            }
            if (PolynomialSystems.CoefficientList(polynomial.Tidy(), _x.Name) is not { } p)
            {
                return null;
            }

            Expression beta = Zero, cos = One, sin = Zero;
            if (angle is not null)
            {
                if (Line(angle) is not { } l)
                {
                    return null;
                }

                beta = l.Rate;
                if (!l.Offset.IsZero)
                {
                    (cos, sin) = (Expression.Cos(l.Offset), Expression.Sin(l.Offset));
                }

                if (sine)
                {
                    (cos, sin) = (sin, -cos);                 // sin u = Re(-i e^(iu))
                }
            }
            list.Add(new(alpha.Tidy(), beta.Tidy(), [.. p.Select(c => ((c * constant * cos).Tidy(), (c * constant * sin).Tidy()))]));
        }
        return list;
    }

    // ln(e^u) = u, after x = e^t
    private static Expression WithoutLogarithm(Expression e) => e switch
    {
        FunctionExpression { FunctionName: KnownFunctions.Ln, Argument: FunctionExpression { FunctionName: KnownFunctions.Exp } inner } => inner.Argument,
        PowerExpression p when WithoutLogarithm(p.Base) is var b && !ReferenceEquals(b, p.Base) => Expression.Pow(b, p.Exponent),
        _ => e,
    };

    private static IEnumerable<Expression> Terms(Expression e) => e switch
    {
        AddExpression a => Terms(a.Left).Concat(Terms(a.Right)),
        SubtractExpression s => Terms(s.Left).Concat(Terms(s.Right).Select(t => -t)),
        NegateExpression { Operand: AddExpression or SubtractExpression } n => Terms(n.Operand).Select(t => -t),
        _ => [e],
    };

    private static IEnumerable<(Expression Factor, bool Below)> Product(Expression e, bool below) => e switch
    {
        MultiplyExpression m => Product(m.Left, below).Concat(Product(m.Right, below)),
        DivideExpression d => Product(d.Left, below).Concat(Product(d.Right, !below)),
        NegateExpression n => Product(n.Operand, below).Append((Expression.Constant(Rational.NegativeOne), false)),
        _ => [(e, below)],
    };

    // L(x^m e^(zx)) = e^(zx) * sum_i m!/(m-i)! p_i x^(m-i) with p_i = P^(i)(z) / i!
    private Expression? Particular(Case c, List<Requirement> needs, bool euler)
    {
        if (_right is null)
        {
            return null;
        }

        Expression sum = Zero, t = euler ? Expression.Ln(_x) : _x;
        var none = new Ratio(_ring.Zero, _ring.One);
        int order = c.Num.DegreeIn(0);
        foreach (var w in _right)
        {
            var z = new Pair(Parse(w.Alpha), Parse(w.Beta));
            var p = new Pair[order + 1];
            for (int i = 0; i <= order; i++)
            {
                var value = new Pair(none, none);                    // Horner's scheme for P^(i) / i!
                for (int k = order; k >= i; k--)
                {
                    value = value * z + new Pair(Ratio.Of(Coefficient(c.Num, k) * Binomial(k, i), c.Den), none);
                }

                p[i] = new(Vanishes(value.Re) ? none : value.Re, Vanishes(value.Im) ? none : value.Im);
            }
            int s = Array.FindIndex(p, v => !v.Re.IsZero || !v.Im.IsZero);
            Need(needs, p[s].Im.IsZero ? p[s].Re.N : p[s].Re.IsZero ? p[s].Im.N
                : (p[s].Re * p[s].Re + p[s].Im * p[s].Im).N, "no resonance");
            int n = w.C.Length - 1;
            var b = new Pair[n + s + 1];
            for (int j = n; j >= 0; j--)
            {
                var rest = new Pair(Parse(w.C[j].Re), Parse(w.C[j].Im));
                for (int m = j + s + 1; m <= n + s; m++)
                {
                    if (m - j <= order)
                    {
                        rest -= b[m] * p[m - j] * Falling(m, j);
                    }
                }

                b[j + s] = rest / (p[s] * Falling(j + s, j));
            }
            Expression inner = Zero;
            var angle = (w.Beta * t).Tidy();
            for (int m = s; m <= n + s; m++)
            {
                Expression power = m == 0 ? One : m == 1 ? t : Expression.Pow(t, m);
                inner += Back(b[m].Re) * power * (w.Beta.IsZero ? One : Expression.Cos(angle));
                if (!w.Beta.IsZero && !b[m].Im.IsZero)
                {
                    inner += Back(-b[m].Im) * power * Expression.Sin(angle);
                }
            }
            sum += Growth(w.Alpha, euler) * inner;
        }
        return sum.Tidy();

        static Rational Binomial(int n, int k)
        {
            Rational r = Rational.One;
            for (int i = 1; i <= k; i++)
            {
                r = r * (n - k + i) / i;
            }

            return r;
        }
        Pair Falling(int m, int j)
        {
            Rational r = Rational.One;
            for (int i = j + 1; i <= m; i++)
            {
                r *= i;
            }

            return new(new(_ring.Constant(r), _ring.One), none);
        }
    }

    // ---- check ------------------------------------------------------------------------------------------------

    // the residual at three sets of values that satisfy the conditions; null if no such values were found
    private bool? Check(Expression y, Case c, List<Requirement> needs, bool euler, Expression given)
    {
        if (OdeSolver.HasIntegral(y))
        {
            return false;
        }

        int order = c.Num.DegreeIn(0);
        var a = Enumerable.Range(0, order + 1).Select(k => (Back(Coefficient(c.Num, k)) / Back(c.Den)).Tidy()).ToArray();
        Expression residual = -given, d = y;
        using (Steps.Suppress())
        {
            for (int k = 0; k <= order; k++)
            {
                residual += a[k] * d;                                 // with t = ln x: d/dt = x d/dx
                if (k < order)
                {
                    d = euler ? _x * d.Differentiate(_x.Name) : d.Differentiate(_x.Name);
                }
            }
        }

        var names = residual.GetSymbols().Concat(needs.SelectMany(n => n.Condition.Symbols)).Where(s => s.ToString() != _x.Name)
            .Select(s => new VariableExpression(s)).DistinctBy(v => v.Name).ToList();
        var random = new Random(20261213);
        int good = 0;
        for (int attempt = 0; attempt < 600 && good < 3; attempt++)
        {
            var values = new Dictionary<string, Rational> { [_x.Name] = new Rational(random.Next(3, 30), 16) };
            foreach (var v in names)
            {
                var value = new Rational(random.Next(1, 60), random.Next(1, 12));
                values[v.Name] = attempt % 3 == 2 && random.Next(2) == 0 ? -value : value;
                if (!v.EffectiveDomain.Contains(values[v.Name]))
                {
                    values[v.Name] = Rational.Ceiling(value);
                }
            }
            if (c.Needs.Where(n => n.Condition is Condition.Relation { Kind: not RelationKind.Equal }).Concat(needs.Except(c.Needs))
                .Any(n => !Holds(n.Condition, values)))
            {
                continue;
            }

            try
            {
                var at = residual.Evaluate(EvaluationContext.From(values).WithDigits(60));
                var size = Rational.One + Rational.Abs((a[^1] * d).Evaluate(EvaluationContext.From(values).WithDigits(60)));
                if (Rational.Abs(at) > size / Rational.Pow(10, 25))
                {
                    return false;
                }

                good++;
            }
            catch (Exception ex) when (ex is ArithmeticException or ArgumentException or InvalidOperationException) { }
        }
        return good == 3 ? true : null;
    }

    private static bool Holds(Condition c, Dictionary<string, Rational> values)
    {
        try { return c.Holds(EvaluationContext.From(values)); }
        catch (Exception ex) when (ex is ArithmeticException or ArgumentException or InvalidOperationException) { return false; }
    }
}
