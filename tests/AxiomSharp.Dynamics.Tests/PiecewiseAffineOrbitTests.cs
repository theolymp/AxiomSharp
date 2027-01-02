using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using Xunit;

namespace AxiomSharp.Dynamics.Tests;

/// <summary>Periodic orbits of maps that are affine between the kinks of absolute values.</summary>
public class PiecewiseAffineOrbitTests
{
    [Fact]
    public void TheTentMapHasAllItsCycles()
    {
        var x = Var.New();
        var tent = new IteratedMap((x, 2 - 2 * Fn.Abs(x - 1)));

        // f^n has 2^n fixed points: (2^n - sum over smaller periods) / n cycles of minimal period n
        foreach (var (period, cycles) in new[] { (1, 2), (2, 1), (3, 2), (4, 3), (5, 6) })
        {
            var orbits = tent.PeriodicOrbits(period);
            Assert.Equal(SolutionStatus.Complete, orbits.Status);
            Assert.Equal(cycles, orbits.Orbits.Length);
        }

        Assert.All(tent.PeriodicOrbits(2).Orbits, o => Assert.Equal(FixedPointStability.Unstable, o.Stability));
    }

    // a |x + b| + c - d x with fractions: every cycle returns after n steps, and every sign change of f^n(x) - x on a grid
    // lies next to a point of a cycle whose period divides n
    [Fact]
    public void CyclesAgreeWithIteration()
    {
        var x = Var.New();
        var random = new Random(1136);
        for (int i = 0; i < 200; i++)
        {
            var (a, b) = (new Rational(random.Next(-7, 8), 3), new Rational(random.Next(-4, 5), 2));
            var (c, d) = (new Rational(random.Next(-4, 5), 2), new Rational(random.Next(-2, 3), 5));
            var map = new IteratedMap((x, a * Fn.Abs(x + b) + c - d * x));
            Rational F(Rational t) => a * Rational.Abs(t + b) + c - d * t;
            int period = random.Next(1, 4);
            var points = new List<Rational>();
            bool complete = true;
            foreach (var n in Enumerable.Range(1, period).Where(n => period % n == 0))
            {
                var set = map.PeriodicOrbits(n);
                complete &= set.Status == SolutionStatus.Complete && !set.EveryPoint;
                foreach (var orbit in set.Orbits)
                {
                    var values = orbit.Points.Select(p => Assert.IsType<ConstantExpression>(p.Values.Single()).Value).ToList();
                    for (int k = 0; k < n; k++)
                    {
                        Assert.Equal(values[(k + 1) % n], F(values[k]));
                    }

                    Assert.Equal(n, values.Distinct().Count());
                    points.AddRange(values);
                }
            }

            if (!complete)
            {
                continue;
            }

            Rational Iterated(Rational t) => Enumerable.Range(0, period).Aggregate(t, (v, _) => F(v));
            var (before, previous) = (new Rational(-30), Iterated(new Rational(-30)) + 30);
            for (int k = -209; k <= 210; k++)
            {
                var t = new Rational(k, 7);
                var value = Iterated(t) - t;
                if (value.Numerator.Sign * previous.Numerator.Sign < 0 || value.IsZero)
                {
                    Assert.Contains(points, p => p >= before && p <= t);
                }

                (before, previous) = (t, value);
            }
        }
    }
}
