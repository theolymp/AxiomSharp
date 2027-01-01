using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using Xunit;

namespace AxiomSharp.Astronomy.Tests;

public class ThreeBodyTests
{
    private static double D(Expression e) => e.Evaluate(40).ToDouble();

    private static readonly RestrictedThreeBody EarthMoon = RestrictedThreeBody.Normalised(new Rational(243, 20000));

    [Fact]
    public void EarthMoonPoints()
    {
        // The quintics solved independently by hand (Newton steps) to four decimals, mu = 0.01215.
        Assert.Equal(0.8369, D(EarthMoon.Point(LagrangePointName.L1).X), 1e-4);
        Assert.Equal(1.1557, D(EarthMoon.Point(LagrangePointName.L2).X), 1e-4);
        Assert.Equal(-1.0051, D(EarthMoon.Point(LagrangePointName.L3).X), 1e-4);
    }

    [Theory]
    [InlineData(243, 20000)]
    [InlineData(1, 5)]
    [InlineData(1, 1000000)]
    public void GradientVanishesAndJacobiConstantsAreOrdered(int numerator, int denominator)
    {
        var system = RestrictedThreeBody.Normalised(new Rational(numerator, denominator));
        var c = new List<double>();
        foreach (var point in system.Points)
        {
            var (gx, gy) = system.ZeroVelocityGradient(point.X, point.Y);
            Assert.Equal(0, D(gx), 1e-20);
            Assert.Equal(0, D(gy), 1e-20);
            Assert.Equal(0, D(system.ZeroVelocityGradient(point.X, point.Y).X), 1e-20);
            c.Add(D(point.JacobiConstant));
        }

        Assert.True(c[0] > c[1] && c[1] > c[2] && c[2] > c[3]);
        Assert.Equal(c[3], c[4]);
    }

    [Fact]
    public void EqualMasses()
    {
        var system = RestrictedThreeBody.Normalised(new Rational(1, 2));
        Assert.Equal(Expression.Constant(Rational.Zero), system.Point(LagrangePointName.L1).X);
        Assert.Equal(-D(system.Point(LagrangePointName.L2).X), D(system.Point(LagrangePointName.L3).X), 1e-14);
        // C = 2 (1/2)/(1/2) + 2 (1/2)/(1/2) = 4 at the midpoint.
        Assert.Equal(4, D(system.Point(LagrangePointName.L1).JacobiConstant), 1e-14);
    }

    [Fact]
    public void TriangularPointsAreExact()
    {
        var point = EarthMoon.Point(LagrangePointName.L4);
        Assert.Equal(Expression.Constant(new Rational(1, 2) - new Rational(243, 20000)), point.X);
        Assert.Equal(Math.Sqrt(3) / 2, D(point.Y), 1e-14);
        Assert.Equal(-Math.Sqrt(3) / 2, D(EarthMoon.Point(LagrangePointName.L5).Y), 1e-14);
        // Both distances are 1: C = (1/2 - mu)^2 + 3/4 + 2 = 3 - mu + mu^2.
        Assert.Equal(D(EarthMoon.ZeroVelocity(point.X, point.Y)), D(point.JacobiConstant), 1e-14);
    }

    [Fact]
    public void LinearStabilityOfTheTriangularPoints()
    {
        Assert.Equal(LinearStability.LinearlyStable, EarthMoon.Stability(LagrangePointName.L4));
        Assert.Equal(LinearStability.LinearlyUnstable, EarthMoon.Stability(LagrangePointName.L1));
        // 27 mu (1 - mu) = 1 at mu = (1 - sqrt(69)/9)/2 = 0.0385208965...
        var critical = (1 - (Fn.Sqrt(69) / 9)) / 2;
        Assert.Equal(LinearStability.LinearlyUnstable, RestrictedThreeBody.Normalised(critical).Stability(LagrangePointName.L5));
        Assert.Equal(LinearStability.LinearlyStable, RestrictedThreeBody.Normalised(new Rational(385208, 10000000)).Stability(LagrangePointName.L4));
        Assert.Equal(LinearStability.LinearlyUnstable, RestrictedThreeBody.Normalised(new Rational(385209, 10000000)).Stability(LagrangePointName.L4));
        Assert.Equal(LinearStability.Undecided, RestrictedThreeBody.Normalised(Expression.Variable("m")).Stability(LagrangePointName.L4));
    }

    [Fact]
    public void LettersAndRefusedRatios()
    {
        var mu = Expression.Variable("m");
        var system = RestrictedThreeBody.Normalised(mu);
        Assert.Equal(2, system.Conditions.Length);
        Assert.Throws<NotSupportedException>(() => system.Point(LagrangePointName.L1));
        Assert.Equal((new Rational(1, 2) - new Rational(1, 4)), system.Point(LagrangePointName.L4).X.Evaluate(("m", new Rational(1, 4))));
        Assert.Throws<ArgumentOutOfRangeException>(() => RestrictedThreeBody.Normalised(0));
        Assert.Throws<ArgumentOutOfRangeException>(() => RestrictedThreeBody.Normalised(new Rational(3, 5)));
        Assert.Throws<ArgumentOutOfRangeException>(() => EarthMoon.CollinearPolynomial(LagrangePointName.L4, mu));
    }

    [Fact]
    public void RootsSatisfyTheirPolynomial()
    {
        foreach (var name in new[] { LagrangePointName.L1, LagrangePointName.L2, LagrangePointName.L3 })
        {
            Assert.Equal(0, D(EarthMoon.CollinearPolynomial(name, EarthMoon.Point(name).X)), 1e-25);
        }
    }

    [Fact]
    public void SystemOfTwoBodies()
    {
        // Parameters 3 and 1 give mu = 1/4; L4 is at x = d/4, y = d sqrt(3)/2; period 2 pi sqrt(8/4) = 2 pi sqrt 2.
        var system = ThreeBodySystem.FromGravitationalParameters(3, 1, 2);
        Assert.Equal(Expression.Constant(new Rational(1, 4)), system.Normalised.MassRatio);
        Assert.Equal(0.5, D(system.Point(LagrangePointName.L4).X.Value), 1e-14);
        Assert.Equal(Math.Sqrt(3), D(system.Point(LagrangePointName.L4).Y.Value), 1e-14);
        Assert.Equal(2 * Math.PI * Math.Sqrt(2), D(system.Period.Value), 1e-12);
        // With masses G cancels in mu; G = 4 gives 2 pi sqrt(8/16) = pi sqrt 2.
        Assert.Equal(system.Normalised, RestrictedThreeBody.FromMasses(3, 1));
        Assert.Equal(system.Normalised, RestrictedThreeBody.FromGravitationalParameters(3, 1));
        var masses = ThreeBodySystem.FromMasses(3, 1, 2, 4);
        Assert.Equal(system.Normalised, masses.Normalised);
        Assert.Equal(Math.PI * Math.Sqrt(2), D(masses.Period.Value), 1e-12);
        Assert.Throws<ArgumentOutOfRangeException>(() => ThreeBodySystem.FromGravitationalParameters(1, 3, 2));
        Assert.Throws<ArgumentOutOfRangeException>(() => ThreeBodySystem.FromMasses(3, 1, 0, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => ThreeBodySystem.FromMasses(3, 1, 2, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => RestrictedThreeBody.FromMasses(1, 3));
    }
}
