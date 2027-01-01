using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Units.Quantities;

namespace AxiomSharp.Chemistry.Tests;

public class SubstanceTests
{
    private static Rational R(long n, long d = 1) => new(n, d);

    [Fact]
    public void ElementsCoverTheTable()
    {
        Assert.Equal(118, Element.All.Length);
        Assert.All(Element.All, e => Assert.Equal(e.AtomicNumber, e.Configuration.Subshells.Sum(s => s.Electrons)));
        Assert.All(Element.All, e => Assert.NotEqual(e.AtomicWeight is null, e.MassNumber is null));
        Assert.All(Element.All.Where(e => e.Interval is not null), e =>
        {
            // the printed value is a rounding of a value inside the interval, so it is within one of its last digit
            var (low, high) = (e.Interval!.Value.Lower, e.Interval.Value.Upper);
            Assert.True(e.AtomicWeight > low - R(1, 100) && e.AtomicWeight < high + R(1, 100), e.Symbol);
        });
        // weights grow with the atomic number apart from the known inversions (Ar/K, Co/Ni, Te/I, Th/Pa, U/Np ...)
        Assert.Equal(12, Element.All.Count(e => e.Interval is not null));
        Assert.Equal(R(12011, 1000), Element.Of("Carbon").AtomicWeight);
        Assert.Null(Element.Of("Tc").AtomicWeight);
        Assert.Equal(97, Element.Of(43).MassNumber);
        Assert.Equal("Al", Element.Of("aluminium").Symbol);
    }

    [Theory]
    // periods and groups counted in the table: noble gases close the periods at 2, 10, 18, 36, 54, 86, 118
    [InlineData("H", 1, 1, 's')]
    [InlineData("He", 1, 18, 's')]
    [InlineData("Be", 2, 2, 's')]
    [InlineData("B", 2, 13, 'p')]
    [InlineData("Ne", 2, 18, 'p')]
    [InlineData("Na", 3, 1, 's')]
    [InlineData("Mg", 3, 2, 's')]
    [InlineData("Ar", 3, 18, 'p')]
    [InlineData("Fe", 4, 8, 'd')]
    [InlineData("Ba", 6, 2, 's')]
    [InlineData("Lu", 6, 3, 'd')]
    [InlineData("Hf", 6, 4, 'd')]
    [InlineData("Rn", 6, 18, 'p')]
    [InlineData("Ra", 7, 2, 's')]
    [InlineData("Og", 7, 18, 'p')]
    public void PeriodAndGroup(string symbol, int period, int group, char block)
    {
        var e = Element.Of(symbol);
        Assert.Equal((period, (int?)group, block), (e.Period, e.Group, e.Block));
    }

    [Theory]
    // ground states as printed in NIST SP 966
    [InlineData("H", "1s1")]
    [InlineData("O", "[He] 2s2 2p4")]
    [InlineData("Fe", "[Ar] 3d6 4s2")]
    [InlineData("Cr", "[Ar] 3d5 4s1")]
    [InlineData("Cu", "[Ar] 3d10 4s1")]
    [InlineData("Pd", "[Kr] 4d10")]
    [InlineData("Gd", "[Xe] 4f7 5d1 6s2")]
    [InlineData("U", "[Rn] 5f3 6d1 7s2")]
    [InlineData("Lr", "[Rn] 5f14 7s2 7p1")]
    public void Configurations(string symbol, string expected) => Assert.Equal(expected, Element.Of(symbol).Configuration.Shorthand);

    [Fact]
    public void FormulasCountAtoms()
    {
        ChemicalFormula vitriol = "CuSO4*5H2O";
        Assert.Equal((1, 1, 9, 10, 0), (vitriol.Count("Cu"), vitriol.Count("S"), vitriol.Count("O"), vitriol.Count("H"), vitriol.Charge));
        ChemicalFormula complex = "[Fe(CN)6]^4-";
        Assert.Equal((6, 6, -4), (complex.Count("C"), complex.Count("N"), complex.Charge));
        Assert.Equal(-2, ChemicalFormula.Parse("SO4^2-").Charge);
        Assert.Equal(1, ChemicalFormula.Parse("NH4+").Charge);
        Assert.Equal(Phase.Aqueous, ChemicalFormula.Parse("Fe^3+(aq)").Phase);
        Assert.Equal("Fe^3+(aq)", ChemicalFormula.Parse("Fe^3+(aq)").ToString());
        Assert.Equal(@"\mathrm{S}\mathrm{O}_{4}^{2-}", ChemicalFormula.Parse("SO4^2-").ToLatex());
        Assert.Contains("<msub>", ChemicalFormula.Parse("Ca(OH)2").ToMathML());
        Assert.Equal("upright(\"H\")_(2) upright(\"O\")", ChemicalFormula.Parse("H2O").ToTypst());
    }

