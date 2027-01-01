using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Units.Quantities;

namespace AxiomSharp.Astronomy.Tests;

public class OrbitTransferTests
{
    private static Expression C(long numerator, long denominator = 1) => Expression.Constant(new Rational(numerator, denominator));

    private static double D(Expression e) => e.Evaluate(40).ToDouble();

    // textbook case, low orbit to geostationary radius: 2.426 + 1.467 = 3.893 km/s, about 5.27 h
    [Fact]
    public void HohmannToTheGeostationaryRadius()
    {
        var plan = OrbitTransfer.Hohmann(NominalConstants.TerrestrialGravitationalParameter, 6_678.Kilometers(), 42_164.Kilometers());
        Assert.Equal(2425.7, D(plan.Burns[0].Value), 1.0);
        Assert.Equal(1466.8, D(plan.Burns[1].Value), 1.0);
        Assert.Equal(3892.5, D(plan.TotalDeltaV.Value), 1.0);
        Assert.Equal(5.275, D(plan.Duration.Value) / 3600, 0.01);
    }

    [Fact]
    public void DownwardBurnsBrake()
    {
        var up = OrbitTransfer.Hohmann(1, 1, 4);
        var down = OrbitTransfer.Hohmann(1, 4, 1);
        Assert.True(D(down.Burns[0].Value) < 0 && D(down.Burns[1].Value) < 0);
        Assert.Equal(D(up.TotalDeltaV.Value), D(down.TotalDeltaV.Value), 1e-25);
    }

    [Fact]
    public void AnIntermediateRadiusAtTheTargetIsHohmann()
        => Assert.Equal(D(OrbitTransfer.Hohmann(1, 1, 7).TotalDeltaV.Value), D(OrbitTransfer.BiElliptic(1, 1, 7, 7).TotalDeltaV.Value), 1e-25);

    // the unsquared totals next to the limits 11.94 and 15.58: near is rb = R + 1, far is rb = 10^9
    [Theory]
    [InlineData(11, false, false, TransferComparison.HohmannNeverLoses)]
    [InlineData(12, false, true, TransferComparison.DependsOnIntermediateRadius)]
    [InlineData(15, false, true, TransferComparison.DependsOnIntermediateRadius)]
    [InlineData(16, true, true, TransferComparison.BiEllipticAlwaysWins)]
    public void BiEllipticAgainstHohmann(int ratio, bool nearWins, bool farWins, TransferComparison expected)
    {
        var hohmann = D(OrbitTransfer.Hohmann(1, 1, ratio).TotalDeltaV.Value);
        Assert.Equal(nearWins, D(OrbitTransfer.BiElliptic(1, 1, ratio + 1, ratio).TotalDeltaV.Value) < hohmann);
        Assert.Equal(farWins, D(OrbitTransfer.BiElliptic(1, 1, 1_000_000_000, ratio).TotalDeltaV.Value) < hohmann);
        Assert.Equal(expected, OrbitTransfer.Compare(1, ratio));
        Assert.Equal(expected, OrbitTransfer.Compare(ratio, 1));
    }

    [Fact]
    public void LettersAreNotDecided()
    {
        var r = Expression.Variable("r");
        Assert.Equal(TransferComparison.Undecided, OrbitTransfer.Compare(1, r));
        Assert.Equal(2, OrbitTransfer.BiElliptic(1, 1, r, 2).Conditions.Length);
        Assert.Throws<ArgumentOutOfRangeException>(() => OrbitTransfer.BiElliptic(1, 1, 2, 3));
        Assert.Throws<ArgumentOutOfRangeException>(() => OrbitTransfer.Hohmann(1, 0, 3));
    }

    [Fact]
    public void PlaneChanges()
    {
        // 2 v sin(30 degrees) = v
        Assert.Equal(C(7), OrbitTransfer.PlaneChange(7, 60.Degrees()).Value);
        Assert.Equal(C(7), OrbitTransfer.PlaneChange(7, (-60).Degrees()).Value);
        // 3, 4, 5 triangle
        Assert.Equal(C(5), OrbitTransfer.CombinedChange(3, 4, 90.Degrees()).Value);
    }

    // dv = ve ln R
    [Fact]
    public void TheRocketEquationSolvesForEveryQuantity()
    {
        var dv = OrbitFormulas.Rocket.Solve(OrbitVariables.DeltaV, OrbitVariables.ExhaustSpeed.Is(3000), OrbitVariables.MassRatio.Is(5));
        Assert.Equal(3000 * Math.Log(5), D(dv.Value), 1e-9);
        var ratio = OrbitFormulas.Rocket.Solve(OrbitVariables.MassRatio, OrbitVariables.DeltaV.Is(6000), OrbitVariables.ExhaustSpeed.Is(3000));
        Assert.Equal(Math.Exp(2), D(ratio), 1e-12);
        var ve = OrbitFormulas.Rocket.Solve(OrbitVariables.ExhaustSpeed, OrbitVariables.DeltaV.Is(6000), OrbitVariables.MassRatio.Is(5));
        Assert.Equal(6000 / Math.Log(5), D(ve.Value), 1e-9);
    }
}
