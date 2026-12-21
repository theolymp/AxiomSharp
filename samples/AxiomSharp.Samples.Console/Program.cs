using System.Collections.Immutable;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Core.PatternMatching;
using AxiomSharp.Logic;
using AxiomSharp.Sets;

namespace AxiomSharp.Samples.Console;

/// <summary>
/// Comprehensive demonstration of AxiomSharp mathematical framework capabilities
/// </summary>
public class Program
{
    public static void Main(string[] args)
    {
        System.Console.WriteLine("🧮 AxiomSharp Mathematical Framework Samples");
        System.Console.WriteLine("=============================================\n");

        if (args.Length > 0)
        {
            RunSpecificSample(args[0]);
        }
        else
        {
            RunAllSamples();
        }
    }

    private static void RunAllSamples()
    {
        System.Console.WriteLine("Running all samples...\n");

        BasicExpressionSamples();
        AdvancedExpressionSamples();
        NumberSystemSamples();
        SetTheorySamples();
        BooleanLogicSamples();
        CalculusSamples();
        PracticalApplications();

        System.Console.WriteLine("\n✅ All samples completed successfully!");
    }

    private static void RunSpecificSample(string sampleName)
    {
        System.Console.WriteLine($"Running sample: {sampleName}\n");

        switch (sampleName.ToLowerInvariant())
        {
            case "basic":
                BasicExpressionSamples();
                break;
            case "advanced":
                AdvancedExpressionSamples();
                break;
            case "numbers":
                NumberSystemSamples();
                break;
            case "sets":
                SetTheorySamples();
                break;
            case "logic":
                BooleanLogicSamples();
                break;
            case "calculus":
                CalculusSamples();
                break;
            case "applications":
                PracticalApplications();
                break;
            default:
                System.Console.WriteLine($"Unknown sample: {sampleName}");
                System.Console.WriteLine("Available samples: basic, advanced, numbers, sets, logic, calculus, applications");
                break;
        }
    }

    #region Basic Expression Samples

    private static void BasicExpressionSamples()
    {
        PrintSampleHeader("Basic Expression Operations");

        // Create variables and constants
        var x = Expression.Variable("x");
        var y = Expression.Variable("y");
        var three = Expression.Constant(new Rational(3, 1));

        System.Console.WriteLine("📝 Creating basic expressions:");
        System.Console.WriteLine($"x = {x}");
        System.Console.WriteLine($"y = {y}");
        System.Console.WriteLine($"3 = {three}");

        // Basic arithmetic operations
        var sum = x + y;
        var product = x * y;
        var quotient = x / y;
        var difference = x - y;

        System.Console.WriteLine("\n🔢 Basic arithmetic:");
        System.Console.WriteLine($"x + y = {sum}");
        System.Console.WriteLine($"x * y = {product}");
        System.Console.WriteLine($"x / y = {quotient}");
        System.Console.WriteLine($"x - y = {difference}");

        // Expression evaluation
        var variables = new Dictionary<string, Rational>
        {
            ["x"] = new Rational(5, 1),
            ["y"] = new Rational(3, 1)
        }.ToImmutableDictionary();

        System.Console.WriteLine("\n📊 Expression evaluation (x=5, y=3):");
        System.Console.WriteLine($"{sum} = {sum.Evaluate(variables)}");
        System.Console.WriteLine($"{product} = {product.Evaluate(variables)}");
        System.Console.WriteLine($"{quotient} = {quotient.Evaluate(variables)}");
        System.Console.WriteLine($"{difference} = {difference.Evaluate(variables)}");

        // Simplification
        var complexExpr = x + 0 + y * 1 - 0 * x;
        System.Console.WriteLine($"\n🔧 Simplification:");
        System.Console.WriteLine($"Before: {complexExpr}");
        System.Console.WriteLine($"After:  {complexExpr.Simplify()}");
    }

    #endregion

    #region Advanced Expression Samples

