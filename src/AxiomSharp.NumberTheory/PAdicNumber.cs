using System.Numerics;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.NumberTheory;

/// <summary>
/// A $p$-adic number with finite precision, $x=p^v u+O(p^{v+N})$ with a unit $u$ modulo $p^N$; $N=0$ stands for
/// $O(p^v)$, a number that is zero as far as it is known. Every digit that is reported is exact.
/// </summary>
public sealed class PAdicNumber
{
    private const int LiftPrimeLimit = 100_000;

    private PAdicNumber(BigInteger prime, long valuation, BigInteger unit, int precision)
    {
        Prime = prime;
        Valuation = valuation;
        Unit = unit;
        Precision = precision;
    }

    /// <summary>The prime $p$.</summary>
    public BigInteger Prime { get; }

    /// <summary>$v_p(x)$; if <see cref="IsZeroToPrecision"/>, only a lower bound.</summary>
    public long Valuation { get; }

    /// <summary>The unit part modulo $p^N$ ($0$ if <see cref="IsZeroToPrecision"/>).</summary>
    public BigInteger Unit { get; }

    /// <summary>Number of known digits $N$ of the unit part.</summary>
    public int Precision { get; }

    /// <summary>$v+N$: the number is known modulo $p^{v+N}$.</summary>
    public long AbsolutePrecision => Valuation + Precision;

    /// <summary>Whether no non-zero digit is known.</summary>
    public bool IsZeroToPrecision => Precision == 0;

