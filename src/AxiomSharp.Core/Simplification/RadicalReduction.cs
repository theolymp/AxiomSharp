using System.Numerics;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Core.Simplification;

/// <summary>Partial roots of rationals ($\sqrt 8 = 2\sqrt 2$), denesting of $\sqrt{a + b\sqrt c}$, and exact values of sine, cosine and tangent at multiples of $\pi/6$ and $\pi/4$ and of their inverses at the matching values.</summary>
internal static class RadicalReduction
{
    private const int TrialLimit = 10_000;

    /// <summary>
    /// $r^{p/q}$ for a positive rational $r$ as $c \cdot m^{1/q}$ with rational $c$ and an integer $m$ free of $q$-th powers of primes below 10000;
    /// null when nothing changes.
    /// </summary>
    public static Expression? Reduce(Rational value, Rational exponent)
    {
        if (value <= Rational.Zero || exponent.Denominator.IsOne || exponent.Denominator > 64)
        {
            return null;
        }

        int q = (int)exponent.Denominator;
        var whole = BigInteger.Divide(exponent.Numerator - (exponent.Numerator.Sign < 0 ? q - 1 : 0), q);   // floor(p/q)
        var s = (int)(exponent.Numerator - whole * q);                                                      // 0 < s < q
        if (BigInteger.Abs(whole) > 64)
        {
            return null;
        }
        // value^s = N/D, and (N/D)^(1/q) = (N D^(q-1))^(1/q) / D
        var power = Rational.Power(value, s);
        var (n, d) = (power.Numerator, power.Denominator);
        var radicand = n * BigInteger.Pow(d, q - 1);
        if (radicand.GetBitLength() > 4096)
        {
            return null;
        }

        var outside = BigInteger.One;
        for (int prime = 2; prime < TrialLimit && radicand > 1; prime += prime == 2 ? 1 : 2)
        {
            var pq = BigInteger.Pow(prime, q);
            if (pq > radicand && BigInteger.Pow(prime, 2) > radicand)
            {
                break;
            }

            while (radicand % pq == 0)
            {
                radicand /= pq;
                outside *= prime;
            }
        }
        var coefficient = Rational.Power(value, (int)whole) * new Rational(outside, d);
        if (radicand.IsOne)
        {
            return new ConstantExpression(coefficient);
        }

        if (outside.IsOne && d.IsOne && whole.IsZero && s == 1)
        {
            return null;
        }

        var root = new PowerExpression(new ConstantExpression(new Rational(radicand)), new ConstantExpression(new Rational(1, q)));
        return coefficient.IsOne ? root : new MultiplyExpression(new ConstantExpression(coefficient), root);
    }

    /// <summary>The exact value of sin, cos or tan at a rational multiple of $\pi$ with denominator 1, 2, 3, 4 or 6; null otherwise or where tan has a pole.</summary>
    public static Expression? SpecialAngle(string function, Expression argument)
    {
        if (PiMultiple(argument) is not { } c)
        {
            return null;
        }

        var twelfths = c * 12;
        if (!twelfths.Denominator.IsOne)
        {
            return null;
        }

        var k = (int)(((twelfths.Numerator % 24) + 24) % 24);   // the angle in steps of 15 degrees
        if (k % 2 == 1 && k % 3 != 0)
        {
            return null;   // multiples of 30 or 45 degrees
        }

        int degrees = k * 15;
        return function switch
        {
            "sin" => Sine(degrees),
            "cos" => Sine((degrees + 90) % 360),
            _ => (degrees % 180) switch
            {
                0 => Value(0, 1),
                30 => Value(new Rational(1, 3), 3),
                45 => Value(1, 1),
                60 => Value(1, 3),
                120 => Value(-1, 3),
                135 => Value(-1, 1),
                150 => Value(new Rational(-1, 3), 3),
                _ => null,
            },
        };
    }

