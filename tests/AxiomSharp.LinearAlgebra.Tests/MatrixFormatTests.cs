using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.LinearAlgebra.Tests;

/// <summary>LaTeX, Typst and MathML output of the expression-based Matrix and Vector.</summary>
public class MatrixFormatTests
{
    private static Matrix Sample()
    {
        var a = Expression.Variable("a");
        return new Matrix(new Expression[,] { { Expression.Constant(new Rational(1, 2)), a }, { Expression.Constant(new Rational(0)), Expression.Constant(new Rational(3)) } });
    }

    // Expected strings are derived by hand from the pmatrix convention of Matrix<T>.ToLatex and the entries' own formatting.
    [Fact]
    public void MatrixAllThreeFormats()
    {
        var m = Sample();
        Assert.Equal(@"\begin{pmatrix}\frac{1}{2} & a \\ 0 & 3\end{pmatrix}", m.ToLatex());
        Assert.Equal("mat(delim: \"(\", frac(1, 2), a; 0, 3)", m.ToTypst());
        var ml = m.ToMathMl();
        Assert.Contains("<mtable><mtr><mtd><mfrac><mn>1</mn><mn>2</mn></mfrac></mtd><mtd><mi>a</mi></mtd></mtr>", ml);
        Assert.Contains("<mo fence=\"true\">(</mo><mtable>", ml);
    }

    [Fact]
    public void VectorIsOneColumnMatrix()
    {
        var v = new Vector(Expression.Variable("x"), Expression.Constant(new Rational(2)));
        Assert.Equal(@"\begin{pmatrix}x \\ 2\end{pmatrix}", v.ToLatex());
        Assert.Equal("mat(delim: \"(\", x; 2)", v.ToTypst());
        Assert.Contains("<mtable><mtr><mtd><mi>x</mi></mtd></mtr><mtr><mtd><mn>2</mn></mtd></mtr></mtable>", v.ToMathMl());
    }
}
