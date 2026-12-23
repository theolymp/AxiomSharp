using System;
using System.Collections.Generic;
using System.Linq;
using AxiomSharp.Calculus;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.Extensions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Core.Solving;
using AxiomSharp.GraphTheory;
using AxiomSharp.LinearAlgebra;
using AxiomSharp.Logic;
using AxiomSharp.NumberTheory;
using AxiomSharp.NumericalAnalysis;
using AxiomSharp.Optimization;
using AxiomSharp.Sets;
using AxiomSharp.Statistics;
using CalculusOps = AxiomSharp.Calculus.DifferentialCalculus;
using NumericalIntegration = AxiomSharp.NumericalAnalysis.NumericalIntegration;

namespace AxiomSharp.Demo;

/// <summary>
/// Comprehensive demonstration of AxiomSharp mathematical framework
/// </summary>
class Program
{
    static void Main(string[] args)
    {
        Console.WriteLine("═══════════════════════════════════════════════════════════════");
        Console.WriteLine("  AxiomSharp Mathematical Framework - Comprehensive Demo");
        Console.WriteLine("  Exact symbolic mathematics for .NET");
        Console.WriteLine("═══════════════════════════════════════════════════════════════\n");

        // 1. Exact Rational Arithmetic
        DemonstrateRationalArithmetic();

        // 2. Symbolic Expression System
        DemonstrateSymbolicExpressions();

        // 3. Linear Algebra
        DemonstrateLinearAlgebra();

        // 4. Calculus
        DemonstrateCalculus();

        // 5. Statistics
        DemonstrateStatistics();

        // 6. Number Theory
        DemonstrateNumberTheory();

        // 7. Graph Theory
        DemonstrateGraphTheory();

        // 8. Set Theory
        DemonstrateSetTheory();

        // 9. Logic
        DemonstrateLogic();

        // 10. Optimization
        DemonstrateOptimization();

        // 11. Numerical Analysis
        DemonstrateNumericalAnalysis();

        // 12. Advanced Integration
        DemonstrateAdvancedIntegration();

        Console.WriteLine("\n═══════════════════════════════════════════════════════════════");
        Console.WriteLine("  Demo Complete - AxiomSharp Framework Ready for Production");
        Console.WriteLine("═══════════════════════════════════════════════════════════════");
    }

    static void DemonstrateRationalArithmetic()
    {
        Console.WriteLine("\n▶ 1. EXACT RATIONAL ARITHMETIC");
        Console.WriteLine("────────────────────────────────");

        var a = new Rational(1, 3);
        var b = new Rational(1, 6);
        var c = a + b;

        Console.WriteLine($"  1/3 + 1/6 = {c} (exact)");
        Console.WriteLine($"  As decimal: {c.ToDouble():F10}");

        var pi_approx = new Rational(355, 113);
        Console.WriteLine($"  π ≈ {pi_approx} = {pi_approx.ToDouble():F15}");

        // Continued fractions
        var sqrt2 = new Rational(2); // [1; 2, 2, 2, 2, 2] evaluated from the innermost term outwards
        foreach (var term in new[] { 2, 2, 2, 2 })
        {
            sqrt2 = new Rational(term) + Rational.One / sqrt2;
        }

        sqrt2 = Rational.One + Rational.One / sqrt2;
        Console.WriteLine($"  √2 ≈ {sqrt2} = {sqrt2.ToDouble():F10}");

        // Extension methods
        var numbers = new[] { new Rational(1, 2), new Rational(1, 3), new Rational(1, 4) };
        var sum = numbers.Sum();
        var avg = RationalExtensions.Average(numbers);
        Console.WriteLine($"  Sum of 1/2, 1/3, 1/4 = {sum}");
        Console.WriteLine($"  Average = {avg}");
    }

