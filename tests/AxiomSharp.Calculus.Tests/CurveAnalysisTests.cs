using System.Numerics;
using AxiomSharp.Calculus;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Core.Solving;
using Xunit;

namespace AxiomSharp.Calculus.Tests;

public class CurveAnalysisTests
{
    private static readonly Expression x = Expression.Variable("x");
    private static readonly Expression t = Expression.Variable("t");
    private static readonly Rational Tol = new(1, BigInteger.Pow(10, 25));

    private static Rational Value(Expression e) => e.Evaluate(EvaluationContext.Empty.WithDigits(40));

    private static void Close(Rational expected, Rational actual) =>
        Assert.True(Rational.Abs(expected - actual) < Tol, $"expected {expected.ToDouble()}, got {actual.ToDouble()}");

    private static Rational? R(Expression? e) => e is ConstantExpression c ? c.Value : null;

    [Fact]
    public void Rational_function_with_pole_oblique_asymptote_and_point_symmetry()
    {
        // f = x²/(x-1) = x + 1 + 1/(x-1)
        var a = CurveAnalysis.AnalyzeFunction(x * x / (x - 1), x);
        // domain R \ {1}
        Assert.False(a.Domain.Contains(1));
        Assert.True(a.Domain.Contains(0) && a.Domain.Contains(2));
        // double zero at 0 (no sign change)
        var zero = Assert.Single(a.Zeros);
        Assert.Equal(Rational.Zero, zero.Point.RationalValue);
        Assert.Equal(2, zero.Multiplicity);
        Assert.False(zero.SignChange);
        // simple pole at 1: left limit -∞ (x²>0 over x-1<0), right +∞
        var pole = Assert.Single(a.Poles);
        Assert.Equal(Rational.One, pole.Point.RationalValue);
        Assert.Equal(1, pole.Order);
        var vertical = Assert.Single(a.Asymptotes, s => s.Type == AsymptoteType.Vertical);
        Assert.Equal((-1, 1), (vertical.LeftLimit, vertical.RightLimit));
        // oblique asymptote y = x + 1 on both sides
        var oblique = Assert.Single(a.Asymptotes, s => s.Type == AsymptoteType.Oblique);
        Assert.Equal(0, oblique.Direction);
        Assert.Equal(new Rational(3), oblique.Equation!.Evaluate(EvaluationContext.Of(("x", 2))));
        // f' = x(x-2)/(x-1)²: maximum (0, 0), minimum (2, 4)
        Assert.Equal(2, a.Extrema.Count);
        Assert.Equal(ExtremumType.LocalMaximum, a.Extrema[0].Type);
        Assert.Equal(Rational.Zero, a.Extrema[0].Y!.RationalValue);
        Assert.Equal(ExtremumType.LocalMinimum, a.Extrema[1].Type);
        Assert.Equal(new Rational(2), a.Extrema[1].X!.RationalValue);
        Assert.Equal(new Rational(4), a.Extrema[1].Y!.RationalValue);
        // increasing on (-∞,0), decreasing on (0,1) and (1,2), increasing on (2,∞)
        Assert.Equal([true, false, false, true], a.Monotonicity.Select(m => m.IsIncreasing).ToArray());
        // f'' = 2/(x-1)³: concave left of the pole, convex right of it, no inflection point
        Assert.Empty(a.InflectionPoints);
        Assert.True(a.Concavity[0].IsConcave && a.Concavity[1].IsConvex);
        // centre of symmetry (1, 2): f(1+h) + f(1-h) = ((1+h)² - (1-h)²)/h = 4
        Assert.True(a.Symmetry.HasPointSymmetry);
        Assert.Equal(Rational.One, R(a.Symmetry.SymmetryCenter!.Value.X));
        Assert.Equal(new Rational(2), R(a.Symmetry.SymmetryCenter!.Value.Y));
        Assert.True(a.IsExact);
        Assert.Null(a.SearchInterval);
    }

