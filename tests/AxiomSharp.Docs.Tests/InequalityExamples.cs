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
}
