using System.Numerics;
using AxiomSharp.Core.NumberSystems;
using Xunit;

namespace AxiomSharp.LinearAlgebra.Tests;

/// <summary>Integer matrices: rank, inverse and linear systems exactly over ℚ.</summary>
public class IntegerMatrixTests
{
    [Fact]
    public void Inverse_Rank_Solve_AreExact()
    {
        // det [[1,2],[3,4]] = -2, inverse = 1/(-2) [[4,-2],[-3,1]]; A x = (5, 6) has x = (-4, 9/2)
        Matrix<int> a = [[1, 2], [3, 4]];
        Matrix<Rational> inverse = [[-2, 1], [new Rational(3, 2), new Rational(-1, 2)]];
        Assert.Equal(inverse, a.Inverse());
        Assert.Equal(2, a.Rank);
        Vector<int> b = [5, 6];
        Vector<Rational> x = [-4, new Rational(9, 2)];
        Assert.Equal(x, a.Solve(b).Solution);
    }

    [Fact]
    public void SingularMatrix_AllIntegerTypes()
    {
        // second row = 2 * first row
        Matrix<long> a = [[1, 2], [2, 4]];
        Assert.Equal(1, a.Rank);
        Assert.Null(a.TryInverse());
        Matrix<BigInteger> b = [[2, 0], [0, 1]];
        Assert.Equal(new Rational(1, 2), b.Inverse()[0, 0]);
    }

    [Fact]
    public void Vector_FromFourTuple()
    {
        Vector v = (1, 2, 3, 4);
        Vector w = [1, 2, 3, 4];
        Assert.Equal(w, v);
    }

    [Fact]
    public void TupleConversionsReachSixComponents()
    {
        // components are kept in order: the dimension equals the tuple size
        Vector five = (1, 2, 3, 4, 5);
        Vector six = (1, 2, 3, 4, 5, 6);
        Assert.Equal(5, five.Dimension);
        Assert.Equal(6, six.Dimension);
        // components are kept in order, so the last one is the sixth entry
        Assert.Equal(new Rational(6), six[5].Evaluate(new Dictionary<string, Rational>()));
    }

    [Fact]
    public void TupleConversionsReachSevenComponents()
    {
        // (1, ..., 7): seven components, the last one is 7
        Vector seven = (1, 2, 3, 4, 5, 6, 7);
        Assert.Equal(7, seven.Dimension);
        Assert.Equal(new Rational(7), seven[6].Evaluate(new Dictionary<string, Rational>()));
    }
}
