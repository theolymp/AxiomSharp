using AxiomSharp.Calculus;

namespace AxiomSharp.Docs.Tests;

/// <summary>Samples for the partial differential equation, Sturm–Liouville and Frobenius sections of docs/modules/calculus.md.</summary>
public class PdeExamples
{
    private static Rational Value(Expression e, params (string, Rational)[] values)
    {
        var ctx = EvaluationContext.Empty.WithDigits(40);
        foreach (var (k, v) in values)
        {
            ctx = ctx.With(k, v);
        }

        return e.Evaluate(ctx);
    }

    private static bool Close(Rational a, Rational b, int digits = 12) => Rational.Abs(a - b) < Rational.Pow(10, -digits);

    [Fact]
    public void TimeDependentData()
    {
        #region TimeDependentData
        var (x, t) = (Expression.Variable("x"), Expression.Variable("t"));
        var fixedEnd = EndCondition.Dirichlet(0);

        // u_t = u_xx + e^{-t} sin x from rest: the forcing is resonant, u = t e^{-t} sin x
        SeparatedSolution heated = BoundaryValueProblems.HeatEquation(0, x, t, 1, Expression.Pi, fixedEnd, fixedEnd,
            source: Expression.Exp(-t) * Expression.Sin(x), terms: 2);

        // a string whose left end is moved: u(0, t) = sin t, u(π, t) = 0
        SeparatedSolution shaken = BoundaryValueProblems.WaveEquation(0, 0, x, t, 1, Expression.Pi,
            EndCondition.Dirichlet(Expression.Sin(t)), fixedEnd, terms: 3);
        #endregion

        var one = Rational.One;
        Assert.True(Close(RationalMath.Exp(-one, 40) * RationalMath.Sin(one, 40), Value(heated.PartialSum, ("x", one), ("t", one))));
        Assert.True(Close(RationalMath.Sin(one, 40), Value(shaken.PartialSum, ("x", 0), ("t", one))));
    }

    [Fact]
    public void PoissonEquation()
    {
        #region PoissonEquation
        var (x, y) = (Expression.Variable("x"), Expression.Variable("y"));
        var (r, theta) = (Expression.Variable("r"), Expression.Variable("θ"));

        // Δu = -2 sin x on [0, π] × [0, 1] with u = 0 on the boundary
        SeparatedSolution plate = BoundaryValueProblems.PoissonRectangle(-2 * Expression.Sin(x), 0, 0, 0, 0,
            x, y, Expression.Pi, 1, terms: 3);

        // Δu = 4 in the unit disk, u(1, θ) = sin θ: u = r² - 1 + r sin θ
        SeparatedSolution disk = BoundaryValueProblems.PoissonDisk(4, Expression.Sin(theta), theta, r, 1, terms: 3);
        #endregion

        var one = Rational.One;
        var half = new Rational(1, 2);
        Rational Sinh(Rational v) => (RationalMath.Exp(v, 40) - RationalMath.Exp(-v, 40)) / 2;
        Assert.True(Close((2 - 4 * Sinh(half) / Sinh(one)) * RationalMath.Sin(one, 40), Value(plate.PartialSum, ("x", one), ("y", half))));
        Assert.True(Close(half * half - 1 + half * RationalMath.Sin(one, 40), Value(disk.PartialSum, ("r", half), ("θ", one))));
    }

    [Fact]
    public void EqualRobinHeat()
    {
        #region EqualRobinHeat
        var x = Expression.Variable("x");
        var t = Expression.Variable("t");

        // u_t = u_xx, u_x - u = t at x = 0 and = 1 at x = 1, u(x, 0) = 0
        var cooling = new RobinCondition(-1, 1);
        var u = BoundaryValueProblems.HeatEquation(Expression.Constant(new Rational(0)), x, t, Expression.Constant(new Rational(1)),
            1, cooling, cooling, (t, Expression.Constant(new Rational(1))), terms: 3);
        #endregion

        var boundary = u.PartialSum.Differentiate("x") - u.PartialSum;
        Assert.True(Close(Value(boundary, ("x", 0), ("t", new Rational(1, 2))), new Rational(1, 2)));
        Assert.True(Close(Value(boundary, ("x", 1), ("t", new Rational(1, 2))), 1));
    }

