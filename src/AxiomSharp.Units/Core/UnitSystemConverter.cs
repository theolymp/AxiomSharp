using System.Numerics;
using AxiomSharp.Units.Quantities;

namespace AxiomSharp.Units.Core;

/// <summary>
/// Predefined unit system conversions for common engineering and scientific applications.
/// </summary>
public static class UnitSystemConverter
{
    /// <summary>
    /// Convert mechanical quantities from Imperial to SI units.
    /// </summary>
    public static class ImperialToSI
    {
        /// <summary>Converts feet, inches (to meters) and miles (to kilometers); any other unit is converted to meters. Uses 1 ft = 0.3048 m, 1 in = 0.0254 m, 1 mi = 1.609344 km.</summary>
        public static Length<TNumber> ConvertLength<TNumber>(Length<TNumber> length)
            where TNumber : INumber<TNumber>
            => length.Unit switch
            {
                LengthUnit.Foot => Length<TNumber>.FromMeters(length.Value * Exact.Of<TNumber>(381, 1250)),
                LengthUnit.Inch => Length<TNumber>.FromMeters(length.Value * Exact.Of<TNumber>(127, 5000)),
                LengthUnit.Mile => Length<TNumber>.FromKilometers(length.Value * Exact.Of<TNumber>(1609344, 1000000)),
                _ => length.ToUnit(LengthUnit.Meter)
            };

        /// <summary>Converts pounds and ounces to kilograms (1 lb = 0.45359237 kg, 1 oz = 0.028349523125 kg); other units are converted to kilograms.</summary>
        public static Mass<TNumber> ConvertMass<TNumber>(Mass<TNumber> mass)
            where TNumber : INumber<TNumber>
            => mass.Unit switch
            {
                MassUnit.Pound => Mass<TNumber>.FromKilograms(mass.Value * Exact.Of<TNumber>(45359237, 100000000)),
                MassUnit.Ounce => Mass<TNumber>.FromKilograms(mass.Value * Exact.Of<TNumber>(45359237, 1600000000)),
                _ => mass.ToUnit(MassUnit.Kilogram)
            };

        /// <summary>Converts Fahrenheit to Celsius, $T_{\mathrm{C}} = (T_{\mathrm{F}} - 32)\cdot 5/9$; other scales are converted to Celsius.</summary>
        public static Temperature<TNumber> ConvertTemperature<TNumber>(Temperature<TNumber> temperature)
            where TNumber : INumber<TNumber>
            => temperature.Unit switch
            {
                TemperatureUnit.Fahrenheit => Temperature<TNumber>.FromCelsius(
                    (temperature.Value - TNumber.CreateChecked(32)) * Exact.Of<TNumber>(5, 9)),
                _ => temperature.ToUnit(TemperatureUnit.Celsius)
            };

        /// <summary>Converts any pressure unit (including psi) to pascals.</summary>
        public static Pressure<TNumber> ConvertPressure<TNumber>(Pressure<TNumber> pressure)
            where TNumber : INumber<TNumber>
            => pressure.ToUnit(PressureUnit.Pascal);
    }

    /// <summary>
    /// Convert mechanical quantities from SI to Imperial units.
    /// </summary>
    public static class SIToImperial
    {
        /// <summary>Converts meters to feet, kilometers to miles and centimeters to inches; any other unit is converted to feet.</summary>
        public static Length<TNumber> ConvertLength<TNumber>(Length<TNumber> length)
            where TNumber : INumber<TNumber>
            => length.Unit switch
            {
                LengthUnit.Meter => Length<TNumber>.FromFeet(length.Value / Exact.Of<TNumber>(381, 1250)),
                LengthUnit.Kilometer => Length<TNumber>.FromMiles(length.Value / Exact.Of<TNumber>(1609344, 1000000)),
                LengthUnit.Centimeter => Length<TNumber>.FromInches(length.Value / Exact.Of<TNumber>(127, 50)),
                _ => length.ToUnit(LengthUnit.Foot)
            };

        /// <summary>Converts kilograms to pounds; other units are converted to pounds.</summary>
        public static Mass<TNumber> ConvertMass<TNumber>(Mass<TNumber> mass)
            where TNumber : INumber<TNumber>
            => mass.Unit switch
            {
                MassUnit.Kilogram => Mass<TNumber>.FromPounds(mass.Value / Exact.Of<TNumber>(45359237, 100000000)),
                _ => mass.ToUnit(MassUnit.Pound)
            };