    [Fact]
    public void WrittenChargesStayReadable()
    {
        foreach (var text in (string[])["O2^-", "MnO4-", "NH4+", "Na+", "Hg2^2+", "e-"])
        {
            Assert.Equal(text, ChemicalFormula.Parse(text).ToString());
        }
    }

    [Theory]
    [InlineData("")]
    [InlineData("Xx")]
    [InlineData("h2o")]
    [InlineData("Ca(OH")]
    [InlineData("H0")]
    [InlineData("()2")]
    [InlineData("Fe3+")]
    [InlineData("O2-")]
    [InlineData("Na^2")]
    [InlineData("H999999999")]
    public void BadFormulasAreRefused(string text) => Assert.Throws<FormatException>(() => ChemicalFormula.Parse(text));

    [Fact]
    public void Masses()
    {
        // 2 * 1.008 + 15.999
        Assert.Equal(R(18015, 1000000), ChemicalFormula.Parse("H2O").MolarMass().Value);
        Assert.Equal(R(2016, 18015), ChemicalFormula.Parse("H2O").MassFractions()[Element.Of("H")]);
        Assert.Throws<InvalidOperationException>(() => ChemicalFormula.Parse("TcO4-").MolarMass());
        Assert.Equal(R(97, 1000) + 4 * R(15999, 1000000), ChemicalFormula.Parse("TcO4-").MolarMass(("Tc", 97.GramsPerMole())).Value);
        Assert.Equal("CH2O", ChemicalFormula.Parse("C6H12O6").Empirical().ToString());
    }

    [Theory]
    // coefficients checked by counting atoms by hand
    [InlineData("H2 + O2 -> H2O", "2 H2 + O2 -> 2 H2O")]
    [InlineData("C3H8+O2->CO2+H2O", "C3H8 + 5 O2 -> 3 CO2 + 4 H2O")]
    [InlineData("Fe + O2 = Fe2O3", "4 Fe + 3 O2 -> 2 Fe2O3")]
    [InlineData("MnO4^- + Fe^2+ + H+ -> Mn^2+ + Fe^3+ + H2O", "MnO4- + 5 Fe^2+ + 8 H+ -> Mn^2+ + 5 Fe^3+ + 4 H2O")]
    [InlineData("KMnO4 + HCl -> KCl + MnCl2 + H2O + Cl2", "2 KMnO4 + 16 HCl -> 2 KCl + 2 MnCl2 + 8 H2O + 5 Cl2")]
    [InlineData("Ag+ + Cu(s) -> Ag(s) + Cu^2+", "2 Ag+ + Cu(s) -> 2 Ag(s) + Cu^2+")]
    public void Balancing(string input, string expected)
    {
        var balanced = Reaction.Parse(input).Balanced();
        Assert.Equal(expected, balanced.ToString());
        Assert.True(balanced.IsBalanced);
    }

    [Fact]
    public void GeneratedCombustionsConserveAtoms()
    {
        for (var c = 1; c <= 8; c++)
        {
            for (var h = 1; h <= 12; h++)
            {
                for (var o = 0; o <= 3; o++)
                {
                    if (4 * c + h <= 2 * o)
                    {
                        continue;
                    }

                    var fuel = $"C{c}H{h}" + (o == 0 ? "" : $"O{o}");
                    var r = Reaction.Parse($"{fuel} + O2 -> CO2 + H2O").Balanced();
                    int Atoms(IEnumerable<ReactionTerm> side, string e) => side.Sum(t => t.Coefficient * t.Species.Count(e));
                    foreach (var element in (string[])["C", "H", "O"])
                    {
                        Assert.Equal(Atoms(r.Reactants, element), Atoms(r.Products, element));
                    }
                }
            }
        }
    }

