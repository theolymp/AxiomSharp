using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Core.Solving;

namespace AxiomSharp.Calculus;

/// <summary>
/// Solution result for ODEs
/// </summary>
public class ODESolution
{
    /// <summary>Grid points $x_0, x_1, \dots$ of a numerical solution.</summary>
    public List<Rational> XValues { get; set; } = new();
    /// <summary>Approximations $y_i \approx y(x_i)$ at the grid points.</summary>
    public List<Rational> YValues { get; set; } = new();
    /// <summary>Closed-form or implicit solution expression, if one was found.</summary>
    public Expression? AnalyticalSolution { get; set; }
    /// <summary>Name of the method that produced the solution.</summary>
    public DifferentialMethod Method { get; set; }

    /// <summary>The method as readable text.</summary>
    public string Description { get => _description ?? Method.ToString(); set => _description = value; }

    private string? _description;
    /// <summary><c>true</c> for an analytical solution, <c>false</c> for a numerical one or a failed attempt.</summary>
    public bool IsExact { get; set; }
    /// <summary>Number of steps taken by a numerical method.</summary>
    public int Steps { get; set; }
    /// <summary>Error estimate of a numerical solution, if available.</summary>
    public Rational? Error { get; set; }

    /// <summary>Evaluates the solution at <paramref name="x"/>: the analytical expression if present, otherwise linear interpolation between grid points.</summary>
    public Rational GetValueAt(Rational x)
    {
        if (AnalyticalSolution != null)
        {
            var substitutions = new Dictionary<string, Rational> { ["x"] = x };
            return AnalyticalSolution.Evaluate(substitutions);
        }

        // Linear interpolation for numerical solutions
        for (int i = 0; i < XValues.Count - 1; i++)
        {
            if (x >= XValues[i] && x <= XValues[i + 1])
            {
                var t = (x - XValues[i]) / (XValues[i + 1] - XValues[i]);
                return YValues[i] + t * (YValues[i + 1] - YValues[i]);
            }
        }

        throw new ArgumentOutOfRangeException($"x = {x} is outside the solution domain");
    }
}

/// <summary>
/// Ordinary differential equation solver.2-11.3
/// Implements analytical and numerical methods for ODEs
/// </summary>
public static class OrdinaryDifferentialEquations
{
    /// <summary>
    /// Represents a first-order ODE: y' = f(x, y)
    /// </summary>
    public class FirstOrderODE
    {
        /// <summary>Right-hand side $f(x, y)$ of $y' = f(x, y)$.</summary>
        public MultivariableFunction RightHandSide { get; }
        /// <summary>Name of the independent variable.</summary>
        public string IndependentVariable { get; }
        /// <summary>Name of the dependent variable.</summary>
        public string DependentVariable { get; }

        /// <summary>Creates $y' = f(x, y)$ for the given right-hand side and variable names.</summary>
        public FirstOrderODE(Expression f, VariableExpression x, VariableExpression y)
        {
            RightHandSide = new MultivariableFunction(f, VariableList.Create([x, y]));
            IndependentVariable = x.Name;
            DependentVariable = y.Name;
        }

        /// <summary>The same equation with the variables by name, for input read at run time.</summary>
        public FirstOrderODE(Expression f, string independentVar = "x", string dependentVar = "y")
            : this(f, Named(independentVar, f), Named(dependentVar, f))
        {
        }

        /// <summary>
        /// Evaluate f(x, y) at specific point
        /// </summary>
        public Rational Evaluate(Rational x, Rational y)
        {
            return RightHandSide.Evaluate(x, y);
        }
    }

    /// <summary>
    /// Initial value problem for first-order ODE
    /// </summary>
    public class InitialValueProblem
    {
        /// <summary>The differential equation $y' = f(x, y)$.</summary>
        public FirstOrderODE Equation { get; }
        /// <summary>Initial abscissa $x_0$.</summary>
        public Rational InitialX { get; }
        /// <summary>Initial value $y_0 = y(x_0)$.</summary>
        public Rational InitialY { get; }

        /// <summary>Creates the initial value problem $y' = f(x, y)$, $y(x_0) = y_0$.</summary>
        public InitialValueProblem(FirstOrderODE equation, Rational x0, Rational y0)
        {
            Equation = equation;
            InitialX = x0;
            InitialY = y0;
        }
    }


    // the variable a name means in the given formulas, so that results keep it
    private static VariableExpression Named(string name, params Expression[] formulas) =>
        SymbolIsolation.Meant([.. formulas.SelectMany(e => e.GetSymbols())], name);

    private static bool HasUnevaluatedIntegral(Expression e)
        => e is MultiArgFunctionExpression { FunctionName: "integral" } || e is IndefiniteIntegral
           || e.GetChildren().Any(HasUnevaluatedIntegral);

    /// <summary>
    /// Separable equation $y' = f(x)\,g(y)$: separation of variables gives the implicit solution
    /// $\int \frac{dy}{g(y)} - \int f(x)\,dx = C$, returned as the expression $G(y) - F(x) - C$ (equal to zero).
    /// </summary>
    /// <remarks><see cref="ODESolution.IsExact"/> is false if one of the integrals has no closed form (it then stays as an
    /// unevaluated <c>integral(…)</c> marker).</remarks>
    public static ODESolution SolveSeparable(Expression f_x, Expression g_y, VariableExpression x, VariableExpression y)
    {
        Steps.AddFormula("Separate the variables", $"\\frac{{dy}}{{{g_y.ToLatex()}}} = {f_x.ToLatex()}\\,dx", "separation of variables");
        var leftSide = (Expression.Constant(Rational.One) / g_y).Integrate(y);
        var rightSide = f_x.Integrate(x);
        var C = Expression.Symbol("C");
        var implicitSolution = (leftSide - rightSide - C).Tidy();
        Steps.AddFormula("Integrate both sides", $"{leftSide.ToLatex()} = {rightSide.ToLatex()} + C", "integration");
        bool exact = !HasUnevaluatedIntegral(implicitSolution);
        return new ODESolution
        {
            AnalyticalSolution = implicitSolution,
            Method = DifferentialMethod.SeparationOfVariables,
            Description = exact ? "Separation of variables" : "Separation of variables (integral without closed form)",
            IsExact = exact
        };
    }

