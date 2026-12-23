using AxiomSharp.Core.Expressions;
using Xunit;

namespace AxiomSharp.Logic.Tests;

public class NormalFormTests
{
    private static readonly BooleanExpression P = BooleanExpression.Variable("p");
    private static readonly BooleanExpression Q = BooleanExpression.Variable("q");
    private static readonly BooleanExpression R = BooleanExpression.Variable("r");

    private static BooleanExpression RandomExpression(Random rng, int depth, string[] names)
    {
        if (depth == 0 || rng.Next(5) == 0)
        {
            return rng.Next(12) == 0 ? BooleanExpression.Constant(rng.Next(2) == 0) : BooleanExpression.Variable(names[rng.Next(names.Length)]);
        }

        var a = RandomExpression(rng, depth - 1, names);
        var b = RandomExpression(rng, depth - 1, names);
        return rng.Next(6) switch
        {
            0 => a.Not(),
            1 => a.And(b),
            2 => a.Or(b),
            3 => a.Xor(b),
            4 => a.Implies(b),
            _ => a.Iff(b),
        };
    }

    private static bool IsLiteral(BooleanExpression e) => e is BooleanVariable or BooleanConstant || e is NotExpression { Operand: BooleanVariable };

    private static List<BooleanExpression> Operands<T>(BooleanExpression e, Func<BooleanExpression, (BooleanExpression, BooleanExpression)?> split)
    {
        var result = new List<BooleanExpression>();
        void Visit(BooleanExpression x)
        {
            if (x is T && split(x) is { } pair) { Visit(pair.Item1); Visit(pair.Item2); }
            else
            {
                result.Add(x);
            }
        }
        Visit(e);
        return result;
    }

    private static List<BooleanExpression> Disjuncts(BooleanExpression e) =>
        Operands<OrExpression>(e, x => x is OrExpression o ? (o.Left, o.Right) : null);

    private static List<BooleanExpression> Conjuncts(BooleanExpression e) =>
        Operands<AndExpression>(e, x => x is AndExpression a ? (a.Left, a.Right) : null);

    [Fact]
    public void Simplify_Absorption()
    {
        Assert.Equal(P, P.Or(P.And(Q)).Simplify());
        Assert.Equal(P, P.And(P.Or(Q)).Simplify());
        Assert.Equal(P.Or(Q), P.Or(P.Not().And(Q)).Simplify());   // p or (not p and q) = p or q
        Assert.Equal(P.And(Q), P.And(P.Not().Or(Q)).Simplify());  // p and (not p or q) = p and q
        Assert.Equal(BooleanExpression.True, P.Or(Q).Or(P.Not()).Simplify());
        Assert.Equal(BooleanExpression.False, P.And(Q).And(Q.Not()).Simplify());
        Assert.Equal(P, P.Not().Not().Simplify());
    }

    [Fact]
    public void Simplify_KeepsStructureWhenNothingApplies()
    {
        var rightNested = P.And(Q.And(R));
        Assert.Equal(rightNested, rightNested.Simplify());
    }

    [Fact]
    public void Simplify_IsEquivalentAndNotLarger()
    {
        var rng = new Random(5);
        var names = new[] { "a", "b", "c", "d" };
        for (int t = 0; t < 300; t++)
        {
            var e = RandomExpression(rng, 4, names);
            var s = e.Simplify();
            Assert.True(PropositionalLogic.AreEquivalent(e, s), $"{e} vs {s}");
            Assert.True(s.ToString()!.Length <= e.ToString()!.Length, $"{e} grew to {s}");
        }
    }

    [Fact]
    public void ToNormalForm_IsDisjunctiveNormalForm()
    {
        Assert.Equal(P.Not().Or(Q), P.Implies(Q).ToNormalForm());
        Assert.Equal(P.And(Q).Or(P.Not().And(Q.Not())), P.Iff(Q).ToNormalForm());
        Assert.Equal(P.Not().Or(Q.And(R)), P.Implies(Q.And(R)).ToNormalForm());
        Assert.Equal(P, P.Not().Not().ToNormalForm());                 // formerly kept the double negation
        Assert.Equal(P.Not().Or(Q.Not()), P.And(Q).Not().ToNormalForm());
    }

