using AxiomSharp.Core.Algebra;
using AxiomSharp.LinearAlgebra;

namespace AxiomSharp.Control.Tests;

public class SmithMcMillanTests
{
    private static StateSpace Diagonal(string a, string c, string d = "[[0,0],[0,0]]") =>
        new(Matrix.Parse(a), Matrix.Parse("[[1,0],[0,1]]"), Matrix.Parse(c), Matrix.Parse(d));

    [Fact]
    public void PoleAndZeroAtTheSamePointBothCount()
    {
        // G = diag(1/(s+1), 1 - 1/(s+2)) = diag(1/(s+1), (s+1)/(s+2))
        var g = Diagonal("[[-1,0],[0,-2]]", "[[1,0],[0,-1]]", "[[0,0],[0,1]]").ToTransferMatrix();
        var form = g.SmithMcMillan();
        // d = (s+1)(s+2), dG = diag(s+2, (s+1)^2) has the Smith form diag(1, (s+2)(s+1)^2)
        Assert.Equal(TransferFunction.Of([1], [1, 3, 2]), form.Diagonal[0]);
        Assert.Equal(TransferFunction.Of([1, 1], [1]), form.Diagonal[1]);
        Assert.Equal(Polynomial.Of(2, 3, 1), form.PolePolynomial);
        Assert.Equal(Polynomial.Of(1, 1), form.ZeroPolynomial);
        Assert.Equal(2, form.McMillanDegree);
        Assert.Single(form.Zeros);
    }

    [Fact]
    public void RankDeficientMatrixHasOneInvariantFactor()
    {
        // two equal inputs into one state: every entry is 1/(s+1), the normal rank is 1 and the degree 1
        var g = new StateSpace(Matrix.Parse("[[-1]]"), Matrix.Parse("[[1,1]]"), Matrix.Parse("[[1],[1]]"),
            Matrix.Parse("[[0,0],[0,0]]")).ToTransferMatrix();
        var form = g.SmithMcMillan();
        Assert.Equal(1, form.Rank);
        Assert.Equal(TransferFunction.Of([1], [1, 1]), form.Diagonal[0]);
        Assert.Equal(1, form.McMillanDegree);
        Assert.Empty(form.Zeros);
    }

    [Fact]
    public void CoupledMatrixHasTheZeroOfItsDeterminant()
    {
        // A = diag(-1, -2), C = [[1,1],[1,3]]: G = [[1/(s+1), 1/(s+2)], [1/(s+1), 3/(s+2)]] with det G = 2/((s+1)(s+2)): no zero
        var form = Diagonal("[[-1,0],[0,-2]]", "[[1,1],[1,3]]").ToTransferMatrix().SmithMcMillan();
        Assert.Equal(Polynomial.Of(2, 3, 1), form.PolePolynomial);
        Assert.Equal(Polynomial.Of(1), form.ZeroPolynomial);
        // D = I: det(I + C (sI-A)^-1) = det(sI - A + C) / det(sI - A), det [[s+2, 1], [1, s+5]] = s^2 + 7s + 9
        var withFeedthrough = Diagonal("[[-1,0],[0,-2]]", "[[1,1],[1,3]]", "[[1,0],[0,1]]").ToTransferMatrix().SmithMcMillan();
        Assert.Equal(Polynomial.Of(9, 7, 1), withFeedthrough.ZeroPolynomial);
        Assert.Equal(Polynomial.Of(2, 3, 1), withFeedthrough.PolePolynomial);
    }

    [Fact]
    public void TransformationsReproduceTheForm()
    {
        var one = TransferFunction.Of([1], [1]);
        var zero = TransferFunction.Of([0], [1]);
        var a = TransferFunction.Of([1], [1, 1]);
        var b = TransferFunction.Of([1, 3], [1, 3, 2]);
        var c = TransferFunction.Of([1, 0], [1]);
        foreach (var g in new[]
        {
            TransferMatrix.Of(new[,] { { a, b }, { b, a } }),
            TransferMatrix.Of(new[,] { { a, b, c }, { one, zero, b } }),
            TransferMatrix.Of(new[,] { { a, a }, { b, b }, { zero, zero } }),
        })
        {
            var form = g.SmithMcMillan();
            var m = form.Left * g * form.Right;
            for (int i = 0; i < g.Rows; i++)
            {
                for (int j = 0; j < g.Columns; j++)
                {
                    Assert.Equal(i == j && i < form.Rank ? form.Diagonal[i] : zero, m[i, j]);
                }
            }

            // unimodular: polynomial entries, no poles and no zeros
            foreach (var t in new[] { form.Left, form.Right })
            {
                var own = t.SmithMcMillan();
                Assert.Equal(t.Rows, own.Rank);
                Assert.True(own.PolePolynomial.IsConstant && own.ZeroPolynomial.IsConstant);
            }
        }
    }

    [Fact]
    public void OrdersAtInfinity()
    {
        var one = TransferFunction.Of([1], [1]);
        var zero = TransferFunction.Of([0], [1]);
        var s = TransferFunction.Of([1, 0], [1]);
        var lag = TransferFunction.Of([1], [1, 1]);

        // [[1, s], [0, 1]] is unimodular and has no finite pole or zero, but for w = 1/s it is [[1, 1/w], [0, 1]]: orders -1 and 1
        var shear = TransferMatrix.Of(new[,] { { one, s }, { zero, one } }).SmithMcMillan();
        Assert.Equal([-1, 1], shear.OrdersAtInfinity.AsEnumerable());
        Assert.Equal((1, 1), (shear.PolesAtInfinity, shear.ZerosAtInfinity));

        // a square matrix of full rank has as many zeros as poles, both counted with those at infinity
        var g = TransferMatrix.Of(new[,] { { lag, TransferFunction.Of([1], [1, 2]) }, { lag * lag, one } }).SmithMcMillan();
        Assert.Equal([0, 1], g.OrdersAtInfinity.AsEnumerable());
        Assert.Equal(g.PolePolynomial.Degree + g.PolesAtInfinity, g.ZeroPolynomial.Degree + g.ZerosAtInfinity);
        Assert.Equal([3], TransferMatrix.Of(new[,] { { lag * lag * lag } }).SmithMcMillan().OrdersAtInfinity.AsEnumerable());
        Assert.Empty(TransferMatrix.Of(new[,] { { zero } }).SmithMcMillan().OrdersAtInfinity);
    }
}
