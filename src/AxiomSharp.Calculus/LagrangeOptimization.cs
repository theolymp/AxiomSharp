using System;
using System.Collections.Generic;
using System.Linq;
using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Calculus;

/// <summary>
/// Lagrange multiplier optimization
/// Implements constrained optimization using method of Lagrange multipliers
/// </summary>
public static class LagrangeOptimization
{
    /// <summary>
    /// Optimization result with constraint information
    /// </summary>
    public class OptimizationResult
    {
        /// <summary>Coordinates of the found stationary point, in the order of <c>VariableNames</c>.</summary>
        public Rational[] OptimalPoint { get; set; } = [];
        /// <summary>Value of the objective function at <c>OptimalPoint</c>.</summary>
        public Rational OptimalValue { get; set; }
        /// <summary>Lagrange multipliers $\lambda_1, \dots, \lambda_m$ of the constraints.</summary>
        public Rational[] LagrangeMultipliers { get; set; } = [];
        /// <summary>Classification of the stationary point.</summary>
        public OptimizationType Type { get; set; }
        /// <summary><c>true</c> if the numerical iteration converged.</summary>
        public bool Converged { get; set; } = true;
        /// <summary>Names of the optimisation variables.</summary>
        public string[] VariableNames { get; set; } = [];
        /// <summary>Number of iterations performed.</summary>
        public int Iterations { get; set; }
        /// <summary>Convergence tolerance that was used.</summary>
        public Rational Tolerance { get; set; }

        /// <inheritdoc/>
        public override string ToString()
        {
            var coords = string.Join(", ", VariableNames.Zip(OptimalPoint, (var, val) => $"{var}={val}"));
            var multipliers = string.Join(", ", LagrangeMultipliers.Select((λ, i) => $"λ{i + 1}={λ}"));
            return $"{Type} at ({coords}), f = {OptimalValue}, multipliers: ({multipliers})";
        }
    }

    /// <summary>
    /// Single constraint optimization: optimize f(x) subject to g(x) = 0
    /// </summary>
    public static OptimizationResult OptimizeWithSingleConstraint(
        MultivariableFunction objective,
        MultivariableFunction constraint,
        Rational[] initialGuess,
        Rational tolerance = default,
        int maxIterations = 100)
    {
        if (tolerance == default)
        {
            tolerance = new Rational(1, 1000000);
        }

        if (objective.Variables.Count != constraint.Variables.Count)
        {
            throw new ArgumentException("Objective and constraint must have same number of variables");
        }

        if (initialGuess.Length != objective.Variables.Count)
        {
            throw new ArgumentException("Initial guess must have same dimension as objective function");
        }

        // Build Lagrangian: L(x, λ) = f(x) - λg(x)
        var lagrangian = BuildLagrangian(objective, new[] { constraint });

        // Find critical points using Newton's method
        return SolveLagrangeSystem(objective, new[] { constraint }, initialGuess, tolerance, maxIterations);
    }

    /// <summary>
    /// Multiple constraint optimization: optimize f(x) subject to g₁(x) = 0, g₂(x) = 0, ...
    /// </summary>
    public static OptimizationResult OptimizeWithMultipleConstraints(
        MultivariableFunction objective,
        MultivariableFunction[] constraints,
        Rational[] initialGuess,
        Rational tolerance = default,
        int maxIterations = 100)
    {
        if (tolerance == default)
        {
            tolerance = new Rational(1, 1000000);
        }

        // Verify dimensions
        var n = objective.Variables.Count;
        if (constraints.Any(g => g.Variables.Count != n))
        {
            throw new ArgumentException("All functions must have same number of variables");
        }

        if (initialGuess.Length != n)
        {
            throw new ArgumentException("Initial guess dimension mismatch");
        }

        if (constraints.Length >= n)
        {
            throw new ArgumentException("Too many constraints - system would be over-determined");
        }

        return SolveLagrangeSystem(objective, constraints, initialGuess, tolerance, maxIterations);
    }

