namespace AxiomSharp.Dynamics.Tests;

// expected values are derived by hand, the derivation stands next to them
public class IteratedMapTests
{
    private static Expression Q(long n, long d = 1) => Expression.Constant(new Rational(n, d));

    // the value of an expression without letters, to 30 digits
    private static double Value(Expression e) => e.Evaluate(EvaluationContext.Empty.WithDigits(30)).ToDouble();

    private static void Close(double expected, Expression actual) => Assert.InRange(Value(actual), expected - 1e-9, expected + 1e-9);

    private static void Zero(Expression e, params (VariableExpression, long)[] at)
    {
        foreach (var (variable, value) in at)
        {
            e = e.Substitute(variable, Q(value));
        }

        Close(0, e);
    }

    [Fact]
    public void LogisticFixedPointsWithALetter()
    {
        var x = Var.New();
        var r = Var.New();

        var found = new IteratedMap((x, r * x * (1 - x))).FixedPoints();

        // x = r x (1 - x) gives x = 0 or 1 = r (1 - x), that is x = 1 - 1/r for r != 0
        Assert.Equal(SolutionStatus.Complete, found.Status);
        Assert.Equal(2, found.Orbits.Length);
        Assert.Equal(Q(0), found.Orbits[0][x][0]);
        Zero(found.Orbits[1][x][0] - (1 - 1 / r), (r, 5));
        Assert.Contains(found.Conditions, c => c.ToString().Contains("r ≠ 0", StringComparison.Ordinal));

        // the second point divides by r
        Assert.Contains(found.Orbits[1].Conditions, c => c.ToString().Contains("≠ 0", StringComparison.Ordinal));

        // f'(x) = r (1 - 2x): r at 0 and 2 - r at the other one; with a letter nothing is decided
        Zero(found.Orbits[0].Multiplier! - r, (r, 5));
        Zero(found.Orbits[1].Multiplier! - (2 - r), (r, 5));
        Assert.All(found.Orbits, o => Assert.Equal(FixedPointStability.Undecided, o.Stability));
    }

    [Fact]
    public void LogisticTwoCycleWithALetter()
    {
        var x = Var.New();
        var r = Var.New();

        var found = new IteratedMap((x, r * x * (1 - x))).PeriodicOrbits(2);

        var orbit = Assert.Single(found.Orbits);
        Assert.Equal(2, orbit.Period);
        // the two points are the roots of r^2 x^2 - r (r + 1) x + r + 1: sum (r + 1)/r, product (r + 1)/r^2
        var (p, q) = (orbit[x][0], orbit[x][1]);
        foreach (long at in new long[] { 4, 5, -3 })
        {
            Zero(p + q - (r + 1) / r, (r, at));
            Zero(p * q - (r + 1) / (r * r), (r, at));
            // multiplier f'(p) f'(q) = -r^2 + 2r + 4
            Zero(orbit.Multiplier! - (4 + 2 * r - (r * r)), (r, at));
        }

        Assert.Contains(orbit.Conditions, c => c.ToString().Contains("≠ 0", StringComparison.Ordinal));
        // real and different exactly if (r + 1)(r - 3) > 0
        Assert.Contains(orbit.Conditions, c => c.ToString().Contains('>'));
    }

    [Theory]
    [InlineData(1, -1, 3)]
    public void LogisticDoublesItsFixedPointsAtMinusOneAndThree(int period, long first, long second)
    {
        var x = Var.New();
        var r = Var.New();

        var found = new IteratedMap((x, r * x * (1 - x))).PeriodDoublings(r, period);

        Assert.Equal(SolutionStatus.Complete, found.Status);
        Assert.Equal([Q(first), Q(second)], found.Proved.Select(d => d.Value));
        // f(f(x)) at r = -1 and r = 3 repels resp. attracts at the critical point: a stable 2-cycle is born both times
        Assert.All(found.Proved, d => Assert.Equal(Criticality.Supercritical, d.Criticality));
        Assert.Equal([BifurcationSide.Below, BifurcationSide.Above], found.Proved.Select(d => d.Side));
        Assert.Equal(Q(2, 3), found.Proved[1].Points[0]);
    }

