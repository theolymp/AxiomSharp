using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using Xunit;

namespace AxiomSharp.Calculus.Tests;

public class TrigonometricRewritingTests
{
    private static readonly Expression x = Expression.Variable("x"), y = Expression.Variable("y");
    private static Expression Sin(Expression a) => Expression.Sin(a);
    private static Expression Cos(Expression a) => Expression.Cos(a);
    private static Expression P(Expression e, int n) => Expression.Pow(e, Expression.Constant(new Rational(n)));

    // sin(a+b) = sin a cos b + cos a sin b applied twice: sin 3x = 3 cos^2 x sin x - sin^3 x;
    // the tangent of a sum is the quotient of the expanded sine and cosine.
    [Theory]
    [InlineData("sin2x", @"2 \cdot \cos x \cdot \sin x")]
    [InlineData("cos2x", @"\left(\cos x\right)^{2} - \left(\sin x\right)^{2}")]
    [InlineData("sin3x", @"3 \cdot \left(\cos x\right)^{2} \cdot \sin x - \left(\sin x\right)^{3}")]
    [InlineData("cos(x+y)", @"\cos x \cdot \cos y - \sin x \cdot \sin y")]
    [InlineData("tan(x+y)", @"\frac{\cos y \cdot \sin x + \cos x \cdot \sin y}{\cos x \cdot \cos y - \sin x \cdot \sin y}")]
    public void Expand_writes_sums_and_multiples_of_angles_in_single_angles(string name, string expected)
    {
        var e = name switch
        {
            "sin2x" => Sin(2 * x),
            "cos2x" => Cos(2 * x),
            "sin3x" => Sin(3 * x),
            "cos(x+y)" => Cos(x + y),
            _ => Expression.Tan(x + y),
        };
        Assert.Equal(expected, e.TrigExpand().ToLatex());
    }

    // Product to sum: sin^2 x = (1 - cos 2x)/2, cos^4 x = 3/8 + cos(2x)/2 + cos(4x)/8, sin^3 x = (3 sin x - sin 3x)/4.
    [Fact]
    public void Reduce_writes_products_and_powers_as_sums()
    {
        Assert.Equal(@"-\frac{1}{2} \cdot \cos\left(2 x\right) + \frac{1}{2}", P(Sin(x), 2).TrigReduce().ToLatex());
        Assert.Equal(@"\frac{1}{2} \cdot \sin\left(2 x\right)", (Sin(x) * Cos(x)).TrigReduce().ToLatex());
        Assert.Equal(@"\frac{1}{2} \cdot \cos\left(2 x\right) + \frac{1}{8} \cdot \cos\left(4 x\right) + \frac{3}{8}", P(Cos(x), 4).TrigReduce().ToLatex());
        Assert.Equal(@"\frac{3}{4} \cdot \sin x - \frac{1}{4} \cdot \sin\left(3 x\right)", P(Sin(x), 3).TrigReduce().ToLatex());
        Assert.Equal(@"\frac{1}{2} \cdot \sin\left(x + y\right) + \frac{1}{2} \cdot \sin\left(x - y\right)", (Sin(x) * Cos(y)).TrigReduce().ToLatex());
    }

    // Identities become 0: sin 2x = 2 sin x cos x, cos 3x = 4 cos^3 x - 3 cos x.
    [Fact]
    public void Simplify_decides_identities()
    {
        Assert.Equal(Expression.Constant(Rational.Zero), (Sin(2 * x) - 2 * Sin(x) * Cos(x)).TrigSimplify());
        Assert.Equal(Expression.Constant(Rational.Zero), (Cos(3 * x) + 3 * Cos(x) - 4 * P(Cos(x), 3)).TrigSimplify());
    }

    // cos^4 - sin^4 = (cos^2 - sin^2)(cos^2 + sin^2) = cos 2x; tan x cos x = sin x; 1 - 2 sin^2 x = cos 2x;
    // (sin x + cos x)^2 = 1 + 2 sin x cos x = 1 + sin 2x; sin^2 x / (1 - cos x) = (1 - cos^2 x)/(1 - cos x) = 1 + cos x;
    // sin(x+y) - sin x cos y = cos x sin y.
    [Fact]
    public void Simplify_picks_the_shortest_form()
    {
        Assert.Equal(@"\cos\left(2 x\right)", (P(Cos(x), 4) - P(Sin(x), 4)).TrigSimplify().ToLatex());
        Assert.Equal(@"\sin x", (Expression.Tan(x) * Cos(x)).TrigSimplify().ToLatex());
        Assert.Equal(@"\cos\left(2 x\right)", (1 - 2 * P(Sin(x), 2)).TrigSimplify().ToLatex());
        Assert.Equal(@"\sin\left(2 x\right) + 1", P(Sin(x) + Cos(x), 2).TrigSimplify().ToLatex());
        Assert.Equal(@"\cos x + 1", (P(Sin(x), 2) / (1 - Cos(x))).TrigSimplify().ToLatex());
        Assert.Equal(@"\cos x \cdot \sin y", (Sin(x + y) - Sin(x) * Cos(y)).TrigSimplify().ToLatex());
    }
}
