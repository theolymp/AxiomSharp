using System.Numerics;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Units.Quantities;

/// <summary>The remaining prefixed units: <c>5.Nanocoulombs()</c>, <c>20.Milliwatts()</c>, <c>3.Over(2).PerSecond()</c>.</summary>
public static class PrefixShortForms
{
    extension(int v)
    {
        /// <summary>Electric charge in millicoulombs.</summary>
        public ElectricCharge<double> Millicoulombs() => new(v, ElectricChargeUnit.Millicoulomb);
        /// <summary>Electric charge in microcoulombs.</summary>
        public ElectricCharge<double> Microcoulombs() => new(v, ElectricChargeUnit.Microcoulomb);
        /// <summary>Electric charge in nanocoulombs.</summary>
        public ElectricCharge<double> Nanocoulombs() => new(v, ElectricChargeUnit.Nanocoulomb);
        /// <summary>Electric current in kiloamperes.</summary>
        public ElectricCurrent<double> Kiloamperes() => new(v, ElectricCurrentUnit.Kiloampere);
        /// <summary>Electric current in nanoamperes.</summary>
        public ElectricCurrent<double> Nanoamperes() => new(v, ElectricCurrentUnit.Nanoampere);
        /// <summary>Electric current in picoamperes.</summary>
        public ElectricCurrent<double> Picoamperes() => new(v, ElectricCurrentUnit.Picoampere);
        /// <summary>Voltage in microvolts.</summary>
        public ElectricPotential<double> Microvolts() => new(v, ElectricPotentialUnit.Microvolt);
        /// <summary>Voltage in megavolts.</summary>
        public ElectricPotential<double> Megavolts() => new(v, ElectricPotentialUnit.Megavolt);
        /// <summary>Voltage in gigavolts.</summary>
        public ElectricPotential<double> Gigavolts() => new(v, ElectricPotentialUnit.Gigavolt);
        /// <summary>Resistance in microohms.</summary>
        public ElectricResistance<double> Microohms() => new(v, ElectricResistanceUnit.Microohm);
        /// <summary>Resistance in milliohms.</summary>
        public ElectricResistance<double> Milliohms() => new(v, ElectricResistanceUnit.Milliohm);
        /// <summary>Resistance in gigaohms.</summary>
        public ElectricResistance<double> Gigaohms() => new(v, ElectricResistanceUnit.Gigaohm);
        /// <summary>Capacitance in millifarads.</summary>
        public Capacitance<double> Millifarads() => new(v, CapacitanceUnit.Millifarad);
        /// <summary>Power in microwatts.</summary>
        public Power<double> Microwatts() => new(v, PowerUnit.Microwatt);
        /// <summary>Power in milliwatts.</summary>
        public Power<double> Milliwatts() => new(v, PowerUnit.Milliwatt);
        /// <summary>Power in megawatts.</summary>
        public Power<double> Megawatts() => new(v, PowerUnit.Megawatt);
        /// <summary>Power in gigawatts.</summary>
        public Power<double> Gigawatts() => new(v, PowerUnit.Gigawatt);
        /// <summary>Energy in megajoules.</summary>
        public Energy<double> Megajoules() => new(v, EnergyUnit.Megajoule);
        /// <summary>Energy in watt-hours.</summary>
        public Energy<double> WattHours() => new(v, EnergyUnit.WattHour);
        /// <summary>Pressure in megapascals.</summary>
        public Pressure<double> Megapascals() => new(v, PressureUnit.Megapascal);
        /// <summary>Pressure in millibars.</summary>
        public Pressure<double> Millibars() => new(v, PressureUnit.Millibar);
        /// <summary>Frequency in millihertz.</summary>
        public Frequency<double> Millihertz() => new(v, FrequencyUnit.Millihertz);
        /// <summary>A frequency in events per second (a rate, the same dimension as hertz).</summary>
        public Frequency<double> PerSecond() => new(v, FrequencyUnit.Hertz);
        /// <summary>Mass in milligrams.</summary>
        public Mass<double> Milligrams() => new(v, MassUnit.Milligram);
        /// <summary>Area in square kilometers.</summary>
        public Area<double> SquareKilometers() => new(v, AreaUnit.SquareKilometer);
        /// <summary>Area in square millimeters.</summary>
        public Area<double> SquareMillimeters() => new(v, AreaUnit.SquareMillimeter);
        /// <summary>Volume in cubic millimeters.</summary>
        public Volume<double> CubicMillimeters() => new(v, VolumeUnit.CubicMillimeter);
        /// <summary>Angle in milliradians.</summary>
        public Angle<double> Milliradians() => new(v, AngleUnit.Milliradian);
    }

