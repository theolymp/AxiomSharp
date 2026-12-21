using System;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Units.Core;
using AxiomSharp.Units.Quantities;
using Xunit;

namespace AxiomSharp.Units.Tests;

public class QuantityOperatorTests
{
    [Fact]
    public void LengthDividedByDuration_CreatesSpeed()
    {
        // Arrange - Length / Duration = Speed
        var distance = new Length<double>(5, LengthUnit.Centimeter);
        var time = new Duration<double>(1, DurationUnit.Second);

        // Act - This is what the user wanted: "5 cm / s"
        var speed = distance / time;

        // Assert
        Assert.Equal(0.05, speed.MetersPerSecond, 6); // 5cm = 0.05m
        Assert.Equal(5, speed.CentimetersPerSecond, 6);
        Assert.Equal("0.05 m/s", speed.ToString());
    }

    [Fact]
    public void SpeedMultipliedByTime_CreatesLength()
    {
        // Arrange - Reverse operation: Speed × Time = Distance
        var speed = Speed<double>.FromMetersPerSecond(2.5);
        var time = Duration<double>.FromSeconds(4);

        // Act
        var distance = speed * time;

        // Assert
        Assert.Equal(10, distance.Meters, 6);
        Assert.Equal(1000, distance.Centimeters, 6);
    }

    [Fact]
    public void MassTimesAcceleration_CreatesForce()
    {
        // Arrange - Newton's second law: F = ma
        var mass = Mass<double>.FromKilograms(10);
        var acceleration = Acceleration<double>.FromMetersPerSecondSquared(9.81);

        // Act
        var force = mass * acceleration;

        // Assert
        Assert.Equal(98.1, force.Newtons, 2);
    }

    [Fact]
    public void ForceTimesDistance_CreatesEnergy()
    {
        // Arrange - Work = Force × Distance
        var force = Force<double>.FromNewtons(50);
        var distance = Length<double>.FromMeters(10);

        // Act
        var energy = force * distance;

        // Assert
        Assert.Equal(500, energy.Joules, 6);
    }

    [Fact]
    public void LengthSquared_CreatesArea()
    {
        // Arrange
        var length = Length<double>.FromMeters(5);

        // Act
        var area = length * length;

        // Assert
        Assert.Equal(25, area.SquareMeters, 6);
    }

    [Fact]
    public void SpeedDividedByTime_CreatesAcceleration()
    {
        // Arrange
        var speed = Speed<double>.FromMetersPerSecond(20);
        var time = Duration<double>.FromSeconds(4);

        // Act
        var acceleration = speed / time;

        // Assert
        Assert.Equal(5, acceleration.MetersPerSecondSquared, 6);
    }

    [Fact]
    public void WithRational_ExactArithmetic()
    {
        // Arrange - Using AxiomSharp's Rational with exact arithmetic  
        var distance = new Length<Rational>(new Rational(1, 4), LengthUnit.Meter); // 1/4 meter = 25 cm
        var time = new Duration<Rational>(new Rational(1, 2), DurationUnit.Second); // 1/2 second

        // Act - Exact division: (1/4 m) / (1/2 s) = (1/4) / (1/2) = 1/2 m/s
        var speed = distance / time;

        // Assert - Exact rational result
        Assert.Equal(new Rational(1, 2), speed.As(SpeedUnit.MeterPerSecond));
        Assert.Equal(new Rational(50, 1), speed.As(SpeedUnit.CentimeterPerSecond)); // 50 cm/s
        Assert.Equal("1/2 m/s", speed.ToString());
    }

    [Fact]
    public void PhysicsChain_ComplexCalculation()
    {
        // Demonstrate complex physics calculation with quantity operators
        // Calculate kinetic energy: KE = (1/2) × m × v²

        // Given
        var mass = Mass<double>.FromKilograms(2);
        var distance = Length<double>.FromMeters(100);
        var time = Duration<double>.FromSeconds(10);

        // Calculate speed from distance and time
        var speed = distance / time; // 10 m/s

        // Calculate kinetic energy (simplified as we don't have v² operator yet)
        var speedSquared = speed.MetersPerSecond * speed.MetersPerSecond; // 100 m²/s²
        var kineticEnergyValue = 0.5 * mass.Kilograms * speedSquared; // 100 J
        var kineticEnergy = Energy<double>.FromJoules(kineticEnergyValue);

        Assert.Equal(10, speed.MetersPerSecond, 6);
        Assert.Equal(100, kineticEnergy.Joules, 6);
    }

