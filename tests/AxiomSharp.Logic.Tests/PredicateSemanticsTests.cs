using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using Xunit;
using Expression = AxiomSharp.Core.Expressions.Expression;

namespace AxiomSharp.Logic.Tests;

/// <summary>Evaluation of first-order formulas in finite structures and the syntactic rewrites.</summary>
public class PredicateSemanticsTests
{
    private static readonly Expression X = Expression.Variable("x");
    private static readonly Expression Y = Expression.Variable("y");
    private static readonly Expression Z = Expression.Variable("z");
    private static readonly Expression W = Expression.Variable("w");

    private static PredicateExpression P(Expression t) => PredicateExpression.CreatePredicate("P", t);
    private static PredicateExpression Q(Expression t) => PredicateExpression.CreatePredicate("Q", t);
    private static PredicateExpression R(Expression a, Expression b) => PredicateExpression.CreatePredicate("R", a, b);

    // ------------------------------------------------------------------ evaluation

    [Fact]
    public void CompositeFormulaOverFiniteDomain()
    {
        var m = new Interpretation<int>(Enumerable.Range(0, 10))
            .WithPredicate("Even", n => n % 2 == 0)
            .WithPredicate("Odd", n => n % 2 == 1);
        // every even number is not odd: true; every number is even or odd: true; some number is both: false
        var even = PredicateExpression.CreatePredicate("Even", X);
        var odd = PredicateExpression.CreatePredicate("Odd", X);
        Assert.True(m.IsModelOf(X.ForAll(even.Implies(odd.Not()))));
        Assert.True(m.IsModelOf(X.ForAll(even.Or(odd))));
        Assert.False(m.IsModelOf(X.Exists(even.And(odd))));
    }

    [Fact]
    public void NestedQuantifiersAndOrderOfQuantifiers()
    {
        // on {0,...,4} with <: "every x has a larger y" fails at x = 4; "some y is >= every x" holds (y = 4)
        var m = new Interpretation<int>(Enumerable.Range(0, 5)).WithPredicate("Less", (a, b) => a < b);
        var less = PredicateExpression.CreatePredicate("Less", X, Y);
        Assert.False(m.IsModelOf(X.ForAll(Y.Exists(less))));
        Assert.True(m.IsModelOf(Y.Exists(X.ForAll(less.Not()))));
        // the counterexample is reported
        var solution = Steps.Capture(() => m.IsModelOf(X.ForAll(Y.Exists(less))));
        Assert.Contains(solution.Steps, s => s.Description == "Counterexample x = 4");
    }

    [Fact]
    public void FunctionSymbolsAndEquality()
    {
        // Z_5 with addition (commutative) and subtraction (not commutative: 1 - 0 = 1, 0 - 1 = 4)
        var m = new Interpretation<int>(Enumerable.Range(0, 5))
            .WithFunction("plus", (a, b) => (a + b) % 5)
            .WithFunction("minus", (a, b) => ((a - b) % 5 + 5) % 5)
            .WithConstant("zero", 0);
        var comm = (string f) => X.ForAll(Y.ForAll(PredicateExpression.Equal(Term.Function(f, X, Y), Term.Function(f, Y, X))));
        Assert.True(m.IsModelOf(comm("plus")));
        Assert.False(m.IsModelOf(comm("minus")));
        // neutral element and inverses: forall x x + 0 = x, forall x exists y x + y = 0
        Assert.True(m.IsModelOf(X.ForAll(PredicateExpression.Equal(Term.Function("plus", X, Term.Constant("zero")), X))));
        Assert.True(m.IsModelOf(X.ForAll(Y.Exists(PredicateExpression.Equal(Term.Function("plus", X, Y), Term.Constant("zero"))))));
    }

    [Fact]
    public void ArithmeticTermsOverRationals()
    {
        var domain = Enumerable.Range(-3, 7).Select(i => (Rational)i);
        var m = new Interpretation<Rational>(domain).WithPredicate("NonNegative", r => r >= 0);
        // x^2 >= 0 for all x; x^2 = 4 has the solutions -2, 2; x^2 = 2 has none (sqrt 2 is irrational)
        Assert.True(m.IsModelOf(X.ForAll(PredicateExpression.CreatePredicate("NonNegative", X * X))));
        Assert.True(m.IsModelOf(X.Exists(PredicateExpression.Equal(X * X, Expression.Constant(4)))));
        Assert.False(m.IsModelOf(X.Exists(PredicateExpression.Equal(X * X, Expression.Constant(2)))));
        var solutions = m.SatisfyingAssignments(PredicateExpression.Equal(X * X, Expression.Constant(4))).Select(a => a["x"]).ToArray();
        Assert.Equal(new Rational[] { -2, 2 }, solutions);
    }

