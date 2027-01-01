using System.Numerics;
using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Solving;

namespace AxiomSharp.Calculus;

/// <summary>Kind of a limit found by <see cref="LimitAlgebra"/>.</summary>
internal enum LimitKind
{
    /// <summary>A finite limit (exact expression).</summary>
    Finite,
    /// <summary>$+\infty$.</summary>
    PlusInfinity,
    /// <summary>$-\infty$.</summary>
    MinusInfinity,
    /// <summary>The function stays bounded and has no limit (for example $\sin x$ for $x\to\infty$).</summary>
    Oscillates,
    /// <summary>The function stays bounded; whether it has a limit is not known.</summary>
    Bounded,
    /// <summary>Not decided.</summary>
    Unknown,
}

/// <summary>A limit depends on the sign of an expression with letters.</summary>
internal sealed class UndecidedSignException(Expression expression) : NotSupportedException($"The sign of {expression} is not known.")
{
    /// <summary>The expression whose sign is needed.</summary>
    public Expression Expression { get; } = expression;
}

/// <summary>A limit: kind, exact value (finite case), its 40-digit approximation and, for the limit $0$, the side from which
/// it is approached ($+1$: from above, $-1$: from below, $0$: unknown or identically zero).</summary>
/// <remarks>For a value with letters, <see cref="Approx"/> is only $\pm 1$ or $0$ with the sign that follows from the assumptions about the
/// letters; if no sign follows, the limit is <see cref="SignOpen"/> and asking for its sign throws <see cref="UndecidedSignException"/>.</remarks>
internal readonly record struct Lim(LimitKind Kind, Expression? Value, Rational Approx, int Side)
{
    /// <summary>The sign of <see cref="Value"/> depends on letters nothing is known about.</summary>
    public bool SignOpen { get; init; }

    /// <summary>The value as a number (see the remarks for letters).</summary>
    public Rational Approx { get => SignOpen ? throw new UndecidedSignException(Value!) : field; init; } = Approx;

    /// <summary>The side of a zero limit or the sign, $0$ if it is not known.</summary>
    public int SideOrSign => SignOpen ? 0 : Sign;

    public bool IsFinite => Kind == LimitKind.Finite;
    public bool IsInfinite => Kind is LimitKind.PlusInfinity or LimitKind.MinusInfinity;
    public int InfinitySign => Kind == LimitKind.PlusInfinity ? 1 : Kind == LimitKind.MinusInfinity ? -1 : 0;
    public bool IsZero => Kind == LimitKind.Finite && Rational.Abs(Approx) < LimitAlgebra.ZeroTolerance;

    /// <summary>Sign of the values near the limit point: sign of a non-zero limit, the side of a zero limit, the sign of an infinity.</summary>
    public int Sign => Kind switch
    {
        LimitKind.Finite => IsZero ? Side : Approx.Numerator.Sign,
        LimitKind.PlusInfinity => 1,
        LimitKind.MinusInfinity => -1,
        _ => 0,
    };

    public static readonly Lim Unknown = new(LimitKind.Unknown, null, Rational.Zero, 0);
    public static readonly Lim Oscillating = new(LimitKind.Oscillates, null, Rational.Zero, 0);
    public static readonly Lim BoundedUnknown = new(LimitKind.Bounded, null, Rational.Zero, 0);
    public static Lim Infinity(int sign) => new(sign > 0 ? LimitKind.PlusInfinity : LimitKind.MinusInfinity, null, Rational.Zero, 0);
}

/// <summary>How the variable approaches: $x\to a^{\pm}$ (<see cref="Point"/> set, <see cref="Sign"/> = side) or
/// $x\to\pm\infty$ (<see cref="Point"/> null).</summary>
internal readonly record struct Approach(Rational? Point, int Sign)
{
    public static Approach Right(Rational a) => new(a, 1);
    public static Approach Left(Rational a) => new(a, -1);
    public static Approach Infinity(int sign) => new(null, sign >= 0 ? 1 : -1);

    /// <summary>Sample points approaching the limit (used only to read off the sign of a vanishing factor).</summary>
    public IEnumerable<Rational> Samples()
    {
        foreach (var k in new[] { 30, 40, 50 })
        {
            yield return Point is { } a ? a + Sign * new Rational(BigInteger.One, BigInteger.One << k) : Sign * new Rational(BigInteger.One << k);
        }
    }
}

/// <summary>
/// Limits by the algebra of limits: the limit of a sum, product, quotient, power or elementary function is computed from the
/// limits of its parts, with the rules $c\pm\infty = \pm\infty$, $c/0^{\pm} = \pm\infty$, $e^{-\infty} = 0^+$,
/// $\ln 0^+ = -\infty$, $\arctan(\pm\infty) = \pm\pi/2$, "bounded times zero is zero" (squeeze theorem) and
/// "$\sin$/$\cos$ of $\pm\infty$ oscillate". Indeterminate forms are resolved by L'Hôpital's rule ($0/0$, $\infty/\infty$),
/// by rewriting $0\cdot\infty$ as a quotient, by $a + b = a\,(1 + b/a)$ for $\infty - \infty$ and by the conjugate
/// $\sqrt u - v = (u - v^2)/(\sqrt u + v)$. Rational subexpressions are handled exactly through the order of their zeros
/// (Taylor coefficients at the point) or their degrees (at infinity). Values are exact expressions; the sign of a
/// vanishing non-rational factor is read off at points close to the limit.
/// </summary>
internal static partial class LimitAlgebra
{
    private const int Digits = 40;
    internal static readonly Rational ZeroTolerance = new(1, BigInteger.Pow(10, 30));
    private static readonly EvaluationContext Ctx = EvaluationContext.Empty.WithDigits(Digits);

    /// <summary>Typed-variable form of the overload that takes the variable by name.</summary>
    public static Lim Compute(Expression f, VariableExpression x, Approach approach)
        => Compute(f, x.Name, approach);

    // letters besides the variable are allowed (only for callers that can use a value with letters)
    [ThreadStatic] private static bool _letters;

    /// <summary>
    /// The limit of a function with further letters: their signs come from domains, guards and assumptions. <paramref name="undecided"/> is the
    /// expression whose sign would have to be known.
    /// </summary>
    public static Lim ComputeWithLetters(Expression f, string x, Approach approach, out Expression? undecided)
    {
        undecided = null;
        bool before = _letters;
        _letters = true;
        try { return Compute(f, x, approach); }
        catch (UndecidedSignException e) { undecided = e.Expression; return Lim.Unknown; }
        finally { _letters = before; }
    }

    /// <summary>
    /// Replaces functions with a kink or a jump by what they are on the side of the approach: $|u| = \pm u$, and $\operatorname{sgn} u$,
    /// $\lfloor u\rfloor$ and the like by their constant value there. L'Hôpital's rule and the substitution rule need this.
    /// </summary>
    internal static Expression OneSided(Expression f, string x, Approach ap) => HasJump(f, x) ? f.Accept(new SideResolver(x, ap)) : f;

