using System.Runtime.InteropServices;
using System.Collections.Immutable;
using System.Numerics;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.SignalProcessing;

/// <summary>
/// The short-time Fourier transform: the DFT of windowed, overlapping frames of a signal, with its inverse and the spectrogram.
/// <c>new ShortTimeFourier(1024, 256)</c> uses a Hann window of 1024 samples every 256 samples.
/// </summary>
/// <remarks>
/// <para>
/// With a window $w$ of length $N$, hop $H$ and transform length $M \ge N$ (the $M - N$ extra samples of a frame are zeros after the
/// windowed samples), frame $m$ starts at sample $mH$ and
/// $X_m[k] = \sum_{j=0}^{N-1} w[j]\,x[mH + j]\,e^{-2\pi i kj/M}$ for $k = 0, \dots, \lfloor M/2 \rfloor$. There is no scaling factor and
/// the phase is measured from the start of the frame.
/// </para>
/// <para>
/// Edges: the signal is continued with zeros on both sides, and every frame that overlaps it is taken, from
/// $m = -\lfloor (N-1)/H \rfloor$ to $\lfloor (L-1)/H \rfloor$ for a signal of $L$ samples. So the first frames start before the
/// signal and every sample lies under the same set of window positions as any other. An empty signal has no frames.
/// </para>
/// <para>
/// Inverse (weighted overlap-add): $x[n] = \sum_m w[j]\,y_m[j] \,/\, D[n \bmod H]$ with $j = n - mH$, $y_m$ the inverse DFT of frame $m$
/// and $D[r] = \sum_{j \equiv r \pmod H} w[j]^2$. It returns every signal exactly if and only if no $D[r]$ is zero
/// (<see cref="IsInvertible"/>); the constant-overlap-add property of the window is not needed. For a changed spectrum it gives the
/// signal whose windowed frames of length $M$ are closest to $y_m$ in the least-squares sense.
/// </para>
/// <para>The windows of <see cref="WindowType"/> are the symmetric ones of <see cref="WindowFunctions"/>.</para>
/// </remarks>
public sealed class ShortTimeFourier
{
    /// <summary>The longest window.</summary>
    public const int MaxWindowLength = 1 << 16;

    /// <summary>The longest transform of the floating-point path (that of <see cref="Fft"/> for any length).</summary>
    public const int MaxFftLength = Fft.MaxArbitraryLength;

    /// <summary>The largest number of values (frames times bins) of a floating-point transform.</summary>
    public const int MaxValues = 1 << 24;

    /// <summary>The largest number of values (frames times bins) of an exact transform.</summary>
    public const int MaxExactValues = 1 << 14;

    private readonly double[] _window;
    private readonly Sequence _rationalWindow;
    private readonly bool _windowIsExact;

    /// <summary>A transform with one of the classical windows.</summary>
    /// <param name="windowLength">$N$, from 1 to $2^{16}$.</param>
    /// <param name="hop">$H \ge 1$, the distance between frame starts.</param>
    /// <param name="window">The window shape (Hann by default).</param>
    /// <param name="fftLength">$M \ge N$; $N$ if omitted.</param>
    /// <exception cref="ArgumentOutOfRangeException">A length or the hop is out of range.</exception>
    public ShortTimeFourier(int windowLength, int hop, WindowType window = WindowType.Hann, int? fftLength = null)
    {
        CheckLengths(windowLength, hop, fftLength, nameof(windowLength));
        (WindowLength, Hop, FftLength) = (windowLength, hop, fftLength ?? windowLength);
        _window = WindowFunctions.Create(window, windowLength);
        _rationalWindow = WindowFunctions.Exact(window, windowLength);
        // the values are rational exactly when every cosine of the window is
        _windowIsExact = window is WindowType.Rectangular or WindowType.Bartlett || windowLength == 1
            || windowLength - 1 is 1 or 2 or 3 or 4 or 6;

        // the zeros at the ends are exact; in floating point the Blackman sum leaves a rounding residue there
        for (int j = 0; j < windowLength; j++)
        {
            if (_rationalWindow[j].IsZero)
            {
                _window[j] = 0;
            }
        }

        IsInvertible = CoversEveryResidue();
    }

