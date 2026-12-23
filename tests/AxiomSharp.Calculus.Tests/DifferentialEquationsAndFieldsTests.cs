using AxiomSharp.Calculus;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using Xunit;

namespace AxiomSharp.Calculus.Tests;

public class DifferentialEquationsAndFieldsTests
{
    private static readonly Expression x = Expression.Variable("x");
    private static readonly Expression y = Expression.Variable("y");

    [Fact]
    public void Characteristic_equation_of_higher_order()
    {
        // y''' - 6y'' + 11y' - 6y = 0: roots 1, 2, 3
        var ode = new LinearODESolver.LinearConstantCoefficientODE([-6, 11, -6, 1]);
        var roots = LinearODESolver.SolveCharacteristicEquation(ode);
        Assert.Equal(new Rational[] { 1, 2, 3 }, roots.Select(r => r.Real).Order().ToArray());
        // y'' + 2y' + 5y = 0: -1 ± 2i -> e^{-x}(C1 cos 2x + C2 sin 2x), only two constants
        var damped = new LinearODESolver.LinearConstantCoefficientODE([5, 2, 1]);
        var general = LinearODESolver.BuildHomogeneousSolution(damped);
        Assert.Equal(new[] { "C1", "C2", "x" }, general.GetVariables().Order().ToArray());
        // check y'' + 2y' + 5y = 0 at a point
        var residual = general.Differentiate("x").Differentiate("x") + 2 * general.Differentiate("x") + 5 * general;
        var v = residual.Evaluate(EvaluationContext.Of(("x", new Rational(1, 3)), ("C1", 2), ("C2", -1)).WithDigits(30));
        Assert.True(Rational.Abs(v) < new Rational(1, 1_000_000_000_000_000));
        // repeated root: y'' - 2y' + y = 0 -> (C1 + C2 x) e^x
        var rep = LinearODESolver.SolveCharacteristicEquation(new LinearODESolver.LinearConstantCoefficientODE([1, -2, 1]));
        Assert.Single(rep);
        Assert.Equal(2, rep[0].Multiplicity);
    }

    [Fact]
    public void Characteristic_roots_are_exact_for_quadratic_cubic_and_split_quartic_factors()
    {
        // λ² - 2: ±√2 exact; λ³ - 2: ∛2 and the pair -∛2/2 ± i(√3/2)∛2 (Cardano); λ⁴ + 1: (±1 ± i)/√2
        foreach (var coefficients in new Rational[][] { [-2, 0, 1], [-2, 0, 0, 1], [1, 0, 0, 0, 1] })
        {
            var ode = new LinearODESolver.LinearConstantCoefficientODE(coefficients);
            var roots = LinearODESolver.SolveCharacteristicEquation(ode);
            Assert.All(roots, r => Assert.True(r.IsExact));
            Assert.Equal(coefficients.Length - 1, roots.Sum(r => r.Multiplicity));
            // the general solution solves the equation (checked at a point with the constants set to 1)
            var general = LinearODESolver.BuildHomogeneousSolution(ode);
            Expression residual = Expression.Constant(0);
            var d = general;
            for (int k = 0; k < coefficients.Length; k++)
            {
                residual = residual + coefficients[k] * d;
                d = d.Differentiate("x");
            }
            var ctx = EvaluationContext.Of(("x", new Rational(1, 3))).WithDigits(40);
            foreach (var v in general.GetVariables().Where(v => v != "x"))
            {
                ctx = ctx.With(v, 1);
            }

            Assert.True(Rational.Abs(residual.Evaluate(ctx)) < new Rational(1, 1_000_000_000_000), $"{coefficients.Length}");
        }
        // λ⁵ - λ - 1 is irreducible and not solvable by radicals: approximations with |p(λ)| tiny
        var quintic = LinearODESolver.SolveCharacteristicEquation(new LinearODESolver.LinearConstantCoefficientODE([-1, -1, 0, 0, 0, 1]));
        Assert.Equal(5, quintic.Length);
        Assert.All(quintic, r => Assert.False(r.IsExact));
        var real = Assert.Single(quintic, r => r.IsReal);
        var lr = real.Real;
        Assert.True(Rational.Abs(lr * lr * lr * lr * lr - lr - 1) < new Rational(1, 1_000_000_000_000_000_000));
    }