    [Fact]
    public void InverseOperations_RoundTrip()
    {
        // Test that operations are reversible
        var originalLength = Length<double>.FromMeters(50);
        var originalTime = Duration<double>.FromSeconds(5);

        // Forward: Length / Time = Speed
        var speed = originalLength / originalTime;

        // Backward: Speed * Time = Length  
        var reconstructedLength = speed * originalTime;

        // Backward: Length / Speed = Time
        var reconstructedTime = originalLength / speed;

        Assert.Equal(originalLength.Meters, reconstructedLength.Meters, 10);
        Assert.Equal(originalTime.Seconds, reconstructedTime.Seconds, 10);
    }

    [Fact]
    public void TemperatureConversions_WorkCorrectly()
    {
        // Test temperature with offset conversions
        var freezingCelsius = Temperature<double>.FromCelsius(0);
        var freezingFahrenheit = freezingCelsius.ToUnit(TemperatureUnit.Fahrenheit);
        var freezingKelvin = freezingCelsius.ToUnit(TemperatureUnit.Kelvin);

        Assert.Equal(32, freezingFahrenheit.Fahrenheit, 6);
        Assert.Equal(273.15, freezingKelvin.Kelvin, 6);
    }

    [Fact]
    public void DifferentNumericTypes_AllWork()
    {
        // Test with different numeric types

        // Double (floating point)
        var lengthDouble = new Length<double>(5.5, LengthUnit.Meter);
        var timeDouble = new Duration<double>(2.0, DurationUnit.Second);
        var speedDouble = lengthDouble / timeDouble;
        Assert.Equal(2.75, speedDouble.MetersPerSecond, 6);

        // Decimal (exact decimal arithmetic) 
        var lengthDecimal = new Length<decimal>(5.5m, LengthUnit.Meter);
        var timeDecimal = new Duration<decimal>(2.0m, DurationUnit.Second);
        var speedDecimal = lengthDecimal / timeDecimal;
        Assert.Equal(2.75m, speedDecimal.MetersPerSecond);

        // Float (single precision)
        var lengthFloat = new Length<float>(5.5f, LengthUnit.Meter);
        var timeFloat = new Duration<float>(2.0f, DurationUnit.Second);
        var speedFloat = lengthFloat / timeFloat;
        Assert.Equal(2.75f, speedFloat.MetersPerSecond, 6);
    }

    [Fact]
    public void RationalArithmetic_ComplexPhysics()
    {
        // Test complex physics with exact rational arithmetic
        // Calculate work done: W = F × d where F = ma

        var mass = new Mass<Rational>(new Rational(3, 2), MassUnit.Kilogram); // 1.5 kg
        var acceleration = new Acceleration<Rational>(new Rational(4, 1), AccelerationUnit.MeterPerSecondSquared); // 4 m/s²
        var distance = new Length<Rational>(new Rational(5, 2), LengthUnit.Meter); // 2.5 m

        // F = ma = (3/2) × 4 = 6 N
        var force = mass * acceleration;
        Assert.Equal(new Rational(6, 1), force.As(ForceUnit.Newton));

        // W = F × d = 6 × (5/2) = 15 J
        var work = force * distance;
        Assert.Equal(new Rational(15, 1), work.As(EnergyUnit.Joule));
    }

    [Fact]
    public void RationalConversions_MaintainPrecision()
    {
        // Test that rational numbers maintain exact precision during unit conversions
        var length = new Length<Rational>(new Rational(1, 3), LengthUnit.Meter); // 1/3 meter

        // Convert to centimeters: 1/3 m = 100/3 cm = 33.333... cm (exactly)
        var centimeters = length.As(LengthUnit.Centimeter);
        Assert.Equal(new Rational(100, 3), centimeters);
        Assert.Equal("100/3", centimeters.ToString());

        // Convert back to meters - should be exact
        var metersBack = new Length<Rational>(centimeters, LengthUnit.Centimeter).As(LengthUnit.Meter);
        Assert.Equal(new Rational(1, 3), metersBack);
    }

    [Fact]
    public void RationalSpeed_ExactCalculation()
    {
        // Demonstrate the original user request with exact rational arithmetic
        // "5 cm / s" with exact precision

        var distance = new Length<Rational>(new Rational(5), LengthUnit.Centimeter); // 5 cm
        var time = new Duration<Rational>(new Rational(1), DurationUnit.Second); // 1 s

        // Speed = 5 cm/s = 0.05 m/s = 5/100 m/s = 1/20 m/s (exact)
        var speed = distance / time;

        Assert.Equal(new Rational(5, 1), speed.As(SpeedUnit.CentimeterPerSecond)); // 5 cm/s
        Assert.Equal(new Rational(1, 20), speed.As(SpeedUnit.MeterPerSecond)); // 1/20 m/s
        // Note: ToString shows the base unit (m/s) as this speed was created through Length/Duration operation
        Assert.Equal("1/20 m/s", speed.ToString());

        // Now calculate distance traveled in 3/4 second at this speed
        var newTime = new Duration<Rational>(new Rational(3, 4), DurationUnit.Second); // 3/4 s
        var newDistance = speed * newTime; // (1/20 m/s) × (3/4 s) = 3/80 m = 3.75 cm

        Assert.Equal(new Rational(15, 4), newDistance.As(LengthUnit.Centimeter)); // 15/4 cm
        Assert.Equal(new Rational(3, 80), newDistance.As(LengthUnit.Meter)); // 3/80 m
        // newDistance is created in meters (base unit) since speed was in m/s
        Assert.Equal("3/80 m", newDistance.ToString());
    }

