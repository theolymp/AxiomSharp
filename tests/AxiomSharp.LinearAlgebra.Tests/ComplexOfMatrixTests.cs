using AxiomSharp.Core.NumberSystems;
using AxiomSharp.LinearAlgebra;
using Xunit;

namespace AxiomSharp.LinearAlgebra.Tests;

public class ComplexOfMatrixTests
{
    [Fact]
    public void FloatingComponentsPivotOnTheLargestModulus()
    {
        // without pivoting the tiny first entry destroys the solution: x = 1/(1 - e) is about 1, y = 1 - x e about 1
        Matrix<ComplexOf<double>> a = new(new ComplexOf<double>[,] { { new(0, 1e-20), new(0, 1) }, { 1, 1 } });
        var x = a.Solve(new Vector<ComplexOf<double>>([new(0, 1), 2])).Particular!;
        Assert.Equal(1, x[0].Re, 1e-14);
        Assert.Equal(1, x[1].Re, 1e-14);
        // 0.1 + 0.2 - 0.3 is not 0 in double: the rank is still 1
        Matrix<ComplexOf<double>> b = new(new ComplexOf<double>[,] { { 0.1 + 0.2, 1 }, { 0.3, 1 } });
        Assert.Equal(1, b.Rank);
    }
}
