namespace AxiomSharp.AdvancedFunctions;

/// <summary>
/// The special functions in double precision, for plotting and simulation: power series, continued fractions, asymptotic
/// series and recurrences. The exact path (<see cref="RationalSpecialFunctions"/>) stays the reference; the errors stated at
/// the members are measured against it over a grid. Outside the domain the result is NaN, at a pole an infinity or NaN:
/// compiled functions do not throw.
/// </summary>
internal static class DoubleSpecialFunctions
{
    private const double EulerGamma = 0.57721566490153286061;

    // 2 / sqrt(pi) and 1 / sqrt(pi)
    private const double TwoOverSqrtPi = 1.1283791670955125739;
    private const double OneOverSqrtPi = 0.56418958354775628695;

    // where the Hankel series of J and Y reach double precision for the orders 0 and 1
    private const double Asymptotic = 25;

    /// <summary>$\operatorname{erf} x$, relative error below $10^{-15}$.</summary>
    public static double Erf(double x)
    {
        double a = Math.Abs(x);
        if (a < 2)
        {
            return ErfSeries(x);
        }

        return double.IsNaN(x) ? x : Math.CopySign(a > 6 ? 1 : 1 - ErfcFraction(a), x);
    }

    /// <summary>$\operatorname{erfc} x$, relative error below $2 \cdot 10^{-13}$.</summary>
    public static double Erfc(double x)
    {
        if (x < 2)
        {
            return x < -6 ? 2 : x > -2 ? 1 - ErfSeries(x) : 2 - ErfcFraction(-x);
        }

        return double.IsNaN(x) ? x : x > 28 ? 0 : ErfcFraction(x);
    }

    // erf x = 2/sqrt(pi) e^{-x^2} sum 2^n x^{2n+1} / (1 3 5 ... (2n+1)): all terms have one sign
    private static double ErfSeries(double x)
    {
        double twice = 2 * x * x, term = x, sum = x;
        for (int n = 1; n < 200 && Math.Abs(term) > Math.Abs(sum) * 1e-17; n++)
        {
            term *= twice / (2 * n + 1);
            sum += term;
        }

        return TwoOverSqrtPi * ExpMinusSquare(x) * sum;
    }

    // Laplace's continued fraction erfc x = e^{-x^2}/sqrt(pi) / (x + (1/2)/(x + 1/(x + (3/2)/(x + ...)))), from the end
    private static double ErfcFraction(double x)
    {
        int terms = 16 + (int)(240 / (x * x));
        double tail = 0;
        for (int n = terms; n >= 1; n--)
        {
            tail = 0.5 * n / (x + tail);
        }

        return OneOverSqrtPi * ExpMinusSquare(x) / (x + tail);
    }

    // e^{-x^2} with the rounding error of x^2 taken into account
    private static double ExpMinusSquare(double x)
    {
        double square = x * x;
        return Math.Exp(-square) * (1 - Math.FusedMultiplyAdd(x, x, -square));
    }

    /// <summary>$\Gamma(x)$, relative error below $10^{-14}$, exact for the integers 1 to 23; NaN at the poles.</summary>
    public static double Gamma(double x)
    {
        if (x < 0.5)
        {
            if (x <= 0 && x == Math.Floor(x))
            {
                return double.NaN;
            }

            // Euler's reflection
            return Math.PI / (double.SinPi(x) * Gamma(1 - x));
        }

        double product = 1;
        if (x <= 23 && x == Math.Floor(x))
        {
            // (x-1)!, exact: 22! is the largest factorial that a double holds without rounding
            for (double factor = 2; factor < x; factor++)
            {
                product *= factor;
            }

            return product;
        }

        while (x < 12)
        {
            product *= x;
            x++;
        }

        if (x > 172)
        {
            return double.PositiveInfinity;
        }

        // Stirling: sqrt(2 pi) x^{x - 1/2} e^{-x} e^{series}, the power in two halves against overflow
        double half = Math.Pow(x, 0.5 * x - 0.25);
        return Math.Sqrt(2 * Math.PI) * Math.Exp(Stirling(x)) * half * (half * Math.Exp(-x)) / product;
    }

    /// <summary>
    /// $\ln\Gamma(x)$ for $x \gt 0$, error below $10^{-14}$, relative or, near the zeros 1 and 2, absolute.
    /// </summary>
    public static double LnGamma(double x)
    {
        if (!(x > 0))
        {
            return double.NaN;
        }

        if (x < 12)
        {
            return Math.Log(Gamma(x));
        }

        return double.IsPositiveInfinity(x) ? x : (x - 0.5) * Math.Log(x) - x + 0.5 * Math.Log(2 * Math.PI) + Stirling(x);
    }

