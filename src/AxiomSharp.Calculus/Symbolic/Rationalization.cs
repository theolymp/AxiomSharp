using System.Numerics;
using AxiomSharp.Calculus.Risch;
using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Solving;

namespace AxiomSharp.Calculus;

/// <summary>
/// Substitutions that turn an integrand into a rational function or a simpler one: $\tan\frac x2$, $\sin x$, $\cos x$ and $\tan x$ for rational functions of the
/// trigonometric functions, $t^n = \frac{ax+b}{cx+d}$ for roots, $u = x^k$, $u = e^{cx}$, $u = \ln x$, and the exact reduction of $\int R(x, \sqrt{ax^2+bx+c})\,dx$.
/// </summary>
internal static class Rationalization
{
    private static readonly Expression Zero = Expression.Constant(Rational.Zero), One = Expression.Constant(Rational.One);
    private static Expression C(Rational v) => Expression.Constant(v);

    /// <summary>A quotient of polynomials over $\mathbb Q$ in lowest terms.</summary>
    private readonly record struct Fraction(Polynomial<Rational> N, Polynomial<Rational> D)
    {
        public static Fraction Of(Polynomial<Rational> n, Polynomial<Rational> d)
        {
            if (d.IsZero)
            {
                throw new DivideByZeroException();
            }

            var (p, q) = RationalFunctions.Reduce(n, d);
            return new(p, q);
        }
        public static Fraction Of(Rational c) => new(Polynomial.Of(c), Polynomial.Of(1));
        public static readonly Fraction X = new(Polynomial.X, Polynomial.Of(1));
        public bool IsZero => N.IsZero;
        public static Fraction operator +(Fraction a, Fraction b) => Of(a.N * b.D + b.N * a.D, a.D * b.D);
        public static Fraction operator -(Fraction a, Fraction b) => Of(a.N * b.D - b.N * a.D, a.D * b.D);
        public static Fraction operator *(Fraction a, Fraction b) => Of(a.N * b.N, a.D * b.D);
        public static Fraction operator /(Fraction a, Fraction b) => Of(a.N * b.D, a.D * b.N);
        public Expression At(Expression u) => (N.ToExpression(u) / D.ToExpression(u)).Tidy();
    }

    /// <summary>$A + By$ with $y^2 = q(u)$.</summary>
    private sealed record Pair(Fraction A, Fraction B, Fraction Q)
    {
        private Pair Of(Fraction a, Fraction b) => new(a, b, Q);
        public Pair Plus(Pair o) => Of(A + o.A, B + o.B);
        public Pair Minus(Pair o) => Of(A - o.A, B - o.B);
        public Pair Times(Pair o) => Of(A * o.A + B * o.B * Q, A * o.B + B * o.A);
        public Pair Over(Pair o)
        {
            var norm = o.A * o.A - o.B * o.B * Q;
            var top = Times(Of(o.A, Fraction.Of(0) - o.B));
            return Of(top.A / norm, top.B / norm);
        }
        public Pair Constant(Rational c) => Of(Fraction.Of(c), Fraction.Of(0));
        public Pair Power(int n)
        {
            if (n < 0)
            {
                return Constant(1).Over(Power(-n));
            }

            var r = Constant(1);
            for (int i = 0; i < n; i++)
            {
                r = r.Times(this);
            }

            return r;
        }
    }

    // e with the atoms given by the caller; null if something else occurs
    private static Pair? Evaluate(Expression e, Pair like, Func<Expression, Pair?> atom)
    {
        if (atom(e) is { } known)
        {
            return known;
        }

        Pair? Both(Expression l, Expression r, Func<Pair, Pair, Pair> f) => Evaluate(l, like, atom) is { } a && Evaluate(r, like, atom) is { } b ? f(a, b) : null;
        return e switch
        {
            ConstantExpression c => like.Constant(c.Value),
            AddExpression a => Both(a.Left, a.Right, (p, q) => p.Plus(q)),
            SubtractExpression s => Both(s.Left, s.Right, (p, q) => p.Minus(q)),
            MultiplyExpression m => Both(m.Left, m.Right, (p, q) => p.Times(q)),
            DivideExpression d => Both(d.Left, d.Right, (p, q) => p.Over(q)),
            NegateExpression n => Evaluate(n.Operand, like, atom) is { } v ? like.Constant(0).Minus(v) : null,
            PowerExpression { Exponent: ConstantExpression { Value: { IsInteger: true } k } } p when BigInteger.Abs(k.Numerator) <= 24
                => Evaluate(p.Base, like, atom) is { } b ? b.Power((int)k.Numerator) : null,
            _ => null,
        };
    }

