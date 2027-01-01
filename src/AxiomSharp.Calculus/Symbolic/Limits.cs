using System.Numerics;
using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Solving;

namespace AxiomSharp.Calculus;

/// <summary>Result of a limit computation.</summary>
/// <param name="Value">The finite limit, if it exists.</param>
/// <param name="Infinity">$+1$ or $-1$ if the limit is $+\infty$ / $-\infty$, otherwise $0$.</param>
/// <param name="Exists">False if the limit does not exist (for example different one-sided limits).</param>
/// <param name="Method">How the limit was found.</param>
/// <param name="IsExact">True if the result is exact as it stands: <paramref name="Value"/>, the infinity or the non-existence. False
/// if <paramref name="Value"/> is a rounded number: an irrational limit such as $e$ (then <see cref="Symbolic"/> holds the exact term)
/// or a numerical extrapolation (no <see cref="Symbolic"/>).</param>
public sealed record LimitValue(Rational? Value, int Infinity, bool Exists, LimitMethod Method, bool IsExact)
{
    internal LimitValue(Rational? value, int infinity, bool exists, (LimitMethod Method, string Text) method, bool isExact)
        : this(value, infinity, exists, method.Method, isExact) => Description = method.Text;

    /// <summary>The method as readable text, or why the limit does not exist.</summary>
    public string Description { get => _description ?? Method.ToString(); init => _description = value; }

    private readonly string? _description;

    /// <summary>True for a finite limit.</summary>
    public bool IsFinite => Exists && (Value.HasValue || Symbolic is not null);

    /// <summary>
    /// The exact value of a finite limit as an expression (for example $\pi/2$), when it was found symbolically. For an
    /// irrational limit <see cref="Value"/> is then its approximation to 30 digits. For a limit that depends on further variables
    /// (for example $\lim_{x\to0}\frac{\sin ax}{x} = a$) <see cref="Value"/> is <c>null</c>.
    /// </summary>
    public Expression? Symbolic { get; init; }

    /// <summary>
    /// The finite limit as a term: <see cref="Symbolic"/> if there is one, otherwise <see cref="Value"/>, marked as approximate
    /// (<see cref="ConstantExpression.IsApproximate"/>) unless <see cref="IsExact"/>.
    /// </summary>
    /// <exception cref="InvalidOperationException">The limit is infinite or does not exist.</exception>
    public Expression ToExpression() => !IsFinite
        ? throw new InvalidOperationException($"The limit is not finite: {this}.")
        : Symbolic ?? (IsExact ? Expression.Constant(Value!.Value) : ConstantExpression.Approximately(Value!.Value));

    /// <inheritdoc/>
    public override string ToString() => !Exists ? "does not exist" : Infinity != 0 ? (Infinity > 0 ? "+∞" : "-∞") : $"{(object?)Value ?? Symbolic}";
}

/// <summary>Direction from which a limit point is approached.</summary>
public enum LimitDirection
{
    /// <summary>Both sides; the one-sided limits must agree.</summary>
    Both,
    /// <summary>From the left ($x \to a^-$).</summary>
    Left,
    /// <summary>From the right ($x \to a^+$).</summary>
    Right
}

