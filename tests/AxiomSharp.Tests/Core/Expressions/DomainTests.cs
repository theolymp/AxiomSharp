using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Core.Solving;
using Xunit;
using Domain = AxiomSharp.Core.Expressions.Domain;

namespace AxiomSharp.Tests.Core.Expressions;

/// <summary>Domains of symbols, conditions, ranges, definition conditions, guards (stage B2).</summary>
public class DomainTests
{
    [Fact]
    public void Predicate_on_the_variable_reduces_to_an_interval_set()
    {
        // 101 <= z <= 199 as integers: the open interval (100, 200) intersected with Z
        var d = Domain.Integers.Where(v => v > 100 & v < 200);
        Assert.True(d.Contains(101));
        Assert.True(d.Contains(199));
        Assert.False(d.Contains(100));
        Assert.False(d.Contains(200));
        Assert.False(d.Contains(new Rational(301, 2)));   // 150.5 is not an integer
        Assert.True(d.IsInteger && d.IsPositive);
    }

    [Fact]
    public void Named_domains_and_exclusions()
    {
        Assert.True(Domain.Naturals.Contains(0));
        Assert.False(Domain.PositiveIntegers.Contains(0));
        Assert.False(Domain.PositiveReals.Contains(0));
        var punctured = Domain.Reals.Except(0);
        Assert.True(punctured.ExcludesZero);
        Assert.True(punctured.Contains(new Rational(-1, 3)));
        Assert.Equal("ℝ⁺", Domain.PositiveReals.ToString());
        Assert.Equal("ℕ", Domain.Naturals.ToString());
        Assert.Equal("dynamic", Domain.Dynamic.ToString());
        Assert.Equal(Domain.UnitInterval, Domain.Closed(0, 1));
        Assert.True((Domain.Reals & Domain.Naturals).Equals(Domain.Naturals));
    }

    [Fact]
    public void Predicates_with_or_not_and_equality()
    {
        var d = Domain.Reals.Where(v => v.EqualTo(0) | v > 5);
        Assert.True(d.Contains(0));
        Assert.True(d.Contains(6));
        Assert.False(d.Contains(3));
        var e = Domain.Reals.Where(v => !v.EqualTo(2));
        Assert.False(e.Contains(2));
        Assert.True(e.Contains(1));
    }

    [Fact]
    public void Predicate_over_other_symbols_is_rejected_for_a_domain()
    {
        var scope = new SymbolScope();
        scope.Variable(out var y);
        Assert.Throws<NotSupportedException>(() => Domain.Reals.Where(v => v < y));
    }

    [Fact]
    public void Scope_factory_gives_symbols_their_domain()
    {
        var scope = new SymbolScope();
        scope.Variable(out var dyn);
        scope.Variable(out var x, Domain.PositiveReals);
        scope.Positive(out var p);
        scope.Integer(out var n);
        scope.Count(out var k);
        scope.Variable(out var z, v => v > 100 & v < 200);
        var w = scope.Variable("w", Domain.Reals);

        Assert.True(dyn.Domain.IsDynamic);
        Assert.Equal(Domain.PositiveReals, x.Domain);
        Assert.Equal(Domain.PositiveReals, p.Domain);
        Assert.Equal(Domain.Integers, n.Domain);
        Assert.Equal(Domain.Naturals, k.Domain);
        Assert.True(z.Domain.IsReal && z.Domain.Contains(150) && !z.Domain.Contains(200));
        Assert.Equal(Domain.Reals, w.Domain);
    }

    [Fact]
    public void Scope_default_and_strict_policy()
    {
        var reals = new SymbolScope(Domain.Reals);
        reals.Variable(out var a);
        reals.Variable(out var b, Domain.Naturals);
        Assert.Equal(Domain.Reals, a.Domain);
        Assert.Equal(Domain.Naturals, b.Domain);

        var strict = new SymbolScope(policy: DomainPolicy.Explicit);
        Assert.Throws<InvalidOperationException>(() => strict.Variable(out var c));
        strict.Variable(out var d, Domain.Complexes);
        Assert.False(d.Domain.IsDynamic);
        strict.Vector(3, out var v);   // only scalars need a domain
        Assert.True(v.Domain.IsDynamic);
    }