    /// <summary>
    /// Normal form of sin, cos or tan of a negated argument or of a rational multiple of $\pi$; null when already normal.
    /// Evenness and oddness: $\cos(-u) = \cos u$, $\sin(-u) = -\sin u$, $\tan(-u) = -\tan u$ for an argument with a negative leading
    /// coefficient. For $u = q\pi$: $\cos$ has period 2 and $\cos((2 - q)\pi) = \cos(q\pi)$, so $q$ goes to $[0, 1]$;
    /// $\sin$ has period 2 with $\sin((q + 1)\pi) = -\sin(q\pi)$ and $\sin((1 - q)\pi) = \sin(q\pi)$, so $q$ goes to $[0, \frac12]$ with a sign;
    /// $\tan$ has period 1 and $\tan((1 - q)\pi) = -\tan(q\pi)$, so $q$ goes to $[0, \frac12)$ with a sign.
    /// </summary>
    public static Expression? NormalizeTrig(string function, Expression argument)
    {
        if (PiMultiple(argument) is { } c)
        {
            var two = new Rational(2);
            bool negative = false;
            Rational q;
            if (function == "cos")
            {
                q = c - two * Rational.Floor(c / two);   // [0, 2)
                if (q > Rational.One)
                {
                    q = two - q;
                }
            }
            else if (function == "sin")
            {
                q = c - two * Rational.Floor(c / two);   // [0, 2)
                if (q > Rational.One) { q -= Rational.One; negative = true; }
                if (q > new Rational(1, 2))
                {
                    q = Rational.One - q;
                }
            }
            else
            {
                q = c - Rational.Floor(c);   // [0, 1)
                if (q > new Rational(1, 2)) { q = Rational.One - q; negative = true; }
            }
            if (q == c && !negative)
            {
                return null;
            }

            var angle = q.IsZero ? new ConstantExpression(Rational.Zero) : q.IsOne ? Expression.Pi : (Expression)new MultiplyExpression(new ConstantExpression(q), Expression.Pi);
            var result = new FunctionExpression(function, angle).Simplify();
            return negative ? new NegateExpression(result).Simplify() : result;
        }
        // a negative leading coefficient: -u, (-k) u
        Expression? positive = argument switch
        {
            NegateExpression { Operand: var o } => o,
            ConstantExpression { Value.IsNegative: true } k => new ConstantExpression(-k.Value),
            MultiplyExpression { Left: ConstantExpression { Value.IsNegative: true } k, Right: var r } => k.Value == -Rational.One ? r : new MultiplyExpression(new ConstantExpression(-k.Value), r),
            DivideExpression { Left: ConstantExpression { Value.IsNegative: true } k, Right: var d } => new DivideExpression(new ConstantExpression(-k.Value), d),
            DivideExpression { Left: NegateExpression { Operand: var o }, Right: var d } => new DivideExpression(o, d),
            DivideExpression { Left: MultiplyExpression { Left: ConstantExpression { Value.IsNegative: true } k, Right: var r }, Right: var d }
                => new DivideExpression(k.Value == -Rational.One ? r : new MultiplyExpression(new ConstantExpression(-k.Value), r), d),
            _ => null,
        };
        if (positive is null)
        {
            return null;
        }

        var inner = new FunctionExpression(function, positive).Simplify();
        return function == "cos" ? inner : new NegateExpression(inner).Simplify();
    }

