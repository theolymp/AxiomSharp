using AxiomSharp.Core.Expressions;
using AxiomSharp.Logic;

namespace AxiomSharp.Docs.Tests;

/// <summary>Samples for docs/modules/logic.md.</summary>
public class LogicExamples
{
    [Fact]
    public void Satisfiability()
    {
        #region Satisfiability
        // x1 -> x2, x2 -> x3, ..., x59 -> x60: a truth table would have 2^60 rows
        var x = Enumerable.Range(1, 60).Select(i => BooleanExpression.Variable($"x{i}")).ToArray();
        var chain = x.Zip(x.Skip(1), (p, q) => p >> q).Aggregate((p, q) => p & q);

        bool follows = BooleanAlgebra.IsTautology(chain >> (x[0] >> x[59]));    // true
        var model = SatSolver.FindModel(chain & x[0])!;                         // all 60 variables are true
        var none = SatSolver.FindModel(chain & x[0] & !x[59]);                  // null: no model
        #endregion

        Assert.True(follows);
        Assert.Equal(60, model.Count);
        Assert.All(model, p => Assert.True(p.Value));
        Assert.Null(none);
    }

    [Fact]
    public void Clauses()
    {
        #region Clauses
        // color a triangle 1-2-3 with k colors so that neighbors differ
        static SatSolver Triangle(int colors)
        {
            var sat = new SatSolver();
            int Has(int node, int color) => (node - 1) * colors + color;        // the variable "node has this color"
            for (int node = 1; node <= 3; node++)
            {
                sat.AddExactlyOne([.. Enumerable.Range(1, colors).Select(c => Has(node, c))]);
            }

            for (int c = 1; c <= colors; c++)
            {
                sat.AddAtMostOne(Has(1, c), Has(2, c), Has(3, c));
            }

            return sat;
        }

        bool two = Triangle(2).Solve();      // false
        bool three = Triangle(3).Solve();    // true, then sat[v] is the value of the variable v
        bool fixedColor = Triangle(3).Solve(1, 4);   // false: nodes 1 and 2 both with color 1
        #endregion

        Assert.False(two);
        Assert.True(three);
        Assert.False(fixedColor);
    }

    [Fact]
    public void Syntax()
    {
        #region Syntax
        var (a, b, c) = BooleanExpression.Variables("a", "b", "c");

        var f = ~a & b | -c;                                // ~, - and ! all negate
        BooleanExpression words = "not a and b or not c";
        BooleanExpression engineering = "a'b + c'";         // letters next to each other are a product
        BooleanExpression mixed = "¬a && b ∨ !c";

        var symbols = f.ToString(BooleanStyle.Symbols);     // ¬a ∧ b ∨ ¬c
        var code = f.ToString(BooleanStyle.CSharp);         // !a & b | !c
        var circuit = f.ToString(BooleanStyle.Engineering); // a'b + c'
        BooleanExpression back = f.ToString()!;             // ((NOT(a) AND b) OR NOT(c)) is read too
        #endregion

        Assert.All([words, engineering, mixed, back], g => Assert.Equal(f, g));
        Assert.Equal("¬a ∧ b ∨ ¬c", symbols);
        Assert.Equal("!a & b | !c", code);
        Assert.Equal("a'b + c'", circuit);
    }

    [Fact]
    public void OperatorsAndParsing()
    {
        #region OperatorsAndParsing
        BooleanExpression p = "p", q = "q", r = "r";   // a string is parsed: "p" is the variable p

        BooleanExpression f = !(p & q) | (r ^ q);          // not (p and q) or (r xor q)
        BooleanExpression g = (p >> q) | !(!q >> !p);      // >> is implication
        BooleanExpression parsed = "!(p & q) | (r ^ q)";   // the same formula as text
        BooleanExpression arrows = "(p -> q) <-> (!q -> !p)";  // -> and <->; also ¬ ∧ ∨ → ↔ ⊕ ⊤ ⊥ are read

        // Plain bool values are lifted to the constants true / false
        BooleanExpression withConstant = p & true;
        // && and || build the same trees as & and | (formulas do not short-circuit)
        bool sameTree = (p && q) == (p & q);

        // The explicit form (named methods) builds the same tree:
        BooleanExpression explicitForm = p.And(q).Not().Or(r.Xor(q));
        #endregion

        Assert.Equal(explicitForm, f);
        Assert.Equal(f, parsed);
        Assert.True(sameTree);
        Assert.Equal(p & BooleanExpression.True, withConstant);
        Assert.True(BooleanAlgebra.IsTautology(arrows));
        Assert.True(PropositionalLogic.AreEquivalent(p >> q, !q >> !p));
        Assert.NotNull(g);
    }

