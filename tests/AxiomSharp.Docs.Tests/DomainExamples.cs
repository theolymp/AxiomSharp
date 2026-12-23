using AxiomSharp.Calculus;
using AxiomSharp.Core.Solving;
using Domain = AxiomSharp.Core.Expressions.Domain;

namespace AxiomSharp.Docs.Tests;

/// <summary>Samples for docs/articles/domains.md (domains, conditions, guards, assumptions, solving).</summary>
public class DomainExamples
{
    [Fact]
    public void DomainsOnVariables()
    {
        #region Domains
        var scope = new SymbolScope();

        // explicit form: pass the domain
        scope.Variable(out var x, Domain.PositiveReals);          // x ∈ ℝ⁺
        scope.Variable(out var n, Domain.Naturals);               // n ∈ ℕ = {0, 1, 2, …}
        scope.Variable(out var z, Domain.Integers.Where(v => v > 100 & v < 200));   // z ∈ {101, …, 199}

        // short forms
        scope.Positive(out var p);                                // ℝ⁺
        scope.Count(out var k);                                   // ℕ
        scope.Variable(out var w, v => v > 0 & v < 10);           // real, restricted by a predicate
        var t = scope.Variable("t", Domain.Closed(0, 1));         // by explicit name: t ∈ [0, 1]

        bool inside = z.Domain.Contains(150);                     // true
        string text = x.Domain.ToString();                        // "ℝ⁺"
        #endregion

        Assert.True(inside);
        Assert.False(z.Domain.Contains(200));
        Assert.Equal("ℝ⁺", text);
        Assert.Equal(x.Domain, p.Domain);
        Assert.Equal(n.Domain, k.Domain);
        Assert.True(w.Domain.Contains(5) && !w.Domain.Contains(10));
        Assert.Equal(Domain.UnitInterval, t.Domain);
        Assert.Throws<ValueOutsideDomainException>(() => n.Is(-1));   // evaluation outside the domain fails
    }

    [Fact]
    public void DynamicVariables()
    {
        #region Dynamic
        var scope = new SymbolScope();
        scope.Variable(out var x);                                // no domain: dynamic, no assumption at all
        bool dynamic = x.Domain.IsDynamic;                        // true

        var reals = new SymbolScope(Domain.Reals);                // default for every scalar of this scope
        reals.Variable(out var a);                                // a ∈ ℝ
        reals.Variable(out var b, Domain.Naturals);               // explicit wins

        var strict = new SymbolScope(policy: DomainPolicy.Explicit);   // a variable without domain is an error
        #endregion

        Assert.True(dynamic);
        Assert.Equal(Domain.Reals, a.Domain);
        Assert.Equal(Domain.Naturals, b.Domain);
        Assert.Throws<InvalidOperationException>(() => strict.Variable(out var c));
    }

    [Fact]
    public void ConditionsAreData()
    {
        #region Conditions
        var scope = new SymbolScope();
        scope.Variables(out var x, out var y);

        Condition c = x > 0 & x <= 10;                // relational operators build conditions, not bools
        Condition d = y.NotEqualTo(0);                // = and ≠ have no operator: EqualTo / NotEqualTo
        Condition e = x.IsIn(1, 3);                   // 1 ≤ x ≤ 3

        bool holds = c.Holds(x.Is(10));               // evaluate with bound values
        Condition simplified = (1 / y > 0).Simplify();    // y > 0
        #endregion

        Assert.True(holds);
        Assert.False(c.Holds(x.Is(0)));
        Assert.Equal("y ≠ 0", d.ToString());
        Assert.True(e.Holds(x.Is(2)));
        Assert.Equal("y > 0", simplified.ToString());
    }

    [Fact]
    public void ClosedConditionsAndFluentSolving()
    {
        #region ClosedConditions
        var x = Expression.Variable("x");

        // a condition without free symbols is a C# condition: decided exactly, never wrongly
        bool smaller = Expression.Pi < 4 ? true : false;                          // true
        Condition both = Expression.Pi < 4 && x > 0;                              // && and || still build conditions
        bool? undecided = (x > 0).Decide();                                       // null: x is free

        // explicit form of the solvers, then the short forms
        var explicitRoots = new EquationSolver().Solve(x * x - 4, "x");           // f = 0
        var roots = (x * x - 4).Solve(x);                                         // f = 0, shortest
        var linear = (2 * x + 1).Solve(x, 7);                                     // f = rhs
        var interval = (x * x < 4).Solve(x);                                      // inequality: (-2, 2)
        var points = (x * x).EqualTo(4).Solve(x);                                 // equation as a condition: {-2, 2}
        #endregion

        Assert.True(smaller);
        Assert.Null(both.Decide());
        Assert.Null(undecided);
        Assert.Equal(explicitRoots.Solutions.Select(s => s.ToString()), roots.Solutions.Select(s => s.ToString()));
        Assert.Equal("3", Assert.Single(linear.Solutions).ToString());
        Assert.Equal(IntervalSet.Of(RealInterval.Open(-2, 2)), interval.Solution);
        Assert.Equal(IntervalSet.Points(-2, 2), points.Solution);
    }

