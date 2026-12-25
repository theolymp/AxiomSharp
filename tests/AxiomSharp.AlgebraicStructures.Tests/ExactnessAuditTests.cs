using System.Numerics;
using System.Reflection;
using Xunit;

namespace AxiomSharp.AlgebraicStructures.Tests;

public class ExactnessAuditTests
{
    [Fact]
    public void ModularGcdSquareRootBeyondDoubleRange()
    {
        var sqrt = typeof(AxiomSharp.AlgebraicStructures.ExteriorAlgebra<,>).Assembly.GetType("AxiomSharp.AlgebraicStructures.ModP", throwOnError: true)!
            .GetMethod("Sqrt", BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static)!;
        var root = BigInteger.Pow(10, 400) + 7;
        Assert.Equal(root, (BigInteger)sqrt.Invoke(null, [root * root])!);
    }
}