    /// <summary>The separable equation with the variables by names, for input read at run time.</summary>
    public static ODESolution SolveSeparable(Expression f_x, Expression g_y, string x_var = "x", string y_var = "y")
        => SolveSeparable(f_x, g_y, Named(x_var, f_x, g_y), Named(y_var, f_x, g_y));

    /// <summary>
    /// $e^{P}$ with $e^{k\ln|g|}$ written as the power $g^k$ for an integer $k$: on an interval without a zero of $g$ this changes the
    /// factor at most by its sign, and an integrating factor may have any constant factor.
    /// </summary>
    private static Expression IntegratingFactor(Expression exponent)
    {
        Expression power = Expression.Constant(Rational.One), rest = Expression.Constant(Rational.Zero);
        void Walk(Expression e, Rational k)
        {
            switch (e)
            {
                case AddExpression a: Walk(a.Left, k); Walk(a.Right, k); return;
                case SubtractExpression s: Walk(s.Left, k); Walk(s.Right, -k); return;
                case NegateExpression n: Walk(n.Operand, -k); return;
                case MultiplyExpression { Left: ConstantExpression c } m: Walk(m.Right, k * c.Value); return;
                case MultiplyExpression { Right: ConstantExpression c } m: Walk(m.Left, k * c.Value); return;
                case DivideExpression { Right: ConstantExpression { Value.IsZero: false } c } d: Walk(d.Left, k / c.Value); return;
                case FunctionExpression { FunctionName: KnownFunctions.Ln, Argument: var g } when k.IsInteger:
                    if (g is FunctionExpression { FunctionName: KnownFunctions.Abs, Argument: var inner })
                    {
                        g = inner;
                    }

                    power *= k == Rational.One ? g : Expression.Pow(g, Expression.Constant(k));
                    return;
                default: rest += Expression.Constant(k) * e; return;
            }
        }
        Walk(exponent, Rational.One);
        rest = rest.Tidy();
        return rest.IsZero ? power.Tidy() : (power * Expression.Exp(rest)).Tidy();
    }

    internal static Expression Normal(Expression e)
    {
        try { return PolynomialSystems.Normal(e); }
        catch (Exception ex) when (ex is ArithmeticException or ArgumentException or NotSupportedException or InvalidOperationException) { return e.Tidy(); }
    }

    /// <summary>
    /// Linear first-order equation $y' + p(x)\,y = q(x)$ with the integrating factor $\mu = e^{\int p\,dx}$:
    /// $y = \frac{1}{\mu}\Bigl(\int \mu\,q\,dx + C\Bigr)$.
    /// </summary>
    public static ODESolution SolveLinearFirstOrder(Expression p_x, Expression q_x, VariableExpression x)
    {
        var integral_p = p_x.Integrate(x);
        var mu = IntegratingFactor(integral_p);
        Steps.AddFormula("Integrating factor", $"\\mu = e^{{\\int {p_x.ToLatex()}\\,d{x.Name}}} = {mu.ToLatex()}", "integrating factor");
        var integrand = Normal(mu * q_x);
        var integral_muq = integrand.IsZero ? Expression.Constant(Rational.Zero) : integrand.Integrate(x);
        var C = Expression.Symbol("C");
        var solution = ((integral_muq + C) / mu).Tidy();
        // μ = g·e^{u}: multiply by 1/μ = e^{-u}/g term by term, so that (x e^x - e^x + C)/e^x reads x - 1 + C e^{-x}
        if (ExponentialReciprocal(mu) is { } inverse)
        {
            solution = Summands(integral_muq).Append((Sign: Rational.One, Term: (Expression)C))
                .Select(t => MergeExponentials((Expression.Constant(t.Sign) * t.Term * inverse).Simplify()))
                .Aggregate((a, b) => a + b).Tidy();
        }
        else if (solution.GetVariables().Count <= 2 && SymbolicIdentity.IsRationalInVariables(solution))
        {
            solution = Normal(solution);
        }

        Steps.Add("General solution y = (integral of mu q + C) / mu", solution, "integrating factor");
        bool exact = !HasUnevaluatedIntegral(solution);
        return new ODESolution
        {
            AnalyticalSolution = solution,
            Method = DifferentialMethod.IntegratingFactor,
            Description = exact ? "Integrating factor" : "Integrating factor (integral without closed form)",
            IsExact = exact
        };
    }

    /// <summary>The linear equation with the variable by names, for input read at run time.</summary>
    public static ODESolution SolveLinearFirstOrder(Expression p_x, Expression q_x, string x_var = "x")
        => SolveLinearFirstOrder(p_x, q_x, Named(x_var, p_x, q_x));

    // 1/μ for μ = e^{u} or g·e^{u}: e^{-u} or e^{-u}/g; null without an exponential factor
    private static Expression? ExponentialReciprocal(Expression mu) => mu switch
    {
        FunctionExpression { FunctionName: KnownFunctions.Exp } e when e.GetType() == typeof(FunctionExpression) => Expression.Exp((-e.Argument).Tidy()),
        MultiplyExpression { Left: var g, Right: FunctionExpression { FunctionName: KnownFunctions.Exp } e } when e.GetType() == typeof(FunctionExpression) => Expression.Exp((-e.Argument).Tidy()) / g,
        MultiplyExpression { Left: FunctionExpression { FunctionName: KnownFunctions.Exp } e, Right: var g } when e.GetType() == typeof(FunctionExpression) => Expression.Exp((-e.Argument).Tidy()) / g,
        _ => null,
    };