    [Fact]
    public void Dnf_ShapeAndEquivalence_OnRandomExpressions()
    {
        var rng = new Random(9);
        var names = new[] { "a", "b", "c", "d" };
        for (int t = 0; t < 300; t++)
        {
            var e = RandomExpression(rng, 4, names);
            var dnf = BooleanNormalForms.ToDNF(e);
            Assert.True(PropositionalLogic.AreEquivalent(e, dnf), $"{e} vs {dnf}");
            if (dnf is BooleanConstant)
            {
                continue;
            }

            foreach (var term in Disjuncts(dnf))
            {
                var lits = Conjuncts(term);
                Assert.All(lits, l => Assert.True(IsLiteral(l), $"{l} in {dnf}"));
                // no contradictory term
                Assert.DoesNotContain(lits, l => lits.Contains(l is NotExpression n ? n.Operand : l.Not()));
            }
        }
    }

    [Fact]
    public void Cnf_ShapeAndEquivalence_OnRandomExpressions()
    {
        var rng = new Random(13);
        var names = new[] { "a", "b", "c", "d" };
        for (int t = 0; t < 300; t++)
        {
            var e = RandomExpression(rng, 4, names);
            var cnf = BooleanNormalForms.ToCNF(e);
            Assert.True(PropositionalLogic.AreEquivalent(e, cnf), $"{e} vs {cnf}");
            if (cnf is BooleanConstant)
            {
                continue;
            }

            foreach (var clause in Conjuncts(cnf))
            {
                var lits = Disjuncts(clause);
                Assert.All(lits, l => Assert.True(IsLiteral(l), $"{l} in {cnf}"));
                Assert.DoesNotContain(lits, l => lits.Contains(l is NotExpression n ? n.Operand : l.Not())); // no tautological clause
            }
        }
    }

    [Fact]
    public void Cnf_ExamplesByHand()
    {
        // p => (q and r)  ==  (not p or q) and (not p or r)
        Assert.Equal(P.Not().Or(Q).And(P.Not().Or(R)), BooleanNormalForms.ToCNF(P.Implies(Q.And(R))));
        // (p or not p) and q  ==  q
        Assert.Equal(Q, BooleanNormalForms.ToCNF(P.Or(P.Not()).And(Q)));
        // the syntactic PropositionalLogic.ToCNF no longer produces tautological clauses
        Assert.Equal(Q, PropositionalLogic.ToCNF(P.Or(P.Not()).And(Q)));
        // not (p or q)  ==  not p and not q ; constants
        Assert.Equal(P.Not().And(Q.Not()), BooleanNormalForms.ToCNF(P.Or(Q).Not()));
        Assert.Equal(BooleanExpression.True, BooleanNormalForms.ToCNF(P.Or(P.Not())));
        Assert.Equal(BooleanExpression.False, BooleanNormalForms.ToDNF(P.And(P.Not())));
    }

    [Fact]
    public void Latex_Output()
    {
        Assert.Equal(@"p \wedge \left(q \vee r\right)", BooleanNormalForms.ToLatex(P.And(Q.Or(R))));
        Assert.Equal(@"\neg \left(p \wedge q\right)", BooleanNormalForms.ToLatex(P.And(Q).Not()));
        Assert.Equal(@"p \vee q \wedge r", BooleanNormalForms.ToLatex(P.Or(Q.And(R))));
        Assert.Equal(@"p \Rightarrow \neg q", BooleanNormalForms.ToLatex(P.Implies(Q.Not())));
    }

    [Fact]
    public void NormalFormDerivation_RecordsRules()
    {
        var s = Steps.Capture(() => BooleanNormalForms.ToDNF(P.Implies(Q.And(R))));
        Assert.Contains(s.Steps, st => st.Description == "Eliminate the implication");
        Assert.Contains(s.Steps, st => st.Rule == "distributive law, absorption");
        var c = Steps.Capture(() => BooleanNormalForms.ToCNF(P.And(Q).Not()));
        Assert.Contains(c.Steps, st => st.Rule == "De Morgan");
    }

    // ------------------------------------------------------------------ Quine-McCluskey

    [Fact]
    public void QuineMcCluskey_Majority()
    {
        var maj = P.And(Q).Or(P.And(R)).Or(Q.And(R));
        var r = QuineMcCluskey.Minimize(P.And(Q).And(R).Or(P.And(Q).And(R.Not())).Or(P.And(Q.Not()).And(R)).Or(P.Not().And(Q).And(R)));
        Assert.Equal(3, r.PrimeImplicants.Count);
        Assert.Equal(3, r.Essential.Count);
        Assert.True(PropositionalLogic.AreEquivalent(maj, r.Expression));
        Assert.Equal(3, Disjuncts(r.Expression).Count);
        Assert.All(Disjuncts(r.Expression), t => Assert.Equal(2, Conjuncts(t).Count));
    }

