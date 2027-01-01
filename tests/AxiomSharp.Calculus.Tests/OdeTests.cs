using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Core.Solving;
using Xunit;

namespace AxiomSharp.Calculus.Tests;

/// <summary>The common entry point for differential equations: recognition of the type, initial values, numerical fallback.</summary>
public class OdeTests
{
    // value of the solution with the given initial values against the known closed form
    private static void Same(DifferentialSolution s, Func<double, double> expected, params double[] at)
    {
        foreach (double x in at)
        {
            Assert.Equal(expected(x), s.ValueAt(x), 1e-9 * (1 + Math.Abs(expected(x))));
        }
    }

    [Fact]
    public void Linear_first_order()
    {
        // y' + y = x: y = x - 1 + C e^-x, y(0) = 1 gives C = 2
        var s = Solver.Differential((x, y, dy) => dy + y - x);
        Assert.Equal(SolutionStatus.Complete, s.Status);
        Assert.Equal("C", Assert.Single(s.Constants).Name);
        Same(s.At(0, 1), x => x - 1 + 2 * Math.Exp(-x), 0.5, 2);
        // logarithm in the integrating factor: y' + y/x = x has y = x^2/3 + C/x; y(1) = 1 gives C = 2/3
        Same(Solver.Differential((x, y, dy) => dy + y / x - x).At(1, 1), x => x * x / 3 + 2 / (3 * x), 2, 3);
        // y' - 2y/x = x^3 e^x ... with y = x^2 v: v' = x e^x, y = x^2 ((x - 1) e^x + C); y(1) = 0 gives C = 0
        Same(Solver.Differential((x, y, dy) => dy - 2 * y / x - x * x * x * Expression.Exp(x)).At(1, 0), x => x * x * (x - 1) * Math.Exp(x), 2, 3);
        // y' = 2xy, y(0) = 3: 3 e^(x^2)
        Same(Solver.Differential((x, y, dy) => dy - 2 * x * y).At(0, 3), x => 3 * Math.Exp(x * x), 0.5, 1);
    }

    [Fact]
    public void Constant_coefficients_with_initial_and_boundary_values()
    {
        Same(Solver.Differential((x, y, dy, d2y) => d2y + y).At(0, 1, 0), Math.Cos, 0.5, 2);
        // y'' - 3y' + 2y = 0, y(0) = 0, y'(0) = 1: e^2x - e^x
        Same(Solver.Differential((x, y, dy, d2y) => d2y - 3 * dy + 2 * y).At(0, 0, 1), x => Math.Exp(2 * x) - Math.Exp(x), 0.5, 1);
        // y'' = y, y(0) = 0, y(1) = 1: sinh x / sinh 1
        Same(Solver.Differential((x, y, dy, d2y) => d2y - y).Through((0, 0), (1, 1)), x => Math.Sinh(x) / Math.Sinh(1), 0.25, 0.75);
        // the exponentials with opposite coefficients are written as hyperbolic functions: e^x - e^-x = 2 sinh x, e - e^-1 = 2 sinh 1
        Assert.Equal("sinh(x) / sinh(1)", Solver.Differential((x, y, dy, d2y) => d2y - y).Through((0, 0), (1, 1)).Function.ToString());
        // y'' = 4y, y(0) = 1, y'(0) = 0: (e^2x + e^-2x)/2 = cosh 2x
        Assert.Equal("cosh(2 * x)", Solver.Differential((x, y, dy, d2y) => d2y - 4 * y).At(0, 1, 0).Function.ToString());
        // y''' = y' with y = 1 + e^x at 0: y = 2, y' = 1, y'' = 1
        Same(Solver.Differential(3, (x, y) => y[3] - y[1]).At(0, 2, 1, 1), x => 1 + Math.Exp(x), 0.5, 1);
    }

