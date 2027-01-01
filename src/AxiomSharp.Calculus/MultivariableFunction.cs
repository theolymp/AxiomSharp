using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Core.Solving;

namespace AxiomSharp.Calculus;

/// <summary>
/// Multivariable function representation
/// Supports functions of multiple variables with partial differentiation
/// </summary>
public class MultivariableFunction
{
    /// <summary>The expression $f(x_1, \dots, x_n)$.</summary>
    public Expression Expression { get; }
    /// <summary>Names of the variables $x_1, \dots, x_n$ in argument order.</summary>
    public List<string> Variables { get; }
    /// <summary>Number $n$ of variables.</summary>
    public int Dimension => Variables.Count;

    // the listed variable or the one of that name in the expression, not the shared one, so that results keep it
    private VariableExpression Coordinate(string name) =>
        _symbols.TryGetValue(name, out var own) ? new VariableExpression(own) : Expression.Variable(name);

    /// <summary>Creates $f(x_1, \dots, x_n)$ from an expression and the ordered variable names.</summary>
    public MultivariableFunction(Expression expression, params string[] variables)
    {
        Expression = expression ?? throw new ArgumentNullException(nameof(expression));
        Variables = variables?.ToList() ?? throw new ArgumentNullException(nameof(variables));

        if (Variables.Count == 0)
        {
            throw new ArgumentException("At least one variable must be specified");
        }

        _symbols = CoordinateSymbols.Of([expression], Variables, null);
    }

    private readonly Dictionary<string, Symbol> _symbols;

    /// <summary>Creates $f(x_1, \dots, x_n)$ from typed variables: <c>new MultivariableFunction(f, x, y)</c>.</summary>
    /// <exception cref="ArgumentException">
    /// Two listed variables, or a listed one and another variable of the expression, share a name: the function knows its
    /// variables by name.
    /// </exception>
    public MultivariableFunction(Expression expression, params VariableList variables) : this(expression, variables.Names) =>
        _symbols = CoordinateSymbols.Of([Expression], Variables, variables);

    /// <summary>
    /// Evaluate function at specific point
    /// </summary>
    public Rational Evaluate(params Rational[] values)
    {
        if (values.Length != Variables.Count)
        {
            throw new ArgumentException($"Expected {Variables.Count} values, got {values.Length}");
        }

        var substitutions = new Dictionary<string, Rational>();
        for (int i = 0; i < Variables.Count; i++)
        {
            substitutions[Variables[i]] = values[i];
        }

        return Expression.Evaluate(substitutions);
    }

    /// <summary>The value for values given by variable, in any order: <c>f.Evaluate(x.Is(1), y.Is(2))</c>.</summary>
    /// <exception cref="ArgumentException">A value is for no variable of the function, given twice or missing.</exception>
    [OverloadResolutionPriority(-1)]
    public Rational Evaluate(params ReadOnlySpan<Binding> values)
    {
        var substitutions = new Dictionary<string, Rational>(StringComparer.Ordinal);
        foreach (var value in values)
        {
            if (!Variables.Contains(value.Name))
            {
                throw new ArgumentException($"'{value.Name}' is not a variable of the function; its variables are {string.Join(", ", Variables)}.", nameof(values));
            }

            if (!substitutions.TryAdd(value.Name, value.Value))
            {
                throw new ArgumentException($"The variable '{value.Name}' is given twice.", nameof(values));
            }
        }

        var missing = Variables.Where(v => !substitutions.ContainsKey(v)).ToList();
        return missing.Count == 0
            ? Expression.Evaluate(substitutions)
            : throw new ArgumentException($"The value(s) of {string.Join(", ", missing)} are missing.", nameof(values));
    }

    /// <summary>
    /// Evaluate function with variable substitutions
    /// </summary>
    public Rational Evaluate(Dictionary<string, Rational> substitutions)
    {
        return Expression.Evaluate(substitutions);
    }

    /// <summary>
    /// Compute partial derivative with respect to variable
    /// </summary>
    public MultivariableFunction PartialDerivative(string variable)
    {
        if (!Variables.Contains(variable))
        {
            throw new ArgumentException($"Variable '{variable}' not found in function variables");
        }

        var derivative = Expression.Differentiate(variable);
        return new MultivariableFunction(derivative, Variables.ToArray());
    }

    /// <summary>Partial derivative with respect to a typed variable.</summary>
    public MultivariableFunction PartialDerivative(VariableExpression variable) =>
        _symbols.TryGetValue(variable.Name, out var own) && own != variable.Symbol
            ? throw new ArgumentException($"'{variable.Name}' here is another variable than the one of the function.", nameof(variable))
            : PartialDerivative(variable.Name);

