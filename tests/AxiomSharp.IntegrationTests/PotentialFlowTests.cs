using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Physics;

namespace AxiomSharp.IntegrationTests;

public class PotentialFlowTests
{
    private static double Number(Expression e) => e.Evaluate(40).ToDouble();

    private static (double U, double V) At(PotentialFlow flow, Rational x, Rational y)
    {
        var v = flow.Velocity(x, y);
        return (Number(v.U.Value), Number(v.V.Value));
    }

    // u = d(phi)/dx = d(psi)/dy, v = d(phi)/dy = -d(psi)/dx, and both satisfy Laplace's equation (five point stencil)
    [Fact]
    public void VelocityIsTheGradientOfPotentialAndStreamFunction()
    {
        var flow = PotentialFlow.Uniform(2, new Rational(1, 5)) + PotentialFlow.Source(3, -2, 1) + PotentialFlow.Vortex(5, 1, -1)
            + PotentialFlow.Doublet(4, new Rational(1, 3), -1, -2) + PotentialFlow.Corner(new Rational(1, 7), 3);
        Rational x = new(13, 10), y = new(7, 10), h = new(1, 100_000);
        var (u, v) = At(flow, x, y);
        double Phi(Rational a, Rational b) => Number(flow.Potential(a, b).Value);
        double Psi(Rational a, Rational b) => Number(flow.StreamFunction(a, b).Value);
        var step = 2 * h.ToDouble();

        Assert.Equal(u, (Phi(x + h, y) - Phi(x - h, y)) / step, 1e-6);
        Assert.Equal(v, (Phi(x, y + h) - Phi(x, y - h)) / step, 1e-6);
        Assert.Equal(u, (Psi(x, y + h) - Psi(x, y - h)) / step, 1e-6);
        Assert.Equal(-v, (Psi(x + h, y) - Psi(x - h, y)) / step, 1e-6);
        var laplace = (Psi(x + h, y) + Psi(x - h, y) + Psi(x, y + h) + Psi(x, y - h) - (4 * Psi(x, y))) / (h.ToDouble() * h.ToDouble());
        Assert.Equal(0, laplace, 1e-4);
    }

    [Fact]
    public void NonIntegerCornerIsHarmonicToo()
    {
        var flow = PotentialFlow.Corner(1, new Rational(2, 3));
        Rational x = new(1, 2), y = new(3, 4), h = new(1, 100_000);
        double Psi(Rational a, Rational b) => Number(flow.StreamFunction(a, b).Value);

        Assert.Equal(At(flow, x, y).U, (Psi(x, y + h) - Psi(x, y - h)) / (2 * h.ToDouble()), 1e-6);
    }

    // round an edge (n = 1/2) the walls are both sides of the positive x axis: the flow has no component across them
    [Fact]
    public void BelowTheAxisTheCornerStaysOnOneBranch()
    {
        var edge = PotentialFlow.Corner(1, new Rational(1, 2));
        Rational x = new(1, 2), h = new(1, 1_000_000);

        Assert.Equal(0, At(edge, x, h).V, 1e-2);
        Assert.Equal(0, At(edge, x, -h).V, 1e-2);
        Assert.Equal(-At(edge, x, h).U, At(edge, x, -h).U, 1e-2);
        Assert.Contains("polyline", edge.ToSvg(-2, 2, -2, 2));
    }

    // no flow through the surface: x u + y v = 0 on x^2 + y^2 = a^2
    [Theory]
    [InlineData(3, 4)]
    [InlineData(-4, 3)]
    [InlineData(-5, 12)]
    public void TheCylinderIsAStreamline(int x, int y)
    {
        var r = (int)Math.Sqrt((x * x) + (y * y));
        var flow = PotentialFlow.Cylinder(7, 2, -11);
        var (u, v) = At(flow, new Rational(2 * x, r), new Rational(2 * y, r));

        Assert.Equal(0, (x * u) + (y * v), 1e-12);
    }

