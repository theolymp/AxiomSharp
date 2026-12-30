using AxiomSharp.AlgebraicStructures;
using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Expressions;
using AxiomSharp.LinearAlgebra;

namespace AxiomSharp.AlgebraicStructures.Tests;

public class RationalFunctionSystemTests
{
    private static readonly Expression A = Expression.Variable("a");
    private static readonly Expression B = Expression.Variable("b");

    private static Matrix M(Expression[,] e) => new(e);

    private static bool Zero(Expression e)
    {
        var ring = new MultivariatePolynomialRing(MonomialOrder.Lex, ["a", "b"]);
        return MultivariatePolynomials.ToQuotient(ring, e, []).Numerator.IsZero;
    }

    [Fact]
    public void SolutionSatisfiesTheEquationAndListsTheDenominators()
    {
        // (1/a) x + y = 1, x + b y = 0: determinant b/a - 1 = (b - a)/a, x = -a b/(a - b), y = a/(a - b)
        var a = M(new Expression[,] { { 1 / A, 1 }, { 1, B } });
        var result = MultivariatePolynomials.SolveRationalFunctions(a, M(new Expression[,] { { 1 }, { 0 } }));
        var x = result.Solution[0, 0];
        var y = result.Solution[1, 0];
        Assert.True(Zero((x / A) + y - 1));
        Assert.True(Zero(x + (B * y)));
        Assert.True(Zero(result.Determinant - ((B - A) / A)));
        Assert.Equal(2, result.Conditions.Length); // a != 0 and a - b != 0, no pivot
    }

    [Fact]
    public void ADivisorThatCancelsIsStillACondition()
    {
        var result = MultivariatePolynomials.SolveRationalFunctions(M(new Expression[,] { { (A * B) / B } }), M(new Expression[,] { { 1 } }));
        Assert.True(Zero(result.Solution[0, 0] - (1 / A)));
        Assert.Contains(result.Conditions, c => c.ToString()!.StartsWith('b'));
    }

    [Fact]
    public void SingularExactlyForTheZeroDeterminant()
    {
        var singular = M(new Expression[,] { { A, A * B }, { 1, B } });
        var one = M(new Expression[,] { { 1 }, { 1 } });
        Assert.Throws<InvalidOperationException>(() => MultivariatePolynomials.SolveRationalFunctions(singular, one));
    }

    [Fact]
    public void RootsAndFunctionsAreRejected()
    {
        var one = M(new Expression[,] { { 1 } });
        Assert.Throws<NotSupportedException>(() => MultivariatePolynomials.SolveRationalFunctions(M(new Expression[,] { { Expression.Sqrt(A) } }), one));
        Assert.Throws<NotSupportedException>(() => MultivariatePolynomials.SolveRationalFunctions(M(new Expression[,] { { Expression.Sin(A) } }), one));
        Assert.Throws<DivideByZeroException>(() => MultivariatePolynomials.SolveRationalFunctions(M(new Expression[,] { { new DivideExpression(1, A - A) } }), one));
    }

    [Fact]
    public void TermLimitIsReported()
    {
        var a = M(new Expression[,] { { new PowerExpression(A + B + 1, 3), 1 }, { 1, new PowerExpression(A - B + 2, 3) } });
        var error = Assert.Throws<NotSupportedException>(() => MultivariatePolynomials.SolveRationalFunctions(a, M(new Expression[,] { { 1 }, { 1 } }), maxTerms: 5));
        Assert.Contains("5 terms", error.Message);
    }
}
