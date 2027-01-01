using AxiomSharp.Logic;

namespace AxiomSharp.Docs.Tests;

/// <summary>Samples for the predicate-logic sections of docs/modules/logic.md.</summary>
public class PredicateLogicExamples
{
    [Fact]
    public void EvaluateInAStructure()
    {
        #region EvaluateInAStructure
        var x = Expression.Variable("x");
        var y = Expression.Variable("y");
        var less = PredicateExpression.CreatePredicate("Less", x, y);

        // the structure ({0, ..., 4}, <, successor mod 5)
        var m = new Interpretation<int>(Enumerable.Range(0, 5))
            .WithPredicate("Less", (a, b) => a < b)
            .WithFunction("s", a => (a + 1) % 5);

        bool unbounded = m.IsModelOf(x.ForAll(y.Exists(less)));           // false: x = 4
        bool maximum = m.IsModelOf(y.Exists(x.ForAll(!less)));      // true: y = 4
        bool successor = m.IsModelOf(x.ForAll(
            !PredicateExpression.Equal(Term.Function("s", Term.Function("s", x)), x)));   // s(s(x)) != x: true

        // the counterexample is part of the worked solution
        var solution = Steps.Capture(() => m.IsModelOf(x.ForAll(y.Exists(less))));
        // the pairs (x, y) with x < y
        int pairs = m.SatisfyingAssignments(less).Count();                // 10
        #endregion

        Assert.False(unbounded);
        Assert.True(maximum);
        Assert.True(successor);
        Assert.Contains(solution.Steps, s => s.Description == "Counterexample x = 4");
        Assert.Equal(10, pairs);
    }

    [Fact]
    public void QuantifierRewriting()
    {
        #region QuantifierRewriting
        var x = Expression.Variable("x");
        var y = Expression.Variable("y");
        var p = PredicateExpression.CreatePredicate("P", x);
        var q = PredicateExpression.CreatePredicate("Q", x);
        var r = PredicateExpression.CreatePredicate("R", x, y);

        // not forall x (P(x) => Q(x))  ==  exists x (P(x) and not Q(x))
        var nnf = PredicateLogic.ToNegationNormalForm(!x.ForAll(p >> q));

        // (forall x P(x)) and (exists x Q(x))  ==  forall x exists x1 (P(x) and Q(x1))
        var prenex = PredicateLogic.ToPrenexNormalForm(x.ForAll(p) & x.Exists(q));

        // forall x exists y R(x, y)  ~>  forall x R(x, sk1(x))   (equisatisfiable)
        var skolem = PredicateLogic.Skolemize(x.ForAll(y.Exists(r)));

        // (forall y R(x, y))[x := y]: the bound y is renamed first
        var substituted = PredicateLogic.Substitute(y.ForAll(r), x, y);
        #endregion

        Assert.Equal(@"\exists x\, \left(P\left(x\right) \wedge \neg Q\left(x\right)\right)", BooleanNormalForms.ToLatex(nnf));
        Assert.Equal(@"\forall x\, \exists x1\, \left(P\left(x\right) \wedge Q\left(x1\right)\right)", BooleanNormalForms.ToLatex(prenex));
        Assert.Equal(@"\forall x\, R\left(x, sk1\left(x\right)\right)", BooleanNormalForms.ToLatex(skolem));
        Assert.Equal(@"\forall y1\, R\left(y, y1\right)", BooleanNormalForms.ToLatex(substituted));
    }

    [Fact]
    public void ResolutionProof()
    {
        #region ResolutionProof
        var x = Expression.Variable("x");
        var y = Expression.Variable("y");
        var socrates = Term.Constant("socrates");
        BooleanExpression Man(Expression t) => PredicateExpression.CreatePredicate("Man", t);
        BooleanExpression Mortal(Expression t) => PredicateExpression.CreatePredicate("Mortal", t);
        var r = PredicateExpression.CreatePredicate("R", x, y);

        // forall x (Man(x) => Mortal(x)), Man(socrates)  |=  Mortal(socrates)
        ResolutionResult syllogism = Resolution.Prove(Mortal(socrates), x.ForAll(Man(x) >> Mortal(x)), Man(socrates));
        // syllogism.Status == Proved; the refutation ends with the empty clause:
        //   1: not Man(x) or Mortal(x)   2: Man(socrates)   3: not Mortal(socrates)
        //   4 = resolve(1, 3): not Man(socrates)            5 = resolve(2, 4): empty clause

        // exists y forall x R(x, y) |= forall x exists y R(x, y), but not conversely
        bool forward = Resolution.Prove(x.ForAll(y.Exists(r)), y.Exists(x.ForAll(r))).IsProved;          // true
        ResolutionStatus converse = Resolution.Prove(y.Exists(x.ForAll(r)), x.ForAll(y.Exists(r))).Status; // NotProvable

        // most general unifier of f(x, g(y)) and f(g(a), x)
        var mgu = Resolution.Unify(Term.Function("f", x, Term.Function("g", y)),
                                   Term.Function("f", Term.Function("g", Term.Constant("a")), x));   // x := g(a), y := a
        #endregion

        Assert.Equal(ResolutionStatus.Proved, syllogism.Status);
        Assert.Equal(5, syllogism.Proof.Count);
        Assert.True(syllogism.Proof[^1].IsEmpty);
        Assert.True(forward);
        Assert.Equal(ResolutionStatus.NotProvable, converse);
        Assert.Equal(Term.Function("g", Term.Constant("a")), mgu!["x"]);
        Assert.Equal(Term.Constant("a"), mgu["y"]);
    }

