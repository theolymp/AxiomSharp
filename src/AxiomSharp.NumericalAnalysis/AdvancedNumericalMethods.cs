using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using static AxiomSharp.NumericalAnalysis.ExactLinearAlgebra;

namespace AxiomSharp.NumericalAnalysis;

/// <summary>
/// Advanced numerical methods
/// </summary>
/// <remarks>
/// Second, partly overlapping collection of numerical algorithms: interpolation as symbolic expressions, finite differences, quadrature, nonlinear systems, one- and multi-dimensional minimisation.
/// The interpolation and quadrature entry points are thin wrappers around <see cref="AxiomSharp.NumericalAnalysis.Interpolation"/> and <see cref="AxiomSharp.NumericalAnalysis.NumericalIntegration"/> in the parent namespace, so both collections give identical results.
/// </remarks>
public static partial class AdvancedNumericalMethods
{
    /// <summary>
    /// Polynomial interpolation and approximation
    /// </summary>
    public static class Interpolation
    {
        /// <summary>
        /// Lagrange interpolation polynomial
        /// P(x) = Σ yᵢ * Lᵢ(x), where Lᵢ(x) = Π(x-xⱼ)/(xᵢ-xⱼ) for j≠i
        /// </summary>
        public static Expression LagrangePolynomial(Rational[] xValues, Rational[] yValues) =>
            global::AxiomSharp.NumericalAnalysis.Interpolation.LagrangeInterpolation(xValues, yValues).Polynomial;

        /// <summary>
        /// Newton divided differences interpolation
        /// More efficient for adding new points
        /// </summary>
        public static Expression NewtonInterpolation(Rational[] xValues, Rational[] yValues) =>
            global::AxiomSharp.NumericalAnalysis.Interpolation.NewtonInterpolation(xValues, yValues).Polynomial;

        /// <summary>
        /// Hermite interpolation (interpolates function and derivatives)
        /// </summary>
        public static Expression HermiteInterpolation(Rational[] xValues, Rational[] yValues, Rational[] derivatives) =>
            global::AxiomSharp.NumericalAnalysis.Interpolation.HermiteInterpolation(xValues, yValues, derivatives).Polynomial;

        /// <summary>
        /// Spline interpolation (natural cubic splines)
        /// </summary>
        /// <remarks>
        /// One polynomial in <c>x</c> per interval $[x_i,x_{i+1}]$ of the natural cubic spline (see <see cref="AxiomSharp.NumericalAnalysis.Interpolation.CubicSpline.NaturalSpline"/>): twice continuously differentiable with $S''=0$ at both ends.
        /// </remarks>
        public static Expression[] CubicSplines(Rational[] xValues, Rational[] yValues)
        {
            var x = new VariableExpression("x");
            var spline = global::AxiomSharp.NumericalAnalysis.Interpolation.CubicSpline.NaturalSpline(xValues, yValues);
            return spline.Segments.Select(s => s.ToExpression(x)).ToArray();
        }
    }

    /// <summary>
    /// Numerical differentiation
    /// </summary>
    /// <remarks>
    /// Finite differences with step $h$ in exact arithmetic: there is no round-off, so $h$ can be made as small as the truncation error requires.
    /// </remarks>
    public static partial class NumericalDifferentiation
    {
        /// <summary>
        /// Forward difference approximation: f'(x) ≈ (f(x+h) - f(x))/h
        /// </summary>
        /// <remarks>
        /// $f'(x)\approx\frac{f(x+h)-f(x)}{h}$, error $O(h)$ ($-\frac{h}{2}f''(\xi)$).
        /// </remarks>
        public static Rational ForwardDifference(Func<Rational, Rational> f, Rational x, Rational h) =>
            Report("forward difference", @"f'(x)\approx\frac{f(x+h)-f(x)}{h}", (f(x + h) - f(x)) / h);