    /// <summary>
    /// The exact value of arcsin, arccos or arctan at the standard values $0, \pm\frac12, \pm\frac{\sqrt2}2, \pm\frac{\sqrt3}2, \pm1$
    /// (arcsin, arccos) and $0, \pm\frac1{\sqrt3}, \pm1, \pm\sqrt3$ (arctan) as a rational multiple of $\pi$; null otherwise.
    /// The argument $u$ is identified exactly by $u^2$ (a rational number after simplification) and the sign of $u$.
    /// </summary>
    public static Expression? InverseSpecialAngle(string function, Expression argument)
    {
        if (argument.GetVariables().Count > 0)
        {
            return null;
        }

        if (Square(argument) is not { } square)
        {
            return null;
        }

        Rational value;
        try { value = argument.Evaluate(new Dictionary<string, Rational>()); }
        catch (Exception e) when (e is ArithmeticException or ArgumentException or NotSupportedException or KeyNotFoundException or InvalidOperationException) { return null; }
        int sign = value.IsNegative ? -1 : value.IsZero ? 0 : 1;
        // the angle of |u| as a multiple of π
        Rational? angle = function switch
        {
            "arcsin" or "asin" or "arccos" or "acos" => square == 0 ? 0 : square == new Rational(1, 4) ? new Rational(1, 6) : square == new Rational(1, 2) ? new Rational(1, 4)
                : square == new Rational(3, 4) ? new Rational(1, 3) : square == 1 ? new Rational(1, 2) : null,
            "arctan" or "atan" => square == 0 ? 0 : square == new Rational(1, 3) ? new Rational(1, 6) : square == 1 ? new Rational(1, 4) : square == 3 ? new Rational(1, 3) : null,
            _ => null,
        };
        if (angle is not { } t)
        {
            return null;
        }

        var multiple = sign < 0 ? -t : t;
        if (function is "arccos" or "acos")
        {
            multiple = new Rational(1, 2) - multiple;   // arccos u = π/2 - arcsin u
        }

        return TimesPi(multiple);
    }

    /// <summary>
    /// $\operatorname{atan2}(y, x)$ of constants as a multiple of $\pi$, when $x$ and $y$ are zero or have a rational square and
    /// $(y/x)^2$ is $0$, $\tfrac13$, $1$ or $3$, or $x = 0$: the arctangent table, moved into the quadrant of $(x, y)$.
    /// <c>null</c> otherwise, also for $\operatorname{atan2}(0, 0)$.
    /// </summary>
    public static Expression? Atan2SpecialAngle(Expression y, Expression x)
    {
        if (SignAndSquare(y) is not (var signY, var squareY) || SignAndSquare(x) is not (var signX, var squareX)
            || (signY == 0 && signX == 0))
        {
            return null;
        }

        // the angle of (|x|, |y|) as a multiple of π
        Rational? reference = new Rational(1, 2);
        if (signX != 0)
        {
            var ratio = squareY / squareX;
            reference = ratio == 0 ? 0 : ratio == new Rational(1, 3) ? new Rational(1, 6) : ratio == 1 ? new Rational(1, 4)
                : ratio == 3 ? new Rational(1, 3) : null;
        }

        if (reference is not { } t)
        {
            return null;
        }

        var multiple = signX < 0 ? 1 - t : t;
        return TimesPi(signY < 0 ? -multiple : multiple);
    }

    // the sign and the square of a constant whose square is rational; null if either is not known
    private static (int Sign, Rational Square)? SignAndSquare(Expression u)
    {
        if (u.GetVariables().Count > 0 || Square(u) is not { } square || square.IsNegative)
        {
            return null;
        }

        if (square.IsZero)
        {
            return (0, square);
        }

        Rational value;
        try { value = u.Evaluate(new Dictionary<string, Rational>()); }
        catch (Exception e) when (e is ArithmeticException or ArgumentException or NotSupportedException or KeyNotFoundException or InvalidOperationException) { return null; }
        return value.IsZero ? null : (value.IsNegative ? -1 : 1, square);
    }

    private static Expression TimesPi(Rational multiple)
    {
        if (multiple.IsZero)
        {
            return new ConstantExpression(Rational.Zero);
        }

        var pi = Expression.Pi;
        return multiple.IsOne ? pi : new MultiplyExpression(new ConstantExpression(multiple), pi);
    }