    // sum B_{2k} / (2k (2k-1) x^{2k-1}) for k = 1..7
    private static double Stirling(double x)
    {
        double w = 1 / (x * x);
        return (1.0 / 12 + w * (-1.0 / 360 + w * (1.0 / 1260 + w * (-1.0 / 1680 + w * (1.0 / 1188 + w * (-691.0 / 360360 + w / 156)))))) / x;
    }

    /// <summary>$J_n(x)$, absolute error below $10^{-14}$ for $\lvert x\rvert \le 1000$.</summary>
    public static double BesselJ(int n, double x)
    {
        if (!double.IsFinite(x))
        {
            return double.IsNaN(x) ? x : 0;
        }

        // J_{-n} = (-1)^n J_n and J_n(-x) = (-1)^n J_n(x)
        double sign = (n & 1) != 0 && (n < 0) != (x < 0) ? -1 : 1;
        n = Math.Abs(n);
        x = Math.Abs(x);
        if (x >= Asymptotic && n < x)
        {
            double previous = Hankel(0, x).J;
            if (n == 0)
            {
                return sign * previous;
            }

            // upwards is stable as long as the order stays below x
            double current = Hankel(1, x).J;
            for (int k = 1; k < n; k++)
            {
                (previous, current) = (current, 2 * k / x * current - previous);
            }

            return sign * current;
        }

        if (x == 0)
        {
            return n == 0 ? sign : 0;
        }

        return sign * Miller(n, x, modified: false, []);
    }

    /// <summary>
    /// $Y_n(x)$ for $x \gt 0$, error below $10^{-13}$ relative to $\max(1, \lvert Y_n\rvert)$ for $x \le 1000$.
    /// </summary>
    public static double BesselY(int n, double x)
    {
        if (!(x >= 0) || double.IsPositiveInfinity(x))
        {
            return x > 0 ? 0 : double.NaN;
        }

        double sign = n < 0 && (n & 1) != 0 ? -1 : 1;
        n = Math.Abs(n);
        if (x == 0)
        {
            return sign * double.NegativeInfinity;
        }

        double previous, current;
        if (x >= Asymptotic)
        {
            previous = Hankel(0, x).Y;
            current = Hankel(1, x).Y;
        }
        else
        {
            // Neumann's series of Y_0 in the J_k and its derivative, which is -Y_1
            Span<double> j = stackalloc double[96];
            Miller(0, x, modified: false, j);
            double log = Math.Log(0.5 * x) + EulerGamma, zero = 0, one = 0, alternating = -1;
            for (int k = 1; 2 * k + 1 < j.Length; k++)
            {
                zero += alternating * j[2 * k] / k;
                one += alternating * (j[2 * k - 1] - j[2 * k + 1]) / k;
                alternating = -alternating;
            }

            previous = 2 / Math.PI * (log * j[0] - 2 * zero);
            current = 2 / Math.PI * (log * j[1] - j[0] / x + one);
        }

        if (n == 0)
        {
            return previous;
        }

        for (int k = 1; k < n && double.IsFinite(current); k++)
        {
            (previous, current) = (current, 2 * k / x * current - previous);
        }

        return sign * (double.IsNaN(current) ? double.NegativeInfinity : current);
    }

    /// <summary>$I_n(x)$, relative error below $10^{-13}$ for $\lvert x\rvert \le 700$.</summary>
    public static double BesselI(int n, double x)
    {
        if (double.IsNaN(x))
        {
            return x;
        }

        double sign = (n & 1) != 0 && x < 0 ? -1 : 1;
        n = Math.Abs(n);
        x = Math.Abs(x);
        if (x == 0)
        {
            return n == 0 ? 1 : 0;
        }

        // I_n(x) is near e^{x - n^2/(2x)}: beyond the largest double
        return x > 2000 && x - 0.5 * n * n / x > 800 ? sign * double.PositiveInfinity : sign * Miller(n, x, modified: true, []);
    }

