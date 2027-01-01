using AxiomSharp.Core.Solving;

namespace AxiomSharp.Chemistry;

/// <summary>A composition that satisfies the law of mass action.</summary>
/// <param name="Extents">The extent of each reaction, as a change of concentration.</param>
/// <param name="Concentrations">The concentrations (or partial pressures) at equilibrium.</param>
public sealed partial record EquilibriumState(
    ImmutableArray<SiResult<Concentration>> Extents, IReadOnlyDictionary<ChemicalFormula, SiResult<Concentration>> Concentrations)
{
    /// <summary>The extent of a single reaction.</summary>
    public SiResult<Concentration> Extent => Extents.Single();

    /// <summary>The concentrations, ordered by species.</summary>
    public override string ToString()
        => string.Join(", ", Concentrations.Select(c => (Species: c.Key.ToString(), c.Value))
            .OrderBy(c => c.Species, StringComparer.Ordinal).Select(c => $"[{c.Species}] = {c.Value}"));

    /// <summary>The concentration of a species.</summary>
    public SiResult<Concentration> this[ChemicalFormula species] => Concentrations.TryGetValue(species, out var c)
        ? c
        : throw new ArgumentException($"{species} is not part of the equilibrium or has no concentration.", nameof(species));
}

/// <summary>
/// The law of mass action $K = \prod c_i^{\nu_i}$. Species marked as solid or liquid do not appear in the quotient and are
/// taken to stay present.
/// </summary>
public static class MassAction
{
    private static bool Counted(ChemicalFormula species) => species.Phase is not (Phase.Solid or Phase.Liquid);

    /// <summary>The reaction quotient $Q = \prod c_i^{\nu_i}$.</summary>
    public static Expression Quotient(this Reaction reaction, params (ChemicalFormula Species, Si<Concentration> Value)[] values)
    {
        ArgumentNullException.ThrowIfNull(reaction);
        ArgumentNullException.ThrowIfNull(values);
        var balanced = reaction.IsBalanced ? reaction : reaction.Balanced();
        var table = values.ToDictionary(v => v.Species, v => v.Value);
        Expression q = 1;
        foreach (var (species, nu) in balanced.Signed.Where(s => Counted(s.Species)))
        {
            var c = table.TryGetValue(species, out var value)
                ? StandardState.Relative(value, nameof(values))
                : throw new ArgumentException($"The value of {species} is missing.", nameof(values));
            if (nu < 0 && ChemistryMath.Sign(c) == 0)
            {
                throw new InvalidOperationException($"{species} is absent, so the quotient is not defined.");
            }

            q *= Expression.Pow(c, nu);
        }

        return q.Tidy();
    }

    /// <summary>
    /// The equilibrium composition of one reaction from the constant and the starting concentrations; species not named
    /// start at 0. $Q$ grows with the extent, so exactly one root keeps all concentrations non-negative. With numbers it is
    /// found exactly for any degree; with letters (taken as positive) up to degree 2.
    /// </summary>
    public static EquilibriumState Equilibrium(
        this Reaction reaction, Expression constant, params (ChemicalFormula Species, Si<Concentration> Value)[] start)
    {
        ArgumentNullException.ThrowIfNull(reaction);
        ArgumentNullException.ThrowIfNull(start);
        ChemistryMath.Positive(constant, nameof(constant));
        var balanced = reaction.IsBalanced ? reaction : reaction.Balanced();
        var species = balanced.Signed.Where(s => Counted(s.Species)).ToList();
        if (species.Count == 0)
        {
            throw new ArgumentException("No species appears in the quotient.", nameof(reaction));
        }

        var initial = Initial(species.Select(s => s.Species), start);
        Expression[] forward = [1], backward = [1];
        foreach (var (s, nu) in species)
        {
            for (var k = 0; k < Math.Abs(nu); k++)
            {
                if (nu > 0)
                {
                    forward = Polynomials.Product(forward, [initial[s], nu]);
                }
                else
                {
                    backward = Polynomials.Product(backward, [initial[s], nu]);
                }
            }
        }

        var p = Polynomials.Tidy(Polynomials.Sum(forward, Polynomials.Times(-constant, backward)));
        Steps.Add("Mass action as a polynomial in the extent", p.Select((c, i) => c * Expression.Pow(Expression.Variable("x"), i))
            .Aggregate((a, b) => a + b).Tidy(), "products - K * reactants = 0");
        var extent = Extent(p, species, initial);
        var result = species.ToDictionary(s => s.Species, s => (initial[s.Species] + s.Nu * extent).Tidy());
        Steps.Add("Extent with all concentrations non-negative", extent, "physical root");
        return new([StandardState.Concentration(extent)], Absolute(result));
    }

