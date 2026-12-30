using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using AxiomSharp.Core.Compilation;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.SignalProcessing;

namespace AxiomSharp.Benchmarks;

/// <summary>
/// Latency of compiled recursions: <c>dotnet run -c Release -f net10.0 -- latency</c>. Prints p50, p99 and the maximum of
/// single calls (one sample, one block of 64) and of the bare timer, whose cost each measured call contains.
/// </summary>
internal static class RecursionLatency
{
    private const int Calls = 1_000_000;
    private static double _sink;

    public static void Run()
    {
        Console.WriteLine($"{RuntimeInformation.FrameworkDescription}, {Environment.ProcessorCount} threads");
        var times = new long[Calls];
        Measure("timer alone", times, static () => { });
        Run(times, "one-pole", DigitalFilter.Of([new(1, 4)], [1, new(-3, 4)]).ToRecursion<double>());
        Run(times, "Chebyshev, order 8", ChebyshevI.Sections(8, 1, new Rational(1, 4)).ToRecursion<double>());
        GC.KeepAlive(_sink);
    }

    private static void Run(long[] times, string name, CompiledRecursion<double> program)
    {
        var one = program.Start();
        double x = 1;
        Measure($"{name}, one sample", times, () =>
        {
            _sink = one.Next(x);
            x = -x; // alternating input keeps the states away from zero
        });
        var block = program.Start();
        var input = new double[64];
        var output = new double[64];
        for (int i = 0; i < input.Length; i++)
        {
            input[i] = (i % 7) - 3;
        }

        Measure($"{name}, block of 64", times, () => block.Process(input, output));
    }

    private static void Measure(string name, long[] times, Action call)
    {
        for (int i = 0; i < Calls / 10; i++)
        {
            call(); // warm-up
        }

        GC.Collect();
        int collections = GC.CollectionCount(0);
        for (int i = 0; i < times.Length; i++)
        {
            long start = Stopwatch.GetTimestamp();
            call();
            times[i] = Stopwatch.GetTimestamp() - start;
        }

        collections = GC.CollectionCount(0) - collections;
        Array.Sort(times);
        double ns = 1e9 / Stopwatch.Frequency;
        Console.WriteLine($"{name,-34} p50 {times[times.Length / 2] * ns,7:F0} ns   p99 {times[times.Length * 99 / 100] * ns,7:F0} ns   "
            + $"max {times[^1] * ns / 1000,7:F1} us   collections {collections}");
    }
}
