using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.Solving;
using BenchmarkDotNet.Attributes;

namespace AxiomSharp.Benchmarks;

/// <summary>Unified solver with and without worked steps (<see cref="SolverOptions.RecordSteps"/>).</summary>
[MemoryDiagnoser]
public class SolverBenchmarks
{
    private static readonly VariableExpression X = Expression.Variable("x");
    private static readonly VariableExpression Y = Expression.Variable("y");
    private static readonly SolverOptions NoSteps = new() { RecordSteps = false };

    [Benchmark(Baseline = true)]
    public ProblemSolution Quadratic_WithSteps() => new Problem().Equation(X * X - 5 * X + 6).Find(VariableList.Of(X)).Solve();

    [Benchmark]
    public ProblemSolution Quadratic_WithoutSteps() => new Problem().Equation(X * X - 5 * X + 6).Find(VariableList.Of(X)).Solve(NoSteps);

    [Benchmark]
    public ProblemSolution Cubic_WithSteps() => new Problem().Equation(X * X * X - 6 * X * X + 11 * X - 6).Find(VariableList.Of(X)).Solve();

    [Benchmark]
    public ProblemSolution Cubic_WithoutSteps() => new Problem().Equation(X * X * X - 6 * X * X + 11 * X - 6).Find(VariableList.Of(X)).Solve(NoSteps);

    [Benchmark]
    public ProblemSolution Sum_product_WithSteps() => new Problem().Equation(X + Y - 10).Equation(X * Y - 21).Find(VariableList.Of(X, Y)).Solve();

    [Benchmark]
    public ProblemSolution Sum_product_WithoutSteps() => new Problem().Equation(X + Y - 10).Equation(X * Y - 21).Find(VariableList.Of(X, Y)).Solve(NoSteps);
}
