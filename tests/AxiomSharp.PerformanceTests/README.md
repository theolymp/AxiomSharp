# AxiomSharp Performance Benchmarks

This project contains comprehensive performance benchmarks for the AxiomSharp mathematical framework using BenchmarkDotNet.

## Quick Start

### Run All Benchmarks
```bash
cd tests/AxiomSharp.PerformanceTests
dotnet run -c Release --all
```

### Run Core Benchmarks (Default)
```bash
dotnet run -c Release
```

### Run Specific Benchmark
```bash
dotnet run -c Release expression      # Basic expression operations
dotnet run -c Release simplification # Expression simplification
dotnet run -c Release sets           # Set theory operations
dotnet run -c Release logic          # Boolean logic operations
dotnet run -c Release calculus       # Calculus operations
dotnet run -c Release linear         # Linear algebra operations
dotnet run -c Release memory         # Memory usage benchmarks
```

## Benchmark Categories

### 🧮 ExpressionBenchmarks
Tests fundamental expression operations:
- **Creation**: Building simple and complex expressions
- **Evaluation**: Computing expression values with variable substitution
- **Manipulation**: ToString, Equals, GetHashCode, GetVariables
- **Arithmetic**: Addition, multiplication, power operations
- **Functions**: Trigonometric and algebraic operations

**Key Metrics**: Expression creation speed, evaluation performance, memory allocation patterns

### ⚡ SimplificationBenchmarks
Tests expression simplification engine:
- **Identity Laws**: x + 0, x * 1 simplifications
- **Algebraic**: Polynomial expansion and factoring
- **Trigonometric**: sin²(x) + cos²(x) = 1
- **Rational**: (x² - 1)/(x - 1) = x + 1
- **Complex**: Multi-step simplification chains

**Key Metrics**: Simplification speed, rule application efficiency, iterative performance

### 🔢 SetOperationBenchmarks
Tests set theory operations and pattern matching:
- **Basic Operations**: Union, intersection, difference, complement
- **Advanced**: Power sets, Cartesian products
- **Simplification**: Set expression normalization
- **Pattern Matching**: Rule detection and application
- **Laws**: Identity, domination, De Morgan's laws

**Key Metrics**: Set operation speed, pattern matching performance, normalization efficiency

### 🧠 LogicBenchmarks
Tests boolean logic and propositional calculus:
- **Basic Operations**: AND, OR, NOT, XOR, IMPLIES, IFF
- **Evaluation**: Truth table generation, satisfiability checking
- **Analysis**: Tautology/contradiction detection, equivalence checking
- **Normal Forms**: Disjunctive Normal Form (DNF) conversion
- **Complex**: Nested implications, De Morgan's laws

**Key Metrics**: Logic evaluation speed, truth table generation, satisfiability performance

### 📊 CalculusBenchmarks
Tests calculus operations:
- **Differentiation**: Basic rules, chain rule, product rule, quotient rule
- **Integration**: Basic integrals, by parts, substitution
- **Multi-variable**: Partial derivatives, gradients
- **Higher Order**: Second derivatives, nth derivatives
- **Special Cases**: Trigonometric, exponential, rational functions

**Key Metrics**: Derivative computation speed, integration performance, symbolic manipulation

### 📈 LinearAlgebraBenchmarks
Tests linear algebra operations:
- **Vector Operations**: Addition, dot product, cross product, normalization
- **Matrix Operations**: Multiplication, transpose, determinant, inverse
- **Large Scale**: Performance with 100+ dimension vectors/matrices
- **Creation**: Vector/matrix construction patterns
- **Properties**: Trace, rank, eigenvalue computation

**Key Metrics**: Matrix multiplication speed, vector operation performance, large-scale efficiency

### 💾 MemoryBenchmarks
Tests memory usage and allocation patterns:
- **Object Creation**: Mass creation of expressions, sets, logic statements
- **Memory Patterns**: Deep nesting, complex structures
- **Collections**: Dictionary operations, list manipulations
- **String Operations**: ToString performance, formatting
- **Equality**: Hash code generation, equality checking

**Key Metrics**: Memory allocation, garbage collection pressure, object creation overhead

## Understanding Results

### Key Metrics
- **Mean**: Average execution time
- **Error**: Standard error of measurements
- **StdDev**: Standard deviation
- **Median**: 50th percentile execution time
- **Allocated**: Memory allocated per operation

### Performance Goals
- **Expression Operations**: < 1μs for basic operations
- **Simplification**: < 100μs for complex expressions
- **Set Operations**: < 10μs for basic operations
- **Logic Evaluation**: < 50μs for complex formulas
- **Memory**: Minimal allocation for hot paths

## Optimization Guidelines

### Hot Paths
Focus optimization on:
1. Basic arithmetic operations (ExpressionBenchmarks)
2. Expression simplification (SimplificationBenchmarks)
3. Set union/intersection (SetOperationBenchmarks)
4. Boolean evaluation (LogicBenchmarks)

### Memory Optimization
- Minimize allocations in expression evaluation
- Use object pooling for frequently created objects
- Optimize string generation and formatting
- Cache computed results where appropriate

### Algorithmic Improvements
- Pattern matching optimization in simplification
- Efficient set representation and operations
- Fast boolean satisfiability algorithms
- Symbolic computation optimizations

## Running Custom Benchmarks

Add new benchmark methods to existing classes or create new benchmark classes:

```csharp
[Benchmark]
public YourReturnType YourBenchmarkMethod()
{
    // Your code here
    return result;
}
```

## Continuous Performance Monitoring

Results should be tracked over time to detect performance regressions:
- Baseline performance on CI/CD systems
- Performance alerts for significant degradations
- Regular performance reviews with optimization cycles

## Hardware Considerations

Benchmark results vary significantly based on:
- **CPU**: Clock speed, architecture, cache sizes
- **Memory**: DDR speed, latency, bandwidth
- **Platform**: .NET runtime version, OS scheduler

Always run benchmarks on representative hardware for your target deployment environment.