    [Fact]
    public void QuineMcCluskey_CyclicCoverNeedsPetrick()
    {
        // f = sum m(0,1,2,5,6,7) over x,y,z (x most significant): 6 prime implicants, minimal cover of 3
        var r = QuineMcCluskey.Minimize(["x", "y", "z"], [0, 1, 2, 5, 6, 7], []);
        Assert.Equal(6, r.PrimeImplicants.Count);
        Assert.Empty(r.Essential);
        Assert.Equal(3, r.Cover.Count);
        Assert.Equal(new[] { 0, 1, 2, 5, 6, 7 }, r.Cover.SelectMany(c => c.Minterms).Distinct().Order().ToArray());
    }

    [Fact]
    public void QuineMcCluskey_DontCares_GiveSingleLiteral()
    {
        // digits 1,3,5,7,9 (odd BCD digits), codes 10..15 are impossible: f = d
        var r = QuineMcCluskey.Minimize(["a", "b", "c", "d"], [1, 3, 5, 7, 9], [10, 11, 12, 13, 14, 15]);
        Assert.Equal(BooleanExpression.Variable("d"), r.Expression);
    }

    // More than 62 candidate implicants used to get a greedy (possibly non-minimal) cover. Now an exact search runs; the expected size
    // comes from an independent iterative-deepening set-cover search over the prime implicants in the test.
    [Fact]
    public void ManyCandidatesGiveAMinimalCover()
    {
        string[] vars = ["a", "b", "c", "d", "e", "f", "g", "h"];
        var rng = new Random(7);
        int checkedCases = 0;
        for (int trial = 0; trial < 80 && checkedCases < 1; trial++)
        {
            var ones = Enumerable.Range(0, 256).Where(_ => rng.Next(100) < 38).ToList();
            var r = QuineMcCluskey.Minimize(vars, ones, []);
            var essentialCovered = r.Essential.SelectMany(e => e.Minterms).ToHashSet();
            var rest = ones.Where(m => !essentialCovered.Contains(m)).ToList();
            var cands = r.PrimeImplicants.Except(r.Essential).Where(p => p.Minterms.Any(rest.Contains)).ToList();
            if (rest.Count > 62 || cands.Count < 40)
            {
                continue;   // the mask check below holds at most 62 rows
            }

            checkedCases++;

            Assert.True(ones.All(m => r.Cover.Any(c => c.Minterms.Contains(m))));
            Assert.True(r.Cover.All(c => c.Minterms.All(ones.Contains)));

            // independent check: breadth-first search over covered-row bit masks (at most 62 rows), branching on the rarest uncovered row;
            // the first level that reaches the full mask is the minimal number of further implicants
            ulong full = rest.Count == 0 ? 0 : (1UL << rest.Count) - 1;
            var masks = cands.Select(c => rest.Select((m, i) => c.Minterms.Contains(m) ? 1UL << i : 0UL).Aggregate(0UL, (x, y) => x | y)).ToList();
            int[] rarity = [.. Enumerable.Range(0, rest.Count).Select(i => masks.Count(mk => (mk >> i & 1) == 1))];
            var level = new HashSet<ulong> { 0UL };
            int minimal = 0;
            while (!level.Contains(full))
            {
                var next = new HashSet<ulong>();
                foreach (var covered in level)
                {
                    int row = Enumerable.Range(0, rest.Count).Where(i => (covered >> i & 1) == 0).MinBy(i => rarity[i]);
                    foreach (var mk in masks.Where(mk => (mk >> row & 1) == 1))
                    {
                        next.Add(covered | mk);
                    }
                }
                level = next;
                minimal++;
            }
            Assert.Equal(minimal, r.Cover.Count - r.Essential.Count);
        }
        Assert.True(checkedCases > 0);
    }

