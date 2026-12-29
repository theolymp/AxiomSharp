using System.Numerics;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Statistics;
using Xunit;

namespace AxiomSharp.Statistics.Tests;

public class ChannelAndArithmeticTests
{
    private static double Value(Expression e) => e.Evaluate(EvaluationContext.Empty).ToDouble();

    private static double H(double p) => p is 0 or 1 ? 0 : -(p * Math.Log2(p)) - ((1 - p) * Math.Log2(1 - p));

    private static Rational R(long n, long d) => new(n, d);

    [Fact]
    public void BinaryChannelsHaveClosedForms()
    {
        Assert.Equal(1 - H(0.11), Value(ChannelCapacity.BinarySymmetric(R(11, 100))), 1e-9);
        Assert.Equal("3/4", ChannelCapacity.BinaryErasure(R(1, 4)).ToString());
        Assert.Equal(Math.Log2(1.25), Value(ChannelCapacity.ZChannel(R(1, 2))), 1e-9);
        Assert.Equal(1.0, Value(ChannelCapacity.ZChannel(0)), 1e-9);
        Assert.Equal(0.0, Value(ChannelCapacity.ZChannel(1)), 1e-9);
        Assert.Throws<ArgumentOutOfRangeException>(() => ChannelCapacity.BinarySymmetric(2));
    }

    [Theory]
    [InlineData(1, 2)]
    [InlineData(1, 3)]
    [InlineData(9, 10)]
    public void BoundsEncloseTheZChannelForm(long n, long d)
    {
        var p = R(n, d);
        var channel = new Rational[,] { { 1, 0 }, { p, 1 - p } };
        var bounds = ChannelCapacity.Bounds(channel, 30);
        Assert.True(bounds.Upper - bounds.Lower <= new Rational(1, BigInteger.Pow(10, 30)));
        var closed = ChannelCapacity.ZChannel(p).Evaluate(EvaluationContext.Empty.WithDigits(45));
        Assert.True(bounds.Lower <= closed && closed <= bounds.Upper);
    }

    [Fact]
    public void SymmetricChannelsAreExactAndTheBoundsAgree()
    {
        var channel = new Rational[,] { { R(1, 2), R(1, 3), R(1, 6) }, { R(1, 6), R(1, 2), R(1, 3) }, { R(1, 3), R(1, 6), R(1, 2) } };
        var exact = ChannelCapacity.Symmetric(channel)!;
        var expected = Math.Log2(3) + (0.5 * Math.Log2(0.5)) + (Math.Log2(1.0 / 3) / 3) + (Math.Log2(1.0 / 6) / 6);
        Assert.Equal(expected, Value(exact), 1e-9);
        var bounds = ChannelCapacity.Bounds(channel);
        Assert.Equal(expected, bounds.Lower.ToDouble(), 1e-9);
        Assert.Null(ChannelCapacity.Symmetric(new Rational[,] { { 1, 0 }, { R(1, 2), R(1, 2) } }));
    }

    [Fact]
    public void BoundsHandleUnusedAndRepeatedInputs()
    {
        // the third input is a mixture of the first two and carries no weight
        var channel = new Rational[,] { { R(9, 10), R(1, 10) }, { R(1, 10), R(9, 10) }, { R(1, 2), R(1, 2) }, { R(9, 10), R(1, 10) } };
        var bounds = ChannelCapacity.Bounds(channel, 20);
        Assert.Equal(1 - H(0.1), bounds.Lower.ToDouble(), 1e-9);
        Assert.True(bounds.Upper - bounds.Lower <= new Rational(1, BigInteger.Pow(10, 20)));
        Assert.Equal(0, ChannelCapacity.Bounds(new Rational[,] { { 1 } }).Lower.ToDouble(), 1e-9);
        Assert.Throws<ArgumentException>(() => ChannelCapacity.Bounds(new Rational[,] { { R(1, 2), R(1, 3) } }));
        Assert.Throws<ArgumentOutOfRangeException>(() => ChannelCapacity.Bounds(channel, ChannelCapacity.MaxDigits + 1));
    }

    [Fact]
    public void BoundsAtTheLargestDigits()
    {
        var bounds = ChannelCapacity.Bounds(new Rational[,] { { R(3, 4), R(1, 4), 0 }, { 0, R(1, 3), R(2, 3) }, { R(1, 2), 0, R(1, 2) } }, ChannelCapacity.MaxDigits);
        Assert.True(bounds.Upper - bounds.Lower <= new Rational(1, BigInteger.Pow(10, ChannelCapacity.MaxDigits)));
    }

    [Fact]
    public void ArithmeticCodingRoundTrips()
    {
        Rational[] p = [R(3, 5), R(3, 10), 0, R(1, 10)];
        int[] message = [0, 1, 0, 0, 3, 1, 0];
        var code = ArithmeticCoding.Encode(message, p);
        Assert.Equal(R(3, 5) * R(3, 10) * R(3, 5) * R(3, 5) * R(1, 10) * R(3, 10) * R(3, 5), code.High - code.Low);
        Assert.Equal(message, ArithmeticCoding.Decode(code.Low, p, message.Length));
        Assert.Equal(message, ArithmeticCoding.Decode(code.Bits, p, message.Length));
        Assert.True(code.Bits.Length <= Math.Ceiling(-Math.Log2((code.High - code.Low).ToDouble())) + 1);
        Assert.Throws<ArgumentException>(() => ArithmeticCoding.Encode([2], p));
        Assert.Equal("", ArithmeticCoding.Encode([], p).Bits);
    }
}