    /// <summary>A transform with a window of your own, such as a periodic Hann window or a sine window rounded to rationals.</summary>
    /// <param name="window">The values $w[0], \dots, w[N-1]$; the exact transform takes them as they are.</param>
    /// <param name="hop">$H \ge 1$, the distance between frame starts.</param>
    /// <param name="fftLength">$M \ge N$; $N$ if omitted.</param>
    /// <exception cref="ArgumentOutOfRangeException">A length or the hop is out of range.</exception>
    public ShortTimeFourier(Sequence window, int hop, int? fftLength = null)
    {
        ArgumentNullException.ThrowIfNull(window);
        CheckLengths(window.Length, hop, fftLength, nameof(window));
        (WindowLength, Hop, FftLength) = (window.Length, hop, fftLength ?? window.Length);
        _rationalWindow = window;
        _window = window.ToDoubles();
        _windowIsExact = true;
        IsInvertible = CoversEveryResidue();
    }

    /// <summary>The window length $N$.</summary>
    public int WindowLength { get; }

    /// <summary>The hop $H$.</summary>
    public int Hop { get; }

    /// <summary>The transform length $M$.</summary>
    public int FftLength { get; }

    /// <summary>The number of one-sided frequency bins, $\lfloor M/2 \rfloor + 1$.</summary>
    public int Bins => FftLength / 2 + 1;

    /// <summary>
    /// Whether <see cref="ShortTimeSpectrum.Inverse"/> gives back every signal: $H \le N$ and for every $r &lt; H$ some
    /// $w[r + lH]$ is not zero. A Hann window of length $N$ (zero at both ends) needs $H \le N - 2$.
    /// </summary>
    public bool IsInvertible { get; }