    // e^{a}·e^{b} = e^{a+b} in a product (the factor drops out when a + b = 0)
    private static Expression MergeExponentials(Expression term)
    {
        var factors = new List<(Expression Factor, bool Divide)>();
        void Walk(Expression e, bool divide)
        {
            switch (e)
            {
                case MultiplyExpression m when m.GetType() == typeof(MultiplyExpression): Walk(m.Left, divide); Walk(m.Right, divide); return;
                case DivideExpression d when d.GetType() == typeof(DivideExpression): Walk(d.Left, divide); Walk(d.Right, !divide); return;
                case NegateExpression n: factors.Add((Expression.Constant(-Rational.One), false)); Walk(n.Operand, divide); return;
                default: factors.Add((e, divide)); return;
            }
        }
        Walk(term, false);
        Expression exponent = Expression.Constant(Rational.Zero);
        int count = 0;
        Expression rest = Expression.Constant(Rational.One);
        foreach (var (f, divide) in factors)
        {
            if (f is FunctionExpression { FunctionName: KnownFunctions.Exp } e && e.GetType() == typeof(FunctionExpression))
            {
                exponent = divide ? exponent - e.Argument : exponent + e.Argument;
                count++;
            }
            else
            {
                rest = divide ? rest / f : rest * f;
            }
        }
        if (count < 2)
        {
            return term;
        }

        exponent = exponent.Simplify();
        return (exponent.IsZero ? rest : rest * Expression.Exp(exponent)).Simplify();
    }

    // the terms of a sum with their signs
    private static IEnumerable<(Rational Sign, Expression Term)> Summands(Expression e) => e switch
    {
        AddExpression a when a.GetType() == typeof(AddExpression) => Summands(a.Left).Concat(Summands(a.Right)),
        SubtractExpression s when s.GetType() == typeof(SubtractExpression) => Summands(s.Left).Concat(Summands(s.Right).Select(t => (-t.Sign, t.Term))),
        NegateExpression n => Summands(n.Operand).Select(t => (-t.Sign, t.Term)),
        { IsZero: true } => [],
        _ => [(Rational.One, e)],
    };

    /// <summary>
    /// Bernoulli equation $y' + p(x)\,y = q(x)\,y^{n}$. For $n \ne 0, 1$ the substitution $z = y^{1-n}$ gives the linear equation
    /// $z' + (1-n)p\,z = (1-n)q$, then $y = z^{1/(1-n)}$. For $n = 0$ the equation is linear; for $n = 1$ it is
    /// $y' + (p - q)\,y = 0$.
    /// </summary>
    public static ODESolution SolveBernoulli(Expression p_x, Expression q_x, Rational n, VariableExpression x)
    {
        if (n == Rational.One)
        {
            Steps.Add("n = 1: the equation is y' + (p - q) y = 0", (p_x - q_x).Tidy());
            return SolveLinearFirstOrder((p_x - q_x).Tidy(), Expression.Constant(Rational.Zero), x);
        }
        if (n == Rational.Zero)
        {
            return SolveLinearFirstOrder(p_x, q_x, x);
        }

        var one_minus_n = Rational.One - n;
        Steps.AddFormula("Substitution", $"z = y^{{{LatexFormatter.Format(one_minus_n)}}}", "Bernoulli substitution");
        var z_solution = SolveLinearFirstOrder((Expression.Constant(one_minus_n) * p_x).Tidy(), (Expression.Constant(one_minus_n) * q_x).Tidy(), x);
        if (z_solution.AnalyticalSolution is null)
        {
            return new ODESolution { Method = DifferentialMethod.None, Description = "Bernoulli equation (failed)", IsExact = false };
        }

        var y_solution = Expression.Power(z_solution.AnalyticalSolution, Expression.Constant(Rational.One / one_minus_n)).Tidy();
        Steps.Add("Back-substitution y = z^(1/(1-n))", y_solution);
        return new ODESolution
        {
            AnalyticalSolution = y_solution,
            Method = DifferentialMethod.BernoulliSubstitution,
            Description = "Bernoulli substitution",
            IsExact = z_solution.IsExact
        };
    }

    /// <summary>The Bernoulli equation with the variable by names, for input read at run time.</summary>
    public static ODESolution SolveBernoulli(Expression p_x, Expression q_x, Rational n, string x_var = "x")
        => SolveBernoulli(p_x, q_x, n, Named(x_var, p_x, q_x));

    /// <summary>Checks the exactness condition $\partial M/\partial y = \partial N/\partial x$ of $M\,dx + N\,dy = 0$.</summary>
    public static bool IsExact(Expression M, Expression N, VariableExpression x, VariableExpression y)
    {
        var dM_dy = M.Differentiate(y);
        var dN_dx = N.Differentiate(x);
        bool exact = SymbolicIdentity.AreEqual(dM_dy, dN_dx);
        Steps.AddFormula(exact ? "Exactness condition holds" : "Exactness condition fails",
            $"\\frac{{\\partial M}}{{\\partial {y.Name}}} = {dM_dy.ToLatex()},\\quad \\frac{{\\partial N}}{{\\partial {x.Name}}} = {dN_dx.ToLatex()}", "exactness test");
        return exact;
    }

    /// <summary>The exactness test with the variables by names, for input read at run time.</summary>
    public static bool IsExact(Expression M, Expression N, string x_var = "x", string y_var = "y")
        => IsExact(M, N, Named(x_var, M, N), Named(y_var, M, N));

