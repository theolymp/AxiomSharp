using System.Numerics;
using AxiomSharp.Calculus;

namespace AxiomSharp.Docs.Tests;

/// <summary>Samples for the transform, Fourier series and residue sections of docs/modules/calculus.md.</summary>
public class TransformsExamples
{
    private static readonly Rational Tol = new(1, BigInteger.Pow(10, 20));

    private static bool Close(Rational a, Rational b) => Rational.Abs(a - b) < Tol;

    [Fact]
    public void FourierSpecialPairs()
    {
        #region FourierSpecialPairs
        var t = Expression.Variable("t");
        var w = Expression.Variable("w");

        var pulse = Transforms.Fourier.Transform(1 / Expression.Cosh(t), t, w);        // π / cosh(πω/2)
        var log = Transforms.Fourier.Transform(Expression.Ln(Expression.Abs(t)), t, w); // -π/|ω| - 2πγ δ(ω)
        #endregion

        var digits = EvaluationContext.Empty.WithDigits(30).With("w", 2);
        var expected = Math.PI / Math.Cosh(Math.PI);
        Assert.True(Math.Abs(pulse.Real.Evaluate(digits).ToDouble() - expected) < 1e-12);
        Assert.Contains("delta", log.Real.ToString());
    }

    [Fact]
    public void LaplaceRules()
    {
        #region LaplaceRules
        var t = Expression.Variable("t");
        var s = Expression.Variable("s");

        // first shifting theorem: L{e^{-t} sin 2t} = 2/((s+1)^2 + 4)
        Expression damped = Transforms.Laplace.Transform(Expression.Exp(-t) * Expression.Sin(2 * t), t, s);

        // multiplication by t: L{t sin t} = -d/ds 1/(s^2+1) = 2s/(s^2+1)^2
        Expression ramp = Transforms.Laplace.Transform(t * Expression.Sin(t), t, s);

        // a triangle wave of period 2: the distance from t to the nearest even number
        Expression triangle = Transforms.Laplace.Transform(Expression.Function("abs", t - 2 * Expression.Function("floor", (t + 1) / 2)), t, s);

        // second shifting theorem: L{u(t-1) t} = e^{-s} (s+1)/s^2
        Expression switched = Transforms.Laplace.Transform(Transforms.Heaviside(t - 1) * t, t, s);

        Rational d = damped.Evaluate(s.Is(1));          // 2/8 = 1/4
        Rational r = ramp.Evaluate(s.Is(1));            // 2/4 = 1/2
        Rational w = triangle.Evaluate(s.Is(1));        // tanh(1/2) = 0.462...
        #endregion

        Assert.Equal(new Rational(1, 4), d);
        Assert.Equal(new Rational(1, 2), r);
        Assert.Equal(0.4621171572600098, w.ToDouble(), 12);
        var e1 = RationalMath.Exp(-1, 40);
        Assert.True(Close(2 * e1, switched.Evaluate(EvaluationContext.Empty.WithDigits(40).With("s", 1))));
    }

    [Fact]
    public void LaplaceSpecialFunctions()
    {
        #region LaplaceSpecialFunctions
        var t = Expression.Variable("t");
        var s = Expression.Variable("s");

        // L{J_0(t)} = 1/sqrt(s^2+1)
        Expression bessel = Transforms.Laplace.Transform(Expression.BesselJ(0, t), t, s);

        // L{e^{-t^2}} = sqrt(pi)/2 e^{s^2/4} erfc(s/2)
        Expression gaussian = Transforms.Laplace.Transform(Expression.Exp(-t * t), t, s);

        // L{sin sqrt(t)} = sqrt(pi) e^{-1/(4s)} / (2 s^{3/2})
        Expression root = Transforms.Laplace.Transform(Expression.Sin(Expression.Sqrt(t)), t, s);

        // L{1/(t+1)} = -e^s Ei(-s), L{cos sqrt(t)} contains the imaginary error function erfi
        Expression shifted = Transforms.Laplace.Transform(1 / (t + 1), t, s);
        Expression cosine = Transforms.Laplace.Transform(Expression.Cos(Expression.Sqrt(t)), t, s);

        double b = bessel.Evaluate(s.Is(3)).ToDouble();     // 1/sqrt(10)
        #endregion

        Assert.Equal(1 / Math.Sqrt(10), b, 12);
        Assert.DoesNotContain("Integral", gaussian.GetType().Name);
        Assert.DoesNotContain("Integral", root.GetType().Name);
        Assert.Contains("Ei", shifted.ToString());
        Assert.Contains("erfi", cosine.ToString());
    }