    // the lift of Kutta and Joukowsky against the integral of the pressure over the cylinder; the drag vanishes
    [Fact]
    public void LiftIsTheIntegralOfThePressure()
    {
        const double Density = 1.2, Speed = 10, Radius = 0.5;
        var flow = PotentialFlow.Cylinder((Rational)10, new Rational(1, 2), -8);
        double lift = 0, drag = 0;
        const int N = 48;
        for (var i = 0; i < N; i++)
        {
            var angle = 2 * Math.PI * i / N;
            var x = new Rational((long)Math.Round(Radius * Math.Cos(angle) * 1e15), 1_000_000_000_000_000);
            var y = new Rational((long)Math.Round(Radius * Math.Sin(angle) * 1e15), 1_000_000_000_000_000);
            var pressure = 0.5 * Density * Speed * Speed * Number(flow.PressureCoefficient(x, y));
            lift -= pressure * Math.Sin(angle) * Radius * 2 * Math.PI / N;
            drag -= pressure * Math.Cos(angle) * Radius * 2 * Math.PI / N;
        }

        Assert.Equal(1.2 * 10 * 8, Number(flow.LiftPerLength(new Rational(12, 10)).Value), 1e-12);
        Assert.Equal(96, lift, 1e-8);
        Assert.Equal(0, drag, 1e-8);
    }

    private static (double X, double Y)[] Stagnation(PotentialFlow flow)
    {
        var result = flow.Stagnation();
        Assert.Equal(StagnationStatus.Solved, result.Status);
        return [.. result.Points.Select(p => (Number(p.X.Value), Number(p.Y.Value))).OrderBy(p => p.Item1).ThenBy(p => p.Item2)];
    }

    private static void Same((double X, double Y)[] expected, (double X, double Y)[] actual)
    {
        Assert.Equal(expected.Length, actual.Length);
        foreach (var (e, a) in expected.Zip(actual))
        {
            Assert.Equal(e.X, a.X, 1e-12);
            Assert.Equal(e.Y, a.Y, 1e-12);
        }
    }

    // on the cylinder the tangential speed is -2 U sin t + Gamma / (2 pi a)
    [Fact]
    public void StagnationPointsOfTheCylinder()
    {
        Same([(-2, 0), (2, 0)], Stagnation(PotentialFlow.Cylinder(3, 2)));
        // Gamma = -4 pi U a sin(30 degrees)
        Same([(-Math.Sqrt(3), -1), (Math.Sqrt(3), -1)], Stagnation(PotentialFlow.Cylinder(3, 2, -12 * Expression.Pi)));
        // Gamma = -8 pi U a: both meet at the lowest point
        Same([(0, -2)], Stagnation(PotentialFlow.Cylinder(3, 2, -24 * Expression.Pi)));
        // Gamma = -12 pi U a: z = -i a (3 +- sqrt 5)/2, one of them inside the body
        var strong = PotentialFlow.Cylinder(3, 2, -36 * Expression.Pi);
        Same([(0, -3 - Math.Sqrt(5)), (0, -3 + Math.Sqrt(5))], Stagnation(strong));
        Assert.Equal(-3 - Math.Sqrt(5), Number(strong.Stagnation().Points.Single(p => !p.InsideBody).Y.Value), 1e-12);
    }

