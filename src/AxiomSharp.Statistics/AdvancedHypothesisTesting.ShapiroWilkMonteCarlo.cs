using System.Numerics;
using AxiomSharp.Core.Extensions;

namespace AxiomSharp.Statistics;

public static partial class AdvancedHypothesisTesting
{
    /// <summary>
    /// A p-value estimated by simulating the null distribution.
    /// </summary>
    /// <param name="PValue">The estimate $\hat p = \#\{W^\ast \le W\}/N$.</param>
    /// <param name="StandardError">Its standard error $\sqrt{\hat p(1-\hat p)/N}$ (at least $1/N$).</param>
    /// <param name="Critical">The empirical $\alpha$-quantile of the simulated statistics.</param>
    /// <param name="Samples">The number $N$ of simulated samples.</param>
    public sealed record MonteCarloPValue(Rational PValue, Rational StandardError, Rational Critical, int Samples)
    {
        /// <summary>Always true: a simulation estimates the p-value; <see cref="StandardError"/> says how well.</summary>
        public bool IsApproximate => true;
    }

    /// <summary>
    /// The null distribution of the Shapiro-Wilk statistic by simulation: the p-value $P(W^\ast \le W)$ for samples of
    /// size <paramref name="n"/> from a normal distribution, with its standard error.
    /// </summary>
    /// <remarks>
    /// <para>
    /// $W$ does not change under $x \mapsto \alpha + \beta x$ ($\beta \ne 0$), so its null distribution is that of $W^\ast$ for
    /// $n$ independent standard normal variables, whatever the mean and variance of the population. The method draws
    /// $N$ such samples (Box–Muller transform of a xoshiro256** generator with a fixed seed, so the result is reproducible),
    /// computes $W^\ast$ with the same weights as the test and returns $\hat p = \#\{W^\ast \le W\}/N$. The count is binomial,
    /// so $\hat p$ is unbiased with standard error $\sqrt{p(1-p)/N}$; $10^6$ samples give about $2 \cdot 10^{-4}$ at
    /// $p = 0.05$, which is better than the normalising transformation for $n \le 11$.
    /// </para>
    /// <para>
    /// The simulation is inherently floating-point (<c>double</c>); the cost is $N\,n\log n$.
    /// </para>
    /// </remarks>
    /// <param name="w">The observed statistic.</param>
    /// <param name="n">Sample size, $3 \le n \le 5000$.</param>
    /// <param name="samples">Number $N$ of simulated samples ($\ge 1000$).</param>
    /// <param name="alpha">Level for the empirical critical value (default 0.05).</param>
    /// <param name="exactCoefficients">Simulate with the original weights (<see cref="ShapiroWilkExactCoefficients"/>, $n \le 50$).</param>
    /// <param name="seed">Seed of the generator.</param>
    public static MonteCarloPValue ShapiroWilkMonteCarloPValue(
        Rational w, int n, int samples = 1_000_000, Rational alpha = default, bool exactCoefficients = false, ulong seed = 1)
    {
        if (n < 3 || n > 5000)
        {
            throw new ArgumentOutOfRangeException(nameof(n), "The Shapiro-Wilk test requires 3 to 5000 observations");
        }

        if (samples < 1000)
        {
            throw new ArgumentOutOfRangeException(nameof(samples), "At least 1000 samples are needed");
        }

        if (exactCoefficients && n > ShapiroWilkExactMaxN)
        {
            throw new ArgumentException($"Exact coefficients are available for n <= {ShapiroWilkExactMaxN}", nameof(exactCoefficients));
        }

        alpha = DefaultAlpha(alpha);

        double[] a = new double[n];
        if (n == 3) { a[0] = -Math.Sqrt(0.5); a[2] = Math.Sqrt(0.5); }
        else
        {
            var r = exactCoefficients ? ShapiroWilkExactCoefficients(n) : ShapiroWilkCoefficients(n);
            for (int i = 0; i < n; i++)
            {
                a[i] = r[i].ToDouble();
            }
        }

        var rng = new Xoshiro256(seed);
        var x = new double[n];
        var ws = new double[samples];
        double wObs = w.ToDouble();
        int below = 0;
        for (int s = 0; s < samples; s++)
        {
            for (int i = 0; i < n; i += 2)
            {
                var (z1, z2) = rng.NextNormalPair();
                x[i] = z1;
                if (i + 1 < n)
                {
                    x[i + 1] = z2;
                }
            }
            Array.Sort(x);
            double mean = 0;
            for (int i = 0; i < n; i++)
            {
                mean += x[i];
            }

            mean /= n;
            double ss = 0, b = 0;
            for (int i = 0; i < n; i++)
            {
                double d = x[i] - mean;
                ss += d * d;
                b += a[i] * x[i];
            }
            double ws_ = b * b / ss;
            ws[s] = ws_;
            if (ws_ <= wObs)
            {
                below++;
            }
        }
        Array.Sort(ws);
        int k = (int)BigInteger.Clamp(Rational.Floor(alpha * samples).Numerator, 0, samples - 1);

        double p = (double)below / samples;
        double se = Math.Max(Math.Sqrt(p * (1 - p) / samples), 1.0 / samples);
        var result = new MonteCarloPValue(new Rational(below, samples), Rational.FromDouble(se),
            Rational.FromDouble(ws[k]), samples);
        Steps.AddFormula("Monte-Carlo null distribution of W",
            $@"\hat p = \frac{{\#\{{W^\ast \le {StatSteps.Decimal(w, 6)}\}}}}{{{samples}}} = {StatSteps.Decimal(result.PValue, 6)} \pm {StatSteps.Decimal(result.StandardError, 6)},\quad W_\alpha \approx {StatSteps.Decimal(result.Critical, 4)}",
            "Monte-Carlo p-value", approximate: true);
        return result;
    }

    /// <summary>xoshiro256** with splitmix64 seeding: fast, reproducible on every runtime.</summary>
    private struct Xoshiro256
    {
        private ulong _s0, _s1, _s2, _s3;

        public Xoshiro256(ulong seed)
        {
            _s0 = SplitMix(ref seed); _s1 = SplitMix(ref seed); _s2 = SplitMix(ref seed); _s3 = SplitMix(ref seed);
        }

        private static ulong SplitMix(ref ulong x)
        {
            ulong z = x += 0x9E3779B97F4A7C15UL;
            z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
            z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
            return z ^ (z >> 31);
        }

        private ulong Next()
        {
            ulong result = ulong.RotateLeft(_s1 * 5, 7) * 9;
            ulong t = _s1 << 17;
            _s2 ^= _s0; _s3 ^= _s1; _s1 ^= _s2; _s0 ^= _s3;
            _s2 ^= t;
            _s3 = ulong.RotateLeft(_s3, 45);
            return result;
        }

        /// <summary>Uniform on (0, 1]: 53 random bits.</summary>
        private double NextUnit() => ((Next() >> 11) + 1) * (1.0 / (1UL << 53));

        public (double, double) NextNormalPair()
        {
            double r = Math.Sqrt(-2 * Math.Log(NextUnit()));
            double t = 2 * Math.PI * NextUnit();
            return (r * Math.Cos(t), r * Math.Sin(t));
        }
    }
}
