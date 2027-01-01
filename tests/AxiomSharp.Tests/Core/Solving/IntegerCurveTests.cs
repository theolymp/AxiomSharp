using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.Solving;
using Xunit;

namespace AxiomSharp.Tests.Core.Solving;

/// <summary>Parabolas and pairs of lines in integers: all solutions as families with polynomials in k.</summary>
public class IntegerCurveTests
{
    private static (VariableExpression X, VariableExpression Y) Unknowns()
    {
        var scope = new SymbolScope();
        scope.Integer(out var x);
        scope.Integer(out var y);
        return (x, y);
    }

    private const int Limit = 40;

    private static SortedSet<(int, int)> Members(ProblemSolution s)
    {
        var found = new SortedSet<(int, int)>();
        foreach (var p in s.Points)
        {
            foreach (int k in p.Parameters.IsEmpty ? [0] : Enumerable.Range(-200, 401))
            {
                if (!p.Parameters.IsEmpty && !p.Parameters[0].Domain.Contains(k))
                {
                    continue;
                }

                var (x, y) = p.Parameters.IsEmpty ? p : p.At(k);
                var (a, b) = (x.Evaluate().ToDouble(), y.Evaluate().ToDouble());
                if (Math.Abs(a) <= Limit && Math.Abs(b) <= Limit)
                {
                    found.Add(((int)a, (int)b));
                }
            }
        }

        return found;
    }

    [Fact]
    public void Parabola_and_lines_as_formulas()
    {
        var (x, y) = Unknowns();
        var s = Solver.Solve([(y, x * x)], [x, y]);
        Assert.Equal((SolutionMethod.Parabola, SolutionStatus.Complete), (s.Method, s.Status));
        Assert.Equal("x = k, y = k^2", s.Point.ToString());
        Assert.Equal("x = -3, y = 9", s.Point.At(-3).ToString());
        // triangular numbers: the coefficients of k are halves
        var t = Solver.Solve([(2 * y, x * x + x)], [x, y]);
        Assert.Equal("x = 4, y = 10", t.Points.Select(p => p.At(4)).First().ToString());
        var lines = Solver.Solve([(x * x, y * y)], [x, y]);
        Assert.Equal((SolutionMethod.PairOfLines, SolutionStatus.Complete), (lines.Method, lines.Status));
        Assert.Equal(["x = k, y = -k", "x = k, y = k"], lines.Points.Select(p => p.ToString()).Order(StringComparer.Ordinal));
    }

    // a x^2 + b xy + c y^2 + d x + e y + f = 0 with b^2 - 4ac = 0 or a product of lines, against all pairs up to 40
    [Theory]
    [InlineData(1, 0, 0, 0, -1, 0)]       // y = x^2
    [InlineData(0, 0, 1, -1, 0, 0)]       // x = y^2
    [InlineData(1, 0, 0, 1, -2, 0)]       // triangular numbers
    [InlineData(1, 0, 0, 0, -12, -1)]     // x^2 = 1 + 12y: four remainders
    [InlineData(1, 0, 0, 0, -8, -3)]      // x^2 = 3 + 8y: none
    [InlineData(1, 2, 1, -1, 1, 0)]       // (x + y)^2 = x - y
    [InlineData(4, -12, 9, 1, 1, -5)]     // (2x - 3y)^2 + x + y = 5
    [InlineData(-9, 6, -1, 2, 5, 7)]
    [InlineData(1, 0, -1, 0, 0, 0)]       // x^2 = y^2
    [InlineData(6, 1, -2, 0, 0, 0)]       // (3x + 2y)(2x - y)
    [InlineData(6, 1, -2, 4, 5, -2)]      // (3x + 2y - 1)(2x - y + 2)
    [InlineData(4, 0, -9, 2, -3, 0)]      // (2x - 3y)(2x + 3y + 1)
    [InlineData(0, 1, 0, 2, 3, 6)]        // (x + 3)(y + 2)
    [InlineData(0, 2, 0, 1, 4, 2)]        // (x + 2)(2y + 1): the second line has no integer point
    [InlineData(0, 1, 3, 0, 2, 0)]        // y (x + 3y + 2)
    [InlineData(1, 2, 1, 0, 0, -9)]       // (x + y)^2 = 9
    [InlineData(1, 2, 1, 0, 0, -8)]       // not a square
    [InlineData(4, 4, 1, 4, 2, 1)]        // (2x + y + 1)^2 = 0
    public void Agrees_with_enumeration(int a, int b, int c, int d, int e, int f)
    {
        var (x, y) = Unknowns();
        (Condition[] Conditions, Func<int, int, bool> Allowed)[] sets =
        [
            ([], (_, _) => true),
            ([x > 0], (u, _) => u > 0),
            ([x >= -5, y <= 12], (u, v) => u >= -5 && v <= 12),
            ([x + y >= 3], (u, v) => u + v >= 3),
            ([y > 2, x < 0], (u, v) => v > 2 && u < 0),
        ];
        foreach (var (conditions, allowed) in sets)
        {
            var s = Solver.Solve([(a * x * x + b * x * y + c * y * y + d * x + e * y + f, 0)], [x, y], conditions);
            Assert.Equal(SolutionStatus.Complete, s.Status);
            var expected = new SortedSet<(int, int)>(from u in Enumerable.Range(-Limit, 2 * Limit + 1)
                                                     from v in Enumerable.Range(-Limit, 2 * Limit + 1)
                                                     where a * u * u + b * u * v + c * v * v + d * u + e * v + f == 0 && allowed(u, v)
                                                     select (u, v));
            Assert.Equal(expected, Members(s));
        }
    }

    [Fact]
    public void Far_bounds_start_the_family_there()
    {
        var (x, y) = Unknowns();
        // x >= 0 and x^2 >= 10^12: the first member is 10^6
        var s = Solver.Solve([(y, x * x)], [x, y], x >= 0, y >= ((Expression)10).Power(12));
        Assert.Equal(SolutionStatus.Complete, s.Status);
        Assert.Equal("x = 1000000, y = 1000000000000", s.Point.At(0).ToString());
        Assert.Throws<ArgumentException>(() => s.Point.At(-1));
    }
}
