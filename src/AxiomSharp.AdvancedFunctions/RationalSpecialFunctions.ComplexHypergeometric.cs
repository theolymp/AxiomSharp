#nullable enable

using System.Numerics;
using CQ = AxiomSharp.Core.NumberSystems.ComplexOf<AxiomSharp.Core.NumberSystems.Rational>;
using PC = AxiomSharp.AdvancedFunctions.PreciseComplex;
using PM = AxiomSharp.AdvancedFunctions.PreciseComplexMath;

namespace AxiomSharp.AdvancedFunctions;

public static partial class RationalSpecialFunctions
{
    #region Hypergeometric functions of complex parameters and argument

    private const int MaxPolynomialDegree = 10_000;

    /// <summary>
    /// Kummer's confluent hypergeometric function $M(a, b, z) = {}_1F_1(a; b; z)$ for complex (rational) parameters and argument.
    /// Real and imaginary part have an absolute error below $10^{-d}$, $d$ = <paramref name="digits"/>.
    /// Example: <c>ConfluentHypergeometric1F1(ComplexOf&lt;Rational&gt;.I, 2, 3, 40)</c>.
    /// </summary>
    /// <remarks>Limits: $|a|, |b|, |z| \le 1000$, $d \le 1000$.</remarks>
    /// <exception cref="ArgumentException">$b$ is zero or a negative integer (and the series does not end before).</exception>
    /// <exception cref="NotSupportedException">A limit is exceeded, or the accuracy cannot be reached.</exception>
    public static CQ ConfluentHypergeometric1F1(CQ a, CQ b, CQ z, int digits = RationalMath.DefaultDigits)
    {
        PC pa = Parts(a), pb = Parts(b), pz = Parts(z);
        CheckSize(pa, 1000, "a");
        CheckSize(pb, 1000, "b");
        CheckSize(pz, 1000, "z");
        if (IsNonPositiveInteger(pb) && !(IsNonPositiveInteger(pa) && pa.Re > pb.Re))
        {
            throw new ArgumentException("1F1(a;b;z) has a pole at b = 0, -1, -2, ...", nameof(b));
        }

        return Certify(digits, w => Kummer(pa, pb, pz, w));
    }

    /// <summary>
    /// Tricomi's confluent hypergeometric function $U(a, b, z)$, the solution of Kummer's equation that behaves like
    /// $z^{-a}$ as $z \to \infty$, principal branch: cut along the negative real axis, on the cut the limit from
    /// $\operatorname{Im} z \gt 0$. Accuracy and limits as for <see cref="ConfluentHypergeometric1F1(CQ, CQ, CQ, int)"/>.
    /// Integer $b$ (the logarithmic case) is included. Example: <c>TricomiU(1, 1, 2, 40)</c>, which is $e^2 E_1(2)$.
    /// </summary>
    /// <exception cref="ArgumentException">$z = 0$, $a \ne 0$ and $\operatorname{Re} b \ge 1$.</exception>
    public static CQ TricomiU(CQ a, CQ b, CQ z, int digits = RationalMath.DefaultDigits)
    {
        PC pa = Parts(a), pb = Parts(b), pz = Parts(z);
        CheckSize(pa, 1000, "a");
        CheckSize(pb, 1000, "b");
        CheckSize(pz, 1000, "z");
        if (pz.IsZero && !pa.IsZero && pb.Re >= Rational.One)
        {
            throw new ArgumentException("U(a, b, z) is not finite at z = 0 for Re b >= 1.", nameof(z));
        }

        return Certify(digits, w => Tricomi(pa, pb, pz, w));
    }