        /// <summary>
        /// Backward difference approximation: f'(x) ≈ (f(x) - f(x-h))/h
        /// </summary>
        /// <remarks>
        /// $f'(x)\approx\frac{f(x)-f(x-h)}{h}$, error $O(h)$.
        /// </remarks>
        public static Rational BackwardDifference(Func<Rational, Rational> f, Rational x, Rational h) =>
            Report("backward difference", @"f'(x)\approx\frac{f(x)-f(x-h)}{h}", (f(x) - f(x - h)) / h);

        /// <summary>
        /// Central difference approximation: f'(x) ≈ (f(x+h) - f(x-h))/(2h)
        /// Higher accuracy O(h²)
        /// </summary>
        /// <remarks>
        /// $f'(x)\approx\frac{f(x+h)-f(x-h)}{2h}$, error $-\frac{h^2}{6}f'''(\xi)=O(h^2)$.
        /// </remarks>
        public static Rational CentralDifference(Func<Rational, Rational> f, Rational x, Rational h) =>
            Report("central difference", @"f'(x)\approx\frac{f(x+h)-f(x-h)}{2h}", (f(x + h) - f(x - h)) / (2 * h));

        /// <summary>
        /// Five-point stencil for higher accuracy: O(h⁴)
        /// f'(x) ≈ (-f(x+2h) + 8f(x+h) - 8f(x-h) + f(x-2h))/(12h)
        /// </summary>
        /// <remarks>
        /// $f'(x)\approx\frac{-f(x+2h)+8f(x+h)-8f(x-h)+f(x-2h)}{12h}$, error $O(h^4)$; exact for polynomials up to degree $4$.
        /// </remarks>
        public static Rational FivePointStencil(Func<Rational, Rational> f, Rational x, Rational h) =>
            Report("five-point stencil", @"f'(x)\approx\frac{-f(x+2h)+8f(x+h)-8f(x-h)+f(x-2h)}{12h}",
                (-f(x + 2 * h) + 8 * f(x + h) - 8 * f(x - h) + f(x - 2 * h)) / (12 * h));

        /// <summary>
        /// Second derivative using central differences
        /// f''(x) ≈ (f(x+h) - 2f(x) + f(x-h))/h²
        /// </summary>
        /// <remarks>
        /// $f''(x)\approx\frac{f(x+h)-2f(x)+f(x-h)}{h^2}$, error $O(h^2)$.
        /// </remarks>
        public static Rational SecondDerivative(Func<Rational, Rational> f, Rational x, Rational h) =>
            Report("second central difference", @"f''(x)\approx\frac{f(x+h)-2f(x)+f(x-h)}{h^2}", (f(x + h) - 2 * f(x) + f(x - h)) / (h * h));

        /// <summary>
        /// Richardson extrapolation for improved accuracy
        /// </summary>
        /// <remarks>
        /// $D=D_2+\frac{D_2-D_1}{2^{p}-1}$ with central differences $D_1=D(h)$, $D_2=D(h/2)$ and error order $p$ (<c>order</c>, default $2$).
        /// </remarks>
        public static Rational RichardsonExtrapolation(
            Func<Rational, Rational> f,
            Rational x,
            Rational h,
            int order = 2)
        {
            var D1 = (f(x + h) - f(x - h)) / (2 * h);
            var D2 = (f(x + h / 2) - f(x - h / 2)) / h;
            var result = D2 + (D2 - D1) / (Rational.Pow(2, order) - 1);
            if (Steps.IsRecording)
            {
                Steps.AddFormula("Central differences with $h$ and $h/2$", $"D(h) = {NumericHelpers.Fmt(D1)},\\quad D(h/2) = {NumericHelpers.Fmt(D2)}");
                Steps.AddFormula("Cancel the leading error term", $"D = D(h/2) + \\frac{{D(h/2)-D(h)}}{{2^{{{order}}}-1}} = {NumericHelpers.Fmt(result)}", rule: "Richardson extrapolation");
            }
            return result;
        }

