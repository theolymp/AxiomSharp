using AxiomSharp.Calculus;
using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Solving;

namespace AxiomSharp.Docs.Tests;

/// <summary>Samples for docs/modules/calculus.md.</summary>
public class CalculusExamples
{
    [Fact]
    public void AdaptiveIntegrationWithEvents()
    {
        #region AdaptiveIntegrationWithEvents
        // the harmonic oscillator x' = v, v' = -x, started at rest at x = 1
        RateFunction<double> oscillator = (t, y, rate) => (rate[0], rate[1]) = (y[1], -y[0]);
        var turn = new CrossingEvent<double>((t, y) => y[1], CrossingDirection.Falling, StopAfter: 1);

        var run = AdaptiveIntegrator.Integrate(oscillator, 0, [1.0, 0.0], 100, null, turn);

        var period = run.Events[0].Time;                    // numerical: 2 pi
        var between = run.At(period / 4);                   // dense output between the steps
        #endregion

        Assert.Equal(2 * Math.PI, period, 1e-8);
        Assert.Equal(0, between[0], 1e-7);
        Assert.Equal(-1, between[1], 1e-7);
    }

    [Fact]
    public void VariationalFunctionObjects()
    {
        #region VariationalFunctionObjects
        var r = Var.New();
        var phi = Var.New();
        var mu = Var.New();

        // kinetic energy of a free particle in polar coordinates
        var path = Variational.Functional([r, phi], (t, u, du) => du[0] * du[0] + u[0] * u[0] * du[1] * du[1]);
        var angularMomentum = path.Momentum(phi);                       // 2 r^2 dphi
        var dr = path.Derivative(r, 1);                                 // asked by object and order
        var constrained = path.Subject(path.Derivative(r, 0), mu);      // multiplier mu
        #endregion

        Assert.Equal("dr", dr.Name);
        Assert.True(angularMomentum.DependsOn("r") && angularMomentum.DependsOn("dphi"));
        Assert.Equal("mu", Assert.Single(constrained.Multipliers).Name);
    }

    [Fact]
    public void CalculusOfVariations()
    {
        #region VariationalCalculus
        var x = Expression.Variable("x");
        var q = Expression.Variable("q");

        var area = Variational.Functional((x, y, dy) => y * Fn.Sqrt(1 + dy * dy));   // surface of revolution
        var equation = area.EulerLagrange().Equation;                                // = 0
        var beltrami = area.FirstIntegrals()[0];                                     // no x: constant along extremals
        bool catenary = area.IsExtremal(Fn.Cosh(x));                                 // true

        var beam = Variational.Functional((x, y, dy, d2y) => d2y * d2y / 2 - q * y); // fourth derivative of y = q
        var clamped = beam.Solve().At(0, [0, 0, 0, 0]);                              // q x^4 / 24
        var freeEnd = beam.NaturalConditions();                                      // shear and moment vanish
        #endregion

        Assert.True(catenary);
        Assert.Contains("Beltrami", beltrami.Reason);
        Assert.True(equation.DependsOn("d2y"));
        Assert.Equal(new Rational(1, 24), clamped.Function.Evaluate(x.Is(1), ("q", 1)));
        Assert.Equal(2, freeEnd.Length);
    }

    [Fact]
    public void IntegralsWithLetters()
    {
        #region IntegralsWithLetters
        var x = Expression.Variable("x");
        var letters = new SymbolScope();
        letters.Positive(out var a);
        letters.Positive(out var b);

        var decay = ImproperIntegrals.Evaluate(Expression.Exp(-a * x), x, 0, null).Exact!;                             // 1/a
        var damped = ImproperIntegrals.Evaluate(Expression.Exp(-a * x) * Expression.Cos(b * x), x, 0, null).Exact!;    // a/(a² + b²)
        var gauss = ImproperIntegrals.Evaluate(Expression.Exp(-a * x * x), x, null, null).Exact!;                      // √(π/a)

        // nothing is known about c: arctan for c > 0, logarithm for c < 0, -1/x for c = 0
        var c = Expression.Variable("c");
        var cases = Antiderivatives.IntegrateCases(1 / (x * x + c), x);
        #endregion

        Assert.Equal(0.5, decay.Evaluate(a.Is(2)).ToDouble());
        Assert.Equal(2.0 / 13, damped.Evaluate(a.Is(2), b.Is(3)).ToDouble(), 1e-12);
        Assert.Equal(Math.Sqrt(Math.PI / 2), gauss.Evaluate(a.Is(2)).ToDouble(), 1e-12);
        Assert.Equal(3, cases.Count);
    }