    /// <summary>
    /// Compute gradient vector ∇f = (∂f/∂x₁, ∂f/∂x₂, ..., ∂f/∂xₙ)
    /// </summary>
    public VectorField Gradient()
    {
        var partialDerivatives = Variables.Select(var => Expression.Differentiate(var)).ToArray();
        return new VectorField(partialDerivatives, Variables.ToArray());
    }

    /// <summary>
    /// Compute Hessian matrix (matrix of second partial derivatives)
    /// </summary>
    public HessianMatrix Hessian()
    {
        var n = Variables.Count;
        var hessian = new Expression[n, n];

        for (int i = 0; i < n; i++)
        {
            for (int j = 0; j < n; j++)
            {
                // ∂²f/∂xi∂xj
                var firstDerivative = Expression.Differentiate(Variables[i]);
                var secondDerivative = firstDerivative.Differentiate(Variables[j]);
                hessian[i, j] = secondDerivative;
            }
        }

        return new HessianMatrix(hessian, Variables.ToArray());
    }

    /// <summary>
    /// Critical points $\nabla f = 0$, found by Newton's method $x_{k+1} = x_k - H_f(x_k)^{-1}\nabla f(x_k)$ in exact rational
    /// arithmetic (rounded to 40 digits per step) from the starting points of the grid $\{-2, -1, 0, 1, 2\}^{n}$ ($n \le 3$),
    /// then classified with the Hesse matrix (<see cref="HessianMatrix.ClassifyCriticalPoint"/>). Points closer than
    /// $10^{-12}$ are merged; exact rational critical points come out exactly.
    /// </summary>
    /// <remarks>Heuristic for non-polynomial functions: critical points far from the grid may be missed; <see cref="FindCriticalPoints(Rational, Rational)"/> proves the list complete in a cube.</remarks>
    public List<CriticalPoint> FindCriticalPoints()
    {
        int n = Variables.Count;
        var criticalPoints = new List<CriticalPoint>();
        if (n == 0)
        {
            return criticalPoints;
        }
        // exact elimination first (polynomial and rational systems); its points are exact when rational
        var exact = Antiderivatives.Quiet(() => MultivariableExtrema.CriticalPoints(Expression, [.. Variables.Select(v => Coordinate(v))]));
        if (exact.IsComplete)
        {
            return exact.Points.Select(p => new CriticalPoint
            {
                Position = p.Coordinates.Select(c => c.RationalValue ?? RationalMath.Round(c.Approximation, 40)).ToArray(),
                Value = p.Value.RationalValue ?? RationalMath.Round(p.Value.Approximation, 40),
                Variables = [.. Variables],
                Type = p.Type,
                IsExact = p.Coordinates.All(c => c.RationalValue is not null) && p.Value.RationalValue is not null,
            }).ToList();
        }

        if (n > 3)
        {
            return criticalPoints;
        }

        var vars = Variables.Select(v => (Expression)Coordinate(v)).ToArray();
        var grad = Variables.Select(v => Expression.Differentiate(v).Compile(vars)).ToArray();
        var hess = new CompiledExpression[n, n];
        for (int i = 0; i < n; i++)
        {
            for (int j = 0; j < n; j++)
            {
                hess[i, j] = Expression.Differentiate(Variables[i]).Differentiate(Variables[j]).Compile(vars);
            }
        }

        var f = Expression.Compile(vars);
        var tol = new Rational(1, System.Numerics.BigInteger.Pow(10, 25));

        foreach (var start in Grid(n))
        {
            var x = start;
            bool converged = false;
            try
            {
                for (int it = 0; it < 60; it++)
                {
                    var g = grad.Select(c => c.Invoke(x)).ToArray();
                    if (g.All(v => Rational.Abs(v) < tol)) { converged = true; break; }
                    var h = new Rational[n, n];
                    for (int i = 0; i < n; i++)
                    {
                        for (int j = 0; j < n; j++)
                        {
                            h[i, j] = hess[i, j].Invoke(x);
                        }
                    }

                    var step = SolveLinear(h, g);
                    if (step is null)
                    {
                        break;
                    }

                    x = x.Select((v, i) => RationalMath.Round(v - step[i], 40)).ToArray();
                }
            }
            catch (Exception e) when (e is ArithmeticException or ArgumentException or NotSupportedException) { continue; }
            if (!converged)
            {
                continue;
            }
            // snap to short rationals when they are exact critical points
            var snapped = x.Select(v => Rational.FromDouble(v.ToDouble(), 1e-12)).ToArray();
            if (grad.All(c => { try { return c.Invoke(snapped).IsZero; } catch { return false; } }))
            {
                x = snapped;
            }

            if (criticalPoints.Any(p => p.Position.Zip(x).All(t => Rational.Abs(t.First - t.Second) < new Rational(1, 1_000_000_000_000))))
            {
                continue;
            }

            var point = new CriticalPoint
            {
                Position = x,
                Value = f.Invoke(x),
                Variables = [.. Variables],
                Type = n >= 2 ? Hessian().ClassifyCriticalPoint(x) : ClassifyOneDimensional(hess[0, 0].Invoke(x))
            };
            Steps.Add($"Critical point {point}");
            criticalPoints.Add(point);
        }
        return criticalPoints;
    }