    [Fact]
    public void EqualRobinWave()
    {
        #region EqualRobinWave
        var x = Expression.Variable("x");
        var t = Expression.Variable("t");

        // u_tt = u_xx, u_x - u = t at x = 0 and = 1 at x = 1, u(x, 0) = u_t(x, 0) = 0
        var cooling = new RobinCondition(-1, 1);
        var u = BoundaryValueProblems.WaveEquation(0, 0, x, t, 1, 1, cooling, cooling, (t, 1), terms: 3);
        #endregion

        var boundary = u.PartialSum.Differentiate("x") - u.PartialSum;
        Assert.True(Close(Value(boundary, ("x", 0), ("t", new Rational(1, 2))), new Rational(1, 2)));
        Assert.True(Close(Value(boundary, ("x", 1), ("t", new Rational(1, 2))), 1));
    }

    [Fact]
    public void UnequalRobinHeat()
    {
        #region UnequalRobinHeat
        // u_t = u_xx on [0, 1], u_x - u = sin t at x = 0, u_x + 2u = 1 + t at x = 1, u(x, 0) = 1
        Expression x = Expression.Variable("x"), t = Expression.Variable("t");
        var solution = BoundaryValueProblems.HeatEquation(1, x, t, 1, 1, new RobinCondition(-1, 1), new RobinCondition(2, 1),
            (Expression.Sin(t), 1 + t), source: null, terms: 4, digits: 15);

        var lowest = solution.Spectrum.Eigenpairs[0];        // Eigenvalue ± ErrorBound
        var u = solution.Solution.PartialSum;                // lifting + 4 modes, coefficients approximate
        #endregion

        Assert.Equal(4, solution.Spectrum.Eigenpairs.Count);
        Assert.True(lowest.ErrorBound <= Rational.Pow(10, -15));
        // the end condition holds term by term
        var left = (u.Differentiate("x") - u).Substitute("x", Expression.Constant(0)).Substitute("t", Expression.Constant(1));
        Assert.Equal(Math.Sin(1), left.Evaluate(EvaluationContext.Empty.WithDigits(40)).ToDouble(), 9);
    }

    [Fact]
    public void CauchyEulerMixedEnds()
    {
        #region CauchyEulerMixedEnds
        // (x³y')' + λxy = 0 on [1, 2], y(1) = 0, y'(2) = 0: λ = k² + 1 with θ cos θ = (ln 2) sin θ, θ = k ln 2
        var spectrum = BoundaryValueProblems.SturmLiouvilleCauchyEuler(Expression.Variable("x"), 1, 2,
            BoundaryCondition.Dirichlet, BoundaryCondition.Neumann, alpha: 3, c: 0, count: 3, digits: 12);

        var first = spectrum.Eigenpairs[0];    // Eigenvalue ± ErrorBound
        #endregion
        double theta = Math.Sqrt(first.Eigenvalue.ToDouble() - 1) * Math.Log(2);
        Assert.Equal(theta * Math.Cos(theta), Math.Log(2) * Math.Sin(theta), 9);
        Assert.True(first.ErrorBound.ToDouble() < 1e-10);
    }

    [Fact]
    public void SturmLiouvilleBasisExample()
    {
        #region SturmLiouvilleBasis
        var x = Expression.Variable("x");

        // -y'' = λy, y(0) = y(2) = 0: y_n = sin(nπx/2), already of norm one
        var sine = BoundaryValueProblems.SturmLiouvilleBasis(x, 2, BoundaryCondition.Dirichlet, BoundaryCondition.Dirichlet, 3);
        IReadOnlyList<Expression> c = sine.Coefficients(x);        // 4/π, -2/π, 4/(3π)

        // x^2 y'' + x y' + λ y = 0 on [1, 2]: λ_n = (nπ/ln 2)^2
        var euler = BoundaryValueProblems.SturmLiouvilleCauchyEuler(x, 1, 2, BoundaryCondition.Dirichlet, BoundaryCondition.Dirichlet, count: 2);
        Expression partial = euler.Expansion(x);
        #endregion

        Assert.True(Close(Value(c[0]), 4 / RationalMath.Pi(40)));
        Assert.True(Close(Value(c[1]), -2 / RationalMath.Pi(40)));
        Assert.True(Close(Value(partial, ("x", 1)), 0));
    }

