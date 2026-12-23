using AxiomSharp.Control;
using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Core.Solving;

namespace AxiomSharp.Control.Tests;

public class RouthTests
{
    private static readonly VariableExpression S = Expression.Variable("s");
    private static readonly VariableExpression K = Expression.Variable("K");

    [Fact]
    public void QuarticWithTwoRightHalfPlaneRoots()
    {
        // s^4+2s^3+3s^2+4s+5. Rows: [1 3 5], [2 4], [(2*3-1*4)/2=1, (2*5-0)/2=5], [(1*4-2*5)/1=-6], [5].
        // First column 1, 2, 1, -6, 5 has two sign changes: two roots in the right half plane.
        var r = Routh.Analyze(Polynomial.Of(5, 4, 3, 2, 1));
        Assert.Equal(2, r.SignChanges);
        Assert.Equal(2, r.RightHalfPlaneRoots);
        Assert.Equal(0, r.ImaginaryAxisRoots);
        Assert.Equal(2, r.LeftHalfPlaneRoots);
        Assert.False(r.IsStable);
        Assert.Equal(-6, r.FirstColumn[3].Evaluate(new Dictionary<string, Rational>()));
    }

    [Fact]
    public void StablePolynomial()
    {
        // (s+1)(s+2)(s+3) = s^3+6s^2+11s+6: rows [1 11], [6 6], [(66-6)/6=10], [6]
        var r = Routh.Analyze(Polynomial.Of(6, 11, 6, 1));
        Assert.True(r.IsStable);
        Assert.Equal(3, r.LeftHalfPlaneRoots);
    }

    [Fact]
    public void NegativeLeadingCoefficientIsNormalized()
    {
        Assert.True(Routh.Analyze(Polynomial.Of(-2, -3, -1)).IsStable);   // -(s+1)(s+2)
    }

    [Fact]
    public void ZeroRowGivesImaginaryRoots()
    {
        // s^3+s^2+4s+4 = (s+1)(s^2+4). Rows: [1 4], [1 4], [(4-4)/1 = 0 -> zero row], auxiliary s^2+4, derivative 2s: [2], [4].
        // No sign change, the auxiliary polynomial has degree 2: the roots +-2i lie on the axis.
        var r = Routh.Analyze(Polynomial.Of(4, 4, 1, 1));
        Assert.Equal(0, r.RightHalfPlaneRoots);
        Assert.Equal(2, r.ImaginaryAxisRoots);
        Assert.Equal(1, r.LeftHalfPlaneRoots);
        Assert.False(r.IsStable);
        Assert.Equal(Polynomial.Of(4, 0, 1), r.AuxiliaryPolynomial);
    }

    [Fact]
    public void RepeatedImaginaryRoots()
    {
        // (s^2+1)^2 = s^4+2s^2+1: four roots on the axis (+-i twice)
        var r = Routh.Analyze(Polynomial.Of(1, 0, 2, 0, 1));
        Assert.Equal(4, r.ImaginaryAxisRoots);
        Assert.Equal(0, r.RightHalfPlaneRoots);
    }

    [Fact]
    public void RootAtTheOrigin()
    {
        // s(s+1)(s+2) = s^3+3s^2+2s: the last row is zero, the auxiliary polynomial 2s has the root 0
        var r = Routh.Analyze(Polynomial.Of(0, 2, 3, 1));
        Assert.Equal(1, r.ImaginaryAxisRoots);
        Assert.Equal(0, r.RightHalfPlaneRoots);
        Assert.False(r.IsStable);
    }

    [Fact]
    public void ZeroPivotUsesEpsilon()
    {
        // s^5+2s^4+2s^3+4s^2+11s+10: rows [1 2 11], [2 4 10], [0 6] -> eps, [4-12/eps, 10], [6 + O(eps)], [10].
        // First column signs + + + - + +: two sign changes, so two roots in the right half plane.
        var r = Routh.Analyze(Polynomial.Of(10, 11, 4, 2, 2, 1));
        Assert.True(r.UsedEpsilon);
        Assert.Equal(2, r.RightHalfPlaneRoots);
        Assert.False(r.IsStable);
    }

    [Fact]
    public void AgreesWithTheRootsOfRandomLookingPolynomials()
    {
        // count the right-half-plane roots independently with the exact root finder
        foreach (var c in new[] { new Rational[] { 3, 1, 4, 1, 5 }, [2, -3, 1], [6, 5, 1, 7, 2, 1], [1, 2, 3, 4, 5, 6, 7] })
        {
            var p = Polynomial.Of(c);
            var expected = PolynomialRoots.Roots(c).Count(x => x.Real.IsPositive);
            var r = Routh.Analyze(p);
            if (r.ImaginaryAxisRoots == 0)
            {
                Assert.Equal(expected, r.RightHalfPlaneRoots);
            }
        }
    }