    [Fact]
    public void TruthTable()
    {
        #region TruthTable
        BooleanExpression p = "p", q = "q";

        // p => q; variables are sorted by name, the first variable is the most significant bit
        TruthTable table = BooleanAlgebra.GenerateTruthTable(p >> q);

        bool[] results = table.Rows.Select(row => row.Result).ToArray();
        // rows (p, q): 00, 01, 10, 11  ->  1, 1, 0, 1
        #endregion

        Assert.Equal(new[] { "p", "q" }, table.Variables);
        Assert.Equal(new[] { true, true, false, true }, results);
    }

    [Fact]
    public void LawsAndEquivalence()
    {
        #region LawsAndEquivalence
        BooleanExpression p = "p", q = "q";

        // De Morgan: not (p and q)  <=>  (not p) or (not q)
        bool deMorgan = PropositionalLogic.AreEquivalent(!(p & q), !p | !q);

        // Excluded middle is a tautology, the law of contradiction is a contradiction
        bool excludedMiddle = BooleanAlgebra.IsTautology(p | !p);
        bool contradiction = BooleanAlgebra.IsContradiction(p & !p);

        // Implication is not symmetric: p => q and q => p are not equivalent
        bool converse = PropositionalLogic.AreEquivalent(p >> q, q >> p); // false
        #endregion

        Assert.True(deMorgan);
        Assert.True(excludedMiddle);
        Assert.True(contradiction);
        Assert.False(converse);
    }

    [Fact]
    public void NormalForms()
    {
        #region NormalForms
        BooleanExpression p = "p", q = "q";
        BooleanExpression xor = p ^ q;

        // Canonical normal forms are read off the truth table (min-terms / max-terms)
        BooleanExpression dnf = BooleanAlgebra.ToDNF(xor); // (not p and q) or (p and not q)
        BooleanExpression cnf = BooleanAlgebra.ToCNF(xor); // (p or q) and (not p or not q)

        string dnfText = dnf.ToString();
        string cnfText = cnf.ToString();
        #endregion

        Assert.Equal("((NOT(p) AND q) OR (p AND NOT(q)))", dnfText);
        Assert.Equal("((p OR q) AND (NOT(p) OR NOT(q)))", cnfText);
        Assert.True(PropositionalLogic.AreEquivalent(xor, dnf));
        Assert.True(PropositionalLogic.AreEquivalent(xor, cnf));
    }

    [Fact]
    public void SimplifyAndLaws()
    {
        #region SimplifyAndLaws
        BooleanExpression p = "p", q = "q";

        // Identity (p and TRUE = p), complement (p and not p = FALSE), identity again (p or FALSE = p)
        BooleanExpression simplified = ((p & true) | (p & !p)).Simplify(); // p

        // De Morgan applied as a rewrite: not (p and q)  ->  (not p) or (not q)
        BooleanExpression rewritten = BooleanAlgebra.ApplyAlgebraicLaws(!(p & q));

        // ToNormalForm eliminates => and pushes negations inwards
        BooleanExpression noImplication = (p >> q).ToNormalForm(); // not p or q
        #endregion

        Assert.Equal(p, simplified);
        Assert.Equal(!p | !q, rewritten);
        Assert.Equal(!p | q, noImplication);
    }

    [Fact]
    public void FunctionalCompleteness()
    {
        #region FunctionalCompleteness
        BooleanExpression p = "p", q = "q";

        // The Sheffer stroke (NAND) alone generates NOT, AND and OR
        bool not = PropositionalLogic.AreEquivalent(p.Nand(p), !p);
        bool and = PropositionalLogic.AreEquivalent(p.Nand(q).Nand(p.Nand(q)), p & q);
        bool or = PropositionalLogic.AreEquivalent(p.Nand(p).Nand(q.Nand(q)), p | q);

        // The operators build the same trees as the named methods
        BooleanExpression viaOperators = (p & q) | !q;
        BooleanExpression viaMethods = p.And(q).Or(q.Not());
        #endregion

        Assert.True(not);
        Assert.True(and);
        Assert.True(or);
        Assert.Equal(viaMethods, viaOperators);
    }

