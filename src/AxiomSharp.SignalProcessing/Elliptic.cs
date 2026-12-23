using System.Numerics;

namespace AxiomSharp.SignalProcessing;

/// <summary>
/// Elliptic (Cauer) low-pass, high-pass, band-pass and band-stop filters: equiripple in the passband and in the stopband, with the sharpest transition
/// of all IIR designs of the same order, by the bilinear transform $s = (1 - z^{-1})/(1 + z^{-1})$.
/// </summary>
/// <remarks>
/// The analog prototype has the squared magnitude $1/(1 + \varepsilon^2 R_N^2(\Omega))$ with $\varepsilon = \sqrt{10^{R_p/10} - 1}$ and
/// the elliptic rational function $R_N$ in $\Omega$, equiripple with $|R_N| \le 1$ on $[0, 1]$. Its selectivity is $k = \Omega_p/\Omega_s$
/// and its discrimination is $k_1 = \varepsilon/\sqrt{10^{A_s/10} - 1}$ (with $A_s$ the stopband attenuation in dB). The order is
/// $N = \lceil K'(k_1)K(k)/(K(k_1)K'(k)) \rceil$ and the selectivity is then adjusted to $K'(k)/K(k) = K'(k_1)/(N K(k_1))$,
/// which keeps the passband edge exact and moves the stopband edge inward. The poles are $j\,\mathrm{cd}((u_i - j v_0)K, k)$ with
/// $u_i = (2i - 1)/N$, $v_0 = F/(N K(k_1))$ and $F = \operatorname{sc}^{-1}(1/\varepsilon, k_1')$; the finite zeros are
/// $\pm j/(k\,\mathrm{cd}(u_i K, k))$ for $i \le \lfloor N/2 \rfloor$, and the zeros at infinity become $z = -1$ (low-pass) or $z = 1$ (high-pass).
/// Coefficients are computed in floating point and rounded to rationals, as in <see cref="ChebyshevI"/>.
/// </remarks>
public static class EllipticFilter
{
    /// <summary>The highest order supported.</summary>
    public const int MaxOrder = Butterworth.MaxOrder;

    /// <summary>
    /// The order needed for a passband ripple of <paramref name="rippleDb"/> dB, a stopband attenuation of <paramref name="stopbandDb"/> dB and
    /// the edges $f_p$ and $f_s$ in cycles per sample. A passband edge below the stopband edge gives the low-pass, the reverse gives the high-pass.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The ripple, attenuation or edges are out of range, or the order exceeds <see cref="MaxOrder"/>.</exception>
    public static int Order(double rippleDb, double stopbandDb, double passEdge, double stopEdge)
        => Plan(rippleDb, stopbandDb, passEdge, stopEdge).Order;

    /// <summary>
    /// The low-pass filter with passband ripple <paramref name="rippleDb"/> (dB) up to the passband edge <paramref name="passEdge"/>
    /// and stopband attenuation <paramref name="stopbandDb"/> (dB) from the stopband edge <paramref name="stopEdge"/>.
    /// Both edges are in cycles per sample with $0 &lt; f_p &lt; f_s &lt; 0.5$. The order is the smallest one meeting both specifications.
    /// The passband edge is met exactly; the stopband starts at or below the requested edge.
    /// </summary>
    /// <remarks>The gain is $1$ at DC for odd orders and $10^{-R_p/20}$ for even orders.</remarks>
    /// <exception cref="ArgumentOutOfRangeException">The ripple, attenuation, edges or resulting order are out of range.</exception>
    public static DigitalFilter LowPassAt(double rippleDb, double stopbandDb, double passEdge, double stopEdge)
    {
        if (!(passEdge < stopEdge))
        {
            throw new ArgumentOutOfRangeException(nameof(stopEdge), stopEdge, "The low-pass needs passEdge < stopEdge.");
        }

        return Realize(Plan(rippleDb, stopbandDb, passEdge, stopEdge), passEdge, highPass: false);
    }

