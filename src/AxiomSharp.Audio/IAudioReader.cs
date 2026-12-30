using System.Numerics;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Audio;

/// <summary>
/// A source of audio read block by block. <see cref="WavReader"/> and <see cref="AiffReader"/> implement it; decoders of other
/// formats plug in by implementing it too. Samples are interleaved (frame after frame) with full scale $\pm 1$.
/// </summary>
public interface IAudioReader : IDisposable
{
    /// <summary>The sample rate in hertz.</summary>
    Rational SampleRate { get; }

    /// <summary>The meaning of the channels.</summary>
    ChannelLayout Layout { get; }

    /// <summary>The number of frames, or <see langword="null"/> if the source does not know it.</summary>
    long? Frames { get; }

    /// <summary>Reads up to as many whole frames as fit and returns their number; 0 at the end.</summary>
    int Read(Span<float> interleaved);

    /// <inheritdoc cref="Read(Span{float})"/>
    int Read(Span<double> interleaved);

    /// <summary>Asynchronous <see cref="Read(Span{float})"/>.</summary>
    ValueTask<int> ReadAsync(Memory<float> interleaved, CancellationToken cancellationToken = default);

    /// <inheritdoc cref="ReadAsync(Memory{float}, CancellationToken)"/>
    ValueTask<int> ReadAsync(Memory<double> interleaved, CancellationToken cancellationToken = default);
}

/// <summary>Reading a whole source into a buffer.</summary>
public static class AudioReaderExtensions
{
    private const int BlockFrames = 4096;

    /// <summary>Reads the rest of the source. The memory grows with the data read, not with what a header claims.</summary>
    /// <exception cref="InvalidDataException">The source holds more frames than a buffer can.</exception>
    public static AudioBuffer<T> ReadAll<T>(this IAudioReader reader)
        where T : unmanaged, IBinaryFloatingPointIeee754<T>
    {
        ArgumentNullException.ThrowIfNull(reader);
        var blocks = new Blocks<T>(reader.Layout.Count);
        while (true)
        {
            var block = blocks.Next();
            int frames = block is float[] f ? reader.Read(f.AsSpan())
                : block is double[] d ? reader.Read(d.AsSpan())
                : throw new NotSupportedException("Only float and double can be read.");
            if (!blocks.Add(frames))
            {
                return blocks.ToBuffer(reader.SampleRate, reader.Layout);
            }
        }
    }

    /// <summary>Asynchronous <see cref="ReadAll{T}(IAudioReader)"/>.</summary>
    public static async ValueTask<AudioBuffer<T>> ReadAllAsync<T>(this IAudioReader reader, CancellationToken cancellationToken = default)
        where T : unmanaged, IBinaryFloatingPointIeee754<T>
    {
        ArgumentNullException.ThrowIfNull(reader);
        var blocks = new Blocks<T>(reader.Layout.Count);
        while (true)
        {
            var block = blocks.Next();
            int frames = block is float[] f ? await reader.ReadAsync(f.AsMemory(), cancellationToken).ConfigureAwait(false)
                : block is double[] d ? await reader.ReadAsync(d.AsMemory(), cancellationToken).ConfigureAwait(false)
                : throw new NotSupportedException("Only float and double can be read.");
            if (!blocks.Add(frames))
            {
                return blocks.ToBuffer(reader.SampleRate, reader.Layout);
            }
        }
    }

    private sealed class Blocks<T>(int channels)
        where T : unmanaged, IBinaryFloatingPointIeee754<T>
    {
        private readonly List<(T[] Data, int Frames)> _blocks = [];
        private T[]? _next;
        private long _frames;

        public T[] Next() => _next ??= new T[BlockFrames * channels];

        public bool Add(int frames)
        {
            if (frames == 0)
            {
                return false;
            }

            _frames += frames;
            if (_frames > Array.MaxLength)
            {
                throw new InvalidDataException("The file is too long for one buffer; read it block by block.");
            }

            _blocks.Add((_next!, frames));
            _next = null;
            return true;
        }

        public AudioBuffer<T> ToBuffer(Rational rate, ChannelLayout layout)
        {
            var buffer = AudioBuffer<T>.Create(rate, layout, (int)_frames, (c, samples) =>
            {
                int n = 0;
                foreach (var (data, frames) in _blocks)
                {
                    for (int i = 0; i < frames; i++)
                    {
                        samples[n++] = data[i * channels + c];
                    }
                }
            });
            return buffer;
        }
    }
}