    [Fact]
    public void Forcing_terms()
    {
        // resonance: y'' + y = cos x, y(0) = y'(0) = 0: x sin(x) / 2
        Same(Solver.Differential((x, y, dy, d2y) => d2y + y - Expression.Cos(x)).At(0, 0, 0), x => x * Math.Sin(x) / 2, 0.5, 2);
        // sum of two kinds: y'' - y = x + e^(2x), y(0) = 1/3, y'(0) = -1/3: -x + e^(2x)/3
        Same(Solver.Differential((x, y, dy, d2y) => d2y - y - x - Expression.Exp(2 * x)).At(0, new Rational(1, 3), new Rational(-1, 3)), x => -x + Math.Exp(2 * x) / 3, 0.5, 1);
        // only by variation of the constants: y'' - 2y' + y = e^x / x has the particular solution x e^x ln x; y(1) = 0, y'(1) = e
        var s = Solver.Differential((x, y, dy, d2y) => d2y - 2 * dy + y - Expression.Exp(x) / x);
        Same(s.At(1, 0, Expression.Exp(1)), x => x * Math.Exp(x) * Math.Log(x), 2, 3);
    }

    [Fact]
    public void Cauchy_Euler()
    {
        // x^2 y'' - 2y = 0: x^2 and 1/x; y(1) = 2, y'(1) = 1: x^2 + 1/x
        Same(Solver.Differential((x, y, dy, d2y) => x * x * d2y - 2 * y).At(1, 2, 1), x => x * x + 1 / x, 2, 3);
        // x^2 y'' + x y' + y = 0: cos(ln x)
        Same(Solver.Differential((x, y, dy, d2y) => x * x * d2y + x * dy + y).At(1, 1, 0), x => Math.Cos(Math.Log(x)), 2, 3);
    }

    // y = x^m with m(m-1) + b m + c = 0: the closed form must be found also when the leading quotient does not cancel
    [Fact]
    public void Cauchy_Euler_has_a_closed_form()
    {
        DifferentialSolution[] all =
        [
            Solver.Differential((x, y, dy, d2y) => x * x * d2y - 2 * y),
            Solver.Differential((x, y, dy, d2y) => x * x * d2y - 2 * y - x),
            Solver.Differential((x, y, dy, d2y) => x * x * d2y - 2 * x * dy + 2 * y),
            Solver.Differential((x, y, dy, d2y) => x * x * d2y + x * dy - y),
            Solver.Differential((x, y, dy, d2y) => x * x * d2y + 5 * x * dy + 4 * y),
            Solver.Differential((x, y, dy, d2y) => x * d2y - 2 * dy),
            Solver.Differential((x, y, dy, d2y) => x * x * d2y + x * dy + y - Expression.Ln(x)),
        ];
        Assert.All(all, s =>
        {
            Assert.Equal(SolutionStatus.Complete, s.Status);
            Assert.Equal(DifferentialMethod.CauchyEuler, s.Method);
        });
        // x^2 y'' - 2y = x with y(1) = 0, y'(1) = 1: y = 2x^2/3 - 1/(6x) - x/2
        Same(all[1].At(1, 0, 1), x => 2 * x * x / 3 - 1 / (6 * x) - x / 2, 2, 3);
    }

    [Fact]
    public void Separable_with_lost_constant_solution()
    {
        // y' = y^2: y = -1/(x + C), and y = 0 is lost by the division
        var s = Solver.Differential((x, y, dy) => dy - y * y);
        Assert.Equal(SolutionStatus.Partial, s.Status);
        Same(s.At(0, 1), x => 1 / (1 - x), 0.25, 0.5);
        Assert.Equal("0", s.At(0, 0).Function.ToString());
        // y y' = x with y(0) = 2: only the positive branch sqrt(x^2 + 4)
        Same(Solver.Differential((x, y, dy) => y * dy - x).At(0, 2), x => Math.Sqrt(x * x + 4), 1, 3);
    }

    [Fact]
    public void Bernoulli()
    {
        // y' + y = y^2 (logistic): y(0) = 1/2 gives 1/(1 + e^x)
        Same(Solver.Differential((x, y, dy) => dy + y - y * y).At(0, new Rational(1, 2)), x => 1 / (1 + Math.Exp(x)), 0.5, 2);
        // y' + y/x = x y^2 with y = 1/(x(2 - x)): y(1) = 1
        var s = Solver.Differential((x, y, dy) => dy + y / x - x * y * y);
        Assert.Equal(DifferentialMethod.BernoulliSubstitution, s.Method);
        Same(s.At(1, 1), x => 1 / (x * (2 - x)), 1.25, 1.5);
    }