    /// <summary>
    /// Exact equation $M\,dx + N\,dy = 0$: the potential $F = \int M\,dx + h(y)$ with $h' = N - \partial_y\int M\,dx$;
    /// the solution is $F(x, y) = C$, returned as $F - C$.
    /// </summary>
    public static ODESolution SolveExact(Expression M, Expression N, VariableExpression x, VariableExpression y)
    {
        if (!IsExact(M, N, x, y))
        {
            return new ODESolution { Method = DifferentialMethod.None, Description = "Exact equation (not exact)", IsExact = false };
        }

        var F = M.Integrate(x);
        var g_prime = Normal(N - F.Differentiate(y));
        var g = g_prime.IsZero ? Expression.Constant(Rational.Zero) : g_prime.Integrate(y);
        var potential = (F + g).Tidy();
        Steps.Add("Potential F(x, y) with F_x = M, F_y = N", potential, "exact equation");
        var C = Expression.Symbol("C");
        return new ODESolution
        {
            AnalyticalSolution = (potential - C).Tidy(),
            Method = DifferentialMethod.ExactEquation,
            Description = "Exact equation",
            IsExact = !HasUnevaluatedIntegral(potential)
        };
    }

    /// <summary>The exact equation with the variables by names, for input read at run time.</summary>
    public static ODESolution SolveExact(Expression M, Expression N, string x_var = "x", string y_var = "y")
        => SolveExact(M, N, Named(x_var, M, N), Named(y_var, M, N));

    /// <summary>
    /// Solve homogeneous equation dy/dx = f(y/x)
    /// </summary>
    public static ODESolution SolveHomogeneous(Expression f_of_u, VariableExpression x, VariableExpression y)
    {
        ArgumentNullException.ThrowIfNull(f_of_u);
        return SolveHomogeneous(f_of_u, x, y, SymbolIsolation.Meant(f_of_u.GetSymbols(), "u"));
    }

    /// <summary>The homogeneous equation $y' = f(u)$, $u = y/x$, with the substitution variable $u$ of <paramref name="f_of_u"/> as an object.</summary>
    public static ODESolution SolveHomogeneous(Expression f_of_u, VariableExpression x, VariableExpression y, VariableExpression u)
    {
        try
        {
            // Substitution: u = y/x, y = ux, dy/dx = u + x(du/dx)
            // This gives: u + x(du/dx) = f(u), so x(du/dx) = f(u) - u

            var f_minus_u = f_of_u - u;

            // Separable: dx/x = du/(f(u) - u)
            var left_integral = (Expression.Constant(Rational.One) / x).Integrate(x);
            var right_integral = (Expression.Constant(Rational.One) / f_minus_u).Integrate(u);

            // ln|x| = ∫du/(f(u)-u) + C
            var implicit_solution = left_integral - right_integral;
            var C = Expression.Symbol("C");

            return new ODESolution
            {
                AnalyticalSolution = implicit_solution - C,
                Method = DifferentialMethod.HomogeneousSubstitution,
                Description = "Homogeneous substitution",
                IsExact = true
            };
        }
        catch
        {
            return new ODESolution
            {
                Method = DifferentialMethod.None,
                Description = "Homogeneous equation (failed)",
                IsExact = false
            };
        }
    }

    /// <summary>The homogeneous equation with the variables by names, for input read at run time.</summary>
    public static ODESolution SolveHomogeneous(Expression f_of_u, string x_var = "x", string y_var = "y")
        => SolveHomogeneous(f_of_u, Named(x_var, f_of_u), Named(y_var, f_of_u));

    /// <summary>
    /// Euler's method for numerical solution
    /// </summary>
    public static ODESolution SolveEuler(InitialValueProblem ivp, Rational xEnd, Rational stepSize)
    {
        var solution = new ODESolution
        {
            Method = DifferentialMethod.Euler,
            Description = "Euler's method",
            IsExact = false
        };

        var x = ivp.InitialX;
        var y = ivp.InitialY;
        var steps = 0;

        solution.XValues.Add(x);
        solution.YValues.Add(y);

        while (x < xEnd)
        {
            var h = Rational.Min(stepSize, xEnd - x);
            var slope = ivp.Equation.Evaluate(x, y);

            y = y + h * slope;
            x = x + h;
            steps++;

            solution.XValues.Add(x);
            solution.YValues.Add(y);
        }

        solution.Steps = steps;
        return solution;
    }

    /// <summary>
    /// Fourth-order Runge-Kutta method
    /// </summary>
    public static ODESolution SolveRungeKutta4(InitialValueProblem ivp, Rational xEnd, Rational stepSize)
    {
        var solution = new ODESolution
        {
            Method = DifferentialMethod.RungeKutta4,
            Description = "Runge-Kutta 4th order",
            IsExact = false
        };

        var x = ivp.InitialX;
        var y = ivp.InitialY;
        var steps = 0;

        solution.XValues.Add(x);
        solution.YValues.Add(y);

        while (x < xEnd)
        {
            var h = Rational.Min(stepSize, xEnd - x);

            var k1 = h * ivp.Equation.Evaluate(x, y);
            var k2 = h * ivp.Equation.Evaluate(x + h / new Rational(2), y + k1 / new Rational(2));
            var k3 = h * ivp.Equation.Evaluate(x + h / new Rational(2), y + k2 / new Rational(2));
            var k4 = h * ivp.Equation.Evaluate(x + h, y + k3);

            y = y + (k1 + new Rational(2) * k2 + new Rational(2) * k3 + k4) / new Rational(6);
            x = x + h;
            steps++;

            solution.XValues.Add(x);
            solution.YValues.Add(y);
        }

        solution.Steps = steps;
        return solution;
    }

