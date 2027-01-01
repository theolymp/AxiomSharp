namespace AxiomSharp.Chemistry;

/// <summary>Oxidation numbers of the elements of one species.</summary>
/// <remarks>
/// <para>The rules in their order of priority: an element alone carries the charge; fluorine is $-1$; alkali metals $+1$;
/// alkaline earth metals $+2$; aluminum $+3$; hydrogen $+1$; oxygen $-2$; without oxygen the first of Cl, Br, I present
/// is $-1$. A written sulfate, nitrate, carbonate or phosphate group next to one metal fixes that metal and the central
/// atom. At most one element is then computed from the charge; if every element has a rule, the one of lowest priority is
/// computed (so peroxides give oxygen $-1$, metal hydrides hydrogen $-1$).</para>
/// <para>The numbers are averages per element (the two nitrogen atoms of NH4NO3 give $+1$). If two or more elements have
/// no rule, they stay undecided.</para>
/// </remarks>
public sealed record OxidationStates(ChemicalFormula Species, IReadOnlyDictionary<Element, Rational?> Values)
{
    /// <summary>The number of an element, <c>null</c> if the rules leave it open.</summary>
    /// <exception cref="ArgumentException">The element is not part of the species.</exception>
    public Rational? this[string element] => Values.TryGetValue(Element.Of(element), out var v)
        ? v
        : throw new ArgumentException($"{Species} contains no {element}.", nameof(element));

    /// <summary>Whether every element has a number.</summary>
    public bool IsDecided => Values.Values.All(v => v is not null);

    /// <inheritdoc/>
    public override string ToString() => string.Join(", ", Values.OrderBy(p => p.Key.AtomicNumber)
        .Select(p => $"{p.Key.Symbol} {(p.Value is { } v ? (v > Rational.Zero ? "+" : "") + v.ToString() : "?")}"));
}

/// <summary>Oxidation numbers by rules.</summary>
public static class Oxidation
{
    private static readonly (string Group, string Metalfree, int Oxygens, int Charge)[] Anions =
        [("SO4", "S", 4, -2), ("NO3", "N", 3, -1), ("CO3", "C", 3, -2), ("PO4", "P", 4, -3)];

    /// <summary>The oxidation numbers of a species.</summary>
    /// <param name="species">The formula.</param>
    /// <param name="known">Numbers the caller knows, which take precedence over the rules.</param>
    public static OxidationStates Numbers(ChemicalFormula species, params (Element Element, Rational Number)[] known)
    {
        ArgumentNullException.ThrowIfNull(species);
        ArgumentNullException.ThrowIfNull(known);
        var counts = species.Counts.ToDictionary(p => Element.Of(p.Key), p => p.Value);
        var values = counts.Keys.ToDictionary(e => e, _ => (Rational?)null);
        if (counts.Count == 0)
        {
            return new(species, values);
        }

        if (counts.Count == 1)
        {
            var (element, n) = counts.First();
            values[element] = new Rational(species.Charge, n);
            return new(species, values);
        }

        var given = known.ToDictionary(k => k.Element, k => k.Number);
        if (given.Count == 0)
        {
            Salt(species, counts, given);
        }

        // nothing decides how metals share charge among themselves
        if (given.Count == 0 && counts.Keys.All(IsMetal))
        {
            return new(species, values);
        }

        // rules in their order of priority
        var ruled = new List<(Element Element, Rational Number)>();
        foreach (var (element, number) in given.Where(g => counts.ContainsKey(g.Key)))
        {
            ruled.Add((element, number));
        }

        void Rule(Element e, int number)
        {
            if (counts.ContainsKey(e) && !ruled.Any(r => r.Element == e))
            {
                ruled.Add((e, number));
            }
        }

        Rule(Element.Of("F"), -1);
        foreach (var z in (int[])[3, 11, 19, 37, 55, 87])
        {
            Rule(Element.Of(z), 1);
        }

        foreach (var z in (int[])[4, 12, 20, 38, 56, 88])
        {
            Rule(Element.Of(z), 2);
        }

        Rule(Element.Of("Al"), 3);
        // in compounds with metals, boron or silicon only, hydrogen is the more electronegative partner
        var hydrogen = Element.Of("H");
        Rule(hydrogen, counts.Keys.All(e => e == hydrogen || IsMetal(e) || e.AtomicNumber is 5 or 14) ? -1 : 1);
        Rule(Element.Of("O"), -2);
        if (!counts.ContainsKey(Element.Of("O"))
            // bromine and iodine are less electronegative than nitrogen
            && !(counts.ContainsKey(Element.Of("N")) && counts.Keys.All(e => e.AtomicNumber is 7 or 35 or 53))
            && new[] { "F", "Cl", "Br", "I" }.Select(Element.Of).FirstOrDefault(counts.ContainsKey) is { } halogen)
        {
            Rule(halogen, -1);
        }

        var open = counts.Keys.Where(e => !ruled.Any(r => r.Element == e)).ToList();
        // with a number for every element, the one of lowest priority that the caller did not give is computed
        var balance = ruled.Aggregate((Rational)species.Charge, (s, r) => s - r.Number * counts[r.Element]);
        if (open.Count == 0 && (given.Count == 0 || !balance.IsZero))
        {
            var last = ruled.FindLastIndex(r => !given.ContainsKey(r.Element));
            if (last >= 0)
            {
                open.Add(ruled[last].Element);
                ruled.RemoveAt(last);
            }
        }

        foreach (var (element, number) in ruled)
        {
            values[element] = number;
        }

        var rest = ruled.Aggregate((Rational)species.Charge, (s, r) => s - r.Number * counts[r.Element]);
        if (open.Count == 1)
        {
            var number = rest / counts[open[0]];
            var (low, high) = Range(open[0]);
            if (number >= low && number <= high)
            {
                values[open[0]] = number;
            }
            else
            {
                // one of the rules does not apply here (a peroxo group, for example)
                var oxygen = Element.Of("O");
                if (counts.ContainsKey(oxygen) && !given.ContainsKey(oxygen))
                {
                    values[oxygen] = null;
                }
            }
        }
        else if (open.Count == 0 && !rest.IsZero)
        {
            throw new ArgumentException($"The given numbers do not add up to the charge of {species}.", nameof(known));
        }

        return new(species, values);
    }

