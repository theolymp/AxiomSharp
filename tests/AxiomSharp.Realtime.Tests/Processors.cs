using AxiomSharp.Core.Compilation;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Streaming;

namespace AxiomSharp.Realtime.Tests;

/// <summary>Processors for the tests; the cost of a block is simulated on the clock.</summary>
internal sealed class Gain(double factor, SimulatedClock? clock = null) : IBlockProcessor<double>
{
    public Func<int, TimeSpan>? Cost { get; init; }

    public Action<int>? Before { get; init; }

    public int Blocks { get; private set; }

    public int Resets { get; private set; }

    public int Shortfall { get; init; }

    public int OutputCount(int inputSamples) => inputSamples - Shortfall;

    public int Process(ReadOnlySpan<double> input, Span<double> output)
    {
        Before?.Invoke(Blocks);
        if (Cost is not null)
        {
            clock!.Advance(Cost(Blocks));
        }

        Blocks++;
        for (int i = 0; i < input.Length; i++)
        {
            output[i] = factor * input[i];
        }

        return input.Length;
    }

    public int FlushCount => 0;

    public int Flush(Span<double> output) => 0;

    public void Reset() => Resets++;

    /// <summary>The recursion y[n] = y[n-1] + k x[n] with y[-1] = 0, k = 1 at the start.</summary>
    public static RunningRecursion<double> Sum()
    {
        var x = Expression.Variable("x");
        var s = Expression.Variable("s");
        var k = Expression.Variable("k");
        return CompiledRecursion.Create<double>([x], [(s, s + (k * x))], [s + (k * x)], [(k, 1.0)]).Start();
    }
}