    /// <summary>
    /// Solve the Lagrange system ∇L = 0
    /// </summary>
    private static OptimizationResult SolveLagrangeSystem(
        MultivariableFunction objective,
        MultivariableFunction[] constraints,
        Rational[] initialGuess,
        Rational tolerance,
        int maxIterations)
    {
        var n = objective.Variables.Count; // Number of variables
        var m = constraints.Length;        // Number of constraints
        var totalVars = n + m;            // Variables + multipliers

        // Current point: [x₁, x₂, ..., xₙ, λ₁, λ₂, ..., λₘ]
        var current = new Rational[totalVars];
        Array.Copy(initialGuess, 0, current, 0, n);

        // Initialize multipliers to small values
        for (int i = n; i < totalVars; i++)
        {
            current[i] = new Rational(1, 100);
        }

        for (int iteration = 0; iteration < maxIterations; iteration++)
        {
            // Compute gradient of Lagrangian and constraint values
            var gradientAndConstraints = EvaluateGradientAndConstraints(
                objective, constraints, current, n, m);

            // Check convergence
            var maxError = gradientAndConstraints.Max(g => Rational.Abs(g));
            if (maxError < tolerance)
            {
                // Extract solution
                var optimalPoint = new Rational[n];
                var multipliers = new Rational[m];
                Array.Copy(current, 0, optimalPoint, 0, n);
                Array.Copy(current, n, multipliers, 0, m);

                var optimalValue = objective.Evaluate(optimalPoint);
                var type = ClassifyOptimum(objective, constraints, optimalPoint, multipliers);

                return new OptimizationResult
                {
                    OptimalPoint = optimalPoint,
                    OptimalValue = optimalValue,
                    LagrangeMultipliers = multipliers,
                    Type = type,
                    Converged = true,
                    VariableNames = objective.Variables.ToArray(),
                    Iterations = iteration + 1,
                    Tolerance = tolerance
                };
            }

            // Newton's step: solve Jacobian * step = -gradient
            var jacobian = ComputeLagrangianJacobian(objective, constraints, current, n, m);
            var step = SolveLinearSystem(jacobian, gradientAndConstraints.Select(g => -g).ToArray());

            if (step == null)
            {
                // Jacobian is singular - try modified step
                step = new Rational[totalVars];
                for (int i = 0; i < totalVars; i++)
                {
                    step[i] = -gradientAndConstraints[i] * new Rational(1, 10);
                }
            }

            // Update current point with line search
            var alpha = LineSearch(objective, constraints, current, step, n, m);
            for (int i = 0; i < totalVars; i++)
            {
                current[i] += alpha * step[i];
            }
        }

        // Did not converge
        var finalPoint = new Rational[n];
        var finalMultipliers = new Rational[m];
        Array.Copy(current, 0, finalPoint, 0, n);
        Array.Copy(current, n, finalMultipliers, 0, m);

        return new OptimizationResult
        {
            OptimalPoint = finalPoint,
            OptimalValue = objective.Evaluate(finalPoint),
            LagrangeMultipliers = finalMultipliers,
            Type = OptimizationType.Unknown,
            Converged = false,
            VariableNames = objective.Variables.ToArray(),
            Iterations = maxIterations,
            Tolerance = tolerance
        };
    }

    /// <summary>
    /// Build Lagrangian function L(x, λ) = f(x) - Σλᵢgᵢ(x)
    /// </summary>
    private static Expression BuildLagrangian(MultivariableFunction objective, MultivariableFunction[] constraints)
    {
        var lagrangian = objective.Expression;

        for (int i = 0; i < constraints.Length; i++)
        {
            var lambda = Expression.Variable($"λ{i + 1}");
            lagrangian = lagrangian - lambda * constraints[i].Expression;
        }

        return lagrangian;
    }

    /// <summary>
    /// Evaluate gradient of Lagrangian and constraint values
    /// </summary>
    private static Rational[] EvaluateGradientAndConstraints(
        MultivariableFunction objective,
        MultivariableFunction[] constraints,
        Rational[] point,
        int n, int m)
    {
        var result = new Rational[n + m];
        var variables = objective.Variables.ToArray();
        var variableValues = point.Take(n).ToArray();
        var multipliers = point.Skip(n).Take(m).ToArray();

        // Create substitution dictionary
        var substitutions = new Dictionary<string, Rational>();
        for (int i = 0; i < n; i++)
        {
            substitutions[variables[i]] = variableValues[i];
        }

        // Gradient of objective function
        var objectiveGradient = objective.Gradient();
        for (int i = 0; i < n; i++)
        {
            result[i] = objectiveGradient.Components[i].Evaluate(substitutions);
        }

        // Subtract λⱼ * ∇gⱼ for each constraint
        for (int j = 0; j < m; j++)
        {
            var constraintGradient = constraints[j].Gradient();
            for (int i = 0; i < n; i++)
            {
                result[i] -= multipliers[j] * constraintGradient.Components[i].Evaluate(substitutions);
            }
        }

        // Constraint values (should be zero at optimum)
        for (int j = 0; j < m; j++)
        {
            result[n + j] = constraints[j].Evaluate(variableValues);
        }

        return result;
    }