    [Fact]
    public void FourierSeriesOfAnExponentialTimesASine()
    {
        #region FourierSeriesExponentialSine
        var x = Expression.Variable("x");

        // closed form in n; no index is resonant because of the factor e^x
        FourierSeriesResult series = FourierSeries.Compute(Expression.Exp(x) * Expression.Sin(x), x, Expression.Pi);
        Expression an = series.An!;
        Expression a1 = series.A(1);                  // -2 sinh(π)/(5π)
        Expression b1 = series.B(1);                  // 4 sinh(π)/(5π)
        #endregion

        var s = Math.Sinh(Math.PI) / Math.PI;
        Assert.NotNull(an);
        Assert.Empty(series.ResonantIndices);
        Assert.Equal(-2 * s / 5, a1.Evaluate().ToDouble(), 12);
        Assert.Equal(4 * s / 5, b1.Evaluate().ToDouble(), 12);
    }

    [Fact]
    public void FourierSeriesResonance()
    {
        #region FourierSeriesResonance
        var x = Expression.Variable("x");

        // x sin x = 1 - cos(x)/2 - 2 sum (-1)^n cos(nx)/(n^2 - 1); n = 1 is resonant
        FourierSeriesResult series = FourierSeries.Compute(x * Expression.Sin(x), x, Expression.Pi);

        var resonant = series.ResonantIndices;      // [1]
        Expression first = series.A(1);             // -1/2
        Expression second = series.A(2);            // -2/3

        Expression rectified = FourierSeries.Compute(Expression.Abs(Expression.Sin(x)), x, Expression.Pi).A0;   // 4/pi
        #endregion

        Assert.Equal([1], resonant);
        Assert.Equal(new Rational(-1, 2), first.Evaluate());
        Assert.Equal(new Rational(-2, 3), second.Evaluate());
        Assert.Equal(4 / Math.PI, rectified.Evaluate().ToDouble(), 12);
    }

    [Fact]
    public void InverseLaplace()
    {
        #region InverseLaplace
        var t = Expression.Variable("t");
        var s = Expression.Variable("s");

        // complex poles s = -1 ± 2i:  (s+3)/(s^2+2s+5) -> e^{-t} cos 2t + e^{-t} sin 2t
        Expression damped = Transforms.Laplace.InverseTransform((s + 3) / (s * s + 2 * s + 5), s, t);

        // double pole at s = -1:  1/(s+1)^3 -> t^2 e^{-t}/2
        Expression repeated = Transforms.Laplace.InverseTransform(1 / Expression.Pow(s + 1, 3), s, t);

        // double complex poles ±i (resonance):  s/(s^2+1)^2 -> t sin t / 2
        Expression resonance = Transforms.Laplace.InverseTransform(s / Expression.Pow(s * s + 1, 2), s, t);

        string latex = repeated.ToLatex();              // \frac{t^{2} \cdot e^{-t}}{2}
        #endregion

        Assert.Equal("\\frac{t^{2} \\cdot e^{-t}}{2}", latex);
        var ctx = EvaluationContext.Empty.WithDigits(40).With("t", 1);
        var expected = RationalMath.Exp(-1, 40) * (RationalMath.Cos(2, 40) + RationalMath.Sin(2, 40));
        Assert.True(Close(expected, damped.Evaluate(ctx)));
        Assert.True(Close(RationalMath.Sin(1, 40) / 2, resonance.Evaluate(ctx)));
    }