    /// <summary>The expression with every node replaced for which <paramref name="f"/> gives a replacement, from the top down.</summary>
    internal static Expression Replace(Expression e, Func<Expression, Expression?> f)
    {
        if (f(e) is { } r)
        {
            return r;
        }

        var children = e.GetChildren();
        return children.Count == 0 ? e : e.WithChildren([.. children.Select(c => Replace(c, f))]);
    }

    internal static IEnumerable<Expression> Nodes(Expression e) => e.GetChildren().SelectMany(Nodes).Prepend(e);

    private static string Fresh(Expression f, string x)
        => new[] { "t", "u", "w", "v" }.First(n => n != x && !f.GetVariables().Contains(n) || n == "v");

    /// <summary>An antiderivative by one of the substitutions, or <c>null</c>. <paramref name="find"/> integrates the transformed integrand.</summary>
    public static Expression? TryIntegrate(Expression f, string x, Func<Expression, string, Expression?> find)
    {
        try
        {
            return Trigonometric(f, x, find) ?? PowerOfX(f, x, find) ?? QuadraticRoot(f, x, find) ?? RootOfQuotient(f, x, find) ?? OtherVariable(f, x, find);
        }
        catch (Exception e) when (e is ArithmeticException or NotSupportedException) { return null; }
    }

    private static Expression Record(string rule, Expression substitution, Expression f, Expression F, string x)
    {
        if (Steps.IsRecording)
        {
            Steps.AddFormula(rule, $"\\int {f.ToLatex()}\\,d{x} = {F.ToLatex()}", "substitution");
        }

        return F;
    }

    // ---- R(sin, cos) ---------------------------------------------------------------------------------

    /// <summary>The common argument $g$ of proportional arguments $\theta_i = k_i g$ with integers $k_i$.</summary>
    internal static (Expression Base, Func<Expression, int> Multiple)? CommonArgument(IReadOnlyList<Expression> arguments, string x)
    {
        var first = arguments[0];
        var ratios = new Dictionary<Expression, Rational>();
        foreach (var a in arguments)
        {
            if (a.Equals(first)) { ratios[a] = Rational.One; continue; }
            if (PolynomialSystems.Normal(a / first) is not ConstantExpression { Value: var r } || r.IsZero)
            {
                return null;
            }

            ratios[a] = r;
        }
        var lcm = ratios.Values.Aggregate(BigInteger.One, (l, r) => l / BigInteger.GreatestCommonDivisor(l, r.Denominator) * r.Denominator);
        var gcd = ratios.Values.Aggregate(BigInteger.Zero, (g, r) => BigInteger.GreatestCommonDivisor(g, (r * new Rational(lcm)).Numerator));
        var unit = new Rational(gcd, lcm);
        if (ratios.Values.Any(r => Rational.Abs(r / unit) > 12))
        {
            return null;
        }

        return ((C(unit) * first).Tidy(), a => (int)(ratios[a] / unit).Numerator);
    }

    internal static bool IsTrigonometric(Expression e) => e is FunctionExpression { FunctionName: KnownFunctions.Sin or KnownFunctions.Cos or KnownFunctions.Tan or KnownFunctions.Cot or KnownFunctions.Sec or KnownFunctions.Csc };

