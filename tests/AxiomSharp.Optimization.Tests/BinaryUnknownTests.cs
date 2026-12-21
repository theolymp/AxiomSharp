using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.Solving;
using Xunit;

namespace AxiomSharp.Optimization.Tests;

/// <summary>Yes-or-no unknowns together with numbers in linear conditions.</summary>
public class BinaryUnknownTests
{
    [Fact]
    public void Operators_build_conditions()
    {
        var scope = new SymbolScope();
        scope.Binary(out var a);
        scope.Binary(out var b);
        scope.Real(out var x);
        Assert.Equal("{0, 1}", a.Domain.ToString());
        Assert.Equal(a.EqualTo(1), a.IsTrue());
        Assert.Equal(a.EqualTo(0), !a);
        Assert.Equal(a.EqualTo(0) | x <= 5, a.Implies(x <= 5));
        Assert.Equal(a.IsTrue() & b.IsTrue(), a & b);
        Assert.Throws<InvalidOperationException>(() => !x);
        Assert.Throws<InvalidOperationException>(() => x | a);
    }

    [Fact]
    public void Logic_only()
    {
        var scope = new SymbolScope();
        scope.Binary(out var a);
        scope.Binary(out var b);
        scope.Binary(out var c);
        var s = Solver.Solve((a | b) & a.Implies(c) & !c, a, b, c);
        Assert.Equal("a = 0, b = 1, c = 0", s.Point.ToString());
        Assert.Equal(SolutionStatus.Complete, s.Status);
        Assert.True(s.Point.Holds(b.IsTrue()) && !s.Point.Holds(a.IsTrue()));
        Assert.True(Solver.Solve((a | b) & a.Implies(c) & b.Implies(c) & !c, a, b, c).HasNoSolution);
        Assert.True(Solver.Solve(a.IsTrue().IsEquivalentTo(b.IsTrue()) & (a + b).EqualTo(1), a, b).HasNoSolution);
        // exactly one of three
        Assert.Equal(["a = 1, b = 0, c = 0", "a = 0, b = 1, c = 0", "a = 0, b = 0, c = 1"],
            Solver.Solve((a + b + c).EqualTo(1), a, b, c).Points.Select(p => p.ToString()));
        // a or b, and not both with c: 1 1 0, 1 0 1, 1 0 0, 0 1 1, 0 1 0
        Assert.Equal(5, Solver.Solve((a | b) & !(a & b & c), a, b, c).Points.Length);
    }

    [Fact]
    public void Fixed_costs()
    {
        // two machines: fixed cost 10 and 2, cost per piece 1 and 3, at most 8 pieces each.
        // demand 3: first 10 + 3 = 13, second 2 + 9 = 11; demand 7: 17 against 23; demand 10: both, 12 + 8 + 2 * 3 = 26
        var scope = new SymbolScope();
        scope.Binary(out var p);
        scope.Binary(out var q);
        scope.NonNegative(out var x);
        scope.NonNegative(out var y);
        foreach (var (demand, cost) in new[] { (3, 11), (7, 17), (10, 26) })
        {
            var s = Solver.Minimize(10 * p + x + 2 * q + 3 * y, [p, q, x, y],
                (x + y).EqualTo(demand) & (!p).Implies(x.EqualTo(0)) & (!q).Implies(y.EqualTo(0)) & x <= 8 & y <= 8);
            Assert.Equal(cost.ToString(), s.Value!.ToString());
        }
        Assert.True(Solver.Solve((x + y).EqualTo(3) & x <= 8 * p & y <= 8 * q & !p & !q, p, q, x, y).HasNoSolution);
    }

    [Fact]
    public void Random_selections_agree_with_enumeration()
    {
        var random = new Random(7);
        for (int round = 0; round < 15; round++)
        {
            var scope = new SymbolScope();
            scope.Binary(out var a); scope.Binary(out var b); scope.Binary(out var c); scope.Binary(out var d); scope.Binary(out var e);
            VariableExpression[] v = [a, b, c, d, e];
            int[] weight = [.. v.Select(_ => random.Next(1, 9))], gain = [.. v.Select(_ => random.Next(1, 12))];
            int limit = random.Next(6, 25), i = random.Next(5), j = (i + 1 + random.Next(4)) % 5, k = random.Next(5), l = (k + 1 + random.Next(4)) % 5;
            Expression w = 0, g = 0;
            for (int n = 0; n < 5; n++) { w += weight[n] * v[n]; g += gain[n] * v[n]; }
            int best = Enumerable.Range(0, 32).Where(m => v.Index().Sum(t => (m >> t.Index & 1) * weight[t.Index]) <= limit
                && ((m >> i & 1) == 0 || (m >> j & 1) == 1) && !((m >> k & 1) == 1 && (m >> l & 1) == 1))
                .Max(m => v.Index().Sum(t => (m >> t.Index & 1) * gain[t.Index]));
            var s = Solver.Maximize(g, v, w <= limit & v[i].Implies(v[j]) & !(v[k] & v[l]));
            Assert.Equal(best.ToString(), s.Value!.ToString());
        }
    }
}