    [Fact]
    public void HalfPlaneSums()
    {
        #region HalfPlaneSums
        var x = Expression.Variable("x");
        var a = Expression.Variable("a");
        var w = Expression.Variable("w");

        // the roots of x⁴ + x + 1 have no simple form: an exact sum over them
        var area = ComplexAnalysis.ResidueCalculus.RealIntegral(1 / (Expression.Pow(x, 4) + x + 1), x);
        var digits = area.Evaluate();                                                     // 2.683548…

        // letters: one value per case, divergent cases are left out
        var cases = ComplexAnalysis.ResidueCalculus.RealIntegralCases(1 / (x * x + a), x);   // π/√a for a > 0
        var spectrum = Transforms.Fourier.TransformCases(1 / (x * x + a), x, w);             // (π/√a) e^(-√a |w|) for a > 0
        #endregion

        Assert.Equal(2.683548, digits.ToDouble(), 1e-6);
        Assert.Single(cases);
        Assert.Equal(Math.PI / 2, cases.For(a.Is(4)).Evaluate().ToDouble(), 1e-12);
        Assert.Equal(Math.PI / 2 * Math.Exp(-2), spectrum.For(a.Is(4)).Real.Evaluate(w.Is(1)).ToDouble(), 1e-12);
    }

    [Fact]
    public void DifferentiationRules()
    {
        #region DifferentiationRules
        var x = Expression.Variable("x");

        // product rule:  (x^3 (x+1))' = 3x^2 (x+1) + x^3
        Expression product = Expression.Pow(x, 3) * (x + 1);
        Rational p = product.Differentiate(x).Evaluate(x.Is(2));       // 44

        // quotient rule: (x/(x+1))' = 1/(x+1)^2
        Expression quotient = x / (x + 1);
        Rational q = quotient.Differentiate(x).Evaluate(x.Is(1));      // 1/4

        // chain rule:    ((x^2+1)^3)' = 6x (x^2+1)^2
        Expression chain = Expression.Pow(x * x + 1, 3);
        Rational c = chain.Differentiate(x).Evaluate(x.Is(1));         // 24

        // elementary function: (sin 2x)' = 2 cos 2x
        Rational s = Expression.Sin(2 * x).Differentiate(x).Evaluate(x.Is(0)); // 2

        // higher order in one call: (x^4)'' = 12 x^2, 108 at x = 3
        Rational d2 = Expression.Pow(x, 4).Differentiate(x, 2).Evaluate(x.Is(3));

        // explicit alternative: the variable by name and the bindings as a dictionary
        Rational p2 = product.Differentiate("x").Evaluate(new Dictionary<string, Rational> { ["x"] = 2 });  // 44
        #endregion

        Assert.Equal(new Rational(44), p);
        Assert.Equal(new Rational(1, 4), q);
        Assert.Equal(new Rational(24), c);
        Assert.Equal(new Rational(2), s);
        Assert.Equal(new Rational(108), d2);
        Assert.Equal(p, p2);
    }

    [Fact]
    public void HigherDerivativesAndLeibniz()
    {
        #region HigherDerivativesAndLeibniz
        var x = Expression.Variable("x");

        // (x^4)'' = 12 x^2, so the value at x = 3 is 108
        Expression second = Expression.Pow(x, 4).Differentiate(x, 2);
        Rational d2 = second.Evaluate(x.Is(3));
        Expression same = HigherDerivatives.NthDerivative(Expression.Pow(x, 4), "x", 2);   // explicit form

        // Leibniz rule: (x^2 e^x)'' = (x^2 + 4x + 2) e^x, which is 2 at x = 0
        Expression leibniz = HigherDerivatives.LeibnizRule(x * x, Expression.Exp(x), "x", 2);
        Rational l = leibniz.Evaluate(x.Is(0));
        #endregion

        Assert.Equal(new Rational(108), d2);
        Assert.Equal(new Rational(108), same.Evaluate(x.Is(3)));
        Assert.Equal(new Rational(2), l);
    }

