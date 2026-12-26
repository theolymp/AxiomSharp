#nullable enable

using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Core.Solving;
using Xunit;

namespace AxiomSharp.Tests.Core.Solving;

/// <summary>Two sines or cosines of equal amplitude in different linear arguments.</summary>
public class TwoWaveEquationTests
{
    private static readonly Expression X = Expression.Variable("x");
    private static readonly Rational Tol = new(1, 1_000_000_000_000_000_000L);

    public static TheoryData<string> Cases => ["shifted double", "cosines", "sine and cosine", "irrational", "opposite"];

    private static Expression Equation(string name) => name switch
    {
        "shifted double" => Fn.Sin(2 * (X + 1)) + Fn.Sin(X),
        "cosines" => Fn.Cos(X + 1) + Fn.Cos(3 * X),
        "sine and cosine" => Fn.Sin(X + 1) - Fn.Cos(2 * X),
        "irrational" => Fn.Sin(X) - Fn.Sin(Fn.Sqrt(2) * X),
        _ => 3 * Fn.Cos(2 * X + 1) + 3 * Fn.Sin(X),
    };

    [Theory]
    [MemberData(nameof(Cases))]
    public void EveryFamilyMemberIsARoot(string name)
    {
        var f = Equation(name);
        var result = new EquationSolver().Solve(f, "x");
        Assert.True(result.IsExact);
        Assert.Equal(2, result.Solutions.Length);
        foreach (var k in new[] { -3, 0, 1, 4 })
        {
            var at = EvaluationContext.Empty.WithDigits(40).With("k", new Rational(k));
            foreach (var s in result.Solutions)
            {
                Assert.True(Rational.Abs(f.Evaluate(at.With("x", s.Evaluate(at)))) < Tol, $"{s} at k = {k}");
            }
        }
    }

    [Fact]
    public void TheFamiliesAreComplete()
    {
        // sin(2x + 2) = sin(-x): 2x + 2 = -x + 2k pi or 2x + 2 = pi + x + 2k pi, so x = (2k pi - 2)/3 and x = pi - 2 + 2k pi
        var result = new EquationSolver().Solve(Equation("shifted double"), "x");
        var at = EvaluationContext.Empty.WithDigits(40).With("k", Rational.One);
        var pi = RationalMath.Pi(40);
        var values = result.Solutions.Select(s => s.Evaluate(at)).ToList();
        Assert.Contains(values, v => Rational.Abs(v - (2 * pi - 2) / 3) < Tol);
        Assert.Contains(values, v => Rational.Abs(v - (3 * pi - 2)) < Tol);
    }

    [Fact]
    public void AConstantDifferenceHasNoRoot()
    {
        // sin(x + 1) = sin(x) only if x + 1 = pi - x + 2k pi: one family, the other branch is 1 = 2k pi
        var f = Fn.Sin(X + 1) - Fn.Sin(X);
        var result = new EquationSolver().Solve(f, "x");
        var at = EvaluationContext.Empty.WithDigits(40).With("k", Rational.One);
        var only = Assert.Single(result.Solutions);
        Assert.True(Rational.Abs(f.Evaluate(at.With("x", only.Evaluate(at)))) < Tol);
    }
}