    /// <summary>True if a function of <paramref name="x"/> with a kink or a jump occurs.</summary>
    internal static bool HasJump(Expression f, string x)
        => (f is FunctionExpression fn && IsJump(fn.FunctionName) && fn.Argument.GetVariables().Contains(x)) || f.GetChildren().Any(c => HasJump(c, x));

    private static bool IsJump(string name) => name.ToLowerInvariant() is "abs" or "sgn" or "sign" or "floor" or "ceil" or "ceiling" or "heaviside" or "step" or "kronecker";

    private sealed class SideResolver(string x, Approach ap) : ExpressionRewriter
    {
        public override Expression VisitFunction(FunctionExpression expression)
        {
            if (base.VisitFunction(expression) is not FunctionExpression f || f.GetType() != typeof(FunctionExpression) || !IsJump(f.FunctionName) || !f.Argument.GetVariables().Contains(x))
            {
                return base.VisitFunction(expression);
            }

            if (f.FunctionName.Equals("abs", StringComparison.OrdinalIgnoreCase))
            {
                return SampleSign(f.Argument, x, ap) switch { > 0 => f.Argument, < 0 => -f.Argument, _ => f };
            }

            Rational? value = null;
            foreach (var t in ap.Samples())
            {
                if (ValueAt(f, x, t, 80) is not { } v)
                {
                    return f;
                }

                if (value is { } first && first != v)
                {
                    return f;
                }

                value = v;
            }
            return value is { } constant ? C(constant) : f;
        }
    }

    /// <summary>The limit of <paramref name="f"/> for the given approach.</summary>
    public static Lim Compute(Expression f, string x, Approach approach)
    {
        int budget = 12;
        try
        {
            if (approach.Point is null && approach.Sign < 0)
            {
                // x -> -∞: reflect, f(-x) for x -> +∞
                f = f.Substitute(x, -Expression.Variable(x));
                approach = Approach.Infinity(1);
            }
            var g = OneSided(f.Tidy(), x, approach).Tidy();
            // only for the whole function: inside the recursion the extra evaluations would multiply with every level
            return (g is PowerExpression power ? OneToTheInfinity(power.Base, power.Exponent, x, approach) : null)
                ?? Of(g, x, approach, ref budget);
        }
        catch (Exception e) when (e is not UndecidedSignException && e is ArithmeticException or ArgumentException or NotSupportedException or InvalidOperationException or KeyNotFoundException)
        { return Lim.Unknown; }
    }

    internal static Rational? Approximate(Expression constant)
    {
        try { return constant.Evaluate(Ctx); }
        catch (Exception e) when (e is ArithmeticException or ArgumentException or NotSupportedException or KeyNotFoundException or InvalidOperationException)
        { return null; }
    }

    // a number for the sign of a constant: its value, or ±1 and 0 for an expression with letters whose sign is known
    private static Rational? Measure(Expression constant)
    {
        if (constant.GetVariables().Count == 0)
        {
            return Approximate(constant);
        }

        if (!_letters)
        {
            return null;
        }

        if (Assumptions.IsPositive(constant))
        {
            return Rational.One;
        }

        if (Assumptions.IsNegative(constant))
        {
            return Rational.NegativeOne;
        }

        if (constant.Simplify() is var s && s.IsZero)
        {
            return Rational.Zero;
        }

        return Assumptions.IsPositive(s) ? Rational.One : Assumptions.IsNegative(s) ? Rational.NegativeOne : null;
    }

    private static Lim Fin(Expression v, int side = 0)
    {
        var t = v.Tidy();
        if (t.GetVariables().Count > 0)
        {
            if (!_letters)
            {
                return Lim.Unknown;
            }

            t = Assumptions.Refine(t);
            return Measure(t) is { } m ? new Lim(LimitKind.Finite, m.IsZero ? C(m) : t, m, m.IsZero ? side : m.Numerator.Sign)
                : new Lim(LimitKind.Finite, t, Rational.Zero, 0) { SignOpen = true };
        }
        if (Approximate(t) is not { } a)
        {
            return Lim.Unknown;
        }

        return new Lim(LimitKind.Finite, t, a, Rational.Abs(a) < ZeroTolerance ? side : a.Numerator.Sign);
    }

    private static Lim Zero(int side) => new(LimitKind.Finite, Expression.Constant(Rational.Zero), Rational.Zero, side);

    private static Expression C(Rational r) => Expression.Constant(r);

    private static Lim Of(Expression e, string x, Approach ap, ref int budget)
    {
        if (!e.GetVariables().Contains(x))
        {
            return Fin(e);
        }

        if (e is RootSumExpression sum)
        {
            return LogarithmicSum(sum, x, ap);
        }

        if (ap.Point is null && Stirling(e, x) is { } growth)
        {
            return growth;
        }

        if (e is not ConstantExpression && RationalFunctions.TryParse(e, x, out var p, out var q))
        {
            return RationalLimit(p, q, ap);
        }

        if (ap.Point is null && Leading(e, x) is { } lead)
        {
            // e ~ c x^p for x -> +∞
            if (lead.Power.IsPositive)
            {
                return Lim.Infinity(lead.CoefficientSign);
            }

            if (lead.Power.IsZero)
            {
                return Fin(lead.Coefficient);
            }

            return Zero(lead.CoefficientSign);
        }

        switch (e)
        {
            case VariableExpression:
                return ap.Point is { } a ? (a.IsZero ? Zero(ap.Sign) : Fin(C(a))) : Lim.Infinity(ap.Sign);
            case NegateExpression n:
                return Negate(Of(n.Operand, x, ap, ref budget));
            case AddExpression add when add.GetType() == typeof(AddExpression):
                return Sum(add.Left, add.Right, false, x, ap, ref budget);
            case SubtractExpression sub when sub.GetType() == typeof(SubtractExpression):
                return Sum(sub.Left, sub.Right, true, x, ap, ref budget);
            case MultiplyExpression mul when mul.GetType() == typeof(MultiplyExpression):
                return Product(mul.Left, mul.Right, x, ap, ref budget);
            case DivideExpression div when div.GetType() == typeof(DivideExpression):
                return Quotient(div.Left, div.Right, x, ap, ref budget);
            case PowerExpression pow when pow.GetType() == typeof(PowerExpression):
                return Power(pow.Base, pow.Exponent, x, ap, ref budget);
            case FunctionExpression fn when fn.GetType() == typeof(FunctionExpression):
                return Function(fn.FunctionName, fn.Argument, x, ap, ref budget);
            default:
                return Lim.Unknown;
        }
    }

