using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Astronomy.Tests;

public sealed class CompiledOrbitTests
{
    private static double D(Expression value) => value.Evaluate(30).ToDouble();

    // ellipses up to e = 0.999999, the parabola and hyperbolas from e = 1.000001, checked against the 30-digit position
    [Theory]
    [InlineData(0, 1)]
    [InlineData(1, 2)]
    [InlineData(999999, 1000000)]
    [InlineData(1, 1)]
    [InlineData(1000001, 1000000)]
    [InlineData(3, 1)]
    public void PositionAgreesWithTheExactOne(int numerator, int denominator)
    {
        var orbit = Orbit.FromPeriapsis(Expression.Constant(2), Expression.Constant(3),
            Expression.Constant(new Rational(numerator, denominator)));
        var fast = orbit.Compile<double>();
        foreach (var t in new[] { new Rational(0, 1), new(1, 1000), new(7, 10), new(-13, 1), new(1000, 1) })
        {
            var exact = orbit.After(Expression.Constant(t), 30);
            var (x, y) = fast.Position(t.ToDouble());
            var size = 3 + Math.Abs(D(exact.X.Value)) + Math.Abs(D(exact.Y.Value));
            // t = 1000 is many revolutions of the ellipse, where the reduction of the mean anomaly dominates
            Assert.Equal(D(exact.X.Value), x, 1e-11 * size);
            Assert.Equal(D(exact.Y.Value), y, 1e-11 * size);
        }
    }

    [Fact]
    public void SingleAndNotANumber()
    {
        // a circle of radius 1 with mu = 1: after pi/2 the body is at (0, 1)
        var circle = Orbit.Circle(Expression.Constant(1), Expression.Constant(1)).Compile<float>();
        var (x, y) = circle.Position(float.Pi / 2);
        Assert.Equal(0f, x, 1e-6f);
        Assert.Equal(1f, y, 1e-6f);
        var comet = Orbit.Hyperbola(Expression.Constant(1), Expression.Constant(1), Expression.Constant(2)).Compile<double>();
        Assert.True(double.IsNaN(comet.Position(double.NaN).X));
    }

    [Fact]
    public void ZeroVelocityAgreesWithTheExactOne()
    {
        var system = RestrictedThreeBody.Normalised(new Rational(243, 20000));
        var fast = system.Compile<double>();
        var (x, y) = (Expression.Constant(new Rational(1, 3)), Expression.Constant(new Rational(-2, 5)));
        Assert.Equal(D(system.ZeroVelocity(x, y)), fast.ZeroVelocity(1.0 / 3, -0.4), 1e-13);
        var (gx, gy) = system.ZeroVelocityGradient(x, y);
        var (fx, fy) = fast.Gradient(1.0 / 3, -0.4);
        Assert.Equal(D(gx), fx, 1e-13);
        Assert.Equal(D(gy), fy, 1e-13);
    }

    [Fact]
    public void CallsAllocateNothing()
    {
        var ellipse = Orbit.FromPeriapsis(Expression.Constant(2), Expression.Constant(3), Expression.Constant(new Rational(1, 2))).Compile<double>();
        var hyperbola = Orbit.Hyperbola(Expression.Constant(1), Expression.Constant(1), Expression.Constant(2)).Compile<double>();
        var bodies = RestrictedThreeBody.Normalised(new Rational(1, 100)).Compile<double>();
        double sum = 0;
        void Run()
        {
            for (int i = 0; i < 100; i++)
            {
                double t = i * 0.1;
                sum += ellipse.Position(t).X + hyperbola.Position(t).Y + bodies.ZeroVelocity(0.3, t) + bodies.Gradient(0.3, t).X;
            }
        }

        Run();
        Assert.Equal(0, TestSupport.Allocated.Bytes(Run));
        Assert.True(double.IsFinite(sum));
    }
}
