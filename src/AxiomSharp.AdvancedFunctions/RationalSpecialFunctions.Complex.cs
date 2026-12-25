#nullable enable

using System.Numerics;
using CQ = AxiomSharp.Core.NumberSystems.ComplexOf<AxiomSharp.Core.NumberSystems.Rational>;
using PC = AxiomSharp.AdvancedFunctions.PreciseComplex;
using PM = AxiomSharp.AdvancedFunctions.PreciseComplexMath;

namespace AxiomSharp.AdvancedFunctions;

public static partial class RationalSpecialFunctions
{
    #region Hankel functions

    /// <summary>
    /// Hankel function $H^{(1)}_\nu(z) = J_\nu(z) + iY_\nu(z)$ for complex order $\nu$ and argument $z \ne 0$ (principal branch).
    /// Real and imaginary part have an absolute error below $10^{-d}$, $d$ = <paramref name="digits"/>.
    /// Example: $H^{(1)}_{1/2}(z) = -i\sqrt{2/(\pi z)}\,e^{iz}$; <c>HankelH1(new Rational(1, 2), 3, 50)</c>.
    /// </summary>
    public static CQ HankelH1(CQ nu, CQ z, int digits = RationalMath.DefaultDigits) => Hankel3(nu, z, digits, first: true);

    /// <summary>Hankel function $H^{(2)}_\nu(z) = J_\nu(z) - iY_\nu(z)$, $z \ne 0$; accuracy as <see cref="HankelH1"/>.</summary>
    public static CQ HankelH2(CQ nu, CQ z, int digits = RationalMath.DefaultDigits) => Hankel3(nu, z, digits, first: false);