    /// <summary>The number of frames of a signal of the given length.</summary>
    public int FrameCount(int signalLength)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(signalLength);
        return signalLength == 0 ? 0 : (signalLength - 1) / Hop + (WindowLength - 1) / Hop + 1;
    }

    /// <summary>The first sample of frame <paramref name="frame"/> (counted from 0); zero or negative for the first frames.</summary>
    public int FrameStart(int frame) => (frame - (WindowLength - 1) / Hop) * Hop;

    /// <summary>The floating-point transform by the FFT.</summary>
    /// <exception cref="ArgumentException">The signal is longer than $2^{20}$ or the result has more than $2^{24}$ values.</exception>
    public ShortTimeSpectrum Transform(ReadOnlySpan<double> x)
    {
        int frames = CheckSignal(x.Length, MaxValues, nameof(x));
        var values = new Complex[frames][];
        var buffer = new Complex[FftLength];
        for (int m = 0; m < frames; m++)
        {
            Array.Clear(buffer);
            int start = FrameStart(m);
            for (int j = Math.Max(0, -start); j < WindowLength && start + j < x.Length; j++)
            {
                buffer[j] = _window[j] * x[start + j];
            }

            Fft.TransformInPlace(buffer);        // refilled for every frame
            values[m] = buffer[..Bins];
        }

        return new ShortTimeSpectrum(this, x.Length, values);
    }

    /// <summary>
    /// The exact transform of a rational signal with cyclotomic values, for $M \le 128$ and at most $2^{14}$ values. The window must be
    /// rational: rectangular and Bartlett always, the cosine windows for $N - 1 \in \{1, 2, 3, 4, 6\}$, or a window given as a
    /// <see cref="Sequence"/>.
    /// </summary>
    /// <exception cref="ArgumentException">The transform length, the size of the result or the window does not allow it.</exception>
    public ExactShortTimeSpectrum Transform(Sequence x)
    {
        ArgumentNullException.ThrowIfNull(x);
        if (FftLength > Dft.MaxExactLength)
        {
            throw new ArgumentException($"The exact transform is limited to an FFT length of {Dft.MaxExactLength}.", nameof(x));
        }

        if (!_windowIsExact)
        {
            throw new ArgumentException(
                "The window has irrational values. Give a rational window as a Sequence, such as WindowFunctions.Exact(type, length, digits).",
                nameof(x));
        }

        int frames = CheckSignal(x.Length, MaxExactValues, nameof(x));
        var values = new CyclotomicNumber[frames][];
        var weights = new Rational[FftLength];
        var y = new Rational[WindowLength];
        for (int m = 0; m < frames; m++)
        {
            int start = FrameStart(m);
            for (int j = 0; j < WindowLength; j++)
            {
                y[j] = _rationalWindow[j] * x[start + j];
            }

            values[m] = new CyclotomicNumber[Bins];
            for (int k = 0; k < Bins; k++)
            {
                Array.Fill(weights, Rational.Zero);
                for (int j = 0; j < WindowLength; j++)
                {
                    int t = (int)((long)(FftLength - k) * j % FftLength);
                    weights[t] += y[j];
                }

                values[m][k] = CyclotomicNumber.SumOfRootsOfUnity(weights);
            }
        }

        return new ExactShortTimeSpectrum(this, x.Length, values);
    }

    /// <summary>The spectrogram of a signal sampled at <paramref name="sampleRate"/> hertz (see <see cref="ShortTimeSpectrum.Spectrogram"/>).</summary>
    public Spectrogram Spectrogram(ReadOnlySpan<double> x, double sampleRate = 1) => Transform(x).Spectrogram(sampleRate);

    /// <summary>
    /// The spectrogram of a function sampled at $t = $ <paramref name="from"/> $ + n / f_s$ for $t \lt $ <paramref name="to"/>, with
    /// $f_s$ samples per unit of $t$. The times of the result are on the axis of $t$, so they start near <paramref name="from"/>.
    /// </summary>
    /// <exception cref="ArgumentException">There are more than $2^{20}$ samples or a value is not finite.</exception>
    public Spectrogram Spectrogram(Func<double, double> f, Rational from, Rational to, Rational sampleRate)
    {
        var result = Spectrogram(Sampling.Sample(f, from, to, sampleRate), sampleRate.ToDouble());
        double start = from.ToDouble();
        return result with { Time = [.. result.Time.Select(t => t + start)] };
    }

    /// <summary>The spectrogram of an expression in <paramref name="t"/> (see the overload for a function).</summary>
    public Spectrogram Spectrogram(Expression f, VariableExpression t, Rational from, Rational to, Rational sampleRate) =>
        Spectrogram(Sampling.Function(f, t), from, to, sampleRate);

    /// <summary>The spectrogram of a rational signal (see <see cref="ExactShortTimeSpectrum.Spectrogram"/>).</summary>
    public ExactSpectrogram Spectrogram(Sequence x, Rational? sampleRate = null, int digits = RationalMath.DefaultDigits) =>
        Transform(x).Spectrogram(sampleRate, digits);

    internal double[] InverseFloating(Complex[][] values, int length)
    {
        CheckInvertible();
        var sum = new double[length];
        var full = new Complex[FftLength];
        for (int m = 0; m < values.Length; m++)
        {
            var half = values[m];
            // the signal is real: the negative frequencies are the conjugates, DC and the Nyquist bin are real
            full[0] = half[0].Real;
            for (int k = 1; 2 * k < FftLength; k++)
            {
                full[k] = half[k];
                full[FftLength - k] = Complex.Conjugate(half[k]);
            }

            if (FftLength % 2 == 0)
            {
                full[FftLength / 2] = half[FftLength / 2].Real;
            }

            Fft.InverseInPlace(full);            // every value is set anew in the next frame
            int start = FrameStart(m);
            for (int j = Math.Max(0, -start); j < WindowLength && start + j < length; j++)
            {
                sum[start + j] += _window[j] * full[j].Real;
            }
        }

        var d = new double[Hop];
        for (int j = 0; j < WindowLength; j++)
        {
            d[j % Hop] += _window[j] * _window[j];
        }

        for (int n = 0; n < length; n++)
        {
            sum[n] /= d[n % Hop];
        }

        return sum;
    }

    internal CyclotomicNumber[] InverseExact(CyclotomicNumber[][] values, int length)
    {
        CheckInvertible();
        var sum = new CyclotomicNumber[length];
        Array.Fill(sum, CyclotomicNumber.Zero);
        for (int m = 0; m < values.Length; m++)
        {
            var half = values[m];
            int start = FrameStart(m);
            for (int j = Math.Max(0, -start); j < WindowLength && start + j < length; j++)
            {
                if (_rationalWindow[j].IsZero)
                {
                    continue;
                }

                var positive = CyclotomicNumber.Zero;
                for (int k = 1; 2 * k < FftLength; k++)
                {
                    positive += half[k] * CyclotomicNumber.RootOfUnity((int)((long)k * j % FftLength), FftLength);
                }

                var y = half[0].Re + positive + positive.Conjugate();
                if (FftLength % 2 == 0)
                {
                    var nyquist = half[FftLength / 2].Re;
                    y += j % 2 == 0 ? nyquist : -nyquist;
                }

                sum[start + j] += _rationalWindow[j] / FftLength * y;
            }
        }

        var d = new Rational[Hop];
        Array.Fill(d, Rational.Zero);
        for (int j = 0; j < WindowLength; j++)
        {
            d[j % Hop] += _rationalWindow[j] * _rationalWindow[j];
        }

        for (int n = 0; n < length; n++)
        {
            sum[n] = Rational.One / d[n % Hop] * sum[n];
        }

        return sum;
    }

    internal double WindowEnergy()
    {
        double u = 0;
        foreach (var v in _window)
        {
            u += v * v;
        }

        return u > 0 ? u : throw new InvalidOperationException("The window must have a nonzero energy.");
    }

    internal Rational ExactWindowEnergy()
    {
        var u = _rationalWindow.Energy;
        return u.IsZero ? throw new InvalidOperationException("The window must have a nonzero energy.") : u;
    }

    internal double FrameCentre(int frame) => FrameStart(frame) + (WindowLength - 1) / 2.0;

    internal Rational ExactFrameCentre(int frame) => FrameStart(frame) + new Rational(WindowLength - 1, 2);

    private bool CoversEveryResidue()
    {
        if (Hop > WindowLength)
        {
            return false;
        }

        var covered = new bool[Hop];
        for (int j = 0; j < WindowLength; j++)
        {
            covered[j % Hop] |= !_rationalWindow[j].IsZero;
        }

        return Array.TrueForAll(covered, c => c);
    }

    private void CheckInvertible()
    {
        if (!IsInvertible)
        {
            throw new InvalidOperationException(
                "The transform cannot be inverted: the window is zero (or missing) at every position of some samples. Use a smaller hop.");
        }
    }

    private int CheckSignal(int length, int maxValues, string name)
    {
        if (length > Sequence.MaxLength)
        {
            throw new ArgumentException("The signal length is limited to 2^20.", name);
        }

        int frames = FrameCount(length);
        if ((long)frames * Bins > maxValues)
        {
            throw new ArgumentException($"The transform would have {(long)frames * Bins} values; the limit is {maxValues}.", name);
        }

        return frames;
    }

    private static void CheckLengths(int windowLength, int hop, int? fftLength, string name)
    {
        if (windowLength < 1 || windowLength > MaxWindowLength)
        {
            throw new ArgumentOutOfRangeException(name, windowLength, $"The window length must be between 1 and {MaxWindowLength}.");
        }

        if (hop < 1 || hop > Sequence.MaxLength)
        {
            throw new ArgumentOutOfRangeException(nameof(hop), hop, "The hop must be between 1 and 2^20.");
        }

        if (fftLength is { } m && (m < windowLength || m > MaxFftLength))
        {
            throw new ArgumentOutOfRangeException(nameof(fftLength), m, $"The FFT length must be between the window length and {MaxFftLength}.");
        }
    }
}

