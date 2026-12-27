#nullable enable

using System.Numerics;
using CQ = AxiomSharp.Core.NumberSystems.ComplexOf<AxiomSharp.Core.NumberSystems.Rational>;
using PC = AxiomSharp.AdvancedFunctions.PreciseComplex;
using PM = AxiomSharp.AdvancedFunctions.PreciseComplexMath;

namespace AxiomSharp.AdvancedFunctions;

public static partial class RationalSpecialFunctions
{
    #region Polylogarithm

    /// <summary>
    /// The polylogarithm $\operatorname{Li}_n(z) = \sum_{k \ge 1} z^k/k^n$ of integer order, $-100 \le n \le 100$, continued to
    /// the whole plane. For $n \ge 1$ there is a cut $z \gt 1$; <b>on the cut the value is the limit from</b>
    /// $\operatorname{Im} z \lt 0$ (so that $\operatorname{Li}_1(z) = -\operatorname{Ln}(1-z)$). Absolute error below
    /// $10^{-d}$, $d$ = <paramref name="digits"/> $\le 1000$; $|z| \le 10^{100}$. Example: <c>Polylogarithm(2, -1, 40)</c>
    /// is $-\pi^2/12$.
    /// </summary>
    /// <exception cref="ArgumentException">$z = 1$ and $n \le 1$.</exception>
    /// <exception cref="NotSupportedException">A limit is exceeded, or the accuracy cannot be reached.</exception>
    public static CQ Polylogarithm(int n, CQ z, int digits = RationalMath.DefaultDigits)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(n, -100);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(n, 100);
        var p = Parts(z);
        if (p.NormSquared > new Rational(BigInteger.Pow(10, 200)))
        {
            throw new NotSupportedException("|z| must not exceed 1e100.");
        }

        if (p == PC.One && n <= 1)
        {
            throw new ArgumentException("Li_n has a pole or logarithmic singularity at z = 1 for n <= 1.", nameof(z));
        }

        return Certify(digits, w => Li(n, p, w));
    }

    private static PC Li(int n, PC z, int w)
    {
        if (z.IsZero)
        {
            return PC.Zero;
        }

        if (n <= 0)
        {
            return NegativeOrder(-n, z, w);
        }

        if (z == PC.One)
        {
            return Zeta(n, w + 3);
        }

        var norm = z.NormSquared;
        if (norm <= new Rational(1, 4))
        {
            var sum = SumSeries(w, k =>
            {
                var ratio = PC.One;
                var quotient = new Rational(k + 1, k + 2);
                var factor = Rational.One;
                for (int j = 0; j < n; j++)
                {
                    factor *= quotient;
                }

                return ratio * z * factor;
            }, _ => true);
            return (sum * z).RoundRelative(w + 5);
        }

        if (norm >= 4)
        {
            // Li_n(z) + (-1)^n Li_n(1/z) = -(2 pi i)^n/n! B_n(1/2 + Ln(-z)/(2 pi i))
            int p = w + 3 * n + 10;
            var twoPiI = new PC(Rational.Zero, 2 * PM.Pi(p));
            var x = (PC)new Rational(1, 2) + PM.Ln(-z, p) / twoPiI;
            x = x.RoundRelative(p);
            PC bernoulli = PC.Zero;
            BigInteger binomial = 1;
            for (int k = 0; k <= n; k++)
            {
                // Horner scheme for sum C(n,k) B_k x^(n-k), with B_1 = -1/2
                var b = k == 1 ? new Rational(-1, 2) : Bernoulli(k);
                bernoulli = (bernoulli * x + b * new Rational(binomial, BigInteger.One)).RoundRelative(p);
                binomial = binomial * (n - k) / (k + 1);
            }

            var factor = PC.One;
            for (int k = 1; k <= n; k++)
            {
                factor = (factor * twoPiI / k).RoundRelative(p);
            }

            var other = Li(n, (PC.One / z).RoundRelative(p), w + 5);
            var head = -(factor * bernoulli);
            return (n % 2 == 0 ? head - other : head + other).RoundRelative(w + 5);
        }

        return NearUnitCircle(n, z, w);
    }

    // Li_n(e^u) = sum_{k != n-1} zeta(n-k) u^k/k! + u^(n-1)/(n-1)! (H_{n-1} - Ln(-u)), |u| < 2 pi
    private static PC NearUnitCircle(int n, PC z, int w)
    {
        var u = PM.Ln(z, w + 10).RoundRelative(w + 10);
        PC sum = PC.Zero, power = PC.One; // u^k/k!
        int small = 0;
        for (int k = 0; small < 4; k++)
        {
            PC term;
            if (k == n - 1)
            {
                term = power * ((PC)Harmonic(n - 1) - PM.Ln(-u, w + 10));
            }
            else
            {
                term = power * ZetaAtInteger(n - k, w + 5);
            }

            sum = (sum + term).Round(w + 10);
            // zeta vanishes at the negative even integers: several small terms in a row are required
            small = k > n && (term.IsZero || term.Log10Magnitude < -(w + 3)) ? small + 1 : 0;
            if (k > 10 * w + n + 100)
            {
                throw new NotSupportedException("The expansion of the polylogarithm does not reach the accuracy.");
            }

            power = (power * u / (k + 1)).RoundRelative(w + 10);
        }

        return sum;
    }

    private static Rational ZetaAtInteger(int s, int digits)
    {
        if (s > 0)
        {
            return Zeta(s, digits);
        }

        if (s == 0)
        {
            return new Rational(-1, 2);
        }

        return -Bernoulli(1 - s) / (1 - s);
    }

    // Li_{-m}(z) = sum_{k=0}^{m} k! S(m+1, k+1) (z/(1-z))^(k+1), S: Stirling numbers of the second kind
    private static PC NegativeOrder(int m, PC z, int w)
    {
        var row = new BigInteger[m + 2];
        row[0] = 1;
        for (int i = 1; i <= m + 1; i++)
        {
            for (int k = i; k >= 1; k--)
            {
                row[k] = k * row[k] + row[k - 1];
            }

            row[0] = 0;
        }

        int p = w + 10;
        var x = (z / (PC.One - z)).RoundRelative(p + 2 * m);
        var factorials = new BigInteger[m + 1];
        factorials[0] = 1;
        for (int k = 1; k <= m; k++)
        {
            factorials[k] = factorials[k - 1] * k;
        }

        PC result = PC.Zero;
        for (int k = m; k >= 0; k--)
        {
            result = ((result + new Rational(factorials[k] * row[k + 1], BigInteger.One)) * x).RoundRelative(p);
        }

        return result;
    }

    #endregion
}
