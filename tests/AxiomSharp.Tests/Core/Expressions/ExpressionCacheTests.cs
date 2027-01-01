using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Core.Optimization;

namespace AxiomSharp.Tests.Core.Expressions;

public class ExpressionCacheTests
{
    [Fact]
    public void StaysBoundedWhileAllExpressionsAreAlive()
    {
        var x = Var.New("x");
        var alive = new List<Expression>();
        for (var i = 1; i <= 25000; i++)
        {
            Expression sum = x + new Rational(i, 7919);
            alive.Add(sum);
            alive.Add(sum.Simplify());
        }

        // two tables of 10000 entries each; other tests running at the same time may add a few while a table is exchanged
        var stats = ExpressionCache.GetCacheStats();
        Assert.InRange(stats.SimplificationCount, 1, 21000);
        // an early entry has been dropped and is computed again with the same result
        Assert.Equal(alive[1], alive[0].Simplify());
        GC.KeepAlive(alive);
    }
}
