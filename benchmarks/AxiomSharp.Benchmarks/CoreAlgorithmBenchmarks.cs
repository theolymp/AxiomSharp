using System.Collections.Immutable;
using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Core.Solving;
using BenchmarkDotNet.Attributes;

namespace AxiomSharp.Benchmarks;

/// <summary>Arbitrary-precision elementary functions of <see cref="RationalMath"/> at 30 and 100 digits.</summary>
[MemoryDiagnoser]
public class RationalMathBenchmarks
{
    private static readonly Rational X = new(7, 5);

    [Params(30, 100)]
    public int Digits { get; set; }

    [Benchmark] public Rational Sqrt() => RationalMath.Sqrt(new Rational(2), Digits);
    [Benchmark] public Rational Exp() => RationalMath.Exp(X, Digits);
    [Benchmark] public Rational Ln() => RationalMath.Ln(X, Digits);
    [Benchmark] public Rational Sin() => RationalMath.Sin(X, Digits);
    [Benchmark] public Rational Pi() => RationalMath.Pi(Digits);
}

/// <summary>Exact arithmetic in $\mathbb{Q}(\sqrt d, i)$.</summary>
[MemoryDiagnoser]
public class AlgebraicNumberBenchmarks
{
    private AlgebraicNumber _x, _y;

    [GlobalSetup]
    public void Setup()
    {
        _x = AlgebraicNumber.Make(new Rational(3, 4), new Rational(-5, 7), new Rational(2, 9), new Rational(1, 3), new Rational(5));
        _y = AlgebraicNumber.Make(new Rational(-1, 2), new Rational(2, 3), new Rational(7, 11), new Rational(-4, 5), new Rational(5));
    }

    [Benchmark] public AlgebraicNumber Add() => _x + _y;
    [Benchmark] public AlgebraicNumber Multiply() => _x * _y;
    [Benchmark] public AlgebraicNumber Divide() => _x / _y;
    [Benchmark] public AlgebraicNumber Pow8() => _x.Pow(8);
    [Benchmark] public int CompareReal() => AlgebraicNumber.CompareReal(_x, _y);
}

/// <summary>Exact factorisation over $\mathbb{Q}$ and certified roots.</summary>
[MemoryDiagnoser]
public class PolynomialRootsBenchmarks
{
    private ImmutableArray<Rational> _coefficients;

    [Params(5, 8, 12)]
    public int Degree { get; set; }

    [GlobalSetup]
    public void Setup()
    {
        // Mixed polynomial: rational roots, an irreducible quadratic and an irreducible rest.
        // deg 5:  (x-1)(2x+3)(x^2+1)(x-1/2)
        // deg 8:  deg 5 * (x^3 - 2)
        // deg 12: deg 8 * (x^4 - 10x^2 + 1)
        var x = Expression.Variable("x");
        var p = (x - 1) * (2 * x + 3) * (x * x + 1) * (x - new Rational(1, 2));
        if (Degree >= 8)
        {
            p *= Expression.Pow(x, 3) - 2;
        }

        if (Degree >= 12)
        {
            p *= Expression.Pow(x, 4) - 10 * x * x + 1;
        }

        _coefficients = PolynomialRoots.CoefficientsOf(p, "x");
    }

    [Benchmark] public Factored<Polynomial<Rational>, Rational> Factor() => PolynomialRoots.Factor(_coefficients);
    [Benchmark] public ImmutableArray<PolynomialRoot> Roots() => PolynomialRoots.Roots(_coefficients);
}

/// <summary>Closed-form equation solving (quadratic to quartic) through <see cref="EquationSolver"/>.</summary>
[MemoryDiagnoser]
public class EquationSolverBenchmarks
{
    private readonly EquationSolver _solver = new();
    private Expression _quadratic = null!, _cubic = null!, _quartic = null!;

    [GlobalSetup]
    public void Setup()
    {
        var x = Expression.Variable("x");
        _quadratic = x * x - 5 * x + 6;
        _cubic = Expression.Pow(x, 3) - 6 * x * x + 11 * x - 7;
        _quartic = Expression.Pow(x, 4) - 10 * x * x + 1;
    }

