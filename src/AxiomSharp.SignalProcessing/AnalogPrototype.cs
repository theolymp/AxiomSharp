using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.SignalProcessing;

// A section of an analog prototype in the normalised frequency p = s / (2 pi f0): coefficients in ascending powers of p,
// numerator and denominator of the same length (not public API).
internal sealed record AnalogPrototype(Expression[] Numerator, Expression[] Denominator)
{
    public static Expression Zero => Expression.Constant(Rational.Zero);

    public static Expression One => Expression.Constant(Rational.One);

    // H(s) with p = s / (2 pi f0)
    public Expression Transfer(VariableExpression s, Expression frequency)
    {
        var p = s / (2 * Expression.Pi * frequency);
        return Side(Numerator, p) / Side(Denominator, p);
    }

    private static Expression Side(Expression[] c, Expression p)
    {
        Expression? sum = null;
        for (int i = c.Length - 1; i >= 0; i--)
        {
            if (IsZero(c[i]))
            {
                continue;
            }

            Expression power = i == 0 ? One : i == 1 ? p : Expression.Pow(p, Expression.Constant(new Rational(i)));
            var term = i == 0 ? c[i] : IsOne(c[i]) ? power : c[i] * power;
            sum = sum is null ? term : sum + term;
        }

        return sum ?? Zero;
    }

    private static bool IsZero(Expression e) => e is ConstantExpression { Value.IsZero: true };

    private static bool IsOne(Expression e) => e is ConstantExpression { Value.IsOne: true };

    // the coefficient of w^j in (1 - w)^i (1 + w)^(m - i)
    private static Rational Weight(int m, int i, int j)
    {
        var sum = Rational.Zero;
        for (int a = Math.Max(0, j - (m - i)); a <= Math.Min(i, j); a++)
        {
            var term = Binomial(i, a) * Binomial(m - i, j - a);
            sum += a % 2 == 0 ? term : -term;
        }

        return sum;
    }

    private static Rational Binomial(int n, int k)
    {
        var r = Rational.One;
        for (int i = 0; i < k; i++)
        {
            r = r * (n - i) / (i + 1);
        }

        return r;
    }

    // the bilinear map p = (1 - w) / (K (1 + w)), K = tan(pi f0 / fs), multiplied through by K^m (1 + w)^m
    public FilterSection Bilinear(Expression k)
    {
        int m = Denominator.Length - 1;
        Expression[] Map(Expression[] c)
        {
            var result = new Expression[m + 1];
            for (int j = 0; j <= m; j++)
            {
                Expression? sum = null;
                for (int i = 0; i <= m; i++)
                {
                    var weight = Weight(m, i, j);
                    if (weight.IsZero || IsZero(c[i]))
                    {
                        continue;
                    }

                    var term = m == i ? c[i] : m - i == 1 ? c[i] * k : c[i] * Expression.Pow(k, Expression.Constant(new Rational(m - i)));
                    if (!weight.IsOne)
                    {
                        term = Expression.Constant(weight) * term;
                    }

                    sum = sum is null ? term : sum + term;
                }

                result[j] = sum ?? Zero;
            }

            return result;
        }

        return new FilterSection(Map(Numerator), Map(Denominator));
    }

    // the same map with every coefficient evaluated to 'work' decimals; a0 is normalised to 1
    private (Rational[] B, Rational[] A) Bilinear(Rational k, int work)
    {
        int m = Denominator.Length - 1;
        var context = EvaluationContext.Empty.WithDigits(work);
        Rational[] Map(Expression[] c)
        {
            var values = c.Select(e => e.Evaluate(context)).ToArray();
            var result = new Rational[m + 1];
            for (int j = 0; j <= m; j++)
            {
                var sum = Rational.Zero;
                for (int i = 0; i <= m; i++)
                {
                    sum += Weight(m, i, j) * values[i] * Rational.Pow(k, m - i);
                }

                result[j] = RationalMath.Round(sum, work);
            }

            return result;
        }

        return (Map(Numerator), Map(Denominator));
    }

    // the digital filter of a cascade of sections with coefficients rounded to at least 'digits' decimals; the digits are checked by the caller
    public static DigitalFilter ToFilter(IReadOnlyList<(AnalogPrototype Section, Expression K)> sections, Rational gain, int digits)
    {
        // the critical values are of the size K^order, so the working digits grow with it
        var rough = EvaluationContext.Empty.WithDigits(digits + 40);
        int start = digits + 40 + (2 * sections.Sum(s => Precise.Magnitude(s.K.Evaluate(rough)) + 1));
        return ToFilter(work => (gain, Evaluate(sections, work)), digits, start);
    }

    // The filter of a gain and sections (b, a) that 'evaluate' gives to a number of decimals; the working digits are doubled
    // until they suffice.
    internal static DigitalFilter ToFilter(
        Func<int, (Rational Gain, IEnumerable<(Rational[] B, Rational[] A)> Sections)> evaluate, int digits, int start)
    {
        int work = start;
        while (true)
        {
            var (gain, sections) = evaluate(work);
            var (b, a, smallest) = Product(sections, gain, work);
            int decimals = digits + SmallDigits(b, smallest, work);
            // no bound (a pole on the unit circle, or too few digits to see the distance) or a numerator that looks like zero:
            // more digits for a while, then the values are taken as they are
            bool open = !smallest.IsPositive || b.All(v => Rational.Abs(v) <= Noise(work));
            if (decimals + 20 <= work && !(open && work < 8 * start))
            {
                return DigitalFilter.Unreduced(
                    Polynomial.Of([.. b.Select(v => RationalMath.Round(v, decimals))]),
                    Polynomial.Of([.. a.Select(v => RationalMath.Round(v, decimals))]));
            }

            work = Math.Max(2 * work, decimals + 40);
        }
    }