    [Theory]
    [InlineData("H2 + O2 -> NaCl", "occurs only")]
    [InlineData("H2O -> H2O", "both sides")]
    [InlineData("Fe^2+ -> Fe^3+", "zero")]
    [InlineData("CO2 + O2 -> CO", "other side")]
    public void ImpossibleBalancingSaysWhy(string input, string reason)
    {
        var result = Reaction.Parse(input).Balance();
        Assert.Equal((BalanceStatus.Impossible, (Reaction?)null), (result.Status, result.Reaction));
        Assert.Contains(reason, result.Reason);
        Assert.Throws<InvalidOperationException>(() => Reaction.Parse(input).Balanced());
    }

    [Fact]
    public void SeveralSolutionsAreReported()
    {
        // carbon burns to CO and CO2 in any proportion: two independent reactions
        var result = Reaction.Parse("C + O2 -> CO + CO2").Balance();
        Assert.Equal(BalanceStatus.Several, result.Status);
        Assert.Equal(2, result.Independent.Length);
        Assert.All(result.Independent, r => Assert.True(r.IsBalanced));
    }

    [Fact]
    public void Operators()
    {
        ChemicalFormula h2 = "H2", o2 = "O2", water = "H2O";
        Assert.Equal("2 H2 + O2 -> 2 H2O", ((2 * h2 + o2) >> 2 * water).ToString());
        Assert.Equal("2 H2 + O2 -> 2 H2O", ((h2 + o2) >> water).Balanced().ToString());
        Assert.Equal(-2, ((h2 + o2) >> water).Balanced().Nu(h2));
    }

    [Theory]
    [InlineData("H2O2", "H +1, O -1")]
    [InlineData("NaH", "H -1, Na +1")]
    [InlineData("OF2", "O +2, F -1")]
    [InlineData("KO2", "O -1/2, K +1")]
    [InlineData("KMnO4", "O -2, K +1, Mn +7")]
    [InlineData("Cr2O7^2-", "O -2, Cr +6")]
    [InlineData("CuSO4", "O -2, S +6, Cu +2")]
    [InlineData("Fe(NO3)3", "N +5, O -2, Fe +3")]
    [InlineData("NH4+", "H +1, N -3")]
    [InlineData("ClO4^-", "O -2, Cl +7")]
    [InlineData("ICl", "Cl -1, I +1")]
    [InlineData("O3", "O 0")]
    [InlineData("FeS2", "S ?, Fe ?")]
    public void OxidationNumbers(string formula, string expected) => Assert.Equal(expected, Oxidation.Numbers(formula).ToString());

    [Fact]
    public void GivenNumbersAndChanges()
    {
        Assert.Equal(R(2), Oxidation.Numbers("FeS2", ("S", -1))["Fe"]);
        var changes = Oxidation.Changes(Reaction.Parse("Zn + Cu^2+ -> Zn^2+ + Cu"))!;
        Assert.Equal((R(0), R(2)), changes[Element.Of("Zn")]);
        Assert.Equal((R(2), R(0)), changes[Element.Of("Cu")]);
    }

    [Theory]
    // electrons equal the change of the oxidation number: Mn 7 to 2, two Cr 6 to 3, Mn 7 to 4, two O -1 to 0
    [InlineData("MnO4^-", "Mn^2+", Medium.Acidic, "MnO4- + 8 H+ + 5 e- -> Mn^2+ + 4 H2O", 5)]
    [InlineData("Cr2O7^2-", "Cr^3+", Medium.Acidic, "Cr2O7^2- + 14 H+ + 6 e- -> 2 Cr^3+ + 7 H2O", 6)]
    [InlineData("MnO4^-", "MnO2", Medium.Basic, "MnO4- + 2 H2O + 3 e- -> MnO2 + 4 OH-", 3)]
    [InlineData("H2O2", "O2", Medium.Acidic, "H2O2 -> O2 + 2 H+ + 2 e-", 2)]
    public void HalfEquations(string from, string to, Medium medium, string expected, int electrons)
    {
        var half = HalfReaction.Balance(from, to, medium);
        Assert.Equal((expected, electrons), (half.Reaction.ToString(), half.Electrons));
        Assert.True(half.Reaction.IsBalanced);
    }

    [Fact]
    public void HalvesCombine()
    {
        var net = HalfReaction.Combine(HalfReaction.Balance("Fe^2+", "Fe^3+"), HalfReaction.Balance("MnO4^-", "Mn^2+"));
        Assert.Equal("5 Fe^2+ + MnO4- + 8 H+ -> 5 Fe^3+ + Mn^2+ + 4 H2O", net.ToString());
        Assert.True(net.IsBalanced);
        Assert.Throws<InvalidOperationException>(() => HalfReaction.Balance("H+", "H+"));
    }
}
