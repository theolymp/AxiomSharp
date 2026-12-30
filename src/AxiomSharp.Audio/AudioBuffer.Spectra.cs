using AxiomSharp.SignalProcessing;

namespace AxiomSharp.Audio;

public sealed partial class AudioBuffer<T>
{
    /// <summary>
    /// The periodogram of one channel, or of the mix of all channels, with the frequencies in hertz of this buffer
    /// (<see cref="SpectralEstimation"/> gives the scaling). <c>buffer.Periodogram()</c> uses the mix, <c>buffer.Periodogram(channel: 1)</c>
    /// the second channel.
    /// </summary>
    /// <remarks>
    /// The mix is the average of the channels (computed in double precision); for a mid/side buffer it is the mid channel, which is the
    /// average of left and right. For exact values use <c>SpectralEstimation.Periodogram(buffer.ToSequence(0), buffer.SampleRate)</c>.
    /// </remarks>
    /// <param name="window">The data window.</param>
    /// <param name="channel">The channel counted from 0, or <c>null</c> for the mix.</param>
    /// <exception cref="ArgumentException">The buffer is empty or too long for one transform.</exception>
    public PowerSpectrum Periodogram(WindowType window = WindowType.Rectangular, int? channel = null) =>
        SpectralEstimation.Periodogram(Signal(channel), SampleRate.ToDouble(), window);

    /// <summary>
    /// Welch's averaged periodogram of one channel or of the mix (see <see cref="Periodogram"/>), with the frequencies in hertz.
    /// <c>buffer.Welch(4096)</c> uses a Hann window and half overlapping segments.
    /// </summary>
    /// <param name="segmentLength">The segment length in frames.</param>
    /// <param name="overlap">The overlap fraction in [0, 1).</param>
    /// <param name="window">The data window.</param>
    /// <param name="channel">The channel counted from 0, or <c>null</c> for the mix.</param>
    /// <exception cref="ArgumentException">The buffer is shorter than one segment or longer than $2^{20}$ frames.</exception>
    public PowerSpectrum Welch(int segmentLength, double overlap = 0.5, WindowType window = WindowType.Hann, int? channel = null) =>
        SpectralEstimation.Welch(Signal(channel), segmentLength, overlap, SampleRate.ToDouble(), window);

    /// <summary>
    /// The spectrogram of one channel or of the mix (see <see cref="Periodogram"/>), times in seconds and frequencies in hertz:
    /// <c>buffer.Spectrogram(new(1024, 256))</c>.
    /// </summary>
    /// <exception cref="ArgumentException">The buffer exceeds the limits of <see cref="ShortTimeFourier"/>.</exception>
    public Spectrogram Spectrogram(ShortTimeFourier transform, int? channel = null)
    {
        ArgumentNullException.ThrowIfNull(transform);
        return transform.Spectrogram(Signal(channel), SampleRate.ToDouble());
    }

    private double[] Signal(int? channel)
    {
        if (channel is { } c && (uint)c >= (uint)Channels)
        {
            throw new ArgumentOutOfRangeException(nameof(channel), c, "The buffer has no such channel.");
        }

        int first = channel ?? 0;
        int count = channel is null && !Layout.IsMidSide ? Channels : 1;
        var result = new double[Frames];
        for (int i = first; i < first + count; i++)
        {
            var source = this[i];
            for (int n = 0; n < result.Length; n++)
            {
                result[n] += double.CreateTruncating(source[n]);
            }
        }

        if (count > 1)
        {
            for (int n = 0; n < result.Length; n++)
            {
                result[n] /= count;
            }
        }

        return result;
    }
}