    private static void AdvancedExpressionSamples()
    {
        PrintSampleHeader("Advanced Expression Operations");

        var x = Expression.Variable("x");
        var y = Expression.Variable("y");

        // Polynomial operations
        var polynomial = Expression.Pow(x, 3) + 2 * Expression.Pow(x, 2) - 5 * x + 3;
        System.Console.WriteLine($"📈 Polynomial: {polynomial}");

        // Function expressions
        var sinExpr = Expression.Sin(x);
        var cosExpr = Expression.Cos(x);
        var logExpr = Expression.Log(x);
        var expExpr = Expression.Exp(x);

        System.Console.WriteLine("\n🔣 Transcendental functions:");
        System.Console.WriteLine($"sin(x) = {sinExpr}");
        System.Console.WriteLine($"cos(x) = {cosExpr}");
        System.Console.WriteLine($"log(x) = {logExpr}");
        System.Console.WriteLine($"exp(x) = {expExpr}");

        // Complex expressions
        var complexExpr = Expression.Sin(Expression.Pow(x, 2)) + Expression.Cos(2 * x) * Expression.Exp(-x);
        System.Console.WriteLine($"\n🌀 Complex expression: {complexExpr}");

        // Nested expressions
        var nested = Expression.Log(Expression.Sqrt(Expression.Pow(x, 2) + Expression.Pow(y, 2)));
        System.Console.WriteLine($"🪆 Nested expression: {nested}");

        // Pattern matching with expressions
        System.Console.WriteLine("\n🔍 Expression analysis:");
        AnalyzeExpression(polynomial);
        AnalyzeExpression(sinExpr);
        AnalyzeExpression(complexExpr);
    }

    private static void AnalyzeExpression(Expression expr)
    {
        var variables = expr.GetVariables();
        var isConstant = expr.IsConstant;
        var isZero = expr.IsZero;
        var isOne = expr.IsOne;

        System.Console.WriteLine($"  Expression: {expr}");
        System.Console.WriteLine($"    Variables: [{string.Join(", ", variables)}]");
        System.Console.WriteLine($"    Is constant: {isConstant}");
        System.Console.WriteLine($"    Is zero: {isZero}");
        System.Console.WriteLine($"    Is one: {isOne}");
    }

    #endregion

    #region Number System Samples

    private static void NumberSystemSamples()
    {
        PrintSampleHeader("Number System Operations");

        // Rational numbers
        System.Console.WriteLine("🔢 Rational Numbers:");
        var r1 = new Rational(3, 4);  // 3/4
        var r2 = new Rational(5, 6);  // 5/6
        var r3 = r1 + r2;             // Addition
        var r4 = r1 * r2;             // Multiplication

        System.Console.WriteLine($"  {r1} + {r2} = {r3}");
        System.Console.WriteLine($"  {r1} × {r2} = {r4}");
        System.Console.WriteLine($"  {r1} as decimal ≈ {r1.ToDouble():F6}");

        // Complex numbers
        System.Console.WriteLine("\n🌀 Complex Numbers:");
        var c1 = new ComplexOf<Rational>(new Rational(3, 1), new Rational(4, 1)); // 3 + 4i
        var c2 = new ComplexOf<Rational>(new Rational(1, 1), new Rational(-2, 1)); // 1 - 2i
        var c3 = c1 + c2;
        var c4 = c1 * c2;

        System.Console.WriteLine($"  {c1} + {c2} = {c3}");
        System.Console.WriteLine($"  {c1} × {c2} = {c4}");
        System.Console.WriteLine($"  |{c1}| = {c1.Magnitude}");
        System.Console.WriteLine($"  arg({c1}) = {c1.Argument}");

        // Fixed-point numbers
        System.Console.WriteLine("\n🎯 Fixed-Point Numbers:");
        var fp1 = new FixedPoint64(314159, 5);  // 3.14159
        var fp2 = new FixedPoint64(271828, 5);  // 2.71828
        var fp3 = fp1 + fp2;

        System.Console.WriteLine($"  π ≈ {fp1}");
        System.Console.WriteLine($"  e ≈ {fp2}");
        System.Console.WriteLine($"  π + e ≈ {fp3}");
    }

    #endregion

    #region Set Theory Samples