    private static Expression? Trigonometric(Expression f, string x, Func<Expression, string, Expression?> find)
    {
        var arguments = Nodes(f).Where(e => IsTrigonometric(e) && e.DependsOn(x)).Select(e => ((FunctionExpression)e).Argument).Distinct().ToList();
        if (arguments.Count == 0 || CommonArgument(arguments, x) is not var (g, multiple))
        {
            return null;
        }

        var slope = g.Differentiate(x).Tidy();
        if (slope.DependsOn(x) || slope.IsZero)
        {
            return null;
        }

        Pair? Value(Pair sine, Pair cosine) => Evaluate(f, sine, e =>
        {
            if (!IsTrigonometric(e) || !e.DependsOn(x))
            {
                return null;
            }

            var fn = (FunctionExpression)e;
            int k = multiple(fn.Argument);
            var (s, c) = (sine.Constant(0), sine.Constant(1));
            for (int i = 0; i < Math.Abs(k); i++)
            {
                (s, c) = (s.Times(cosine).Plus(c.Times(sine)), c.Times(cosine).Minus(s.Times(sine)));
            }

            if (k < 0)
            {
                s = s.Constant(0).Minus(s);
            }

            return fn.FunctionName switch
            {
                "sin" => s,
                "cos" => c,
                "tan" => s.Over(c),
                "cot" => c.Over(s),
                "sec" => s.Constant(1).Over(c),
                _ => s.Constant(1).Over(s),
            };
        });
        var (zero, one, u) = (Fraction.Of(0), Fraction.Of(1), Fraction.X);
        var circle = one - u * u;
        string name = Fresh(f, x);
        var v = Expression.Variable(name);
        Expression? Finish(Fraction integrand, Expression back, string rule)
        {
            if (find(integrand.At(v), name) is not { } F)
            {
                return null;
            }

            if (back is FunctionExpression { FunctionName: KnownFunctions.Tan, Argument: var h })
            {
                if (Continuous(F, name, h) is not { } smooth)
                {
                    return null;
                }

                F = smooth;
            }
            return Record(rule, back, f, (F.Substitute(name, back) / slope).Tidy(), x);
        }
        // odd in the sine: u = cos; odd in the cosine: u = sin; unchanged if both change their sign: u = tan
        if (Value(new(zero, one, circle), new(u, zero, circle)) is not { } byCosine)
        {
            return null;
        }

        if (byCosine.A.IsZero && Finish(zero - byCosine.B, Expression.Cos(g), $"Substitution {name} = cos") is { } c1)
        {
            return c1;
        }

        if (Value(new(u, zero, circle), new(zero, one, circle)) is { A.IsZero: true } bySine && Finish(bySine.B, Expression.Sin(g), $"Substitution {name} = sin") is { } c2)
        {
            return c2;
        }

        var square = one / (one + u * u);
        if (Value(new(zero, u, square), new(zero, one, square)) is { B.IsZero: true } byTangent
            && Finish(byTangent.A * square, Expression.Function("tan", g), $"Substitution {name} = tan") is { } c3)
        {
            return c3;
        }

        var half = Value(new((u + u) * square, zero, one), new(circle * square, zero, one))!;
        return Finish(half.A * (square + square), Expression.Function("tan", (g / 2).Tidy()), $"Substitution {name} = tan of the half angle");
    }

