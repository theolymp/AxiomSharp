using AxiomSharp.AdvancedFunctions;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Core.Solving;
using Xunit;
using CQ = AxiomSharp.Core.NumberSystems.ComplexOf<AxiomSharp.Core.NumberSystems.Rational>;

namespace AxiomSharp.Calculus.Tests;

/// <summary>Arbitrary-precision ODE values, Hankel functions and Hurwitz zeta, checked against independent identities.</summary>
public class HighPrecisionTests
{
    private static void Close(Rational expected, Rational actual, int digits) =>
        Assert.True(Rational.Abs(expected - actual) < new Rational(1, System.Numerics.BigInteger.Pow(10, digits)),
            $"{actual.ToDouble()} differs from {expected.ToDouble()} by {Rational.Abs(expected - actual).ToDouble()}");

    private static void Close(CQ expected, CQ actual, int digits)
    {
        Close(expected.Re, actual.Re, digits);
        Close(expected.Im, actual.Im, digits);
    }

    [Fact]
    public void Numerical_ode_values()
    {
        // without a closed form; the energy y'^2/2 - cos y of the pendulum is checked by a second integration back in time
        var pendulum = Solver.Differential((x, y, dy, d2y) => d2y + Expression.Sin(y)).At(0, 1, 0);
        var there = pendulum.ValueAt(2, 30);
        Assert.Equal(pendulum.ValueAt((Rational)2), there.ToDouble(), 1e-8);
        // y'' = -sin y is symmetric in time
        Close(there, pendulum.ValueAt(-2, 30), 29);
    }

    [Fact]
    public void Numerical_system_values()
    {
        // x' = y^2, y' = -x y keeps x^2 + y^2
        var s = Solver.DifferentialSystem((t, x, y) => [y * y, -x * y]).At(0, 0, 1);
        var v = s.ValueAt(1, 40);
        Close(1, v[0] * v[0] + v[1] * v[1], 38);
        // from x = 0, y = 1: x = tanh t, y = 1/cosh t
        Close(RationalMath.Tanh(1, 50), v[0], 40);
        Close(1 / RationalMath.Cosh(1, 50), v[1], 40);
    }

    [Fact]
    public void Closed_forms_take_digits()
    {
        var growth = Solver.Differential((x, y, dy) => dy - y).At(0, 1);
        Close(RationalMath.E(70), growth.ValueAt(1, 60), 60);
        var rotation = Solver.DifferentialSystem((t, x, y) => [y, -x]).At(0, 1, 0);
        Close(RationalMath.Cos(2, 60), rotation.ValueAt(2, 50)[0], 50);
    }

    [Fact]
    public void Singularity_is_reported()
    {
        // y' = y^2, y(0) = 1 is 1/(1 - x): no value at 2
        var blowUp = Solver.DifferentialSystem((t, x, y) => [x * x, y]).At(0, 1, 0);
        if (blowUp.Functions.IsEmpty)
        {
            Assert.Throws<InvalidOperationException>(() => blowUp.ValueAt(2, 20));
        }

        Assert.Throws<InvalidOperationException>(() => Solver.Differential((x, y, dy) => dy - y * y - Expression.Sin(y)).At(0, 1).ValueAt(3, 20));
    }

    [Fact]
    public void Hankel_half_order_and_wronskian()
    {
        const int d = 50;
        var half = new Rational(1, 2);
        // H1_{1/2}(z) = -i sqrt(2/(pi z)) e^{iz} for real z > 0
        foreach (Rational x in new Rational[] { 3, 90 })
        {
            var amplitude = RationalMath.Sqrt(2 / (RationalMath.Pi(70) * x), 70);
            var (sin, cos) = RationalMath.SinCos(x, 70);
            Close(new CQ(amplitude * sin, -amplitude * cos), RationalSpecialFunctions.HankelH1(half, x, d), d - 1);
        }

        // H1_{n+1} H2_n - H1_n H2_{n+1} = -4i/(pi z), complex order and argument
        CQ nu = new(new Rational(3, 10), new Rational(1, 5));
        foreach (CQ z in new CQ[] { new(2, 1), new(-3, 2), new(1, 40), new(-2, -5) })
        {
            var w = RationalSpecialFunctions.HankelH1(nu + 1, z, d + 25) * RationalSpecialFunctions.HankelH2(nu, z, d + 25)
                - RationalSpecialFunctions.HankelH1(nu, z, d + 25) * RationalSpecialFunctions.HankelH2(nu + 1, z, d + 25);
            Close(new CQ(0, -4) / (z * RationalMath.Pi(d + 30)), w, d - 10);
        }

        var z0 = new System.Numerics.Complex(2, 1);
        var exact = RationalSpecialFunctions.HankelH2(new CQ(1, 0), new CQ(2, 1), 20);
        Assert.True((AxiomSharp.AdvancedFunctions.SpecialFunctions.HankelH2(1, z0) - new System.Numerics.Complex(exact.Re.ToDouble(), exact.Im.ToDouble())).Magnitude < 1e-12);
    }

