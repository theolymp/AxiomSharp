using Xunit;
using AxiomSharp.Core.Expressions;

namespace AxiomSharp.Calculus.Tests;

public class ImproperQuickAnswerTests
{
    // e^x/x ~ 1/x, e^(-x^2)/x^2 ~ 1/x^2, (e^x - 1)/x^2 ~ 1/x and cos x/ln(1 + x) ~ 1/x at 0: all integrals over [-1, 1]
    // diverge; the answer must come quickly
    [Fact]
    public async Task PolesWithoutElementaryAntiderivative_AreAnsweredQuickly()
    {
        var x = Expression.Variable("x");
        Expression[] fs = [Expression.Exp(x) / x, Expression.Exp(-x * x) / (x * x),
            (Expression.Exp(x) - 1) / (x * x), Expression.Cos(x) / Expression.Log(1 + x)];
        foreach (var f in fs)
        {
            var result = await Task.Run(() => ImproperIntegrals.Evaluate(f, x, -1, 1)).WaitAsync(TimeSpan.FromSeconds(20));

            Assert.False(result.Converges, f.ToString());
            Assert.Null(result.Value);
        }

        foreach (var f in fs[..2])
        {
            Assert.Equal(Convergence.Divergent, ImproperIntegrals.Evaluate(f, x, -1, 1).Convergence);
        }
    }
}