    [Fact]
    public void BoundedQuantifiersAndRelations()
    {
        var m = new Interpretation<int>([1, 2, 3, 4])
            .WithSubset("S", [2, 4])
            .WithRelation("R", [[1, 2], [2, 3], [3, 4]]);
        var even = new Interpretation<int>([1, 2, 3, 4]).WithSubset("S", [2, 4]).WithPredicate("Even", n => n % 2 == 0);
        var s = Expression.Variable("S");
        // all elements of S are even; some element of S is 3: false
        Assert.True(even.IsModelOf(X.ForAllIn(s, PredicateExpression.CreatePredicate("Even", X))));
        Assert.False(even.IsModelOf(X.ExistsIn(s, PredicateExpression.Equal(X, Expression.Constant(3)))));
        // R(x, y) holds for exactly the three listed pairs; R is not symmetric
        Assert.Equal(3, m.SatisfyingAssignments(R(X, Y)).Count());
        Assert.False(m.IsModelOf(X.ForAll(Y.ForAll(R(X, Y).Implies(R(Y, X))))));
        // free variables need an assignment
        Assert.True(m.Evaluate(R(X, Y), ("x", 2), ("y", 3)));
        Assert.Throws<ArgumentException>(() => m.IsModelOf(R(X, Y)));
        Assert.Throws<InvalidOperationException>(() => m.IsModelOf(X.ForAll(Q(X))));
    }

    [Fact]
    public void FiniteDomainEvaluatesCompositeFormulas()
    {
        var domain = new FiniteDomain<int>([2, 4, 6]);
        domain.AddPredicate("Even", (int n) => n % 2 == 0);
        domain.AddPredicate("Big", (int n) => n > 5);
        var even = PredicateExpression.CreatePredicate("Even", X);
        var big = PredicateExpression.CreatePredicate("Big", X);
        // forall x (Big(x) => Even(x)) is true, forall x (Even(x) => Big(x)) fails at 2
        Assert.True(QuantifierEvaluator.Evaluate(domain, X.ForAll(big.Implies(even))));
        Assert.False(QuantifierEvaluator.Evaluate(domain, X.ForAll(even.Implies(big))));
    }

    // ------------------------------------------------------------------ syntax

    [Fact]
    public void FreeAndBoundVariables()
    {
        // (forall x R(x, y)) and P(x): the first x is bound, the second free; y is free
        var f = X.ForAll(R(X, Y)).And(P(X));
        Assert.Equal(new[] { "x", "y" }, PredicateLogic.FreeVariables(f));
        Assert.Equal(new[] { "x" }, PredicateLogic.BoundVariables(f));
        Assert.False(PredicateLogic.IsSentence(f));
        Assert.True(PredicateLogic.IsSentence(X.ForAll(Y.Exists(R(X, Y)))));
        // constants are 0-ary function terms, not variables
        Assert.Empty(PredicateLogic.FreeVariables(P(Term.Constant("a"))));
    }

    [Fact]
    public void CaptureAvoidingSubstitution()
    {
        // (forall y R(x, y))[x := y]: renaming y to y1 keeps the substituted y free
        var f = Y.ForAll(R(X, Y));
        var g = PredicateLogic.Substitute(f, X, Y);
        Assert.Equal(Expression.Variable("y1").ForAll(R(Y, Expression.Variable("y1"))), g);
        // no capture possible: plain replacement
        Assert.Equal(Y.ForAll(R(Term.Function("f", Z), Y)), PredicateLogic.Substitute(f, X, Term.Function("f", Z)));
        // bound occurrences are not replaced
        Assert.Equal(X.ForAll(P(X)), PredicateLogic.Substitute(X.ForAll(P(X)), X, Term.Constant("a")));
        Assert.Equal(P(Term.Constant("a")), PredicateLogic.Substitute(P(X), X, Term.Constant("a")));
    }

