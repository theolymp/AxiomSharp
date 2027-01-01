using System.Collections.Immutable;
using AxiomSharp.Calculus;
using AxiomSharp.Core;
using AxiomSharp.Core.Domains;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.Extensions;
using AxiomSharp.Core.Simplification;
using AxiomSharp.Core.Solving;

namespace AxiomSharp.Docs.Tests;

/// <summary>Samples for docs/modules/core.md and docs/articles/*.md.</summary>
public class CoreExamples
{
    private static readonly IReadOnlyDictionary<string, Rational> NoVariables = new Dictionary<string, Rational>();

    [Fact]
    public void ExpressionPrinting()
    {
        #region ExpressionPrinting
        var x = Expression.Variable("x");
        var k = Expression.Variable("k");
        var period = Expression.Pi / 6 + 2 * (k * Expression.Pi);
        var sum = period.ToString();                          // pi / 6 + 2 * k * pi
        var negated = (-1 * k).ToString();                    // -k
        var root = Expression.Sqrt(8 * (k * Expression.Pi)).ToString();   // sqrt(8 * k * pi)
        var nested = (x - (k + 1)) / (x * k);                 // (x - (k + 1)) / (x * k)
        var back = Expression.Parse(nested.ToString());       // the text reads back
        var signs = (x + -3 * k).ToString();                  // x - 3 * k
        #endregion

        Assert.Equal("pi / 6 + 2 * k * pi", sum);
        Assert.Equal("-k", negated);
        Assert.Equal("x - 3 * k", signs);
        Assert.Equal("sqrt(8 * k * pi)", root);
        Assert.Equal("(x - (k + 1)) / (x * k)", nested.ToString());
        Assert.Equal(nested, back, ExpressionComparer);
    }

    [Fact]
    public void ExamplesInTheXmlDocumentation()
    {
        var x = Expression.Variable("x");
        var y = Expression.Variable("y");
        Expression f = x * x - 4;
        Assert.Equal([-2, 2], f.Solve(x).Solutions.Select(s => s.Evaluate()).Order());
        Assert.Equal(5, f.Evaluate(x.Is(3)));
        Assert.Equal(7, (3 * x + 1).Evaluate(x.Is(2)));
        var third = Expression.Constant(new Rational(1, 3));
        Assert.Equal((Expression)1, (3 * third).Simplify());
        var exp = Expression.Exp(2 * x);
        Assert.Equal((2 * Expression.Exp(2 * x)).ToString(), exp.Differentiate(x).Simplify().ToString());
        Assert.Equal(Expression.Cos(x).ToString(), Expression.Sin(x).Differentiate(x).Simplify().ToString());
        var two = Expression.Sqrt(2);
        Assert.Equal((Expression)2, (two * two).Simplify());
        Assert.Equal<Expression>(x, (x + x - x + 0 * x).Simplify());
        Assert.Equal(10, Expression.Parse("2x^2 - 3x + 1").Evaluate(("x", 3)));
        Assert.Equal(7, (x * x + y).Evaluate(x.Is(2), ("y", 3)));
        Assert.Equal(@"\sqrt{x + 1}", Expression.Sqrt(x + 1).ToLatex());
        Assert.Equal([2, 3], (x * x - 5 * x + 6).Solve(x).Solutions.Select(s => s.Evaluate()).Order());
    }

    [Fact]
    public void FirstProgram()
    {
        #region FirstProgram
        // using AxiomSharp.Core.NumberSystems;
        // using AxiomSharp.Core.Expressions;

        // 1. Exact arithmetic: 1/3 + 1/6 is exactly 1/2, not 0.49999...
        Rational half = 1.Over(3) + 1.Over(6);
        Console.WriteLine(half);                          // 1/2

        // 2. Build a formula, then evaluate it for concrete values.
        var x = Expression.Variable("x");
        Expression f = (x + 1).Power(2);                  // (x + 1)^2

        var values = new Dictionary<string, Rational> { ["x"] = 1.Over(2) };
        Rational result = f.Evaluate(values);             // (3/2)^2 = 9/4
        Console.WriteLine(result);                        // 9/4

        // 3. Expand it symbolically; the expanded form evaluates to the same value.
        Expression expanded = f.Expand();
        Rational same = expanded.Evaluate(values);        // 9/4
        #endregion

        Assert.Equal(new Rational(1, 2), half);
        Assert.Equal(new Rational(9, 4), result);
        Assert.Equal(result, same);
    }

    [Fact]
    public void RationalSyntaxes()
    {
        #region RationalSyntaxes
        Rational three = 3;                          // integers convert implicitly
        var half = 1.Over(2);                        // fraction shorthand: 1/2
        var third = (Rational)1 / 3;                 // cast one operand, then divide exactly
        var parsed = Rational.Parse("-3/4");         // from text
        var explicitForm = 5.Over(6);       // the constructor, same normal form

        Rational sum = half + third + 1;             // operators mix with int: 11/6
        var x = Expression.Variable("x");
        var f = 1.Over(2) * x * x + 3 * x;           // rationals and ints go straight into formulas
        #endregion

        Assert.Equal(new Rational(3), three);
        Assert.Equal(new Rational(1, 2), half);
        Assert.Equal(new Rational(1, 3), third);
        Assert.Equal(new Rational(-3, 4), parsed);
        Assert.Equal((Rational)5 / 6, explicitForm);
        Assert.Equal(11.Over(6), sum);               // 1/2 + 1/3 + 1 = 3/6 + 2/6 + 6/6
        Assert.Equal(new Rational(1, 2), (-1).Over(-2));
        Assert.Equal((-1).Over(2), -1.Over(2));
        Assert.Throws<DivideByZeroException>(() => 1.Over(0));
        Assert.Equal(new Rational(8), f.Evaluate(x.Is(2)));    // 1/2 · 2² + 3 · 2 = 2 + 6
    }

    [Fact]
    public void RationalLowestTerms()
    {
        #region RationalLowestTerms
        var a = (-6).Over(8);                 // sign moves to the numerator, then gcd 2 is cancelled
        var b = (-3).Over(4);

        bool same = a == b;                          // true: equal values have equal representations
        var parsed = Rational.Parse("10/4");         // 5/2

        var fromDecimal = Rational.FromDecimal(0.1m);   // exactly 1/10
        var fromDouble = Rational.FromDouble(0.1);      // continued fraction, tolerance 1e-15
        #endregion

        Assert.True(same);
        Assert.Equal(new BigInteger(-3), a.Numerator);
        Assert.Equal(new BigInteger(4), a.Denominator);
        Assert.Equal(new Rational(5, 2), parsed);
        Assert.Equal(new Rational(1, 10), fromDecimal);
        Assert.Equal(new Rational(1, 10), fromDouble);
    }

    [Fact]
    public void RationalRounding()
    {
        #region RationalRounding
        var x = (-5).Over(2);                       // -2.5

        Rational floor = Rational.Floor(x);                // -3
        Rational ceiling = Rational.Ceiling(x);            // -2
        Rational truncate = Rational.Truncate(x);          // -2  (toward zero)
        Rational toEven = Rational.Round(x);               // -2  (MidpointRounding.ToEven is the default)
        Rational away = Rational.Round(x, MidpointRounding.AwayFromZero);   // -3

        string mixed = 7.Over(3).ToString("M");   // "2 1/3"
        #endregion

        Assert.Equal(new Rational(-3), floor);
        Assert.Equal(new Rational(-2), ceiling);
        Assert.Equal(new Rational(-2), truncate);
        Assert.Equal(new Rational(-2), toEven);
        Assert.Equal(new Rational(-3), away);
        Assert.Equal("2 1/3", mixed);
    }

