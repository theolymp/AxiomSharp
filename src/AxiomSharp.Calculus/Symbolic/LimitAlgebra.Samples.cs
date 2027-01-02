using System.Numerics;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Calculus;

internal static partial class LimitAlgebra
{
    /// <summary>Sign of <paramref name="e"/> at <paramref name="x"/> $=$ <paramref name="t"/>, or <c>null</c> if it cannot be decided there.</summary>
    private static int? SignAt(Expression e, string x, Rational t)
    {
        var context = Ctx.WithDigits(80).With(x, t);
        return Guarded<int>(() => HasVariablePower(e, x) ? Scaled.Of(e, x, context)?.Sign
            : BallEvaluator.Sign(e, context, SymbolicIdentity.ProofDigits, compared: true) switch
            {
                NumberSign.Positive => 1,
                NumberSign.Negative => -1,
                NumberSign.Zero => 0,
                _ => null,
            });
    }

    /// <summary>
    /// Value of <paramref name="e"/> at a sample point <paramref name="x"/> $=$ <paramref name="t"/>, or <c>null</c> if there is none.
    /// A power with a variable exponent, such as $2^{-k}$ at $k = 2^{40}$, has an exact value with far too many digits: such terms are
    /// evaluated with a mantissa of bounded length and an exponent of its own. With <paramref name="flushTiny"/> a value below
    /// $2^{-100000}$ counts as zero.
    /// </summary>
    internal static Rational? ValueAt(Expression e, string x, Rational t, int digits, bool flushTiny = false)
    {
        var context = EvaluationContext.Empty.WithDigits(digits).With(x, t);
        return Guarded(() => !HasVariablePower(e, x) ? e.Evaluate(context)
            : Scaled.Of(e, x, context) is not { } value ? null
            : value.ToRational() ?? (flushTiny && value.IsTiny ? Rational.Zero : (Rational?)null));
    }

    private static T? Guarded<T>(Func<T?> evaluate)
        where T : struct
    {
        try
        {
            return evaluate();
        }
        catch (Exception ex) when (ex is ArithmeticException or ArgumentException or NotSupportedException or KeyNotFoundException)
        {
            return null;
        }
    }

    private static bool HasVariablePower(Expression e, string x) =>
        (e is PowerExpression p && p.Exponent.GetVariables().Contains(x)) || e.GetChildren().Any(c => HasVariablePower(c, x));