    /// <summary>$x$ with $N$ = <paramref name="precision"/> digits; the rational $0$ gives $O(p^N)$.</summary>
    public static PAdicNumber Of(Rational x, BigInteger prime, int precision = 20)
    {
        RequirePrime(prime);
        ArgumentOutOfRangeException.ThrowIfLessThan(precision, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(precision, 100_000);
        if (x.IsZero)
        {
            return new(prime, precision, 0, 0);
        }

        var (vn, num) = Split(x.Numerator, prime);
        var (vd, den) = Split(x.Denominator, prime);
        var q = BigInteger.Pow(prime, precision);
        var unit = ModularArithmetic.Mod(num * ModularArithmetic.ModInverse(ModularArithmetic.Mod(den, q), q)!.Value, q);
        return new(prime, vn - vd, unit, precision);
    }

    /// <summary>The $p$-adic valuation of a non-zero rational.</summary>
    public static long ValuationOf(Rational x, BigInteger prime)
    {
        RequirePrime(prime);
        return x.IsZero
            ? throw new ArgumentOutOfRangeException(nameof(x), "0 has infinite valuation.")
            : Split(x.Numerator, prime).Valuation - Split(x.Denominator, prime).Valuation;
    }

    /// <summary>The first <paramref name="count"/> digits (at most $N$) of the unit part, least significant first.</summary>
    public IReadOnlyList<BigInteger> Digits(int count)
    {
        var list = new List<BigInteger>();
        var u = Unit;
        for (var i = 0; i < Math.Min(count, Precision); i++)
        {
            list.Add(u % Prime);
            u /= Prime;
        }

        return list;
    }

    /// <summary>Whether $x-y$ is zero to the common precision.</summary>
    public bool Agrees(PAdicNumber other) => (this - other).IsZeroToPrecision;

    /// <summary>Negation.</summary>
    public static PAdicNumber operator -(PAdicNumber x) => x.IsZeroToPrecision
        ? x
        : new(x.Prime, x.Valuation, BigInteger.Pow(x.Prime, x.Precision) - x.Unit, x.Precision);

    /// <summary>Sum, known to the smaller absolute precision.</summary>
    public static PAdicNumber operator +(PAdicNumber x, PAdicNumber y)
    {
        Same(x, y);
        var absolute = Math.Min(x.AbsolutePrecision, y.AbsolutePrecision);
        var low = Math.Min(x.Valuation, y.Valuation);
        if (low >= absolute)
        {
            return new(x.Prime, absolute, 0, 0);
        }

        var p = x.Prime;
        var q = BigInteger.Pow(p, checked((int)(absolute - low)));
        BigInteger Scaled(PAdicNumber z) => z.IsZeroToPrecision || z.Valuation >= absolute ? 0 : z.Unit * BigInteger.Pow(p, (int)(z.Valuation - low));
        var sum = (Scaled(x) + Scaled(y)) % q;
        if (sum.IsZero)
        {
            return new(p, absolute, 0, 0);
        }

        var (v, unit) = Split(sum, p);
        var precision = (int)(absolute - low - v);
        return new(p, low + v, unit % BigInteger.Pow(p, precision), precision);
    }

    /// <summary>Difference.</summary>
    public static PAdicNumber operator -(PAdicNumber x, PAdicNumber y) => x + -y;

    /// <summary>Product, with the smaller relative precision.</summary>
    public static PAdicNumber operator *(PAdicNumber x, PAdicNumber y)
    {
        Same(x, y);
        var v = x.Valuation + y.Valuation;
        var n = Math.Min(x.Precision, y.Precision);
        return n == 0
            ? new(x.Prime, v, 0, 0)
            : new(x.Prime, v, x.Unit * y.Unit % BigInteger.Pow(x.Prime, n), n);
    }

    /// <summary>Quotient.</summary>
    /// <exception cref="DivideByZeroException">The divisor is zero to its precision.</exception>
    public static PAdicNumber operator /(PAdicNumber x, PAdicNumber y)
    {
        Same(x, y);
        if (y.IsZeroToPrecision)
        {
            throw new DivideByZeroException("The divisor is not known to be non-zero.");
        }

        var q = BigInteger.Pow(y.Prime, y.Precision);
        return x * new PAdicNumber(y.Prime, -y.Valuation, ModularArithmetic.ModInverse(y.Unit, q)!.Value, y.Precision);
    }

    /// <summary>Whether the non-zero rational is a square in $\mathbb{Q}_p$.</summary>
    public static bool IsSquare(Rational x, BigInteger prime)
    {
        RequirePrime(prime);
        if (x.IsZero)
        {
            return true;
        }

        var (v, u) = Split(x.Numerator * x.Denominator, prime);
        return (v & 1) == 0 && (prime == 2 ? ModularArithmetic.Mod(u, 8) == 1 : ModularArithmetic.JacobiSymbol(u, prime) == 1);
    }

    /// <summary>
    /// A square root (the other one is its negative), or <c>null</c> if there is none. For $p=2$ one digit of precision is lost.
    /// </summary>
    /// <exception cref="InvalidOperationException">The precision does not decide whether a root exists.</exception>
    public PAdicNumber? Sqrt()
    {
        if (IsZeroToPrecision)
        {
            throw new InvalidOperationException("The number is zero to its precision; its square class is unknown.");
        }

        if ((Valuation & 1) != 0)
        {
            return null;
        }

        if (Prime == 2)
        {
            if ((Precision >= 2 && Unit % 4 != 1) || (Precision >= 3 && Unit % 8 != 1))
            {
                return null;
            }

            if (Precision < 3)
            {
                throw new InvalidOperationException("Three digits are needed to decide whether a 2-adic unit is a square.");
            }

            // r^2 = u (mod 2^k) is extended one bit at a time.
            var r = BigInteger.One;
            for (var k = 3; k < Precision; k++)
            {
                if (!ModularArithmetic.Mod(r * r - Unit, BigInteger.One << (k + 1)).IsZero)
                {
                    r += BigInteger.One << (k - 1);
                }
            }

            return new(Prime, Valuation / 2, r % (BigInteger.One << (Precision - 1)), Precision - 1);
        }

        if (PrimeNumbers.SqrtModPrime(Unit % Prime, Prime) is not { } root)
        {
            return null;
        }

        var modulus = Prime;
        for (var k = 1; k < Precision;)
        {
            k = Math.Min(2 * k, Precision);
            modulus = BigInteger.Pow(Prime, k);
            root = ModularArithmetic.Mod(root - (root * root - Unit) * ModularArithmetic.ModInverse(2 * root % modulus, modulus)!.Value, modulus);
        }

        return new(Prime, Valuation / 2, BigInteger.Min(root % modulus, modulus - root % modulus), Precision);
    }

    /// <summary>
    /// All roots in $\mathbb{Q}_p$ of the polynomial $c_0+c_1x+\dots+c_dx^d$ (Hensel lifting), each once, with absolute precision
    /// at least <paramref name="precision"/> digits after the denominator of the leading coefficient is taken into account.
    /// </summary>
    /// <exception cref="NotSupportedException">$p>10^5$ (residues are enumerated).</exception>
    public static IReadOnlyList<PAdicNumber> Roots(IReadOnlyList<Rational> coefficients, BigInteger prime, int precision = 20)
    {
        ArgumentNullException.ThrowIfNull(coefficients);
        RequirePrime(prime);
        ArgumentOutOfRangeException.ThrowIfLessThan(precision, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(precision, 10_000);
        if (prime > LiftPrimeLimit)
        {
            throw new NotSupportedException("Roots are lifted for p <= 100000.");
        }

        var f = Trim(coefficients.ToList());
        if (f.Count == 0)
        {
            throw new ArgumentException("The zero polynomial has every number as a root.", nameof(coefficients));
        }

        if (f.Count == 1)
        {
            return [];
        }

        // Remove repeated factors, clear denominators, and make monic in y = a x.
        var square = Divide(f, Gcd(f, Derivative(f))).Quotient;
        BigInteger lcm = 1;
        foreach (var c in square)
        {
            lcm = lcm / BigInteger.GreatestCommonDivisor(lcm, c.Denominator) * c.Denominator;
        }

        var a = square.Select(c => c.Numerator * (lcm / c.Denominator)).ToArray();
        var degree = a.Length - 1;
        var lead = a[degree];
        var g = new BigInteger[degree + 1];
        g[degree] = 1;
        var power = BigInteger.One;
        for (var i = degree - 1; i >= 0; i--)
        {
            g[i] = a[i] * power;
            power *= lead;
        }

        var shift = (int)Split(lead, prime).Valuation;
        var roots = IntegerRoots(g, prime, precision + 2 * shift);
        var leading = Of(new Rational(lead), prime, precision + shift);
        return roots.Select(r => (r.Root.IsZero ? new PAdicNumber(prime, r.Digits, 0, 0) : FromResidue(r.Root, prime, r.Digits)) / leading).ToList();
    }

    /// <inheritdoc/>
    public override string ToString()
    {
        if (IsZeroToPrecision)
        {
            return $"O({Prime}^{Valuation})";
        }

        var terms = Digits(Precision).Select((d, i) => d.IsZero ? null : (Valuation + i) switch
        {
            0 => d.ToString(),
            1 => $"{d}*{Prime}",
            var e => $"{d}*{Prime}^{e}",
        }).Where(t => t is not null);
        return $"{string.Join(" + ", terms)} + O({Prime}^{AbsolutePrecision})";
    }

    // A non-zero residue r modulo p^digits.
    private static PAdicNumber FromResidue(BigInteger r, BigInteger p, int digits)
    {
        var (v, unit) = Split(r, p);
        var n = (int)(digits - v);
        return new(p, v, unit % BigInteger.Pow(p, n), n);
    }

    // Roots in Z_p of a squarefree monic integer polynomial, as residues modulo p^precision.
    // Each node holds h(t) = g(r + p^k t) / content; a root of h modulo p is either simple (Hensel) or refined once more.
    private static List<(BigInteger Root, int Digits)> IntegerRoots(BigInteger[] g, BigInteger p, int precision)
    {
        const long WorkLimit = 20_000_000;
        var found = new List<(BigInteger, int)>();
        var pending = new Stack<(BigInteger[] H, BigInteger R, int K)>();
        pending.Push((g, 0, 0));
        long work = 0;
        while (pending.Count > 0)
        {
            var (h, r, k) = pending.Pop();
            work += (long)p * h.Length;
            if (work > WorkLimit)
            {
                throw new NotSupportedException("Too many residues have to be examined to separate the p-adic roots.");
            }

            var derivative = h.Skip(1).Select((c, i) => c * (i + 1)).ToArray();
            var residues = h.Select(c => (long)ModularArithmetic.Mod(c, p)).ToArray();
            for (var t = 0L; t < (long)p; t++)
            {
                long value = 0;
                for (var i = residues.Length - 1; i >= 0; i--)
                {
                    // p <= 100000, so the product stays far below 2^63.
                    value = (value * t + residues[i]) % (long)p;
                }

                if (value != 0)
                {
                    continue;
                }

                if (!(Evaluate(derivative, t) % p).IsZero)
                {
                    var target = Math.Max(1, precision - k);
                    var modulus = BigInteger.Pow(p, target);
                    BigInteger x = t;
                    // Newton doubles the number of correct digits.
                    for (var digits = 1; digits < target; digits *= 2)
                    {
                        var inverse = ModularArithmetic.ModInverse(ModularArithmetic.Mod(Evaluate(derivative, x), modulus), modulus)!.Value;
                        x = ModularArithmetic.Mod(x - Evaluate(h, x) * inverse, modulus);
                    }

                    found.Add(((r + BigInteger.Pow(p, k) * x) % BigInteger.Pow(p, precision), precision));
                    continue;
                }

                var shifted = Shift(h, t, p);
                var content = shifted.Where(c => !c.IsZero).Min(c => Split(c, p).Valuation);
                var divisor = BigInteger.Pow(p, (int)content);
                pending.Push((shifted.Select(c => c / divisor).ToArray(), r + t * BigInteger.Pow(p, k), k + 1));
            }
        }

        return found;
    }

    // The coefficients of f(t + p u) in u.
    private static BigInteger[] Shift(BigInteger[] f, BigInteger t, BigInteger p)
    {
        var c = (BigInteger[])f.Clone();
        for (var i = 0; i < c.Length - 1; i++)
        {
            for (var j = c.Length - 2; j >= i; j--)
            {
                c[j] += t * c[j + 1];
            }
        }

        var power = BigInteger.One;
        for (var i = 0; i < c.Length; i++)
        {
            c[i] *= power;
            power *= p;
        }

        return c;
    }

    private static BigInteger Evaluate(BigInteger[] f, BigInteger x)
    {
        BigInteger s = 0;
        for (var i = f.Length - 1; i >= 0; i--)
        {
            s = s * x + f[i];
        }

        return s;
    }

    private static List<Rational> Trim(List<Rational> f)
    {
        while (f.Count > 0 && f[^1].IsZero)
        {
            f.RemoveAt(f.Count - 1);
        }

        return f;
    }

    private static List<Rational> Derivative(List<Rational> f) => Trim(f.Skip(1).Select((c, i) => c * new Rational(i + 1)).ToList());

    private static (List<Rational> Quotient, List<Rational> Remainder) Divide(List<Rational> f, List<Rational> g)
    {
        var r = f.ToList();
        var q = new Rational[Math.Max(0, f.Count - g.Count + 1)];
        Array.Fill(q, Rational.Zero);
        while (r.Count >= g.Count)
        {
            var shift = r.Count - g.Count;
            var c = r[^1] / g[^1];
            q[shift] = c;
            for (var i = 0; i < g.Count; i++)
            {
                r[shift + i] -= c * g[i];
            }

            r.RemoveAt(r.Count - 1);
            Trim(r);
        }

        return (q.ToList(), r);
    }

    private static List<Rational> Gcd(List<Rational> a, List<Rational> b)
    {
        while (b.Count > 0)
        {
            (a, b) = (b, Divide(a, b).Remainder);
        }

        return a;
    }

    private static (long Valuation, BigInteger Unit) Split(BigInteger n, BigInteger p)
    {
        long v = 0;
        while (!n.IsZero && (n % p).IsZero)
        {
            n /= p;
            v++;
        }

        return (v, n);
    }

    private static void RequirePrime(BigInteger p)
    {
        if (p < 2 || !PrimeNumbers.IsPrime(p))
        {
            throw new ArgumentException($"{p} is not a prime.", nameof(p));
        }
    }

    private static void Same(PAdicNumber x, PAdicNumber y)
    {
        ArgumentNullException.ThrowIfNull(x);
        ArgumentNullException.ThrowIfNull(y);
        if (x.Prime != y.Prime)
        {
            throw new ArgumentException("The numbers belong to different primes.");
        }
    }
}
