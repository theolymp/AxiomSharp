using System;
using System.Diagnostics;
using System.Numerics;
using System.Numerics.Tensors;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using AxiomSharp.Core.Compilation;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using Expression = AxiomSharp.Core.Expressions.Expression;

namespace AxiomSharp.Benchmarks;

/// <summary>
/// Compiled functions against handwritten code: <c>dotnet run -c Release -f net10.0 -- compiled</c>. Prints the best of
/// many short runs in nanoseconds per value (robust against other load) and the distribution of single calls.
/// </summary>
internal static class CompiledBenchmarks
{
    private static double _sink;

    public static void Run()
    {
        Console.WriteLine($"{RuntimeInformation.FrameworkDescription}, {Environment.ProcessorCount} threads, {Vector<double>.Count} doubles per vector");
        var x = Expression.Variable("x");
        Expression cubic = (2 * x * x * x) - (3 * x * x) + (x / 2) + 1;
        Expression wave = new FunctionExpression("sin", 3 * x) * new FunctionExpression("exp", -x / 4) * ((x * x) + 1);
        Expression both = new FunctionExpression("sin", x) * new FunctionExpression("cos", x);

        Measure<double>("cubic", cubic, x, Cubic, CubicBlock);
        Measure<float>("cubic", cubic, x, Cubic, CubicBlock);
        Measure<double>("wave", wave, x, Wave, WaveBlock);
        Measure<float>("wave", wave, x, Wave, WaveBlock);
        Measure<double>("sin*cos", both, x, SinCos, SinCosBlock);

        foreach (var (name, f) in new[] { ("cubic", cubic), ("wave", wave) })
        {
            Console.WriteLine($"{name}: Compile<double> {Best(20, () => _sink += f.Compile<double>(x).Parameters.Count) / 1000:F0} us, "
                + $"with Prepare {Best(20, () => _sink += f.Compile<double>(x).Prepare().Parameters.Count) / 1000:F0} us");
        }

        var exact = wave.Compile(x);
        var argument = new Rational(3, 7);
        Console.WriteLine($"exact Compile, wave, one call: {Best(20, () => _sink += exact.Invoke(argument).ToDouble()):F0} ns");
    }

    private delegate void Block<T>(ReadOnlySpan<T> x, Span<T> y, Span<T> scratch);

    private static void Measure<T>(string name, Expression f, Expression x, Func<T, T> hand, Block<T> handBlock)
        where T : unmanaged, IFloatingPointIeee754<T>
    {
        var compiled = f.Compile<T>(x);
        var call = compiled.ToFunc1();
        var input = new T[4096];
        var output = new T[4096];
        var scratch = new T[3 * 4096];
        for (int i = 0; i < input.Length; i++)
        {
            input[i] = T.CreateChecked((i * 0.001) - 2);
        }

        Console.WriteLine($"## {name} {typeof(T).Name} (ns per value: compiled | handwritten scalar | handwritten TensorPrimitives)");
        double scalar = Best(1000, () => { T s = T.Zero; for (int i = 0; i < 1000; i++) { s += compiled.Invoke(input[i]); } _sink += double.CreateChecked(s); }) / 1000;
        double direct = Best(1000, () => { T s = T.Zero; for (int i = 0; i < 1000; i++) { s += hand(input[i]); } _sink += double.CreateChecked(s); }) / 1000;
        double delegated = Best(1000, () => { T s = T.Zero; for (int i = 0; i < 1000; i++) { s += call(input[i]); } _sink += double.CreateChecked(s); }) / 1000;
        Console.WriteLine($"scalar Invoke {scalar:F2} | ToFunc1 {delegated:F2} | {direct:F2}");
        foreach (int n in (int[])[64, 512, 4096])
        {
            double block = Best(500, () => compiled.InvokeBlock(input.AsSpan(0, n), output.AsSpan(0, n))) / n;
            double loop = Best(500, () => { for (int i = 0; i < n; i++) { output[i] = hand(input[i]); } }) / n;
            double tensor = Best(500, () => handBlock(input.AsSpan(0, n), output.AsSpan(0, n), scratch)) / n;
            Console.WriteLine($"block {n,4}: {block:F2} | {loop:F2} | {tensor:F2}");
        }

        var fast = f.Compile<T>(NumericCompileOptions.Fast, x);
        double fastScalar = Best(1000, () => { T s = T.Zero; for (int i = 0; i < 1000; i++) { s += fast.Invoke(input[i]); } _sink += double.CreateChecked(s); }) / 1000;
        double fastBlock = Best(500, () => fast.InvokeBlock(input, output)) / input.Length;
        Console.WriteLine($"Fast option: scalar {fastScalar:F2} | block 4096: {fastBlock:F2}");

        Latency("compiled", compiled.Invoke, input);
        Latency("handwritten", hand, input);
    }

