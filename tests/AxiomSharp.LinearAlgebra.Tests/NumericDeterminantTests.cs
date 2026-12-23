using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.LinearAlgebra.Tests;

public class NumericDeterminantTests
{
    [Fact]
    public void Determinant_OfNumericExpressionMatrix_EqualsEliminationOverRationals()
    {
        // Hilbert-like entries 1/(i+j+1) plus the identity: nonsingular, checked against Gaussian elimination.
        const int n = 16;
        var numbers = new Rational[n, n];
        var entries = new Expression[n, n];
        for (int i = 0; i < n; i++)
        {
            for (int j = 0; j < n; j++)
            {
                numbers[i, j] = new Rational(1, i + j + 1) + (i == j ? Rational.One : Rational.Zero);
                entries[i, j] = Expression.Constant(numbers[i, j]);
            }
        }

        Assert.Equal(Expression.Constant(new Matrix<Rational>(numbers).Determinant()), new Matrix(entries).Determinant);
    }
}