    // Σ c(α) ln(x - α) over the roots of f, the antiderivative of a rational function: continuous between its real poles, and for x -> +∞ it
    // behaves like (Σ c(α)) ln x, with the limit 0 if the coefficients add up to 0
    private static Lim LogarithmicSum(RootSumExpression sum, string x, Approach ap)
    {
        if (sum.IsParametric)
        {
            return Lim.Unknown;
        }

        var root = Expression.Variable("root__lim");
        var (factor, divisor) = sum.TermAt(root) is DivideExpression d ? (d.Left, d.Right) : (sum.TermAt(root), C(1));
        Expression coefficient = C(1);
        bool logarithm = false, mirrored = false;
        void Walk(Expression u)
        {
            if (u is MultiplyExpression m) { Walk(m.Left); Walk(m.Right); }
            else if (!logarithm && u is FunctionExpression { FunctionName: KnownFunctions.Ln, Argument: var inner } && (inner + root).Simplify() is var rest
                && (rest.Equals(Expression.Variable(x)) || rest.Equals((-Expression.Variable(x)).Simplify())))
            {
                (logarithm, mirrored) = (true, rest is not VariableExpression);
            }
            else
            {
                coefficient *= u;
            }
        }
        Walk(factor);
        if (!logarithm || !RationalFunctions.TryParse(coefficient / divisor, root.Name, out var p, out var q))
        {
            return Lim.Unknown;
        }

        if (ap.Point is { } a)
        {
            return Fin(sum.Substitute(x, C(a)));
        }

        if (RootSumExpression.Sum(sum.Polynomial, p, q) is not { } total)
        {
            return Lim.Unknown;
        }

        if (!total.IsZero)
        {
            return Lim.Infinity(total.Numerator.Sign);
        }

        if (ap.Sign > 0 != mirrored)
        {
            return Zero(0);
        }
        // x -> -∞ (also as ln(-x - α) for x -> ∞): ln(x - α) = ln|x| - iπ sgn(Im α) + o(1) for a non-real root
        if (HalfPlaneSums.HasRealRoot(Polynomial.Of([.. sum.Polynomial])))
        {
            return Lim.Unknown;
        }

        var r = RootSumExpression.Placeholder;
        return Fin((Expression.Pi * sum.WithTerm((p.ToExpression(r) * Expression.Sqrt(-r * r) / (q.ToExpression(r) * r)).Tidy())).Tidy());
    }

    private static Lim Negate(Lim l) => l.Kind switch
    {
        LimitKind.Finite when l.SignOpen => Fin(-l.Value!),
        LimitKind.Finite => new Lim(LimitKind.Finite, (-l.Value!).Tidy(), -l.Approx, -l.Side),
        LimitKind.PlusInfinity => Lim.Infinity(-1),
        LimitKind.MinusInfinity => Lim.Infinity(1),
        _ => l,
    };

    // ---- rational functions: exact -------------------------------------------------------------------

    /// <summary>Order $m$ of the zero of $p$ at $a$ and the coefficient $c$ with $p(x) = (x - a)^m (c + O(x - a))$.</summary>
    internal static (int Order, Rational Coefficient) ZeroOrder(Polynomial<Rational> p, Rational a)
    {
        var factor = Polynomial.Of([-a, Rational.One]);
        int m = 0;
        while (!p.IsZero && p.Evaluate(a).IsZero)
        {
            p = p.DivRem(factor).Quotient;
            m++;
        }
        return (m, p.Evaluate(a));
    }

    private static Lim RationalLimit(Polynomial<Rational> p, Polynomial<Rational> q, Approach ap)
    {
        if (p.IsZero)
        {
            return Zero(0);
        }

        Rational ratio;
        int d;
        if (ap.Point is { } a)
        {
            var (mp, cp) = ZeroOrder(p, a);
            var (mq, cq) = ZeroOrder(q, a);
            ratio = cp / cq;
            d = mp - mq;
        }
        else
        {
            ratio = p.LeadingCoefficient / q.LeadingCoefficient;
            d = p.Degree - q.Degree;   // P/Q ~ ratio * x^d
        }
        // value ~ ratio * h^d with h = x - a (sign ap.Sign) or h = x (sign ap.Sign); at infinity h^d grows for d > 0
        int sign = ratio.Numerator.Sign * (Math.Abs(d) % 2 == 1 ? ap.Sign : 1);
        if (ap.Point is not null)
        {
            if (d > 0)
            {
                return Zero(sign);
            }

            if (d == 0)
            {
                return Fin(C(ratio));
            }

            return Lim.Infinity(sign);
        }
        if (d > 0)
        {
            return Lim.Infinity(sign);
        }

        if (d == 0)
        {
            return Fin(C(ratio));
        }

        return Zero(sign);
    }

    // ---- leading terms at +∞ (algebraic expressions) -----------------------------------------------------

    internal readonly record struct Lead(Expression Coefficient, Rational Approx, Rational Power)
    {
        public int CoefficientSign => Approx.Numerator.Sign;
    }