    [Fact]
    public void Cubic_with_surd_zeros_extrema_and_inflection_point()
    {
        // f = x³ - 3x = x(x² - 3): zeros 0, ±√3; f' = 3(x²-1); f'' = 6x
        var a = CurveAnalysis.AnalyzeFunction(x * x * x - 3 * x, x);
        Assert.True(a.Domain.IsAll);
        Assert.True(a.Symmetry.IsOdd);
        Assert.Equal(3, a.Zeros.Count);
        Close(-RationalMath.Sqrt(3, 40), a.Zeros[0].Point.Approximation);
        Assert.True(a.Zeros[0].Point.IsExact);
        Assert.Equal("-\\sqrt{3}", a.Zeros[0].Point.ToLatex());
        // maximum f(-1) = 2, minimum f(1) = -2, both by f'' = ∓6
        Assert.Equal(ExtremumType.LocalMaximum, a.Extrema[0].Type);
        Assert.Equal(new Rational(2), a.Extrema[0].Y!.RationalValue);
        Assert.Equal(2, a.Extrema[0].DerivativeOrder);
        Assert.Equal(ExtremumType.LocalMinimum, a.Extrema[1].Type);
        // inflection point (0, 0) with slope f'(0) = -3
        var w = Assert.Single(a.InflectionPoints);
        Assert.Equal(Rational.Zero, w.X!.RationalValue);
        Assert.Equal(new Rational(-3), w.Slope!.RationalValue);
        Assert.Empty(a.Asymptotes);
        Assert.Equal(new Rational(0), a.YIntercept!.RationalValue);
    }

    [Fact]
    public void Higher_derivative_test_for_terrace_and_flat_minimum()
    {
        // x³: f'(0) = f''(0) = 0, f'''(0) = 6 ≠ 0 (odd order): saddle point
        var cubic = CurveAnalysis.AnalyzeFunction(x * x * x, x);
        var e = Assert.Single(cubic.Extrema);
        Assert.Equal(ExtremumType.SaddlePoint, e.Type);
        Assert.Equal(3, e.DerivativeOrder);
        Assert.True(Assert.Single(cubic.InflectionPoints).IsSaddlePoint);
        Assert.Single(cubic.Monotonicity);   // strictly increasing on R
        // x⁴: first non-vanishing derivative f⁽⁴⁾(0) = 24 > 0 (even order): minimum; f'' = 12x² ≥ 0, no inflection point
        var quartic = CurveAnalysis.AnalyzeFunction(Expression.Pow(x, 4), x);
        Assert.Equal(ExtremumType.LocalMinimum, Assert.Single(quartic.Extrema).Type);
        Assert.Equal(4, quartic.Extrema[0].DerivativeOrder);
        Assert.Empty(quartic.InflectionPoints);
        Assert.True(quartic.Symmetry.IsEven);
    }

    [Fact]
    public void Root_function_domain_from_the_inequality_solver()
    {
        // sqrt(4 - x²): 4 - x² ≥ 0 ⇔ -2 ≤ x ≤ 2; zeros ±2; maximum f(0) = 2
        var a = CurveAnalysis.AnalyzeFunction(Expression.Sqrt(4 - x * x), x);
        var i = Assert.Single(a.Domain.Intervals);
        Assert.Equal((new Rational(-2), true, new Rational(2), true), (R(i.Lower)!.Value, i.LowerClosed, R(i.Upper)!.Value, i.UpperClosed));
        Assert.True(a.Symmetry.IsEven);
        Assert.Equal([new Rational(-2), new Rational(2)], a.Zeros.Select(z => z.Point.RationalValue!.Value).ToArray());
        var max = Assert.Single(a.Extrema);
        Assert.Equal(ExtremumType.LocalMaximum, max.Type);
        Assert.Equal(new Rational(2), max.Y!.RationalValue);
        // f'' = -4/(4-x²)^{3/2} < 0: concave on the whole interior
        Assert.True(Assert.Single(a.Concavity).IsConcave);
    }

    [Fact]
    public void Logarithm_over_x_has_exact_maximum_at_e()
    {
        // f = ln x / x, domain x > 0; zero x = 1; f' = (1 - ln x)/x² = 0 ⇔ x = e; f(e) = 1/e
        // lim_{x→0+} = -∞ (vertical asymptote), lim_{x→∞} = 0 (L'Hôpital: (1/x)/1)
        var a = CurveAnalysis.AnalyzeFunction(Expression.Function("ln", x) / x, x);
        var i = Assert.Single(a.Domain.Intervals);
        Assert.Equal(Rational.Zero, R(i.Lower));
        Assert.Null(i.Upper);
        Assert.Equal(Rational.One, Assert.Single(a.Zeros).Point.RationalValue);
        var max = Assert.Single(a.Extrema);
        Assert.Equal(ExtremumType.LocalMaximum, max.Type);
        Assert.True(max.X!.IsExact);
        Close(RationalMath.E(40), max.X.Approximation);
        Close(1 / RationalMath.E(40), max.Y!.Approximation);
        var vertical = Assert.Single(a.Asymptotes, s => s.Type == AsymptoteType.Vertical);
        Assert.Equal(-1, vertical.RightLimit);
        var horizontal = Assert.Single(a.Asymptotes, s => s.Type == AsymptoteType.Horizontal);
        Assert.Equal(Rational.Zero, R(horizontal.Equation));
        Assert.Equal(1, horizontal.Direction);
        // f'' = (2 ln x - 3)/x³: inflection point at x = e^{3/2}
        var w = Assert.Single(a.InflectionPoints);
        Close(RationalMath.Exp(new Rational(3, 2), 40), w.X!.Approximation);
        Assert.True(a.IsExact);
    }

