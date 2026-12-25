using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.SignalProcessing.Tests;

public class FilterTests
{
    private static readonly VariableExpression Z = Expression.Variable("z");

    [Fact]
    public void MovingAverageFilter()
    {
        // y[n] = (x[n] + x[n-1]) / 2: H(z) = (1 + z^-1)/2 = (z + 1)/(2z): zero at -1, pole at 0
        var f = DigitalFilter.MovingAverage(2);
        Assert.Equal(DigitalFilter.Fir(new Rational(1, 2), new Rational(1, 2)), f);
        Assert.Equal("y[n] = 1/2 x[n] + 1/2 x[n-1]", f.DifferenceEquation());
        var pole = Assert.Single(f.Poles);
        Assert.Equal(Rational.Zero, pole.Real);
        Assert.Equal(new Rational(-1), Assert.Single(f.Zeros).Real);
        Assert.True(f.IsStable);
        Assert.Equal(Rational.One, f.DcGain);
    }

    [Fact]
    public void MagnitudeSquaredOfTheMovingAverageIsExact()
    {
        // |H|^2 = r0 + 2 r1 cos w with r0 = 1/4 + 1/4, r1 = 1/4: 1/2 + 1/2 c = (1 + c)/2
        var m = DigitalFilter.MovingAverage(2).MagnitudeSquared();
        Assert.Equal(Rational.One, m.Evaluate(1));
        Assert.Equal(Rational.Zero, m.Evaluate(-1));
        Assert.Equal(new Rational(1, 2), m.Evaluate(0));
        Assert.Equal(new Rational(3, 4), m.Evaluate(new Rational(1, 2)));
    }

    [Fact]
    public void NumericResponseAgreesWithTheExactMagnitude()
    {
        var f = DigitalFilter.Of([1, 1], [1, new Rational(-1, 2)]);
        var m = f.MagnitudeSquared();
        var data = f.FrequencyResponse(9);
        for (int i = 0; i < 9; i++)
        {
            Assert.Equal(m.Evaluate(Rational.FromDouble(Math.Cos(data.Omega[i]), 1e-15)).ToDouble(), data.Magnitude[i] * data.Magnitude[i], 1e-9);
        }
    }

    [Fact]
    public void RecursiveFilterImpulseAndStepResponse()
    {
        // y[n] = x[n] + y[n-1]/2: h[n] = (1/2)^n, step response s[n] = 2 - (1/2)^n
        var f = DigitalFilter.Of([1], [1, new Rational(-1, 2)]);
        Assert.Equal(Sequence.Of(1, new Rational(1, 2), new Rational(1, 4), new Rational(1, 8)), f.ImpulseResponse(4));
        Assert.Equal(Sequence.Of(1, new Rational(3, 2), new Rational(7, 4), new Rational(15, 8)), f.StepResponse(4));
        var n = Expression.Variable("n");
        var h = f.ImpulseResponse(n);
        var s = f.StepResponse(n);
        for (int k = 0; k < 4; k++)
        {
            var at = new Dictionary<string, Rational> { ["n"] = k };
            Assert.Equal(f.ImpulseResponse(4)[k], h.Evaluate(at));
            Assert.Equal(f.StepResponse(4)[k], s.Evaluate(at));
        }
    }

    [Fact]
    public void FirClosedFormImpulseResponse()
    {
        // h = (1/2) delta[n] + (1/2) delta[n-1]
        var n = Expression.Variable("n");
        var h = DigitalFilter.MovingAverage(2).ImpulseResponse(n);
        var half = new Rational(1, 2);
        Assert.Equal(half, h.Evaluate(new Dictionary<string, Rational> { ["n"] = 0 }));
        Assert.Equal(half, h.Evaluate(new Dictionary<string, Rational> { ["n"] = 1 }));
        Assert.Equal(Rational.Zero, h.Evaluate(new Dictionary<string, Rational> { ["n"] = 2 }));
    }

    [Fact]
    public void ApplyEqualsConvolutionWithTheImpulseResponse()
    {
        var f = DigitalFilter.Of([1, 2], [1, new Rational(-1, 3)]);
        var x = Sequence.Of(1, -1, 2, 0, 3);
        var y = f.Apply(x);
        var h = f.ImpulseResponse(5);
        Assert.Equal((x * h).Values[..5].ToArray(), y.ToArray());
        var yd = f.Apply(x.ToDoubles());
        for (int i = 0; i < yd.Length; i++)
        {
            Assert.Equal(y[i].ToDouble(), yd[i], 1e-12);
        }
    }