    [Fact]
    public void InverseLaplaceCubic()
    {
        #region InverseLaplaceCubic
        var t = Expression.Variable("t");
        var s = Expression.Variable("s");

        // s^3 - 2 is irreducible over Q: real root 2^{1/3} (Cardano) and a complex pair;
        // f(t) = sum over the roots rho of e^{rho t} / (3 rho^2)
        Expression f = Transforms.Laplace.InverseTransform(1 / (Expression.Pow(s, 3) - 2), s, t);

        // three real roots (trigonometric form): s^3 - 3s + 1
        Expression g = Transforms.Laplace.InverseTransform(1 / (Expression.Pow(s, 3) - 3 * s + 1), s, t);
        #endregion

        // f solves f''' = 2f with f(0) = f'(0) = 0, f''(0) = 1
        var f2 = f.Differentiate("t").Differentiate("t");
        Assert.True(Close(Rational.Zero, f.Evaluate(EvaluationContext.Empty.WithDigits(40).With("t", 0))));
        Assert.True(Close(Rational.One, f2.Evaluate(EvaluationContext.Empty.WithDigits(40).With("t", 0))));
        var ctx = EvaluationContext.Empty.WithDigits(40).With("t", 1);
        Assert.True(Close(2 * f.Evaluate(ctx), f2.Differentiate("t").Evaluate(ctx)));
        // g solves g''' - 3g' + g = 0
        var g1 = g.Differentiate("t");
        Assert.True(Close(Rational.Zero, g1.Differentiate("t").Differentiate("t").Evaluate(ctx) - 3 * g1.Evaluate(ctx) + g.Evaluate(ctx)));
    }

    [Fact]
    public void ResiduesWithCoefficients()
    {
        #region ResiduesWithCoefficients
        var (z, a, b) = (Expression.Variable("z"), Expression.Variable("a"), Expression.Variable("b"));
        var (r2, i) = (Expression.Sqrt(2), Expression.Variable("i"));

        var surd = ComplexAnalysis.ResidueCalculus.Residues(1 / ((z - r2) * (z * z - 2)), z);    // ∓1/8 at ±√2
        var gauss = ComplexAnalysis.ResidueCalculus.Residues(1 / ((z - i) * (z - 1)), z);        // ∓(1 + i)/2
        var letters = ComplexAnalysis.ResidueCalculus.Residues(1 / ((z - a) * (z - b)), z);     // ±1/(a - b)
        var series = ComplexAnalysis.Laurent(1 / (z - r2), z, ComplexOf<Rational>.Zero, 0, 2);   // -1/√2 - z/2 - ...
        #endregion

        Assert.Equal([1, 2], surd.Select(p => p.Order).Order());
        Assert.Equal(2, gauss.Count);
        Assert.Equal(2, letters.Count);
        Assert.Equal(new Rational(-1, 2), series.Coefficient(1).Real.Evaluate());
    }

    [Fact]
    public void LaplaceIntegralsAndPeriodic()
    {
        #region LaplaceIntegralsAndPeriodic
        var (s, t) = (Expression.Variable("s"), Expression.Variable("t"));

        var si = Transforms.Laplace.Transform(Expression.Function("Si", t), t, s);                  // arctan(1/s)/s
        var erfc = Transforms.Laplace.Transform(Expression.Function("erfc", 1 / Expression.Sqrt(t)), t, s);   // e^{-2√s}/s
        var rectified = Transforms.Laplace.Transform(Expression.Abs(Expression.Sin(t)), t, s);      // coth(πs/2)/(s² + 1)
        var stairs = Transforms.Laplace.Transform(Expression.Floor(t), t, s);                       // 1/(s (e^s - 1))
        #endregion

        double At1(Expression f) => f.Evaluate(EvaluationContext.Empty.WithDigits(30).With("s", (Rational)1)).ToDouble();
        Assert.Equal(Math.PI / 4, At1(si), 12);
        Assert.Equal(Math.Exp(-2), At1(erfc), 12);
        Assert.Equal(1 / Math.Tanh(Math.PI / 2) / 2, At1(rectified), 12);
        Assert.Equal(1 / (Math.E - 1), At1(stairs), 12);
    }