    [Fact]
    public void Exponential_decay_times_x()
    {
        // f = x e^{-x}: zero 0; f' = (1-x)e^{-x}: maximum (1, 1/e); f'' = (x-2)e^{-x}: inflection at 2
        // x→∞: x/e^x → 1/e^x → 0 (horizontal asymptote); x→-∞: -∞ (no asymptote)
        var a = CurveAnalysis.AnalyzeFunction(x * Expression.Exp(-x), x);
        Assert.Equal(Rational.Zero, Assert.Single(a.Zeros).Point.RationalValue);
        var max = Assert.Single(a.Extrema);
        Assert.Equal(Rational.One, max.X!.RationalValue);
        Close(1 / RationalMath.E(40), max.Y!.Approximation);
        Assert.Equal(new Rational(2), Assert.Single(a.InflectionPoints).X!.RationalValue);
        var h = Assert.Single(a.Asymptotes);
        Assert.Equal((AsymptoteType.Horizontal, 1), (h.Type, h.Direction));
    }

    [Fact]
    public void Periodic_function_is_discussed_on_one_period()
    {
        // sin 2x has the smallest period π; on [0, π]: zeros 0, π/2, π; maximum at π/4, minimum at 3π/4
        var a = CurveAnalysis.AnalyzeFunction(Expression.Sin(2 * x), x);
        Close(RationalMath.Pi(40), Value(a.Symmetry.Period!));
        Assert.True(a.Symmetry.IsOdd);
        Assert.Equal(3, a.Zeros.Count);
        Close(RationalMath.Pi(40) / 2, a.Zeros[1].Point.Approximation);
        Assert.Equal(2, a.Extrema.Count);
        Close(RationalMath.Pi(40) / 4, a.Extrema[0].X!.Approximation);
        Assert.Equal(ExtremumType.LocalMaximum, a.Extrema[0].Type);
        Assert.Equal(Rational.One, a.Extrema[0].Y!.Approximation);
        Assert.Equal(ExtremumType.LocalMinimum, a.Extrema[1].Type);
        Assert.NotNull(a.SearchInterval);
    }

    [Fact]
    public void Removable_gap_and_horizontal_asymptote()
    {
        // (x² - 1)/(x - 1) = x + 1 for x ≠ 1: gap at 1 with limit 2
        var gap = CurveAnalysis.AnalyzeFunction((x * x - 1) / (x - 1), x);
        var g = Assert.Single(gap.Gaps);
        Assert.Equal((Rational.One, new Rational(2)), (g.Point.RationalValue!.Value, g.Limit.RationalValue!.Value));
        Assert.Empty(gap.Poles);
        // 1/(x²+1): even, maximum (0, 1), horizontal asymptote y = 0, inflection points ±1/√3
        var bell = CurveAnalysis.AnalyzeFunction(1 / (x * x + 1), x);
        Assert.True(bell.Symmetry.IsEven);
        Assert.Equal(Rational.One, Assert.Single(bell.Extrema).Y!.RationalValue);
        Assert.Equal(0, Assert.Single(bell.Asymptotes).Direction);
        Assert.Equal(2, bell.InflectionPoints.Count);
        Close(1 / RationalMath.Sqrt(3, 40), bell.InflectionPoints[1].X!.Approximation);
        // f(1/√3) = 1/(1/3 + 1) = 3/4 exactly
        Assert.Equal(new Rational(3, 4), bell.InflectionPoints[1].Y!.RationalValue);
    }