    [Fact]
    public void SeriesAndMaclaurin()
    {
        #region SeriesAndMaclaurin
        // geometric series  sum_{n>=1} (1/2)^(n-1) = 1 / (1 - 1/2) = 2
        var half = 1.Over(2);
        var geometric = InfiniteSeries.StandardSeries.Geometric(1, half);
        Rational s3 = geometric.PartialSum(3);                            // 1 + 1/2 + 1/4
        var sum = InfiniteSeries.SeriesEvaluation.EvaluateGeometricSum(1, half);

        // ratio test: |a(n+1)/a(n)| -> 1/2 < 1
        var ratio = InfiniteSeries.ConvergenceTests.RatioTest(geometric);

        // Maclaurin polynomial 1 + x + x^2/2 + x^3/6 of e^x at x = 2
        var x = Expression.Variable("x");
        Expression exp4 = TaylorSeries.MaclaurinSeries.Exponential(x, 4);
        Rational e2 = exp4.Evaluate(("x", 2)); // 19/3
        #endregion

        Assert.Equal(new Rational(7, 4), s3);
        Assert.True(sum.Converges);
        Assert.Equal(new Rational(2), sum.Sum);
        Assert.True(ratio.Converges);
        Assert.Equal(half, ratio.TestValue);
        Assert.Equal(new Rational(19, 3), e2);
    }

    [Fact]
    public void AntiderivativeAndDefiniteIntegral()
    {
        #region AntiderivativeAndDefiniteIntegral
        var x = Expression.Variable("x");

        // antiderivative of x^3:  x^4 / 4
        Expression f = Integration.Antiderivative(Expression.Pow(x, 3), x);
        Rational fAt2 = f.Evaluate(("x", 2));      // 4

        // fundamental theorem: int_0^2 (3x^2 + 2x) dx = [x^3 + x^2]_0^2 = 12
        Expression integrand = 3 * Expression.Pow(x, 2) + 2 * x;
        Expression area = Integration.Integrate(integrand, x, 0, 2);
        Rational value = area.Evaluate();
        #endregion

        Assert.Equal(new Rational(4), fAt2);
        Assert.Equal(new Rational(12), value);
    }

    [Fact]
    public void DefiniteIntegralContinuity()
    {
        #region DefiniteIntegralContinuity
        var t = Var.New();
        var a = Var.New();

        var integral = new DefiniteIntegral(1 / (t - a), t, 0, 1);
        Expression value = integral.Compute();                        // ln|1 - a| - ln|a|
        var needed = integral.Continuity().Requirements[0].Condition;  // a < 0 or a > 1

        IntegralContinuity decided;
        using (Assumptions.That(a > 1))
        {
            decided = integral.Continuity();                          // nothing left to require
        }
        #endregion

        Assert.Equal("(a < 0) ∨ (a > 1)", needed.ToString());
        Assert.Empty(decided.Requirements);
        Assert.Equal(-Math.Log(2), value.Evaluate(a.Is(2)).ToDouble(), 1e-12);
    }

    [Fact]
    public void DefiniteIntegralFormulaConditions()
    {
        #region DefiniteIntegralFormulaConditions
        var t = Var.New();
        var k = Var.New();
        var T = Var.New();

        var integral = new DefiniteIntegral(Expression.Exp(-k * t), t, 0, T);
        Expression value = integral.Compute();                             // 1/k - e^(-kT)/k
        var needed = integral.FormulaRequirements()[0].Condition;          // k != 0
        #endregion

        Assert.Equal("k ≠ 0", needed.ToString());
        Assert.Equal((1 - Math.Exp(-6)) / 3, value.Evaluate(k.Is(3), T.Is(2)).ToDouble(), 1e-12);
    }

