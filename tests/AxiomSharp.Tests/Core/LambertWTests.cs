#nullable enable

using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.Notation;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Core.Solving;
using Xunit;

namespace AxiomSharp.Tests.Core;

/// <summary>The real branches $W_0$ and $W_{-1}$ of the Lambert W function and the equations solved with them.</summary>
public class LambertWTests
{
    private static readonly Expression X = Expression.Variable("x");

    private static Rational Eps(int digits) => new(1, System.Numerics.BigInteger.Pow(10, digits));
    private static Expression C(long n, long d = 1) => Expression.Constant(new Rational(n, d));

    // the defining equation w e^w = u, computed independently of the kernel
    private static void Residual(Rational u, Rational w, int digits)
        => Assert.True(Rational.Abs(w * RationalMath.Exp(w, digits + 30) - u) < Eps(digits - 2), $"residual of W({u})");

    [Theory]
    [InlineData(1, 1, 50)]
    [InlineData(1, 1, 200)]
    [InlineData(100000, 1, 50)]
    [InlineData(-1, 4, 50)]
    [InlineData(-1, 4, 200)]
    [InlineData(-36, 100, 200)]   // close to the branch point -1/e = -0.36787944...
    [InlineData(5, 2, 50)]
    public void PrincipalBranch_SatisfiesTheDefinition(long n, long d, int digits)
    {
        var u = new Rational(n, d);
        var w = RationalMath.LambertW(u, digits);
        Assert.True(w >= -1);
        Residual(u, w, digits);
    }

    [Theory]
    [InlineData(-1, 4, 50)]
    [InlineData(-1, 4, 200)]
    [InlineData(-36, 100, 200)]
    [InlineData(-1, 1000000, 50)]
    public void LowerBranch_SatisfiesTheDefinition(long n, long d, int digits)
    {
        var u = new Rational(n, d);
        var w = RationalMath.LambertWm1(u, digits);
        Assert.True(w <= -1);
        Residual(u, w, digits);
    }

    [Fact]
    public void LowerBranch_TinyArgument()
    {
        // w + ln(-w) = ln(-u) = -1000 ln 10 for u = -10^-1000; the residual is checked in this logarithmic form
        var w = RationalMath.LambertWm1(-Eps(1000), 50);
        Assert.True(w < -2000);
        Assert.True(Rational.Abs(w + RationalMath.Ln(-w, 80) + 1000 * RationalMath.Ln(10, 80)) < Eps(45));
    }

    [Fact]
    public void PrincipalBranch_TinyArgument_KeepsRelativeAccuracy()
    {
        // W(u) = u - u^2 + ...: for u = 10^-100 the first two terms are exact to 10^-300
        var u = Eps(100);
        Assert.True(Rational.Abs(RationalMath.LambertW(u, 30) - (u - u * u)) < u * Eps(29));
    }

    [Fact]
    public void KnownValue_Omega()
        // the omega constant, W(1) = 0.567143290409783873 (= e^(-W(1)))
        => Assert.True(Rational.Abs(RationalMath.LambertW(1, 30) - new Rational(System.Numerics.BigInteger.Parse("567143290409783872999968662210"), System.Numerics.BigInteger.Pow(10, 30))) < Eps(28));

    [Fact]
    public void BothSidesOfTheBranchPoint()
    {
        // -1/e = -0.367879441171442321595523770161...
        var inside = new Rational(-System.Numerics.BigInteger.Parse("367879441171442321595523770"), System.Numerics.BigInteger.Pow(10, 27));
        var outside = new Rational(-System.Numerics.BigInteger.Parse("367879441171442321595523771"), System.Numerics.BigInteger.Pow(10, 27));
        Residual(inside, RationalMath.LambertW(inside, 40), 40);
        Residual(inside, RationalMath.LambertWm1(inside, 40), 40);
        Assert.True(RationalMath.LambertW(inside, 40) > -1 && RationalMath.LambertWm1(inside, 40) < -1);
        Assert.Throws<ArgumentOutOfRangeException>(() => RationalMath.LambertW(outside, 40));
        Assert.Throws<ArgumentOutOfRangeException>(() => RationalMath.LambertWm1(outside, 40));
    }