    [Benchmark] public EquationSolver.SolutionResult Quadratic() => _solver.Solve(_quadratic, "x");
    [Benchmark] public EquationSolver.SolutionResult Cubic() => _solver.Solve(_cubic, "x");
    [Benchmark] public EquationSolver.SolutionResult Quartic() => _solver.Solve(_quartic, "x");
}

/// <summary>Exact inequality solving (polynomial, rational and absolute value).</summary>
[MemoryDiagnoser]
public class InequalitySolverBenchmarks
{
    private Expression _x = null!, _poly = null!, _quotient = null!, _abs = null!;

    [GlobalSetup]
    public void Setup()
    {
        _x = Expression.Variable("x");
        _poly = Expression.Pow(_x - 1, 2) * (_x + 2) * (_x * _x - 3);
        _quotient = (_x + 1) / (_x - 2);
        _abs = Expression.Abs(2 * _x - 3);
    }

    [Benchmark] public InequalityResult Polynomial() => InequalitySolver.Solve(_poly, InequalityKind.GreaterOrEqual, 0, _x);
    [Benchmark] public InequalityResult Quotient() => InequalitySolver.Solve(_quotient, InequalityKind.LessOrEqual, 0, _x);
    [Benchmark] public InequalityResult AbsoluteValue() => InequalitySolver.Solve(_abs, InequalityKind.Less, 5, _x);
}

/// <summary>Simplification, evaluation, compiled evaluation, worked solutions and LaTeX output.</summary>
[MemoryDiagnoser]
public class ExpressionPipelineBenchmarks
{
    private Expression _x = null!, _polynomial = null!, _messy = null!;
    private CompiledExpression _compiled = null!;
    private readonly Dictionary<string, Rational> _variables = new() { ["x"] = new Rational(3, 7) };
    private static readonly Rational Value = new(3, 7);

    [GlobalSetup]
    public void Setup()
    {
        _x = Expression.Variable("x");
        Expression p = Expression.Constant(new Rational(1, 9));
        for (int k = 1; k <= 8; k++)
        {
            p = p + Expression.Constant(new Rational(k, k + 1)) * Expression.Pow(_x, Expression.Constant(new Rational(k)));
        }

        _polynomial = p;
        _messy = (_x + _x + 3) * (2 * _x - _x) + Expression.Sin(_x) * 0 + Expression.Pow(_x, 1) * 1 - (_x - _x);
        _compiled = _polynomial.Compile(_x);
    }

    /// <summary>Repeated simplification of the same tree (served by the expression cache).</summary>
    [Benchmark] public Expression Simplify() => _messy.Simplify();

    /// <summary>Full simplification work: the expression cache is switched off.</summary>
    [Benchmark]
    public Expression SimplifyUncached()
    {
        AxiomSharp.Core.Optimization.ExpressionCache.CachingEnabled = false;
        try { return _messy.Simplify(); }
        finally { AxiomSharp.Core.Optimization.ExpressionCache.CachingEnabled = true; }
    }

    /// <summary>Simplification of the degree-8 polynomial (cache on, but the tree is new each time).</summary>
    [Benchmark]
    public Expression SimplifyFreshPolynomial()
    {
        var x = _x;
        Expression p = Expression.Constant(new Rational(1, 9));
        for (int k = 1; k <= 8; k++)
        {
            p = p + Expression.Constant(new Rational(k, k + 1)) * Expression.Pow(x, Expression.Constant(new Rational(k)));
        }

        return p.Simplify();
    }
    [Benchmark] public Rational Evaluate() => _polynomial.Evaluate(_variables);
    [Benchmark] public Rational CompiledInvoke() => _compiled.Invoke(Value);
    [Benchmark] public Rational EvaluateStepwise() => _polynomial.EvaluateStepwise(_variables).Value;
    [Benchmark] public string ToLatex() => LatexFormatter.Format(_polynomial);

    /// <summary>Cost of the step-reporting calls when nobody records.</summary>
    [Benchmark]
    public int StepsNotRecording()
    {
        int n = 0;
        for (int i = 0; i < 100; i++)
        {
            Steps.Add("step", _x);
            using (Steps.Section("section"))
            {
                n += Steps.IsRecording ? 1 : 0;
            }
        }
        return n;
    }
}
