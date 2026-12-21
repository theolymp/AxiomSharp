#nullable enable

using AxiomSharp.Core.NumberSystems;
using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Running;

namespace AxiomSharp.Tests.Core.NumberSystems;

[MemoryDiagnoser]
[SimpleJob]
public class NumberSystemsBenchmarks
{
    private readonly Rational _rational1 = new(123, 456);
    private readonly Rational _rational2 = new(789, 101);

    private readonly FixedPoint32 _fp32_1 = FixedPoint32.FromDecimal(123.456m, 3);
    private readonly FixedPoint32 _fp32_2 = FixedPoint32.FromDecimal(789.123m, 3);

    private readonly FixedPoint64 _fp64_1 = FixedPoint64.FromDecimal(123.456789m, 6);
    private readonly FixedPoint64 _fp64_2 = FixedPoint64.FromDecimal(789.123456m, 6);

    private readonly FixedPoint128 _fp128_1 = FixedPoint128.FromDecimal(123.45678901m, 8);
    private readonly FixedPoint128 _fp128_2 = FixedPoint128.FromDecimal(789.12345678m, 8);

    private readonly decimal _decimal1 = 123.456m;
    private readonly decimal _decimal2 = 789.123m;

    [Benchmark]
    public Rational RationalAddition() => _rational1 + _rational2;

    [Benchmark]
    public Rational RationalMultiplication() => _rational1 * _rational2;

    [Benchmark]
    public FixedPoint32 FixedPoint32Addition() => _fp32_1 + _fp32_2;

    [Benchmark]
    public FixedPoint32 FixedPoint32Multiplication() => _fp32_1 * _fp32_2;

    [Benchmark]
    public FixedPoint64 FixedPoint64Addition() => _fp64_1 + _fp64_2;

    [Benchmark]
    public FixedPoint64 FixedPoint64Multiplication() => _fp64_1 * _fp64_2;

    [Benchmark]
    public FixedPoint128 FixedPoint128Addition() => _fp128_1 + _fp128_2;

    [Benchmark]
    public FixedPoint128 FixedPoint128Multiplication() => _fp128_1 * _fp128_2;

    [Benchmark]
    public decimal DecimalAddition() => _decimal1 + _decimal2;

    [Benchmark]
    public decimal DecimalMultiplication() => _decimal1 * _decimal2;

    [Benchmark]
    public Rational RationalFromDecimal() => Rational.FromDecimal(123.456m);

    [Benchmark]
    public FixedPoint32 FixedPoint32FromDecimal() => FixedPoint32.FromDecimal(123.456m, 3);

    [Benchmark]
    public FixedPoint64 FixedPoint64FromDecimal() => FixedPoint64.FromDecimal(123.456789m, 6);

    [Benchmark]
    public FixedPoint128 FixedPoint128FromDecimal() => FixedPoint128.FromDecimal(123.45678901m, 8);

    [Benchmark]
    public decimal RationalToDecimal() => _rational1.ToDecimal();

    [Benchmark]
    public decimal FixedPoint32ToDecimal() => _fp32_1.ToDecimal();

    [Benchmark]
    public decimal FixedPoint64ToDecimal() => _fp64_1.ToDecimal();

    [Benchmark]
    public decimal FixedPoint128ToDecimal() => _fp128_1.ToDecimal();
}