    /// <summary>
    /// All critical points in the cube $[\text{lower}, \text{upper}]^n$ with a proof: the system $\nabla f = 0$ is solved by
    /// <see cref="CertifiedSystems.Find"/> (interval exclusion and the Krawczyk test with the Hesse matrix as Jacobian matrix).
    /// <see cref="CriticalPointSearch.IsComplete"/> tells whether the list is proved to hold every critical point of the cube;
    /// degenerate critical points (singular Hesse matrix) stay undecided.
    /// </summary>
    /// <param name="lower">Lower end of every coordinate.</param>
    /// <param name="upper">Upper end of every coordinate.</param>
    public CriticalPointSearch FindCriticalPoints(Rational lower, Rational upper)
    {
        var vars = Variables.Select(v => (Expression)Coordinate(v)).ToArray();
        var set = CertifiedSystems.Find([.. Variables.Select(v => Expression.Differentiate(v))], vars, lower, upper);
        var points = set.Points.Select(p =>
        {
            Rational[] at = [.. p.Value];
            return new CriticalPoint
            {
                Position = at,
                Value = Expression.Compile(vars).Invoke(at),
                Variables = [.. Variables],
                Type = Variables.Count >= 2 ? Hessian().ClassifyCriticalPoint(at)
                : ClassifyOneDimensional(Expression.Differentiate(Variables[0]).Differentiate(Variables[0]).Compile(vars).Invoke(at)),
            };
        }).ToList();
        return new(points, set);
    }

    private static CriticalPointType ClassifyOneDimensional(Rational second)
        => second.IsPositive ? CriticalPointType.LocalMinimum : second.IsNegative ? CriticalPointType.LocalMaximum : CriticalPointType.Inconclusive;

    private static IEnumerable<Rational[]> Grid(int n)
    {
        if (n == 0) { yield return []; yield break; }
        foreach (var rest in Grid(n - 1))
        {
            for (int v = -2; v <= 2; v++)
            {
                yield return [.. rest, v];
            }
        }
    }

    private static Rational[]? SolveLinear(Rational[,] a, Rational[] b) => FieldMath.Solve(a, b);

    /// <summary>
    /// Compute directional derivative in direction u: ∇f · û
    /// </summary>
    public Expression DirectionalDerivative(params Expression[] direction)
    {
        if (direction.Length != Variables.Count)
        {
            throw new ArgumentException($"Direction vector must have {Variables.Count} components");
        }

        var gradient = Gradient();
        var dotProduct = Expression.Constant(Rational.Zero);

        for (int i = 0; i < Variables.Count; i++)
        {
            dotProduct = dotProduct + gradient.Components[i] * direction[i];
        }

        return dotProduct;
    }

    /// <summary>
    /// Check if function is harmonic (Δf = 0)
    /// </summary>
    public bool IsHarmonic()
    {
        var laplacian = ComputeLaplacian();

        // Simplify the Laplacian expression
        var simplifiedLaplacian = laplacian.Simplify();

        // Check if the simplified Laplacian is zero
        if (simplifiedLaplacian is ConstantExpression constant)
        {
            return constant.Value.Equals(Rational.Zero);
        }

        // For more complex expressions, try to evaluate at several test points
        // If all evaluations are zero, likely harmonic (though not guaranteed)
        var testPoints = GenerateTestPoints();
        foreach (var point in testPoints)
        {
            try
            {
                var substitutions = Variables.Zip(point, (v, p) => new KeyValuePair<string, Rational>(v, p))
                                           .ToDictionary(kvp => kvp.Key, kvp => kvp.Value);
                var value = simplifiedLaplacian.Evaluate(substitutions);

                if (!value.Equals(Rational.Zero))
                {
                    return false; // Found a non-zero value, not harmonic
                }
            }
            catch
            {
                // If evaluation fails, continue with other points
                continue;
            }
        }

        // If all test points evaluated to zero or we couldn't determine,
        // perform structural analysis
        return IsStructurallyZero(simplifiedLaplacian);
    }

