using AxiomSharp.AlgebraicStructures;
using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Core.Solving;
using AxiomSharp.LinearAlgebra;
using static AxiomSharp.Optimization.OptimizationHelpers;
using Poly = AxiomSharp.Core.Algebra.MultivariatePolynomial<AxiomSharp.Core.NumberSystems.Rational>;

namespace AxiomSharp.Optimization;

/// <summary>The critical points of one critical value, from <see cref="ConstrainedOptimization.CriticalSet"/>.</summary>
/// <param name="Value">The exact objective value on the set.</param>
/// <param name="Equations">Polynomials in the variables whose common zeros are the critical points of this value.</param>
/// <param name="Dimension">The dimension of the complex solution set: $0$ for finitely many points, $1$ for curves.</param>
/// <param name="Point">One exact real point of the set, which proves that it is not empty.</param>
public sealed record CriticalComponent(Rational Value, IReadOnlyList<Expression> Equations, int Dimension, Vector Point);

public static partial class ConstrainedOptimization
{
    private const int WitnessAttempts = 200;

    /// <summary>
    /// All critical points of a polynomial on the set $h_i = 0$, also whole curves and surfaces of them, grouped by the objective
    /// value and ordered by it, or <c>null</c> if the answer cannot be proved.
    /// </summary>
    /// <remarks>
    /// <para>The ideal of $\nabla f + \sum_i\lambda_i\nabla h_i = 0$, $h_i = 0$, $f = t$ is eliminated to the polynomial of the critical
    /// values $t$; for each real value $\lambda$ is eliminated, which gives the equations of the critical points of that value.</para>
    /// <para><c>null</c> for non-polynomial problems, degree above $4$ or more than $4$ variables, for an irrational real critical value,
    /// where the gradients of the constraints are dependent at a (real or complex) point of the constraint set, and where no real point of a set is found
    /// by giving some of the variables small rational values. An empty list proves that there is no critical point. The smallest and
    /// largest value are the minimum and maximum if the feasible set is compact.</para>
    /// </remarks>
    /// <exception cref="ArgumentException">An inequality constraint.</exception>
    public static IReadOnlyList<CriticalComponent>? CriticalSet(Expression objective, IReadOnlyList<Constraint> constraints, params Expression[] variables)
    {
        ArgumentNullException.ThrowIfNull(objective);
        ArgumentNullException.ThrowIfNull(constraints);
        ArgumentNullException.ThrowIfNull(variables);
        if (constraints.Any(c => c.Type != ConstraintType.Equality))
        {
            throw new ArgumentException("CriticalSet takes equality constraints; use KktPoints for inequalities.", nameof(constraints));
        }

        int n = variables.Length, m = constraints.Count;
        var x = variables.OfType<VariableExpression>().ToArray();
        if (n == 0 || x.Length != n || n > MaxExactUnknowns || m > MaxExactUnknowns || x.Any(v => Assumptions.DomainOf(v).IsInteger))
        {
            return null;
        }

        var scope = new SymbolScope();
        var multipliers = Enumerable.Range(0, m).Select(i => scope.Variable($"crit_l{i}", Domain.Reals)).ToArray();
        var level = scope.Variable("crit_t", Domain.Reals);
        VariableExpression[] unknowns = [.. x, .. multipliers, level];
        var ring = new MultivariatePolynomialRing(VariableList.Of(unknowns));
        var f = ring.TryFromExpression(objective);
        var h = constraints.Select(c => ring.TryFromExpression(c.Function)).ToArray();
        if (f is null || h.Any(p => p is null) || f.TotalDegree > MaxExactDegree || h.Any(p => p!.TotalDegree > MaxExactDegree))
        {
            return null;
        }

        var allowed = x.Select(v => v.Name).ToHashSet();
        if (objective.GetVariables().Concat(constraints.SelectMany(c => c.Function.GetVariables())).Any(v => !allowed.Contains(v)))
        {
            return null;    // parameters would change the critical values
        }

        var gradients = h.Select(p => PolynomialOptimizer.Gradient(p!, unknowns, ring)[..n]).ToArray();
        var df = PolynomialOptimizer.Gradient(f, unknowns, ring)[..n];
        Poly[] system =
        [
            .. Enumerable.Range(0, n).Select(j => Enumerable.Range(0, m).Aggregate(df[j], (s, i) => s + gradients[i][j] * ring.Variable(multipliers[i].Name))),
            .. h.Select(p => p!),
        ];

        using var quiet = Steps.Suppress();

        // independent gradients on the whole constraint set: every extremum is stationary, lambda stays bounded on it and so
        // every point of the closure of the projection is critical
        if (m > 0 && !new PolynomialIdeal(ring, [.. h.Select(p => p!), .. PolynomialOptimizer.Minors(gradients, n)]).IsWholeRing)
        {
            return null;
        }

        var whole = new PolynomialIdeal(ring, [.. system, f - ring.Variable(level.Name)]);
        var values = whole.Eliminate([.. x.Select(v => v.Name), .. multipliers.Select(v => v.Name)]);
        if (values.IsWholeRing)
        {
            return [];
        }

        if (values.GroebnerBasis is not [var eliminant])
        {
            return null;
        }

        var coefficients = new Rational[eliminant.TotalDegree + 1];
        foreach (var (monomial, coefficient) in eliminant.Terms)
        {
            coefficients[monomial[0]] = coefficient;
        }

        var roots = PolynomialRoots.Roots(coefficients).Where(r => r.IsReal).ToArray();
        if (roots.Any(r => r.Exact is not { IsRational: true }))
        {
            return null;
        }

        var result = new List<CriticalComponent>();
        foreach (var value in roots.Select(r => r.Exact!.Value.A).Order())
        {
            var fibre = new PolynomialIdeal(ring, [.. system, f - ring.Constant(value), ring.Variable(level.Name)]);
            var projected = fibre.Eliminate([.. multipliers.Select(v => v.Name), level.Name]);
            var target = projected.Ring;
            var equations = projected.GroebnerBasis;

            var ideal = new PolynomialIdeal(target, equations);
            int dimension = ideal.Decompose().Dimension;
            var polynomials = equations.Select(p => Own(p.ToExpression(), x)).ToArray();
            if (RealPoint(polynomials, x, dimension) is not { } point)
            {
                return null;
            }

            result.Add(new CriticalComponent(value, polynomials, dimension, new Vector(point)));
        }

        quiet.Dispose();
        foreach (var component in result)
        {
            Steps.Add($"critical value f = {component.Value} on {{{string.Join(", ", component.Equations.Select(e => $"{e} = 0"))}}}",
                Expression.Constant(component.Value), "Lagrange multipliers with elimination");
        }

        return result;
    }