        private static Rational Report(string rule, string latex, Rational value)
        {
            if (Steps.IsRecording)
            {
                Steps.AddFormula($"Approximate the derivative by the {rule}", latex, rule: rule);
                NumericHelpers.Value("Result", "D", value);
            }
            return value;
        }

        /// <summary>Forward difference of a symbolic function.</summary>
        public static Rational ForwardDifference(Expression f, Expression variable, Rational x, Rational h, EvaluationContext? context = null) =>
            ForwardDifference(NumericHelpers.Func1(f, variable, context), x, h);

        /// <summary>Backward difference of a symbolic function.</summary>
        public static Rational BackwardDifference(Expression f, Expression variable, Rational x, Rational h, EvaluationContext? context = null) =>
            BackwardDifference(NumericHelpers.Func1(f, variable, context), x, h);

        /// <summary>Central difference of a symbolic function.</summary>
        public static Rational CentralDifference(Expression f, Expression variable, Rational x, Rational h, EvaluationContext? context = null) =>
            CentralDifference(NumericHelpers.Func1(f, variable, context), x, h);

        /// <summary>Five-point stencil of a symbolic function.</summary>
        public static Rational FivePointStencil(Expression f, Expression variable, Rational x, Rational h, EvaluationContext? context = null) =>
            FivePointStencil(NumericHelpers.Func1(f, variable, context), x, h);

        /// <summary>Second derivative of a symbolic function.</summary>
        public static Rational SecondDerivative(Expression f, Expression variable, Rational x, Rational h, EvaluationContext? context = null) =>
            SecondDerivative(NumericHelpers.Func1(f, variable, context), x, h);

        /// <summary>Richardson extrapolation for a symbolic function.</summary>
        public static Rational RichardsonExtrapolation(Expression f, Expression variable, Rational x, Rational h, int order = 2, EvaluationContext? context = null) =>
            RichardsonExtrapolation(NumericHelpers.Func1(f, variable, context), x, h, order);
    }

    /// <summary>
    /// Numerical integration (quadrature)
    /// </summary>
    public static class NumericalIntegration
    {
        /// <summary>
        /// Composite Simpson's rule with adaptive step size
        /// </summary>
        /// <remarks>
        /// Adaptive Simpson with the Richardson correction $S_2+\frac{S_2-S_1}{15}$ and tolerance halving; recursion depth limited to $15$. Identical to <see cref="AxiomSharp.NumericalAnalysis.NumericalIntegration.AdaptiveQuadrature(Func{Rational, Rational}, Rational, Rational, Rational, int)"/>.
        /// </remarks>
        public static Rational AdaptiveSimpson(
            Func<Rational, Rational> f,
            Rational a,
            Rational b,
            Rational tolerance) =>
            global::AxiomSharp.NumericalAnalysis.NumericalIntegration.AdaptiveQuadrature(f, a, b, tolerance, 15).Value;

        /// <summary>
        /// Gauss-Legendre quadrature for high accuracy
        /// </summary>
        /// <remarks>
        /// $n$-point Gauss-Legendre rule with nodes computed as roots of $P_n$ (accurate to the context accuracy, default 30 digits), exact for polynomials up to degree $2n-1$.
        /// </remarks>
        public static Rational GaussLegendre(
            Func<Rational, Rational> f,
            Rational a,
            Rational b,
            int order) =>
            global::AxiomSharp.NumericalAnalysis.NumericalIntegration.GaussianQuadrature.GaussLegendre(f, a, b, order).Value;

