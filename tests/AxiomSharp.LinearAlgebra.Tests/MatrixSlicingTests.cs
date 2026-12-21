using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using Xunit;

namespace AxiomSharp.LinearAlgebra.Tests;

/// <summary>Row, column and block slices with ranges: <c>m[i, ..]</c>, <c>m[.., j]</c>, <c>m[..2, 1..]</c>.</summary>
public class MatrixSlicingTests
{
    [Fact]
    public void Symbolic_Slices()
    {
        Matrix m = new(new Expression[,] { { 1, 2, 3 }, { 4, 5, 6 } });
        Assert.Equal(new Vector(new Expression[] { 4, 5, 6 }), m[1, ..]);
        Assert.Equal(new Vector(new Expression[] { 3, 6 }), m[.., ^1]);
        Assert.Equal(new Vector(new Expression[] { 5, 6 }), m[^1, 1..]);
        Assert.Equal(new Matrix(new Expression[,] { { 2, 3 }, { 5, 6 } }), m[.., 1..]);
        Assert.Equal(m[1, 2], m[^1, ^1]);
        Assert.Throws<ArgumentOutOfRangeException>(() => m[0, ..5]);
    }

    [Fact]
    public void Generic_Slices()
    {
        Matrix<Rational> m = [[1, 2, 3], [4, 5, 6]];
        Assert.Equal(m.Row(1), m[1, ..]);
        Assert.Equal(m.Column(2), m[.., ^1]);
        Matrix<Rational> block = [[2, 3], [5, 6]];
        Assert.Equal(block, m[.., 1..]);
        Assert.Equal((Rational)6, m[^1, ^1]);
        Assert.Throws<IndexOutOfRangeException>(() => m[2, ..]);
    }
}
