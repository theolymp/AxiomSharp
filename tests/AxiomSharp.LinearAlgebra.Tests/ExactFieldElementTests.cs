using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.LinearAlgebra;

namespace AxiomSharp.LinearAlgebra.Tests;

/// <summary><c>CyclotomicNumber</c> and <c>AlgebraicNumber</c> are exact field elements: it fits <c>Matrix&lt;T&gt;</c> and the field witnesses.</summary>
public class ExactFieldElementTests
{
    [Fact]
    public void TheDiscreteFourierMatrixIsInvertedExactly()
    {
        // F = [[1, 1], [1, i]] has det i − 1; its inverse times F is the identity, all in Q(i)
        var i = CyclotomicNumber.I;
        CyclotomicNumber one = 1;
        var f = Matrix<CyclotomicNumber>.FromRows([one, one], [one, i]);
        Assert.Equal(i - 1, f.Determinant());
        Assert.Equal(Matrix<CyclotomicNumber>.Identity(2), f * f.Inverse());
    }

    [Fact]
    public void TheFieldWitnessIsExact()
    {
        Assert.True(Exactness<ElementField<CyclotomicNumber>>());
        Assert.Equal(CyclotomicNumber.One, ElementField<CyclotomicNumber>.One);
        var w = CyclotomicNumber.RootOfUnity(1, 3);              // ω, a primitive cube root of unity
        Assert.Equal(CyclotomicNumber.Zero, 1 + w + w * w);      // 1 + ω + ω² = 0
    }

    [Fact]
    public void AlgebraicNumbersEliminateExactlyInTheirQuadraticField()
    {
        // [[1, √2], [√2, 3]] has det 3 − 2 = 1, so its inverse is [[3, −√2], [−√2, 1]], all in Q(√2)
        var r2 = AlgebraicNumber.Make(0, 1, 0, 0, 2);
        AlgebraicNumber one = AlgebraicNumber.One, three = AlgebraicNumber.Of(3);
        var m = Matrix<AlgebraicNumber>.FromRows([one, r2], [r2, three]);
        Assert.Equal(one, m.Determinant());
        Assert.Equal(Matrix<AlgebraicNumber>.FromRows([three, -r2], [-r2, one]), m.Inverse());
    }

    [Fact]
    public void SymbolicMatricesEliminateWithSimplification()
    {
        var x = Var.New();
        Expression one = 1, zero = x - x;                       // x − x is a hidden zero: the pivot must be skipped
        var m = Matrix<Expression>.FromRows([zero, one], [one, x]);
        Assert.Equal(Expression.Constant(-1), m.Det);           // det = 0·x − 1·1 = −1
        var k = Matrix<Expression>.FromRows([x, one], [one, x]);
        Assert.Equal(new Rational(8), k.Det.Evaluate(x.Is(3)));                 // det = x² − 1
        var inverse = k.Inverse();                              // [[x, −1], [−1, x]] / (x² − 1)
        Assert.Equal(new Rational(3, 8), inverse[0, 0].Evaluate(x.Is(3)));
        Assert.Equal(new Rational(-1, 8), inverse[0, 1].Evaluate(x.Is(3)));
    }

    [Fact]
    public void ExpressionMatricesConvertBothWays()
    {
        var x = Var.New();
        var old = new Matrix(new Expression[,] { { x, 1 }, { 1, x } });
        Matrix<Expression> generic = old;                       // implicit: same entries
        Assert.Equal(x, generic[0, 0]);
        Assert.Equal(new Rational(8), generic.Det.Evaluate(x.Is(3)));   // det = x² − 1
        var back = (Matrix)generic;                             // explicit: an expression node again
        Assert.Equal(old, back);                                // structural, like every expression node
        Assert.Equal(old.GetHashCode(), back.GetHashCode());
        Assert.Equal(new Vector([x, 1]), new Vector([x, 1]));
        Assert.NotEqual(new Vector([x, 1]), new Vector([x, 2]));
    }

    private static bool Exactness<TOps>() where TOps : IFieldOps<CyclotomicNumber> => TOps.IsExact;
}