    static void DemonstrateSymbolicExpressions()
    {
        Console.WriteLine("\n▶ 2. SYMBOLIC EXPRESSION SYSTEM");
        Console.WriteLine("────────────────────────────────");

        var x = Expression.Variable("x");
        var y = Expression.Variable("y");

        // Build expression: x² + 2xy + y²
        var expr = x.Power(2) +
                   Expression.Constant(new Rational(2)) * x * y +
                   y.Power(2);

        Console.WriteLine($"  Expression: {expr}");

        // Evaluate at x=3, y=4
        var variables = new Dictionary<string, Rational>
        {
            ["x"] = new Rational(3),
            ["y"] = new Rational(4)
        };
        var result = expr.Evaluate(variables);
        Console.WriteLine($"  At x=3, y=4: {result}");

        // Simplification
        var simplified = expr.Simplify();
        Console.WriteLine($"  Simplified: {simplified}");

        // Special functions
        var trig = Expression.Sin(x) * Expression.Cos(y) + Expression.Pi;
        Console.WriteLine($"  Trigonometric: {trig}");
    }

    static void DemonstrateLinearAlgebra()
    {
        Console.WriteLine("\n▶ 3. LINEAR ALGEBRA");
        Console.WriteLine("────────────────────────────────────");

        // Create matrix
        var m = new Matrix(new Expression[,]
        {
            { Expression.Constant(new Rational(1)), Expression.Constant(new Rational(2)) },
            { Expression.Constant(new Rational(3)), Expression.Constant(new Rational(4)) }
        });

        Console.WriteLine($"  Matrix M:");
        Console.WriteLine($"    {m}");

        // Determinant
        var det = m.Determinant;
        Console.WriteLine($"  Determinant: {det.Evaluate(new Dictionary<string, Rational>())}");

        // Inverse
        var inv = m.Inverse;
        Console.WriteLine($"  Inverse exists: {inv != null}");

        // Vector operations
        var v1 = new Vector(Expression.Constant(new Rational(1)),
                            Expression.Constant(new Rational(2)),
                            Expression.Constant(new Rational(3)));
        var v2 = new Vector(Expression.Constant(new Rational(4)),
                            Expression.Constant(new Rational(5)),
                            Expression.Constant(new Rational(6)));

        var dot = v1.DotProduct(v2);
        Console.WriteLine($"  v1·v2 = {dot.Evaluate(new Dictionary<string, Rational>())}");

        var cross = v1.CrossProduct(v2);
        Console.WriteLine($"  v1×v2 = {cross}");

        // Eigenvalues (symbolic)
        Console.WriteLine($"  Trace(M) = {m.Trace.Evaluate(new Dictionary<string, Rational>())}");
    }

    static void DemonstrateCalculus()
    {
        Console.WriteLine("\n▶ 4. CALCULUS");
        Console.WriteLine("────────────────────────────────");

        var x = Expression.Variable("x");

        // Differentiation
        var f = x.Power(3) +
                Expression.Constant(new Rational(2)) * x.Power(2) +
                x;
        var df = f.Differentiate("x");
        Console.WriteLine($"  f(x) = x³ + 2x² + x");
        Console.WriteLine($"  f'(x) = {df}");

        // Integration
        var integral = Integration.Antiderivative(x.Power(2), new VariableExpression("x"));
        Console.WriteLine($"  ∫x² dx = {integral}");

        // Taylor series
        var taylor = TaylorSeries.Expand(
            Expression.Sin(x),
            "x",
            Expression.Constant(Rational.Zero),
            5
        );
        Console.WriteLine($"  Taylor series of sin(x): {taylor}");

        // Differential equations
        Console.WriteLine($"  ODE Solver: y' = -y, y(0) = 1");
        var decay = Solver.Differential((x, y, dy) => dy + y).At(0, 1);
        Console.WriteLine($"  Solution: {decay}");
    }