/// <summary>
/// Limits of functions $\lim_{x\to a} f(x)$ and $\lim_{x\to\pm\infty} f(x)$.
/// </summary>
/// <remarks>
/// <para>Methods, in this order:</para>
/// <list type="number">
/// <item>Rational functions $P/Q$: exact, after cancelling $\gcd(P, Q)$; at infinity by comparing the degrees
/// ($\lim P/Q = p_n/q_n$ for equal degrees, $0$ if $\deg P \lt \deg Q$, $\pm\infty$ otherwise).</item>
/// <item>Substitution of $a$ if $f$ is defined there (continuity of the elementary functions).</item>
/// <item>L'Hôpital's rule for the indeterminate forms $\frac00$: $\lim \frac{f}{g} = \lim \frac{f'}{g'}$, repeated up to five times.</item>
/// <item>$\pm\frac{c}{0}$: the sign of $f$ on both sides decides between $\pm\infty$ and "does not exist".</item>
/// <item>At infinity, $x = 1/t$ reduces to a one-sided limit $t \to 0^{+}$; if nothing applies, a numerical
/// Richardson extrapolation of $f(x_k)$ is returned with <see cref="LimitValue.IsExact"/> = false.</item>
/// </list>
/// <para>What is known about the symbols is used. The variable stays in its domain: for $x &gt; 0$ the point $0$ is approached from the right only,
/// and $|x| = x$. Further variables are allowed if their domains, guards or <see cref="Assumptions"/> decide the signs that matter:
/// $\lim_{x\to\infty} e^{-ax} = 0$ needs $a &gt; 0$, $\lim_{x\to0}\frac{\sin ax}{x} = a$ needs nothing.</para>
/// </remarks>
public static partial class Limits
{
    private const int Digits = 30;

    /// <summary>Typed-variable form of the overload that takes the variable by name.</summary>
    public static LimitValue Limit(Expression f, VariableExpression variable, Rational point, LimitDirection direction = LimitDirection.Both)
        => SymbolIsolation.Distinct([f], [variable], (e, v) => Limit(e[0], v[0].Name, point, direction, Assumptions.DomainOf(variable)), Restore);

    /// <exception cref="NotSupportedException">The limit depends on further variables in a way that the assumptions about them do not decide.</exception>
    /// <summary>Computes $\lim_{x\to a} f(x)$ (two-sided unless <paramref name="direction"/> says otherwise).</summary>
    public static LimitValue Limit(Expression f, string variable, Rational point, LimitDirection direction = LimitDirection.Both)
    {
        ArgumentNullException.ThrowIfNull(f);
        return Limit(f, variable, point, direction, DomainOf(f, variable));
    }

    private static LimitValue Limit(Expression f, string variable, Rational point, LimitDirection direction, Domain domain)
    {
        Steps.AddFormula("Limit", $"\\lim_{{{variable} \\to {LatexFormatter.Format(point)}{Side(direction)}}} {f.ToLatex()}");
        var (fromLeft, fromRight) = Sides(domain, point);
        LimitValue r;
        if (direction == LimitDirection.Left ? !fromLeft : direction == LimitDirection.Right ? !fromRight : !fromLeft && !fromRight)
        {
            r = new LimitValue(null, 0, false, (LimitMethod.PointNotApproached, $"the point is not approached within {variable} ∈ {domain}"), true);
        }
        else
        {
            if (direction == LimitDirection.Both && fromLeft != fromRight)
            {
                direction = fromLeft ? LimitDirection.Left : LimitDirection.Right;
                Steps.Add($"{variable} ∈ {domain}: only the limit from the {(fromLeft ? "left" : "right")} exists", rule: "assumption");
            }
            f = Assumptions.Refine(f.Tidy()).Tidy();
            r = f.GetVariables().Any(v => v != variable) ? WithLetters(f, variable, point, direction) : Sided(f, variable, point, direction);
        }
        Steps.AddFormula($"Result ({r.Description})", $"\\lim_{{{variable} \\to {LatexFormatter.Format(point)}{Side(direction)}}} {f.ToLatex()} = {Latex(r)}");
        return r;
    }

    /// <summary>Typed-variable form of the overload that takes the variable by name.</summary>
    public static LimitValue LimitAtInfinity(Expression f, VariableExpression variable, int sign = 1)
        => SymbolIsolation.Distinct([f], [variable], (e, v) => LimitAtInfinity(e[0], v[0].Name, sign, Assumptions.DomainOf(variable)), Restore);