    [Fact]
    public void ElectricalPhysics_OhmsLaw()
    {
        // Test Ohm's law: V = I × R
        var current = ElectricCurrent<double>.FromAmperes(2.5);
        var resistance = ElectricResistance<double>.FromOhms(10);

        // V = I × R = 2.5 A × 10 Ω = 25 V
        var voltage = current * resistance;

        Assert.Equal(25, voltage.Volts, 6);

        // Reverse operations: I = V / R, R = V / I
        var currentFromVoltage = voltage / resistance;
        var resistanceFromVoltage = voltage / current;

        Assert.Equal(2.5, currentFromVoltage.Amperes, 6);
        Assert.Equal(10, resistanceFromVoltage.Ohms, 6);
    }

    [Fact]
    public void ElectricalPower_VoltageTimesCurrent()
    {
        // Test electrical power: P = V × I
        var voltage = ElectricPotential<double>.FromVolts(12);
        var current = ElectricCurrent<double>.FromAmperes(3);

        // P = V × I = 12 V × 3 A = 36 W
        var power = voltage * current;

        Assert.Equal(36, power.Watts, 6);

        // Reverse operations: I = P / V, V = P / I
        var currentFromPower = power / voltage;
        var voltageFromPower = power / current;

        Assert.Equal(3, currentFromPower.Amperes, 6);
        Assert.Equal(12, voltageFromPower.Volts, 6);
    }

    [Fact]
    public void ElectricCharge_CurrentTimesTime()
    {
        // Test charge calculation: Q = I × t
        var current = ElectricCurrent<double>.FromAmperes(1.5);
        var time = Duration<double>.FromSeconds(3600); // 1 hour

        // Q = I × t = 1.5 A × 3600 s = 5400 C = 1.5 Ah
        var charge = current * time;

        Assert.Equal(5400, charge.Coulombs, 6);
        Assert.Equal(1.5, charge.AmpereHours, 6);

        // Reverse operations: I = Q / t, t = Q / I
        var currentFromCharge = charge / time;
        var timeFromCharge = charge / current;

        Assert.Equal(1.5, currentFromCharge.Amperes, 6);
        Assert.Equal(3600, timeFromCharge.Seconds, 6);
    }

    [Fact]
    public void PowerAndEnergy_PowerTimesTime()
    {
        // Test energy calculation: E = P × t
        var power = Power<double>.FromKilowatts(2.5);
        var time = Duration<double>.FromHours(4);

        // E = P × t = 2.5 kW × 4 h = 10 kWh = 36 MJ
        var energy = power * time;

        Assert.Equal(36000000, energy.Joules, 2); // 10 kWh = 36 MJ
        Assert.Equal(10, energy.KilowattHours, 6);

        // Reverse operation: t = E / P
        var timeFromEnergy = energy / power;

        Assert.Equal(14400, timeFromEnergy.Seconds, 2); // 4 hours
    }

    [Fact]
    public void ComplexElectricalCircuit_RationalArithmetic()
    {
        // Complex electrical calculation with exact rational arithmetic
        // Circuit with 12V supply, 4Ω resistance, calculate power

        var voltage = new ElectricPotential<Rational>(new Rational(12), ElectricPotentialUnit.Volt);
        var resistance = new ElectricResistance<Rational>(new Rational(4), ElectricResistanceUnit.Ohm);

        // I = V / R = 12V / 4Ω = 3A (exact)
        var current = voltage / resistance;
        Assert.Equal(new Rational(3), current.As(ElectricCurrentUnit.Ampere));

        // P = V × I = 12V × 3A = 36W (exact)
        var power = voltage * current;
        Assert.Equal(new Rational(36), power.As(PowerUnit.Watt));

        // Also verify P = I²R = 3² × 4 = 9 × 4 = 36W
        var currentSquaredValue = current.Amperes * current.Amperes; // 9
        var powerAlternative = Power<Rational>.FromWatts(currentSquaredValue * resistance.Ohms);
        Assert.Equal(new Rational(36), powerAlternative.As(PowerUnit.Watt));

        // Calculate energy consumed in 1/3 hour
        var time = new Duration<Rational>(new Rational(1, 3), DurationUnit.Hour);
        var energy = power * time;

        // E = 36W × (1/3)h = 12 Wh = 43200 J (exact)
        Assert.Equal(new Rational(12), energy.As(EnergyUnit.WattHour));
        Assert.Equal(new Rational(43200), energy.As(EnergyUnit.Joule));
    }

