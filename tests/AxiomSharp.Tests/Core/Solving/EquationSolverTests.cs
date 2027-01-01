#nullable enable

using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Core.Solving;
using Xunit;

namespace AxiomSharp.Tests.Core.Solving;

/// <summary>Exact solution of polynomial equations and linear systems; reference values from first principles.</summary>
public class EquationSolverTests
{
    private static readonly Expression X = Expression.Variable("x");
    private static readonly EquationSolver Solver = new();

    private static Rational Value(Expression e) => e.Evaluate(new Dictionary<string, Rational>());

    private static Rational Residual(Expression poly, Expression root) =>
        Rational.Abs(poly.Evaluate(new Dictionary<string, Rational> { ["x"] = Value(root) }));

    private static readonly Rational Tolerance = new Rational(1, 1_000_000_000_000_000L);

    private static List<Rational> ExactRoots(EquationSolver.SolutionResult r) =>
        r.Solutions.Select(Value).OrderBy(v => v).ToList();

    [Fact]
    public void Linear_IsSolvedExactly()
    {
        var r = Solver.Solve(2 * X + 4, "x");
        Assert.True(r.IsExact);
        Assert.Equal(SolutionMethod.LinearEquation, r.Method);
        Assert.Equal([new Rational(-2)], ExactRoots(r));
    }

    [Fact]
    public void Linear_WithFractionalCoefficients()
    {
        // 3x/4 - 5/6 = 0  ->  x = 10/9
        var r = Solver.Solve(X * new Rational(3, 4) - new Rational(5, 6), "x");
        Assert.Equal([new Rational(10, 9)], ExactRoots(r));
    }

    [Fact]
    public void Quadratic_WithRationalRoots()
    {
        var r = Solver.Solve(X * X - 5 * X + 6, "x");
        Assert.Equal([new Rational(2), new Rational(3)], ExactRoots(r));
        Assert.Equal(SolutionMethod.QuadraticFormula, r.Method);
    }

    [Fact]
    public void Quadratic_DoubleRoot()
    {
        var r = Solver.Solve(X * X - 2 * X + 1, "x");
        Assert.Equal([Rational.One], ExactRoots(r));
    }

    [Fact]
    public void Quadratic_IrrationalRoots_AreSymbolic()
    {
        // x^2 - 8 = 0  ->  x = ±2 sqrt(2): squarefree part extracted
        var r = Solver.Solve(X * X - 8, "x");
        Assert.Equal(2, r.Solutions.Length);
        Assert.Equal("2 * sqrt(2)", r.Solutions[0].ToString("G"));
        foreach (var root in r.Solutions)
        {
            Assert.True(Residual(X * X - 8, root) < Tolerance);
        }
    }

    [Fact]
    public void Quadratic_ComplexRoots_UseTheImaginaryUnit()
    {
        var r = Solver.Solve(X * X + 4, "x");
        Assert.Equal(2, r.Solutions.Length);
        Assert.Equal("2 * i", r.Solutions[0].ToString("G"));
        Assert.Equal("-2 * i", r.Solutions[1].ToString("G"));
    }

    [Fact]
    public void Quadratic_Symbolic_Coefficients()
    {
        var a = Expression.Variable("a");
        var r = Solver.Solve(a * X * X - a, "x");
        Assert.Equal(2, r.Solutions.Length);
        var values = new Dictionary<string, Rational> { ["a"] = new Rational(3) };
        var evaluated = r.Solutions.Select(s => s.Evaluate(values)).OrderBy(v => v).ToList();
        Assert.Equal([Rational.NegativeOne, Rational.One], evaluated);
    }

    [Fact]
    public void Cubic_WithRationalRoots_UsesTheRationalRootTheorem()
    {
        // (x-1)(x-2)(x-3) = x^3 - 6x^2 + 11x - 6
        var r = Solver.Solve(X * X * X - 6 * X * X + 11 * X - 6, "x");
        Assert.Equal([Rational.One, new Rational(2), new Rational(3)], ExactRoots(r));
        Assert.Equal(SolutionMethod.RationalRoots, r.Method);
    }

    [Fact]
    public void Method_NamesWhatWasUsed()
    {
        // x^3 - x - 6 = (x - 2)(x^2 + 2x + 3): one rational root, then the quadratic formula
        Assert.Equal(SolutionMethod.RationalRoots, Solver.Solve(X * X * X - X - 6, "x").Method);
        // x^3 - x = x (x^2 - 1)
        Assert.Equal(SolutionMethod.RationalRoots, Solver.Solve(X * X * X - X, "x").Method);
        // (x - 1)(x^3 - 2): the rest is a cubic without a rational root
        Assert.Equal(SolutionMethod.Factorisation, Solver.Solve((X - 1) * (X * X * X - 2), "x").Method);
    }