    /// <summary>
    /// Gauss's hypergeometric function ${}_2F_1(a, b; c; z)$ for complex (rational) parameters and argument in the whole plane.
    /// Principal branch with the cut $z \gt 1$; <b>on the cut the value is the limit from</b> $\operatorname{Im} z \lt 0$ (as the
    /// double precision function does). Real and imaginary part have an absolute error below $10^{-d}$,
    /// $d$ = <paramref name="digits"/>. Example: <c>GaussHypergeometric2F1(1, 1, 2, 3, 40)</c> is $-\ln(-2)/3$.
    /// </summary>
    /// <remarks>Limits: $|a|, |b|, |c| \le 200$, $|z| \le 10^{100}$, polynomials up to degree 10000, $d \le 1000$.</remarks>
    /// <exception cref="ArgumentException">$c$ is zero or a negative integer (and the series does not end before), or the value
    /// at $z = 1$ does not exist.</exception>
    /// <exception cref="NotSupportedException">A limit is exceeded, or the accuracy cannot be reached.</exception>
    public static CQ GaussHypergeometric2F1(CQ a, CQ b, CQ c, CQ z, int digits = RationalMath.DefaultDigits)
    {
        PC pa = Parts(a), pb = Parts(b), pc = Parts(c), pz = Parts(z);
        CheckSize(pa, 200, "a");
        CheckSize(pb, 200, "b");
        CheckSize(pc, 200, "c");
        if (pz.NormSquared > new Rational(BigInteger.Pow(10, 200)))
        {
            throw new NotSupportedException("|z| must not exceed 1e100.");
        }

        // the polynomial case with the smaller degree comes first
        if (IsNonPositiveInteger(pb) && (!IsNonPositiveInteger(pa) || pb.Re > pa.Re))
        {
            (pa, pb) = (pb, pa);
        }

        if (IsNonPositiveInteger(pc) && !(IsNonPositiveInteger(pa) && pa.Re > pc.Re))
        {
            throw new ArgumentException("2F1(a,b;c;z) has a pole at c = 0, -1, -2, ...", nameof(c));
        }

        if (!IsNonPositiveInteger(pa) && pz == PC.One && !(pc - pa - pb).Re.IsPositive)
        {
            throw new ArgumentException("2F1 does not converge at z = 1 unless Re(c - a - b) > 0.", nameof(z));
        }

        return Certify(digits, w => Gauss(pa, pb, pc, pz, w));
    }

    // -log10 of the distance of s from the nearest integer (0 for integers): the digits a connection formula loses there
    private static int NearIntegerDigits(PC s)
    {
        var distance = new PC(s.Re - Rational.Floor(s.Re + new Rational(1, 2)), s.Im);
        if (distance.IsZero)
        {
            return 0;
        }

        double log = distance.Log10Magnitude;
        if (log < -MaxWorkingDigits)
        {
            throw new NotSupportedException("A parameter (difference) is too close to an integer without being one.");
        }

        return log < 0 ? (int)Math.Ceiling(-log) : 0;
    }

    // Sum of u_0 = 1, u_{k+1} = u_k * next(k); stops after term k as soon as tailIsSmall(k) holds and the term is below 10^-w of the largest.
    private static PC SumSeries(int w, Func<int, PC> next, Func<int, bool> tailIsSmall)
    {
        PC sum = PC.One, term = PC.One;
        double peak = 0;
        for (int k = 0; k < 200_000; k++)
        {
            term = (term * next(k)).RoundRelative(w + 5);
            if (term.IsZero)
            {
                return sum;
            }

            double size = term.Log10Magnitude;
            peak = Math.Max(peak, size);
            sum = (sum + term).Round(Math.Max(1, w + 8 - (int)peak));
            if (size < peak - w - 2 && tailIsSmall(k + 1))
            {
                return sum;
            }
        }

        throw new NotSupportedException("The series needs too many terms for these arguments.");
    }

    // an integer upper bound of |z|
    private static BigInteger Bound(PC z) =>
        Rational.Ceiling(Rational.Abs(z.Re) + Rational.Abs(z.Im)).Numerator;

    private static PC Kummer(PC a, PC b, PC z, int w)
    {
        if (z.IsZero || a.IsZero)
        {
            return PC.One;
        }

        if (IsNonPositiveInteger(a) && -a.Re <= MaxPolynomialDegree)
        {
            int degree = (int)(-a.Re).Numerator;
            return SumSeries(w, k => k < degree ? (a + k) * z / ((b + k) * (k + 1)) : PC.Zero, _ => false);
        }

        if (z.Re.IsNegative)
        {
            // Kummer's transformation avoids the cancellation of the alternating series
            return (PM.Exp(z, w + 5) * Kummer(b - a, b, -z, w)).RoundRelative(w + 5);
        }

        BigInteger am = BigInteger.Max(Bound(a), 1), bm = Bound(b), zm = Bound(z);
        return SumSeries(w, k => (a + k) * z / ((b + k) * (k + 1)),
            // from here on the ratio of two terms stays at most 1/2
            k => k > bm && 2 * (k + am) * zm <= (k - bm) * (k + 1));
    }