    /// <exception cref="NotSupportedException">The limit depends on further variables in a way that the assumptions about them do not decide.</exception>
    /// <summary>Computes $\lim_{x\to+\infty} f(x)$ (or $-\infty$ for <paramref name="sign"/> = -1).</summary>
    public static LimitValue LimitAtInfinity(Expression f, string variable, int sign = 1)
    {
        ArgumentNullException.ThrowIfNull(f);
        return LimitAtInfinity(f, variable, sign, DomainOf(f, variable));
    }

    private static LimitValue LimitAtInfinity(Expression f, string variable, int sign, Domain domain)
    {
        var inf = sign >= 0 ? "\\infty" : "-\\infty";
        Steps.AddFormula("Limit", $"\\lim_{{{variable} \\to {inf}}} {f.ToLatex()}");
        sign = sign >= 0 ? 1 : -1;
        LimitValue r;
        if (domain.IsReal && !domain.Range.Intervals.Any(i => (sign > 0 ? i.Upper : i.Lower) is null))
        {
            r = new LimitValue(null, 0, false, (LimitMethod.PointNotApproached, $"the point is not approached within {variable} ∈ {domain}"), true);
        }
        else
        {
            f = Assumptions.Refine(f.Tidy()).Tidy();
            if (f.GetVariables().Any(v => v != variable))
            {
                r = WithLetters(f, variable, null, sign > 0 ? LimitDirection.Right : LimitDirection.Left);
            }
            else
            {
                r = AtInfinity(LimitAlgebra.OneSided(f, variable, Approach.Infinity(sign)).Tidy(), variable, sign);
            }
        }
        Steps.AddFormula($"Result ({r.Description})", $"\\lim_{{{variable} \\to {inf}}} {f.ToLatex()} = {Latex(r)}");
        return r;
    }

    private static LimitValue Restore(LimitValue r, Func<Expression, Expression> back) => r.Symbolic is { } s ? r with { Symbolic = back(s) } : r;

    private static Domain DomainOf(Expression f, string variable)
        => f.GetSymbols().Where(s => s.Name == variable).Take(2).ToList() is [var symbol] ? Assumptions.DomainOf(symbol) : Domain.Dynamic;

    // from which sides the point can be approached without leaving the domain; integers count as samples of a real variable
    private static (bool Left, bool Right) Sides(Domain domain, Rational point)
    {
        if (!domain.IsReal || domain.Set == NumberSet.Integer)
        {
            return (true, true);
        }

        Expression a = Expression.Constant(point);
        return (domain.Range.Intersect(IntervalSet.Of(RealInterval.LessThan(a))).Intervals.Any(i => a.Equals(i.Upper)),
            domain.Range.Intersect(IntervalSet.Of(RealInterval.GreaterThan(a))).Intervals.Any(i => a.Equals(i.Lower)));
    }

    // a kink or a jump (|x|, sgn x, floor x): each side has its own formula
    private static LimitValue Sided(Expression f, string x, Rational a, LimitDirection dir)
    {
        if (!LimitAlgebra.HasJump(f, x))
        {
            return At(f, x, a, dir, 0);
        }

        LimitValue One(LimitDirection d) => At(LimitAlgebra.OneSided(f, x, d == LimitDirection.Left ? Approach.Left(a) : Approach.Right(a)).Tidy(), x, a, d, 0);
        if (dir != LimitDirection.Both)
        {
            return One(dir);
        }

        var l = One(LimitDirection.Left);
        var r = One(LimitDirection.Right);
        if (!l.Exists || !r.Exists)
        {
            return l.Exists ? r : l;
        }

        bool same = l.Infinity == r.Infinity && (l.Infinity != 0 || Near0(l.Value!.Value - r.Value!.Value));
        return same ? r with { IsExact = l.IsExact && r.IsExact } : new LimitValue(null, 0, false, (LimitMethod.OneSidedLimitsDiffer, "one-sided limits differ"), l.IsExact && r.IsExact);
    }

