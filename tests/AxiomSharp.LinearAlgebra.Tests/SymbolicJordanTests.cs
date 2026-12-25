using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.LinearAlgebra.Tests;

/// <summary>Defective eigenvalues of symbolic matrices: eigenvectors, Jordan chains and their conditions.</summary>
public class SymbolicJordanTests
{
    private static Expression V(string n) => Expression.Variable(n);
    private static Expression C(int n) => Expression.Constant(new Rational(n));

    private static Expression Zero(Expression e)
    {
        for (int i = 0; i < 4; i++)
        {
            e = e.Expand().Simplify();
        }

        return e;
    }

    /// <summary>(A - lambda I) x = y exactly, where y = 0 if absent.</summary>
    private static void AssertMaps(Matrix a, Expression lambda, Vector x, Vector? y = null)
    {
        for (int i = 0; i < a.Rows; i++)
        {
            Expression sum = C(0) - lambda * x[i];
            for (int j = 0; j < a.Columns; j++)
            {
                sum += a[i, j] * x[j];
            }

            Assert.True(Zero(y is null ? sum : sum - y[i]).IsZero, $"row {i}: {Zero(sum)}");
        }
    }

    /// <summary>Every chain satisfies (A - lambda I) p1 = 0 and (A - lambda I) p(j) = p(j-1).</summary>
    private static void AssertChains(Matrix a, Decompositions.EigenDecomposition e)
    {
        foreach (var space in e.Eigenspaces)
        {
            Assert.Equal(space.GeometricMultiplicity, space.Eigenvectors.Length);
            Assert.Equal(space.AlgebraicMultiplicity, space.Chains.Sum(c => c.Length));
            foreach (var v in space.Eigenvectors)
            {
                AssertMaps(a, space.Eigenvalue, v);
            }

            foreach (var chain in space.Chains)
            {
                for (int k = 0; k < chain.Length; k++)
                {
                    AssertMaps(a, space.Eigenvalue, chain[k], k == 0 ? null : chain[k - 1]);
                }
            }
        }
    }

    /// <summary>A P = P J exactly, and P is invertible at a sample point.</summary>
    private static void AssertJordan(Matrix a, JordanDecomposition d, params (string, Rational)[] sample)
    {
        int n = a.Rows;
        for (int i = 0; i < n; i++)
        {
            for (int k = 0; k < n; k++)
            {
                Expression sum = C(0);
                for (int j = 0; j < n; j++)
                {
                    sum += a[i, j] * d.P[j, k] - d.P[i, j] * d.J[j, k];
                }

                Assert.True(Zero(sum).IsZero, $"({i},{k}): {Zero(sum)}");
            }
        }

        var env = sample.ToDictionary(x => x.Item1, x => x.Item2);
        var p = new Expression[n, n];
        for (int i = 0; i < n; i++)
        {
            for (int j = 0; j < n; j++)
            {
                p[i, j] = Expression.Constant(d.P[i, j].Evaluate(env));
            }
        }

        Assert.Equal(n, Decompositions.Rank(new Matrix(p)));
    }

    [Fact]
    public void Defective2x2_ReturnsTheEigenvectorAndAChain()
    {
        var a = V("a");
        // [[1, a], [0, 1]]: lambda = 1 twice, A - I has rank 1 where a != 0, so one eigenvector and one chain of length 2
        var m = new Matrix(new[,] { { C(1), a }, { C(0), C(1) } });
        var e = Decompositions.Eigenvalues(m);
        Assert.False(e.IsComplete);
        var space = Assert.Single(e.Eigenspaces);
        Assert.Equal((2, 1), (space.AlgebraicMultiplicity, space.GeometricMultiplicity));
        Assert.True(space.IsDefective);
        AssertChains(m, e);
        Assert.Equal("a", Assert.Single(e.Conditions).ToString());
        AssertJordan(m, Spectral.Jordan(m), ("a", 3));
    }

