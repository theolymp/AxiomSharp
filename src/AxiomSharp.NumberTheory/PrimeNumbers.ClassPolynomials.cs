using System.Collections.Concurrent;
using System.Numerics;

namespace AxiomSharp.NumberTheory;

/// <summary>
/// Hilbert class polynomials $H_D(x) = \prod (x - j(\tau_i))$ over the reduced forms of discriminant $D &lt; 0$, computed
/// numerically in fixed-point arithmetic from the $q$-expansions of $E_4$ and $\Delta$ and rounded to integers. The
/// result is used only to find curves; the elliptic-curve verifier does not trust it, so a wrong polynomial costs time
/// and never correctness. The rounding is nevertheless checked (distance to an integer, vanishing imaginary part).
/// </summary>
internal static class HilbertClassPolynomials
{
    /// <summary>Limits $(|D|, h)$ of the two tiers of the table: the second tier holds what the first does not.</summary>
    private static readonly (int MaxDiscriminant, int MaxClassNumber)[] TierLimits = [(20_000, 12), (90_000, 28)];

    private static readonly ConcurrentDictionary<int, BigInteger[]?> Cache = new();

    private static readonly Lazy<(int D, (int A, int B, int C)[] Forms)[]>[] Tiers =
        [new(() => BuildTable(0)), new(() => BuildTable(1))];

    /// <summary>Number of tiers of discriminants.</summary>
    internal static int TierCount => Tiers.Length;

    /// <summary>
    /// The discriminants of a tier ordered by class number, then $|D|$, with their reduced forms. Tier 0 has
    /// $|D| \le 20000$ and $h \le 12$; tier 1 the rest up to $|D| \le 90000$, $h \le 28$.
    /// </summary>
    internal static (int D, (int A, int B, int C)[] Forms)[] Tier(int index) => Tiers[index].Value;

    private static (int D, (int A, int B, int C)[] Forms)[] BuildTable(int tier)
    {
        var (MaxDiscriminant, MaxClassNumber) = TierLimits[tier];
        var counts = new int[MaxDiscriminant + 1];
        void Enumerate(Action<int, int, int, int> visit)
        {
            for (int a = 1; 3 * a * a <= MaxDiscriminant; a++)
            {
                for (int b = -a; b <= a; b++)
                {
                    for (int c = a; 4 * a * c - b * b <= MaxDiscriminant; c++)
                    {
                        int d = 4 * a * c - b * b;
                        if (d < 3 || ((b == -a || a == c) && b < 0))
                        {
                            continue;
                        }

                        if (Gcd(Gcd(a, Math.Abs(b)), c) != 1)
                        {
                            continue;
                        }

                        visit(a, b, c, d);
                    }
                }
            }
        }

        Enumerate((_, _, _, d) => counts[d]++);
        var forms = new Dictionary<int, List<(int, int, int)>>();
        Enumerate((a, b, c, d) =>
        {
            bool inFirstTier = tier > 0 && d <= TierLimits[0].MaxDiscriminant && counts[d] <= TierLimits[0].MaxClassNumber;
            if (counts[d] <= MaxClassNumber && !inFirstTier)
            {
                if (!forms.TryGetValue(d, out var list))
                {
                    forms[d] = list = [];
                }

                list.Add((a, b, c));
            }
        });
        return forms.OrderBy(kv => kv.Value.Count).ThenBy(kv => kv.Key)
            .Select(kv => (-kv.Key, kv.Value.ToArray())).ToArray();
    }

    private static int Gcd(int a, int b)
    {
        while (b != 0)
        {
            (a, b) = (b, a % b);
        }

        return a;
    }

    /// <summary>The coefficients (ascending, monic) of $H_D$, or <c>null</c> if the numerical result does not round reliably.</summary>
    internal static BigInteger[]? Get(int d)
    {
        return Cache.GetOrAdd(d, key =>
        {
            for (int tier = 0; tier < Tiers.Length; tier++)
            {
                foreach (var (dd, forms) in Tier(tier))
                {
                    if (dd == key)
                    {
                        return Compute(key, forms);
                    }
                }
            }

            return null;
        });
    }

    private readonly record struct Cx(BigInteger Re, BigInteger Im);

    private static BigInteger[]? Compute(int d, (int A, int B, int C)[] forms)
    {
        // Precision: the coefficients are bounded by the product of the |j|, about exp(pi sqrt|D| / a) for each form; the
        // value j itself carries a relative error 2^(X - W) with X the size of 1/|q|.
        double sqrtD = Math.Sqrt(-(double)d);
        double sumBits = 0, maxBits = 0;
        foreach (var (a, _, _) in forms)
        {
            double bits = Math.PI * sqrtD / a / Math.Log(2) + 2;
            sumBits += bits;
            maxBits = Math.Max(maxBits, bits);
        }

        int w = (int)(sumBits + 2 * maxBits) + 192;
        var one = BigInteger.One << w;
        var pi = Pi(w);
        var sd = RationalSqrtFixed(-d, w);

        var poly = new Cx[forms.Length + 1];
        poly[0] = new Cx(one, BigInteger.Zero);
        int degree = 0;
        foreach (var (a, b, _) in forms)
        {
            var j = JInvariant(pi, sd, a, b, w);
            // Multiply the polynomial by (x - j).
            degree++;
            for (int i = degree; i >= 0; i--)
            {
                var shifted = i > 0 ? poly[i - 1] : new Cx(BigInteger.Zero, BigInteger.Zero);
                var scaled = i < degree ? Mul(poly[i], j, w) : new Cx(BigInteger.Zero, BigInteger.Zero);
                poly[i] = new Cx(shifted.Re - scaled.Re, shifted.Im - scaled.Im);
            }
        }

        var result = new BigInteger[forms.Length + 1];
        var tolerance = BigInteger.One << (w - 24);
        for (int i = 0; i <= degree; i++)
        {
            var rounded = (poly[i].Re + (one >> 1)) >> w;
            if (BigInteger.Abs(poly[i].Re - (rounded << w)) > tolerance || BigInteger.Abs(poly[i].Im) > tolerance)
            {
                return null;
            }

            result[i] = rounded;
        }

        return result.Length > 0 && result[^1].IsOne ? result : null;
    }