    [Fact]
    public void LogisticTwoCycleDoublesAtOnePlusRootSix()
    {
        var x = Var.New();
        var r = Var.New();

        var found = new IteratedMap((x, r * x * (1 - x))).PeriodDoublings(r, 2);

        // -r^2 + 2r + 4 = -1 gives r = 1 -+ sqrt 6
        Assert.Equal(SolutionStatus.Complete, found.Status);
        Assert.Equal(2, found.Proved.Length);
        Close(1 - Math.Sqrt(6), found.Proved[0].Value);
        // the points of the cycle are nested radicals: printed as decimal numbers, exact in Points
        Assert.Contains("(orbit about ", found.Proved[0].ToString(), StringComparison.Ordinal);
        Close(1 + Math.Sqrt(6), found.Proved[1].Value);
        Assert.All(found.Proved, d => Assert.Equal(Criticality.Supercritical, d.Criticality));
    }

    [Fact]
    public void TwoOrbitsAtOneValueAreToldApartByTheirPoints()
    {
        var x = Var.New();
        var a = Var.New();

        // a x - x^3 has the fixed points +-sqrt(a - 1); the multiplier a - 3 x^2 = 3 - 2 a is -1 at a = 2 for both
        var lines = new IteratedMap((x, a * x - x * x * x)).PeriodDoublings(a).Candidates
            .Where(c => c.Value.ToString() == "2").Select(c => c.ToString()).ToList();

        Assert.Equal(2, lines.Count);
        Assert.Single(lines, l => l.StartsWith("2 (orbit 1):", StringComparison.Ordinal));
        Assert.Single(lines, l => l.StartsWith("2 (orbit -1):", StringComparison.Ordinal));
    }

    [Fact]
    public void SubcriticalDoubling()
    {
        var x = Var.New();
        var r = Var.New();

        var found = new IteratedMap((x, r * x - x * x * x)).PeriodDoublings(r);

        // at r = -1: f(f(x)) = x + 2 x^3 + ..., so 0 repels and the 2-cycle around it is the unstable one;
        // at r = 2 the two other fixed points +-1 have the multiplier r - 3 r + 3 = -1
        Assert.Equal([Q(-1), Q(2), Q(2)], found.Proved.Select(d => d.Value));
        Assert.Equal(Criticality.Subcritical, found.Proved[0].Criticality);
        Assert.Equal([Q(-1), Q(1)], found.Proved.Skip(1).Select(d => d.Points[0]).OrderBy(Value));
    }

    [Fact]
    public void NoTransversalityNoDoubling()
    {
        var x = Var.New();
        var r = Var.New();

        var found = new IteratedMap((x, r - x)).PeriodDoublings(r);

        Assert.Empty(found.Proved);
        Assert.Equal(FlowVerdict.Fails, Assert.Single(found.Candidates).Verdict);
    }

    [Fact]
    public void LogisticAtThreeHasNoTwoCycle()
    {
        var x = Var.New();
        var r = Var.New();
        var at = new IteratedMap((x, r * x * (1 - x))).With((r, 3));

        // the reduced equation has the double root 2/3, which is the fixed point
        var two = at.PeriodicOrbits(2);

        Assert.Empty(two.Orbits);
        Assert.Equal(SolutionStatus.Complete, two.Status);
        var fixedPoints = at.FixedPoints();
        Assert.Equal(FixedPointStability.Unstable, fixedPoints.Orbits[0].Stability);
        Assert.Equal(FixedPointStability.Undecided, fixedPoints.Orbits[1].Stability);
    }

    [Fact]
    public void LogisticAtFour()
    {
        var x = Var.New();
        var r = Var.New();
        var at = new IteratedMap((x, r * x * (1 - x))).With((r, 4));

        // x = sin^2(t) doubles the angle: period n has (number of points of exact period n)/n orbits
        // and the multipliers -+2^n
        var two = Assert.Single(at.PeriodicOrbits(2).Orbits);
        Close(-4, two.Multiplier!);
        var three = at.PeriodicOrbits(3);
        Assert.Equal(SolutionStatus.Complete, three.Status);
        Assert.Equal(2, three.Orbits.Length);
        Assert.Equal([-8.0, 8.0], three.Orbits.Select(o => Math.Round(Value(o.Multiplier!), 9)).Order());
        Assert.All(three.Orbits, o => Assert.Equal(FixedPointStability.Unstable, o.Stability));
        var four = at.PeriodicOrbits(4);
        Assert.Equal(3, four.Orbits.Length);

        // degree 30: reported as not solved, not as empty
        var five = at.PeriodicOrbits(5);
        Assert.NotEqual(SolutionStatus.Complete, five.Status);
        Assert.Empty(five.Orbits);
        Assert.NotNull(five.Equation);
    }