    [Fact]
    public void TinyRoots()
    {
        #region TinyRoots
        Rational tiny = 2 * Rational.Pow(10, -80);
        Rational root = RationalMath.Sqrt(tiny);            // 1.414213562...e-40 with 30 significant digits
        #endregion

        Assert.True(Rational.Abs(root * root / tiny - 1) < Rational.Pow(10, -29));
    }

    [Fact]
    public void RationalDefaultIsZero()
    {
        #region RationalDefaultIsZero
        Rational unset = default;                      // zero-filled memory reads as 0/1
        Rational[] table = new Rational[3];            // { 0, 0, 0 }, ready to use
        table[1] += 1.Over(2);                         // 1/2

        bool isZero = unset == Rational.Zero;          // true, same hash code too
        // A zero denominator written by hand is still rejected:
        Assert.Throws<DivideByZeroException>(() => new Rational(1, 0));
        #endregion

        Assert.True(isZero);
        Assert.Equal(Rational.Zero.GetHashCode(), unset.GetHashCode());
        Assert.Equal(BigInteger.One, unset.Denominator);
        Assert.Equal(new Rational[] { 0, 1.Over(2), 0 }, table);
        Assert.Equal(0.0, unset.ToDouble());
        Assert.Equal("0", unset.ToString());
        Assert.Equal(Rational.One, unset + 1);
    }

    [Fact]
    public void ComplexArithmetic()
    {
        #region ComplexArithmetic
        var z1 = new ComplexOf<Rational>(1, 2);      // 1 + 2i
        var z2 = new ComplexOf<Rational>(3, -1);     // 3 - i

        ComplexOf<Rational> product = z1 * z2;                 // (3 + 2) + (-1 + 6)i = 5 + 5i
        ComplexOf<Rational> quotient = z1 / z2;                // (1 + 2i)(3 + i) / 10 = 1/10 + 7/10 i
        ComplexOf<Rational> iSquared = ComplexOf<Rational>.I * ComplexOf<Rational>.I;   // -1, exactly
        ComplexOf<Rational> conj = z1.Conjugate();             // 1 - 2i
        #endregion

        Assert.Equal(new ComplexOf<Rational>(new Rational(5), new Rational(5)), product);
        Assert.Equal(new ComplexOf<Rational>(new Rational(1, 10), new Rational(7, 10)), quotient);
        Assert.Equal(new ComplexOf<Rational>(Rational.NegativeOne), iSquared);
        Assert.Equal(new ComplexOf<Rational>(new Rational(1), new Rational(-2)), conj);
    }

    [Fact]
    public void FixedPointMoney()
    {
        #region FixedPointMoney
        // Two decimal places, stored as the integer number of cents.
        var price = FixedPoint64.FromDecimal(19.99m, 2);
        var quantity = FixedPoint64.FromInt64(3, 2);

        FixedPoint64 total = price * quantity;       // 59.97, no binary rounding error
        decimal asDecimal = total.ToDecimal();       // 59.97m
        long cents = total.RawValue;                 // 5997

        // Operands must use the same number of decimal places:
        var mills = FixedPoint64.FromDecimal(1m, 3);
        Assert.Throws<InvalidOperationException>(() => price + mills);
        #endregion

        Assert.Equal(59.97m, asDecimal);
        Assert.Equal(5997L, cents);
    }

    [Fact]
    public void ExpressionParse()
    {
        #region ExpressionParse
        var f = Expression.Parse("x^2 sin x + 0.5");        // juxtaposition multiplies, decimals stay exact
        var g = Expression.Parse("sin 2x cos x");           // sin(2x) cos(x)
        var latex = f.ToLatex();
        var value = Expression.Parse("|1 - 3/2| + 2^3^2").Evaluate();   // 1/2 + 2^9
        bool ok = Expression.TryParse("(x + 1", out _);     // false: ')' is missing
        #endregion

        Assert.Equal(new[] { "x" }, f.GetVariables().ToArray());
        Assert.Contains("\\sin", latex, StringComparison.Ordinal);
        Assert.Equal(Rational.Parse("1025/2"), value);
        Assert.False(ok);
        Assert.Equal(Expression.Sin(2 * Expression.Variable("x")) * Expression.Cos(Expression.Variable("x")), g, ExpressionComparer);
    }

    [Fact]
    public void ExactValues()
    {
        #region ExactValues
        var root = Expression.Parse("sqrt(8) + sqrt(2)^3").Simplify();   // 2√2 + 2√2
        var angle = Expression.Parse("sin(pi/6) + cos(3pi/4)").Simplify();   // 1/2 - √2/2
        var cube = Expression.Parse("(x + 1)^5").Expand().Simplify();     // x^5 + 5x^4 + 10x^3 + 10x^2 + 5x + 1
        var inverse = Expression.Parse("arccos(-1/2)").Simplify();          // 2π/3
        var nested = Expression.Parse("sqrt(5 + 2 sqrt(6))").Simplify();   // √3 + √2
        #endregion

        Assert.Equal("4 * sqrt(2)", root.ToString());
        Assert.Equal(0.5 - Math.Sqrt(2) / 2, angle.Evaluate(20).ToDouble(), 12);
        Assert.Equal(new Rational(243), cube.Evaluate(Expression.Variable("x").Is(2)));
        // cos(2π/3) = -1/2, and (√3 + √2)² = 5 + 2√6
        Assert.Equal("2/3 * pi", inverse.ToString());
        Assert.Equal("sqrt(3) + sqrt(2)", nested.ToString());
    }

    private static readonly IEqualityComparer<Expression> ExpressionComparer =
        EqualityComparer<Expression>.Create((a, b) => a?.ToString() == b?.ToString(), e => e.ToString().GetHashCode(StringComparison.Ordinal));

    [Fact]
    public void ExpressionBuildEvaluate()
    {
        #region ExpressionBuildEvaluate
        var x = Expression.Variable("x");
        Expression f = x * x + 2 * x - 3;               // operators build a tree, nothing is computed yet

        var at5 = new Dictionary<string, Rational> { ["x"] = 5 };
        Rational value = f.Evaluate(at5);               // 25 + 10 - 3 = 32

        var variables = f.GetVariables();               // { "x" }
        string text = f.ToString("G");                  // x * x + 2 * x - 3, only the brackets it needs
        #endregion

        Assert.Equal(new Rational(32), value);
        Assert.Equal(["x"], variables.ToArray());
        Assert.Equal("x * x + 2 * x - 3", text);
    }

    [Fact]
    public void ExpressionSimplifyExpand()
    {
        #region ExpressionSimplifyExpand
        var x = Expression.Variable("x");

        Expression messy = (x * 1 + 0) + 2 * 3;              // x*1 + 0 + 6
        Expression simple = messy.Simplify();                // (x + 6): identities and constant folding

        Expression square = (x + 1).Power(2);                // (x + 1)^2
        Expression expanded = square.Expand();               // x^2 + 2*(x*1) + 1^2 : binomial theorem
        Expression collected = expanded.Simplify();          // x^2 + 2x + 1 : like terms and factors are collected

        Expression sum = (x + x + 3 * x).Simplify();         // 5x
        Expression product = (x * x * x).Simplify();         // x^3
        #endregion

        Assert.Equal("x + 6", simple.ToString("G"));
        Assert.Equal("x^2 + 2 * x + 1", collected.ToString("G"));
        Assert.Equal("5 * x", sum.ToString("G"));
        Assert.Equal("x^3", product.ToString("G"));
        Assert.Equal(new Rational(16), expanded.Evaluate(new Dictionary<string, Rational> { ["x"] = new Rational(3) }));
    }

    [Fact]
    public void VisitorNodeCount()
    {
        #region VisitorNodeCount
        // Count the nodes of an expression tree with a visitor.
        var x = Expression.Variable("x");
        Expression tree = (x + 1) * (x - 1);

        int count = tree.Accept(new NodeCounter());     // *, +, x, 1, -, x, 1  ->  7
        #endregion

        Assert.Equal(7, count);
    }

