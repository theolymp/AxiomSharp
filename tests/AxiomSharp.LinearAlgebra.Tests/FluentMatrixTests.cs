using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.LinearAlgebra;
using Xunit;

namespace AxiomSharp.LinearAlgebra.Tests;

/// <summary>Short forms of Matrix/Vector: literals, fluent members, deconstruction.</summary>
public class FluentMatrixTests
{
    private static Rational R(Expression e) => e.Evaluate(new Dictionary<string, Rational>());

    [Fact]
    public void CollectionExpression_BuildsVectorAndMatrix()
    {
        Vector v = [1, 2, 3];
        Matrix m = [[1, 2], [3, 4]];
        Assert.Equal(3, v.Dimension);
        Assert.Equal(new Rational(3), R(v[2]));
        Assert.Equal((2, 2), (m.Rows, m.Columns));
        Assert.Equal(new Rational(3), R(m[1, 0]));
    }

    [Fact]
    public void RaggedMatrixLiteral_Throws()
    {
        Action a = () => { Matrix m = [[1, 2], [3]]; };
        Assert.Throws<ArgumentException>(a);
    }

    [Fact]
    public void FluentMembers_DetTransposeInverseSolvePow()
    {
        Matrix m = [[1, 2], [3, 4]];
        // det = 1*4 - 2*3 = -2
        Assert.Equal(new Rational(-2), R(m.Det));
        Assert.Equal(new Rational(3), R(m.T[0, 1]));
        // inverse = 1/det * [[4, -2], [-3, 1]] = [[-2, 1], [3/2, -1/2]]
        Assert.Equal(new Rational(3, 2), R(m.Inverse[1, 0]));
        // A^2 = [[7, 10], [15, 22]]
        Assert.Equal(new Rational(22), R(m.Pow(2)[1, 1]));
        // x + 2y = 5, 3x + 4y = 6 -> y = 9/2, x = -4
        Vector b = [5, 6];
        var x = m.Solve(b).Unique;
        Assert.Equal(new Rational(-4), R(x[0]));
        Assert.Equal(new Rational(9, 2), R(x[1]));
        Assert.Equal(Rational.One, R(m.Rref()[0, 0]));
        Assert.Equal(Rational.Zero, R(m.Rref()[0, 1]));
    }

    [Fact]
    public void Unique_OnSingularSystem_Throws()
    {
        Matrix m = [[1, 2], [2, 4]];
        Vector b = [1, 2];
        Assert.Throws<InvalidOperationException>(() => _ = m.Solve(b).Unique);
    }

    [Fact]
    public void Deconstruct_And_TupleConversion()
    {
        Vector v = (1, 2);
        var (x, y) = v;
        Assert.Equal(Rational.One, R(x));
        Assert.Equal(new Rational(2), R(y));
        Vector w = (1, 2, 3);
        var (_, _, z) = w;
        Assert.Equal(new Rational(3), R(z));
        Matrix m = [[1, 2], [3, 4]];
        var (r1, r2) = m;
        Assert.Equal(new Rational(3), R(r2[0]));
        Assert.Equal(new Rational(11), R(r1 * r2));   // 1*3 + 2*4
        Assert.Equal(new Rational(11), R(r1.Dot(r2)));
    }
}
