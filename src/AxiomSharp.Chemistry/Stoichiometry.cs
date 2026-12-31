using System.Numerics;

namespace AxiomSharp.Chemistry;

/// <summary>The state after a reaction has run as far as the reactants allow.</summary>
/// <param name="Reaction">The balanced reaction.</param>
/// <param name="Extent">The extent $\xi$ in mol: each amount changes by $\nu\xi$.</param>
/// <param name="Limiting">The reactants used up.</param>
/// <param name="Amounts">The amounts in mol afterwards, for every species of the reaction.</param>
public sealed record ReactionRun(
    Reaction Reaction, Expression Extent, ImmutableArray<ChemicalFormula> Limiting,
    IReadOnlyDictionary<ChemicalFormula, Expression> Amounts)
{
    /// <summary>The amount of a species afterwards in mol.</summary>
    public Expression this[ChemicalFormula species] => Amounts.TryGetValue(species, out var n)
        ? n
        : throw new ArgumentException($"{species} is not part of {Reaction}.", nameof(species));

    /// <summary>The mass of a species afterwards in grams.</summary>
    public Expression Mass(ChemicalFormula species, params (string Element, Rational Weight)[] weights) =>
        (this[species] * species.MolarMass(weights).Value).Tidy();

    /// <summary>The yield: the mass obtained divided by the mass of the product the reaction can give.</summary>
    /// <exception cref="ArgumentException">Not a product.</exception>
    public Expression Yield(ChemicalFormula product, Expression grams, params (string Element, Rational Weight)[] weights)
    {
        if (Reaction.Nu(product) <= 0)
        {
            throw new ArgumentException($"{product} is not a product of {Reaction}.", nameof(product));
        }

        ChemistryMath.NotNegative(grams, nameof(grams));
        var theory = (Extent * Reaction.Nu(product) * product.MolarMass(weights).Value).Tidy();
        return ChemistryMath.Sign(theory) == 0
            ? throw new InvalidOperationException("Nothing is formed, so there is no yield.")
            : (grams / theory).Tidy();
    }
}

/// <summary>The empirical formula found from mass fractions.</summary>
/// <param name="Formula">The smallest whole numbers of atoms within the tolerance.</param>
/// <param name="Deviation">The largest distance of an amount ratio from the whole number taken; 0 means exact.</param>
public sealed record EmpiricalFormula(ChemicalFormula Formula, Rational Deviation)
{
    /// <summary>
    /// The molecular formula with a molar mass in g/mol: the multiple $k$ of the empirical formula with $k M_e$ within the
    /// relative tolerance of the given mass.
    /// </summary>
    public ChemicalFormula Molecular(Rational molarMass, Rational? tolerance = null)
    {
        var unit = Formula.MolarMass().Value;
        var ratio = molarMass / unit;
        var k = (2 * ratio.Numerator + ratio.Denominator) / (2 * ratio.Denominator);
        var off = Rational.Abs(molarMass - (Rational)k * unit);
        return k < 1 || k > 10_000 || off > (tolerance ?? new Rational(1, 100)) * molarMass
            ? throw new InvalidOperationException($"{molarMass} g/mol is no multiple of the {unit} g/mol of {Formula}.")
            : ChemicalFormula.FromCounts(Formula.Counts.ToImmutableSortedDictionary(p => p.Key, p => checked(p.Value * (int)k)));
    }
}

/// <summary>Amounts, masses, limiting reactants, yields and concentrations.</summary>
public static class Stoichiometry
{
    /// <summary>
    /// Runs a reaction to completion from amounts in mol. Every reactant needs an amount; products may have one. The
    /// reaction is balanced first if it is not.
    /// </summary>
    /// <exception cref="InvalidOperationException">The limiting reactant cannot be decided (letters).</exception>
    public static ReactionRun React(this Reaction reaction, params (ChemicalFormula Species, Expression Moles)[] start)
    {
        ArgumentNullException.ThrowIfNull(reaction);
        ArgumentNullException.ThrowIfNull(start);
        var balanced = reaction.IsBalanced ? reaction : reaction.Balanced();
        var amounts = balanced.Signed.ToDictionary(s => s.Species, _ => (Expression)0);
        var given = new HashSet<ChemicalFormula>();
        foreach (var (species, moles) in start)
        {
            if (!amounts.ContainsKey(species) || !given.Add(species))
            {
                throw new ArgumentException($"{species} is not part of {balanced} or given twice.", nameof(start));
            }

            amounts[species] = ChemistryMath.NotNegative(moles, nameof(start));
        }

        Expression? extent = null;
        var limiting = new List<ChemicalFormula>();
        foreach (var (nu, species) in balanced.Reactants.Select(t => (t.Coefficient, t.Species)))
        {
            if (!given.Contains(species))
            {
                throw new ArgumentException($"The amount of the reactant {species} is missing.", nameof(start));
            }

            var possible = (amounts[species] / nu).Tidy();
            Steps.Add($"Extent allowed by {species}", possible, "n / nu");
            var order = extent is null ? -1
                : ChemistryMath.Sign(possible - extent)
                ?? throw new InvalidOperationException($"Which of {possible} and {extent} is smaller cannot be decided.");
            if (order < 0)
            {
                (extent, limiting) = (possible, [species]);
            }
            else if (order == 0)
            {
                limiting.Add(species);
            }
        }

        foreach (var (species, nu) in balanced.Signed)
        {
            amounts[species] = (amounts[species] + nu * extent!).Tidy();
        }

        Steps.Add($"Limiting: {string.Join(", ", limiting)}", extent, "smallest extent");
        return new(balanced, extent!, [.. limiting], amounts);
    }

