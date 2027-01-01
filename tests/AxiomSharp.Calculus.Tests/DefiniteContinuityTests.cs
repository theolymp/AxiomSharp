using AxiomSharp.Calculus;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Core.Solving;
using Xunit;

namespace AxiomSharp.Calculus.Tests;

public class DefiniteContinuityTests
{
    private static readonly VariableExpression X = Expression.Variable("x");

    [Fact]
    public void A_pole_inside_the_interval_stops_the_fundamental_theorem()
    {
        // F = ln|x| would give ln 1 - ln 1 = 0, but 1/x is not integrable over [-1, 1]: the integral diverges
        var e = Assert.Throws<ArgumentException>(() => new DefiniteIntegral(1 / X, X, -1, 1).Compute());
        Assert.Contains("x = 0", e.Message);
        // 1/(x - 1/3)^2 is not defined at 1/3 (F = -1/(x - 1/3) would even give a negative value for a positive integrand)
        Assert.Throws<ArgumentException>(() => new DefiniteIntegral(1 / ((X - new Rational(1, 3)) * (X - new Rational(1, 3))), X, 0, 1).Compute());
    }

    [Fact]
    public void Continuity_is_proved_or_refuted_with_intervals()
    {
        Assert.True(CertifiedRoots.IsContinuousOn(1 / (X * X + 1), X, -10, 10, out _));
        Assert.True(CertifiedRoots.IsContinuousOn(Expression.Function("ln", X), X, new Rational(1, 2), 3, out _));
        Assert.False(CertifiedRoots.IsContinuousOn(Expression.Function("tan", X), X, 1, 2, out var gap));   // pi/2 lies in [1, 2]
        Assert.NotNull(gap);
        Assert.InRange(gap!.Value.ToDouble(), 1.5707963, 1.5707964);
        // a continuous integrand still gives the exact value: x^2 from 0 to 3 is 9
        Assert.Equal(Expression.Constant(9), new DefiniteIntegral(X * X, X, 0, 3).Compute().Tidy());
    }

    private static IntegralContinuity Check(Expression f, VariableExpression t, Expression a, Expression b)
        => new DefiniteIntegral(f, t, a, b).Continuity();

    private static string[] Conditions(IntegralContinuity c) => [.. c.Requirements.Select(r => r.Condition.ToString())];

    [Fact]
    public void A_pole_that_does_not_depend_on_the_letters_throws()
    {
        var t = Var.New();
        var k = Var.New();
        // k/t^2 is not integrable over [-1, 1] unless k = 0, and it is not defined at 0 for any k
        var e = Assert.Throws<ArgumentException>(() => new DefiniteIntegral(k / Expression.Pow(t, 2), t, -1, 1).Compute());
        Assert.Contains("t = 0", e.Message);
        // 2 is a root of t^2 - 4 inside [0, 3]
        Assert.Throws<ArgumentException>(() => new DefiniteIntegral(k / (Expression.Pow(t, 2) - 4), t, 0, 3).Compute());
        // no pole on [1, 2]
        Assert.Empty(Check(k / Expression.Pow(t, 2), t, 1, 2).Requirements);
        Assert.Empty(Check(k / (Expression.Pow(t, 2) - 4), t, 0, 1).Requirements);
    }

    [Fact]
    public void A_pole_that_depends_on_letters_gives_conditions()
    {
        var t = Var.New();
        var a = Var.New();
        var b = Var.New();
        var k = Var.New();

        // the pole t = a lies outside [0, 1]
        var shifted = Check(1 / (t - a), t, 0, 1);
        Assert.True(shifted.IsDecided);
        Assert.Equal(["(a < 0) ∨ (a > 1)"], Conditions(shifted));
        // the pole t = 1/k of 1/(kt - 1) stays outside [0, 1] exactly for k < 1
        Assert.Equal(["k < 1"], Conditions(Check(1 / (k * t - 1), t, 0, 1)));
        // ln(t - a) needs t > a on the whole interval, sqrt(a - t) needs t <= a
        Assert.Equal(["a < 0"], Conditions(Check(Fn.Ln(t - a), t, 0, 1)));
        Assert.Equal(["a ≥ 1"], Conditions(Check(Fn.Sqrt(a - t), t, 0, 1)));
        // the pole 0 of 1/t^2 stays outside [-1, b] for b < 0
        Assert.Equal(["0 > b"], Conditions(Check(1 / Expression.Pow(t, 2), t, -1, b)));
        // both roots of t^2 - 4 stay outside [0, b]
        Assert.Equal(["-2 < b", "2 > b"], Conditions(Check(1 / (Expression.Pow(t, 2) - 4), t, 0, b)));
    }

    [Fact]
    public void The_value_stays_and_the_condition_is_a_step()
    {
        var t = Var.New();
        var a = Var.New();
        var solution = Steps.Capture(() => new DefiniteIntegral(1 / (t - a), t, 0, 1).Compute());
        // ln|1 - a| - ln|a| at a = 2: -ln 2 (independently: the integral of 1/(t - 2) over [0, 1] is ln 1 - ln 2)
        Assert.Equal(-Math.Log(2), solution.Value.Evaluate(a.Is(2)).ToDouble(), 1e-12);
        Assert.Contains("(a < 0) ∨ (a > 1)", solution.ToString());
    }

    [Fact]
    public void Assumptions_decide_conditions()
    {
        var t = Var.New();
        var a = Var.New();
        using (Assumptions.That(a > 1))
        {
            Assert.Empty(Check(1 / (t - a), t, 0, 1).Requirements);
        }

        using (Assumptions.That(a > 0))
        {
            Assert.Equal(["a > 1"], Conditions(Check(1 / (t - a), t, 0, 1)));
        }

        using (Assumptions.That((a > 0) & (a < 1)))
        {
            Assert.Throws<ArgumentException>(() => new DefiniteIntegral(1 / (t - a), t, 0, 1).Compute());
        }
    }

    [Fact]
    public void A_removable_gap_needs_no_condition()
    {
        var t = Var.New();
        var k = Var.New();
        var f = (Expression.Pow(t, 2) - Expression.Pow(k, 2)) / (t - k);   // t + k away from t = k
        Assert.Empty(Check(f, t, 0, 2).Requirements);
        // the integral of t + k over [0, 2] is 2 + 2k
        Assert.Equal((Rational)8, new DefiniteIntegral(f, t, 0, 2).Compute().Evaluate(k.Is(3)));
    }

    [Fact]
    public void Undecided_continuity_is_never_silent()
    {
        var t = Var.New();
        var a = Var.New();
        var k = Var.New();
        var open = Check(1 / (Expression.Pow(t, 2) + Expression.Pow(k, 2)), t, 0, 1);
        Assert.False(open.IsDecided);
        Assert.Contains("not decided", Assert.Single(open.Requirements).Reason);
        // t^a near 0 depends on a; gamma(t) is not analyzed
        Assert.False(Check(Expression.Pow(t, a), t, 0, 1).IsDecided);
        Assert.False(Check(k * Expression.Function("gamma", t), t, 0, 1).IsDecided);
        var solution = Steps.Capture(() => new DefiniteIntegral(Expression.Pow(t, a), t, 0, 1).Compute());
        Assert.Contains("not decided", solution.ToString());
    }
}