    [Fact]
    public void Exact_equation_keeps_the_implicit_form()
    {
        // (2xy + 1) + (x^2 + 3y^2) y' = 0: x^2 y + x + y^3 = C
        var s = Solver.Differential((x, y, dy) => 2 * x * y + 1 + (x * x + 3 * y * y) * dy);
        Assert.Equal(DifferentialMethod.ExactEquation, s.Method);
        Assert.NotNull(s.Implicit);
        var p = s.At(0, 1);                               // C = 1; the curve also passes through (1, 0)
        Assert.Equal(0, p.Implicit is { } g ? g.Evaluate(("x", 1), ("y", 0)).ToDouble() : p.ValueAt(1), 1e-12);
    }

    [Fact]
    public void Homogeneous_equation()
    {
        // y' = (x + y)/x is linear; y' = (x^2 + y^2)/(xy): y^2 = 2x^2 ln x + C x^2; y(1) = 2 gives C = 4
        var s = Solver.Differential((x, y, dy) => x * y * dy - x * x - y * y);
        Same(s.At(1, 2), x => x * Math.Sqrt(2 * Math.Log(x) + 4), 2, 3);
    }

    [Fact]
    public void Missing_function_is_reduced()
    {
        // x y'' = y' is x^2 up to constants and is no Cauchy-Euler exception; y'' = y'^2: -ln(C - x)
        var s = Solver.Differential((x, y, dy, d2y) => d2y - dy * dy);
        Assert.Equal(DifferentialMethod.ReductionOfOrder, s.Method);
        Assert.Equal(2, s.Constants.Length);
    }

    [Fact]
    public void Numerical_solution_without_closed_form()
    {
        // pendulum y'' + sin y = 0, y(0) = 1, y'(0) = 0: energy y'^2/2 - cos y is constant; independent value by a
        // classical Runge-Kutta run with 20000 steps
        var s = Solver.Differential((x, y, dy, d2y) => d2y + Expression.Sin(y));
        Assert.Equal(SolutionStatus.Unknown, s.Status);
        double y0 = 1, v = 0, h = 2.0 / 20000;
        for (int i = 0; i < 20000; i++)
        {
            double k1 = v, l1 = -Math.Sin(y0), k2 = v + h / 2 * l1, l2 = -Math.Sin(y0 + h / 2 * k1);
            double k3 = v + h / 2 * l2, l3 = -Math.Sin(y0 + h / 2 * k2), k4 = v + h * l3, l4 = -Math.Sin(y0 + h * k3);
            y0 += h / 6 * (k1 + 2 * k2 + 2 * k3 + k4);
            v += h / 6 * (l1 + 2 * l2 + 2 * l3 + l4);
        }
        Assert.Equal(y0, s.At(0, 1, 0).ValueAt(2), 1e-8);
        Assert.Throws<InvalidOperationException>(() => s.ValueAt(2));
        // y' = x^2 + y^2 has a pole before x = 3
        Assert.Throws<InvalidOperationException>(() => Solver.Differential((x, y, dy) => dy - x * x - y * y).At(0, 1).ValueAt(3));
    }

    [Fact]
    public void Errors()
    {
        Assert.Throws<ArgumentException>(() => Solver.Differential((x, y, dy) => y - x));                    // no derivative
        var s = Solver.Differential((x, y, dy, d2y) => d2y + y);
        Assert.Throws<ArgumentException>(() => s.At(0, 1));                                        // two values needed
        Assert.Throws<InvalidOperationException>(() => s.Through((0, 0), (Expression.Pi, 1)));     // C2 sin(pi) = 0
        Assert.Throws<InvalidOperationException>(() => s.ValueAt(1));                              // free constants
    }
}