    [Fact]
    public void InhomogeneousBoundaryValues()
    {
        #region InhomogeneousBoundaryValues
        var (x, t) = (Expression.Variable("x"), Expression.Variable("t"));

        // u_t = u_xx on [0, π], u(0, t) = 1, u(π, t) = 3, u(x, 0) = 1 + 2x/π + sin x:
        // steady state w = 1 + 2x/π, transient v(x, 0) = sin x, so u = 1 + 2x/π + e^{-t} sin x
        SeparatedSolution heat = BoundaryValueProblems.HeatEquation(1 + 2 * x / Expression.Pi + Expression.Sin(x), x, t, 1, Expression.Pi,
            EndCondition.Dirichlet(1), EndCondition.Dirichlet(3));
        Expression steady = heat.Particular!;                  // 1 + 2x/π

        // u(0, t) = 0, u_x(π, t) = 0 (mixed): eigenfunctions sin((2n-1)x/2), c_n = 32/(π(2n-1)³) for f = x(2π - x)
        SeparatedSolution mixed = BoundaryValueProblems.HeatEquation(x * (2 * Expression.Pi - x), x, t, 1, Expression.Pi,
            EndCondition.Dirichlet(0), EndCondition.Neumann(0), 3);

        // free ends u_x = 0 for the string, u(x, 0) = cos x, u_t(x, 0) = 1: u = t + cos t cos x
        SeparatedSolution wave = BoundaryValueProblems.WaveEquation(Expression.Cos(x), 1, x, t, 1, Expression.Pi,
            EndCondition.Neumann(0), EndCondition.Neumann(0), 2);

        // d'Alembert on the line: f = sin x, g = 0, c = 2 gives u = (sin(x - 2t) + sin(x + 2t))/2
        Expression travelling = BoundaryValueProblems.DAlembert(Expression.Sin(x), 0, x, t, 2);
        #endregion

        var pi = RationalMath.Pi(40);
        Assert.True(Close(2, Value(steady, ("x", pi / 2))));
        Assert.True(Close(1 + 2 * new Rational(1, 3) / pi + RationalMath.Exp(-1, 40) * RationalMath.Sin(new Rational(1, 3), 40),
            Value(heat.PartialSum, ("x", new Rational(1, 3)), ("t", 1))));
        Assert.True(Close(32 / pi, Value(mixed.GeneralTerm!, ("n", 1), ("t", 0), ("x", pi))));
        Assert.True(Close(2 + RationalMath.Cos(2, 40) * RationalMath.Cos(1, 40), Value(wave.PartialSum, ("x", 1), ("t", 2))));
        Assert.True(Close(RationalMath.Sin(1, 40) * RationalMath.Cos(2, 40), Value(travelling, ("x", 1), ("t", 1))));
    }

    [Fact]
    public void LaplaceRectangleAndDisk()
    {
        #region LaplaceRectangleAndDisk
        var (x, y) = (Expression.Variable("x"), Expression.Variable("y"));
        var (r, theta) = (Expression.Variable("r"), Expression.Variable("θ"));

        // [0, π]×[0, π] with u(x, 0) = sin x, u(0, y) = sin y and 0 on the other sides:
        // u = sinh(π - y)/sinh π · sin x + sinh(π - x)/sinh π · sin y
        SeparatedSolution rectangle = BoundaryValueProblems.LaplaceRectangle(
            bottom: Expression.Sin(x), top: 0, left: Expression.Sin(y), right: 0, x, y, Expression.Pi, Expression.Pi, 2);

        // disk of radius 2 with u(2, θ) = 1 + cos θ + sin 2θ: u = 1 + (r/2) cos θ + (r/2)² sin 2θ
        SeparatedSolution disk = BoundaryValueProblems.LaplaceDisk(1 + Expression.Cos(theta) + Expression.Sin(2 * theta), theta, r, 2, 3);
        Expression centre = disk.Particular!;                  // 1, the mean of the boundary values
        #endregion

        var pi = RationalMath.Pi(40);
        var sinhPi = RationalMath.Sinh(pi, 40);
        Assert.True(Close(RationalMath.Sinh(pi - new Rational(1, 2), 40) / sinhPi * RationalMath.Sin(1, 40)
                          + RationalMath.Sinh(pi - 1, 40) / sinhPi * RationalMath.Sin(new Rational(1, 2), 40),
            Value(rectangle.PartialSum, ("x", 1), ("y", new Rational(1, 2)))));
        Assert.True(Close(1, Value(centre)));
        Assert.True(Close(1 + RationalMath.Cos(1, 40) / 2 + RationalMath.Sin(2, 40) / 4, Value(disk.PartialSum, ("r", 1), ("θ", 1))));
    }

