using AxiomSharp.Core.NumberSystems;
using AxiomSharp.SignalProcessing;
using AxiomSharp.Streaming;

namespace AxiomSharp.Audio;

public sealed partial class AudioBuffer<T>
{
    /// <summary>Every channel through a fresh cascade of the given sections.</summary>
    public AudioBuffer<T> Filter(params ReadOnlySpan<BiquadCoefficients> sections)
    {
        var data = CopyData();
        foreach (var channel in data)
        {
            new BiquadCascade<T>(sections).Process(channel);
        }

        return With(data, Layout);
    }

    /// <summary>The same with the new sample rate given with its unit, such as <c>44.1.Kilohertz()</c>.</summary>
    public AudioBuffer<T> Resample(HertzValue sampleRate, double attenuation = 100) =>
        Resample(sampleRate.Hertz, attenuation);

    /// <summary>The signal at another sample rate, through a <see cref="ResampleFilter"/> designed for both rates.</summary>
    public AudioBuffer<T> Resample(Rational sampleRate, double attenuation = 100) =>
        Resample(ResampleFilter.Design(SampleRate, sampleRate, attenuation));

    /// <summary>The signal converted with the given filter, whose input rate must be the rate of the signal.</summary>
    public AudioBuffer<T> Resample(ResampleFilter filter)
    {
        ArgumentNullException.ThrowIfNull(filter);
        if (filter.InputRate != SampleRate)
        {
            throw new ArgumentException("The filter is designed for another input rate.", nameof(filter));
        }

        var converter = new Resampler<T>(filter);
        var data = new T[Channels][];
        for (int c = 0; c < Channels; c++)
        {
            data[c] = converter.Run(this[c]);
        }

        return new(filter.OutputRate, Layout, data, 0, data[0].Length);
    }
}