    extension(long v)
    {
        /// <summary>Electric charge in millicoulombs.</summary>
        public ElectricCharge<double> Millicoulombs() => new((double)v, ElectricChargeUnit.Millicoulomb);
        /// <summary>Electric charge in microcoulombs.</summary>
        public ElectricCharge<double> Microcoulombs() => new((double)v, ElectricChargeUnit.Microcoulomb);
        /// <summary>Electric charge in nanocoulombs.</summary>
        public ElectricCharge<double> Nanocoulombs() => new((double)v, ElectricChargeUnit.Nanocoulomb);
        /// <summary>Electric current in kiloamperes.</summary>
        public ElectricCurrent<double> Kiloamperes() => new((double)v, ElectricCurrentUnit.Kiloampere);
        /// <summary>Electric current in nanoamperes.</summary>
        public ElectricCurrent<double> Nanoamperes() => new((double)v, ElectricCurrentUnit.Nanoampere);
        /// <summary>Electric current in picoamperes.</summary>
        public ElectricCurrent<double> Picoamperes() => new((double)v, ElectricCurrentUnit.Picoampere);
        /// <summary>Voltage in microvolts.</summary>
        public ElectricPotential<double> Microvolts() => new((double)v, ElectricPotentialUnit.Microvolt);
        /// <summary>Voltage in megavolts.</summary>
        public ElectricPotential<double> Megavolts() => new((double)v, ElectricPotentialUnit.Megavolt);
        /// <summary>Voltage in gigavolts.</summary>
        public ElectricPotential<double> Gigavolts() => new((double)v, ElectricPotentialUnit.Gigavolt);
        /// <summary>Resistance in microohms.</summary>
        public ElectricResistance<double> Microohms() => new((double)v, ElectricResistanceUnit.Microohm);
        /// <summary>Resistance in milliohms.</summary>
        public ElectricResistance<double> Milliohms() => new((double)v, ElectricResistanceUnit.Milliohm);
        /// <summary>Resistance in gigaohms.</summary>
        public ElectricResistance<double> Gigaohms() => new((double)v, ElectricResistanceUnit.Gigaohm);
        /// <summary>Capacitance in millifarads.</summary>
        public Capacitance<double> Millifarads() => new((double)v, CapacitanceUnit.Millifarad);
        /// <summary>Power in microwatts.</summary>
        public Power<double> Microwatts() => new((double)v, PowerUnit.Microwatt);
        /// <summary>Power in milliwatts.</summary>
        public Power<double> Milliwatts() => new((double)v, PowerUnit.Milliwatt);
        /// <summary>Power in megawatts.</summary>
        public Power<double> Megawatts() => new((double)v, PowerUnit.Megawatt);
        /// <summary>Power in gigawatts.</summary>
        public Power<double> Gigawatts() => new((double)v, PowerUnit.Gigawatt);
        /// <summary>Energy in megajoules.</summary>
        public Energy<double> Megajoules() => new((double)v, EnergyUnit.Megajoule);
        /// <summary>Energy in watt-hours.</summary>
        public Energy<double> WattHours() => new((double)v, EnergyUnit.WattHour);
        /// <summary>Pressure in megapascals.</summary>
        public Pressure<double> Megapascals() => new((double)v, PressureUnit.Megapascal);
        /// <summary>Pressure in millibars.</summary>
        public Pressure<double> Millibars() => new((double)v, PressureUnit.Millibar);
        /// <summary>Frequency in millihertz.</summary>
        public Frequency<double> Millihertz() => new((double)v, FrequencyUnit.Millihertz);
        /// <summary>A frequency in events per second (a rate, the same dimension as hertz).</summary>
        public Frequency<double> PerSecond() => new((double)v, FrequencyUnit.Hertz);
        /// <summary>Mass in milligrams.</summary>
        public Mass<double> Milligrams() => new((double)v, MassUnit.Milligram);
        /// <summary>Area in square kilometers.</summary>
        public Area<double> SquareKilometers() => new((double)v, AreaUnit.SquareKilometer);
        /// <summary>Area in square millimeters.</summary>
        public Area<double> SquareMillimeters() => new((double)v, AreaUnit.SquareMillimeter);
        /// <summary>Volume in cubic millimeters.</summary>
        public Volume<double> CubicMillimeters() => new((double)v, VolumeUnit.CubicMillimeter);
        /// <summary>Angle in milliradians.</summary>
        public Angle<double> Milliradians() => new((double)v, AngleUnit.Milliradian);
    }

