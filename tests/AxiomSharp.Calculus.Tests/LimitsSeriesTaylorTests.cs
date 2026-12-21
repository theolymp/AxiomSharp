using AxiomSharp.Calculus;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using Xunit;

namespace AxiomSharp.Calculus.Tests;

public class LimitsSeriesTaylorTests
{
    private static readonly Expression x = Expression.Variable("x");

    [Fact]
    public void Taylor_polynomials_come_simplified_in_ascending_powers()
    {
        // e^x = 1 + x + x^2/2! + x^3/3! + ...: every derivative at 0 is 1, so the coefficients are 1/n!.
        Assert.Equal(@"1 + x + \frac{1}{2} \cdot x^{2} + \frac{1}{6} \cdot x^{3}",
            DifferentialCalculus.TaylorSeries(Expression.Exp(x), (VariableExpression)x, Expression.Constant(0), 3).ToLatex());
        // cos x = 1 - x^2/2 + ...: the odd coefficients vanish and are left out, the negative one becomes a subtraction.
        Assert.Equal(@"1 - \frac{1}{2} \cdot x^{2}",
            DifferentialCalculus.TaylorSeries(Expression.Cos(x), (VariableExpression)x, Expression.Constant(0), 3).ToLatex());
        // exp(1) is written as the constant e itself.
        Assert.Equal("e", Expression.Exp(Expression.Constant(1)).ToLatex());
    }

    [Fact]
    public void Taylor_polynomial_evaluates_the_derivatives_at_the_centre()
    {
        // e^x about 0: 1 + x + x²/2 + x³/6 -> 8/3 at x = 1
        var t = TaylorSeries.Expand(Expression.Exp(x), "x", 0, 3);
        Assert.Equal(new Rational(8, 3), t.Evaluate(x.Is(1)));
        Assert.Empty(TaylorSeries.Expand(Expression.Sin(x), "x", 0, 5).GetVariables().Remove("x"));
        // sin about 0: x - x³/6 + x^5/120 -> coefficients exact
        var s = TaylorSeries.Expand(Expression.Sin(x), "x", 0, 5);
        Assert.Equal(1 - new Rational(1, 6) + new Rational(1, 120), s.Evaluate(x.Is(1)));
        // x³ about 1: 1 + 3(x-1) + 3(x-1)² + (x-1)³ = x³
        var p = TaylorSeries.Expand(Expression.Pow(x, 3), "x", 1, 3);
        Assert.Equal(new Rational(8), p.Evaluate(x.Is(2)));
        // ln x about 1, order 2: (x-1) - (x-1)²/2
        Assert.Equal(new Rational(1, 2), TaylorSeries.Expand(Expression.Ln(x), "x", 1, 2).Evaluate(x.Is(2)));
        Assert.Equal(new Rational[] { 1, 1, new Rational(1, 2) }, TaylorSeries.Coefficients(Expression.Exp(x), "x", 0, 2));
        // the older API as well
        var old = DifferentialCalculus.TaylorSeries(Expression.Exp(x), (VariableExpression)x, Expression.Constant(0), 3);
        Assert.Equal(new Rational(8, 3), old.Evaluate(x.Is(1)));
    }

    [Fact]
    public void Limits_with_cancellation_and_LHopital()
    {
        Assert.Equal(new Rational(2), Limits.Limit((x * x - 1) / (x - 1), "x", 1).Value);
        Assert.Equal(Rational.One, Limits.Limit(Expression.Sin(x) / x, "x", 0).Value);
        Assert.Equal(new Rational(1, 2), Limits.Limit((1 - Expression.Cos(x)) / (x * x), "x", 0).Value);
        var pole = Limits.Limit(1 / (x * x), "x", 0);
        Assert.Equal(1, pole.Infinity);
        Assert.False(Limits.Limit(1 / x, "x", 0).Exists);
        Assert.Equal(-1, Limits.Limit(1 / x, "x", 0, LimitDirection.Left).Infinity);
        Assert.Equal(new Rational(3, 2), Limits.LimitAtInfinity((3 * x * x + 1) / (2 * x * x - x), "x").Value);
        Assert.Equal(Rational.Zero, Limits.LimitAtInfinity(x / (x * x + 1), "x").Value);
        var lh = DifferentialCalculus.LHopitalRule(Expression.Sin(x), x, (VariableExpression)x, Expression.Constant(0));
        Assert.Equal(Rational.One, lh.Evaluate());
        // (1 + 1/x)^x -> e (numerical extrapolation)
        var e = Limits.LimitAtInfinity(Expression.Pow(1 + 1 / x, x), "x");
        Assert.True(e.IsFinite);
        Assert.True(Rational.Abs(e.Value!.Value - RationalMath.E(20)) < new Rational(1, 100_000));
    }

