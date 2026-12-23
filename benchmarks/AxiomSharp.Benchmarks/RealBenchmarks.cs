using AxiomSharp.Core.NumberSystems;
using BenchmarkDotNet.Attributes;

namespace AxiomSharp.Benchmarks;

/// <summary>
/// <see cref="Real"/> against <see cref="Rational"/> and <see cref="double"/> for add, multiply and compare on the same
/// 1024 values. "Real exact" holds rationals (the fast path), "Real surd" holds $a + b\sqrt{d}$ (exact algebra), "Real lazy"
/// holds products of $\pi$, $e$ and $\sin$ values (enclosure arithmetic; a fresh instance per iteration, so the cost includes the enclosure).
/// </summary>
[MemoryDiagnoser, GroupBenchmarksBy(BenchmarkDotNet.Configs.BenchmarkLogicalGroupRule.ByCategory), CategoriesColumn]
public class RealBenchmarks
{
    private double[] _d = [];
    private Rational[] _q = [];
    private Real[] _exact = [];
    private Real[] _surd = [];
    private Real[] _lazy = [];

    [GlobalSetup]
    public void Setup()
    {
        var random = new Random(42);
        _d = new double[1024]; _q = new Rational[1024]; _exact = new Real[1024]; _surd = new Real[1024]; _lazy = new Real[1024];
        for (int k = 0; k < 1024; k++)
        {
            int p = random.Next(-1000, 1000), q = random.Next(1, 1000);
            _q[k] = new Rational(p, q);
            _d[k] = (double)p / q;
            _exact[k] = _q[k];
            _surd[k] = _q[k] + Real.Sqrt(random.Next(2, 7)) * new Rational(random.Next(1, 9), 7);
            _lazy[k] = _q[k] * Real.Pi + Real.Sin(random.Next(1, 9));
        }
    }

    [Benchmark(Baseline = true), BenchmarkCategory("Add")]
    public double DoubleAdd() { double s = 0; for (int k = 1; k < _d.Length; k++) { s += _d[k - 1] + _d[k]; } return s; }

    [Benchmark, BenchmarkCategory("Add")]
    public int RationalAdd() { int h = 0; for (int k = 1; k < _q.Length; k++) { h += (_q[k - 1] + _q[k]).Numerator.Sign; } return h; }

    [Benchmark, BenchmarkCategory("Add")]
    public int RealExactAdd() { int h = 0; for (int k = 1; k < _exact.Length; k++) { h += ((Real)(_exact[k - 1] + _exact[k])).IsRational ? 1 : 0; } return h; }

    [Benchmark, BenchmarkCategory("Add")]
    public int RealSurdAdd() { int h = 0; for (int k = 1; k < _surd.Length; k++) { h += (_surd[k - 1] + _surd[k]).IsExact ? 1 : 0; } return h; }

    [Benchmark, BenchmarkCategory("Add")]
    public int RealLazyAdd() { int h = 0; for (int k = 1; k < _lazy.Length; k++) { h += (_lazy[k - 1] + _lazy[k]).Sign; } return h; }

    [Benchmark(Baseline = true), BenchmarkCategory("Mul")]
    public double DoubleMul() { double s = 0; for (int k = 1; k < _d.Length; k++) { s += _d[k - 1] * _d[k]; } return s; }

    [Benchmark, BenchmarkCategory("Mul")]
    public int RationalMul() { int h = 0; for (int k = 1; k < _q.Length; k++) { h += (_q[k - 1] * _q[k]).Numerator.Sign; } return h; }

    [Benchmark, BenchmarkCategory("Mul")]
    public int RealExactMul() { int h = 0; for (int k = 1; k < _exact.Length; k++) { h += (_exact[k - 1] * _exact[k]).IsRational ? 1 : 0; } return h; }

    [Benchmark, BenchmarkCategory("Mul")]
    public int RealSurdMul() { int h = 0; for (int k = 1; k < _surd.Length; k++) { h += (_surd[k - 1] * _surd[k]).IsExact ? 1 : 0; } return h; }

    [Benchmark, BenchmarkCategory("Mul")]
    public int RealLazyMul() { int h = 0; for (int k = 1; k < _lazy.Length; k++) { h += (_lazy[k - 1] * _lazy[k]).Sign; } return h; }

    [Benchmark(Baseline = true), BenchmarkCategory("Cmp")]
    public int DoubleCmp() { int h = 0; for (int k = 1; k < _d.Length; k++) { h += _d[k - 1] < _d[k] ? 1 : 0; } return h; }

    [Benchmark, BenchmarkCategory("Cmp")]
    public int RationalCmp() { int h = 0; for (int k = 1; k < _q.Length; k++) { h += _q[k - 1] < _q[k] ? 1 : 0; } return h; }

    [Benchmark, BenchmarkCategory("Cmp")]
    public int RealExactCmp() { int h = 0; for (int k = 1; k < _exact.Length; k++) { h += _exact[k - 1] < _exact[k] ? 1 : 0; } return h; }

    [Benchmark, BenchmarkCategory("Cmp")]
    public int RealSurdCmp() { int h = 0; for (int k = 1; k < _surd.Length; k++) { h += _surd[k - 1] < _surd[k] ? 1 : 0; } return h; }

    [Benchmark, BenchmarkCategory("Cmp")]
    public int RealLazyCmp() { int h = 0; for (int k = 1; k < _lazy.Length; k++) { h += _lazy[k - 1] < _lazy[k] ? 1 : 0; } return h; }
}

/// <summary>Real specials: enclosure to 30 and 100 digits, and comparison of close irrationals.</summary>
[MemoryDiagnoser]
public class RealEnclosureBenchmarks
{
    [Params(30, 100)]
    public int Digits { get; set; }

    [Benchmark] public string PiTimesE() => (Real.Pi * Real.E).ToString(Digits);
    [Benchmark] public string ExpSqrt2() => Real.Exp(Real.Sqrt(2)).ToString(Digits);
    [Benchmark] public string SinCosSum() => (Real.Sin(1) * Real.Cos(2) + Real.Atan(3)).ToString(Digits);
    [Benchmark] public int CompareCloseIrrationals() => (Real.Sqrt(2) + Real.Sqrt(3)).CompareTo(Real.Pi + new Rational(1, 100_000_000)); // lazy vs surd, ~1e-8 apart
    [Benchmark] public bool ExactSurdEquality() => Real.Sqrt(2) + Real.Sqrt(3) == Real.Sqrt(5 + 2 * Real.Sqrt(6));
}