    // The branch and bound lists every cover of minimal cost. Checked directly on random covering instances against brute force over
    // all subsets of candidates (small enough to enumerate); the instances need not exceed 62 candidates.
    [Fact]
    public void BranchAndBoundListsEveryMinimalCover()
    {
        var rng = new Random(5);
        int tiesSeen = 0;
        for (int trial = 0; trial < 300; trial++)
        {
            int rows = rng.Next(3, 9), k = rng.Next(4, 13), n = 6;
            var remaining = Enumerable.Range(0, rows).Select(i => i * 3).ToList();   // minterm indices
            // candidate i has Value i (so the cover key is unique), a random dash mask and a random subset of the rows
            var candidates = Enumerable.Range(0, k).Select(i =>
            {
                var minterms = remaining.Where(_ => rng.Next(100) < 40).ToList();
                if (minterms.Count == 0)
                {
                    minterms.Add(remaining[rng.Next(rows)]);
                }

                return new Implicant(i, rng.Next(1 << n), minterms);
            }).ToList();
            if (!candidates.SelectMany(c => c.Minterms).ToHashSet().SetEquals(remaining))
            {
                continue;
            }

            // brute force: minimal (count, literals) over all subsets covering every row, and every subset of that cost
            int bestCount = int.MaxValue, bestLits = int.MaxValue;
            var expected = new List<int>();
            for (int subset = 0; subset < 1 << k; subset++)
            {
                var chosen = Enumerable.Range(0, k).Where(i => (subset >> i & 1) == 1).ToList();
                if (!remaining.All(m => chosen.Any(i => candidates[i].Minterms.Contains(m))))
                {
                    continue;
                }

                int count = chosen.Count, lits = chosen.Sum(i => candidates[i].LiteralCount(n));
                if (count < bestCount || (count == bestCount && lits < bestLits)) { bestCount = count; bestLits = lits; expected.Clear(); }
                if (count == bestCount && lits == bestLits)
                {
                    expected.Add(subset);
                }
            }

            var seed = candidates.ToList();   // a loose bound (every candidate), so the search starts from scratch
            var found = QuineMcCluskey.BranchAndBoundCover(candidates, remaining, n, seed);
            if (expected.Count == 0) { Assert.Null(found); continue; }
            Assert.NotNull(found);
            tiesSeen += expected.Count > 1 ? 1 : 0;
            var foundKeys = found!.Select(cover => cover.Sum(c => 1 << c.Value)).ToList();
            Assert.Equal(expected.OrderBy(x => x).ToList(), foundKeys.OrderBy(x => x).ToList());
            Assert.Equal(expected.Count, foundKeys.Distinct().Count());
        }
        Assert.True(tiesSeen > 0);
    }

    [Fact]
    public void QuineMcCluskey_ConstantsAndXor()
    {
        Assert.Equal(BooleanExpression.True, QuineMcCluskey.MinimalDNF(P.Or(P.Not())));
        Assert.Equal(BooleanExpression.False, QuineMcCluskey.MinimalDNF(P.And(P.Not())));
        Assert.Equal(BooleanExpression.True, QuineMcCluskey.MinimalCNF(P.Or(P.Not())));
        Assert.Equal(BooleanExpression.False, QuineMcCluskey.MinimalCNF(P.And(P.Not())));

        var xorDnf = QuineMcCluskey.MinimalDNF(P.Xor(Q));
        Assert.Equal(P.Not().And(Q).Or(P.And(Q.Not())), xorDnf);
        var xorCnf = QuineMcCluskey.MinimalCNF(P.Xor(Q));
        Assert.Equal(P.Or(Q).And(P.Not().Or(Q.Not())), xorCnf);
        Assert.Equal(P.Not().Or(Q), QuineMcCluskey.MinimalCNF(P.Implies(Q)));
    }