    [Fact]
    public void RootSums()
    {
        #region RootSums
        var (x, s, t) = (Expression.Variable("x"), Expression.Variable("s"), Expression.Variable("t"));
        var q = Expression.Pow(x, 4) + x + 1;                                    // irreducible, no simple roots

        var F = (1 / q).Integrate(x);                                            // Σ ln(x - α)/(4α³ + 1) over the roots α
        var area = ImproperIntegrals.Evaluate(1 / q, x, 0, null);                // ∫₀^∞, exact: -F(0)
        var f = Transforms.Laplace.InverseTransform(1 / (Expression.Pow(s, 4) + s + 1), s, t);   // Σ e^{ρt}/(4ρ³ + 1)

        Rational sum = RootSumExpression.Sum([1, 1, 0, 0, 1], Polynomial.Of(0, 0, 0, 1), Polynomial.Of(1))!.Value;   // Σ α³ = -3
        #endregion

        Assert.IsType<RootSumExpression>(F);
        Assert.Equal(1 / 19.0, F.Differentiate(x).Evaluate(("x", 2)).ToDouble(), 1e-12);      // 1/(16 + 2 + 1)
        Assert.True(area.IsExact);
        Assert.Equal(-F.Evaluate(("x", 0)).ToDouble(), area.Value!.Value.ToDouble(), 1e-12);
        Assert.Equal(0, f.Evaluate(("t", 0)).ToDouble(), 1e-12);                                // f(0) = lim s F(s) = 0
        Assert.Equal(-3, sum);
    }

    [Fact]
    public void TrigonometricAndRootIntegrals()
    {
        #region TrigonometricAndRootIntegrals
        var x = Expression.Variable("x");

        var period = (1 / (2 + Expression.Sin(x))).Integrate(x);                        // no jumps: valid over whole periods
        var tangent = Expression.Pow(Fn.Tan(x), 2).Integrate(x);    // tan x - x
        var root = (Expression.Sqrt(x) / (1 + x)).Integrate(x);                         // 2(√x - arctan √x)
        var arc = (x * x / Expression.Sqrt(1 - x * x)).Integrate(x);                    // (arcsin x - x √(1 - x²))/2
        var mixed = (x / Expression.Pow(Expression.Cos(x), 2)).Integrate(x);            // x tan x + ln|cos x|
        #endregion

        double At(Expression f, double v) => f.Evaluate(x.Is(Rational.FromDouble(v))).ToDouble();
        Assert.Equal(2 * Math.PI / Math.Sqrt(3), At(period, 2 * Math.PI) - At(period, 0), 1e-9);
        Assert.Equal(Math.Tan(1) - 1, At(tangent, 1) - At(tangent, 0), 1e-9);
        Assert.Equal(2 * (1 - Math.PI / 4), At(root, 1) - At(root, 0), 1e-9);
        Assert.Equal((Math.PI / 6 - Math.Sqrt(3) / 4) / 2, At(arc, 0.5) - At(arc, 0), 1e-9);
        Assert.Equal(Math.Tan(1) + Math.Log(Math.Cos(1)), At(mixed, 1) - At(mixed, 0), 1e-9);
    }

    [Fact]
    public void RischAlgorithm()
    {
        #region RischAlgorithm
        var x = Expression.Variable("x");

        // elementary: ∫ e^{2x}/(e^x + 1) dx = e^x - ln|e^x + 1|
        RischResult elementary = RischIntegration.Integrate(Expression.Exp(2 * x) / (Expression.Exp(x) + 1), x);

        // proven non-elementary: ∫ e^{x²} dx, ∫ e^x/x dx, ∫ 1/ln x dx
        RischResult gauss = RischIntegration.Integrate(Expression.Exp(x * x), x);
        RischResult ei = RischIntegration.Integrate(Expression.Exp(x) / x, x);
        RischResult li = RischIntegration.Integrate(1 / Fn.Ln(x), x);

        // parameters are constants (generic answers): ∫ x e^{ax} dx = (x/a - 1/a²) e^{ax}, ∫ e^{ax²} dx is not elementary
        var a = Expression.Variable("a");
        RischResult withParameter = RischIntegration.Integrate(x * Expression.Exp(a * x), x);
        RischResult gaussA = RischIntegration.Integrate(Expression.Exp(a * x * x), x);

        // also proven: ∫ sin x² dx; a mixture without a decision: ∫ √x tan x dx
        RischResult fresnel = RischIntegration.Integrate(Expression.Sin(x * x), x);
        RischResult open = RischIntegration.Integrate(Expression.Sqrt(x) * Fn.Tan(x), x);
        #endregion

        Assert.Equal(RischOutcome.Elementary, elementary.Outcome);
        Assert.Equal(RischOutcome.Elementary, withParameter.Outcome);
        Assert.Equal(RischOutcome.NotElementary, gaussA.Outcome);
        // F(0) = 1 - ln 2
        var F0 = elementary.Antiderivative!.Evaluate(EvaluationContext.Of(("x", 0)).WithDigits(30));
        Assert.True(Rational.Abs(F0 - (1 - RationalMath.Ln(2, 30))) < new Rational(1, 1_000_000_000_000));
        Assert.Equal(RischOutcome.NotElementary, gauss.Outcome);
        Assert.Equal(RischOutcome.NotElementary, ei.Outcome);
        Assert.Equal(RischOutcome.NotElementary, li.Outcome);
        Assert.Equal(RischOutcome.NotElementary, fresnel.Outcome);
        Assert.Equal(RischOutcome.Undecided, open.Outcome);
    }