    /// <summary>
    /// Compute Jacobian matrix of the Lagrangian system
    /// </summary>
    private static Rational[,] ComputeLagrangianJacobian(
        MultivariableFunction objective,
        MultivariableFunction[] constraints,
        Rational[] point,
        int n, int m)
    {
        var jacobian = new Rational[n + m, n + m];
        var variables = objective.Variables.ToArray();
        var variableValues = point.Take(n).ToArray();
        var multipliers = point.Skip(n).Take(m).ToArray();

        var substitutions = new Dictionary<string, Rational>();
        for (int i = 0; i < n; i++)
        {
            substitutions[variables[i]] = variableValues[i];
        }

        // Hessian of objective function
        var objectiveHessian = objective.Hessian();
        for (int i = 0; i < n; i++)
        {
            for (int j = 0; j < n; j++)
            {
                jacobian[i, j] = objectiveHessian.Matrix[i, j].Evaluate(substitutions);
            }
        }

        // Subtract λₖ * Hessian(gₖ) for each constraint
        for (int k = 0; k < m; k++)
        {
            var constraintHessian = constraints[k].Hessian();
            for (int i = 0; i < n; i++)
            {
                for (int j = 0; j < n; j++)
                {
                    jacobian[i, j] -= multipliers[k] * constraintHessian.Matrix[i, j].Evaluate(substitutions);
                }
            }
        }

        // Constraint gradients
        for (int k = 0; k < m; k++)
        {
            var constraintGradient = constraints[k].Gradient();
            for (int i = 0; i < n; i++)
            {
                var gradValue = constraintGradient.Components[i].Evaluate(substitutions);
                jacobian[i, n + k] = -gradValue; // ∇gₖ
                jacobian[n + k, i] = gradValue;  // (∇gₖ)ᵀ
            }
        }

        // Bottom-right block is zero (∂gᵢ/∂λⱼ = 0)
        for (int i = n; i < n + m; i++)
        {
            for (int j = n; j < n + m; j++)
            {
                jacobian[i, j] = Rational.Zero;
            }
        }

        return jacobian;
    }

    /// <summary>
    /// Solve linear system Ax = b using Gaussian elimination (simplified)
    /// </summary>
    private static Rational[]? SolveLinearSystem(Rational[,] A, Rational[] b) => FieldMath.Solve(A, b);

    /// <summary>
    /// Simple line search to ensure improvement
    /// </summary>
    private static Rational LineSearch(
        MultivariableFunction objective,
        MultivariableFunction[] constraints,
        Rational[] current,
        Rational[] direction,
        int n, int m)
    {
        var alphas = new[] { Rational.One, new Rational(1, 2), new Rational(1, 4), new Rational(1, 8) };

        // Merit function: f(x) + penalty * Σ|gᵢ(x)|
        var penalty = new Rational(100);
        var currentMerit = ComputeMerit(objective, constraints, current.Take(n).ToArray(), penalty);

        foreach (var alpha in alphas)
        {
            var testPoint = new Rational[n];
            for (int i = 0; i < n; i++)
            {
                testPoint[i] = current[i] + alpha * direction[i];
            }

            var testMerit = ComputeMerit(objective, constraints, testPoint, penalty);
            if (testMerit < currentMerit)
            {
                return alpha;
            }
        }

        return new Rational(1, 10); // Small step if no improvement found
    }

    /// <summary>
    /// Compute merit function for line search
    /// </summary>
    private static Rational ComputeMerit(
        MultivariableFunction objective,
        MultivariableFunction[] constraints,
        Rational[] point,
        Rational penalty)
    {
        var merit = objective.Evaluate(point);

        foreach (var constraint in constraints)
        {
            merit += penalty * Rational.Abs(constraint.Evaluate(point));
        }

        return merit;
    }

    /// <summary>
    /// Classify the type of critical point found
    /// </summary>
    /// <summary>
    /// Second-order test with the bordered Hesse matrix of $L = f - \sum_j \lambda_j g_j$ at the point (see
    /// <see cref="MultivariableExtrema"/>): constrained minimum, maximum, saddle point, or <see cref="OptimizationType.Unknown"/>
    /// if a minor vanishes.
    /// </summary>
    private static OptimizationType ClassifyOptimum(
        MultivariableFunction objective,
        MultivariableFunction[] constraints,
        Rational[] point,
        Rational[] multipliers)
    {
        int n = objective.Variables.Count, m = constraints.Length;
        var vars = objective.Variables;
        Expression lagrangian = objective.Expression;
        for (int j = 0; j < m; j++)
        {
            lagrangian -= Expression.Constant(multipliers[j]) * constraints[j].Expression;
        }

        var ctx = EvaluationContext.Empty.WithDigits(40);
        for (int i = 0; i < n; i++)
        {
            ctx = ctx.With(vars[i], point[i]);
        }

        Expression At(Expression e) => Expression.Constant(RationalMath.Round(e.Evaluate(ctx), 30));
        var size = m + n;
        var b = new Expression[size, size];
        for (int r = 0; r < size; r++)
        {
            for (int c = 0; c < size; c++)
            {
                if (r < m && c < m)
                {
                    b[r, c] = Expression.Constant(Rational.Zero);
                }
                else if (r < m)
                {
                    b[r, c] = At(constraints[r].Expression.Differentiate(vars[c - m]));
                }
                else if (c < m)
                {
                    b[r, c] = At(constraints[c].Expression.Differentiate(vars[r - m]));
                }
                else
                {
                    b[r, c] = At(lagrangian.Differentiate(vars[r - m]).Differentiate(vars[c - m]));
                }
            }
        }

        return MultivariableExtrema.ClassifyBordered(b, m, n) switch
        {
            CriticalPointType.LocalMinimum => OptimizationType.LocalMinimum,
            CriticalPointType.LocalMaximum => OptimizationType.LocalMaximum,
            CriticalPointType.SaddlePoint => OptimizationType.SaddlePoint,
            _ => OptimizationType.Unknown,
        };
    }