    /// <summary>
    /// $F(u)$ for $u = \tan h$ without the jumps at the poles of the tangent: with $p = \frac{\alpha + \gamma}{2}$, $r = \frac{\gamma - \alpha}{2}$, $q = \frac\beta2$ and
    /// $w = \sqrt{p^2 - q^2 - r^2}$ the function $\arctan\frac{2\alpha u + \beta}{2w}$ differs from $h + \arctan\frac{q\cos 2h - r\sin 2h}{p + w + r\cos 2h + q\sin 2h}$ by a
    /// constant on every branch, and the second form is continuous. <c>null</c> if a jump remains.
    /// </summary>
    private static Expression? Continuous(Expression F, string u, Expression h)
    {
        var twice = (2 * h).Tidy();
        F = Replace(F, e =>
        {
            if (e is not FunctionExpression { FunctionName: "arctan" or KnownFunctions.Atan, Argument: var a } || !a.DependsOn(u))
            {
                return null;
            }

            if (PolynomialSystems.CoefficientList(a, u) is not { Count: 2 } c || c.Any(k => k.GetVariables().Count > 0))
            {
                return null;
            }
            // (c₁u + c₀)/1 = (2αu + β)/(2w) with w = 1/2
            bool negative = c[1].Evaluate().IsNegative;
            Expression alpha = (negative ? -c[1] : c[1]) / 2, beta = negative ? -c[0] : c[0];
            var gamma = (1 + beta * beta) / (4 * alpha);
            var (p, r, q) = (PolynomialSystems.Normal((alpha + gamma) / 2), PolynomialSystems.Normal((gamma - alpha) / 2), (beta / 2).Tidy());
            var top = (q * Expression.Cos(twice) - r * Expression.Sin(twice)).Tidy();
            var value = top.IsZero ? h : h + Expression.Atan((top / (p + C(new(1, 2)) + r * Expression.Cos(twice) + q * Expression.Sin(twice))).Tidy());
            return negative ? -value : value;
        });
        // compare both sides of a pole, in h as the variable
        var angle = Expression.Variable("h__");
        var g = Replace(F, e => e.Equals(h) ? angle : e.Equals(twice) ? 2 * angle : null).Substitute(u, Expression.Function("tan", angle));
        var pole = RationalMath.Pi(30) / 2;
        var step = new Rational(1, 100_000_000);
        try
        {
            var (below, above) = (g.Evaluate(angle.Is(pole - step)), g.Evaluate(angle.Is(pole + step)));
            var (far, beyond) = (g.Evaluate(angle.Is(pole - 2 * step)), g.Evaluate(angle.Is(pole + 2 * step)));
            // a singularity of the integrand at the pole moves the values, a jump does not
            bool regular = Rational.Abs(below - far) < new Rational(1, 100_000) && Rational.Abs(above - beyond) < new Rational(1, 100_000);
            if (regular && Rational.Abs(above - below) > new Rational(1, 10_000))
            {
                return null;
            }
        }
        catch (Exception e) when (e is ArithmeticException or ArgumentException or InvalidOperationException or NotSupportedException) { }
        return F;
    }

    // ---- u = x^k ----------------------------------------------------------------------------------------

    internal static bool IsRoot(Expression e, string x, out Expression radicand, out Rational exponent)
    {
        (radicand, exponent) = e switch
        {
            PowerExpression { Exponent: ConstantExpression { Value: { IsInteger: false } q } } p => (p.Base, q),
            FunctionExpression { FunctionName: KnownFunctions.Sqrt, Argument: var a } => (a, new Rational(1, 2)),
            FunctionExpression { FunctionName: KnownFunctions.Cbrt, Argument: var a } => (a, new Rational(1, 3)),
            _ => (Zero, Rational.Zero),
        };
        return radicand.DependsOn(x);
    }

    private static Expression? PowerOfX(Expression f, string x, Func<Expression, string, Expression?> find)
    {
        if (!Nodes(f).Any(e => e is FunctionExpression && e.DependsOn(x) || IsRoot(e, x, out _, out _)))
        {
            return null;
        }

        string name = Fresh(f, x);
        var u = Expression.Variable(name);
        foreach (int k in new[] { 6, 5, 4, 3, 2 })
        {
            // e = x^r g(x^k) with 0 <= r < k
            (int R, Expression G)? Split(Expression e)
            {
                if (!e.DependsOn(x))
                {
                    return (0, e);
                }

                (int, Expression) Reduced(int r, Expression g)
                {
                    int rest = ((r % k) + k) % k, whole = (r - rest) / k;   // r = whole·k + rest exactly
                    return (rest, whole == 0 ? g : g * Expression.Pow(u, C(whole)));
                }
                switch (e)
                {
                    case VariableExpression: return (1, One);
                    case NegateExpression n: return Split(n.Operand) is var (r0, g0) ? (r0, -g0) : null;
                    case AddExpression or SubtractExpression:
                        var parts = e.GetChildren().Select(Split).ToArray();
                        if (parts[0] is not var (ra, ga) || parts[1] is not var (rb, gb) || ra != rb)
                        {
                            return null;
                        }

                        return (ra, e is AddExpression ? ga + gb : ga - gb);
                    case MultiplyExpression m: return Split(m.Left) is var (r1, g1) && Split(m.Right) is var (r2, g2) ? Reduced(r1 + r2, g1 * g2) : null;
                    case DivideExpression d: return Split(d.Left) is var (r3, g3) && Split(d.Right) is var (r4, g4) ? Reduced(r3 - r4, g3 / g4) : null;
                    case PowerExpression { Exponent: ConstantExpression { Value: var q } } p:
                        if (Split(p.Base) is not var (r5, g5))
                        {
                            return null;
                        }

                        if (q.IsInteger && BigInteger.Abs(q.Numerator) < 100)
                        {
                            return Reduced(r5 * (int)q.Numerator, Expression.Pow(g5, p.Exponent));
                        }

                        return r5 == 0 ? (0, Expression.Pow(g5, p.Exponent)) : null;
                    case FunctionExpression fn when fn.GetType() == typeof(FunctionExpression):
                        return Split(fn.Argument) is (0, var a) ? (0, new FunctionExpression(fn.FunctionName, a)) : null;
                    default: return null;
                }
            }
            if (Split(f) is not var (r, g) || r != k - 1)
            {
                continue;
            }

            if (find((g / k).Tidy(), name) is { } F)
            {
                return Record($"Substitution {name} = x^{k}", u, f, F.Substitute(name, Expression.Pow(Expression.Variable(x), k)).Tidy(), x);
            }
        }
        return null;
    }

