using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Core.Solving;
using Xunit;

namespace AxiomSharp.Tests;

/// <summary>The empty set only with a proof; step functions, absolute values and periodic functions of a reciprocal.</summary>
public class PiecewiseConditionTests
{
    [Fact]
    public void PeriodicFunctionsOfAReciprocalGiveFamilies()
    {
        var x = Var.New();
        Condition[] conditions =
        [
            Fn.Sin(1 / x).EqualTo(0), Fn.Cos(1 / x).EqualTo(0), Fn.Sin(1 / x).EqualTo(1), Fn.Tan(1 / x).EqualTo(1),
            Fn.Sin(1 / (x - 1)).EqualTo(0), Fn.Cos(1 / x).EqualTo(1),
        ];
        foreach (var condition in conditions)
        {
            var found = condition.Solve(x);
            Assert.NotEmpty(found.Families);
            var q = (Condition.Relation)condition;
            foreach (var family in found.Families)
            {
                foreach (int k in new[] { -3, -1, 1, 2 })
                {
                    var root = family.Substitute("k", Expression.Constant(new Rational(k)));
                    var residual = q.Left.Substitute("x", root).Evaluate(30) - q.Right.Evaluate(30);
                    Assert.True(Rational.Abs(residual) < new Rational(1, 1_000_000_000), $"{condition} at {root}");
                }
            }
        }

        // sin(1/x) = 0 is x = 1/(k pi): there is no x for k = 0
        Assert.Contains("k ≠ 0", Assert.Single(Fn.Sin(1 / x).EqualTo(0).Solve(x).Requirements.Select(r => r.Condition.ToString()), c => c!.Contains('≠'))!);
    }

    [Fact]
    public void StepFunctionsComparedWithANumberGiveIntervals()
    {
        var x = Var.New();
        string Set(Condition c) => c.Solve(x).Solution.ToString();
        Assert.Equal("[2, 3)", Set(Fn.Floor(x).EqualTo(2)));
        Assert.Equal("∅", Set(Fn.Floor(x).EqualTo(new Rational(5, 2))));
        Assert.Equal("(1, 2]", Set(Fn.Ceiling(x).EqualTo(2)));
        Assert.Equal("(0, ∞)", Set(Fn.Sign(x).EqualTo(1)));
        Assert.Equal("{0}", Set(Fn.Sign(x).EqualTo(0)));
        Assert.Equal("[2, 3)", Set((Fn.Floor(x) + 1).EqualTo(3)));
        // every integer: no union of finitely many intervals
        Assert.Throws<NotSupportedException>(() => Fn.Floor(x).EqualTo(x).Solve(x));
    }

    [Fact]
    public void CasesOfAnAbsoluteValueKeepWholeIntervals()
    {
        var x = Var.New();
        string Set(Condition c) => c.Solve(x).Solution.ToString();
        Assert.Equal("[0, ∞)", Set(Fn.Abs(x).EqualTo(x)));
        Assert.Equal("[1, ∞)", Set(Fn.Abs(x - 1).EqualTo(x - 1)));
        Assert.Equal("(-∞, 0]", Set(Fn.Abs(x).EqualTo(-x)));
        // the two distances from 0 and 1 add up to 1 exactly between them
        Assert.Equal("[0, 1]", Set((Fn.Abs(x) + Fn.Abs(x - 1)).EqualTo(1)));
    }

    [Fact]
    public void BoundedFunctionsAndUnknownSets()
    {
        var x = Var.New();
        Assert.True((Fn.Tanh(x) < 1).Solve(x).Solution.IsAll);
        Assert.True((Fn.Erf(x) < 1).Solve(x).Solution.IsAll);
        Assert.True((Fn.Erf(x) >= 1).Solve(x).Solution.IsEmpty);
        // complex roots are not part of a real solution set
        Assert.True((x * x + 1).EqualTo(0).Solve(x).Solution.IsEmpty);
        // no method decides it: not the empty set
        Assert.Throws<NotSupportedException>(() => Fn.Floor(x).EqualTo(x / 2).Solve(x));
        Assert.Null(Fn.Floor(x).EqualTo(x / 2).ToIntervals(x));
        Assert.Equal("[0, ∞)", Fn.Abs(x).EqualTo(x).ToIntervals(x)!.ToString());
    }

    [Fact]
    public void RandomConditionsHoldExactlyOnTheirSolutionSet()
    {
        var x = Var.New();
        var random = new Random(9301);
        Expression Number() => Expression.Constant(new Rational(random.Next(-4, 5), random.Next(1, 3)));
        Expression Line() => (random.Next(3) == 0 ? -x : (Expression)x) + Number();
        Expression Term() => random.Next(6) switch
        {
            0 => Fn.Floor(Line()),
            1 => Fn.Ceiling(Line()),
            2 => Fn.Sign(Line()),
            3 => Fn.Abs(Line()),
            4 => Line() * Line(),
            _ => Line(),
        };

        // all jumps, kinks and roots of these terms lie on or near this grid
        var samples = Enumerable.Range(-96, 193).Select(i => new Rational(i, 8)).ToList();
        int solved = 0, sets = 0;
        var wrong = new List<string>();
        for (int i = 0; i < 200; i++)
        {
            var left = random.Next(3) == 0 ? Term() + Term() : Term();
            var right = random.Next(2) == 0 ? Number() : Term();
            var kind = (RelationKind)Enum.GetValues<RelationKind>().GetValue(random.Next(5))!;
            var condition = new Condition.Relation(left, kind, right);
            IntervalSet set;
            try { set = condition.Solve(x).Solution; }
            catch (NotSupportedException) { continue; }

            solved++;
            if (!set.IsEmpty)
            {
                sets++;
            }

            foreach (var at in samples)
            {
                if (set.Contains(at) != condition.Holds(new Dictionary<string, Rational> { ["x"] = at }))
                {
                    wrong.Add($"{condition} at {at}: answer {set}");
                    break;
                }
            }
        }

        Assert.True(wrong.Count == 0, $"{wrong.Count} of {solved}:\n{string.Join("\n", wrong.Take(15))}");
        Assert.True(solved >= 100 && sets >= 50, $"solved {solved}, non-empty {sets}");
    }
}