    [Fact]
    public void ParametersInTransforms()
    {
        #region ParametersInTransforms
        var (s, t, z, n) = (Expression.Variable("s"), Expression.Variable("t"), Expression.Variable("z"), Expression.Variable("n"));
        var (a, b) = (Expression.Variable("a"), Expression.Variable("b"));

        var decay = Transforms.Laplace.InverseTransform(b / (s + a), s, t);             // b e^{-at}
        var power = Transforms.ZTransform.InverseTransform(z / (z - a), z, n);          // a^n

        var cases = Transforms.Laplace.InverseCases(1 / (s * s + a), s, t);             // sin for a > 0, sinh for a < 0, t for a = 0
        var oscillation = cases.For(a.Is(4));                                           // sin(2t)/2

        var poles = ComplexAnalysis.ResidueCalculus.ResidueCases(1 / (z * z + a), z);   // ±i√a or ±√(-a)
        var residue = poles.For(a.Is(-4))[0].Residue;                                   // at z = 2: 1/4

        var i = Expression.Variable("i");                                               // the imaginary unit
        var meeting = ComplexAnalysis.ResidueCalculus.ResidueCases(1 / ((z - i * a) * (z - i)), z);
        var order = meeting.For(a.Is(1))[0].Order;                                      // a double pole for a = 1
        #endregion

        Assert.Equal((b * Expression.Exp(-a * t)).Tidy(), decay);
        Assert.Equal(Expression.Pow(a, n), power);
        Assert.Equal(3, cases.Count);
        Assert.Equal((Expression.Sin(2 * t) / 2).Tidy(), oscillation);
        Assert.Equal(new Rational(1, 4), residue.Real.Evaluate());
        Assert.Equal((2, 2), (meeting.Count, order));
    }

    [Fact]
    public void LaplaceInitialValueProblem()
    {
        #region LaplaceInitialValueProblem
        var t = Expression.Variable("t");

        // y'' + y = sin t,  y(0) = 0, y'(0) = 0   (coefficients a0, a1, a2 of y, y', y'')
        var run = Steps.Capture(() =>
            Transforms.Laplace.SolveInitialValueProblem([1, 0, 1], Expression.Sin(t), [0, 0], t));

        LaplaceSolution result = run.Value;
        Expression y = result.Solution;                 // sin t / 2 - t cos t / 2
        bool verified = result.Verified;                // substituted back into the equation
        Derivation steps = run.Steps;                   // transform, Y(s), poles, partial fractions, inverse
        #endregion

        Assert.True(verified);
        Assert.Equal("\\frac{\\sin t}{2} - \\frac{t \\cdot \\cos t}{2}", y.ToLatex());
        Assert.Contains(steps, step => step.Description.StartsWith("Partial fraction decomposition"));
    }

    [Fact]
    public void FourierSeriesSquareWave()
    {
        #region FourierSeriesSquareWave
        var x = Expression.Variable("x");

        // square wave sgn x on [-π, π]
        FourierSeriesResult square = FourierSeries.Compute(new FunctionExpression("sgn", x), "x", Expression.Pi);
        Expression bn = square.Bn!;                     // 2(1 - (-1)^n)/(π n)
        Expression b3 = square.B(3);                    // 4/(3π)
        Expression s3 = square.PartialSum(3);           // (4/π) sin x + (4/(3π)) sin 3x

        // sawtooth x and |x| on [-π, π]
        Expression sawtooth = FourierSeries.Compute(x, "x", Expression.Pi).Bn!;           // -2(-1)^n/n
        Expression triangle = FourierSeries.Compute(Expression.Abs(x), "x", Expression.Pi).An!;

        // Parseval: (1/π)∫ f^2 dx = 2 against a_0^2/2 + Σ (a_n^2 + b_n^2)
        ParsevalCheck parseval = square.Parseval(100);
        #endregion

        Assert.Equal("\\frac{2 \\cdot \\left(1 - \\left(-1\\right)^{n}\\right)}{\\pi \\cdot n}", bn.ToLatex());
        Assert.Equal("\\frac{4}{3 \\pi}", b3.ToLatex());
        Assert.Equal(new Rational(2, 3), sawtooth.Evaluate(("n", 3)));
        var pi = RationalMath.Pi(40);
        Assert.True(Close(-4 / (9 * pi), triangle.Evaluate(EvaluationContext.Empty.WithDigits(40).With("n", 3))));
        Assert.Equal(new Rational(2), parseval.MeanSquare);
        Assert.True(parseval.Remainder > 0 && parseval.Remainder < new Rational(2, 100));
        Assert.Contains("\\sin\\left(3 x\\right)", s3.ToLatex());
    }