    // further variables: only the algebra of limits, with the signs that follow from the assumptions
    private static LimitValue WithLetters(Expression f, string x, Rational? a, LimitDirection dir)
    {
        LimitValue One(LimitDirection d)
        {
            int side = d == LimitDirection.Left ? -1 : 1;
            Expression? undecided = null;
            // where the letters stand in the orders of growth, their comparison finds the cases
            bool ordersFirst = a is null && Orders.LettersInOrders(f, x);
            if (ordersFirst && ByOrders(side, out undecided) is { } first)
            {
                return first;
            }

            if (undecided is null)
            {
                var lim = LimitAlgebra.ComputeWithLetters(f, x, new Approach(a, side), out undecided);
                if (lim.IsFinite)
                {
                    return new LimitValue((lim.Value as ConstantExpression)?.Value, 0, true, (LimitMethod.AlgebraOfLimits, "algebra of limits"), true) { Symbolic = lim.Value };
                }

                if (FromLim(lim) is { } known)
                {
                    return known;
                }

                if (!ordersFirst)
                {
                    if (ByOrders(side, out var needed) is { } second)
                    {
                        return second;
                    }

                    undecided = needed ?? undecided;
                }
            }

            throw undecided is null
                ? new NotSupportedException($"The limit depends on '{f.GetVariables().First(v => v != x)}' and the algebra of limits does not decide it. Substitute a value for it first.")
                : new NotSupportedException($"The limit depends on the sign of {undecided}. Declare a domain for its variables (scope.Positive(out var a)), assume it (using (Assumptions.That(a > 0))) or ask for LimitCases.") { Data = { [UndecidedKey] = undecided } };
        }

        LimitValue? ByOrders(int side, out Expression? needed)
        {
            needed = null;
            // x -> -∞: f(-x) for x -> +∞
            var g = a is null && side < 0 ? f.Substitute(x, -Expression.Variable(x)).Tidy() : f;
            try
            {
                return Orders.Limit(g, x, a, side);
            }
            catch (UndecidedSignException e)
            {
                needed = e.Expression;
                return null;
            }
            catch (Exception e) when (e is ArithmeticException or ArgumentException or NotSupportedException or InvalidOperationException)
            {
                return null;
            }
        }

        if (dir != LimitDirection.Both)
        {
            return One(dir);
        }

        var l = One(LimitDirection.Left);
        var r = One(LimitDirection.Right);
        if (!l.Exists || !r.Exists)
        {
            return l.Exists ? r : l;
        }

        bool same = l.Infinity == r.Infinity && (l.Infinity != 0 || (l.Symbolic! - r.Symbolic!).Simplify().IsZero);
        return same ? r : new LimitValue(null, 0, false, (LimitMethod.OneSidedLimitsDiffer, "one-sided limits differ"), true);
    }

    private static string Side(LimitDirection d) => d switch { LimitDirection.Left => "^-", LimitDirection.Right => "^+", _ => "" };

    private static string Latex(LimitValue r) => !r.Exists ? "\\text{does not exist}" : r.Infinity > 0 ? "\\infty" : r.Infinity < 0 ? "-\\infty" : r.Value is null ? r.Symbolic!.ToLatex() : LatexFormatter.Format(r.Value!.Value);

    private static LimitValue Finite(Rational v, (LimitMethod Kind, string Text) method, bool exact = true) => new(v, 0, true, method, exact);

    private static Rational? TryEval(Expression e, string x, Rational at) => LimitAlgebra.ValueAt(e, x, at, Digits, flushTiny: true);

    private static Rational? ExactAt(Expression f, string x, Rational a)
    {
        try { return f.Substitute(x, Expression.Constant(a)).Tidy() is ConstantExpression c ? c.Value : null; }
        catch (Exception ex) when (ex is ArithmeticException or InvalidOperationException or ArgumentException) { return null; }
    }

