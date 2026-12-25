using System.Numerics;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using Xunit;

namespace AxiomSharp.Calculus.Tests;

/// <summary>Slowly decaying oscillations h(x) sin(ax+b), checked against closed forms and power series.</summary>
public class ImproperOscillatoryTests
{
    private static readonly VariableExpression X = Expression.Variable("x");

    private static void Agrees(Rational expected, Rational actual, int places)
        => Assert.True(Rational.Abs(expected - actual) < new Rational(1, BigInteger.Pow(10, places)),
            $"expected {expected.ToDouble()}, got {actual.ToDouble()}, difference {(expected - actual).ToDouble()}");

    private static Rational Integral(Expression f, Rational? a, Rational? b, int digits)
        => ImproperIntegrals.Quadrature(f, X, a, b, digits);

    // Si(x) = sum of (-1)^k x^(2k+1) / ((2k+1) (2k+1)!), the sine series integrated term by term
    private static Rational SineIntegral(int x, int digits)
    {
        var sum = Rational.Zero;
        BigInteger factorial = 1, power = x;
        for (int n = 1; n < 2 * digits; n += 2)
        {
            sum += new Rational(n % 4 == 1 ? power : -power, factorial * n);
            factorial *= (n + 1) * (n + 2);
            power *= (BigInteger)x * x;
        }

        return sum;
    }

    [Theory]
    [InlineData(30)]
    [InlineData(100)]
    public void Dirichlet_integral_is_half_pi(int digits)
        => Agrees(RationalMath.Pi(digits + 20) / 2, Integral(Expression.Sin(X) / X, 0, null, digits), digits - 1);

    [Theory]
    [InlineData(30)]
    [InlineData(100)]
    public void Sine_integral_tail_from_one(int digits)
        // pi/2 - Si(1)
        => Agrees(RationalMath.Pi(digits + 20) / 2 - SineIntegral(1, digits + 20), Integral(Expression.Sin(X) / X, 1, null, digits), digits - 1);

    [Fact]
    public void Lorentzian_cosine_is_pi_over_2e()
        => Agrees(RationalMath.Pi(60) / (2 * RationalMath.E(60)), Integral(Expression.Cos(X) / (1 + X * X), 0, null, 40), 38);

    [Fact]
    public void Fresnel_type_square_root()
        // Gamma(1/2) sin(pi/4) = sqrt(pi/2)
        => Agrees(RationalMath.Sqrt(RationalMath.Pi(60) / 2, 50), Integral(Expression.Sin(X) / Expression.Sqrt(X), 0, null, 40), 38);

    [Fact]
    public void Frequency_phase_and_both_ends()
    {
        var pi = RationalMath.Pi(60);
        // sin(-3x)/x: substitution u = 3x gives -pi/2
        Agrees(-pi / 2, Integral(Expression.Sin(-3 * X) / X, 0, null, 30), 28);
        // the whole line: twice the half line
        Agrees(pi, Integral(Expression.Sin(X) / X, null, null, 30), 28);
        // cos(2x + 1)/(x^2 + 1) over R: cos 1 times the Fourier transform pi e^(-2) (the sine part is odd)
        Agrees(RationalMath.Cos(1, 60) * pi * RationalMath.Exp(-2, 60), Integral(Expression.Cos(2 * X + 1) / (X * X + 1), null, null, 30), 28);
        // x -> -x: the lower infinite end
        Agrees(pi / 2 - SineIntegral(1, 60), Integral(Expression.Sin(X) / X, null, -1, 30), 28);
    }

    [Fact]
    public void Features_of_the_factor_move_the_start_of_the_tail()
    {
        // x sin x/(x^2 + 100) has its maximum at x = 10; the integral over (0, inf) is pi e^(-10)/2
        Agrees(RationalMath.Pi(60) * RationalMath.Exp(-10, 60) / 2, Integral(X * Expression.Sin(X) / (X * X + 100), 0, null, 30), 28);
    }