    private static PC Tricomi(PC a, PC b, PC z, int w)
    {
        if (a.IsZero)
        {
            return PC.One;
        }

        if (z.IsZero)
        {
            // Gamma(1 - b)/Gamma(a - b + 1)
            return PM.ReciprocalGamma(a - b + 1, w + 5) / PM.ReciprocalGamma(PC.One - b, w + 5);
        }

        int extra = NearIntegerDigits(b);
        if (b.IsInteger)
        {
            extra = w + 5;
            b += Rational.One / new Rational(BigInteger.Pow(10, extra));
        }

        int p = w + extra + 8;
        var first = (PM.ReciprocalGamma(a - b + 1, p) * PM.ReciprocalGamma(b, p)).RoundRelative(p);
        var second = (PM.ReciprocalGamma(a, p) * PM.ReciprocalGamma(PC.One * 2 - b, p)).RoundRelative(p);
        var sum = first.IsZero ? PC.Zero : first * Kummer(a, b, z, p);
        if (!second.IsZero)
        {
            sum -= second * PM.Pow(z, PC.One - b, p) * Kummer(a - b + 1, PC.One * 2 - b, z, p);
        }

        return (sum * PM.Pi(p) / PM.SinCosPi(b, p).Sin).RoundRelative(w + 5);
    }

    private static PC HypergeometricSeries(PC a, PC b, PC c, PC z, int w)
    {
        if (z.IsZero || a.IsZero || b.IsZero)
        {
            return PC.One;
        }

        BigInteger am = BigInteger.Max(Bound(a), 1), bm = BigInteger.Max(Bound(b), 1), cm = Bound(c);
        var norm = z.NormSquared;
        var limit = new Rational(81, 100);
        return SumSeries(w, k => (a + k) * (b + k) * z / ((c + k) * (k + 1)), k =>
        {
            if (k <= cm)
            {
                return false;
            }

            // from here on the ratio of two terms stays at most 0.9
            BigInteger numerator = (k + am) * (k + bm), denominator = (k - cm) * (k + 1);
            return norm * new Rational(numerator * numerator) <= limit * new Rational(denominator * denominator);
        });
    }

    private static PC Gauss(PC a, PC b, PC c, PC z, int w)
    {
        if (z.IsZero)
        {
            return PC.One;
        }

        if (IsNonPositiveInteger(a) || IsNonPositiveInteger(b))
        {
            var n = IsNonPositiveInteger(a) ? a : b;
            if (-n.Re > MaxPolynomialDegree)
            {
                throw new NotSupportedException($"The polynomial degree must not exceed {MaxPolynomialDegree}.");
            }

            int degree = (int)(-n.Re).Numerator;
            return SumSeries(w, k => k < degree ? (a + k) * (b + k) * z / ((c + k) * (k + 1)) : PC.Zero, _ => false);
        }

        var s = c - a - b;
        if (z == PC.One)
        {
            // Gauss's theorem
            var numerator = PM.ReciprocalGamma(c - a, w + 5) * PM.ReciprocalGamma(c - b, w + 5);
            return numerator.IsZero ? PC.Zero : (numerator / (PM.ReciprocalGamma(c, w + 5) * PM.ReciprocalGamma(s, w + 5))).RoundRelative(w + 5);
        }

        if (IsNonPositiveInteger(c - a) || IsNonPositiveInteger(c - b))
        {
            // Euler's transformation leads to a polynomial
            return (PM.Pow(PC.One - z, s, w + 5) * Gauss(c - a, c - b, c, z, w + 5)).RoundRelative(w + 5);
        }

        var one = PC.One;
        var choices = new[] { z, z / (z - one), one - z, one / z, one / (one - z), one - one / z };
        int map = 0;
        for (int i = 1; i < choices.Length; i++)
        {
            if (choices[i].NormSquared < choices[map].NormSquared)
            {
                map = i;
            }
        }

        var x = choices[map];
        if (x.NormSquared > new Rational(64, 100))
        {
            // the neighbourhood of exp(+-i pi/3), where none of the six arguments is small
            return ContinueFromHalf(a, b, c, z, w);
        }

        switch (map)
        {
            case 0:
                return HypergeometricSeries(a, b, c, x, w);
            case 1:
                return (PM.Pow(one - z, -a, w + 8) * HypergeometricSeries(a, c - b, c, x, w + 5)).RoundRelative(w + 5);
        }

        bool aroundOne = map is 2 or 5;
        var difference = aroundOne ? s : b - a;
        int extra = NearIntegerDigits(difference);
        if (difference.IsInteger)
        {
            // degenerate (logarithmic) case: the limit, approximated by moving b
            extra = w + 5;
            b += Rational.One / new Rational(BigInteger.Pow(10, extra));
            s = c - a - b;
            difference = aroundOne ? s : b - a;
        }

        int p = w + extra + 8;
        PC first, second;
        if (aroundOne)
        {
            first = (PM.ReciprocalGamma(c - a, p) * PM.ReciprocalGamma(c - b, p) * PM.ReciprocalGamma(one - s, p)).RoundRelative(p);
            second = (PM.ReciprocalGamma(a, p) * PM.ReciprocalGamma(b, p) * PM.ReciprocalGamma(one + s, p)).RoundRelative(p);
            if (map == 2)
            {
                first *= HypergeometricSeries(a, b, one - s, x, p);
                second *= PM.Pow(one - z, s, p) * HypergeometricSeries(c - a, c - b, one + s, x, p);
            }
            else
            {
                first *= PM.Pow(z, -a, p) * HypergeometricSeries(a, a - c + one, one - s, x, p);
                second *= PM.Pow(one - z, s, p) * PM.Pow(z, a - c, p) * HypergeometricSeries(c - a, one - a, one + s, x, p);
            }
        }
        else
        {
            var d = difference;
            first = (PM.ReciprocalGamma(b, p) * PM.ReciprocalGamma(c - a, p) * PM.ReciprocalGamma(one - d, p)).RoundRelative(p);
            second = (PM.ReciprocalGamma(a, p) * PM.ReciprocalGamma(c - b, p) * PM.ReciprocalGamma(one + d, p)).RoundRelative(p);
            var y = map == 3 ? -z : one - z;
            first *= PM.Pow(y, -a, p) * HypergeometricSeries(a, map == 3 ? a - c + one : c - b, one - d, x, p);
            second *= PM.Pow(y, -b, p) * HypergeometricSeries(b, map == 3 ? b - c + one : c - a, one + d, x, p);
        }

        var factor = PM.Pi(p) / (PM.SinCosPi(difference, p).Sin * PM.ReciprocalGamma(c, p));
        return ((first - second).RoundRelative(p) * factor.RoundRelative(p)).RoundRelative(w + 5);
    }

