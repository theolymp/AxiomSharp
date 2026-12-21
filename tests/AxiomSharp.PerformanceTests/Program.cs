using AxiomSharp.PerformanceTests.Benchmarks;
using BenchmarkDotNet.Running;

namespace AxiomSharp.PerformanceTests;

/// <summary>
/// Entry point for AxiomSharp performance benchmarks
/// Run with: dotnet run -c Release
/// </summary>
public class Program
{
    public static void Main(string[] args)
    {
        Console.WriteLine("AxiomSharp Performance Benchmarks");
        Console.WriteLine("==================================");

        if (args.Length > 0 && args[0] == "--all")
        {
            RunAllBenchmarks();
        }
        else if (args.Length > 0)
        {
            RunSpecificBenchmark(args[0]);
        }
        else
        {
            ShowHelp();
            RunDefaultBenchmarks();
        }
    }

    private static void RunAllBenchmarks()
    {
        Console.WriteLine("Running all benchmarks...\n");

        BenchmarkRunner.Run<ExpressionBenchmarks>();
        BenchmarkRunner.Run<SimplificationBenchmarks>();
        BenchmarkRunner.Run<SetOperationBenchmarks>();
        BenchmarkRunner.Run<LogicBenchmarks>();
        BenchmarkRunner.Run<MemoryBenchmarks>();
    }

    private static void RunSpecificBenchmark(string benchmarkName)
    {
        Console.WriteLine($"Running {benchmarkName} benchmark...\n");

        switch (benchmarkName.ToLowerInvariant())
        {
            case "expression":
                BenchmarkRunner.Run<ExpressionBenchmarks>();
                break;
            case "simplification":
                BenchmarkRunner.Run<SimplificationBenchmarks>();
                break;
            case "sets":
                BenchmarkRunner.Run<SetOperationBenchmarks>();
                break;
            case "logic":
                BenchmarkRunner.Run<LogicBenchmarks>();
                break;
            case "memory":
                BenchmarkRunner.Run<MemoryBenchmarks>();
                break;
            default:
                Console.WriteLine($"Unknown benchmark: {benchmarkName}");
                ShowHelp();
                break;
        }
    }

    private static void RunDefaultBenchmarks()
    {
        Console.WriteLine("Running core benchmarks...\n");

        BenchmarkRunner.Run<ExpressionBenchmarks>();
        BenchmarkRunner.Run<SimplificationBenchmarks>();
        BenchmarkRunner.Run<SetOperationBenchmarks>();
    }

    private static void ShowHelp()
    {
        Console.WriteLine("Usage:");
        Console.WriteLine("  dotnet run -c Release                  # Run core benchmarks");
        Console.WriteLine("  dotnet run -c Release --all            # Run all benchmarks");
        Console.WriteLine("  dotnet run -c Release <benchmark>      # Run specific benchmark");
        Console.WriteLine();
        Console.WriteLine("Available benchmarks:");
        Console.WriteLine("  expression    - Basic expression operations");
        Console.WriteLine("  simplification- Expression simplification");
        Console.WriteLine("  sets          - Set theory operations");
        Console.WriteLine("  logic         - Boolean logic operations");
        Console.WriteLine("  memory        - Memory usage benchmarks");
        Console.WriteLine();
    }
}