        /// <summary>Converts Celsius to Fahrenheit, $T_{\mathrm{F}} = \frac{9}{5}T_{\mathrm{C}} + 32$; other scales are converted to Fahrenheit.</summary>
        public static Temperature<TNumber> ConvertTemperature<TNumber>(Temperature<TNumber> temperature)
            where TNumber : INumber<TNumber>
            => temperature.Unit switch
            {
                TemperatureUnit.Celsius => Temperature<TNumber>.FromFahrenheit(
                    temperature.Value * Exact.Of<TNumber>(9, 5) + TNumber.CreateChecked(32)),
                _ => temperature.ToUnit(TemperatureUnit.Fahrenheit)
            };
    }

    /// <summary>
    /// Engineering unit preferences for different domains.
    /// </summary>
    public static class Engineering
    {
        /// <summary>
        /// Mechanical engineering preferred units.
        /// </summary>
        public static class Mechanical
        {
            /// <summary>Preferred length units for mechanical engineering: mm, m, km.</summary>
            public static readonly LengthUnit[] PreferredLengthUnits =
                { LengthUnit.Millimeter, LengthUnit.Meter, LengthUnit.Kilometer };

            /// <summary>Preferred mass units for mechanical engineering: g, kg, t.</summary>
            public static readonly MassUnit[] PreferredMassUnits =
                { MassUnit.Gram, MassUnit.Kilogram, MassUnit.Tonne };

            /// <summary>Preferred force units for mechanical engineering: N, kN.</summary>
            public static readonly ForceUnit[] PreferredForceUnits =
                { ForceUnit.Newton, ForceUnit.Kilonewton };

            /// <summary>Preferred pressure units for mechanical engineering: Pa, kPa, MPa, bar.</summary>
            public static readonly PressureUnit[] PreferredPressureUnits =
                { PressureUnit.Pascal, PressureUnit.Kilopascal, PressureUnit.Megapascal, PressureUnit.Bar };
        }

        /// <summary>
        /// Electrical engineering preferred units.
        /// </summary>
        public static class Electrical
        {
            /// <summary>Preferred current units for electrical engineering: microampere to kiloampere.</summary>
            public static readonly ElectricCurrentUnit[] PreferredCurrentUnits =
                { ElectricCurrentUnit.Microampere, ElectricCurrentUnit.Milliampere, ElectricCurrentUnit.Ampere, ElectricCurrentUnit.Kiloampere };

            /// <summary>Preferred voltage units for electrical engineering: mV, V, kV.</summary>
            public static readonly ElectricPotentialUnit[] PreferredVoltageUnits =
                { ElectricPotentialUnit.Millivolt, ElectricPotentialUnit.Volt, ElectricPotentialUnit.Kilovolt };

            /// <summary>Preferred resistance units for electrical engineering: milliohm to megaohm.</summary>
            public static readonly ElectricResistanceUnit[] PreferredResistanceUnits =
                { ElectricResistanceUnit.Milliohm, ElectricResistanceUnit.Ohm, ElectricResistanceUnit.Kiloohm, ElectricResistanceUnit.Megaohm };

            /// <summary>Preferred power units for electrical engineering: mW to MW.</summary>
            public static readonly PowerUnit[] PreferredPowerUnits =
                { PowerUnit.Milliwatt, PowerUnit.Watt, PowerUnit.Kilowatt, PowerUnit.Megawatt };
        }

        /// <summary>
        /// Fluid/Thermal engineering preferred units.
        /// </summary>
        public static class FluidThermal
        {
            /// <summary>Preferred volume units for fluid and thermal engineering: mL, L, m³.</summary>
            public static readonly VolumeUnit[] PreferredVolumeUnits =
                { VolumeUnit.Milliliter, VolumeUnit.Liter, VolumeUnit.CubicMeter };

            /// <summary>Preferred flow rate units for fluid and thermal engineering: L/s, L/min, m³/s.</summary>
            public static readonly VolumetricFlowRateUnit[] PreferredFlowRateUnits =
                { VolumetricFlowRateUnit.LiterPerSecond, VolumetricFlowRateUnit.LiterPerMinute, VolumetricFlowRateUnit.CubicMeterPerSecond };

            /// <summary>Preferred temperature units for fluid and thermal engineering: Celsius, Kelvin.</summary>
            public static readonly TemperatureUnit[] PreferredTemperatureUnits =
                { TemperatureUnit.Celsius, TemperatureUnit.Kelvin };
        }
    }