    [Fact]
    public void NewtonForRootTwo()
    {
        var x = Var.New();
        var newton = new IteratedMap((x, x - (x * x - 2) / (2 * x)));

        var found = newton.FixedPoints();

        // x/2 + 1/x = x gives x^2 = 2; the derivative 1/2 - 1/x^2 vanishes there
        Assert.Equal(SolutionStatus.Complete, found.Status);
        Assert.Equal(2, found.Orbits.Length);
        Close(-Math.Sqrt(2), found.Orbits[0][x][0]);
        Close(Math.Sqrt(2), found.Orbits[1][x][0]);
        Assert.All(found.Orbits, o => Assert.True(o.IsSuperstable));
        Assert.All(found.Orbits, o => Assert.Equal(FixedPointStability.AsymptoticallyStable, o.Stability));

        // no real 2-cycle: N(N(x)) = x leads to 3 x^2 = -2
        var two = newton.PeriodicOrbits(2);
        Assert.Empty(two.Orbits);
        Assert.Equal(SolutionStatus.Complete, two.Status);

        // 3/2, 17/12, 577/408
        var orbit = newton.Orbit(3, (x, new Rational(1)));
        Assert.Equal([1, new Rational(3, 2), new Rational(17, 12), new Rational(577, 408)], orbit[x].ToArray());
    }

    [Fact]
    public void ReflectionHasOnlyTwoCycles()
    {
        var x = Var.New();
        var map = new IteratedMap((x, -x));

        var one = map.FixedPoints();
        var fixedPoint = Assert.Single(one.Orbits);
        Assert.Equal(Q(0), fixedPoint[x][0]);
        Assert.Equal(FixedPointStability.Undecided, fixedPoint.Stability);

        var two = map.PeriodicOrbits(2);
        Assert.True(two.EveryPoint);
        Assert.Equal(SolutionStatus.Complete, two.Status);

        var four = map.PeriodicOrbits(4);
        Assert.False(four.EveryPoint);
        Assert.Empty(four.Orbits);
        Assert.Equal(SolutionStatus.Complete, four.Status);
    }

    [Fact]
    public void HenonWithNumbers()
    {
        var x = Var.New();
        var y = Var.New();
        var map = new IteratedMap((x, 1 - Q(7, 5) * x * x + y), (y, Q(3, 10) * x));

        // y = 3x/10 and 14 x^2 + 7 x - 10 = 0: x = (-7 -+ sqrt 609)/28
        var one = map.FixedPoints();
        Assert.Equal(SolutionStatus.Complete, one.Status);
        Assert.Equal(2, one.Orbits.Length);
        Close((-7 - Math.Sqrt(609)) / 28, one.Orbits[0][x][0]);
        Close((-7 + Math.Sqrt(609)) / 28, one.Orbits[1][x][0]);
        Assert.All(one.Orbits, o => Assert.Equal(FixedPointStability.Unstable, o.Stability));

        // the two points x, x' of the 2-cycle have x + x' = (1 - b)/a = 1/2, x x' = ((1 - b)^2 - a)/a^2 = -13/28
        var two = Assert.Single(map.PeriodicOrbits(2).Orbits);
        Close(0.5, two[x][0] + two[x][1]);
        Close(-13.0 / 28, two[x][0] * two[x][1]);
        Close(Value(Q(3, 10) * two[x][1]), two[y][0]);
        // det of the product of the Jacobians is (-b)^2
        var m = two.Jacobian!;
        Close(0.09, m[0, 0] * m[1, 1] - m[0, 1] * m[1, 0]);
    }