    private static LimitValue At(Expression f, string x, Rational a, LimitDirection dir, int depth)
    {
        // 1. rational functions: cancel common factors
        if (SplitQuotient(f, out var num, out var den)
            && Polynomial.TryFrom(num, x, out var p) && Polynomial.TryFrom(den, x, out var q) && !q.IsZero)
        {
            var g = PolyMath.Gcd(p, q);
            if (g.Degree >= 1)
            {
                p = p.DivRem(g).Quotient;
                q = q.DivRem(g).Quotient;
                Steps.AddFormula("Cancel the common factor", $"{f.ToLatex()} = \\frac{{{p.ToExpression(Expression.Variable(x)).ToLatex()}}}{{{q.ToExpression(Expression.Variable(x)).ToLatex()}}}", "cancellation");
            }
            var pv = p.Evaluate(a);
            var qv = q.Evaluate(a);
            if (!qv.IsZero)
            {
                return Finite(pv / qv, (LimitMethod.RationalFunction, "rational function"));
            }

            return Pole(f, x, a, dir, (LimitMethod.Pole, "pole of a rational function"));
        }

        // 2. substitution
        if (TryEval(f, x, a) is { } direct && depth == 0 && !SplitQuotient(f, out _, out _))
        {
            return ExactAt(f, x, a) is { } e0 ? Finite(e0, (LimitMethod.Substitution, "substitution (continuity)")) : Finite(direct, (LimitMethod.Substitution, "substitution (continuity)"), IsRationalOnly(f));
        }

        if (SplitQuotient(f, out num, out den))
        {
            var nv = TryEval(num, x, a);
            var dv = TryEval(den, x, a);
            if (nv is { } n0 && dv is { } d0)
            {
                if (!Near0(d0))
                {
                    return ExactAt(f, x, a) is { } e1 ? Finite(e1, (LimitMethod.Substitution, "substitution (continuity)")) : Finite(n0 / d0, (LimitMethod.Substitution, "substitution (continuity)"), IsRationalOnly(f));
                }

                if (Near0(n0) && depth < 5)
                {
                    // 0/0: L'Hôpital
                    var dn = Antiderivatives.Quiet(() => num.Differentiate(x));
                    var dd = Antiderivatives.Quiet(() => den.Differentiate(x));
                    var next = (dn / dd).Tidy();
                    Steps.AddFormula("Indeterminate form 0/0: L'Hôpital's rule", $"\\lim \\frac{{{num.ToLatex()}}}{{{den.ToLatex()}}} = \\lim \\frac{{{dn.ToLatex()}}}{{{dd.ToLatex()}}}", "L'Hôpital's rule");
                    var r = At(SplitQuotient(next, out _, out _) ? next : dn / dd, x, a, dir, depth + 1);
                    return r with { Method = LimitMethod.LHopital, Description = "L'Hôpital's rule" };
                }
                if (!Near0(n0))
                {
                    return Pole(f, x, a, dir, (LimitMethod.Pole, "c/0"));
                }
            }
        }
        else if (TryEval(f, x, a) is { } v)
        {
            return Finite(v, (LimitMethod.Substitution, "substitution (continuity)"), IsRationalOnly(f));
        }

        if (Structural(f, x, a, dir) is { } structural)
        {
            return structural;
        }

        return Numeric(f, x, a, dir);
    }

    // algebra of limits (LimitAlgebra), both one-sided limits for a two-sided limit
    private static LimitValue? Structural(Expression f, string x, Rational a, LimitDirection dir)
    {
        if (dir != LimitDirection.Both)
        {
            return FromLim(LimitAlgebra.Compute(f, x, new Approach(a, dir == LimitDirection.Left ? -1 : 1)));
        }

        var left = LimitAlgebra.Compute(f, x, Approach.Left(a));
        var right = LimitAlgebra.Compute(f, x, Approach.Right(a));
        if (FromLim(left) is not { } l || FromLim(right) is not { } r)
        {
            return null;
        }

        bool same = l.Exists && r.Exists && l.Infinity == r.Infinity
                    && (l.Infinity != 0 || Rational.Abs(l.Value!.Value - r.Value!.Value) < LimitAlgebra.ZeroTolerance);
        return same ? l : new LimitValue(null, 0, false, (LimitMethod.OneSidedLimitsDiffer, "one-sided limits differ"), true);
    }