    [Fact]
    public void CertifiedEigenvalues()
    {
        #region CertifiedEigenvalues
        var x = Expression.Variable("x");

        // Mathieu's equation y'' + (λ - 2 cos 2x) y = 0 with y(0) = y(π) = 0
        var mathieu = BoundaryValueProblems.SturmLiouvilleCertified(x, 0, Expression.Pi, RobinCondition.Dirichlet, RobinCondition.Dirichlet,
            count: 2, q: -2 * Expression.Cos(2 * x));

        // -(x² y')' = λ y on [1, 2]: λ₁ = (π/ln 2)² + 1/4
        var euler = BoundaryValueProblems.SturmLiouvilleCertified(x, 1, 2, RobinCondition.Dirichlet, RobinCondition.Dirichlet, count: 1, p: x * x);
        var (lower, upper) = (euler[0].Lower, euler[0].Upper);     // proven: lower ≤ λ₁ ≤ upper
        var tube = euler[0].EigenfunctionBounds;                      // proven (x, lower, upper) of y with y(1) = 0, y'(1) = -1
        #endregion

        // y = -sin(k ln x)/(k √x) with k = π/ln 2 has y(1) = 0 and y'(1) = -1
        double k = Math.PI / Math.Log(2);
        Assert.All(tube, p => Assert.InRange(-Math.Sin(k * Math.Log(p.X)) / (k * Math.Sqrt(p.X)), p.Lower, p.Upper));

        Assert.Equal(-0.1102488169920971, mathieu[0].Eigenvalue.ToDouble(), 1e-8);
        Assert.Equal(3.9170247729984711, mathieu[1].Eigenvalue.ToDouble(), 1e-7);
        double exact = Math.Pow(Math.PI / Math.Log(2), 2) + 0.25;
        Assert.True(lower.ToDouble() <= exact && exact <= upper.ToDouble() && euler[0].ErrorBound < new Rational(1, 1_000_000));
    }

    [Fact]
    public void InfiniteIntervalEigenvalues()
    {
        #region InfiniteIntervalEigenvalues
        var x = Expression.Variable("x");

        // the harmonic oscillator -y'' + x² y = λy on the whole line (null: an infinite end)
        var oscillator = BoundaryValueProblems.SturmLiouvilleCertified(x, null, null, RobinCondition.Bounded, RobinCondition.Bounded, count: 3, q: -x * x);
        #endregion

        // Hermite functions: λ_n = 2n - 1
        for (int n = 1; n <= 3; n++)
        {
            Assert.Equal(2 * n - 1, oscillator[n - 1].Eigenvalue.ToDouble(), 1e-7);
        }
    }

    [Fact]
    public void NearContinuousSpectrum()
    {
        #region NearContinuousSpectrum
        var x = Expression.Variable("x");

        // the well -y'' - 6.005001 sech²(x) y = λy: three bound states below the continuous spectrum [0, ∞)
        var well = BoundaryValueProblems.SturmLiouvilleCertified(x, null, null, RobinCondition.Bounded, RobinCondition.Bounded,
            count: 4, q: new Rational(6005001, 1000000) / Expression.Pow(Fn.Cosh(x), 2));
        #endregion

        // ν(ν + 1) = 6.005001 for ν = 2.001; the bound states are -(ν - n)² for n = 0, 1, 2
        Assert.Equal(3, well.Count);
        Assert.Equal(-4.004001, well[0].Eigenvalue.ToDouble(), 1e-7);
        Assert.Equal(-1.002001, well[1].Eigenvalue.ToDouble(), 1e-7);
        Assert.Equal(-0.000001, well[2].Eigenvalue.ToDouble(), 1e-9);
        Assert.True(well[2].Upper < 0);
    }