    /// <summary>
    /// Denests $\sqrt{a + b\sqrt c}$ for rational $a, b, c$: when $a^2 - b^2 c = d^2$ is the square of a rational $d \ge 0$ and
    /// $a \gt 0$, then $\sqrt{a + b\sqrt c} = \sqrt{\frac{a + d}{2}} + \operatorname{sgn}(b)\sqrt{\frac{a - d}{2}}$ (square both sides:
    /// the cross term is $2\sqrt{\frac{a^2 - d^2}{4}} = |b|\sqrt c$). <c>null</c> if the radicand has another form.
    /// </summary>
    public static Expression? DenestSquareRoot(Expression radicand)
    {
        Rational a = Rational.Zero, b = Rational.Zero;
        Rational? c = null;
        bool Collect(Expression e, Rational sign)
        {
            switch (e)
            {
                case AddExpression add: return Collect(add.Left, sign) && Collect(add.Right, sign);
                case SubtractExpression sub: return Collect(sub.Left, sign) && Collect(sub.Right, -sign);
                case NegateExpression neg: return Collect(neg.Operand, -sign);
                case ConstantExpression k: a += sign * k.Value; return true;
            }
            if (Surd(e) is not (var coefficient, var r))
            {
                return false;
            }

            if (c is { } known && known != r)
            {
                return false;
            }

            c = r;
            b += sign * coefficient;
            return true;
        }
        if (!Collect(radicand, Rational.One) || c is not { } cv || b.IsZero || !a.IsPositive)
        {
            return null;
        }

        if (LikeTerms.ExactPower(a * a - b * b * cv, new Rational(1, 2)) is not { } d)
        {
            return null;
        }

        var x = (a + d) / 2;
        var y = (a - d) / 2;
        if (y.IsNegative)
        {
            return null;
        }

        Expression Root(Rational v) => new PowerExpression(new ConstantExpression(v), new ConstantExpression(new Rational(1, 2))).Simplify();
        var first = Root(x);
        if (y.IsZero)
        {
            return first;
        }

        var second = Root(y);
        return b.IsPositive ? new AddExpression(first, second).Simplify() : new SubtractExpression(first, second).Simplify();
    }

    /// <summary>
    /// $\sqrt{p}$ for a polynomial $p$ with rational coefficients in one variable that is a perfect square $q^2$ of a polynomial with rational
    /// coefficients: $\sqrt{p} = |q|$ (the principal root is not negative, whatever the sign of $q$). The coefficients of $q$ follow from
    /// $q_m = \sqrt{a_{2m}}$ and $q_{m-j} = (a_{2m-j} - \sum_{i=1}^{j-1} q_{m-i}q_{m-j+i}) / (2q_m)$ and are verified by squaring.
    /// <c>null</c> if the radicand has another form.
    /// </summary>
    private static Expression C(Rational r) => new ConstantExpression(r);

    public static Expression? PerfectSquareRoot(Expression radicand)
    {
        var symbols = new HashSet<VariableExpression>();
        var stack = new Stack<Expression>();
        stack.Push(radicand);
        while (stack.Count > 0)
        {
            var e = stack.Pop();
            if (e is VariableExpression v)
            {
                symbols.Add(v); if (symbols.Count > 1)
                {
                    return null;
                }
            }
            foreach (var child in e.GetChildren())
            {
                stack.Push(child);
            }
        }
        if (symbols.Count != 1)
        {
            return null;
        }

        var variable = symbols.First();
        if (Solving.PolynomialSolver.Coefficients(radicand, variable.Name) is not { Count: > 1 } coefficients)
        {
            return null;
        }

        int degree = coefficients.Keys.Max();
        if (degree % 2 != 0)
        {
            return null;
        }

        var a = new Rational[degree + 1];
        foreach (var (k, c) in coefficients)
        {
            if (c is not ConstantExpression constant)
            {
                return null;
            }

            a[k] = constant.Value;
        }
        int m = degree / 2;
        if (!a[degree].IsPositive || LikeTerms.ExactPower(a[degree], new Rational(1, 2)) is not { } lead)
        {
            return null;
        }

        var q = new Rational[m + 1];
        q[m] = lead;
        for (int j = 1; j <= m; j++)
        {
            var sum = a[degree - j];
            for (int i = 1; i < j; i++)
            {
                sum -= q[m - i] * q[m - j + i];
            }

            q[m - j] = sum / (2 * lead);
        }
        // verify q^2 = p (the recurrence fixes only the upper half of the coefficients)
        for (int k = 0; k <= degree; k++)
        {
            var sum = Rational.Zero;
            for (int i = Math.Max(0, k - m); i <= Math.Min(k, m); i++)
            {
                sum += q[i] * q[k - i];
            }

            if (sum != a[k])
            {
                return null;
            }
        }
        Expression poly = C(Rational.Zero);
        for (int k = m; k >= 0; k--)
        {
            if (q[k].IsZero)
            {
                continue;
            }

            Expression term = k == 0 ? C(q[k]) : k == 1 ? (q[k].IsOne ? variable : new MultiplyExpression(C(q[k]), variable))
                : (q[k].IsOne ? new PowerExpression(variable, C(k)) : new MultiplyExpression(C(q[k]), new PowerExpression(variable, C(k))));
            poly = poly is ConstantExpression { Value.IsZero: true } ? term : new AddExpression(poly, term);
        }
        return Expression.Abs(poly);
    }