    internal static LimitValue? FromLim(Lim l) => l.Kind switch
    {
        LimitKind.Finite => l.Value is ConstantExpression { IsApproximate: false } c
            ? new LimitValue(c.Value, 0, true, (LimitMethod.AlgebraOfLimits, "algebra of limits"), true) { Symbolic = c }
            : new LimitValue(RationalMath.Round(l.Approx, Digits), 0, true, (LimitMethod.AlgebraOfLimits, "algebra of limits"), false) { Symbolic = l.Value },
        LimitKind.PlusInfinity => new LimitValue(null, 1, true, (LimitMethod.AlgebraOfLimits, "algebra of limits"), true),
        LimitKind.MinusInfinity => new LimitValue(null, -1, true, (LimitMethod.AlgebraOfLimits, "algebra of limits"), true),
        LimitKind.Oscillates => new LimitValue(null, 0, false, (LimitMethod.BoundedOscillation, "bounded oscillation (no limit)"), true),
        _ => null,
    };

    private static bool Near0(Rational v) => Rational.Abs(v) < new Rational(1, BigInteger.Pow(10, Digits - 5));

    private static bool IsRationalOnly(Expression f)
        => f is ConstantExpression or VariableExpression
           || (f is not FunctionExpression && f.GetChildren().Count > 0 && f.GetChildren().All(IsRationalOnly)
               && !(f is PowerExpression { Exponent: ConstantExpression { Value.IsInteger: false } }));

    private static bool SplitQuotient(Expression f, out Expression num, out Expression den)
    {
        switch (f)
        {
            case DivideExpression d when d.GetType() == typeof(DivideExpression):
                num = d.Left; den = d.Right; return true;
            case MultiplyExpression { Left: ConstantExpression c, Right: DivideExpression d2 } when d2.GetType() == typeof(DivideExpression):
                num = c * d2.Left; den = d2.Right; return true;
            case PowerExpression { Exponent: ConstantExpression { Value: var e } } pw when e.IsInteger && e.IsNegative:
                num = Expression.Constant(Rational.One); den = Expression.Pow(pw.Base, Expression.Constant(-e)); return true;
        }
        num = den = f;
        return false;
    }

    private static LimitValue Pole(Expression f, string x, Rational a, LimitDirection dir, (LimitMethod Kind, string Text) method)
    {
        var eps = new Rational(1, BigInteger.Pow(10, 12));
        int SignAt(Rational t) => TryEval(f, x, t) is { } v ? v.Numerator.Sign : 0;
        int left = SignAt(a - eps), right = SignAt(a + eps);
        return dir switch
        {
            LimitDirection.Left => new LimitValue(null, left, left != 0, method, true),
            LimitDirection.Right => new LimitValue(null, right, right != 0, method, true),
            _ => left == right && left != 0
                ? new LimitValue(null, left, true, method, true)
                : new LimitValue(null, 0, false, (LimitMethod.OneSidedLimitsDiffer, "one-sided limits differ"), true)
        };
    }

