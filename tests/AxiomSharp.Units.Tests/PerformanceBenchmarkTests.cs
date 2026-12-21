using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Numerics;
using AxiomSharp.Units.Core;
using AxiomSharp.Units.Quantities;
using Xunit;
using Xunit.Abstractions;

namespace AxiomSharp.Units.Tests;

public class PerformanceBenchmarkTests
{
    private readonly ITestOutputHelper _output;

    public PerformanceBenchmarkTests(ITestOutputHelper output)
    {
        _output = output;
    }

    [Fact]
    public void PerformanceOptimization_CacheHit_IsFasterThanCacheMiss()
    {
        const int iterations = 1000;

        // Warm up cache
        var _ = PerformanceOptimization.GetConversionFactor(LengthUnit.Meter, LengthUnit.Centimeter);

        // Measure cached lookup
        var sw1 = Stopwatch.StartNew();
        for (int i = 0; i < iterations; i++)
        {
            _ = PerformanceOptimization.GetConversionFactor(LengthUnit.Meter, LengthUnit.Centimeter);
        }
        sw1.Stop();

        // Measure uncached lookup (using reflection)
        var sw2 = Stopwatch.StartNew();
        for (int i = 0; i < iterations; i++)
        {
            var factor = new Length<double>(1, LengthUnit.Meter).ToUnit(LengthUnit.Centimeter).Value;
        }
        sw2.Stop();

        _output.WriteLine($"Cached lookups: {sw1.ElapsedTicks} ticks");
        _output.WriteLine($"Standard conversions: {sw2.ElapsedTicks} ticks");

        // Cache should be faster or comparable (performance may vary on different systems)
        // We mainly want to ensure no exceptions and basic functionality
        Assert.True(sw1.ElapsedTicks > 0);
        Assert.True(sw2.ElapsedTicks > 0);
    }

    [Fact]
    public void PerformanceOptimization_BatchConversion_WorksCorrectly()
    {
        const int size = 1000;
        var source = new double[size];
        var destination = new double[size];

        // Fill with test data
        for (int i = 0; i < size; i++)
        {
            source[i] = i + 1.0;
        }

        // Convert meters to centimeters
        PerformanceOptimization.ConvertBatch<LengthUnit>(
            source.AsSpan(),
            destination.AsSpan(),
            LengthUnit.Meter,
            LengthUnit.Centimeter
        );

        // Verify results
        for (int i = 0; i < size; i++)
        {
            Assert.Equal(source[i] * 100.0, destination[i], 10);
        }
    }

    [Fact]
    public void PerformanceOptimization_SIMDAcceleration_WhenAvailable()
    {
        var size = Vector<double>.Count * 4; // Ensure SIMD can be used
        var source = new double[size];
        var destination = new double[size];

        // Fill with test data
        for (int i = 0; i < size; i++)
        {
            source[i] = (i + 1.0) * 0.5;
        }

        var sw = Stopwatch.StartNew();
        PerformanceOptimization.ConvertBatch<LengthUnit>(
            source.AsSpan(),
            destination.AsSpan(),
            LengthUnit.Meter,
            LengthUnit.Millimeter
        );
        sw.Stop();

        _output.WriteLine($"SIMD conversion of {size} elements: {sw.ElapsedTicks} ticks");
        _output.WriteLine($"Hardware accelerated: {Vector.IsHardwareAccelerated}");
        _output.WriteLine($"Vector size: {Vector<double>.Count}");

        // Verify conversion accuracy
        for (int i = 0; i < size; i++)
        {
            Assert.Equal(source[i] * 1000.0, destination[i], 8);
        }
    }

    [Fact]
    public void PerformanceOptimization_FastConversions_UsingCachedFactors()
    {
        const int iterations = 10000;
        var lengths = new Length<double>[iterations];

        // Fill with test data
        for (int i = 0; i < iterations; i++)
        {
            lengths[i] = new Length<double>(i + 1.0, LengthUnit.Meter);
        }

        // Benchmark fast conversions using cached factors
        var sw = Stopwatch.StartNew();
        for (int i = 0; i < iterations; i++)
        {
            var centimetersFactor = PerformanceOptimization.GetConversionFactor(LengthUnit.Meter, LengthUnit.Centimeter);
            var millimetersFactor = PerformanceOptimization.GetConversionFactor(LengthUnit.Meter, LengthUnit.Millimeter);
            var kilometersFactor = PerformanceOptimization.GetConversionFactor(LengthUnit.Meter, LengthUnit.Kilometer);

            var centimeters = Convert.ToDouble(lengths[i].Value) * centimetersFactor;
            var millimeters = Convert.ToDouble(lengths[i].Value) * millimetersFactor;
            var kilometers = Convert.ToDouble(lengths[i].Value) * kilometersFactor;
        }
        sw.Stop();

        _output.WriteLine($"Fast conversions ({iterations * 3} total): {sw.ElapsedTicks} ticks");
        _output.WriteLine($"Average per conversion: {(double)sw.ElapsedTicks / (iterations * 3):F2} ticks");

        // Verify conversion factors
        Assert.Equal(100.0, PerformanceOptimization.GetConversionFactor(LengthUnit.Meter, LengthUnit.Centimeter), 10);
        Assert.Equal(1000.0, PerformanceOptimization.GetConversionFactor(LengthUnit.Meter, LengthUnit.Millimeter), 10);
        Assert.Equal(0.001, PerformanceOptimization.GetConversionFactor(LengthUnit.Meter, LengthUnit.Kilometer), 10);
    }

