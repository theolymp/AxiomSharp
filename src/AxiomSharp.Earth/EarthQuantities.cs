using AxiomSharp.Units.Core;

namespace AxiomSharp.Earth;

/// <summary>The kind of <see cref="Si{TKind}"/> for a lapse rate, the fall of temperature with height, in K/m.</summary>
public sealed class LapseRate : ISiKind
{
    private LapseRate() { }
    static Dimensions ISiKind.Dimensions => Dimensions.TemperatureDimension / Dimensions.LengthDimension;
    static string ISiKind.Name => "lapse rate";
    static string ISiKind.Symbol => "K/m";
}

/// <summary>The kind of <see cref="Si{TKind}"/> for a mass density, in kg/m³.</summary>
public sealed class MassDensity : ISiKind
{
    private MassDensity() { }
    static Dimensions ISiKind.Dimensions => Dimensions.MassDimension / (Dimensions.LengthDimension * Dimensions.AreaDimension);
    static string ISiKind.Name => "mass density";
    static string ISiKind.Symbol => "kg/m^3";
}

/// <summary>The kind of <see cref="Si{TKind}"/> for the change of pressure with horizontal distance, in Pa/m.</summary>
public sealed class PressureGradient : ISiKind
{
    private PressureGradient() { }
    static Dimensions ISiKind.Dimensions => Pressure<double>.QuantityDimensions / Dimensions.LengthDimension;
    static string ISiKind.Name => "pressure gradient";
    static string ISiKind.Symbol => "Pa/m";
}

/// <summary>Short forms for lapse rates: <c>6.5m.KelvinsPerKilometer()</c>.</summary>
public static class LapseRateShortForms
{
    extension(int value)
    {
        /// <summary>A lapse rate in K/km.</summary>
        public Quantity KelvinsPerKilometer() => new(value, "K/km");
    }

    extension(decimal value)
    {
        /// <summary>A lapse rate in K/km.</summary>
        public Quantity KelvinsPerKilometer() => new((Rational)value, "K/km");
    }

    extension(Rational value)
    {
        /// <summary>A lapse rate in K/km.</summary>
        public Quantity KelvinsPerKilometer() => new(value, "K/km");
    }
}
