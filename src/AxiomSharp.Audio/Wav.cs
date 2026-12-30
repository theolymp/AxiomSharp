using System.Numerics;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Streaming;

namespace AxiomSharp.Audio;

/// <summary>Whole-file reading and writing of WAV data; see <see cref="WavReader"/> and <see cref="WavWriter"/> for streaming.</summary>
/// <example><code>
/// var audio = Wav.Read&lt;float&gt;(File.OpenRead("in.wav"));
/// Wav.Write(File.Create("out.wav"), audio, SampleFormat.Int24);
/// </code></example>
public static class Wav
{
    /// <summary>Reads a whole file; the stream stays open.</summary>
    public static AudioBuffer<T> Read<T>(Stream stream)
        where T : unmanaged, IBinaryFloatingPointIeee754<T>
    {
        using var reader = WavReader.Open(stream, leaveOpen: true);
        return reader.ReadAll<T>();
    }

    /// <summary>Reads a file held in memory, without copying the bytes if the memory is backed by an array.</summary>
    [System.Runtime.CompilerServices.OverloadResolutionPriority(1)]
    public static AudioBuffer<T> Read<T>(ReadOnlyMemory<byte> data)
        where T : unmanaged, IBinaryFloatingPointIeee754<T> => Read<T>(AsStream(data));

    /// <summary>Reads a file held in a span (the bytes are copied once).</summary>
    public static AudioBuffer<T> Read<T>(ReadOnlySpan<byte> data)
        where T : unmanaged, IBinaryFloatingPointIeee754<T> => Read<T>(new MemoryStream(data.ToArray(), false));

    /// <summary>Asynchronous <see cref="Read{T}(Stream)"/>.</summary>
    public static async Task<AudioBuffer<T>> ReadAsync<T>(Stream stream, CancellationToken cancellationToken = default)
        where T : unmanaged, IBinaryFloatingPointIeee754<T>
    {
        var reader = await WavReader.OpenAsync(stream, leaveOpen: true, cancellationToken).ConfigureAwait(false);
        return await reader.ReadAllAsync<T>(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Reads the stored integers of a PCM file without rounding.</summary>
    /// <exception cref="InvalidOperationException">The file holds floating-point samples.</exception>
    public static PcmAudio ReadPcm(Stream stream)
    {
        using var reader = WavReader.Open(stream, leaveOpen: true);
        int channels = reader.Layout.Count;
        var block = new int[4096 * channels];
        var data = new List<int>[channels];
        for (int c = 0; c < channels; c++)
        {
            data[c] = [];
        }

        if (!SampleConvert.IsInteger(reader.Format))
        {
            throw new InvalidOperationException("The file holds floating-point samples, not integers.");
        }

        int frames;
        while ((frames = reader.ReadPcm(block)) > 0)
        {
            for (int i = 0; i < frames * channels; i++)
            {
                data[i % channels].Add(block[i]);
            }
        }

        return new PcmAudio(reader.SampleRate, reader.Layout, 8 * SampleConvert.BytesPerSample(reader.Format), Array.ConvertAll(data, d => d.ToArray()));
    }

    /// <summary>Writes a buffer as a complete file; the stream stays open.</summary>
    /// <exception cref="ArgumentException">The sample rate is not a whole number of hertz.</exception>
    public static void Write<T>(Stream stream, AudioBuffer<T> buffer, SampleFormat format = SampleFormat.Float32, Rf64Mode rf64 = Rf64Mode.Auto)
        where T : unmanaged, IBinaryFloatingPointIeee754<T>
    {
        ArgumentNullException.ThrowIfNull(buffer);
        using var writer = new WavWriter(stream, format, WholeRate(buffer.SampleRate), buffer.Layout, buffer.Frames, rf64, leaveOpen: true);
        writer.Write(buffer);
        writer.Complete();
    }

    /// <summary>Writes integer audio unchanged; its bit depth must be 8, 16, 24 or 32.</summary>
    public static void Write(Stream stream, PcmAudio audio)
    {
        ArgumentNullException.ThrowIfNull(audio);
        var format = audio.BitsPerSample switch
        {
            8 => SampleFormat.UInt8,
            16 => SampleFormat.Int16,
            24 => SampleFormat.Int24,
            32 => SampleFormat.Int32,
            _ => throw new ArgumentException("A WAV file stores 8, 16, 24 or 32 bits.", nameof(audio)),
        };
        using var writer = new WavWriter(stream, format, WholeRate(audio.SampleRate), audio.Layout, audio.Frames, leaveOpen: true);
        var block = new int[audio.Channels];
        for (int n = 0; n < audio.Frames; n++)
        {
            for (int c = 0; c < block.Length; c++)
            {
                block[c] = audio.Values(c)[n];
            }

            writer.WritePcm(block);
        }

        writer.Complete();
    }

    /// <summary>The file as bytes.</summary>
    public static byte[] ToBytes<T>(AudioBuffer<T> buffer, SampleFormat format = SampleFormat.Float32)
        where T : unmanaged, IBinaryFloatingPointIeee754<T>
    {
        using var stream = new MemoryStream();
        Write(stream, buffer, format);
        return stream.ToArray();
    }

    private static MemoryStream AsStream(ReadOnlyMemory<byte> data) =>
        System.Runtime.InteropServices.MemoryMarshal.TryGetArray(data, out var array)
            ? new MemoryStream(array.Array!, array.Offset, array.Count, false)
            : new MemoryStream(data.ToArray(), false);

    private static int WholeRate(Rational rate) => rate.Denominator == 1 && rate.Numerator >= 1 && rate.Numerator <= int.MaxValue
        ? (int)rate.Numerator
        : throw new ArgumentException("A WAV file stores a whole number of hertz.", nameof(rate));
}