    [Fact]
    public void Absolute_value_corner_is_classified_by_sign_change()
    {
        // |x² - 1|: f' does not exist at ±1 (minima, value 0); maximum at 0 with f''(0) = -2
        var a = CurveAnalysis.AnalyzeFunction(Expression.Abs(x * x - 1), x);
        Assert.Equal(3, a.Extrema.Count);
        Assert.Equal([ExtremumType.LocalMinimum, ExtremumType.LocalMaximum, ExtremumType.LocalMinimum], a.Extrema.Select(e => e.Type).ToArray());
        Assert.Equal(1, a.Extrema[0].DerivativeOrder);
    }

    [Fact]
    public void Irrational_poles_tangent_poles_and_logarithm_domain()
    {
        // 1/(x² - 2): simple poles at ±√2 (exact surds), sign change at each; horizontal asymptote y = 0
        var a = CurveAnalysis.AnalyzeFunction(1 / (x * x - 2), x);
        Assert.Equal(2, a.Poles.Count);
        Assert.Equal("\\sqrt{2}", a.Poles[1].Point.ToLatex());
        Assert.Equal(1, a.Poles[1].Order);
        Assert.True(a.Poles[1].SignChange);
        // left of √2: x² - 2 < 0 → -∞; right: +∞
        var v = a.Asymptotes.Single(s => s.Type == AsymptoteType.Vertical && s.Equation!.ToLatex() == "\\sqrt{2}");
        Assert.Equal((-1, 1), (v.LeftLimit, v.RightLimit));

        // tan x: period π, pole at π/2 inside [0, π], increasing on both pieces
        var tan = CurveAnalysis.AnalyzeFunction(Expression.Tan(x), x);
        Close(RationalMath.Pi(40), Value(tan.Symmetry.Period!));
        var pole = Assert.Single(tan.Poles);
        Close(RationalMath.Pi(40) / 2, pole.Point.Approximation);
        Assert.All(tan.Monotonicity, m => Assert.True(m.IsIncreasing));

        // ln(x² - 1): x² - 1 > 0 ⇔ x < -1 or x > 1
        var d = CurveAnalysis.Domain(Expression.Function("ln", x * x - 1), x);
        Assert.Equal(2, d.Intervals.Length);
        Assert.False(d.Contains(0));
        Assert.True(d.Contains(2) && d.Contains(-2));
    }

    [Fact]
    public void Discussion_is_reported_as_steps()
    {
        var s = Steps.Capture(() => CurveAnalysis.AnalyzeFunction(x * x / (x - 1), x));
        var titles = s.Steps.Select(st => st.Description).ToList();
        Assert.Contains("Domain", titles);
        Assert.Contains("First derivative: monotonicity and extrema", titles);
        Assert.Contains(titles, d => d.StartsWith("Local minimum"));
        Assert.Contains(titles, d => d.StartsWith("Oblique asymptote"));
    }

    [Fact]
    public void Tangent_normal_curvature_and_osculating_circle()
    {
        // y = x² at x0 = 1: tangent y = 1 + 2(x - 1) = 2x - 1, normal y = 1 - (x - 1)/2
        var tangent = CurveAnalysis.Tangent(x * x, x, 1);
        var normal = CurveAnalysis.Normal(x * x, x, 1)!;
        Assert.Equal(new Rational(5), tangent.Evaluate(EvaluationContext.Of(("x", 3))));
        Assert.Equal(Rational.Zero, normal.Evaluate(EvaluationContext.Of(("x", 3))));
        Assert.Null(CurveAnalysis.Normal(x * x, x, 0));   // horizontal tangent
        // κ = 2/(1 + 4x²)^{3/2}; at 0: κ = 2, ρ = 1/2, centre (0, 1/2)
        Assert.Equal(new Rational(2), CurveAnalysis.Curvature(x * x, x).Evaluate(EvaluationContext.Of(("x", 0))));
        var c = CurveAnalysis.OsculatingCircle(x * x, x, 0);
        Assert.Equal((Rational.Zero, new Rational(1, 2), new Rational(1, 2)), (R(c.CenterX)!.Value, R(c.CenterY)!.Value, R(c.Radius)!.Value));
        // at x0 = 1: f' = 2, f'' = 2: ξ = 1 - 2·5/2 = -4, η = 1 + 5/2 = 7/2, ρ = 5^{3/2}/2
        var c1 = CurveAnalysis.OsculatingCircle(x * x, x, 1);
        Assert.Equal((new Rational(-4), new Rational(7, 2)), (R(c1.CenterX)!.Value, R(c1.CenterY)!.Value));
        Close(RationalMath.Pow(5, new Rational(3, 2), 40) / 2, Value(c1.Radius));
        // circle of radius 2: κ = 1/2, centre (0, 0)
        var xt = 2 * Expression.Cos(t);
        var yt = 2 * Expression.Sin(t);
        Close(new Rational(1, 2), Value(CurveAnalysis.ParametricCurvature(xt, yt, t).Substitute("t", 1)));
        var circle = CurveAnalysis.ParametricOsculatingCircle(xt, yt, t, 0);
        Close(Rational.Zero, Value(circle.CenterX));
        Close(new Rational(2), Value(circle.Radius));
    }