    /// <summary>$K_n(x)$ for $x \gt 0$, relative error below $10^{-13}$.</summary>
    public static double BesselK(int n, double x)
    {
        if (!(x >= 0) || double.IsPositiveInfinity(x))
        {
            return x > 0 ? 0 : double.NaN;
        }

        n = Math.Abs(n);
        if (x == 0)
        {
            return double.PositiveInfinity;
        }

        double previous, current;
        if (x <= 2)
        {
            // K_0 = -(ln(x/2) + gamma) I_0 + sum (x^2/4)^k / k!^2 H_k, K_1 from the Wronskian I_0 K_1 + I_1 K_0 = 1/x
            double quarter = 0.25 * x * x, term = 1, harmonic = 0, sum = 0, i0 = 1, i1 = 1;
            for (int k = 1; k < 30; k++)
            {
                term *= quarter / ((double)k * k);
                harmonic += 1.0 / k;
                i0 += term;
                i1 += term / (k + 1);
                sum += term * harmonic;
            }

            i1 *= 0.5 * x;
            previous = sum - (Math.Log(0.5 * x) + EulerGamma) * i0;
            current = (1 / x - i1 * previous) / i0;
        }
        else
        {
            (previous, current) = KIntegrals(x);
        }

        if (n == 0)
        {
            return previous;
        }

        for (int k = 1; k < n && double.IsFinite(current); k++)
        {
            (previous, current) = (current, 2 * k / x * current + previous);
        }

        return current;
    }

    // K_v(x) = e^{-x} integral_0^inf e^{-x (cosh t - 1)} cosh(v t) dt for v = 0, 1: the trapezoidal rule converges
    // exponentially for such integrands
    private static (double Zero, double One) KIntegrals(double x)
    {
        double h = Math.Min(0.18, 0.6 / Math.Sqrt(x)), zero = 0.5, one = 0.5;
        for (int k = 1; k < 200; k++)
        {
            double s = Math.Sinh(0.5 * k * h), exponent = 2 * x * s * s;
            if (exponent > 42)
            {
                break;
            }

            double weight = Math.Exp(-exponent);
            zero += weight;
            one += weight * (1 + 2 * s * s);
        }

        double scale = h * Math.Exp(-x);
        return (zero * scale, one * scale);
    }

    // Miller's backward recurrence f_{k-1} = (2k/x) f_k +- f_{k+1} from far above, normalised by J_0 + 2 J_2 + 2 J_4 + ... = 1
    // or I_0 + 2 I_1 + 2 I_2 + ... = e^x. 'values' receives f_0, f_1, ... as far as it reaches.
    private static double Miller(int n, double x, bool modified, Span<double> values)
    {
        double reach = Math.Max(n, x);
        int start = n + (int)x + 30 + (int)Math.Sqrt(100 * reach);
        start = Math.Max(start, values.Length) & ~1;
        values.Clear();
        double above = 0, current = 1e-280, wanted = 0, sum = 0;
        for (int k = start; k >= 0; k--)
        {
            // here current = f_k and above = f_{k+1}
            if (k == n)
            {
                wanted = current;
            }

            if (k < values.Length)
            {
                values[k] = current;
            }

            if (k > 0 && (modified || (k & 1) == 0))
            {
                sum += 2 * current;
            }
            else if (k == 0)
            {
                sum += current;
                break;
            }

            double below = 2 * k / x * current + (modified ? above : -above);
            (above, current) = (current, below);
            if (Math.Abs(current) > 1e250)
            {
                const double Down = 1e-250;
                above *= Down;
                current *= Down;
                wanted *= Down;
                sum *= Down;
                for (int i = k; i < values.Length; i++)
                {
                    values[i] *= Down;
                }
            }
        }

        double factor = 1 / sum;
        for (int i = 0; i < values.Length; i++)
        {
            values[i] *= factor;
        }

        if (!modified)
        {
            return wanted * factor;
        }

        double half = Math.Exp(0.5 * x);
        return wanted * factor * half * half;
    }

    // Hankel's expansion J = sqrt(2/(pi x)) (P cos w - Q sin w), Y = sqrt(2/(pi x)) (P sin w + Q cos w) with
    // w = x - (2v + 1) pi/4, for the orders 0 and 1
    private static (double J, double Y) Hankel(int order, double x)
    {
        double mu = 4.0 * order * order, term = 1, p = 1, q = 0;
        for (int k = 1; k <= 30; k++)
        {
            double odd = 2 * k - 1;
            double next = term * (mu - odd * odd) / (8 * k * x);
            if (Math.Abs(next) >= Math.Abs(term) || Math.Abs(next) < 1e-18)
            {
                break;
            }

            term = next;
            switch (k & 3)
            {
                case 1: q += term; break;
                case 2: p -= term; break;
                case 3: q -= term; break;
                default: p += term; break;
            }
        }

        // cos and sin of x - pi/4 without subtracting a rounded pi from x
        var (sin, cos) = Math.SinCos(x);
        double c = (cos + sin) * Math.Sqrt(0.5), s = (sin - cos) * Math.Sqrt(0.5);
        if (order == 1)
        {
            (c, s) = (s, -c);
        }

        double scale = Math.Sqrt(2 / (Math.PI * x));
        return (scale * (p * c - q * s), scale * (p * s + q * c));
    }
}