    [Fact]
    public void StagnationPointsOfOtherFlows()
    {
        // a source in a stream rests at x = -m / (2 pi U)
        Same([(-2, 0)], Stagnation(PotentialFlow.Uniform(1) + PotentialFlow.Source(4 * Expression.Pi)));
        Same([(0, 0)], Stagnation(PotentialFlow.Source(1, -1) + PotentialFlow.Source(1, 1)));
        Same([(0, 0)], Stagnation(PotentialFlow.Corner(1, 2)));
        Same([(0, 0)], Stagnation(PotentialFlow.Corner(1, new Rational(3, 2))));
        Assert.Empty(PotentialFlow.Vortex(1).Stagnation().Points);
        Assert.Equal(StagnationStatus.EverywhereAtRest, (PotentialFlow.Source(1) + PotentialFlow.Source(-1)).Stagnation().Status);
        var three = PotentialFlow.Uniform(1) + PotentialFlow.Source(1, -1) + PotentialFlow.Source(2, 1) + PotentialFlow.Source(1, 0, 2);
        Assert.Equal(StagnationStatus.NotSolvedExactly, three.Stagnation().Status);
        // a complex discriminant: the points found are at rest
        var skew = PotentialFlow.Uniform(1) + PotentialFlow.Source(3, -1) + PotentialFlow.Vortex(2, 1, 1);
        var points = Stagnation(skew);
        Assert.Equal(2, points.Length);
        foreach (var p in skew.Stagnation().Points)
        {
            var v = skew.Velocity(p.X.Value, p.Y.Value);
            Assert.Equal(0, Number(v.U.Value), 1e-12);
            Assert.Equal(0, Number(v.V.Value), 1e-12);
        }
    }

    // in the frame of the stream the equation has exact coefficients: one pole gives a linear or quadratic equation
    [Theory]
    [InlineData(1, 4)]
    [InlineData(-1, 4)]
    [InlineData(-7, 3)]
    [InlineData(2, 1)]
    public void ObliqueStreamsAreAtRestAtTheirStagnationPoints(int numerator, int denominator)
    {
        Rational angle = new(numerator, denominator), a = new(3, 2), b = -2;
        var stream = PotentialFlow.Uniform(2, angle);
        var linear = stream + PotentialFlow.Source(3, a, b) + PotentialFlow.Vortex(5, a, b);
        var doublet = stream + PotentialFlow.Doublet(16 * Expression.Pi, angle, a, b);

        AtRest(linear, 1);
        AtRest(doublet, 2);
        AtRest(doublet + PotentialFlow.Vortex(40, a, b) + PotentialFlow.Source(1, a, b), 2);

        // a doublet along the stream is a cylinder: 2 U = m / (2 pi r^2) gives r = 2, on the line of the stream
        var expected = new[] { -2.0, 2.0 }
            .Select(r => (X: 1.5 + (r * Math.Cos(angle.ToDouble())), Y: -2 + (r * Math.Sin(angle.ToDouble()))))
            .OrderBy(p => p.X).ToArray();
        Same(expected, Stagnation(doublet));
    }

    [Fact]
    public void ObliqueStreamsBeyondOneCentreAreNotClaimed()
    {
        var stream = PotentialFlow.Uniform(1, new Rational(1, 4));

        Assert.Empty(stream.Stagnation().Points);
        Assert.Equal(StagnationStatus.Solved, stream.Stagnation().Status);
        AtRest(PotentialFlow.Uniform(1, Expression.Pi / 4) + PotentialFlow.Source(1), 1);
        foreach (var flow in new[]
        {
            stream + PotentialFlow.Source(1, -1) + PotentialFlow.Source(1, 1),
            stream + PotentialFlow.Uniform(1) + PotentialFlow.Source(1),
            stream + PotentialFlow.Doublet(1),
        })
        {
            Assert.Equal(StagnationStatus.NotSolvedExactly, flow.Stagnation().Status);
        }
    }

    private static void AtRest(PotentialFlow flow, int count)
    {
        var result = flow.Stagnation();
        Assert.Equal(StagnationStatus.Solved, result.Status);
        Assert.Equal(count, result.Points.Length);
        foreach (var p in result.Points)
        {
            var v = flow.Velocity(p.X.Value, p.Y.Value);
            Assert.Equal(0, Number(v.U.Value), 1e-12);
            Assert.Equal(0, Number(v.V.Value), 1e-12);
        }
    }

    // a flat plate of chord c = 4b has L' = pi rho U^2 c sin(alpha)
    [Fact]
    public void FlatPlateLift()
    {
        var plate = new JoukowskiAerofoil(10, new Rational(1, 10), new Rational(1, 4));

        Assert.Equal(Math.PI * 1.2 * 100 * Math.Sin(0.1), Number(plate.LiftPerLength(new Rational(12, 10)).Value), 1e-9);
        Assert.Equal(10 * Math.Cos(0.1), Number(plate.TrailingEdgeSpeed.Value), 1e-12);
    }