    // ---- roots ------------------------------------------------------------------------------------------

    private static Expression? RootOfQuotient(Expression f, string x, Func<Expression, string, Expression?> find)
    {
        var roots = Nodes(f).Select(e => (Is: IsRoot(e, x, out var b, out var q), Base: b, Exponent: q)).Where(r => r.Is).Distinct().ToList();
        foreach (var radicand in roots.Select(r => r.Base).Distinct())
        {
            if (!RationalFunctions.TryParse(radicand, x, out var n, out var d) || n.Degree > 1 || d.Degree > 1)
            {
                continue;
            }

            var lcm = roots.Where(r => r.Base.Equals(radicand)).Aggregate(BigInteger.One, (l, r) => l / BigInteger.GreatestCommonDivisor(l, r.Exponent.Denominator) * r.Exponent.Denominator);
            if (lcm > 12)
            {
                continue;
            }

            string name = Fresh(f, x);
            var t = Expression.Variable(name);
            var tn = Polynomial.X.Pow((int)lcm);
            // t^n = (ax + b)/(cx + d): x = (d t^n - b)/(a - c t^n)
            var value = Fraction.Of(tn * d[0] - Polynomial.Of(n[0]), Polynomial.Of(n[1]) - tn * d[1]);
            var slope = Fraction.Of(value.N.Derivative() * value.D - value.N * value.D.Derivative(), value.D * value.D);
            var inner = value.At(t);
            var g = Replace(f, e => IsRoot(e, x, out var b, out var q) && b.Equals(radicand) ? Expression.Pow(t, C(q * new Rational(lcm))) : e is VariableExpression w && w.Name == x ? inner : null);
            var integrand = (g * slope.At(t)).Tidy();
            if (RationalFunctions.TryParse(integrand, name, out var top, out var bottom))
            {
                integrand = Fraction.Of(top, bottom).At(t);
            }
            // ln(t^n) = n ln t for the root t
            integrand = Replace(integrand, e => e is FunctionExpression { FunctionName: KnownFunctions.Ln, Argument: PowerExpression { Base: VariableExpression w, Exponent: ConstantExpression k } } && w.Name == name
                ? k * Expression.Ln(t) : null).Tidy();
            if (find(integrand, name) is not { } F)
            {
                continue;
            }

            var root = lcm == 2 ? Expression.Sqrt(radicand) : lcm == 3 ? Expression.Function("cbrt", radicand) : Expression.Pow(radicand, C(new Rational(1, lcm)));
            return Record($"Substitution {name}^{lcm} = radicand", root, f, F.Substitute(name, root).Tidy(), x);
        }
        return null;
    }