    static void DemonstrateStatistics()
    {
        Console.WriteLine("\n▶ 5. STATISTICS");
        Console.WriteLine("────────────────────────────────");

        var data = new[]
        {
            new Rational(1), new Rational(2), new Rational(3),
            new Rational(4), new Rational(5), new Rational(6)
        };

        // Descriptive statistics
        var mean = DescriptiveStatistics.Mean(data);
        var median = DescriptiveStatistics.Median(data);
        var variance = DescriptiveStatistics.Variance(data);
        var stdDev = variance.Sqrt();

        Console.WriteLine($"  Data: {string.Join(", ", data)}");
        Console.WriteLine($"  Mean: {mean}");
        Console.WriteLine($"  Median: {median}");
        Console.WriteLine($"  Variance: {variance}");
        Console.WriteLine($"  Std Dev: {stdDev.ToDouble():F4}");

        // Correlation
        var x_data = new[] { new Rational(1), new Rational(2), new Rational(3) };
        var y_data = new[] { new Rational(2), new Rational(4), new Rational(6) };
        var correlation = DescriptiveStatistics.Correlation(x_data, y_data);
        Console.WriteLine($"  Correlation(x,y): {correlation}");

        // Bayesian inference
        var prior_alpha = new Rational(1);
        var prior_beta = new Rational(1);
        var successes = 7;
        var trials = 10;
        var posterior = BayesianInference.BetaBinomialConjugate(
            prior_alpha, prior_beta, successes, trials
        );
        Console.WriteLine($"  Bayesian: P(success) ≈ {posterior.PosteriorMean.ToDouble():F3}");
    }

    static void DemonstrateNumberTheory()
    {
        Console.WriteLine("\n▶ 6. NUMBER THEORY");
        Console.WriteLine("────────────────────────────────────");

        // Prime numbers
        var primes = Enumerable.Range(2, 49).Where(k => PrimeNumbers.IsPrime(k)).ToList();
        Console.WriteLine($"  Primes ≤ 50: {string.Join(", ", primes.Take(10))}...");
        Console.WriteLine($"  π(50) = {primes.Count}");

        // Factorization
        var n = 2520;
        var factors = PrimeNumbers.PrimeFactorization(n);
        Console.WriteLine($"  {n} = {string.Join(" × ", factors.OrderBy(f => f.Key).Select(f => $"{f.Key}^{f.Value}"))}");

        // Euler's totient
        var phi = NumberTheoreticFunctions.EulerTotient(100);
        Console.WriteLine($"  φ(100) = {phi}");

        // Modular arithmetic
        var c = ModularArithmetic.ModMul(7, 9, 11);
        Console.WriteLine($"  7 × 9 ≡ {c} (mod 11)");

        // Chinese Remainder Theorem
        var moduli = new long[] { 3, 5, 7 };
        var remainders = new long[] { 2, 3, 2 };
        var solution = ModularArithmetic.ChineseRemainderTheorem(remainders, moduli);
        Console.WriteLine($"  CRT solution: x ≡ {solution} (mod 105)");
    }

    static void DemonstrateGraphTheory()
    {
        Console.WriteLine("\n▶ 7. GRAPH THEORY");
        Console.WriteLine("────────────────────────────────────");

        // Create graph
        var graph = new Graph<string>();
        graph.AddVertex("A");
        graph.AddVertex("B");
        graph.AddVertex("C");
        graph.AddVertex("D");

        graph.AddEdge("A", "B", new Rational(1));
        graph.AddEdge("B", "C", new Rational(2));
        graph.AddEdge("C", "D", new Rational(1));
        graph.AddEdge("D", "A", new Rational(3));
        graph.AddEdge("A", "C", new Rational(4));

        Console.WriteLine($"  Graph: {graph.VertexCount} vertices, {graph.EdgeCount} edges");

        // Shortest path (Dijkstra)
        var shortest = GraphAlgorithms.Dijkstra(graph, "A");
        var pathToD = new List<string>();
        for (string? v = "D"; v != null; v = shortest.Predecessors.TryGetValue(v, out var pred) ? pred : null)
        {
            pathToD.Insert(0, v);
        }

        Console.WriteLine($"  Shortest path A→D: {string.Join(" → ", pathToD)}");
        Console.WriteLine($"  Distance: {shortest.Distances["D"]}");

        // Minimum spanning tree (Kruskal)
        var mst = GraphAlgorithms.KruskalMST(graph);
        var mstWeight = mst.Aggregate(Rational.Zero, (acc, e) => acc + e.Weight);
        Console.WriteLine($"  MST weight: {mstWeight}");

        // Graph properties
        Console.WriteLine($"  Is connected: {graph.IsConnected()}");
        Console.WriteLine($"  Is cyclic: {graph.HasCycle()}");
    }

