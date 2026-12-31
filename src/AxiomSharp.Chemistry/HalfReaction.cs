using System.Numerics;

namespace AxiomSharp.Chemistry;

/// <summary>The medium of a redox reaction in water.</summary>
public enum Medium
{
    /// <summary>Balance with H+ and water.</summary>
    Acidic,

    /// <summary>Balance with OH- and water.</summary>
    Basic,
}

/// <summary>A balanced half-equation with electrons.</summary>
/// <param name="Reaction">The equation including electrons, and water and ions where needed.</param>
/// <param name="Electrons">The number of electrons transferred.</param>
/// <param name="IsReduction">Electrons stand on the left.</param>
public sealed record HalfReaction(Reaction Reaction, int Electrons, bool IsReduction)
{
    /// <summary>Balances the half-equation <paramref name="from"/> to <paramref name="to"/> in water.</summary>
    /// <exception cref="InvalidOperationException">No unique balancing, or no electrons are transferred.</exception>
    public static HalfReaction Balance(ChemicalFormula from, ChemicalFormula to, Medium medium = Medium.Acidic)
    {
        ArgumentNullException.ThrowIfNull(from);
        ArgumentNullException.ThrowIfNull(to);
        if (medium == Medium.Basic)
        {
            return InBase(Balance(from, to));
        }

        ChemicalFormula water = "H2O";
        ChemicalFormula ion = "H+";

        // first without water, so that species made of oxygen and hydrogen do not leave the split open
        foreach (var helpers in new[] { new[] { ion }, [water, ion] })
        {
            ImmutableArray<ChemicalFormula> species =
                [from, to, .. helpers.Where(h => !h.Equals(from) && !h.Equals(to)), ChemicalFormula.Electron];
            ImmutableArray<int> elements = [.. species.SelectMany(s => s.Counts.Keys).Distinct().Order()];
            var matrix = new Rational[elements.Length + 1, species.Length];
            for (var c = 0; c < species.Length; c++)
            {
                for (var r = 0; r < elements.Length; r++)
                {
                    matrix[r, c] = species[c].Counts.GetValueOrDefault(elements[r]);
                }

                matrix[elements.Length, c] = species[c].Charge;
            }

            var basis = Reaction.Solutions(matrix);
            if (basis.Count != 1 || basis[0][0].IsZero || basis[0][1].IsZero || basis[0][0].Sign == basis[0][1].Sign)
            {
                continue;
            }

            // reactants negative
            var v = basis[0][0].Sign < 0 ? basis[0] : [.. basis[0].Select(x => -x)];
            var electrons = (int)BigInteger.Abs(v[^1]);
            if (electrons == 0)
            {
                continue;
            }

            ImmutableArray<ReactionTerm> Side(int sign) =>
                [.. species.Select((s, i) => (s, n: v[i] * sign)).Where(p => p.n > 0).Select(p => new ReactionTerm((int)p.n, p.s))];

            var reaction = new Reaction(new ReactionSide(Side(-1)), new ReactionSide(Side(1)));
            var half = new HalfReaction(reaction, electrons, v[^1].Sign < 0);
            Steps.AddFormula(half.IsReduction ? "Reduction" : "Oxidation", reaction.ToLatex(), "half-equation");
            return half;
        }

        throw new InvalidOperationException($"{from} and {to} have no unique half-equation that transfers electrons.");
    }

    // adds OH- on both sides until no H+ is left, joins them to water and cancels water
    private static HalfReaction InBase(HalfReaction acid)
    {
        ChemicalFormula proton = "H+", hydroxide = "OH-", water = "H2O";
        var net = acid.Reaction.Signed.Select(s => (s.Species, s.Nu)).ToList();

        void Add(ChemicalFormula species, int nu)
        {
            var at = net.FindIndex(p => p.Species.Equals(species));
            if (at < 0)
            {
                net.Add((species, nu));
            }
            else
            {
                net[at] = (species, checked(net[at].Nu + nu));
            }
        }

        var protons = net.Where(p => p.Species.Equals(proton)).Sum(p => p.Nu);
        if (protons != 0)
        {
            net.RemoveAll(p => p.Species.Equals(proton));
            Add(water, protons);
            Add(hydroxide, -protons);
        }

        // electrons last on their side, as in the acidic form
        ImmutableArray<ReactionTerm> Terms(int sign) =>
            [.. net.OrderBy(p => p.Species.Equals(ChemicalFormula.Electron)).Where(p => p.Nu * sign > 0).Select(p => new ReactionTerm(Math.Abs(p.Nu), p.Species))];

        var reaction = new Reaction(new ReactionSide(Terms(-1)), new ReactionSide(Terms(1)));
        Steps.AddFormula("In base", reaction.ToLatex(), "add OH- on both sides");
        return acid with { Reaction = reaction };
    }

    /// <summary>The same equation in the other direction.</summary>
    public HalfReaction Reverse() =>
        new(new Reaction(new ReactionSide(Reaction.Products), new ReactionSide(Reaction.Reactants)), Electrons, !IsReduction);

    /// <summary>
    /// The redox equation of an oxidation and a reduction: multiplied to the least common multiple of the electrons,
    /// added, and species on both sides cancelled. A half-equation given in the wrong direction is reversed.
    /// </summary>
    public static Reaction Combine(HalfReaction oxidation, HalfReaction reduction)
    {
        ArgumentNullException.ThrowIfNull(oxidation);
        ArgumentNullException.ThrowIfNull(reduction);
        var ox = oxidation.IsReduction ? oxidation.Reverse() : oxidation;
        var red = reduction.IsReduction ? reduction : reduction.Reverse();
        var lcm = ox.Electrons / (int)BigInteger.GreatestCommonDivisor(ox.Electrons, red.Electrons) * red.Electrons;
        var net = new List<(ChemicalFormula Species, int Nu)>();
        foreach (var (half, times) in new[] { (ox, lcm / ox.Electrons), (red, lcm / red.Electrons) })
        {
            foreach (var (species, nu) in half.Reaction.Signed)
            {
                var at = net.FindIndex(p => p.Species.Equals(species));
                if (at < 0)
                {
                    net.Add((species, checked(nu * times)));
                }
                else
                {
                    net[at] = (species, checked(net[at].Nu + nu * times));
                }
            }
        }

        // H+ and OH- on the two sides form water (one half in acid, the other in base)
        var acid = net.FindIndex(p => p.Species.Equals("H+"));
        var basic = net.FindIndex(p => p.Species.Equals("OH-"));
        if (acid >= 0 && basic >= 0 && net[acid].Nu != 0 && net[basic].Nu != 0)
        {
            throw new ArgumentException("Balance both halves in the same medium.", nameof(reduction));
        }

        var common = net.Aggregate(0, (g, p) => (int)BigInteger.GreatestCommonDivisor(g, p.Nu));
        ImmutableArray<ReactionTerm> Terms(int sign) =>
            [.. net.Where(p => p.Nu * sign > 0).Select(p => new ReactionTerm(Math.Abs(p.Nu) / common, p.Species))];

        return new(new ReactionSide(Terms(-1)), new ReactionSide(Terms(1)));
    }
}