    [Fact]
    public void Cubic_OneRealRoot_Cardano()
    {
        var f = X * X * X - 2;                      // real root: cube root of 2
        var r = Solver.Solve(f, "x");
        Assert.Equal(SolutionMethod.CubicFormula, r.Method);
        var real = r.Solutions.Where(s => !s.GetVariables().Contains("i")).ToList();
        Assert.Single(real);
        Assert.True(Residual(f, real[0]) < Tolerance);
        Assert.Equal(3, r.Solutions.Length);        // plus a complex conjugate pair
    }

    [Fact]
    public void Cubic_ThreeRealRoots_TrigonometricMethod()
    {
        var f = X * X * X - 3 * X + 1;              // roots 2cos(2pi/9), 2cos(8pi/9), 2cos(14pi/9)
        var r = Solver.Solve(f, "x");
        Assert.Equal(3, r.Solutions.Length);
        foreach (var root in r.Solutions)
        {
            Assert.True(Residual(f, root) < Tolerance, root.ToString("G"));
        }

        Assert.Contains(r.TransformationSteps, s => s.Contains("trigonometric method"));
    }

    [Fact]
    public void Quartic_Biquadratic()
    {
        var f = X * X * X * X - 10 * X * X + 1;     // roots ±sqrt(2) ± sqrt(3)
        var r = Solver.Solve(f, "x");
        Assert.Equal(4, r.Solutions.Length);
        foreach (var root in r.Solutions)
        {
            Assert.True(Residual(f, root) < Tolerance);
        }
    }

    [Fact]
    public void Quartic_Ferrari()
    {
        var f = X * X * X * X - 4 * X - 1;          // two real roots, two complex
        var r = Solver.Solve(f, "x");
        Assert.Equal(4, r.Solutions.Length);
        var real = r.Solutions.Where(s => !s.GetVariables().Contains("i")).ToList();
        Assert.Equal(2, real.Count);
        foreach (var root in real)
        {
            Assert.True(Residual(f, root) < Tolerance);
        }

        Assert.Contains(r.TransformationSteps, s => s.Contains("Ferrari"));
    }

    [Fact]
    public void Quartic_WithRationalRootsAndFactoredZero()
    {
        // x (x-1)(x+2)(x-5)
        var f = X * (X - 1) * (X + 2) * (X - 5);
        var r = Solver.Solve(f, "x");
        Assert.Equal([new Rational(-2), Rational.Zero, Rational.One, new Rational(5)], ExactRoots(r));
    }

    [Fact]
    public void HigherDegree_WithRationalRoots()
    {
        var f = (X - 1) * (X - 2) * (X - 3) * (X - 4) * (X - 5);
        var r = Solver.Solve(f, "x");
        Assert.Equal(5, r.Solutions.Length);
        Assert.Equal([1, 2, 3, 4, 5], ExactRoots(r).Select(v => (int)v.Numerator));
    }

    [Fact]
    public void IdentityAndContradiction()
    {
        Assert.Equal(SolutionMethod.Identity, Solver.Solve(X - X, "x").Method);
        var none = Solver.Solve(X - X + 3, "x");
        Assert.Equal(SolutionMethod.Contradiction, none.Method);
        Assert.Empty(none.Solutions);
    }

    [Fact]
    public void Steps_AreRecorded()
    {
        var solution = Steps.Capture(() => Solver.Solve(X * X - 5 * X + 6, "x"));
        Assert.Contains(solution.Steps, s => s.Rule == "quadratic formula");
        Assert.NotEmpty(solution.Value.TransformationSteps);
    }

    [Fact]
    public void LinearSystem_IsSolvedExactly()
    {
        var y = Expression.Variable("y");
        // x + y = 3, x - y = 1  ->  x = 2, y = 1
        var r = Solver.SolveSystem([X + y - 3, X - y - 1], ["x", "y"]);
        Assert.Equal([new Rational(2), Rational.One], r.Solutions.Select(Value).ToList());
    }

    [Fact]
    public void LinearSystem_Singular_HasNoUniqueSolution()
    {
        var y = Expression.Variable("y");
        var r = Solver.SolveSystem([X + y - 3, 2 * X + 2 * y - 6], ["x", "y"]);
        Assert.Empty(r.Solutions);
    }
}