        /// <summary>
        /// Monte Carlo integration for high-dimensional integrals
        /// </summary>
        /// <remarks>
        /// Inherently floating-point. $V\cdot\frac{1}{N}\sum f(x_i)$ over the box $\prod[l_i,u_i]$ with pseudo-random points; pass a <paramref name="seed"/> for reproducible results.
        /// </remarks>
        public static Rational MonteCarlo(
            Func<Rational[], Rational> f,
            Rational[] lowerBounds,
            Rational[] upperBounds,
            int sampleCount,
            int? seed = null)
        {
            if (lowerBounds.Length != upperBounds.Length)
            {
                throw new ArgumentException("Bounds arrays must have same length");
            }

            var dimension = lowerBounds.Length;
            var random = seed is { } s ? new Random(s) : new Random();
            var sum = Rational.Zero;
            var volume = Rational.One;

            for (int i = 0; i < dimension; i++)
            {
                volume *= (upperBounds[i] - lowerBounds[i]);
            }

            for (int sample = 0; sample < sampleCount; sample++)
            {
                var point = new Rational[dimension];
                for (int i = 0; i < dimension; i++)
                {
                    var r = new Rational(random.Next(1_000_000), 1_000_000);
                    point[i] = lowerBounds[i] + r * (upperBounds[i] - lowerBounds[i]);
                }
                sum += f(point);
            }

            return volume * sum / sampleCount;
        }
    }

    /// <summary>
    /// Systems of nonlinear equations
    /// </summary>
    public static class NonlinearSystems
    {
        /// <summary>
        /// Newton-Raphson method for systems of equations
        /// </summary>
        /// <remarks>
        /// Iterates $\mathbf{x}_{k+1}=\mathbf{x}_k-J(\mathbf{x}_k)^{-1}\mathbf{f}(\mathbf{x}_k)$ (quadratic convergence near a regular root); the linear system is solved exactly by Gauss elimination with pivoting. Stops when $\|\Delta\mathbf{x}\|\lt$ tolerance (Euclidean norm, compared as squares).
        /// A singular Jacobian raises <see cref="InvalidOperationException"/>.
        /// </remarks>
        public static Rational[] NewtonRaphsonSystem(
            Func<Rational[], Rational[]> f,
            Func<Rational[], Rational[,]> jacobian,
            Rational[] initialGuess,
            Rational tolerance = default,
            int maxIterations = 100) =>
            NewtonSystemCore(f, jacobian, initialGuess, tolerance, maxIterations, 0);

        private static Rational[] NewtonSystemCore(Func<Rational[], Rational[]> f, Func<Rational[], Rational[,]> jacobian,
            Rational[] initialGuess, Rational tolerance, int maxIterations, int bits)
        {
            tolerance = NumericHelpers.Tol(tolerance);
            var x = (Rational[])initialGuess.Clone();
            int n = x.Length;
            if (Steps.IsRecording)
            {
                Steps.AddFormula("Linearise at the current iterate and solve for the step", @"J(\mathbf{x}_k)\,\Delta\mathbf{x} = -\mathbf{f}(\mathbf{x}_k),\quad \mathbf{x}_{k+1} = \mathbf{x}_k + \Delta\mathbf{x}", rule: "Newton's method for systems");
            }

            for (int iter = 1; iter <= maxIterations; iter++)
            {
                var fx = f(x);
                var J = jacobian(x);
                var dx = Solve(J, fx.Select(v => -v).ToArray())
                         ?? throw new InvalidOperationException("The Jacobian is singular at the current iterate.");
                for (int i = 0; i < n; i++)
                {
                    x[i] = bits > 0 ? NumericHelpers.Limit(x[i] + dx[i], bits) : x[i] + dx[i];
                }

                var norm2 = dx.Aggregate(Rational.Zero, (sum, v) => sum + v * v);
                bool done = norm2 < tolerance * tolerance;
                if (Steps.IsRecording)
                {
                    using (Steps.Section($"Iteration {iter}"))
                    {
                        NumericHelpers.Values("Iterate", @"\mathbf{x}", x);
                        NumericHelpers.Value("Squared step length", @"\|\Delta\mathbf{x}\|^2", norm2);
                        Steps.AddFormula(done ? "Stopping criterion met" : "Stopping criterion not met", $"\\|\\Delta\\mathbf{{x}}\\|^2 {(done ? "<" : @"\ge")} \\text{{tol}}^2");
                    }
                }

                if (done)
                {
                    break;
                }
            }
            return x;
        }

