using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Formulas.Calculus;

namespace AxiomSharp.Tests.Formulas.Calculus;

public class MultipleIntegralImproperTests
{
    private static readonly VariableExpression X = Expression.Variable("x"), Y = Expression.Variable("y");

    private static double Value(Expression f, params IntegrationBounds[] bounds)
        => new SymbolicIntegral().MultipleIntegral(f, [.. bounds]).ToDouble();

    private static IntegrationBounds B(string v, Expression lower, Expression upper) => IntegrationBounds.Region(v, lower, upper);

    // the antiderivatives -1/x, ln|x| and tan x jump at the pole, so F(b) - F(a) was a finite number
    [Fact]
    public void DivergentIntegrals_Throw()
    {
        Assert.Throws<ArgumentException>(() => Value(1 / (X * X), B("x", -1, 1)));
        Assert.Throws<ArgumentException>(() => Value(1 / X, B("x", -1, 1)));
        Assert.Throws<ArgumentException>(() => Value(1 / (Expression.Cos(X) * Expression.Cos(X)), B("x", 0, 3)));
        Assert.Throws<ArgumentException>(() => Value(1 / ((X - 3) * (X - 3)), B("x", 0, Expression.Pi)));
        // the pole x = y lies inside the square for every y in (0, 1/2)
        Assert.Throws<ArgumentException>(() => Value(1 / ((X - Y) * (X - Y)), B("x", -1, 1), B("y", 0, new Rational(1, 2))));
    }

    [Fact]
    public void ConvergentImproperIntegrals_KeepTheirValue()
    {
        Assert.Equal(2, Value(1 / Expression.Sqrt(X), B("x", 0, 1)), 12);       // 2 sqrt(x) from 0 to 1
        Assert.Equal(-1, Value(Expression.Log(X), B("x", 0, 1)), 12);            // x ln x - x
        Assert.Equal(4, Value((X * X - 1) / (X - 1), B("x", 0, 2)), 12);        // integrand x + 1
        Assert.Equal(-4, Value((X * X - 1) / (X - 1), B("x", 2, 0)), 12);
        Assert.Equal(0.946083070367183, Value(Expression.Sin(X) / X, B("x", 0, 1)), 12); // Si(1)
        Assert.Equal(2, Value(1 / Expression.Sqrt(X), B("x", 0, 1), B("y", 0, 1)), 12);
    }

    // none of these has an elementary antiderivative, so they used to go straight to quadrature
    [Fact]
    public void DivergentIntegralsWithoutAntiderivative_Throw()
    {
        // e^x/x ~ 1/x and e^(-x^2)/x^2 ~ 1/x^2 at 0
        Assert.Throws<ArgumentException>(() => Value(Expression.Exp(X) / X, B("x", -1, 1)));
        Assert.Throws<ArgumentException>(() => Value(Expression.Exp(X) / X, B("x", -1, 2)));
        Assert.Throws<ArgumentException>(() => Value(Expression.Exp(X) / X, B("x", 0, 1)));
        Assert.Throws<ArgumentException>(() => Value(Expression.Exp(-X * X) / (X * X), B("x", -1, 1)));
        Assert.Throws<ArgumentException>(() => Value((Expression.Exp(X) - 1) / (X * X), B("x", -1, 1)));
        // the singularity lies in the outer variable
        Assert.Throws<ArgumentException>(() => Value(Expression.Exp(X * X) / Y, B("x", 0, 1), B("y", -1, 1)));
        Assert.Throws<ArgumentException>(() => Value(Expression.Exp(X * X) / Y, B("x", 0, 1), B("y", -1, 2)));
        Assert.Throws<ArgumentException>(() => Value(Expression.Exp(X * X) / (Y * Y), B("x", 0, 1), B("y", 0, 1)));
    }

    [Fact]
    public void ConvergentIntegralsWithoutAntiderivative_KeepTheirValue()
    {
        // Ei(1) - gamma = sum 1/(k k!) = 1.3179021514544..., removable at 0
        Assert.Equal(1.317902151454404, Value((Expression.Exp(X) - 1) / X, B("x", 0, 1)), 9);
        // sum over odd k of 2/(k k!) = 2 Shi(1)
        Assert.Equal(2.114501750751457, Value((Expression.Exp(X) - 1) / X, B("x", -1, 1)), 9);
        // sum 1/(k! (k + 1/2)) = 2.925303491814...
        Assert.Equal(2.925303491814364, Value(Expression.Exp(X) / Expression.Sqrt(X), B("x", 0, 1)), 8);
        // int_0^1 e^(x^2) dx = sum 1/(k! (2k + 1)) = 1.4626517459072, times int_0^1 y^(-1/2) dy = 2
        Assert.Equal(2.925303491814364, Value(Expression.Exp(X * X) / Expression.Sqrt(Y), B("x", 0, 1), B("y", 0, 1)), 2);
    }
}
