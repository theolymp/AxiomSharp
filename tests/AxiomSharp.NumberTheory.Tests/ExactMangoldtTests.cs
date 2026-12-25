using AxiomSharp.Core.NumberSystems;
using AxiomSharp.NumberTheory;
using Xunit;

namespace AxiomSharp.NumberTheory.Tests;

public class ExactMangoldtTests
{
    [Fact]
    public void LambdaIsTheLogarithmOfThePrimeOfAPrimePower()
    {
        Assert.Equal(RationalMath.Ln(2, 30), NumberTheoreticFunctions.VonMangoldtFunction(8, 30));
        Assert.Equal(Rational.Zero, NumberTheoreticFunctions.VonMangoldtFunction(6, 30));
    }
}