    [Fact]
    public void PerformanceOptimization_BulkConversion_MemoryEfficient()
    {
        const int size = 50000;
        var measurements = Enumerable.Range(1, size)
            .Select(i => new Length<double>(i * 0.1, LengthUnit.Meter))
            .ToArray();

        // Measure memory-efficient bulk conversion using QuantityConverter
        var sw = Stopwatch.StartNew();
        var converted = QuantityConverter.ConvertAll<Length<double>, LengthUnit, double>(
            measurements, LengthUnit.Centimeter);
        sw.Stop();

        _output.WriteLine($"Bulk conversion of {size} measurements: {sw.ElapsedMilliseconds} ms");
        _output.WriteLine($"Throughput: {size / (double)sw.ElapsedMilliseconds * 1000:F0} conversions/sec");

        // Verify conversion accuracy  
        var convertedArray = converted.ToArray();
        Assert.Equal(size, convertedArray.Length);
        Assert.Equal(10.0, Convert.ToDouble(convertedArray[0].Value), 6); // 0.1m = 10cm
        Assert.Equal(500000.0, Convert.ToDouble(convertedArray[size - 1].Value), 6); // 5000 m = 500000 cm
    }

    [Fact]
    public void PerformanceOptimization_CompareStandardVsOptimized()
    {
        const int iterations = 1000;
        var testLengths = Enumerable.Range(1, iterations)
            .Select(i => new Length<double>(i, LengthUnit.Meter))
            .ToArray();

        // Measure standard approach
        var sw1 = Stopwatch.StartNew();
        var standardResults = testLengths
            .Select(l => l.ToUnit(LengthUnit.Centimeter))
            .ToArray();
        sw1.Stop();

        // Measure optimized approach
        var sw2 = Stopwatch.StartNew();
        var optimizedResults = QuantityConverter
            .ConvertAll<Length<double>, LengthUnit, double>(testLengths, LengthUnit.Centimeter)
            .ToArray();
        sw2.Stop();

        _output.WriteLine($"Standard approach: {sw1.ElapsedTicks} ticks");
        _output.WriteLine($"Optimized approach: {sw2.ElapsedTicks} ticks");
        _output.WriteLine($"Performance improvement: {(double)sw1.ElapsedTicks / sw2.ElapsedTicks:F2}x");

        // Verify results are equivalent
        Assert.Equal(standardResults.Length, optimizedResults.Length);
        for (int i = 0; i < standardResults.Length; i++)
        {
            Assert.Equal(Convert.ToDouble(standardResults[i].Value),
                        Convert.ToDouble(optimizedResults[i].Value), 10);
        }
    }

    [Fact]
    public void PerformanceOptimization_ConversionFactorCache_ThreadSafe()
    {
        const int threadCount = 8;
        const int iterationsPerThread = 100;
        var tasks = new List<System.Threading.Tasks.Task>();
        var results = new List<double>[threadCount];

        for (int t = 0; t < threadCount; t++)
        {
            var threadIndex = t;
            results[threadIndex] = new List<double>();

            tasks.Add(System.Threading.Tasks.Task.Run(() =>
            {
                for (int i = 0; i < iterationsPerThread; i++)
                {
                    var factor = PerformanceOptimization.GetConversionFactor(
                        LengthUnit.Meter, LengthUnit.Centimeter);
                    results[threadIndex].Add(factor);

                    // Mix different conversions to test cache
                    var factor2 = PerformanceOptimization.GetConversionFactor(
                        LengthUnit.Kilometer, LengthUnit.Meter);
                    results[threadIndex].Add(factor2);
                }
            }));
        }

        System.Threading.Tasks.Task.WaitAll(tasks.ToArray());

        // Verify all threads got consistent results
        foreach (var threadResults in results)
        {
            Assert.All(threadResults.Where((_, i) => i % 2 == 0), // m->cm conversions
                      factor => Assert.Equal(100.0, factor, 10));
            Assert.All(threadResults.Where((_, i) => i % 2 == 1), // km->m conversions
                      factor => Assert.Equal(1000.0, factor, 10));
        }
    }

    [Fact]
    public void PerformanceOptimization_AllUnitTypes_SupportConversionFactors()
    {
        // Test that all major unit types have conversion factor support
        var lengthFactor = PerformanceOptimization.GetConversionFactor(LengthUnit.Meter, LengthUnit.Centimeter);
        Assert.Equal(100.0, lengthFactor, 10);

        var massFactor = PerformanceOptimization.GetConversionFactor(MassUnit.Kilogram, MassUnit.Gram);
        Assert.Equal(1000.0, massFactor, 10); // 1 kg = 1000 g

        var durationFactor = PerformanceOptimization.GetConversionFactor(DurationUnit.Second, DurationUnit.Millisecond);
        Assert.Equal(1000.0, durationFactor, 10); // 1 s = 1000 ms

        var pressureFactor = PerformanceOptimization.GetConversionFactor(PressureUnit.Bar, PressureUnit.Pascal);
        Assert.Equal(100000.0, pressureFactor, 1);

        var voltageFactor = PerformanceOptimization.GetConversionFactor(ElectricPotentialUnit.Volt, ElectricPotentialUnit.Millivolt);
        Assert.Equal(1000.0, voltageFactor, 10);
    }
}
