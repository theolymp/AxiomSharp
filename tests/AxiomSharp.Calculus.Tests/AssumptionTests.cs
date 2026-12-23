using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Core.Solving;
using Xunit;
using Domain = AxiomSharp.Core.Expressions.Domain;

namespace AxiomSharp.Calculus.Tests;

/// <summary>Integrals, limits and scale factors use what is known about the symbols (domains, guards, ambient assumptions).</summary>
public class AssumptionTests
{
    private readonly SymbolScope _scope = new();

    private static Expression Ln(Expression e) => Expression.Function("ln", e);

    private static double At(Expression e, params Binding[] values) => e.Evaluate(values).ToDouble();

    [Fact]
    public void Antiderivatives_without_absolute_values()
    {
        _scope.Positive(out var x);
        var n = _scope.Variable("n", Domain.NegativeReals);
        _scope.Variable(out var free);
        Assert.Equal(Ln(x), (1 / x).Integrate(x));
        Assert.Equal(Ln(-n), (1 / n).Integrate(n));                                  // ln|n| = ln(-n) for n < 0
        Assert.Equal(Ln(Expression.Abs(free)), (1 / free).Integrate(free));
        using (Assumptions.That(free > 0))
        {
            Assert.Equal(Ln(free), (1 / free).Integrate(free));
        }

        Assert.Equal(4.5, At(Expression.Sqrt(x * x).Integrate(x), x.Is(3)), 1e-12);  // ∫x dx = x²/2
    }

    [Fact]
    public void Absolute_value_of_a_linear_argument()
    {
        _scope.Real(out var x);
        // ∫₋₁² |2x - 1| dx: two triangles with the legs 3/2 and 3, 9/4 + 9/4 = 9/2
        var F = Expression.Abs(2 * x - 1).Integrate(x);
        Assert.Equal(4.5, At(F, x.Is(2)) - At(F, x.Is(-1)), 1e-12);
    }

    [Fact]
    public void Power_rule_with_a_symbolic_exponent_needs_an_exponent_other_than_minus_one()
    {
        _scope.Positive(out var x);
        _scope.Positive(out var p);
        _scope.Real(out var q);
        Assert.Equal(8 / 3.0, At(Expression.Pow(x, p).Integrate(x), x.Is(2), p.Is(2)), 1e-12);    // x³/3 at 2
        Assert.Null(Antiderivatives.TryIntegrate(Expression.Pow(x, q), x));                       // q = -1 would be ln x
    }

    [Fact]
    public void The_variable_stays_in_its_domain()
    {
        _scope.Positive(out var x);
        var n = _scope.Variable("n", Domain.NegativeReals);
        var u = _scope.Variable("u", Domain.UnitInterval);
        Assert.Equal(1, (1 / x).Limit(x, 0).Infinity);                               // from the right only
        Assert.Equal(-1, (1 / n).Limit(n, 0).Infinity);
        Assert.Equal(-1, Ln(x).Limit(x, 0).Infinity);
        Assert.Equal(1, (1 / (1 - u)).Limit(u, 1).Infinity);
        Assert.Equal(0, (x * x).Limit(x, 0).Value);
        // points that cannot be approached
        Assert.False((x * x).Limit(x, -1).Exists);
        Assert.False((1 / x).Limit(x, 0, LimitDirection.Left).Exists);
        Assert.False(u.LimitAtInfinity(u).Exists);
        Assert.False(x.LimitAtInfinity(x, -1).Exists);
        Assert.Equal(1, x.LimitAtInfinity(x).Infinity);
    }

    [Fact]
    public void The_variable_can_be_given_by_name()
    {
        _scope.Positive(out var x);
        Assert.Equal(1, Limits.Limit(1 / x, "x", 0).Infinity);
    }

    [Fact]
    public void Kinks_and_jumps_have_one_sided_limits()
    {
        var x = Expression.Variable("x");
        var abs = Expression.Abs(x);
        // |x|/x is -1 on the left and 1 on the right of 0
        Assert.False((abs / x).Limit(x, 0).Exists);
        Assert.Equal(-1, (abs / x).Limit(x, 0, LimitDirection.Left).Value);
        Assert.Equal(1, (abs / x).Limit(x, 0, LimitDirection.Right).Value);
        Assert.False(Expression.Function("sgn", x).Limit(x, 0).Exists);              // sgn 0 = 0 is not the limit
        Assert.False(Expression.Function("floor", x).Limit(x, 1).Exists);
        Assert.Equal(0, Expression.Function("floor", x).Limit(x, 1, LimitDirection.Left).Value);
        Assert.Equal(1, Expression.Function("floor", x).Limit(x, new Rational(3, 2)).Value);
        Assert.Equal(0, abs.Limit(x, 0).Value);
        Assert.Equal(1, Expression.Function("sgn", x * x).Limit(x, 0).Value);
        Assert.Equal(-1, (abs / x).LimitAtInfinity(x, -1).Value);
    }