    private static IEnumerable<(Rational[] B, Rational[] A)> Evaluate(
        IReadOnlyList<(AnalogPrototype Section, Expression K)> sections, int work)
    {
        var context = EvaluationContext.Empty.WithDigits(work);
        Expression? last = null;
        var k = Rational.Zero;
        foreach (var (section, kExpression) in sections)
        {
            if (!ReferenceEquals(last, kExpression))
            {
                last = kExpression;
                k = kExpression.Evaluate(context);
            }

            yield return section.Bilinear(k, work);
        }
    }

    // The product of the sections with a_0 = 1 and a lower bound of |A(z)|^2 on the unit circle, the product of the minima.
    private static (Rational[] B, Rational[] A, Rational Smallest) Product(
        IEnumerable<(Rational[] B, Rational[] A)> sections, Rational gain, int work)
    {
        Rational[] b = [gain], a = [1];
        var smallest = Rational.One;
        foreach (var (sb, sa) in sections)
        {
            b = [.. Realization.Multiply(b, sb).Select(v => RationalMath.Round(v, work))];
            a = [.. Realization.Multiply(a, sa).Select(v => RationalMath.Round(v, work))];
            smallest *= MinimumSquared(sa);
            if (smallest.IsPositive)
            {
                // rounded down to a power of ten, to keep the number short
                smallest = smallest < 1
                    ? new Rational(1, System.Numerics.BigInteger.Pow(10, Precise.Magnitude(smallest) + 1))
                    : Rational.One;
            }
        }

        var a0 = a[0];
        return ([.. b.Select(v => v / a0)], [.. a.Select(v => v / a0)], smallest);
    }

    // a value of this size cannot be told from zero with 'work' decimals
    private static Rational Noise(int work) => new(1, System.Numerics.BigInteger.Pow(10, work - 10));

    // a lower bound of |A(z)|^2 / a_0^2 on |z| = 1; up to the second order the minimum itself, a quadratic in c = cos(angle)
    private static Rational MinimumSquared(Rational[] a)
    {
        if (a.Length > 3)
        {
            return CircleBound.Of(a);
        }

        var a1 = a.Length > 1 ? a[1] / a[0] : Rational.Zero;
        var a2 = a.Length > 2 ? a[2] / a[0] : Rational.Zero;
        Rational At(Rational c) => ((1 - a2) * (1 - a2)) + (a1 * a1) + (2 * a1 * (1 + a2) * c) + (4 * a2 * c * c);
        var minimum = At(a1 * (1 + a2) > 0 ? -1 : 1);
        if (a2.IsPositive)
        {
            var vertex = -a1 * (1 + a2) / (4 * a2);
            if (Rational.Abs(vertex) < 1)
            {
                var middle = At(vertex);
                minimum = middle < minimum ? middle : minimum;
            }
        }

        return minimum;
    }

    // Decimals beyond the requested digits: those that keep the rounding error of A far below |A| on the whole unit circle
    // (so the rounded filter is stable by Rouche's theorem and the gain keeps the digits), and the leading zeros of the
    // numerator coefficients and of its values at z = 1 and z = -1.
    private static int SmallDigits(Rational[] b, Rational smallest, int work)
    {
        var zero = Noise(work);
        var values = new List<Rational>(b)
        {
            b.Aggregate(Rational.Zero, (sum, v) => sum + v),
            b.Select((v, i) => i % 2 == 0 ? v : -v).Aggregate(Rational.Zero, (sum, v) => sum + v),
        };
        int small = !smallest.IsPositive ? 0 : (Precise.Magnitude(smallest) + 1) / 2;
        foreach (var v in values)
        {
            var size = Rational.Abs(v);
            if (size > zero && size < 1)
            {
                small = Math.Max(small, Precise.Magnitude(size));
            }
        }

        return small + 3;
    }

    /// <summary>The requirements with the Nyquist condition added for a symbolic frequency.</summary>
    public static IReadOnlyList<string> Below(Expression frequency, Rational sampleRate, IReadOnlyList<string> requirements) =>
        frequency.GetVariables().IsEmpty ? requirements : [.. requirements, $"{frequency} < {sampleRate / 2}"];

    // K = tan(pi f0 / fs), after the checks on frequency and sample rate
    public static Expression Prewarp(Expression frequency, Rational sampleRate)
    {
        if (!sampleRate.IsPositive)
        {
            throw new ArgumentOutOfRangeException(nameof(sampleRate), sampleRate, "The sample rate must be positive.");
        }

        if (frequency.GetVariables().IsEmpty && !(frequency.Evaluate(40) < sampleRate / 2))
        {
            throw new ArgumentOutOfRangeException(nameof(sampleRate), sampleRate, "The frequency must be below half the sample rate.");
        }

        return Expression.Tan(Expression.Pi * frequency / Expression.Constant(sampleRate));
    }

    // a positive parameter: checked when it is a number, otherwise recorded as a requirement
    public static Expression Positive(Expression value, string name, ICollection<string> requirements)
    {
        ArgumentNullException.ThrowIfNull(value, name);
        if (value.GetVariables().IsEmpty)
        {
            if (!value.Evaluate(40).IsPositive)
            {
                throw new ArgumentOutOfRangeException(name, $"{value} must be positive.");
            }
        }
        else
        {
            requirements.Add($"{value} > 0");
        }

        return value;
    }
}
