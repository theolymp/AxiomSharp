using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Core.Solving;
using Xunit;

namespace AxiomSharp.Core.Tests;

/// <summary>Equations that need more than one inverse function: products, bounds of ranges, roots of squares and reciprocals.</summary>
public class SolverCaseTests
{
    private const int Samples = 200;
    private static readonly Rational Tiny = new(1, System.Numerics.BigInteger.Pow(10, 20));

    private static InequalityResult Solve(Expression f, VariableExpression x) => new Condition.Relation(f, RelationKind.Equal, 0).Solve(x);

    private static Rational Value(Expression f, VariableExpression x, Rational at) => f.Substitute(x.Name, Expression.Constant(at)).Evaluate(40);

    private static IEnumerable<Rational> Points(int seed, int low, int high)
    {
        var random = new Random(seed);
        for (int i = 0; i < Samples; i++)
        {
            Rational t = new(random.Next(low * 1000, high * 1000) * 2 + 1, 2000);
            yield return t;
        }
    }

    // every member of a family solves the equation, and in [low, high] the families are exactly the certified roots
    private static void SameRoots(Expression f, VariableExpression x, InequalityResult result, Rational low, Rational high)
    {
        var k = FunctionInversionParameter;
        bool nonNegative = result.Requirements.Length > 0;
        var random = new Random(100);
        var members = new List<Rational>();
        for (int i = 0; i < Samples; i++)
        {
            var family = result.Families[i % result.Families.Length];
            int index = random.Next(nonNegative ? 0 : -6, 7);
            var at = family.Substitute(k, Expression.Constant(new Rational(index)));
            Assert.True(Rational.Abs(f.Substitute(x.Name, at).Evaluate(50)) < Tiny, $"{f} at {at}");
        }

        foreach (var family in result.Families)
        {
            bool periodic = family.GetVariables().Contains(k);
            for (int index = periodic && !nonNegative ? -60 : 0; index <= (periodic ? 60 : 0); index++)
            {
                var value = family.Substitute(k, Expression.Constant(new Rational(index))).Evaluate(30);
                if (value >= low && value <= high && !members.Any(m => Rational.Abs(m - value) < Tiny))
                {
                    members.Add(value);
                }
            }
        }

        var certified = CertifiedRoots.Find(f, x, low, high);
        Assert.True(certified.IsComplete);
        var roots = certified.Roots.Select(r => r.Value).Order().ToList();
        members.Sort();
        Assert.Equal(roots.Count, members.Count);
        for (int i = 0; i < roots.Count; i++)
        {
            Assert.True(Rational.Abs(roots[i] - members[i]) < new Rational(1, 1_000_000_000), $"{roots[i].ToDouble()} / {members[i].ToDouble()}");
        }
    }

    private const string FunctionInversionParameter = "k";

    [Fact]
    public void Product_with_a_wave_is_the_union_of_its_factors()
    {
        var x = Var.New();
        var f = x * Expression.Sin(x);
        var s = Solve(f, x);
        // x = 0 lies in the family 2 k pi and is not listed again
        Assert.Equal("{2 * k * pi, pi + 2 * k * pi : k ∈ ℤ}", s.ToString());
        SameRoots(f, x, s, -20, 20);

        var g = (x - 1) * Expression.Sin(x);
        var t = Solve(g, x);
        Assert.Equal(3, t.Families.Length);
        SameRoots(g, x, t, -20, 20);

        var h = (Expression.Exp(x) - 2) * Expression.Cos(x);
        SameRoots(h, x, Solve(h, x), -20, 20);
    }

    [Fact]
    public void Product_with_a_factor_that_is_not_defined_everywhere_is_refused()
    {
        var x = Var.New();
        // ln x sin x is not defined at x <= 0, where sin x has zeros as well
        Assert.Throws<NotSupportedException>(() => Solve(Expression.Log(x) * Expression.Sin(x), x));
        Assert.Throws<NotSupportedException>(() => Solve(Expression.Sqrt(x) * Expression.Sin(x), x));
    }

