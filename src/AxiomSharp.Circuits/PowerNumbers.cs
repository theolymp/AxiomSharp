namespace AxiomSharp.Circuits;

// shared checks and small numeric tools of the power engineering types
internal static class PowerNumbers
{
    // the guard digits added to every rounded computation
    public const int Guard = 12;

    public static void CheckDigits(int digits)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(digits, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(digits, 200);
    }

    public static Expression E(Rational value) => Expression.Constant(value);

    // an exact rational number out of a quantity or a plain number
    public static Rational Number<TKind>(Si<TKind> value, string name)
        where TKind : ISiKind
    {
        var e = value.ValueOrNull ?? throw new ArgumentException($"No {name} was given.", name);
        if (e is not ConstantExpression)
        {
            e = e.Simplify();
        }

        return e is ConstantExpression { IsApproximate: false, Value: var v }
            ? v
            : throw new ArgumentException($"The {name} must be an exact rational number, not {e}.", name);
    }

    public static Rational Positive<TKind>(Si<TKind> value, string name)
        where TKind : ISiKind
    {
        var v = Number(value, name);
        return v.IsPositive ? v : throw new ArgumentOutOfRangeException(name, $"The {name} must be positive, not {v}.");
    }

    public static Rational NotNegative<TKind>(Si<TKind> value, string name)
        where TKind : ISiKind
    {
        var v = Number(value, name);
        return !v.IsNegative ? v : throw new ArgumentOutOfRangeException(name, $"The {name} must not be negative, not {v}.");
    }

    // the exact square root as a number where it is rational, as a radical otherwise
    public static Expression Sqrt(Rational value)
    {
        if (value.IsZero)
        {
            return E(Rational.Zero);
        }

        var top = IntegerSqrt(value.Numerator);
        var bottom = IntegerSqrt(value.Denominator);
        return top * top == value.Numerator && bottom * bottom == value.Denominator
            ? E(new Rational(top, bottom))
            : Expression.Sqrt(E(value));
    }

    private static System.Numerics.BigInteger IntegerSqrt(System.Numerics.BigInteger n)
    {
        if (n < 2)
        {
            return n;
        }

        var x = System.Numerics.BigInteger.One << (int)((n.GetBitLength() + 1) / 2);
        while (true)
        {
            var next = (x + n / x) >> 1;
            if (next >= x)
            {
                return x;
            }

            x = next;
        }
    }

    public static Rational Value(Expression e, int digits) =>
        e is ConstantExpression c ? c.Value : e.Evaluate(digits);

    public static Expression Rounded(Rational value, int digits) => ConstantExpression.Approximately(RationalMath.Round(value, digits), digits);

    // the sum of coefficients[k] x^k
    public static Rational Horner(ReadOnlySpan<Rational> coefficients, Rational x)
    {
        var result = Rational.Zero;
        for (int i = coefficients.Length - 1; i >= 0; i--)
        {
            result = result * x + coefficients[i];
        }

        return result;
    }

    // a root of f between lo and hi, whose values have different signs
    public static Rational Bisect(Func<Rational, Rational> f, Rational lo, Rational hi, int digits)
    {
        var tolerance = new Rational(System.Numerics.BigInteger.One, System.Numerics.BigInteger.Pow(10, digits));
        bool negativeAtLo = f(lo).IsNegative;
        while (hi - lo > tolerance)
        {
            var mid = RationalMath.Round((lo + hi) / 2, digits + 4);
            var value = f(mid);
            if (value.IsZero)
            {
                return mid;
            }

            if (value.IsNegative == negativeAtLo)
            {
                lo = mid;
            }
            else
            {
                hi = mid;
            }
        }

        return RationalMath.Round((lo + hi) / 2, digits);
    }

    // the real roots of a polynomial, found between the roots of its derivative
    public static List<Rational> Roots(Rational[] coefficients, int digits)
    {
        int degree = coefficients.Length - 1;
        while (degree > 0 && coefficients[degree].IsZero)
        {
            degree--;
        }

        if (degree < 1)
        {
            return [];
        }

        var p = coefficients[..(degree + 1)];
        if (degree == 1)
        {
            return [RationalMath.Round(-p[0] / p[1], digits)];
        }

        var derivative = new Rational[degree];
        for (int i = 1; i <= degree; i++)
        {
            derivative[i - 1] = p[i] * i;
        }

        var bound = Rational.One;
        for (int i = 0; i < degree; i++)
        {
            var size = Rational.One + Rational.Abs(p[i] / p[degree]);
            bound = size > bound ? size : bound;
        }

        List<Rational> points = [-bound, .. Roots(derivative, digits + 4), bound];
        var roots = new List<Rational>();
        Rational F(Rational x) => Horner(p, x);
        for (int i = 1; i < points.Count; i++)
        {
            Rational left = F(points[i - 1]), right = F(points[i]);
            if (!left.IsZero && !right.IsZero && left.IsNegative != right.IsNegative)
            {
                roots.Add(Bisect(F, points[i - 1], points[i], digits));
            }
            else if (right.IsZero)
            {
                roots.Add(RationalMath.Round(points[i], digits));
            }
        }

        return roots;
    }
}
