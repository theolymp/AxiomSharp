using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.LinearAlgebra.Tests;

/// <summary>Members that take variables as objects: same result as by name, the caller's object, two variables of one name.</summary>
public class TypedVariableTests
{
    private static bool Uses(Expression e, VariableExpression v) => e.GetSymbols().Contains(v.Symbol);

    private static Matrix Two() => new(new Expression[,] { { 2, 1 }, { 1, 2 } });

    [Fact]
    public void CharacteristicPolynomialUsesTheCallersVariable()
    {
        var t = Var.New();
        var a = Two();
        Expression[] typed =
        [
            a.CharacteristicPolynomial(t),
            Decompositions.CharacteristicPolynomial(a, t),
            Decompositions.CharacteristicPolynomial((Matrix<Expression>)a, t),
            Berkowitz.CharacteristicPolynomial(a, t),
            Spectral.Eigen(a).CharacteristicPolynomialExpression(t),
            ((Matrix<Expression>)a).CharacteristicPolynomialExpression(t),
        ];
        foreach (var chi in typed)
        {
            // det(tI - A) = (t - 1)(t - 3)
            Assert.True(Uses(chi, t));
            Assert.Equal("0", (chi - (t - 1) * (t - 3)).Expand().Simplify().ToString());
        }

        var x = Expression.Variable("t");
        Assert.Equal("0", (a.CharacteristicPolynomial("t") - (x - 1) * (x - 3)).Expand().Simplify().ToString());
    }

    [Fact]
    public void CharacteristicPolynomialKeepsAnEntryOfTheSameNameApart()
    {
        var scope = new SymbolScope();
        var other = new SymbolScope();
        VariableExpression k = scope.Variable("k"), t = other.Variable("k");
        var a = new Matrix(new Expression[,] { { k, 0 }, { 0, 1 } });

        var chi = a.CharacteristicPolynomial(t);

        // det(tI - A) = (t - k)(t - 1); at t = 3, k = 5: (-2) * 2 = -4
        Assert.Equal((Rational)(-4), chi.Evaluate(t.Is(3), k.Is(5)));
    }

    [Fact]
    public void QuadraticFormWithVariables()
    {
        var x = Var.New();
        var y = Var.New();
        var u = Var.New();
        var v = Var.New();
        var q = 5 * x * x + 4 * x * y + 2 * y * y;

        var typed = Spectral.PrincipalAxes(q, [x, y], [u, v]);
        var named = Spectral.PrincipalAxes(q, ["x", "y"], ["u", "v"]);

        Assert.Equal(named.NormalForm.ToString(), typed.NormalForm.ToString());
        Assert.True(Uses(typed.NormalForm, u) && Uses(typed.NormalForm, v));
        Assert.Equal(Spectral.QuadraticFormMatrix(q, "x", "y").ToString(), Spectral.QuadraticFormMatrix(q, x, y).ToString());
        Assert.Throws<ArgumentException>(() => Spectral.PrincipalAxes(q, [x, y], [u]));
    }

    [Fact]
    public void QuadraticFormInTwoVariablesOfOneName()
    {
        VariableExpression a = new SymbolScope().Variable("x"), b = new SymbolScope().Variable("x");

        var m = Spectral.QuadraticFormMatrix(a * a + 3 * b * b, a, b);

        Assert.Equal((Rational)1, m[0, 0].Evaluate(EvaluationContext.Empty));
        Assert.Equal((Rational)3, m[1, 1].Evaluate(EvaluationContext.Empty));
        Assert.Equal((Rational)0, m[0, 1].Evaluate(EvaluationContext.Empty));
    }

    [Fact]
    public void GeneralSolutionUsesTheCallersVariable()
    {
        var s = LinearSystems.Solve(new Matrix(new Expression[,] { { 1, 1, 1 }, { 1, -1, 0 } }), new Vector(6, 0));
        var t = Var.New();

        var typed = s.GeneralSolution(t)!;

        Assert.True(Uses(typed[0], t));
        Assert.Equal(s.GeneralSolution("t")!.ToString(), typed.ToString());
        Assert.Equal(s.GeneralSolution()!.ToString(), s.GeneralSolution(VariableList.Empty)!.ToString());
    }

    [Fact]
    public void GeneralSolutionTwoVariablesOfOneNameAndTooFew()
    {
        var s = LinearSystems.Solve(new Matrix(new Expression[,] { { 1, 1, 1 } }), new Vector(new Expression[] { 6 }));
        VariableExpression a = new SymbolScope().Variable("t"), b = new SymbolScope().Variable("t");

        var x = s.GeneralSolution(a, b)!;

        // x = 6 - a - b with the free unknowns a and b
        Assert.Equal((Rational)1, x[0].Evaluate(a.Is(2), b.Is(3)));
        var error = Assert.Throws<ArgumentException>(() => s.GeneralSolution(a));
        Assert.Contains("2 free parameters", error.Message);
    }
}
