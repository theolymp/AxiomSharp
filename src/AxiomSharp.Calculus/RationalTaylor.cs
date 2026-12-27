using AxiomSharp.Core.Algebra;

namespace AxiomSharp.Calculus;

/// <summary>
/// The Taylor series at $0$, with rational coefficients, of an expression built from rational numbers and one variable by
/// $+, -, \cdot, /$, integer powers, roots of series with constant term $1$, $\exp$, $\sin$, $\cos$, $\tan$, $\sinh$,
/// $\cosh$, $\tanh$, $\arctan$, $\arcsin$ (argument $0$ at $0$) and $\ln$ (argument $1$ at $0$).
/// </summary>
internal static class RationalTaylor
{
    /// <summary>Beyond this order a denominator is taken to vanish identically.</summary>
    private const int MaxZeroOrder = 24;

    /// <summary>The series, or <c>null</c> if the expression is not of the form above or has a pole at $0$.</summary>
    public static PowerSeries<Rational>? TryExpand(Expression e, string x)
    {
        switch (e)
        {
            case ConstantExpression { Value: var c }:
                return Constant(c);
            case VariableExpression v:
                return v.Name == x ? PowerSeries.X : null;
            case AddExpression add:
                return TryExpand(add.Left, x) is { } a && TryExpand(add.Right, x) is { } b ? a + b : null;
            case SubtractExpression sub:
                return TryExpand(sub.Left, x) is { } c1 && TryExpand(sub.Right, x) is { } d ? c1 - d : null;
            case NegateExpression neg:
                return TryExpand(neg.Operand, x) is { } n ? -n : null;
            case MultiplyExpression mul:
                return TryExpand(mul.Left, x) is { } f && TryExpand(mul.Right, x) is { } g ? f * g : null;
            case DivideExpression div:
                return TryExpand(div.Left, x) is { } top && TryExpand(div.Right, x) is { } bottom ? Divide(top, bottom) : null;
            case PowerExpression { Exponent: ConstantExpression { Value: var k } } power:
                return TryExpand(power.Base, x) is { } basis ? Power(basis, k) : null;
            case FunctionExpression function when function.GetType() == typeof(FunctionExpression):
                return TryExpand(function.Argument, x) is { } u ? Apply(function.FunctionName, u) : null;
            default:
                return null;
        }
    }

    private static PowerSeries<Rational> Constant(Rational c) => PowerSeries.Of(n => n == 0 ? c : Rational.Zero);

    // a quotient whose denominator has a zero of order k at 0 is finite there if the numerator has one of order k or more
    private static PowerSeries<Rational>? Divide(PowerSeries<Rational> top, PowerSeries<Rational> bottom)
    {
        int k = 0;
        while (bottom[k].IsZero)
        {
            if (!top[k].IsZero || ++k > MaxZeroOrder)
            {
                return null;
            }
        }

        if (k == 0)
        {
            return top / bottom;
        }

        return PowerSeries.Of(n => top[n + k]) / PowerSeries.Of(n => bottom[n + k]);
    }

    private static PowerSeries<Rational>? Power(PowerSeries<Rational> f, Rational exponent)
    {
        if (exponent.IsInteger)
        {
            if (Rational.Abs(exponent) > 1000)
            {
                return null;
            }

            int k = (int)exponent.Numerator;
            return k >= 0 ? f.Pow(k) : Divide(Constant(Rational.One), f.Pow(-k));
        }

        // f^r with f(0) = 1 is exp(r ln f)
        return f[0].IsOne ? (exponent * f.Log()).Exp() : null;
    }

    private static PowerSeries<Rational>? Apply(string name, PowerSeries<Rational> u)
    {
        switch (name)
        {
            case "ln" or "log":
                return name == "ln" && u[0].IsOne ? u.Log() : null;
            case "sqrt":
                return u[0].IsOne ? u.Sqrt() : null;
        }

        if (!u[0].IsZero)
        {
            return null;   // the value at a nonzero rational point is transcendental
        }

        var one = Constant(Rational.One);
        // the solutions of s' = u' c, c' = sign u' s with s(0) = 0, c(0) = 1
        (PowerSeries<Rational> Sine, PowerSeries<Rational> Cosine) Pair(int sign)
        {
            var du = u.Derivative();
            PowerSeries<Rational> Cosine(PowerSeries<Rational> s) => one + new Rational(sign) * (du * s).Integral();
            var sine = PowerSeries.Fix(s => (du * Cosine(s)).Integral());
            return (sine, Cosine(sine));
        }

        switch (name)
        {
            case "exp":
                return u.Exp();
            case "sin":
                return Pair(-1).Sine;
            case "cos":
                return Pair(-1).Cosine;
            case "tan":
                var (s, c) = Pair(-1);
                return s / c;
            case "sinh":
                return Pair(1).Sine;
            case "cosh":
                return Pair(1).Cosine;
            case "tanh":
                var (sh, ch) = Pair(1);
                return sh / ch;
            case "atan" or "arctan":
                return (u.Derivative() / (one + u * u)).Integral();
            case "asin" or "arcsin":
                return (u.Derivative() / (one - u * u).Sqrt()).Integral();
            default:
                return null;
        }
    }
}
