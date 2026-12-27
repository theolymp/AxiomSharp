using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Control.Tests;

public class ParametricTransferFunctionTests
{
    private static readonly VariableExpression s = Expression.Variable("s");
    private static readonly VariableExpression k = Expression.Variable("k");
    private static readonly VariableExpression a = Expression.Variable("a");

    private static TransferFunction G(Rational[] n, Rational[] d) => TransferFunction.Of(n, d);

    [Fact]
    public void ClosedLoopAgreesWithTheNumericOne()
    {
        var plant = new ParametricTransferFunction(1, s * (s + a) * (s + 2), s);
        var closed = (k * plant).Feedback();
        foreach (var (kv, av) in new (Rational, Rational)[] { (1, 1), (7, new(3, 2)), (-2, 5) })
        {
            var expected = (kv * G([1], [1, 0]) * G([1], [1, av]) * G([1], [1, 2])).Feedback();
            Assert.Equal(expected, closed.At(("k", kv), ("a", av)));
        }

        Assert.Equal("1", closed.DcGain().ToString());
        Assert.Throws<NotSupportedException>(() => plant.DcGain());

        // s^3 + (a + 2) s^2 + 2 a s + k is stable for k > 0, 2 a (a + 2) > k
        var condition = closed.StabilityConditions().Condition;
        foreach (var (kv, av) in new (Rational, Rational)[] { (1, 1), (7, 1), (5, 1), (15, 2), (17, 2), (-1, 1), (1, -3) })
        {
            var holds = condition.Substitute("k", Expression.Constant(kv)).Substitute("a", Expression.Constant(av)).Decide();
            Assert.Equal(closed.At(("k", kv), ("a", av)).IsStable, holds);
        }
    }

    [Fact]
    public void CommonFactorsCancelAndSumsCombine()
    {
        var g = new ParametricTransferFunction((s + a) * k, (s + a) * (s + 1), s);
        Assert.Equal(new ParametricTransferFunction(k, s + 1, s), g);
        var h = new ParametricTransferFunction(1, s + a, s);
        Assert.Equal(G([3], [1, 1]) + G([1], [1, 4]), (g + h).At(("k", 3), ("a", 4)));
        Assert.Equal(G([3], [1, 1]) - G([1], [1, 4]), (g - h).At(("k", 3), ("a", 4)));
        Assert.Equal((G([3], [1, 1]) * G([1], [1, 4])).Feedback(), (g * h).Feedback().At(("k", 3), ("a", 4)));
        Assert.Equal(G([3], [1, 1]).Feedback(G([1], [1, 4])), g.Feedback(h).At(("k", 3), ("a", 4)));
    }

    [Fact]
    public void DcGainAndBadArguments()
    {
        var g = new ParametricTransferFunction(k, s + a, s);
        Assert.Equal(new Rational(3, 4), g.DcGain().Evaluate(("k", 3), ("a", 4)));
        Assert.Throws<ArgumentException>(() => g.At(("k", 1)));
        Assert.Throws<ArgumentException>(() => new ParametricTransferFunction(1, 0, s));
        Assert.Throws<ArgumentException>(() => new ParametricTransferFunction(Expression.Sin(s), s, s));
        var one = new ParametricTransferFunction(1, 1, s);
        Assert.Throws<InvalidOperationException>(() => one.Feedback(positive: true));
        Assert.Throws<InvalidOperationException>(() => new ParametricTransferFunction(1, a - 1, s).At(("a", 1)));
    }
}
