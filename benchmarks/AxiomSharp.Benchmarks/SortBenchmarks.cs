using AxiomSharp.Algorithms;
using BenchmarkDotNet.Attributes;

namespace AxiomSharp.Benchmarks;

/// <summary>Sorting network against <c>Array.Sort</c> on random numbers; every call sorts a fresh copy.</summary>
[MemoryDiagnoser]
public class SortBenchmarks
{
    private int[] _ints = [], _intCopy = [];
    private double[] _doubles = [], _doubleCopy = [];

    [Params(100, 10_000, 1_000_000)]
    public int N;

    [GlobalSetup]
    public void Setup()
    {
        var random = new Random(1);
        _ints = [.. Enumerable.Range(0, N).Select(_ => random.Next(int.MinValue, int.MaxValue))];
        _doubles = [.. Enumerable.Range(0, N).Select(_ => random.NextDouble() - 0.5)];
        (_intCopy, _doubleCopy) = (new int[N], new double[N]);
    }

    [Benchmark] public void ArraySortInt() { _ints.CopyTo(_intCopy, 0); Array.Sort(_intCopy); }
    [Benchmark] public void NetworkSortInt() { _ints.CopyTo(_intCopy, 0); NetworkSort.Sort(_intCopy.AsSpan()); }
    [Benchmark] public void ArraySortDouble() { _doubles.CopyTo(_doubleCopy, 0); Array.Sort(_doubleCopy); }
    [Benchmark] public void NetworkSortDouble() { _doubles.CopyTo(_doubleCopy, 0); NetworkSort.Sort(_doubleCopy.AsSpan()); }
    [Benchmark] public void RadixInt() { _ints.CopyTo(_intCopy, 0); DistributionSort.Radix(_intCopy.AsSpan()); }
    [Benchmark] public void FractalInt() { _ints.CopyTo(_intCopy, 0); DistributionSort.Fractal(_intCopy.AsSpan()); }
    [Benchmark] public void DriftInt() { _ints.CopyTo(_intCopy, 0); SortAlgorithm.Drift.Sort(_intCopy); }
    [Benchmark] public void SampleInt() { _ints.CopyTo(_intCopy, 0); SortAlgorithm.Sample.Sort(_intCopy); }
    [Benchmark] public int[] ArgSortDouble() => NetworkSort.ArgSort<double>(_doubles);
    [Benchmark] public double[] Largest100() => NetworkSort.Largest<double>(_doubles, 100);
}
