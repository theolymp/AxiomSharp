using AxiomSharp.Control;
using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Control.Tests;

public class StabilityConditionTests
{
    private static readonly VariableExpression S = Expression.Variable("s");
    private static readonly VariableExpression A = Expression.Variable("a");
    private static readonly VariableExpression B = Expression.Variable("b");
    private static readonly VariableExpression C = Expression.Variable("c");

    [Fact]
    public void CubicWithThreeParameters()
    {
        // s^3 + a s^2 + b s + c is stable iff a > 0, ab - c > 0 and c > 0 (Routh column 1, a, (ab - c)/a, c).
        var result = Routh.StabilityConditions(S * S * S + A * S * S + B * S + C, S);
        Assert.Equal(3, result.Degree);
        Assert.Equal(3, result.Inequalities.Length);
        for (int a = -2; a <= 3; a++)
        {
            for (int b = -2; b <= 3; b++)
            {
                for (int c = -2; c <= 7; c++)
                {
                    Assert.Equal(a > 0 && c > 0 && a * b > c, result.Condition.Holds(("a", a), ("b", b), ("c", c)));
                }
            }
        }
    }

    [Fact]
    public void PiControllerOfASecondOrderPlant()
    {
        // 1/((s+1)(s+2)) with (p s + i)/s in unity feedback: s^3 + 3 s^2 + (2 + p) s + i, stable iff i > 0 and 3 (2 + p) > i.
        var p = Expression.Variable("p");
        var i = Expression.Variable("i");
        var condition = Routh.StabilityConditions(S * (S + 1) * (S + 2) + p * S + i, S).Condition;
        for (int kp = -4; kp <= 4; kp++)
        {
            for (int ki = -3; ki <= 20; ki++)
            {
                Assert.Equal(ki > 0 && 3 * (2 + kp) > ki, condition.Holds(("p", kp), ("i", ki)));
            }
        }
    }

    [Fact]
    public void LeadingCoefficientOfEitherSign()
    {
        // a s^2 + b s + c with a != 0 is stable iff a, b, c have the same sign (both roots left: sum -b/a < 0, product c/a > 0).
        var condition = Routh.StabilityConditions(A * S * S + B * S + C, S).Condition;
        for (int a = -2; a <= 2; a++)
        {
            for (int b = -2; b <= 2; b++)
            {
                for (int c = -2; c <= 2; c++)
                {
                    bool expected = a != 0 && Math.Sign(b) == Math.Sign(a) && Math.Sign(c) == Math.Sign(a);
                    Assert.Equal(expected, condition.Holds(("a", a), ("b", b), ("c", c)));
                }
            }
        }
    }

    [Fact]
    public void QuarticAgreesWithTheNumericArray()
    {
        // The numeric Routh test builds an array, not determinants: an independent decision at every grid point.
        var condition = Routh.StabilityConditions(S.Power(4) + 3 * S.Power(3) + A * S * S + 2 * S + B, S).Condition;
        for (int a = -1; a <= 6; a++)
        {
            for (int b = -1; b <= 4; b++)
            {
                var stable = Routh.Analyze(Polynomial.Of(b, 2, a, 3, 1)).IsStable;
                Assert.Equal(stable, condition.Holds(("a", a), ("b", b)));
            }
        }
    }

    [Fact]
    public void OneParameterAgreesWithTheStabilityRange()
    {
        // s^3 + 3 s^2 + 2 s + k is stable for 0 < k < 6 (array: (6 - k)/3 > 0 and k > 0).
        var k = Expression.Variable("k");
        var p = S * S * S + 3 * S * S + 2 * S + k;
        var condition = Routh.StabilityConditions(p, S).Condition;
        var range = Routh.StabilityRange(p, S, k);
        foreach (var v in new Rational[] { -1, 0, new(1, 100), 3, new(599, 100), 6, 7 })
        {
            Assert.Equal(v > 0 && v < 6, condition.Holds(("k", v)));
            Assert.Equal(range.Contains(v), condition.Holds(("k", v)));
        }
    }

    [Fact]
    public void ConstantSignsAndImpossibleCases()
    {
        // -s - a has the root -a
        var negative = Routh.StabilityConditions(-S - A, S).Condition;
        Assert.True(negative.Holds(("a", 1)));
        Assert.False(negative.Holds(("a", -1)));

        // s^2 + a has no damping: never asymptotically stable
        var never = Routh.StabilityConditions(S * S + A, S);
        Assert.Equal(Condition.False, never.Condition);
        Assert.Contains(Condition.False, never.Inequalities);

        // without parameters the condition is a constant
        Assert.Equal(Condition.True, Routh.StabilityConditions((S + 1) * (S + 2), S).Condition);
        Assert.Equal(Condition.False, Routh.StabilityConditions((S - 1) * (S + 2), S).Condition);
    }

    [Fact]
    public void RejectsWhatIsNotAPolynomial()
    {
        Assert.Throws<ArgumentException>(() => Routh.StabilityConditions(S + 1 / A, S));
        Assert.Throws<ArgumentException>(() => Routh.StabilityConditions(Fn.Sin(A) * S + 1, S));
        Assert.Throws<ArgumentException>(() => Routh.StabilityConditions(A - A, S));
        Assert.Throws<NotSupportedException>(() => Routh.StabilityConditions(S.Power(13) + A, S));
    }
}
