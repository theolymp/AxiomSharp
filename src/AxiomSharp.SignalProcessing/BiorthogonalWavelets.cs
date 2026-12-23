using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.SignalProcessing;

/// <summary>
/// Biorthogonal wavelet transforms by lifting (exact over the rationals) with periodic boundary handling.
/// </summary>
/// <remarks>
/// The Cohen-Daubechies-Feauveau (5,3) transform (also called the LeGall 5/3 wavelet) has two lifting steps on the even and odd samples.
/// With indices modulo $n = N/2$: the predict step $d_k = x_{2k+1} - \tfrac{1}{2}(x_{2k} + x_{2k+2})$ gives the details, and the update step
/// $s_k = x_{2k} + \tfrac{1}{4}(d_{k-1} + d_k)$ gives the approximation. Each step is undone by subtracting the same term, so the inverse is exact.
/// Constant signals have zero details and approximation equal to the constant; linear signals have zero details away from the wrap-around,
/// and a quadratic $x_n = n^2$ has the constant detail $-1$ there (two vanishing moments of the analysis high-pass).
/// </remarks>
public static class BiorthogonalWavelets
{
    /// <summary>The largest signal length accepted.</summary>
    public const int MaxLength = 1 << 20;

    /// <summary>One analysis level of the (5,3) lifting transform: the approximation and the details, each of length $N/2$.</summary>
    /// <exception cref="ArgumentException">The length is zero, odd or exceeds <see cref="MaxLength"/>.</exception>
    public static (Rational[] Approximation, Rational[] Detail) Cdf53Forward(ReadOnlySpan<Rational> x)
    {
        CheckLength(x.Length);
        int n = x.Length / 2;
        var d = new Rational[n];
        var s = new Rational[n];
        var half = new Rational(1, 2);
        var quarter = new Rational(1, 4);
        for (int k = 0; k < n; k++)
        {
            d[k] = x[2 * k + 1] - half * (x[2 * k] + x[(2 * k + 2) % x.Length]);
        }

        for (int k = 0; k < n; k++)
        {
            s[k] = x[2 * k] + quarter * (d[(k + n - 1) % n] + d[k]);
        }

        return (s, d);
    }

    /// <summary>One synthesis level: the exact inverse of <see cref="Cdf53Forward"/>.</summary>
    /// <exception cref="ArgumentException">The coefficient lengths differ, are zero, or the result exceeds <see cref="MaxLength"/>.</exception>
    public static Rational[] Cdf53Inverse(ReadOnlySpan<Rational> approximation, ReadOnlySpan<Rational> detail)
    {
        if (approximation.Length != detail.Length)
        {
            throw new ArgumentException("The approximation and detail lengths must be equal.", nameof(detail));
        }

        int n = approximation.Length;
        CheckLength(2 * n);
        var half = new Rational(1, 2);
        var quarter = new Rational(1, 4);
        var x = new Rational[2 * n];
        for (int k = 0; k < n; k++)
        {
            x[2 * k] = approximation[k] - quarter * (detail[(k + n - 1) % n] + detail[k]);
        }

        for (int k = 0; k < n; k++)
        {
            x[2 * k + 1] = detail[k] + half * (x[2 * k] + x[(2 * k + 2) % (2 * n)]);
        }

        return x;
    }

    private static void CheckLength(int length)
    {
        if (length == 0 || length % 2 != 0)
        {
            throw new ArgumentException("The length must be even and positive.", nameof(length));
        }

        if (length > MaxLength)
        {
            throw new ArgumentException($"The length is limited to {MaxLength}.", nameof(length));
        }
    }
}
