using System.Numerics;

namespace AxiomSharp.Statistics;

/// <summary>The result of <see cref="ArithmeticCoding.Encode"/>.</summary>
/// <param name="Low">The lower end of the interval of the message (included).</param>
/// <param name="High">The upper end of the interval (excluded); <c>High - Low</c> is the probability of the message.</param>
/// <param name="Bits">The shortest bit string whose dyadic interval $[0.b, 0.b + 2^{-L})$ lies inside $[\mathit{Low}, \mathit{High})$.</param>
public sealed record ArithmeticCodeword(Rational Low, Rational High, string Bits);

/// <summary>
/// Arithmetic coding with exact rational intervals. A message of symbols $0, \dots, m-1$ with probabilities $p_i$ narrows the
/// interval $[0, 1)$ step by step to a subinterval of width $\prod p_{s}$; its code word needs at most
/// $\lceil -\log_2 \prod p_s \rceil + 1$ bits.
/// </summary>
public static class ArithmeticCoding
{
    /// <summary>The longest message.</summary>
    public const int MaxLength = 10_000;

    /// <summary>Encodes a message of symbol indices; every symbol needs a positive probability.</summary>
    public static ArithmeticCodeword Encode(IReadOnlyList<int> message, IReadOnlyList<Rational> distribution)
    {
        ArgumentNullException.ThrowIfNull(message);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(message.Count, MaxLength, nameof(message));
        var (p, cumulative) = Cumulate(distribution);
        Rational low = Rational.Zero, width = Rational.One;
        foreach (var s in message)
        {
            if (s < 0 || s >= p.Length || p[s].IsZero)
            {
                throw new ArgumentException($"Symbol {s} has no positive probability.", nameof(message));
            }

            low += width * cumulative[s];
            width *= p[s];
        }

        var high = low + width;
        int length = 0;
        BigInteger scale = 1;
        while (true)
        {
            var scaled = low.Numerator * scale;
            var m = (scaled + low.Denominator - 1) / low.Denominator;
            if ((m + 1) * high.Denominator <= high.Numerator * scale)
            {
                var bits = new char[length];
                for (int i = 0; i < length; i++)
                {
                    bits[i] = ((m >> (length - 1 - i)) & 1).IsZero ? '0' : '1';
                }

                return new ArithmeticCodeword(low, high, new string(bits));
            }

            length++;
            scale <<= 1;
        }
    }

    /// <summary>Decodes <paramref name="count"/> symbols from a number in $[0, 1)$, for instance any number of the interval of a message.</summary>
    public static IReadOnlyList<int> Decode(Rational value, IReadOnlyList<Rational> distribution, int count)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(count, MaxLength);
        if (value.IsNegative || value >= 1)
        {
            throw new ArgumentOutOfRangeException(nameof(value), value, "The value must lie in [0, 1).");
        }

        var (p, cumulative) = Cumulate(distribution);
        var message = new int[count];
        for (int i = 0; i < count; i++)
        {
            int s = p.Length - 1;
            while (p[s].IsZero || cumulative[s] > value)
            {
                s--;
            }

            message[i] = s;
            value = (value - cumulative[s]) / p[s];
        }

        return message;
    }

    /// <summary>Decodes <paramref name="count"/> symbols from a bit string produced by <see cref="Encode"/>.</summary>
    public static IReadOnlyList<int> Decode(string bits, IReadOnlyList<Rational> distribution, int count)
    {
        ArgumentNullException.ThrowIfNull(bits);
        BigInteger m = 0;
        foreach (var c in bits)
        {
            if (c is not ('0' or '1'))
            {
                throw new ArgumentException("A bit string contains only 0 and 1.", nameof(bits));
            }

            m = (m << 1) + (c - '0');
        }

        return Decode(new Rational(m, BigInteger.One << bits.Length), distribution, count);
    }

    private static (Rational[] P, Rational[] Cumulative) Cumulate(IReadOnlyList<Rational> distribution)
    {
        var p = ProbabilityVector.Validate(distribution, nameof(distribution));
        var cumulative = new Rational[p.Length];
        for (int i = 1; i < p.Length; i++)
        {
            cumulative[i] = cumulative[i - 1] + p[i - 1];
        }

        return (p, cumulative);
    }
}