    extension(double v)
    {
        /// <summary>Electric charge in millicoulombs.</summary>
        public ElectricCharge<double> Millicoulombs() => new(v, ElectricChargeUnit.Millicoulomb);
        /// <summary>Electric charge in microcoulombs.</summary>
        public ElectricCharge<double> Microcoulombs() => new(v, ElectricChargeUnit.Microcoulomb);
        /// <summary>Electric charge in nanocoulombs.</summary>
        public ElectricCharge<double> Nanocoulombs() => new(v, ElectricChargeUnit.Nanocoulomb);
        /// <summary>Electric current in kiloamperes.</summary>
        public ElectricCurrent<double> Kiloamperes() => new(v, ElectricCurrentUnit.Kiloampere);
        /// <summary>Electric current in nanoamperes.</summary>
        public ElectricCurrent<double> Nanoamperes() => new(v, ElectricCurrentUnit.Nanoampere);
        /// <summary>Electric current in picoamperes.</summary>
        public ElectricCurrent<double> Picoamperes() => new(v, ElectricCurrentUnit.Picoampere);
        /// <summary>Voltage in microvolts.</summary>
        public ElectricPotential<double> Microvolts() => new(v, ElectricPotentialUnit.Microvolt);
        /// <summary>Voltage in megavolts.</summary>
        public ElectricPotential<double> Megavolts() => new(v, ElectricPotentialUnit.Megavolt);
        /// <summary>Voltage in gigavolts.</summary>
        public ElectricPotential<double> Gigavolts() => new(v, ElectricPotentialUnit.Gigavolt);
        /// <summary>Resistance in microohms.</summary>
        public ElectricResistance<double> Microohms() => new(v, ElectricResistanceUnit.Microohm);
        /// <summary>Resistance in milliohms.</summary>
        public ElectricResistance<double> Milliohms() => new(v, ElectricResistanceUnit.Milliohm);
        /// <summary>Resistance in gigaohms.</summary>
        public ElectricResistance<double> Gigaohms() => new(v, ElectricResistanceUnit.Gigaohm);
        /// <summary>Capacitance in millifarads.</summary>
        public Capacitance<double> Millifarads() => new(v, CapacitanceUnit.Millifarad);
        /// <summary>Power in microwatts.</summary>
        public Power<double> Microwatts() => new(v, PowerUnit.Microwatt);
        /// <summary>Power in milliwatts.</summary>
        public Power<double> Milliwatts() => new(v, PowerUnit.Milliwatt);
        /// <summary>Power in megawatts.</summary>
        public Power<double> Megawatts() => new(v, PowerUnit.Megawatt);
        /// <summary>Power in gigawatts.</summary>
        public Power<double> Gigawatts() => new(v, PowerUnit.Gigawatt);
        /// <summary>Energy in megajoules.</summary>
        public Energy<double> Megajoules() => new(v, EnergyUnit.Megajoule);
        /// <summary>Energy in watt-hours.</summary>
        public Energy<double> WattHours() => new(v, EnergyUnit.WattHour);
        /// <summary>Pressure in megapascals.</summary>
        public Pressure<double> Megapascals() => new(v, PressureUnit.Megapascal);
        /// <summary>Pressure in millibars.</summary>
        public Pressure<double> Millibars() => new(v, PressureUnit.Millibar);
        /// <summary>Frequency in millihertz.</summary>
        public Frequency<double> Millihertz() => new(v, FrequencyUnit.Millihertz);
        /// <summary>A frequency in events per second (a rate, the same dimension as hertz).</summary>
        public Frequency<double> PerSecond() => new(v, FrequencyUnit.Hertz);
        /// <summary>Mass in milligrams.</summary>
        public Mass<double> Milligrams() => new(v, MassUnit.Milligram);
        /// <summary>Area in square kilometers.</summary>
        public Area<double> SquareKilometers() => new(v, AreaUnit.SquareKilometer);
        /// <summary>Area in square millimeters.</summary>
        public Area<double> SquareMillimeters() => new(v, AreaUnit.SquareMillimeter);
        /// <summary>Volume in cubic millimeters.</summary>
        public Volume<double> CubicMillimeters() => new(v, VolumeUnit.CubicMillimeter);
        /// <summary>Angle in milliradians.</summary>
        public Angle<double> Milliradians() => new(v, AngleUnit.Milliradian);
    }

