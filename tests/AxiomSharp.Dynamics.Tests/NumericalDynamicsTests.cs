using Xunit;

namespace AxiomSharp.Dynamics.Tests;

public sealed class NumericalDynamicsTests
{
    [Fact]
    public void HarmonicOscillatorReturnsToOnePoint()
    {
        var (x, y) = (Var.New(), Var.New());
        var flow = new DynamicalSystem((x, y), (y, -x)).Compile<double>();

        var section = flow.Poincare(y, CrossingDirection.Falling, 10, 100, (x, 1), (y, 0));
        var run = flow.Trajectory(10, (x, 1), (y, 0));

        // x = cos t, y = -sin t: y goes down through zero at the multiples of 2 pi with x = 1
        Assert.Equal(SectionStatus.Complete, section.Status);
        Assert.Equal(10, section.Count);
        Assert.All(section[x], v => Assert.Equal(1, v, 1e-7));
        Assert.All(section.ReturnTimes, t => Assert.Equal(2 * Math.PI, t, 1e-7));
        Assert.Equal(Math.Cos(3), run.At(3, x), 1e-7);
        var (px, py) = run.Phase(x, y, 11)[10];
        Assert.Equal(Math.Cos(10), px, 1e-7);
        Assert.Equal(-Math.Sin(10), py, 1e-7);
    }

    [Fact]
    public void VanDerPolCycleHasTheKnownAmplitudeAndPeriod()
    {
        var (x, y, mu) = (Var.New(), Var.New(), Var.New());
        var flow = new DynamicalSystem((x, y), (y, mu * (1 - x * x) * y - x)).Compile<double>((mu, 1));

        // maxima of x: x' = y goes from positive to negative
        var section = flow.Poincare(y, CrossingDirection.Falling, 30, 400, (x, 0.1), (y, 0));
        var exponent = flow.LargestLyapunovExponent(500, 100, (x, 0.1), (y, 0));

        // literature values for mu = 1: amplitude 2.00862, period 6.66329
        Assert.Equal(2.00862, section[x][^1], 1e-5);
        Assert.Equal(6.66329, section.ReturnTimes[^1], 1e-5);
        // the largest exponent of a stable cycle is zero
        Assert.Equal(0, exponent.Value, 0.01);
    }