    [Fact]
    public void PeriodicCertifiedEigenvalues()
    {
        #region PeriodicCertifiedEigenvalues
        var x = Expression.Variable("x");

        // Mathieu's equation y'' + (λ - 2 cos 2x) y = 0 with period π: y(0) = y(π), y'(0) = y'(π)
        var mathieu = BoundaryValueProblems.SturmLiouvillePeriodicCertified(x, 0, Expression.Pi, count: 3, q: -2 * Expression.Cos(2 * x));
        #endregion

        // the characteristic values a₀, b₂ and a₂ of Mathieu's equation for q = 1
        Assert.Equal(-0.4551386041, mathieu[0].Eigenvalue.ToDouble(), 1e-8);
        Assert.Equal(3.9170247730, mathieu[1].Eigenvalue.ToDouble(), 1e-8);
        Assert.Equal(4.3713009827, mathieu[2].Eigenvalue.ToDouble(), 1e-8);
    }

    [Fact]
    public void SingularEigenvalues()
    {
        #region SingularEigenvalues
        var x = Expression.Variable("x");

        // the round drum: -(x y')' = λ x y, y bounded at 0, y(1) = 0: √λ₁ = 2.404825… is the first zero of J₀
        var drum = BoundaryValueProblems.SturmLiouvilleCertified(x, 0, 1, RobinCondition.Bounded, RobinCondition.Dirichlet, count: 1, p: x, r: x);

        // Legendre: -((1 - x²) y')' = λ y on [-1, 1] has λ = l(l + 1)
        var legendre = BoundaryValueProblems.SturmLiouvilleCertified(x, -1, 1, RobinCondition.Bounded, RobinCondition.Bounded, count: 3, p: 1 - x * x);
        #endregion

        Assert.Equal(2.404825557695773, Math.Sqrt(drum[0].Eigenvalue.ToDouble()), 1e-8);
        Assert.Equal([0, 2, 6], legendre.Select(e => Math.Round(e.Eigenvalue.ToDouble(), 6)));
    }

    [Fact]
    public void RobinEigenvalues()
    {
        #region RobinEigenvalues
        var x = Expression.Variable("x");

        // -y'' = λy, y(0) = 0, y'(1) + y(1) = 0: D(k) = -k cos k - sin k = 0, i.e. tan k = -k
        RobinSpectrum spectrum = BoundaryValueProblems.SturmLiouville(x, 1, RobinCondition.Dirichlet, new RobinCondition(1, 1), 3);
        Expression equation = spectrum.CharacteristicFunction;      // -k cos(k) - sin(k), exact
        ApproximateEigenpair first = spectrum.Eigenpairs[0];        // k ≈ 2.0287578381, λ ≈ 4.1158584, |error| < 1e-14
        #endregion

        Assert.True(Close(new Rational(2028757838110434, 1_000_000_000_000_000), first.Frequency, 14));
        Assert.True(first.ErrorBound < Rational.Pow(10, -13));
        Assert.True(Close(0, Value(equation, ("k", first.Frequency))));
    }

    [Fact]
    public void LogarithmicFrobeniusSolution()
    {
        #region LogarithmicFrobeniusSolution
        var x = Expression.Variable("x");

        // Bessel's equation of order 1, x²y'' + xy' + (x² - 1)y = 0: indicial roots 1 and -1 differ by 2
        LogarithmicSeriesSolution y2 = BoundaryValueProblems.FrobeniusSecondSolution(1, x * x - 1, x, 6);
        Rational c = y2.LogCoefficient;              // -1/2: y₂ = -½ y₁ ln x + x⁻¹(1 - 3x⁴/64 + …)
        Rational b4 = y2.Coefficients[4];            // -3/64

        // order 0 (double root r = 0): y₂ = J₀ ln x + x²/4 - 3x⁴/128 + …
        LogarithmicSeriesSolution k0 = BoundaryValueProblems.FrobeniusSecondSolution(1, x * x, x, 6);
        #endregion

        Assert.Equal(new Rational(-1, 2), c);
        Assert.Equal(new Rational(-3, 64), b4);
        Assert.Equal(new Rational(-3, 128), k0.Coefficients[4]);
    }

