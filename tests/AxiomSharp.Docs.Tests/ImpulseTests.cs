using AxiomSharp.Calculus;
using AxiomSharp.Physics;

namespace AxiomSharp.Docs.Tests;

public class ImpulseTests
{
    [Fact]
    public void APoleNeverGivesAValue()
    {
        var t = Var.New();
        var end = Var.New();
        var k = Var.New();
        foreach (var force in new Expression[] { 1 / t, 1 / (t * t), Fn.Abs(t) / t, Fn.Log(t) })
        {
            Assert.Throws<ArgumentException>(() => Impulse.Of(force, t, -1, 1));
        }

        Assert.Throws<ArgumentException>(() => Impulse.Of(1 / t, t, 0, 1));
        Assert.Throws<ArgumentException>(() => Impulse.Of(Fn.Tan(t), t, 0, 3));
        // with letters the antiderivative would give -1/end - 1 and -2 k: the integral stays as it is
        Assert.IsType<DefiniteIntegral>(Impulse.Of(1 / (t * t), t, -1, end).Value);
        Assert.IsType<DefiniteIntegral>(Impulse.Of(k / (t * t), t, -1, 1).Value);
        Assert.IsType<DefiniteIntegral>(Impulse.Of(1 / (t - k), t, 0, 1).Value);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void TouchingPolesGiveNoValue(int which)
    {
        var t = Var.New();
        Expression force = which switch
        {
            0 => 1 / (1 - Fn.Sin(t)),
            1 => 1 / ((t * t - 2) * (t * t - 2)),
            _ => 1 / (Fn.Exp(t) - t - 1),
        };
        try
        {
            Assert.IsType<DefiniteIntegral>(Impulse.Of(force, t, -1, 3).Value);
        }
        catch (ArgumentException)
        {
            // a proven pole is as good
        }
    }

    [Fact]
    public void NonElementaryBackwardsAndLetterTimes()
    {
        var t = Var.New();
        var end = Var.New();
        var k = Var.New();
        Assert.IsType<DefiniteIntegral>(Impulse.Of(Fn.Exp(-t * t), t, 0, 1).Value);
        Assert.Throws<ArgumentException>(() => Impulse.Of(3 * t, t, 2, 1));
        Assert.Throws<ArgumentException>(() => Impulse.Of(3 * t, t, 0, t));

        // 3 T^2 / 2 and k T^2 / 2 at T = 4 and k = 5
        Assert.Equal(24, Impulse.Of(3 * t, t, 0, end).Value.Evaluate((end.Name, 4)));
        Assert.Equal(40, Impulse.Of(k * t, t, 0, end).Value.Evaluate((end.Name, 4), (k.Name, 5)));
        Assert.Equal(0, Impulse.Of(3 * t, t, 2, 2).Evaluate());
    }
}