    /// <summary>
    /// Classical optimization problems
    /// </summary>
    public static class ClassicalProblems
    {
        /// <summary>
        /// Find point on curve closest to given point
        /// </summary>
        public static OptimizationResult ClosestPointOnCurve(
            MultivariableFunction curveConstraint,
            Rational[] targetPoint,
            Rational[] initialGuess)
        {
            // Minimize distance squared: f(x,y) = (x-a)² + (y-b)²
            var x = Expression.Variable("x");
            var y = Expression.Variable("y");
            var a = targetPoint[0];
            var b = targetPoint[1];

            var distanceSquared = (x - Expression.Constant(a)) * (x - Expression.Constant(a)) +
                                (y - Expression.Constant(b)) * (y - Expression.Constant(b));

            var objective = new MultivariableFunction(distanceSquared, "x", "y");

            return OptimizeWithSingleConstraint(objective, curveConstraint, initialGuess);
        }

        /// <summary>
        /// Maximize/minimize area of rectangle with given perimeter
        /// </summary>
        public static OptimizationResult RectangleAreaOptimization(Rational perimeter, bool maximize = true)
        {
            // Variables: width and height
            var w = Expression.Variable("w");
            var h = Expression.Variable("h");

            // Objective: area = w * h
            var area = w * h;
            var objective = new MultivariableFunction(maximize ? area : -area, "w", "h");

            // Constraint: perimeter = 2w + 2h
            var perimeterConstraint = Expression.Constant(new Rational(2)) * w + Expression.Constant(new Rational(2)) * h - Expression.Constant(perimeter);
            var constraint = new MultivariableFunction(perimeterConstraint, "w", "h");

            var initialGuess = new[] { perimeter / new Rational(8), perimeter / new Rational(8) };

            return OptimizeWithSingleConstraint(objective, constraint, initialGuess);
        }

        /// <summary>
        /// Minimize the surface area $2\pi r^2 + 2\pi rh$ of a closed cylinder with volume $\pi r^2h = V \gt 0$. The stationary
        /// point of the Lagrange function has a closed form, $r = \sqrt[3]{V/(2\pi)}$, $h = 2r$, $\lambda = 2/r$, with area
        /// $6\pi r^2$: it is evaluated directly (variables <c>r</c>, <c>h</c>, no iteration), for volumes of any size.
        /// </summary>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="volume"/> is not positive.</exception>
        public static OptimizationResult CylinderSurfaceAreaOptimization(Rational volume)
        {
            ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(volume, Rational.Zero, nameof(volume));

            // so many more digits of pi and of the root that even the constraint residual of a huge volume is small
            var digits = RationalMath.DefaultDigits
                + (int)Math.Max(0, (volume.Numerator.GetBitLength() - volume.Denominator.GetBitLength()) / 3 + 1);
            var pi = RationalMath.Pi(digits);
            var radius = RationalMath.Root(volume / (2 * pi), 3, digits);

            return new OptimizationResult
            {
                OptimalPoint = [radius, 2 * radius],
                OptimalValue = 6 * pi * radius * radius,
                LagrangeMultipliers = [2 / radius],
                Type = OptimizationType.LocalMinimum,
                Converged = true,
                VariableNames = ["r", "h"],
                Iterations = 0,
                Tolerance = new Rational(1, 1000000),
            };
        }
    }
}

/// <summary>
/// Types of optimization results
/// </summary>
public enum OptimizationType
{
    /// <summary>Local minimum.</summary>
    LocalMinimum,
    /// <summary>Local maximum.</summary>
    LocalMaximum,
    /// <summary>Local extremum whose kind (minimum or maximum) was not determined.</summary>
    LocalExtremum,
    /// <summary>Saddle point.</summary>
    SaddlePoint,
    /// <summary>Classification not possible.</summary>
    Unknown
}