    [Fact]
    public void HenonWithLetters()
    {
        var x = Var.New();
        var y = Var.New();
        var a = Var.New();
        var b = Var.New();
        var map = new IteratedMap((x, 1 - a * x * x + y), (y, b * x));

        var one = map.FixedPoints();
        Assert.Equal(2, one.Orbits.Length);
        foreach (var orbit in one.Orbits)
        {
            var (u, v) = (orbit[x][0], orbit[y][0]);
            Zero(1 - a * u * u + v - u, (a, 2), (b, 3));
            Zero(b * u - v, (a, 2), (b, 3));
            Assert.NotEmpty(orbit.Conditions);
        }

        // no closed form is claimed for the 2-cycle with two letters
        Assert.NotEqual(SolutionStatus.Complete, map.PeriodicOrbits(2).Status);
    }

    [Fact]
    public void TentOrbitAndItsTwoCycleAreExact()
    {
        var x = Var.New();
        var tent = new IteratedMap((x, 1 - Fn.Abs(2 * x - 1)));

        var orbit = tent.Orbit(4, (x, new Rational(1, 7)));

        Assert.Equal([new Rational(1, 7), new Rational(2, 7), new Rational(4, 7), new Rational(6, 7), new Rational(2, 7)], orbit[x].ToArray());
        var cycles = tent.PeriodicOrbits(2);
        Assert.Equal(SolutionStatus.Complete, cycles.Status);
        Assert.Equal([(Expression)new Rational(2, 5), new Rational(4, 5)],
            Assert.Single(cycles.Orbits).Points.Select(p => p.Values.Single()));
    }

    [Fact]
    public void CompiledOrbitAndCobweb()
    {
        var x = Var.New();
        var r = Var.New();
        var map = new IteratedMap((x, r * x * (1 - x)));

        // r = 16/5: the attracting 2-cycle (21 -+ sqrt 21)/32
        var orbit = map.Compile<double>((r, 3.2)).Orbit(2000, (x, 0.2));
        double[] last = [.. orbit[x][^2..].Order()];
        Assert.Equal((21 - Math.Sqrt(21)) / 32, last[0], 1e-9);
        Assert.Equal((21 + Math.Sqrt(21)) / 32, last[1], 1e-9);

        var steps = map.Orbit(2, (x, new Rational(1, 3)), (r, 4)).Cobweb;
        var (start, one, two) = (new Rational(1, 3), new Rational(8, 9), new Rational(32, 81));
        Assert.Equal([(start, start), (start, one), (one, one), (one, two), (two, two)], steps.ToArray());
    }

    [Fact]
    public void Misuse()
    {
        var x = Var.New();
        var r = Var.New();
        var map = new IteratedMap((x, r * x * (1 - x)));
        var y = Var.New();
        var two = new IteratedMap((x, r * y), (y, x));

        Assert.Throws<ArgumentException>(() => new IteratedMap());
        Assert.Throws<ArgumentException>(() => new IteratedMap((x, x), (x, x)));
        Assert.Throws<ArgumentOutOfRangeException>(() => map.PeriodicOrbits(0));
        Assert.Throws<NotSupportedException>(() => map.PeriodicOrbits(10));
        Assert.Throws<ArgumentException>(() => map.PeriodDoublings(x));
        Assert.Throws<InvalidOperationException>(() => two.PeriodDoublings(r));
        Assert.ThrowsAny<ArgumentException>(() => map.Orbit(3, (x, new Rational(1, 3))));
        Assert.Throws<ArgumentOutOfRangeException>(() => map.Orbit(-1, (x, new Rational(1, 3)), (r, 4)));
        Assert.ThrowsAny<ArgumentException>(() => map.Compile<double>().Orbit(1, (x, 0.5)));
        Assert.ThrowsAny<ArgumentException>(() => map.With((x, 1)));
        // the digits double with every step
        var error = Assert.Throws<InvalidOperationException>(() => map.Orbit(40, (x, new Rational(1, 3)), (r, 4)));
        Assert.Contains("Compile", error.Message);
    }

    [Fact]
    public void TextShowsTheRules()
    {
        var x = Var.New();
        var y = Var.New();
        Assert.Equal($"x → {y + 1}, y → {2 * x}", new IteratedMap((x, y + 1), (y, 2 * x)).ToString());
    }
}
