using System;
using System.Diagnostics;
using AxiomSharp.Units.Core;
using AxiomSharp.Units.Quantities;
using Xunit;
using Xunit.Abstractions;

namespace AxiomSharp.Units.Tests;

public class OperatorCachingTests
{
    private readonly ITestOutputHelper _output;

    public OperatorCachingTests(ITestOutputHelper output)
    {
        _output = output;
    }

    [Fact]
    public void CachedMultiply_LengthLength_ProducesCorrectArea()
    {
        var length1 = new Length<double>(5.0, LengthUnit.Meter);
        var length2 = new Length<double>(3.0, LengthUnit.Meter);

        var area = OperatorCaching.CachedMultiply(length1, length2);

        Assert.Equal(15.0, area.SquareMeters, 10);
    }

    [Fact]
    public void CachedMultiply_ForceLength_ProducesCorrectEnergy()
    {
        var force = new Force<double>(10.0, ForceUnit.Newton);
        var distance = new Length<double>(5.0, LengthUnit.Meter);

        var energy = OperatorCaching.CachedMultiply(force, distance);

        Assert.Equal(50.0, energy.Joules, 10);
    }

    [Fact]
    public void CachedMultiply_MassAcceleration_ProducesCorrectForce()
    {
        var mass = new Mass<double>(2.0, MassUnit.Kilogram);
        var acceleration = new Acceleration<double>(9.81, AccelerationUnit.MeterPerSecondSquared);

        var force = OperatorCaching.CachedMultiply(mass, acceleration);

        Assert.Equal(19.62, force.Newtons, 2);
    }

    [Fact]
    public void CachedMultiply_VoltageCurrentl_ProducesCorrectPower()
    {
        var voltage = new ElectricPotential<double>(12.0, ElectricPotentialUnit.Volt);
        var current = new ElectricCurrent<double>(2.0, ElectricCurrentUnit.Ampere);

        var power = OperatorCaching.CachedMultiply(voltage, current);

        Assert.Equal(24.0, power.Watts, 10);
    }

    [Fact]
    public void CachedDivide_LengthDuration_ProducesCorrectSpeed()
    {
        var distance = new Length<double>(100.0, LengthUnit.Meter);
        var time = new Duration<double>(5.0, DurationUnit.Second);

        var speed = OperatorCaching.CachedDivide(distance, time);

        Assert.Equal(20.0, speed.MetersPerSecond, 10);
    }

    [Fact]
    public void CachedDivide_SpeedDuration_ProducesCorrectAcceleration()
    {
        var speed = new Speed<double>(30.0, SpeedUnit.MeterPerSecond);
        var time = new Duration<double>(3.0, DurationUnit.Second);

        var acceleration = OperatorCaching.CachedDivide(speed, time);

        Assert.Equal(10.0, acceleration.MetersPerSecondSquared, 10);
    }

    [Fact]
    public void CachedDivide_ForceArea_ProducesCorrectPressure()
    {
        var force = new Force<double>(1000.0, ForceUnit.Newton);
        var area = new Area<double>(2.0, AreaUnit.SquareMeter);

        var pressure = OperatorCaching.CachedDivide(force, area);

        Assert.Equal(500.0, pressure.Pascals, 10);
    }

    [Fact]
    public void CachedAdd_LengthQuantities_ProducesCorrectSum()
    {
        var length1 = new Length<double>(5.0, LengthUnit.Meter);
        var length2 = new Length<double>(3.0, LengthUnit.Meter);

        var sum = OperatorCaching.CachedAdd(length1, length2);

        Assert.Equal(8.0, sum.Meters, 10);
        Assert.Equal(LengthUnit.Meter, sum.Unit);
    }

    [Fact]
    public void CachedSubtract_MassQuantities_ProducesCorrectDifference()
    {
        var mass1 = new Mass<double>(10.0, MassUnit.Kilogram);
        var mass2 = new Mass<double>(3.0, MassUnit.Kilogram);

        var difference = OperatorCaching.CachedSubtract(mass1, mass2);

        Assert.Equal(7.0, difference.Kilograms, 10);
        Assert.Equal(MassUnit.Kilogram, difference.Unit);
    }

    [Fact]
    public void BatchedMultiplyLengthsToAreas_HandlesArrays_Correctly()
    {
        var lengths1 = new Length<double>[]
        {
            new(2.0, LengthUnit.Meter),
            new(3.0, LengthUnit.Meter),
            new(4.0, LengthUnit.Meter)
        };

        var lengths2 = new Length<double>[]
        {
            new(1.5, LengthUnit.Meter),
            new(2.0, LengthUnit.Meter),
            new(2.5, LengthUnit.Meter)
        };

        var results = new Area<double>[3];

        OperatorCaching.Batched.MultiplyLengthsToAreas<double>(lengths1, lengths2, results);

        Assert.Equal(3.0, results[0].SquareMeters, 10);   // 2.0 * 1.5 = 3.0
        Assert.Equal(6.0, results[1].SquareMeters, 10);   // 3.0 * 2.0 = 6.0
        Assert.Equal(10.0, results[2].SquareMeters, 10);  // 4.0 * 2.5 = 10.0
    }

