using AxiomSharp.Control;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.GraphTheory;
using AxiomSharp.Logic;
using AxiomSharp.Optimization;
using AxiomSharp.SignalProcessing;
using BenchmarkDotNet.Attributes;
using Vector = AxiomSharp.LinearAlgebra.Vector;

namespace AxiomSharp.Benchmarks;

[MemoryDiagnoser]
[SimpleJob(warmupCount: 1, iterationCount: 6)]
public class LogicBenchmarks
{
    private BooleanExpression _e14 = BooleanExpression.Parse("p0");
    private BooleanExpression _e10 = BooleanExpression.Parse("p0");

    [GlobalSetup]
    public void Setup()
    {
        _e14 = BooleanExpression.Parse(string.Join(" ^ ", Enumerable.Range(0, 14).Select(i => $"p{i}")));
        _e10 = BooleanExpression.Parse("(a & b) | (c & !d) | (e & f & !g) | (h ^ i) | (j & a & !c)");
    }

    [Benchmark] public int TruthTable14() => BooleanAlgebra.GenerateTruthTable(_e14).Rows.Count();
    [Benchmark] public object Minimize10() => QuineMcCluskey.Minimize(_e10);
}

[MemoryDiagnoser]
[SimpleJob(warmupCount: 1, iterationCount: 6)]
public class GraphBenchmarks
{
    private Graph<int> _g = new();
    private Graph<int> _d = new(true);
    private int _n;

    [GlobalSetup]
    public void Setup()
    {
        const int w = 60;
        _n = w * w;
        _g = new Graph<int>();
        _d = new Graph<int>(true);
        var r = new Random(3);
        for (int y = 0; y < w; y++)
        {
            for (int x = 0; x < w; x++)
            {
                int v = y * w + x;
                if (x + 1 < w) { var c = new Rational(r.Next(1, 6)); _g.AddEdge(v, v + 1, c); _d.AddEdge(v, v + 1, c); }
                if (y + 1 < w) { var c = new Rational(r.Next(1, 6)); _g.AddEdge(v, v + w, c); _d.AddEdge(v, v + w, c); }
            }
        }
    }

    [Benchmark] public Graph<int> Build() { var g = new Graph<int>(); for (int i = 0; i < 20000; i++) { g.AddEdge(i % 2000, (i * 7 + 1) % 2000, 1); } return g; }
    [Benchmark] public int InDegrees() { int s = 0; for (int v = 0; v < 300; v++) { s += _d.GetInDegree(v); } return s; }
    [Benchmark] public int HasEdges() { int s = 0; for (int v = 0; v < _n - 1; v++) { if (_g.HasEdge(v, v + 1)) { s++; } } return s; }
    [Benchmark] public object Dijkstra() => GraphAlgorithms.Dijkstra(_g, 0);
    [Benchmark] public int Kruskal() => GraphAlgorithms.KruskalMST(_g).Count;
    [Benchmark] public object MaxFlow() => GraphAlgorithms.MaxFlow(_d, 0, _n - 1);
}

[MemoryDiagnoser]
[SimpleJob(warmupCount: 1, iterationCount: 6)]
public class ControlBenchmarks
{
    private double[,] _f = new double[0, 0], _h = new double[0, 0], _q = new double[0, 0], _r = new double[0, 0];
    private double[,] _f16 = new double[0, 0], _h16 = new double[0, 0], _q16 = new double[0, 0];

    [GlobalSetup]
    public void Setup()
    {
        (_f, _h, _q, _r) = Make(4);
        (_f16, _h16, _q16, _) = Make(16);
    }

    private static (double[,] F, double[,] H, double[,] Q, double[,] R) Make(int n)
    {
        var f = new double[n, n]; var h = new double[1, n]; var q = new double[n, n];
        for (int i = 0; i < n; i++) { f[i, i] = 0.8; if (i + 1 < n) { f[i, i + 1] = 0.1; } q[i, i] = 0.1; }
        h[0, 0] = 1;
        return (f, h, q, new double[,] { { 1 } });
    }

    [Benchmark] public object Kalman4() => KalmanFilter.SteadyState(_f, _h, _q, _r);
    [Benchmark] public object Kalman16() => KalmanFilter.SteadyState(_f16, _h16, _q16, _r);
}

[MemoryDiagnoser]
[SimpleJob(warmupCount: 1, iterationCount: 6)]
public class SequenceBenchmarks
{
    private Sequence _a = Sequence.Of(), _b = Sequence.Of(), _c = Sequence.Of(), _d = Sequence.Of();

    [GlobalSetup]
    public void Setup()
    {
        _a = Sequence.From(Enumerable.Range(1, 400).Select(i => new Rational(i % 17 - 8, 4)));
        _b = Sequence.From(Enumerable.Range(1, 400).Select(i => new Rational(i % 13 - 6, 4)));
        _c = Sequence.From(Enumerable.Range(1, 400).Select(i => new Rational(i % 17 - 8, 3)));
        _d = Sequence.From(Enumerable.Range(1, 400).Select(i => new Rational(i % 13 - 6, 5)));
    }

    [Benchmark] public Sequence SameDenominator() => _a.Convolve(_b);
    [Benchmark] public Sequence MixedDenominator() => _c.Convolve(_d);
}

[MemoryDiagnoser]
[SimpleJob(warmupCount: 1, iterationCount: 6)]
public class ConstrainedBenchmarks
{
    private static Expression X(int i) => Expression.Variable($"x{i}");
    private static Vector Point(params long[] v) => new(v.Select(c => Expression.Constant(new Rational(c))).ToArray());

    [Benchmark]
    public object Penalty() => ConstrainedOptimization.PenaltyMethod(X(0) * X(0) + X(1) * X(1),
        [new ConstrainedOptimization.Constraint(X(0) + X(1) - 1, ConstrainedOptimization.ConstraintType.Equality)], Point(0, 0), tolerance: new Rational(1, 10_000));

    [Benchmark]
    public object Lagrange() => ConstrainedOptimization.LagrangeMultipliers(X(0) * X(0) + X(1) * X(1) + X(2) * X(2),
        [new ConstrainedOptimization.Constraint(X(0) + X(1) + X(2) - 3, ConstrainedOptimization.ConstraintType.Equality), new ConstrainedOptimization.Constraint(X(0) - X(1), ConstrainedOptimization.ConstraintType.Equality)], Point(0, 0, 0));
}

[MemoryDiagnoser]
[SimpleJob(warmupCount: 1, iterationCount: 6)]
public class PrimeSieveBenchmarks
{
    [Benchmark] public int Sieve10M() => AxiomSharp.NumberTheory.PrimeNumbers.SieveOfEratosthenes(10_000_000).Count;
    [Benchmark] public long PrimePi10M() => AxiomSharp.NumberTheory.PrimeNumbers.PrimePi(10_000_000);
}