    /// <summary>
    /// Convert a collection of mixed quantities to consistent engineering units.
    /// </summary>
    public static T ConvertToEngineering<T, TUnit, TNumber>(T quantity)
        where T : IQuantity<T, TUnit, TNumber>
        where TUnit : Enum
        where TNumber : INumber<TNumber>
    {
        return quantity switch
        {
            Length<TNumber> length => (T)(object)length.ToUnit(LengthUnit.Meter),
            Mass<TNumber> mass => (T)(object)mass.ToUnit(MassUnit.Kilogram),
            Duration<TNumber> time => (T)(object)time.ToUnit(DurationUnit.Second),
            Force<TNumber> force => (T)(object)force.ToUnit(ForceUnit.Newton),
            Energy<TNumber> energy => (T)(object)energy.ToUnit(EnergyUnit.Joule),
            Power<TNumber> power => (T)(object)power.ToUnit(PowerUnit.Watt),
            Pressure<TNumber> pressure => (T)(object)pressure.ToUnit(PressureUnit.Pascal),
            ElectricCurrent<TNumber> current => (T)(object)current.ToUnit(ElectricCurrentUnit.Ampere),
            ElectricPotential<TNumber> voltage => (T)(object)voltage.ToUnit(ElectricPotentialUnit.Volt),
            _ => quantity.ToUnit(quantity.BaseUnit)
        };
    }

    /// <summary>
    /// Find the best display unit for a quantity based on its magnitude.
    /// </summary>
    public static T ToBestDisplayUnit<T, TUnit, TNumber>(T quantity)
        where T : IQuantity<T, TUnit, TNumber>
        where TUnit : Enum
        where TNumber : INumber<TNumber>
    {
        return quantity switch
        {
            Length<TNumber> length => (T)(object)ToBestLengthUnit(length),
            Mass<TNumber> mass => (T)(object)ToBestMassUnit(mass),
            ElectricCurrent<TNumber> current => (T)(object)ToBestCurrentUnit(current),
            ElectricPotential<TNumber> voltage => (T)(object)ToBestVoltageUnit(voltage),
            Power<TNumber> power => (T)(object)ToBestPowerUnit(power),
            _ => quantity
        };
    }

    private static Length<TNumber> ToBestLengthUnit<TNumber>(Length<TNumber> length)
        where TNumber : INumber<TNumber>
    {
        var meters = Math.Abs(Convert.ToDouble(length.Meters));

        return meters switch
        {
            < 0.001 => length.ToUnit(LengthUnit.Millimeter),
            < 1.0 => length.ToUnit(LengthUnit.Centimeter),
            < 1000.0 => length.ToUnit(LengthUnit.Meter),
            _ => length.ToUnit(LengthUnit.Kilometer)
        };
    }

    private static Mass<TNumber> ToBestMassUnit<TNumber>(Mass<TNumber> mass)
        where TNumber : INumber<TNumber>
    {
        var kilograms = Math.Abs(Convert.ToDouble(mass.Kilograms));

        return kilograms switch
        {
            < 0.001 => mass.ToUnit(MassUnit.Gram),
            < 1000.0 => mass.ToUnit(MassUnit.Kilogram),
            _ => mass.ToUnit(MassUnit.Tonne)
        };
    }

    private static ElectricCurrent<TNumber> ToBestCurrentUnit<TNumber>(ElectricCurrent<TNumber> current)
        where TNumber : INumber<TNumber>
    {
        var amperes = Math.Abs(Convert.ToDouble(current.Amperes));

        return amperes switch
        {
            < 0.001 => current.ToUnit(ElectricCurrentUnit.Microampere),
            < 1.0 => current.ToUnit(ElectricCurrentUnit.Milliampere),
            < 1000.0 => current.ToUnit(ElectricCurrentUnit.Ampere),
            _ => current.ToUnit(ElectricCurrentUnit.Kiloampere)
        };
    }

    private static ElectricPotential<TNumber> ToBestVoltageUnit<TNumber>(ElectricPotential<TNumber> voltage)
        where TNumber : INumber<TNumber>
    {
        var volts = Math.Abs(Convert.ToDouble(voltage.Volts));

        return volts switch
        {
            < 1.0 => voltage.ToUnit(ElectricPotentialUnit.Millivolt),
            < 1000.0 => voltage.ToUnit(ElectricPotentialUnit.Volt),
            _ => voltage.ToUnit(ElectricPotentialUnit.Kilovolt)
        };
    }

    private static Power<TNumber> ToBestPowerUnit<TNumber>(Power<TNumber> power)
        where TNumber : INumber<TNumber>
    {
        var watts = Math.Abs(Convert.ToDouble(power.Watts));

        return watts switch
        {
            < 1.0 => power.ToUnit(PowerUnit.Milliwatt),
            < 1000.0 => power.ToUnit(PowerUnit.Watt),
            < 1000000.0 => power.ToUnit(PowerUnit.Kilowatt),
            _ => power.ToUnit(PowerUnit.Megawatt)
        };
    }
}