    [Fact]
    public void Critical_points_and_their_classification()
    {
        // f = x³ - 3x: f' = 3x² - 3 = 0 at ±1; f''(−1) = −6 (max), f''(1) = 6 (min)
        var f = Expression.Pow(x, 3) - 3 * x;
        var points = ExtremaFinder.FindCriticalPoints(f, "x");
        Assert.Equal(new Rational[] { -1, 1 }, points.Select(p => p.Evaluate()).ToArray());
        var kinds = ExtremaFinder.ClassifyExtrema(f, "x", points);
        Assert.Equal(ExtremumType.LocalMaximum, kinds[0].Type);
        Assert.Equal(ExtremumType.LocalMinimum, kinds[1].Type);
        Assert.Equal(new Rational(2), kinds[0].Value.Evaluate());
        // x³ has a saddle (inflection) point at 0
        Assert.Equal(ExtremumType.SaddlePoint, ExtremaFinder.ClassifyExtrema(Expression.Pow(x, 3), "x", [Expression.Constant(0)])[0].Type);
        // irrational critical points: x³ - 6x → x = ±√2
        var irr = ExtremaFinder.FindCriticalPoints(Expression.Pow(x, 3) - 6 * x, "x");
        Assert.True(Rational.Abs(irr[1].Evaluate() - RationalMath.Sqrt(2, 40)) < new Rational(1, System.Numerics.BigInteger.Pow(10, 25)));
        var (min, max) = ExtremaFinder.FindGlobalExtrema(f, "x", Expression.Constant(-3), Expression.Constant(3));
        Assert.Equal(new Rational(-3), min.Evaluate());
        Assert.Equal(new Rational(3), max.Evaluate());
    }

    [Fact]
    public void Harmonic_series_diverges_and_p_series_converge()
    {
        var harmonic = InfiniteSeries.ConvergenceTests.AnalyzeConvergence(InfiniteSeries.StandardSeries.Harmonic());
        Assert.False(harmonic.Converges);
        var p2 = InfiniteSeries.ConvergenceTests.AnalyzeConvergence(InfiniteSeries.StandardSeries.PSeries(2));
        Assert.True(p2.Converges);
        Assert.True(InfiniteSeries.ConvergenceTests.RatioTest(InfiniteSeries.StandardSeries.Harmonic()).AbsolutelyConverges is null);
        var alt = InfiniteSeries.ConvergenceTests.AlternatingSeriesTest(InfiniteSeries.StandardSeries.AlternatingHarmonic());
        Assert.True(alt.Converges);
        Assert.False(alt.AbsolutelyConverges);
        var geo = InfiniteSeries.ConvergenceTests.AnalyzeConvergence(InfiniteSeries.StandardSeries.Geometric(1, new Rational(1, 3)));
        Assert.True(geo.Converges);
        // terms not tending to zero
        var bad = new InfiniteSeries.Series(n => 1 + new Rational(1, n), null, "1 + 1/n");
        Assert.False(InfiniteSeries.ConvergenceTests.AnalyzeConvergence(bad).Converges);
    }

    [Fact]
    public void Sequence_limits()
    {
        var harmonic = Sequences.LimitCalculation.ComputeLimit(Sequences.StandardSequences.Harmonic());
        Assert.True(harmonic.Converges);
        Assert.Equal(Rational.Zero, harmonic.Limit);
        // a_n = (2n+1)/(n+3) -> 2 without a formula: Richardson extrapolation
        var seq = new Sequences.NumericSequence(n => new Rational(2 * n + 1, n + 3));
        var r = Sequences.LimitCalculation.ComputeLimit(seq);
        Assert.True(r.Converges);
        Assert.True(Rational.Abs(r.Limit!.Value - 2) < new Rational(1, 1_000_000));
    }
}