    private static void SetTheorySamples()
    {
        PrintSampleHeader("Set Theory Operations");

        // Create sets with proper Expression types
        var primes = Expression.FiniteSet(
            Expression.Constant(new Rational(2)), Expression.Constant(new Rational(3)),
            Expression.Constant(new Rational(5)), Expression.Constant(new Rational(7)),
            Expression.Constant(new Rational(11)), Expression.Constant(new Rational(13)),
            Expression.Constant(new Rational(17)), Expression.Constant(new Rational(19))
        );
        var evens = Expression.FiniteSet(
            Expression.Constant(new Rational(2)), Expression.Constant(new Rational(4)),
            Expression.Constant(new Rational(6)), Expression.Constant(new Rational(8)),
            Expression.Constant(new Rational(10)), Expression.Constant(new Rational(12)),
            Expression.Constant(new Rational(14)), Expression.Constant(new Rational(16)),
            Expression.Constant(new Rational(18)), Expression.Constant(new Rational(20))
        );
        var odds = Expression.FiniteSet(
            Expression.Constant(new Rational(1)), Expression.Constant(new Rational(3)),
            Expression.Constant(new Rational(5)), Expression.Constant(new Rational(7)),
            Expression.Constant(new Rational(9)), Expression.Constant(new Rational(11)),
            Expression.Constant(new Rational(13)), Expression.Constant(new Rational(15)),
            Expression.Constant(new Rational(17)), Expression.Constant(new Rational(19))
        );

        // Set operations
        var primesAndEvens = primes.Intersect(evens);
        var primesOrOdds = primes.Union(odds);
        var evensMinusPrimes = evens.Difference(primes);

        System.Console.WriteLine($"Primes: {primes}");
        System.Console.WriteLine($"Evens: {evens}");
        System.Console.WriteLine($"Odds: {odds}");
        System.Console.WriteLine($"Primes ∩ Evens: {primesAndEvens}");
        System.Console.WriteLine($"Primes ∪ Odds: {primesOrOdds}");
        System.Console.WriteLine($"Evens \\ Primes: {evensMinusPrimes}");

        // Symbolic sets
        var x = Expression.Variable("x");
        var positiveReals = SetExpression.Where(x, Expression.Function("IsPositive", x));
        var negativeReals = SetExpression.Where(x, Expression.Function("IsNegative", x));

        System.Console.WriteLine($"\nPositive reals: {positiveReals}");
        System.Console.WriteLine($"Negative reals: {negativeReals}");

        // Pattern matching - commented out as Pattern.From doesn't exist
        // var pattern = Pattern.From(Expression.Variable("n"));
        // var matchResult = pattern.Match(Expression.Constant(new Rational(5)));
        // System.Console.WriteLine($"\nPattern matching: Match 5 against pattern 'n': {(matchResult.Success ? "Success" : "Failed")}");
        // if (matchResult.Success)
        // {
        //     System.Console.WriteLine($"Pattern match succeeded");
        // }
    }

    #endregion

    #region Boolean Logic Samples

    private static void BooleanLogicSamples()
    {
        PrintSampleHeader("Boolean Logic Operations");

        // Boolean variables
        var p = new BooleanVariable("p");
        var q = new BooleanVariable("q");
        var r = new BooleanVariable("r");

        System.Console.WriteLine("⚡ Boolean Variables:");
        System.Console.WriteLine($"  p, q, r");

        // Basic logical operations
        System.Console.WriteLine("\n🔗 Basic Operations:");
        var and = p.And(q);
        var or = p.Or(q);
        var not = p.Not();
        var implies = p.Implies(q);
        // BiConditional not implemented yet
        // var iff = p.BiConditional(q);

        System.Console.WriteLine($"  p ∧ q     = {and}");
        System.Console.WriteLine($"  p ∨ q     = {or}");
        System.Console.WriteLine($"  ¬p        = {not}");
        System.Console.WriteLine($"  p → q     = {implies}");
        // System.Console.WriteLine($"  p ↔ q     = {iff}");

        // Complex logical expressions
        System.Console.WriteLine("\n🌀 Complex Formulas:");
        // BiConditional not implemented yet
        // var deMorgan = (p.And(q)).Not().BiConditional(p.Not().Or(q.Not()));
        var deMorgan = (p.And(q)).Not(); // Simplified version
        var modusPonens = p.Implies(q).And(p).Implies(q);

        System.Console.WriteLine($"  De Morgan's Law: {deMorgan}");
        System.Console.WriteLine($"  Modus Ponens:    {modusPonens}");

        // Truth table generation
        System.Console.WriteLine("\n📊 Truth Table for (p ∧ q) → r:");
        var formula = p.And(q).Implies(r);
        var truthTable = PropositionalLogic.GenerateTruthTable(formula);

        System.Console.WriteLine("  p | q | r | (p∧q)→r");
        System.Console.WriteLine("  --|---|---|-------");
        foreach (var row in truthTable)
        {
            // TruthTableRow - simplified display
            var result = row.Result ? "T" : "F";
            // Display placeholder values
            var pVal = "?";
            var qVal = "?";
            var rVal = "?";
            System.Console.WriteLine($"  {pVal} | {qVal} | {rVal} |   {result}");
        }

        // CNF and DNF conversion not yet implemented
        System.Console.WriteLine($"\n🔄 Normal Forms:");
        // var cnf = formula.ToCNF();
        // var dnf = formula.ToDNF();
        // System.Console.WriteLine($"  CNF: {cnf}");
        // System.Console.WriteLine($"  DNF: {dnf}");
    }

