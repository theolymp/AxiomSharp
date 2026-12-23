using AxiomSharp.Calculus;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.LinearAlgebra;
using Xunit;

namespace AxiomSharp.Calculus.Tests;

public class BoundaryValueProblemTests
{
    private static readonly Expression x = Expression.Variable("x");
    private static readonly Expression y = Expression.Variable("y");
    private static readonly Expression t = Expression.Variable("t");
    private static Rational At(Expression e, params (string, Rational)[] values)
    {
        var ctx = EvaluationContext.Empty.WithDigits(40);
        foreach (var (k, v) in values)
        {
            ctx = ctx.With(k, v);
        }

        return e.Evaluate(ctx);
    }

    private static void Close(Rational expected, Rational actual) =>
        Assert.True(Rational.Abs(expected - actual) < new Rational(1, 1_000_000_000_000), $"expected {expected.ToDouble()}, got {actual.ToDouble()}");

    [Fact]
    public void Linear_systems()
    {
        // x' = y, y' = -x, x(0) = 1, y(0) = 0: rotation, x = cos t, y = -sin t
        var rot = BoundaryValueProblems.SolveSystem(new Matrix(new Expression[,] { { 0, 1 }, { -1, 0 } }), new Vector([1, 0]), t);
        Assert.Equal(Expression.Cos(t), rot[0]);
        Close(-RationalMath.Sin(1, 30), At(rot[1], ("t", 1)));
        // x' = x + 1, y' = 2y + t, x(0) = y(0) = 0: x = e^t - 1, y = e^{2t}/4 - t/2 - 1/4 (check: y' = e^{2t}/2 - 1/2 = 2y + t)
        var forced = BoundaryValueProblems.SolveSystem(new Matrix(new Expression[,] { { 1, 0 }, { 0, 2 } }), new Vector([0, 0]), new Vector([1, t]), t);
        Close(RationalMath.Exp(1, 30) - 1, At(forced[0], ("t", 1)));
        Close(RationalMath.Exp(2, 30) / 4 - new Rational(3, 4), At(forced[1], ("t", 1)));
    }

    [Fact]
    public void Frobenius_with_complex_indicial_roots_gives_two_real_solutions()
    {
        // x²y'' + xy' + (1 + x)y = 0: p = 1, q = 1 + x, F(r) = r² + 1, r = ±i (a = 0, ω² = m = -1, β = 1).
        // F(i + k) = k² + 2ik; c₁ = -c₀q₁/F(i + 1) = -1/(1 + 2i) = (-1 + 2i)/5, c₂ = -c₁/F(i + 2) = (1 - 2i)/(5(4 + 4i)) = (-1 - 3i)/40.
        var p = Expression.Constant(Rational.One);
        var q = 1 + x;
        var radical = BoundaryValueProblems.FrobeniusRadical(p, q, x, 8);
        Assert.True(radical.IsComplex);
        Assert.Equal(new Rational(-1), radical.Radicand);
        Assert.Equal(new Rational(-1, 5), radical.RationalParts[1]);
        Assert.Equal(new Rational(2, 5), radical.RadicalParts[1]);
        Assert.Equal(new Rational(-1, 40), radical.RationalParts[2]);
        Assert.Equal(new Rational(-3, 40), radical.RadicalParts[2]);
        // y₁ = Re: cos(ln x) + x(-cos(ln x)/5 - 2 sin(ln x)/5) + ...; at x = 1 (ln x = 0) the partial sum is Σ u_k
        var sumU = radical.RationalParts.Aggregate(Rational.Zero, (s, v) => s + v);
        var sumV = radical.RadicalParts.Aggregate(Rational.Zero, (s, v) => s + v);
        Close(sumU, At(radical.First, ("x", 1)));
        Close(sumV, At(radical.Second, ("x", 1)));
        // the truncated series (8 terms) solves the equation up to O(x⁸): at x = 1/100 the residual is below 1e-14
        foreach (var y in new[] { radical.First, radical.Second })
        {
            var residual = x * x * y.Differentiate("x").Differentiate("x") + x * p * y.Differentiate("x") + q * y;
            Assert.True(Rational.Abs(At(residual, ("x", new Rational(1, 100)))) < Rational.Pow(10, -14));
        }
        // Frobenius returns the same two real solutions
        var frob = BoundaryValueProblems.Frobenius(p, q, x, 8);
        Assert.Equal(2, frob.Count);
        Assert.Equal(Rational.Zero, frob[0].Exponent);
    }