    [Fact]
    public void FourierTransformPairs()
    {
        #region FourierTransformPairs
        var t = Expression.Variable("t");
        var w = Expression.Variable("w");

        // e^{-2|t|} -> 4/(4 + ω^2)
        ComplexExpression decay = Transforms.Fourier.Transform(Expression.Exp(-2 * Expression.Abs(t)), t, w);

        // one-sided exponential u(t) e^{-t} -> 1/(1 + iω) = (1 - iω)/(1 + ω^2)
        ComplexExpression oneSided = Transforms.Fourier.Transform(Transforms.Heaviside(t) * Expression.Exp(-t), t, w);

        // Gaussian e^{-t^2} -> √π e^{-ω^2/4}; inverse by duality gives e^{-t^2} back
        ComplexExpression gauss = Transforms.Fourier.Transform(Expression.Exp(-(t * t)), t, w);
        ComplexExpression back = Transforms.Fourier.InverseTransform(gauss, w, t);

        ComplexOf<Rational> atOne = oneSided.Evaluate(w.Is(1));     // 1/2 - i/2
        #endregion

        Assert.Equal(new Rational(4, 5), decay.Real.Evaluate(w.Is(1)));
        Assert.Equal(new ComplexOf<Rational>(new Rational(1, 2), new Rational(-1, 2)), atOne);
        var ctx = EvaluationContext.Empty.WithDigits(40).With("t", 1);
        Assert.True(Close(RationalMath.Exp(-1, 40), back.Real.Evaluate(ctx)));
    }

    [Fact]
    public void ZTransformDifferenceEquation()
    {
        #region ZTransformDifferenceEquation
        var n = Expression.Variable("n");
        var z = Expression.Variable("z");

        // table and rules: Z{n} = z/(z-1)^2, Z{sin(πn/2)} = z/(z^2+1)
        Expression ramp = Transforms.ZTransform.Transform(n, n, z);
        Expression sine = Transforms.ZTransform.Transform(Expression.Sin(Expression.Pi * n / 2), n, z);

        // inverse by partial fractions of F(z)/z: z/((z-1)(z-2)) -> 2^n - 1
        Expression f = Transforms.ZTransform.InverseTransform(z / ((z - 1) * (z - 2)), z, n);

        // Fibonacci: y[n+2] - y[n+1] - y[n] = 0, y[0] = 0, y[1] = 1 (Binet's formula with √5)
        ZSolution fib = Transforms.ZTransform.SolveDifferenceEquation([-1, -1, 1], Expression.Constant(0), [0, 1], n);
        #endregion

        Assert.Equal(new Rational(2), ramp.Evaluate(z.Is(2)));
        Assert.Equal(new Rational(2, 5), sine.Evaluate(z.Is(2)));
        Assert.Equal(new Rational(7), f.Evaluate(n.Is(3)));
        Assert.True(fib.Verified);
        Assert.True(Close(55, fib.Solution.Evaluate(EvaluationContext.Empty.WithDigits(40).With("n", 10))));
    }

    [Fact]
    public void ResidueIntegrals()
    {
        #region ResidueIntegrals
        var z = Expression.Variable("z");
        var x = Expression.Variable("x");

        // residue at a double pole: Res_{z=i} 1/(z^2+1)^2 = -i/4
        ComplexOf<Rational> res = ComplexAnalysis.ResidueCalculus.Residue(1 / Expression.Pow(z * z + 1, 2), "z", new ComplexOf<Rational>(0, 1));

        // ∮_{|z|=1} e^z/z^3 dz = 2πi · 1/2 = πi
        ComplexExpression loop = ComplexAnalysis.ResidueCalculus.ContourIntegral(Expression.Exp(z) / Expression.Pow(z, 3), "z", ComplexOf<Rational>.Zero, 1);

        // real integrals over (-∞, ∞)
        Expression a = ComplexAnalysis.ResidueCalculus.RealIntegral(1 / (1 + x * x), "x");               // π
        Expression b = ComplexAnalysis.ResidueCalculus.RealIntegral(1 / (1 + Expression.Pow(x, 4)), "x"); // √2 π / 2
        Expression c = ComplexAnalysis.ResidueCalculus.FourierIntegral(1 / (1 + x * x), "x", 1).Real;  // ∫ cos x/(1+x^2) dx = π/e
        #endregion

        Assert.Equal(new ComplexOf<Rational>(0, new Rational(-1, 4)), res);
        Assert.Equal(Expression.Pi, a);
        Assert.Equal("\\frac{\\sqrt{2} \\cdot \\pi}{2}", b.ToLatex());
        Assert.Equal("\\pi \\cdot e^{-1}", c.ToLatex());
        Assert.Equal("\\pi", loop.Imaginary.ToLatex());
    }

