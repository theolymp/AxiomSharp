using System.Numerics;

namespace AxiomSharp.Streaming;

/// <summary>
/// A processor with state that turns blocks of samples into blocks of samples. The caller owns both spans; the block sizes do
/// not change the result. Not thread-safe: use one instance per channel.
/// </summary>
public interface IBlockProcessor<T>
    where T : unmanaged, IBinaryFloatingPointIeee754<T>
{
    /// <summary>The number of samples that <see cref="Process"/> returns for a block of the given length now.</summary>
    int OutputCount(int inputSamples);

    /// <summary>Consumes the whole block, writes what is complete and returns its number.</summary>
    /// <exception cref="ArgumentException">The output is shorter than <see cref="OutputCount"/>.</exception>
    int Process(ReadOnlySpan<T> input, Span<T> output);

    /// <summary>The number of samples that <see cref="Flush"/> returns now.</summary>
    int FlushCount { get; }

    /// <summary>Writes the samples still held back, resets the processor and returns their number.</summary>
    /// <exception cref="ArgumentException">The output is shorter than <see cref="FlushCount"/>.</exception>
    int Flush(Span<T> output);

    /// <summary>Forgets all input.</summary>
    void Reset();
}

/// <summary>Running a block processor over a whole signal.</summary>
public static class BlockProcessorExtensions
{
    /// <summary>Resets the processor, processes the signal as one block and flushes; returns all output.</summary>
    public static T[] Run<T>(this IBlockProcessor<T> processor, ReadOnlySpan<T> input)
        where T : unmanaged, IBinaryFloatingPointIeee754<T>
    {
        ArgumentNullException.ThrowIfNull(processor);
        processor.Reset();
        var head = new T[processor.OutputCount(input.Length)];
        int count = processor.Process(input, head);
        int tail = processor.FlushCount;
        Array.Resize(ref head, checked(count + tail));
        processor.Flush(head.AsSpan(count));
        return head;
    }
}
