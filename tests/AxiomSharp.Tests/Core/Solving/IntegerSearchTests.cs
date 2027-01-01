using System.Numerics;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.Solving;
using Xunit;

namespace AxiomSharp.Tests.Core.Solving;

/// <summary>Nonlinear equations in integer unknowns through <see cref="Solver"/>.</summary>
public class IntegerSearchTests
{
    private readonly VariableExpression x, y, z;

    public IntegerSearchTests()
    {
        var scope = new SymbolScope();
        scope.Integer(out x);
        scope.Integer(out y);
        scope.Integer(out z);
    }

    private static string[] Text(ProblemSolution s) => [.. s.Points.Select(p => string.Join(",", p.Values))];

    [Fact]
    public void Circle_and_ellipse()
    {
        // 25 = 0 + 25 = 9 + 16: 4 + 8 points
        var s = Solver.Solve(x * x + y * y - 25, x, y);
        Assert.Equal(SolutionStatus.Complete, s.Status);
        Assert.Equal(12, s.Points.Length);
        Assert.Contains("-3,4", Text(s));
        Assert.Equal(["3,4", "4,3"], Text(Solver.Solve([(x * x + y * y, 25)], [x, y], x > 0, y > 0)));
        // mixed term: x^2 + xy + y^2 = 7 has the 12 points of norm 7 in the hexagonal lattice
        var hexagonal = Solver.Solve(x * x + x * y + y * y - 7, x, y);
        Assert.Equal((12, SolutionStatus.Complete), (hexagonal.Points.Length, hexagonal.Status));
        Assert.All(hexagonal.Points, p => Assert.Equal("0", p.Substitute(x * x + x * y + y * y - 7).Simplify().ToString()));
    }

    [Fact]
    public void Divisors()
    {
        var s = Solver.Solve(x * y - 12, x, y);
        Assert.Equal((12, SolutionStatus.Complete, SolutionMethod.Divisors), (s.Points.Length, s.Status, s.Method));
        Assert.Equal(["-8,-7", "-8,7", "-4,-1", "-4,1", "4,-1", "4,1", "8,-7", "8,7"], Text(Solver.Solve(x * x - y * y - 15, x, y)));
        // 1/x + 1/y = 1/2 as 2x + 2y = xy, i.e. (x - 2)(y - 2) = 4
        Assert.Equal(["-2,1", "0,0", "1,-2", "3,6", "4,4", "6,3"], Text(Solver.Solve([(2 * x + 2 * y, x * y)], [x, y])));
        // (x + 2y)(2x + y) = 2x^2 + 5xy + 2y^2 = 9, against enumeration; |x|, |y| <= 9 because the factors divide 9
        var expected = (from a in Enumerable.Range(-9, 19) from b in Enumerable.Range(-9, 19) where (a + 2 * b) * (2 * a + b) == 9 select $"{a},{b}").ToArray();
        Assert.Equal(expected, Text(Solver.Solve(2 * x * x + 5 * x * y + 2 * y * y - 9, x, y)));
    }

    [Fact]
    public void Residues_prove_that_there_is_no_solution()
    {
        // squares are 0 or 1 modulo 3 and modulo 4
        Assert.True(Solver.Solve(x * x - 3 * y * y - 2, x, y).HasNoSolution);
        var s = Solver.Solve(x * x + y * y - 4 * z - 3, x, y, z);
        Assert.True(s.HasNoSolution);
        Assert.Equal("Residues modulo 4", s.Description);
    }

    [Fact]
    public void Bounds_from_conditions()
    {
        // Pythagorean triples with x < y < z <= 20
        var s = Solver.Solve([(x * x + y * y, z * z)], [x, y, z], x > 0, x < y, z > 0, z <= 20);
        Assert.Equal(["3,4,5", "5,12,13", "6,8,10", "8,15,17", "9,12,15", "12,16,20"], Text(s));
        Assert.Equal(SolutionStatus.Complete, s.Status);
        // 1729 is the smallest number that is a sum of two positive cubes in two ways
        Assert.Equal(["1,12", "9,10"], Text(Solver.Solve([(x * x * x + y * y * y, 1729)], [x, y], x > 0, y > x)));
        // a large last unknown needs no search: y = x^5
        Assert.Equal("10,100000", Assert.Single(Text(Solver.Solve([(y, Expression.Pow(x, 5))], [x, y], x >= 10, x < 11))));
    }

    [Fact]
    public void Without_bounds_the_result_is_marked_as_incomplete()
    {
        // x^3 - y^2 = 2 has only this solution (Fermat), but the search does not prove it
        var s = Solver.Solve([(x * x * x - y * y, 2)], [x, y], x > 0, y > 0);
        Assert.Equal(["3,5"], Text(s));
        Assert.Equal(SolutionStatus.Partial, s.Status);
    }

    [Fact]
    public void Optimum_and_conditions_without_equation()
    {
        // x^2 + y^2 <= 10: xy is largest at 2 * 2 = 4, x^2 y at 9 * 1 = 9 (4 * 2 = 8)
        var s = Solver.Maximize(x * x * y, [x, y], x * x + y * y <= 10);
        Assert.Equal("9", s.Value!.ToString());
        Assert.Equal(["-3,1", "3,1"], Text(s));
        Assert.True(Solver.Solve(x * x + y * y < 10 & x * y > 4, x, y).HasNoSolution);
    }

    [Fact]
    public void Random_systems_agree_with_enumeration()
    {
        var random = new Random(11);
        int hits = 0;
        for (int round = 0; round < 80; round++)
        {
            int[] c = [.. Enumerable.Range(0, 6).Select(_ => random.Next(-3, 4))];
            int Value(int a, int b) => c[0] * a * a + c[1] * a * b + c[2] * b * b + c[3] * a + c[4] * b + c[5];
            if (c[..5].All(v => v == 0) || c[..3].All(v => v == 0))
            {
                continue;
            }

            var f = c[0] * x * x + c[1] * x * y + c[2] * y * y + c[3] * x + c[4] * y + c[5];
            if (f.Simplify().GetVariables().Count < 2)
            {
                continue;
            }

            var expected = (from a in Enumerable.Range(-8, 17) from b in Enumerable.Range(-8, 17) where Value(a, b) == 0 select $"{a},{b}").ToArray();
            var s = Solver.Solve([(f, 0)], [x, y], x >= -8, x <= 8, y >= -8, y <= 8);
            Assert.Equal((string.Join(" ", expected), SolutionStatus.Complete), (string.Join(" ", Text(s)), s.Status));
            hits += expected.Length;
        }
        Assert.True(hits > 50);
    }
}