    [Fact]
    public void Limits_with_letters()
    {
        _scope.Variable(out var x);
        _scope.Positive(out var a);
        _scope.Variable(out var b);
        Assert.Equal(0, Expression.Exp(-a * x).LimitAtInfinity(x).Value);
        Assert.Equal(1, Expression.Exp(a * x).LimitAtInfinity(x).Infinity);
        Assert.Equal(-1, (a * x).LimitAtInfinity(x, -1).Infinity);
        Assert.Equal(0, (x * x * Expression.Exp(-a * x)).LimitAtInfinity(x).Value);
        // no sign is needed here
        var slope = (Expression.Sin(b * x) / x).Limit(x, 0);
        Assert.True(slope is { IsFinite: true, IsExact: true, Value: null });
        Assert.Equal(b, slope.Symbolic);
        Assert.Equal("b", slope.ToString());
        Assert.Equal(6, At((b * x).Limit(x, 2).Symbolic!, b.Is(3)), 1e-12);
        // (a x² + 1)/(x² + a) -> a, sqrt(a x² + x)/x -> sqrt(a)
        Assert.Equal(3, At(((a * x * x + 1) / (x * x + a)).LimitAtInfinity(x).Symbolic!, a.Is(3)), 1e-12);
        Assert.Equal(3, At((Expression.Sqrt(a * x * x + x) / x).LimitAtInfinity(x).Symbolic!, a.Is(9)), 1e-12);
    }

    [Fact]
    public void An_unknown_sign_is_reported_and_can_be_assumed()
    {
        _scope.Variable(out var x);
        _scope.Real(out var b);
        var f = Expression.Exp(b * x);
        var e = Assert.Throws<NotSupportedException>(() => f.LimitAtInfinity(x));
        Assert.Contains("sign of b", e.Message);
        using (Assumptions.That(b < 0))
        {
            Assert.Equal(0, f.LimitAtInfinity(x).Value);
        }

        using (Assumptions.That(b > 0))
        {
            Assert.Equal(1, f.LimitAtInfinity(x).Infinity);
        }
        // b x² - x² grows, falls or vanishes: the sign of b - 1 decides
        Assert.Throws<NotSupportedException>(() => (b * x * x - x * x).LimitAtInfinity(x));
        using (Assumptions.That(b > 2))
        {
            Assert.Equal(1, (b * x * x - x * x).LimitAtInfinity(x).Infinity);
        }
    }

    [Fact]
    public void Scale_factors_follow_the_declared_domains()
    {
        // x = u cos v, y = u sin v with g_uu = 1, g_vv = u²
        Expression ScaleFactor(VariableExpression u)
        {
            var v = Expression.Variable("v");
            return new CoordinateSystem("Polar", [u, v], [u * Expression.Cos(v), u * Expression.Sin(v)]).ScaleFactors[1];
        }

        var n = _scope.Variable("n", Domain.NegativeReals);
        _scope.Positive(out var r);
        _scope.Real(out var s);
        Assert.Equal(2, At(ScaleFactor(n), n.Is(-2)), 1e-12);
        Assert.Equal(r, ScaleFactor(r));
        Assert.Equal(2, At(ScaleFactor(s), s.Is(-2)), 1e-12);
        Assert.Equal(2, At(ScaleFactor(s), s.Is(2)), 1e-12);
        Assert.Equal(Expression.Variable("u"), ScaleFactor(Expression.Variable("u")));   // undeclared: u > 0, as usual
    }

    [Fact]
    public void The_sine_is_positive_for_a_polar_angle()
    {
        _scope.Positive(out var r);
        var t = _scope.Variable("t", Domain.Open(0, Expression.Pi));
        var p = Expression.Variable("p");
        var sphere = new CoordinateSystem("Sphere", [r, t, p],
            [r * Expression.Sin(t) * Expression.Cos(p), r * Expression.Sin(t) * Expression.Sin(p), r * Expression.Cos(t)]);
        Assert.DoesNotContain("abs", sphere.ScaleFactors[2].ToString());
        Assert.Equal(2 * Math.Sin(1), At(sphere.ScaleFactors[2], r.Is(2), t.Is(1)), 1e-12);
    }
}
