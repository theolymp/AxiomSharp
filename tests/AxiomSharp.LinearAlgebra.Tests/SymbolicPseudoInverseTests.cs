using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.LinearAlgebra;
using Xunit;

namespace AxiomSharp.LinearAlgebra.Tests;

public class SymbolicPseudoInverseTests
{
    private static readonly Expression T = Expression.Variable("t");

    // at rational values of t the result must be the pseudo-inverse of the rational matrix
    [Fact]
    public void Full_rank_matrices_with_letters_agree_with_the_rational_case()
    {
        var tall = new Matrix(new Expression[,] { { 1, T }, { T, 1 }, { 2, 3 } });
        var wide = new Matrix(new Expression[,] { { 1, T, 0 }, { 0, 1, T * T } });
        foreach (var a in new[] { tall, wide })
        {
            var plus = Decompositions.PseudoInverse(a);
            foreach (var value in new Rational[] { 0, 1, -2, new(5, 3) })
            {
                var numeric = Decompositions.PseudoInverse(new Matrix(Sample(a, value)));
                for (int i = 0; i < plus.Rows; i++)
                {
                    for (int j = 0; j < plus.Columns; j++)
                    {
                        Assert.Equal(numeric[i, j].Evaluate(), plus[i, j].Evaluate(("t", value)));
                    }
                }
            }
        }
    }

    [Fact]
    public void Rank_deficient_matrices_with_letters_are_refused() =>
        Assert.Throws<NotSupportedException>(() =>
            Decompositions.PseudoInverse(new Matrix(new Expression[,] { { 1, T }, { 2, 2 * T } })));

    private static Expression[,] Sample(Matrix a, Rational t)
    {
        var result = new Expression[a.Rows, a.Columns];
        for (int i = 0; i < a.Rows; i++)
        {
            for (int j = 0; j < a.Columns; j++)
            {
                result[i, j] = Expression.Constant(a[i, j].Evaluate(("t", t)));
            }
        }

        return result;
    }
}
