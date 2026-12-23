using System.Diagnostics;
using System.Reflection;
using BenchmarkDotNet.Attributes;

namespace AxiomSharp.Benchmarks;

/// <summary>
/// Quick comparison on a loaded machine: <c>dotnet run -c Release -f net10.0 -- quick Fourier Graph ...</c> runs every
/// [Benchmark] of the classes whose name contains one of the words and prints the minimum time of 25 runs
/// (robust against other processes) and the bytes allocated by one call.
/// </summary>
public static class QuickRunner
{
    public static void Run(string[] words)
    {
        foreach (var type in typeof(QuickRunner).Assembly.GetTypes().Where(t => t.GetMethods().Any(m => m.GetCustomAttribute<BenchmarkAttribute>() != null)))
        {
            if (!words.Any(w => type.Name.Contains(w, StringComparison.OrdinalIgnoreCase)))
            {
                continue;
            }

            var obj = Activator.CreateInstance(type)!;
            type.GetMethods().FirstOrDefault(m => m.GetCustomAttribute<GlobalSetupAttribute>() != null)?.Invoke(obj, null);
            foreach (var m in type.GetMethods().Where(m => m.GetCustomAttribute<BenchmarkAttribute>() != null))
            {
                for (int i = 0; i < 3; i++)
                {
                    m.Invoke(obj, null);
                }

                long a0 = GC.GetAllocatedBytesForCurrentThread();
                m.Invoke(obj, null);
                long alloc = GC.GetAllocatedBytesForCurrentThread() - a0;
                double best = double.MaxValue;
                for (int i = 0; i < 25; i++)
                {
                    long t = Stopwatch.GetTimestamp();
                    m.Invoke(obj, null);
                    best = Math.Min(best, Stopwatch.GetElapsedTime(t).TotalMilliseconds);
                }
                Console.WriteLine($"{type.Name}.{m.Name}: min {best:F3} ms, alloc {alloc / 1024.0:F1} KB");
            }
        }
    }
}