    [Fact]
    public void QuineMcCluskey_MatchesBruteForceMinimumOnThreeVariables()
    {
        // all 256 functions of 3 variables: the number of terms equals the least number of cubes that cover exactly the on-set
        var vars = new[] { "x", "y", "z" };
        // cubes as (value, mask) with their covered rows
        var cubes = new List<int[]>();
        for (int mask = 0; mask < 8; mask++)
        {
            for (int value = 0; value < 8; value++)
            {
                if ((value & mask) == 0)
                {
                    cubes.Add(Enumerable.Range(0, 8).Where(row => (row & ~mask) == value).ToArray());
                }
            }
        }

        for (int f = 1; f < 255; f++)
        {
            var ones = Enumerable.Range(0, 8).Where(row => (f >> row & 1) == 1).ToList();
            var usable = cubes.Where(c => c.All(ones.Contains)).ToList();
            int best = int.MaxValue;
            for (int k = 1; k <= 4 && best == int.MaxValue; k++)
            {
                if (Covers(usable, ones, k))
                {
                    best = k;
                }
            }

            var r = QuineMcCluskey.Minimize(vars, ones, []);
            Assert.Equal(best, r.Cover.Count);
            var table = new Dictionary<string, bool>();
            for (int row = 0; row < 8; row++)
            {
                for (int j = 0; j < 3; j++)
                {
                    table[vars[j]] = (row >> (2 - j) & 1) == 1;
                }

                Assert.Equal(ones.Contains(row), r.Expression.Evaluate(table));
            }
        }

        static bool Covers(List<int[]> usable, List<int> ones, int k)
        {
            bool Search(int start, int left, HashSet<int> covered)
            {
                if (ones.All(covered.Contains))
                {
                    return true;
                }

                if (left == 0)
                {
                    return false;
                }

                for (int i = start; i < usable.Count; i++)
                {
                    var next = new HashSet<int>(covered);
                    next.UnionWith(usable[i]);
                    if (Search(i + 1, left - 1, next))
                    {
                        return true;
                    }
                }
                return false;
            }
            return Search(0, k, []);
        }
    }

    [Fact]
    public void QuineMcCluskey_RandomFunctions_AreEquivalent()
    {
        var rng = new Random(21);
        var names = new[] { "a", "b", "c", "d", "e" };
        for (int t = 0; t < 60; t++)
        {
            var e = RandomExpression(rng, 5, names);
            Assert.True(PropositionalLogic.AreEquivalent(e, QuineMcCluskey.MinimalDNF(e)), e.ToString());
            Assert.True(PropositionalLogic.AreEquivalent(e, QuineMcCluskey.MinimalCNF(e)), e.ToString());
        }
    }

    [Fact]
    public void QuineMcCluskey_RecordsPrimeImplicants()
    {
        var s = Steps.Capture(() => QuineMcCluskey.Minimize(["x", "y", "z"], [0, 1, 2, 5, 6, 7], []));
        Assert.Equal(6, s.Steps.Count(st => st.Description == "Prime implicant"));
        Assert.Contains(s.Steps, st => st.Description.StartsWith("Petrick"));
    }

    // ------------------------------------------------------------------ truth tables

    [Fact]
    public void PropositionalTruthTable_HasDefinedRowOrder()
    {
        var rows = PropositionalLogic.GenerateTruthTable(P.And(Q.Not())).ToList();
        Assert.Equal(4, rows.Count);
        // p most significant: (0,0), (0,1), (1,0), (1,1) in the order (p, q)
        Assert.Equal(new[] { (false, false), (false, true), (true, false), (true, true) },
            rows.Select(r => (r.Variables["p"], r.Variables["q"])).ToArray());
        Assert.Equal(new[] { false, false, true, false }, rows.Select(r => r.Result).ToArray());
    }

    [Fact]
    public void TruthTable_RejectsTooManyVariables()
    {
        var big = Enumerable.Range(0, 31).Select(i => BooleanExpression.Variable("v" + i)).Aggregate((a, b) => a.And(b));
        Assert.Throws<ArgumentException>(() => BooleanAlgebra.GenerateTruthTable(big));
        Assert.False(PropositionalLogic.IsTautology(big));           // decided by SatSolver, without a truth table
    }

    [Fact]
    public void TruthTable_RecordsOneStepPerRow()
    {
        var s = Steps.Capture(() => BooleanAlgebra.GenerateTruthTable(P.Implies(Q)));
        Assert.Equal(4, s.Steps.Count);
        Assert.StartsWith("Row 2: p = 1, q = 0", s.Steps[2].Description);
        Assert.Equal(@"p \Rightarrow q = 0", s.Steps[2].Formula);
    }

    [Fact]
    public void TruthTable_StepsListSubexpressions()
    {
        var f = P.And(Q).Or(R.Not());
        var s = Steps.Capture(() => BooleanAlgebra.GenerateTruthTable(f));
        Assert.Equal(8, s.Steps.Count);
        Assert.Contains(@"p \wedge q = 1", s.Steps[^1].Formula);   // last row p=q=r=1
        Assert.Contains(@"\neg r = 0", s.Steps[^1].Formula);
    }
}