    private static Expression? QuadraticRoot(Expression f, string x, Func<Expression, string, Expression?> find)
    {
        var roots = Nodes(f).Select(e => (Is: IsRoot(e, x, out var b, out var q), Base: b, Exponent: q)).Where(r => r.Is).ToList();
        if (roots.Count == 0 || roots.Any(r => !r.Base.Equals(roots[0].Base) || r.Exponent.Denominator != 2))
        {
            return null;
        }

        var radicand = roots[0].Base;
        if (!Polynomial.TryFrom(radicand, x, out var q) || q.Degree != 2 || (q[1] * q[1] - 4 * q[0] * q[2]).IsZero)
        {
            return null;
        }

        var like = new Pair(Fraction.Of(0), Fraction.Of(1), Fraction.Of(q, Polynomial.Of(1)));
        var value = Evaluate(f, like, e => IsRoot(e, x, out _, out var r) ? like.Power((int)r.Numerator) : e is VariableExpression v && v.Name == x ? new(Fraction.X, Fraction.Of(0), like.Q) : null);
        if (value is null)
        {
            return null;
        }

        var X = Expression.Variable(x);
        var rational = value.A.IsZero ? Zero : find(value.A.At(X), x);
        if (rational is null || OverRoot(value.B * like.Q, q, X, Expression.Sqrt(radicand)) is not { } rest)
        {
            return null;
        }

        return Record("Reduction to integrals over the square root of the quadratic", radicand, f, (rational + rest).Tidy(), x);
    }

    /// <summary>
    /// $\int \frac{G}{\sqrt q}\,dx = \frac PH\sqrt q + \lambda\int\frac{dx}{\sqrt q} + \sum_i\int\frac{K_i}{p_i\sqrt q}\,dx$: the unknown coefficients of $P$, $K_i$ and $\lambda$ solve a
    /// linear system; $H$ collects the repeated factors of the denominator and its factors in common with $q$.
    /// </summary>
    private static Expression? OverRoot(Fraction G, Polynomial<Rational> q, Expression x, Expression y)
    {
        if (G.IsZero)
        {
            return Zero;
        }

        var (H, simple) = (Polynomial.Of(1), new List<Polynomial<Rational>>());
        foreach (var f in Antiderivatives.Quiet(() => PolynomialRoots.Factor(G.D.Coefficients)).Factors)
        {
            var p = f.Factor.MakeMonic();
            if (p.Degree == 0)
            {
                continue;
            }

            bool shared = q.DivRem(p).Remainder.IsZero;
            H *= p.Pow(shared ? f.Multiplicity : f.Multiplicity - 1);
            if (shared)
            {
                continue;
            }

            if (p.Degree > 1)
            {
                return null;
            }

            simple.Add(p);
        }
        int growth = Math.Max(G.N.Degree - G.D.Degree - 1, 0);
        int count = H.Degree + growth + 1;
        // (P/H √q)' √q = (P'H - PH')q/H² + P q'/(2H)
        var columns = new List<Fraction>();
        for (int k = 0; k < count; k++)
        {
            var P = Polynomial.X.Pow(k);
            columns.Add(Fraction.Of((P.Derivative() * H - P * H.Derivative()) * q, H * H) + Fraction.Of(P * q.Derivative(), H * 2));
        }
        columns.Add(Fraction.Of(1));
        columns.AddRange(simple.Select(p => Fraction.Of(Polynomial.Of(1), p)));
        var common = columns.Append(G).Aggregate(Polynomial.Of(1), (l, c) => Fraction.Of(l, c.D).N * c.D);
        var scaled = columns.Append(G).Select(c => c.N * common.DivRem(c.D).Quotient).ToList();
        int rows = scaled.Max(p => p.Degree) + 1;
        var solution = RischLinear.Solve([.. Enumerable.Range(0, rows).Select(i => scaled.Take(columns.Count).Select(p => p[i]).ToArray())],
            [.. Enumerable.Range(0, rows).Select(i => scaled[^1][i])], columns.Count);
        if (solution is null)
        {
            return null;
        }

        var (a, b, c) = (q[2], q[1], q[0]);
        Expression Ln(Expression e) => Expression.Ln(Expression.Abs(e));
        var sum = Polynomial.Of(solution[..count]) is { IsZero: false } top ? Fraction.Of(top, H).At(x) * y : Zero;
        if (solution[count] is { IsZero: false } lambda)
        {
            var linear = Polynomial.Of(b, 2 * a).ToExpression(x);
            var root = Expression.Sqrt(C(Rational.Abs(a))).Tidy();
            if (a.IsNegative && !(b * b - 4 * a * c).IsPositive)
            {
                return null;                                       // q < 0 everywhere
            }

            sum += C(lambda) / root * (a.IsNegative ? Expression.Function("arcsin", Polynomial.Of(-b, -2 * a).ToExpression(x) / Expression.Sqrt(C(b * b - 4 * a * c)).Tidy()) : Ln(linear + 2 * root * y));
        }
        for (int i = 0; i < simple.Count; i++)
        {
            var weight = solution[count + 1 + i];
            if (weight.IsZero)
            {
                continue;
            }

            var r = -simple[i][0];
            var (value, slope) = (q.Evaluate(r), 2 * a * r + b);
            // 1/((x - r)√q), with q(r) = ρ ≠ 0 and the numerator 2ρ + q'(r)(x - r)
            var linear = Polynomial.Of(2 * value - slope * r, slope).ToExpression(x);
            var root = Expression.Sqrt(C(Rational.Abs(value))).Tidy();
            sum += C(weight) / root * (value.IsPositive ? -Ln((linear + 2 * root * y) / simple[i].ToExpression(x)) : Expression.Function("arctan", linear / (2 * root * y)));
        }
        return sum;
    }

