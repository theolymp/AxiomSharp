using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Core.Solving;
using Xunit;

namespace AxiomSharp.Tests;

/// <summary>Inverse functions whose domain is bounded or half-bounded, or whose values tend to a limit: the domain is part
/// of the answer and needs no extra inequality. Expected sets follow from the monotony and the range of each function.</summary>
public class BoundedDomainInequalityTests
{
    private static string Positive(Expression f, VariableExpression x, InequalityKind kind = InequalityKind.Greater)
        => InequalitySolver.Solve(f, kind, Expression.Constant(Rational.Zero), x).ToString();

    [Fact]
    public void ZeroAtTheEndOfTheDomain()
    {
        var x = Var.New();
        // arcosh rises from arcosh 1 = 0, arsech falls to arsech 1 = 0, arccos falls from pi to arccos 1 = 0
        Assert.Equal("(1, ∞)", Positive(Fn.Acosh(x), x));
        Assert.Equal("[1, ∞)", Positive(Fn.Acosh(x), x, InequalityKind.GreaterOrEqual));
        Assert.Equal("(0, 1)", Positive(Fn.Asech(x), x));
        Assert.Equal("[-1, 1)", Positive(Fn.Acos(x), x));
        Assert.Equal("[-1, 1]", Positive(Fn.Acos(x), x, InequalityKind.GreaterOrEqual));
    }

    [Fact]
    public void LimitValueAtTheOtherEndOfTheDomain()
    {
        var x = Var.New();
        // arccos(-1) = pi and arcsin 1 = pi/2 are the largest values
        Assert.Equal("(-1, 1]", Positive(Fn.Acos(x) - Expression.Pi, x, InequalityKind.Less));
        Assert.Equal("[-1, 1)", Positive(Fn.Asin(x) - Expression.Pi / 2, x, InequalityKind.Less));
    }

    [Fact]
    public void InverseHyperbolicsThatTendToZero()
    {
        var x = Var.New();
        // arcsch x and arcoth x have the sign of x; arcoth is defined outside [-1, 1]
        Assert.Equal("(0, ∞)", Positive(Fn.Acsch(x), x));
        Assert.Equal("(1, ∞)", Positive(Fn.Acoth(x), x));
    }

    [Fact]
    public void ArcschAgainstAConstant()
    {
        var x = Var.New();
        // arcsch x + 1 > 0 for x > 0 and for x < -csch 1 = -0.8509181282...
        var set = InequalitySolver.Solve(Fn.Acsch(x) + Expression.Constant(Rational.One), InequalityKind.Greater, Expression.Constant(Rational.Zero), x);
        Assert.Equal(2, set.Solution.Intervals.Length);
        Assert.Equal(-0.8509181282393215, set.Solution.Intervals[0].Upper!.Evaluate(20).ToDouble(), 12);
        Assert.Equal("0", set.Solution.Intervals[1].Lower!.ToString());

        // 2 arcsch x > 1 for 0 < x < csch(1/2) = 1.9190347513...
        set = InequalitySolver.Solve(Expression.Constant(2) * Fn.Acsch(x), InequalityKind.Greater, Expression.Constant(Rational.One), x);
        var only = Assert.Single(set.Solution.Intervals);
        Assert.Equal(1.9190347513349437, only.Upper!.Evaluate(20).ToDouble(), 12);
    }

    [Fact]
    public void ProblemsUseTheDomain()
    {
        var x = Var.New();
        var solution = new Problem().Require(Fn.Acosh(x) > Expression.Constant(Rational.Zero)).Find(VariableList.Of(x)).Solve();
        Assert.Equal(SolutionStatus.Complete, solution.Status);
        Assert.Contains("(1, ∞)", solution.ToString());
    }
}