    /// <summary>The leading term $c\,x^p$ of <paramref name="e"/> for $x\to+\infty$ (sums, products, quotients, rational powers,
    /// absolute values, and exponential, trigonometric and hyperbolic functions of an argument tending to 0), or <c>null</c> if it cannot be found without cancellation.</summary>
    internal static Lead? Leading(Expression e, string x)
    {
        if (!e.GetVariables().Contains(x))
        {
            return Measure(e.Tidy()) is { } a && Rational.Abs(a) >= ZeroTolerance ? new Lead(e.Tidy(), a, Rational.Zero) : null;
        }

        if (RationalFunctions.TryParse(e, x, out var p, out var q))
        {
            if (p.IsZero)
            {
                return null;
            }

            var c = p.LeadingCoefficient / q.LeadingCoefficient;
            return new Lead(C(c), c, p.Degree - q.Degree);
        }
        switch (e)
        {
            case NegateExpression n when Leading(n.Operand, x) is { } l:
                return new Lead((-l.Coefficient).Tidy(), -l.Approx, l.Power);
            case MultiplyExpression m when m.GetType() == typeof(MultiplyExpression) && Leading(m.Left, x) is { } a && Leading(m.Right, x) is { } b:
                return new Lead((a.Coefficient * b.Coefficient).Tidy(), a.Approx * b.Approx, a.Power + b.Power);
            case DivideExpression d when d.GetType() == typeof(DivideExpression) && Leading(d.Left, x) is { } a && Leading(d.Right, x) is { } b:
                return new Lead((a.Coefficient / b.Coefficient).Tidy(), a.Approx / b.Approx, a.Power - b.Power);
            case AddExpression or SubtractExpression when e.GetType() == typeof(AddExpression) || e.GetType() == typeof(SubtractExpression):
                {
                    var bin = (BinaryExpression)e;
                    if (Leading(bin.Left, x) is not { } a || Leading(bin.Right, x) is not { } b)
                    {
                        return null;
                    }

                    if (e is SubtractExpression)
                    {
                        b = new Lead((-b.Coefficient).Tidy(), -b.Approx, b.Power);
                    }

                    if (a.Power > b.Power)
                    {
                        return a;
                    }

                    if (b.Power > a.Power)
                    {
                        return b;
                    }

                    var total = (a.Coefficient + b.Coefficient).Tidy();
                    var sum = total.GetVariables().Count == 0 ? a.Approx + b.Approx : Measure(total) ?? Rational.Zero;
                    if (Rational.Abs(sum) < ZeroTolerance)
                    {
                        return null;
                    }

                    return new Lead(total, sum, a.Power);
                }
            case PowerExpression { Exponent: ConstantExpression { Value: var r } } pw when pw.GetType() == typeof(PowerExpression) && Leading(pw.Base, x) is { } b:
                {
                    if (!r.IsInteger && !b.Approx.IsPositive)
                    {
                        return null;
                    }

                    var c = Expression.Pow(b.Coefficient, C(r)).Tidy();
                    if (Measure(c) is not { } ca)
                    {
                        return null;
                    }

                    return new Lead(c, ca, b.Power * r);
                }
            case FunctionExpression { FunctionName: KnownFunctions.Sqrt } fn when Leading(fn.Argument, x) is { } b && b.Approx.IsPositive:
                {
                    var c = Expression.Sqrt(b.Coefficient).Tidy();
                    return Measure(c) is { } ca ? new Lead(c, ca, b.Power / 2) : null;
                }
            case FunctionExpression { FunctionName: KnownFunctions.Abs } fn when Leading(fn.Argument, x) is { } b:
                return new Lead(Expression.Abs(b.Coefficient).Tidy(), Rational.Abs(b.Approx), b.Power);
            // u -> 0: e^u, cos u, cosh u -> 1 and sin u, sinh u, tan u ~ u
            case FunctionExpression { FunctionName: KnownFunctions.Exp or KnownFunctions.Cos or KnownFunctions.Cosh or KnownFunctions.Sin or KnownFunctions.Sinh or KnownFunctions.Tan } fn
                when fn.GetType() == typeof(FunctionExpression) && Leading(fn.Argument, x) is { } u && u.Power.IsNegative:
                return fn.FunctionName is KnownFunctions.Exp or KnownFunctions.Cos or KnownFunctions.Cosh ? new Lead(C(Rational.One), Rational.One, Rational.Zero) : u;
        }
        return null;
    }

    // ---- sums ------------------------------------------------------------------------------------------

    private static Lim Sum(Expression a, Expression b, bool subtract, string x, Approach ap, ref int budget)
    {
        var la = Of(a, x, ap, ref budget);
        var lb = Of(b, x, ap, ref budget);
        if (subtract)
        {
            lb = Negate(lb);
        }

        if (la.Kind == LimitKind.Unknown || lb.Kind == LimitKind.Unknown)
        {
            return Lim.Unknown;
        }

        if (la.IsFinite && lb.IsFinite)
        {
            var s = Fin(la.Value! + lb.Value!);
            if (!s.SignOpen && s.IsZero)
            {
                // the sum vanishes: read off its sign near the point
                var e = subtract ? a - b : a + b;
                s = s with { Side = !la.SignOpen && !lb.SignOpen && la.IsZero && lb.IsZero && la.Side == lb.Side ? la.Side : SampleSign(e, x, ap) };
            }
            return s;
        }
        if (la.IsInfinite && lb.IsInfinite)
        {
            if (la.Kind == lb.Kind)
            {
                return la;
            }

            return Indeterminate(a, subtract ? -b : b, x, ap, ref budget);
        }
        if (la.IsInfinite)
        {
            return lb.Kind is LimitKind.Finite or LimitKind.Bounded or LimitKind.Oscillates ? la : Lim.Unknown;
        }

        if (lb.IsInfinite)
        {
            return la.Kind is LimitKind.Finite or LimitKind.Bounded or LimitKind.Oscillates ? lb : Lim.Unknown;
        }
        // finite + oscillating = oscillating; otherwise only boundedness is known
        if ((la.IsFinite && lb.Kind == LimitKind.Oscillates) || (lb.IsFinite && la.Kind == LimitKind.Oscillates))
        {
            return Lim.Oscillating;
        }

        return Lim.BoundedUnknown;
    }

    // ∞ - ∞
    private static Lim Indeterminate(Expression a, Expression b, string x, Approach ap, ref int budget)
    {
        if (budget-- <= 0)
        {
            return Lim.Unknown;
        }

        int entry = budget;
        // conjugate: sqrt(u) + v = (u - v²) / (sqrt(u) - v)
        foreach (var (s, v) in new[] { (a, b), (b, a) })
        {
            if (SqrtArgument(s) is { } u)
            {
                Steps.Add("Indeterminate form ∞ - ∞: multiply by the conjugate", ((u - v * v) / (s - v)).Tidy(), "conjugate");
                return Of(((u - v * v).Tidy()) / (s - v).Tidy(), x, ap, ref budget);
            }
        }
        // a + b = a (1 + b/a)
        var ratio = Of((b / a).Tidy(), x, ap, ref budget);
        var la = Of(a, x, ap, ref budget);
        if (ratio.IsFinite && ratio.Value!.GetVariables().Count > 0)
        {
            var factor = Fin(ratio.Value + 1);
            return factor.IsZero ? Lim.Unknown : Lim.Infinity(la.InfinitySign * factor.Sign);
        }
        if (ratio.IsFinite && Rational.Abs(ratio.Approx + 1) > ZeroTolerance)
        {
            Steps.Add("Indeterminate form ∞ - ∞: factor out the dominant term, a + b = a (1 + b/a)", null, "dominant term");
            return Lim.Infinity(la.InfinitySign * (ratio.Approx + 1).Numerator.Sign);
        }
        if (ratio.IsInfinite)
        {
            var lb = Of(b, x, ap, ref budget);
            Steps.Add("Indeterminate form ∞ - ∞: b dominates, a + b = b (1 + a/b)", null, "dominant term");
            return lb;
        }
        // the divergent parts are of the same order (b/a -> -1, typically logarithms): one quotient over the common denominator,
        // with ln(c u) = ln c + ln u split off and the numerator expanded, so that the divergent terms cancel (small sums only: the
        // expansion of a long L'Hôpital chain costs more than it can gain)
        // ± ln u ± ln v = ln(u^{±1} v^{±1}) where both logarithms are defined
        static (Expression Arg, bool Negative)? Log(Expression e) => e switch
        {
            FunctionExpression { FunctionName: KnownFunctions.Ln } f when f.GetType() == typeof(FunctionExpression) => (f.Argument, false),
            NegateExpression { Operand: FunctionExpression { FunctionName: KnownFunctions.Ln } f } when f.GetType() == typeof(FunctionExpression) => (f.Argument, true),
            _ => null,
        };
        if (Log(a) is var (u1, n1) && Log(b) is var (u2, n2))
        {
            var merged = Expression.Log((n1 ? (n2 ? 1 / (u1 * u2) : u2 / u1) : (n2 ? u1 / u2 : u1 * u2)).Tidy());
            Steps.Add("Indeterminate form ∞ - ∞: merge the logarithms", merged, "logarithm rules");
            budget = entry;
            return Of(merged, x, ap, ref budget);
        }
        // the failed attempt above may have used up the budget; the combined quotient starts afresh (budget still decreases per level)
        budget = entry;
        if (ExpressionText.Key(a + b).Length <= 2000 && Combined(a + b) is { } single)
        {
            Steps.Add("Indeterminate form ∞ - ∞: bring the terms over a common denominator", single, "common denominator");
            return Of(single, x, ap, ref budget);
        }
        return Lim.Unknown;
    }

