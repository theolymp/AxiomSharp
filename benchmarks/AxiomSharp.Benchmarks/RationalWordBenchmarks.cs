using AxiomSharp.Core.NumberSystems;
using AxiomSharp.LinearAlgebra;
using BenchmarkDotNet.Attributes;

namespace AxiomSharp.Benchmarks;

/// <summary>
/// <see cref="Rational"/> below and beyond the machine word: pairwise arithmetic, the accumulating sum, reading the
/// parts, and the integer path of the matrix product.
/// </summary>
[MemoryDiagnoser]
public class RationalWordBenchmarks
{
    private const int Length = 1024;
    private Rational[] _x = null!, _y = null!;
    private Matrix<Rational> _a = null!, _b = null!;

    /// <summary>Bits of numerator and denominator.</summary>
    [Params(10, 30, 62, 200)]
    public int Bits { get; set; }

    [GlobalSetup]
    public void Setup()
    {
        var random = new Random(7);
        System.Numerics.BigInteger Part()
        {
            var bytes = new byte[Bits / 8 + 2];
            random.NextBytes(bytes);
            return (new System.Numerics.BigInteger(bytes, isUnsigned: true) & ((System.Numerics.BigInteger.One << Bits) - 1)) + 1;
        }

        _x = Enumerable.Range(0, Length).Select(_ => new Rational(Part(), Part())).ToArray();
        _y = Enumerable.Range(0, Length).Select(_ => new Rational(-Part(), Part())).ToArray();
        _a = Matrix<Rational>.FromFunction(64, 64, (i, j) => new Rational(random.Next(-9, 10)));
        _b = Matrix<Rational>.FromFunction(64, 64, (i, j) => new Rational(random.Next(-9, 10)));
    }

    [Benchmark(OperationsPerInvoke = Length)]
    public Rational Add()
    {
        Rational last = default;
        for (int i = 0; i < Length; i++)
        {
            last = _x[i] + _y[i];
        }

        return last;
    }

    [Benchmark(OperationsPerInvoke = Length)]
    public Rational Multiply()
    {
        Rational last = default;
        for (int i = 0; i < Length; i++)
        {
            last = _x[i] * _y[i];
        }

        return last;
    }

    /// <summary>A running sum, which leaves the machine word after a few terms of large fractions.</summary>
    [Benchmark]
    public Rational SumOf32()
    {
        Rational sum = default;
        for (int i = 0; i < 32; i++)
        {
            sum += _x[i];
        }

        return sum;
    }

    [Benchmark(OperationsPerInvoke = Length)]
    public int ReadParts()
    {
        int signs = 0;
        foreach (var x in _x)
        {
            signs += x.Numerator.Sign + x.Denominator.Sign;
        }

        return signs;
    }

    [Benchmark]
    public Matrix<Rational> IntegerMatrixProduct64() => _a * _b;
}
