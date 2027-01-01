using AxiomSharp.Core.Expressions;
using AxiomSharp.LinearAlgebra;
using Xunit;

namespace AxiomSharp.LinearAlgebra.Tests;

public class SymbolicEigenvalueFormTests
{
    private static string Values(Expression a, Expression b, Expression c, Expression d) =>
        Decompositions.Eigenvalues(new Matrix(new[,] { { a, b }, { c, d } })).Eigenvalues.ToString()!;

    [Fact]
    public void A_square_discriminant_leaves_no_root()
    {
        var a = Var.New("a");
        var b = Var.New("b");

        // tr = 2a, det = a^2 - b^2: the eigenvalues are a - b and a + b
        Assert.Equal("[a - 1, a + 1]", Values(a, 1, 1, a));
        Assert.Equal("[a - b, a + b]", Values(a, b, b, a));

        // triangular: the diagonal
        Assert.Equal("[a, b]", Values(a, 0, 0, b));
    }
}