        /// <summary>
        /// Newton-Raphson method for a system of symbolic equations $f_i(x_1,\dots,x_n)=0$ with the Jacobian derived symbolically.
        /// </summary>
        /// <param name="functions">The left-hand sides $f_i$.</param>
        /// <param name="variables">The unknowns (as many as functions).</param>
        /// <param name="initialGuess">Start vector.</param>
        /// <param name="context">Constants, user functions, accuracy.</param>
        /// <param name="tolerance">Tolerance on the step length, default $10^{-6}$.</param>
        /// <param name="maxIterations">Iteration limit.</param>
        public static Rational[] NewtonRaphsonSystem(
            Expression[] functions,
            Expression[] variables,
            Rational[] initialGuess,
            EvaluationContext? context = null,
            Rational tolerance = default,
            int maxIterations = 100)
        {
            if (functions.Length != variables.Length || variables.Length != initialGuess.Length)
            {
                throw new ArgumentException("Number of functions, variables and start values must agree");
            }

            var names = variables.Select(v => NumericHelpers.AsVariable(v).Name).ToArray();
            var ctx = context ?? EvaluationContext.Empty;
            var fc = functions.Select(e => e.Compile(ctx, names)).ToArray();
            var jac = global::AxiomSharp.Calculus.DifferentialCalculus.Jacobian(functions, variables.Select(NumericHelpers.AsVariable).ToArray());
            var jc = new CompiledExpression[functions.Length, variables.Length];
            for (int i = 0; i < functions.Length; i++)
            {
                for (int j = 0; j < variables.Length; j++)
                {
                    jc[i, j] = jac[i, j].Compile(ctx, names);
                }
            }

            if (Steps.IsRecording)
            {
                Steps.AddFormula("Jacobian matrix of partial derivatives", @"J_{ij} = \frac{\partial f_i}{\partial x_j}");
            }

            return NewtonSystemCore(
                x => fc.Select(c => c.Invoke(x)).ToArray(),
                x =>
                {
                    var m = new Rational[jc.GetLength(0), jc.GetLength(1)];
                    for (int i = 0; i < m.GetLength(0); i++)
                    {
                        for (int j = 0; j < m.GetLength(1); j++)
                        {
                            m[i, j] = jc[i, j].Invoke(x);
                        }
                    }

                    return m;
                },
                initialGuess, tolerance, maxIterations, NumericHelpers.Bits(context));
        }