    // u² as a rational number, for quotients and negations factor by factor (1/√3 → 1/3)
    private static Rational? Square(Expression u) => u switch
    {
        NegateExpression n => Square(n.Operand),
        DivideExpression d when Square(d.Left) is { } a && Square(d.Right) is { } b && !b.IsZero => a / b,
        _ => (u * u).Simplify() is ConstantExpression { Value: var v } ? v : null,
    };

    // k·√r, √r·k or √r with rational k and r > 0
    private static (Rational Coefficient, Rational Radicand)? Surd(Expression e) => e switch
    {
        PowerExpression { Base: ConstantExpression { Value: var r }, Exponent: ConstantExpression { Value: var h } } when h == new Rational(1, 2) && r.IsPositive => (Rational.One, r),
        MultiplyExpression { Left: ConstantExpression k, Right: var s } when Surd(s) is (var c, var r) => (k.Value * c, r),
        MultiplyExpression { Left: var s, Right: ConstantExpression k } when Surd(s) is (var c, var r) => (k.Value * c, r),
        DivideExpression { Left: var s, Right: ConstantExpression { Value: var k } } when !k.IsZero && Surd(s) is (var c, var r) => (c / k, r),
        _ => null,
    };

    private static Expression Sine(int degrees)
    {
        if (degrees >= 180)
        {
            return Negate(Sine(degrees - 180));
        }

        if (degrees > 90)
        {
            degrees = 180 - degrees;
        }

        return degrees switch
        {
            0 => Value(0, 1),
            30 => Value(new Rational(1, 2), 1),
            45 => Value(new Rational(1, 2), 2),
            60 => Value(new Rational(1, 2), 3),
            _ => Value(1, 1),
        };
    }

    private static Expression Negate(Expression e) => e switch
    {
        ConstantExpression k => new ConstantExpression(-k.Value),
        MultiplyExpression { Left: ConstantExpression k } m => new MultiplyExpression(new ConstantExpression(-k.Value), m.Right),
        _ => new MultiplyExpression(new ConstantExpression(-Rational.One), e),
    };

    /// <summary>$c\sqrt r$ (or $c$ when $r = 1$).</summary>
    private static Expression Value(Rational c, int r)
    {
        if (r == 1 || c.IsZero)
        {
            return new ConstantExpression(c);
        }

        var root = new PowerExpression(new ConstantExpression(new Rational(r)), new ConstantExpression(new Rational(1, 2)));
        return c.IsOne ? root : new MultiplyExpression(new ConstantExpression(c), root);
    }

    /// <summary>$c$ when the argument is $c\pi$ for a rational $c$.</summary>
    internal static Rational? PiMultiple(Expression e) => e switch
    {
        FunctionExpression { FunctionName: "pi" } => Rational.One,
        MultiplyExpression { Left: ConstantExpression k, Right: var r } when PiMultiple(r) is { } c => k.Value * c,
        MultiplyExpression { Left: var l, Right: ConstantExpression k } when PiMultiple(l) is { } c => k.Value * c,
        DivideExpression { Left: var l, Right: ConstantExpression { Value: var d } } when !d.IsZero && PiMultiple(l) is { } c => c / d,
        NegateExpression { Operand: var o } when PiMultiple(o) is { } c => -c,
        _ => null,
    };
}
