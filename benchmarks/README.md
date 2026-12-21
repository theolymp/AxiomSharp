# AxiomSharp Performance Benchmarks

This directory contains comprehensive performance benchmarks for the AxiomSharp mathematical framework using BenchmarkDotNet.

## Overview

The benchmark suite evaluates performance across five key areas:

### 1. 📊 Expression Benchmarks (`ExpressionBenchmarks`)
**Core mathematical expression processing performance**

- **Simple Operations**: Basic arithmetic operations (+, -, *, /)
- **Complex Expressions**: Multi-level nested mathematical expressions
- **Polynomial Operations**: Expansion and manipulation of polynomial expressions
- **Expression Simplification**: Algebraic rule application and optimization
- **Expression Evaluation**: Numerical evaluation with variable substitution

### 2. ⚡ Optimization Benchmarks (`OptimizationBenchmarks`)
**Advanced performance optimization features**

- **Caching Performance**: Expression caching vs. non-cached operations
- **Parallel Processing**: Multi-threaded expression evaluation and simplification
- **Common Subexpression Elimination**: Optimization of repeated subexpressions
- **Constant Propagation**: Compile-time constant optimization
- **Power & Exponential Optimization**: Advanced algebraic optimizations
- **Comprehensive Optimization**: Full optimization pipeline performance

### 3. 📚 Set Operations Benchmarks (`SetOperationsBenchmarks`)
**Set theory operations and finite set manipulations**

- **Small Set Operations**: Union, intersection, difference on small sets (5 elements)
- **Large Set Operations**: Operations on sets with 1000+ elements
- **Set Membership**: Efficient membership testing
- **Set Construction**: Performance of set creation and initialization

### 4. 🔢 Number System Benchmarks (`NumberSystemBenchmarks`)
**Number system arithmetic performance**

- **Rational Number Operations**: Addition, multiplication, simplification
- **Complex Number Operations**: Complex arithmetic and magnitude calculations
- **Number System Conversions**: Performance of type conversions and operations

### 5. 🧠 Logic Operations Benchmarks (`LogicOperationsBenchmarks`)
**Boolean logic and propositional calculus**

- **Basic Logic Operations**: AND, OR, NOT operations
- **Complex Logic Formulas**: Multi-variable boolean expressions
- **Formula Evaluation**: Boolean expression evaluation with variable contexts
- **Logic Simplification**: Boolean algebra simplification rules

## Running Benchmarks

### Prerequisites
- .NET 8.0 SDK or later
- AxiomSharp framework built from source
- Sufficient system resources for accurate measurements

### Quick Start
```bash
# Navigate to benchmarks directory
cd benchmarks/AxiomSharp.Benchmarks

# Build the benchmark project
dotnet build --configuration Release

# Run all benchmarks
dotnet run --configuration Release
```

### Running Specific Benchmark Categories
```bash
# Run only expression benchmarks
dotnet run --configuration Release --filter "*ExpressionBenchmarks*"

# Run only optimization benchmarks  
dotnet run --configuration Release --filter "*OptimizationBenchmarks*"

# Run multiple specific categories
dotnet run --configuration Release --filter "*ExpressionBenchmarks*|*OptimizationBenchmarks*"
```

### Advanced Options
```bash
# Export results to multiple formats
dotnet run --configuration Release --exporters json,html,csv

# Run with memory profiling
dotnet run --configuration Release --profiler ETW

# Run with custom job configuration
dotnet run --configuration Release --job dry --job short
```

## Understanding Results

### Key Metrics

1. **Mean**: Average execution time per operation
2. **Error**: Standard error of the mean
3. **StdDev**: Standard deviation of measurements
4. **Median**: Middle value of all measurements
5. **Allocated**: Memory allocated during the operation

### Performance Categories

- **< 1 μs**: Excellent performance for simple operations
- **1-10 μs**: Good performance for moderate complexity
- **10-100 μs**: Acceptable for complex operations
- **> 100 μs**: May require optimization for high-frequency use

