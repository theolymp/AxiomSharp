using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Units.Core;
using AxiomSharp.Units.Quantities;
using Xunit;

namespace AxiomSharp.Units.Tests;

/// <summary>Every unit enum value of the typed quantities is a catalog <see cref="PhysicalUnit"/> with the same exact factor.</summary>
public class TypedUnitsTests
{
    [Fact]
    public void EveryTypedUnit_MatchesItsCatalogUnit()
    {
        Check<AccelerationUnit>(u => new Acceleration<Rational>(1, u).AsBaseUnit(), u => u.ToPhysicalUnit());
        Check<AreaUnit>(u => new Area<Rational>(1, u).AsBaseUnit(), u => u.ToPhysicalUnit());
        Check<DurationUnit>(u => new Duration<Rational>(1, u).AsBaseUnit(), u => u.ToPhysicalUnit());
        Check<ElectricChargeUnit>(u => new ElectricCharge<Rational>(1, u).AsBaseUnit(), u => u.ToPhysicalUnit());
        Check<ElectricCurrentUnit>(u => new ElectricCurrent<Rational>(1, u).AsBaseUnit(), u => u.ToPhysicalUnit());
        Check<ElectricPotentialUnit>(u => new ElectricPotential<Rational>(1, u).AsBaseUnit(), u => u.ToPhysicalUnit());
        Check<ElectricResistanceUnit>(u => new ElectricResistance<Rational>(1, u).AsBaseUnit(), u => u.ToPhysicalUnit());
        Check<EnergyUnit>(u => new Energy<Rational>(1, u).AsBaseUnit(), u => u.ToPhysicalUnit());
        Check<ForceUnit>(u => new Force<Rational>(1, u).AsBaseUnit(), u => u.ToPhysicalUnit());
        Check<LengthUnit>(u => new Length<Rational>(1, u).AsBaseUnit(), u => u.ToPhysicalUnit());
        Check<MassUnit>(u => new Mass<Rational>(1, u).AsBaseUnit(), u => u.ToPhysicalUnit());
        Check<PowerUnit>(u => new Power<Rational>(1, u).AsBaseUnit(), u => u.ToPhysicalUnit());
        Check<PressureUnit>(u => new Pressure<Rational>(1, u).AsBaseUnit(), u => u.ToPhysicalUnit());
        Check<SpeedUnit>(u => new Speed<Rational>(1, u).AsBaseUnit(), u => u.ToPhysicalUnit());
        Check<VolumeUnit>(u => new Volume<Rational>(1, u).AsBaseUnit(), u => u.ToPhysicalUnit());
        Check<VolumetricFlowRateUnit>(u => new VolumetricFlowRate<Rational>(1, u).AsBaseUnit(), u => u.ToPhysicalUnit());
    }

    [Fact]
    public void TypedQuantity_ConvertsLikeTheCatalog()
    {
        // 1 mi/h in km/h through the typed quantity and through Quantity<T>: 1.609344 both ways
        var typed = new Speed<Rational>(1, SpeedUnit.MilePerHour).As(SpeedUnit.KilometerPerHour);
        var dynamic = new Quantity<Rational>(1, SpeedUnit.MilePerHour.ToPhysicalUnit()).To(SpeedUnit.KilometerPerHour.ToPhysicalUnit());
        Assert.Equal(new Rational(1609344, 1000000), typed);
        Assert.Equal(typed, dynamic.Value);
    }

    private static void Check<TUnit>(Func<TUnit, Rational> typedFactor, Func<TUnit, PhysicalUnit> catalog) where TUnit : struct, Enum
    {
        foreach (var u in Enum.GetValues<TUnit>())
        {
            Assert.True(typedFactor(u) == catalog(u).Factor, $"{typeof(TUnit).Name}.{u}: typed {typedFactor(u)} vs catalog {catalog(u).Factor} ({catalog(u).Symbol})");
            Assert.Equal(catalog(u.Equals(default(TUnit)) ? u : default).Dimensions, catalog(u).Dimensions);
        }
    }

    [Fact]
    public void ShortForms_ForAllPlainNumberTypes()
    {
        // 2 km in m for every receiver type: long/float -> double, decimal -> decimal, BigInteger -> exact Rational
        Assert.Equal(2000.0, 2L.Kilometers().As(LengthUnit.Meter));
        Assert.Equal(2000.0, 2f.Kilometers().As(LengthUnit.Meter));
        Assert.Equal(2000m, 2m.Kilometers().As(LengthUnit.Meter));
        Assert.Equal(new Rational(2000), new System.Numerics.BigInteger(2).Kilometers().As(LengthUnit.Meter));
    }
}