    private static Cx Mul(Cx x, Cx y, int w) => new(
        (x.Re * y.Re - x.Im * y.Im) >> w,
        (x.Re * y.Im + x.Im * y.Re) >> w);

    /// <summary>$j(\tau)$ for $\tau = (-b + \sqrt{D}) / (2a)$.</summary>
    private static Cx JInvariant(BigInteger pi, BigInteger sd, int a, int b, int w)
    {
        var one = BigInteger.One << w;
        var r = ExpNegative(pi * sd / (BigInteger.One << w) / a, w);   // |q| = exp(-pi sqrt|D| / a)
        var (sin, cos) = SinCos(-(pi * b / a), w);
        var q = new Cx(r * cos >> w, r * sin >> w);

        // E4 = 1 + 240 sum sigma_3(n) q^n and the product prod (1 - q^n).
        var e4 = new Cx(one, BigInteger.Zero);
        var prod = new Cx(one, BigInteger.Zero);
        var qn = new Cx(one, BigInteger.Zero);
        for (int n = 1; ; n++)
        {
            qn = Mul(qn, q, w);
            if (BigInteger.Abs(qn.Re) <= 1 && BigInteger.Abs(qn.Im) <= 1)
            {
                break;
            }

            BigInteger sigma3 = 0;
            for (int k = 1; k <= n; k++)
            {
                if (n % k == 0)
                {
                    sigma3 += (BigInteger)k * k * k;
                }
            }

            e4 = new Cx(e4.Re + 240 * sigma3 * qn.Re, e4.Im + 240 * sigma3 * qn.Im);
            prod = Mul(prod, new Cx(one - qn.Re, -qn.Im), w);
        }

        var p2 = Mul(prod, prod, w);
        var p3 = Mul(p2, prod, w);
        var p6 = Mul(p3, p3, w);
        var p12 = Mul(p6, p6, w);
        var p24 = Mul(p12, p12, w);
        var den = Mul(q, p24, w);             // Delta = q prod (1 - q^n)^24
        var num = Mul(Mul(e4, e4, w), e4, w);  // E4^3
        // j = E4^3 / Delta
        var norm = (den.Re * den.Re + den.Im * den.Im) >> w;
        var re = (num.Re * den.Re + num.Im * den.Im) / norm;   // (num * conj(den)).Re / |den|^2, scaled by 2^w
        var im = (num.Im * den.Re - num.Re * den.Im) / norm;
        return new Cx(re, im);
    }

    /// <summary>$\sqrt{n} \cdot 2^w$.</summary>
    private static BigInteger RationalSqrtFixed(int n, int w) =>
        AxiomSharp.Core.NumberSystems.RationalMath.IntegerSqrt((BigInteger)n << (2 * w));

    /// <summary>$\pi \cdot 2^w$ by Machin's formula.</summary>
    private static BigInteger Pi(int w)
    {
        int g = w + 32;
        return (16 * AtanInverse(5, g) - 4 * AtanInverse(239, g)) >> 32;
    }

    private static BigInteger AtanInverse(int k, int g)
    {
        var term = (BigInteger.One << g) / k;
        var sum = term;
        for (int n = 3; ; n += 2)
        {
            term /= k * k;
            if (term.IsZero)
            {
                return sum;
            }

            var part = term / n;
            sum += ((n / 2) & 1) == 1 ? -part : part;
        }
    }

    /// <summary>$e^{-x} \cdot 2^w$ for $x \ge 0$ given as $x \cdot 2^w$ (halving, Taylor series, squaring).</summary>
    private static BigInteger ExpNegative(BigInteger x, int w)
    {
        int s = (int)(x >> w).GetBitLength() + 1;
        int g = w + s + 24;
        var one = BigInteger.One << g;
        var y = (x << (g - w)) >> s;
        BigInteger term = one, sum = one;
        for (int i = 1; ; i++)
        {
            term = -(term * y >> g) / i;
            if (term.IsZero)
            {
                break;
            }

            sum += term;
        }

        for (int i = 0; i < s; i++)
        {
            sum = sum * sum >> g;
        }

        return sum >> (g - w);
    }

    /// <summary>$(\sin x, \cos x) \cdot 2^w$ for $x \cdot 2^w$ of moderate size.</summary>
    private static (BigInteger Sin, BigInteger Cos) SinCos(BigInteger x, int w)
    {
        int g = w + 32;
        var one = BigInteger.One << g;
        var xx = x << 32;
        BigInteger term = one, sin = 0, cos = one;
        for (int i = 1; ; i++)
        {
            term = (term * xx >> g) / i;
            if (term.IsZero)
            {
                break;
            }

            switch (i & 3)
            {
                case 1: sin += term; break;
                case 2: cos -= term; break;
                case 3: sin -= term; break;
                default: cos += term; break;
            }
        }

        return (sin >> 32, cos >> 32);
    }
}