    private static double Best(int runs, Action action)
    {
        for (int i = 0; i < 200; i++)
        {
            action();
        }

        System.Threading.Thread.Sleep(200);  // lets tiered compilation finish
        double best = double.MaxValue;
        for (int r = 0; r < runs; r++)
        {
            long start = Stopwatch.GetTimestamp();
            for (int i = 0; i < 10; i++)
            {
                action();
            }

            best = Math.Min(best, Stopwatch.GetElapsedTime(start).TotalNanoseconds / 10);
        }

        return best;
    }

    // Single timed calls; the figures include the cost of the two timestamps (same for both lines).
    private static void Latency<T>(string name, Func<T, T> f, T[] input)
        where T : unmanaged, IFloatingPointIeee754<T>
    {
        var times = new long[200_000];
        for (int i = 0; i < times.Length; i++)
        {
            var argument = input[i & 4095];
            long start = Stopwatch.GetTimestamp();
            var value = f(argument);
            times[i] = Stopwatch.GetTimestamp() - start;
            _sink += double.CreateChecked(value);
        }

        double sum = 0;
        foreach (var t in times)
        {
            sum += t;
        }

        Array.Sort(times);
        double ns = 1e9 / Stopwatch.Frequency;
        Console.WriteLine($"single call {name}: mean {sum / times.Length * ns:F0}, p50 {times[times.Length / 2] * ns:F0}, "
            + $"p99 {times[times.Length * 99 / 100] * ns:F0}, max {times[^1] * ns:F0} ns");
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static T Cubic<T>(T x)
        where T : IFloatingPointIeee754<T>
        => (T.CreateTruncating(2) * x * x * x) - (T.CreateTruncating(3) * x * x) + (x * T.CreateTruncating(0.5)) + T.One;

    private static void CubicBlock<T>(ReadOnlySpan<T> x, Span<T> y, Span<T> scratch)
        where T : unmanaged, IFloatingPointIeee754<T>
    {
        // ((2x - 3) x + 1/2) x + 1, the form one would write by hand
        TensorPrimitives.MultiplyAdd(x, T.CreateTruncating(2), Filled(scratch[..x.Length], T.CreateTruncating(-3)), y);
        TensorPrimitives.MultiplyAdd(y, x, Filled(scratch[..x.Length], T.CreateTruncating(0.5)), y);
        TensorPrimitives.MultiplyAdd(y, x, Filled(scratch[..x.Length], T.One), y);
    }

    private static ReadOnlySpan<T> Filled<T>(Span<T> values, T value)
    {
        values.Fill(value);
        return values;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static T Wave<T>(T x)
        where T : IFloatingPointIeee754<T>
        => T.Sin(T.CreateTruncating(3) * x) * T.Exp(-x * T.CreateTruncating(0.25)) * ((x * x) + T.One);

    private static void WaveBlock<T>(ReadOnlySpan<T> x, Span<T> y, Span<T> scratch)
        where T : unmanaged, IFloatingPointIeee754<T>
    {
        var a = scratch[..x.Length];
        TensorPrimitives.Multiply(x, T.CreateTruncating(3), y);
        TensorPrimitives.Sin(y, y);
        TensorPrimitives.Multiply(x, T.CreateTruncating(-0.25), a);
        TensorPrimitives.Exp(a, a);
        TensorPrimitives.Multiply(y, a, y);
        TensorPrimitives.Multiply(x, x, a);
        TensorPrimitives.Add(a, T.One, a);
        TensorPrimitives.Multiply(y, a, y);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static T SinCos<T>(T x)
        where T : IFloatingPointIeee754<T>
        => T.Sin(x) * T.Cos(x);

    private static void SinCosBlock<T>(ReadOnlySpan<T> x, Span<T> y, Span<T> scratch)
        where T : unmanaged, IFloatingPointIeee754<T>
    {
        var a = scratch[..x.Length];
        TensorPrimitives.Sin(x, y);
        TensorPrimitives.Cos(x, a);
        TensorPrimitives.Multiply(y, a, y);
    }
}
