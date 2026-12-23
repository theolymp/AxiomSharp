using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.Optimization;

namespace AxiomSharp.Tests.Core;

public class ParallelProcessorTests
{
    [Fact]
    public void ProcessBatch_throws_one_AggregateException_after_processing_all_items()
    {
        var x = Expression.Variable("x");
        var items = new Expression[] { x, x + 1, x + 2 };
        int done = 0;
        var ex = Assert.Throws<AggregateException>(() => ParallelExpressionProcessor.ProcessBatch(items, e =>
        {
            Interlocked.Increment(ref done);
            if (e.Equals(items[1]))
            {
                throw new InvalidOperationException("boom");
            }

            return 1;
        }));
        Assert.Single(ex.InnerExceptions);
        Assert.Equal(3, done); // the failure did not stop the other items
    }

    [Fact]
    public void ProcessBatch_without_failures_returns_all_results()
    {
        var x = Expression.Variable("x");
        var r = ParallelExpressionProcessor.ProcessBatch(new Expression[] { x, x + 1 }, e => e.ToString());
        Assert.Equal(2, r.Count);
    }
}
