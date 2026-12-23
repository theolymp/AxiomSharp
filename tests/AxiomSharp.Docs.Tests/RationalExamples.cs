namespace AxiomSharp.Docs.Tests;

/// <summary>Samples for docs/modules/core.md.</summary>
public class RationalExamples
{
    [Fact]
    public void ExactArithmetic()
    {
        #region ExactArithmetic
        var a = 1.Over(3);
        var b = 1.Over(6);

        Rational sum = a + b;                 // 1/2, always kept in lowest terms
        Rational product = a * b;             // 1/18
        bool smaller = b < a;                 // true, exact comparison

        double approx = sum.ToDouble();       // 0.5
        #endregion

        Assert.Equal(new Rational(1, 2), sum);
        Assert.Equal(new Rational(1, 18), product);
        Assert.True(smaller);
        Assert.Equal(0.5, approx);
    }

    [Fact]
    public void GenericMath()
    {
        #region GenericMath
        // Rational implements INumber<Rational>, so generic algorithms work unchanged:
        static T Mean<T>(ReadOnlySpan<T> values) where T : INumber<T>
        {
            T sum = T.Zero;
            foreach (var v in values)
            {
                sum += v;
            }

            return sum / T.CreateChecked(values.Length);
        }

        Rational[] data = [new(1, 2), new(1, 3), new(1, 6)];
        Rational mean = Mean<Rational>(data); // exactly 1/3
        #endregion

        Assert.Equal(new Rational(1, 3), mean);
    }

    [Fact]
    public void UInt64ConversionDoesNotWrap()
    {
        Rational r = ulong.MaxValue;
        Assert.Equal(new BigInteger(ulong.MaxValue), r.Numerator);
        Assert.True(r.IsPositive);
    }
}