    [Fact]
    public void Monomial_phases()
    {
        // Fresnel: the integrals of sin x^2 and cos x^2 over (0, inf) are sqrt(pi/8), over R twice that
        var fresnel = RationalMath.Sqrt(RationalMath.Pi(60) / 8, 50);
        Agrees(fresnel, Integral(Expression.Sin(X * X), 0, null, 30), 28);
        Agrees(fresnel, Integral(Expression.Cos(X * X), 0, null, 30), 28);
        Agrees(2 * fresnel, Integral(Expression.Sin(X * X), null, null, 30), 28);
        // u = x^4 gives du/(4u) = dx/x, a quarter of the Dirichlet integral: sin(x^4)/x over (0, inf) = pi/8
        Agrees(RationalMath.Pi(60) / 8, Integral(Expression.Sin(X * X * X * X) / X, 0, null, 30), 28);
    }

    // Euler's constant (published decimal expansion), 50 places
    private static readonly Rational Gamma = Rational.Parse("57721566490153286060651209008240243104215933593992")
        / BigInteger.Pow(10, 50);

    [Fact]
    public void Logarithm_times_sine_over_x()
    {
        // By parts with v = Si(x) - pi/2 (so v' = sin x/x): the integral over (1, inf) is the integral of (pi/2 - Si(x))/x.
        // Over (0, inf) the integral of ln x sin x/x is -gamma pi/2, and on (0, 1) integrating x^(2k) ln x gives
        // -1/(2k+1)^2 for each term of the sine series. Hence
        // I = -gamma pi/2 + sum (-1)^k / ((2k+1)^2 (2k+1)!), the sum being the integral of Si(x)/x over (0, 1).
        var series = Rational.Zero;
        BigInteger factorial = 1;
        for (int n = 1; n < 60; n += 2)
        {
            series += new Rational(n % 4 == 1 ? 1 : -1, factorial * n * n);
            factorial *= (n + 1) * (n + 2);
        }

        var expected = series - Gamma * RationalMath.Pi(60) / 2;
        var f = Expression.Ln(X) * Expression.Sin(X) / X;
        Agrees(expected, Integral(f, 1, null, 30), 28);
        var result = ImproperIntegrals.Evaluate(f, X, 1, null, 30);
        Assert.True(result.Converges, result.Reason);
        Agrees(expected, result.Value!.Value, 28);
    }

    [Fact]
    public void Eventual_sign_from_the_dominant_term_decides_divergence_too()
        // h = x/ln x: h' = (ln x - 1)/ln^2 x is eventually positive and h -> inf, so the integral diverges
        => Assert.Equal(Convergence.Divergent, ImproperIntegrals.Evaluate(X * Expression.Sin(X) / Expression.Ln(X), X, 2, null).Convergence);

    // S(a) and C(a), the integrals of sin t^2 and cos t^2 over (0, a), from the series of sine and cosine integrated term by term
    private static (Rational Sin, Rational Cos) Fresnel(Rational a, int terms)
    {
        Rational sin = Rational.Zero, cos = Rational.Zero, power = a;   // a^(2n+1) (-1)^floor(n/2) / n!
        for (int n = 0; n < terms; n++)
        {
            var term = power / (2 * n + 1);
            if (n % 2 == 0)
            {
                cos += term;
            }
            else
            {
                sin += term;
            }

            power *= (n % 2 == 1 ? -1 : 1) * a * a / (n + 1);
        }

        return (sin, cos);
    }

    [Fact]
    public void Quadratic_phase_with_a_linear_term()
    {
        // t = x + 1/2: x^2 + x = t^2 - 1/4, so the integral over (0, inf) is that of sin(t^2 - 1/4) over (1/2, inf)
        // = cos(1/4) (F - S(1/2)) - sin(1/4) (F - C(1/2)) with F = sqrt(pi/8), the Fresnel integral over (0, inf)
        var f = RationalMath.Sqrt(RationalMath.Pi(60) / 8, 55);
        var (s, c) = Fresnel(new Rational(1, 2), 60);
        var quarter = new Rational(1, 4);
        var expected = RationalMath.Cos(quarter, 60) * (f - s) - RationalMath.Sin(quarter, 60) * (f - c);
        Agrees(expected, Integral(Expression.Sin(X * X + X), 0, null, 30), 28);
        // x -> -x gives the lower infinite end; a negative leading coefficient changes the sign of the sine
        Agrees(expected, Integral(Expression.Sin(X * X - X), null, 0, 30), 28);
        Agrees(-expected, Integral(Expression.Sin(-(X * X) - X), 0, null, 30), 28);
        var result = ImproperIntegrals.Evaluate(Expression.Sin(X * X + X), X, 0, null, 30);
        Assert.True(result.Converges, result.Reason);
        Agrees(expected, result.Value!.Value, 28);
    }