    [Fact]
    public void First_order_solvers()
    {
        // Bernoulli n = 1: y' + 3y = y  ->  y = C e^{-2x}
        var b = OrdinaryDifferentialEquations.SolveBernoulli(Expression.Constant(3), Expression.Constant(1), 1);
        Assert.Equal(new Rational(5), b.AnalyticalSolution!.Evaluate(("x", 0), ("C", 5)));
        // linear: y' + y = x -> y = x - 1 + C e^{-x}
        var lin = OrdinaryDifferentialEquations.SolveLinearFirstOrder(Expression.Constant(1), x);
        Assert.True(lin.IsExact);
        Assert.Equal(new Rational(-1), lin.AnalyticalSolution!.Evaluate(("x", 0), ("C", 0)));
        // the final form multiplies by e^{-x} term by term instead of dividing (x e^x - e^x + C) by e^x
        Assert.Equal("x - 1 + C \\cdot e^{-x}", lin.AnalyticalSolution.ToLatex());
        // y' - x y = 0: μ = e^{-x²/2}, y = C/μ = C e^{x²/2}
        Assert.Equal("C \\cdot e^{\\frac{1}{2} \\cdot x^{2}}", OrdinaryDifferentialEquations.SolveLinearFirstOrder(-x, Expression.Constant(0)).AnalyticalSolution!.ToLatex());
        // exact: (2xy) dx + (x²) dy = 0
        Assert.True(OrdinaryDifferentialEquations.IsExact(2 * x * y, x * x));
        Assert.False(OrdinaryDifferentialEquations.IsExact(x * y, x * x));
        var ex = OrdinaryDifferentialEquations.SolveExact(2 * x * y, x * x);
        Assert.Equal(new Rational(12), ex.AnalyticalSolution!.Evaluate(("x", 2), ("y", 3), ("C", 0)));
        // separable with no closed form is flagged
        var sep = OrdinaryDifferentialEquations.SolveSeparable(Expression.Exp(x * x), y);
        Assert.False(sep.IsExact);
    }

    [Fact]
    public void Pde_classification()
    {
        Assert.Equal(PartialDifferentialEquations.PDEType.Parabolic, PartialDifferentialEquations.StandardPDEs.HeatEquation2D(2).ClassifyPDE());
        Assert.Equal(PartialDifferentialEquations.PDEType.Hyperbolic, PartialDifferentialEquations.StandardPDEs.WaveEquation2D(3).ClassifyPDE());
        // Tricomi y u_xx + u_yy = 0
        var tricomi = new PartialDifferentialEquations.SecondOrderPDE(y, Expression.Constant(0), Expression.Constant(1),
            Expression.Constant(0), Expression.Constant(0), Expression.Constant(0), Expression.Constant(0));
        Assert.Equal(PartialDifferentialEquations.PDEType.Unknown, tricomi.ClassifyPDE());
        Assert.Equal(PartialDifferentialEquations.PDEType.Elliptic, tricomi.ClassifyAt(("x", 0), ("y", 1)));
        Assert.Equal(PartialDifferentialEquations.PDEType.Hyperbolic, tricomi.ClassifyAt(("x", 0), ("y", -1)));
    }

    [Fact]
    public void Conservative_fields_and_critical_points()
    {
        Assert.True(VectorField.Create2D(2 * x * y, x * x).IsConservative());
        Assert.False(VectorField.Create2D(-y, x).IsConservative());
        // rational components: ∇ ln(x² + y²)/2 = (x, y)/(x² + y²) is conservative (normal form of ∂P/∂y - ∂Q/∂x is 0);
        // the vortex (-y, x)/(x² + y²) is too away from the origin, (y, 0)/(x² + y²) is not
        var r2 = x * x + y * y;
        Assert.True(VectorField.Create2D(x / r2, y / r2).IsConservative());
        Assert.True(VectorField.Create2D(-y / r2, x / r2).IsConservative());
        Assert.False(VectorField.Create2D(y / r2, Expression.Constant(0)).IsConservative());
        // trigonometric: ∇(sin x cos y) = (cos x cos y, -sin x sin y)
        Assert.True(VectorField.Create2D(Expression.Cos(x) * Expression.Cos(y), -Expression.Sin(x) * Expression.Sin(y)).IsConservative());
        // f = x² + y² - 2x: minimum at (1, 0)
        var f = new MultivariableFunction(x * x + y * y - 2 * x, "x", "y");
        var cps = f.FindCriticalPoints();
        var cp = Assert.Single(cps);
        Assert.Equal(new Rational[] { 1, 0 }, cp.Position);
        Assert.Equal(CriticalPointType.LocalMinimum, cp.Type);
        // f = x² - y²: saddle at the origin
        var s = Assert.Single(new MultivariableFunction(x * x - y * y, "x", "y").FindCriticalPoints());
        Assert.Equal(CriticalPointType.SaddlePoint, s.Type);
    }

    [Fact]
    public void Integral_rules_accept_both_factor_orders()
    {
        var xv = new VariableExpression("x");
        var f = IntegralRules.TryComputeAntiderivative(Expression.Exp(xv) * xv, xv);
        Assert.NotNull(f);
        Assert.Equal(new Rational(-1), f!.Evaluate(("x", 0)));   // (x - 1) e^x at 0
    }

    [Fact]
    public void Areas_and_volumes_are_exact_when_an_antiderivative_exists()
    {
        // ∫_{-1}^{2} |x| dx = 1/2 + 2 = 5/2 (abs is split at the zero)
        Assert.Equal(new Rational(5, 2), IntegralApplications.AreaCalculations.AreaUnderCurve(x, "x", -1, 2));
        // cone y = x on [0, 1] about the x-axis: π/3
        var v = IntegralApplications.VolumeCalculations.VolumeAroundXAxis(x, "x", 0, 1);
        Assert.True(Rational.Abs(v - RationalMath.Pi(40) / 3) < new Rational(1, 1_000_000_000_000_000_000));
    }
}