    [Fact]
    public void SatisfyingAssignments()
    {
        #region SatisfyingAssignments
        BooleanExpression p = "p", q = "q";

        // p <=> q is true exactly when both variables agree; "p <-> q" is the same formula as p.Iff(q)
        BooleanExpression agree = "p <-> q";
        var models = PropositionalLogic.FindSatisfyingAssignments(agree).ToList();
        #endregion

        Assert.Equal(2, models.Count);
        Assert.All(models, m => Assert.Equal(m["p"], m["q"]));
    }

    [Fact]
    public void Quantifiers()
    {
        #region Quantifiers
        var x = Expression.Variable("x");
        var y = Expression.Variable("y");

        // Symbolic formulas: forall x P(x)  and  exists x R(x, y)
        PredicateExpression allP = x.ForAll(PredicateExpression.CreatePredicate("P", x));
        PredicateExpression someR = x.Exists(PredicateExpression.CreatePredicate("R", x, y));

        string text = allP.ToString();                          // "∀x P(x)"
        var freeVariables = someR.GetVariables();               // { "y" }: x is bound

        // Evaluation needs an interpretation: a finite domain with named predicates
        var domain = new FiniteDomain<int>([2, 4, 6]);
        domain.AddPredicate("Even", (int n) => n % 2 == 0);
        domain.AddPredicate("Big", (int n) => n > 5);

        bool allEven = QuantifierEvaluator.EvaluateForAll(domain, "Even");  // true
        bool someBig = QuantifierEvaluator.EvaluateExists(domain, "Big");   // true (6)
        bool allBig = QuantifierEvaluator.EvaluateForAll(domain, "Big");    // false
        #endregion

        Assert.Equal("∀x P(x)", text);
        Assert.Equal(new[] { "y" }, freeVariables.ToArray());
        Assert.True(allEven);
        Assert.True(someBig);
        Assert.False(allBig);
        Assert.Throws<InvalidOperationException>(() => allP.Evaluate(new Dictionary<string, bool>()));
    }

    [Fact]
    public void TruthTableSteps()
    {
        #region TruthTableSteps
        BooleanExpression p = "p", q = "q", r = "r";

        Solution<TruthTable> run = Steps.Capture(() => BooleanAlgebra.GenerateTruthTable(p & q | !r));
        // 8 steps; the last one reads: p ∧ q = 1; ¬r = 0; p ∧ q ∨ ¬r = 1  (row 7: p = q = r = 1)
        string lastRow = run.Steps[7].Formula!;
        #endregion

        Assert.Equal(8, run.Steps.Count);
        Assert.Contains(@"p \wedge q = 1", lastRow);
        Assert.Contains(@"\neg r = 0", lastRow);
        Assert.EndsWith("= 1", lastRow);
    }

    [Fact]
    public void RewritingNormalForms()
    {
        #region RewritingNormalForms
        BooleanExpression p = "p", q = "q", r = "r";

        // p => (q and r): DNF  not p or (q and r),   CNF  (not p or q) and (not p or r)
        Solution<BooleanExpression> dnf = Steps.Capture(() => BooleanNormalForms.ToDNF(p >> (q & r)));
        BooleanExpression cnf = BooleanNormalForms.ToCNF(p >> (q & r));
        // dnf.Steps: "Eliminate the implication", then the distribution step with its LaTeX result

        // Absorption: p or (p and q) = p;  tautological clauses disappear: (p or not p) and q = q
        BooleanExpression absorbed = (p | (p & q)).Simplify();
        BooleanExpression noTautology = BooleanNormalForms.ToCNF((p | !p) & q);
        #endregion

        Assert.Equal(!p | (q & r), dnf.Value);
        Assert.Contains(dnf.Steps, st => st.Description == "Eliminate the implication");
        Assert.Equal((!p | q) & (!p | r), cnf);
        Assert.Equal(p, absorbed);
        Assert.Equal(q, noTautology);
    }