    #region NodeCounterClass
    private sealed class NodeCounter : ExpressionVisitor<int>
    {
        public override int VisitConstant(ConstantExpression e) => 1;
        public override int VisitVariable(VariableExpression e) => 1;
        public override int VisitAdd(AddExpression e) => 1 + e.Left.Accept(this) + e.Right.Accept(this);
        public override int VisitSubtract(SubtractExpression e) => 1 + e.Left.Accept(this) + e.Right.Accept(this);
        public override int VisitMultiply(MultiplyExpression e) => 1 + e.Left.Accept(this) + e.Right.Accept(this);
    }
    #endregion

    [Fact]
    public void SolveEquations()
    {
        #region SolveEquations
        var x = Expression.Variable("x");
        var solver = new EquationSolver();

        // Every expression f is the equation f = 0.
        var linear = solver.Solve(2 * x + 4, x);                   // x = -2
        var quadratic = solver.Solve(x * x - 5 * x + 6, x);        // x = 2 and x = 3 (exact rationals)
        var irrational = solver.Solve(x * x - 8, x);               // x = ±2 sqrt(2), kept symbolic
        var complex = solver.Solve(x * x + 4, x);                  // x = ±2i  (i is the variable "i")
        var cubic = solver.Solve(x * x * x - 6 * x * x + 11 * x - 6, x);   // 1, 2, 3 by the rational root theorem

        string roots = string.Join(", ", irrational.Solutions.Select(s => s.ToString("G")));  // (2 * (2^(1/2))), (-(2 * (2^(1/2))))
        Rational approx = irrational.Solutions[0].Evaluate(new Dictionary<string, Rational>());   // 2.828427...
        #endregion

        Assert.Equal(new Rational(-2), linear.Solutions[0].Evaluate(new Dictionary<string, Rational>()));
        Assert.Equal(SolutionMethod.QuadraticFormula, quadratic.Method);
        Assert.Equal([new Rational(2), new Rational(3)],
            quadratic.Solutions.Select(s => s.Evaluate(new Dictionary<string, Rational>())).OrderBy(v => v).ToArray());
        Assert.Equal("2 * sqrt(2), -2 * sqrt(2)", roots);
        Assert.True(Rational.Abs(approx * approx - 8) < new Rational(1, 1_000_000_000_000L));
        Assert.Equal("2 * i", complex.Solutions[0].ToString("G"));
        Assert.Equal(3, cubic.Solutions.Length);
    }

    [Fact]
    public void SolveLambertW()
    {
        #region LambertW
        var x = Expression.Variable("x");
        var solver = new EquationSolver();

        Rational omega = RationalMath.LambertW(1, 30);                  // 0.567143290409783872999968662210...
        Rational lower = RationalMath.LambertWm1(new Rational(-1, 4), 30);   // -2.15329236411...

        var two = solver.Solve(x * Expression.Exp(x) + Expression.Constant(new Rational(1, 4)), x);  // W-1(-1/4), W0(-1/4)
        var mixed = solver.Solve(Expression.Exp(x) + x - 2, x);         // 2 - W0(e^2)
        var power = solver.Solve(Expression.Pow(x, x) - 4, x);          // 2

        // Letters are parameters: each solution carries the conditions on them.
        var a = Expression.Variable("a");
        var general = solver.Solve(x * Expression.Exp(x) - a, x);       // W-1(a) and W0(a)
        var conditions = general.RequirementsOf(general.Solutions[0]);  // a >= -1/e and a < 0
        #endregion

        Assert.True(Rational.Abs(omega * RationalMath.Exp(omega, 40) - 1) < new Rational(1, 1_000_000_000_000L));
        Assert.True(lower < -2);
        Assert.Equal(["lambertwm(-1/4)", "lambertw(-1/4)"], two.Solutions.Select(s => s.ToString()));
        Assert.Contains("lambertw(", mixed.Solutions[0].ToString());
        Assert.Equal("2", power.Solutions.Single().ToString());
        Assert.Equal(["lambertwm(a)", "lambertw(a)"], general.Solutions.Select(s => s.ToString()));
        Assert.Equal(2, conditions.Length);
    }

    [Fact]
    public void SolveFunctionEquations()
    {
        #region SolveFunctionEquations
        var x = Expression.Variable("x");
        var solver = new EquationSolver();
        var sin = Fn.Sin(x);
        var ex = Fn.Exp(x);

        // 2 sin^2 x - sin x - 1 = 0: t = sin x gives t = 1 or t = -1/2
        //   x = pi/2 + 2k pi,  x = -pi/6 + 2k pi,  x = 7pi/6 + 2k pi   (k an integer)
        var trig = solver.Solve(2 * sin * sin - sin - 1, x);

        // (e^x)^2 - 3 e^x + 2 = 0: t = e^x gives t = 1 or t = 2, so x = 0 or x = ln 2
        var exponential = solver.Solve(ex * ex - 3 * ex + 2, x);

        // sqrt(x + 1) = 3: x + 1 = 9
        var root = solver.Solve(Fn.Sqrt(x + 1) - 3, "x");                         // x = 8

        // sin x = x/2 has no closed form: numerical roots
        var numeric = solver.Solve(sin - x / 2, x, EquationSolver.SolutionGoal.NumericalSolution);   // -1.8955, 0, 1.8955
        #endregion

        var ctx = EvaluationContext.Empty.WithDigits(30);
        var pi = RationalMath.Pi(30);
        var tol = new Rational(1, 1_000_000_000_000_000L);
        Assert.Equal(3, trig.Solutions.Length);
        Assert.Contains("k", trig.Conditions!.Keys);
        var trigValues = trig.Solutions.Select(s => s.Evaluate(ctx.With("k", Rational.Zero))).ToList();
        foreach (var expected in new[] { pi / 2, -pi / 6, 7 * pi / 6 })
        {
            Assert.Contains(trigValues, v => Rational.Abs(v - expected) < tol);
        }

        var expValues = exponential.Solutions.Select(s => s.Evaluate(ctx)).OrderBy(v => v).ToList();
        Assert.Equal(Rational.Zero, expValues[0]);
        Assert.True(Rational.Abs(expValues[1] - RationalMath.Ln(new Rational(2), 30)) < tol);
        Assert.Equal(new Rational(8), root.Solutions.Single().Evaluate(ctx));
        Assert.False(numeric.IsExact);
        Assert.Equal(3, numeric.Solutions.Length);
        Assert.Contains(numeric.Solutions, s => s.Evaluate(ctx).IsZero);
    }

    [Fact]
    public void SolveRationalInFunctions()
    {
        #region SolveRationalInFunctions
        var x = Expression.Variable("x");
        var solver = new EquationSolver();

        // t = sqrt x: 1/(t + 1) = 1/3 gives t = 2, so x = 4
        var root = solver.Solve(1 / (Fn.Sqrt(x) + 1) - new Rational(1, 3), x);

        // t = e^x: 1/(t + 1) = 1/3 gives t = 2, so x = ln 2
        var exponential = solver.Solve(1 / (Fn.Exp(x) + 1) - new Rational(1, 3), x);

        // 1/sin x + 1/cos x = 0: x = -pi/4 + k pi
        var angles = solver.Solve(1 / Fn.Sin(x) + 1 / Fn.Cos(x), x);
        #endregion

        var ctx = EvaluationContext.Empty.WithDigits(30).With("k", Rational.Zero);
        var tol = new Rational(1, 1_000_000_000_000_000L);
        Assert.Equal(new Rational(4), root.Solutions.Single().Evaluate(ctx));
        Assert.True(Rational.Abs(exponential.Solutions.Single().Evaluate(ctx) - RationalMath.Ln(new Rational(2), 30)) < tol);
        Assert.True(Rational.Abs(angles.Solutions.Single().Evaluate(ctx) + RationalMath.Pi(30) / 4) < tol);
    }