    [Fact]
    public void Shared_by_name_variables_stay_dynamic_and_take_no_guards()
    {
        var x = Expression.Variable("x");
        Assert.True(((VariableExpression)x).Domain.IsDynamic);
        Assert.Throws<InvalidOperationException>(() => ((VariableExpression)x).Guard(v => v > 0, "no"));
    }

    [Fact]
    public void Binding_outside_the_domain_is_rejected()
    {
        var scope = new SymbolScope();
        scope.Variable(out var n, Domain.Naturals);
        var f = n * n;
        Assert.Equal(9, f.Evaluate(n.Is(3)));
        var ex = Assert.Throws<ValueOutsideDomainException>(() => n.Is(-1));
        Assert.Equal(-1, ex.Value);
        Assert.Throws<ValueOutsideDomainException>(() => n.Is(new Rational(1, 2)));
    }

    [Fact]
    public void Relational_operators_build_conditions()
    {
        var scope = new SymbolScope();
        scope.Variable(out var x);
        Condition c = x > 0 & x <= 10;
        Assert.True(c.Holds(x.Is(10)));
        Assert.False(c.Holds(x.Is(0)));
        Assert.True((!c).Holds(x.Is(11)));
        Assert.True(x.IsIn(1, 3).Holds(x.Is(2)));
        Assert.Equal("x > 0 ∧ x ≤ 10", c.ToString());
        Assert.Equal(x, c.Symbols.Select(s => new VariableExpression(s)).First());
    }

    [Fact]
    public void Range_of_expressions_follows_from_the_domains()
    {
        var scope = new SymbolScope();
        scope.Real(out var r);
        scope.Positive(out var p);
        // x^2 for real x is [0, oo); 1/p for p > 0 is (0, oo); p + 1 > 1; -p is negative
        Assert.True(Assumptions.IsNonNegative(r * r));
        Assert.False(Assumptions.IsPositive(r * r));
        Assert.True(Assumptions.IsPositive(1 / p));
        Assert.True(Assumptions.IsPositive(p + 1));
        Assert.True(Assumptions.IsNegative(-p));
        Assert.True(Assumptions.IsNonNegative(Expression.Function("sqrt", p)));
        Assert.True(Assumptions.IsPositive(Expression.Function("exp", r)));
        Assert.Equal(IntervalSet.Of(RealInterval.AtLeast(0)), (r * r).Range);
        // unknown stays unknown: the dynamic variable may be complex
        scope.Variable(out var u);
        Assert.False(Assumptions.IsNonNegative(u * u));
        Assert.Null(u.Range);
        // even powers of a sum of a real and a constant stay non-negative, odd ones do not
        Assert.True(Assumptions.IsNonNegative((r + 1).Power(4)));
        Assert.False(Assumptions.IsNonNegative((r + 1).Power(3)));
    }

    [Fact]
    public void Definition_conditions_come_from_the_parts_of_the_expression()
    {
        var scope = new SymbolScope();
        scope.Variable(out var x);
        scope.Positive(out var p);

        var inv = (1 / x).DefinitionConditions();
        Assert.Equal("x ≠ 0", Assert.Single(inv).Condition.ToString());
        Assert.Empty((1 / p).DefinitionConditions());   // p > 0 already excludes 0

        var root = Expression.Function("sqrt", x - 1).DefinitionConditions();
        Assert.Equal("x ≥ 1", Assert.Single(root).Condition.ToString());
        Assert.Equal(IntervalSet.Of(RealInterval.AtLeast(1)),
            Expression.Function("sqrt", x - 1).DefinitionDomain(x));

        var log = Expression.Function("ln", x).DefinitionConditions();
        Assert.Equal("x > 0", Assert.Single(log).Condition.ToString());
        // the complex reading of ln only excludes zero
        Assert.Equal("x ≠ 0", Assert.Single(Expression.Function("ln", x).DefinitionConditions(real: false)).Condition.ToString());
    }