    // ---- u = e^(cx), u = tan x, x = e^u ---------------------------------------------------------------------

    private static Expression? OtherVariable(Expression f, string x, Func<Expression, string, Expression?> find)
    {
        string name = Fresh(f, x);
        var u = Expression.Variable(name);
        bool hasRoot = Nodes(f).Any(e => IsRoot(e, x, out _, out _));
        Expression? Finish(Expression g, Expression back, string rule)
            => !g.DependsOn(x) && find(g.Tidy(), name) is { } F ? Record(rule, back, f, F.Substitute(name, back).Tidy(), x) : null;
        if (hasRoot)
        {
            var exponents = Nodes(f).OfType<FunctionExpression>().Where(e => e.FunctionName == KnownFunctions.Exp && e.DependsOn(x)).Select(e => e.Argument).Distinct().ToList();
            if (exponents.Count > 0 && CommonArgument(exponents, x) is var (theta, multiple) && theta.Differentiate(x).Tidy() is ConstantExpression { Value: var slope })
            {
                var g = Replace(f, e => e is FunctionExpression { FunctionName: KnownFunctions.Exp } w && w.DependsOn(x) ? Expression.Pow(u, C(multiple(w.Argument))) : null);
                if (Finish(g / (slope * u), Expression.Exp(theta), $"Substitution {name} = exp") is { } r)
                {
                    return r;
                }
            }
            var tangents = Nodes(f).OfType<FunctionExpression>().Where(e => e.FunctionName == KnownFunctions.Tan && e.DependsOn(x)).Distinct().ToList();
            if (tangents.Count == 1 && tangents[0].Argument.Differentiate(x).Tidy() is ConstantExpression { Value: var k })
            {
                var g = Replace(f, e => e.Equals(tangents[0]) ? u : null);
                if (Finish(g / (k * (1 + u * u)), tangents[0], $"Substitution {name} = tan") is { } r)
                {
                    return r;
                }
            }
        }
        var ln = Expression.Ln(Expression.Variable(x));
        if (Nodes(f).Any(e => IsTrigonometric(e) && Nodes(e).Contains(ln)))
        {
            var g = Replace(f, e => e.Equals(ln) ? u : e is PowerExpression { Base: VariableExpression b, Exponent: ConstantExpression c } && b.Name == x ? Expression.Exp((c * u).Tidy())
                : e is VariableExpression v && v.Name == x ? Expression.Exp(u) : null);
            if (g.DependsOn(x) || find((g * Expression.Exp(u)).Tidy(), name) is not { } F)
            {
                return null;
            }

            F = Replace(F, e => e is FunctionExpression { FunctionName: KnownFunctions.Exp, Argument: var a } && PolynomialSystems.CoefficientList(a, name) is { Count: 2 } c && c[0].IsZero
                ? Expression.Pow(Expression.Variable(x), c[1]) : null);
            return Record($"Substitution x = e^{name}", ln, f, F.Substitute(name, ln).Tidy(), x);
        }
        return null;
    }
}