/// <summary>The short-time spectrum of a floating-point signal: one-sided DFT values of each frame (see <see cref="ShortTimeFourier"/>).</summary>
public sealed record ShortTimeSpectrum
{
    private readonly Complex[][] _values;

    internal ShortTimeSpectrum(ShortTimeFourier transform, int signalLength, Complex[][] values) =>
        (Analysis, SignalLength, _values) = (transform, signalLength, values);

    /// <summary>The transform that made this spectrum.</summary>
    public ShortTimeFourier Analysis { get; }

    /// <summary>The length of the signal.</summary>
    public int SignalLength { get; }

    /// <summary>The number of frames.</summary>
    public int Frames => _values.Length;

    /// <summary>The number of frequency bins.</summary>
    public int Bins => Analysis.Bins;

    /// <summary>$X_m[k]$ of frame $m$ and bin $k$.</summary>
    public Complex this[int frame, int bin] => _values[frame][bin];

    /// <summary>A new spectrum with every value replaced by <paramref name="change"/>(frame, bin, value), for filtering or masking.</summary>
    public ShortTimeSpectrum Map(Func<int, int, Complex, Complex> change)
    {
        ArgumentNullException.ThrowIfNull(change);
        return new(Analysis, SignalLength, [.. _values.Select((f, m) => f.Select((v, k) => change(m, k, v)).ToArray())]);
    }