    /// <summary>
    /// Runs a reaction from masses or amounts given as quantities, for example <c>("H2", new Quantity(4, "g"))</c>.
    /// </summary>
    public static ReactionRun React(this Reaction reaction, params (ChemicalFormula Species, Quantity Amount)[] start)
    {
        ArgumentNullException.ThrowIfNull(start);
        return reaction.React([.. start.Select(s => (s.Species, (Expression)ChemistryMath.N(Moles(s.Species, s.Amount))))]);
    }

    /// <summary>The amount in mol of a mass or an amount of a substance.</summary>
    public static Rational Moles(ChemicalFormula species, Quantity amount, params (string Element, Rational Weight)[] weights)
    {
        ArgumentNullException.ThrowIfNull(species);
        ArgumentNullException.ThrowIfNull(amount);
        var moles = amount.Unit.Dimensions == PhysicalUnit.Mole.Dimensions
            ? amount.In(PhysicalUnit.Mole)
            : amount.In("g") / species.MolarMass(weights).Value;
        Steps.AddValue($"Amount of {species}", "n", moles);
        return moles;
    }

    /// <summary>
    /// The smallest whole numbers of atoms that reproduce mass fractions (or masses) of the elements. Measured values do
    /// not give whole ratios, so a tolerance is needed and the deviation is returned.
    /// </summary>
    /// <param name="shares">Element and its share of the mass, in any common unit.</param>
    /// <param name="tolerance">The largest accepted distance from a whole number, below 1/2.</param>
    /// <param name="maxMultiplier">The largest number of atoms of the rarest element that is tried.</param>
    public static EmpiricalFormula Empirical(
        IReadOnlyList<(string Element, Rational Share)> shares, Rational? tolerance = null, int maxMultiplier = 12)
    {
        ArgumentNullException.ThrowIfNull(shares);
        ArgumentOutOfRangeException.ThrowIfLessThan(maxMultiplier, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(maxMultiplier, 1000);
        var limit = tolerance ?? new Rational(1, 10);
        if (limit < Rational.Zero || limit >= new Rational(1, 2))
        {
            throw new ArgumentOutOfRangeException(nameof(tolerance), "The tolerance lies in [0, 1/2).");
        }

        if (shares.Count == 0 || shares.Any(s => s.Share <= Rational.Zero))
        {
            throw new ArgumentOutOfRangeException(nameof(shares), "Positive shares are needed.");
        }

        var moles = shares.Select(s =>
        {
            var element = Element.Of(s.Element);
            var weight = element.AtomicWeight
                ?? throw new InvalidOperationException($"{element.Name} has no standard atomic weight.");
            return (element.AtomicNumber, N: s.Share / weight);
        }).ToList();
        var least = moles.Min(m => m.N);
        for (var k = 1; k <= maxMultiplier; k++)
        {
            var ratios = moles.Select(m => m.N * k / least).ToList();
            var whole = ratios.Select(r => (BigInteger)((2 * r.Numerator + r.Denominator) / (2 * r.Denominator))).ToList();
            var deviation = ratios.Select((r, i) => Rational.Abs(r - (Rational)whole[i])).Max();
            if (deviation <= limit && whole.All(w => w > 0 && w <= 100_000))
            {
                var counts = moles.Select((m, i) => (m.AtomicNumber, Count: (int)whole[i]))
                    .ToImmutableSortedDictionary(p => p.AtomicNumber, p => p.Count);
                return new(ChemicalFormula.FromCounts(counts), deviation);
            }
        }

        throw new InvalidOperationException($"No whole numbers within {limit} up to the multiplier {maxMultiplier}.");
    }

    /// <summary>The concentration $c = n/V$, in mol per unit of volume.</summary>
    public static Expression Concentration(Expression moles, Expression volume) =>
        (ChemistryMath.NotNegative(moles, nameof(moles)) / ChemistryMath.Positive(volume, nameof(volume))).Tidy();

    /// <summary>The concentration after dilution: $c_2 = c_1 V_1/V_2$ with $V_2 \ge V_1$.</summary>
    public static Expression Dilute(Expression concentration, Expression volume, Expression finalVolume)
    {
        ChemistryMath.NotNegative(concentration, nameof(concentration));
        ChemistryMath.Positive(volume, nameof(volume));
        ChemistryMath.Positive(finalVolume, nameof(finalVolume));
        return ChemistryMath.Sign(finalVolume - volume) is -1
            ? throw new ArgumentOutOfRangeException(nameof(finalVolume), "Diluting does not reduce the volume.")
            : (concentration * volume / finalVolume).Tidy();
    }

    /// <summary>The volume of stock solution for a dilution: $V_1 = c_2 V_2/c_1$ with $c_2 \le c_1$.</summary>
    public static Expression StockVolume(Expression stock, Expression concentration, Expression volume)
    {
        ChemistryMath.Positive(stock, nameof(stock));
        ChemistryMath.NotNegative(concentration, nameof(concentration));
        ChemistryMath.Positive(volume, nameof(volume));
        return ChemistryMath.Sign(stock - concentration) is -1
            ? throw new ArgumentOutOfRangeException(nameof(concentration), "Dilution cannot raise the concentration.")
            : (concentration * volume / stock).Tidy();
    }

    /// <summary>The concentration after mixing solutions of one substance, volumes taken as additive.</summary>
    public static Expression Mix(params (Expression Concentration, Expression Volume)[] parts)
    {
        ArgumentNullException.ThrowIfNull(parts);
        ArgumentOutOfRangeException.ThrowIfZero(parts.Length);
        Expression moles = 0, volume = 0;
        foreach (var (c, v) in parts)
        {
            moles += ChemistryMath.NotNegative(c, nameof(parts)) * ChemistryMath.Positive(v, nameof(parts));
            volume += v;
        }

        return (moles / volume).Tidy();
    }
}