    /// <summary>
    /// Adaptive Runge-Kutta-Fehlberg method (RK45)
    /// </summary>
    public static ODESolution SolveRungeKuttaFehlberg(InitialValueProblem ivp, Rational xEnd,
        Rational tolerance = default, Rational initialStepSize = default)
    {
        if (tolerance == default)
        {
            tolerance = new Rational(1, 1000000);
        }

        if (initialStepSize == default)
        {
            initialStepSize = new Rational(1, 100);
        }

        var solution = new ODESolution
        {
            Method = DifferentialMethod.RungeKuttaFehlberg,
            Description = "Runge-Kutta-Fehlberg (RK45)",
            IsExact = false
        };

        var x = ivp.InitialX;
        var y = ivp.InitialY;
        var h = initialStepSize;
        var steps = 0;

        solution.XValues.Add(x);
        solution.YValues.Add(y);

        while (x < xEnd)
        {
            if (x + h > xEnd)
            {
                h = xEnd - x;
            }

            // RK45 coefficients
            var k1 = h * ivp.Equation.Evaluate(x, y);
            var k2 = h * ivp.Equation.Evaluate(x + h / new Rational(4), y + k1 / new Rational(4));
            var k3 = h * ivp.Equation.Evaluate(x + new Rational(3) * h / new Rational(8),
                y + new Rational(3) * k1 / new Rational(32) + new Rational(9) * k2 / new Rational(32));
            var k4 = h * ivp.Equation.Evaluate(x + new Rational(12) * h / new Rational(13),
                y + new Rational(1932) * k1 / new Rational(2197) - new Rational(7200) * k2 / new Rational(2197) + new Rational(7296) * k3 / new Rational(2197));
            var k5 = h * ivp.Equation.Evaluate(x + h,
                y + new Rational(439) * k1 / new Rational(216) - new Rational(8) * k2 + new Rational(3680) * k3 / new Rational(513) - new Rational(845) * k4 / new Rational(4104));
            var k6 = h * ivp.Equation.Evaluate(x + h / new Rational(2),
                y - new Rational(8) * k1 / new Rational(27) + new Rational(2) * k2 - new Rational(3544) * k3 / new Rational(2565) + new Rational(1859) * k4 / new Rational(4104) - new Rational(11) * k5 / new Rational(40));

            // 4th order estimate
            var y4 = y + new Rational(25) * k1 / new Rational(216) + new Rational(1408) * k3 / new Rational(2565) + new Rational(2197) * k4 / new Rational(4104) - k5 / new Rational(5);

            // 5th order estimate
            var y5 = y + new Rational(16) * k1 / new Rational(135) + new Rational(6656) * k3 / new Rational(12825) + new Rational(28561) * k4 / new Rational(56430) - new Rational(9) * k5 / new Rational(50) + new Rational(2) * k6 / new Rational(55);

            // Error estimate
            var error = Rational.Abs(y5 - y4);

            if (error <= tolerance)
            {
                // Accept step
                x = x + h;
                y = y5; // Use higher order estimate
                steps++;

                solution.XValues.Add(x);
                solution.YValues.Add(y);

                // Adjust step size
                var factor = new Rational(9, 10) * Rational.FromDouble(Math.Pow((tolerance / error).ToDouble(), 1.0 / 5.0));
                h = h * Rational.Min(new Rational(4), Rational.Max(new Rational(1, 4), factor));
            }
            else
            {
                // Reject step and reduce step size
                var factor = new Rational(9, 10) * Rational.FromDouble(Math.Pow((tolerance / error).ToDouble(), 1.0 / 4.0));
                h = h * Rational.Max(new Rational(1, 4), factor);
            }

            if (h < new Rational(1, 1000000)) // Minimum step size
            {
                break;
            }
        }

        solution.Steps = steps;
        solution.Error = tolerance;
        return solution;
    }

    /// <summary>
    /// Implicit Euler method for stiff equations
    /// </summary>
    public static ODESolution SolveImplicitEuler(InitialValueProblem ivp, Rational xEnd, Rational stepSize,
        int maxIterations = 10, Rational tolerance = default)
    {
        if (tolerance == default)
        {
            tolerance = new Rational(1, 1000000);
        }

        var solution = new ODESolution
        {
            Method = DifferentialMethod.ImplicitEuler,
            Description = "Implicit Euler",
            IsExact = false
        };

        var slope = ivp.Equation.RightHandSide.Expression.Differentiate(ivp.Equation.DependentVariable);
        var x = ivp.InitialX;
        var y = ivp.InitialY;
        var steps = 0;

        solution.XValues.Add(x);
        solution.YValues.Add(y);

        while (x < xEnd)
        {
            var h = Rational.Min(stepSize, xEnd - x);
            var x_next = x + h;

            // Newton's method for y_{n+1} = y_n + h f(x_{n+1}, y_{n+1}), started at y_n
            var y_next = y;
            bool converged = false;
            for (int iter = 0; iter <= maxIterations; iter++)
            {
                var residual = y_next - y - h * ivp.Equation.Evaluate(x_next, y_next);
                if (converged = Rational.Abs(residual) < tolerance)
                {
                    break;
                }

                var jacobian = Rational.One - h * slope.Evaluate(new Dictionary<string, Rational> { [ivp.Equation.IndependentVariable] = x_next, [ivp.Equation.DependentVariable] = y_next });
                if (jacobian.IsZero)
                {
                    break;
                }

                y_next -= residual / jacobian;
                if (y_next.Denominator.GetBitLength() > 256)
                {
                    y_next = RationalMath.Round(y_next, 40);   // Newton doubles the digits in every step
                }
            }
            if (!converged)
            {
                throw new ArithmeticException($"Newton's method does not converge at {ivp.Equation.IndependentVariable} = {x_next}; choose a smaller step.");
            }

            x = x_next;
            y = y_next;
            steps++;

            solution.XValues.Add(x);
            solution.YValues.Add(y);
        }

        solution.Steps = steps;
        return solution;
    }
}