    [Fact]
    public void DefinitionDomainAndRange()
    {
        #region DefinitionRange
        var scope = new SymbolScope();
        scope.Variable(out var x);
        scope.Real(out var r);

        // where is it defined? derived from the parts of the expression
        var inverse = (1 / x).DefinitionConditions();                              // x ≠ 0
        var root = Expression.Function("sqrt", x - 1);
        IntervalSet where = root.DefinitionDomain(x);                              // [1, ∞)

        // what values can it take? a proven superset
        IntervalSet? range = (r * r).Range;                                        // [0, ∞)
        bool nonNegative = Assumptions.IsNonNegative(r * r);                       // true
        #endregion

        Assert.Equal("x ≠ 0", Assert.Single(inverse).Condition.ToString());
        Assert.Equal(IntervalSet.Of(RealInterval.AtLeast(1)), where);
        Assert.Equal(IntervalSet.Of(RealInterval.AtLeast(0)), range);
        Assert.True(nonNegative);
    }

    [Fact]
    public void GuardsAndDefaults()
    {
        #region Guards
        var scope = new SymbolScope();

        // explicit form: a guard is a condition with a reason and a strength
        scope.Count(out var n);
        n.Guard(v => v <= 6, "toolbox has six slots", GuardStrength.Require);
        // short forms: Require / Assume / Expect
        scope.Real(out var speed);
        speed.Expect(v => v < 299_792_458, "faster than light?");

        // sensible defaults come from the meaning of the symbol, and are visible and removable
        scope.Length(out var side);                      // side ≥ 0, guard "lengths are non-negative"
        scope.Length(out var offset, allowNegative: true);   // a signed quantity: no guard
        side.WithoutDefaultGuards();                     // or remove it later

        Domain allowed = n.EffectiveDomain;              // ℕ ∩ [0, 6]
        #endregion

        Assert.True(allowed.Contains(6) && !allowed.Contains(7));
        Assert.Empty(side.Guards);
        Assert.Empty(offset.Guards);
        Assert.Equal(GuardStrength.Expect, speed.Guards.Single().Strength);
        Assert.Throws<ValueOutsideDomainException>(() => n.Is(7));
    }

    [Fact]
    public void AssumptionsInABlock()
    {
        #region Assumptions
        var scope = new SymbolScope();
        scope.Variable(out var x);
        var f = Expression.Function("sqrt", x * x);

        Expression plain = f.Simplify();                       // sqrt(x²): x may be negative or complex
        Expression assumed;
        using (Assumptions.That(x >= 0, "given"))              // nestable, ends with the block
        {
            assumed = f.Simplify();                            // x
        }
        #endregion

        Assert.Equal("sqrt", Assert.IsType<FunctionExpression>(plain).FunctionName);   // stays a root (x*x may read x^2)
        Assert.Equal(x, assumed);
    }

    [Fact]
    public void AssumptionsInCalculus()
    {
        #region AssumptionsInCalculus
        var scope = new SymbolScope();
        scope.Positive(out var x);
        scope.Positive(out var a);
        scope.Real(out var b);

        var root = Expression.Pow(4 * x * x * b, new Rational(1, 2)).Simplify();   // 2 x b^(1/2)
        var F = (1 / x).Integrate(x);                                              // ln x, without the bars
        var pole = (1 / x).Limit(x, 0);                                            // +∞: x > 0 comes from the right
        var decay = Expression.Exp(-a * x).LimitAtInfinity(x);                     // 0, since a > 0
        var slope = (Expression.Sin(b * x) / x).Limit(x, 0);                       // b, for every b
        #endregion

        Assert.Equal(12, root.Evaluate(x.Is(2), b.Is(9)));
        Assert.Equal(Expression.Function("ln", x), F);
        Assert.Equal(1, pole.Infinity);
        Assert.Equal(0, decay.Value);
        Assert.Equal(b, slope.Symbolic);
    }

    [Fact]
    public void SolvingRespectsDomains()
    {
        #region SolveDomain
        var scope = new SymbolScope();
        scope.Positive(out var x);
        scope.Variable(out var y);
        var solver = new EquationSolver();

        // y = 1/x, i.e. x·y − 1 = 0, solved for x: x = 1/y, valid for y > 0 because x is positive
        var inverse = solver.Solve(x * y - 1, x);
        var needs = inverse.Requirements.Single().Condition;   // y > 0

        // x² = 4 with x > 0: only 2; the discarded root is reported with the reason
        var r = solver.Solve(x * x - 4, x);                    // Solutions = {2}
        var discarded = r.Discarded.Single();                  // -2: x ∈ ℝ⁺
        #endregion

        Assert.Equal("2", r.Solutions.Single().ToString());
        Assert.Equal("-2", discarded.Solution.ToString());
        Assert.Equal("y > 0", needs.ToString());
    }

    [Fact]
    public void WordProblem()
    {
        #region Problem
        var scope = new SymbolScope();
        scope.Length(out var side);                            // lengths are non-negative by default

        var solution = new Problem("Square of area 9")
            .Equation(side * side, 9)                          // side² = 9
            .Solve();

        var answer = solution.Single;                          // 3
        string why = solution.Discarded.Single().Reason;       // "side ≥ 0 (lengths are non-negative)"
        string worked = solution.Steps.ToString();             // the worked solution, including the discarded root
        #endregion

        Assert.Equal("3", answer.ToString());
        Assert.Contains("lengths are non-negative", why);
        Assert.Contains("Discard", worked);
    }
}
