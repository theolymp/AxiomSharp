using AxiomSharp.Core.Expressions;
using Xunit;
using Expression = AxiomSharp.Core.Expressions.Expression;

namespace AxiomSharp.Logic.Tests;

/// <summary>Clause form, unification and resolution proofs of first-order consequences.</summary>
public class ResolutionTests
{
    private static readonly Expression X = Expression.Variable("x");
    private static readonly Expression Y = Expression.Variable("y");
    private static readonly Expression Z = Expression.Variable("z");
    private static readonly Expression A = Term.Constant("a");
    private static readonly Expression B = Term.Constant("b");
    private static readonly Expression C = Term.Constant("c");

    private static PredicateExpression P(Expression t) => PredicateExpression.CreatePredicate("P", t);
    private static PredicateExpression Q(Expression t) => PredicateExpression.CreatePredicate("Q", t);
    private static PredicateExpression R(Expression a, Expression b) => PredicateExpression.CreatePredicate("R", a, b);
    private static Expression F(params Expression[] args) => Term.Function("f", args);
    private static Expression G(params Expression[] args) => Term.Function("g", args);

    // ------------------------------------------------------------------ unification

    [Fact]
    public void MostGeneralUnifier()
    {
        // f(x, g(y)) = f(g(z), x): x := g(z), then g(z) = g(y) gives z := y (or y := z); applying the unifier to both terms
        // must give the same term f(g(t), g(t)).
        var s = F(X, G(Y));
        var t = F(G(Z), X);
        var sigma = Resolution.Unify(s, t);
        Assert.NotNull(sigma);
        Assert.Equal(Resolution.Apply(s, sigma!), Resolution.Apply(t, sigma!));
        Assert.Equal(2, sigma!.Count);           // most general: two bindings, nothing more

        // occurs check: x = f(x) has no solution; different symbols never unify
        Assert.Null(Resolution.Unify(X, F(X)));
        Assert.Null(Resolution.Unify(F(A), G(A)));
        Assert.Null(Resolution.Unify(A, B));
        // the unifier is idempotent: x := f(y), y := a gives x := f(a)
        var chain = Resolution.Unify(F(X, Y), F(F(Y), A))!;
        Assert.Equal(F(A), chain["x"]);
        Assert.Equal(A, chain["y"]);
    }

    [Fact]
    public void UninterpretedArithmeticTerms()
    {
        // x + 1 unifies with a + 1 (same node type, children unify); 1 + 1 is not the term 2
        var sigma = Resolution.Unify(X + 1, A + 1);
        Assert.NotNull(sigma);
        Assert.Equal(A, sigma!["x"]);
        Assert.Null(Resolution.Unify(Expression.Constant(1) + 1, Expression.Constant(2)));
        Assert.Null(Resolution.Unify(X + 1, X * 1));
    }

    // ------------------------------------------------------------------ clause form

    [Fact]
    public void ClauseFormOfASentence()
    {
        // forall x (P(x) -> exists y R(x, y)): Skolem form forall x (not P(x) or R(x, sk1(x))), one clause
        var clauses = Resolution.ToClauses(X.ForAll(P(X).Implies(Y.Exists(R(X, Y)))));
        var clause = Assert.Single(clauses);
        Assert.Equal(2, clause.Literals.Length);
        Assert.Contains(clause.Literals, l => !l.Positive && l.Predicate == "P");
        var r = Assert.Single(clause.Literals, l => l.Positive);
        Assert.Equal(Term.Function("sk1", X), r.Arguments[1]);

        // (P(a) or Q(a)) and not P(a) and (P(a) or not P(a)): the tautology is dropped
        var cnf = Resolution.ToClauses((P(A) | Q(A)) & !P(A) & (P(A) | !P(A)));
        Assert.Equal(2, cnf.Count);
    }

    // ------------------------------------------------------------------ proofs

    [Fact]
    public void Syllogism()
    {
        var socrates = Term.Constant("socrates");
        var man = (Expression t) => PredicateExpression.CreatePredicate("Man", t);
        var mortal = (Expression t) => PredicateExpression.CreatePredicate("Mortal", t);
        var result = Resolution.Prove(mortal(socrates), X.ForAll(man(X).Implies(mortal(X))), man(socrates));
        Assert.Equal(ResolutionStatus.Proved, result.Status);
        Assert.True(result.Proof[^1].IsEmpty);
        // refutation: not Mortal(s) with not Man(x) or Mortal(x) gives not Man(s), with Man(s) the empty clause
        Assert.Equal(5, result.Proof.Count);
    }