/// <summary>
/// Higher-order linear ODE solver.
/// </summary>
public static class LinearODESolver
{
    /// <summary>
    /// Represents a linear ODE with constant coefficients
    /// a_n * y^(n) + a_{n-1} * y^(n-1) + ... + a_1 * y' + a_0 * y = f(x)
    /// </summary>
    public class LinearConstantCoefficientODE
    {
        /// <summary>Coefficients $[a_0, a_1, \dots, a_n]$ of $a_n y^{(n)} + \dots + a_1 y' + a_0 y$.</summary>
        public Rational[] Coefficients { get; } // [a_0, a_1, ..., a_n]
        /// <summary>Right-hand side $g(x)$ (zero for a homogeneous equation).</summary>
        public Expression ForcingFunction { get; }
        /// <summary>Order $n$ of the equation.</summary>
        public int Order => Coefficients.Length - 1;
        /// <summary><c>true</c> if $g(x) = 0$.</summary>
        public bool IsHomogeneous => ForcingFunction.Equals(Expression.Constant(Rational.Zero));

        /// <summary>Creates $a_n y^{(n)} + \dots + a_0 y = g(x)$ from the coefficients $[a_0, \dots, a_n]$.</summary>
        public LinearConstantCoefficientODE(Rational[] coefficients, Expression? forcingFunction = null)
        {
            if (coefficients == null || coefficients.Length == 0)
            {
                throw new ArgumentException("Must provide at least one coefficient");
            }

            Coefficients = coefficients;
            ForcingFunction = forcingFunction ?? Expression.Constant(Rational.Zero);
        }
    }

    /// <summary>
    /// Roots of the characteristic polynomial $p(\lambda) = a_n\lambda^{n} + \dots + a_1\lambda + a_0$ with multiplicities.
    /// $p$ is factorised over $\mathbb{Q}$ (square-free decomposition, then irreducible factors); the roots of linear and
    /// quadratic factors and of quartic factors that split over a field $\mathbb{Q}(\sqrt d, i)$ are exact (with square roots),
    /// irreducible cubic factors have exact roots in Cardano's or the trigonometric form, and only the roots of other
    /// irreducible factors (degree $\ge 4$) are approximations with a guaranteed error below $10^{-30}$
    /// (<see cref="ComplexRoot.IsExact"/> = false). The exact values are in <see cref="ComplexRoot.RealExpression"/> and
    /// <see cref="ComplexRoot.ImaginaryExpression"/>; <see cref="ComplexRoot.Real"/> and <see cref="ComplexRoot.Imaginary"/> are
    /// exact for rational parts and 30-digit approximations otherwise.
    /// </summary>
    public static ComplexRoot[] SolveCharacteristicEquation(LinearConstantCoefficientODE ode)
    {
        var p = Polynomial.Of(ode.Coefficients);
        if (p.Degree < 1)
        {
            return [];
        }

        var lambda = Expression.Variable("λ");
        Steps.Add("Characteristic polynomial", p.ToExpression(lambda), "characteristic equation");

        var roots = new List<ComplexRoot>();
        var factorization = Antiderivatives.Quiet(() => AxiomSharp.Core.Solving.PolynomialRoots.Factor(p.Coefficients));
        foreach (var factor in factorization.Factors)
        {
            int m = factor.Multiplicity;
            if (factor.Degree == 3 && factor.IsIrreducible)
            {
                Steps.Add("Irreducible cubic factor: roots in closed form (Cardano or trigonometric form)", factor.Factor.ToExpression(lambda), "cubic formula");
                foreach (var c in AxiomSharp.Core.Solving.CubicFormula.Roots(factor.Factor.Coefficients))
                {
                    roots.Add(new ComplexRoot
                    {
                        Real = c.Approximation.Re,
                        Imaginary = c.Approximation.Im,
                        Multiplicity = m,
                        RealExpression = c.RealPart,
                        ImaginaryExpression = c.ImaginaryPart,
                    });
                }

                continue;
            }
            foreach (var r in AxiomSharp.Core.Solving.PolynomialRoots.RootsOfFactor(factor))
            {
                if (r.Exact is { } e)
                {
                    var re = e.RealExpression().Tidy();
                    var im = e.ImaginaryExpression().Tidy();
                    roots.Add(new ComplexRoot
                    {
                        Real = re is ConstantExpression cr ? cr.Value : r.Real,
                        Imaginary = im is ConstantExpression ci ? ci.Value : r.Imaginary,
                        Multiplicity = m,
                        RealExpression = re,
                        ImaginaryExpression = im,
                    });
                }
                else
                {
                    roots.Add(new ComplexRoot { Real = r.Real, Imaginary = r.Imaginary, Multiplicity = m, IsExact = false });
                }
            }
        }
        foreach (var r in roots)
        {
            Steps.AddFormula(r.IsExact ? $"Root (multiplicity {r.Multiplicity})" : $"Root (approximation, multiplicity {r.Multiplicity})",
                $"\\lambda = {r.ValueExpression.ToLatex()}", approximate: !r.IsExact);
        }

        return [.. roots];
    }

