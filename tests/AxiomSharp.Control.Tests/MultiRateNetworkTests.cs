using AxiomSharp.Core.NumberSystems;
using AxiomSharp.LinearAlgebra;

namespace AxiomSharp.Control.Tests;

public class MultiRateNetworkTests
{
    private static DiscreteStateSpace Block(string a, string b, string c, string d, Rational time) =>
        new(Matrix.Parse(a), Matrix.Parse(b), Matrix.Parse(c), Matrix.Parse(d), time);

    private static DiscreteStateSpace Plant => Block("[[1/2]]", "[[1]]", "[[1]]", "[[1/4]]", new(1, 2));

    private static DiscreteStateSpace Control => Block("[[1/3]]", "[[1]]", "[[1]]", "[[1]]", new(3, 4));

    private static DiscreteStateSpace Sensor => Block("[[-1/5]]", "[[1]]", "[[2]]", "[[1/2]]", new(1, 1));

    [Fact]
    public void TwoBlocksGiveLiftedFeedback()
    {
        var network = DiscreteStateSpace.LiftedNetwork(
            [new(Plant), new(Control)],
            Matrix.Parse("[[0,-1],[1,0]]"), Matrix.Parse("[[1],[0]]"), Matrix.Parse("[[1,0]]"), Plant.SampleTime, Plant.SampleTime);
        var expected = Plant.LiftedFeedback(Control);
        Assert.Equal(expected.ToTransferMatrix(), network.ToTransferMatrix());
    }

    [Theory]
    [InlineData(0, 0, 0)]
    [InlineData(1, 0, 1)]
    public void ThreeRatesAgreeWithSampleBySample(int plantQuarters, int controlQuarters, int sensorQuarters)
    {
        // series controller then plant, sensor in the feedback path, at periods 1/2, 3/4 and 1
        DiscreteStateSpace[] blocks = [Control, Plant, Sensor];
        Rational[] offsets = [new(controlQuarters, 4), new(plantQuarters, 4), new(sensorQuarters, 4)];
        var network = DiscreteStateSpace.LiftedNetwork(
            [new(blocks[0], offsets[0]), new(blocks[1], offsets[1]), new(blocks[2], offsets[2])],
            Matrix.Parse("[[0,0,-1],[1,0,0],[0,1,0]]"), Matrix.Parse("[[1],[0],[0]]"), Matrix.Parse("[[0,1,0]]"),
            new(1, 2), new(1, 4));
        Assert.Equal((Rational)3, network.SampleTime);
        Assert.Equal(6, network.Inputs);
        Assert.Equal(12, network.Outputs);

        // simulate two periods on the grid of quarters: states, held outputs and the held input
        var x = new Rational[3];
        var y = new Rational[3];
        var reference = Enumerable.Range(1, 12).Select(i => new Rational(i * i % 7 - 3, i)).ToArray();
        var expected = new List<Rational>();
        Rational A(int i) => Entry(blocks[i].A);
        Rational B(int i) => Entry(blocks[i].B);
        Rational C(int i) => Entry(blocks[i].C);
        Rational D(int i) => Entry(blocks[i].D);
        Rational r = 0;
        for (int t = 0; t < 24; t++)
        {
            var time = new Rational(t, 4);
            if (t % 2 == 0)
            {
                r = reference[t / 2];
            }

            var now = Enumerable.Range(0, 3).Where(i => time >= offsets[i] && ((time - offsets[i]) / blocks[i].SampleTime).IsInteger).ToArray();
            var next = (Rational[])y.Clone();
            Rational U(int i, Rational[] v) => i == 0 ? r - v[2] : v[i - 1];
            if (now.Length > 0)
            {
                // the three equations y_i = C_i x_i + D_i u_i of the sampling blocks and y_i = held value of the others
                var m = new Rational[3, 4];
                for (int i = 0; i < 3; i++)
                {
                    m[i, i] = 1;
                    if (!now.Contains(i))
                    {
                        m[i, 3] = y[i];
                        continue;
                    }

                    m[i, 3] = C(i) * x[i] + (i == 0 ? D(0) * r : 0);
                    m[i, i == 0 ? 2 : i - 1] -= i == 0 ? -D(0) : D(i);
                }

                for (int k = 0; k < 3; k++)
                {
                    for (int i = 0; i < 3; i++)
                    {
                        if (i != k)
                        {
                            var factor = m[i, k] / m[k, k];
                            for (int j = 0; j < 4; j++)
                            {
                                m[i, j] -= factor * m[k, j];
                            }
                        }
                    }
                }

                next = [m[0, 3] / m[0, 0], m[1, 3] / m[1, 1], m[2, 3] / m[2, 2]];
            }

            y = next;
            foreach (var i in now)
            {
                x[i] = A(i) * x[i] + B(i) * U(i, y);
            }

            expected.Add(y[1]);
        }

        var response = network.Simulate(Enumerable.Repeat(Rational.Zero, network.States).ToArray(), [[.. reference.Take(6)], [.. reference.Skip(6)]]);
        Assert.Equal(expected, response.SelectMany(v => v).ToList());
    }

    [Fact]
    public void BadWiringIsRejected()
    {
        var one = Block("[[0]]", "[[1]]", "[[1]]", "[[1]]", 1);
        var i = Matrix.Parse("[[1]]");
        Assert.Throws<ArgumentException>(() => DiscreteStateSpace.LiftedNetwork([], i, i, i, 1, 1));
        Assert.Throws<InvalidOperationException>(() => DiscreteStateSpace.LiftedNetwork([new(one)], i, i, i, 1, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => DiscreteStateSpace.LiftedNetwork([new(one, 1)], i, i, i, 1, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => DiscreteStateSpace.LiftedNetwork([new(one)], i, i, i, new(1, 17), 1));
    }

    private static Rational Entry(Matrix m) => ((Core.Expressions.ConstantExpression)m[0, 0]).Value;
}