    [Fact]
    public void Condition_simplification_uses_known_ranges()
    {
        var scope = new SymbolScope();
        scope.Positive(out var p);
        scope.Variable(out var y);
        Assert.Equal(Condition.True, (p > 0).Simplify());
        Assert.Equal(Condition.True, (p + 1 > 1).Simplify());
        Assert.Equal(Condition.False, (p < 0).Simplify());
        Assert.Equal(Condition.True, p.NotEqualTo(0).Simplify());
        // a constant divided by y is positive exactly when y is: 1/y > 0  becomes  y > 0; -1/y > 0 becomes y < 0
        Assert.Equal("y > 0", (1 / y > 0).Simplify().ToString());
        Assert.Equal("y < 0", (-1 / y > 0).Simplify().ToString());
        Assert.Equal("y > 2", (2 * y + 1 > 5).Simplify().ToString());
        Assert.Equal("y < -2", (-2 * y > 4).Simplify().ToString());
        Assert.Equal(Condition.True, ((Expression)3 > 2).Simplify());
    }

    [Fact]
    public void Guards_restrict_the_effective_domain_with_reasons()
    {
        var scope = new SymbolScope();
        scope.Count(out var n);
        n.Guard(v => v <= 6, "toolbox has six slots");
        var eff = n.EffectiveDomain;
        Assert.True(eff.Contains(6));
        Assert.False(eff.Contains(7));
        Assert.False(eff.Contains(-1));
        Assert.Equal("toolbox has six slots", Assert.Single(n.Guards).Reason);
        Assert.Throws<ValueOutsideDomainException>(() => n.Is(7));

        // an Expect guard only warns: it neither restricts nor rejects
        scope.Real(out var v2);
        v2.Expect(v => v < 300000, "faster than light?");
        Assert.True(v2.EffectiveDomain.Contains(1_000_000));
        Assert.Equal(1_000_000, v2.Is(1_000_000).Value);
    }

    [Fact]
    public void Default_guards_are_visible_and_removable()
    {
        var scope = new SymbolScope();
        scope.Length(out var l);
        scope.Length(out var s, allowNegative: true);
        scope.Probability(out var p);
        Assert.Equal("lengths are non-negative", Assert.Single(l.Guards).Reason);
        Assert.True(Assert.Single(l.Guards).IsDefault);
        Assert.Throws<ValueOutsideDomainException>(() => l.Is(-2));
        Assert.Equal(-2, s.Is(-2).Value);
        Assert.Throws<ValueOutsideDomainException>(() => p.Is(2));
        Assert.Equal(1, p.Is(1).Value);
        l.WithoutDefaultGuards();
        Assert.Empty(l.Guards);
        Assert.Equal(-2, l.Is(-2).Value);
    }

    [Fact]
    public void Ambient_assumptions_nest_and_end()
    {
        var scope = new SymbolScope();
        scope.Variable(out var x);
        Assert.False(Assumptions.IsPositive(x));
        using (Assumptions.That(x > 0, "given"))
        {
            Assert.True(Assumptions.IsPositive(x));
            Assert.True(Assumptions.IsPositive(x * x + 1));
            using (Assumptions.That(x < 10))
            {
                Assert.True(Assumptions.IsPositive(10 - x));
            }
        }
        Assert.False(Assumptions.IsPositive(x));
        Assert.Empty(Assumptions.Current);
    }

    private static Expression Root(Expression e, int p, int q) => Expression.Pow(e, new Rational(p, q)).Simplify();