    [Fact]
    public void QuineMcCluskey()
    {
        #region QuineMcCluskey
        // f(x, y, z) = sum m(0, 1, 2, 5, 6, 7): every prime implicant covers two minterms, none is essential
        MinimizationResult result = Logic.QuineMcCluskey.Minimize(["x", "y", "z"], [0, 1, 2, 5, 6, 7], []);
        int primes = result.PrimeImplicants.Count;   // 6: 00-, 0-0, -01, -10, 1-1, 11-
        int terms = result.Cover.Count;              // 3: Petrick's method picks a cheapest cover

        // Don't cares: the odd BCD digits 1, 3, 5, 7, 9 while the codes 10..15 never occur: f = d
        BooleanExpression f = Logic.QuineMcCluskey.Minimize(["a", "b", "c", "d"], [1, 3, 5, 7, 9], [10, 11, 12, 13, 14, 15]).Expression;

        // Minimal CNF of p xor q: (p or q) and (not p or not q)
        BooleanExpression p = "p", q = "q";
        BooleanExpression pos = Logic.QuineMcCluskey.MinimalCNF(p ^ q);
        #endregion

        Assert.Equal(6, primes);
        Assert.Equal(3, terms);
        Assert.Equal(BooleanExpression.Variable("d"), f);
        Assert.Equal((p | q) & (!p | !q), pos);
    }

    [Fact]
    public void VariableObjects()
    {
        #region VariableObjects
        var (a, b) = BooleanExpression.Variables("a", "b");

        bool holds = (a >> b).Evaluate(a.Is(true), b.Is(false));          // false
        var sum = Logic.QuineMcCluskey.Minimize([a, b], [2, 3], []);      // a: the first variable is the high bit
        var map = KarnaughMap.From([b, a], [2, 3]);                       // b
        #endregion

        Assert.False(holds);
        Assert.Equal(a, sum.Expression);
        Assert.Equal(b, map.MinimalDnf);
    }

    [Fact]
    public void KarnaughMaps()
    {
        #region KarnaughMaps
        // Short form: from row numbers (variables a, b, c, d); the unused BCD codes 10..15 are don't cares
        KarnaughMap bcd = KarnaughMap.From(minterms: [1, 3, 5, 7, 9], dontCares: [10, 11, 12, 13, 14, 15]);
        BooleanExpression odd = bcd.MinimalDnf;            // d: one group of 8 cells

        // From a formula: p xor q needs two groups of two cells
        BooleanExpression p = "p", q = "q", r = "r";
        KarnaughMap xor = (p ^ q).ToKarnaughMap();         // explicit form: KarnaughMap.From(p ^ q)
        BooleanExpression dnf = xor.MinimalDnf;            // (not p and q) or (p and not q)
        BooleanExpression cnf = xor.MinimalCnf;            // (p or q) and (not p or not q), from the zeros

        // The groups of f = sum m(0, 2, 5, 7, 8, 10, 13, 15): the corner group wraps around the edges
        KarnaughMap wrap = KarnaughMap.From(minterms: [0, 2, 5, 7, 8, 10, 13, 15]);
        string patterns = string.Join(" ", wrap.Groups.Select(g => g.Pattern));   // "-0-0 -1-1"
        bool corners = wrap.Groups.Any(g => g.WrapsAround);                       // true

        // six groups of two in a ring: two different minimal forms with three terms each
        IReadOnlyList<BooleanExpression> both = KarnaughMap.From(minterms: [0, 1, 2, 5, 6, 7]).MinimalDnfs;

        string grid = wrap.ToString();      // text grid in Gray code order, then f = ...
        string latex = wrap.ToLatex();      // LaTeX array with group letters and a legend
        string svg = wrap.ToSvg();          // picture with coloured group outlines
        string typst = wrap.ToTypst();      // Typst table with group letters, coloured outlines and a legend
        string tikz = wrap.ToTikz();        // the same picture as a tikzpicture for LaTeX documents

        // Worked solution: fill the cells, find the groups, read off the terms
        Solution<KarnaughMap> run = Steps.Capture(() => ((p & q) | (!p & r)).ToKarnaughMap());
        #endregion

        Assert.Equal(2, both.Count);
        Assert.StartsWith("<svg", svg);
        Assert.StartsWith("#block(", typst);
        Assert.StartsWith(@"\begin{tikzpicture}", tikz);
        Assert.Equal(BooleanExpression.Variable("d"), odd);
        Assert.Single(bcd.Groups);
        Assert.Equal(8, bcd.Groups[0].Size);
        Assert.True(PropositionalLogic.AreEquivalent(p ^ q, dnf));
        Assert.Equal((p | q) & (!p | !q), cnf);
        Assert.Equal("-0-0 -1-1", patterns);
        Assert.True(corners);
        Assert.StartsWith("ab\\cd", grid);
        Assert.Contains(@"\begin{array}", latex);
        Assert.Contains(run.Steps, st => st.Description == "Fill the cells");
        Assert.True(PropositionalLogic.AreEquivalent((p & q) | (!p & r), run.Value.MinimalDnf));
    }
}
