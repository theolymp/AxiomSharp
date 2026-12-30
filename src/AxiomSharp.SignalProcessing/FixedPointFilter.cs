using System.Collections.Immutable;
using System.Numerics;
using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.SignalProcessing;

/// <summary>
/// A signed two's complement fixed-point format with $W$ bits in all, $F$ of
/// them behind the point: the values are $k\,2^{-F}$ with $-2^{W-1}\le k\lt 2^{W-1}$.
/// </summary>
public sealed record FixedPointFormat
{
    /// <summary>A format of 2 to 64 bits with 0 to <paramref name="WordLength"/> − 1 fraction bits.</summary>
    public FixedPointFormat(int WordLength, int FractionBits)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(WordLength, 2);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(WordLength, 64);
        ArgumentOutOfRangeException.ThrowIfNegative(FractionBits);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(FractionBits, WordLength);
        (this.WordLength, this.FractionBits) = (WordLength, FractionBits);
    }

    /// <summary>$W$.</summary>
    public int WordLength { get; }

    /// <summary>$F$.</summary>
    public int FractionBits { get; }

    /// <summary>The smallest value, $-2^{W-1-F}$.</summary>
    public Rational Minimum => Value(MinimumRaw);

    /// <summary>The largest value, $(2^{W-1}-1)\,2^{-F}$.</summary>
    public Rational Maximum => Value(MaximumRaw);

    internal BigInteger MinimumRaw => -(BigInteger.One << (WordLength - 1));

    internal BigInteger MaximumRaw => (BigInteger.One << (WordLength - 1)) - 1;

    internal Rational Value(BigInteger raw) => new(raw, BigInteger.One << FractionBits);

    /// <summary>For example <c>Q1.14 (16 bit)</c>.</summary>
    public override string ToString() => $"Q{WordLength - 1 - FractionBits}.{FractionBits} ({WordLength} bit)";
}

/// <summary>How a value between two grid points is rounded.</summary>
public enum FixedPointRounding
{
    /// <summary>Down, towards $-\infty$ (the bits are cut off).</summary>
    Floor,

    /// <summary>To the nearest grid point, a half upwards.</summary>
    NearestUp,

    /// <summary>To the nearest grid point, a half to the even one.</summary>
    NearestEven,
}

/// <summary>What happens to a value outside the format.</summary>
public enum FixedPointOverflow
{
    /// <summary>The higher bits are cut off (two's complement wrap around).</summary>
    Wrap,

    /// <summary>The nearest end of the range is taken.</summary>
    Saturate,
}

/// <summary>
/// The exact model of a filter in fixed-point arithmetic: a cascade of direct form I sections
/// $y_n = Q\bigl(\sum_k b_k x_{n-k} - \sum_{k\ge1} a_k y_{n-k}\bigr)$ with coefficients rounded to the coefficient format, one
/// accumulator that is wide enough to be exact, and one rounding and overflow step $Q$ per section into the signal format.
/// <see cref="ToVerilog"/> and <see cref="ToVhdl"/> write the same arithmetic, bit for bit.
/// </summary>
public sealed partial class FixedPointFilter
{
    // the longest block of the search for a contracting power of the recursion
    private const int MaxBlock = 4096;
    private const int MaxBits = 200_000;

    private readonly ImmutableArray<(BigInteger[] B, BigInteger[] A)> _raw;
    private ImmutableArray<Rational?>? _bounds;

    private FixedPointFilter(IReadOnlyList<DigitalFilter> ideal, FixedPointFormat signal, FixedPointFormat coefficients,
        FixedPointRounding rounding, FixedPointOverflow overflow)
    {
        ArgumentNullException.ThrowIfNull(signal);
        ArgumentNullException.ThrowIfNull(coefficients);
        if (!Enum.IsDefined(rounding) || !Enum.IsDefined(overflow))
        {
            throw new ArgumentOutOfRangeException(!Enum.IsDefined(rounding) ? nameof(rounding) : nameof(overflow));
        }

        if (ideal.Count == 0)
        {
            throw new ArgumentException("A filter needs at least one section.", nameof(ideal));
        }

        (Signal, Coefficients, Rounding, Overflow, Ideal) = (signal, coefficients, rounding, overflow, [.. ideal]);
        var error = Rational.Zero;
        BigInteger Quantize(Rational value)
        {
            var raw = Round(value.Numerator << coefficients.FractionBits, value.Denominator, FixedPointRounding.NearestEven);
            if (raw < coefficients.MinimumRaw || raw > coefficients.MaximumRaw)
            {
                throw new ArgumentException($"The coefficient {value} is outside {coefficients}.", nameof(coefficients));
            }

            var difference = Rational.Abs(coefficients.Value(raw) - value);
            error = difference > error ? difference : error;
            return raw;
        }

        _raw =
        [
            .. ideal.Select(f =>
            {
                ArgumentNullException.ThrowIfNull(f);
                var b = Enumerable.Range(0, Math.Max(f.Numerator.Degree, 0) + 1).Select(i => Quantize(f.Numerator[i])).ToArray();
                var a = Enumerable.Range(1, f.Denominator.Degree).Select(i => Quantize(f.Denominator[i])).ToArray();
                return (b, a);
            }),
        ];
        CoefficientError = error;
        var one = BigInteger.One << coefficients.FractionBits;
        Quantized =
        [
            .. _raw.Select(s => DigitalFilter.Unreduced(
                Polynomial.Of([.. s.B.Select(coefficients.Value)]),
                Polynomial.Of([.. s.A.Prepend(one).Select(coefficients.Value)]))),
        ];
    }

