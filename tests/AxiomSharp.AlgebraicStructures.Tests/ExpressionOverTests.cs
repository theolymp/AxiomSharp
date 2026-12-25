using AxiomSharp.AlgebraicStructures;
using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using Xunit;

namespace AxiomSharp.AlgebraicStructures.Tests;

public class ExpressionOverTests
{
    [Fact]
    public void Shared_Simplify_collects_like_terms_in_a_prime_field()
    {
        var f7 = new FiniteField(7);
        var (x, y) = (f7.Variable("x"), f7.Variable("y"));
        var (two, three, four, five) = (f7.Constant(2), f7.Constant(3), f7.Constant(4), f7.Constant(5));
        Expression Simplified(Expression<int> e) => e.Tree.Simplify();

        // 2 + 3 = 5, 3 - 5 = -2 = 5, 2·3 = 6 and 4·4 = 16 = 2 in GF(7)
        Assert.Equal(Simplified(five * x), Simplified(two * x + three * x));
        Assert.Equal(Simplified(five * x), Simplified(three * x - five * x));
        Assert.Equal((two * x * x).Tree.Simplify(), Simplified(four * x * (four * x)));
        Assert.Equal(Simplified(f7.Constant(6) * x * y), Simplified(two * x * y + y * x * four));
        // coefficients that become zero drop out: 2 + 5 = 7 = 0
        Assert.Equal(y.Tree, Simplified(two * x + y + five * x));
        var zero = Simplified(two * x + five * x);
        Assert.True(zero.IsZero);
        // the terms keep their order, and the value agrees with the unsimplified tree at every point of GF(7)²
        var e = three * x * y + x + four * x * y + two * x * x + three;
        var s = Expression<int>.Over(f7, e.Tree.Simplify());
        for (int a = 0; a < 7; a++)
        {
            for (int b = 0; b < 7; b++)
            {
                Assert.Equal(e.Evaluate(("x", a), ("y", b)), s.Evaluate(("x", a), ("y", b)));
            }
        }
    }

    [Fact]
    public void Shared_Simplify_collects_like_terms_over_a_number_field()
    {
        // α² = 2: α·x + α·x = 2α·x, (α·x)(α·x) = 2x², α·x - α·x = 0
        var field = new AlgebraicNumberField(-2, 0, 1);
        var x = field.Variable("x");
        var alpha = field.Constant(field.Generator);
        var doubled = (alpha * x + alpha * x).Tree.Simplify();
        Assert.Equal((field.Constant(field.Element(0, 2)) * x).Tree, doubled);
        var square = Expression<NumberFieldElement>.Over(field, (alpha * x * (alpha * x)).Tree.Simplify());
        Assert.Equal(field.Element(18), square.Evaluate(("x", field.Element(3))));
        Assert.DoesNotContain("α", square.ToString());
        Assert.True((alpha * x - alpha * x).Tree.Simplify().IsZero);
    }
}