    /// <summary>
    /// The signal by weighted overlap-add, of length <see cref="SignalLength"/>. The negative frequencies are taken as the conjugates and
    /// the imaginary parts of bin 0 and of the Nyquist bin are ignored. Where $D[r]$ is small, rounding errors are amplified.
    /// </summary>
    /// <exception cref="InvalidOperationException">The transform is not invertible.</exception>
    public double[] Inverse() => Analysis.InverseFloating(_values, SignalLength);

    /// <summary>
    /// The one-sided power spectral density of every frame, $P_m[k] = \frac{2}{f_s U}\lvert X_m[k]\rvert^2$ with $U = \sum_j w[j]^2$
    /// (bin 0 and the Nyquist bin are not doubled), the scaling of <see cref="SpectralEstimation"/>. Frames at the edges contain the
    /// zeros outside the signal, so their power is lower.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The sample rate is not positive and finite.</exception>
    public Spectrogram Spectrogram(double sampleRate = 1)
    {
        if (!(sampleRate > 0 && double.IsFinite(sampleRate)))
        {
            throw new ArgumentOutOfRangeException(nameof(sampleRate), sampleRate, "The sample rate must be positive and finite.");
        }

        double scale = 1 / (sampleRate * Analysis.WindowEnergy());
        int m = Analysis.FftLength;
        var power = _values.Select(f => ImmutableCollectionsMarshal.AsImmutableArray(f.Select((v, k) =>
            (k > 0 && 2 * k < m ? 2 : 1) * scale * (v.Real * v.Real + v.Imaginary * v.Imaginary)).ToArray())).ToArray();
        return new Spectrogram(
            [.. Enumerable.Range(0, Frames).Select(f => Analysis.FrameCentre(f) / sampleRate)],
            [.. Enumerable.Range(0, Bins).Select(k => k * sampleRate / m)],
            ImmutableCollectionsMarshal.AsImmutableArray(power));
    }
}

/// <summary>The exact short-time spectrum of a rational signal with cyclotomic values (see <see cref="ShortTimeFourier"/>).</summary>
public sealed record ExactShortTimeSpectrum
{
    private readonly CyclotomicNumber[][] _values;

    internal ExactShortTimeSpectrum(ShortTimeFourier transform, int signalLength, CyclotomicNumber[][] values) =>
        (Analysis, SignalLength, _values) = (transform, signalLength, values);

    /// <summary>The transform that made this spectrum.</summary>
    public ShortTimeFourier Analysis { get; }

    /// <summary>The length of the signal.</summary>
    public int SignalLength { get; }

    /// <summary>The number of frames.</summary>
    public int Frames => _values.Length;

    /// <summary>The number of frequency bins.</summary>
    public int Bins => Analysis.Bins;

    /// <summary>$X_m[k]$ of frame $m$ and bin $k$.</summary>
    public CyclotomicNumber this[int frame, int bin] => _values[frame][bin];