    [Fact]
    public void Defective2x2_WithAFullMatrix()
    {
        var a = V("a");
        // trace 2a, determinant (a+1)(a-1) + 1 = a^2, so lambda = a twice; A - aI = [[1,1],[-1,-1]] has rank 1 for every a
        var m = new Matrix(new[,] { { a + 1, C(1) }, { C(-1), a - 1 } });
        var e = Decompositions.Eigenvalues(m);
        Assert.False(e.IsComplete);
        AssertChains(m, e);
        Assert.Empty(e.Conditions);
        var j = Spectral.Jordan(m);
        Assert.Equal(2, Assert.Single(j.Blocks).Size);
        AssertJordan(m, j, ("a", 5));
    }

    [Fact]
    public void ScalarMatrix2x2_HasTwoEigenvectors()
    {
        var a = V("a");
        // a I: every vector is an eigenvector
        var m = new Matrix(new[,] { { a, C(0) }, { C(0), a } });
        var e = Decompositions.Eigenvalues(m);
        Assert.True(e.IsComplete);
        Assert.Equal(2, Assert.Single(e.Eigenspaces).GeometricMultiplicity);
        AssertJordan(m, Spectral.Jordan(m), ("a", 5));
    }

    [Fact]
    public void Defective3x3_OneBlockOfSizeThree()
    {
        var (a, b, c) = (V("a"), V("b"), V("c"));
        // upper triangular with constant diagonal: lambda = a three times; (A - aI)^2 has the single entry b^2, so one block where b != 0
        var m = new Matrix(new[,] { { a, b, c }, { C(0), a, b }, { C(0), C(0), a } });
        var e = Decompositions.Eigenvalues(m);
        Assert.False(e.IsComplete);
        AssertChains(m, e);
        var j = Spectral.Jordan(m);
        Assert.Equal(3, Assert.Single(j.Blocks).Size);
        Assert.NotEmpty(j.Conditions);
        AssertJordan(m, j, ("a", 2), ("b", 3), ("c", 7));
    }

    [Fact]
    public void Defective3x3_WithASimpleEigenvalue()
    {
        var (a, b) = (V("a"), V("b"));
        var m = new Matrix(new[,] { { a, C(1), C(0) }, { C(0), a, C(0) }, { C(0), C(0), b } });
        var e = Decompositions.Eigenvalues(m);
        Assert.False(e.IsComplete);
        AssertChains(m, e);
        // the structure needs a != b
        Assert.Single(e.Conditions);
        var j = Spectral.Jordan(m);
        Assert.Equal([1, 2], j.Blocks.Select(x => x.Size).Order());
        AssertJordan(m, j, ("a", 2), ("b", 3));
    }

    [Fact]
    public void Defective4x4_MixedBlockSizes()
    {
        var (a, b) = (V("a"), V("b"));
        // J2(a), J1(a), J1(b): a has algebraic multiplicity 3 and geometric multiplicity 2
        var m = new Matrix(new[,] { { a, C(1), C(0), C(0) }, { C(0), a, C(0), C(0) }, { C(0), C(0), a, C(0) }, { C(0), C(0), C(0), b } });
        var e = Decompositions.Eigenvalues(m);
        Assert.False(e.IsComplete);
        AssertChains(m, e);
        var j = Spectral.Jordan(m);
        Assert.Equal([1, 1, 2], j.Blocks.Select(x => x.Size).Order());
        AssertJordan(m, j, ("a", 2), ("b", 3));
    }

    [Fact]
    public void Defective4x4_WithRadicalEigenvalues()
    {
        var (a, k) = (V("a"), V("k"));
        // [[B, I], [0, B]] with B = [[a, k], [1, a]]: eigenvalues a +- sqrt(k), each with one Jordan block of size 2 where k != 0
        var m = new Matrix(new[,] { { a, k, C(1), C(0) }, { C(1), a, C(0), C(1) }, { C(0), C(0), a, k }, { C(0), C(0), C(1), a } });
        var e = Decompositions.Eigenvalues(m);
        Assert.False(e.IsComplete);
        Assert.Equal(2, e.Eigenspaces.Length);
        AssertChains(m, e);
        var j = Spectral.Jordan(m);
        Assert.Equal([2, 2], j.Blocks.Select(x => x.Size));
        AssertJordan(m, j, ("a", 2), ("k", 9));
    }
}
