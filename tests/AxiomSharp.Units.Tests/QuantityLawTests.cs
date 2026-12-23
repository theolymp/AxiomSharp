using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Units.Core;
using Xunit;

namespace AxiomSharp.Units.Tests;

/// <summary>
/// Law suite for <see cref="Quantity{T}"/> over <see cref="Rational"/>: the laws hold exactly, so every check is an equality
/// of values in a common unit.
/// </summary>
public class QuantityLawTests
{
    public static TheoryData<string, string> UnitPairs => new()
    {
        { "km", "m" }, { "in", "cm" }, { "h", "s" }, { "km/h", "m/s" }, { "kWh", "J" }, { "mi", "ft" }, { "L", "m^3" },
    };

    private static readonly string[] Units = ["m", "km", "s", "h", "kg", "N", "J", "m/s", "A", "kWh"];

    private static IEnumerable<Quantity<Rational>> Samples() =>
        Units.Select((u, i) => new Quantity<Rational>(new Rational(2 * i + 3, i + 2), PhysicalUnit.Parse(u)));

    private static Rational SI(Quantity<Rational> q) => q.SIValue;

    [Theory]
    [MemberData(nameof(UnitPairs))]
    public void Conversion_RoundTripIsExact(string from, string to)
    {
        // q -> to -> from returns the same value: the factors are exact fractions and inverse to each other
        var q = new Quantity<Rational>(new Rational(7, 3), PhysicalUnit.Parse(from));
        var back = q.To(PhysicalUnit.Parse(to)).To(PhysicalUnit.Parse(from));
        Assert.Equal(q.Value, back.Value);
        Assert.Equal(SI(q), SI(q.To(PhysicalUnit.Parse(to))));
    }

    [Fact]
    public void ProductThenQuotient_GivesBackTheQuantity()
    {
        // (a b) / b = a, value and dimension (the unit symbol may be the coherent product, the SI value is the same)
        foreach (var a in Samples())
        {
            foreach (var b in Samples())
            {
                var r = a * b / b;
                Assert.Equal(a.Dimensions, r.Dimensions);
                Assert.Equal(SI(a), SI(r));
            }
        }
    }

    [Fact]
    public void Dimensions_AddUnderMultiplication()
    {
        // dim(a b) = dim a + dim b in exponent space, dim(a / b) = dim a - dim b, dim(a / a) = 1
        foreach (var a in Samples())
        {
            foreach (var b in Samples())
            {
                Assert.Equal(a.Dimensions * b.Dimensions, (a * b).Dimensions);
                Assert.Equal(a.Dimensions / b.Dimensions, (a / b).Dimensions);
            }
        }

        foreach (var a in Samples())
        {
            Assert.Equal(Dimensions.Dimensionless, (a / a).Dimensions);
        }
    }

    [Fact]
    public void Addition_IsCommutativeAndAssociativeInSIValue()
    {
        // within one dimension: a + b and b + a differ only in the unit (left operand), their SI values agree
        var km = new Quantity<Rational>(3, PhysicalUnit.Parse("km"));
        var m = new Quantity<Rational>(250, PhysicalUnit.Parse("m"));
        var mi = new Quantity<Rational>(new Rational(1, 2), PhysicalUnit.Parse("mi"));
        Assert.Equal(SI(km + m), SI(m + km));
        Assert.Equal(SI(km + m + mi), SI(km + (m + mi)));
        Assert.Equal(SI(km), SI(km + m - m));
    }

    [Fact]
    public void Zero_IsTheIdentityForEveryDimension()
    {
        // the unit-free zero adds to any dimension and keeps the unit; 0 * q has the dimension of q
        foreach (var a in Samples())
        {
            Assert.Equal(a, a + Quantity<Rational>.Zero);
            Assert.Equal(a, Quantity<Rational>.Zero + a);
            Assert.Equal(-a.Value, (Quantity<Rational>.Zero - a).Value);
        }
    }

    [Fact]
    public void Distributivity_ScalarTimesSum()
    {
        // k (a + b) = k a + k b for a scalar k
        var a = new Quantity<Rational>(5, PhysicalUnit.Parse("m"));
        var b = new Quantity<Rational>(new Rational(3, 4), PhysicalUnit.Parse("ft"));
        var k = new Rational(-2, 7);
        Assert.Equal(SI(k * (a + b)), SI(k * a + k * b));
    }

    [Fact]
    public void MismatchedDimensions_Throw()
    {
        var length = new Quantity<Rational>(1, PhysicalUnit.Meter);
        var time = new Quantity<Rational>(1, PhysicalUnit.Second);
        Assert.Throws<DimensionalAnalysisException>(() => length + time);
        Assert.Throws<DimensionalAnalysisException>(() => length.To(PhysicalUnit.Second));
        Assert.Throws<DimensionalAnalysisException>(() => (Rational)length);
    }
}
