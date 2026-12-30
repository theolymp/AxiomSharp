using AxiomSharp.Core.Compilation;
using AxiomSharp.Core.Expressions;
using Xunit;
using Expression = AxiomSharp.Core.Expressions.Expression;

namespace AxiomSharp.Calculus.Tests;

public class CompiledStepTests
{
    [Theory]
    [InlineData("heaviside")]
    [InlineData("step")]
    [InlineData("kronecker")]
    [InlineData("rect")]
    public void StepFunctionsMatchExactEvaluation(string name)
    {
        var x = Expression.Variable("x");
        Expression f = new FunctionExpression(name, x);
        var g = f.Compile<double>(x);
        double[] arguments = [-1, -0.5, -0.25, 0, 0.25, 0.5, 1];
        var block = new double[arguments.Length];
        g.InvokeBlock(arguments, block);
        for (int i = 0; i < arguments.Length; i++)
        {
            var exact = f.Evaluate(EvaluationContext.Empty.With("x", Core.NumberSystems.Rational.FromDouble(arguments[i], 0))).ToDouble();
            Assert.Equal(exact, g.Invoke(arguments[i]));
            Assert.Equal(exact, block[i]);
        }

        Assert.Equal(double.NaN, g.Invoke(double.NaN));
        Assert.Equal((float)g.Invoke(0.5), f.Compile<float>(x).Invoke(0.5f));
    }

    [Fact]
    public void ImpulsesHaveNoFloatingPointVersion()
    {
        var x = Expression.Variable("x");
        Assert.Throws<NotSupportedException>(() => new FunctionExpression("delta", x).Compile<double>(x));
    }

    [Fact]
    public void ValueAndGradient()
    {
        var x = Expression.Variable("x");
        var y = Expression.Variable("y");
        var f = (x * x * y) + new FunctionExpression("sin", y);
        var results = new double[3];
        f.CompileWithGradient<double>(x, y).InvokeInto([2, 3], results);
        // f = x^2 y + sin y, df/dx = 2 x y, df/dy = x^2 + cos y
        Assert.Equal(12 + Math.Sin(3), results[0], 1e-12);
        Assert.Equal(12, results[1], 1e-12);
        Assert.Equal(4 + Math.Cos(3), results[2], 1e-12);
    }
}
