using System.Numerics;
using AxiomSharp.SignalProcessing;
using BenchmarkDotNet.Attributes;

namespace AxiomSharp.Benchmarks;

[MemoryDiagnoser]
[SimpleJob(warmupCount: 2, iterationCount: 8)]
public class FourierBenchmarks
{
    private Complex[] _fft = [];
    private Complex[] _dft = [];

    [GlobalSetup]
    public void Setup()
    {
        var r = new Random(1);
        _fft = Enumerable.Range(0, 1 << 14).Select(_ => new Complex(r.NextDouble(), r.NextDouble())).ToArray();
        _dft = _fft.Take(512).ToArray();
    }

    [Benchmark] public Complex[] Fft16384() => Fft.Transform(_fft);
    [Benchmark] public Complex[] Dft512() => Dft.Transform(_dft);
}