    /// <summary>The format of input, output and the delayed values.</summary>
    public FixedPointFormat Signal { get; }

    /// <summary>The format of the coefficients.</summary>
    public FixedPointFormat Coefficients { get; }

    /// <summary>The rounding of the accumulator; the coefficients are always rounded to the nearest, halves to even.</summary>
    public FixedPointRounding Rounding { get; }

    /// <summary>The overflow behaviour of the section outputs and of the inputs of <see cref="Filter"/>.</summary>
    public FixedPointOverflow Overflow { get; }

    /// <summary>The sections as given.</summary>
    public ImmutableArray<DigitalFilter> Ideal { get; }

    /// <summary>The sections with the rounded coefficients, without cancelling common factors.</summary>
    public ImmutableArray<DigitalFilter> Quantized { get; }

    /// <summary>The largest $|b_{\text{rounded}}-b|$ over all coefficients.</summary>
    public Rational CoefficientError { get; }

    /// <summary>Whether all poles of the rounded sections are strictly inside the unit circle.</summary>
    public bool IsStable => Quantized.All(f => f.IsStable);

    /// <summary>A cascade: every section filters the output of the one before.</summary>
    /// <exception cref="ArgumentException">There is no section, or a coefficient is outside <paramref name="coefficients"/>.</exception>
    public static FixedPointFilter Cascade(IReadOnlyList<DigitalFilter> sections, FixedPointFormat signal, FixedPointFormat coefficients,
        FixedPointRounding rounding, FixedPointOverflow overflow)
    {
        ArgumentNullException.ThrowIfNull(sections);
        return new(sections, signal, coefficients, rounding, overflow);
    }

    /// <summary>
    /// The output for an input that starts from rest. Every input value is first brought into the signal format with the rounding
    /// and overflow of the filter.
    /// </summary>
    public ImmutableArray<Rational> Filter(params ReadOnlySpan<Rational> input)
    {
        var raw = new BigInteger[input.Length];
        for (int i = 0; i < input.Length; i++)
        {
            raw[i] = Raw(input[i]);
        }

        return [.. Run(raw).Select(Signal.Value)];
    }

    internal BigInteger Raw(Rational value) =>
        Limit(Round(value.Numerator << Signal.FractionBits, value.Denominator, Rounding));

    internal BigInteger[] Run(BigInteger[] input)
    {
        var values = (BigInteger[])input.Clone();
        var divisor = BigInteger.One << Coefficients.FractionBits;
        foreach (var (b, a) in _raw)
        {
            var output = new BigInteger[values.Length];
            for (int n = 0; n < values.Length; n++)
            {
                var sum = BigInteger.Zero;
                for (int k = 0; k < b.Length && k <= n; k++)
                {
                    sum += b[k] * values[n - k];
                }

                for (int k = 1; k <= a.Length && k <= n; k++)
                {
                    sum -= a[k - 1] * output[n - k];
                }

                output[n] = Limit(Round(sum, divisor, Rounding));
            }

            values = output;
        }

        return values;
    }

    // numerator / denominator as an integer, with a positive denominator
    private static BigInteger Round(BigInteger numerator, BigInteger denominator, FixedPointRounding rounding)
    {
        var quotient = BigInteger.DivRem(numerator, denominator, out var rest);
        if (rest.Sign < 0)
        {
            quotient--;
            rest += denominator;
        }

        int half = (2 * rest).CompareTo(denominator);
        bool up = rounding switch
        {
            FixedPointRounding.Floor => false,
            FixedPointRounding.NearestUp => half >= 0,
            _ => half > 0 || (half == 0 && !quotient.IsEven),
        };
        return up ? quotient + 1 : quotient;
    }

