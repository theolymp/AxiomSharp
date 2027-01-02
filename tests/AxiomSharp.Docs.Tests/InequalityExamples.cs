using AxiomSharp.Core.Solving;

namespace AxiomSharp.Docs.Tests;

/// <summary>Samples for the "Inequalities" section of docs/modules/core.md.</summary>
public class InequalityExamples
{
    [Fact]
    public void SolveInequalities()
    {
        #region SolveInequalities
        // using AxiomSharp.Core.Solving;
        var x = Expression.Variable("x");

        // polynomial: x^2 - 5x + 6 = (x - 2)(x - 3) > 0
        var quadratic = InequalitySolver.Solve(x * x - 5 * x + 6, InequalityKind.Greater, 0, x);
        Console.WriteLine(quadratic.Solution);            // (-∞, 2) ∪ (3, ∞)

        // even multiplicity: (x - 1)^2 (x + 2) >= 0, the double root 1 does not change the sign
        var even = InequalitySolver.Solve(Expression.Pow(x - 1, 2) * (x + 2), InequalityKind.GreaterOrEqual, 0, x);
        Console.WriteLine(even.Solution);                 // [-2, ∞)

        // rational: the pole x = 2 is excluded
        var quotient = InequalitySolver.Solve((x + 1) / (x - 2), InequalityKind.LessOrEqual, 0, x);
        Console.WriteLine(quotient.Solution.ToLatex());   // [-1, 2)

        // absolute value: |2x - 3| < 5
        var abs = InequalitySolver.Solve(Expression.Abs(2 * x - 3), InequalityKind.Less, 5, x);
        Console.WriteLine(abs.Solution);                  // (-1, 4)

        // square root: √(x + 3) > x, the endpoint (1 + √13)/2 stays exact
        var root = InequalitySolver.Solve(Expression.Sqrt(x + 3), InequalityKind.Greater, x, x);
        Console.WriteLine(root.Solution.ToLatex());       // [-3, \frac{1}{2} + \frac{1}{2} \cdot \sqrt{13})
        bool exact = root.IsExact;                        // true

        // system: x > -1 and x^2 < 4
        var system = InequalitySolver.SolveSystem(
            [new Inequality(x, InequalityKind.Greater, -1), new Inequality(x * x, InequalityKind.Less, 4)], x);
        Console.WriteLine(system.Solution);               // (-1, 2)
        #endregion

        Assert.Equal("(-∞, 2) ∪ (3, ∞)", quadratic.Solution.ToString());
        Assert.Equal("[-2, ∞)", even.Solution.ToString());
        Assert.Equal("[-1, 2)", quotient.Solution.ToLatex());
        Assert.Equal("(-1, 4)", abs.Solution.ToString());
        Assert.Equal("[-3, \\frac{1}{2} + \\frac{1}{2} \\cdot \\sqrt{13})", root.Solution.ToLatex());
        Assert.True(exact);
        Assert.Equal("(-1, 2)", system.Solution.ToString());
        // independent check of the square-root case: (1 + √13)/2 solves x + 3 = x^2
        var u = root.Solution.Intervals[0].Upper!.Evaluate(40);
        Assert.True(Rational.Abs(u * u - u - 3) < new Rational(1, 1_000_000_000_000));
    }

    [Fact]
    public void InequalitySteps()
    {
        #region InequalitySteps
        var x = Expression.Variable("x");
        var solution = Steps.Capture(() =>
            InequalitySolver.Solve((x + 1) / (x - 2), InequalityKind.LessOrEqual, 0, x));

        // 1. Move all terms to one side, 2. factor numerator and denominator, 3. roots of the numerator,
        // 4. poles (excluded), 5. sign chart (LaTeX array), 6. collect the intervals, 7. solution set
        foreach (var step in solution.Steps)
        {
            Console.WriteLine(step);
        }

        string chart = solution.Steps.Single(s => s.Rule == "sign chart").Formula!;
        #endregion

        Assert.Contains("\\begin{array}", chart);
        Assert.Contains(solution.Steps, s => s.Description.StartsWith("Poles"));
        Assert.Equal("[-1, 2)", solution.Value.Solution.ToString());
    }

    [Fact]
    public void Transcendental()
    {
        #region TranscendentalInequalities
        var x = Expression.Variable("x");

        var below = (Fn.Sin(x) < x).Solve(x);                                  // (0, ∞)
        var growth = (Fn.Exp(x) < 2).Solve(x);                                 // (-∞, ln 2)
        var arc = (x > 0 & x < 6 & Fn.Sin(x) > new Rational(1, 2)).Solve(x);   // (pi/6, 5 pi/6)
        #endregion

        Assert.Equal("(0, ∞)", below.ToString());
        Assert.Equal("(-∞, ln(2))", growth.ToString());
        Assert.True(arc.IsExact);
        Assert.Equal((Expression.Pi / 6).Evaluate(30), arc.Solution.Intervals.Single().Lower!.Evaluate(30));
    }