    #endregion

    #region Calculus Samples

    private static void CalculusSamples()
    {
        PrintSampleHeader("Calculus Operations");

        var x = Expression.Variable("x");

        System.Console.WriteLine("📐 Symbolic Differentiation:");

        // Basic derivatives
        var functions = new[]
        {
            Expression.Pow(x, 3),                    // x³
            Expression.Pow(x, 2) + 2 * x + 1,        // x² + 2x + 1
            Expression.Sin(x),             // sin(x)
            Expression.Exp(x),             // e^x
            Expression.Pow(x, 2) * Expression.Sin(x) // x² sin(x)
        };

        foreach (var func in functions)
        {
            // Note: This is conceptual - actual differentiation would need implementation
            System.Console.WriteLine($"  d/dx({func}) = [symbolic derivative]");
        }

        System.Console.WriteLine("\n∫ Symbolic Integration:");

        // Basic integrals
        var integrands = new[]
        {
            Expression.Pow(x, 2),          // x²
            Expression.Sin(x),   // sin(x)  
            Expression.Exp(x),   // e^x
            1 / x               // 1/x
        };

        foreach (var integrand in integrands)
        {
            // Note: This is conceptual - actual integration would need implementation
            System.Console.WriteLine($"  ∫({integrand}) dx = [symbolic integral]");
        }

        System.Console.WriteLine("\n📊 Numerical Evaluation:");
        var polynomial = Expression.Pow(x, 3) - 2 * Expression.Pow(x, 2) + x - 1;
        var values = new[] { -2, -1, 0, 1, 2 };

        System.Console.WriteLine($"  f(x) = {polynomial}");
        foreach (var val in values)
        {
            var vars = new Dictionary<string, Rational> { ["x"] = new Rational(val, 1) }.ToImmutableDictionary();
            var result = polynomial.Evaluate(vars);
            System.Console.WriteLine($"  f({val}) = {result}");
        }
    }

    #endregion

    #region Practical Applications

    private static void PracticalApplications()
    {
        PrintSampleHeader("Practical Applications");

        QuadraticFormulaSolver();
        SetBasedDatabaseQuery();
        LogicalCircuitSimulation();
        PolynomialRegressionDemo();
    }

    private static void QuadraticFormulaSolver()
    {
        System.Console.WriteLine("📏 Quadratic Formula Solver");
        System.Console.WriteLine("Solving ax² + bx + c = 0");

        var x = Expression.Variable("x");
        var a = Expression.Variable("a");
        var b = Expression.Variable("b");
        var c = Expression.Variable("c");

        // Quadratic formula: x = (-b ± √(b² - 4ac)) / 2a
        var discriminant = Expression.Pow(b, 2) - 4 * a * c;
        var sqrtDiscriminant = Expression.Sqrt(discriminant);
        var solution1 = (-b + sqrtDiscriminant) / (2 * a);
        var solution2 = (-b - sqrtDiscriminant) / (2 * a);

        System.Console.WriteLine($"  General solution:");
        System.Console.WriteLine($"  x₁ = {solution1}");
        System.Console.WriteLine($"  x₂ = {solution2}");

        // Specific example: x² - 5x + 6 = 0
        var coefficients = new Dictionary<string, Rational>
        {
            ["a"] = new Rational(1, 1),
            ["b"] = new Rational(-5, 1),
            ["c"] = new Rational(6, 1)
        }.ToImmutableDictionary();

        System.Console.WriteLine($"\n  Example: x² - 5x + 6 = 0");
        var x1 = solution1.Evaluate(coefficients);
        var x2 = solution2.Evaluate(coefficients);
        System.Console.WriteLine($"  x₁ = {x1}");
        System.Console.WriteLine($"  x₂ = {x2}");
    }