    private static CQ Hankel3(CQ nu, CQ z, int digits, bool first)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(digits, 1);
        PC order = new(nu.Re, nu.Im), argument = new(z.Re, z.Im);
        // the kernel has relative accuracy: a first run finds the number of digits before the point
        var rough = ComplexBessel.H(order, argument, 8, first);
        int size = rough.IsZero ? 0 : Math.Max(0, (int)Math.Ceiling(rough.Log10Magnitude));
        var value = ComplexBessel.H(order, argument, digits + size + 3, first).Round(digits + 3);
        return new CQ(value.Re, value.Im);
    }

    #endregion

    #region Hurwitz zeta function

    /// <summary>
    /// Hurwitz zeta function $\zeta(s,a) = \sum_{n\ge0}(n+a)^{-s}$ (analytically continued) for real $s \ne 1$ and $a \gt 0$, with an
    /// absolute error below $10^{-d}$. Exact for $s = 0, -1, -2, \dots$: $\zeta(-n, a) = -B_{n+1}(a)/(n+1)$ (for every $a$).
    /// Example: $\zeta(2, \tfrac12) = \pi^2/2$.
    /// </summary>
    public static Rational HurwitzZeta(Rational s, Rational a, int digits = RationalMath.DefaultDigits) =>
        HurwitzZeta((CQ)s, (CQ)a, digits).Re;

    /// <summary>
    /// Hurwitz zeta function for complex $s \ne 1$ and $\operatorname{Re} a \gt 0$ by Euler-Maclaurin summation
    /// $\zeta(s,a) = \sum_{k\lt N}(k+a)^{-s} + \frac{w^{1-s}}{s-1} + \frac{w^{-s}}{2}
    /// + \sum_{j}\frac{B_{2j}}{(2j)!}\,s(s+1)\cdots(s+2j-2)\,w^{-s-2j+1}$, $w = N+a$; $N$ and the number of correction terms grow with
    /// <paramref name="digits"/>. Principal powers; real and imaginary part have an absolute error below $10^{-d}$.
    /// </summary>
    /// <exception cref="ArgumentException">$s = 1$ (pole), or $\operatorname{Re} a \le 0$ and $s$ is not an integer $\le 0$.</exception>
    public static CQ HurwitzZeta(CQ s, CQ a, int digits = RationalMath.DefaultDigits)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(digits, 1);
        PC sv = new(s.Re, s.Im), av = new(a.Re, a.Im);
        if (sv.Im.IsZero && sv.Re.IsOne)
        {
            throw new ArgumentException("The zeta function has a pole at s = 1.", nameof(s));
        }

        if (sv.IsInteger && !sv.Re.IsPositive && -sv.Re.Numerator <= 2000)
        {
            var exact = BernoulliPolynomialValue(1 - (int)sv.Re.Numerator, av) / new Rational((int)sv.Re.Numerator - 1);
            return new CQ(exact.Re, exact.Im);
        }

        if (!av.Re.IsPositive)
        {
            throw new ArgumentException("The real part of a must be positive.", nameof(a));
        }

        int n = digits / 2 + (int)Math.Ceiling(sv.Magnitude) + 8;
        for (int attempt = 0; attempt < 5; attempt++, n *= 2)
        {
            if (EulerMaclaurin(sv, av, n, digits) is { } value)
            {
                var rounded = value.Round(digits + 3);
                return new CQ(rounded.Re, rounded.Im);
            }
        }

        throw new InvalidOperationException($"The Hurwitz zeta function cannot be computed to {digits} decimals for these arguments.");
    }

    private static PC BernoulliPolynomialValue(int m, PC a)
    {
        var sum = PC.Zero;
        var power = PC.One;
        BigInteger binomial = BigInteger.One;
        for (int k = m; k >= 0; k--)
        {
            sum += new Rational(binomial) * Bernoulli(k) * power;
            power *= a;
            binomial = binomial * k / (m - k + 1);
        }

        return sum;
    }

    // null if the correction terms stop shrinking before they are small enough (N too small)
    private static PC? EulerMaclaurin(PC s, PC a, int n, int digits)
    {
        double sigma = s.Re.ToDouble(), tau = s.Im.ToDouble();
        double pole = -Math.Min(0, (s - PC.One).Log10Magnitude);
        var w = a + n;
        double lw = w.Log10Magnitude;
        int work = digits + 10 + (int)Math.Ceiling(Math.Log10(n + 1));

        // x^{-s}, with enough relative digits for an absolute error below 10^-work
        PC Power(PC x, PC exponent)
        {
            var c = x.ToComplex();
            double magnitude = exponent.Re.ToDouble() * x.Log10Magnitude - exponent.Im.ToDouble() * c.Phase * Math.Log10(Math.E);
            return PM.Pow(x, exponent, work + Math.Max(0, (int)Math.Ceiling(magnitude)) + 2);
        }

        var sum = PC.Zero;
        for (int k = 0; k < n; k++)
        {
            sum += Power(a + k, -s);
        }

        // size of w^{1-s} and of the pole factor, which amplify the relative error of w^{-s}
        double size = (1 - sigma) * lw + Math.Abs(tau) * Math.Abs(w.ToComplex().Phase) * Math.Log10(Math.E) + pole;
        int precision = work + Math.Max(0, (int)Math.Ceiling(size)) + 5;
        var power = PM.Pow(w, -s, precision);
        sum += power * w / (s - PC.One) + power / 2;

        var stop = -(digits + 6.0);
        var inverse = (PC.One / w).RoundRelative(precision);
        var inverseSquared = (inverse * inverse).RoundRelative(precision);
        var term = (power * s * inverse).RoundRelative(precision);      // s (s+1)...(s+2j-2) w^{-s-2j+1}
        BigInteger factorial = 2;                                      // (2j)!
        double previous = double.PositiveInfinity;
        for (int j = 1; j < 4 * work + 20; j++)
        {
            var next = term * (Bernoulli(2 * j) / new Rational(factorial));
            double l = next.Log10Magnitude;
            // the remainder is at most |next| |s+2j-1| / (Re s+2j-1) once Re s+2j-1 > 0
            double denominator = sigma + 2 * j - 1;
            if (denominator > 0 && (next.IsZero || l + Math.Log10(Math.Max(1, (s + (2 * j - 1)).Magnitude / denominator)) < stop))
            {
                return sum;
            }

            if (denominator > 0 && l > previous)
            {
                return null;
            }

            sum += next;
            sum = sum.Round(precision);
            previous = l;
            term = (term * (s + (2 * j - 1)) * (s + 2 * j) * inverseSquared).RoundRelative(precision);
            factorial *= (2 * j + 1) * (2 * j + 2);
        }

        return null;
    }

    #endregion
}