    // Σ n_i/d_i = (Σ n_i Π_{j≠i} d_j) / Π d_j with the numerator expanded; null when that leaves the sum unchanged
    private static Expression? Combined(Expression sum)
    {
        var terms = new List<Expression>();
        void Flatten(Expression e, bool negative)
        {
            switch (e)
            {
                case AddExpression add when add.GetType() == typeof(AddExpression): Flatten(add.Left, negative); Flatten(add.Right, negative); break;
                case SubtractExpression sub when sub.GetType() == typeof(SubtractExpression): Flatten(sub.Left, negative); Flatten(sub.Right, !negative); break;
                case NegateExpression n: Flatten(n.Operand, !negative); break;
                default: terms.Add(negative ? -SplitLogarithms(e) : SplitLogarithms(e)); break;
            }
        }
        Flatten(sum, false);
        static (Expression Num, Expression Den) Split(Expression t) => t switch
        {
            DivideExpression d when d.GetType() == typeof(DivideExpression) => (d.Left, d.Right),
            NegateExpression n when Split(n.Operand) is var (u, v) => (-u, v),
            MultiplyExpression m when m.GetType() == typeof(MultiplyExpression) && Split(m.Left) is var (u1, v1) && Split(m.Right) is var (u2, v2)
                => (u1 * u2, v1 is ConstantExpression { Value.IsOne: true } ? v2 : v2 is ConstantExpression { Value.IsOne: true } ? v1 : v1 * v2),
            _ => (t, C(1)),
        };
        var parts = terms.Select(t => Split(t.Tidy())).ToList();
        Expression numerator = C(0), denominator = C(1);
        for (int i = 0; i < parts.Count; i++)
        {
            Expression term = parts[i].Item1;
            for (int j = 0; j < parts.Count; j++)
            {
                if (j != i)
                {
                    term *= parts[j].Item2;
                }
            }

            numerator += term;
            denominator *= parts[i].Item2;
        }
        Expression result;
        try { result = (numerator.Expand().Simplify() / denominator.Tidy()).Tidy(); }
        catch (Exception ex) when (ex is ArithmeticException or InvalidOperationException or NotSupportedException) { return null; }
        return result.Equals(sum) || result.Equals(sum.Tidy()) ? null : result;
    }

    // ln(c u) = ln c + ln u for a positive constant c, ln(1/u) = -ln u (both valid wherever the left side is defined)
    private static Expression SplitLogarithms(Expression e) => e switch
    {
        FunctionExpression { FunctionName: KnownFunctions.Ln, Argument: MultiplyExpression { Left: ConstantExpression { Value: var c } } m } when c.IsPositive && m.GetType() == typeof(MultiplyExpression)
            => Expression.Log(m.Left) + SplitLogarithms(Expression.Log(m.Right)),
        FunctionExpression { FunctionName: KnownFunctions.Ln, Argument: DivideExpression { Left: ConstantExpression { Value: var one } } d } when one.IsOne && d.GetType() == typeof(DivideExpression)
            => -SplitLogarithms(Expression.Log(d.Right)),
        MultiplyExpression m when m.GetType() == typeof(MultiplyExpression) => SplitLogarithms(m.Left) * SplitLogarithms(m.Right),
        DivideExpression d when d.GetType() == typeof(DivideExpression) => SplitLogarithms(d.Left) / SplitLogarithms(d.Right),
        NegateExpression n => -SplitLogarithms(n.Operand),
        _ => e,
    };

    private static Expression? SqrtArgument(Expression e) => e switch
    {
        PowerExpression { Exponent: ConstantExpression { Value: var r } } pw when r == new Rational(1, 2) => pw.Base,
        FunctionExpression { FunctionName: KnownFunctions.Sqrt } fn => fn.Argument,
        _ => null,
    };

    // ---- products and quotients ------------------------------------------------------------------------

    private static Lim Product(Expression a, Expression b, string x, Approach ap, ref int budget)
    {
        if (ap.Point is null && ExponentialDominance(a * b, x) is { } dominated)
        {
            return dominated;
        }

        var la = Of(a, x, ap, ref budget);
        var lb = Of(b, x, ap, ref budget);
        if (la.Kind == LimitKind.Unknown || lb.Kind == LimitKind.Unknown)
        {
            return Lim.Unknown;
        }

        if (la.IsFinite && lb.IsFinite)
        {
            var r = Fin(la.Value! * lb.Value!);
            if (!r.SignOpen && r.IsZero)
            {
                r = r with { Side = la.SideOrSign * lb.SideOrSign };
            }

            return r;
        }
        if (la.IsInfinite && lb.IsInfinite)
        {
            return Lim.Infinity(la.InfinitySign * lb.InfinitySign);
        }

        foreach (var (inf, other, ie, oe) in new[] { (la, lb, a, b), (lb, la, b, a) })
        {
            if (!inf.IsInfinite)
            {
                continue;
            }

            if (other.IsFinite && !other.IsZero)
            {
                return Lim.Infinity(inf.InfinitySign * other.Sign);
            }

            if (other.IsZero)
            {
                // 0 · ∞: write as a quotient and use L'Hôpital
                if (budget-- <= 0)
                {
                    return Lim.Unknown;
                }
                // a factor that is already a quotient: a · (n/d) = (a n)/d
                foreach (var (p, q) in new[] { (ie, oe), (oe, ie) })
                {
                    if (q is DivideExpression d && d.GetType() == typeof(DivideExpression))
                    {
                        return Quotient((p * d.Left).Tidy(), d.Right, x, ap, ref budget);
                    }
                }

                Steps.Add("Indeterminate form 0 · ∞: write the product as a quotient", null, "rewriting");
                // exponential factors go to the denominator (e^{-u} = 1/e^{u}), otherwise the algebraic factor does
                static bool IsExp(Expression e) => e is FunctionExpression { FunctionName: KnownFunctions.Exp } || e is NegateExpression { Operand: FunctionExpression { FunctionName: KnownFunctions.Exp } };
                var (num, den) = IsExp(ie) ? (oe, ie) : IsExp(oe) ? (ie, oe) : RationalFunctions.TryParse(ie, x, out _, out _) ? (oe, ie) : (ie, oe);
                var first = Of(Divide(num, Reciprocal(den)), x, ap, ref budget);
                if (first.Kind != LimitKind.Unknown)
                {
                    return first;
                }

                return Of(Divide(den, Reciprocal(num)), x, ap, ref budget);
            }
            return Lim.Unknown;
        }
        // a finite factor whose sign is open leaves a bounded product bounded
        if ((la is { IsFinite: true, SignOpen: true } && lb.Kind is LimitKind.Bounded or LimitKind.Oscillates) || (lb is { IsFinite: true, SignOpen: true } && la.Kind is LimitKind.Bounded or LimitKind.Oscillates))
        {
            return Lim.BoundedUnknown;
        }
        // bounded · 0 = 0 (squeeze theorem)
        if ((la is { IsFinite: true, SignOpen: true } && !lb.IsFinite) || (lb is { IsFinite: true, SignOpen: true } && !la.IsFinite))
        {
            return Lim.Unknown;
        }

        if ((la.IsZero && lb.Kind is LimitKind.Bounded or LimitKind.Oscillates) || (lb.IsZero && la.Kind is LimitKind.Bounded or LimitKind.Oscillates))
        {
            Steps.Add("Bounded factor times a factor tending to 0: the product tends to 0 (squeeze theorem)", null, "squeeze theorem");
            return Zero(0);
        }
        if ((la.IsFinite && !la.IsZero && lb.Kind == LimitKind.Oscillates) || (lb.IsFinite && !lb.IsZero && la.Kind == LimitKind.Oscillates))
        {
            return Lim.Oscillating;
        }

        if (la.Kind is LimitKind.Finite or LimitKind.Bounded or LimitKind.Oscillates && lb.Kind is LimitKind.Finite or LimitKind.Bounded or LimitKind.Oscillates)
        {
            return Lim.BoundedUnknown;
        }

        return Lim.Unknown;
    }

