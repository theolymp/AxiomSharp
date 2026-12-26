using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.LinearAlgebra;
using BenchmarkDotNet.Attributes;

namespace AxiomSharp.Benchmarks;

/// <summary>
/// Generic <c>Matrix&lt;Rational&gt;</c> / <c>Matrix&lt;double&gt;</c> against the Expression-based <see cref="Matrix"/>
/// (same entries): product and determinant of an n x n matrix with small integer entries.
/// </summary>
[MemoryDiagnoser]
public class MatrixBenchmarks
{
    private Matrix _expr = null!, _exprB = null!;
    private Matrix<Rational> _rat = null!, _ratB = null!;
    private Matrix<double> _dbl = null!, _dblB = null!;
    private Matrix<Integer> _int = null!;

    [Params(4, 8, 16)]
    public int N { get; set; }

    [GlobalSetup]
    public void Setup()
    {
        var random = new Random(7);
        var v = new int[N * N];
        var w = new int[N * N];
        for (int i = 0; i < v.Length; i++) { v[i] = random.Next(-9, 10); w[i] = random.Next(-9, 10); }
        for (int i = 0; i < N; i++) { v[i * N + i] += 25; } // diagonally dominant: non-singular
        _rat = Matrix<Rational>.Create(N, N, v.Select(x => new Rational(x)).ToArray());
        _ratB = Matrix<Rational>.Create(N, N, w.Select(x => new Rational(x)).ToArray());
        _dbl = Matrix<double>.Create(N, N, v.Select(x => (double)x).ToArray());
        _dblB = Matrix<double>.Create(N, N, w.Select(x => (double)x).ToArray());
        _int = Matrix<Integer>.Create(N, N, v.Select(x => (Integer)x).ToArray());
        _expr = _rat.ToSymbolic();
        _exprB = _ratB.ToSymbolic();
    }

    [Benchmark(Baseline = true)] public Matrix ExpressionMultiply() => _expr * _exprB;
    [Benchmark] public Matrix<Rational> RationalMultiply() => _rat * _ratB;
    [Benchmark] public Matrix<double> DoubleMultiply() => _dbl * _dblB;

    [Benchmark] public Expression? ExpressionDet() => N <= 8 ? _expr.Determinant : null; // 16x16 takes ~5 s (measured once: 5.15 s)
    [Benchmark] public Rational RationalDet() => _rat.Det;
    [Benchmark] public double DoubleDet() => _dbl.Det;
    [Benchmark] public Integer IntegerBareissDet() => _int.Det;
}

/// <summary>The exact product of <c>Matrix&lt;Rational&gt;</c> with large entries: integers, or fractions over one shared denominator.</summary>
[MemoryDiagnoser]
public class LargeEntryProductBenchmarks
{
    private Matrix<Rational> _a = null!, _b = null!;

    [Params(16, 64)]
    public int N { get; set; }

    [Params(100, 300)]
    public int Bits { get; set; }

    [Params(false, true)]
    public bool Fractions { get; set; }

    [GlobalSetup]
    public void Setup()
    {
        var random = new Random(3);
        System.Numerics.BigInteger Next()
        {
            var bytes = new byte[Bits / 8 + 1];
            random.NextBytes(bytes);
            var size = System.Numerics.BigInteger.One << Bits;
            return new System.Numerics.BigInteger(bytes, isUnsigned: true) % size | (size >> 1);
        }

        var denominator = Fractions ? Next() : System.Numerics.BigInteger.One;
        Rational Entry() => new(random.Next(2) == 0 ? Next() : -Next(), denominator);
        _a = Matrix<Rational>.FromFunction(N, N, (_, _) => Entry());
        _b = Matrix<Rational>.FromFunction(N, N, (_, _) => Entry());
    }

    [Benchmark] public Matrix<Rational> Multiply() => _a * _b;
}

/// <summary>Exact determinant, solve and inverse of <c>Matrix&lt;Rational&gt;</c> with large integer entries.</summary>
[MemoryDiagnoser]
public class LargeEntryEliminationBenchmarks
{
    private Matrix<Rational> _a = null!;

    [Params(16, 32, 64)]
    public int N { get; set; }

    [Params(100, 300)]
    public int Bits { get; set; }

    [GlobalSetup]
    public void Setup()
    {
        var random = new Random(3);
        Rational Entry()
        {
            var bytes = new byte[Bits / 8 + 1];
            random.NextBytes(bytes);
            var size = System.Numerics.BigInteger.One << Bits;
            var x = new System.Numerics.BigInteger(bytes, isUnsigned: true) % size | (size >> 1);
            return new Rational(random.Next(2) == 0 ? x : -x);
        }

        _a = Matrix<Rational>.FromFunction(N, N, (_, _) => Entry());
    }

    [Benchmark] public Rational Determinant() => _a.Det;
    [Benchmark] public Matrix<Rational> Inverse() => _a.Inverse();
}
