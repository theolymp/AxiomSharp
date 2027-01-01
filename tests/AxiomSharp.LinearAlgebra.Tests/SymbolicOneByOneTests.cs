using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.LinearAlgebra.Tests;

public class SymbolicOneByOneTests
{
    [Fact]
    public void AdjugateAndInverseOfASymbolicOneByOneMatrix()
    {
        var a = Var.New();
        var m = new Matrix(new Expression[,] { { a } });
        // the adjugate of a 1x1 matrix is (1), so the inverse is 1/a (it was 0)
        Assert.Equal((Expression)new Rational(1, 4), m.Inverse[0, 0].Substitute(a, 4).Simplify());
    }
}