    [Fact]
    public void TransferFunctionFromAnExpression()
    {
        var f = DigitalFilter.From(Z / (Z - new Rational(1, 2)));
        Assert.Equal(DigitalFilter.Of([1], [1, new Rational(-1, 2)]), f);
        Assert.Throws<ArgumentException>(() => DigitalFilter.From(Z * Z / (Z - 1)));
    }

    [Fact]
    public void SeriesAndParallelConnections()
    {
        var a = DigitalFilter.Fir(1, 1);
        Assert.Equal(DigitalFilter.Fir(1, 2, 1), a * a);
        Assert.Equal(DigitalFilter.Fir(2, 2), a + a);
        // common factors cancel: (1 + w)(1 - w/2) / (1 - w/2) = 1 + w
        Assert.Equal(a, DigitalFilter.Of([1, new Rational(1, 2), new Rational(-1, 2)], [1, new Rational(-1, 2)]));
    }

    [Fact]
    public void InvalidInputThrows()
    {
        Assert.Throws<ArgumentException>(() => DigitalFilter.Of([1], [0, 1]));
        Assert.Throws<DivideByZeroException>(() => DigitalFilter.Of([1], []));
        Assert.Throws<ArgumentOutOfRangeException>(() => DigitalFilter.MovingAverage(0));
        Assert.Throws<ArgumentOutOfRangeException>(() => DigitalFilter.Fir(1).FrequencyResponse(1));
    }
}

public class JuryTests
{
    private static readonly Rational Tiny = new(System.Numerics.BigInteger.One, System.Numerics.BigInteger.Pow(10, 40));

    private static Stability Of(params Rational[][] factors)
    {
        var p = AxiomSharp.Core.Algebra.Polynomial.Of(1);
        foreach (var f in factors)
        {
            p *= AxiomSharp.Core.Algebra.Polynomial.Of(f);
        }

        return Jury.Analyze(p).Stability;
    }

    // z^2 - z + r has the complex roots 1/2 +- i sqrt(r - 1/4) of squared modulus r: r = 1 + 1e-40 is outside, 1 is on the circle
    [Fact]
    public void RootsJustOutsideTheCircleAreUnstable()
    {
        Assert.Equal(Stability.Unstable, Of([1 + Tiny, -1, 1]));
        Assert.Equal(Stability.Unstable, Of([1 + Tiny, -1, 1], [-1, 1]));
        Assert.Equal(Stability.Unstable, Of([1 + Tiny, -1, 1], [1, -1, 1]));
        // z^2 - (1 + 1e-40): the real roots +- sqrt(1 + 1e-40) are irrational
        Assert.Equal(Stability.Unstable, Of([-1 - Tiny, 0, 1]));
    }

    [Fact]
    public void RootsJustInsideTheCircleDoNotCountAsOnIt()
    {
        Assert.Equal(Stability.Stable, Of([1 - Tiny, -1, 1]));
        Assert.Equal(Stability.Marginal, Of([1 - Tiny, -1, 1], [-1, 1]));
        Assert.Equal(Stability.Marginal, Of([1 - Tiny, -1, 1], [1, -1, 1]));
    }

    // 3/5 +- 4/5 i has modulus 1 and an angle that is no rational multiple of pi (z^2 - 6/5 z + 1 is not cyclotomic)
    [Fact]
    public void IrrationalAnglesOnTheCircleAreDecidedByMultiplicity()
    {
        Rational[] pair = [1, new Rational(-6, 5), 1];
        Assert.Equal(Stability.Marginal, Of(pair));
        Assert.Equal(Stability.Marginal, Of(pair, [new Rational(-1, 2), 1], [0, 1]));
        Assert.Equal(Stability.Unstable, Of(pair, pair));
        Assert.Equal(Stability.Unstable, Of(pair, [-2, 1]));
        Assert.Equal(Stability.Unstable, Of([-1, 1], [-1, 1]));
        Assert.Equal(Stability.Unstable, Of([1, 1], [1, 1], pair));
        Assert.Equal(Stability.Marginal, Of([-1, 1], [1, 1], pair));
    }