    [Fact]
    public void QuantifierExchange()
    {
        // exists y forall x R(x, y) entails forall x exists y R(x, y) ...
        Assert.True(Resolution.Prove(X.ForAll(Y.Exists(R(X, Y))), Y.Exists(X.ForAll(R(X, Y)))).IsProved);
        // ... but not conversely: the clauses R(x, sk1(x)) and not R(sk2(y), y) do not unify (occurs check), the search saturates.
        var converse = Resolution.Prove(Y.Exists(X.ForAll(R(X, Y))), X.ForAll(Y.Exists(R(X, Y))));
        Assert.Equal(ResolutionStatus.NotProvable, converse.Status);
        // independent check: a countermodel with R = "different" on {0, 1}
        var m = new Interpretation<int>([0, 1]).WithPredicate("R", (a, b) => a != b);
        Assert.True(m.IsModelOf(X.ForAll(Y.Exists(R(X, Y)))));
        Assert.False(m.IsModelOf(Y.Exists(X.ForAll(R(X, Y)))));
    }

    [Fact]
    public void ValidSentences()
    {
        // drinker paradox: exists x (D(x) -> forall y D(y)) is valid (needs factoring-free but two-step resolution)
        var d = (Expression t) => PredicateExpression.CreatePredicate("D", t);
        Assert.True(Resolution.IsValid(X.Exists(d(X).Implies(Y.ForAll(d(Y))))).IsProved);
        // forall x (P(x) and Q(x)) <-> (forall x P(x) and forall x Q(x))
        Assert.True(Resolution.IsValid(X.ForAll(P(X) & Q(X)).Iff(X.ForAll(P(X)) & X.ForAll(Q(X)))).IsProved);
        // exists x (P(x) or Q(x)) <-> (exists x P(x) or exists x Q(x))
        Assert.True(Resolution.IsValid(X.Exists(P(X) | Q(X)).Iff(X.Exists(P(X)) | X.Exists(Q(X)))).IsProved);
        // not valid: (exists x P(x) and exists x Q(x)) -> exists x (P(x) and Q(x)); countermodel P = {0}, Q = {1}
        Assert.Equal(ResolutionStatus.NotProvable,
            Resolution.IsValid((X.Exists(P(X)) & X.Exists(Q(X))).Implies(X.Exists(P(X) & Q(X)))).Status);
    }

    [Fact]
    public void FactoringIsNeeded()
    {
        // {P(x) or P(y)}, {not P(u) or not P(v)} is unsatisfiable, but binary resolution alone only produces
        // two-literal clauses; factoring P(x) or P(y) to P(x) gives the refutation.
        var result = Resolution.Refute([X.ForAll(Y.ForAll(P(X) | P(Y))), X.ForAll(Y.ForAll(!P(X) | !P(Y)))]);
        Assert.True(result.IsProved);
        Assert.Contains(result.Proof, c => c.Rule == ClauseRule.Factoring);
    }

    [Fact]
    public void PropositionalChain()
    {
        var p = BooleanExpression.Variable("p");
        var q = BooleanExpression.Variable("q");
        var r = BooleanExpression.Variable("r");
        Assert.True(Resolution.Prove(p.Implies(r), p.Implies(q), q.Implies(r)).IsProved);
        Assert.Equal(ResolutionStatus.NotProvable, Resolution.Prove(r.Implies(p), p.Implies(q), q.Implies(r)).Status);
    }

    [Fact]
    public void FreeVariablesAreUniversal()
    {
        // premise P(x) (free x, read as forall x P(x)) entails P(f(a))
        Assert.True(Resolution.Prove(P(F(A)), P(X)).IsProved);
    }

    [Fact]
    public void Equality()
    {
        // a = b and P(a) entail P(b); a = b and b = c entail c = a (equality axioms are added)
        Assert.True(Resolution.Prove(P(B), PredicateExpression.Equal(A, B), P(A)).IsProved);
        Assert.True(Resolution.Prove(PredicateExpression.Equal(C, A), PredicateExpression.Equal(A, B), PredicateExpression.Equal(B, C)).IsProved);
        // a = b entails f(a) = f(b) (substitutivity of f)
        Assert.True(Resolution.Prove(PredicateExpression.Equal(F(A), F(B)), PredicateExpression.Equal(A, B), P(F(C))).IsProved);
        // without the premise it does not follow (a and b may be different elements). With built-in equality the clause set
        // {P(a), a != b} saturates at once; the equality axioms make it infinite (transitivity chains), so that search only
        // ends at the limit.
        Assert.Equal(ResolutionStatus.NotProvable, Resolution.Prove(PredicateExpression.Equal(A, B), [P(A)], 2000).Status);
        Assert.Equal(ResolutionStatus.Unknown,
            Resolution.Prove(PredicateExpression.Equal(A, B), [P(A)], 300, EqualityHandling.Axioms).Status);
        // independent countermodel: a = 0, b = 1, P = {0}
        var m = new Interpretation<int>([0, 1]).WithConstant("a", 0).WithConstant("b", 1).WithPredicate("P", d => d == 0);
        Assert.True(m.IsModelOf(P(A)));
        Assert.False(m.IsModelOf(PredicateExpression.Equal(A, B)));
    }

