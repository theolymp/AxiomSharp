using AxiomSharp.LinearAlgebra;
using LaMatrix = AxiomSharp.LinearAlgebra.Matrix;
using LaVector = AxiomSharp.LinearAlgebra.Vector;

namespace AxiomSharp.AlgebraicStructures.Tests;

public class ParametricLinearAlgebraTests
{
    private static readonly Expression A = Expression.Variable("a");
    private static readonly Expression B = Expression.Variable("b");
    private static Expression C(int n) => Expression.Constant(new Rational(n));

    [Fact]
    public void RankCasesWithTwoParameters()
    {
        // det [[a,1,1],[1,b,1],[1,1,1]] = ab - a - b + 1 = (a - 1)(b - 1); all 2x2 minors vanish only for a = b = 1
        // (minors such as a - 1 and b - 1 from rows/columns {1,3}, {2,3}); the entries 1 never vanish, so rank >= 1.
        var m = new LaMatrix(new[,] { { A, C(1), C(1) }, { C(1), B, C(1) }, { C(1), C(1), C(1) } });
        var cases = ParametricLinearAlgebra.RankCases(m, "a", "b");
        Assert.Equal([3, 2, 1], cases.Select(c => c.Rank));
        Assert.Empty(cases[0].Equations);
        Assert.Single(cases[1].Equations);   // (a - 1)(b - 1) = 0
        Assert.Equal(2, cases[2].Equations.Count);   // a - 1 = 0, b - 1 = 0
        // independent check: the rank at sample points by exact elimination
        foreach (var (a, b) in new[] { (0, 0), (1, 5), (7, 1), (1, 1), (2, 3) })
        {
            var at = new Dictionary<string, Rational> { ["a"] = a, ["b"] = b };
            var numeric = new LaMatrix(new[,] { { C(a), C(1), C(1) }, { C(1), C(b), C(1) }, { C(1), C(1), C(1) } });
            int expected = LinearSystems.Rank(numeric);
            var cell = Assert.Single(cases, c => c.Contains(("a", a), ("b", b)));
            Assert.Equal(expected, cell.Rank);
        }
    }

    [Fact]
    public void SolveCasesWithTwoParameters()
    {
        // [[a, 1], [1, a]] x = (1, b): unique for a^2 != 1; a = 1: solvable iff b = 1; a = -1: solvable iff b = -1
        // (minors of (A|b): a^2 - 1, ab - 1, b - a)
        var m = new LaMatrix(new[,] { { A, C(1) }, { C(1), A } });
        var rhs = new LaVector(C(1), B);
        var cases = ParametricLinearAlgebra.SolveCases(m, rhs, "a", "b");
        LinearSystemKind KindAt(int a, int b) => Assert.Single(cases, c => c.Contains(("a", a), ("b", b))).Kind;
        Assert.Equal(LinearSystemKind.Unique, KindAt(0, 7));
        Assert.Equal(LinearSystemKind.Unique, KindAt(2, -1));
        Assert.Equal(LinearSystemKind.Infinite, KindAt(1, 1));
        Assert.Equal(LinearSystemKind.Infinite, KindAt(-1, -1));
        Assert.Equal(LinearSystemKind.Inconsistent, KindAt(1, 2));
        Assert.Equal(LinearSystemKind.Inconsistent, KindAt(-1, 1));
        Assert.Equal(3, cases.Select(c => c.Kind).Distinct().Count());
    }
}
