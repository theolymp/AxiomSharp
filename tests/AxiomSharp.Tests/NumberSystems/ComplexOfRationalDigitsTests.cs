using System.Numerics;
using AxiomSharp.Core.NumberSystems;
using Xunit;
using Q = AxiomSharp.Core.NumberSystems.ComplexOf<AxiomSharp.Core.NumberSystems.Rational>;

namespace AxiomSharp.Tests.NumberSystems;

public class ComplexOfRationalDigitsTests
{
    private static Q Z(int re, int im) => new(new Rational(re), new Rational(im));

    private static void Close(Q expected, Q actual, int digits)
    {
        var bound = Rational.Pow(10, -digits);
        Assert.True(Rational.Abs(expected.Re - actual.Re) < bound, $"real part, {digits} digits");
        Assert.True(Rational.Abs(expected.Im - actual.Im) < bound, $"imaginary part, {digits} digits");
    }

    // independent route: the power series Σ z^n/n! in exact arithmetic, |z| <= 2; 150 terms leave less than 2^150/150! < 10^-200
    private static Q Series(Q z, int first, int step, int sign)
    {
        var (term, sum) = (Q.One, Q.Zero);
        for (int n = 0, s = 1; n < 150; n++)
        {
            if (n >= first && (n - first) % step == 0)
            {
                sum += s < 0 ? term * -1 : term;
                s *= sign;
            }

            term = term * z / new Q(new Rational(n + 1));
        }

        return sum;
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(-2, 1)]
    [InlineData(0, 2)]
    public void Digits_decide_the_accuracy(int re, int im)
    {
        var z = new Q(new Rational(re, 2), new Rational(im));
        foreach (var d in new[] { 1, 30, 80 })
        {
            Close(Series(z, 0, 1, 1), Q.Exp(z, d), d);
            Close(Series(z, 1, 2, -1), Q.Sin(z, d), d);
            Close(Series(z, 0, 2, -1), Q.Cos(z, d), d);
            Close(Series(z, 1, 2, 1), Q.Sinh(z, d), d);
            Close(Series(z, 0, 2, 1), Q.Cosh(z, d), d);
            Close(Series(z, 1, 2, -1) / Series(z, 0, 2, -1), Q.Tan(z, d), d);
            Close(Series(z, 1, 2, 1) / Series(z, 0, 2, 1), Q.Tanh(z, d), d);
        }
    }

    [Fact]
    public void Logarithm_root_and_power_invert_each_other()
    {
        var z = Z(-3, 2);
        const int d = 60;
        Close(z, Q.Exp(Q.Log(z, d + 5), d + 3), d);
        var root = Q.Sqrt(z, d + 5);
        Close(z, root * root, d);
        // z^(1/3) cubed
        var third = Q.Pow(z, new Q(new Rational(1, 3)), d + 5);
        Close(z, third * third * third, d);
        // |z| = sqrt(13), arg z = π - atan(2/3)
        Assert.True(Rational.Abs(z.Abs(d) * z.Abs(d) - 13) < Rational.Pow(10, -d + 2));
        Assert.True(Rational.Abs(z.Arg(d) - (RationalMath.Pi(d + 5) - RationalMath.Atan(new Rational(2, 3), d + 5))) < Rational.Pow(10, -d + 1));
        var (r, phi) = z.ToPolar(d + 5);
        Close(z, Q.FromPolar(r, phi, d + 3), d);
    }

    [Fact]
    public void Special_points_are_exact()
    {
        Assert.Equal(Q.One, Q.Exp(Q.Zero));
        Assert.Equal(Q.Zero, Q.Log(Q.One));
        Assert.Equal(Q.Zero, Q.Sin(Q.Zero));
        Assert.Equal(Q.One, Q.Cos(Q.Zero));
        Assert.Equal(Q.Zero, Q.Tan(Q.Zero));
        Assert.Equal(Q.One, Q.Cosh(Q.Zero));
        Assert.Equal(Z(2, 1), Q.Sqrt(Z(3, 4), 5));
        Assert.Equal(Z(-7, 24), Q.Pow(Z(3, 4), Z(2, 0), 5));
        Assert.Equal(Z(5, 0), new Q(Z(3, 4).Abs(3)));
        Assert.Equal(Rational.Zero, Z(7, 0).Arg(3));
    }

    [Fact]
    public void Large_values_and_the_poles_keep_the_digits()
    {
        // e^40 has 18 digits before the point: still 40 correct after it (e^40 = (e^20)^2)
        var e = RationalMath.Exp(20, 90);
        Close(new Q(e * e), Q.Exp(Z(40, 0), 40), 40);
        // tan near π/2: tan(π/2 - h) = cos h / sin h with h = 10^-20
        var h = Rational.Pow(10, -20);
        var x = RationalMath.Pi(100) / 2 - h;
        Close(new Q(RationalMath.Cos(h, 90) / RationalMath.Sin(h, 90)), Q.Tan(new Q(x), 30), 30);
    }

    [Fact]
    public void Limits_of_digits()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Q.Exp(Q.One, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => Q.Exp(Q.One, ComplexOfRational.MaxDigits + 1));
        var z = Q.Sqrt(Z(0, 1), ComplexOfRational.MaxDigits);
        Close(Z(0, 1), z * z, ComplexOfRational.MaxDigits - 2);
    }
}