    private List<Rational[]> GenerateTestPoints()
    {
        var points = new List<Rational[]>();

        // Generate a few test points
        for (int i = -2; i <= 2; i++)
        {
            var point = new Rational[Variables.Count];
            for (int j = 0; j < Variables.Count; j++)
            {
                point[j] = new Rational(i);
            }
            points.Add(point);
        }

        return points;
    }

    private bool IsStructurallyZero(Expression expr)
    {
        // Check if expression is structurally zero
        if (expr is ConstantExpression c && c.Value.Equals(Rational.Zero))
        {
            return true;
        }

        // Check for 0 * anything
        if (expr is MultiplyExpression mult)
        {
            if (IsStructurallyZero(mult.Left) || IsStructurallyZero(mult.Right))
            {
                return true;
            }
        }

        // Check for x - x patterns
        if (expr is SubtractExpression sub)
        {
            if (sub.Left.Equals(sub.Right))
            {
                return true;
            }
        }

        // Check for -x + x patterns
        if (expr is AddExpression add)
        {
            if (add.Left is NegateExpression neg && neg.Expression.Equals(add.Right))
            {
                return true;
            }

            if (add.Right is NegateExpression neg2 && neg2.Expression.Equals(add.Left))
            {
                return true;
            }
        }

        // Default: cannot determine if zero
        return false;
    }

    /// <summary>
    /// Compute Laplacian Δf = ∇²f = ∂²f/∂x₁² + ∂²f/∂x₂² + ... + ∂²f/∂xₙ²
    /// </summary>
    public Expression ComputeLaplacian()
    {
        var laplacian = Expression.Constant(Rational.Zero);

        foreach (var variable in Variables)
        {
            var firstDerivative = Expression.Differentiate(variable);
            var secondDerivative = firstDerivative.Differentiate(variable);
            laplacian = laplacian + secondDerivative;
        }

        return laplacian;
    }

    /// <summary>
    /// Linear approximation at point: f(x) ≈ f(a) + ∇f(a)·(x-a)
    /// </summary>
    public MultivariableFunction LinearApproximation(params Rational[] point)
    {
        if (point.Length != Variables.Count)
        {
            throw new ArgumentException($"Point must have {Variables.Count} coordinates");
        }

        var f0 = Evaluate(point);
        var gradient = Gradient();

        var approximation = Expression.Constant(f0);

        for (int i = 0; i < Variables.Count; i++)
        {
            var gradientAtPoint = gradient.Components[i].Evaluate(
                Variables.Zip(point, (var, val) => new KeyValuePair<string, Rational>(var, val))
                         .ToDictionary(kvp => kvp.Key, kvp => kvp.Value)
            );

            var displacement = Coordinate(Variables[i]) - Expression.Constant(point[i]);
            approximation = approximation + Expression.Constant(gradientAtPoint) * displacement;
        }

        return new MultivariableFunction(approximation, Variables.ToArray());
    }

    /// <summary>
    /// Create function of two variables
    /// </summary>
    public static MultivariableFunction CreateTwoVariable(Expression expression, string var1 = "x", string var2 = "y")
    {
        return new MultivariableFunction(expression, var1, var2);
    }

    /// <summary>
    /// Create function of three variables
    /// </summary>
    public static MultivariableFunction CreateThreeVariable(Expression expression, string var1 = "x", string var2 = "y", string var3 = "z")
    {
        return new MultivariableFunction(expression, var1, var2, var3);
    }

    /// <inheritdoc/>
    public override string ToString()
    {
        var variables = string.Join(", ", Variables);
        return $"f({variables}) = {Expression}";
    }
}

/// <summary>
/// Vector field representation F(x,y,z) = P(x,y,z)î + Q(x,y,z)ĵ + R(x,y,z)k̂
/// </summary>
public class VectorField
{
    /// <summary>Component expressions $F_1, \dots, F_n$.</summary>
    public Expression[] Components { get; }
    /// <summary>Names of the coordinates $x_1, \dots, x_n$.</summary>
    public string[] Variables { get; }
    /// <summary>Number of components.</summary>
    public int Dimension => Variables.Length;

    private VariableExpression Coordinate(string name) =>
        _symbols.TryGetValue(name, out var own) ? new VariableExpression(own) : Expression.Variable(name);

    private Dictionary<string, Symbol> _symbols = [];

    /// <summary>Creates a vector field $\mathbf{F} = (F_1, \dots, F_n)$.</summary>
    public VectorField(Expression[] components, string[] variables)
    {
        Components = components ?? throw new ArgumentNullException(nameof(components));
        Variables = variables ?? throw new ArgumentNullException(nameof(variables));

        if (Components.Length == 0)
        {
            throw new ArgumentException("Vector field must have at least one component");
        }

        _symbols = CoordinateSymbols.Of(Components, Variables, null);
    }

