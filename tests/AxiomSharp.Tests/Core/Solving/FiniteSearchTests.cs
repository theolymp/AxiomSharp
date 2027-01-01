using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.Solving;
using Xunit;

namespace AxiomSharp.Tests.Core.Solving;

/// <summary>Integer unknowns with few values that must be different: puzzles, plans, assignments.</summary>
public class FiniteSearchTests
{
    [Fact]
    public void All_different_is_a_conjunction_of_pairs()
    {
        var scope = new SymbolScope();
        var x = scope.Variables("x", 3, Domain.Between(1, 3));
        Assert.Equal(x[0].NotEqualTo(x[1]) & x[0].NotEqualTo(x[2]) & x[1].NotEqualTo(x[2]), Condition.AllDifferent(x));
        Assert.Equal(Condition.True, Condition.AllDifferent(x[0]));
        Assert.Equal("x3", x[2].Name);
        Assert.Throws<ArgumentException>(() => Domain.Between(2, 1));
    }

    [Fact]
    public void Permutations()
    {
        var scope = new SymbolScope();
        var x = scope.Variables("x", 4, Domain.Between(1, 4));
        var s = Solver.Solve(Condition.AllDifferent(x), x);
        Assert.Equal((SolutionMethod.ConstraintPropagation, SolutionStatus.Complete, 24), (s.Method, s.Status, s.Points.Length));
        // derangements of 4 elements: 9
        Assert.Equal(9, Solver.Solve(Condition.AllDifferent(x) & x.Select((v, i) => v.NotEqualTo(i + 1)).Aggregate(Condition.And), x).Points.Length);
        // pigeonhole: 5 unknowns, 4 values
        var y = scope.Variables("y", 5, Domain.Between(1, 4));
        Assert.True(Solver.Solve(Condition.AllDifferent(y), y).HasNoSolution);
        // too many solutions to list: one example
        var z = scope.Variables("z", 9, Domain.Between(1, 9));
        var one = Solver.Solve(Condition.AllDifferent(z), z);
        Assert.Equal((SolutionStatus.Partial, 1), (one.Status, one.Points.Length));
    }

    [Theory]
    [InlineData(3, 0)]
    [InlineData(4, 2)]
    [InlineData(6, 4)]
    [InlineData(8, 92)]
    public void Queens(int n, int expected)
    {
        var scope = new SymbolScope();
        var q = scope.Variables("q", n, Domain.Between(1, n));
        var s = Solver.Solve(Condition.AllDifferent(q) & Condition.AllDifferent(q.Select((v, i) => v + i)) & Condition.AllDifferent(q.Select((v, i) => v - i)), q);
        Assert.Equal((SolutionStatus.Complete, expected), (s.Status, s.Points.Length));
    }

    [Fact]
    public void Letters_as_digits()
    {
        // SEND + MORE = MONEY has the single solution 9567 + 1085 = 10652
        var scope = new SymbolScope();
        var v = scope.Variables("v", 8, Domain.Between(0, 9));
        var (s, e, n, d, m, o, r, y) = (v[0], v[1], v[2], v[3], v[4], v[5], v[6], v[7]);
        static Expression Number(params Expression[] digits) => digits.Aggregate((a, b) => 10 * a + b);
        var solution = Solver.Solve([(Number(s, e, n, d) + Number(m, o, r, e), Number(m, o, n, e, y))], v, Condition.AllDifferent(v), s > 0, m > 0);
        Assert.Equal(SolutionStatus.Complete, solution.Status);
        Assert.Equal("9 5 6 7 1 0 8 2", string.Join(" ", solution.Point.Values));
    }

    [Fact]
    public void Sudoku()
    {
        string[] rows = ["53..7....", "6..195...", ".98....6.", "8...6...3", "4..8.3..1", "7...2...6", ".6....28.", "...419..5", "....8..79"];
        string expected = "534678912672195348198342567859761423426853791713924856961537284287419635345286179";
        var scope = new SymbolScope();
        var x = scope.Variables("x", 81, Domain.Between(1, 9));
        var rules = Condition.True;
        for (int i = 0; i < 9; i++)
        {
            rules &= Condition.AllDifferent(Enumerable.Range(0, 9).Select(j => x[9 * i + j]));
            rules &= Condition.AllDifferent(Enumerable.Range(0, 9).Select(j => x[9 * j + i]));
            rules &= Condition.AllDifferent(Enumerable.Range(0, 9).Select(j => x[9 * (3 * (i / 3) + j / 3) + 3 * (i % 3) + j % 3]));
            for (int j = 0; j < 9; j++)
            {
                if (rows[i][j] != '.')
                {
                    rules &= x[9 * i + j].EqualTo(rows[i][j] - '0');
                }
            }
        }
        var s = Solver.Solve(rules, x);
        Assert.Equal(SolutionStatus.Complete, s.Status);
        Assert.Equal(expected, string.Concat(s.Point.Values));
    }

    [Fact]
    public void Assignment_agrees_with_all_permutations()
    {
        // worker i gets task x_i; the cost table as a sum over yes-or-no conditions is not needed for a product form
        var scope = new SymbolScope();
        var x = scope.Variables("x", 5, Domain.Between(1, 5));
        int[] weight = [7, -3, 4, 1, -6];
        Expression cost = x.Select((v, i) => weight[i] * v + (i % 2) * v * v).Aggregate((a, b) => a + b);
        var s = Solver.Minimize(cost, x, Condition.AllDifferent(x), x[0] + x[1] > 4 | x[2] > x[3]);
        var best = Permutations([1, 2, 3, 4, 5]).Where(p => p[0] + p[1] > 4 || p[2] > p[3])
            .Min(p => p.Select((v, i) => weight[i] * v + i % 2 * v * v).Sum());
        Assert.Equal(best.ToString(), s.Value!.ToString());
        Assert.Equal(best.ToString(), s.Point.Substitute(cost).ToString());

        static IEnumerable<int[]> Permutations(int[] values) => values.Length == 0 ? [[]]
            : values.SelectMany(v => Permutations([.. values.Where(w => w != v)]).Select(rest => (int[])[v, .. rest]));
    }
}
