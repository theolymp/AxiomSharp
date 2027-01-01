using AxiomSharp.Calculus;

namespace AxiomSharp.Docs.Tests;

/// <summary>Samples for docs/modules/calculus.md: oscillating improper integrals, transforms and series beyond the basic rules.</summary>
public class CalculusLimitsExamples
{
    private static readonly Expression x = Expression.Variable("x");

    [Fact]
    public void ParametricPowerSeries()
    {
        #region ParametricPowerSeries
        var a = Expression.Variable("a");
        var n = Expression.Variable("n");

        var thirds = SeriesAnalysis.SumCases(Expression.Pow(a, n) / (3 * n + 1), n, 0)!;  // logarithm and arctangent in a^(1/3), 0 < a < 1
        var log = SeriesAnalysis.SumCases(Expression.Pow(a, n) / n, n)!;               // -ln(1 - a) for -1 < a < 1
        var x = Expression.Sqrt(2) - 1;
        var value = SeriesAnalysis.Sum(Expression.Pow(x, n) / (n * (n + 2)), n);       // |x| < 1 is checked
        #endregion

        var digits = EvaluationContext.Empty.WithDigits(30);
        var half = new Rational(1, 2);
        var expected = RationalMath.Ln(2, 30);
        Assert.True(Rational.Abs(log.Value.Evaluate(digits.With("a", half)) - expected) < Rational.Pow(10, -20));
        Assert.Equal(2, log.Requirements.Length);
        Assert.NotNull(value);
        var at = thirds.Value.Evaluate(digits.With("a", half));
        Assert.Equal(Enumerable.Range(0, 80).Sum(k => Math.Pow(0.5, k) / (3 * k + 1)), at.ToDouble(), 12);
    }

    [Fact]
    public void DirichletIntegral()
    {
        #region DirichletIntegral
        // no elementary antiderivative, |sin x / x| is not integrable: decided by the Dirichlet test
        var r = ImproperIntegrals.Evaluate(Expression.Sin(x) / x, x, 0, null);
        // r.Convergence == Convergent, r.Reason mentions the Dirichlet test, r.Value ≈ 1.5707963268 (= π/2, 9+ digits)

        // (1 + 1/x) sin x: the factor tends to 1, so every half period contributes about ±2 (Cauchy criterion fails)
        var d = ImproperIntegrals.Evaluate((1 + 1 / x) * Expression.Sin(x), x, 1, null);   // Divergent

        // polynomial phase: u = x² turns sin x² into sin u/(2√u); ∫_0^∞ sin x² dx = √(π/8) (Fresnel)
        var fresnel = ImproperIntegrals.Evaluate(Expression.Sin(x * x), x, 0, null);
        #endregion

        Assert.Equal(Convergence.Convergent, fresnel.Convergence);
        Assert.True(Math.Abs(fresnel.Value!.Value.ToDouble() - Math.Sqrt(Math.PI / 8)) < 1e-8);
        Assert.Equal(Convergence.Convergent, r.Convergence);
        Assert.True(Math.Abs(r.Value!.Value.ToDouble() - Math.PI / 2) < 1e-9);
        Assert.Equal(Convergence.Divergent, d.Convergence);
    }

    [Fact]
    public void FourierRational()
    {
        #region FourierRational
        var t = Expression.Variable("t");
        var w = Expression.Variable("w");
        // poles e^{±iπ/4}, e^{±3iπ/4}: F(ω) = (π/√2) e^{-|ω|/√2} (cos(ω/√2) + sin(|ω|/√2))
        var F = Transforms.Fourier.Transform(1 / (1 + Expression.Pow(t, 4)), t, w);
        // F(0) = ∫ dt/(1 + t⁴) = π/√2 ≈ 2.2214414691
        #endregion

        var zero = F.Real.Evaluate(EvaluationContext.Empty.With("w", 0));
        Assert.True(Math.Abs(zero.ToDouble() - Math.PI / Math.Sqrt(2)) < 1e-12);
        Assert.Equal(Rational.Zero, F.Imaginary.Evaluate(EvaluationContext.Empty.With("w", 1)));
    }