    private static BooleanExpression Eq(Expression s, Expression t) => PredicateExpression.Equal(s, t);

    private static Expression Op(Expression s, Expression t) => Term.Function("m", s, t);

    [Fact]
    public void BooleanGroupIsCommutative()
    {
        // In a group with x * x = e for all x, every two elements commute:
        // x * (x * y) = (x * x) * y = e * y = y, hence x * e = x * (x * x) = x, and with ab = (ab)^-1 = b^-1 a^-1 = ba.
        var e = Term.Constant("e");
        var group = new BooleanExpression[]
        {
            X.ForAll(Eq(Op(e, X), X)),                                               // left identity
            X.ForAll(Y.ForAll(Z.ForAll(Eq(Op(Op(X, Y), Z), Op(X, Op(Y, Z)))))),      // associativity
            X.ForAll(Eq(Op(X, X), e)),                                               // every element is its own inverse
        };
        var result = Resolution.Prove(Eq(Op(A, B), Op(B, A)), group, 20000);
        Assert.Equal(ResolutionStatus.Proved, result.Status);
        Assert.Contains(result.Proof, c => c.Rule is ClauseRule.Paramodulation or ClauseRule.Demodulation);
        Assert.True(result.Proof[^1].IsEmpty);
        Assert.True(result.ClausesGenerated < 1000);
        // the equality axioms do not find this proof within the same limit
        Assert.Equal(ResolutionStatus.Unknown, Resolution.Prove(Eq(Op(A, B), Op(B, A)), group, 20000, EqualityHandling.Axioms).Status);

        // soundness: without x * x = e it does not follow; the symmetric group S3 (permutations of {0, 1, 2}) is a group
        // in which two transpositions do not commute. e * x -> x and the associativity rule form a convergent system in
        // which a * b and b * a are different normal forms, so the search saturates.
        Assert.Equal(ResolutionStatus.NotProvable, Resolution.Prove(Eq(Op(A, B), Op(B, A)), group[..2], 3000).Status);
        var perms = new[] { new[] { 0, 1, 2 }, [1, 0, 2], [0, 2, 1], [2, 1, 0], [1, 2, 0], [2, 0, 1] };
        int Compose(int p, int q) => Array.FindIndex(perms, r => r.SequenceEqual(perms[q].Select(i => perms[p][i])));
        var s3 = new Interpretation<int>(Enumerable.Range(0, 6)).WithFunction("m", Compose)
            .WithConstant("e", 0).WithConstant("a", 1).WithConstant("b", 2);
        Assert.True(s3.IsModelOf(group[0]) && s3.IsModelOf(group[1]));
        Assert.False(s3.IsModelOf(Eq(Op(A, B), Op(B, A))));
    }

    [Fact]
    public void GroupTheoryFromLeftAxioms()
    {
        // From e * x = x, (x * y) * z = x * (y * z) and i(x) * x = e alone follow the right-hand laws and the
        // inverse rules (the classical first theorems of group theory; e.g. x * i(x) = i(i(x)) * i(x) * x * i(x) = e).
        var e = Term.Constant("e");
        Expression I(Expression t) => Term.Function("i", t);
        var group = new BooleanExpression[]
        {
            X.ForAll(Eq(Op(e, X), X)),
            X.ForAll(Y.ForAll(Z.ForAll(Eq(Op(Op(X, Y), Z), Op(X, Op(Y, Z)))))),
            X.ForAll(Eq(Op(I(X), X), e)),
        };
        Assert.True(Resolution.Prove(Eq(Op(A, I(A)), e), group, 5000).IsProved);           // right inverse
        Assert.True(Resolution.Prove(Eq(Op(A, e), A), group, 5000).IsProved);              // right identity
        Assert.True(Resolution.Prove(Eq(I(I(A)), A), group, 5000).IsProved);               // i(i(a)) = a
        Assert.True(Resolution.Prove(Eq(I(Op(A, B)), Op(I(B), I(A))), group, 5000).IsProved); // (ab)^-1 = b^-1 a^-1
        // and not i(a * b) = i(a) * i(b), which fails in S3 (see above); the prover must not claim it
        Assert.NotEqual(ResolutionStatus.Proved, Resolution.Prove(Eq(I(Op(A, B)), Op(I(A), I(B))), group, 3000).Status);
    }

