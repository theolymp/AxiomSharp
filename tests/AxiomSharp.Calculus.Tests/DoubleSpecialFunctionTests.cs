using AxiomSharp.AdvancedFunctions;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using Xunit;
using DoubleFunctions = AxiomSharp.AdvancedFunctions.SpecialFunctions;

namespace AxiomSharp.Calculus.Tests;

/// <summary>The double paths against the exact path over a grid, and the compiled forms.</summary>
public class DoubleSpecialFunctionTests
{
    private static void Agree(Func<double, double> fast, Func<Rational, Rational> exact, double[] points, double bound)
    {
        foreach (var x in points)
        {
            double expected = exact(Rational.FromDouble(x, 0)).ToDouble();
            Assert.True(Math.Abs(fast(x) - expected) <= bound * Math.Max(1, Math.Abs(expected)), $"x = {x}: {fast(x)} and {expected}");
        }
    }

    private static readonly double[] Grid = [0.01, 0.7, 1.99, 2.01, 5.5, 12.3, 24.99, 25.01, 60.5];

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(7)]
    public void BesselFunctionsAgreeWithTheExactSeries(int n)
    {
        Agree(x => DoubleFunctions.BesselJ(n, x), x => RationalSpecialFunctions.BesselJ(n, x, 25), Grid, 1e-14);
        Agree(x => DoubleFunctions.BesselY(n, x), x => RationalSpecialFunctions.BesselY(n, x, 25), Grid, 1e-13);
        Agree(x => DoubleFunctions.BesselI(n, x) / Math.Exp(x), x => RationalSpecialFunctions.BesselI(n, x, 45) / RationalMath.Exp(x, 45), Grid, 1e-13);
        Agree(x => DoubleFunctions.BesselK(n, x), x => RationalSpecialFunctions.BesselK(n, x, 55), Grid[..8], 1e-13);
    }

    [Fact]
    public void ParityAndPolesOfTheBesselFunctions()
    {
        Assert.Equal(-DoubleFunctions.BesselJ(3, 2.5), DoubleFunctions.BesselJ(-3, 2.5), 1e-15);
        Assert.Equal(-DoubleFunctions.BesselI(3, 2.5), DoubleFunctions.BesselI(3, -2.5), 1e-15);
        Assert.Equal(1, DoubleFunctions.BesselJ(0, 0), 1e-15);
        Assert.Throws<ArgumentException>(() => DoubleFunctions.BesselY(0, 0));
        Assert.Throws<ArgumentException>(() => DoubleFunctions.BesselK(0, -1));
        Assert.Throws<ArgumentException>(() => DoubleFunctions.BesselJ(0, double.NaN));
    }

    [Fact]
    public void CompiledSpecialFunctionsAgreeWithTheExactPath()
    {
        SpecialFunctionRegistration.EnsureRegistered();
        var x = (VariableExpression)Expression.Variable("x");
        double[] points = [0.3, 1.5, 4.2, 11.5, 13.5, 29.5];
        Agree(Fn.Gamma(x).Compile<double>(x).Invoke, t => RationalSpecialFunctions.Gamma(t, 30), [.. points, -2.5], 1e-14);
        Agree(Fn.LnGamma(x).Compile<double>(x).Invoke, t => RationalSpecialFunctions.LnGamma(t, 30), points, 1e-14);
        Agree(Fn.Erf(x).Compile<double>(x).Invoke, t => RationalSpecialFunctions.Erf(t, 40), [-3.5, 0.3, 1.99, 2.01, 5.5], 1e-15);
        Agree(Fn.Erfc(x).Compile<double>(x).Invoke, t => RationalSpecialFunctions.Erfc(t, 40), [-3.5, 0.3, 1.99, 2.01, 5.5], 1e-15);
        Agree(Fn.BesselJ(2, x).Compile<double>(x).Invoke, t => RationalSpecialFunctions.BesselJ(2, t, 30), points, 1e-14);
    }

    [Fact]
    public void ACompiledFunctionGivesNaNAtAPoleAndDoesNotThrow()
    {
        SpecialFunctionRegistration.EnsureRegistered();
        var x = (VariableExpression)Expression.Variable("x");
        Assert.True(double.IsNaN(Fn.Gamma(x).Compile<double>(x).Invoke(-2)));
        Assert.Equal(double.PositiveInfinity, Fn.Gamma(x).Compile<double>(x).Invoke(200));
    }

    [Fact]
    public void GammaOfSmallIntegersIsTheExactFactorial()
    {
        var x = Var.New();
        var gamma = Fn.Gamma(x).Compile<double>(x);
        long factorial = 1;
        for (int n = 1; n <= 20; n++)
        {
            // gamma(n) = (n-1)!, no tolerance
            Assert.Equal((double)factorial, gamma.Invoke(n), 0.0);
            factorial *= n;
        }

        // 22! = 1124000727777607680000, the largest factorial a double holds exactly
        Assert.Equal(1124000727777607680000.0, gamma.Invoke(23), 0.0);
    }
}