    [Fact]
    public void FourierSeriesRational()
    {
        #region FourierSeriesRational
        var t = Expression.Variable("x");
        var a = Expression.Variable("a");
        var poisson = FourierSeries.Compute(1 / (5 - 4 * Expression.Cos(t)), "x", Expression.Pi);   // a_n = (2/3)(1/2)^n
        var log = FourierSeries.Compute(Expression.Ln(5 - 4 * Expression.Cos(t)), "x", Expression.Pi); // a_n = -2/(n 2^n)
        var letters = FourierSeries.Compute(1 / (a + Expression.Cos(t)), "x", Expression.Pi);          // needs a > 1
        #endregion

        Assert.Equal(new Rational(1, 6), poisson.A(2).Evaluate(EvaluationContext.Empty));
        Assert.Equal(new Rational(-1, 12), log.A(3).Evaluate(EvaluationContext.Empty));
        Assert.Single(letters.Conditions);
    }

    [Fact]
    public void LaurentAtInfinity()
    {
        #region LaurentAtInfinity
        var z = Expression.Variable("z");
        // (z² + 1)/(z - 2) for |z| > 2: z + 2 + 5/z + 10/z² + 20/z³ + …
        var series = ComplexAnalysis.LaurentAtInfinity((z * z + 1) / (z - 2), "z", -3, 1);
        // a polynomial of degree 3 has a pole of order 3 at ∞, e^z an essential singularity
        var cubic = ComplexAnalysis.ClassifySingularityAtInfinity(z * z * z - 1, "z");     // Pole, Order = 3
        var exp = ComplexAnalysis.ClassifySingularityAtInfinity(Expression.Exp(z), "z");   // Essential
        #endregion

        var ctx = EvaluationContext.Empty;
        Assert.Equal(new Rational(5), series.Coefficient(-1).Real.Evaluate(ctx));
        Assert.Equal(new Rational(20), series.Coefficient(-3).Real.Evaluate(ctx));
        Assert.Equal((ComplexAnalysis.SingularityKind.Pole, 3), (cubic.Kind, cubic.Order));
        Assert.Equal(ComplexAnalysis.SingularityKind.Essential, exp.Kind);
    }

    [Fact]
    public void ClosedFormSeriesAndLimits()
    {
        #region ClosedFormSeriesAndLimits
        var n = Expression.Variable("n");
        var moment = SeriesAnalysis.Sum(n * n / Expression.Pow(2, n), n);                 // 6
        var log = SeriesAnalysis.Sum(1 / (n * Expression.Pow(2, n)), n);                  // ln 2 (as -ln(1/2))
        var eta = SeriesAnalysis.Sum(Expression.Pow(-1, n + 1) / (n * n), n);             // π²/12

        var t = Expression.Variable("t");
        var reciprocal = Limits.LimitAtInfinity(t * Expression.Sin(1 / t), t, 1);         // 1
        var power = Limits.Limit(Expression.Pow(Expression.Sin(t) / t, 1 / (t * t)), t, 0); // exp(-1/6)
        #endregion

        Assert.Equal(6, moment!.Evaluate().ToDouble(), 1e-12);
        Assert.Equal(Math.Log(2), log!.Evaluate().ToDouble(), 1e-12);
        Assert.Equal(Math.PI * Math.PI / 12, eta!.Evaluate().ToDouble(), 1e-12);
        Assert.Equal(1, reciprocal.Value!.Value.ToDouble(), 1e-12);
        Assert.Equal(Math.Exp(-1.0 / 6), power.Value!.Value.ToDouble(), 1e-12);
    }

