namespace AxiomSharp.Chemistry;

/// <summary>An isotope with the mass and the abundance of the caller's sample.</summary>
/// <param name="MassNumber">Number of nucleons.</param>
/// <param name="Mass">Mass of a mole; a plain number means kg/mol.</param>
/// <param name="Abundance">Fraction of the atoms, exact.</param>
public sealed record Isotope(int MassNumber, Si<MolarMass> Mass, Rational Abundance);

/// <summary>The isotopes of an element in a sample. No masses or abundances are shipped.</summary>
public sealed class IsotopeSample
{
    /// <summary>The isotopes of one element; the abundances add up to exactly 1.</summary>
    /// <exception cref="ArgumentException">
    /// No isotope, a mass number below the atomic number or twice, a mass or abundance that is not positive, or a sum other than 1.
    /// </exception>
    public IsotopeSample(Element element, params ReadOnlySpan<Isotope> isotopes)
    {
        ArgumentNullException.ThrowIfNull(element);
        Element = element;
        Isotopes = [.. isotopes];
        var numbers = new HashSet<int>();
        var masses = ImmutableArray.CreateBuilder<Rational>(Isotopes.Length);
        var sum = Rational.Zero;
        foreach (var isotope in Isotopes)
        {
            ArgumentNullException.ThrowIfNull(isotope, nameof(isotopes));
            if (isotope.MassNumber < element.AtomicNumber || !numbers.Add(isotope.MassNumber))
            {
                throw new ArgumentException($"The mass number {isotope.MassNumber} of {element.Symbol} is too small or given twice.", nameof(isotopes));
            }

            if (isotope.Mass.ValueOrNull?.Simplify() is not ConstantExpression { Value: var mass } || mass <= Rational.Zero)
            {
                throw new ArgumentException($"The mass of {element.Symbol}-{isotope.MassNumber} must be a positive number.", nameof(isotopes));
            }

            if (isotope.Abundance <= Rational.Zero)
            {
                throw new ArgumentException($"The abundance of {element.Symbol}-{isotope.MassNumber} must be positive.", nameof(isotopes));
            }

            masses.Add(mass);
            sum += isotope.Abundance;
        }

        if (sum != Rational.One)
        {
            throw new ArgumentException($"The abundances of {element.Symbol} add up to {sum}, not 1.", nameof(isotopes));
        }

        Masses = masses.MoveToImmutable();
    }

    /// <summary>The element.</summary>
    public Element Element { get; }

    /// <summary>The isotopes.</summary>
    public ImmutableArray<Isotope> Isotopes { get; }

    internal ImmutableArray<Rational> Masses { get; }

    /// <summary>The mean molar mass $\sum p_i M_i$.</summary>
    public SiResult<MolarMass> MeanMass => new(Expression.Constant(Enumerable.Range(0, Isotopes.Length)
        .Aggregate(Rational.Zero, (s, i) => s + Isotopes[i].Abundance * Masses[i])));

    /// <inheritdoc />
    public override string ToString() => $"{Element.Symbol}: {string.Join(", ", Isotopes.Select(i => $"{i.MassNumber} ({i.Abundance})"))}";
}

/// <summary>A line of an isotope pattern.</summary>
/// <param name="MassNumber">Total number of nucleons.</param>
/// <param name="Mass">Molar mass (the mean over the line in the nominal pattern).</param>
/// <param name="Probability">Fraction of the molecules.</param>
public sealed record IsotopePeak(int MassNumber, SiResult<MolarMass> Mass, Rational Probability);

/// <summary>The distribution of the isotopes in a molecule, exact.</summary>
/// <param name="Peaks">One line per mass number and exact mass, by mass.</param>
/// <param name="NominalPeaks">Lines of equal mass number joined, with their mean mass.</param>
/// <param name="MeanMass">Mean molar mass of the molecule.</param>
public sealed record IsotopePattern(ImmutableArray<IsotopePeak> Peaks, ImmutableArray<IsotopePeak> NominalPeaks, SiResult<MolarMass> MeanMass)
{
    /// <inheritdoc />
    public override string ToString() => string.Join("; ", Peaks);

    /// <summary>The largest number of different lines.</summary>
    public const int MaximumPeaks = 20000;

    /// <summary>The pattern of a molecule; every element of the formula needs a sample.</summary>
    /// <exception cref="ArgumentException">A missing or repeated sample, or more than <see cref="MaximumPeaks"/> lines.</exception>
    public static IsotopePattern Of(ChemicalFormula formula, params ReadOnlySpan<IsotopeSample> samples)
    {
        ArgumentNullException.ThrowIfNull(formula);
        var byElement = new Dictionary<Element, IsotopeSample>();
        foreach (var sample in samples)
        {
            ArgumentNullException.ThrowIfNull(sample, nameof(samples));
            if (!byElement.TryAdd(sample.Element, sample))
            {
                throw new ArgumentException($"{sample.Element.Symbol} has two samples.", nameof(samples));
            }
        }

        var lines = new Dictionary<(int Number, Rational Mass), Rational> { [(0, Rational.Zero)] = Rational.One };
        var mean = Rational.Zero;
        foreach (var element in formula.Elements)
        {
            if (!byElement.TryGetValue(element, out var sample))
            {
                throw new ArgumentException($"There is no sample for {element.Symbol}.", nameof(samples));
            }

            var count = formula.Count(element);
            mean += count * Enumerable.Range(0, sample.Isotopes.Length).Aggregate(Rational.Zero, (s, i) => s + sample.Isotopes[i].Abundance * sample.Masses[i]);
            for (var atom = 0; atom < count; atom++)
            {
                var next = new Dictionary<(int Number, Rational Mass), Rational>();
                foreach (var (key, probability) in lines)
                {
                    for (var i = 0; i < sample.Isotopes.Length; i++)
                    {
                        var sum = (key.Number + sample.Isotopes[i].MassNumber, key.Mass + sample.Masses[i]);
                        next[sum] = next.GetValueOrDefault(sum, Rational.Zero) + probability * sample.Isotopes[i].Abundance;
                    }
                }

                lines = next.Count <= MaximumPeaks ? next
                    : throw new ArgumentException($"The pattern has more than {MaximumPeaks} lines.", nameof(formula));
            }
        }

        static IsotopePeak Peak(int number, Rational mass, Rational probability) => new(number, new(Expression.Constant(mass)), probability);
        var peaks = lines.OrderBy(l => l.Key.Mass).ThenBy(l => l.Key.Number).Select(l => Peak(l.Key.Number, l.Key.Mass, l.Value)).ToImmutableArray();
        var nominal = lines.GroupBy(l => l.Key.Number).OrderBy(g => g.Key).Select(g =>
        {
            var total = g.Aggregate(Rational.Zero, (s, l) => s + l.Value);
            return Peak(g.Key, g.Aggregate(Rational.Zero, (s, l) => s + l.Key.Mass * l.Value) / total, total);
        }).ToImmutableArray();
        return new(peaks, nominal, new(Expression.Constant(mean)));
    }
}