    private static LimitValue AtInfinity(Expression f, string x, int sign)
    {
        if (SplitQuotient(f, out var num, out var den)
            && Polynomial.TryFrom(num, x, out var p) && Polynomial.TryFrom(den, x, out var q) && !q.IsZero)
        {
            return PolynomialRatioAtInfinity(p, q, sign);
        }

        if (Polynomial.TryFrom(f, x, out var poly))
        {
            return PolynomialRatioAtInfinity(poly, Polynomial.Of(1), sign);
        }

        // x sin(1/x), x (e^(1/x) - 1): in t = ±1/x the inner reciprocals disappear (L'Hôpital's rule in x would only grow)
        if (ReciprocalForm(f, x, sign) is { } inner
            && Structural(inner, ReciprocalName, Rational.Zero, LimitDirection.Right) is { } reciprocal)
        {
            Steps.Add($"Substitute {x} = {(sign > 0 ? "" : "-")}1/t and let t -> 0+", inner, "substitution");
            return reciprocal;
        }

        if (FromLim(LimitAlgebra.Compute(f, x, Approach.Infinity(sign))) is { } structural)
        {
            return structural;
        }

        // x = ±1/t, t -> 0+
        var t = "t__lim";
        var substituted = f.Substitute(x, Expression.Constant(sign) / Expression.Variable(t)).Tidy();
        Steps.Add($"Substitute {x} = {(sign > 0 ? "" : "-")}1/t and let t -> 0+", substituted, "substitution");
        var r = At(substituted, t, Rational.Zero, LimitDirection.Right, 0);
        if (r.Exists && (r.IsExact || r.Symbolic is not null))
        {
            return r;
        }

        return NumericInfinity(f, x, sign);
    }

    private const string ReciprocalName = "t__lim";

    // f in t = ±1/x, if some function argument or exponent contains a reciprocal power of x; otherwise null
    private static Expression? ReciprocalForm(Expression f, string x, int sign)
    {
        var t = Expression.Variable(ReciprocalName);
        bool found = false;

        // x^k as a factor of a divisor or with a negative exponent
        static int PowerOf(Expression d, string x) => d switch
        {
            VariableExpression v when v.Name == x => 1,
            PowerExpression { Base: VariableExpression v, Exponent: ConstantExpression { Value: { IsInteger: true, IsPositive: true } k } }
                when v.Name == x && k.Numerator <= 32 => (int)k.Numerator,
            _ => 0,
        };

        Expression Reciprocal(int k)
        {
            var power = k == 1 ? (Expression)t : Expression.Pow(t, Expression.Constant(new Rational(k)));
            return sign < 0 && k % 2 == 1 ? -power : power;
        }

        Expression? Rewrite(Expression e, bool argument)
        {
            if (!e.GetVariables().Contains(x))
            {
                return e;
            }

            switch (e)
            {
                case VariableExpression:
                    return Expression.Constant(new Rational(sign)) / t;
                case DivideExpression d when d.GetType() == typeof(DivideExpression) && PowerOf(d.Right, x) is > 0 and var k:
                    found |= argument;
                    return Rewrite(d.Left, argument) is { } above ? above * Reciprocal(k) : null;
                case PowerExpression { Base: VariableExpression, Exponent: ConstantExpression { Value: { IsInteger: true, IsNegative: true } m } } when m.Numerator >= -32:
                    found |= argument;
                    return Reciprocal((int)-m.Numerator);
                case NegateExpression n:
                    return Rewrite(n.Operand, argument) is { } o ? -o : null;
                case FunctionExpression fn when fn.GetType() == typeof(FunctionExpression):
                    return Rewrite(fn.Argument, true) is { } a ? Expression.Function(fn.FunctionName, a) : null;
                case PowerExpression pow when pow.GetType() == typeof(PowerExpression):
                    return Rewrite(pow.Base, argument) is { } b && Rewrite(pow.Exponent, true) is { } ex ? Expression.Pow(b, ex) : null;
                case BinaryExpression bin when bin.GetType() == typeof(AddExpression) || bin.GetType() == typeof(SubtractExpression)
                        || bin.GetType() == typeof(MultiplyExpression) || bin.GetType() == typeof(DivideExpression):
                    if (Rewrite(bin.Left, argument) is not { } l || Rewrite(bin.Right, argument) is not { } r)
                    {
                        return null;
                    }

                    return bin is AddExpression ? l + r : bin is SubtractExpression ? l - r : bin is MultiplyExpression ? l * r : l / r;
                default:
                    return null;
            }
        }

        var result = Rewrite(f, false);
        return found ? result?.Tidy() : null;
    }