    [Fact]
    public void SolveShiftedAngles()
    {
        #region SolveShiftedAngles
        var x = Expression.Variable("x");
        var solver = new EquationSolver();

        // x = pi/4 - 1/2 + k pi
        var shifted = solver.Solve(Fn.Sin(x + 1) - Fn.Cos(x), x);

        // x = pi/3 + k pi
        var third = solver.Solve(Fn.Sin(x + Expression.Pi / 3) - Fn.Sin(x), x);
        #endregion

        var ctx = EvaluationContext.Empty.WithDigits(30).With("k", Rational.Zero);
        var pi = RationalMath.Pi(30);
        var tol = new Rational(1, 1_000_000_000_000_000L);
        Assert.True(Rational.Abs(shifted.Solutions.Single().Evaluate(ctx) - (pi / 4 - new Rational(1, 2))) < tol);
        var turns = (third.Solutions.Single().Evaluate(ctx) - pi / 3) / pi;       // any member of pi/3 + k pi
        Assert.True(Rational.Abs(turns - Rational.Floor(turns + new Rational(1, 2))) < tol);
    }

    [Fact]
    public void SolveParameterFamilies()
    {
        #region SolveParameterFamilies
        var x = Expression.Variable("x");
        var a = Expression.Variable("a");
        var solver = new EquationSolver();

        // four families; Requirements: -1 <= a <= 1 and a radicand >= 0 for each pair
        var squares = solver.Solve(Fn.Sin(x * x) - a, x);
        #endregion

        var half = EvaluationContext.Empty.WithDigits(30).With("a", new Rational(1, 2)).With("k", Rational.Zero);
        var tooLarge = EvaluationContext.Empty.WithDigits(30).With("a", new Rational(2)).With("k", Rational.Zero);
        Assert.Equal(4, squares.Solutions.Length);
        Assert.All(squares.Requirements, r => Assert.True(r.Condition.Holds(half)));
        Assert.Contains(squares.Requirements, r => r.Reason.Contains("at most 1") && !r.Condition.Holds(tooLarge));
    }

    [Fact]
    public void SolveRadicalEquations()
    {
        #region SolveRadicalEquations
        var x = Expression.Variable("x");
        var solver = new EquationSolver();

        // x + 1 = (x - 1)^2 gives 0 and 3; at x = 0 the two sides are 1 and -1, so only 3 remains
        var plain = solver.Solve(Fn.Sqrt(x + 1) - (x - 1), x);

        // t = e^x: sqrt(t + 1) = t - 1 gives t = 3, so x = ln 3
        var exponential = solver.Solve(Fn.Sqrt(Fn.Exp(x) + 1) - (Fn.Exp(x) - 1), x);
        #endregion

        var ctx = EvaluationContext.Empty.WithDigits(30);
        var tol = new Rational(1, 1_000_000_000_000_000L);
        Assert.Equal(new Rational(3), plain.Solutions.Single().Evaluate(ctx));
        Assert.True(Rational.Abs(exponential.Solutions.Single().Evaluate(ctx) - RationalMath.Ln(new Rational(3), 30)) < tol);
    }

    [Fact]
    public void SolveRationalPowers()
    {
        #region SolveRationalPowers
        var x = Expression.Variable("x");
        var a = Expression.Variable("a");
        var solver = new EquationSolver();

        // t = x^(1/3): t^2 - t = 1, so x = t^3 = 2 + sqrt 5 or 2 - sqrt 5
        var powers = solver.Solve(Expression.Pow(x, new Rational(2, 3)) - Expression.Pow(x, new Rational(1, 3)) - 1, x);

        // t = sqrt x: t^2 + t = a, so x = (sqrt(4a + 1) - 1)^2 / 4 with conditions on a
        var letter = solver.Solve(a / (x + Fn.Sqrt(x)) - 1, x);
        var conditions = letter.RequirementsOf(letter.Solutions[0]);
        #endregion

        var ctx = EvaluationContext.Empty.WithDigits(30);
        var tol = new Rational(1, 1_000_000_000_000_000L);
        var root = RationalMath.Sqrt(5, 30);
        Assert.Equal(2, powers.Solutions.Length);
        Assert.All(powers.Solutions, s => Assert.True(Rational.Abs(Rational.Abs(s.Evaluate(ctx) - 2) - root) < tol));

        // a = 6: t = 2, x = 4
        Assert.Equal(new Rational(4), letter.Solutions.Single().Evaluate(ctx.With("a", new Rational(6))));
        Assert.True(conditions.All(c => c.Condition.Holds(ctx.With("a", new Rational(6)))));
    }

    [Fact]
    public void SolveTwoRadicalEquations()
    {
        #region SolveTwoRadicalEquations
        var x = Expression.Variable("x");
        var solver = new EquationSolver();

        // eliminating both roots gives x = 4
        var squares = solver.Solve(Fn.Sqrt(x + 5) - Fn.Sqrt(x) - 1, x);

        // a square root and a cube root: (x - 4)(x^2 - 21x + 900) = 0, so again x = 4
        var mixed = solver.Solve(Fn.Sqrt(x) + Expression.Pow(x + 4, new Rational(1, 3)) - 4, x);

        // the only candidate 9/16 does not satisfy the equation: no real solution
        var none = solver.Solve(Fn.Sqrt(x + 1) - Fn.Sqrt(x) - 2, x);
        #endregion

        var ctx = EvaluationContext.Empty.WithDigits(30);
        Assert.Equal(new Rational(4), squares.Solutions.Single().Evaluate(ctx));
        Assert.Equal(new Rational(4), mixed.Solutions.Single().Evaluate(ctx));
        Assert.Empty(none.Solutions);
        Assert.True(none.IsExact);
    }

    [Fact]
    public void SolveRequirementsPerSolution()
    {
        #region SolveRequirementsPerSolution
        var x = Expression.Variable("x");
        var a = Expression.Variable("a");

        // four families, each real only while its own radicand is non-negative
        var result = new EquationSolver().Solve(Fn.Sin(x * x) - a, x);
        var needed = result.Solutions.Select(result.RequirementsOf).ToList();
        #endregion

        // at a = -1/2 and k = 0 the radicands are arcsin a = -pi/6 < 0 (two families) and pi + pi/6 > 0 (the other two)
        var at = EvaluationContext.Empty.WithDigits(30).With("a", new Rational(-1, 2)).With("k", Rational.Zero);
        Assert.Equal(4, needed.Count);
        Assert.Equal(2, needed.Count(own => own.All(r => r.Condition.Holds(at))));
    }

    [Fact]
    public void SolveEqualWaves()
    {
        #region SolveEqualWaves
        var x = Expression.Variable("x");

        // sin(2x + 2) = sin(-x): x = (2k pi - 2)/3 and x = pi - 2 + 2k pi
        var f = Fn.Sin(2 * (x + 1)) + Fn.Sin(x);
        var result = new EquationSolver().Solve(f, x);
        #endregion

        var at = EvaluationContext.Empty.WithDigits(30).With("k", new Rational(2));
        var tol = new Rational(1, 1_000_000_000_000_000L);
        Assert.Equal(2, result.Solutions.Length);
        Assert.All(result.Solutions, s => Assert.True(Rational.Abs(f.Evaluate(at.With("x", s.Evaluate(at)))) < tol));
    }