    /// <summary>
    /// The high-pass filter with passband ripple <paramref name="rippleDb"/> (dB) down to the passband edge <paramref name="passEdge"/>
    /// and stopband attenuation <paramref name="stopbandDb"/> (dB) below the stopband edge <paramref name="stopEdge"/>.
    /// Both edges are in cycles per sample with $0 &lt; f_s &lt; f_p &lt; 0.5$.
    /// </summary>
    /// <remarks>The gain is $1$ at Nyquist for odd orders and $10^{-R_p/20}$ for even orders.</remarks>
    /// <exception cref="ArgumentOutOfRangeException">The ripple, attenuation, edges or resulting order are out of range.</exception>
    public static DigitalFilter HighPassAt(double rippleDb, double stopbandDb, double passEdge, double stopEdge)
    {
        if (!(stopEdge < passEdge))
        {
            throw new ArgumentOutOfRangeException(nameof(stopEdge), stopEdge, "The high-pass needs stopEdge < passEdge.");
        }

        return Realize(Plan(rippleDb, stopbandDb, passEdge, stopEdge), passEdge, highPass: true);
    }

    /// <summary>
    /// The band-pass with passband ripple <paramref name="rippleDb"/> (dB) between <paramref name="passLower"/> and <paramref name="passUpper"/>
    /// and stopband attenuation <paramref name="stopbandDb"/> (dB) below <paramref name="stopLower"/> and above <paramref name="stopUpper"/>.
    /// The edges are in cycles per sample with $0 &lt; f_{s1} &lt; f_{p1} &lt; f_{p2} &lt; f_{s2} &lt; 0.5$. The filter has order $2N$ with
    /// $N$ from <see cref="BandPassOrder"/>.
    /// </summary>
    /// <remarks>
    /// Both passband edges are met exactly. The transformation is geometrically symmetric in $\Omega = \tan(\pi f)$, so the stricter of
    /// the two stopband edges sets the order and the other one has some margin.
    /// </remarks>
    /// <exception cref="ArgumentOutOfRangeException">The ripple, attenuation, edges or resulting order are out of range.</exception>
    public static DigitalFilter BandPassAt(double rippleDb, double stopbandDb, double passLower, double passUpper, double stopLower, double stopUpper)
        => Band(PlanBand(rippleDb, stopbandDb, passLower, passUpper, stopLower, stopUpper, stop: false), passLower, passUpper, stop: false);

    /// <summary>
    /// The band-stop with passband ripple <paramref name="rippleDb"/> (dB) below <paramref name="passLower"/> and above <paramref name="passUpper"/>
    /// and stopband attenuation <paramref name="stopbandDb"/> (dB) between <paramref name="stopLower"/> and <paramref name="stopUpper"/>.
    /// The edges are in cycles per sample with $0 &lt; f_{p1} &lt; f_{s1} &lt; f_{s2} &lt; f_{p2} &lt; 0.5$. The filter has order $2N$ with
    /// $N$ from <see cref="BandStopOrder"/>.
    /// </summary>
    /// <remarks>Both passband edges are met exactly; the stricter of the two stopband edges sets the order.</remarks>
    /// <exception cref="ArgumentOutOfRangeException">The ripple, attenuation, edges or resulting order are out of range.</exception>
    public static DigitalFilter BandStopAt(double rippleDb, double stopbandDb, double passLower, double passUpper, double stopLower, double stopUpper)
        => Band(PlanBand(rippleDb, stopbandDb, passLower, passUpper, stopLower, stopUpper, stop: true), passLower, passUpper, stop: true);

    /// <summary>The prototype order $N$ of <see cref="BandPassAt"/> (the filter has order $2N$).</summary>
    /// <exception cref="ArgumentOutOfRangeException">The ripple, attenuation, edges or resulting order are out of range.</exception>
    public static int BandPassOrder(double rippleDb, double stopbandDb, double passLower, double passUpper, double stopLower, double stopUpper)
        => PlanBand(rippleDb, stopbandDb, passLower, passUpper, stopLower, stopUpper, stop: false).Order;

    /// <summary>The prototype order $N$ of <see cref="BandStopAt"/> (the filter has order $2N$).</summary>
    /// <exception cref="ArgumentOutOfRangeException">The ripple, attenuation, edges or resulting order are out of range.</exception>
    public static int BandStopOrder(double rippleDb, double stopbandDb, double passLower, double passUpper, double stopLower, double stopUpper)
        => PlanBand(rippleDb, stopbandDb, passLower, passUpper, stopLower, stopUpper, stop: true).Order;