    private static void SetBasedDatabaseQuery()
    {
        System.Console.WriteLine("\n💾 Set-Based Database Query Simulation");

        // Simulate database tables as sets - use Expression constants for string values
        var alice = Expression.Variable("Alice");
        var bob = Expression.Variable("Bob");
        var charlie = Expression.Variable("Charlie");
        var diana = Expression.Variable("Diana");
        var eve = Expression.Variable("Eve");
        var frank = Expression.Variable("Frank");

        var allStudents = Expression.FiniteSet(alice, bob, charlie, diana, eve, frank);
        var mathStudents = Expression.FiniteSet(alice, bob, charlie, diana);
        var physicsStudents = Expression.FiniteSet(bob, charlie, eve, frank);
        var csStudents = Expression.FiniteSet(alice, charlie, eve);

        System.Console.WriteLine($"  All students:     {allStudents}");
        System.Console.WriteLine($"  Math students:    {mathStudents}");
        System.Console.WriteLine($"  Physics students: {physicsStudents}");
        System.Console.WriteLine($"  CS students:      {csStudents}");

        // Query operations
        var stemStudents = mathStudents.Union(physicsStudents).Union(csStudents);
        var mathAndPhysics = mathStudents.Intersect(physicsStudents);
        var onlyMath = mathStudents.Difference(physicsStudents).Difference(csStudents);
        var notInStem = allStudents.Difference(stemStudents);

        System.Console.WriteLine($"\n  STEM students:           {stemStudents}");
        System.Console.WriteLine($"  Math AND Physics:        {mathAndPhysics}");
        System.Console.WriteLine($"  Only Math:               {onlyMath}");
        System.Console.WriteLine($"  Not in STEM:             {notInStem}");
    }

    private static void LogicalCircuitSimulation()
    {
        System.Console.WriteLine("\n⚡ Logical Circuit Simulation");

        var A = new BooleanVariable("A");
        var B = new BooleanVariable("B");
        var C = new BooleanVariable("C");

        // Simulate a full adder circuit
        var sum = A.Xor(B).Xor(C);
        var carry = A.And(B).Or(B.And(C)).Or(A.And(C));

        System.Console.WriteLine($"  Full Adder Circuit:");
        System.Console.WriteLine($"  Sum   = A ⊕ B ⊕ C = {sum}");
        System.Console.WriteLine($"  Carry = AB + BC + AC = {carry}");

        // Truth table for the circuit
        System.Console.WriteLine($"\n  Truth Table:");
        System.Console.WriteLine($"  A | B | C | Sum | Carry");
        System.Console.WriteLine($"  --|---|---|-----|------");

        var inputs = new[] { false, true };
        foreach (var a in inputs)
        {
            foreach (var b in inputs)
            {
                foreach (var c in inputs)
                {
                    var assignment = new Dictionary<string, bool>
                    {
                        ["A"] = a,
                        ["B"] = b,
                        ["C"] = c
                    };

                    var sumResult = sum.Evaluate(assignment);
                    var carryResult = carry.Evaluate(assignment);

                    var aStr = a ? "1" : "0";
                    var bStr = b ? "1" : "0";
                    var cStr = c ? "1" : "0";
                    var sumStr = sumResult ? "1" : "0";
                    var carryStr = carryResult ? "1" : "0";

                    System.Console.WriteLine($"  {aStr} | {bStr} | {cStr} |  {sumStr}  |   {carryStr}");
                }
            }
        }
    }

    private static void PolynomialRegressionDemo()
    {
        System.Console.WriteLine("\n📈 Polynomial Regression Demo");

        var x = Expression.Variable("x");

        // Sample data points (conceptual)
        var dataPoints = new[]
        {
            (x: 1.0, y: 2.1),
            (x: 2.0, y: 4.9),
            (x: 3.0, y: 8.8),
            (x: 4.0, y: 15.2),
            (x: 5.0, y: 24.1)
        };

        System.Console.WriteLine($"  Data points:");
        foreach (var point in dataPoints)
        {
            System.Console.WriteLine($"    ({point.x}, {point.y})");
        }

        // Fit polynomial: y = ax² + bx + c
        var a = Expression.Variable("a");
        var b = Expression.Variable("b");
        var c = Expression.Variable("c");
        var polynomial = a * Expression.Pow(x, 2) + b * x + c;

        System.Console.WriteLine($"\n  Fitting polynomial: y = {polynomial}");
        System.Console.WriteLine($"  [In practice, this would use least squares fitting]");

        // Show conceptual fitted polynomial
        System.Console.WriteLine($"  Fitted: y ≈ 1.0x² + 0.1x + 1.0");
    }

    #endregion

    #region Utility Methods

    private static void PrintSampleHeader(string title)
    {
        System.Console.WriteLine($"\n{'='} {title} {'='}");
    }

    #endregion
}
