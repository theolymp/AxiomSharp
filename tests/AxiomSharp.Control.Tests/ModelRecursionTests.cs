using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.LinearAlgebra;
using Xunit;
using Expression = AxiomSharp.Core.Expressions.Expression;

namespace AxiomSharp.Control.Tests;

public class ModelRecursionTests
{
    private static readonly Rational[] Input = [.. Enumerable.Range(0, 16).Select(i => new Rational((i * 7 % 5) - 2, 3))];

    [Fact]
    public void TransferFunction_MatchesItsDifferenceEquation()
    {
        // G = (z + 1/3) / (z^2 - z/2 + 1/8): y_n = y_{n-1}/2 - y_{n-2}/8 + u_{n-1} + u_{n-2}/3
        var g = DiscreteTransferFunction.Of([1, new(1, 3)], [1, new(-1, 2), new(1, 8)], 1);
        var running = g.ToRecursion<double>().Start();
        var y = new Rational[Input.Length];
        for (int n = 0; n < Input.Length; n++)
        {
            y[n] = (n >= 1 ? y[n - 1] / 2 + Input[n - 1] : Rational.Zero)
                + (n >= 2 ? (Input[n - 2] / 3) - (y[n - 2] / 8) : Rational.Zero);
            Assert.Equal(y[n].ToDouble(), running.Next(Input[n].ToDouble()), 1e-14);
        }

        var improper = DiscreteTransferFunction.Of([1, 0, 0], [1, 1], 1);
        Assert.Throws<ArgumentException>(() => improper.ToRecursion<double>());
    }

    [Fact]
    public void StateSpace_WithSeveralInputsAndOutputs_MatchesTheExactSimulation()
    {
        var a = new Matrix(new Expression[,] { { new Rational(1, 2), new Rational(1, 3) }, { new Rational(-1, 5), new Rational(1, 4) } });
        var b = new Matrix(new Expression[,] { { 1, 0 }, { new Rational(1, 7), 2 } });
        var c = new Matrix(new Expression[,] { { 1, 1 }, { 0, new Rational(2, 3) } });
        var d = new Matrix(new Expression[,] { { 0, new Rational(1, 9) }, { 1, 0 } });
        var model = new DiscreteStateSpace(a, b, c, d, 1);
        Rational[] x0 = [1, -1];
        IReadOnlyList<Rational>[] inputs = [.. Input.Select(u => (IReadOnlyList<Rational>)[u, 1 - u])];
        var expected = model.Simulate(x0, inputs);
        var running = model.ToRecursion<double>(x0).Start();
        var output = new double[2];
        for (int n = 0; n < inputs.Length; n++)
        {
            running.Next([inputs[n][0].ToDouble(), inputs[n][1].ToDouble()], output);
            Assert.Equal(expected[n][0].ToDouble(), output[0], 1e-14);
            Assert.Equal(expected[n][1].ToDouble(), output[1], 1e-14);
        }

        Assert.Throws<ArgumentException>(() => model.ToRecursion<double>([1]));
    }
}