    [Fact]
    public void WorkedSolutionsWithSteps()
    {
        #region WorkedSolutionsWithSteps
        var x = Expression.Variable("x");

        // differentiation: one step per rule (product rule, power rule, table entry, chain rule)
        Solution<Expression> derivative = Steps.Capture(() => (x * x * Expression.Sin(3 * x)).Differentiate(x));

        // integration: the substitution u = x^2 is reported, the result is verified by differentiation
        Solution<Expression> antiderivative = Steps.Capture(() => (x * Expression.Exp(x * x)).Integrate(x));

        // partial fractions: 1/(x^2 - 1) = (1/2)/(x - 1) - (1/2)/(x + 1)
        Solution<Expression> fractions = Steps.Capture(() => (1 / (x * x - 1)).Integrate(x));

        // ODE y'' - 3y' + 2y = 0: characteristic polynomial, roots 1 and 2, constants C1, C2
        var ode = new LinearODESolver.LinearConstantCoefficientODE([2, -3, 1]);
        Solution<Expression> general = Steps.Capture(() => LinearODESolver.BuildHomogeneousSolution(ode));

        string text = derivative.Steps.ToString();   // numbered steps, each with its rule
        #endregion

        Assert.Contains(derivative.Steps, s => s.Rule == "product rule");
        Assert.Contains(derivative.Steps, s => s.Rule == "chain rule");
        Assert.Contains(antiderivative.Steps, s => s.Rule == "substitution");
        Assert.Contains(fractions.Steps, s => s.Rule == "partial fractions");
        Assert.Contains(general.Steps, s => s.Rule == "characteristic equation");
        Assert.Equal("C1 C2 x", string.Join(" ", general.Value.GetVariables().Order()));
        Assert.False(string.IsNullOrEmpty(text));
        // F' = f at a sample point
        var check = antiderivative.Value.Differentiate(x) - x * Expression.Exp(x * x);
        Assert.True(Rational.Abs(check.Evaluate(EvaluationContext.Of(("x", new Rational(1, 3))).WithDigits(30))) < new Rational(1, 1_000_000_000_000));
    }

    [Fact]
    public void IntegralTableLookup()
    {
        #region IntegralTableLookup
        var x = Expression.Variable("x");

        var hit = IntegralTables.LookupIntegral(Expression.Sin(3 * x), "x");
        Rational atZero = hit.Integral!.Evaluate(x.Is(0));                  // -1/3

        // product rule table: int x e^x dx = (x - 1) e^x
        Expression? byRules = IntegralRules.TryComputeAntiderivative(x * Expression.Exp(x), x);
        Rational rulesAtZero = byRules!.Evaluate(x.Is(0));                  // -1

        // a shape without a table entry yields no antiderivative instead of a wrong one
        var miss = IntegralTables.LookupIntegral(Expression.Sin(x * x), "x");
        #endregion

        Assert.Equal(new Rational(-1, 3), atZero);
        Assert.Equal(new Rational(-1), rulesAtZero);
        Assert.Null(miss.Integral);
        Assert.False(miss.IsExact);
    }

