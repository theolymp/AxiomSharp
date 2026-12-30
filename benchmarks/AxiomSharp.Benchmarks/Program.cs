using System.Numerics;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.NumberTheory;
using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Running;

namespace AxiomSharp.Benchmarks;

/// <summary>
/// Entry point. Usage:
///   dotnet run -c Release -f net10.0 -- --filter '*Rational*' --runtimes net10.0 net11.0 --memory --disasm
/// BenchmarkDotNet 0.16 (preview) knows net11.0: --runtimes runs each benchmark out of process on both runtimes
/// side by side; --disasm exports the JIT assembly to BenchmarkDotNet.Artifacts/results/*-asm.md.
/// </summary>
public static class Program
{
    public static void Main(string[] args)
    {
        if (args.Length > 0 && args[0] == "latency")
        {
            RecursionLatency.Run();
            return;
        }

        if (args.Length > 0 && args[0] == "compiled")
        {
            CompiledBenchmarks.Run();
            return;
        }

        if (args.Length > 0 && args[0] == "quick")
        {
            QuickRunner.Run(args[1..]);
        }
        else
        {
            BenchmarkSwitcher.FromAssembly(typeof(Program).Assembly).Run(args);
        }
    }
}

/// <summary>
/// Exact rational arithmetic. Covers the three magnitude regimes of the
/// Rational fast paths: word-sized (Int128 path), medium (≤ 62 bit) and huge (BigInteger path).
/// </summary>
[MemoryDiagnoser]
public class RationalBenchmarks
{
    private Rational[] _values = [];

    [Params("small", "medium", "huge")]
    public string Range { get; set; } = "small";

    [GlobalSetup]
    public void Setup()
    {
        var random = new Random(42);
        _values = new Rational[1024];
        for (int i = 0; i < _values.Length; i++)
        {
            (BigInteger p, BigInteger q) = Range switch
            {
                "small" => ((BigInteger)random.Next(-1000, 1000), (BigInteger)random.Next(1, 1000)),
                "medium" => ((BigInteger)random.NextInt64(-(1L << 40), 1L << 40), (BigInteger)random.NextInt64(1, 1L << 40)),
                _ => (BigInteger.Pow(random.NextInt64(1, long.MaxValue), 3) * (random.Next(2) * 2 - 1),
                      BigInteger.Pow(random.NextInt64(1, long.MaxValue), 3)),
            };
            _values[i] = new Rational(p, q);
        }
    }

    /// <summary>Σ xᵢ² over 1024 values – the accumulation pattern of exact statistics/numerics.</summary>
    [Benchmark]
    public Rational SumOfSquares()
    {
        var sum = Rational.Zero;
        foreach (var x in _values.AsSpan(0, Range == "huge" ? 128 : 1024))
        {
            sum += x * x;
        }

        return sum;
    }

    [Benchmark]
    public int PairwiseOps()
    {
        int h = 0;
        var v = _values;
        for (int i = 1; i < v.Length; i++)
        {
            var a = v[i - 1];
            var b = v[i];
            h += (a + b).Numerator.Sign + (a * b).Numerator.Sign + (a / b).Numerator.Sign + (a < b ? 1 : 0);
        }
        return h;
    }

    [Benchmark]
    public Rational[] Sort()
    {
        var copy = (Rational[])_values.Clone();
        Array.Sort(copy);
        return copy;
    }

    [Benchmark]
    public double ToDouble()
    {
        double s = 0;
        foreach (var x in _values)
        {
            s += x.ToDouble();
        }

        return s;
    }

    /// <summary>Generic math over INumber&lt;Rational&gt;.</summary>
    [Benchmark]
    public Rational GenericSum() => Sum<Rational>(_values);

    private static T Sum<T>(ReadOnlySpan<T> values) where T : INumber<T>
    {
        var s = T.Zero;
        foreach (var x in values)
        {
            s += x;
        }

        return s;
    }
}

/// <summary>Symbolic expression construction and evaluation.</summary>
[MemoryDiagnoser]
public class ExpressionBenchmarks
{
    private Expression _polynomial = null!;
    private readonly Dictionary<string, Rational> _variables = new() { ["x"] = new Rational(3, 7) };

    [GlobalSetup]
    public void Setup()
    {
        var x = Expression.Variable("x");
        // Horner-unfriendly polynomial of degree 8 with rational coefficients
        Expression p = Expression.Constant(new Rational(1, 9));
        for (int k = 1; k <= 8; k++)
        {
            p = p + Expression.Constant(new Rational(k, k + 1)) * Expression.Pow(x, Expression.Constant(new Rational(k)));
        }

        _polynomial = p;
    }

