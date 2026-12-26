using AxiomSharp.Control;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.LinearAlgebra;

namespace AxiomSharp.Control.Tests;

public class RealizationTests
{
    private static Matrix Random(Random random, int rows, int columns, int zeros = 2) =>
        Matrix.Parse("[" + string.Join(",", Enumerable.Range(0, rows).Select(_ =>
            "[" + string.Join(",", Enumerable.Range(0, columns).Select(_ => random.Next(zeros + 1) == 0 ? random.Next(-3, 4) : 0)) + "]")) + "]");

    private static Rational At(Matrix m, int i, int j) => m[i, j].Evaluate(new Dictionary<string, Rational>());

    [Fact]
    public void DecompositionHasTheZeroBlocksOfItsGroups()
    {
        // Sparse random models: the four groups, the zero pattern of the transformed matrices and the transfer matrix are checked independently.
        var random = new Random(7);
        var seen = new HashSet<int>();
        for (int run = 0; run < 60; run++)
        {
            var model = new StateSpace(Random(random, 5, 5), Random(random, 5, 2, 5), Random(random, 2, 5, 5));
            var k = model.KalmanDecomposition();
            int[] sizes = [k.ControllableObservable, k.ControllableUnobservable, k.UncontrollableObservable, k.UncontrollableUnobservable];
            Assert.Equal(5, sizes.Sum());
            Assert.Equal(model.ControllabilityRank, sizes[0] + sizes[1]);
            Assert.Equal(model.ObservabilityRank, sizes[0] + sizes[2]);
            Assert.Equal(model.CharacteristicPolynomial, k.System.CharacteristicPolynomial);

            int Group(int i) => i < sizes[0] ? 0 : i < sizes[0] + sizes[1] ? 1 : i < sizes[0] + sizes[1] + sizes[2] ? 2 : 3;
            for (int i = 0; i < 5; i++)
            {
                bool controllable = Group(i) < 2, observable = Group(i) % 2 == 0;
                for (int j = 0; j < 5; j++)
                {
                    // nothing leads from a controllable to an uncontrollable state, or from an unobservable to an observable one
                    if ((Group(j) < 2 && !controllable) || (Group(j) % 2 == 1 && observable))
                    {
                        Assert.Equal(Rational.Zero, At(k.System.A, i, j));
                    }
                }

                for (int j = 0; j < 2; j++)
                {
                    Assert.True(controllable || At(k.System.B, i, j).IsZero);
                    Assert.True(observable || At(k.System.C, j, i).IsZero);
                }
            }

            seen.Add(sizes[0]);
            var g = model.ToTransferMatrix();
            Assert.Equal(g, k.System.ToTransferMatrix());
            if (sizes[0] == 0)
            {
                Assert.Throws<NotSupportedException>(() => model.MinimalRealization());
                continue;
            }

            var minimal = model.MinimalRealization();
            Assert.Equal(sizes[0], minimal.States);
            Assert.True(minimal.IsControllable && minimal.IsObservable);
            Assert.Equal(g, minimal.ToTransferMatrix());
            // the McMillan degree from the Smith form is an independent count
            Assert.Equal(g.Poles.Sum(p => p.Multiplicity), g.ToStateSpace().States);
            Assert.Equal(sizes[0], g.ToStateSpace().States);
        }

        Assert.True(seen.Count >= 4);
    }

    [Fact]
    public void TransferMatrixRoundTrip()
    {
        // Wide, tall and with feed-through; the wide one is realized by rows, the tall one by columns.
        TransferFunction p = TransferFunction.Of([1], [1, 1]), q = TransferFunction.Of([2, 1], [1, 2]), r = TransferFunction.Of([1, 0], [1, 3, 2]);
        foreach (var g in new[] { TransferMatrix.Of(new[,] { { p, q, r } }), TransferMatrix.Of(new[,] { { p }, { q }, { r } }), TransferMatrix.Of(new[,] { { p, q }, { r, p } }) })
        {
            var model = g.ToStateSpace();
            Assert.Equal(g, model.ToTransferMatrix());
            Assert.Equal(g.Poles.Sum(x => x.Multiplicity), model.States);
        }

        Assert.Equal(2, TransferMatrix.Of(new[,] { { p, q, r } }).ToStateSpace().States);
    }

    [Fact]
    public void LimitsAndImproperEntries()
    {
        Assert.Throws<ArgumentException>(() => TransferMatrix.Of(new[,] { { TransferFunction.Of([1, 0], [1]) } }).ToStateSpace());
        Assert.Throws<NotSupportedException>(() => TransferMatrix.Identity(2).ToStateSpace());

        // A chain of 20 integrators is above the former limit of 8 states.
        int n = 20;
        string Row(Func<int, int> entry) => "[" + string.Join(",", Enumerable.Range(0, n).Select(entry)) + "]";
        var chain = new StateSpace(Matrix.Parse("[" + string.Join(",", Enumerable.Range(0, n).Select(i => Row(j => j == i + 1 ? 1 : 0))) + "]"),
            Matrix.Parse("[" + string.Join(",", Enumerable.Range(0, n).Select(i => i == n - 1 ? "[1]" : "[0]")) + "]"), Matrix.Parse("[" + Row(j => j == 0 ? 1 : 0) + "]"));
        Assert.Equal(20, chain.ToTransferMatrix()[0, 0].Order);
        Assert.Same(chain, chain.MinimalRealization());
    }

    [Fact]
    public void DiscreteModels()
    {
        // The second state does not reach the output: H(z) = 1/(z - 1/2) needs one state and keeps the sample time.
        var model = new DiscreteStateSpace(Matrix.Parse("[[1/2,0],[1,2]]"), Matrix.Parse("[[1],[0]]"), Matrix.Parse("[[1,0]]"), Matrix.Parse("[[0]]"), new Rational(1, 10));
        var minimal = model.MinimalRealization();
        Assert.Equal(1, minimal.States);
        Assert.Equal(new Rational(1, 10), minimal.SampleTime);
        var h = model.ToTransferMatrix();
        Assert.Equal(h, minimal.ToTransferMatrix());
        Assert.Equal(h, h.ToStateSpace().ToTransferMatrix());
    }
}