    [Fact]
    public void NumericalQuadrature()
    {
        #region NumericalQuadrature
        var x = Expression.Variable("x");

        // trapezoidal rule is only second-order accurate: error = (b-a) h^2 f'' / 12
        var trapezoid = NumericalIntegration.TrapezoidalRule(x * x, x, 0, 3, 10);   // 1809/200

        // Simpson's rule is exact for polynomials up to degree 3
        var simpson = NumericalIntegration.SimpsonsRule(x * x, x, 0, 3, 10);        // 9

        // Romberg extrapolation of the trapezoidal sums
        var romberg = NumericalIntegration.RombergIntegration(Expression.Pow(x, 3), "x", 0, 2); // 4
        #endregion

        Assert.Equal(new Rational(1809, 200), trapezoid.Value);
        Assert.Equal(new Rational(9), simpson.Value);
        Assert.Equal(new Rational(4), romberg.Value);
    }

    [Fact]
    public void LaplaceTransformTable()
    {
        #region LaplaceTransformTable
        var t = Expression.Variable("t");
        var s = Expression.Variable("s");

        Expression cubic = Transforms.Laplace.Transform(Expression.Pow(t, 3), t, s);
        Expression sine = Transforms.Laplace.Transform(Expression.Sin(3 * t), t, s);

        Rational c = cubic.Evaluate(s.Is(2));   // 6/16 = 3/8
        Rational w = sine.Evaluate(s.Is(4));    // 3/25
        #endregion

        Assert.Equal(new Rational(3, 8), c);
        Assert.Equal(new Rational(3, 25), w);
    }

    [Fact]
    public void LinearOdeWithConstantCoefficients()
    {
        #region LinearOdeWithConstantCoefficients
        // y'' - 3y' + 2y = 0  ->  characteristic polynomial r^2 - 3r + 2 = (r - 1)(r - 2)
        var ode = new LinearODESolver.LinearConstantCoefficientODE(new Rational[] { 2, -3, 1 });
        var roots = LinearODESolver.SolveCharacteristicEquation(ode);

        // general solution y = C1 e^(2x) + C2 e^(x)
        var x = Var.New();
        Expression general = LinearODESolver.BuildHomogeneousSolution(ode, x);
        Rational y0 = general.Evaluate(x.Is(0), ("C1", 1), ("C2", 1));     // 1 + 1 = 2
        #endregion

        Assert.Equal(2, ode.Order);
        Assert.True(ode.IsHomogeneous);
        Assert.Equal(new Rational[] { 1, 2 }, roots.Select(r => r.Real).Order().ToArray());
        Assert.All(roots, r => Assert.True(r.IsReal));
        Assert.Equal(new Rational(2), y0);
    }

    [Fact]
    public void NumericalInitialValueProblem()
    {
        #region NumericalInitialValueProblem
        // y' = y, y(0) = 1  ->  y(1) = e
        var y = Expression.Variable("y");
        var ivp = new OrdinaryDifferentialEquations.InitialValueProblem(
            new OrdinaryDifferentialEquations.FirstOrderODE(y), 0, 1);

        // Euler is exact rational arithmetic: (1 + h)^n with h = 1/2, n = 2
        var euler = OrdinaryDifferentialEquations.SolveEuler(ivp, 1, 1.Over(2));
        Rational eulerEnd = euler.YValues.Last();                          // 9/4

        // classical Runge-Kutta: local error O(h^5)
        var rk4 = OrdinaryDifferentialEquations.SolveRungeKutta4(ivp, 1, 1.Over(10));
        double rk4End = rk4.YValues.Last().ToDouble();                     // 2.71827974...
        #endregion

        Assert.Equal(new Rational(9, 4), eulerEnd);
        Assert.InRange(Math.Abs(rk4End - Math.E), 0, 1e-5);
    }