    private static Expression Divide(Expression a, Expression b) => (a / b).Tidy() is var t && t is DivideExpression ? t : a / b;

    private static Expression Reciprocal(Expression e) => e switch
    {
        FunctionExpression { FunctionName: KnownFunctions.Exp } f when f.GetType() == typeof(FunctionExpression) => Expression.Exp((-f.Argument).Tidy()),
        PowerExpression { Exponent: ConstantExpression { Value: var r } } p => Expression.Pow(p.Base, C(-r)),
        DivideExpression d when d.GetType() == typeof(DivideExpression) => d.Right / d.Left,
        _ => C(Rational.One) / e,
    };

    /// <summary>
    /// $P(x)\,e^{w(x)}$ for $x \to +\infty$ with $P \sim c\,x^p$ and $w \sim d\,x^q$, $q \gt 0$: the exponential dominates every power,
    /// so the limit is $0$ for $d \lt 0$ and $\pm\infty$ (sign of $c$) for $d \gt 0$. <c>null</c> if the product has no such form.
    /// </summary>
    private static Lim? ExponentialDominance(Expression e, string x)
    {
        var exps = new List<Expression>();
        var rest = new List<(Expression Factor, int Power)>();
        void Walk(Expression u, int power)
        {
            switch (u)
            {
                case MultiplyExpression m when m.GetType() == typeof(MultiplyExpression): Walk(m.Left, power); Walk(m.Right, power); return;
                case DivideExpression d when d.GetType() == typeof(DivideExpression): Walk(d.Left, power); Walk(d.Right, -power); return;
                case FunctionExpression { FunctionName: KnownFunctions.Exp } f when f.Argument.GetVariables().Contains(x):
                    exps.Add(power > 0 ? f.Argument : -f.Argument); return;
                default: rest.Add((u, power)); return;
            }
        }
        Walk(e, 1);
        if (exps.Count == 0)
        {
            return LogarithmAgainstPower(rest, x);
        }

        var w = exps.Aggregate((p, q) => p + q).Tidy();
        bool negative;
        if (Leading(w, x) is { } lw)
        {
            if (!lw.Power.IsPositive)
            {
                return null;
            }

            negative = lw.Approx.IsNegative;
        }
        else if (MonomialCoefficient(w, x) is { } c)
        {
            negative = Assumptions.IsNegative(c) ? true : Assumptions.IsPositive(c) ? false : throw new UndecidedSignException(c);
        }
        else
        {
            return null;
        }

        Expression poly = Expression.Constant(Rational.One);
        foreach (var (f, p) in rest)
        {
            // x^b and ln(x)^b with any exponent are positive for large x and lose against the exponential
            if (f is PowerExpression power && !power.Exponent.GetVariables().Contains(x) && !power.Exponent.GetVariables().IsEmpty && IsVariableOrLog(power.Base, x))
            {
                continue;
            }

            poly = p > 0 ? poly * f : poly / f;
        }

        if (Leading(poly.Tidy(), x) is not { } lp || lp.Approx.IsZero)
        {
            return null;
        }

        Steps.Add("The exponential factor dominates every power of x", null, "growth of the exponential function");
        return negative ? Zero(lp.CoefficientSign) : Lim.Infinity(lp.CoefficientSign);
    }

    private static bool IsVariableOrLog(Expression e, string x)
        => e is VariableExpression v && v.Name == x || e is FunctionExpression { FunctionName: KnownFunctions.Ln, Argument: VariableExpression a } && a.Name == x;

    // w = c x^k with a positive rational k and a coefficient c without x
    private static Expression? MonomialCoefficient(Expression w, string x)
    {
        Expression coefficient = Expression.Constant(Rational.One);
        var degree = Rational.Zero;
        bool Walk(Expression u, int sign)
        {
            switch (u)
            {
                case NegateExpression n: coefficient = -coefficient; return Walk(n.Operand, sign);
                case MultiplyExpression m when m.GetType() == typeof(MultiplyExpression): return Walk(m.Left, sign) && Walk(m.Right, sign);
                case DivideExpression d when d.GetType() == typeof(DivideExpression): return Walk(d.Left, sign) && Walk(d.Right, -sign);
                case VariableExpression v when v.Name == x: degree += sign; return true;
                case PowerExpression { Base: VariableExpression b, Exponent: ConstantExpression { Value: var k } } when b.Name == x: degree += sign * k; return true;
                default:
                    if (u.GetVariables().Contains(x))
                    {
                        return false;
                    }

                    coefficient = sign > 0 ? coefficient * u : coefficient / u;
                    return true;
            }
        }

        return Walk(w, 1) && degree.IsPositive ? coefficient.Tidy() : null;
    }