    // lift from the pressure on the mapped surface, perpendicular to the stream
    [Fact]
    public void AerofoilLiftIsTheIntegralOfThePressure()
    {
        var wing = new JoukowskiAerofoil(10, new Rational(1, 10), 1, new Rational(-1, 8), new Rational(1, 10));
        const int N = 240;
        var points = new (double X, double Y)[N];
        var pressure = new double[N];
        double fx = 0, fy = 0;
        static Rational Angle(double t) => new((long)Math.Round(t * 1e12), 1_000_000_000_000);
        for (var i = 0; i < N; i++)
        {
            var p = wing.Surface(Angle(2 * Math.PI * i / N));
            points[i] = (Number(p.X.Value), Number(p.Y.Value));
            pressure[i] = 0.5 * 100 * Number(wing.PressureCoefficient(Angle(2 * Math.PI * (i + 0.5) / N)));
        }

        for (var i = 0; i < N; i++)
        {
            var (a, b) = (points[i], points[(i + 1) % N]);
            fx -= pressure[i] * (b.Y - a.Y);
            fy += pressure[i] * (b.X - a.X);
        }

        var lift = (-fx * Math.Sin(0.1)) + (fy * Math.Cos(0.1));
        var expected = Number(wing.LiftPerLength(1).Value);
        Assert.Equal(expected, lift, expected * 5e-3);
        Assert.Equal(0, (fx * Math.Cos(0.1)) + (fy * Math.Sin(0.1)), expected * 5e-3);
    }

    // the speed next to the trailing edge tends to the stated finite value
    [Fact]
    public void TrailingEdgeIsSmooth()
    {
        var wing = new JoukowskiAerofoil(10, new Rational(1, 10), 1, new Rational(-1, 8), new Rational(1, 10));
        // the trailing edge is at theta = -beta = -asin(mu_y / a)
        var edge = -Math.Asin(0.1 / Number(wing.Radius.Value));
        var near = wing.PressureCoefficient(new Rational((long)Math.Round((edge + 1e-6) * 1e15), 1_000_000_000_000_000));

        Assert.Equal(Number(wing.TrailingEdgeSpeed.Value) / 10, Math.Sqrt(1 - Number(near)), 1e-4);
    }

    [Fact]
    public void Misuse()
    {
        Assert.Throws<ArgumentException>(() => PotentialFlow.Source(1).Velocity(0, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => PotentialFlow.Cylinder(1, -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => PotentialFlow.Corner(1, new Rational(1, 4)));
        Assert.Throws<InvalidOperationException>(() => PotentialFlow.Cylinder(1, 1) + PotentialFlow.Cylinder(1, 2));
        Assert.Throws<InvalidOperationException>(() => PotentialFlow.Uniform(1).LiftPerLength(1));
        Assert.Throws<InvalidOperationException>(() => PotentialFlow.Source(1).PressureCoefficient(1, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new JoukowskiAerofoil(1, 0, 1, new Rational(1, 10)));
        Assert.Throws<ArgumentException>(() => PotentialFlow.Uniform(1).ToSvg(1, 1, 0, 1));
        Assert.Throws<ArgumentException>(() => PotentialFlow.Source(1, Expression.Variable("a")));
    }

    [Fact]
    public void Pictures()
    {
        var svg = PotentialFlow.Cylinder(1, 1, -4).ToSvg(-3, 3, -2, 2);
        var wing = new JoukowskiAerofoil(10, new Rational(1, 10), 1, new Rational(-1, 8), new Rational(1, 10)).ToSvg();

        Assert.Contains("x in m", svg);
        Assert.Contains("polyline", svg);
        Assert.Contains("polyline", wing);
        Assert.DoesNotContain("NaN", svg + wing);
    }
}