    [Fact]
    public void SolveSubstitutedEquations()
    {
        #region SolveSubstitutedEquations
        var x = Expression.Variable("x");
        var solver = new EquationSolver();
        var sin = Fn.Sin(x);
        var cos = Fn.Cos(x);

        // 4^x = (2^x)^2: t = 2^x gives t = 1 or t = 2, so x = 0 or x = 1
        var powers = solver.Solve(Expression.Pow(4, x) - 3 * Expression.Pow(2, x) + 2, x);

        // e^(-x) = 1/e^x: t - 4/t - 3 = 0 gives t = 4 (t = -1 is no power of e), so x = ln 4
        var reciprocal = solver.Solve(Fn.Exp(x) - 4 * Fn.Exp(-x) - 3, x);

        // cosh x = (t + 1/t)/2 with t = e^x: x = ln(2 ± sqrt 3)
        var hyperbolic = solver.Solve(Fn.Cosh(x) - 2, x);

        // cos^2 = 1 - sin^2: sin x = 0 or sin x = 1
        var pythagorean = solver.Solve(cos * cos + sin - 1, x);       // 2k pi, pi + 2k pi, pi/2 + 2k pi
        #endregion

        var ctx = EvaluationContext.Empty.WithDigits(30).With("k", Rational.Zero);
        Assert.Equal([Rational.Zero, Rational.One], powers.Solutions.Select(s => s.Evaluate(ctx)).Order());
        var tol = new Rational(1, 1_000_000_000_000_000L);
        Assert.True(Rational.Abs(reciprocal.Solutions.Single().Evaluate(ctx) - RationalMath.Ln(new Rational(4), 30)) < tol);
        Assert.Equal(3, pythagorean.Solutions.Length);
        Assert.Equal(2, hyperbolic.Solutions.Length);
        Assert.All(hyperbolic.Solutions, s => Assert.True(Rational.Abs(Fn.Cosh(s).Evaluate(ctx) - 2) < tol));
    }

    [Fact]
    public void SolveAngleEquations()
    {
        #region SolveAngleEquations
        var x = Expression.Variable("x");
        var solver = new EquationSolver();

        // cos 2x = 1 - 2 sin^2 x: sin x = 1 or sin x = -1/2
        var doubled = solver.Solve(Fn.Cos(2 * x) + Fn.Sin(x), x);        // pi/2, -pi/6, 7pi/6 (+ 2k pi)

        // sin 2x = 2 sin x cos x: cos x (2 sin x - 1) = 0
        var product = solver.Solve(Fn.Sin(2 * x) - Fn.Cos(x), x);        // pi/2 + k pi, pi/6, 5pi/6 (+ 2k pi)

        // sqrt(2) sin(x - pi/4) = 0
        var diagonal = solver.Solve(Fn.Sin(x) - Fn.Cos(x), x);           // pi/4 + k pi

        // 2 sin(x + pi/3) = 1
        var shifted = solver.Solve(Fn.Sin(x) + Fn.Sqrt(3) * Fn.Cos(x) - 1, x);   // -pi/6, pi/2 (+ 2k pi)
        #endregion

        var ctx = EvaluationContext.Empty.WithDigits(30).With("k", Rational.Zero);
        var tol = new Rational(1, 1_000_000_000_000_000L);
        Assert.Single(diagonal.Solutions);
        Assert.Equal(2, shifted.Solutions.Length);
        Assert.Equal(3, doubled.Solutions.Length);
        Assert.Equal(3, product.Solutions.Length);
        Assert.All(doubled.Solutions, s => Assert.True(Rational.Abs((Fn.Cos(2 * s) + Fn.Sin(s)).Evaluate(ctx)) < tol));
        Assert.All(product.Solutions, s => Assert.True(Rational.Abs((Fn.Sin(2 * s) - Fn.Cos(s)).Evaluate(ctx)) < tol));
    }

    [Fact]
    public void SolveEqualSides()
    {
        #region SolveEqualSides
        var x = Expression.Variable("x");
        var solver = new EquationSolver();

        // 4^x = 8^(x+1): 2x = 3x + 3 in base 2
        var equalBases = solver.Solve(Expression.Pow(4, x) - Expression.Pow(8, x + 1), x);                 // -3

        // 2^x = 3^(x-1): x ln 2 = (x - 1) ln 3
        var logarithms = solver.Solve(Expression.Pow(2, x) - Expression.Pow(3, x - 1), x);                // -ln 3 / (ln 2 - ln 3)

        // ln(x^2 - 2) = ln x: x^2 - 2 = x has the roots 2 and -1, only 2 has positive arguments
        var equalLogarithms = solver.Solve(Fn.Ln(x * x - 2) - Fn.Ln(x), x);                              // 2
        #endregion

        var ctx = EvaluationContext.Empty.WithDigits(30);
        var tol = new Rational(1, 1_000_000_000_000_000L);
        Assert.Equal(new Rational(-3), equalBases.Solutions.Single().Evaluate(ctx));
        var ln2 = RationalMath.Ln(new Rational(2), 30);
        var ln3 = RationalMath.Ln(new Rational(3), 30);
        Assert.True(Rational.Abs(logarithms.Solutions.Single().Evaluate(ctx) - ln3 / (ln3 - ln2)) < tol);
        Assert.Equal(new Rational(2), equalLogarithms.Solutions.Single().Evaluate(ctx));
    }

    [Fact]
    public void SolveLogarithmsWithBase()
    {
        #region SolveLogarithmsWithBase
        var x = Expression.Variable("x");

        var half = Fn.Log((1 - x) / x, 2).Solve(x);                          // 1/2
        var eight = (Fn.Log2(x) - 3).Solve(x);                               // 8
        var hundred = (Fn.Log10(x) - 2).Solve(x);                            // 100
        var four = (Fn.Log(x, 2) + Fn.Log(x - 2, 2) - 3).Solve(x);           // 4; -2 is rejected
        var all = (Fn.Ln(x * x) - 2 * Fn.Ln(x)).Solve(x);                    // Identity: every x > 0
        #endregion

        Assert.Equal(Rational.Half, half.Solutions.Single().Evaluate(EvaluationContext.Empty));
        Assert.Equal(new Rational(4), four.Solutions.Single().Evaluate(EvaluationContext.Empty));
        Assert.Contains(four.TransformationSteps, s => s.StartsWith("Discard x = -2", StringComparison.Ordinal));
        Assert.Equal(SolutionMethod.Identity, all.Method);
        Assert.Single(all.Requirements);                                     // x > 0 implies x x > 0
        Assert.Equal(new Rational(8), eight.Solutions.Single().Evaluate(EvaluationContext.Empty));
        Assert.Equal(new Rational(100), hundred.Solutions.Single().Evaluate(EvaluationContext.Empty));
    }

    [Fact]
    public void SolveLogarithmPlusLinear()
    {
        #region SolveLogarithmPlusLinear
        var x = Var.New();
        var w = (Fn.Ln(x) + x - 3).Solve(x);                                 // W(e^3)
        var open = (Fn.Ln(x) + Fn.Sin(x) + x * x - 3).Solve(x);              // a root, but no closed form
        #endregion

        Assert.Equal(SolutionMethod.LambertW, w.Method);
        Assert.Equal(SolutionMethod.RootsIsolated, open.Method);
        Assert.Empty(open.Solutions);
    }

    [Fact]
    public void SolveSquaredLogarithm()
    {
        #region SolveSquaredLogarithm
        var x = Var.New();
        var both = (Fn.Log2(x) * Fn.Log2(x) - 4).Solve(x);                   // 4 and 1/4
        #endregion

        Assert.Equal([new Rational(4), new Rational(1, 4)], both.Solutions.Select(r => r.Evaluate(EvaluationContext.Empty)));
    }

    [Fact]
    public void SolveLogarithmOfQuotient()
    {
        #region SolveLogarithmOfQuotient
        var x = Var.New();
        var y = Var.New();
        var below = InequalitySolver.Solve(Fn.Ln((1 - x) / x), InequalityKind.Greater, 0, x).Solution;   // (0, 1/2)
        var pair = new EquationSolver().SolveSystem([Fn.Log2(x) + Fn.Log2(y) - 3, x - y - 2], VariableList.Of(x, y));  // 4, 2
        #endregion

        Assert.Equal("(0, 1/2)", below.ToString());
        Assert.Equal([new Rational(4), new Rational(2)], pair.Solutions.Select(v => v.Evaluate(EvaluationContext.Empty)));
    }

