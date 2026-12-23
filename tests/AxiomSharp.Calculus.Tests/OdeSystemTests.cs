using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Core.Solving;
using Xunit;

namespace AxiomSharp.Calculus.Tests;

/// <summary>Systems of differential equations through <see cref="DifferentialSolver"/>.</summary>
public class OdeSystemTests
{
    private static void Same(DifferentialSystemSolution s, double t, params double[] expected)
    {
        var v = s.ValueAt(Rational.FromDouble(t));
        for (int i = 0; i < expected.Length; i++)
        {
            Assert.Equal(expected[i], v[i], 1e-8 * (1 + Math.Abs(expected[i])));
        }
    }

    [Fact]
    public void Linear_systems()
    {
        var rotation = Solver.DifferentialSystem((t, x, y) => [y, -x]);
        Assert.Equal(SolutionStatus.Complete, rotation.Status);
        Same(rotation.At(0, 1, 0), 2, Math.Cos(2), -Math.Sin(2));
        // initial time 1: cos(t - 1), -sin(t - 1)
        Same(rotation.At(1, 1, 0), 3, Math.Cos(2), -Math.Sin(2));
        // eigenvalues 3 and -1 for (1 2; 2 1): (1, 1) e^3t and (1, -1) e^-t; start (2, 0) = sum of both
        Same(Solver.DifferentialSystem((t, x, y) => [x + 2 * y, 2 * x + y]).At(0, 2, 0), 1, Math.Exp(3) + Math.Exp(-1), Math.Exp(3) - Math.Exp(-1));
        // defective matrix (1 1; 0 1): e^t (1 + t), e^t
        Same(Solver.DifferentialSystem((t, x, y) => [x + y, y]).At(0, 1, 1), 2, 3 * Math.Exp(2), Math.Exp(2));
    }

    [Fact]
    public void Forced_system_with_shifted_start()
    {
        // x' = 1, y' = x + t with x(1) = 1, y(1) = 1: x = t, y = t^2
        var s = Solver.DifferentialSystem((t, x, y) => [1, x + t]).At(1, 1, 1);
        Assert.Equal(SolutionStatus.Complete, s.Status);
        Same(s, 3, 3, 9);
        // b(t) = 1/t is singular at 0, but not at the start t = 1: x = ln t, y = t ln t - t + 1
        Same(Solver.DifferentialSystem((t, x, y) => [1 / t, x]).At(1, 0, 0), 2, Math.Log(2), 2 * Math.Log(2) - 1);
    }

    [Fact]
    public void Three_and_more_functions()
    {
        // x' = y, y' = z, z' = 0 with (0, 0, 2): t^2, 2t, 2
        Same(Solver.DifferentialSystem((t, x, y, z) => [y, z, 0]).At(0, 0, 0, 2), 3, 9, 6, 2);
        // u'''' = u with the initial values of cos t
        var c = Math.Cos(1);
        var d = Math.Sin(1);
        Same(Solver.DifferentialSystem(4, (t, u) => [u[1], u[2], u[3], u[0]]).At(0, 1, 0, -1, 0), 1, c, -d, -c, d);
    }

    [Fact]
    public void Nonlinear_system_is_numerical()
    {
        // predator and prey: x' = x - xy, y' = xy - y has the constant x + y - ln(xy)
        var s = Solver.DifferentialSystem((t, x, y) => [x - x * y, x * y - y]);
        Assert.Equal(SolutionStatus.Unknown, s.Status);
        var v = s.At(0, 2, 1).ValueAt(5);
        Assert.Equal(3 - Math.Log(2), v[0] + v[1] - Math.Log(v[0] * v[1]), 1e-8);
        // x' = -y - x(x^2 + y^2 - 1), y' = x - y(x^2 + y^2 - 1) stays on the unit circle: cos t, sin t
        Same(Solver.DifferentialSystem((t, x, y) => [-y - x * (x * x + y * y - 1), x - y * (x * x + y * y - 1)]).At(0, 1, 0), 3, Math.Cos(3), Math.Sin(3));
    }

    [Fact]
    public void Errors()
    {
        Assert.Throws<ArgumentException>(() => Solver.DifferentialSystem((t, x, y) => [y]));
        var s = Solver.DifferentialSystem((t, x, y) => [y, -x]);
        Assert.Throws<ArgumentException>(() => s.At(0, 1));
        Assert.Throws<InvalidOperationException>(() => s.ValueAt(1));
    }
}
