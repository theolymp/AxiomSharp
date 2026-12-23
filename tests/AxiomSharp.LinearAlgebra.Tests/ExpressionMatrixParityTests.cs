using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.LinearAlgebra;
using Xunit;

namespace AxiomSharp.LinearAlgebra.Tests;

/// <summary>Every member of the Expression-based Matrix has an equivalent on Matrix&lt;Expression&gt; with the same result.</summary>
public class ExpressionMatrixParityTests
{
    private static Matrix Old() => new(new Expression[,] { { 4, 1 }, { 1, 3 } });
    private static Matrix<Expression> Gen() => Old();

    private static void SameEntries(Matrix<Expression> a, Matrix<Expression> b)
    {
        for (int i = 0; i < a.Rows; i++)
        {
            for (int j = 0; j < a.Columns; j++)
            {
                Assert.Equal(a[i, j].Simplify().ToString(), b[i, j].Simplify().ToString());
            }
        }
    }

    [Fact]
    public void Predicates_AgreeWithTheNode()
    {
        // symmetric, not diagonal, not identity
        Assert.True(Gen().IsSymmetric); Assert.False(Gen().IsDiagonal); Assert.False(Gen().IsIdentity);
        Assert.True(Matrix<Expression>.Identity(3).IsIdentity);
        Assert.True(Matrix<Expression>.Diagonal(2, 5).IsDiagonal);
    }

    [Fact]
    public void Submatrix_DropsRowAndColumn()
    {
        var m = Matrix<Expression>.FromRows([1, 2, 3], [4, 5, 6], [7, 8, 9]);
        // dropping row 1 and column 1 leaves the corners [[1,3],[7,9]]
        Assert.Equal((Matrix<Expression>)Matrix.Parse("[[1, 3], [7, 9]]"), m.GetSubmatrix(1, 1));
    }

    [Fact]
    public void Parse_AndSpectrum_MatchTheNode()
    {
        var m = Matrix<Expression>.Parse("[[4, 1], [1, 3]]");
        Assert.Equal(Gen(), m);
        // det = 4*3 - 1 = 11, trace = 7: characteristic polynomial l^2 - 7 l + 11
        Assert.Equal(Expression.Constant(new Rational(11)), m.Det);
        Assert.True(Old().Eigen().CharacteristicPolynomial.SequenceEqual(m.Eigen().CharacteristicPolynomial));
    }

    [Fact]
    public void Decompositions_ReproduceTheMatrix()
    {
        var m = Gen();
        // P A = L U exactly for rational entries
        var lu = m.LUDecomposition();
        SameEntries((Matrix<Expression>)lu.P * m, (Matrix<Expression>)lu.L * (Matrix<Expression>)lu.U);
        Assert.True((m.Inverse() * m).Map(e => e.Simplify()).IsIdentity);
        Assert.Equal(2, m.PseudoInverse().Rows);
        Assert.Equal(2, m.Cholesky().Rows);
        Assert.Equal(2, m.QR().Q.Rows);
    }

    [Fact]
    public void VectorBridge_RoundTrips()
    {
        var v = new Vector(1, 2, 3);
        Assert.Equal(v, v.ToGeneric().ToNode());
    }
}