    [Theory]
    [InlineData(30)]
    [InlineData(100)]
    public void RoundedBranchPoint_StaysInTheDomain(int digits)
    {
        // -e^(-1) is evaluated with rounding; both branches must still give -1
        var u = -(C(1) / Expression.E);
        foreach (var f in new[] { Fn.LambertW(u), Fn.LambertWm1(u) })
        {
            Assert.True(Rational.Abs(f.Evaluate(digits) + 1) < Eps(digits - 2));
            Assert.True(Rational.Abs((f + X).Compile(X).Invoke(0) + 1) < Eps(28));
        }
    }

    [Fact]
    public void TinyIrrationalArgument_IsNotRoundedToZero()
    {
        // u = -e^(-500) < 10^-217: the value is w = -500 - ln 500 - ..., with w + ln(-w) = -500
        var w = Fn.LambertWm1(-Expression.Exp(C(-500))).Evaluate(30);
        Assert.True(Rational.Abs(w + RationalMath.Ln(-w, 60) + 500) < Eps(25));
    }

    [Fact]
    public void DomainErrors()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => RationalMath.LambertW(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => RationalMath.LambertWm1(0));
        Assert.Throws<ArgumentOutOfRangeException>(() => RationalMath.LambertWm1(1));
        Assert.Equal(Rational.Zero, RationalMath.LambertW(0));
    }

    [Fact]
    public void Simplify_SpecialValues()
    {
        var branch = -(C(1) / Expression.E);
        Assert.Equal(C(0), Fn.LambertW(C(0)).Simplify());
        Assert.Equal(C(1), Fn.LambertW(Expression.E).Simplify());
        Assert.Equal(C(-1), Fn.LambertW(branch).Simplify());
        Assert.Equal(C(-1), Fn.LambertWm1(branch).Simplify());
        // W(r e^r) = r on the range of the branch only
        Assert.Equal(C(2), Fn.LambertW(2 * Expression.Exp(C(2))).Simplify());
        Assert.Equal(C(-2), Fn.LambertWm1(-2 * Expression.Exp(C(-2))).Simplify());
        Assert.IsType<FunctionExpression>(Fn.LambertW(-2 * Expression.Exp(C(-2))).Simplify());
        Assert.IsType<FunctionExpression>(Fn.LambertWm1(2 * Expression.Exp(C(2))).Simplify());
    }

    [Fact]
    public void ParserRoundTrip_AndOutputFormats()
    {
        foreach (var e in new[] { Fn.LambertW(X), Fn.LambertWm1(X) })
        {
            Assert.Equal(e, Expression.Parse(e.ToString()));
            var (tree, unknown) = LatexReader.Read(e.ToLatex());
            Assert.Empty(unknown);
            Assert.Equal(tree.ToLatex(), LatexReader.Parse(tree.ToLatex()).ToLatex());
            Assert.Contains("W", e.ToTypst());
            Assert.Contains("W</mi>", e.ToMathMl());
        }

        Assert.Equal(@"W_{0}\left(x\right)", Fn.LambertW(X).ToLatex());
        Assert.Equal(@"W_{-1}\left(x\right)", Fn.LambertWm1(X).ToLatex());
    }

    [Fact]
    public void Range_AndCertifiedRoots()
    {
        // W_0(x) = 2 holds only at x = 2 e^2; W_-1(x) = -3 only at x = -3 e^-3
        var up = CertifiedRoots.Find(Fn.LambertW(X) - 2, X);
        Assert.Equal(1, up.Roots.Length);
        Assert.True(Rational.Abs(up.Roots[0].Value - 2 * RationalMath.E(30) * RationalMath.E(30)) < Eps(8));
        var down = CertifiedRoots.Find(Fn.LambertWm1(X) + 3, X);
        Assert.Equal(1, down.Roots.Length);
    }

    [Fact]
    public void Real_EnclosesBothBranches()
    {
        var w = Real.LambertWm1(Real.Of(new Rational(-1, 4)));
        Assert.True(w < Real.Of(new Rational(-2)) && w > Real.Of(new Rational(-3)));
        Assert.True(Real.LambertW(Real.Of(Rational.One)) > Real.Of(new Rational(1, 2)));
    }

    private static EquationSolver.SolutionResult Solve(Expression f, bool complete = true)
    {
        var r = new EquationSolver().Solve(f, "x");
        Assert.True(r.IsExact && r.IsComplete == complete, r.Method + ": " + string.Join(", ", r.Solutions) + " | " + r.Conditions);
        foreach (var s in r.Solutions)
        {
            var value = s.Evaluate(50);
            Assert.True(Rational.Abs(f.Evaluate(EvaluationContext.Empty.With("x", value).WithDigits(50))) < Eps(30), $"residual at {s}");
        }

        return r;
    }

    [Fact]
    public void Solve_XExpX()
    {
        Assert.Equal(C(1), Assert.Single(Solve(X * Expression.Exp(X) - Expression.E).Solutions));
        Assert.Equal(Fn.LambertW(C(2)), Assert.Single(Solve(X * Expression.Exp(X) - 2).Solutions));
        // -1/e < -1/4 < 0: two solutions, the smaller one on the lower branch
        Assert.Equal(["lambertwm(-1/4)", "lambertw(-1/4)"], Solve(X * Expression.Exp(X) + C(1, 4)).Solutions.Select(s => s.ToString()));
    }

    [Fact]
    public void Solve_LinearTimesExponential()
    {
        // (2x + 1) e^(3x) = 5: w = 3(x + 1/2), so x = w/3 - 1/2
        var s = Assert.Single(Solve((2 * X + 1) * Expression.Exp(3 * X) - 5).Solutions);
        Assert.Contains("lambertw(", s.ToString());
    }

    [Fact]
    public void Solve_DoubleRootAtTheBranchPoint()
    {
        // x e^x = -1/e: the minimum of x e^x, attained once at x = -1
        var r = Solve(X * Expression.Exp(X) + C(1) / Expression.E);
        Assert.Equal(C(-1), Assert.Single(r.Solutions));
        // e^x = x + 1: the tangent at 0, found once
        Assert.Equal(C(0), Assert.Single(Solve(Expression.Exp(X) - X - 1).Solutions));
    }

    [Fact]
    public void Solve_NoSolution()
    {
        // x e^x >= -1/e, and e^x > x everywhere
        foreach (var f in new[] { X * Expression.Exp(X) + 1, Expression.Exp(X) - X })
        {
            var r = new EquationSolver().Solve(f, "x");
            Assert.True(r.IsExact && r.IsComplete);
            Assert.Empty(r.Solutions);
        }
    }

    [Fact]
    public void Solve_XLnX()
    {
        // x = e^(W(c)); x ln x = 3 has one solution, x ln x = -1/4 two
        Assert.Single(Solve(X * Expression.Log(X) - 3).Solutions);
        Assert.Equal(2, Solve(X * Expression.Log(X) + C(1, 4)).Solutions.Length);
    }

    [Fact]
    public void Solve_ExponentialEqualsLinear()
    {
        // e^x = 2 - x: x = 2 - W(e^2)
        var s = Assert.Single(Solve(Expression.Exp(X) + X - 2).Solutions);
        Assert.True(Rational.Abs(s.Evaluate(30) - new Rational(System.Numerics.BigInteger.Parse("442854401002388583"), System.Numerics.BigInteger.Pow(10, 18))) < Eps(15));
        Assert.Contains("lambertw(", s.ToString());

        // 2^x = 4x: 16 = 4 * 4, and a second root below 1
        var two = Solve(Expression.Pow(C(2), X) - 4 * X).Solutions;
        Assert.Equal(2, two.Length);
        Assert.Contains("lambertw(", two[0].ToString());
        Assert.Equal(C(4), two[1]);
    }

    [Fact]
    public void Solve_XToTheX()
    {
        // 2^2 = 4; (1/4)^(1/4) = (1/2)^(1/2) = 1/sqrt 2
        Assert.Equal(C(2), Assert.Single(Solve(Expression.Pow(X, X) - 4, complete: false).Solutions));
        Assert.Equal(["1/4", "1/2"], Solve(Expression.Pow(X, X) - C(1) / Expression.Sqrt(C(2)), complete: false).Solutions.Select(s => s.ToString()));
    }

    [Fact]
    public void Solve_XToTheX_DoesNotExcludeNegativeValues()
    {
        // ln(1/4) < -1/e, so no x > 0 solves x^x = 1/4, but (-2)^(-2) = 1/4: the empty list is not complete
        var r = new EquationSolver().Solve(Expression.Pow(X, X) - C(1, 4), "x");
        Assert.Empty(r.Solutions);
        Assert.False(r.IsComplete);
    }

    [Fact]
    public void Solve_TwoCloseRootsStayApart()
    {
        // x e^x = r e^r just above the minimum at -1: r and a second root about as far below -1
        var r = C(-1) + C(1, 100_000_000_000);
        var two = new EquationSolver().Solve(X * Expression.Exp(X) - r.Simplify() * Expression.Exp(r.Simplify()), "x").Solutions;
        Assert.Equal(2, two.Length);
        Assert.True(two[0].Evaluate(40) < -1 && two[1].Evaluate(40) > -1);
    }

    [Fact]
    public void Derivative_AndNumericalGoal()
    {
        // W'(x) = e^(-W)/(1 + W), 1 at 0
        var d = EquationSolver.Derivative(Fn.LambertW(X), "x")!;
        Assert.Equal(Rational.One, d.Evaluate(EvaluationContext.Empty.With("x", 0)));
        var numerical = new EquationSolver().Solve(Expression.Exp(X) + X - 2, "x", EquationSolver.SolutionGoal.NumericalSolution);
        Assert.False(numerical.IsExact);
    }

    [Fact]
    public void Inequalities_WithLettersAtTheBranchPoint()
    {
        var a = Expression.Variable("a");
        Expression u = a;
        // W_-1 maps [-1/e, 0) onto (-inf, -1]: it is negative on the whole domain
        foreach (var condition in new[] { Fn.LambertWm1(u) < 0, Fn.LambertWm1(u).NotEqualTo(0), 1 / Fn.LambertWm1(u) < 0 })
        {
            var set = condition.Solve(a).Solution;
            Assert.False(set.IsEmpty);
            Assert.True(set.Contains(new Rational(-1, 10)) && set.Contains(new Rational(-9, 25)));   // -0.36 > -1/e = -0.3678...
            Assert.False(set.Contains(new Rational(-37, 100)) || set.Contains(Rational.Zero));
        }

        // W_-1(u) < -2 holds for u in (-2 e^-2, 0), -2 e^-2 = -0.2706...
        var below = (Fn.LambertWm1(u) < -2).Solve(a).Solution;
        Assert.True(below.Contains(new Rational(-27, 100)));
        Assert.False(below.Contains(new Rational(-28, 100)));
        // W_0(u) < -1/2 holds from the branch point to -e^(-1/2)/2 = -0.3032...
        var principal = (Fn.LambertW(u) < -new Rational(1, 2)).Solve(a).Solution;
        Assert.True(principal.Contains(new Rational(-31, 100)));
        Assert.False(principal.Contains(new Rational(-30, 100)));
        // never true: W_-1 <= -1 and W_0 >= -1
        Assert.True((Fn.LambertWm1(u) > 0).Solve(a).Solution.IsEmpty);
        Assert.True((Fn.LambertW(u) < -2).Solve(a).Solution.IsEmpty);
    }
}