    // c x^A ln(x)^B with letters in A or B: the power of x decides against every power of the logarithm
    private static Lim? LogarithmAgainstPower(List<(Expression Factor, int Power)> factors, string x)
    {
        Expression a = Expression.Constant(Rational.Zero), constant = Expression.Constant(Rational.One);
        bool logarithm = false, letters = false;
        foreach (var (factor, power) in factors)
        {
            var (b, k) = factor is PowerExpression p && !p.Exponent.GetVariables().Contains(x) ? (p.Base, p.Exponent) : (factor, Expression.Constant(Rational.One));
            if (IsVariableOrLog(b, x))
            {
                letters |= !k.GetVariables().IsEmpty;
                if (b is VariableExpression)
                {
                    a = power > 0 ? a + k : a - k;
                }
                else
                {
                    logarithm = true;
                }
            }
            else if (!factor.GetVariables().Contains(x))
            {
                constant = power > 0 ? constant * factor : constant / factor;
            }
            else
            {
                return null;
            }
        }

        a = a.Tidy();
        constant = constant.Tidy();
        var sign = Assumptions.IsPositive(constant) ? 1 : Assumptions.IsNegative(constant) ? -1 : 0;
        if (!logarithm || !letters || a.IsZero || sign == 0)
        {
            return null;
        }

        var grows = Assumptions.IsPositive(a) || (Assumptions.IsNegative(a) ? false : throw new UndecidedSignException(a));
        Steps.Add("A power of x dominates every power of ln(x)", null, "growth of the logarithm");
        return grows ? Lim.Infinity(sign) : Zero(sign);
    }

    private static Lim Quotient(Expression a, Expression b, string x, Approach ap, ref int budget)
    {
        if (ap.Point is null && ExponentialDominance(a / b, x) is { } dominated)
        {
            return dominated;
        }

        var la = Of(a, x, ap, ref budget);
        var lb = Of(b, x, ap, ref budget);
        if (la.Kind == LimitKind.Unknown || lb.Kind == LimitKind.Unknown)
        {
            return Lim.Unknown;
        }
        // the quotient is only defined where a divisor without x does not vanish
        if (la.IsFinite && lb is { IsFinite: true, SignOpen: true } && (!b.GetVariables().Contains(x) || Assumptions.IsNonZero(lb.Value!)))
        {
            return Fin(la.Value! / lb.Value!);
        }

        if (la is { IsFinite: true, SignOpen: true } && lb is { IsFinite: true, SignOpen: false, IsZero: false })
        {
            return Fin(la.Value! / lb.Value!);
        }

        if ((la.IsZero && lb.IsZero) || (la.IsInfinite && lb.IsInfinite))
        {
            return LHopital(a, b, la.IsZero ? "0/0" : "∞/∞", x, ap, ref budget);
        }

        if (lb.IsZero)
        {
            int side = lb.Side != 0 ? lb.Side : SampleSign(b, x, ap);
            if (side == 0)
            {
                return Lim.Unknown;
            }

            if (la.IsFinite)
            {
                return Lim.Infinity(la.Sign * side);
            }

            if (la.IsInfinite)
            {
                return Lim.Infinity(la.InfinitySign * side);
            }

            return Lim.Unknown;
        }
        if (lb.IsFinite)
        {
            if (la.IsFinite)
            {
                var r = Fin(la.Value! / lb.Value!);
                if (!r.SignOpen && r.IsZero)
                {
                    r = r with { Side = la.Side * lb.Sign };
                }

                return r;
            }
            if (la.IsInfinite)
            {
                return Lim.Infinity(la.InfinitySign * lb.Sign);
            }

            return la; // bounded or oscillating divided by a non-zero constant
        }
        if (lb.IsInfinite)
        {
            if (la.IsFinite)
            {
                return Zero(la.SignOpen ? 0 : la.IsZero ? la.Side * lb.InfinitySign : la.Sign * lb.InfinitySign);
            }

            if (la.Kind is LimitKind.Bounded or LimitKind.Oscillates)
            {
                Steps.Add("Bounded numerator over an unbounded denominator: the quotient tends to 0", null, "squeeze theorem");
                return Zero(0);
            }
        }
        return Lim.Unknown;
    }

    private const int LHopitalMaxNodes = 200;

    private static bool FitsIn(Expression e, ref int nodes)
    {
        if (--nodes < 0)
        {
            return false;
        }

        foreach (var child in e.GetChildren())
        {
            if (!FitsIn(child, ref nodes))
            {
                return false;
            }
        }

        return true;
    }

    private static Lim LHopital(Expression a, Expression b, string form, string x, Approach ap, ref int budget)
    {
        if (budget-- <= 0)
        {
            return Lim.Unknown;
        }

        var da = Antiderivatives.Quiet(() => a.Differentiate(x)).Tidy();
        var db = Antiderivatives.Quiet(() => b.Differentiate(x)).Tidy();
        // repeated differentiation can double the size each time; such a chain practically never ends in a limit
        var size = LHopitalMaxNodes;
        if (!FitsIn(da, ref size) || !FitsIn(db, ref size))
        {
            return Lim.Unknown;
        }

        if (Steps.IsRecording)
        {
            Steps.AddFormula($"Indeterminate form {form}: L'Hôpital's rule",
                $"\\lim \\frac{{{a.ToLatex()}}}{{{b.ToLatex()}}} = \\lim \\frac{{{da.ToLatex()}}}{{{db.ToLatex()}}}", "L'Hôpital's rule");
        }

        return Of(Divide(da, db), x, ap, ref budget);
    }

    // ---- powers and functions --------------------------------------------------------------------------

    private static Lim Power(Expression b, Expression e, string x, Approach ap, ref int budget)
    {
        if (e is not ConstantExpression { Value: var r })
        {
            return Of(Expression.Exp((e * Expression.Function("ln", b)).Tidy()), x, ap, ref budget);
        }

        var lb = Of(b, x, ap, ref budget);
        if (r.IsInteger)
        {
            var n = (int)r.Numerator;
            int parity = Math.Abs(n) % 2 == 1 ? 1 : 0;
            if (n == 0)
            {
                return Fin(C(Rational.One));
            }

            switch (lb.Kind)
            {
                case LimitKind.Finite when lb.SignOpen && n > 0:
                    return Fin(Expression.Pow(lb.Value!, C(r)));
                case LimitKind.Finite when !lb.IsZero:
                    return Fin(Expression.Pow(lb.Value!, C(r)));
                case LimitKind.Finite:
                    {
                        int side = lb.Side != 0 ? lb.Side : SampleSign(b, x, ap);
                        int sign = parity == 1 ? side : 1;
                        if (n > 0)
                        {
                            return Zero(side == 0 && parity == 1 ? 0 : sign);
                        }

                        return side == 0 && parity == 1 ? Lim.Unknown : Lim.Infinity(sign);
                    }
                case LimitKind.PlusInfinity or LimitKind.MinusInfinity:
                    {
                        int sign = parity == 1 ? lb.InfinitySign : 1;
                        return n > 0 ? Lim.Infinity(sign) : Zero(sign);
                    }
                case LimitKind.Bounded or LimitKind.Oscillates:
                    return n > 0 ? Lim.BoundedUnknown : Lim.Unknown;
                default:
                    return Lim.Unknown;
            }
        }
        // non-integer exponent: base must be non-negative
        switch (lb.Kind)
        {
            case LimitKind.Finite when !lb.IsZero && lb.Approx.IsPositive:
                return Fin(Expression.Pow(lb.Value!, C(r)));
            case LimitKind.Finite when lb.IsZero && lb.Side >= 0:
                return r.IsPositive ? Zero(1) : Lim.Infinity(1);
            case LimitKind.PlusInfinity:
                return r.IsPositive ? Lim.Infinity(1) : Zero(1);
            case LimitKind.Bounded or LimitKind.Oscillates when r.IsPositive:
                return Lim.BoundedUnknown;
            default:
                return Lim.Unknown;
        }
    }