    [Fact]
    public void SolveAsWritten()
    {
        #region SolveAsWritten
        var x = Var.New();
        var one = ((x + 3) * (x - 1) + Fn.Ln(x) - Fn.Ln(x)).Solve(x);        // 1; -3 is discarded
        var nonZero = (x / x - 1).Solve(x);                                  // every x != 0
        #endregion

        Assert.Equal(Expression.Constant(1), Assert.Single(one.Solutions));
        Assert.Equal(SolutionMethod.Identity, nonZero.Method);
        Assert.Single(nonZero.Requirements);
    }

    [Fact]
    public void SimplifyLogarithms()
    {
        #region SimplifyLogarithms
        Expression Ln(int n) => Fn.Ln(Expression.Constant(n));

        var zero = (Ln(6) - Ln(2) - Ln(3)).Simplify();             // 0
        var shorter = (Ln(8) + Ln(3) - 3 * Ln(2)).Simplify();      // ln 3
        var kept = (Ln(12) - Ln(2)).Simplify();                    // stays
        var two = (Fn.Log(4, 6) + Fn.Log(9, 6)).Simplify();        // 2
        var gone = (1 / Ln(2) - 2 / (2 * Ln(2))).Simplify();       // 0
        #endregion

        Assert.True(zero.IsZero);
        Assert.Equal(Ln(3), shorter);
        Assert.Equal(Ln(12) - Ln(2), kept);
        Assert.Equal(Expression.Constant(2), two);
        Assert.True(gone.IsZero);
    }

    [Fact]
    public void SolveLogarithmEquations()
    {
        #region SolveLogarithmEquations
        var x = Expression.Variable("x");
        var solver = new EquationSolver();

        // ln x^2 = 2 ln|x|, and ln x needs x > 0: 3 ln x = 3
        var power = solver.Solve(Fn.Ln(x * x) + Fn.Ln(x) - 3, x);                    // e

        // x (x - 1) = 2: the root -1 makes ln x undefined
        var product = solver.Solve(Fn.Ln(x) + Fn.Ln(x - 1) - Fn.Ln(2), x);          // 2
        #endregion

        var ctx = EvaluationContext.Empty.WithDigits(30);
        var tol = new Rational(1, 1_000_000_000_000_000L);
        Assert.True(Rational.Abs(power.Solutions.Single().Evaluate(ctx) - RationalMath.Exp(Rational.One, 30)) < tol);
        Assert.Equal(new Rational(2), product.Solutions.Single().Evaluate(ctx));
    }

    [Fact]
    public void SolveRestrictedFamilies()
    {
        #region SolveRestrictedFamilies
        var x = Expression.Variable("x");

        // x^2 = pi/6 + 2k pi or 5 pi/6 + 2k pi: real for k >= 0 only
        var squares = new EquationSolver().Solve(Fn.Sin(x * x) - new Rational(1, 2), x);
        #endregion

        Assert.Equal(4, squares.Solutions.Length);
        Assert.NotEmpty(squares.Requirements);
        var ctx = EvaluationContext.Empty.WithDigits(30).With("k", new Rational(3));
        var tol = new Rational(1, 1_000_000_000_000_000L);
        Assert.All(squares.Solutions, s =>
            Assert.True(Rational.Abs(Fn.Sin(s * s).Evaluate(ctx) - new Rational(1, 2)) < tol));
    }

    [Fact]
    public void SolveProductsAndRanges()
    {
        #region SolveProductsAndRanges
        var x = Var.New();

        var product = (x * Fn.Sin(x)).EqualTo(0).Solve(x);        // {2kπ, π + 2kπ}
        var unreached = Fn.Erf(x).EqualTo(1).Solve(x);            // ∅
        var reciprocal = Fn.Exp(1 / x).EqualTo(1).Solve(x);       // ∅
        var half = Fn.Sqrt(x * x).EqualTo(x).Solve(x);            // [0, ∞)
        var squares = Fn.Sin(1 / (x * x)).EqualTo(0).Solve(x);    // ±sqrt(1/(2(k+1)π)), ±sqrt(1/(π + 2kπ)), k ≥ 0
        #endregion

        Assert.Equal(2, product.Families.Length);
        Assert.True(unreached.Solution.IsEmpty);
        Assert.True(reciprocal.Solution.IsEmpty);
        Assert.Equal("[0, ∞)", half.ToString());
        Assert.Equal(4, squares.Families.Length);
        Assert.NotEmpty(squares.Requirements);
    }

    [Fact]
    public void SolveWithSteps()
    {
        #region SolveWithSteps
        var x = Expression.Variable("x");
        var solver = new EquationSolver();

        // Steps.Capture records every step of the computation as a worked solution.
        Solution<EquationSolver.SolutionResult> worked = Steps.Capture(() => solver.Solve(x * x - 5 * x + 6, x));

        Derivation steps = worked.Steps;
        string text = steps.ToString();
        // 1. Write the equation as a polynomial of degree 2 in x [normal form]: ...
        // 2. Discriminant D = b^2 - 4ac [quadratic formula]: 1
        // 3. D > 0 is a perfect square: two rational roots [quadratic formula]

        // The same simplification rules are reported when Simplify runs inside a capture:
        var simplification = Steps.Capture(() => (x + x + 3).Simplify());
        #endregion

        Assert.Contains("quadratic formula", text);
        Assert.Equal(2, worked.Value.Solutions.Length);
        Assert.Contains(simplification.Steps, s => s.Rule == "collect like terms");
    }

    [Fact]
    public void SimplificationEngineRules()
    {
        #region SimplificationEngineRules
        var x = Expression.Variable("x");
        var engine = SimplificationEngine.CreateDefault();     // standard algebraic rules, applied by priority

        Expression input = (x + x) * 1 + 0;
        SimplificationResult result = engine.SimplifyWithDetails(input);

        Expression simplified = result.SimplifiedExpression;   // 2 * x
        int steps = result.StepsApplied;
        bool traced = result.TraceLog.Count > 0;               // every rule application is logged
        #endregion

        Assert.Equal("2 * x", simplified.ToString("G"));
        Assert.Equal(3, steps);
        Assert.True(traced);
    }

    [Fact]
    public void RewriterSubstitution()
    {
        #region RewriterSubstitution
        var x = Expression.Variable("x");
        Expression f = x * x + 1;

        // Replace every x by (y + 1):  a rewriter is a visitor that returns expressions.
        Expression g = f.Accept(new Substitute("x", Expression.Variable("y") + 1));
        #endregion

        Assert.Equal("(y + 1) * (y + 1) + 1", g.ToString("G"));
    }

    #region SubstituteClass
    private sealed class Substitute(string name, Expression replacement) : ExpressionRewriter
    {
        public override Expression VisitVariable(VariableExpression e) => e.Name == name ? replacement : e;
    }
    #endregion