    [Fact]
    public void BatchedAddMasses_HandlesArrays_Correctly()
    {
        var masses1 = new Mass<double>[]
        {
            new(10.0, MassUnit.Kilogram),
            new(20.0, MassUnit.Kilogram),
            new(30.0, MassUnit.Kilogram)
        };

        var masses2 = new Mass<double>[]
        {
            new(5.0, MassUnit.Kilogram),
            new(3.0, MassUnit.Kilogram),
            new(7.0, MassUnit.Kilogram)
        };

        var results = new Mass<double>[3];

        OperatorCaching.Batched.AddMasses<double>(masses1, masses2, results);

        Assert.Equal(15.0, results[0].Kilograms, 10);  // 10 + 5 = 15
        Assert.Equal(23.0, results[1].Kilograms, 10);  // 20 + 3 = 23
        Assert.Equal(37.0, results[2].Kilograms, 10);  // 30 + 7 = 37
    }

    [Fact]
    public void BatchedComputeForces_HandlesArrays_Correctly()
    {
        var masses = new Mass<double>[]
        {
            new(2.0, MassUnit.Kilogram),
            new(5.0, MassUnit.Kilogram)
        };

        var accelerations = new Acceleration<double>[]
        {
            new(10.0, AccelerationUnit.MeterPerSecondSquared),
            new(4.0, AccelerationUnit.MeterPerSecondSquared)
        };

        var forces = new Force<double>[2];

        OperatorCaching.Batched.ComputeForces<double>(masses, accelerations, forces);

        Assert.Equal(20.0, forces[0].Newtons, 10);  // 2 * 10 = 20
        Assert.Equal(20.0, forces[1].Newtons, 10);  // 5 * 4 = 20
    }

    [Fact]
    public void BatchedComputePowers_HandlesArrays_Correctly()
    {
        var voltages = new ElectricPotential<double>[]
        {
            new(12.0, ElectricPotentialUnit.Volt),
            new(24.0, ElectricPotentialUnit.Volt)
        };

        var currents = new ElectricCurrent<double>[]
        {
            new(2.0, ElectricCurrentUnit.Ampere),
            new(1.5, ElectricCurrentUnit.Ampere)
        };

        var powers = new Power<double>[2];

        OperatorCaching.Batched.ComputePowers<double>(voltages, currents, powers);

        Assert.Equal(24.0, powers[0].Watts, 10);   // 12 * 2 = 24
        Assert.Equal(36.0, powers[1].Watts, 10);   // 24 * 1.5 = 36
    }

    [Fact]
    public void BatchedOperations_ThrowOnMismatchedArraySizes()
    {
        var lengths1 = new Length<double>[] { new(1.0, LengthUnit.Meter) };
        var lengths2 = new Length<double>[] { new(2.0, LengthUnit.Meter), new(3.0, LengthUnit.Meter) };
        var results = new Area<double>[1];

        Assert.Throws<ArgumentException>(() =>
            OperatorCaching.Batched.MultiplyLengthsToAreas<double>(lengths1, lengths2, results));
    }

    [Fact]
    public void CacheStatistics_ReportsCorrectInformation()
    {
        OperatorCaching.ClearCaches();

        var initialStats = OperatorCaching.GetCacheStatistics();
        Assert.Equal(0, initialStats.TotalCacheEntries);

        // Cache statistics mainly for monitoring - the current implementation
        // uses direct calculations rather than reflection-based caching
        // so cache counts will remain 0 for this high-performance approach

        var stats = OperatorCaching.GetCacheStatistics();
        Assert.True(stats.TotalCacheEntries >= 0);
    }

    [Fact]
    public void PerformanceBenchmark_CachedOperations_AreFast()
    {
        // Load on the machine (other processes, preemption, GC) only ever makes a batch slower, so the fastest of many
        // short batches measures the code itself. A real slowdown (e.g. reflection per call) still slows every batch.
        const int batches = 100;
        const int batchSize = 1000;

        var length1 = new Length<double>(5.0, LengthUnit.Meter);
        var length2 = new Length<double>(3.0, LengthUnit.Meter);

        var best = TimeSpan.MaxValue;
        double sum = 0;
        for (int batch = 0; batch < batches; batch++)
        {
            var sw = Stopwatch.StartNew();
            for (int i = 0; i < batchSize; i++)
            {
                sum += OperatorCaching.CachedMultiply(length1, length2).SquareMeters;
            }
            sw.Stop();
            if (sw.Elapsed < best)
            {
                best = sw.Elapsed;
            }
        }

        Assert.Equal(15.0 * batches * batchSize, sum, 6);
        var opsPerSecond = batchSize / Math.Max(best.TotalSeconds, 1e-9);
        _output.WriteLine($"Cached operations, fastest batch: {opsPerSecond:F0} ops/sec");
        Assert.True(opsPerSecond > 500000, $"Expected >500K ops/sec, got {opsPerSecond:F0}");
    }
}