    [Fact]
    public void AnalyticFrobeniusCoefficients()
    {
        #region AnalyticFrobeniusCoefficients
        var x = Expression.Variable("x");

        // y'' - e^x y' - e^x y = 0, written as x²y'' + x p y' + q y = 0; y = exp(e^x - 1) has the Bell numbers over n!
        var solutions = BoundaryValueProblems.Frobenius(-x * Expression.Exp(x), -(x * x) * Expression.Exp(x), x, 4);
        IReadOnlyList<Rational> a = solutions[0].Coefficients;    // r = 1: 1, 1/2, 1/2, ...
        IReadOnlyList<Rational> b = solutions[1].Coefficients;    // r = 0: 1, 0, 1/2, ...
        #endregion

        Assert.Equal(new Rational(5, 6), b[3] + a[2]);
    }

    [Fact]
    public void RobinHeatEquation()
    {
        #region RobinHeatEquation
        var x = Expression.Variable("x");
        var t = Expression.Variable("t");

        // u(0, t) = 0 and Newton cooling u_x(1, t) + u(1, t) = 2: steady state w = x, modes from tan k = -k
        SeparatedSolution u = BoundaryValueProblems.HeatEquation(Expression.Constant(0), x, t, 1, 1,
            RobinCondition.Dirichlet, new RobinCondition(1, 1), terms: 6, leftValue: 0, rightValue: 2);
        Expression w = u.Particular!;                     // x
        Expression partial = u.PartialSum;                // x + Σ c_n e^{-k_n² t} sin(k_n x), c_n and k_n to ~30 digits
        #endregion

        Assert.Equal(x, w);
        var flux = partial.Differentiate("x") + partial;
        Assert.True(Close(2, Value(flux, ("x", 1), ("t", new Rational(1, 2))), 10));
        Assert.True(Close(0, Value(partial, ("x", 0), ("t", new Rational(1, 2)))));
    }

    [Fact]
    public void ComplexIndicialRoots()
    {
        #region ComplexIndicialRoots
        var x = Expression.Variable("x");

        // x²y'' + xy' + (1 + x)y = 0: r² + 1 = 0, r = ±i; c₁ = -1/(1 + 2i) = (-1 + 2i)/5
        RadicalSeriesSolution y = BoundaryValueProblems.FrobeniusRadical(1, 1 + x, x, 6);
        Expression y1 = y.First;     // cos(ln x) + x(-cos(ln x)/5 - 2 sin(ln x)/5) + …  (real part)
        Expression y2 = y.Second;    // sin(ln x) + x(2 cos(ln x)/5 - sin(ln x)/5) + …   (imaginary part)
        #endregion

        Assert.True(y.IsComplex);
        Assert.Equal(new Rational(-1, 5), y.RationalParts[1]);
        Assert.Equal(new Rational(2, 5), y.RadicalParts[1]);
        Assert.True(Close(y.RationalParts.Aggregate(Rational.Zero, (s, v) => s + v), Value(y1, ("x", 1))));
        Assert.True(Close(y.RadicalParts.Aggregate(Rational.Zero, (s, v) => s + v), Value(y2, ("x", 1))));
    }

    [Fact]
    public void Unequal_Robin_wave()
    {
        #region UnequalRobinWave
        var (x, t) = (Expression.Variable("x"), Expression.Variable("t"));
        var (left, right) = (new RobinCondition(-1, 1), new RobinCondition(2, 1));          // u_x = u,  u_x = -2u
        var zero = Expression.Constant(0);
        var u = BoundaryValueProblems.WaveEquation(zero, zero, x, t, Expression.Constant(1), 1, left, right,
            (zero, zero), Expression.Cos(3 * t), terms: 3, digits: 15);
        var eigenvalues = u.Spectrum.Eigenpairs;                                            // each within its ErrorBound
        #endregion
        Assert.Equal(3, eigenvalues.Count);
        Assert.All(eigenvalues, p => Assert.True(p.ErrorBound <= Rational.Pow(10, -15)));
        Assert.Equal(0, u.Solution.PartialSum.Evaluate(("x", new Rational(1, 2)), ("t", 0)).ToDouble(), 1e-12);
    }
}