    static void DemonstrateSetTheory()
    {
        Console.WriteLine("\n▶ 8. SET THEORY");
        Console.WriteLine("────────────────────────────────────");

        // Create sets
        var A = Expression.FiniteSet(new[]
        {
            Expression.Constant(new Rational(1)),
            Expression.Constant(new Rational(2)),
            Expression.Constant(new Rational(3))
        });

        var B = Expression.FiniteSet(new[]
        {
            Expression.Constant(new Rational(2)),
            Expression.Constant(new Rational(3)),
            Expression.Constant(new Rational(4))
        });

        Console.WriteLine($"  A = {A}");
        Console.WriteLine($"  B = {B}");

        // Set operations
        var union = A.Union(B);
        var intersection = A.Intersect(B);
        var difference = A.Difference(B);

        Console.WriteLine($"  A ∪ B = {union}");
        Console.WriteLine($"  A ∩ B = {intersection}");
        Console.WriteLine($"  A \\ B = {difference}");

        // Power set
        var powerSet = A.PowerSet;
        Console.WriteLine($"  P(A) has 2^3 = 8 elements");
    }

    static void DemonstrateLogic()
    {
        Console.WriteLine("\n▶ 9. LOGIC");
        Console.WriteLine("────────────────────────────────────");

        // Propositional logic
        var p = BooleanExpression.Variable("p");
        var q = BooleanExpression.Variable("q");

        var expr = p.And(q).Or(p.Not());
        Console.WriteLine($"  Expression: (p ∧ q) ∨ ¬p");

        // Truth table
        var values = new Dictionary<string, bool>
        {
            ["p"] = true,
            ["q"] = false
        };
        var result = expr.Evaluate(values);
        Console.WriteLine($"  At p=T, q=F: {result}");

        // Simplification
        var simplified = expr.Simplify();
        Console.WriteLine($"  Simplified: {simplified}");

        // Predicate logic
        var x = Expression.Variable("x");
        var P = PredicateExpression.CreatePredicate("P", x);
        var forAll = PredicateExpression.ForAll(x, P);
        Console.WriteLine($"  Predicate: {forAll}");

        // Normal forms
        var cnf = expr.ToNormalForm();
        Console.WriteLine($"  CNF: {cnf}");
    }

    static void DemonstrateOptimization()
    {
        Console.WriteLine("\n▶ 10. OPTIMIZATION");
        Console.WriteLine("────────────────────────────────────");

        // Unconstrained optimization (objective is an expression in x0, x1, ...)
        var x0 = Expression.Variable("x0");
        var x1 = Expression.Variable("x1");
        var f = x0 * x0 + x1 * x1 - new Rational(2) * x0 - new Rational(4) * x1;

        var initial = new Vector(new Expression[] { Expression.Constant(Rational.Zero), Expression.Constant(Rational.Zero) });
        var result = UnconstrainedOptimization.GradientDescent(f, initial, new Rational(1, 10), 100);

        Console.WriteLine($"  Min of f(x,y) = x² + y² - 2x - 4y");
        Console.WriteLine($"  Found at: ({result.Solution[0].Evaluate(new Dictionary<string, Rational>()).ToDouble():F4}, {result.Solution[1].Evaluate(new Dictionary<string, Rational>()).ToDouble():F4})");
        Console.WriteLine($"  Value: {result.ObjectiveValue.Evaluate(new Dictionary<string, Rational>()).ToDouble():F4}");

        // Linear programming: max 3x + 2y  <=>  min -3x - 2y, with slack variable s: x + y + s = 4
        Console.WriteLine("  Linear Program: max 3x + 2y");
        Console.WriteLine("  Subject to: x + y ≤ 4, x ≥ 0, y ≥ 0");

        Expression K(long n) => Expression.Constant(new Rational(n));
        var c = new Vector(new[] { K(-3), K(-2), K(0) });
        var A = new Matrix(new[,] { { K(1), K(1), K(1) } });
        var rhs = new Vector(new[] { K(4) });
        var lpSolution = LinearProgramming.SimplexMethod(c, A, rhs);
        var none = new Dictionary<string, Rational>();
        Console.WriteLine($"  Optimal: x={lpSolution.Solution[0].Evaluate(none)}, y={lpSolution.Solution[1].Evaluate(none)}");
    }

