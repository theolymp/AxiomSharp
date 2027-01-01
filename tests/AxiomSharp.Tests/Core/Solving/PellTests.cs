using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.Solving;
using Xunit;

namespace AxiomSharp.Tests.Core.Solving;

/// <summary>$ax^2 - cy^2 = n$ in integers: all solutions as families.</summary>
public class PellTests
{
    private static (VariableExpression X, VariableExpression Y) Unknowns()
    {
        var scope = new SymbolScope();
        scope.Integer(out var x);
        scope.Integer(out var y);
        return (x, y);
    }

    // all members with |x|, |y| <= limit; the test fails if two families share a member
    private static List<(int, int)> Members(ProblemSolution s, int limit)
    {
        var found = new List<(int, int)>();
        foreach (var p in s.Points)
        {
            foreach (int k in p.Parameters.IsEmpty ? [0] : Enumerable.Range(-12, 25))
            {
                if (!p.Parameters.IsEmpty && !p.Parameters[0].Domain.Contains(k))
                {
                    continue;
                }

                var (x, y) = p.Parameters.IsEmpty ? p : p.At(k);
                if (Math.Abs(x.Evaluate().ToDouble()) <= limit && Math.Abs(y.Evaluate().ToDouble()) <= limit)
                {
                    found.Add(((int)x.Evaluate().ToDouble(), (int)y.Evaluate().ToDouble()));
                }
            }
        }

        found.Sort();
        return found;
    }

    private static List<(int, int)> Enumerate(int a, int c, int n, Func<int, int, bool> allowed, int limit)
        => [.. from x in Enumerable.Range(-limit, 2 * limit + 1)
               from y in Enumerable.Range(-limit, 2 * limit + 1)
               where a * x * x - c * y * y == n && allowed(x, y) select (x, y)];

    [Fact]
    public void Formula_and_members()
    {
        var (x, y) = Unknowns();
        var s = Solver.Solve([(x * x - 2 * y * y, 1)], [x, y], x > 0, y > 0);
        Assert.Equal((SolutionMethod.PellEquation, SolutionStatus.Complete), (s.Method, s.Status));
        Assert.Equal(["x = 3, y = 2", "x = 17, y = 12", "x = 99, y = 70"], Enumerable.Range(0, 3).Select(k => s.Point.At(k).ToString()));
        Assert.Throws<ArgumentException>(() => s.Point.At(-1));
        Assert.Throws<ArgumentException>(() => s.Point.At());
        // the formula gives the same numbers
        var k = s.Point.Parameters[0];
        Assert.Equal(99, s.Point[x].Substitute(k, 2).Evaluate().ToDouble(), 9);
        Assert.Equal(70, s.Point[y].Substitute(k, 2).Evaluate().ToDouble(), 9);
    }

    [Theory]
    [InlineData(1, 2, 1)]
    [InlineData(1, 2, 7)]
    [InlineData(1, 2, -1)]
    [InlineData(1, 10, 9)]
    [InlineData(1, 5, 4)]
    [InlineData(1, 3, -11)]
    [InlineData(2, 3, 5)]
    [InlineData(3, 2, 1)]
    [InlineData(6, 2, 4)]
    [InlineData(1, 7, 18)]
    [InlineData(1, 34, -1)]
    [InlineData(1, 7, 0)]
    public void Agrees_with_enumeration(int a, int c, int n)
    {
        var (x, y) = Unknowns();
        const int limit = 400;
        (Condition[], Func<int, int, bool>)[] cases =
        [
            ([], (_, _) => true),
            ([x > 0, y >= 0], (u, v) => u > 0 && v >= 0),
            ([x >= -20, y > 3], (u, v) => u >= -20 && v > 3),
            ([x + y > 5], (u, v) => u + v > 5),
            ([x - 2 * y <= 4, y >= -50, y <= 60], (u, v) => u - 2 * v <= 4 && v >= -50 && v <= 60),
        ];
        foreach (var (conditions, allowed) in cases)
        {
            var s = Solver.Solve([(a * x * x - c * y * y, n)], [x, y], conditions);
            Assert.Equal(SolutionStatus.Complete, s.Status);
            Assert.Equal(Enumerate(a, c, n, allowed, limit), Members(s, limit));
        }
    }

