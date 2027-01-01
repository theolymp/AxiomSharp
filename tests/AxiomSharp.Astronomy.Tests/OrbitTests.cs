using System.Reflection;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Units.Core;
using AxiomSharp.Units.Quantities;

namespace AxiomSharp.Astronomy.Tests;

public class OrbitTests
{
    private static readonly Expression HalfPi = (Expression.Pi / 2).Simplify();
    private static readonly Expression One = Expression.Constant(Rational.One);

    private static Expression C(long numerator, long denominator = 1) => Expression.Constant(new Rational(numerator, denominator));

    // the difference of the two sides, evaluated with 50 digits
    private static void Close(Expression expected, Expression actual, double tolerance = 1e-25)
        => Assert.Equal(0.0, (expected - actual).Simplify().Evaluate(50).ToDouble(), tolerance);

    // mu = 1, q = 1, e = 1/2: a = 2, apoapsis 3, p = 3/2, h^2 = 3/2, energy -1/4, vp^2 = 3/2, va^2 = 1/6, T = 2 pi sqrt 8
    private static EllipticOrbit Half => (EllipticOrbit)Orbit.FromPeriapsis(1, 1, C(1, 2));

    private static HyperbolicOrbit Two => Orbit.Hyperbola(1, 1, 2);

    // mu = 2, q = 1: sqrt(2 q^3 / mu) = 1, so t = D + D^3/3
    private static ParabolicOrbit Flat => Orbit.Parabola(2, 1);

    [Fact]
    public void TheShapeOfAnEllipse()
    {
        var orbit = Half;
        Assert.Equal(OrbitKind.Ellipse, orbit.Kind);
        Assert.Empty(orbit.Conditions);
        Assert.Equal(C(2), orbit.SemiMajorAxis.Value);
        Assert.Equal(C(3), orbit.ApoapsisDistance.Value);
        Assert.Equal(C(3, 2), orbit.SemiLatusRectum.Value);
        Assert.Equal(C(-1, 4), orbit.SpecificEnergy.Value);
        Close(C(3, 2), Expression.Pow(orbit.SpecificAngularMomentum.Value, 2));
        Close(C(3, 2), Expression.Pow(orbit.PeriapsisSpeed.Value, 2));
        Close(C(1, 6), Expression.Pow(orbit.ApoapsisSpeed.Value, 2));
        Close(32 * Expression.Pow(Expression.Pi, 2), Expression.Pow(orbit.Period.Value, 2));
        Close(C(1, 8), Expression.Pow(orbit.MeanMotion.Value, 2));
        // vis-viva at r = a: v^2 = mu / a
        Close(C(1, 2), Expression.Pow(orbit.Speed(2).Value, 2));
    }

    [Fact]
    public void TheFactoriesAgree()
    {
        var a = (EllipticOrbit)Orbit.FromSemiMajorAxis(1, 2, C(1, 2));
        var apsides = Orbit.FromApsides(1, 1, 3);
        foreach (var orbit in new[] { a, apsides, Orbit.Ellipse(1, 2, C(1, 2)) })
        {
            Assert.Equal(C(1), orbit.PeriapsisDistance.Value);
            Assert.Equal(C(1, 2), orbit.Eccentricity);
        }

        Assert.Equal(OrbitKind.Parabola, Orbit.FromPeriapsis(1, 1, 1).Kind);
        var hyperbola = Assert.IsType<HyperbolicOrbit>(Orbit.FromSemiMajorAxis(1, -1, 2));
        Assert.Equal(C(1), hyperbola.PeriapsisDistance.Value);
        Assert.Equal(C(-1), hyperbola.SemiMajorAxis.Value);
        Assert.Equal(C(1, 2), hyperbola.SpecificEnergy.Value);
        Close(One, hyperbola.ExcessSpeed.Value);
        // arccos(-1/2) = 120 degrees
        Close(2 * Expression.Pi / 3, hyperbola.AsymptoteAnomaly.Value);
        // sqrt(2) is above 1
        Assert.Equal(OrbitKind.Hyperbola, Orbit.FromPeriapsis(1, 1, Expression.Sqrt(2)).Kind);
    }

    [Fact]
    public void QuantitiesCarryTheirUnits()
    {
        var orbit = Orbit.Circle(NominalConstants.TerrestrialGravitationalParameter, 7000.Kilometers());
        Assert.Equal(C(7_000_000), orbit.PeriapsisDistance.Value);
        Assert.Equal("7000000 m", orbit.SemiMajorAxis.ToString());
        var au = Orbit.Circle(NominalConstants.SolarGravitationalParameter, 1.AstronomicalUnits());
        // one astronomical unit around the Sun takes about a Julian year: 365.2569 days
        Assert.Equal(365.2569, au.Period.Value.Evaluate(30).ToDouble() / 86400, 1e-3);
    }