    [Fact]
    public void Arc_lengths_exactly()
    {
        // y = x^{3/2} on [0, 4]: ∫ sqrt(1 + 9x/4) dx = (8/27)(1 + 9x/4)^{3/2} → (8/27)(10√10 - 1)
        var s = CurveAnalysis.ArcLength(Expression.Pow(x, new Rational(3, 2)), x, 0, 4);
        Assert.True(s.IsExact);
        Close(new Rational(8, 27) * (10 * RationalMath.Sqrt(10, 40) - 1), s.Value);
        // y = x²/4 - ln(x)/2: 1 + y'² = (x/2 + 1/(2x))², length on [1, 2] = [x²/4 + ln(x)/2] = 3/4 + ln(2)/2
        var s2 = CurveAnalysis.ArcLength(x * x / 4 - Expression.Function("ln", x) / 2, x, 1, 2);
        Assert.True(s2.IsExact);
        Close(new Rational(3, 4) + RationalMath.Ln(2, 40) / 2, s2.Value);
        // circle x = cos t, y = sin t on [0, 2π]: length 2π
        var c = CurveAnalysis.ParametricArcLength(Expression.Cos(t), Expression.Sin(t), t, 0, 2 * Expression.Pi);
        Close(2 * RationalMath.Pi(40), c.Value);
    }

    [Fact]
    public void Limits_by_the_algebra_of_limits()
    {
        // x e^{-x} → 0, ln x / x → 0, sqrt(x²+1) - x = 1/(sqrt(x²+1)+x) → 0
        Assert.Equal(Rational.Zero, Limits.LimitAtInfinity(x * Expression.Exp(-x), "x").Value);
        Assert.Equal(Rational.Zero, Limits.LimitAtInfinity(Expression.Function("ln", x) / x, "x").Value);
        Assert.Equal(Rational.Zero, Limits.LimitAtInfinity(Expression.Sqrt(x * x + 1) - x, "x").Value);
        // sqrt(x²+1)/x → 1 at +∞ and -1 at -∞ (leading terms |x|/x)
        Assert.Equal(Rational.One, Limits.LimitAtInfinity(Expression.Sqrt(x * x + 1) / x, "x").Value);
        Assert.Equal(Rational.NegativeOne, Limits.LimitAtInfinity(Expression.Sqrt(x * x + 1) / x, "x", -1).Value);
        // arctan x → π/2 (exact symbolic value)
        var at = Limits.LimitAtInfinity(Expression.Function("arctan", x), "x");
        Close(RationalMath.Pi(40) / 2, Value(at.Symbolic!));
        // (1 + 1/x)^x = e^{x ln(1 + 1/x)} → e
        var e = Limits.LimitAtInfinity(Expression.Pow(1 + 1 / x, x), "x");
        Assert.False(e.IsExact); // Value is a rounding of e, the exact term is Symbolic
        Close(RationalMath.E(40), Value(e.Symbolic!));
        // x sin(1/x) → 0 at 0 (bounded times 0), sin x has no limit at ∞
        Assert.Equal(Rational.Zero, Limits.Limit(x * Expression.Sin(1 / x), "x", 0).Value);
        var osc = Limits.LimitAtInfinity(Expression.Sin(x), "x");
        Assert.False(osc.Exists);
        Assert.True(osc.IsExact);
        // e^{1/x}: 0 from the left, +∞ from the right
        Assert.Equal(Rational.Zero, Limits.Limit(Expression.Exp(1 / x), "x", 0, LimitDirection.Left).Value);
        Assert.Equal(1, Limits.Limit(Expression.Exp(1 / x), "x", 0, LimitDirection.Right).Infinity);
    }
}