    [Fact]
    public void Frobenius_with_irrational_or_purely_imaginary_indicial_roots()
    {
        // Euler's equation x²y'' + xy' + 2y = 0 (p = 1, q = 2): r² + 2 = 0, r = ±i√2, the solutions are cos(√2 ln x)
        // and sin(√2 ln x) exactly (q constant: all higher coefficients vanish).
        var euler = BoundaryValueProblems.FrobeniusRadical(Expression.Constant(Rational.One), Expression.Constant(new Rational(2)), x, 4);
        var ln2 = RationalMath.Ln(2, 40);
        var s2 = RationalMath.Sqrt(2, 40);
        Assert.True(Rational.Abs(At(euler.First, ("x", 2)) - RationalMath.Cos(s2 * ln2, 40)) < Rational.Pow(10, -25));
        Assert.True(Rational.Abs(At(euler.Second, ("x", 2)) - RationalMath.Sin(s2 * ln2, 40)) < Rational.Pow(10, -25));
        // x²y'' + (x - 1)y = 0: p = 0, F(r) = r² - r - 1, r = (1 ± √5)/2 (a = 1/2, m = 5/4), coefficients in Q(√5)
        var q = x - 1;
        var real = BoundaryValueProblems.FrobeniusRadical(Expression.Constant(Rational.Zero), q, x, 8);
        Assert.False(real.IsComplex);
        Assert.Equal(new Rational(5, 4), real.Radicand);
        // c₁ = -c₀q₁/F(r + 1) = -1/(1 + 2ω), ω = √5/2: = -1/(1 + √5) = (1 - √5)/4, i.e. u₁ = 1/4 and v₁ = -1/2 (in units of ω)
        Assert.Equal(new Rational(1, 4), real.RationalParts[1]);
        Assert.Equal(new Rational(-1, 2), real.RadicalParts[1]);
        foreach (var y in new[] { real.First, real.Second })
        {
            var residual = x * x * y.Differentiate("x").Differentiate("x") + q * y;
            Assert.True(Rational.Abs(At(residual, ("x", new Rational(1, 100)))) < Rational.Pow(10, -13));
        }
        Assert.Throws<NotSupportedException>(() => BoundaryValueProblems.FrobeniusRadical(new Rational(1, 2), x / 2, x, 4));
    }

    [Fact]
    public void Frobenius_Legendre_and_Bessel_series()
    {
        // 2x²y'' + xy' + xy = 0, i.e. x²y'' + x·(1/2)y' + (x/2)y = 0: F(r) = r(r-1) + r/2 = r(r - 1/2), roots 1/2 and 0
        // (not differing by an integer). Recurrence a_k F(r+k) = -a_{k-1}/2; r = 1/2: a_1 = -(1/2)/F(3/2) = -(1/2)/(3/2) = -1/3
        var frob = BoundaryValueProblems.Frobenius(new Rational(1, 2), x / 2, x, 4);
        Assert.Equal(2, frob.Count);
        Assert.Equal(new Rational(1, 2), frob[0].Exponent);
        Assert.Equal(new Rational(-1, 3), frob[0].Coefficients[1]);
        // r = 0: a_1 = -(1/2)/F(1) = -(1/2)/(1/2) = -1
        Assert.Equal(new Rational(-1), frob[1].Coefficients[1]);
        // Legendre ℓ = 2: the even series terminates, 1 - 3x² = -2 P_2(x)
        var (even, _) = BoundaryValueProblems.LegendreSeries(2, x, 8);
        Assert.Equal(new Rational(-3), even.Coefficients[2]);
        Assert.All(even.Coefficients.Skip(3), c => Assert.True(c.IsZero));
        // J_0(x) = 1 - x²/4 + x⁴/64 - x⁶/2304 + …, J_1(x) = x/2 - x³/16 + x⁵/384 - …
        var j0 = BoundaryValueProblems.BesselSeries(0, x, 7);
        Assert.Equal(new Rational(1, 64), j0.Coefficients[4]);
        Assert.Equal(new Rational(-1, 2304), j0.Coefficients[6]);
        var j1 = BoundaryValueProblems.BesselSeries(1, x, 6);
        Assert.Equal(new Rational(1, 2), j1.Coefficients[0]);
        Assert.Equal(new Rational(-1, 16), j1.Coefficients[2]);
    }

