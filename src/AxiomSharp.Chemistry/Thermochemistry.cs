using AxiomSharp.LinearAlgebra;

namespace AxiomSharp.Chemistry;

/// <summary>A target reaction as a combination of known reactions.</summary>
/// <param name="Factors">How often each known reaction is taken (negative: reversed).</param>
/// <param name="Value">The combined enthalpy (or other state quantity).</param>
public sealed record HessResult(ImmutableArray<Rational> Factors, Expression Value)
{
    /// <summary>The balanced target the value belongs to.</summary>
    public required Reaction Reaction { get; init; }
}

/// <summary>
/// Thermochemistry from data of the caller, in SI units: J/mol, J/(mol K), K. No tables of substances are included.
/// </summary>
public static class Thermochemistry
{
    private static Expression R => ChemistryMath.N(PhysicalConstants.GasConstant);

    /// <summary>
    /// Hess's law: writes the target as a linear combination of known reactions (exact linear algebra) and combines their
    /// values. Refused if it is no combination, or if different combinations give different values.
    /// </summary>
    public static HessResult Hess(Reaction target, params (Reaction Reaction, Expression Value)[] known)
    {
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(known);
        ArgumentOutOfRangeException.ThrowIfZero(known.Length);
        if (known.FirstOrDefault(k => !k.Reaction.IsBalanced).Reaction is { } unbalanced)
        {
            throw new ArgumentException($"{unbalanced} is not balanced.", nameof(known));
        }

        var goal = target.IsBalanced ? target : target.Balanced();
        var species = known.SelectMany(k => k.Reaction.Signed).Concat(goal.Signed).Select(s => s.Species).Distinct().ToList();
        var a = new Rational[species.Count, known.Length + 1];
        for (var i = 0; i < species.Count; i++)
        {
            for (var j = 0; j < known.Length; j++)
            {
                a[i, j] = known[j].Reaction.Nu(species[i]);
            }

            a[i, known.Length] = -goal.Nu(species[i]);
        }

        var basis = Reaction.Solutions(a).Select(v => v.Select(x => new Rational(x)).ToArray()).ToList();
        var pivot = basis.FirstOrDefault(v => !v[known.Length].IsZero)
            ?? throw new InvalidOperationException($"{goal} is no combination of the known reactions.");
        var factors = Enumerable.Range(0, known.Length).Select(j => pivot[j] / pivot[known.Length]).ToImmutableArray();

        Expression Combine(IEnumerable<Rational> f) => f.Select((x, j) => x * known[j].Value)
            .Aggregate((Expression)0, (s, x) => s + x).Tidy();

        // combinations that give no reaction at all must also give no value
        foreach (var vector in basis.Where(v => v != pivot))
        {
            var loop = Enumerable.Range(0, known.Length)
                .Select(j => vector[j] - vector[known.Length] * factors[j]);
            if (ChemistryMath.Sign(Combine(loop)) != 0)
            {
                throw new InvalidOperationException("The data contradict each other (a cycle does not add to zero).");
            }
        }

        var value = Combine(factors);
        Steps.Add("Hess's law", value, "sum of factor times value");
        return new(factors, value) { Reaction = goal };
    }

    /// <summary>
    /// $\Delta_r X = \sum \nu_i X_i$ from molar values of all species, such as formation enthalpies, standard entropies or
    /// formation Gibbs energies. Elements in their standard state are given by the caller like all others.
    /// </summary>
    public static Expression OfReaction(Reaction reaction, params (ChemicalFormula Species, Expression Value)[] data)
    {
        ArgumentNullException.ThrowIfNull(reaction);
        ArgumentNullException.ThrowIfNull(data);
        var balanced = reaction.IsBalanced ? reaction : reaction.Balanced();
        var table = data.ToDictionary(d => d.Species, d => d.Value);
        var result = balanced.Signed.Aggregate((Expression)0, (sum, s) => table.TryGetValue(s.Species, out var v)
            ? sum + s.Nu * v
            : throw new ArgumentException($"The value of {s.Species} is missing.", nameof(data))).Tidy();
        Steps.Add($"Reaction value of {balanced}", result, "products minus reactants");
        return result;
    }

