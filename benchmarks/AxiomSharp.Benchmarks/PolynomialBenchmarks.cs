using AxiomSharp.AlgebraicStructures;
using AxiomSharp.Calculus;
using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Core.Solving;
using BenchmarkDotNet.Attributes;

namespace AxiomSharp.Benchmarks;

/// Univariate polynomial arithmetic over $\mathbb{Q}$ (<see cref="Polynomial{Rational}"/>): the baseline for the one polynomial
/// type. No hot path may get more than 10 % slower.
/// </summary>
[MemoryDiagnoser]
public class RationalPolynomialBenchmarks
{
    private Polynomial<Rational> _a = Polynomial.Of(), _b = Polynomial.Of(), _ab = Polynomial.Of();

    [Params(8, 64, 256)]
    public int Degree { get; set; }

    [GlobalSetup]
    public void Setup()
    {
        _a = Make(Degree, 7);
        _b = Make(Degree / 2, 11);
        _ab = _a * Make(Degree / 2, 3);
    }

    // Deterministic small rationals with a non-zero leading coefficient.
    internal static Polynomial<Rational> Make(int degree, int seed) =>
        Polynomial.Of([.. Enumerable.Range(0, degree + 1).Select(i => new Rational((i * seed + 5) % 13 - 6 is var n && n == 0 && i == degree ? 1 : n, i % 5 + 1))]);

    [Benchmark] public Polynomial<Rational> Multiply() => _a * _b;
    [Benchmark] public Polynomial<Rational> Divide() => _ab / _b;
}

/// <summary>
/// Monic Euclidean gcd over $\mathbb{Q}$; smaller degrees than <see cref="RationalPolynomialBenchmarks"/> because the
/// coefficients grow quickly (degree 256 takes about 30 s).
/// </summary>
[MemoryDiagnoser]
public class RationalPolynomialGcdBenchmarks
{
    private Polynomial<Rational> _a = Polynomial.Of(), _b = Polynomial.Of();

    [Params(8, 32, 64)]
    public int Degree { get; set; }

    [GlobalSetup]
    public void Setup()
    {
        var b = RationalPolynomialBenchmarks.Make(Degree / 2, 11);
        _a = RationalPolynomialBenchmarks.Make(Degree, 7) * RationalPolynomialBenchmarks.Make(Degree / 2, 3);
        _b = b * b;
    }

    [Benchmark] public Polynomial<Rational> Gcd() => PolyMath.Gcd(_a, _b);
}

/// <summary>Polynomial algorithms of the modules that sit on top of the polynomial types.</summary>
[MemoryDiagnoser]
public class PolynomialAlgorithmBenchmarks
{
    private static readonly VariableExpression X = Expression.Variable("x");
    private static readonly Expression RischIntegrand = (X * X + 1) / (X * X * X - X) + X * new FunctionExpression("exp", X * X);
    // (x^3 + 1) / ((x - 1)^2 (x^2 + 1)) = (x^3 + 1) / (x^4 - 2x^3 + 2x^2 - 2x + 1)
    private static readonly Expression PfNumerator = X * X * X + 1;
    private static readonly Expression PfDenominator = X * X * X * X - 2 * X * X * X + 2 * X * X - 2 * X + 1;
    private PolynomialRing<int> _gf = null!;
    private Polynomial<int> _gfPoly = null!;

    [GlobalSetup]
    public void Setup()
    {
        _gf = new PolynomialRing<int>(new FiniteField(101));
        _gfPoly = _gf.Create([.. Enumerable.Range(0, 33).Select(i => i == 32 ? 1 : (i * 37 + 11) % 101)]);
    }

    [Benchmark] public RischResult Risch() => RischIntegration.Integrate(RischIntegrand, "x");
    [Benchmark] public Expression PartialFractions() => Integration.PartialFractions(PfNumerator, PfDenominator, X);
    [Benchmark] public Factored<Polynomial<int>, int> FactorOverGF101() => _gf.Factor(_gfPoly);
}