    private BigInteger Limit(BigInteger value)
    {
        if (Overflow == FixedPointOverflow.Saturate)
        {
            return BigInteger.Clamp(value, Signal.MinimumRaw, Signal.MaximumRaw);
        }

        var modulus = BigInteger.One << Signal.WordLength;
        var rest = (value - Signal.MinimumRaw) % modulus;
        return (rest.Sign < 0 ? rest + modulus : rest) + Signal.MinimumRaw;
    }

    /// <summary>
    /// For every section a proven bound of the magnitude of its rounded result before the overflow step, for any input in the signal
    /// format: if it does not exceed the format, neither this section nor, by induction, an earlier value of it overflows. For a
    /// section without recursion after sections without recursion the first bound is attained; with recursion it is
    /// $X\sum|h_n| + \varepsilon\sum|g_n|$ with the impulse responses $h$ of the rounded section and $g$ of $1/A$ and the largest
    /// rounding error $\varepsilon$, both sums bounded from a power of the recursion that contracts. <see langword="null"/> for an
    /// unstable section, one whose poles are too close to the unit circle for this proof, and all sections after it.
    /// </summary>
    public ImmutableArray<Rational?> SectionBounds => _bounds ??= Bounds();

    /// <summary>The bound of the output, the last of <see cref="SectionBounds"/>.</summary>
    public Rational? PeakBound => SectionBounds[^1];

    /// <summary>
    /// <see langword="true"/> when it is proven that no section overflows for any input of the signal format;
    /// <see langword="false"/> means that there is no such proof, for a filter without recursion that some input does overflow.
    /// </summary>
    public bool CannotOverflow => SectionBounds.All(b => b is { } bound && bound <= Signal.Maximum);

    private ImmutableArray<Rational?> Bounds()
    {
        var result = ImmutableArray.CreateBuilder<Rational?>(_raw.Length);
        // the range of the raw input values of the current section
        (BigInteger Low, BigInteger High)? range = (Signal.MinimumRaw, Signal.MaximumRaw);
        var divisor = BigInteger.One << Coefficients.FractionBits;
        foreach (var (b, a) in _raw)
        {
            if (range is not { } x)
            {
                result.Add(null);
                continue;
            }

            BigInteger low = 0, high = 0;
            if (a.All(c => c.IsZero))
            {
                foreach (var c in b)
                {
                    high += c * (c.Sign > 0 ? x.High : x.Low);
                    low += c * (c.Sign > 0 ? x.Low : x.High);
                }

                (low, high) = (Round(low, divisor, Rounding), Round(high, divisor, Rounding));
            }
            else
            {
                var h = AbsoluteSum(b, a);
                var g = AbsoluteSum([divisor], a);
                if (h is null || g is null)
                {
                    result.Add(null);
                    range = null;
                    continue;
                }

                var error = Coefficients.FractionBits == 0 ? Rational.Zero : Rounding == FixedPointRounding.Floor ? Rational.One : new Rational(1, 2);
                var peak = (new Rational(BigInteger.Max(-x.Low, x.High), 1) * h.Value) + (error * g.Value);
                high = peak.Numerator / peak.Denominator;    // the results are integers
                low = -high;
            }

            result.Add(Signal.Value(BigInteger.Max(BigInteger.Abs(low), BigInteger.Abs(high))));
            // what reaches the next section
            range = low >= Signal.MinimumRaw && high <= Signal.MaximumRaw ? (low, high) : (Signal.MinimumRaw, Signal.MaximumRaw);
        }

        return result.MoveToImmutable();
    }