    [Fact]
    public void EquationalChains()
    {
        // f^3(a) = a and f^5(a) = a give f(a) = a: f^5(a) = f^2(f^3(a)) = f^2(a), so f^2(a) = a and f(a) = f(f^2(a)) = f^3(a) = a
        Expression Iterate(int n, Expression t) { for (int i = 0; i < n; i++) { t = F(t); } return t; }
        var cyclic = Resolution.Prove(Eq(F(A), A), Eq(Iterate(3, A), A), Eq(Iterate(5, A), A));
        Assert.True(cyclic.IsProved);
        // f^2(a) = a alone does not give f(a) = a: f = swap on {0, 1}, a = 0
        Assert.Equal(ResolutionStatus.NotProvable, Resolution.Prove(Eq(F(A), A), [Eq(Iterate(2, A), A)], 3000).Status);
        var swap = new Interpretation<int>([0, 1]).WithFunction("f", d => 1 - d).WithConstant("a", 0);
        Assert.True(swap.IsModelOf(Eq(Iterate(2, A), A)));
        Assert.False(swap.IsModelOf(Eq(F(A), A)));

        // a = b, b = c, g(x, x) = x for all x  entail  g(a, c) = b and P(g(c, a)) from P(b)
        var idempotent = X.ForAll(Eq(G(X, X), X));
        Assert.True(Resolution.Prove(Eq(G(A, C), B), Eq(A, B), Eq(B, C), idempotent).IsProved);
        Assert.True(Resolution.Prove(P(G(C, A)), Eq(A, B), Eq(B, C), idempotent, P(B)).IsProved);
        // but not P(g(c, a)) without b = c: a = b = 0, c = 1, g = max, P = {0}
        Assert.Equal(ResolutionStatus.NotProvable, Resolution.Prove(P(G(C, A)), [Eq(A, B), idempotent, P(B)], 3000).Status);
        var counter = new Interpretation<int>([0, 1]).WithConstant("a", 0).WithConstant("b", 0).WithConstant("c", 1)
            .WithFunction("g", Math.Max).WithPredicate("P", d => d == 0);
        Assert.True(counter.IsModelOf(Eq(A, B)) && counter.IsModelOf(idempotent) && counter.IsModelOf(P(B)));
        Assert.False(counter.IsModelOf(P(G(C, A))));
    }

    [Fact]
    public void ParamodulationNeedsFewerClausesThanTheAxioms()
    {
        // f(a) = b, f(b) = a  entail  f(f(f(a))) = b
        var goal = Eq(F(F(F(A))), B);
        var built = Resolution.Prove(goal, [Eq(F(A), B), Eq(F(B), A)], 20000);
        var axioms = Resolution.Prove(goal, [Eq(F(A), B), Eq(F(B), A)], 20000, EqualityHandling.Axioms);
        Assert.True(built.IsProved);
        Assert.True(axioms.IsProved);
        Assert.True(built.ClausesGenerated < axioms.ClausesGenerated);
        // the proof steps name the equality rules
        using var recording = Steps.Record();
        Resolution.Prove(goal, Eq(F(A), B), Eq(F(B), A));
        Assert.Contains("demodulation", recording.Steps.ToString());
    }

    [Fact]
    public void InfiniteSearchHitsTheLimit()
    {
        // P(a), forall x (P(x) -> P(f(x))) does not entail Q(a), but resolution produces P(f(a)), P(f(f(a))), ... forever
        var result = Resolution.Prove(Q(A), [P(A), X.ForAll(P(X).Implies(P(F(X))))], maxClauses: 200);
        Assert.Equal(ResolutionStatus.Unknown, result.Status);
        Assert.True(result.ClausesGenerated > 200);
    }

    [Fact]
    public void ProofIsReportedAsSteps()
    {
        using var recording = Steps.Record();
        var result = Resolution.Prove(Q(A), X.ForAll(P(X).Implies(Q(X))), P(A));
        Assert.True(result.IsProved);
        var text = recording.Steps.ToString();
        Assert.Contains("empty clause", text);
        Assert.Contains(@"\square", text);
    }
}