    /// <summary>$\Delta G = \Delta H - T\,\Delta S$.</summary>
    public static Expression Gibbs(Expression enthalpy, Expression temperature, Expression entropy) =>
        (enthalpy - ChemistryMath.Positive(temperature, nameof(temperature)) * entropy).Tidy();

    /// <summary>$K = e^{-\Delta G^\circ/(RT)}$.</summary>
    public static Expression EquilibriumConstant(Expression gibbs, Expression temperature) =>
        Fn.Exp(-gibbs / (R * ChemistryMath.Positive(temperature, nameof(temperature)))).Tidy();

    /// <summary>$\Delta G^\circ = -RT\ln K$.</summary>
    public static Expression GibbsFromConstant(Expression constant, Expression temperature) =>
        (-R * ChemistryMath.Positive(temperature, nameof(temperature))
            * Fn.Ln(ChemistryMath.Positive(constant, nameof(constant)))).Tidy();

    /// <summary>van 't Hoff with constant $\Delta H$: $K_2 = K_1 \exp\bigl(-\tfrac{\Delta H}{R}(1/T_2 - 1/T_1)\bigr)$.</summary>
    public static Expression VanTHoff(Expression k1, Expression t1, Expression t2, Expression enthalpy) =>
        (ChemistryMath.Positive(k1, nameof(k1)) * Fn.Exp(-enthalpy / R
            * (1 / ChemistryMath.Positive(t2, nameof(t2)) - 1 / ChemistryMath.Positive(t1, nameof(t1))))).Tidy();

    /// <summary>The temperature at which $\Delta G = 0$: $T = \Delta H/\Delta S$, if that is positive.</summary>
    public static Expression SwitchTemperature(Expression enthalpy, Expression entropy)
    {
        ArgumentNullException.ThrowIfNull(enthalpy);
        ArgumentNullException.ThrowIfNull(entropy);
        if (ChemistryMath.Sign(entropy) == 0)
        {
            throw new InvalidOperationException("Without an entropy change the sign of the Gibbs energy does not change.");
        }

        var t = (enthalpy / entropy).Tidy();
        return ChemistryMath.Sign(t) is 0 or -1
            ? throw new InvalidOperationException("The sign of the Gibbs energy is the same at every temperature.")
            : t;
    }
}

/// <summary>The ideal gas $pV = nRT$ in Pa, m³, mol and K.</summary>
public static class IdealGas
{
    private static Expression R => ChemistryMath.N(PhysicalConstants.GasConstant);

    private static Expression P(Expression value, string name) => ChemistryMath.Positive(value, name);

    /// <summary>$p = nRT/V$.</summary>
    public static Expression Pressure(Expression moles, Expression temperature, Expression volume) =>
        (ChemistryMath.NotNegative(moles, nameof(moles)) * R * P(temperature, nameof(temperature)) / P(volume, nameof(volume))).Tidy();

    /// <summary>$V = nRT/p$.</summary>
    public static Expression Volume(Expression moles, Expression temperature, Expression pressure) =>
        (ChemistryMath.NotNegative(moles, nameof(moles)) * R * P(temperature, nameof(temperature)) / P(pressure, nameof(pressure))).Tidy();

    /// <summary>$n = pV/(RT)$.</summary>
    public static Expression Moles(Expression pressure, Expression volume, Expression temperature) =>
        (P(pressure, nameof(pressure)) * P(volume, nameof(volume)) / (R * P(temperature, nameof(temperature)))).Tidy();

    /// <summary>$T = pV/(nR)$.</summary>
    public static Expression Temperature(Expression pressure, Expression volume, Expression moles) =>
        (P(pressure, nameof(pressure)) * P(volume, nameof(volume)) / (P(moles, nameof(moles)) * R)).Tidy();

    /// <summary>Dalton: each partial pressure is the mole fraction times the total pressure.</summary>
    public static ImmutableArray<Expression> PartialPressures(Expression total, params Expression[] moles)
    {
        ChemistryMath.NotNegative(total, nameof(total));
        ArgumentNullException.ThrowIfNull(moles);
        ArgumentOutOfRangeException.ThrowIfZero(moles.Length);
        var sum = moles.Aggregate((Expression)0, (s, n) => s + ChemistryMath.NotNegative(n, nameof(moles))).Tidy();
        ChemistryMath.Positive(sum, nameof(moles));
        return [.. moles.Select(n => (total * n / sum).Tidy())];
    }
}
