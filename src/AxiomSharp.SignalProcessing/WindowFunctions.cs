using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.SignalProcessing;

/// <summary>The classical window shapes of <see cref="WindowFunctions.Create"/>.</summary>
public enum WindowType
{
    /// <summary>All ones.</summary>
    Rectangular,

    /// <summary>The triangle with zero end points.</summary>
    Bartlett,

    /// <summary>$0.5 - 0.5\cos(2\pi k/(N-1))$.</summary>
    Hann,

    /// <summary>$0.54 - 0.46\cos(2\pi k/(N-1))$.</summary>
    Hamming,

    /// <summary>$0.42 - 0.5\cos(2\pi k/(N-1)) + 0.08\cos(4\pi k/(N-1))$.</summary>
    Blackman,
}

/// <summary>
/// Symmetric window functions $w[k]$, $k = 0, \dots, N-1$, for FIR design and spectral analysis: exact or to any number of digits
/// with <see cref="Exact"/>, in floating point with <see cref="Create"/> and the named members.
/// </summary>
public static class WindowFunctions
{
    /// <summary>The window of the given type and length (symmetric: $w[k] = w[N-1-k]$; a window of length 1 is $[1]$).</summary>
    /// <exception cref="ArgumentOutOfRangeException">Length outside 0 to $2^{20}$.</exception>
    public static double[] Create(WindowType type, int length)
    {
        if (!Enum.IsDefined(type))
        {
            throw new ArgumentOutOfRangeException(nameof(type));
        }

        Sequence.CheckLength(length, nameof(length));
        var w = new double[length];
        if (length == 1) { w[0] = 1; return w; }
        double d = length - 1;
        for (int k = 0; k < length; k++)
        {
            double x = 2 * Math.PI * k / d;
            w[k] = type switch
            {
                WindowType.Rectangular => 1,
                WindowType.Bartlett => 1 - Math.Abs(2 * k / d - 1),
                WindowType.Hann => 0.5 - 0.5 * Math.Cos(x),
                WindowType.Hamming => 0.54 - 0.46 * Math.Cos(x),
                _ => 0.42 - 0.5 * Math.Cos(x) + 0.08 * Math.Cos(2 * x),
            };
        }
        return w;
    }

    /// <summary>The longest window of <see cref="Exact"/>.</summary>
    public const int MaxExactLength = 1 << 16;

    /// <summary>
    /// The window as rationals: exact where the cosines are rational (rectangular and Bartlett always, <c>Exact(WindowType.Hann, 5)</c>
    /// is $(0, \frac12, 1, \frac12, 0)$), otherwise with an absolute error below $10^{-d}$ for $d$ = <paramref name="digits"/>.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">Length outside 0 to $2^{16}$, or digits out of range.</exception>
    public static Sequence Exact(WindowType type, int length, int digits = RationalMath.DefaultDigits)
    {
        if (!Enum.IsDefined(type))
        {
            throw new ArgumentOutOfRangeException(nameof(type));
        }

        if (length < 0 || length > MaxExactLength)
        {
            throw new ArgumentOutOfRangeException(nameof(length), length, $"The length must be between 0 and {MaxExactLength}.");
        }

        if (digits < 1 || digits > RationalMath.MaxDigits - 10)
        {
            throw new ArgumentOutOfRangeException(nameof(digits));
        }

        var w = new Rational[length];
        if (length == 1)
        {
            w[0] = 1;
            return Sequence.Of(w);
        }

        for (int k = 0; k < (length + 1) / 2; k++)
        {
            var turns = new Rational(k, length - 1);
            Rational Cos(int m) => Precise.CosTurn(m * turns, digits);
            w[k] = w[length - 1 - k] = type switch
            {
                WindowType.Rectangular => 1,
                WindowType.Bartlett => 1 - Rational.Abs(2 * turns - 1),
                WindowType.Hann => (1 - Cos(1)) * Precise.Half,
                WindowType.Hamming => new Rational(27, 50) - new Rational(23, 50) * Cos(1),
                _ => new Rational(21, 50) - Precise.Half * Cos(1) + new Rational(2, 25) * Cos(2),
            };
        }

        return Sequence.Of(w);
    }

    /// <summary>The rectangular window.</summary>
    public static double[] Rectangular(int length) => Create(WindowType.Rectangular, length);

    /// <summary>The Bartlett (triangular) window.</summary>
    public static double[] Bartlett(int length) => Create(WindowType.Bartlett, length);

    /// <summary>The Hann window: <c>Hann(5)</c> is $[0, 0.5, 1, 0.5, 0]$.</summary>
    public static double[] Hann(int length) => Create(WindowType.Hann, length);

    /// <summary>The Hamming window.</summary>
    public static double[] Hamming(int length) => Create(WindowType.Hamming, length);

    /// <summary>The Blackman window.</summary>
    public static double[] Blackman(int length) => Create(WindowType.Blackman, length);
}