    [Fact]
    public void Quadratic_phase_shifted_to_the_left()
    {
        // t = x - 3/2: x^2 - 3x + 1 = t^2 - 5/4; cos(t^2 - 5/4) over (-3/2, inf) is
        // cos(5/4) (F + C(3/2)) + sin(5/4) (F + S(3/2)), and over the whole line 2F (cos(5/4) + sin(5/4))
        var f = RationalMath.Sqrt(RationalMath.Pi(60) / 8, 55);
        var (s, c) = Fresnel(new Rational(3, 2), 90);
        var cos = RationalMath.Cos(new Rational(5, 4), 60);
        var sin = RationalMath.Sin(new Rational(5, 4), 60);
        var phase = X * X - 3 * X + 1;
        Agrees(cos * (f + c) + sin * (f + s), Integral(Expression.Cos(phase), 0, null, 30), 28);
        Agrees(2 * f * (cos + sin), Integral(Expression.Cos(phase), null, null, 30), 28);
        // 4 x^2 + 4 x = (2x + 1)^2 - 1: u = 2x + 1 gives half the integral of sin(u^2 - 1) over (1, inf)
        var (s1, c1) = Fresnel(Rational.One, 70);
        Agrees((RationalMath.Cos(1, 60) * (f - s1) - RationalMath.Sin(1, 60) * (f - c1)) / 2,
            Integral(Expression.Sin(4 * X * X + 4 * X), 0, null, 30), 28);
    }

    [Fact]
    public void Peak_far_out_is_summed_over_half_periods()
    {
        // Fujiwara's bound for (x-200)^2+1 is 800; the sharper bound used far out is still above 64 half periods.
        // t = x - 200: I = sin 200 J_c + cos 200 J_s with J_c, J_s the integrals of cos t/(t^2+1), sin t/(t^2+1)
        // over (-200, inf). The odd sine part cancels on (-200, 200), so J_s = T_s and J_c = pi/e - T_c, where
        // T_c + i T_s is the integral of g(t) e^(it) over (X, inf), X = 200, g = 1/(t^2+1). Integrating by parts
        // repeatedly gives e^(iX) sum i^(k+1) g^(k)(X), with g = Im 1/(t - i), g^(k) = (-1)^k k! Im (t - i)^(-k-1).
        Rational x = 200, norm = x * x + 1, re = x / norm, im = 1 / norm;       // w = 1/(x - i) = (x + i)/(x^2 + 1)
        Rational pr = re, pi = im, factorial = 1, sumRe = Rational.Zero, sumIm = Rational.Zero;
        for (int k = 0; k < 30; k++)
        {
            var g = (k % 2 == 0 ? 1 : -1) * factorial * pi;
            switch ((k + 1) % 4)                                                  // i^(k+1)
            {
                case 0: sumRe += g; break;
                case 1: sumIm += g; break;
                case 2: sumRe -= g; break;
                default: sumIm -= g; break;
            }

            (pr, pi) = (pr * re - pi * im, pr * im + pi * re);
            factorial *= k + 1;
        }

        var cos = RationalMath.Cos(x, 60);
        var sin = RationalMath.Sin(x, 60);
        var tailCos = cos * sumRe - sin * sumIm;
        var tailSin = cos * sumIm + sin * sumRe;
        var expected = sin * (RationalMath.Pi(60) / RationalMath.E(60) - tailCos) + cos * tailSin;
        Agrees(expected, Integral(Expression.Sin(X) / ((X - 200) * (X - 200) + 1), 0, null, 20), 19);
    }

    // Gamma(1/3) (published decimal expansion), 36 places
    private static readonly Rational GammaThird = Rational.Parse("2678938534707747633655692940974677644")
        / BigInteger.Pow(10, 36);

