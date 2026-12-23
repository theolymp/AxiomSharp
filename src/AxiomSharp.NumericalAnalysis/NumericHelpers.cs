using System.Numerics;
using System.Text;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.NumericalAnalysis;

/// <summary>Shared helpers: bounded-size iterates, default tolerances, step formatting.</summary>
internal static class NumericHelpers
{
    /// <summary>Default tolerance $10^{-6}$ for a tolerance of 0 (also <c>default(Rational)</c>).</summary>
    public static Rational Tol(Rational tolerance) => tolerance == default ? new Rational(1, 1_000_000) : tolerance;

    /// <summary>Working precision in bits for the context accuracy (decimal digits) plus guard bits.</summary>
    public static int Bits(EvaluationContext? context) => (int)Math.Ceiling((context ?? EvaluationContext.Empty).Digits * 3.3219280948873622) + 32;

    /// <summary>
    /// Rounds $x$ to a multiple of $2^{-\text{bits}}$ if its denominator is larger; fractions with a small denominator
    /// stay exact. Keeps iterates of long iterations from growing without bound.
    /// </summary>
    public static Rational Limit(Rational x, int bits)
    {
        if (x.Denominator.GetBitLength() <= bits)
        {
            return x;
        }

        var scaled = x.Numerator << bits;
        var q = BigInteger.DivRem(scaled, x.Denominator, out var r);
        if (BigInteger.Abs(r) * 2 >= x.Denominator)
        {
            q += scaled.Sign;
        }

        return new Rational(q, BigInteger.One << bits);
    }

    private static bool IsShort(Rational x) => x.Denominator.GetBitLength() <= 40 && x.Numerator.GetBitLength() <= 80;

    /// <summary>LaTeX for a rational: exact for short fractions, otherwise a decimal approximation.</summary>
    public static string Fmt(Rational x) => IsShort(x) ? LatexFormatter.Format(x) : Decimal(x, 12);

    /// <summary>Truncated decimal expansion with the given number of decimals.</summary>
    public static string Decimal(Rational x, int decimals)
    {
        var scale = BigInteger.Pow(10, decimals);
        var scaled = BigInteger.Abs(x.Numerator) * scale / x.Denominator;
        var s = scaled.ToString().PadLeft(decimals + 1, '0');
        var sb = new StringBuilder();
        if (x.IsNegative && !scaled.IsZero)
        {
            sb.Append('-');
        }

        sb.Append(s, 0, s.Length - decimals).Append('.').Append(s, s.Length - decimals, decimals);
        return sb.ToString();
    }

    /// <summary>Records <c>symbol = value</c> (approximate if the fraction is long).</summary>
    public static void Value(string description, string symbol, Rational x)
    {
        if (!Steps.IsRecording)
        {
            return;
        }

        var exact = IsShort(x);
        Steps.AddFormula(description, $"{symbol} {(exact ? "=" : @"\approx")} {Fmt(x)}", approximate: !exact);
    }

    /// <summary>Records a vector of values.</summary>
    public static void Values(string description, string symbol, IReadOnlyList<Rational> x)
    {
        if (!Steps.IsRecording)
        {
            return;
        }

        Steps.AddFormula(description, $"{symbol} = \\left({string.Join(", ", x.Select(Fmt))}\\right)", approximate: !x.All(IsShort));
    }

    /// <summary>Compiles <paramref name="f"/> as a function of one variable.</summary>
    public static Func<Rational, Rational> Func1(Expression f, Expression variable, EvaluationContext? context) =>
        f.Compile(context ?? EvaluationContext.Empty, AsVariable(variable).Name).ToFunc1();

    public static VariableExpression AsVariable(Expression variable) =>
        variable as VariableExpression ?? throw new ArgumentException("The variable must be a plain variable (Expression.Variable(\"x\")).", nameof(variable));

    /// <summary>Symbolic derivative with respect to <paramref name="variable"/>.</summary>
    public static Expression Differentiate(Expression f, Expression variable) =>
        global::AxiomSharp.Calculus.DifferentialCalculus.Differentiate(f, AsVariable(variable));
}