    private static LimitValue PolynomialRatioAtInfinity(Polynomial<Rational> p, Polynomial<Rational> q, int sign)
    {
        if (p.Degree < q.Degree)
        {
            return Finite(Rational.Zero, (LimitMethod.DegreeComparison, "degree of numerator < degree of denominator"));
        }

        if (p.Degree == q.Degree)
        {
            return Finite(p.LeadingCoefficient / q.LeadingCoefficient, (LimitMethod.DegreeComparison, "equal degrees: ratio of leading coefficients"));
        }

        int s = (p.LeadingCoefficient / q.LeadingCoefficient).Numerator.Sign * ((p.Degree - q.Degree) % 2 == 1 ? sign : 1);
        return new LimitValue(null, s, true, (LimitMethod.DegreeComparison, "degree of numerator > degree of denominator"), true);
    }

    // Richardson extrapolation of f(a ± h_k), h_k = 2^-k h0, assuming f = L + c1 h + c2 h² + ...
    private static LimitValue Numeric(Expression f, string x, Rational a, LimitDirection dir)
    {
        if (dir == LimitDirection.Both)
        {
            var l = Numeric(f, x, a, LimitDirection.Left);
            var r = Numeric(f, x, a, LimitDirection.Right);
            if (l.IsFinite && r.IsFinite && Rational.Abs(l.Value!.Value - r.Value!.Value) < new Rational(1, 1_000_000))
            {
                return Finite((l.Value.Value + r.Value.Value) / 2, (LimitMethod.NumericalExtrapolation, "numerical extrapolation"), false);
            }

            return new LimitValue(null, 0, false, (LimitMethod.NumericalExtrapolation, "numerical extrapolation: one-sided limits differ or do not exist"), false);
        }
        int s = dir == LimitDirection.Left ? -1 : 1;
        return Extrapolate(k => TryEval(f, x, a + s * new Rational(1, BigInteger.One << (k + 4))));
    }

    private static LimitValue NumericInfinity(Expression f, string x, int sign)
        => Extrapolate(k => TryEval(f, x, sign * new Rational(BigInteger.One << (k + 4))));

    private static LimitValue Extrapolate(Func<int, Rational?> sample)
    {
        const int K = 12;
        var table = new List<Rational[]>();
        Rational? previous = null;
        for (int k = 0; k < K; k++)
        {
            if (sample(k) is not { } v)
            {
                return new LimitValue(null, 0, false, (LimitMethod.NumericalExtrapolation, "numerical extrapolation failed (not evaluable)"), false);
            }

            var row = new Rational[k + 1];
            row[0] = RationalMath.Round(v, Digits);
            // geometric or faster decay: the extrapolation would only mix the large first samples back in
            if (k > 0 && Rational.Abs(v) < new Rational(1, BigInteger.Pow(10, 30)) && Rational.Abs(row[0]) * 1_000_000 <= Rational.Abs(table[k - 1][0])
                && !table[k - 1][0].IsZero)
            {
                return Finite(Rational.Zero, (LimitMethod.NumericalExtrapolation, "numerical extrapolation"), false);
            }

            for (int j = 1; j <= k; j++)
            {
                var pow = new Rational(BigInteger.One << j);
                row[j] = RationalMath.Round((pow * row[j - 1] - table[k - 1][j - 1]) / (pow - 1), Digits);
            }
            table.Add(row);
            var est = row[k];
            if (previous is { } prev && k >= 4 && Rational.Abs(est - prev) < new Rational(1, BigInteger.Pow(10, 12)))
            {
                return Finite(est, (LimitMethod.NumericalExtrapolation, "numerical extrapolation"), false);
            }

            previous = est;
        }
        var last = table[^1][0];
        if (Rational.Abs(last) > new Rational(BigInteger.Pow(10, 6)))
        {
            return new LimitValue(null, last.Numerator.Sign, true, (LimitMethod.NumericalExtrapolation, "numerical extrapolation (unbounded growth)"), false);
        }

        return new LimitValue(null, 0, false, (LimitMethod.NumericalExtrapolation, "numerical extrapolation did not settle"), false);
    }
}