    private static DigitalFilter Band(Prototype p, double lower, double upper, bool stop)
        => BandDesign.Design(p.Poles, p.Zeros, lower, upper, stop, p.Target);

    private static Prototype PlanBand(double rippleDb, double stopbandDb, double passLower, double passUpper, double stopLower, double stopUpper, bool stop)
    {
        CheckSpecification(rippleDb, stopbandDb);
        BandDesign.CheckEdges(passLower, passUpper);
        bool ordered = stop
            ? passLower < stopLower && stopLower < stopUpper && stopUpper < passUpper
            : stopLower > 0 && stopLower < passLower && passUpper < stopUpper && stopUpper < 0.5;
        if (!ordered)
        {
            throw new ArgumentOutOfRangeException(nameof(stopLower), stopLower,
                stop ? "The band-stop needs passLower < stopLower < stopUpper < passUpper." : "The band-pass needs 0 < stopLower < passLower and passUpper < stopUpper < 0.5.");
        }

        double w1 = Math.Tan(Math.PI * passLower), w2 = Math.Tan(Math.PI * passUpper);
        // prototype frequency of a stopband edge (above 1 by the ordering); the smaller one is the stricter
        double Mapped(double f)
        {
            double w = Math.Tan(Math.PI * f);
            double q = Math.Abs((w * w - w1 * w2) / ((w2 - w1) * w));
            return stop ? 1 / q : q;
        }
        return DesignPrototype(rippleDb, stopbandDb, 1 / Math.Min(Mapped(stopLower), Mapped(stopUpper)));
    }

    private static DigitalFilter Realize(Prototype p, double passEdge, bool highPass)
        => Chebyshev.Realize(p.Poles, p.Zeros, p.Order, Math.Tan(Math.PI * passEdge), highPass, p.Target);

    private sealed record Prototype(int Order, Complex[] Poles, Complex[] Zeros, double Target);

    private static Prototype Plan(double rippleDb, double stopbandDb, double passEdge, double stopEdge)
    {
        CheckSpecification(rippleDb, stopbandDb);
        if (!(passEdge > 0 && passEdge < 0.5 && stopEdge > 0 && stopEdge < 0.5 && passEdge != stopEdge))
        {
            throw new ArgumentOutOfRangeException(nameof(passEdge), passEdge, "The edges must lie in (0, 0.5) cycles per sample and differ.");
        }
        // selectivity of the pre-warped edges, always below 1
        double tp = Math.Tan(Math.PI * passEdge), ts = Math.Tan(Math.PI * stopEdge);
        double kSpec = passEdge < stopEdge ? tp / ts : ts / tp;
        return DesignPrototype(rippleDb, stopbandDb, kSpec);
    }

    private static void CheckSpecification(double rippleDb, double stopbandDb)
    {
        if (!(rippleDb > 0 && rippleDb <= 10))
        {
            throw new ArgumentOutOfRangeException(nameof(rippleDb), rippleDb, "The passband ripple must be in (0, 10] dB.");
        }

        if (!(stopbandDb > 0 && stopbandDb <= 100))
        {
            throw new ArgumentOutOfRangeException(nameof(stopbandDb), stopbandDb, "The stopband attenuation must be in (0, 100] dB.");
        }
    }