    extension(decimal v)
    {
        /// <summary>Electric charge in millicoulombs.</summary>
        public ElectricCharge<decimal> Millicoulombs() => new(v, ElectricChargeUnit.Millicoulomb);
        /// <summary>Electric charge in microcoulombs.</summary>
        public ElectricCharge<decimal> Microcoulombs() => new(v, ElectricChargeUnit.Microcoulomb);
        /// <summary>Electric charge in nanocoulombs.</summary>
        public ElectricCharge<decimal> Nanocoulombs() => new(v, ElectricChargeUnit.Nanocoulomb);
        /// <summary>Electric current in kiloamperes.</summary>
        public ElectricCurrent<decimal> Kiloamperes() => new(v, ElectricCurrentUnit.Kiloampere);
        /// <summary>Electric current in nanoamperes.</summary>
        public ElectricCurrent<decimal> Nanoamperes() => new(v, ElectricCurrentUnit.Nanoampere);
        /// <summary>Electric current in picoamperes.</summary>
        public ElectricCurrent<decimal> Picoamperes() => new(v, ElectricCurrentUnit.Picoampere);
        /// <summary>Voltage in microvolts.</summary>
        public ElectricPotential<decimal> Microvolts() => new(v, ElectricPotentialUnit.Microvolt);
        /// <summary>Voltage in megavolts.</summary>
        public ElectricPotential<decimal> Megavolts() => new(v, ElectricPotentialUnit.Megavolt);
        /// <summary>Voltage in gigavolts.</summary>
        public ElectricPotential<decimal> Gigavolts() => new(v, ElectricPotentialUnit.Gigavolt);
        /// <summary>Resistance in microohms.</summary>
        public ElectricResistance<decimal> Microohms() => new(v, ElectricResistanceUnit.Microohm);
        /// <summary>Resistance in milliohms.</summary>
        public ElectricResistance<decimal> Milliohms() => new(v, ElectricResistanceUnit.Milliohm);
        /// <summary>Resistance in gigaohms.</summary>
        public ElectricResistance<decimal> Gigaohms() => new(v, ElectricResistanceUnit.Gigaohm);
        /// <summary>Capacitance in millifarads.</summary>
        public Capacitance<decimal> Millifarads() => new(v, CapacitanceUnit.Millifarad);
        /// <summary>Power in microwatts.</summary>
        public Power<decimal> Microwatts() => new(v, PowerUnit.Microwatt);
        /// <summary>Power in milliwatts.</summary>
        public Power<decimal> Milliwatts() => new(v, PowerUnit.Milliwatt);
        /// <summary>Power in megawatts.</summary>
        public Power<decimal> Megawatts() => new(v, PowerUnit.Megawatt);
        /// <summary>Power in gigawatts.</summary>
        public Power<decimal> Gigawatts() => new(v, PowerUnit.Gigawatt);
        /// <summary>Energy in megajoules.</summary>
        public Energy<decimal> Megajoules() => new(v, EnergyUnit.Megajoule);
        /// <summary>Energy in watt-hours.</summary>
        public Energy<decimal> WattHours() => new(v, EnergyUnit.WattHour);
        /// <summary>Pressure in megapascals.</summary>
        public Pressure<decimal> Megapascals() => new(v, PressureUnit.Megapascal);
        /// <summary>Pressure in millibars.</summary>
        public Pressure<decimal> Millibars() => new(v, PressureUnit.Millibar);
        /// <summary>Frequency in millihertz.</summary>
        public Frequency<decimal> Millihertz() => new(v, FrequencyUnit.Millihertz);
        /// <summary>A frequency in events per second (a rate, the same dimension as hertz).</summary>
        public Frequency<decimal> PerSecond() => new(v, FrequencyUnit.Hertz);
        /// <summary>Mass in milligrams.</summary>
        public Mass<decimal> Milligrams() => new(v, MassUnit.Milligram);
        /// <summary>Area in square kilometers.</summary>
        public Area<decimal> SquareKilometers() => new(v, AreaUnit.SquareKilometer);
        /// <summary>Area in square millimeters.</summary>
        public Area<decimal> SquareMillimeters() => new(v, AreaUnit.SquareMillimeter);
        /// <summary>Volume in cubic millimeters.</summary>
        public Volume<decimal> CubicMillimeters() => new(v, VolumeUnit.CubicMillimeter);
        /// <summary>Angle in milliradians.</summary>
        public Angle<decimal> Milliradians() => new(v, AngleUnit.Milliradian);
    }