    [Fact]
    public void ElementaryResidues()
    {
        #region ElementaryResidues
        var z = Expression.Variable("z");
        var sin = Expression.Function("sin", z);

        // poles of 1/sin z inside |z| = 4: 0 and ±π with residues 1, -1, -1
        var poles = ComplexAnalysis.ResidueCalculus.Residues(1 / sin, z, ComplexOf<Rational>.Zero, 4);
        ComplexExpression around = ComplexAnalysis.ResidueCalculus.ContourIntegral(1 / sin, "z", ComplexOf<Rational>.Zero, 4); // -2πi

        // z/(e^z - 1) is regular at 0; the nearest singularities are ±2πi
        Expression? r = ComplexAnalysis.ComplexSeries.RadiusOfConvergence(z / (Expression.Exp(z) - 1), z, ComplexOf<Rational>.Zero);
        #endregion

        Assert.Equal(3, poles.Count);
        Assert.Equal(-2 * Math.PI, around.Imaginary.Evaluate().ToDouble(), 12);
        Assert.Equal(2 * Math.PI, r!.Evaluate().ToDouble(), 12);
    }

    [Fact]
    public void FourierSeriesExponential()
    {
        #region FourierSeriesExponential
        var x = Expression.Variable("x");

        // e^x on [-1, 1]: a_n = (-1)^n (e - 1/e)/(1 + n²π²) in closed form (complex exponential λ = 1 + inπ)
        FourierSeriesResult series = FourierSeries.Compute(Expression.Exp(x), "x", 1);
        Expression an = series.An!;
        Expression a2 = series.A(2);                          // (e - 1/e)/(1 + 4π²)

        // inverse Laplace transform with a coefficient in Q(√2): 1/(s - √2) -> e^{√2 t}
        var s = Expression.Variable("s");
        var t = Expression.Variable("t");
        Expression f = Transforms.Laplace.InverseTransform(1 / (s - Expression.Sqrt(2)), s, t);
        #endregion

        var ctx = EvaluationContext.Empty.WithDigits(40);
        var pi = RationalMath.Pi(40);
        var sinh2 = RationalMath.Exp(1, 40) - RationalMath.Exp(-1, 40);
        Assert.True(Close(sinh2 / (1 + 4 * pi * pi), a2.Evaluate(ctx)));
        Assert.True(Close(-sinh2 / (1 + pi * pi), an.Evaluate(ctx.With("n", 1))));
        Assert.True(Close(RationalMath.Exp(RationalMath.Sqrt(2, 40), 40), f.Evaluate(ctx.With("t", 1))));
    }

    [Fact]
    public void FourierFurtherPairs()
    {
        #region FourierFurtherPairs
        var t = Expression.Variable("t");
        var w = Expression.Variable("w");

        ComplexExpression hat = Transforms.Fourier.Transform(Expression.Abs(t), t, w);                  // -2/w^2
        ComplexExpression band = Transforms.Fourier.Transform(Expression.Sin(t) / t, t, w);             // π for |w| < 1, else 0
        ComplexExpression shifted = Transforms.Fourier.Transform(Expression.Cos(2 * t) / (1 + t * t), t, w);
        #endregion

        var at = EvaluationContext.Empty.WithDigits(30).With("w", new Rational(1, 2));
        Assert.Equal(-8.0, hat.Real.Evaluate(at).ToDouble(), 12);
        Assert.Equal(Math.PI, band.Real.Evaluate(at).ToDouble(), 12);
        Assert.Equal(Math.PI / 2 * (Math.Exp(-1.5) + Math.Exp(-2.5)), shifted.Real.Evaluate(at).ToDouble(), 12);
    }
}