    // the unit-edge prototype (passband edge 1, stopband edge 1/k) with the order and the selectivity fitted to the specification
    private static Prototype DesignPrototype(double rippleDb, double stopbandDb, double kSpec)
    {
        double eps = Math.Sqrt(Math.Pow(10, rippleDb / 10) - 1);
        double a = Math.Pow(10, stopbandDb / 20);
        double k1 = eps / Math.Sqrt(a * a - 1);
        if (!(k1 < 1))
        {
            throw new ArgumentOutOfRangeException(nameof(stopbandDb), stopbandDb, "The stopband attenuation is too small for the passband ripple.");
        }

        double k1p = Math.Sqrt(1 - k1 * k1);
        double k1Ratio = CompleteK(k1p) / CompleteK(k1);
        int n = Math.Max(1, (int)Math.Ceiling(k1Ratio / Ratio(kSpec)));
        if (n > MaxOrder)
        {
            throw new ArgumentOutOfRangeException(nameof(stopbandDb), stopbandDb, $"The required order {n} exceeds {MaxOrder}.");
        }
        // Ratio(k) decreases in k: bisect for K'(k)/K(k) = K'(k1)/(n K(k1))
        double target = k1Ratio / n, lo = kSpec, hi = 1 - 1e-12;
        for (int it = 0; it < 200; it++)
        {
            double mid = (lo + hi) / 2;
            if (Ratio(mid) > target)
            {
                lo = mid;
            }
            else
            {
                hi = mid;
            }
        }
        double k = (lo + hi) / 2;
        double kk = CompleteK(k), q = Math.Exp(-Math.PI * CompleteK(Math.Sqrt(1 - k * k)) / kk);
        double f = IncompleteF(Math.Asin(1 / Math.Sqrt(1 + eps * eps)), k1p);
        double v0 = f / (n * CompleteK(k1));
        var im = Complex.ImaginaryOne;
        var poles = new List<Complex>();
        for (int i = 1; i <= n; i++)
        {
            var p = im * Cd((((2 * i - 1.0) / n) - im * v0) * kk, k, kk, q);
            if (p.Real < -1e-12)
            {
                poles.Add(p);
            }
        }
        if (poles.Count != n)
        {
            throw new InvalidOperationException("The elliptic pole selection did not yield the order.");
        }

        var zeros = new List<Complex>();
        for (int i = 1; i <= n / 2; i++)
        {
            var z = im / (k * Cd((2 * i - 1.0) / n * kk, k, kk, q));
            zeros.Add(z);
            zeros.Add(Complex.Conjugate(z));
        }
        double target0 = n % 2 == 1 ? 1 : 1 / Math.Sqrt(1 + eps * eps);
        return new Prototype(n, poles.ToArray(), zeros.ToArray(), target0);

        // K'(k)/K(k) for the modulus k
        static double Ratio(double kk) => CompleteK(Math.Sqrt(1 - kk * kk)) / CompleteK(kk);
    }

    /// <summary>The complete elliptic integral of the first kind $K(k)$ by the arithmetic-geometric mean.</summary>
    internal static double CompleteK(double k)
    {
        double a = 1, b = Math.Sqrt(1 - k * k);
        for (int i = 0; i < 100 && Math.Abs(a - b) > 1e-16 * a; i++)
        {
            (a, b) = ((a + b) / 2, Math.Sqrt(a * b));
        }
        return Math.PI / (2 * (a + b) / 2);
    }

    // incomplete elliptic integral of the first kind F(phi, k) by Simpson's rule (phi < pi/2)
    private static double IncompleteF(double phi, double modulus)
    {
        const int n = 4096;
        double m = modulus * modulus, h = phi / n, sum = 0;
        for (int i = 0; i <= n; i++)
        {
            double s = Math.Sin(i * h);
            double w = i == 0 || i == n ? 1 : (i % 2 == 1 ? 4 : 2);
            sum += w / Math.Sqrt(1 - m * s * s);
        }
        return sum * h / 3;
    }

    // Jacobi cd(u, k) = cn/dn for complex u from the nome series (A&S 16.23), with K = K(k) and nome q = exp(-pi K'/K)
    private static Complex Cd(Complex u, double k, double kk, double q)
    {
        Complex z = Math.PI * u / (2 * kk);
        Complex cn = 0;
        double p = Math.Sqrt(q), r = q;           // p = q^(n+1/2), r = q^(2n+1)
        for (int n = 0; n < 100000 && p > 1e-18; n++)
        {
            cn += p / (1 + r) * Complex.Cos((2.0 * n + 1) * z);
            p *= q;
            r *= q * q;
        }
        Complex dn = Math.PI / (2 * kk);
        double s = q, t = q * q;                  // s = q^n, t = q^(2n) for n >= 1
        for (int n = 1; n < 100000 && s > 1e-18; n++)
        {
            dn += 2 * Math.PI / kk * s / (1 + t) * Complex.Cos(2.0 * n * z);
            s *= q;
            t *= q * q;
        }
        return cn * (2 * Math.PI / (k * kk)) / dn;
    }
}
