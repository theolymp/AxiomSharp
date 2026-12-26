using AxiomSharp.Control;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.LinearAlgebra;

namespace AxiomSharp.Control.Tests;

public class DiscreteMimoTests
{
    private static Matrix M(string s) => Matrix.Parse(s);

    private static Rational Q(int n, int d) => new(n, d);

    // two decoupled states, the second one also read by the first output
    private static DiscreteStateSpace Plant => new(M("[[1/2,0],[0,1/3]]"), M("[[1,0],[0,1]]"), M("[[1,1],[0,1]]"), M("[[0,0],[0,0]]"), 1);

    private static DiscreteTransferFunction H(int pole) => DiscreteTransferFunction.Of([pole], [pole, -1], 1);   // 1/(z - 1/pole)

    [Fact]
    public void SimulationStepAndImpulseOfEachInput()
    {
        // x1+ = x1/2 + u1, x2+ = x2/3 + u2, y1 = x1 + x2, y2 = x2
        var y = Plant.Simulate([1, 3], [[1, 0], [0, 1], [0, 0]]);
        Assert.Equal([4, 3], y[0]);
        Assert.Equal([Q(5, 2), 1], y[1]);                   // x = (3/2, 1)
        Assert.Equal([Q(3, 4) + Q(4, 3), Q(4, 3)], y[2]);   // x = (3/4, 4/3)

        var step = Plant.StepResponse(4, input: 1);         // x2 = 0, 1, 4/3, 13/9
        Assert.Equal([0, 1, Q(4, 3), Q(13, 9)], step.Select(s => s[0]));
        Assert.Equal(step.Select(s => s[0]), step.Select(s => s[1]));

        var impulse = Plant.ImpulseResponse(4, input: 0);   // x1 = 0, 1, 1/2, 1/4
        Assert.Equal([0, 1, Q(1, 2), Q(1, 4)], impulse.Select(s => s[0]));
        Assert.All(impulse, s => Assert.Equal(0, s[1]));
    }

    [Fact]
    public void SisoImpulseAndShapeChecks()
    {
        var lag = new DiscreteStateSpace(M("[[1/2]]"), M("[[1]]"), M("[[1]]"), M("[[5]]"), 1);
        Assert.Equal([5, 1, Q(1, 2)], lag.ImpulseResponse(3));
        Assert.Throws<ArgumentException>(() => Plant.Simulate([0, 0], [[1]]));
        Assert.Throws<ArgumentException>(() => Plant.Simulate([0], [[1, 1]]));
        Assert.Throws<ArgumentOutOfRangeException>(() => Plant.StepResponse(3, input: 2));
        Assert.Throws<ArgumentOutOfRangeException>(() => Plant.ImpulseResponse(-1, input: 0));
    }

    [Fact]
    public void TransferMatrixOfAMimoModel()
    {
        var g = Plant.ToTransferMatrix();
        Assert.Equal((2, 2), (g.Rows, g.Columns));
        Assert.Equal(1, g.SampleTime);
        Assert.Equal(H(2), g[0, 0]);
        Assert.Equal(H(3), g[0, 1]);
        Assert.Equal(DiscreteTransferFunction.Of([0], [1], 1), g[1, 0]);
        Assert.Equal(H(3), g[1, 1]);
        Assert.True(g.IsStable);
        Assert.Equal(2, g.Evaluate(1)[0, 0]);               // DC gain 1/(1 - 1/2)
        var z = Expression.Variable("z");
        Assert.Equal(2, g.ToMatrix(z)[0, 0].Evaluate(z.Is(1)));
    }

    [Fact]
    public void StaticOutputFeedbackMatchesTheTransferMatrixLoop()
    {
        // u = r - y: A - C = [[-1/2, -1], [0, -2/3]]
        var closed = Plant.Feedback(M("[[1,0],[0,1]]"));
        Assert.Equal(M("[[-1/2,-1],[0,-2/3]]").ToString(), closed.A.ToString());
        Assert.True(closed.IsExact);
        Assert.Equal(Plant.ToTransferMatrix().Feedback(), closed.ToTransferMatrix());
        var positive = Plant.Feedback(M("[[1,0],[0,1]]"), positive: true);
        Assert.Equal(Plant.ToTransferMatrix().Feedback(positive: true), positive.ToTransferMatrix());
    }

    [Fact]
    public void DynamicFeedbackWithAlgebraicLoop()
    {
        // both paths with feed-through: the loop equation y = C x + D (r - yk) is solved at each instant
        var plant = new DiscreteStateSpace(M("[[1/2,0],[0,1/3]]"), M("[[1,0],[0,1]]"), M("[[1,1],[0,1]]"), M("[[1,0],[2,1]]"), 1);
        var controller = new DiscreteStateSpace(M("[[1/5]]"), M("[[1,2]]"), M("[[1],[0]]"), M("[[1/2,0],[0,1/4]]"), 1);
        var closed = plant.Feedback(controller);
        Assert.Equal((3, 2, 2), (closed.States, closed.Inputs, closed.Outputs));
        Assert.Equal(plant.ToTransferMatrix().Feedback(controller.ToTransferMatrix()), closed.ToTransferMatrix());

        // and against the signals: with y the closed-loop output, u = r - (controller output of y) reproduces y through the plant
        Rational[][] r = [[1, 0], [0, 2], [-1, 1], [3, 0]];
        var y = closed.Simulate([0, 0, 0], r);
        var v = controller.Simulate([0], y);
        var again = plant.Simulate([0, 0], [.. r.Select((row, k) => (IReadOnlyList<Rational>)[row[0] - v[k][0], row[1] - v[k][1]])]);
        Assert.Equal(y, again);
    }

    [Fact]
    public void SisoLoopAgreesWithTheScalarTransferFunctions()
    {
        var plant = new DiscreteStateSpace(M("[[1]]"), M("[[1/10]]"), M("[[1]]"), M("[[0]]"), 1);
        var closed = plant.Feedback(M("[[3]]"));
        var h = plant.ToTransferFunction();
        Assert.Equal(h.Feedback(DiscreteTransferFunction.Of([3], [1], 1)), closed.ToTransferFunction());
    }

    [Fact]
    public void UnsolvableAndMisshapedLoopsAreRejected()
    {
        var pass = new DiscreteStateSpace(M("[[0]]"), M("[[0]]"), M("[[0]]"), M("[[1]]"), 1);
        Assert.Throws<InvalidOperationException>(() => pass.Feedback(M("[[-1]]")));
        Assert.Throws<ArgumentException>(() => Plant.Feedback(M("[[1]]")));
        Assert.Throws<ArgumentException>(() => Plant.Feedback(pass));
        Assert.Throws<ArgumentException>(() => pass.Feedback(new DiscreteStateSpace(M("[[0]]"), M("[[0]]"), M("[[0]]"), M("[[1]]"), 2)));
        var oneOutput = new DiscreteStateSpace(M("[[0]]"), M("[[1,1]]"), M("[[1]]"), M("[[0,0]]"), 1);
        Assert.Throws<ArgumentException>(() => oneOutput.Feedback());   // unity feedback needs as many outputs as inputs
    }
}