    // Taylor continuation of z(1-z)y'' + (c - (a+b+1)z)y' - ab y = 0 along the straight segment from 1/2 to z.
    private static PC ContinueFromHalf(PC a, PC b, PC c, PC z, int w)
    {
        int p = w + 10;
        PC t = new PC(new Rational(1, 2), Rational.Zero);
        var y = HypergeometricSeries(a, b, c, t, p);
        var dy = (a * b / c * HypergeometricSeries(a + 1, b + 1, c + 1, t, p)).RoundRelative(p);
        var minimum = 2 * (Bound(a) + Bound(b) + Bound(c)) + 10;
        for (int step = 0; step < 64; step++)
        {
            var rest = z - t;
            if (rest.IsZero)
            {
                return y;
            }

            // a step of at most half the distance to the nearer singularity 0 or 1
            Rational zero = t.NormSquared, one = (PC.One - t).NormSquared;
            var near = zero < one ? zero : one;
            var h = rest;
            while (4 * h.NormSquared > near)
            {
                h = new PC(h.Re / 2, h.Im / 2);
            }

            var p0 = t * (PC.One - t);
            var p1 = PC.One - t * 2;
            var q0 = c - (a + b + 1) * t;
            PC v0 = y, v1 = (dy * h).RoundRelative(p);
            PC value = v0 + v1, slope = v1;
            double peak = Math.Max(v0.Log10Magnitude, v1.Log10Magnitude);
            int small = 0;
            for (int n = 0; small < 4; n++)
            {
                if (n > 100_000)
                {
                    throw new NotSupportedException("The analytic continuation needs too many terms for these arguments.");
                }

                var v2 = (((a + n) * (b + n) * v0 * h * h - (p1 * n + q0) * (n + 1) * v1 * h) / (p0 * ((n + 1) * (n + 2)))).RoundRelative(p);
                var weighted = v2 * (n + 2);
                double size = v2.IsZero ? double.NegativeInfinity : weighted.Log10Magnitude;
                peak = Math.Max(peak, size);
                int places = Math.Max(1, p + 3 - (int)peak);
                value = (value + v2).Round(places);
                slope = (slope + weighted).Round(places);
                small = n > minimum && size < peak - p ? small + 1 : 0;
                (v0, v1) = (v1, v2);
            }

            t += h;
            y = value;
            dy = (slope / h).RoundRelative(p);
        }

        throw new NotSupportedException("The analytic continuation does not reach this argument.");
    }

    #endregion
}