    /// <summary>
    /// General solution of the homogeneous equation: for every real root $\lambda$ of multiplicity $m$ the terms
    /// $(C_1 + C_2x + \dots + C_m x^{m-1})e^{\lambda x}$, for every complex pair $\alpha \pm i\beta$ of multiplicity $m$ the terms
    /// $x^{j}e^{\alpha x}(C\cos\beta x + D\sin\beta x)$, $j \lt m$. The constants are named <c>C1</c>, <c>C2</c>, … in order of the roots.
    /// </summary>
    public static Expression BuildHomogeneousSolution(LinearConstantCoefficientODE ode, VariableExpression x)
    {
        if (!ode.IsHomogeneous)
        {
            throw new ArgumentException("ODE must be homogeneous");
        }

        var roots = SolveCharacteristicEquation(ode);
        Expression solution = Expression.Constant(Rational.Zero);
        var constantIndex = 1;

        Expression XPow(int j) => j == 0 ? Expression.Constant(Rational.One) : j == 1 ? x : Expression.Pow(x, j);
        Expression Exp(ComplexRoot r) => r.RealExpression is { } re
            ? (re.IsZero ? Expression.Constant(Rational.One) : Expression.Exp((re * x).Tidy()))
            : r.Real.IsZero ? Expression.Constant(Rational.One) : Expression.Exp((Expression.Constant(r.Real) * x).Tidy());

        foreach (var root in roots.OrderByDescending(r => r.Real))
        {
            if (root.IsReal)
            {
                for (int j = 0; j < root.Multiplicity; j++)
                {
                    var term = (Expression.Symbol($"C{constantIndex++}") * XPow(j) * Exp(root)).Tidy();
                    solution = solution + term;
                }
            }
            else if (root.Imaginary.IsPositive)
            {
                var bx = ((root.ImaginaryExpression ?? Expression.Constant(root.Imaginary)) * x).Tidy();
                for (int j = 0; j < root.Multiplicity; j++)
                {
                    var c1 = Expression.Symbol($"C{constantIndex++}");
                    var c2 = Expression.Symbol($"C{constantIndex++}");
                    solution = solution + (XPow(j) * Exp(root) * (c1 * Expression.Cos(bx) + c2 * Expression.Sin(bx))).Tidy();
                }
            }
        }

        var result = solution.Tidy();
        Steps.Add("General solution of the homogeneous equation", result, "superposition of fundamental solutions");
        return result;
    }

    /// <summary>The homogeneous solution in the variable by names, for input read at run time.</summary>
    public static Expression BuildHomogeneousSolution(LinearConstantCoefficientODE ode, string variable = "x")
        => BuildHomogeneousSolution(ode, SymbolIsolation.Meant(ode.ForcingFunction.GetSymbols(), variable));

    /// <summary>
    /// A particular solution of $P(D)\,y = f$ for sums of terms $x^{d}\,e^{rx}\cos\omega x$ and $x^{d}\,e^{rx}\sin\omega x$ (also products of
    /// sines and cosines, and $\sinh$, $\cosh$) with rational $r$ and $\omega$.
    /// </summary>
    /// <remarks>
    /// With $\lambda = r + i\omega$ the shift rule $P(D)(e^{\lambda x}u) = e^{\lambda x}\sum_j \frac{P^{(j)}(\lambda)}{j!}u^{(j)}$ gives the polynomial
    /// $u$ from the highest power down. If $\lambda$ is an $s$-fold root of $P$, $u$ starts at $x^{s}$ (resonance).
    /// </remarks>
    /// <exception cref="NotSupportedException">The right-hand side contains another kind of term.</exception>
    public static Expression FindParticularSolution(LinearConstantCoefficientODE ode, VariableExpression x)
    {
        ArgumentNullException.ThrowIfNull(ode);
        ArgumentNullException.ThrowIfNull(x);
        return SymbolIsolation.Run<Expression>([ode.ForcingFunction], x,
            (e, name) => Particular(new LinearConstantCoefficientODE(ode.Coefficients, e[0]), name),
            (result, back, _) => back(result));
    }

    /// <summary>The particular solution in the variable by name, for input read at run time.</summary>
    public static Expression FindParticularSolution(LinearConstantCoefficientODE ode, string variable = "x")
        => FindParticularSolution(ode, SymbolIsolation.Meant(ode.ForcingFunction.GetSymbols(), variable));

    private static Expression Particular(LinearConstantCoefficientODE ode, string variable)
    {
        if (ode.IsHomogeneous)
        {
            return Expression.Constant(Rational.Zero);
        }

        if (ode.Coefficients.All(c => c.IsZero))
        {
            throw new ArgumentException("All coefficients are zero.", nameof(ode));
        }

        Expression sum = Expression.Constant(Rational.Zero);
        foreach (var term in Summands(ode.ForcingFunction.Expand().Tidy()))
        {
            var parts = new ForcingTerm(Expression.Constant(Rational.One), 0, Expression.Constant(Rational.Zero), []);
            foreach (var part in Factors(term, parts, variable))
            {
                sum += Response(ode.Coefficients, part, variable);
            }
        }
        var result = sum.Tidy();
        Steps.Add("Particular solution", result, "undetermined coefficients");
        return result;
    }

    // K x^d e^E cos(...) sin(...) ...
    private sealed record ForcingTerm(Expression Constant, int Degree, Expression Exponent, ImmutableList<(bool Sine, Expression Angle)> Waves);

    private static IEnumerable<Expression> Summands(Expression e) => e switch
    {
        AddExpression a => Summands(a.Left).Concat(Summands(a.Right)),
        SubtractExpression s => Summands(s.Left).Concat(Summands(s.Right).Select(r => -r)),
        _ => [e],
    };

    // the term times the factor e; hyperbolic functions split the term into two
    private static IEnumerable<ForcingTerm> Factors(Expression e, ForcingTerm t, string x)
    {
        if (!e.DependsOn(x))
        {
            return [t with { Constant = t.Constant * e }];
        }

        switch (e)
        {
            case VariableExpression: return [t with { Degree = t.Degree + 1 }];
            case NegateExpression n: return Factors(n.Operand, t with { Constant = -t.Constant }, x);
            case MultiplyExpression m: return Factors(m.Left, t, x).SelectMany(l => Factors(m.Right, l, x));
            case DivideExpression d when !d.Right.DependsOn(x): return Factors(d.Left, t with { Constant = t.Constant / d.Right }, x);
            case PowerExpression { Base: var b, Exponent: ConstantExpression { Value: { IsInteger: true } n } } when n > 0 && n <= 64:
                return Enumerable.Range(0, (int)n.Numerator).Aggregate<int, IEnumerable<ForcingTerm>>([t], (terms, _) => terms.SelectMany(u => Factors(b, u, x)));
            case PowerExpression { Base: var b } p when b.Equals(Expression.E): return [t with { Exponent = t.Exponent + p.Exponent }];
            case FunctionExpression { Name: "exp" } f: return [t with { Exponent = t.Exponent + f.Argument }];
            case FunctionExpression { Name: "sin" or "cos" } f: return [t with { Waves = t.Waves.Add((f.Name == "sin", f.Argument)) }];
            case FunctionExpression { Name: "sinh" or "cosh" } f:
                var half = t.Constant / Expression.Constant(2);
                return [t with { Constant = half, Exponent = t.Exponent + f.Argument },
                        t with { Constant = f.Name == "sinh" ? -half : half, Exponent = t.Exponent - f.Argument }];
            default: throw new NotSupportedException($"No trial solution for the term {e}.");
        }
    }