    [Fact]
    public void QuantifierNegationLaws()
    {
        // not forall x (P(x) => Q(x))  ==  exists x (P(x) and not Q(x))
        var f = X.ForAll(P(X).Implies(Q(X))).Not();
        Assert.Equal(X.Exists(P(X).And(Q(X).Not())), PredicateLogic.ToNegationNormalForm(f));
        // not exists x forall y R(x, y)  ==  forall x exists y not R(x, y)
        var g = X.Exists(Y.ForAll(R(X, Y))).Not();
        Assert.Equal(X.ForAll(Y.Exists(R(X, Y).Not())), PredicateLogic.ToNegationNormalForm(g));
        // bounded: not forall x in S P(x)  ==  exists x in S not P(x)
        var s = Expression.Variable("S");
        Assert.Equal(X.ExistsIn(s, P(X).Not()), PredicateLogic.ToNegationNormalForm(X.ForAllIn(s, P(X)).Not()));
        var steps = Steps.Capture(() => PredicateLogic.ToNegationNormalForm(f)).Steps;
        Assert.Contains(steps, st => st.Rule == "quantifier negation");
    }

    [Fact]
    public void PrenexNormalForm()
    {
        // (forall x P(x)) and (exists x Q(x))  ==  forall x exists x1 (P(x) and Q(x1))
        var f = X.ForAll(P(X)).And(X.Exists(Q(X)));
        var x1 = Expression.Variable("x1");
        Assert.Equal(X.ForAll(x1.Exists(P(X).And(Q(x1)))), PredicateLogic.ToPrenexNormalForm(f));
        // P(x) and forall x Q(x): the free x must not be captured, so the bound one is renamed
        Assert.Equal(x1.ForAll(P(X).And(Q(x1))), PredicateLogic.ToPrenexNormalForm(P(X).And(X.ForAll(Q(X)))));
        // (forall x P(x)) => Q(y)  ==  exists x (not P(x) or Q(y))
        Assert.Equal(X.Exists(P(X).Not().Or(Q(Y))), PredicateLogic.ToPrenexNormalForm(X.ForAll(P(X)).Implies(Q(Y))));
        Assert.True(PredicateLogic.IsPrenex(PredicateLogic.ToPrenexNormalForm(f)));
        Assert.False(PredicateLogic.IsPrenex(f));
    }

    [Fact]
    public void Skolemisation()
    {
        // forall x exists y R(x, y)  ->  forall x R(x, sk1(x))
        Assert.Equal(X.ForAll(R(X, Term.Function("sk1", X))), PredicateLogic.Skolemize(X.ForAll(Y.Exists(R(X, Y)))));
        // exists x forall y R(x, y)  ->  forall y R(sk1, y) with a Skolem constant
        Assert.Equal(Y.ForAll(R(Term.Constant("sk1"), Y)), PredicateLogic.Skolemize(X.Exists(Y.ForAll(R(X, Y)))));
        // forall x exists y forall z exists w S(x,y,z,w)  ->  forall x forall z S(x, sk1(x), z, sk2(x, z))
        var f = X.ForAll(Y.Exists(Z.ForAll(W.Exists(PredicateExpression.CreatePredicate("S", X, Y, Z, W)))));
        var expected = X.ForAll(Z.ForAll(PredicateExpression.CreatePredicate("S", X, Term.Function("sk1", X), Z, Term.Function("sk2", X, Z))));
        Assert.Equal(expected, PredicateLogic.Skolemize(f));
    }

    [Fact]
    public void Miniscoping()
    {
        var a = Term.Constant("a");
        // forall distributes over and, exists over or
        Assert.Equal(X.ForAll(P(X)).And(X.ForAll(Q(X))), PredicateLogic.Miniscope(X.ForAll(P(X).And(Q(X)))));
        Assert.Equal(X.Exists(P(X)).Or(X.Exists(Q(X))), PredicateLogic.Miniscope(X.Exists(P(X).Or(Q(X)))));
        // a quantifier moves past the parts without its variable (the order of the parts is kept)
        Assert.Equal(X.ForAll(P(X)).Or(Q(Y)), PredicateLogic.Miniscope(X.ForAll(P(X).Or(Q(Y)))));
        Assert.Equal(Q(Y).And(X.Exists(P(X))), PredicateLogic.Miniscope(X.Exists(Q(Y).And(P(X)))));
        // a quantifier over a variable that does not occur is dropped
        Assert.Equal(P(a), PredicateLogic.Miniscope(X.ForAll(P(a))));
        // forall x forall y (P(x) or Q(y)): the quantifiers are exchanged so that both reach their atom
        Assert.Equal(X.ForAll(P(X)).Or(Y.ForAll(Q(Y))), PredicateLogic.Miniscope(X.ForAll(Y.ForAll(P(X).Or(Q(Y))))));
        // nothing to do: exists x (P(x) and Q(x)) and forall x exists y R(x, y)
        Assert.Equal(X.Exists(P(X).And(Q(X))), PredicateLogic.Miniscope(X.Exists(P(X).And(Q(X)))));
        Assert.Equal(X.ForAll(Y.Exists(R(X, Y))), PredicateLogic.Miniscope(X.ForAll(Y.Exists(R(X, Y)))));
        // bounded quantifiers are expanded first: forall x in S Q(y)  ==  forall x (not S(x) or Q(y))  ==  (forall x not S(x)) or Q(y)
        var s = Expression.Variable("S");
        var sx = PredicateExpression.CreatePredicate("S", X);
        Assert.Equal(X.ForAll(sx.Not()).Or(Q(Y)), PredicateLogic.Miniscope(X.ForAllIn(s, Q(Y))));
        var steps = Steps.Capture(() => PredicateLogic.Miniscope(X.ForAll(P(X).And(Q(X))))).Steps;
        Assert.Contains(steps, st => st.Rule == "miniscoping");
    }