    /// <summary>A number $m \cdot 2^s$ with $|m| \lt 2^{512}$: relative accuracy for every size. <c>null</c> stands for "not decidable".</summary>
    private readonly record struct Scaled(BigInteger Mantissa, long Shift)
    {
        private const int Precision = 512;
        private const int MaxCancellation = 256;            // function values are only good to 80 digits
        private const int MaxExactBits = 100_000;           // larger or smaller values are not turned back into rationals
        private const long MaxShift = 1L << 60;

        public int Sign => Mantissa.Sign;

        public bool IsTiny => Top < -MaxExactBits;

        private long Top => Shift + (long)BigInteger.Abs(Mantissa).GetBitLength();

        private static Scaled? Make(BigInteger m, long shift)
        {
            var excess = (int)(BigInteger.Abs(m).GetBitLength() - Precision);
            if (excess > 0)
            {
                m /= BigInteger.One << excess;
                shift += excess;
            }

            return Math.Abs(shift) > MaxShift ? null : new Scaled(m, m.IsZero ? 0 : shift);
        }

        private static Scaled? From(Rational r)
        {
            if (r.IsZero)
            {
                return new Scaled(BigInteger.Zero, 0);
            }

            var shift = (int)Math.Max(0, Precision + r.Denominator.GetBitLength() - BigInteger.Abs(r.Numerator).GetBitLength());
            return Make((r.Numerator << shift) / r.Denominator, -shift);
        }

        public Rational? ToRational() =>
            Math.Abs(Top) > MaxExactBits ? null
            : Shift >= 0 ? new Rational(Mantissa << (int)Shift)
            : new Rational(Mantissa, BigInteger.One << (int)-Shift);

        private static Scaled? Add(Scaled a, Scaled b)
        {
            if (a.Sign == 0 || b.Sign == 0)
            {
                return a.Sign == 0 ? b : a;
            }

            if (Math.Abs(a.Top - b.Top) > Precision)
            {
                // the smaller term only says on which side of the larger one the sum lies: keep that in the last place
                var (large, small) = a.Top > b.Top ? (a, b) : (b, a);
                var up = Precision - (int)BigInteger.Abs(large.Mantissa).GetBitLength();
                return new Scaled((large.Mantissa << up) + small.Sign, large.Shift - up);
            }

            var shift = Math.Min(a.Shift, b.Shift);
            var sum = Make((a.Mantissa << (int)(a.Shift - shift)) + (b.Mantissa << (int)(b.Shift - shift)), shift);
            // after heavy cancellation nothing reliable is left: a dropped smaller term could decide the sign
            return sum is { } s && s.Sign != 0 && s.Top > Math.Max(a.Top, b.Top) - MaxCancellation ? s : null;
        }

        private static Scaled? Multiply(Scaled a, Scaled b) => Make(a.Mantissa * b.Mantissa, a.Shift + b.Shift);

        private static Scaled? Divide(Scaled a, Scaled b)
        {
            if (b.Sign == 0)
            {
                return null;
            }

            var up = (int)Math.Max(0, Precision + BigInteger.Abs(b.Mantissa).GetBitLength() - BigInteger.Abs(a.Mantissa).GetBitLength());
            return Make((a.Mantissa << up) / b.Mantissa, a.Shift - b.Shift - up);
        }

        private static Scaled? Power(Scaled value, BigInteger exponent)
        {
            var k = BigInteger.Abs(exponent);
            // |value|^k must keep a representable exponent
            if (k > MaxShift || (k * BigInteger.Abs(value.Top)) > MaxShift)
            {
                return null;
            }

            Scaled? result = new Scaled(BigInteger.One, 0);
            Scaled? square = value;
            for (var n = (long)k; n > 0 && result is not null; n >>= 1)
            {
                if ((n & 1) != 0)
                {
                    result = square is { } s ? Multiply(result.Value, s) : null;
                }

                if (n > 1)
                {
                    square = square is { } q ? Multiply(q, q) : null;
                }
            }

            return exponent.Sign >= 0 || result is null ? result : Divide(new Scaled(BigInteger.One, 0), result.Value);
        }

        public static Scaled? Of(Expression e, string x, IReadOnlyDictionary<string, Rational> context)
        {
            if (!HasVariablePower(e, x))
            {
                return From(e.Evaluate(context));
            }

            if (e is PowerExpression power)
            {
                if (Of(power.Base, x, context) is not { } b)
                {
                    return null;
                }

                var exponent = HasVariablePower(power.Exponent, x) ? Of(power.Exponent, x, context)?.ToRational() : power.Exponent.Evaluate(context);
                if (exponent is not { } n)
                {
                    return null;
                }

                if (n.IsInteger)
                {
                    return Power(b, n.Numerator);
                }

                // b^n = b^floor(n) · b^(n - floor(n)): only the second factor needs a root
                var whole = Rational.Floor(n);
                return b.Sign > 0 && Math.Abs(b.Top) < 200 && b.ToRational() is { } exact
                    && Power(b, whole.Numerator) is { } first && From(RationalMath.Pow(exact, n - whole, 80)) is { } second
                    ? Multiply(first, second)
                    : null;
            }

            var children = e.GetChildren();
            var values = new Scaled[children.Count];
            for (int i = 0; i < children.Count; i++)
            {
                if (Of(children[i], x, context) is not { } child)
                {
                    return null;
                }

                values[i] = child;
            }

            switch (e)
            {
                case AddExpression:
                    return Add(values[0], values[1]);
                case SubtractExpression:
                    return Add(values[0], values[1] with { Mantissa = -values[1].Mantissa });
                case MultiplyExpression m when m.GetType() == typeof(MultiplyExpression):
                    return Multiply(values[0], values[1]);
                case DivideExpression d when d.GetType() == typeof(DivideExpression):
                    return Divide(values[0], values[1]);
                case NegateExpression:
                    return values[0] with { Mantissa = -values[0].Mantissa };
                case FunctionExpression { FunctionName: KnownFunctions.Abs }:
                    return values[0] with { Mantissa = BigInteger.Abs(values[0].Mantissa) };
                case FunctionExpression { FunctionName: KnownFunctions.Ln } when values[0].Sign > 0 && Math.Abs(values[0].Top) > 200:
                    // ln(m·2^s) = ln m + s ln 2
                    var v = values[0];
                    return From(RationalMath.Ln(new Rational(v.Mantissa, BigInteger.One << (int)(v.Top - v.Shift)), 80) + v.Top * RationalMath.Ln(2, 80));
                default:
                    var exactValues = new Expression[children.Count];
                    for (int i = 0; i < children.Count; i++)
                    {
                        // functions are evaluated to 80 decimal places: a smaller argument would lose its relative accuracy,
                        // and a huge one (exp(2^k)) has no affordable value
                        if ((values[i].Sign != 0 && values[i].Top < -200) || values[i].Top > 200 || values[i].ToRational() is not { } r)
                        {
                            return null;
                        }

                        exactValues[i] = Expression.Constant(r);
                    }

                    return From(e.WithChildren(exactValues).Evaluate(context));
            }
        }
    }
}
