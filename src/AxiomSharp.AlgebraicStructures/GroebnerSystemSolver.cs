using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.Solving;

namespace AxiomSharp.AlgebraicStructures;

/// <summary>
/// Polynomial systems with rational coefficients and finitely many complex solutions as a method of
/// <see cref="Problem"/> (see <see cref="PolynomialIdeal.Solve"/>). Only the real points are returned.
/// </summary>
public sealed class GroebnerSystemSolver : ISystemSolver
{
    /// <inheritdoc/>
    public string Name => "Gröbner basis";

    /// <inheritdoc/>
    public SolutionMethod Method => SolutionMethod.GroebnerBasis;

    [ModuleInitializer]
    [SuppressMessage("Usage", "CA2255:The 'ModuleInitializer' attribute should not be used in libraries",
        Justification = "Announces the method to SystemSolvers once per process.")]
    internal static void Initialize() => SystemSolvers.Register(new GroebnerSystemSolver());

    /// <inheritdoc/>
    public SystemOutcome? TrySolve(IReadOnlyList<Expression> equations, IReadOnlyList<VariableExpression> unknowns)
    {
        PolynomialSystemSolution solution;
        try
        {
            var ring = new MultivariatePolynomialRing(VariableList.Of([.. unknowns]));
            solution = new PolynomialIdeal(ring, [.. equations.Select(f => ring.FromExpression(f))]).Solve();
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or NotSupportedException)
        {
            return null;    // not polynomial over Q, or infinitely many solutions
        }

        var points = ImmutableArray.CreateBuilder<SolutionPoint>();
        foreach (var p in solution.Solutions)
        {
            points.Add(new SolutionPoint(unknowns, unknowns.Select(x => (Expression)Expression.Constant(p[x.Name]))));
        }

        foreach (var family in solution.AlgebraicSolutions)
        {
            var conjugates = family.Points();
            if (conjugates.All(p => p.Values.All(r => r.IsExact)))
            {
                foreach (var p in conjugates)
                {
                    if (p.Values.All(r => r.IsReal))
                    {
                        points.Add(new SolutionPoint(unknowns, unknowns.Select(x => p[x.Name].Exact!.Value.ToExpression())));
                    }
                }

                continue;
            }
            // no radicals: the coordinates are polynomials in a root t of the minimal polynomial. The coordinates generate the field of t,
            // so the point is real exactly if t is real.
            foreach (var t in RootOfExpression.AllRoots([.. family.Field.Modulus]).Where(t => t.IsReal))
            {
                points.Add(new SolutionPoint(unknowns, unknowns.Select(x => family.Coordinates[x.Name].Coefficients
                    .Select((c, k) => k == 0 ? Expression.Constant(c) : Expression.Constant(c) * Expression.Pow(t, Expression.Constant(k)))
                    .Aggregate((a, b) => a + b).Simplify())));
            }
        }
        if (solution.Count > points.Count)
        {
            Steps.Add($"{solution.Count - points.Count} of the {solution.Count} complex solutions are not real", rule: "real solutions");
        }

        return new SystemOutcome(points.ToImmutable(), solution.IsComplete);
    }
}