    [Fact]
    public void AreaFunctionInequalities()
    {
        #region AreaFunctionInequalities
        var x = Var.New();

        var below = (Fn.Acosh(x) - 2 < 0).Solve(x);     // [1, cosh 2)
        var inside = (Fn.Atanh(x) - 2 < 0).Solve(x);    // (-1, tanh 2)
        #endregion

        Assert.True(below.Contains(1));
        Assert.False(below.Contains(4));
        Assert.True(inside.Contains(new Rational(96, 100)));
        Assert.False(inside.Contains(-1));
    }

    [Fact]
    public void ExactAndApproximateEnds()
    {
        #region ExactAndApproximateEnds
        var x = Var.New();

        var point = Fn.Acosh(x).EqualTo(1).Solve(x);            // {cosh(1)}
        var beyond = (Fn.Acos(x) > 1).Solve(x);                 // [-1, cos(1))
        var never = Fn.Acos(x).EqualTo(4).Solve(x);             // no solution: arccos stays in [0, pi]
        var rounded = (Fn.Erf(x) > new Rational(1, 2)).Solve(x); // (≈ 0.4769362762044699, ∞), not exact
        #endregion

        Assert.Equal("{cosh(1)}", point.ToString());
        Assert.Equal("[-1, cos(1))", beyond.ToString());
        Assert.True(never.Solution.IsEmpty);
        Assert.False(rounded.IsExact);
        Assert.Equal("(≈ 0.4769362762044699, ∞)", rounded.ToString());
    }

    [Fact]
    public void DomainEndInequalities()
    {
        #region DomainEndInequalities
        var x = Var.New();

        var area = (Fn.Acosh(x) > 0).Solve(x);    // (1, oo): the domain starts at 1, where arcosh is 0
        var angle = (Fn.Acos(x) > 0).Solve(x);    // [-1, 1)
        #endregion

        Assert.Equal("(1, ∞)", area.ToString());
        Assert.Equal("[-1, 1)", angle.ToString());
    }

    [Fact]
    public void ApproximateStaysApproximate()
    {
        #region ApproximateStaysApproximate
        var x = Var.New();

        var end = (Fn.Erf(x) > new Rational(1, 2)).Solve(x).Solution.Intervals[0].Lower!;   // ≈ 0.4769362762044699
        var twice = (2 * end).Simplify();                                          // still marked
        var none = (0 * end).Simplify();                                           // the exact 0
        #endregion

        Assert.True(Assert.IsType<ConstantExpression>(twice).IsApproximate);
        Assert.False(Assert.IsType<ConstantExpression>(none).IsApproximate);
        Assert.Equal("0", none.ToString());
    }

    [Fact]
    public void PeriodicInequalities()
    {
        #region PeriodicInequalities
        var x = Var.New();

        var sine = (Fn.Sin(x) > new Rational(1, 2)).Solve(x);    // (π/6 + 2kπ, 5π/6 + 2kπ), k ∈ ℤ
        var tangent = (Fn.Tan(x) >= 1).Solve(x);                 // [π/4 + kπ, π/2 + kπ), k ∈ ℤ

        bool holds = sine.Contains(20);                          // true: sin 20 = 0.91
        var low = sine.Periodic!.Complement();                   // sin x ≤ 1/2
        var both = sine.Periodic.Intersect(tangent.Periodic!);   // period 2π
        var window = sine.Periodic.Intersect(RealInterval.Closed(0, 10));   // two intervals
        #endregion

        Assert.True(holds);
        Assert.False(low.Contains(20));
        Assert.Equal("[1/4 * pi + k * pi, 1/2 * pi + k * pi), k ∈ ℤ", tangent.ToString());
        Assert.Equal("[1/4 * pi + 2 * k * pi, 1/2 * pi + 2 * k * pi), k ∈ ℤ", both.ToString());
        Assert.Equal("(1/6 * pi, 5/6 * pi) ∪ (13/6 * pi, 17/6 * pi)", window.ToString());
    }

    [Fact]
    public void PeriodicEquation()
    {
        #region PeriodicEquation
        var x = Var.New();

        var all = Fn.Sin(x).EqualTo(new Rational(1, 2)).Solve(x);   // pi/6 + 2k pi and 5 pi/6 + 2k pi
        var k = all.Families[0].GetVariables().Single();
        var third = all.Families[0].Substitute(k, 1);               // pi/6 + 2 pi
        #endregion

        Assert.Equal(2, all.Families.Length);
        Assert.Equal(13 * Math.PI / 6, third.Evaluate(30).ToDouble(), 1e-12);
    }

    [Fact]
    public void PeriodicUnions()
    {
        #region PeriodicUnions
        var x = Var.New();

        var points = (Fn.Sin(x).EqualTo(0) | x.EqualTo(5)).Solve(x);
        // {2 * k * pi, pi + 2 * k * pi, 5 : k ∈ ℤ}
        var waves = (Fn.Sin(1 / x).EqualTo(0) | Fn.Cos(1 / x).EqualTo(0)).Solve(x);
        // {1 / (k * pi), 1 / (1/2 * pi + 2 * m * pi), 1 / (-1/2 * pi + 2 * m * pi) : k, m ∈ ℤ, k ≠ 0}
        #endregion

        Assert.Equal("{2 * k * pi, pi + 2 * k * pi, 5 : k ∈ ℤ}", points.ToString());
        Assert.Equal("{1 / (k * pi), 1 / (1/2 * pi + 2 * m * pi), 1 / (-1/2 * pi + 2 * m * pi) : k, m ∈ ℤ, k ≠ 0}", waves.ToString());
    }