    extension(Rational v)
    {
        /// <summary>Electric charge in millicoulombs.</summary>
        public ElectricCharge<Rational> Millicoulombs() => new(v, ElectricChargeUnit.Millicoulomb);
        /// <summary>Electric charge in microcoulombs.</summary>
        public ElectricCharge<Rational> Microcoulombs() => new(v, ElectricChargeUnit.Microcoulomb);
        /// <summary>Electric charge in nanocoulombs.</summary>
        public ElectricCharge<Rational> Nanocoulombs() => new(v, ElectricChargeUnit.Nanocoulomb);
        /// <summary>Electric current in kiloamperes.</summary>
        public ElectricCurrent<Rational> Kiloamperes() => new(v, ElectricCurrentUnit.Kiloampere);
        /// <summary>Electric current in nanoamperes.</summary>
        public ElectricCurrent<Rational> Nanoamperes() => new(v, ElectricCurrentUnit.Nanoampere);
        /// <summary>Electric current in picoamperes.</summary>
        public ElectricCurrent<Rational> Picoamperes() => new(v, ElectricCurrentUnit.Picoampere);
        /// <summary>Voltage in microvolts.</summary>
        public ElectricPotential<Rational> Microvolts() => new(v, ElectricPotentialUnit.Microvolt);
        /// <summary>Voltage in megavolts.</summary>
        public ElectricPotential<Rational> Megavolts() => new(v, ElectricPotentialUnit.Megavolt);
        /// <summary>Voltage in gigavolts.</summary>
        public ElectricPotential<Rational> Gigavolts() => new(v, ElectricPotentialUnit.Gigavolt);
        /// <summary>Resistance in microohms.</summary>
        public ElectricResistance<Rational> Microohms() => new(v, ElectricResistanceUnit.Microohm);
        /// <summary>Resistance in milliohms.</summary>
        public ElectricResistance<Rational> Milliohms() => new(v, ElectricResistanceUnit.Milliohm);
        /// <summary>Resistance in gigaohms.</summary>
        public ElectricResistance<Rational> Gigaohms() => new(v, ElectricResistanceUnit.Gigaohm);
        /// <summary>Capacitance in millifarads.</summary>
        public Capacitance<Rational> Millifarads() => new(v, CapacitanceUnit.Millifarad);
        /// <summary>Power in microwatts.</summary>
        public Power<Rational> Microwatts() => new(v, PowerUnit.Microwatt);
        /// <summary>Power in milliwatts.</summary>
        public Power<Rational> Milliwatts() => new(v, PowerUnit.Milliwatt);
        /// <summary>Power in megawatts.</summary>
        public Power<Rational> Megawatts() => new(v, PowerUnit.Megawatt);
        /// <summary>Power in gigawatts.</summary>
        public Power<Rational> Gigawatts() => new(v, PowerUnit.Gigawatt);
        /// <summary>Energy in megajoules.</summary>
        public Energy<Rational> Megajoules() => new(v, EnergyUnit.Megajoule);
        /// <summary>Energy in watt-hours.</summary>
        public Energy<Rational> WattHours() => new(v, EnergyUnit.WattHour);
        /// <summary>Pressure in megapascals.</summary>
        public Pressure<Rational> Megapascals() => new(v, PressureUnit.Megapascal);
        /// <summary>Pressure in millibars.</summary>
        public Pressure<Rational> Millibars() => new(v, PressureUnit.Millibar);
        /// <summary>Frequency in millihertz.</summary>
        public Frequency<Rational> Millihertz() => new(v, FrequencyUnit.Millihertz);
        /// <summary>A frequency in events per second (a rate, the same dimension as hertz).</summary>
        public Frequency<Rational> PerSecond() => new(v, FrequencyUnit.Hertz);
        /// <summary>Mass in milligrams.</summary>
        public Mass<Rational> Milligrams() => new(v, MassUnit.Milligram);
        /// <summary>Area in square kilometers.</summary>
        public Area<Rational> SquareKilometers() => new(v, AreaUnit.SquareKilometer);
        /// <summary>Area in square millimeters.</summary>
        public Area<Rational> SquareMillimeters() => new(v, AreaUnit.SquareMillimeter);
        /// <summary>Volume in cubic millimeters.</summary>
        public Volume<Rational> CubicMillimeters() => new(v, VolumeUnit.CubicMillimeter);
        /// <summary>Angle in milliradians.</summary>
        public Angle<Rational> Milliradians() => new(v, AngleUnit.Milliradian);
    }