    [Theory]
    [InlineData(1, 1, -1, 0, 0, -1)]         // Fibonacci numbers
    [InlineData(1, 1, -1, 0, 0, 1)]
    [InlineData(1, 4, 1, 0, 0, 3)]
    [InlineData(-2, 3, 1, 0, 0, 7)]
    [InlineData(1, 0, -2, 2, 0, 0)]          // whole centre
    [InlineData(1, 0, -2, 1, 1, 0)]
    [InlineData(1, 0, -3, 1, -3, 0)]
    [InlineData(1, 0, -2, 1, 0, 0)]          // triangular numbers that are squares, x(x + 1) = 2y^2
    [InlineData(1, 3, 1, 2, -1, -5)]
    [InlineData(2, 1, -3, 5, 1, -4)]         // square discriminant: divisors
    [InlineData(3, 2, -5, 1, 4, -5)]
    [InlineData(2, 0, -5, 3, 1, -10)]
    [InlineData(3, 7, 1, -2, 5, 4)]
    [InlineData(1, 1, -9, 0, 0, -1)]
    [InlineData(1, 1, -3, 1, 2, -3)]
    [InlineData(1, 1, -1, 1, 0, -4)]
    public void General_equation_agrees_with_enumeration(int a, int b, int c, int d, int e, int f)
    {
        var (x, y) = Unknowns();
        const int limit = 300;
        (Condition[], Func<int, int, bool>)[] cases =
        [
            ([], (_, _) => true),
            ([x > 0, y > 0], (u, v) => u > 0 && v > 0),
            ([x + 2 * y >= -7, x <= 90], (u, v) => u + 2 * v >= -7 && u <= 90),
        ];
        foreach (var (conditions, allowed) in cases)
        {
            var s = Solver.Solve(a * x * x + b * x * y + c * y * y + d * x + e * y + f, [x, y]);
            if (conditions.Length > 0)
            {
                s = Solver.Solve([(a * x * x + b * x * y + c * y * y + d * x + e * y + f, 0)], [x, y], conditions);
            }

            Assert.Equal(SolutionStatus.Complete, s.Status);
            var expected = from u in Enumerable.Range(-limit, 2 * limit + 1)
                           from v in Enumerable.Range(-limit, 2 * limit + 1)
                           where a * u * u + b * u * v + c * v * v + d * u + e * v + f == 0 && allowed(u, v)
                           select (u, v);
            Assert.Equal(expected, Members(s, limit));
            foreach (var p in s.Points.Where(p => p.Parameters.Length == 1))       // formula against exact member
            {
                Assert.Equal(p.At(1)[x].Evaluate().ToDouble(), p[x].Substitute(p.Parameters[0], 1).Evaluate().ToDouble(), 6);
            }
        }
    }

    [Fact]
    public void Odd_mixed_term_gives_one_family()
    {
        // x^2 + xy - y^2 = 1 in positive integers: neighbouring Fibonacci numbers, unit (3 + sqrt 5)/2
        var (x, y) = Unknowns();
        var s = Solver.Solve([(x * x + x * y - y * y, 1)], [x, y], x > 0, y > 0);
        Assert.Equal(["x = 1, y = 1", "x = 2, y = 3", "x = 5, y = 8", "x = 13, y = 21"], Enumerable.Range(0, 4).Select(k => s.Point.At(k).ToString()));
        // discriminant 37: the least unit 73 + 12 sqrt 37 is not a cube of a half unit
        Assert.Equal(SolutionStatus.Complete, Solver.Solve(x * x + x * y - 9 * y * y - 1, x, y).Status);
    }

    [Fact]
    public void Large_least_solution()
    {
        // the least solution for D = 61 is known to be (1766319049, 226153980)
        var (x, y) = Unknowns();
        var s = Solver.Solve([(x * x - 61 * y * y, 1)], [x, y], x > 1, y > 0);
        Assert.Equal("x = 1766319049, y = 226153980", s.Point.At(0).ToString());
    }

    [Fact]
    public void Parameters_of_linear_equations()
    {
        var (x, y) = Unknowns();
        var p = Solver.Solve([(3 * x + 5 * y, 1)], [x, y]).Point;
        for (int t = -2; t <= 2; t++)
        {
            var (u, v) = p.At(t);
            Assert.Equal("1", (3 * u + 5 * v).Simplify().ToString());
        }
    }
}
