using Xunit;
using AxiomSharp.AdvancedFunctions;
using AxiomSharp.Calculus;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Calculus.Tests;

public class ExactSpecialFunctionTests
{
    private static readonly Rational Tiny = Rational.Pow(new Rational(1, 10), 25);
    private static Rational Q(long n, long d = 1) => new(n, d);
    private static void Near(Rational expected, Rational actual) => Assert.True(Rational.Abs(expected - actual) < Tiny, $"{actual} != {expected}");

    [Fact]
    public void OrthogonalPolynomialsAreExact()
    {
        // P2 = (3x^2-1)/2, H3 = 8x^3-12x, L2 = (x^2-4x+2)/2, T3 = 4x^3-3x, U2 = 4x^2-1
        Assert.Equal(Q(-1, 8), RationalSpecialFunctions.LegendreP(2, Q(1, 2)));
        Assert.Equal(Q(40), RationalSpecialFunctions.HermiteH(3, Q(2)));
        Assert.Equal(Q(-1, 2), RationalSpecialFunctions.LaguerreL(2, Q(1)));
        Assert.Equal(Q(-1), RationalSpecialFunctions.ChebyshevT(3, Q(1, 2)));
        Assert.Equal(Q(0), RationalSpecialFunctions.ChebyshevU(2, Q(1, 2)));
        // P_2^2 = 3(1-x^2), P_1^1 = -sqrt(1-x^2)
        Assert.Equal(Q(9, 4), RationalSpecialFunctions.AssociatedLegendreP(2, 2, Q(1, 2)));
        Near(Q(-4, 5), RationalSpecialFunctions.AssociatedLegendreP(1, 1, Q(3, 5), 30));
    }

    [Fact]
    public void BetaErrorAndJacobiFunctionsToManyDigits()
    {
        // I_x(2,1) = x^2
        Near(Q(1, 9), RationalSpecialFunctions.IncompleteBeta(Q(1, 3), 2, 1, 30));
        Near(Q(1, 2), RationalSpecialFunctions.InverseErf(RationalSpecialFunctions.Erf(Q(1, 2), 40), 30));
        // identities sn^2 + cn^2 = 1 and dn^2 + k^2 sn^2 = 1; k = 0 gives the sine
        var (sn, cn, dn) = RationalSpecialFunctions.Jacobi(Q(7, 10), Q(4, 5), 30);
        Near(1, sn * sn + cn * cn);
        Near(1, dn * dn + Q(16, 25) * sn * sn);
        Assert.Equal(AxiomSharp.AdvancedFunctions.SpecialFunctions.JacobiSN(0.7, 0.8), sn.ToDouble(), 1e-10);
        Assert.Equal(RationalMath.Sin(1, 30), RationalSpecialFunctions.JacobiSN(1, 0, 30));
    }

    [Fact]
    public void NewtonAndSecantReachTheRequestedDigits()
    {
        var x = Expression.Variable("x");
        var root = RationalMath.Sqrt(2, 40);
        Near(root, NumericalMethods.NewtonMethod(x * x - 2, x, Q(1), 30));
        Near(root, NumericalMethods.SecantMethod(x * x - 2, x, Q(1), Q(2), 30));
    }
}