    [Fact]
    public void Miniscoping()
    {
        #region Miniscoping
        var x = Expression.Variable("x");
        var y = Expression.Variable("y");
        BooleanExpression P(Expression t) => PredicateExpression.CreatePredicate("P", t);
        BooleanExpression Q(Expression t) => PredicateExpression.CreatePredicate("Q", t);

        // forall x forall y (P(x) or Q(y))  ==  (forall x P(x)) or (forall y Q(y))
        var mini = PredicateLogic.Miniscope(x.ForAll(y.ForAll(P(x) | Q(y))));

        // forall x exists y (P(x) and Q(y)): y does not depend on x, so it becomes a Skolem constant
        var f = x.ForAll(y.Exists(P(x) & Q(y)));
        var skolem = PredicateLogic.Skolemize(f);                        // forall x (P(x) and Q(sk1))
        var classical = PredicateLogic.Skolemize(f, miniscope: false);   // forall x (P(x) and Q(sk1(x)))
        #endregion

        Assert.Equal(x.ForAll(P(x)) | y.ForAll(Q(y)), mini);
        Assert.Equal(x.ForAll(P(x) & Q(Term.Constant("sk1"))), skolem);
        Assert.Equal(x.ForAll(P(x) & Q(Term.Function("sk1", x))), classical);
    }

    [Fact]
    public void EquationalProof()
    {
        #region EquationalProof
        var x = Expression.Variable("x");
        var y = Expression.Variable("y");
        var z = Expression.Variable("z");
        var (a, b, e) = (Term.Constant("a"), Term.Constant("b"), Term.Constant("e"));
        Expression Mul(Expression s, Expression t) => Term.Function("m", s, t);
        BooleanExpression Eq(Expression s, Expression t) => PredicateExpression.Equal(s, t);

        // a group in which every element is its own inverse is commutative
        ResolutionResult abelian = Resolution.Prove(Eq(Mul(a, b), Mul(b, a)),
            x.ForAll(Eq(Mul(e, x), x)),                                            // e * x = x
            x.ForAll(y.ForAll(z.ForAll(Eq(Mul(Mul(x, y), z), Mul(x, Mul(y, z)))))),  // associativity
            x.ForAll(Eq(Mul(x, x), e)));                                           // x * x = e
        // abelian.Status == Proved, by paramodulation and demodulation (rewriting with x * (x * y) = y, ...)
        #endregion

        Assert.Equal(ResolutionStatus.Proved, abelian.Status);
        Assert.True(abelian.Proof[^1].IsEmpty);
        Assert.Contains(abelian.Proof, c => c.Rule == ClauseRule.Paramodulation);
    }

    [Fact]
    public void SymbolsAsObjects()
    {
        #region SymbolsAsObjects
        var x = Var.New();
        var y = Var.New();
        var Less = Predicate.New(2);
        var s = FunctionSymbol.New();
        var zero = ConstantSymbol.New();

        var m = new Interpretation<int>(Enumerable.Range(0, 5))
            .With(Less, (a, b) => a < b)
            .With(s, a => (a + 1) % 5)
            .With(zero, 0);

        bool least = m.IsModelOf(x.ForAll(!Less[x, zero]));                  // true: nothing is below 0
        bool unbounded = m.IsModelOf(x.ForAll(y.Exists(Less[x, y])));        // false: x = 4
        bool step = m.Evaluate(Less[x, s[x]], (x, 4));                      // false: 4 < 0

        // socrates is a man, all men are mortal
        var Man = Predicate.New();
        var Mortal = Predicate.New();
        var socrates = ConstantSymbol.New();
        ResolutionResult proof = Resolution.Prove(Mortal[socrates],
            x.ForAll(Man[x].Implies(Mortal[x])), Man[socrates]);             // Proved
        #endregion

        Assert.True(least);
        Assert.False(unbounded);
        Assert.False(step);
        Assert.Equal("Less", Less.Name);
        Assert.Equal(ResolutionStatus.Proved, proof.Status);
    }
}