    [Fact]
    public void LorenzExponentIsAboutNineTenths()
    {
        var (x, y, z) = (Var.New(), Var.New(), Var.New());
        var lorenz = new DynamicalSystem((x, 10 * (y - x)), (y, x * (28 - z) - y), (z, x * y - Expression.Constant(new Rational(8, 3)) * z));
        var flow = lorenz.Compile<double>().With(new() { RelativeTolerance = 1e-8 });

        var estimate = flow.LargestLyapunovExponent(1000, 50, (x, 1), (y, 1), (z, 1));

        // the known value is about 0.906; a finite run is within a few standard errors of it
        Assert.Equal(0.906, estimate.Value, 0.03);
        Assert.InRange(estimate.StandardError, 0.001, 0.03);
        Assert.Contains("numerical estimate", estimate.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void LogisticMapAtFourHasExponentLogTwo()
    {
        var (x, r) = (Var.New(), Var.New());
        var estimate = new IteratedMap((x, r * x * (1 - x))).Compile<double>((r, 4))
            .LargestLyapunovExponent(200_000, 100, (x, 0.3));

        // conjugate to the tent map with slope 2
        Assert.Equal(Math.Log(2), estimate.Value, 0.01);
    }

    [Fact]
    public void LogisticMapAtThreePointTwoHasATwoCycleAndANegativeExponent()
    {
        var (x, r) = (Var.New(), Var.New());
        var map = new IteratedMap((x, r * x * (1 - x)));

        var diagram = map.BifurcationDiagram<double>(r, 2.8, 3.2, 2, 2000, 4, (x, 0.3));
        var estimate = map.Compile<double>((r, 3.2)).LargestLyapunovExponent(10_000, 1000, (x, 0.3));

        // r = 2.8: the fixed point 1 - 1/r; r = 3.2: the cycle (r + 1 -+ sqrt((r-3)(r+1))) / (2r)
        Assert.All(diagram.Columns[0][x], v => Assert.Equal(1 - 1 / 2.8, v, 1e-12));
        var cycle = diagram.Columns[1][x].Order().ToArray();
        Assert.Equal((4.2 - Math.Sqrt(0.2 * 4.2)) / 6.4, cycle[0], 1e-12);
        Assert.Equal((4.2 - Math.Sqrt(0.2 * 4.2)) / 6.4, cycle[1], 1e-12);
        Assert.Equal((4.2 + Math.Sqrt(0.2 * 4.2)) / 6.4, cycle[2], 1e-12);
        Assert.Equal((4.2 + Math.Sqrt(0.2 * 4.2)) / 6.4, cycle[3], 1e-12);
        Assert.Equal(8, diagram.Points(x).Length);
        // multiplier of the cycle 4 + 2r - r^2 = 0.16, per step half its logarithm
        Assert.Equal(Math.Log(0.16) / 2, estimate.Value, 1e-9);
    }

    [Fact]
    public void EscapingOrbitsAndSuperstableOrbitsAreNamed()
    {
        var (x, r) = (Var.New(), Var.New());
        var map = new IteratedMap((x, r * x * (1 - x)));

        var diagram = map.BifurcationDiagram<double>(r, 2, 5, 2, 100, 3, (x, 0.3));
        var superstable = map.Compile<double>((r, 2)).LargestLyapunovExponent(100, 0, (x, 0.5));

        Assert.Equal(DiagramColumnStatus.Finite, diagram.Columns[0].Status);
        Assert.Equal(DiagramColumnStatus.Escaped, diagram.Columns[1].Status);
        Assert.Empty(diagram.Columns[1][x]);
        Assert.True(double.IsNegativeInfinity(superstable.Value));
    }

    [Fact]
    public void ASectionThatIsNeverReachedSaysSo()
    {
        var (x, y) = (Var.New(), Var.New());
        var section = new DynamicalSystem((x, y), (y, -x)).Compile<double>()
            .Poincare(x - 2, CrossingDirection.Either, 1, 20, (x, 1), (y, 0));

        Assert.Equal(SectionStatus.TimeElapsed, section.Status);
        Assert.Equal(0, section.Count);
    }

    [Fact]
    public void MisuseThrows()
    {
        var (x, y, a) = (Var.New(), Var.New(), Var.New());
        var system = new DynamicalSystem((x, y), (y, -a * x));
        var flow = system.Compile<double>((a, 1));
        var map = new IteratedMap((x, a * x));

        Assert.Throws<ArgumentException>(() => system.Compile<double>());
        Assert.Throws<ArgumentException>(() => system.Compile<double>((x, 1)));
        Assert.Throws<ArgumentException>(() => system.Compile<double>((a, double.NaN)));
        Assert.Throws<ArgumentException>(() => flow.Trajectory(1, (x, 1)));
        Assert.Throws<ArgumentException>(() => flow.Trajectory(1, (x, 1), (x, 2)));
        Assert.Throws<KeyNotFoundException>(() => flow.Trajectory(1, (x, 1), (y, 0))[a]);
        Assert.Throws<ArgumentException>(() => flow.Poincare(Var.New(), CrossingDirection.Either, 1, 1, (x, 1), (y, 0)));
        Assert.Throws<ArgumentException>(() => flow.LargestLyapunovExponent(0, 0, (x, 1), (y, 0)));
        Assert.Throws<ArgumentException>(() => map.BifurcationDiagram<double>(x, 0, 1, 2, 0, 1, (x, 1)));
        Assert.Throws<ArgumentException>(() => map.BifurcationDiagram<double>(a, 0, 1, 2, 0, 1));
    }
}
