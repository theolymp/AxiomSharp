using System.Numerics;
using AxiomSharp.Core.Compilation;

namespace AxiomSharp.Streaming;

/// <summary>A compiled recursion with one input and one output as a block processor: one sample out per sample in.</summary>
public sealed class RecursionProcessor<T> : IBlockProcessor<T>
    where T : unmanaged, IBinaryFloatingPointIeee754<T>
{
    /// <summary>Wraps a running recursion; its parameters can still be changed through <see cref="Recursion"/>.</summary>
    /// <exception cref="ArgumentException">The recursion does not have exactly one input and one output.</exception>
    public RecursionProcessor(RunningRecursion<T> recursion)
    {
        ArgumentNullException.ThrowIfNull(recursion);
        if (recursion.Program.InputCount != 1 || recursion.Program.OutputCount != 1)
        {
            throw new ArgumentException("A block processor needs one input and one output.", nameof(recursion));
        }

        Recursion = recursion;
    }

    /// <summary>The wrapped instance with its state.</summary>
    public RunningRecursion<T> Recursion { get; }

    /// <inheritdoc/>
    public int OutputCount(int inputSamples)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(inputSamples);
        return inputSamples;
    }

    /// <inheritdoc/>
    public int Process(ReadOnlySpan<T> input, Span<T> output)
    {
        if (output.Length < input.Length)
        {
            throw new ArgumentException($"The output needs room for {input.Length} samples.", nameof(output));
        }

        Recursion.Process(input, output[..input.Length]);
        return input.Length;
    }

    /// <inheritdoc/>
    public int FlushCount => 0;

    /// <inheritdoc/>
    public int Flush(Span<T> output)
    {
        Recursion.Reset();
        return 0;
    }

    /// <inheritdoc/>
    public void Reset() => Recursion.Reset();
}

/// <summary>A running recursion as a block processor.</summary>
public static class RecursionProcessorExtensions
{
    /// <summary>The recursion as <see cref="IBlockProcessor{T}"/>.</summary>
    public static RecursionProcessor<T> AsBlockProcessor<T>(this RunningRecursion<T> recursion)
        where T : unmanaged, IBinaryFloatingPointIeee754<T>
        => new(recursion);
}
