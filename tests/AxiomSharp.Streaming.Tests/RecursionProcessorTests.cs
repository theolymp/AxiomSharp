using AxiomSharp.Core.Compilation;
using AxiomSharp.Core.Expressions;
using Xunit;
using Expression = AxiomSharp.Core.Expressions.Expression;

namespace AxiomSharp.Streaming.Tests;

public class RecursionProcessorTests
{
    [Fact]
    public void BlockSizes_DoNotChangeTheResult_AndShapeIsChecked()
    {
        var x = Expression.Variable("x");
        var s = Expression.Variable("s");
        var program = CompiledRecursion.Create<float>([x], [(s, s + x)], [s + x]);
        var processor = program.Start().AsBlockProcessor();
        float[] input = [1, 2, 3, 4];
        var output = new float[6];
        Assert.Equal(1, processor.Process(input.AsSpan(0, 1), output));
        Assert.Equal(3, processor.Process(input.AsSpan(1), output.AsSpan(1)));
        Assert.Equal([1f, 3, 6, 10, 0, 0], output);
        Assert.Equal([1f, 3, 6, 10], processor.Run(input)); // Run resets first
        Assert.Throws<ArgumentException>(() => processor.Process(input, new float[3]));
        var two = CompiledRecursion.Create<float>([x], [], [x, x]).Start();
        Assert.Throws<ArgumentException>(() => two.AsBlockProcessor());
    }
}