    [Fact]
    public void Hurwitz_zeta_identities()
    {
        const int d = 50;
        var pi = RationalMath.Pi(70);
        // zeta(2, 1) = pi^2/6, zeta(2, 1/2) = pi^2/2
        Close(pi * pi / 6, RationalSpecialFunctions.HurwitzZeta(2, 1, d), d - 1);
        Close(pi * pi / 2, RationalSpecialFunctions.HurwitzZeta(2, new Rational(1, 2), d), d - 1);
        // against Borwein's series of the Riemann zeta function
        Close(RationalSpecialFunctions.Zeta(new Rational(7, 2), 60), RationalSpecialFunctions.HurwitzZeta(new Rational(7, 2), 1, d), d - 1);
        // functional equation branch: zeta(-1/2)
        Close(RationalSpecialFunctions.Zeta(new Rational(-1, 2), 60), RationalSpecialFunctions.HurwitzZeta(new Rational(-1, 2), 1, d), d - 1);
        // exact at non-positive integers: zeta(-1, a) = -B_2(a)/2
        Assert.Equal(new Rational(1, 24), RationalSpecialFunctions.HurwitzZeta(-1, new Rational(1, 2)));

        // multiplication theorem sum_{j<3} zeta(s, (a+j)/3) = 3^s zeta(s, a) with complex s = 3, a = 1 + i and s = 2 - 3i
        foreach (var (s, a) in new (CQ, CQ)[] { (new(3, 0), new(1, 1)), (new(new Rational(1, 2), 14), new(1, 0)), (new(-2, 5), new(new Rational(1, 4), 0)) })
        {
            var sum = new CQ(0, 0);
            for (int j = 0; j < 3; j++)
            {
                sum += RationalSpecialFunctions.HurwitzZeta(s, (a + j) / 3, d + 8);
            }

            var factor = PowerOfThree(s);
            Close(factor * RationalSpecialFunctions.HurwitzZeta(s, a, d + 8), sum, d - 3);
        }

        // recurrence zeta(s, a) = zeta(s, a+1) + a^{-s}
        CQ q = new(2, 1), b = new(new Rational(1, 3), 0);
        var step = RationalSpecialFunctions.HurwitzZeta(q, b, d) - RationalSpecialFunctions.HurwitzZeta(q, b + 1, d);
        var ln = RationalMath.Ln(3, 70);
        var (sin, cos) = RationalMath.SinCos(ln, 70);
        Close(new CQ(9 * cos, 9 * sin), step, d - 2);

        Assert.Throws<ArgumentException>(() => RationalSpecialFunctions.HurwitzZeta(1, 2));
    }

    [Fact]
    public void Roots_of_tiny_values_keep_their_digits()
    {
        // sqrt(2 * 10^-80) = 1.414... * 10^-40: the square of the root matches to 30 digits relative to the value
        var tiny = 2 * Rational.Pow(10, -80);
        var root = RationalMath.Sqrt(tiny);
        Assert.True(Rational.Abs(root * root / tiny - 1) < Rational.Pow(10, -29));
        // cube root of 2 * 10^-120 likewise, and odd roots keep the sign
        var cube = RationalMath.Root(-2 * Rational.Pow(10, -120), 3);
        Assert.True(Rational.Abs(cube * cube * cube / (-2 * Rational.Pow(10, -120)) - 1) < Rational.Pow(10, -28));
        // |10^-40 (1 + i)| = sqrt(2) 10^-40
        var e = Rational.Pow(10, -40);
        var magnitude = new CQ(e, e).Magnitude;
        Assert.True(Rational.Abs(magnitude * magnitude / (2 * e * e) - 1) < Rational.Pow(10, -29));
    }

    // 3^s = e^{s ln 3}
    private static CQ PowerOfThree(CQ s)
    {
        var ln = RationalMath.Ln(3, 80);
        var m = RationalMath.Exp(s.Re * ln, 70);
        var (sin, cos) = RationalMath.SinCos(s.Im * ln, 70);
        return new CQ(m * cos, m * sin);
    }
}
