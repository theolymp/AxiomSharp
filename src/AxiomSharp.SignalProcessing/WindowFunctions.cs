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

/// <summary>Symmetric window functions $w[k]$, $k = 0, \dots, N-1$ (floating point), for FIR design and spectral analysis.</summary>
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
