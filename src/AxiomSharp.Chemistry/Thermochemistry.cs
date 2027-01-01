using AxiomSharp.LinearAlgebra;

namespace AxiomSharp.Chemistry;

/// <summary>A target reaction as a combination of known reactions.</summary>
/// <param name="Factors">How often each known reaction is taken (negative: reversed).</param>
/// <param name="Value">The combined enthalpy (or other state quantity).</param>
public sealed partial record HessResult(ImmutableArray<Rational> Factors, SiResult<MolarEnergy> Value)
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
    public static HessResult Hess(Reaction target, params (Reaction Reaction, Si<MolarEnergy> Value)[] known)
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

        Expression Combine(IEnumerable<Rational> f) => f.Select((x, j) => x * known[j].Value.Value)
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
        return new(factors, new(value)) { Reaction = goal };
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

    /// <summary>
    /// The reaction enthalpy or Gibbs energy from the molar values of formation, products minus reactants; plain numbers
    /// mean J/mol.
    /// </summary>
    public static SiResult<MolarEnergy> EnergyOfReaction(Reaction reaction, params (ChemicalFormula Species, Si<MolarEnergy> Value)[] data)
    {
        ArgumentNullException.ThrowIfNull(data);
        return new(OfReaction(reaction, [.. data.Select(d => (d.Species, d.Value.Value))]));
    }

    /// <summary>The reaction entropy from the molar entropies, products minus reactants; plain numbers mean J/(mol·K).</summary>
    public static SiResult<MolarEntropy> EntropyOfReaction(Reaction reaction, params (ChemicalFormula Species, Si<MolarEntropy> Value)[] data)
    {
        ArgumentNullException.ThrowIfNull(data);
        return new(OfReaction(reaction, [.. data.Select(d => (d.Species, d.Value.Value))]));
    }

    /// <summary>$\Delta G = \Delta H - T\,\Delta S$.</summary>
    public static SiResult<MolarEnergy> Gibbs(Si<MolarEnergy> enthalpy, Si<Temperature> temperature, Si<MolarEntropy> entropy) =>
        new((enthalpy.Value - ChemistryMath.Positive(temperature.Value, nameof(temperature)) * entropy.Value).Tidy());

    /// <summary>$K = e^{-\Delta G^\circ/(RT)}$.</summary>
    public static Expression EquilibriumConstant(Si<MolarEnergy> gibbs, Si<Temperature> temperature) =>
        Fn.Exp(-gibbs.Value / (R * ChemistryMath.Positive(temperature.Value, nameof(temperature)))).Tidy();

    /// <summary>$\Delta G^\circ = -RT\ln K$.</summary>
    public static SiResult<MolarEnergy> GibbsFromConstant(Expression constant, Si<Temperature> temperature) =>
        new((-R * ChemistryMath.Positive(temperature.Value, nameof(temperature))
            * Fn.Ln(ChemistryMath.Positive(constant, nameof(constant)))).Tidy());

    /// <summary>van 't Hoff with constant $\Delta H$: $K_2 = K_1 \exp\bigl(-\tfrac{\Delta H}{R}(1/T_2 - 1/T_1)\bigr)$.</summary>
    public static Expression VanTHoff(Expression k1, Si<Temperature> t1, Si<Temperature> t2, Si<MolarEnergy> enthalpy) =>
        (ChemistryMath.Positive(k1, nameof(k1)) * Fn.Exp(-enthalpy.Value / R
            * (1 / ChemistryMath.Positive(t2.Value, nameof(t2)) - 1 / ChemistryMath.Positive(t1.Value, nameof(t1))))).Tidy();

    /// <summary>The temperature at which $\Delta G = 0$: $T = \Delta H/\Delta S$, if that is positive.</summary>
    public static SiResult<Temperature> SwitchTemperature(Si<MolarEnergy> enthalpy, Si<MolarEntropy> entropy)
    {
        if (ChemistryMath.Sign(entropy.Value) == 0)
        {
            throw new InvalidOperationException("Without an entropy change the sign of the Gibbs energy does not change.");
        }

        var t = (enthalpy.Value / entropy.Value).Tidy();
        return ChemistryMath.Sign(t) is 0 or -1
            ? throw new InvalidOperationException("The sign of the Gibbs energy is the same at every temperature.")
            : new(t);
    }
}

/// <summary>The ideal gas $pV = nRT$ in Pa, m³, mol and K.</summary>
public static class IdealGas
{
    private static Expression R => ChemistryMath.N(PhysicalConstants.GasConstant);

    private static Expression P(Expression value, string name) => ChemistryMath.Positive(value, name);

    /// <summary>$p = nRT/V$.</summary>
    public static SiResult<Pressure> Pressure(Si<AmountOfSubstance> moles, Si<Temperature> temperature, Si<Volume> volume) =>
        new((ChemistryMath.NotNegative(moles.Value, nameof(moles)) * R * P(temperature.Value, nameof(temperature)) / P(volume.Value, nameof(volume))).Tidy());

    /// <summary>$V = nRT/p$.</summary>
    public static SiResult<Volume> Volume(Si<AmountOfSubstance> moles, Si<Temperature> temperature, Si<Pressure> pressure) =>
        new((ChemistryMath.NotNegative(moles.Value, nameof(moles)) * R * P(temperature.Value, nameof(temperature)) / P(pressure.Value, nameof(pressure))).Tidy());

    /// <summary>$n = pV/(RT)$.</summary>
    public static SiResult<AmountOfSubstance> Moles(Si<Pressure> pressure, Si<Volume> volume, Si<Temperature> temperature) =>
        new((P(pressure.Value, nameof(pressure)) * P(volume.Value, nameof(volume)) / (R * P(temperature.Value, nameof(temperature)))).Tidy());

    /// <summary>$T = pV/(nR)$.</summary>
    public static SiResult<Temperature> Temperature(Si<Pressure> pressure, Si<Volume> volume, Si<AmountOfSubstance> moles) =>
        new((P(pressure.Value, nameof(pressure)) * P(volume.Value, nameof(volume)) / (P(moles.Value, nameof(moles)) * R)).Tidy());

    /// <summary>Dalton: each partial pressure is the mole fraction times the total pressure.</summary>
    public static ImmutableArray<SiResult<Pressure>> PartialPressures(Si<Pressure> total, params Si<AmountOfSubstance>[] moles)
    {
        ChemistryMath.NotNegative(total.Value, nameof(total));
        ArgumentNullException.ThrowIfNull(moles);
        ArgumentOutOfRangeException.ThrowIfZero(moles.Length);
        var sum = moles.Aggregate((Expression)0, (s, n) => s + ChemistryMath.NotNegative(n.Value, nameof(moles))).Tidy();
        ChemistryMath.Positive(sum, nameof(moles));
        return [.. moles.Select(n => new SiResult<Pressure>((total.Value * n.Value / sum).Tidy()))];
    }
}