    [Fact]
    public void WrongValuesAreRefused()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Orbit.FromPeriapsis(1, 1, -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => Orbit.FromPeriapsis(0, 1, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => Orbit.FromPeriapsis(1, -1, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => Orbit.Ellipse(1, 1, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => Orbit.Hyperbola(1, 1, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => Orbit.FromSemiMajorAxis(1, 1, 2));
        Assert.Throws<ArgumentException>(() => Orbit.FromSemiMajorAxis(1, 1, 1));
        Assert.Throws<ArgumentException>(() => Orbit.FromApsides(1, 3, 1));
        Assert.Contains("true anomaly", Assert.Throws<ArgumentOutOfRangeException>(() => Two.Radius(Expression.Pi)).Message);
        Assert.Throws<ArgumentOutOfRangeException>(() => Flat.TimeSincePeriapsis(Expression.Pi));
        // the ellipse stays between 1 and 3
        Assert.Throws<ArgumentOutOfRangeException>(() => Half.Speed(4));
        Assert.Throws<ArgumentOutOfRangeException>(() => Half.Speed(C(1, 2)));
        foreach (var digits in new[] { 0, 1001 })
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => Half.After(1, digits));
            Assert.Throws<ArgumentOutOfRangeException>(() => Half.SolveKepler(1, digits));
            Assert.Throws<ArgumentOutOfRangeException>(() => Two.SolveKepler(One, digits));
            Assert.Throws<ArgumentOutOfRangeException>(() => Flat.After(1, digits));
        }
    }

    [Fact]
    public void AResultWithAUnitIsNoEccentricity()
    {
        var overloads = typeof(Orbit).GetMethods().Where(m => m.IsStatic && m.IsGenericMethod).ToList();
        Assert.Equal(2, overloads.Count);
        Assert.All(overloads, m => Assert.True(m.GetCustomAttribute<ObsoleteAttribute>()!.IsError));
    }

    [Fact]
    public void LettersGiveConditionsAndAnUndecidedConic()
    {
        var e = Expression.Variable("e");
        var orbit = Orbit.FromPeriapsis(1, 1, e);
        Assert.Equal(OrbitKind.Undecided, orbit.Kind);
        Assert.IsType<UndecidedOrbit>(orbit);
        Assert.Single(orbit.Conditions);
        Assert.Throws<NotSupportedException>(() => orbit.After(1));
        Assert.Throws<NotSupportedException>(() => orbit.TimeSincePeriapsis(0));
        // r at 90 degrees is the semi-latus rectum 1 + e
        Assert.Equal(C(3, 2), orbit.Radius(HalfPi).Value.Substitute("e", C(1, 2)).Simplify());

        var mu = Expression.Variable("mu");
        var r = Expression.Variable("r");
        var circle = Orbit.Circle(mu, r);
        Assert.Equal(2, circle.Conditions.Length);
        var point = circle.After(Expression.Variable("t"));
        Assert.True(point.IsExact);
        Assert.Equal(r, point.Radius.Value);
        Assert.Throws<NotSupportedException>(() => Orbit.Ellipse(1, 1, e).After(1));
    }

    [Fact]
    public void KeplerForAnEllipse()
    {
        var orbit = Half;
        // E = 90 degrees gives M = pi/2 - e, nu = 120 degrees and r = a
        var mean = orbit.MeanAnomaly(HalfPi).Value;
        Close(HalfPi - C(1, 2), mean);
        Close(HalfPi, orbit.SolveKepler(mean, 40).Value);
        Close(2 * Expression.Pi / 3, orbit.TrueAnomalyFromEccentric(HalfPi).Value);
        Close(HalfPi, orbit.EccentricAnomaly((2 * Expression.Pi / 3).Simplify()).Value);
        // several turns: the eccentric anomaly grows with the mean anomaly
        Close(HalfPi + 6 * Expression.Pi, orbit.SolveKepler((mean + 6 * Expression.Pi).Simplify(), 40).Value);
        Assert.Equal(C(0), orbit.SolveKepler(0).Value);
    }

    [Theory]
    [InlineData(999_999, 1_000_000, 1, 1_000_000)]
    [InlineData(999, 1000, 3, 1)]
    [InlineData(9, 10, 1, 100)]
    public void KeplerNearTheParabola(long numerator, long denominator, long m, long divisor)
    {
        // the residual changes its sign within 10^-20 of the root
        var e = C(numerator, denominator);
        var root = Orbit.Ellipse(1, 1, e).SolveKepler(C(m, divisor), 30).Value.Evaluate(30);
        var step = new Rational(1, System.Numerics.BigInteger.Pow(10, 20));
        Assert.True(Residual(root - step) < 0 && Residual(root + step) > 0);

        double Residual(Rational x) => (Expression.Constant(x) - e * Expression.Sin(Expression.Constant(x)) - C(m, divisor))
            .Evaluate(60).ToDouble();
    }

    [Theory]
    [InlineData(1_000_001, 1_000_000, 1, 1000)]
    [InlineData(2, 1, -5, 1)]
    [InlineData(3, 2, 1_000_000, 1)]
    public void KeplerForAHyperbola(long numerator, long denominator, long m, long divisor)
    {
        var orbit = Orbit.Hyperbola(1, 1, C(numerator, denominator));
        var root = orbit.SolveKepler(C(m, divisor), 30).Evaluate(30);
        var step = new Rational(1, System.Numerics.BigInteger.Pow(10, 20));
        Assert.True(Residual(root - step) < 0 && Residual(root + step) > 0);

        double Residual(Rational x) => (orbit.MeanAnomaly(Expression.Constant(x)) - C(m, divisor)).Evaluate(60).ToDouble();
    }

    [Fact]
    public void HyperbolicAnomalies()
    {
        var orbit = Two;
        var mean = orbit.MeanAnomaly(One);
        Close(One, orbit.SolveKepler(mean, 40));
        var nu = orbit.TrueAnomalyFromHyperbolic(One).Value;
        Close(One, orbit.HyperbolicAnomaly(nu));
        // n = 1, so the time is the mean anomaly
        Close(mean, orbit.TimeSincePeriapsis(nu).Value);
    }

    [Fact]
    public void BarkerIsExact()
    {
        var orbit = Flat;
        Assert.Equal(C(1), orbit.SolveBarker(C(4, 3)));
        Assert.Equal(C(-3), orbit.SolveBarker(-12));
        var point = orbit.After(C(4, 3));
        Assert.True(point.IsExact);
        Assert.Equal(C(2), point.Radius.Value);
        Assert.Equal(C(0), point.X.Value);
        Assert.Equal(C(2), point.Y.Value);
        Close(HalfPi, point.TrueAnomaly.Value);
        Close(C(2), Expression.Pow(point.Speed.Value, 2));
        Close(C(4, 3), orbit.TimeSincePeriapsis(HalfPi).Value);
        // an irrational root of D^3 + 3D = 3
        var d = orbit.SolveBarker(1);
        Close(C(3), Expression.Pow(d, 3) + 3 * d);
    }

    public static TheoryData<int> Times => new() { -20, -1, 1, 7, 100 };

    [Theory]
    [MemberData(nameof(Times))]
    public void EnergyAndAngularMomentumAreKept(int time)
    {
        foreach (var orbit in new Orbit[] { Half, Two, Flat })
        {
            var point = orbit.After(time, 40);
            Assert.Equal(orbit is ParabolicOrbit, point.IsExact);
            var (x, y, vx, vy) = (point.X.Value, point.Y.Value, point.VelocityX.Value, point.VelocityY.Value);
            var mu = orbit.GravitationalParameter.Value;
            Close(orbit.SpecificEnergy.Value, (vx * vx + vy * vy) / 2 - mu / point.Radius.Value);
            Close(orbit.SpecificAngularMomentum.Value, x * vy - y * vx);
            Close(Expression.Pow(point.Radius.Value, 2), x * x + y * y);
        }
    }

    [Theory]
    [MemberData(nameof(Times))]
    public void TheTimeOfThePointIsTheTime(int time)
    {
        var half = Half;
        // the ellipse counts from the nearest periapsis passage
        var period = half.Period.Value.Evaluate(50).ToDouble();
        var back = half.TimeSincePeriapsis(half.After(time, 40).TrueAnomaly).Value.Evaluate(40).ToDouble();
        Assert.Equal(time - period * Math.Round(time / period), back, 1e-9);
        Assert.Equal(time, Two.TimeSincePeriapsis(Two.After(time, 40).TrueAnomaly).Value.Evaluate(40).ToDouble(), 1e-9);
    }

    [Fact]
    public void AtTimeZeroThePointIsExact()
    {
        foreach (var orbit in new Orbit[] { Half, Two, Flat })
        {
            var point = orbit.After(0);
            Assert.True(point.IsExact);
            Assert.Equal(C(1), point.Radius.Value);
            Assert.Equal(C(0), point.Y.Value);
        }
    }

    [Fact]
    public void TheStepsAreRecorded()
    {
        using var recording = AxiomSharp.Core.Expressions.Steps.Record();
        _ = Half.Period;
        _ = Half.After(1, 10);
        Assert.Contains(recording.Steps, s => s.Description.Contains("third law"));
        Assert.Contains(recording.Steps, s => s.Description.Contains("Kepler's equation"));
    }

    [Fact]
    public void TheEquationsSolveForEveryQuantity()
    {
        // mu = 4 pi^2 and T = 1 give a = 1
        var mu = (4 * Expression.Pi * Expression.Pi).Simplify();
        var a = OrbitFormulas.ThirdLaw.Solve(OrbitVariables.SemiMajorAxis, OrbitVariables.Mu.Is(mu), OrbitVariables.Period.Is(1));
        Close(One, a.Value);
        var v = OrbitFormulas.VisViva.Solve(OrbitVariables.Speed, OrbitVariables.Mu.Is(1), OrbitVariables.Radius.Is(1),
            OrbitVariables.SemiMajorAxis.Is(1));
        Close(One, v.Value);
        var e = OrbitFormulas.Periapsis.Solve(OrbitVariables.Eccentricity, OrbitVariables.PeriapsisDistance.Is(1),
            OrbitVariables.SemiMajorAxis.Is(2));
        Assert.Equal(C(1, 2), e);

        foreach (var formula in new[]
        {
            OrbitFormulas.VisViva, OrbitFormulas.ThirdLaw, OrbitFormulas.Energy, OrbitFormulas.Periapsis, OrbitFormulas.Apoapsis,
            OrbitFormulas.AngularMomentum, OrbitFormulas.CircularSpeed, OrbitFormulas.EscapeSpeed,
        })
        {
            Assert.Equal(formula.Variables.Count(), formula.Solvable.Count);
        }
    }

    [Fact]
    public void TheFormulasDoNotCheckThatTheOrbitIsPossible()
    {
        // q = a (1 - e) with q = 2 > a = 1 gives e = -1, which no orbit has
        var e = OrbitFormulas.Periapsis.Solve(OrbitVariables.Eccentricity, OrbitVariables.PeriapsisDistance.Is(2),
            OrbitVariables.SemiMajorAxis.Is(1));
        Assert.Equal(C(-1), e);

        // only a result that is not real is refused: at r = 4 > 2a the square of the speed is mu (2/r - 1/a) = -1/2
        Assert.Throws<ArgumentException>(() => OrbitFormulas.VisViva.Solve(OrbitVariables.Speed, OrbitVariables.Mu.Is(1),
            OrbitVariables.Radius.Is(4), OrbitVariables.SemiMajorAxis.Is(1)));
    }

    [Fact]
    public void SpecialAnglesComeOutExactly()
    {
        // e = 2: the asymptote is at arccos(-1/e) = 2 pi/3
        Assert.Equal((2 * Expression.Pi / 3).Simplify(), Two.AsymptoteAnomaly.Value);

        // e = 1/2, nu = 90 degrees: E = pi/3, M = E - e sin E = pi/3 - sqrt 3/4, a = 2, so n = sqrt(mu/a^3) = 1/sqrt 8
        var t = Half.TimeSincePeriapsis(90.Degrees()).Value;
        Assert.DoesNotContain("atan2", t.ToString());
        Close((Expression.Pi / 3 - Expression.Sqrt(3) / 4) * Expression.Sqrt(8), t);
    }

    [Fact]
    public void TheTimeBelongsToTheNearestPeriapsisPassage()
    {
        var quarter = Half.TimeSincePeriapsis(90.Degrees()).Value;
        Close((-quarter).Simplify(), Half.TimeSincePeriapsis(270.Degrees()).Value);
        Close(quarter, Half.TimeSincePeriapsis(450.Degrees()).Value);
    }

    [Fact]
    public void AnOrbitIsWrittenReadably()
    {
        Assert.Equal("Ellipse: mu = 1, q = 1, e = 1/2", Half.ToString());
        var letter = Expression.Variable("e");
        var undecided = Orbit.FromPeriapsis(1, 1, letter).ToString();
        Assert.StartsWith("Undecided: mu = 1, q = 1, e = e, conditions: e ", undecided);
        Assert.DoesNotContain("System.", undecided);
        Assert.DoesNotContain("System.", Half.After(0).ToString());
    }

    [Fact]
    public void SemiMajorAxisDecidesTheKindForALetter()
    {
        var e = Expression.Parse("k");
        var ellipse = Assert.IsType<EllipticOrbit>(Orbit.FromSemiMajorAxis(1, 2, e));
        Assert.Contains("1 > k", ellipse.Conditions.Select(c => c.ToString()));
        Assert.IsType<HyperbolicOrbit>(Orbit.FromSemiMajorAxis(1, -2, e));
        Assert.IsType<UndecidedOrbit>(Orbit.FromSemiMajorAxis(1, Expression.Parse("a"), e));
    }
}