        /// <summary>
        /// Broyden's method (quasi-Newton method)
        /// Approximates Jacobian using secant updates
        /// </summary>
        /// <remarks>
        /// Quasi-Newton iteration: the Jacobian approximation $B_0$ is a forward-difference Jacobian at the start (step $10^{-6}$), then updated by the rank-one (Broyden) formula
        /// $B_{k+1}=B_k+\frac{(\Delta\mathbf{f}-B_k\Delta\mathbf{x})\Delta\mathbf{x}^{\top}}{\Delta\mathbf{x}^{\top}\Delta\mathbf{x}}$; one function evaluation per step instead of a Jacobian.
        /// </remarks>
        public static Rational[] BroydenMethod(
            Func<Rational[], Rational[]> f,
            Rational[] initialGuess,
            Rational tolerance = default,
            int maxIterations = 100)
        {
            tolerance = NumericHelpers.Tol(tolerance);
            var x = (Rational[])initialGuess.Clone();
            int n = x.Length;
            var fx = f(x);
            var B = Zeros(n, n);
            var eps = new Rational(1, 1_000_000);
            for (int j = 0; j < n; j++)
            {
                var xp = (Rational[])x.Clone();
                xp[j] += eps;
                var fp = f(xp);
                for (int i = 0; i < n; i++)
                {
                    B[i, j] = (fp[i] - fx[i]) / eps;
                }
            }
            if (Steps.IsRecording)
            {
                Steps.AddFormula("Rank-one update of the Jacobian approximation", @"B_{k+1} = B_k + \frac{(\Delta\mathbf{f} - B_k\Delta\mathbf{x})\,\Delta\mathbf{x}^{\top}}{\Delta\mathbf{x}^{\top}\Delta\mathbf{x}}", rule: "Broyden's method");
            }

            for (int iter = 1; iter <= maxIterations; iter++)
            {
                var dx = Solve(B, fx.Select(v => -v).ToArray())
                         ?? throw new InvalidOperationException("The Jacobian approximation is singular.");
                var xNew = new Rational[n];
                for (int i = 0; i < n; i++)
                {
                    xNew[i] = x[i] + dx[i];
                }

                var fNew = f(xNew);
                var dxTdx = dx.Aggregate(Rational.Zero, (s, v) => s + v * v);
                var norm2 = dxTdx;
                if (!dxTdx.IsZero)
                {
                    var y = new Rational[n];
                    for (int i = 0; i < n; i++)
                    {
                        y[i] = fNew[i] - fx[i];
                    }

                    var Bdx = Zeros(n);
                    for (int i = 0; i < n; i++)
                    {
                        for (int j = 0; j < n; j++)
                        {
                            Bdx[i] += B[i, j] * dx[j];
                        }
                    }

                    for (int i = 0; i < n; i++)
                    {
                        for (int j = 0; j < n; j++)
                        {
                            B[i, j] += (y[i] - Bdx[i]) * dx[j] / dxTdx;
                        }
                    }
                }
                x = xNew; fx = fNew;
                bool done = norm2 < tolerance * tolerance;
                if (Steps.IsRecording)
                {
                    using (Steps.Section($"Iteration {iter}"))
                    {
                        NumericHelpers.Values("Iterate", @"\mathbf{x}", x);
                        NumericHelpers.Value("Squared step length", @"\|\Delta\mathbf{x}\|^2", norm2);
                    }
                }

                if (done)
                {
                    break;
                }
            }
            return x;
        }
    }

    /// <summary>
    /// Optimization algorithms
    /// </summary>
    public static partial class OptimizationAlgorithms
    {
        /// <summary>
        /// Golden section search for one-dimensional optimization
        /// </summary>
        /// <remarks>
        /// Shrinks $[a,b]$ by the factor $\frac{\sqrt{5}-1}{2}\approx0.618$ per step for a unimodal $f$ and returns the midpoint of the final interval; $\sqrt5$ is evaluated to <paramref name="context"/> accuracy (default 30 digits).
        /// </remarks>
        public static Rational GoldenSectionSearch(
            Func<Rational, Rational> f,
            Rational a,
            Rational b,
            Rational tolerance = default,
            EvaluationContext? context = null)
        {
            tolerance = NumericHelpers.Tol(tolerance);
            int bits = NumericHelpers.Bits(context);
            var phi = (RationalMath.Sqrt(new Rational(5), (context ?? EvaluationContext.Empty).Digits) + 1) / 2;
            var resphi = 2 - phi;
            if (Steps.IsRecording)
            {
                Steps.AddFormula("Probe two interior points at the golden ratio; the sub-interval around the smaller value keeps the minimum", @"x_1 = a + (2-\varphi)(b-a),\quad x_2 = b - (2-\varphi)(b-a)", rule: "golden section search");
            }

            var x1 = a + resphi * (b - a);
            var x2 = b - resphi * (b - a);
            var f1 = f(x1);
            var f2 = f(x2);
            int k = 0;

            while (Rational.Abs(b - a) > tolerance)
            {
                if (f1 < f2)
                {
                    b = x2; x2 = x1; f2 = f1;
                    x1 = NumericHelpers.Limit(a + resphi * (b - a), bits);
                    f1 = f(x1);
                }
                else
                {
                    a = x1; x1 = x2; f1 = f2;
                    x2 = NumericHelpers.Limit(b - resphi * (b - a), bits);
                    f2 = f(x2);
                }
                k++;
                if (Steps.IsRecording)
                {
                    using (Steps.Section($"Iteration {k}"))
                    {
                        Steps.AddFormula("New interval", $"[a,b] = [{NumericHelpers.Fmt(a)},\\ {NumericHelpers.Fmt(b)}]");
                        NumericHelpers.Value("Interval length", "b-a", b - a);
                    }
                }
            }

            return (a + b) / 2;
        }