    // u -> 1 and v -> ±∞: lim u^v = exp(lim (u - 1) v), since ln u ~ u - 1. With u = n/d and v = p/q the product is the
    // single quotient (n - d) p / (d q), which L'Hôpital's rule handles far better than ln(n/d) / (q/p).
    private static Lim? OneToTheInfinity(Expression b, Expression e, string x, Approach ap)
    {
        if (!b.GetVariables().Contains(x) || !e.GetVariables().Contains(x))
        {
            return null;
        }

        int budget = 12;
        using (Steps.Suppress())
        {
            var lb = Of(b, x, ap, ref budget);
            if (lb.Kind != LimitKind.Finite || lb.SignOpen || lb.Value is not ConstantExpression { Value: var one } || one != Rational.One
                || !Of(e, x, ap, ref budget).IsInfinite)
            {
                return null;
            }
        }

        var (n, d) = b is DivideExpression u ? (u.Left, u.Right) : (b, C(Rational.One));
        var (p, q) = e is DivideExpression v ? (v.Left, v.Right) : (e, C(Rational.One));
        var product = Quotient(((n - d) * p).Tidy(), (d * q).Tidy(), x, ap, ref budget);
        if (!product.IsFinite || product.SignOpen)
        {
            return null;
        }

        Steps.AddFormula("Indeterminate form 1^∞", $"\\lim u^v = e^{{\\lim (u - 1) v}} = e^{{{product.Value!.ToLatex()}}}", "1^∞");
        return Fin(Expression.Exp(product.Value!));
    }

    private static Lim Function(string name, Expression arg, string x, Approach ap, ref int budget)
    {
        if (name == "sqrt")
        {
            return Power(arg, C(new Rational(1, 2)), x, ap, ref budget);
        }

        var u = Of(arg, x, ap, ref budget);
        if (u.Kind == LimitKind.Unknown)
        {
            return Lim.Unknown;
        }

        var pi = Expression.Pi;
        switch (name)
        {
            case "exp":
                return u.Kind switch
                {
                    LimitKind.Finite => Fin(Expression.Exp(u.Value!)),
                    LimitKind.PlusInfinity => Lim.Infinity(1),
                    LimitKind.MinusInfinity => Zero(1),
                    _ => u,
                };
            case "ln" or "log":
                return u.Kind switch
                {
                    LimitKind.Finite when u.IsZero && u.Side >= 0 => Lim.Infinity(-1),
                    LimitKind.Finite when u.Approx.IsPositive => Fin(Expression.Function(name, u.Value!), ProbeSide(name, arg, x, ap)),
                    LimitKind.PlusInfinity => Lim.Infinity(1),
                    _ => Lim.Unknown,
                };
            case "abs":
                return u.Kind switch
                {
                    LimitKind.Finite => !u.SignOpen && u.IsZero ? Zero(1) : Fin(Expression.Abs(u.Value!)),
                    LimitKind.PlusInfinity or LimitKind.MinusInfinity => Lim.Infinity(1),
                    _ => Lim.BoundedUnknown,
                };
            case "sin" or "cos":
                if (u.IsFinite)
                {
                    return Fin(Expression.Function(name, u.Value!), ProbeSide(name, arg, x, ap));
                }

                if (u.IsInfinite)
                {
                    return Lim.Oscillating;
                }

                return Lim.BoundedUnknown;
            case "arctan" or "atan":
                if (u.IsFinite)
                {
                    return Fin(Expression.Function("arctan", u.Value!), u.Side);
                }

                if (u.IsInfinite)
                {
                    return Fin(u.InfinitySign * pi / 2);
                }

                return u;
            case "tanh":
                if (u.IsFinite)
                {
                    return Fin(Expression.Function(name, u.Value!), u.Side);
                }

                if (u.IsInfinite)
                {
                    return Fin(C(u.InfinitySign));
                }

                return u;
            case "erf":
                if (u.IsFinite)
                {
                    return Fin(Expression.Function(name, u.Value!), u.Side);
                }

                if (u.IsInfinite)
                {
                    return Fin(C(u.InfinitySign));
                }

                return u;
            case "sinh":
                if (u.IsFinite)
                {
                    return Fin(Expression.Function(name, u.Value!), u.Side);
                }

                if (u.IsInfinite)
                {
                    return u;
                }

                return Lim.BoundedUnknown;
            case "cosh":
                if (u.IsFinite)
                {
                    return Fin(Expression.Function(name, u.Value!));
                }

                if (u.IsInfinite)
                {
                    return Lim.Infinity(1);
                }

                return Lim.BoundedUnknown;
            case "tan" or "cot" or "sec" or "csc":
                {
                    if (!u.IsFinite)
                    {
                        return Lim.Unknown;
                    }
                    // pole where the cosine (tan, sec) or the sine (cot, csc) vanishes: the sign near the point decides
                    var den = name is "tan" or "sec" ? Expression.Cos(u.Value!) : Expression.Sin(u.Value!);
                    if (Approximate(den) is { } dv && Rational.Abs(dv) < ZeroTolerance)
                    {
                        int side = ProbeSide(name, arg, x, ap);
                        return side == 0 ? Lim.Unknown : Lim.Infinity(side);
                    }
                    return Fin(Expression.Function(name, u.Value!), ProbeSide(name, arg, x, ap));
                }
            default:
                if (u.IsFinite)
                {
                    return Fin(Expression.Function(name, u.Value!), ProbeSide(name, arg, x, ap));
                }

                return Lim.Unknown;
        }
    }

    private static int ProbeSide(string name, Expression arg, string x, Approach ap) => SampleSign(Expression.Function(name, arg), x, ap);

    /// <summary>Sign of <paramref name="e"/> at points close to the limit, if it is the same at all of them.</summary>
    internal static int SampleSign(Expression e, string x, Approach ap)
    {
        int sign = 2;
        foreach (var t in ap.Samples())
        {
            if (SignAt(e, x, t) is not { } s)
            {
                return 0;
            }

            if (sign == 2)
            {
                sign = s;
            }
            else if (s != sign)
            {
                return 0;
            }
        }
        return sign == 2 ? 0 : sign;
    }
}