    /// <summary>Creates a vector field over typed variables: <c>new VectorField(components, [x, y])</c>.</summary>
    public VectorField(Expression[] components, VariableList variables) : this(components, variables.Names) =>
        _symbols = CoordinateSymbols.Of(Components, Variables, variables);

    /// <summary>
    /// Evaluate vector field at specific point
    /// </summary>
    public Rational[] Evaluate(params Rational[] point)
    {
        if (point.Length != Variables.Length)
        {
            throw new ArgumentException($"Point must have {Variables.Length} coordinates");
        }

        var substitutions = Variables.Zip(point, (var, val) => new KeyValuePair<string, Rational>(var, val))
                                   .ToDictionary(kvp => kvp.Key, kvp => kvp.Value);

        return Components.Select(component => component.Evaluate(substitutions)).ToArray();
    }

    /// <summary>
    /// Compute divergence ∇·F = ∂P/∂x + ∂Q/∂y + ∂R/∂z
    /// </summary>
    public Expression Divergence()
    {
        if (Components.Length != Variables.Length)
        {
            throw new InvalidOperationException("Divergence requires equal number of components and variables");
        }

        var divergence = Expression.Constant(Rational.Zero);

        for (int i = 0; i < Components.Length; i++)
        {
            var partialDerivative = Components[i].Differentiate(Variables[i]);
            divergence = divergence + partialDerivative;
        }

        return divergence;
    }

    /// <summary>
    /// Compute curl (rotation) ∇×F for 3D vector field (for a plane field use <see cref="ScalarCurl"/>)
    /// </summary>
    public VectorField Curl()
    {
        if (Components.Length != 3 || Variables.Length != 3)
        {
            throw new InvalidOperationException("Curl requires 3D vector field");
        }

        var P = Components[0]; // x-component
        var Q = Components[1]; // y-component  
        var R = Components[2]; // z-component

        var x = Variables[0];
        var y = Variables[1];
        var z = Variables[2];

        // curl F = (∂R/∂y - ∂Q/∂z, ∂P/∂z - ∂R/∂x, ∂Q/∂x - ∂P/∂y)
        var curlX = R.Differentiate(y) - Q.Differentiate(z);
        var curlY = P.Differentiate(z) - R.Differentiate(x);
        var curlZ = Q.Differentiate(x) - P.Differentiate(y);

        return new VectorField(new[] { curlX, curlY, curlZ }, Variables);
    }

    /// <summary>
    /// Scalar curl $\operatorname{rot} F = \partial Q/\partial x - \partial P/\partial y$ of a plane field $F = (P, Q)$: the
    /// $z$-component of the curl of $(P, Q, 0)$, the integrand of Green's theorem.
    /// </summary>
    /// <exception cref="InvalidOperationException">If the field is not two-dimensional.</exception>
    public Expression ScalarCurl()
    {
        if (Components.Length != 2 || Variables.Length != 2)
        {
            throw new InvalidOperationException("The scalar curl requires a 2D vector field; use Curl() in 3D.");
        }

        return (Components[1].Differentiate(Variables[0]) - Components[0].Differentiate(Variables[1])).Tidy();
    }

    /// <summary>
    /// Check if vector field is conservative (curl = 0)
    /// </summary>
    public bool IsConservative()
    {
        if (Components.Length == 2)
        {
            // 2D: check if ∂P/∂y = ∂Q/∂x
            var P = Components[0];
            var Q = Components[1];
            var x = Variables[0];
            var y = Variables[1];

            var dPdy = P.Differentiate(y);
            var dQdx = Q.Differentiate(x);

            // Check if the partial derivatives are equal
            var dPdy_simplified = dPdy.Simplify();
            var dQdx_simplified = dQdx.Simplify();

            // Check for exact equality
            if (dPdy_simplified.Equals(dQdx_simplified))
            {
                return true;
            }

            // Check if their difference is zero
            var difference = (dPdy_simplified - dQdx_simplified).Simplify();
            return IsExpressionZero(difference);
        }
        else if (Components.Length == 3)
        {
            var curl = Curl();

            // Check if all components of curl are zero
            return curl.Components.All(component => IsExpressionZero(component.Simplify()));
        }

        return false;
    }

    private static bool IsExpressionZero(Expression expr) => SymbolicIdentity.IsZero(expr);