    private static Expression Extent(
        Expression[] p, List<(ChemicalFormula Species, int Nu)> species, Dictionary<ChemicalFormula, Expression> initial)
    {
        if (!Polynomials.IsNumeric(p) || initial.Values.Any(v => v is not ConstantExpression))
        {
            return Polynomials.IncreasingRoot(p);
        }

        Rational Start(ChemicalFormula s) => ((ConstantExpression)initial[s]).Value;
        var products = species.Where(s => s.Nu > 0).Select(s => -Start(s.Species) / s.Nu).ToList();
        var reactants = species.Where(s => s.Nu < 0).Select(s => Start(s.Species) / -s.Nu).ToList();
        if (reactants.Count == 0 && products.Count == 0)
        {
            throw new InvalidOperationException("Nothing can change.");
        }

        // without reactants (or products) in the quotient the other side still bounds the root
        var bound = (Rational)1 + p.Aggregate(Rational.Zero, (s, c) => s + Rational.Abs(((ConstantExpression)c).Value / ((ConstantExpression)p[^1]).Value));
        var low = products.Count > 0 ? products.Max() : -bound;
        Rational high = reactants.Count > 0 ? reactants.Min() : bound;
        return low == high ? ChemistryMath.N(low) : Polynomials.Root(p, low, high).Tidy();
    }

    /// <summary>
    /// Several equilibria that share species: the extents are the unknowns of the solver. Refused if the solver does not
    /// find exactly one composition with non-negative concentrations.
    /// </summary>
    public static EquilibriumState Equilibrium(
        IReadOnlyList<(Reaction Reaction, Expression Constant)> reactions,
        params (ChemicalFormula Species, Si<Concentration> Value)[] start)
    {
        ArgumentNullException.ThrowIfNull(reactions);
        ArgumentNullException.ThrowIfNull(start);
        ArgumentOutOfRangeException.ThrowIfZero(reactions.Count);
        var balanced = reactions.Select(r => r.Reaction.IsBalanced ? r.Reaction : r.Reaction.Balanced()).ToList();
        var species = balanced.SelectMany(r => r.Signed).Select(s => s.Species).Where(Counted).Distinct().ToList();
        var initial = Initial(species, start);
        var unknowns = Enumerable.Range(1, reactions.Count).Select(i => Expression.Variable($"xi{i}")).ToArray();
        var concentrations = species.ToDictionary(s => s, s => balanced
            .Select((r, i) => r.Nu(s) * (Expression)unknowns[i])
            .Aggregate(initial[s], (a, b) => a + b).Tidy());
        var equations = balanced.Select((r, i) =>
        {
            Expression forward = 1, backward = 1;
            foreach (var (s, nu) in r.Signed.Where(s => Counted(s.Species)))
            {
                if (nu > 0)
                {
                    forward *= Expression.Pow(concentrations[s], nu);
                }
                else
                {
                    backward *= Expression.Pow(concentrations[s], -nu);
                }
            }

            return (Left: forward, Right: ChemistryMath.Positive(reactions[i].Constant, nameof(reactions)) * backward);
        }).ToArray();
        var solution = Solver.Solve(equations, VariableList.Of(unknowns));
        if (solution.Status != SolutionStatus.Complete)
        {
            throw new NotSupportedException("The solver cannot solve these coupled equilibria completely.");
        }

        var physical = new List<(ImmutableArray<Expression> Extents, Dictionary<ChemicalFormula, Expression> Values)>();
        foreach (var point in solution.Points)
        {
            var values = species.ToDictionary(s => s, s => unknowns
                .Select((u, i) => (u, i))
                .Aggregate(concentrations[s], (e, u) => e.Substitute(u.u.Name, point.Values[point.Unknowns.IndexOf(u.u)]))
                .Tidy());
            var signs = values.Values.Select(ChemistryMath.Sign).ToList();
            if (signs.All(s => s is 0 or 1))
            {
                physical.Add(([.. unknowns.Select(u => point.Values[point.Unknowns.IndexOf(u)])], values));
            }
            else if (!signs.Contains(-1))
            {
                throw new InvalidOperationException("The signs of a solution cannot be decided.");
            }
        }

        return physical.Count == 1
            ? new([.. physical[0].Extents.Select(StandardState.Concentration)], Absolute(physical[0].Values))
            : throw new InvalidOperationException($"{physical.Count} compositions have no negative concentration.");
    }

    private static Dictionary<ChemicalFormula, SiResult<Concentration>> Absolute(Dictionary<ChemicalFormula, Expression> relative) =>
        relative.ToDictionary(p => p.Key, p => StandardState.Concentration(p.Value));

    private static Dictionary<ChemicalFormula, Expression> Initial(
        IEnumerable<ChemicalFormula> species, (ChemicalFormula Species, Si<Concentration> Value)[] start)
    {
        var initial = species.ToDictionary(s => s, _ => (Expression)0);
        foreach (var (s, value) in start)
        {
            if (!Counted(s))
            {
                throw new ArgumentException($"{s} is a solid or liquid and takes no amount here.", nameof(start));
            }

            if (!initial.ContainsKey(s))
            {
                throw new ArgumentException($"{s} is not part of the reaction.", nameof(start));
            }

            initial[s] = StandardState.Relative(value, nameof(start));
        }

        return initial;
    }
}
