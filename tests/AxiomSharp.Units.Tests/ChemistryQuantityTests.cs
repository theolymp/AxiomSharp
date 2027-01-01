using Xunit;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Units.Core;
using AxiomSharp.Units.Quantities;

namespace AxiomSharp.Units.Tests;

public class ChemistryQuantityTests
{
    private static Expression Exactly(long numerator, long denominator = 1) => Expression.Constant(new Rational(numerator, denominator));

    private static Expression Si<TKind>(Si<TKind> value) where TKind : ISiKind => value.Value;

    [Fact]
    public void ShortFormsConvertToTheCoherentUnitExactly()
    {
        Assert.Equal(Exactly(2), Si<AmountOfSubstance>(2.Moles()));
        Assert.Equal(Exactly(1, 10), Si<AmountOfSubstance>(100.Millimoles()));
        // 0.1 mol/L = 100 mol/m^3
        Assert.Equal(Exactly(100), Si<Concentration>(new Rational(1, 10).MolesPerLiter()));
        Assert.Equal(Exactly(100), Si<Concentration>(0.1m.MolesPerLiter()));
        Assert.Equal(Exactly(5), Si<Concentration>(5.MillimolesPerLiter()));
        Assert.Equal(Exactly(18, 1000), Si<MolarMass>(18.GramsPerMole()));
        Assert.Equal(Exactly(-285800), Si<MolarEnergy>((-285.8m).KilojoulesPerMole()));
        Assert.Equal(Exactly(70), Si<MolarEntropy>(70.JoulesPerMoleKelvin()));
        Assert.Equal(Exactly(100), Si<Concentration>(new Quantity(new Rational(1, 10), "mol/L")));
    }

    [Fact]
    public void ProductsAndRatios()
    {
        var amount = new Rational(1, 10).MolesPerLiter() * Volume<Rational>.FromLiters(2);
        Assert.Equal(new Rational(1, 5), amount.Moles);
        Assert.Equal(new Rational(100), (amount / Volume<Rational>.FromLiters(2)).MolesPerCubicMeter);
        // 2 mol of 18 g/mol are 36 g
        Assert.Equal(new Rational(36), (new Rational(18).GramsPerMole() * new Rational(2).Moles()).Grams);
    }

    [Fact]
    public void AnotherDimensionIsRefused()
    {
        var error = Assert.Throws<ArgumentException>(() => Si<Concentration>(new Quantity(1, "g/L")));
        Assert.Contains("amount concentration", error.Message);
        Assert.Throws<ArgumentException>(() => Si<MolarMass>(new Quantity(1, "g")));
        Assert.Throws<DimensionalAnalysisException>(() => Concentration<double>.FromQuantity(new Quantity(1, "mol")));
        Assert.Equal(new Quantity(2, "mol"), 2.Moles().ToQuantity());
    }
}