    // z^2 Q(z + 1/z) for Q(x) = x^2 - x - 1/3 is z^4 - z^3 + 5/3 z^2 - z + 1; both roots of Q, (1 +- sqrt(7/3))/2, lie in (-2, 2),
    // so all four roots are on the circle. x^2 + 1 and x^2 - 5 have roots outside [-2, 2]: reciprocal pairs off the circle.
    [Fact]
    public void ReciprocalFactorsAreClassifiedOnTheCosineAxis()
    {
        Assert.Equal(Stability.Marginal, Of([1, -1, new Rational(5, 3), -1, 1]));
        Assert.Equal(Stability.Unstable, Of([1, 0, 3, 0, 1]));
        Assert.Equal(Stability.Unstable, Of([1, 0, -3, 0, 1]));
        // x = z + 1/z = 2 - 1e-40 is on the circle, x = 2 + 1e-40 is a real pair next to 1
        Assert.Equal(Stability.Marginal, Of([1, -2 + Tiny, 1]));
        Assert.Equal(Stability.Unstable, Of([1, -2 - Tiny, 1]));
    }

    private static JuryResult Test(params Rational[] ascending) => Jury.Analyze(AxiomSharp.Core.Algebra.Polynomial.Of(ascending));

    [Fact]
    public void RootsOneAndOneHalfAreMarginal()
    {
        // z^2 - 1.5 z + 0.5 = (z - 1)(z - 0.5): P(1) = 0 fails, the root 1 is on the circle
        var r = Test(new Rational(1, 2), new Rational(-3, 2), 1);
        Assert.Equal(Stability.Marginal, r.Stability);
        Assert.False(r.Conditions[0].Satisfied);
    }

    [Fact]
    public void DoubleRootInsideIsStable()
    {
        // z^2 - z + 0.25 = (z - 0.5)^2: P(1) = 1/4, P(-1) = 9/4, |a0| = 1/4 < 1
        var r = Test(new Rational(1, 4), -1, 1);
        Assert.True(r.IsStable);
        Assert.All(r.Conditions, c => Assert.True(c.Satisfied));
        Assert.Equal(3, r.Conditions.Count);
    }

    [Fact]
    public void RootOutsideIsUnstable()
    {
        // z^2 + 0.5 z - 2: P(1) = -1/2 < 0; roots (-1/2 +- sqrt(33)/2... )/2 ~ 1.19 and -1.69
        Assert.Equal(Stability.Unstable, Test(-2, new Rational(1, 2), 1).Stability);
    }

    [Fact]
    public void RootsOnTheCircleAndCubicRows()
    {
        // z^2 + 1 = (z - j)(z + j): simple roots on the circle
        Assert.Equal(Stability.Marginal, Test(1, 0, 1).Stability);
        // (z - 1)^2: repeated root on the circle
        Assert.Equal(Stability.Unstable, Test(1, -2, 1).Stability);
        // z^3 - 0.125 = roots 0.5 e^(2 pi j k/3): all inside; has one table row
        var cubic = Test(new Rational(-1, 8), 0, 0, 1);
        Assert.True(cubic.IsStable);
        Assert.Equal(4, cubic.Conditions.Count);
        // (z - 2)(z - 0.5)(z - 0.5) is unstable although two roots are inside
        Assert.Equal(Stability.Unstable, Test(new Rational(-1, 2), new Rational(5, 4) + 1, new Rational(-3), 1).Stability);
    }

    [Fact]
    public void FilterStabilityUsesThePolePolynomial()
    {
        Assert.True(DigitalFilter.Of([1], [1, new Rational(-1, 2)]).IsStable);
        Assert.False(DigitalFilter.Of([1], [1, -2]).IsStable);
        Assert.Equal(Stability.Marginal, DigitalFilter.Of([1], [1, -1]).Jury().Stability);
    }

    [Fact]
    public void DegreeIsLimited()
    {
        Assert.Throws<ArgumentException>(() => Jury.Analyze(AxiomSharp.Core.Algebra.Polynomial.Of(new Rational[70].Select((_, i) => i == 69 ? Rational.One : Rational.Zero).ToArray())));
    }
}