    [Fact]
    public void GradientHessianAndDoubleIntegral()
    {
        #region GradientHessianAndDoubleIntegral
        var x = Expression.Variable("x");
        var y = Expression.Variable("y");
        var f = new MultivariableFunction(x * x * y + y * y * y, "x", "y");   // f = x^2 y + y^3

        // grad f = (2xy, x^2 + 3y^2) = (4, 13) at (1, 2)
        Rational[] grad = f.Gradient().Evaluate(1, 2);

        // Hesse matrix [[2y, 2x], [2x, 6y]] = [[4, 2], [2, 12]] at (1, 2)
        Rational[,] hessian = f.Hessian().Evaluate(1, 2);

        // the same derivatives as fluent members on a plain expression: gradient, Taylor polynomial, definite integral
        var gradient = (x * x * y + y * y * y).Gradient(x, y);                       // (2xy, x^2 + 3y^2)
        Expression taylor = Expression.Exp(x).Taylor(x, at: 0, order: 3);           // 1 + x + x^2/2 + x^3/6
        Expression arc = Expression.Pow(x, 2).Integrate(x, 0, 3);                    // [x^3/3]_0^3 = 9

        // double integral of x*y over [0,1] x [0,2]: (1/2) * 2 = 1
        var xy = new MultivariableFunction(x * y, "x", "y");
        var area = MultipleIntegration.DoubleIntegralRectangular(xy, 0, 1, 0, 2);
        #endregion

        Assert.Equal(new Rational[] { 4, 13 }, grad);
        Assert.Equal(new Rational(4), hessian[0, 0]);
        Assert.Equal(new Rational(2), hessian[0, 1]);
        Assert.Equal(new Rational(2), hessian[1, 0]);
        Assert.Equal(new Rational(12), hessian[1, 1]);
        Assert.Equal(new Rational(1), area.Value);
        Assert.Equal(new Rational(13), gradient[1].Evaluate(("x", 1), ("y", 2)));
        Assert.Equal(new Rational(19, 3), taylor.Evaluate(("x", 2)));
        Assert.Equal(new Rational(9), arc.Evaluate());
    }

    [Fact]
    public void VectorFieldDivergence()
    {
        #region VectorFieldDivergence
        var x = Expression.Variable("x");
        var y = Expression.Variable("y");

        // F = (2xy, x^2):  div F = 2y
        var field = VectorField.Create2D(2 * x * y, x * x);
        Expression div = field.Divergence();
        Rational atPoint = div.Evaluate(("x", 1), ("y", 2));   // 4
        #endregion

        Assert.Equal(new Rational(4), atPoint);
        Assert.Equal(2, field.Dimension);
    }

    [Fact]
    public void LagrangeMultipliers()
    {
        #region LagrangeMultipliers
        // maximise the area x*y of a rectangle with perimeter 2(x + y) = 20
        var result = LagrangeOptimization.ClassicalProblems.RectangleAreaOptimization(20);

        Rational[] sides = result.OptimalPoint;                            // (5, 5)
        Rational area = result.OptimalValue;                               // 25
        #endregion

        Assert.Equal(new Rational[] { 5, 5 }, sides);
        Assert.Equal(new Rational(25), area);
        Assert.True(result.Converged);
    }

    [Fact]
    public void TrigonometricIdentities()
    {
        #region TrigonometricIdentities
        var (x, y) = (Expression.Variable("x"), Expression.Variable("y"));
        var (sin, cos) = (Fn.Sin(x), Fn.Cos(x));

        Expression sum = Fn.Sin(x + y).TrigExpand();                 // cos y sin x + cos x sin y
        Expression triple = Fn.Sin(3 * x).TrigExpand();              // 3 cos^2 x sin x - sin^3 x
        Expression square = Expression.Pow(sin, 2).TrigReduce();     // -cos(2x)/2 + 1/2

        Expression zero = (Fn.Sin(2 * x) - 2 * sin * cos).TrigSimplify();               // 0: an identity
        Expression shorter = (Expression.Pow(cos, 4) - Expression.Pow(sin, 4)).TrigSimplify(); // cos 2x
        #endregion

        Assert.Equal(@"\cos y \cdot \sin x + \cos x \cdot \sin y", sum.ToLatex());
        Assert.Equal(@"3 \cdot \left(\cos x\right)^{2} \cdot \sin x - \left(\sin x\right)^{3}", triple.ToLatex());
        Assert.Equal(@"-\frac{1}{2} \cdot \cos\left(2 x\right) + \frac{1}{2}", square.ToLatex());
        Assert.Equal(Expression.Constant(Rational.Zero), zero);
        Assert.Equal(@"\cos\left(2 x\right)", shorter.ToLatex());
    }