    extension(BigInteger v)
    {
        /// <summary>Electric charge in millicoulombs.</summary>
        public ElectricCharge<Rational> Millicoulombs() => new(new Rational(v), ElectricChargeUnit.Millicoulomb);
        /// <summary>Electric charge in microcoulombs.</summary>
        public ElectricCharge<Rational> Microcoulombs() => new(new Rational(v), ElectricChargeUnit.Microcoulomb);
        /// <summary>Electric charge in nanocoulombs.</summary>
        public ElectricCharge<Rational> Nanocoulombs() => new(new Rational(v), ElectricChargeUnit.Nanocoulomb);
        /// <summary>Electric current in kiloamperes.</summary>
        public ElectricCurrent<Rational> Kiloamperes() => new(new Rational(v), ElectricCurrentUnit.Kiloampere);
        /// <summary>Electric current in nanoamperes.</summary>
        public ElectricCurrent<Rational> Nanoamperes() => new(new Rational(v), ElectricCurrentUnit.Nanoampere);
        /// <summary>Electric current in picoamperes.</summary>
        public ElectricCurrent<Rational> Picoamperes() => new(new Rational(v), ElectricCurrentUnit.Picoampere);
        /// <summary>Voltage in microvolts.</summary>
        public ElectricPotential<Rational> Microvolts() => new(new Rational(v), ElectricPotentialUnit.Microvolt);
        /// <summary>Voltage in megavolts.</summary>
        public ElectricPotential<Rational> Megavolts() => new(new Rational(v), ElectricPotentialUnit.Megavolt);
        /// <summary>Voltage in gigavolts.</summary>
        public ElectricPotential<Rational> Gigavolts() => new(new Rational(v), ElectricPotentialUnit.Gigavolt);
        /// <summary>Resistance in microohms.</summary>
        public ElectricResistance<Rational> Microohms() => new(new Rational(v), ElectricResistanceUnit.Microohm);
        /// <summary>Resistance in milliohms.</summary>
        public ElectricResistance<Rational> Milliohms() => new(new Rational(v), ElectricResistanceUnit.Milliohm);
        /// <summary>Resistance in gigaohms.</summary>
        public ElectricResistance<Rational> Gigaohms() => new(new Rational(v), ElectricResistanceUnit.Gigaohm);
        /// <summary>Capacitance in millifarads.</summary>
        public Capacitance<Rational> Millifarads() => new(new Rational(v), CapacitanceUnit.Millifarad);
        /// <summary>Power in microwatts.</summary>
        public Power<Rational> Microwatts() => new(new Rational(v), PowerUnit.Microwatt);
        /// <summary>Power in milliwatts.</summary>
        public Power<Rational> Milliwatts() => new(new Rational(v), PowerUnit.Milliwatt);
        /// <summary>Power in megawatts.</summary>
        public Power<Rational> Megawatts() => new(new Rational(v), PowerUnit.Megawatt);
        /// <summary>Power in gigawatts.</summary>
        public Power<Rational> Gigawatts() => new(new Rational(v), PowerUnit.Gigawatt);
        /// <summary>Energy in megajoules.</summary>
        public Energy<Rational> Megajoules() => new(new Rational(v), EnergyUnit.Megajoule);
        /// <summary>Energy in watt-hours.</summary>
        public Energy<Rational> WattHours() => new(new Rational(v), EnergyUnit.WattHour);
        /// <summary>Pressure in megapascals.</summary>
        public Pressure<Rational> Megapascals() => new(new Rational(v), PressureUnit.Megapascal);
        /// <summary>Pressure in millibars.</summary>
        public Pressure<Rational> Millibars() => new(new Rational(v), PressureUnit.Millibar);
        /// <summary>Frequency in millihertz.</summary>
        public Frequency<Rational> Millihertz() => new(new Rational(v), FrequencyUnit.Millihertz);
        /// <summary>A frequency in events per second (a rate, the same dimension as hertz).</summary>
        public Frequency<Rational> PerSecond() => new(new Rational(v), FrequencyUnit.Hertz);
        /// <summary>Mass in milligrams.</summary>
        public Mass<Rational> Milligrams() => new(new Rational(v), MassUnit.Milligram);
        /// <summary>Area in square kilometers.</summary>
        public Area<Rational> SquareKilometers() => new(new Rational(v), AreaUnit.SquareKilometer);
        /// <summary>Area in square millimeters.</summary>
        public Area<Rational> SquareMillimeters() => new(new Rational(v), AreaUnit.SquareMillimeter);
        /// <summary>Volume in cubic millimeters.</summary>
        public Volume<Rational> CubicMillimeters() => new(new Rational(v), VolumeUnit.CubicMillimeter);
        /// <summary>Angle in milliradians.</summary>
        public Angle<Rational> Milliradians() => new(new Rational(v), AngleUnit.Milliradian);
    }
}