    [Fact]
    public void RationalSeriesSums()
    {
        #region RationalSeriesSums
        var n = Expression.Variable("n");
        var apery = SeriesAnalysis.Sum(1 / (n * n * n), n);                 // zeta(3) ≈ 1.2020569031595942854
        var digamma = SeriesAnalysis.Sum(1 / (n * (2 * n + 1)), n);         // 2 - 2 ln 2 (from ψ(3/2) - ψ(1))
        var shifted = SeriesAnalysis.Sum(1 / (n * n * (n + 1)), n);         // π²/6 - 1
        var quadratic = SeriesAnalysis.Sum(1 / (n * n + 1), n);             // (π coth π - 1)/2 from Im ψ(1 + i)
        var hurwitz = SeriesAnalysis.Sum(1 / ((3 * n + 1) * (3 * n + 1)), n, 0); // ψ'(1/3)/9, a sum over the pole
        #endregion

        var ctx = EvaluationContext.Empty.WithDigits(30);
        Assert.True(Math.Abs(quadratic!.Evaluate(ctx).ToDouble() - (Math.PI / Math.Tanh(Math.PI) - 1) / 2) < 1e-14);
        Assert.True(Math.Abs(apery!.Evaluate(ctx).ToDouble() - 1.2020569031595942) < 1e-15);
        Assert.True(Math.Abs(digamma!.Evaluate(ctx).ToDouble() - (2 - 2 * Math.Log(2))) < 1e-15);
        Assert.True(Math.Abs(shifted!.Evaluate(ctx).ToDouble() - (Math.PI * Math.PI / 6 - 1)) < 1e-15);
        // ψ'(1/3)/9 lies between the first term 1 and 1 + Σ_{n≥1} 1/(9n²) = 1 + π²/54
        var h = hurwitz!.Evaluate(ctx).ToDouble();
        Assert.True(h > 1 && h < 1 + Math.PI * Math.PI / 54);
    }

    [Fact]
    public void GeometricPoleSeries()
    {
        #region GeometricPoleSeries
        var n = Expression.Variable("n");
        var half = Expression.Pow(new Rational(1, 2), n);
        var logs = SeriesAnalysis.Sum(half / (n * (n + 1)), n);                              // 1 - ln 2
        var thirds = SeriesAnalysis.Sum(Expression.Pow(-1, n) / (3 * n + 1), n, 0);          // (ln 2 + π/√3)/3
        var pairs = SeriesAnalysis.Sum(1 / (n * n * n * n + 4), n);                          // (π coth π - 1)/8
        var dilog = SeriesAnalysis.Sum(half / (n * n), n);                                   // π²/12 - ln²2/2
        var beta = SeriesAnalysis.Sum(Expression.Pow(-1, n) / Expression.Pow(2 * n + 1, 3), n, 0);   // π³/32
        #endregion

        var ctx = EvaluationContext.Empty.WithDigits(30);
        Assert.True(Math.Abs(logs!.Evaluate(ctx).ToDouble() - (1 - Math.Log(2))) < 1e-15);
        Assert.True(Math.Abs(thirds!.Evaluate(ctx).ToDouble() - (Math.Log(2) + Math.PI / Math.Sqrt(3)) / 3) < 1e-15);
        Assert.True(Math.Abs(dilog!.Evaluate(ctx).ToDouble() - (Math.PI * Math.PI / 12 - Math.Log(2) * Math.Log(2) / 2)) < 1e-15);
        Assert.True(Math.Abs(beta!.Evaluate(ctx).ToDouble() - Math.Pow(Math.PI, 3) / 32) < 1e-15);
        Assert.True(Math.Abs(pairs!.Evaluate(ctx).ToDouble() - (Math.PI / Math.Tanh(Math.PI) - 1) / 8) < 1e-15);
    }

    [Fact]
    public void AlternatingPolePairSeries()
    {
        #region AlternatingPolePairSeries
        var n = Expression.Variable("n");
        var sum = SeriesAnalysis.Sum(Expression.Pow(-1, n) / (n * n + 1), n, 0);   // 1/2 + π/(2 sinh π)
        #endregion

        var value = sum!.Evaluate(EvaluationContext.Empty.WithDigits(30)).ToDouble();
        Assert.True(Math.Abs(value - (0.5 + Math.PI / (2 * Math.Sinh(Math.PI)))) < 1e-15);
    }