    [Fact]
    public void MiniscopedSkolemFormHasSmallerArity()
    {
        // forall x exists y (P(x) and Q(y)): the witness y does not depend on x.
        // miniscoped: forall x P(x) and exists y Q(y), so y becomes a constant; classically sk1(x)
        var f = X.ForAll(Y.Exists(P(X).And(Q(Y))));
        var sk = Term.Constant("sk1");
        Assert.Equal(X.ForAll(P(X).And(Q(sk))), PredicateLogic.Skolemize(f));
        Assert.Equal(X.ForAll(P(X).And(Q(Term.Function("sk1", X)))), PredicateLogic.Skolemize(f, miniscope: false));

        // forall x exists y forall z exists w (R(x, y) and R(z, w)) splits into two independent parts:
        // w depends only on z, not on x: forall x forall z (R(x, sk1(x)) and R(z, sk2(z)))
        var g = X.ForAll(Y.Exists(Z.ForAll(W.Exists(R(X, Y).And(R(Z, W))))));
        Assert.Equal(X.ForAll(Z.ForAll(R(X, Term.Function("sk1", X)).And(R(Z, Term.Function("sk2", Z))))), PredicateLogic.Skolemize(g));
        Assert.Equal(X.ForAll(Z.ForAll(R(X, Term.Function("sk1", X)).And(R(Z, Term.Function("sk2", X, Z))))),
            PredicateLogic.Skolemize(g, miniscope: false));

        // prenex form with miniscoping: existential quantifiers are put first where allowed
        // (forall x P(x)) and (exists x Q(x))  ==  exists x1 forall x (P(x) and Q(x1))
        var x1 = Expression.Variable("x1");
        Assert.Equal(x1.Exists(X.ForAll(P(X).And(Q(x1)))), PredicateLogic.ToPrenexNormalForm(X.ForAll(P(X)).And(X.Exists(Q(X))), miniscope: true));

        // the constant witness works: in {0, 1, 2} with P everything and Q = {2}, sk1 = 2 satisfies the Skolem form
        var m = new Interpretation<int>([0, 1, 2]).WithPredicate("P", _ => true).WithPredicate("Q", d => d == 2);
        Assert.True(m.IsModelOf(f));
        Assert.True(m.WithConstant("sk1", 2).IsModelOf(PredicateLogic.Skolemize(f)));
        Assert.False(m.WithConstant("sk1", 0).IsModelOf(PredicateLogic.Skolemize(f)));
    }

    [Fact]
    public void SkolemFormIsSatisfiedByAWitnessFunction()
    {
        // forall x exists y y = x + 1 (mod 5) holds; its Skolem form holds when sk1 is the successor function
        var m = new Interpretation<int>(Enumerable.Range(0, 5)).WithPredicate("R", (a, b) => b == (a + 1) % 5);
        var f = X.ForAll(Y.Exists(R(X, Y)));
        Assert.True(m.IsModelOf(f));
        Assert.True(m.WithFunction("sk1", a => (a + 1) % 5).IsModelOf(PredicateLogic.Skolemize(f)));
        Assert.False(m.WithFunction("sk1", a => a).IsModelOf(PredicateLogic.Skolemize(f)));
    }

