using AxiomSharp.Calculus;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Units.Quantities;
using AxiomSharp.Units.Core;

namespace AxiomSharp.Chemistry.Tests;

public class StoichiometryTests
{
    private static Rational R(long n, long d = 1) => new(n, d);

    private static Rational Value(Expression e) => ((ConstantExpression)e.Tidy()).Value;

    [Fact]
    public void LimitingReactant()
    {
        // 2 H2 + O2: 5 mol H2 allow 5/2, 2 mol O2 allow 2, so O2 limits and 1 mol H2 remains
        var run = Reaction.Parse("H2 + O2 -> H2O").React(("H2", 5), ("O2", 2));
        Assert.Equal((R(2), R(1), R(0), R(4)), (Value(run.Extent), Value(run["H2"]), Value(run["O2"]), Value(run["H2O"])));
        Assert.Equal("O2", Assert.Single(run.Limiting).ToString());
        Assert.Equal(4 * R(18015, 1000000), Value(run.Mass("H2O")));
        Assert.Equal(R(1, 2), Value(run.Yield("H2O", R(36030, 1000).Grams())));
        Assert.Throws<ArgumentException>(() => Reaction.Parse("H2 + O2 -> H2O").React(("H2", 5)));
        Assert.Throws<ArgumentOutOfRangeException>(() => Reaction.Parse("H2 + O2 -> H2O").React(("H2", -1), ("O2", 1)));
    }

    [Fact]
    public void Masses()
    {
        // 4.032 g H2 are 2 mol, 31.998 g O2 are 1 mol: both used up
        var run = Reaction.Parse("H2 + O2 -> H2O").React(("H2", new Quantity(R(4032, 1000), "g")), ("O2", new Quantity(R(31998, 1000), "g")));
        Assert.Equal(2, run.Limiting.Length);
        Assert.Equal(R(2), Value(run["H2O"]));
    }

    [Fact]
    public void EmpiricalAndMolecularFormula()
    {
        // glucose: 6 * 12.011 = 72.066, 12 * 1.008 = 12.096, 6 * 15.999 = 95.994 of 180.156
        var found = Stoichiometry.Empirical([("C", R(72066, 1000)), ("H", R(12096, 1000)), ("O", R(95994, 1000))]);
        Assert.Equal(("CH2O", R(0)), (found.Formula.ToString(), found.Deviation));
        Assert.Equal("C6H12O6", found.Molecular(R(18016, 100).GramsPerMole()).ToString());
        // percentages rounded to whole numbers still give Fe2O3 (70 % and 30 %)
        var rust = Stoichiometry.Empirical([("Fe", 70), ("O", 30)]);
        Assert.Equal("Fe2O3", rust.Formula.ToString());
        Assert.True(rust.Deviation > R(0));
        Assert.Throws<InvalidOperationException>(() => found.Molecular(R(100).GramsPerMole()));
        Assert.Throws<InvalidOperationException>(() => Stoichiometry.Empirical([("Fe", 70), ("O", 30)], R(0)));
    }

    [Fact]
    public void Solutions()
    {
        Assert.Equal(R(1, 4), Value(Stoichiometry.Concentration(R(1, 2), 2)));
        Assert.Equal(R(1, 10), Value(Stoichiometry.Dilute(1, 10, 100)));
        Assert.Equal(R(25), Value(Stoichiometry.StockVolume(2, R(1, 10), 500)));
        // (1*1 + 4*2) / 3
        Assert.Equal(R(3), Value(Stoichiometry.Mix((1, 1), (4, 2))));
        Assert.Throws<ArgumentOutOfRangeException>(() => Stoichiometry.Dilute(1, 10, 5));
    }
}
