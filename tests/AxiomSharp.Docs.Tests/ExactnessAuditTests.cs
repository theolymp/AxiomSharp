using System.Collections.Immutable;
using System.Numerics;
using System.Reflection;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Core.Solving;
using AxiomSharp.FunctionalAnalysis;
using AxiomSharp.Units.Core;
using Xunit;

namespace AxiomSharp.Docs.Tests;

public class ExactnessAuditTests
{
    [Fact]
    public void BoundedOperatorWithNormBeyondDoubleRange()
    {
        // the 1x1 matrix (10^400) has norm 10^400: finite, so the operator is bounded
        ImmutableArray<ImmutableArray<Rational>> m = [[new Rational(BigInteger.Pow(10, 400))]];
        Assert.True(new MatrixOperator(m).IsBounded);
    }

    [Fact]
    public void DecimalQuantityFromLargeFraction()
    {
        // (10^30 + 10^3) / 10^30 = 1 + 10^-27, both parts beyond the decimal range
        var big = BigInteger.Pow(10, 30);
        Assert.Equal(1.000000000000000000000000001m, QuantityNumbers.FromRational<decimal>(new Rational(big + 1000, big)));
    }

    [Fact]
    public void PolynomialRootBoundBelowDoubleRange()
    {
        var roundUp = typeof(PolynomialRoots).GetMethod("RoundUp", BindingFlags.NonPublic | BindingFlags.Static)!;
        // 15 * 10^-401 rounded up to one significant digit is 2 * 10^-400
        var r = new Rational(15, BigInteger.Pow(10, 401));
        Assert.Equal(new Rational(2, BigInteger.Pow(10, 400)), (Rational)roundUp.Invoke(null, [r])!);
    }
}