    /// <summary>
    /// Find potential function φ such that F = ∇φ (if conservative)
    /// </summary>
    public MultivariableFunction FindPotential()
    {
        if (!IsConservative())
        {
            throw new InvalidOperationException("Vector field is not conservative");
        }

        try
        {
            // Support 2D and 3D vector fields
            if (Components.Length == 2 && Variables.Length == 2)
            {
                // 2D case: F = (P, Q), find φ such that ∇φ = F
                var P = Components[0];  // ∂φ/∂x
                var Q = Components[1];  // ∂φ/∂y
                var x = Variables[0];
                var y = Variables[1];

                {
                    // Step 1: Integrate P with respect to x
                    var partialPotential = IntegrateWithRespectTo(P, x);

                    // Step 2: Differentiate the result with respect to y
                    var partialDerivY = Differentiate(partialPotential, y);

                    // Step 3: Find g'(y) = Q - ∂(∫P dx)/∂y
                    var gPrime = Q - partialDerivY;

                    // Step 4: Integrate g'(y) with respect to y to get g(y)
                    var g = IntegrateWithRespectTo(gPrime, y);

                    // Step 5: The potential function is φ(x,y) = ∫P dx + g(y)
                    var potential = partialPotential + g;

                    return new MultivariableFunction(potential, Variables);
                }
            }
            else if (Components.Length == 3 && Variables.Length == 3)
            {
                // 3D case: F = (P, Q, R), find φ such that ∇φ = F
                var P = Components[0];  // ∂φ/∂x
                var Q = Components[1];  // ∂φ/∂y
                var R = Components[2];  // ∂φ/∂z
                var x = Variables[0];
                var y = Variables[1];
                var z = Variables[2];

                {
                    // Step 1: Integrate P with respect to x
                    var partialPotential = IntegrateWithRespectTo(P, x);

                    // Step 2: Differentiate with respect to y and find g(y,z)
                    var partialDerivY = Differentiate(partialPotential, y);
                    var gPrimeY = Q - partialDerivY;
                    var g_yz = IntegrateWithRespectTo(gPrimeY, y);

                    // Step 3: Use R to find the z-dependent part
                    var currentPotential = partialPotential + g_yz;
                    var partialDerivZ = Differentiate(currentPotential, z);
                    var hPrimeZ = R - partialDerivZ;
                    var h_z = IntegrateWithRespectTo(hPrimeZ, z);

                    // Step 4: The potential function is φ(x,y,z) = ∫P dx + g(y,z) + h(z)
                    var potential = currentPotential + h_z;

                    return new MultivariableFunction(potential, Variables);
                }
            }
            else
            {
                // For higher dimensions, use generalized approach
                var potential = Expression.Constant(Rational.Zero);

                // Integrate first component with respect to first variable
                potential = IntegrateWithRespectTo(Components[0], Variables[0]);

                // Iteratively adjust for remaining components
                for (int i = 1; i < Components.Length; i++)
                {
                    var partialDeriv = Differentiate(potential, Variables[i]);
                    var correction = Components[i] - partialDeriv;
                    var integrated = IntegrateWithRespectTo(correction, Variables[i]);
                    potential = potential + integrated;
                }

                return new MultivariableFunction(potential, Variables);
            }
        }
        catch
        {
            // Fallback: Use line integral method from origin to (x,y)
            return FindPotentialViaLineIntegral();
        }
    }

    private Expression IntegrateWithRespectTo(Expression expr, string variable)
    {
        // Simplified symbolic integration - would need full integration capabilities
        if (expr is AddExpression add)
        {
            return new AddExpression(
                IntegrateWithRespectTo(add.Left, variable),
                IntegrateWithRespectTo(add.Right, variable)
            );
        }

        if (expr is MultiplyExpression mult)
        {
            // Check if one factor is constant with respect to variable
            if (!mult.Left.GetVariables().Contains(variable))
            {
                return new MultiplyExpression(mult.Left, IntegrateWithRespectTo(mult.Right, variable));
            }
            if (!mult.Right.GetVariables().Contains(variable))
            {
                return new MultiplyExpression(mult.Right, IntegrateWithRespectTo(mult.Left, variable));
            }
        }

        // Basic integration rules
        if (expr is VariableExpression var && var.Name == variable)
        {
            // ∫x dx = x²/2
            return new MultiplyExpression(
                Expression.Constant(new Rational(1, 2)),
                new PowerExpression(var, Expression.Constant(new Rational(2)))
            );
        }

        if (!expr.GetVariables().Contains(variable))
        {
            // ∫c dx = cx (constant)
            return new MultiplyExpression(expr, Coordinate(variable));
        }

        // For complex expressions, return symbolic integral
        return new FunctionExpression($"∫({expr})d{variable}", Coordinate(variable));
    }

    private Expression Differentiate(Expression expr, string variable)
    {
        // Use existing symbolic differentiation
        return SymbolicDifferentiation.Differentiate(expr, variable);
    }

