using AxiomSharp.Control;
using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Control.Tests;

public class TransferFunctionTests
{
    private static readonly VariableExpression S = Expression.Variable("s");

    [Fact]
    public void FromExpressionCancelsCommonFactors()
    {
        // (s+1)/(s^2+3s+2) = (s+1)/((s+1)(s+2)) = 1/(s+2)
        var g = TransferFunction.From((S + 1) / (S * S + 3 * S + 2));
        Assert.Equal(Polynomial.Of(1), g.Numerator);
        Assert.Equal(Polynomial.Of(2, 1), g.Denominator);
        Assert.Equal(1, g.Order);
        Assert.Equal(TransferFunction.Of([1], [1, 2]), g);
    }

    [Fact]
    public void DescendingCoefficientsMatchTheExpression()
    {
        var g = TransferFunction.Of([2, 6], [1, 3, 2]);   // (2s+6)/(s^2+3s+2)
        Assert.Equal(TransferFunction.From((2 * S + 6) / (S * S + 3 * S + 2)), g);
        Assert.False(g.IsStrictlyProper is false);
    }

    [Fact]
    public void NonRationalExpressionIsRejected()
    {
        Assert.Throws<ArgumentException>(() => TransferFunction.From(Fn.Sin(S) / (S + 1)));
    }

    [Fact]
    public void PolesZerosAndDcGain()
    {
        // (s+3)/(s^2+3s+2): zeros {-3}, poles {-1,-2}; G(0) = 3/2
        var g = TransferFunction.From((S + 3) / (S * S + 3 * S + 2));
        Assert.Equal([new Rational(-2), new Rational(-1)], g.Poles.Select(p => p.Real).ToArray());
        Assert.Equal([new Rational(-3)], g.Zeros.Select(z => z.Real).ToArray());
        Assert.Equal(new Rational(3, 2), g.DcGain);
        Assert.Null(TransferFunction.From(1 / (S * (S + 1))).DcGain);   // a pole at the origin
    }

    [Fact]
    public void ComplexPolesAreExact()
    {
        // s^2 + 2s + 5 has the roots -1 +- 2i
        var g = TransferFunction.From(1 / (S * S + 2 * S + 5));
        Assert.All(g.Poles, p => Assert.True(p.IsExact));
        Assert.All(g.Poles, p => Assert.Equal(new Rational(-1), p.Real));
        Assert.Equal([new Rational(-2), new Rational(2)], g.Poles.Select(p => p.Imaginary).ToArray());
    }

    [Fact]
    public void SeriesAndParallel()
    {
        var a = TransferFunction.From(1 / (S + 1));
        var b = TransferFunction.From(1 / (S + 2));
        Assert.Equal(TransferFunction.From(1 / (S * S + 3 * S + 2)), a * b);
        // 1/(s+1) + 1/(s+2) = (2s+3)/((s+1)(s+2))
        Assert.Equal(TransferFunction.From((2 * S + 3) / (S * S + 3 * S + 2)), a + b);
        // a - a cancels to zero
        Assert.True((a - a).Numerator.IsZero);
        // a / a = 1
        Assert.Equal(TransferFunction.Gain(1), a / a);
    }

    [Fact]
    public void FeedbackClosesTheLoop()
    {
        // G = 1/(s(s+1)), unity negative feedback: G/(1+G) = 1/(s^2+s+1)
        var g = TransferFunction.From(1 / (S * (S + 1)));
        Assert.Equal(TransferFunction.From(1 / (S * S + S + 1)), g.Feedback());
        // positive feedback: 1/(s^2+s-1)
        Assert.Equal(TransferFunction.From(1 / (S * S + S - 1)), g.Feedback(positive: true));
        // with a feedback path H = 2: G/(1+2G) = 1/(s^2+s+2)
        Assert.Equal(TransferFunction.From(1 / (S * S + S + 2)), g.Feedback(TransferFunction.Gain(2)));
    }

    [Fact]
    public void LatexAndExpressionRoundTrip()
    {
        var g = TransferFunction.From((S + 3) / (S * S + 3 * S + 2));
        Assert.Contains("\\frac", g.ToLatex());
        Assert.Equal(g, TransferFunction.From(g.ToExpression()));
    }

    [Fact]
    public void StepsAreRecordedForCancellation()
    {
        var solution = Steps.Capture(() => new TransferFunction(Polynomial.Of(1, 1), Polynomial.Of(2, 3, 1)));
        Assert.Contains(solution.Steps, st => st.Description.Contains("Cancel"));
    }
}
