namespace AxiomSharp.Optics;

// helpers shared by the types of this module
internal static class OpticsMath
{
    public const int MaxDigits = 500;

    public static Expression N(long n, long d = 1) => Expression.Constant(new Rational(n, d));

    public static Expression Square(Expression x) => Expression.Pow(x, N(2));

    // the sign of a value without letters, null if there are letters or it cannot be decided
    public static int? Sign(Expression value)
    {
        var tidy = value.Tidy();
        if (tidy is ConstantExpression { Value: var v })
        {
            return v.IsZero ? 0 : v.IsNegative ? -1 : 1;
        }

        if (tidy.GetVariables().Count > 0)
        {
            return null;
        }

        return (tidy > 0).Decide() == true ? 1
            : (tidy < 0).Decide() == true ? -1
            : tidy.EqualTo(0).Decide() == true ? 0
            : null;
    }

    public static bool IsZero(Expression value) => Sign(value) == 0;

    // like Sign, but a value without letters that cannot be decided is refused instead of being guessed
    public static int? Decided(Expression value) =>
        Sign(value) is { } sign ? sign
        : value.GetVariables().Count > 0 ? null
        : throw new InvalidOperationException($"The sign of {value} cannot be decided exactly.");

    // refuses a value without letters outside [-pi/2, pi/2]; grazing excluded if asked
    public static Expression QuarterRange(Expression angle, string name, bool grazing = true)
    {
        ArgumentNullException.ThrowIfNull(angle, name);
        var half = Fn.Pi / 2;
        var above = Sign((half - angle).Tidy());
        var below = Sign((angle + half).Tidy());
        return above is -1 || below is -1 || (!grazing && (above is 0 || below is 0))
            ? throw new ArgumentOutOfRangeException(name, $"The angle from the normal lies between -pi/2 and pi/2, not {angle}.")
            : angle;
    }

    public static Expression Positive(Expression value, string name)
    {
        ArgumentNullException.ThrowIfNull(value, name);
        return Sign(value) is 0 or -1
            ? throw new ArgumentOutOfRangeException(name, $"A positive value is needed, not {value}.")
            : value;
    }

    public static Expression NotNegative(Expression value, string name)
    {
        ArgumentNullException.ThrowIfNull(value, name);
        return Sign(value) is -1
            ? throw new ArgumentOutOfRangeException(name, $"The value must not be negative, not {value}.")
            : value;
    }

    public static Expression NotZero(Expression value, string name)
    {
        ArgumentNullException.ThrowIfNull(value, name);
        return Sign(value) is 0 ? throw new ArgumentOutOfRangeException(name, "The value must not be zero.") : value;
    }

    // parameters with a unit: the value in the SI unit, a missing one is refused under the parameter's name
    public static Expression Given<TKind>(Si<TKind> value, string name)
        where TKind : ISiKind
    {
        ArgumentNullException.ThrowIfNull(value.ValueOrNull, name);
        return value.ValueOrNull;
    }

    public static Expression Positive<TKind>(Si<TKind> value, string name)
        where TKind : ISiKind => Positive(Given(value, name), name);

    public static Expression NotNegative<TKind>(Si<TKind> value, string name)
        where TKind : ISiKind => NotNegative(Given(value, name), name);

    public static Expression NotZero<TKind>(Si<TKind> value, string name)
        where TKind : ISiKind => NotZero(Given(value, name), name);

    public static Expression QuarterRange<TKind>(Si<TKind> angle, string name, bool grazing = true)
        where TKind : ISiKind => QuarterRange(Given(angle, name), name, grazing);

    public static void Check(int digits)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(digits, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(digits, MaxDigits);
    }

    // a value with `working` decimals, not rounded to the public number of digits
    public static Rational Value(Expression expression, int working)
    {
        var tidy = expression.Tidy();
        if (tidy.GetVariables().Count > 0)
        {
            throw new InvalidOperationException($"A value with digits needs numbers only, not {tidy}.");
        }

        return tidy is ConstantExpression { Value: var v } ? v : tidy.Evaluate(EvaluationContext.Empty.WithDigits(working));
    }

    public static Rational Round(Expression expression, int digits)
    {
        Check(digits);
        return RationalMath.Round(Value(expression, digits + 30), digits);
    }

    public static ComplexExpression Divide(ComplexExpression a, ComplexExpression b)
    {
        var norm = NormSquared(b);
        if (IsZero(norm))
        {
            throw new InvalidOperationException("Division by zero: the denominator vanishes.");
        }

        var p = a * Conjugate(b);
        return new ComplexExpression(p.Real / norm, p.Imaginary / norm).Tidy();
    }

    public static ComplexExpression Conjugate(ComplexExpression a) => new(a.Real, -a.Imaginary);

    public static Expression NormSquared(ComplexExpression a) => (Square(a.Real) + Square(a.Imaginary)).Tidy();

    public static ComplexExpression Real(Expression x) => ComplexExpression.FromReal(x);

    // k if x is exactly k times the unit, otherwise null; letters give null unless x is zero
    public static System.Numerics.BigInteger? Multiple(Expression x, Expression unit)
    {
        if (x.Tidy() is ConstantExpression { Value.IsZero: true })
        {
            return 0;
        }

        var ratio = (x / unit).Tidy();
        if (ratio.GetVariables().Count > 0 || x.GetVariables().Count > 0)
        {
            return null;
        }

        var value = Value(ratio, 40);
        // the nearest integer, and then the exact test
        var k = System.Numerics.BigInteger.DivRem((2 * value.Numerator) + value.Denominator, 2 * value.Denominator, out var rest);
        if (rest < 0)
        {
            k -= 1;
        }

        return IsZero(x - (Expression.Constant(new Rational(k, 1)) * unit)) ? k : null;
    }

    public static int? QuarterTurns(Expression phase) =>
        Multiple(phase, Fn.Pi / 2) is { } k ? (int)(((k % 4) + 4) % 4) : null;

    // cos and sin; algebraic for inverse functions, numbers at multiples of a quarter turn
    public static (Expression Cos, Expression Sin) CosSin(Expression angle) => Inverse(angle) ?? QuarterTurns(angle) switch
    {
        0 => (1, 0),
        1 => (0, 1),
        2 => (-1, 0),
        3 => (0, -1),
        // Simplify knows the exact values at multiples of 30 and 45 degrees
        _ => (Fn.Cos(angle).Simplify().Tidy(), Fn.Sin(angle).Simplify().Tidy()),
    };

    private static (Expression Cos, Expression Sin)? Inverse(Expression angle)
    {
        if (angle.Tidy() is not FunctionExpression { Argument: var u } f)
        {
            return null;
        }

        var other = Clean(Expression.Sqrt((1 - Square(u)).Tidy()));
        return f == Fn.Asin(u) ? (other, u)
            : f == Fn.Acos(u) ? (u, other)
            : f == Fn.Atan(u) ? (Clean(1 / Expression.Sqrt((1 + Square(u)).Tidy())), Clean(u / Expression.Sqrt((1 + Square(u)).Tidy())))
            : null;
    }

    // also reduces powers of roots, so that (sqrt(2)/2)^2 is 1/2
    public static Expression Clean(Expression x) => x.Tidy().Simplify();

    public static ComplexExpression Clean(ComplexExpression z) => new(Clean(z.Real), Clean(z.Imaginary));
}