    [Fact]
    public void Roots_and_powers_use_the_known_signs()
    {
        var scope = new SymbolScope();
        scope.NonNegative(out var x);
        scope.Positive(out var y);
        scope.Real(out var r);
        scope.Variable(out var z);
        var n = scope.Variable("n", Domain.NegativeReals);
        Assert.Equal(x, Root(x * x, 1, 2));
        Assert.Equal(x, Root(x * x * x, 1, 3));
        Assert.Equal((2 * x).Simplify(), Expression.Function("sqrt", 4 * x * x).Simplify());
        Assert.Equal(3, Root(n * n, 1, 2).Evaluate(n.Is(-3)));                        // -n
        Assert.Equal(Expression.Abs(r), Root(r * r, 1, 2));
        Assert.Equal("((z^2)^(1/2))", Root(z * z, 1, 2).ToString());                  // nothing is known about z
        Assert.Equal("((r^3)^(1/3))", Root(r * r * r, 1, 3).ToString());              // the root of a negative number is not real
        Assert.Equal((r * r).Simplify(), Root(Expression.Pow(r, 4), 1, 2));           // r^4 = (r²)², no bars needed
        // sqrt(r² z) = |r| sqrt(z) for every z; (y^r)^z = y^(r z)
        Assert.Equal(6, Expression.Function("sqrt", r * r * z).Simplify().Evaluate(r.Is(-3), z.Is(4)));
        Assert.DoesNotContain("r^2", Expression.Function("sqrt", r * r * z).Simplify().ToString());
        Assert.Equal(Expression.Pow(y, (r * z).Simplify()), Expression.Pow(Expression.Pow(y, r), z).Simplify());
        Assert.Equal("((r^z)^2)", Expression.Pow(Expression.Pow(r, z), 2).Simplify().ToString());
        // sqrt(x² y) stays a product; an odd power that cannot leave stays inside: (r^4)^(1/3) has no |r| r^(1/3)
        Assert.Equal("((r^4)^(1/3))", Root(Expression.Pow(r, 4), 1, 3).ToString());
        Assert.Equal(12, Root(x * x / (y * y), 1, 2).Evaluate(x.Is(24), y.Is(2)));
    }

    [Fact]
    public void Logarithms_exponentials_and_absolute_values_of_products()
    {
        var scope = new SymbolScope();
        scope.Positive(out var x);
        scope.Real(out var r);
        Expression ln = Expression.Function("ln", x);
        Assert.Equal((2 * ln).Simplify(), Expression.Function("ln", x * x).Simplify());
        Assert.Equal((x * x).Simplify(), Expression.Exp(2 * ln).Simplify());
        Assert.Equal((x * Expression.Abs(r)).Simplify(), Expression.Abs(x * r).Simplify());
        Assert.Equal("ln((r^2))", Expression.Function("ln", r * r).Simplify().ToString());   // 2 ln|r|, not 2 ln r
    }

    [Fact]
    public void Refine_leaves_everything_else_as_it_is()
    {
        var scope = new SymbolScope();
        scope.Positive(out var x);
        var f = x + x + Expression.Function("ln", Expression.Abs(x));
        Assert.Equal(x + x + Expression.Function("ln", x), Assumptions.Refine(f));
    }

    [Fact]
    public void Ranges_of_elementary_functions()
    {
        var scope = new SymbolScope();
        scope.Positive(out var x);
        scope.Real(out var r);
        var t = scope.Variable("t", Domain.Open(0, Expression.Pi));
        var c = scope.Variable("c", Domain.Closed(-Expression.Pi / 2, Expression.Pi / 2));
        Assert.True(Assumptions.IsPositive(Expression.Sin(t)));
        Assert.True(Assumptions.IsNonNegative(Expression.Cos(c)));
        Assert.False(Assumptions.IsPositive(Expression.Cos(c)));                       // cos(π/2) = 0
        Assert.False(Assumptions.IsNonNegative(Expression.Cos(t)));
        Assert.False(Assumptions.IsNonNegative(Expression.Sin(r)));
        Assert.True(Assumptions.IsPositive(Expression.Function("cosh", r)));
        Assert.True(Assumptions.IsPositive(Expression.Function("sinh", x)));
        Assert.False(Assumptions.IsPositive(Expression.Function("sinh", r)));
        Assert.True(Assumptions.IsNegative(Expression.Function("arctan", -x)));
        Assert.True(Assumptions.IsPositive(Expression.Function("ln", x + 1)));
        Assert.False(Assumptions.IsPositive(Expression.Function("ln", x)));
        Assert.True(Assumptions.IsPositive(Expression.Pow(x, r)));
        Assert.True(Assumptions.IsPositive(Expression.Pi));
        Assert.False(Assumptions.IsReal(Expression.Function("ln", r)));
    }
}