    [Fact]
    public void A_value_outside_the_range_has_no_solution()
    {
        var x = Var.New();
        foreach (var f in new[]
                 {
                     Expression.Function(KnownFunctions.Erf, x) - 1, Expression.Function(KnownFunctions.Erf, x) + 1,
                     Expression.Function(KnownFunctions.Tanh, x) - 1, 3 * Expression.Function(KnownFunctions.Erf, x * x) - 4,
                     Expression.Exp(1 / x) - 1, Expression.Sin(1 / (x * x)) - 2,
                 })
        {
            Assert.True(Solve(f, x).Solution.IsEmpty, f.ToString());
            Assert.All(Points(7, -4, 4), t => Assert.NotEqual(0, Value(f, x, t).Numerator.Sign));
        }

        var solved = new EquationSolver().Solve(Expression.Function(KnownFunctions.Erf, x) - 1, x);
        Assert.True(solved.IsComplete && solved.IsExact);
        // erf(x) = 1/2 has a solution that has no closed form: no empty set
        Assert.False(Solve(Expression.Function(KnownFunctions.Erf, x) - (Expression)1 / 2, x).Solution.IsEmpty);
    }

    [Fact]
    public void Exponential_of_a_reciprocal()
    {
        var x = Var.New();
        var f = Expression.Exp(1 / x) - 2;
        var point = Solve(f, x).Solution.Intervals.Single().Lower!;
        // x = 1 / ln 2
        Assert.Equal(1 / Math.Log(2), point.EvaluateDouble(), 1e-12);
        Assert.True(Rational.Abs(f.Substitute(x.Name, point).Evaluate(50)) < Tiny);
    }

    [Fact]
    public void Root_of_a_square_is_a_condition()
    {
        var x = Var.New();
        foreach (var (f, set) in new (Expression, string)[]
                 {
                     (Expression.Sqrt(x * x) - x, "[0, ∞)"),
                     (Expression.Sqrt(Expression.Pow(x, 2)) + x, "(-∞, 0]"),
                 })
        {
            var s = Solve(f, x);
            Assert.Equal(set, s.ToString());
            Assert.All(Points(11, -10, 10), t => Assert.Equal(s.Contains(t), Value(f, x, t).IsZero));
        }
    }

    [Fact]
    public void Wave_of_a_reciprocal_square()
    {
        var x = Var.New();
        foreach (var f in new[]
                 {
                     Expression.Sin(1 / (x * x)), Expression.Cos(1 / (x * x)) - (Expression)1 / 3,
                     Expression.Sin(3 / (x * x)) - (Expression)1 / 2, Expression.Cos(-1 / (2 * x * x)),
                 })
        {
            var s = Solve(f, x);
            Assert.NotEmpty(s.Families);
            // the solutions accumulate at 0, so the comparison stays away from it
            SameRoots(f, x, s, new Rational(1, 5), 5);
            SameRoots(f, x, s, -5, new Rational(-1, 5));
        }
    }

    [Fact]
    public void Arccosine_of_a_quotient_is_positive_everywhere()
    {
        var x = Var.New();
        var f = Expression.Function(KnownFunctions.Acos, x / (1 + x * x));
        var s = InequalitySolver.Solve(f, InequalityKind.Greater, 0, x);
        Assert.True(s.Solution.IsAll);
        Assert.All(Points(13, -100, 100), t => Assert.Equal(1, Value(f, x, t).Numerator.Sign));

        // arccos((x + 1)/2) > 0 on [-3, 1)
        var g = Expression.Function(KnownFunctions.Acos, (x + 1) / 2);
        var t2 = InequalitySolver.Solve(g, InequalityKind.Greater, 0, x);
        Assert.Equal("[-3, 1)", t2.ToString());
        Assert.Equal("[-3, 1]", InequalitySolver.Solve(g, InequalityKind.GreaterOrEqual, 0, x).ToString());
    }
}