    // Not included in the documentation: pins the documented limitations so that the pages are
    // revisited when the behaviour changes.
    [Fact]
    public void KnownLimitations()
    {
        var x = Expression.Variable("x");
        var none = new Dictionary<string, Rational>();

        // sqrt, abs and pi are evaluable; the complex magnitude works
        Assert.Equal(new Rational(2), Expression.Sqrt(new Rational(4)).Evaluate(none));
        Assert.True(Rational.Abs(Expression.Pi.Evaluate(none) - new Rational(314159265358979L, 100000000000000L)) < new Rational(1, 100000000000000L));
        Assert.Equal(new Rational(5), new ComplexOf<Rational>(new Rational(3), new Rational(4)).Magnitude);

        // records print through ToString("G")
        Assert.Equal("x + 1", (x + 1).ToString());
        Assert.Equal("2 * x", (x + x).Simplify().ToString("G"));
        Assert.Equal(1, default(FixedPoint32).ScaleFactor);

        // Rounding is half away from zero; Pi/E are exact to the requested digits
        Assert.Equal("3141592653589793238462643383280", FixedPoint128.Pi(30).RawValue.ToString());
        Assert.Equal("3.141592653589793238462643383280", FixedPoint128.Pi(30).ToString(null, System.Globalization.CultureInfo.InvariantCulture));
        Assert.Equal("-1.24", FixedPoint64.FromDecimal(-1.235m, 3).Round(2).ToString(null, System.Globalization.CultureInfo.InvariantCulture));

        // Division truncates
        Assert.Equal("0.33", (FixedPoint64.FromDecimal(1m, 2) / FixedPoint64.FromDecimal(3m, 2)).ToString(null, System.Globalization.CultureInfo.InvariantCulture));

        // A mixed equation whose root has no closed form: cos x = x/2 (single root near 1.0299) is left to the numerical goal
        Assert.Empty(new EquationSolver().Solve(Expression.Cos(x) - x / 2, "x").Solutions);
    }

    [Fact]
    public void QuinticRootOf()
    {
        #region QuinticRootOf
        var x = Expression.Variable("x");
        // x^5 - x - 1 is irreducible over Q (no rational root ±1, and it has no quadratic factor), and its Galois group S5
        // admits no solution in radicals: the roots are kept exactly as RootOf(f, k)
        var quintic = new EquationSolver().Solve(Expression.Pow(x, 5) - x - 1, "x");
        Assert.True(quintic.IsExact);
        Assert.Equal(5, quintic.Solutions.Length);
        var roots = quintic.Solutions.Cast<RootOfExpression>().ToList();
        // f' = 5x^4 - 1 has two real zeros ±5^{-1/4}, and f < 0 at both, so f has exactly one real root (index 0)
        Assert.Single(roots, r => r.IsReal);
        var real = roots[0];
        Assert.True(real.IsReal);
        Assert.Equal("RootOf(x^5 - x - 1, 0)", real.ToString());
        // value to 30 digits: f(1.1673039782614187) changes sign, the real root is 1.16730397826141868425604589985...
        var value = real.Evaluate(EvaluationContext.Empty.WithDigits(30));
        Assert.True(Rational.Abs(value - new Rational(System.Numerics.BigInteger.Parse("11673039782614186842560458998548"), System.Numerics.BigInteger.Pow(10, 31))) < Rational.Pow(10, -29));
        // exact arithmetic in Q(theta) = Q[x]/(f): theta^5 = theta + 1
        var theta = real.ToNumberFieldElement();
        Assert.Equal(theta + theta.Field.One, theta.Pow(5));
        // the four other roots are two complex-conjugate pairs; they report the imaginary unit i like all complex solutions
        Assert.All(roots.Skip(1), r => Assert.Contains("i", r.GetVariables()));
        var (z, bound) = roots[1].Approximate(25);
        Assert.True(bound < Rational.Pow(10, -25));
        Assert.True(z.Im.IsNegative);
        #endregion
    }

    [Fact]
    public void CertifiedRealRoots()
    {
        #region CertifiedRoots
        var x = Expression.Variable("x");

        var all = CertifiedRoots.Find(Fn.Exp(x) - 3 * x, x);              // {≈ 0.6190612867359451, ≈ 1.5121345516578424}
        bool none = all.IsComplete;                                       // true: there are no others
        var touching = CertifiedRoots.Find(1 - Fn.Sin(x), x, 0, 10);      // pi/2 and 5 pi/2, both with multiplicity 2
        var poles = CertifiedRoots.Find(Fn.Tan(x) - x, x, 0, 8);          // 0 (multiplicity 3), 4.4934..., 7.7252...
        var empty = CertifiedRoots.Find(Fn.Ln(x) - x, x);                 // {}: proved that ln x = x has no real solution
        #endregion

        Assert.True(none);
        Assert.Equal("{≈ 0.6190612867359451, ≈ 1.5121345516578424}", all.ToString());
        Assert.Equal([2, 2], touching.Roots.Select(r => r.Multiplicity));
        Assert.Equal((5 * Expression.Pi / 2).Evaluate(30), touching.Roots[1].Exact!.Evaluate(30));
        Assert.Equal([3, 1, 1], poles.Roots.Select(r => r.Multiplicity));
        Assert.True(empty.IsComplete && empty.Roots.IsEmpty);
    }

    [Fact]
    public void CertifiedSystems_example()
    {
        #region CertifiedSystems
        var (x, y) = (Expression.Variable("x"), Expression.Variable("y"));

        var meet = CertifiedSystems.Find([x * x + y * y - 25, y - x - 1], [x, y], -10, 10);   // (-4, -3) and (3, 4), exact
        var curves = CertifiedSystems.Find([Fn.Sin(x) - y, x * x + y * y - 1], [x, y], -2, 2); // (±0.7390851..., ±0.6736120...)
        bool complete = curves.IsComplete;                                                      // true: no other solutions in the square
        #endregion

        Assert.Equal([new Rational(3), new Rational(4)], meet.Points[1].Value.ToArray());
        Assert.True(meet.Points.All(p => p.IsExact));
        Assert.True(complete);
        Assert.Equal(0.7390851332, curves.Points[1].Value[0].ToDouble(), 9);   // x^2 + sin^2 x = 1, checked by bisection
    }

    [Fact]
    public void MixedTranscendentalEquations()
    {
        #region MixedTranscendental
        var x = Expression.Variable("x");
        var solver = new EquationSolver();

        // sin x = x: 0 is proved to be the only real root
        var unique = solver.Solve(Expression.Sin(x) - x, "x");                         // [0], IsExact = true

        // e^x + x = 1: likewise
        var increasing = solver.Solve(Expression.Exp(x) + x - 1, "x");                  // [0], IsExact = true

        // sin x = x/2: 0 is exact, the other roots +-1.8955 are numerical (IsExact = false), and there are no others (IsComplete = true)
        var mixed = solver.Solve(Expression.Sin(x) - x / 2, "x", EquationSolver.SolutionGoal.NumericalSolution);
        #endregion

        Assert.True(unique.IsExact && mixed.IsComplete);
        Assert.Equal(Expression.Constant(Rational.Zero), unique.Solutions.Single());
        Assert.True(increasing.IsExact);
        Assert.Equal(Expression.Constant(Rational.Zero), increasing.Solutions.Single());
        Assert.False(mixed.IsExact);
        Assert.Equal(3, mixed.Solutions.Length);
        Assert.Contains(Expression.Constant(Rational.Zero), mixed.Solutions);
        // Independent check of the positive root 1.89549426703398...: 2 sin r - r changes sign between 1.895494267 and 1.895494268
        var ctx = EvaluationContext.Empty.WithDigits(30);
        var positive = mixed.Solutions.Select(s => s.Evaluate(ctx)).Max();
        Rational G(Rational t) => 2 * RationalMath.Sin(t, 30) - t;
        Assert.True(G(new Rational(1895494267, 1000000000)).Numerator.Sign > 0 && G(new Rational(1895494268, 1000000000)).Numerator.Sign < 0);
        Assert.InRange(positive, new Rational(1895494267, 1000000000), new Rational(1895494268, 1000000000));
    }

