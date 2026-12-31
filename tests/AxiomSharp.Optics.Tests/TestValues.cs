using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Optics.Tests;

internal static class TestValues
{
    public static Rational R(long n, long d = 1) => new(n, d);

    public static Expression E(long n, long d = 1) => Expression.Constant(new Rational(n, d));

    public static double D(Expression e, params (string, Rational)[] values)
    {
        var context = EvaluationContext.Empty.WithDigits(30);
        foreach (var (name, value) in values)
        {
            e = e.Substitute(name, Expression.Constant(value));
        }

        return e.Evaluate(context).ToDouble();
    }

    public static void Close(double expected, Expression actual, double tolerance = 1e-12) =>
        Assert.Equal(expected, D(actual), tolerance);
}