    [Benchmark]
    public Rational EvaluatePolynomial() => _polynomial.Evaluate(_variables);

    [Benchmark]
    public Expression SimplifyPolynomial() => _polynomial.Simplify();
}

/// <summary>Number theory: primality, sieves, modular exponentiation.</summary>
[MemoryDiagnoser]
public class NumberTheoryBenchmarks
{
    private long[] _candidates = [];

    [GlobalSetup]
    public void Setup()
    {
        var random = new Random(7);
        _candidates = new long[1000];
        for (int i = 0; i < _candidates.Length; i++)
        {
            _candidates[i] = random.NextInt64(1L << 40, 1L << 62) | 1;
        }
    }

    [Benchmark]
    public int Sieve1M() => PrimeNumbers.SieveOfEratosthenes(1_000_000).Count;

    [Benchmark]
    public long PrimePi1M() => PrimeNumbers.PrimePi(1_000_000);

    [Benchmark]
    public int IsPrimeLarge()
    {
        int count = 0;
        foreach (var n in _candidates)
        {
            if (PrimeNumbers.IsPrime(n))
            {
                count++;
            }
        }

        return count;
    }

    [Benchmark]
    public long ModPowLargeModulus()
    {
        long acc = 0;
        foreach (var n in _candidates)
        {
            acc ^= ModularArithmetic.ModPow(3, n - 1, n);
        }

        return acc;
    }
}

/// <summary>
/// The rational family on the same data (small values, |p|,q &lt; 1000): the BigInteger-backed <see cref="Rational"/>
/// (Int128 fast path) against <c>Rational&lt;long&gt;</c>, <c>Rational&lt;Integer&gt;</c> and <c>Rational&lt;BigInteger&gt;</c>.
/// Each benchmark does add, multiply and compare over 1024 values.
/// </summary>
[MemoryDiagnoser, GroupBenchmarksBy(BenchmarkDotNet.Configs.BenchmarkLogicalGroupRule.ByCategory), CategoriesColumn]
public class GenericRationalBenchmarks
{
    private Rational[] _r = [];
    private Rational<long>[] _l = [];
    private Rational<Integer>[] _i = [];
    private Rational<BigInteger>[] _b = [];

    [GlobalSetup]
    public void Setup()
    {
        var random = new Random(42);
        _r = new Rational[1024]; _l = new Rational<long>[1024]; _i = new Rational<Integer>[1024]; _b = new Rational<BigInteger>[1024];
        for (int k = 0; k < 1024; k++)
        {
            long p = random.Next(-1000, 1000), q = random.Next(1, 1000);
            _r[k] = new Rational(p, q); _l[k] = new Rational<long>(p, q); _i[k] = new Rational<Integer>(p, q); _b[k] = new Rational<BigInteger>(p, q);
        }
    }

    [Benchmark(Baseline = true), BenchmarkCategory("Add")]
    public int RationalAdd()
    {
        int h = 0; var v = _r;
        for (int k = 1; k < v.Length; k++) { var a = v[k - 1]; var b = v[k]; h += (a + b).Numerator.Sign; }
        return h;
    }

    [Benchmark(Baseline = true), BenchmarkCategory("Mul")]
    public int RationalMul()
    {
        int h = 0; var v = _r;
        for (int k = 1; k < v.Length; k++) { var a = v[k - 1]; var b = v[k]; h += (a * b).Numerator.Sign; }
        return h;
    }

    [Benchmark(Baseline = true), BenchmarkCategory("Cmp")]
    public int RationalCmp()
    {
        int h = 0; var v = _r;
        for (int k = 1; k < v.Length; k++) { var a = v[k - 1]; var b = v[k]; h += (a < b ? 1 : 0); }
        return h;
    }

    [Benchmark(), BenchmarkCategory("Add")]
    public int RationalLongAdd()
    {
        int h = 0; var v = _l;
        for (int k = 1; k < v.Length; k++) { var a = v[k - 1]; var b = v[k]; h += (a + b).Sign; }
        return h;
    }

    [Benchmark(), BenchmarkCategory("Mul")]
    public int RationalLongMul()
    {
        int h = 0; var v = _l;
        for (int k = 1; k < v.Length; k++) { var a = v[k - 1]; var b = v[k]; h += (a * b).Sign; }
        return h;
    }

    [Benchmark(), BenchmarkCategory("Cmp")]
    public int RationalLongCmp()
    {
        int h = 0; var v = _l;
        for (int k = 1; k < v.Length; k++) { var a = v[k - 1]; var b = v[k]; h += (a < b ? 1 : 0); }
        return h;
    }