    [Fact]
    public void CancelCommonFactors()
    {
        #region CancelCommonFactors
        var x = Expression.Variable("x");
        // (x^2 - 1)/(x - 1) = x + 1 and (x^2 - 1)/(x^2 + 2x + 1) = (x - 1)/(x + 1): the gcd is cancelled
        Expression a = ((x * x - 1) / (x - 1)).Simplify();
        Expression b = ((x * x - 1) / (x * x + 2 * x + 1)).Simplify();
        // (2x + 2)/(4x^2 - 4) = 1/(2x - 2) = (1/2)/(x - 1); coprime quotients stay unchanged
        Expression c = ((2 * x + 2) / (4 * x * x - 4)).Simplify();
        Expression d = ((x + 2) / (x - 1)).Simplify();
        // several variables: (x^2 - y^2)/(x^2 + 2xy + y^2) = (x - y)/(x + y)
        var y = Expression.Variable("y");
        Expression e = ((x * x - y * y) / (x * x + 2 * x * y + y * y)).Simplify();
        #endregion

        var ctx = EvaluationContext.Empty;
        foreach (var t in new Rational[] { 3, new(1, 2), -5 })
        {
            Assert.Equal(t + 1, a.Evaluate(ctx.With("x", t)));
            Assert.Equal((t - 1) / (t + 1), b.Evaluate(ctx.With("x", t)));
            Assert.Equal(Rational.One / (2 * t - 2), c.Evaluate(ctx.With("x", t)));
        }
        Assert.IsNotType<DivideExpression>(a);
        Assert.Equal("(x + 2) / (x - 1)", d.ToString("G"));
        foreach (var (xv, yv) in new (Rational, Rational)[] { (3, 1), (new(1, 2), -5) })
        {
            Assert.Equal((xv - yv) / (xv + yv), e.Evaluate(ctx.With("x", xv).With("y", yv)));
        }
    }

    [Fact]
    public void FixedPointPrecision()
    {
        #region FixedPointPrecision
        var ci = System.Globalization.CultureInfo.InvariantCulture;

        // FixedPoint128 keeps its value in a BigInteger: up to 38 decimal places.
        FixedPoint128 two = FixedPoint128.FromInt64(2, 20);
        FixedPoint128 sqrt2 = FixedPoint128.Sqrt(two);        // 1.41421356237309504880
        FixedPoint128 pi = FixedPoint128.Pi(20);              // 3.14159265358979323846

        string text = sqrt2.ToString(null, ci);               // null format = all 20 decimal places
        BigInteger raw = sqrt2.RawValue;                      // 141421356237309504880 (value * 10^20)
        #endregion

        Assert.Equal("1.41421356237309504880", text);
        Assert.Equal(BigInteger.Parse("141421356237309504880"), raw);
        Assert.Equal("3.14159265358979323846", pi.ToString(null, ci));
    }

    [Fact]
    public void FnFunctions()
    {
        #region FnFunctions
        var x = Expression.Variable("x");

        Expression damped = Fn.Exp(-x) * Fn.BesselJ(0, x) + Fn.Atanh(x / 2);
        Rational angle = Fn.Atan2(1, x).Evaluate(x.Is(1));            // π/4
        Rational beta = Fn.Beta(2, 3).Evaluate();                     // 1/12
        #endregion

        Assert.Equal("exp(-x) * besselj0(x) + artanh(x / 2)", damped.ToString("G"));
        Assert.Equal(Math.PI / 4, angle.ToDouble(), 1e-12);
        Assert.Equal(new Rational(1, 12), beta);
    }

    [Fact]
    public void ShortFunctions()
    {
        #region ShortFunctions
        var x = Expression.Variable("x");

        Expression explicitForm = Expression.Sin(x) * Expression.Exp(x);
        Expression shortForm = Fn.Sin(x) * Fn.Exp(x);          // the same tree
        Expression logs = Fn.Ln(x) + Fn.Log(x, 2);              // ln x + ln x / ln 2; Fn.Log(x) is also ln x
        Expression root = Fn.Root(x, 3) + Fn.Sqrt(2) + Fn.Pi;   // ints convert implicitly
        #endregion

        Assert.Equal(explicitForm, shortForm);
        Assert.Equal("ln", ((FunctionExpression)Fn.Log(x)).FunctionName);
        Assert.Equal(Fn.Ln(x), Expression.Log(x));
        Assert.Equal(Rational.Zero, Fn.Ln(1).Simplify().Evaluate(new Dictionary<string, Rational>()));
        Assert.Equal(new Rational(3), Fn.Floor(new Rational(7, 2)).Evaluate(x.Is(0)));
        Assert.Equal(Expression.Pow(x, 1 / (Expression)3) + Expression.Sqrt(2) + Expression.Pi, root);
    }

    [Fact]
    public void DomainChecks()
    {
        #region DomainChecks
        var logOfX = Expression.Log(Expression.Variable("x"));
        var domains = new Dictionary<string, IDomain<Rational>> { ["x"] = Domains.PositiveRealNumbers };
        var evaluator = new DomainAwareEvaluator(domains);

        bool ok = Domains.PositiveRealNumbers.Contains(1.Over(2));      // true
        bool not = Domains.PositiveRealNumbers.Contains(Rational.Zero);          // false

        // x = -1 violates the declared domain of x before log is ever evaluated:
        Assert.Throws<DomainViolationException>(() =>
            evaluator.Evaluate(logOfX, new Dictionary<string, Rational> { ["x"] = Rational.NegativeOne }));
        #endregion

        Assert.True(ok);
        Assert.False(not);
    }

    [Fact]
    public void MathOutputFormats()
    {
        #region MathOutput
        var x = Expression.Variable("x");
        var f = Expression.Sqrt(x + 1) / (2 * x);

        string latex = f.ToLatex();      // \frac{\sqrt{x + 1}}{2 x}
        string typst = f.ToTypst();      // frac(sqrt(x + 1), 2 x)
        string mathml = f.ToMathMl();    // <math xmlns="http://www.w3.org/1998/Math/MathML"><mfrac>...</mfrac></math>

        // Any LaTeX of the supported subset converts as well (worked solutions, module ToLatex() output):
        string sum = AxiomSharp.Core.Notation.LatexReader.Parse(@"\sum_{k=1}^{n} k^{2}").ToTypst();   // sum_(k = 1)^n k^2

        // The same holds for every type with ToLatex(), for example the interval set of a solved inequality:
        var solved = InequalitySolver.Solve(x * x, InequalityKind.Less, 4, x);
        string interval = solved.Solution.ToTypst();   // (-2, 2)
        #endregion

        Assert.Equal(@"\frac{\sqrt{x + 1}}{2 x}", latex);
        Assert.Equal("frac(sqrt(x + 1), 2 x)", typst);
        Assert.StartsWith("<math xmlns=\"http://www.w3.org/1998/Math/MathML\"><mfrac>", mathml);
        Assert.Equal("sum_(k = 1)^n k^2", sum);
        Assert.Equal("(-2, 2)", interval);
    }

    [Fact]
    public void Polylogarithms()
    {
        #region PolyLog
        var x = Expression.Variable("x");
        var li = Fn.PolyLog(2, x);

        var half = Fn.PolyLog(2, Expression.Constant(Rational.Half)).Simplify();   // π²/12 - ln²2/2
        var value = li.Evaluate(EvaluationContext.Of(("x", -5)).WithDigits(40));   // any real x ≤ 1
        var slope = AxiomSharp.Calculus.SymbolicDifferentiation.Differentiate(li, "x");   // -ln(1 - x)/x
        var real = Real.PolyLog(2, (3 - Real.Sqrt(5)) / 2).ToString(30);             // π²/15 - ln²φ
        var zeta = RationalMath.PolyLog(new Rational(3, 2), 1, 30);                  // rational orders: ζ(3/2)
        #endregion

        Assert.Equal(2.6123753486854883, zeta.ToDouble(), 1e-15);

        Assert.DoesNotContain("polylog", half.ToString());
        var log = Real.Ln((1 + Real.Sqrt(5)) / 2);
        Assert.Equal((Real.Pi * Real.Pi / 15 - log * log).ToString(30), real);
        Assert.Equal(RationalMath.PolyLog(2, -5, 40), value);
        Assert.Equal(RationalMath.Ln(2, 30) * 2, slope.Evaluate(EvaluationContext.Of(("x", Rational.Half)).WithDigits(30)));
    }
}
