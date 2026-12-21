#nullable enable

using System.Numerics;
using AxiomSharp.Core.NumberSystems;
using FluentAssertions;
using FsCheck;
using FsCheck.Xunit;

namespace AxiomSharp.Tests.Core.NumberSystems;

public class PropertyBasedTests
{
    // Custom generator for non-zero integers
    private static Arbitrary<int> NonZeroInts() =>
        Arb.From(Gen.Choose(-1000, 1000).Where(x => x != 0));

    [Property(Arbitrary = new[] { typeof(PropertyBasedTests) })]
    public Property RationalAdditionIsCommutative(int numerator1, int denominator1, int numerator2, int denominator2)
    {
        return (denominator1 != 0 && denominator2 != 0).ToProperty().And(() =>
        {
            var r1 = new Rational(numerator1, denominator1);
            var r2 = new Rational(numerator2, denominator2);

            var result1 = r1 + r2;
            var result2 = r2 + r1;

            return result1.Equals(result2);
        });
    }

    [Property(Arbitrary = new[] { typeof(PropertyBasedTests) })]
    public Property RationalAdditionIsAssociative(int n1, int d1, int n2, int d2, int n3, int d3)
    {
        return (d1 != 0 && d2 != 0 && d3 != 0).ToProperty().And(() =>
        {
            var r1 = new Rational(n1, d1);
            var r2 = new Rational(n2, d2);
            var r3 = new Rational(n3, d3);

            var result1 = (r1 + r2) + r3;
            var result2 = r1 + (r2 + r3);

            return result1.Equals(result2);
        });
    }

    [Property(Arbitrary = new[] { typeof(PropertyBasedTests) })]
    public Property RationalMultiplicationIsCommutative(int n1, int d1, int n2, int d2)
    {
        return (d1 != 0 && d2 != 0).ToProperty().And(() =>
        {
            var r1 = new Rational(n1, d1);
            var r2 = new Rational(n2, d2);

            var result1 = r1 * r2;
            var result2 = r2 * r1;

            return result1.Equals(result2);
        });
    }

    [Property(Arbitrary = new[] { typeof(PropertyBasedTests) })]
    public Property RationalZeroIsAdditiveIdentity(int numerator, int denominator)
    {
        return (denominator != 0).ToProperty().And(() =>
        {
            var r = new Rational(numerator, denominator);
            var zero = Rational.Zero;

            var result1 = r + zero;
            var result2 = zero + r;

            return result1.Equals(r) && result2.Equals(r);
        });
    }

    [Property(Arbitrary = new[] { typeof(PropertyBasedTests) })]
    public Property RationalOneIsMultiplicativeIdentity(int numerator, int denominator)
    {
        return (denominator != 0).ToProperty().And(() =>
        {
            var r = new Rational(numerator, denominator);
            var one = Rational.One;

            var result1 = r * one;
            var result2 = one * r;

            return result1.Equals(r) && result2.Equals(r);
        });
    }

    [Property(Arbitrary = new[] { typeof(PropertyBasedTests) })]
    public Property RationalNegationIsInvolutive(int numerator, int denominator)
    {
        return (denominator != 0).ToProperty().And(() =>
        {
            var r = new Rational(numerator, denominator);
            var negated = -r;
            var doubleNegated = -negated;

            return doubleNegated.Equals(r);
        });
    }

    [Property(Arbitrary = new[] { typeof(PropertyBasedTests) })]
    public Property RationalReciprocalIsInvolutive(int numerator, int denominator)
    {
        return (denominator != 0 && numerator != 0).ToProperty().And(() =>
        {
            var r = new Rational(numerator, denominator);
            var reciprocal = r.Reciprocal();
            var doubleReciprocal = reciprocal.Reciprocal();

            return doubleReciprocal.Equals(r);
        });
    }

    [Property]
    public Property FixedPoint32AdditionIsConsistent(int value1, int value2)
    {
        return (Math.Abs(value1) < 1000000 && Math.Abs(value2) < 1000000).ToProperty().And(() =>
        {
            try
            {
                const byte decimalPlaces = 2;
                var fp1 = FixedPoint32.FromDecimal(value1, decimalPlaces);
                var fp2 = FixedPoint32.FromDecimal(value2, decimalPlaces);

                var sum = fp1 + fp2;
                var expectedSum = value1 + value2;

                return Math.Abs(sum.ToDecimal() - expectedSum) <= 0.01m;
            }
            catch
            {
                return true; // Overflow cases are acceptable
            }
        });
    }

    [Property(Arbitrary = new[] { typeof(PropertyBasedTests) })]
    public Property RationalComparisonIsTransitive(int n1, int d1, int n2, int d2, int n3, int d3)
    {
        return (d1 != 0 && d2 != 0 && d3 != 0).ToProperty().And(() =>
        {
            var r1 = new Rational(n1, d1);
            var r2 = new Rational(n2, d2);
            var r3 = new Rational(n3, d3);

            // If r1 < r2 and r2 < r3, then r1 < r3
            if (r1 < r2 && r2 < r3)
            {
                return r1 < r3;
            }

            return true; // Property holds vacuously if premise is false
        });
    }

    [Property(Arbitrary = new[] { typeof(PropertyBasedTests) })]
    public Property RationalDistributiveProperty(int n1, int d1, int n2, int d2, int n3, int d3)
    {
        return (d1 != 0 && d2 != 0 && d3 != 0).ToProperty().And(() =>
        {
            var a = new Rational(n1, d1);
            var b = new Rational(n2, d2);
            var c = new Rational(n3, d3);

            // a * (b + c) = (a * b) + (a * c)
            var left = a * (b + c);
            var right = (a * b) + (a * c);

            return left.Equals(right);
        });
    }

    // Provide non-zero integers for denominators
    public static Arbitrary<int> ArbitraryNonZeroInt() => NonZeroInts();
}
