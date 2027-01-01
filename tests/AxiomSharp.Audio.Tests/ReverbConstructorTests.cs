using AxiomSharp.Core.NumberSystems;
using Xunit;

namespace AxiomSharp.Audio.Tests;

public class ReverbConstructorTests
{
    [Fact]
    public void Plain_numbers_with_default_arguments_are_not_ambiguous()
    {
        // these calls did not compile before; a decay of zero is refused
        Assert.ThrowsAny<ArgumentException>(() => new FdnReverb<float>(48000, default));
        Assert.NotNull(new FdnReverb<float>(48000, 2, default));
        Assert.NotNull(new FdnReverb<float>(48000, Rational.One));
    }
}