    [Fact]
    public void RewritesPreserveTruthInAllSmallStructures()
    {
        // independent semantic check: NNF, miniscoped and prenex forms agree with the original in every structure on {0, 1}
        // with all 16 binary relations R and all 4 unary predicates P
        var formulas = new BooleanExpression[]
        {
            X.ForAll(Y.Exists(R(X, Y))).Implies(Y.Exists(X.ForAll(R(X, Y)))).Not(),
            X.ForAll(P(X)).Iff(X.Exists(R(X, X))),
            X.Exists(P(X)).Xor(Y.ForAll(X.Exists(R(Y, X).And(P(X))))),
            X.ForAll(P(X).Or(X.Exists(R(X, X)))).And(X.Exists(P(X).Not())),
            X.ForAll(Y.Exists(P(X).And(P(Y).Not()).Or(R(X, X)))),
            X.Exists(Y.ForAll(R(X, Y).Or(P(Y)).And(R(X, X)))).Iff(Y.ForAll(X.ForAll(R(Y, X).Not().Or(P(Y))))),
            X.ForAll(Y.ForAll(P(X).Or(P(Y).Not()).And(R(X, Y).Or(P(Y))))),
        };
        var pairs = new[] { (0, 0), (0, 1), (1, 0), (1, 1) };
        for (int r = 0; r < 16; r++)
        {
            for (int p = 0; p < 4; p++)
            {
                var rel = pairs.Where((_, i) => (r >> i & 1) == 1).ToList();
                int pp = p;
                var m = new Interpretation<int>([0, 1])
                    .WithPredicate("R", (a, b) => rel.Contains((a, b)))
                    .WithPredicate("P", a => (pp >> a & 1) == 1);
                foreach (var f in formulas)
                {
                    bool expected = m.IsModelOf(f);
                    Assert.Equal(expected, m.IsModelOf(PredicateLogic.ToNegationNormalForm(f)));
                    Assert.Equal(expected, m.IsModelOf(PredicateLogic.ToPrenexNormalForm(f)));
                    Assert.Equal(expected, m.IsModelOf(PredicateLogic.Miniscope(f)));
                    Assert.Equal(expected, m.IsModelOf(PredicateLogic.ToPrenexNormalForm(f, miniscope: true)));
                }
            }
        }
    }

    [Fact]
    public void Latex()
    {
        Assert.Equal(@"\forall x\, \left(P\left(x\right) \Rightarrow Q\left(x\right)\right)",
            BooleanNormalForms.ToLatex(X.ForAll(P(X).Implies(Q(X)))));
        Assert.Equal(@"\neg \forall x\, \exists y\, R\left(x, y\right)", BooleanNormalForms.ToLatex(X.ForAll(Y.Exists(R(X, Y))).Not()));
        Assert.Equal(@"\left(\forall x\, P\left(x\right)\right) \wedge Q\left(f\left(x\right)\right)",
            BooleanNormalForms.ToLatex(X.ForAll(P(X)).And(Q(Term.Function("f", X)))));
    }

    [Fact]
    public void SimplifyWorksInsideQuantifiers()
    {
        var p = P(X);
        // the body is simplified: forall x (P(x) and P(x)) = forall x P(x); exists x (P(x) or not P(x)) = true
        Assert.Equal(X.ForAll(p), X.ForAll(p & p).Simplify());
        Assert.Equal(BooleanExpression.True, X.Exists(p | !p).Simplify());
        // a quantifier over a variable that is not free is dropped: forall x Q(y) = Q(y)
        Assert.Equal(Q(Y), X.ForAll(Q(Y)).Simplify());
        // inside a larger formula: (forall x (P(x) or false)) and true = forall x P(x)
        Assert.Equal(X.ForAll(p), (X.ForAll(p | BooleanExpression.False) & BooleanExpression.True).Simplify());
        // bounded: forall x in S true = true, but exists x in S true stays (S might be empty)
        var s = Expression.Variable("S");
        Assert.Equal(BooleanExpression.True, X.ForAllIn(s, p | !p).Simplify());
        Assert.IsType<BoundedExistentialQuantifierExpression>(X.ExistsIn(s, p | !p).Simplify());

        // the normal form reaches into the body: forall x (P(x) and (Q(x) or R(x, y))) has the DNF body
        // (P(x) and Q(x)) or (P(x) and R(x, y))
        var dnf = X.ForAll(p & (Q(X) | R(X, Y))).ToNormalForm();
        var body = Assert.IsType<UniversalQuantifierExpression>(dnf).Predicate;
        Assert.IsType<OrExpression>(body);
        // equivalence checked in all structures over {0, 1, 2} with P = even, Q = 1, R = less
        var m = new Interpretation<int>([0, 1, 2]).WithPredicate("P", a => a % 2 == 0).WithPredicate("Q", a => a == 1)
            .WithPredicate("R", (a, b) => a < b);
        foreach (var y in new[] { 0, 1, 2 })
        {
            Assert.Equal(m.Evaluate(X.ForAll(p & (Q(X) | R(X, Y))), ("y", y)), m.Evaluate(dnf, ("y", y)));
        }
    }
}