    private static Expression Own(Expression e, IReadOnlyList<VariableExpression> variables)
    {
        foreach (var v in variables)
        {
            e = e.Substitute(v.Name, v);
        }

        return e;
    }

    // a real common zero, found by giving as many variables as the dimension small rational values
    private static Expression[]? RealPoint(Expression[] equations, VariableExpression[] x, int dimension)
    {
        Rational[] samples = [Rational.Zero, Rational.One, -Rational.One, new(1, 2), new(-1, 2), 2, -2];
        var zero = Expression.Constant(Rational.Zero);
        int attempts = 0;
        // bit masks of the variables that get a value
        foreach (var chosen in Enumerable.Range(0, 1 << x.Length)
            .Select(mask => Enumerable.Range(0, x.Length).Where(i => (mask & 1 << i) != 0).ToArray())
            .Where(s => s.Length == dimension))
        {
            for (long code = 0, end = (long)Math.Pow(samples.Length, dimension); code < end && attempts < WitnessAttempts; code++, attempts++)
            {
                var fixes = new Expression[dimension];
                var rest = code;
                for (int i = 0; i < dimension; i++, rest /= samples.Length)
                {
                    fixes[i] = x[chosen[i]] - Expression.Constant(samples[rest % samples.Length]);
                }

                var outcome = SystemDispatch.Solve([.. equations, .. fixes], x, []);
                var found = outcome.Points.FirstOrDefault(p => p.IsExact
                    && p.Values.All(v => v.GetVariables().IsEmpty && SystemDispatch.IsReal(v, zero))
                    && equations.All(e => RealOrder.Compare(p.Substitute(e), zero) == 0));
                if (found is not null)
                {
                    return [.. found.Values];
                }
            }
        }

        return null;
    }
}