### Optimization Impact

The benchmarks compare:
- **Baseline operations** vs. **optimized operations**
- **Cached** vs. **non-cached** performance
- **Sequential** vs. **parallel** processing
- **Before** vs. **after** various optimization techniques

## Benchmark Results Analysis

### Expected Performance Characteristics

#### Expression Operations
- Simple arithmetic: < 1 μs
- Complex nested expressions: 1-10 μs  
- Polynomial expansion: 10-50 μs
- Full simplification: 5-100 μs (depending on complexity)

#### Optimization Features
- Cache hits: 50-90% faster than non-cached
- Parallel processing: 2-4x speedup on multi-core systems
- Common subexpression elimination: 10-40% improvement
- Comprehensive optimization: 20-60% overall improvement

#### Set Operations
- Small set operations: < 1 μs
- Large set operations: 1-50 μs
- Set membership: < 1 μs (with optimized data structures)

#### Number Systems
- Rational arithmetic: 1-5 μs
- Complex arithmetic: 2-8 μs
- Number simplification: 1-10 μs

#### Logic Operations
- Simple boolean operations: < 1 μs
- Complex formula evaluation: 1-20 μs
- Logic simplification: 5-50 μs

## Performance Tuning

### Based on Benchmark Results

1. **Enable Caching** for repeated operations (check cache hit ratio)
2. **Use Parallel Processing** for batch operations with 100+ expressions
3. **Apply Comprehensive Optimization** for complex expressions used multiple times
4. **Choose Appropriate Data Structures** based on set size benchmarks

### Configuration Recommendations

```csharp
// Enable optimization features based on benchmark results
ExpressionCache.CachingEnabled = true; // If cache hit ratio > 50%

// Use parallel processing for large batches
if (expressions.Count > 100)
    ParallelExpressionProcessor.ProcessBatch(expressions, processor);

// Apply comprehensive optimization for complex expressions
if (ParallelExpressionProcessor.EstimateComplexity(expression) > 100)
    ExpressionOptimizer.OptimizeComprehensively(expression);
```

## Continuous Performance Monitoring

### Integration with CI/CD

```yaml
# Example GitHub Actions workflow
- name: Run Performance Benchmarks
  run: |
    cd benchmarks/AxiomSharp.Benchmarks
    dotnet run -c Release --exporters json
    
- name: Compare with Baseline
  run: |
    # Compare current results with baseline
    # Fail build if performance regression > 10%
```

### Performance Regression Detection

Monitor key metrics:
- **Mean execution time increases** > 10%
- **Memory allocation increases** > 15%
- **Cache hit ratio decreases** > 5%
- **Parallel efficiency drops** below expected thresholds

## Troubleshooting

### Common Issues

1. **Inconsistent Results**: Ensure system is not under load during benchmarking
2. **Memory Issues**: Increase available memory for large-scale benchmarks
3. **Build Configuration**: Always use Release configuration for accurate results
4. **Anti-virus Interference**: Exclude benchmark directory from real-time scanning

### System Requirements

- **Minimum**: 4 GB RAM, 2 CPU cores
- **Recommended**: 8 GB RAM, 4+ CPU cores
- **For Large-Scale Tests**: 16 GB RAM, 8+ CPU cores

## Contributing

When adding new benchmarks:

1. **Follow Naming Convention**: `[Category]Benchmarks.cs`
2. **Include Memory Diagnoser**: `[MemoryDiagnoser]`
3. **Use Appropriate Job Configuration**: `[SimpleJob(...)]`
4. **Add Baseline Comparison**: Mark one method with `[Benchmark(Baseline = true)]`
5. **Include Setup/Cleanup**: Use `[GlobalSetup]`, `[IterationCleanup]` as needed
6. **Update Documentation**: Add benchmark description to this README

## License

These benchmarks are provided under the same license as the AxiomSharp framework (Business Source License 1.1, see `LICENSE`).