    private static Expression Response(Rational[] a, ForcingTerm t, string x)
    {
        if (t.Waves.Count > 1)   // product of two waves = half the sum of two waves
        {
            var ((s1, p), (s2, q)) = (t.Waves[0], t.Waves[1]);
            var rest = t.Waves.RemoveRange(0, 2);
            var half = t.Constant / Expression.Constant(2);
            Expression With(Expression k, bool sine, Expression angle) => Response(a, t with { Constant = k, Waves = rest.Add((sine, angle.Tidy())) }, x);
            return (s1, s2) switch
            {
                (false, false) => With(half, false, p - q) + With(half, false, p + q),
                (true, true) => With(half, false, p - q) + With(-half, false, p + q),
                (true, false) => With(half, true, p + q) + With(half, true, p - q),
                _ => With(half, true, p + q) + With(half, true, q - p),
            };
        }
        Rational Rate(Expression argument) => argument.Differentiate(x).Tidy() is ConstantExpression c
            ? c.Value : throw new NotSupportedException($"No trial solution: {argument} is not linear in {x} with a rational factor.");
        var lambda = new ComplexOf<Rational>(Rate(t.Exponent), t.Waves.Count == 0 ? Rational.Zero : Rate(t.Waves[0].Angle));
        var zero = new ComplexOf<Rational>(Rational.Zero, Rational.Zero);

        // c_j = P^(j)(lambda)/j! by repeated synthetic division
        var c = a.Select(v => new ComplexOf<Rational>(v, Rational.Zero)).ToArray();
        for (int j = 0; j < c.Length; j++)
        {
            for (int i = c.Length - 2; i >= j; i--)
            {
                c[i] += lambda * c[i + 1];
            }
        }

        int s = Array.FindIndex(c, v => v != zero);

        // sum_j c_j u^(j) = x^d
        var u = new ComplexOf<Rational>[s + t.Degree + 1];
        Array.Fill(u, zero);
        for (int m = t.Degree; m >= 0; m--)
        {
            var right = m == t.Degree ? new ComplexOf<Rational>(Rational.One, Rational.Zero) : zero;
            for (int j = s + 1; j < c.Length && m + j < u.Length; j++)
            {
                right -= c[j] * u[m + j] * Falling(m, j);
            }

            u[m + s] = right / (c[s] * Falling(m, s));
        }

        var v = Expression.Variable(x);
        Expression Part(Func<ComplexOf<Rational>, Rational> part) => CoreCompat.Sum(u.Select((k, n) => Expression.Constant(part(k)) * Expression.Pow(v, n)).ToList()).Tidy();
        var (re, im) = (Part(k => k.Re), Part(k => k.Im));
        Expression wave = re;
        if (t.Waves.Count == 1)
        {
            var (sine, angle) = t.Waves[0];
            wave = sine ? re * Expression.Sin(angle) + im * Expression.Cos(angle) : re * Expression.Cos(angle) - im * Expression.Sin(angle);
        }
        return t.Constant * Expression.Exp(t.Exponent.Tidy()) * wave;
    }

    // (m+1)(m+2)...(m+j) = (m+j)!/m!
    private static ComplexOf<Rational> Falling(int m, int j)
        => new(Enumerable.Range(m + 1, j).Aggregate(Rational.One, (p, k) => p * k), Rational.Zero);
}

/// <summary>
/// Complex root representation
/// </summary>
public class ComplexRoot
{
    /// <summary>Real part of the root.</summary>
    public Rational Real { get; set; }
    /// <summary>Imaginary part of the root.</summary>
    public Rational Imaginary { get; set; }
    /// <summary>Multiplicity of the root of the characteristic polynomial.</summary>
    public int Multiplicity { get; set; } = 1;

    /// <summary><c>false</c> if the root is a numerical approximation (a root of an irreducible factor of degree four or more that
    /// does not split over a field $\mathbb{Q}(\sqrt d, i)$).</summary>
    public bool IsExact { get; set; } = true;

    /// <summary>The exact real part (with square roots, cube roots or the trigonometric form), or <c>null</c> for an approximation.</summary>
    public Expression? RealExpression { get; set; }

    /// <summary>The exact imaginary part, or <c>null</c> for an approximation.</summary>
    public Expression? ImaginaryExpression { get; set; }

    /// <summary>The root as an expression (exact when available; the variable <c>i</c> is the imaginary unit).</summary>
    public Expression ValueExpression
    {
        get
        {
            var re = RealExpression ?? Expression.Constant(Real);
            var im = ImaginaryExpression ?? Expression.Constant(Imaginary);
            return (im.IsZero ? re : re + im * Expression.Variable("i")).Tidy();
        }
    }

    /// <summary><c>true</c> if the imaginary part is zero.</summary>
    public bool IsReal => Imaginary == Rational.Zero;

    /// <inheritdoc/>
    public override string ToString()
    {
        if (IsReal)
        {
            return Multiplicity > 1 ? $"{Real} (mult. {Multiplicity})" : $"{Real}";
        }
        else
        {
            return Multiplicity > 1 ? $"{Real} ± {Imaginary}i (mult. {Multiplicity})" : $"{Real} ± {Imaginary}i";
        }
    }
}
