using AxiomSharp.Core.Expressions;
using Xunit;

namespace AxiomSharp.Calculus.Tests;

/// <summary>Functions with several arguments typeset all arguments in every output; the elliptic integrals use their textbook names.</summary>
public class MultiArgTypesettingTests
{
    private static readonly Expression X = Expression.Variable("x");
    private static readonly Expression K = Expression.Variable("k");
    private static readonly Expression N = Expression.Variable("n");

    private const string Ns = "<math xmlns=\"http://www.w3.org/1998/Math/MathML\">";
    private const string Open = "<mrow><mo fence=\"true\">(</mo>";
    private const string Close = "<mo fence=\"true\">)</mo></mrow></math>";

    [Fact]
    public void IncompleteFirstKind_ShowsAmplitudeAndModulus()
    {
        var f = new MultiArgFunctionExpression("EllipticF", [X, K]);
        Assert.Equal("EllipticF(x, k)", f.ToString());
        Assert.Equal("F\\left(x, k\\right)", f.ToLatex());
        Assert.Equal("F (x, k)", f.ToTypst());
        Assert.Equal(Ns + "<mi>F</mi>" + Open + "<mi>x</mi><mo>,</mo><mi>k</mi>" + Close, f.ToMathMl());
    }

    [Fact]
    public void IncompleteSecondKind_AndCompleteForms()
    {
        Assert.Equal("E\\left(x, k\\right)", new MultiArgFunctionExpression("EllipticE", [X, K]).ToLatex());
        Assert.Equal("E (x, k)", new MultiArgFunctionExpression("EllipticE", [X, K]).ToTypst());
        Assert.Equal("E\\left(k\\right)", new FunctionExpression("EllipticE", K).ToLatex());
        Assert.Equal("K\\left(k\\right)", new FunctionExpression("EllipticK", K).ToLatex());
        Assert.Equal("K (k)", new FunctionExpression("EllipticK", K).ToTypst());
        Assert.Equal(Ns + "<mi>K</mi>" + Open + "<mi>k</mi>" + Close, new FunctionExpression("EllipticK", K).ToMathMl());
    }

    [Fact]
    public void ThirdKind_SeparatesCharacteristicWithSemicolon()
    {
        var p = new MultiArgFunctionExpression("EllipticPi", [N, X, K]);
        Assert.Equal("EllipticPi(n, x, k)", p.ToString());
        Assert.Equal("\\Pi\\left(n; x, k\\right)", p.ToLatex());
        Assert.Equal("Pi (n; x, k)", p.ToTypst());
        Assert.Equal(Ns + "<mi>Π</mi>" + Open + "<mi>n</mi><mo>;</mo><mi>x</mi><mo>,</mo><mi>k</mi>" + Close, p.ToMathMl());
    }

    [Fact]
    public void GenericThreeArgumentFunction_ShowsAllArguments()
    {
        var g = new MultiArgFunctionExpression("foo", [X, K, N]);
        Assert.Equal("foo(x, k, n)", g.ToString());
        Assert.Equal("\\operatorname{foo}\\left(x, k, n\\right)", g.ToLatex());
        Assert.Equal("op(\"foo\") (x, k, n)", g.ToTypst());
        Assert.Equal(Ns + "<mi>foo</mi>" + Open + "<mi>x</mi><mo>,</mo><mi>k</mi><mo>,</mo><mi>n</mi>" + Close, g.ToMathMl());
    }
}
