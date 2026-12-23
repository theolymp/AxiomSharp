using AxiomSharp.Logic;
using Xunit;

namespace AxiomSharp.Logic.Tests;

/// <summary>CDCL solver: comparison with the truth table, hard unsatisfiable families, puzzles, assumptions.</summary>
public class SatSolverTests
{
    [Fact]
    public void Random_clauses_agree_with_exhaustive_search()
    {
        var random = new Random(7);
        int satisfiable = 0;
        for (int round = 0; round < 400; round++)
        {
            int n = random.Next(3, 11), m = (int)(n * 4.3);         // near the threshold where both answers are frequent
            var clauses = Enumerable.Range(0, m).Select(_ => Enumerable.Range(0, 3)
                .Select(_ => (random.Next(n) + 1) * (random.Next(2) == 0 ? 1 : -1)).ToArray()).ToList();
            bool expected = Enumerable.Range(0, 1 << n).Any(a => clauses.All(c => c.Any(l => ((a >> (Math.Abs(l) - 1)) & 1) == (l > 0 ? 1 : 0))));
            var sat = new SatSolver();
            foreach (var c in clauses)
            {
                sat.AddClause(c);
            }

            Assert.Equal(expected, sat.Solve());
            if (expected)
            {
                satisfiable++;
                Assert.All(clauses, c => Assert.Contains(c, l => sat[Math.Abs(l)] == l > 0));
            }
        }
        Assert.InRange(satisfiable, 50, 350);                       // both cases were tested
    }

    [Theory]
    [InlineData(5)]
    [InlineData(7)]
    public void Pigeonhole_principle(int holes)
    {
        // holes + 1 pigeons do not fit into the holes, one per hole; with one pigeon less they do
        Assert.False(Pigeons(holes + 1, holes).Solve());
        Assert.True(Pigeons(holes, holes).Solve());

        static SatSolver Pigeons(int pigeons, int holes)
        {
            var sat = new SatSolver();
            int In(int p, int h) => p * holes + h + 1;
            for (int p = 0; p < pigeons; p++)
            {
                sat.AddClause([.. Enumerable.Range(0, holes).Select(h => In(p, h))]);
            }

            for (int h = 0; h < holes; h++)
            {
                sat.AddAtMostOne([.. Enumerable.Range(0, pigeons).Select(p => In(p, h))]);
            }

            return sat;
        }
    }

    [Fact]
    public void Queens()
    {
        // 12 queens on a 12 x 12 board without attacking each other
        const int n = 12;
        var sat = new SatSolver();
        int At(int r, int c) => r * n + c + 1;
        for (int i = 0; i < n; i++)
        {
            sat.AddExactlyOne([.. Enumerable.Range(0, n).Select(j => At(i, j))]);
            sat.AddExactlyOne([.. Enumerable.Range(0, n).Select(j => At(j, i))]);
        }
        var cells = (from r in Enumerable.Range(0, n) from c in Enumerable.Range(0, n) select (r, c)).ToList();
        foreach (var d in cells.GroupBy(p => p.r - p.c).Concat(cells.GroupBy(p => p.r + p.c)))
        {
            sat.AddAtMostOne([.. d.Select(p => At(p.r, p.c))]);
        }

        Assert.True(sat.Solve());
        var queens = cells.Where(p => sat[At(p.r, p.c)]).ToList();
        Assert.Equal(n, queens.Count);
        Assert.All(queens, p => Assert.DoesNotContain(queens, q => q != p && (q.r == p.r || q.c == p.c || Math.Abs(q.r - p.r) == Math.Abs(q.c - p.c))));
    }

    [Fact]
    public void Assumptions_and_later_clauses()
    {
        var sat = new SatSolver();
        sat.AddClause(1, 2);
        sat.AddClause(-1, 3);
        Assert.True(sat.Solve(1));
        Assert.True(sat[3]);
        Assert.False(sat.Solve(1, -3));                             // 1 implies 3
        Assert.False(sat.Solve(-1, -2));
        Assert.True(sat.Solve());                                   // assumptions are forgotten
        sat.AddClause(-3);
        sat.AddClause(-2);
        Assert.False(sat.Solve());
        Assert.Throws<InvalidOperationException>(() => sat[1]);
        Assert.Throws<ArgumentException>(() => sat.AddClause(1, 0));
        Assert.True(new SatSolver().Solve());                       // no clause
    }

    [Fact]
    public void Formulas_and_models()
    {
        BooleanExpression a = BooleanExpression.Variable("a"), b = BooleanExpression.Variable("b"), c = BooleanExpression.Variable("c");
        Assert.Null(SatSolver.FindModel(a & !a));
        foreach (var f in new[] { a ^ b ^ c, (a >> b) & (b >> c), (a | b) & !(a & b), a & BooleanExpression.True, new IffExpression(a, b | c) })
        {
            var models = SatSolver.Models(f).ToList();
            Assert.All(models, m => Assert.True(f.Evaluate(m)));
            Assert.Equal(PropositionalLogic.FindSatisfyingAssignments(f).Count(), models.Select(m => string.Join(",", m.OrderBy(p => p.Key))).Distinct().Count());
            Assert.Equal(models.Count, PropositionalLogic.FindSatisfyingAssignments(f).Count());
        }
    }

    [Fact]
    public void Decisions_work_beyond_truth_tables()
    {
        // x1 -> x2 -> ... -> x60: the chain implies x1 -> x60; a truth table would have 2^60 rows
        var x = Enumerable.Range(1, 60).Select(i => BooleanExpression.Variable($"x{i}")).ToArray();
        var chain = x.Zip(x.Skip(1), (p, q) => p >> q).Aggregate((p, q) => p & q);
        Assert.True(PropositionalLogic.IsTautology(chain >> (x[0] >> x[^1])));
        Assert.True(BooleanAlgebra.IsTautology(chain >> (x[0] >> x[^1])));
        Assert.False(PropositionalLogic.IsTautology(chain >> (x[^1] >> x[0])));
        Assert.True(PropositionalLogic.IsSatisfiable(chain));
        Assert.True(PropositionalLogic.IsContradiction(chain & x[0] & !x[^1]));
        Assert.True(PropositionalLogic.AreEquivalent(chain & x[0], x.Aggregate((p, q) => p & q)));
    }
}