    [Fact]
    public void PressureAndVolume_ThermodynamicsBasics()
    {
        // Test basic pressure and volume relationships
        var pressure = Pressure<double>.FromAtmospheres(1); // 1 atm
        var volume = Volume<double>.FromLiters(22.4); // 22.4 L (molar volume at STP)

        // Verify pressure conversion
        Assert.Equal(101325, pressure.Pascals, 1); // 1 atm = 101,325 Pa
        Assert.Equal(1.01325, pressure.Bars, 5); // 1 atm = 1.01325 bar

        // Verify volume conversion  
        Assert.Equal(0.0224, volume.CubicMeters, 6); // 22.4 L = 0.0224 m³
        Assert.Equal(22400, volume.CubicCentimeters, 1); // 22.4 L = 22,400 cm³
    }

    [Fact]
    public void VolumetricFlowRate_FluidDynamics()
    {
        // Test flow rate calculations
        var volume = Volume<double>.FromLiters(100); // 100 L
        var time = Duration<double>.FromMinutes(5); // 5 minutes

        // Q = V / t = 100 L / 5 min = 20 L/min
        var flowRate = volume / time;

        Assert.Equal(20, flowRate.LitersPerMinute, 6);
        Assert.Equal(0.000333333, flowRate.CubicMetersPerSecond, 6); // 20 L/min = 0.000333... m³/s

        // Reverse calculation: V = Q × t
        var calculatedVolume = flowRate * time;
        Assert.Equal(100, calculatedVolume.Liters, 6);

        // Calculate time: t = V / Q
        var calculatedTime = volume / flowRate;
        Assert.Equal(5, calculatedTime.Minutes, 6);
    }

    [Fact]
    public void PressureForceArea_MechanicalRelationships()
    {
        // Test P = F / A relationship
        var force = Force<double>.FromNewtons(1000); // 1000 N
        var area = Area<double>.FromSquareMeters(0.1); // 0.1 m²

        // P = F / A = 1000 N / 0.1 m² = 10,000 Pa = 10 kPa
        var pressure = force / area;

        Assert.Equal(10000, pressure.Pascals, 6);
        Assert.Equal(10, pressure.Kilopascals, 6);

        // Reverse: F = P × A
        var calculatedForce = pressure * area;
        Assert.Equal(1000, calculatedForce.Newtons, 6);
    }

    [Fact]
    public void VolumeGeometry_DimensionalAnalysis()
    {
        // Test Volume = Area × Length
        var area = Area<double>.FromSquareMeters(2.5); // 2.5 m²
        var height = Length<double>.FromMeters(4); // 4 m

        // V = A × h = 2.5 m² × 4 m = 10 m³
        var volume = area * height;

        Assert.Equal(10, volume.CubicMeters, 6);
        Assert.Equal(10000, volume.Liters, 6); // 10 m³ = 10,000 L

        // Reverse operations
        var calculatedArea = volume / height; // A = V / h
        var calculatedHeight = volume / area; // h = V / A

        Assert.Equal(2.5, calculatedArea.SquareMeters, 6);
        Assert.Equal(4, calculatedHeight.Meters, 6);
    }

    [Fact]
    public void ThermodynamicsWithRational_ExactCalculations()
    {
        // Exact thermodynamics calculations with rational numbers
        var pressure = new Pressure<Rational>(new Rational(2), PressureUnit.Atmosphere); // 2 atm
        var volume = new Volume<Rational>(new Rational(5), VolumeUnit.Liter); // 5 L

        // Convert to base units for exact calculations
        var pressurePascals = pressure.As(PressureUnit.Pascal); // 2 × 101,325 = 202,650 Pa
        var volumeCubicMeters = volume.As(VolumeUnit.CubicMeter); // 5 × 0.001 = 0.005 m³

        Assert.Equal(new Rational(202650), pressurePascals);
        Assert.Equal(new Rational(5, 1000), volumeCubicMeters); // 5/1000 m³

        // Calculate PV product (useful in ideal gas law)
        var pvProduct = pressurePascals * volumeCubicMeters; // 202,650 × (5/1000) = 1013.25 J

        Assert.Equal(new Rational(202650 * 5, 1000), pvProduct); // Exact: 1,013,250/1000 = 1013.25
        Assert.Equal(new Rational(40530, 40), pvProduct); // Reduced form
    }
}
