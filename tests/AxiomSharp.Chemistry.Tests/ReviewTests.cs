using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Units.Quantities;

namespace AxiomSharp.Chemistry.Tests;

/// <summary>Cases where a simple rule would give a wrong answer.</summary>
public class ReviewTests
{
    private static Rational R(long n, long d = 1) => new(n, d);

    private static Concentration<Rational> M(long n, long d = 1) => R(n, d).MolesPerLiter();

    [Theory]
    [InlineData("NaBH4", "H -1, B +3, Na +1")]
    [InlineData("BH4^-", "H -1, B +3")]
    [InlineData("ZnH2", "H -1, Zn +2")]
    [InlineData("H2SO5", "H +1, O ?, S ?")]
    [InlineData("S2O8^2-", "O ?, S ?")]
    [InlineData("CrO5", "O ?, Cr ?")]
    [InlineData("NI3", "N ?, I ?")]
    [InlineData("NaK", "Na ?, K ?")]
    [InlineData("H2O2", "H +1, O -1")]
    [InlineData("KO2", "O -1/2, K +1")]
    public void OxidationRulesStayHonest(string formula, string expected) =>
        Assert.Equal(expected, Oxidation.Numbers(formula).ToString());

    [Fact]
    public void KnownNumbersThatAgree()
    {
        Assert.Equal("H +1, O -1", Oxidation.Numbers("H2O2", ("H", 1)).ToString());
        Assert.Empty(Oxidation.Numbers("e-").Values);
        Assert.Null(Oxidation.Changes("NH4NO3 -> N2O + 2 H2O"));
        Assert.NotNull(Oxidation.Changes(HalfReaction.Balance("Fe^2+", "Fe^3+").Reaction));
    }

    [Fact]
    public void HalfEquationsInBase()
    {
        var peroxide = HalfReaction.Balance("H2O2", "O2", Medium.Basic);
        Assert.Equal(2, peroxide.Electrons);
        Assert.True(peroxide.Reaction.IsBalanced);
        Assert.Equal(-2, peroxide.Reaction.Nu("OH-"));
        // O3, O2 and water are all oxygen compounds: the split is not fixed by conservation
        Assert.Throws<InvalidOperationException>(() => HalfReaction.Balance("O3", "O2"));
        var iodine = HalfReaction.Combine(HalfReaction.Balance("I-", "I2"), HalfReaction.Balance("IO3-", "I2"));
        Assert.Equal((-5, -1, -6, 3), (iodine.Nu("I-"), iodine.Nu("IO3-"), iodine.Nu("H+"), iodine.Nu("I2")));
    }

    [Fact]
    public void AllEquivalencePoints()
    {
        var water = AqueousSolution.Water(R(1, 100_000_000_000_000));
        // carbonate with acid: hydrogencarbonate after c V0 / ct, carbonic acid after twice that
        var soda = water.Acid(M(1, 10), R(1, 1_000_000), R(1, 100_000_000_000)).StrongBase(M(2, 10));
        Assert.Equal("10, 20", string.Join(", ", new Titration(soda, 10, M(1, 10), false).EquivalenceVolumes().Select(v => v.Value)));
        // ammonium chloride plus excess acid, then base: the excess first, the ammonium second
        var salt = water.Base(M(1, 10), R(1, 100_000)).StrongAcid(M(2, 10));
        Assert.Equal("10, 20", string.Join(", ", new Titration(salt, 10, M(1, 10), true).EquivalenceVolumes().Select(v => v.Value)));
        var c = Expression.Variable("c");
        var letters = new Titration(water.Acid(c, c).StrongBase(Expression.Variable("b")), 10, M(1), true);
        Assert.Throws<NotSupportedException>(() => letters.EquivalenceVolumes());
    }

    [Fact]
    public void RefusalsInsteadOfNegativeValues()
    {
        var root = Fn.Sqrt(2) / 10;
        Assert.Throws<InvalidOperationException>(() => Solubility.Molar(R(1, 10_000_000_000), 1, 1, 1000 * root, M(1, 10)));
        var k = Expression.Variable("K");
        Assert.Throws<InvalidOperationException>(() => AqueousSolution.Water(0).Acid(0, k).HydrogenIons());
        Assert.Throws<ArgumentOutOfRangeException>(() => Stoichiometry.Concentration(-k, 1));
        Assert.Throws<ArgumentException>(() => Reaction.Parse("CaCO3(s) <=> CaO(s) + CO2(g)").Equilibrium(10, ("CaCO3(s)", M(1))));
        Assert.Throws<ArgumentException>(() => Thermochemistry.Hess("H2 + O2 -> H2O", ("H2 + O2 -> H2O", -286)));
        Assert.Throws<ArgumentOutOfRangeException>(() => AqueousSolution.Water(0).Diluted(10, 5));
    }
}