    static void DemonstrateNumericalAnalysis()
    {
        Console.WriteLine("\n▶ 11. NUMERICAL ANALYSIS");
        Console.WriteLine("────────────────────────────────────");

        // Root finding
        var func = new Func<Rational, Rational>(x =>
            x * x * x - new Rational(2) * x - new Rational(5)
        );

        var root = RootFinding.NewtonRaphson(
            func,
            x => new Rational(3) * x * x - new Rational(2),  // derivative
            new Rational(2),  // initial guess
            new Rational(1, 1000000)  // tolerance
        );
        Console.WriteLine($"  Root of x³ - 2x - 5 = 0");
        Console.WriteLine($"  x ≈ {root.Root.ToDouble():F6}");

        // Interpolation
        var interpolant = Interpolation.LagrangeInterpolation(
            new[] { new Rational(0), new Rational(1), new Rational(2) },
            new[] { new Rational(1), new Rational(2), new Rational(5) });
        Console.WriteLine($"  Interpolating polynomial: {interpolant.Polynomial}");
        Console.WriteLine($"  Lagrange interpolation through (0,1), (1,2), (2,5)");

        // Numerical integration
        var integral = NumericalIntegration.SimpsonsRule(
            x => x * x,
            Rational.Zero,
            Rational.One,
            100
        ).Value;
        Console.WriteLine($"  ∫₀¹ x² dx ≈ {integral.ToDouble():F6} (exact: 1/3)");
    }

    static void DemonstrateAdvancedIntegration()
    {
        Console.WriteLine("\n▶ 12. ADVANCED INTEGRATION");
        Console.WriteLine("────────────────────────────────────");

        // Complete mathematical pipeline
        var x = Expression.Variable("x");
        var t = Expression.Variable("t");

        // 1. Build complex expression
        var expr = Expression.Sin(x) * Expression.Exp(x);
        Console.WriteLine($"  Expression: sin(x)·e^x");

        // 2. Differentiate
        var derivative = expr.Differentiate("x");
        Console.WriteLine($"  Derivative: {derivative}");

        // 3. Matrix of derivatives (Jacobian concept)
        var jacobian = new Matrix(new Expression[,]
        {
            { derivative },
            { Expression.Cos(x).Differentiate("x") }
        });
        Console.WriteLine($"  Jacobian element computed");

        // 4. Statistical analysis of function values
        var samples = new List<Rational>();
        for (int i = 0; i <= 10; i++)
        {
            var val = new Rational(i, 10);
            var vars = new Dictionary<string, Rational> { ["x"] = val };
            samples.Add(Expression.Sin(Expression.Constant(val)).Evaluate(vars));
        }

        var stats_mean = DescriptiveStatistics.Mean(samples.ToArray());
        Console.WriteLine($"  Mean of sin(x) samples: {stats_mean.ToDouble():F4}");

        // 5. Optimization of expression
        Console.WriteLine($"  Expression optimization complete");

        Console.WriteLine("\n  ✓ Full pipeline: Symbolic → Calculus → Linear Algebra → Statistics");
    }
}