    [Benchmark(), BenchmarkCategory("Add")]
    public int RationalIntegerAdd()
    {
        int h = 0; var v = _i;
        for (int k = 1; k < v.Length; k++) { var a = v[k - 1]; var b = v[k]; h += (a + b).Sign; }
        return h;
    }

    [Benchmark(), BenchmarkCategory("Mul")]
    public int RationalIntegerMul()
    {
        int h = 0; var v = _i;
        for (int k = 1; k < v.Length; k++) { var a = v[k - 1]; var b = v[k]; h += (a * b).Sign; }
        return h;
    }

    [Benchmark(), BenchmarkCategory("Cmp")]
    public int RationalIntegerCmp()
    {
        int h = 0; var v = _i;
        for (int k = 1; k < v.Length; k++) { var a = v[k - 1]; var b = v[k]; h += (a < b ? 1 : 0); }
        return h;
    }

    [Benchmark(), BenchmarkCategory("Add")]
    public int RationalBigIntegerAdd()
    {
        int h = 0; var v = _b;
        for (int k = 1; k < v.Length; k++) { var a = v[k - 1]; var b = v[k]; h += (a + b).Sign; }
        return h;
    }

    [Benchmark(), BenchmarkCategory("Mul")]
    public int RationalBigIntegerMul()
    {
        int h = 0; var v = _b;
        for (int k = 1; k < v.Length; k++) { var a = v[k - 1]; var b = v[k]; h += (a * b).Sign; }
        return h;
    }

    [Benchmark(), BenchmarkCategory("Cmp")]
    public int RationalBigIntegerCmp()
    {
        int h = 0; var v = _b;
        for (int k = 1; k < v.Length; k++) { var a = v[k - 1]; var b = v[k]; h += (a < b ? 1 : 0); }
        return h;
    }
}

/// <summary>Integer against BigInteger and long for small values (the representation switch must be free).</summary>
[MemoryDiagnoser]
public class IntegerBenchmarks
{
    private long[] _l = [];
    private Integer[] _i = [];
    private BigInteger[] _b = [];

    [GlobalSetup]
    public void Setup()
    {
        var random = new Random(7);
        _l = new long[1024]; _i = new Integer[1024]; _b = new BigInteger[1024];
        for (int k = 0; k < 1024; k++) { _l[k] = random.NextInt64(1, 1L << 30); _i[k] = _l[k]; _b[k] = _l[k]; }
    }

    [Benchmark(Baseline = true)]
    public BigInteger BigIntegerMulAddGcd()
    {
        BigInteger s = 0;
        for (int k = 1; k < _b.Length; k++)
        {
            s += _b[k - 1] * _b[k] + BigInteger.GreatestCommonDivisor(_b[k - 1], _b[k]);
        }

        return s;
    }

    [Benchmark]
    public Integer IntegerMulAddGcd()
    {
        Integer s = Integer.Zero;
        for (int k = 1; k < _i.Length; k++)
        {
            s += _i[k - 1] * _i[k] + Integer.Gcd(_i[k - 1], _i[k]);
        }

        return s;
    }

    [Benchmark]
    public long LongMulAddGcd()
    {
        long s = 0;
        for (int k = 1; k < _l.Length; k++)
        {
            s += _l[k - 1] * _l[k] + IntegerMath.Gcd(_l[k - 1], _l[k]);
        }

        return s;
    }

    [Benchmark, BenchmarkCategory("Add")]
    public BigInteger BigIntegerAdd() { BigInteger s = 0; for (int k = 1; k < _b.Length; k++) { s += _b[k - 1] + _b[k]; } return s; }

    [Benchmark, BenchmarkCategory("Add")]
    public Integer IntegerAdd() { Integer s = Integer.Zero; for (int k = 1; k < _i.Length; k++) { s += _i[k - 1] + _i[k]; } return s; }

    [Benchmark, BenchmarkCategory("Mul")]
    public BigInteger BigIntegerMul() { BigInteger s = 0; for (int k = 1; k < _b.Length; k++) { s += _b[k - 1] * _b[k]; } return s; }

    [Benchmark, BenchmarkCategory("Mul")]
    public Integer IntegerMul() { Integer s = Integer.Zero; for (int k = 1; k < _i.Length; k++) { s += _i[k - 1] * _i[k]; } return s; }

    [Benchmark]
    public Integer SumIntegerSpan() => IntegerMath.Sum<Integer>(_i);

    [Benchmark]
    public long SumLongSpan() => IntegerMath.Sum<long>(_l);
}
