using System.Collections.Concurrent;

namespace AxiomSharp.Statistics;

/// <summary>
/// Moments of the order statistics $X_{(1)} \le \dots \le X_{(n)}$ of $n$ independent standard normal variables, by numerical
/// integration in double precision (accurate to about $10^{-11}$).
/// </summary>
internal static class NormalOrderStatistics
{
    private const double Limit = 9.0;           // integrands carry a factor phi(x) < 1e-17 beyond |x| = 9
    private const double PanelWidth = 0.25;

    private static readonly ConcurrentDictionary<int, (double[] Mean, double[,] Covariance)> Cache = new();

    // 8-point Gauss–Legendre nodes and weights on [-1, 1]
    private static readonly double[] GlNodes =
    [
        -0.9602898564975363, -0.7966664774136267, -0.5255324099163290, -0.1834346424956498,
        0.1834346424956498, 0.5255324099163290, 0.7966664774136267, 0.9602898564975363,
    ];
    private static readonly double[] GlWeights =
    [
        0.1012285362903763, 0.2223810344533745, 0.3137066458778873, 0.3626837833783620,
        0.3626837833783620, 0.3137066458778873, 0.2223810344533745, 0.1012285362903763,
    ];

    /// <summary>Expected values $m_i = E X_{(i)}$ and covariance matrix $V_{ij} = \operatorname{Cov}(X_{(i)}, X_{(j)})$.</summary>
    public static (double[] Mean, double[,] Covariance) Moments(int n) => Cache.GetOrAdd(n, Compute);

    private static (double[] Mean, double[,] Covariance) Compute(int n)
    {
        var (xs, ws) = Grid(-Limit, Limit);
        var (ss, sw) = Grid(0, 2 * Limit);
        // log of n!/((i-1)!(n-i)!) and of n!/((i-1)!(j-i-1)!(n-j)!)
        var logFactorial = new double[n + 1];
        for (int k = 1; k <= n; k++)
        {
            logFactorial[k] = logFactorial[k - 1] + Math.Log(k);
        }

        var mean = new double[n];
        var second = new double[n, n];
        var pF = new double[n + 1];
        var pQ = new double[n + 1];
        var pD = new double[n + 1];

        // single integrals: E X_(i) and E X_(i)^2
        for (int k = 0; k < xs.Length; k++)
        {
            double x = xs[k], phi = Density(x), f = Cdf(x), q = Cdf(-x);
            Powers(pF, f, n);
            Powers(pQ, q, n);
            for (int i = 1; i <= n; i++)
            {
                double c = Math.Exp(logFactorial[n] - logFactorial[i - 1] - logFactorial[n - i]);
                double g = ws[k] * phi * c * pF[i - 1] * pQ[n - i];
                mean[i - 1] += g * x;
                second[i - 1, i - 1] += g * x * x;
            }
        }

        // double integrals E X_(i) X_(j), i < j, with y = x + s
        var coefficient = new double[n + 1, n + 1];
        for (int i = 1; i <= n; i++)
        {
            for (int j = i + 1; j <= n; j++)
            {
                coefficient[i, j] = Math.Exp(logFactorial[n] - logFactorial[i - 1] - logFactorial[j - i - 1] - logFactorial[n - j]);
            }
        }

        for (int k = 0; k < xs.Length; k++)
        {
            double x = xs[k], phiX = Density(x), fx = Cdf(x), qx = Cdf(-x);
            if (phiX * ws[k] < 1e-300)
            {
                continue;
            }

            Powers(pF, fx, n);
            for (int l = 0; l < ss.Length; l++)
            {
                double y = x + ss[l];
                if (y > Limit)
                {
                    break;
                }

                double phiY = Density(y), qy = Cdf(-y);
                // Phi(y) - Phi(x) without cancellation: Q(x) - Q(y) for x >= 0, Phi(y) - Phi(x) otherwise
                double d = x >= 0 ? qx - qy : Cdf(y) - fx;
                double w = ws[k] * sw[l] * x * y * phiX * phiY;
                if (w == 0)
                {
                    continue;
                }

                Powers(pQ, qy, n);
                Powers(pD, d, n);
                for (int i = 1; i <= n; i++)
                {
                    double wi = w * pF[i - 1];
                    if (wi == 0)
                    {
                        continue;
                    }

                    for (int j = i + 1; j <= n; j++)
                    {
                        second[i - 1, j - 1] += wi * coefficient[i, j] * pD[j - i - 1] * pQ[n - j];
                    }
                }
            }
        }

        var covariance = new double[n, n];
        for (int i = 0; i < n; i++)
        {
            for (int j = i; j < n; j++)
            {
                double v = second[i, j] - mean[i] * mean[j];
                covariance[i, j] = v;
                covariance[j, i] = v;
            }
        }

        return (mean, covariance);
    }

    private static void Powers(double[] p, double v, int n)
    {
        p[0] = 1;
        for (int k = 1; k <= n; k++)
        {
            p[k] = p[k - 1] * v;
        }
    }

    private static (double[] Nodes, double[] Weights) Grid(double from, double to)
    {
        int panels = (int)Math.Round((to - from) / PanelWidth);
        var nodes = new double[panels * 8];
        var weights = new double[panels * 8];
        double half = (to - from) / panels / 2;
        for (int p = 0; p < panels; p++)
        {
            double centre = from + (2 * p + 1) * half;
            for (int k = 0; k < 8; k++)
            {
                nodes[8 * p + k] = centre + half * GlNodes[k];
                weights[8 * p + k] = half * GlWeights[k];
            }
        }
        return (nodes, weights);
    }

    private static double Density(double x) => Math.Exp(-0.5 * x * x) / Math.Sqrt(2 * Math.PI);

    /// <summary>$\Phi(x)$ in double precision with full relative accuracy in the lower tail.</summary>
    internal static double Cdf(double x) => x < 0 ? 0.5 * Erfc(-x / Math.Sqrt(2)) : 1 - 0.5 * Erfc(x / Math.Sqrt(2));

    /// <summary>
    /// $\operatorname{erfc}(t)$ for $t \ge 0$: Maclaurin series of $\operatorname{erf}$ for $t \lt 2$, otherwise the continued fraction
    /// $\operatorname{erfc}(t) = \frac{e^{-t^2}}{\sqrt\pi}\,\cfrac{1}{t + \cfrac{1/2}{t + \cfrac{1}{t + \cfrac{3/2}{t + \dots}}}}$.
    /// </summary>
    internal static double Erfc(double t)
    {
        if (t < 2)
        {
            double term = t, sum = t, t2 = t * t;
            for (int k = 1; k < 200; k++)
            {
                term *= -t2 / k;
                double add = term / (2 * k + 1);
                sum += add;
                if (Math.Abs(add) < 1e-17 * Math.Abs(sum))
                {
                    break;
                }
            }
            return 1 - 2 / Math.Sqrt(Math.PI) * sum;
        }
        // modified Lentz evaluation of the continued fraction
        const double tiny = 1e-300;
        double fv = t, c = t, dv = 0;
        for (int k = 1; k < 500; k++)
        {
            double a = k / 2.0;
            dv = t + a * dv;
            if (Math.Abs(dv) < tiny)
            {
                dv = tiny;
            }

            c = t + a / c;
            if (Math.Abs(c) < tiny)
            {
                c = tiny;
            }

            dv = 1 / dv;
            double delta = c * dv;
            fv *= delta;
            if (Math.Abs(delta - 1) < 1e-16)
            {
                break;
            }
        }
        return Math.Exp(-t * t) / Math.Sqrt(Math.PI) / fv;
    }
}
