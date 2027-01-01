namespace AxiomSharp.Chemistry;

// helpers shared by the types of this module
internal static class ChemistryMath
{
    public const int MaxDigits = 500;

    public static Expression N(Rational r) => Expression.Constant(r);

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
            return LetterSign(tidy);
        }

        return (tidy > 0).Decide() == true ? 1
            : (tidy < 0).Decide() == true ? -1
            : tidy.EqualTo(0).Decide() == true ? 0
            : null;
    }

    // the sign that follows from the structure alone when every letter is positive, else null
    private static int? LetterSign(Expression e) => e switch
    {
        ConstantExpression { Value: var v } => v.IsZero ? 0 : v.IsNegative ? -1 : 1,
        VariableExpression => 1,
        NegateExpression n => -LetterSign(n.Operand),
        MultiplyExpression m => LetterSign(m.Left) * LetterSign(m.Right),
        DivideExpression d => LetterSign(d.Right) is 1 or -1 ? LetterSign(d.Left) * LetterSign(d.Right) : null,
        AddExpression a => SumSign(LetterSign(a.Left), LetterSign(a.Right)),
        SubtractExpression s => SumSign(LetterSign(s.Left), -LetterSign(s.Right)),
        PowerExpression p => LetterSign(p.Base) == 1 ? 1 : null,
        _ => null,
    };

    private static int? SumSign(int? a, int? b) => a is null || b is null ? null : a == 0 ? b : b == 0 || a == b ? a : null;

    // letters are taken as positive; a number must be positive
    public static Expression Positive(Expression value, string name)
    {
        ArgumentNullException.ThrowIfNull(value, name);
        return Sign(value) is 0 or -1 || (Sign(value) is null && value.GetVariables().Count == 0)
            ? throw new ArgumentOutOfRangeException(name, $"A positive value is needed, not {value}.")
            : value;
    }

    public static Expression NotNegative(Expression value, string name)
    {
        ArgumentNullException.ThrowIfNull(value, name);
        return Sign(value) is -1 || (Sign(value) is null && value.GetVariables().Count == 0)
            ? throw new ArgumentOutOfRangeException(name, $"A value of at least 0 is needed, not {value}.")
            : value;
    }

    // the number behind a value that cannot carry letters
    public static Rational Number(Expression value, string name) =>
        value.Tidy() is ConstantExpression { Value: var v }
            ? v
            : throw new ArgumentException($"A number is needed here, not {value}.", name);

    public static void Digits(int digits)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(digits, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(digits, MaxDigits);
    }
}