    /// <summary>The oxidation numbers with the elements of the known values named by symbol.</summary>
    public static OxidationStates Numbers(ChemicalFormula species, (string Element, Rational Number) first, params (string Element, Rational Number)[] others) =>
        Numbers(species, [.. (others ?? []).Prepend(first).Select(k => (Element.Of(k.Element), k.Number))]);

    private static bool IsMetal(Element e) =>
        e.AtomicNumber is 13 or 31 or 49 or 50 or (>= 81 and <= 84) or (>= 113 and <= 116)
        || (e.Block is 'd' or 'f') || (e.Block == 's' && e.AtomicNumber > 2);

    // the oxidation states an element can reach, from its place in the periodic table
    private static (int Low, int High) Range(Element e)
    {
        var high = e.Group switch
        {
            null => 7,
            <= 9 and var g => g,
            10 => 6,
            11 => 5,
            12 => 2,
            var g => g.Value - 10,
        };
        var low = e.AtomicNumber == 1 ? -1 : IsMetal(e) ? 0 : e.Group switch { 13 => -3, var g => (g ?? 18) - 18 };
        return (low, e.AtomicNumber == 8 ? 2 : high);
    }

    // a metal with a common oxo anion written as such: CuSO4, Fe(NO3)3
    private static void Salt(ChemicalFormula species, Dictionary<Element, int> counts, Dictionary<Element, Rational> given)
    {
        var text = species.ToString();
        var oxygen = Element.Of("O");
        if (counts.Count != 3 || !counts.TryGetValue(oxygen, out var o))
        {
            return;
        }

        foreach (var (group, center, oxygens, charge) in Anions)
        {
            var c = Element.Of(center);
            if (!text.Contains(group, StringComparison.Ordinal) || !counts.TryGetValue(c, out var n) || o != n * oxygens)
            {
                continue;
            }

            var metal = counts.Keys.First(e => e != c && e != oxygen);
            var number = new Rational(species.Charge - n * charge, counts[metal]);
            if (metal.Block != 'p' && metal.AtomicNumber != 1 && number > Rational.Zero && number.Denominator == 1
                && (metal.Group is not (1 or 2) || number == metal.Group.Value))
            {
                given[c] = charge + 2 * oxygens;
                given[oxygen] = -2;
                given[metal] = number;
            }
        }
    }

    /// <summary>The elements whose numbers differ between the two sides of a balanced reaction, with old and new value.</summary>
    /// <remarks>Numbers are averages per element of a species, so a change between atoms of one element within one species
    /// is not seen.</remarks>
    /// <returns><c>null</c> if a number is undecided somewhere, an element has several different numbers on one side or a
    /// formula names ammonium next to nitrate or nitrite.</returns>
    public static IReadOnlyDictionary<Element, (Rational Before, Rational After)>? Changes(Reaction reaction)
    {
        ArgumentNullException.ThrowIfNull(reaction);
        Dictionary<Element, List<Rational?>> Side(ImmutableArray<ReactionTerm> terms) => terms
            .SelectMany(t => Numbers(t.Species).Values)
            .GroupBy(p => p.Key)
            .ToDictionary(g => g.Key, g => g.Select(p => p.Value).Distinct().ToList());

        if (reaction.Reactants.Concat(reaction.Products).Select(t => t.Species.ToString()).Any(f =>
            f.Contains("NH4", StringComparison.Ordinal)
            && (f.Contains("NO3", StringComparison.Ordinal) || f.Contains("NO2", StringComparison.Ordinal))))
        {
            return null;
        }

        var before = Side(reaction.Reactants);
        var after = Side(reaction.Products);
        var changes = new Dictionary<Element, (Rational, Rational)>();
        foreach (var (element, old) in before)
        {
            if (!after.TryGetValue(element, out var now) || old.Contains(null) || now.Contains(null))
            {
                return null;
            }

            if (old.Count != 1 || now.Count != 1)
            {
                return null;
            }

            if (old[0] != now[0])
            {
                changes[element] = (old[0]!.Value, now[0]!.Value);
            }
        }

        return changes;
    }
}