    private MultivariableFunction FindPotentialViaLineIntegral()
    {
        // Alternative method using line integral from origin
        // φ(x,y) = ∫[C] F·dr where C is path from (0,0) to (x,y)

        var x = Coordinate(Variables[0]);
        var y = Coordinate(Variables[1]);

        // Use path: (0,0) → (x,0) → (x,y)
        // First segment: ∫[0,x] P(t,0) dt
        // Second segment: ∫[0,y] Q(x,s) ds

        var P_at_y0 = Components[0].Substitute(Variables[1], Expression.Constant(Rational.Zero));
        var Q_at_x = Components[1]; // Q(x,y)

        // This is simplified - full implementation would need proper integration
        var integral1 = new FunctionExpression($"∫P({Variables[0]},0)", x);
        var integral2 = new FunctionExpression($"∫Q({Variables[0]},{Variables[1]})", y);

        var potential = new AddExpression(integral1, integral2);
        return new MultivariableFunction(potential, Variables);
    }

    /// <summary>
    /// Create 2D vector field
    /// </summary>
    public static VectorField Create2D(Expression P, Expression Q, string var1 = "x", string var2 = "y")
    {
        return new VectorField(new[] { P, Q }, new[] { var1, var2 });
    }

    /// <summary>
    /// Create 3D vector field
    /// </summary>
    public static VectorField Create3D(Expression P, Expression Q, Expression R, string var1 = "x", string var2 = "y", string var3 = "z")
    {
        return new VectorField(new[] { P, Q, R }, new[] { var1, var2, var3 });
    }

    /// <inheritdoc/>
    public override string ToString()
    {
        var components = Components.Select((comp, i) => $"{ExpressionText.Factor(comp)}e{i + 1}").ToArray();
        return string.Join(" + ", components);
    }
}

/// <summary>
/// Hessian matrix of second partial derivatives
/// </summary>
public class HessianMatrix
{
    /// <summary>Matrix of second partial derivatives $\partial^{2} f / \partial x_i \partial x_j$.</summary>
    public Expression[,] Matrix { get; }
    /// <summary>Names of the variables.</summary>
    public string[] Variables { get; }
    /// <summary>Number of rows and columns.</summary>
    public int Size => Variables.Length;

    /// <summary>Creates a Hessian matrix from its symbolic entries.</summary>
    public HessianMatrix(Expression[,] matrix, string[] variables)
    {
        Matrix = matrix ?? throw new ArgumentNullException(nameof(matrix));
        Variables = variables ?? throw new ArgumentNullException(nameof(variables));

        if (matrix.GetLength(0) != matrix.GetLength(1))
        {
            throw new ArgumentException("Hessian matrix must be square");
        }

        if (matrix.GetLength(0) != variables.Length)
        {
            throw new ArgumentException("Matrix size must match number of variables");
        }

        CoordinateSymbols.Of(matrix.Cast<Expression>(), variables, null);
    }

    /// <summary>Creates a Hessian matrix over typed variables: <c>new HessianMatrix(entries, [x, y])</c>.</summary>
    public HessianMatrix(Expression[,] matrix, VariableList variables) : this(matrix, variables.Names) =>
        CoordinateSymbols.Of(Matrix.Cast<Expression>(), Variables, variables);

    /// <summary>
    /// Evaluate Hessian matrix at specific point
    /// </summary>
    public Rational[,] Evaluate(params Rational[] point)
    {
        if (point.Length != Variables.Length)
        {
            throw new ArgumentException($"Point must have {Variables.Length} coordinates");
        }

        var substitutions = Variables.Zip(point, (var, val) => new KeyValuePair<string, Rational>(var, val))
                                   .ToDictionary(kvp => kvp.Key, kvp => kvp.Value);

        var result = new Rational[Size, Size];
        for (int i = 0; i < Size; i++)
        {
            for (int j = 0; j < Size; j++)
            {
                result[i, j] = Matrix[i, j].Evaluate(substitutions);
            }
        }

        return result;
    }

    /// <summary>
    /// Compute determinant of Hessian matrix at point
    /// </summary>
    public Rational Determinant(params Rational[] point)
    {
        var evaluatedMatrix = Evaluate(point);
        return ComputeDeterminant(evaluatedMatrix);
    }

    /// <summary>
    /// Classifies a stationary point by the Hesse matrix (Sylvester's criterion, see <see cref="MultivariableExtrema"/>):
    /// positive definite — minimum, negative definite — maximum, indefinite — saddle point, semidefinite — inconclusive.
    /// </summary>
    public CriticalPointType ClassifyCriticalPoint(params Rational[] point)
    {
        var h = Evaluate(point);
        var m = new Expression[Size, Size];
        for (int i = 0; i < Size; i++)
        {
            for (int j = 0; j < Size; j++)
            {
                m[i, j] = Expression.Constant(h[i, j]);
            }
        }

        return MultivariableExtrema.ClassifyHessian(m);
    }