    [Fact]
    public void CountsAgreeWithKnownFactorisations()
    {
        // factor, roots in the right half plane, on the axis, in the left half plane (read off the factor)
        (Polynomial<Rational> P, int Right, int Axis, int Left)[] factors =
        [
            (Polynomial.Of(0, 1), 0, 1, 0),        // s
            (Polynomial.Of(1, 1), 0, 0, 1),        // s + 1
            (Polynomial.Of(-1, 1), 1, 0, 0),       // s - 1
            (Polynomial.Of(1, 0, 1), 0, 2, 0),     // s^2 + 1
            (Polynomial.Of(1, 1, 1), 0, 0, 2),     // s^2 + s + 1
            (Polynomial.Of(1, -1, 1), 2, 0, 0),    // s^2 - s + 1
            (Polynomial.Of(5, -2, 1), 2, 0, 0),    // 1 +- 2i
            (Polynomial.Of(1, 0, 0, 0, 1), 2, 0, 2), // s^4 + 1
        ];
        int fallbacks = 0;
        void Extend(int start, int depth, Polynomial<Rational> p, int right, int axis, int left)
        {
            if (depth > 0)
            {
                var r = Routh.Analyze(p);
                Assert.True((right, axis, left) == (r.RightHalfPlaneRoots, r.ImaginaryAxisRoots, r.LeftHalfPlaneRoots),
                    $"{p.ToString("s")}: expected {(right, axis, left)}, got {(r.RightHalfPlaneRoots, r.ImaginaryAxisRoots, r.LeftHalfPlaneRoots)}");
                if (r.UsedCauchyIndex)
                {
                    fallbacks++;
                }
            }
            if (depth == 4)
            {
                return;
            }

            for (int i = start; i < factors.Length; i++)
            {
                Extend(i, depth + 1, p * factors[i].P, right + factors[i].Right, axis + factors[i].Axis, left + factors[i].Left);
            }
        }
        Extend(0, 0, Polynomial.Of(1), 0, 0, 0);
        Assert.True(fallbacks > 0);   // the sweep reaches polynomials on which the array breaks down
    }

    [Fact]
    public void GainRangeOfACubic()
    {
        // s^3+3s^2+2s+K: rows [1 2], [3 K], [(6-K)/3], [K]. Stable iff (6-K)/3 > 0 and K > 0: 0 < K < 6.
        var range = Routh.StabilityRange(S * S * S + 3 * S * S + 2 * S + K, S, K);
        Assert.Equal(IntervalSet.Of(RealInterval.Open(0, 6)), range);
        Assert.True(range.Contains(1));
        Assert.False(range.Contains(0));
        Assert.False(range.Contains(6));
    }

    [Fact]
    public void GainRangeOfAShiftedCubic()
    {
        // s^3+3s^2+3s+(1+K): rows [1 3], [3 1+K], [(9-1-K)/3], [1+K]: -1 < K < 8
        var range = Routh.StabilityRange(S * S * S + 3 * S * S + 3 * S + 1 + K, S, K);
        Assert.Equal(IntervalSet.Of(RealInterval.Open(-1, 8)), range);
    }

    [Fact]
    public void GainRangeWithAHalfLine()
    {
        // s^2+2s+K: stable iff K > 0
        var range = Routh.StabilityRange(S * S + 2 * S + K, S, K);
        Assert.Equal(IntervalSet.Of(RealInterval.GreaterThan(0)), range);
    }

    [Fact]
    public void GainRangeCanBeEmpty()
    {
        // s^2 + K s ... never stable together with s^3 term missing: s^3+K: no stable gain (the s^2 and s terms are missing)
        Assert.True(Routh.StabilityRange(S * S * S + K, S, K).IsEmpty);
    }

    [Fact]
    public void GainRangeWithIrrationalBoundary()
    {
        // s^3+s^2+s+K^2: Hurwitz: 1*1 - K^2 > 0 and K^2 > 0: -1 < K < 1 without 0
        var range = Routh.StabilityRange(S * S * S + S * S + S + K * K, S, K);
        Assert.True(range.Contains(new Rational(1, 2)));
        Assert.True(range.Contains(new Rational(-1, 2)));
        Assert.False(range.Contains(0));
        Assert.False(range.Contains(1));
    }

    [Fact]
    public void GainRangeWithIrrationalBoundaries()
    {
        // s^3+3s^2+2s+K^2: stable iff 0 < K^2 < 6, so K in (-sqrt 6, 0) and (0, sqrt 6)
        var range = Routh.StabilityRange(S * S * S + 3 * S * S + 2 * S + K * K, S, K);
        Assert.Equal(2, range.Intervals.Length);
        Assert.True(range.Contains(2));
        Assert.True(range.Contains(-2));
        Assert.False(range.Contains(3));
        Assert.False(range.Contains(0));
        Assert.InRange(range.Intervals[1].Upper!.Evaluate(new Dictionary<string, Rational>()).ToDouble(), 2.449489, 2.449490);
    }

    [Fact]
    public void ClosedLoopGainRangeOfATransferFunction()
    {
        // G = 1/(s(s+1)(s+2)), loop D + K N = s^3+3s^2+2s+K: 0 < K < 6
        var g = TransferFunction.From(1 / (S * (S + 1) * (S + 2)));
        Assert.Equal(IntervalSet.Of(RealInterval.Open(0, 6)), g.StableGainRange());
        Assert.False(g.IsStable);
        Assert.True(TransferFunction.From(1 / (S + 1)).IsStable);
    }

    [Fact]
    public void PivotThatVanishesForEveryGainMeansNeverStable()
    {
        // s^4+s^3+s^2+s+K: rows [1 1 K], [1 1], [(1-1)/1 = 0 for every K]: a Hurwitz minor is identically zero
        Assert.True(Routh.StabilityRange(S * S * S * S + S * S * S + S * S + S + K, S, K).IsEmpty);
        // s^4 + K s^2 + 1: the coefficient of s^3 is zero for every K
        Assert.True(Routh.StabilityRange(S * S * S * S + K * S * S + 1, S, K).IsEmpty);
    }

    // exp(s) never differentiates to zero: the input is rejected up front instead of being differentiated without end
    [Fact]
    public void StabilityRange_rejects_a_characteristic_that_is_not_a_polynomial_in_s()
    {
        Assert.Throws<ArgumentException>(() => Routh.StabilityRange(Expression.Function("exp", S) + K, S, K));
        Assert.Throws<ArgumentException>(() => Routh.StabilityRange(Expression.Sqrt(S) + K, S, K));
    }
}