    // an upper bound of the sum of |h_n| for b(w)/a(w) with coefficients in units of 2^-cf, rounded up to a multiple of 2^-32
    private Rational? AbsoluteSum(BigInteger[] b, BigInteger[] a)
    {
        if (!DigitalFilter.Unreduced(Polynomial.Of([Rational.One]),
            Polynomial.Of([Rational.One, .. a.Select(Coefficients.Value)])).IsStable)
        {
            return null;
        }

        int shift = Coefficients.FractionBits, order = a.Length;

        // Rows of M^m, M the companion matrix: the recursion started in the unit states. m is contracting when the largest row sum
        // is at most 1/2. All values are integers: term n is scaled with 2^(shift n).
        var states = new List<BigInteger>[order];
        for (int i = 0; i < order; i++)
        {
            // oldest value first; term k is scaled with 2^(shift k)
            states[i] = [.. Enumerable.Range(0, order).Select(k => k == i ? BigInteger.One << (shift * k) : BigInteger.Zero)];
        }

        BigInteger Next(List<BigInteger> values)
        {
            var sum = BigInteger.Zero;
            for (int k = 1; k <= order; k++)
            {
                sum -= (a[k - 1] * values[^k]) << (shift * (k - 1));
            }

            values.Add(sum);
            return sum;
        }

        int block = 0;
        for (int m = 1; m <= MaxBlock && (long)shift * (m + order) <= MaxBits; m++)
        {
            foreach (var s in states)
            {
                Next(s);
            }

            // row j holds the terms m + order - 1 - j, brought to the scale of the newest one
            bool contracts = Enumerable.Range(0, order).All(j =>
                2 * states.Aggregate(BigInteger.Zero, (sum, s) => sum + (BigInteger.Abs(s[^(j + 1)]) << (shift * j)))
                <= BigInteger.One << (shift * (m + order - 1)));
            if (contracts)
            {
                block = m;
                break;
            }
        }

        if (block == 0)
        {
            return null;
        }

        // |h_n| for n < count; the recursion is homogeneous from n = b.Length on
        // each further block halves the tail at least; 16 blocks leave nothing visible of it
        int first = Math.Max(b.Length, order);
        int count = first + (block * (int)Math.Clamp(MaxBits / Math.Max(1L, (long)shift * block), 1, 16));
        var terms = new List<BigInteger>(count + block);    // h_n 2^(shift (n + 1))
        for (int n = 0; n < count + block; n++)
        {
            var sum = n < b.Length ? b[n] << (shift * n) : BigInteger.Zero;
            for (int k = 1; k <= order && k <= n; k++)
            {
                sum -= (a[k - 1] * terms[n - k]) << (shift * (k - 1));
            }

            terms.Add(sum);
        }

        int scale = shift * (count + block);
        BigInteger Magnitude(int n) => BigInteger.Abs(terms[n]) << (scale - (shift * (n + 1)));
        var head = BigInteger.Zero;
        for (int n = 0; n < count; n++)
        {
            head += Magnitude(n);
        }

        // the states s_n = (h_n, ..., h_(n-order+1)) satisfy s_(n+m) = M^m s_n with |M^m| <= 1/2
        var tail = BigInteger.Zero;
        for (int n = count; n < count + block; n++)
        {
            var norm = BigInteger.Zero;
            for (int k = 0; k < order; k++)
            {
                norm = BigInteger.Max(norm, Magnitude(n - k));
            }

            tail += norm;
        }

        var total = head + (2 * tail);
        var up = -((-(total << 32)) >> scale);
        return new Rational(up, BigInteger.One << 32);
    }
}

/// <summary>Fixed-point models of filters.</summary>
public static class FixedPointFilters
{
    /// <summary>One section in fixed-point arithmetic.</summary>
    /// <exception cref="ArgumentException">A coefficient is outside <paramref name="coefficients"/>.</exception>
    public static FixedPointFilter ToFixedPoint(this DigitalFilter filter, FixedPointFormat signal, FixedPointFormat coefficients,
        FixedPointRounding rounding, FixedPointOverflow overflow) =>
        FixedPointFilter.Cascade([filter], signal, coefficients, rounding, overflow);

    /// <summary>
    /// The sections of a design as a fixed-point cascade, the gain taken into the first one. Irrational coefficients are read with
    /// 40 digits before they are rounded to the format.
    /// </summary>
    /// <exception cref="ArgumentException">A coefficient is outside <paramref name="coefficients"/>.</exception>
    public static FixedPointFilter ToFixedPoint(this FilterSections sections, FixedPointFormat signal, FixedPointFormat coefficients,
        FixedPointRounding rounding, FixedPointOverflow overflow)
    {
        ArgumentNullException.ThrowIfNull(sections);
        var context = EvaluationContext.Empty.WithDigits(40);
        Rational Value(Expression e) => RationalMath.Round(e.Evaluate(context), 40);
        var gain = Value(sections.Gain);
        var filters = sections.Sections.Select((s, i) => new DigitalFilter(
            Polynomial.Of([.. s.Numerator.Select(c => Value(c) * (i == 0 ? gain : Rational.One))]),
            Polynomial.Of([.. s.Denominator.Select(Value)]))).ToList();
        return FixedPointFilter.Cascade(filters, signal, coefficients, rounding, overflow);
    }
}