        /// <summary>Golden section search for a symbolic function.</summary>
        public static Rational GoldenSectionSearch(Expression f, Expression variable, Rational a, Rational b,
            Rational tolerance = default, EvaluationContext? context = null) =>
            GoldenSectionSearch(NumericHelpers.Func1(f, variable, context), a, b, tolerance, context);

        /// <summary>
        /// Nelder-Mead simplex method for multidimensional optimization
        /// </summary>
        /// <remarks>
        /// The parameter <c>initialSimplex</c> is a single start point; the simplex is built by adding <paramref name="step"/> (default $1$) in every coordinate direction. For a user-chosen simplex use the overload taking $n+1$ vertices.
        /// </remarks>
        public static Rational[] NelderMead(
            Func<Rational[], Rational> f,
            Rational[] initialSimplex,
            Rational tolerance = default,
            int maxIterations = 1000,
            Rational step = default)
        {
            if (step == default)
            {
                step = Rational.One;
            }

            int n = initialSimplex.Length;
            var simplex = new Rational[n + 1][];
            simplex[0] = (Rational[])initialSimplex.Clone();
            for (int i = 1; i <= n; i++)
            {
                simplex[i] = (Rational[])initialSimplex.Clone();
                simplex[i][i - 1] += step;
            }
            return NelderMead(f, simplex, tolerance, maxIterations);
        }