    [Fact]
    public void EllipticIntegrals()
    {
        #region EllipticIntegrals
        var (x, k) = (Expression.Variable("x"), Expression.Variable("k"));
        var quarter = new Rational(1, 4);

        var legendre = (1 / Expression.Sqrt(1 - quarter * Expression.Pow(Fn.Sin(x), 2))).Integrate(x);   // EllipticF(x, 1/2)
        var algebraic = (1 / Expression.Sqrt((1 - x * x) * (1 - k * k * x * x))).Integrate(x);             // EllipticF(asin(x), k)
        var second = (Expression.Sqrt(1 - k * k * x * x) / Expression.Sqrt(1 - x * x)).Integrate(x);       // EllipticE(asin(x), k)
        var third = (1 / ((1 - x * x / 3) * Expression.Sqrt((1 - x * x) * (1 - k * k * x * x)))).Integrate(x);   // EllipticPi(1/3, asin(x), k)
        #endregion

        Assert.Equal("EllipticF(x, 1/2)", legendre.ToString());
        Assert.Equal("EllipticF(asin(x), k)", algebraic.ToString());
        Assert.Equal("EllipticE(asin(x), k)", second.ToString());
        Assert.Equal("EllipticPi(1/3, asin(x), k)", third.ToString());
    }

    [Fact]
    public void EllipticIntegralsAtRoots()
    {
        #region EllipticIntegralsAtRoots
        var x = Expression.Variable("x");
        var cubic = Expression.Sqrt(x * x * x - x);

        var first = (1 / cubic).Integrate(x);    // -√2 F(asin(√(2/(x + 1))), 1/√2), valid for x > 1
        var second = (x / cubic).Integrate(x);   // second kind and an algebraic term
        var lemniscate = ImproperIntegrals.Evaluate(1 / cubic, x, 1, null);   // √2 K(1/√2) = Γ(1/4)²/(2√(2π))
        // higher powers and poles are reduced first: F, E, Π and √P times a rational function
        var reduced = (x * x / Expression.Sqrt(x * x * x + 1)).Integrate(x);
        var pole = ImproperIntegrals.Evaluate(1 / ((x - 3) * cubic), x, 4, null);   // a pole in the range would be reported as divergent
        #endregion

        Assert.Contains("EllipticF(asin(", first.ToString());
        var at = new Rational(2);
        var error = reduced.Differentiate("x").Evaluate(EvaluationContext.Of(("x", at)).WithDigits(30)) - new Rational(4, 3);   // 2²/√9
        Assert.True(Rational.Abs(error) < 1 / Rational.Pow(10, 20));
        Assert.Equal(Convergence.Convergent, pole.Convergence);
        Assert.Contains("EllipticE(asin(", second.ToString());
        Assert.Equal(Convergence.Convergent, lemniscate.Convergence);
        Assert.Equal(2.6220575542921198, lemniscate.Value!.Value.ToDouble(), 12);
    }

    [Fact]
    public void AlgebraicPoleSeries()
    {
        #region AlgebraicPoleSeries
        var n = Expression.Variable("n");
        var x = Expression.Variable("x");

        var irrational = SeriesAnalysis.Sum(1 / (n * n - 2), n)!;                        // 1/4 - pi cot(pi sqrt 2)/(2 sqrt 2)
        var alternating = SeriesAnalysis.Sum(Expression.Pow(-1, n) / (n * n + n + 1), n)!;   // digamma values over both roots
        var dilogarithm = SeriesAnalysis.SumCases(Expression.Pow(x, n) / (n * n), n)!;   // Li_2(x) for -1 < x < 1
        #endregion

        var context = EvaluationContext.Empty.WithDigits(30);
        var root = Math.Sqrt(2);
        Assert.Equal(0.25 - Math.PI / (2 * root * Math.Tan(Math.PI * root)), irrational.Evaluate(context).ToDouble(), 1e-12);
        double partial = 0;
        for (int k = 1; k <= 20_001; k++)
        {
            partial += (k % 2 == 0 ? 1.0 : -1.0) / ((double)k * k + k + 1) * (k == 20_001 ? 0.5 : 1);
        }

        Assert.Equal(partial, alternating.Evaluate(context).ToDouble(), 1e-9);
        Assert.Contains("polylog2", dilogarithm.Value.ToString());
    }
}