    [Fact]
    public void PeriodicMixtures()
    {
        #region PeriodicMixtures
        var x = Var.New();

        var tail = (Fn.Sin(x).EqualTo(0) | (x > 3)).Solve(x);
        // ({k * pi}, k ∈ ℤ) ∪ (3, ∞)
        var zeros = (Fn.Sin(x).EqualTo(0) & (x > 3) & (x < 10)).Solve(x);
        // {pi} ∪ {2 * pi} ∪ {3 * pi}: within bounds the set is finite
        #endregion

        Assert.Equal("({k * pi}, k ∈ ℤ) ∪ (3, ∞)", tail.ToString());
        Assert.True(tail.Contains(4));
        Assert.Equal("{pi} ∪ {2 * pi} ∪ {3 * pi}", zeros.ToString());
    }

    [Fact]
    public void ParametricPeriodic()
    {
        #region ParametricPeriodic
        var x = Var.New();
        var k = Var.New();

        var signs = (Fn.Sin(k * x) > 0).Solve(x);
        // cases k > 0, k = 0 (empty) and k < 0, with n ∈ ℤ
        var atTwo = signs.Parametric!.At(k.Is(2));
        // (n * pi, pi/2 + n * pi)

        var moved = (Fn.Sin(x - k) > 0 & x > 0).Solve(x);
        var fromFive = moved.Parametric!.At(k.Is(5));
        // the intervals (5 + 2 pi n, 5 + pi + 2 pi n) cut to x > 0
        #endregion

        Assert.Equal("k > 0: (2 * pi * n / k, (pi + 2 * pi * n) / k), n ∈ ℤ; k = 0: ∅; k < 0: ((pi - 2 * pi * n) / k, -2 * pi * n / k), n ∈ ℤ",
            signs.ToString());
        Assert.True(atTwo.Contains(1));
        Assert.False(atTwo.Contains(2));
        Assert.True(fromFive.Contains(6));
        Assert.True(fromFive.Contains(1));  // 5 - 2 pi < 1 < 5 - pi
        Assert.False(fromFive.Contains(4));
    }

    [Fact]
    public void GammaInequality()
    {
        AxiomSharp.AdvancedFunctions.SpecialFunctionRegistration.EnsureRegistered();
        #region GammaInequality
        var x = Var.New();

        var above = ((Fn.Gamma(x) > 2) & (x > new Rational(1, 10)) & (x < 5)).Solve(x);
        // (1/10, 0.4428...) and (3, 5) with approximate ends: IsExact is false
        #endregion

        Assert.True(above.Contains(new Rational(2, 5)));
        Assert.False(above.Contains(new Rational(1, 2)));
        Assert.True(above.Contains(new Rational(7, 2)));
    }

    [Fact]
    public void LimitsAndJumps()
    {
        #region LimitsAndJumps
        var x = Var.New();

        var all = (Fn.Acot(x) > 0).Solve(x);      // all reals: 0 is only the limit
        var steps = (Fn.Floor(x) > 2).Solve(x);   // [3, oo)
        #endregion

        Assert.Equal("(-∞, ∞)", all.ToString());
        Assert.Equal("[3, ∞)", steps.ToString());
    }

    [Fact]
    public void JumpFunctionRoots()
    {
        #region JumpFunctionRoots
        var x = Var.New();

        var teeth = CertifiedRoots.Find(Fn.Fraction(x) - new Rational(1, 4), x, 0, 3);    // 1/4, 5/4, 9/4 and possibly others: the jumps cross 1/4
        var bell = CertifiedRoots.Find(Fn.Erf(x) - new Rational(1, 2), x);                 // one root, 0.4769...
        #endregion

        Assert.Equal(3, teeth.Roots.Length);
        Assert.False(teeth.IsComplete);
        Assert.Equal(0.476936276204, bell.Roots.Single().Value.ToDouble(), 10);
    }

    [Fact]
    public void StepFunctionsAndCases()
    {
        #region StepsAndCases
        var x = Var.New();
        var two = Fn.Floor(x).EqualTo(2).Solve(x);              // [2, 3)
        var nonNegative = Fn.Abs(x).EqualTo(x).Solve(x);        // [0, ∞)
        var waves = Fn.Sin(1 / x).EqualTo(0).Solve(x);          // 1 / (k pi), k ≠ 0
        #endregion

        Assert.Equal("[2, 3)", two.Solution.ToString());
        Assert.Equal("[0, ∞)", nonNegative.Solution.ToString());
        Assert.Single(waves.Families);
        Assert.Contains(waves.Requirements, r => r.Condition.ToString().Contains('≠'));
    }
}
