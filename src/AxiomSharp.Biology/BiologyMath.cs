using System.Globalization;
using AxiomSharp.Calculus;
using AxiomSharp.Dynamics;

namespace AxiomSharp.Biology;

// helpers shared by the models of this module
internal static class BiologyMath
{
    public const int MaxDigits = 500;

    // names are captured from the variable that receives the object; an inline call has none
    public static void Named([System.Diagnostics.CodeAnalysis.NotNull] string? name, string what)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException($"There is no name for {what}: assign it to a variable of its own, or pass name:.", nameof(name));
        }
    }

    public static Expression N(Rational value) => Expression.Constant(value);

    public static Expression Normal(Expression value) => Proof.Normal(value);

    public static bool IsZero(Expression value) => Normal(value) is ConstantExpression { Value.IsZero: true };

    // the proved sign, null if it cannot be decided
    public static int? Sign(Expression value)
    {
        var normal = Normal(value);
        if (Proof.Sign(normal) is { } sign)
        {
            return sign;
        }

        return normal.GetVariables().Count > 0 ? null
            : (normal > 0).Decide() == true ? 1
            : (normal < 0).Decide() == true ? -1
            : normal.EqualTo(0).Decide() == true ? 0
            : null;
    }

    // letters are taken as positive; a number must be positive
    public static Expression Positive(Expression? value, string name, string what)
    {
        ArgumentNullException.ThrowIfNull(value, name);
        return value.GetVariables().Count == 0 && Sign(value) is not 1
            ? throw new ArgumentOutOfRangeException(name, $"{what} must be positive, not {value}.")
            : value;
    }

    public static Expression NotNegative(Expression? value, string name, string what)
    {
        ArgumentNullException.ThrowIfNull(value, name);
        return value.GetVariables().Count == 0 && Sign(value) is not (0 or 1)
            ? throw new ArgumentOutOfRangeException(name, $"{what} must not be negative, not {value}.")
            : value;
    }

    public static void Digits(int digits)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(digits, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(digits, MaxDigits);
    }

    // certified: the error is below 10^-digits
    public static Rational Approximate(Expression value, int digits)
    {
        Digits(digits);
        return value is ConstantExpression { Value: var exact }
            ? exact
            : value.GetVariables().Count > 0
                ? throw new InvalidOperationException($"{value} has letters: there is no number.")
                : FromDecimal(Real.FromExpression(value).ToString(digits + 1));
    }

    private static Rational FromDecimal(string text)
    {
        int point = text.IndexOf('.');
        return point < 0
            ? Rational.Parse(text)
            : new Rational(BigInteger.Parse(text.Remove(point, 1), CultureInfo.InvariantCulture), BigInteger.Pow(10, text.Length - point - 1));
    }
}