        /// <summary>
        /// Nelder-Mead simplex method with a given initial simplex of $n+1$ vertices in $\mathbb{R}^n$
        /// </summary>
        /// <remarks>
        /// Reflection $\alpha=1$, expansion $\gamma=2$, outside and inside contraction $\rho=\tfrac12$, shrink $\sigma=\tfrac12$.
        /// Stops when the spread of the vertex values and the diameter of the simplex are both below the tolerance. Derivative-free, no convergence guarantee for general $f$.
        /// </remarks>
        public static Rational[] NelderMead(
            Func<Rational[], Rational> f,
            Rational[][] initialSimplex,
            Rational tolerance = default,
            int maxIterations = 1000)
        {
            tolerance = NumericHelpers.Tol(tolerance);
            int n = initialSimplex.Length - 1;
            if (n < 1 || initialSimplex.Any(v => v.Length != n))
            {
                throw new ArgumentException("A simplex in R^n needs n+1 vertices of dimension n", nameof(initialSimplex));
            }

            const int bits = 160;
            var simplex = initialSimplex.Select(v => (Rational[])v.Clone()).ToArray();
            var values = simplex.Select(f).ToArray();
            var two = new Rational(2);
            var half = new Rational(1, 2);

            Rational[] Combine(Rational[] c, Rational[] p, Rational t)   // c + t (p - c)
            {
                var r = new Rational[n];
                for (int j = 0; j < n; j++)
                {
                    r[j] = NumericHelpers.Limit(c[j] + t * (p[j] - c[j]), bits);
                }

                return r;
            }

            if (Steps.IsRecording)
            {
                Steps.AddFormula("Reflect the worst vertex through the centroid of the others; expand, contract or shrink depending on the new value",
                    @"x_r = c + (c - x_w),\quad x_e = c + 2(x_r - c),\quad x_c = c + \tfrac12(x_{r|w} - c)", rule: "Nelder-Mead simplex");
            }

            for (int iter = 1; iter <= maxIterations; iter++)
            {
                var order = Enumerable.Range(0, n + 1).OrderBy(i => values[i]).ToArray();
                simplex = order.Select(i => simplex[i]).ToArray();
                values = order.Select(i => values[i]).ToArray();

                var spread = values[n] - values[0];
                var diameter = Rational.Zero;
                for (int i = 1; i <= n; i++)
                {
                    for (int j = 0; j < n; j++)
                    {
                        diameter = diameter > Rational.Abs(simplex[i][j] - simplex[0][j]) ? diameter : Rational.Abs(simplex[i][j] - simplex[0][j]);
                    }
                }

                if (spread < tolerance && diameter < tolerance)
                {
                    break;
                }

                var centroid = Zeros(n);
                for (int i = 0; i < n; i++)
                {
                    for (int j = 0; j < n; j++)
                    {
                        centroid[j] += simplex[i][j];
                    }
                }

                for (int j = 0; j < n; j++)
                {
                    centroid[j] /= n;
                }

                var worst = simplex[n];
                var reflected = Combine(centroid, worst, Rational.NegativeOne);
                var fr = f(reflected);
                string action;
                if (fr >= values[0] && fr < values[n - 1])
                {
                    simplex[n] = reflected; values[n] = fr; action = "reflection";
                }
                else if (fr < values[0])
                {
                    var expanded = Combine(centroid, reflected, two);
                    var fe = f(expanded);
                    if (fe < fr) { simplex[n] = expanded; values[n] = fe; action = "expansion"; }
                    else { simplex[n] = reflected; values[n] = fr; action = "reflection"; }
                }
                else
                {
                    bool outside = fr < values[n];
                    var contracted = Combine(centroid, outside ? reflected : worst, half);
                    var fc = f(contracted);
                    if (outside ? fc <= fr : fc < values[n])
                    {
                        simplex[n] = contracted; values[n] = fc; action = outside ? "outside contraction" : "inside contraction";
                    }
                    else
                    {
                        for (int i = 1; i <= n; i++)
                        {
                            simplex[i] = Combine(simplex[0], simplex[i], half);
                            values[i] = f(simplex[i]);
                        }
                        action = "shrink";
                    }
                }
                if (Steps.IsRecording)
                {
                    using (Steps.Section($"Iteration {iter}"))
                    {
                        Steps.Add($"Step: {action}");
                        NumericHelpers.Value("Best value", "f_{\\min}", values.Min());
                        NumericHelpers.Value("Spread of the vertex values", @"f_{\max}-f_{\min}", values.Max() - values.Min());
                    }
                }
            }

            var best = Enumerable.Range(0, n + 1).OrderBy(i => values[i]).First();
            return simplex[best];
        }

        /// <summary>Nelder-Mead for a symbolic function of the given variables.</summary>
        /// <param name="f">The function.</param>
        /// <param name="variables">Its variables.</param>
        /// <param name="start">Start point.</param>
        /// <param name="context">Constants, user functions, accuracy.</param>
        /// <param name="tolerance">Tolerance, default $10^{-6}$.</param>
        /// <param name="maxIterations">Iteration limit.</param>
        /// <param name="step">Edge offset of the initial simplex (default $1$).</param>
        public static Rational[] NelderMead(Expression f, Expression[] variables, Rational[] start,
            EvaluationContext? context = null, Rational tolerance = default, int maxIterations = 1000, Rational step = default)
        {
            var c = f.Compile(context ?? EvaluationContext.Empty, variables.Select(v => NumericHelpers.AsVariable(v).Name).ToArray());
            return NelderMead(p => c.Invoke(p), start, tolerance, maxIterations, step);
        }
    }
}