    /// <summary>A new spectrum with every value replaced by <paramref name="change"/>(frame, bin, value), for filtering or masking.</summary>
    public ExactShortTimeSpectrum Map(Func<int, int, CyclotomicNumber, CyclotomicNumber> change)
    {
        ArgumentNullException.ThrowIfNull(change);
        return new(Analysis, SignalLength, [.. _values.Select((f, m) => f.Select((v, k) => change(m, k, v)).ToArray())]);
    }

    /// <summary>
    /// The signal by weighted overlap-add in exact arithmetic: an unchanged spectrum returns the signal itself. The negative frequencies
    /// are taken as the conjugates and only the real parts of bin 0 and of the Nyquist bin count.
    /// </summary>
    /// <exception cref="InvalidOperationException">The transform is not invertible, or a sample of a changed spectrum is irrational
    /// (use <see cref="Inverse(int)"/>).</exception>
    public Sequence Inverse()
    {
        var y = Analysis.InverseExact(_values, SignalLength);
        return Sequence.From(y.Select(v => v.IsRational
            ? v.ToRational()
            : throw new InvalidOperationException("A sample is irrational; use Inverse(digits).")));
    }

    /// <summary>The inverse with irrational samples (possible after <see cref="Map"/>) rounded to <paramref name="digits"/> decimals.</summary>
    /// <exception cref="InvalidOperationException">The transform is not invertible.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Digits outside 1 to 500.</exception>
    public Sequence Inverse(int digits)
    {
        Precise.CheckDigits(digits);
        var y = Analysis.InverseExact(_values, SignalLength);
        return Sequence.From(y.Select(v => v.IsRational ? v.ToRational() : v.Approximate(digits).Re));
    }

    /// <summary>
    /// The one-sided power spectral density of every frame, scaled as <see cref="ShortTimeSpectrum.Spectrogram"/>. A value is exact if
    /// $\lvert X_m[k]\rvert^2$ is rational and rounded to <paramref name="digits"/> decimals otherwise
    /// (<see cref="ExactSpectrogram.IsExact"/>).
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The sample rate is not positive, or digits are outside 1 to 500.</exception>
    public ExactSpectrogram Spectrogram(Rational? sampleRate = null, int digits = RationalMath.DefaultDigits)
    {
        Precise.CheckDigits(digits);
        var rate = sampleRate ?? Rational.One;
        if (!rate.IsPositive)
        {
            throw new ArgumentOutOfRangeException(nameof(sampleRate), rate, "The sample rate must be positive.");
        }

        var scale = Rational.One / (rate * Analysis.ExactWindowEnergy());
        int size = Analysis.FftLength;
        bool exact = true;
        var power = new Sequence[Frames];
        for (int m = 0; m < Frames; m++)
        {
            var row = new Rational[Bins];
            for (int k = 0; k < Bins; k++)
            {
                var factor = (k > 0 && 2 * k < size ? 2 : 1) * scale;
                var square = factor * _values[m][k].AbsSquared;
                if (square.IsRational)
                {
                    row[k] = square.ToRational();
                }
                else
                {
                    row[k] = square.Approximate(digits).Re;
                    exact = false;
                }
            }

            power[m] = Sequence.Of(row);
        }

        return new ExactSpectrogram(
            Sequence.From(Enumerable.Range(0, Frames).Select(f => Analysis.ExactFrameCentre(f) / rate)),
            Sequence.From(Enumerable.Range(0, Bins).Select(k => rate * new Rational(k, size))),
            power,
            exact);
    }
}

/// <summary>
/// A spectrogram: <c>Power[m][k]</c> at the time <c>Time[m]</c> (centre of the frame in seconds, negative for frames that start well before
/// the signal) and the frequency <c>Frequency[k]</c>.
/// </summary>
public sealed partial record Spectrogram(ImmutableArray<double> Time, ImmutableArray<double> Frequency, ImmutableArray<ImmutableArray<double>> Power);

/// <summary>A spectrogram of a rational signal; <c>IsExact</c> is false if a power value had to be rounded.</summary>
public sealed partial record ExactSpectrogram(Sequence Time, Sequence Frequency, IReadOnlyList<Sequence> Power, bool IsExact);