    /// <summary>
    /// Compute determinant of n×n matrix
    /// </summary>
    private static Rational ComputeDeterminant(Rational[,] matrix)
    {
        int n = matrix.GetLength(0);

        if (n == 1)
        {
            return matrix[0, 0];
        }

        if (n == 2)
        {
            return matrix[0, 0] * matrix[1, 1] - matrix[0, 1] * matrix[1, 0];
        }

        // For larger matrices, use cofactor expansion (simplified)
        var det = Rational.Zero;
        for (int j = 0; j < n; j++)
        {
            var cofactor = GetCofactor(matrix, 0, j);
            var sign = (j % 2 == 0) ? Rational.One : new Rational(-1);
            det += sign * matrix[0, j] * ComputeDeterminant(cofactor);
        }

        return det;
    }

    /// <summary>
    /// Get cofactor matrix by removing row i and column j
    /// </summary>
    private static Rational[,] GetCofactor(Rational[,] matrix, int row, int col)
    {
        int n = matrix.GetLength(0);
        var cofactor = new Rational[n - 1, n - 1];

        int r = 0;
        for (int i = 0; i < n; i++)
        {
            if (i == row)
            {
                continue;
            }

            int c = 0;
            for (int j = 0; j < n; j++)
            {
                if (j == col)
                {
                    continue;
                }

                cofactor[r, c] = matrix[i, j];
                c++;
            }
            r++;
        }

        return cofactor;
    }
}

/// <summary>
/// Critical point information
/// </summary>
/// <summary>The critical points of a cube found by <see cref="MultivariableFunction.FindCriticalPoints(Rational, Rational)"/>.</summary>
/// <param name="Points">The proved critical points, ordered by their coordinates.</param>
/// <param name="Proof">The enclosures of the points and the boxes that stayed undecided.</param>
public sealed partial record CriticalPointSearch(IReadOnlyList<CriticalPoint> Points, CertifiedPointSet Proof)
{
    /// <summary><c>true</c> if the cube is proved to hold no other critical points.</summary>
    public bool IsComplete => Proof.IsComplete;
}

public class CriticalPoint
{
    /// <summary>Coordinates of the critical point.</summary>
    public Rational[] Position { get; set; } = [];
    /// <summary>Function value at the critical point.</summary>
    public Rational Value { get; set; }
    /// <summary>True if <see cref="Position"/> and <see cref="Value"/> are the exact numbers, found by elimination. False if they
    /// are (or may be) roundings, as for the points of Newton's method and of the certified search.</summary>
    public bool IsExact { get; init; }
    /// <summary>Classification via the Hessian matrix.</summary>
    public CriticalPointType Type { get; set; }
    /// <summary>Names of the variables the coordinates belong to.</summary>
    public string[] Variables { get; set; } = [];

    /// <inheritdoc/>
    public override string ToString()
    {
        var coords = string.Join(", ", Position.Select((p, i) => $"{Variables[i]}={p}"));
        return $"{Type} at ({coords}), f = {Value}";
    }
}

/// <summary>
/// Types of critical points
/// </summary>
public enum CriticalPointType
{
    /// <summary>Local minimum (Hessian positive definite).</summary>
    LocalMinimum,
    /// <summary>Local maximum (Hessian negative definite).</summary>
    LocalMaximum,
    /// <summary>Saddle point (Hessian indefinite).</summary>
    SaddlePoint,
    /// <summary>The second-order test is inconclusive.</summary>
    Inconclusive
}

// The coordinate types keep names only, so each coordinate name must stand for one variable.
file static class CoordinateSymbols
{
    public static Dictionary<string, Symbol> Of(IEnumerable<Expression> expressions, IReadOnlyList<string> names, VariableList? listed)
    {
        var result = new Dictionary<string, Symbol>(StringComparer.Ordinal);
        var symbols = (listed?.Symbols ?? []).Concat(expressions.SelectMany(e => e?.GetSymbols() ?? []));
        if (names.GroupBy(n => n).FirstOrDefault(g => listed is not null && g.Count() > 1) is { } twice)
        {
            throw Twice(twice.Key);
        }

        foreach (var s in symbols)
        {
            var name = s.ToString();
            if (names.Contains(name) && !result.TryAdd(name, s) && result[name] != s)
            {
                throw Twice(name);
            }
        }

        return result;
    }

    private static ArgumentException Twice(string name) =>
        new($"Two different variables are named '{name}', and the coordinates are known by name only; rename one of them.");
}