    // The integrals of sin(x^3+x) and cos(x^3+x) over (0, inf). On the ray x = r e^(i pi/6) the cube is i r^3, so that
    // the integral of e^(i(x^3+x)) is e^(i pi/6) times the integral of e^(-r^3) e^(i r e^(i pi/6)). Expanding the second factor,
    // i e^(i pi/6) = w = e^(2 pi i/3), and the integral of r^k e^(-r^3) is Gamma((k+1)/3)/3: the sum of
    // e^(i(pi/6 + 2 pi k/3)) Gamma((k+1)/3)/(3 k!). The angle depends on k mod 3 only: pi/6, 5 pi/6, 3 pi/2.
    private static (Rational Sin, Rational Cos) CubicWithLinearTerm()
    {
        var pi = RationalMath.Pi(60);
        var root3 = RationalMath.Sqrt(3, 60);
        Rational first = GammaThird, second = 2 * pi / (root3 * GammaThird), third = 1;    // Gamma(1/3), Gamma(2/3), Gamma(1)
        Rational s0 = 0, s1 = 0, s2 = 0, factorial = 1;                                   // factorial = (3m)!
        for (int m = 0; m < 40; m++)
        {
            s0 += first / factorial / 3;
            s1 += second / (factorial * (3 * m + 1)) / 3;
            s2 += third / (factorial * (3 * m + 1) * (3 * m + 2)) / 3;
            factorial *= (3 * m + 1) * (3 * m + 2) * (3 * m + 3);
            first *= new Rational(3 * m + 1, 3);
            second *= new Rational(3 * m + 2, 3);
            third *= m + 1;
        }

        return ((s0 + s1) / 2 - s2, root3 / 2 * (s0 - s1));
    }

    [Fact]
    public void Cubic_phase_with_a_linear_term()
    {
        var (sin, cos) = CubicWithLinearTerm();
        var phase = X * X * X + X;
        Agrees(sin, Integral(Expression.Sin(phase), 0, null, 25), 23);
        // a negative leading coefficient, and x -> -x at the lower infinite end
        Agrees(cos, Integral(Expression.Cos(-phase), 0, null, 25), 23);
        Agrees(-sin, Integral(Expression.Sin(phase), null, 0, 25), 23);
        // addition theorem for the constant term
        Agrees(RationalMath.Cos(1, 60) * sin + RationalMath.Sin(1, 60) * cos, Integral(Expression.Sin(phase + 1), 0, null, 25), 23);
        var result = ImproperIntegrals.Evaluate(Expression.Sin(phase), X, 0, null, 25);
        Assert.True(result.Converges, result.Reason);
        Agrees(sin, result.Value!.Value, 23);
    }

    [Fact]
    public void Shifted_cube_agrees_with_the_monomial_route()
        // t = x + 1: sin((x+1)^3) over (0, inf) is sin(t^3) over (1, inf), computed through u = t^3
        => Agrees(Integral(Expression.Sin(X * X * X), 1, null, 25),
            Integral(Expression.Sin(X * X * X + 3 * X * X + 3 * X + 1), 0, null, 25), 23);

    [Theory]
    [InlineData("sine")]
    [InlineData("factor tending to 1")]
    [InlineData("growing factor")]
    [InlineData("growing factor of a square")]
    [InlineData("growing factor of a cube")]
    [InlineData("peak too far out")]
    public void Divergent_or_unreachable_integrals_are_refused(string name)
    {
        var f = name switch
        {
            "sine" => Expression.Sin(X),
            "factor tending to 1" => X * Expression.Sin(X) / (X + 1),
            "growing factor" => X * Expression.Cos(X),
            "growing factor of a square" => X * Expression.Sin(X * X),
            // x^2 / (3 x^2 + 1) tends to 1/3, not to 0
            "growing factor of a cube" => X * X * Expression.Sin(X * X * X + X),
            _ => Expression.Sin(X) / ((X - 100000) * (X - 100000) + 1),
        };
        Assert.Throws<ArithmeticException>(() => Integral(f, 0, null, 20));
    }

    [Fact]
    public void Evaluate_with_digits_keeps_divergence()
    {
        Assert.Equal(Convergence.Divergent, ImproperIntegrals.Evaluate(Expression.Sin(X), X, 0, null, 30).Convergence);
        Assert.Equal(Convergence.Divergent, ImproperIntegrals.Evaluate(X * Expression.Sin(X) / (X + 1), X, 0, null, 30).Convergence);
        var lorentz = ImproperIntegrals.Evaluate(Expression.Cos(X) / (1 + X * X), X, 0, null, 30);
        Assert.True(lorentz.Converges, lorentz.Reason);
        Agrees(RationalMath.Pi(60) / (2 * RationalMath.E(60)), lorentz.Value!.Value, 28);
    }
}