    [Fact]
    public void LaplaceDivisionLogPeriodic()
    {
        #region LaplaceDivisionLogPeriodic
        var t = Expression.Variable("t");
        var s = Expression.Variable("s");
        // division by t: ∫_s^∞ dσ/(σ² + 1) = π/2 - arctan s
        var si = Transforms.Laplace.Transform(Expression.Sin(t) / t, t, s);
        // ln t: -(γ + ln s)/s, written with digamma(1) = -γ
        var ln = Transforms.Laplace.Transform(Fn.Ln(t), t, s);
        // square wave of period 2: one period is 1 - u(t - 1); F = (1 - e^{-s}) / (s (1 - e^{-2s})) = 1/(s (1 + e^{-s}))
        var square = Transforms.Laplace.Periodic(1 - Transforms.Heaviside(t - 1), t, s, Expression.Constant(2));
        #endregion

        var pi = RationalMath.Pi(30);
        var one = EvaluationContext.Empty.With("s", 1);
        Assert.True(Rational.Abs(si.Evaluate(one) - pi / 4) < new Rational(1, 1_000_000_000_000));
        Assert.True(Math.Abs(ln.Evaluate(one).ToDouble() + 0.5772156649015329) < 1e-12);
        Assert.True(Rational.Abs(square.Evaluate(one) - 1 / (1 + RationalMath.Exp(-1, 30))) < new Rational(1, 1_000_000_000_000));
    }

    [Fact]
    public void LaplaceSpecialPairs()
    {
        #region LaplaceSpecialPairs
        var t = Expression.Variable("t");
        var s = Expression.Variable("s");
        // diffusion: e^{-√s}/s is the transform of erfc(1/(2√t))
        var diffusion = Transforms.Laplace.InverseTransform(Expression.Exp(-Expression.Sqrt(s)) / s, s, t);
        // e^{-2s}/√s is delayed: u(t - 2) / √(π (t - 2))
        var delayed = Transforms.Laplace.InverseTransform(Expression.Exp(-2 * s) / Expression.Sqrt(s), s, t);
        // e^{3t} sin t converges for Re s > 3
        var bound = Transforms.Laplace.ConvergenceAbscissa(Expression.Exp(3 * t) * Expression.Sin(t), t);
        #endregion

        Assert.Contains("erfc", diffusion.ToString());
        Assert.Contains("heaviside", delayed.ToString());
        var at3 = delayed.Evaluate(EvaluationContext.Empty.With("t", 3)).ToDouble();
        Assert.Equal(1 / Math.Sqrt(Math.PI), at3, 1e-12);
        Assert.Equal("3", bound!.ToString());
    }

    [Fact]
    public void FourierDampedPairs()
    {
        #region FourierDampedPairs
        var t = Expression.Variable("t");
        var w = Expression.Variable("w");
        // Gaussian times Lorentzian: two complementary error functions
        var damped = Transforms.Fourier.Transform(Expression.Exp(-(t * t)) / (t * t + 1), t, w);
        #endregion

        // at ω = 0: ∫ e^{-t²}/(t²+1) dt = π e·erfc(1)
        var erfc1 = Expression.Erfc(Expression.Constant(1)).Evaluate(EvaluationContext.Empty).ToDouble();
        var at0 = damped.Real.Evaluate(EvaluationContext.Empty.With("w", 0)).ToDouble();
        Assert.Equal(Math.PI * Math.E * erfc1, at0, 1e-10);
    }

    [Fact]
    public void EllipticSinePole()
    {
        #region EllipticSinePole
        var x = Expression.Variable("x");
        var root = Expression.Sqrt(1 - Expression.Sin(x) * Expression.Sin(x) / 2);
        // a third-kind integral with n = 1/9 plus a logarithm
        var F = (1 / ((3 + Expression.Sin(x)) * root)).Integrate(x);
        #endregion

        Assert.Contains("EllipticPi", F!.ToString());
    }

    [Fact]
    public void ApproximateLimit()
    {
        #region ApproximateLimit
        var e = Limits.LimitAtInfinity(Fn.Pow(1 + 1 / x, x), (VariableExpression)x);
        var exact = e.IsExact;                 // false: Value is a rounding of e
        var term = e.ToExpression();           // the exact term exp(1)
        #endregion

        Assert.False(exact);
        Assert.Equal("exp(1)", term.ToString());
    }
}