    [Fact]
    public void Sturm_Liouville_eigenvalues()
    {
        // -y'' = λy, y(0) = y(π) = 0: λ_n = n², y_n = sin nx
        var dd = BoundaryValueProblems.SturmLiouville(x, Expression.Pi, BoundaryCondition.Dirichlet, BoundaryCondition.Dirichlet, 3);
        Assert.Equal([1, 4, 9], dd.Select(e => ((ConstantExpression)e.Eigenvalue).Value).Select(v => (int)v.Numerator));
        Assert.Equal(Expression.Sin(2 * x).Tidy(), dd[1].Eigenfunction);
        // y(0) = 0, y'(1) = 0: k_n = (2n-1)π/2, λ_1 = π²/4
        var dn = BoundaryValueProblems.SturmLiouville(x, 1, BoundaryCondition.Dirichlet, BoundaryCondition.Neumann, 2);
        Close(RationalMath.Pi(30) * RationalMath.Pi(30) / 4, At(dn[0].Eigenvalue));
        // Neumann at both ends on [0, 2]: λ_0 = 0 with constant eigenfunction, λ_1 = (π/2)²
        var nn = BoundaryValueProblems.SturmLiouville(x, 2, BoundaryCondition.Neumann, BoundaryCondition.Neumann, 2);
        Assert.Equal(Rational.Zero, At(nn[0].Eigenvalue));
        // with p = 2, q = 1, r = 1 on [0, π] (DD): λ_n = 2n² - 1
        var pq = BoundaryValueProblems.SturmLiouville(x, Expression.Pi, BoundaryCondition.Dirichlet, BoundaryCondition.Dirichlet, 2, 2, 1, 1);
        Assert.Equal(new Rational(7), At(pq[1].Eigenvalue));
    }

    [Fact]
    public void Periodic_Sturm_Liouville_problem()
    {
        // -y'' = λy, y(0) = y(2π), y'(0) = y'(2π): λ = n² with 1 and, for n ≥ 1, cos nx and sin nx
        var per = BoundaryValueProblems.SturmLiouvillePeriodic(x, 2 * Expression.Pi, 5);
        Assert.Equal([0, 1, 1, 4, 4], per.Select(e => (int)At(e.Eigenvalue).Numerator));
        Assert.Equal(Expression.Cos(2 * x).Tidy(), per[3].Eigenfunction);
        Assert.Equal(Expression.Sin(2 * x).Tidy(), per[4].Eigenfunction);
        // every eigenfunction is periodic in value and slope and solves -y'' = λy (checked at x = 1/3)
        foreach (var e in per)
        {
            var d = e.Eigenfunction.Differentiate("x");
            var pi2 = 2 * RationalMath.Pi(30);
            Close(At(e.Eigenfunction, ("x", 0)), At(e.Eigenfunction, ("x", pi2)));
            Close(At(d, ("x", 0)), At(d, ("x", pi2)));
            var residual = -d.Differentiate("x") - e.Eigenvalue * e.Eigenfunction;
            Close(Rational.Zero, At(residual, ("x", new Rational(1, 3))));
        }
        // p = 1, q = 3, r = 2 on [0, 1]: λ_n = ((2πn)² - 3)/2, λ_0 = -3/2
        var shifted = BoundaryValueProblems.SturmLiouvillePeriodic(x, 1, 2, 1, 3, 2);
        Assert.Equal(new Rational(-3, 2), At(shifted[0].Eigenvalue));
        var pi = RationalMath.Pi(30);
        Close((4 * pi * pi - 3) / 2, At(shifted[1].Eigenvalue));
    }

    [Fact]
    public void Separation_of_variables()
    {
        // heat on [0, π] with f = x(π - x): b_n = 4(1 - (-1)^n)/(π n³), so b_1 = 8/π, b_2 = 0
        var heat = BoundaryValueProblems.HeatEquation(x * (Expression.Pi - x), x, t, 1, Expression.Pi, 3);
        Assert.NotNull(heat.GeneralTerm);
        // u(π/2, 0) ≈ f(π/2) = π²/4 needs many terms; check the first modes instead: u(π/2, 1) = 8/π e^{-1} - 8/(27π) e^{-9}
        var pi = RationalMath.Pi(40);
        Close(8 / pi * RationalMath.Exp(-1, 40) - 8 / (27 * pi) * RationalMath.Exp(-9, 40), At(heat.PartialSum, ("x", pi / 2), ("t", 1)));
        // wave with u(x,0) = 0, u_t(x,0) = sin x, c = 2: u = ½ sin 2t sin x (a single mode)
        var wave = BoundaryValueProblems.WaveEquation(0, Expression.Sin(x), x, t, 2, Expression.Pi);
        Close(RationalMath.Sin(2, 40) / 2 * RationalMath.Sin(1, 40), At(wave.PartialSum, ("x", 1), ("t", 1)));
        // Laplace on [0, π]×[0, 1] with u(x, 1) = 1: b_n = 2(1 - (-1)^n)/(nπ), the first mode is 4/π sinh(y)/sinh(1) sin x
        var lap = BoundaryValueProblems.LaplaceRectangle(1, x, y, Expression.Pi, 1, 1);
        Close(4 / pi, At(lap.PartialSum, ("x", pi / 2), ("y", 1)));
    }
}
