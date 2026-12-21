using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.LinearAlgebra.Tests;

/// <summary>Matrix over the Gaussian rationals; values derived by hand.</summary>
public class GenericComplexMatrixTests
{
    private static ComplexOf<Rational> Z(long a, long b) => new(new Rational(a), new Rational(b));

    [Fact]
    public void DeterminantInverseRank()
    {
        // A = [[1, i], [-i, 2]]: det = 2 - (i)(-i) = 2 - 1 = 1
        var a = Matrix<ComplexOf<Rational>>.FromRows([Z(1, 0), Z(0, 1)], [Z(0, -1), Z(2, 0)]);
        Assert.Equal(Z(1, 0), a.Det);
        // inverse = adj/det = [[2, -i], [i, 1]]
        Assert.Equal(Matrix<ComplexOf<Rational>>.FromRows([Z(2, 0), Z(0, -1)], [Z(0, 1), Z(1, 0)]), a.Inverse());
        Assert.Equal(Matrix<ComplexOf<Rational>>.Identity(2), a * a.Inverse());
        Assert.Equal(2, a.Rank);
        // singular: second row = -i * first row
        var s = Matrix<ComplexOf<Rational>>.FromRows([Z(1, 0), Z(0, 1)], [Z(0, -1), Z(1, 0)]);
        Assert.Equal(Z(0, 0), s.Det);                    // 1 - (i)(-i) = 0
        Assert.Equal(1, s.Rank);
    }

    [Fact]
    public void SolveComplexSystem()
    {
        // [[1, i], [-i, 2]] x = (1, 0)^T  =>  x = inverse * b = (2, i)
        var a = Matrix<ComplexOf<Rational>>.FromRows([Z(1, 0), Z(0, 1)], [Z(0, -1), Z(2, 0)]);
        var b = new Vector<ComplexOf<Rational>>([Z(1, 0), Z(0, 0)]);
        Assert.Equal(new Vector<ComplexOf<Rational>>([Z(2, 0), Z(0, 1)]), a.Inverse() * b);
        Assert.NotNull(a.Solve(b));
    }
}
