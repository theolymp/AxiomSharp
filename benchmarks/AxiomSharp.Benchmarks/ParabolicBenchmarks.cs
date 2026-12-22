using AxiomSharp.Calculus;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.NumericalAnalysis;
using BenchmarkDotNet.Attributes;
using static AxiomSharp.Core.Expressions.Expression;

namespace AxiomSharp.Benchmarks;

/// <summary>Method-of-lines heat equation with variable coefficients: the θ-scheme runs one tridiagonal solve per step.</summary>
[MemoryDiagnoser]
public class ParabolicBenchmarks
{
    private static readonly VariableExpression X = Variable("x"), T = Variable("t");

    [Benchmark]
    public static object Linear() => ParabolicEquations.Solve(X, T, 0, 1, 1, Sin(Pi * X) + X,
        EndCondition.Dirichlet(0), EndCondition.Dirichlet(Exp(-T)), a: 1 + X, b: X, c: -1, cells: 400, steps: 200);
}
