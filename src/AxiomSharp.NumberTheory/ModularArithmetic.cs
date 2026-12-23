using System.Numerics;
using System.Runtime.CompilerServices;
using AxiomSharp.Core.Expressions;

namespace AxiomSharp.NumberTheory;

/// <summary>
/// Modular arithmetic: $a \bmod m$, inverses, linear congruences, the Chinese remainder theorem,
/// quadratic residues (Legendre and Jacobi symbols), primitive roots and discrete logarithms.
///
/// </summary>
/// <remarks>
/// All operations are overflow-safe for the complete range of <see cref="long"/> moduli:
/// products are formed as 128-bit values (<see cref="Math.BigMul(ulong, ulong, out ulong)"/>),
/// with a pure 64-bit fast path for moduli below 2^32 and Montgomery reduction for large odd moduli
/// in <see cref="ModPow"/>. Negative operands are normalized into [0, m).
/// </remarks>
public static partial class ModularArithmetic
{
    // ---------------------------------------------------------------- internal helpers

    /// <summary>Normalizes <paramref name="a"/> into [0, m) for m &gt; 0 without overflow.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static long Mod(long a, long m)
    {
        long r = a % m;
        return r < 0 ? r + m : r;
    }

    /// <summary>(a * b) mod m for a, b &lt; m, m &gt; 0, using 128-bit intermediate products.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static ulong MulMod(ulong a, ulong b, ulong m)
    {
        if (m <= uint.MaxValue)
        {
            return a * b % m; // a, b < 2^32 => product fits in 64 bits
        }

        ulong hi = Math.BigMul(a, b, out ulong lo);
        return (ulong)(new UInt128(hi, lo) % m);
    }

    /// <summary>(b^e) mod m for b &lt; m, m &gt; 1.</summary>
    internal static ulong PowMod(ulong b, ulong e, ulong m)
    {
        if (e == 0)
        {
            return 1;
        }

        if (m <= uint.MaxValue)
        {
            ulong result = 1;
            while (true)
            {
                if ((e & 1) != 0)
                {
                    result = result * b % m;
                }

                e >>= 1;
                if (e == 0)
                {
                    return result;
                }

                b = b * b % m;
            }
        }

        if ((m & 1) != 0)
        {
            var mont = new Montgomery(m);
            ulong bm = mont.ToMont(b);
            ulong rm = mont.One;
            while (true)
            {
                if ((e & 1) != 0)
                {
                    rm = mont.Mul(rm, bm);
                }

                e >>= 1;
                if (e == 0)
                {
                    return mont.FromMont(rm);
                }

                bm = mont.Mul(bm, bm);
            }
        }

        ulong r = 1;
        while (true)
        {
            if ((e & 1) != 0)
            {
                r = MulMod(r, b, m);
            }

            e >>= 1;
            if (e == 0)
            {
                return r;
            }

            b = MulMod(b, b, m);
        }
    }

    /// <summary>Montgomery arithmetic (R = 2^64) for an odd modulus n &lt; 2^64.</summary>
    internal readonly struct Montgomery
    {
        public readonly ulong N;
        private readonly ulong _nInv; // n^-1 mod 2^64
        public readonly ulong One;    // R mod n  (1 in Montgomery form)
        private readonly ulong _r2;   // R^2 mod n

        public Montgomery(ulong n)
        {
            N = n;
            ulong inv = n; // correct to 3 bits for odd n; each Newton step doubles the precision
            for (int i = 0; i < 5; i++)
            {
                inv *= 2 - n * inv;
            }

            _nInv = inv;
            One = (0UL - n) % n;
            _r2 = (ulong)((UInt128)One * One % n);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public ulong Mul(ulong a, ulong b)
        {
            ulong hi = Math.BigMul(a, b, out ulong lo);
            ulong mh = Math.BigMul(lo * _nInv, N, out _);
            return hi >= mh ? hi - mh : hi - mh + N;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public ulong Add(ulong a, ulong b)
        {
            ulong s = a + b;
            return (s < a || s >= N) ? s - N : s;
        }

        public ulong ToMont(ulong a) => Mul(a, _r2);

        public ulong FromMont(ulong a) => Mul(a, 1);
    }

    // ---------------------------------------------------------------- basic operations

    /// <summary>
    /// Modular addition: (a + b) mod m
    /// </summary>
    public static long ModAdd(long a, long b, long m)
    {
        if (m <= 0)
        {
            throw new ArgumentException("Modulus must be positive");
        }

        ulong x = (ulong)Mod(a, m), y = (ulong)Mod(b, m);
        ulong s = x + y; // < 2m <= 2^64 - 2, cannot wrap
        return (long)(s >= (ulong)m ? s - (ulong)m : s);
    }

    /// <summary>
    /// Modular subtraction: (a - b) mod m
    /// </summary>
    public static long ModSub(long a, long b, long m)
    {
        if (m <= 0)
        {
            throw new ArgumentException("Modulus must be positive");
        }

        long x = Mod(a, m), y = Mod(b, m);
        return x >= y ? x - y : m - (y - x);
    }

    /// <summary>
    /// Modular multiplication: (a * b) mod m
    /// Correct for every positive modulus (128-bit intermediate product); negative operands are normalized.
    /// </summary>
    public static long ModMul(long a, long b, long m)
    {
        if (m <= 0)
        {
            throw new ArgumentException("Modulus must be positive");
        }

        return (long)MulMod((ulong)Mod(a, m), (ulong)Mod(b, m), (ulong)m);
    }

    /// <summary>
    /// Modular exponentiation: (base^exp) mod m
    /// </summary>
    public static long ModPow(long baseNum, long exp, long m)
    {
        if (m <= 0)
        {
            throw new ArgumentException("Modulus must be positive");
        }

        if (exp < 0)
        {
            throw new ArgumentException("Exponent must be non-negative");
        }

        if (m == 1)
        {
            return 0;
        }

        if (Steps.IsRecording)
        {
            return ModPowWithSteps(baseNum, exp, m);
        }

        return (long)PowMod((ulong)Mod(baseNum, m), (ulong)exp, (ulong)m);
    }

    /// <summary>Square-and-multiply from the most significant bit, one step per squaring and per multiplication.</summary>
    private static long ModPowWithSteps(long baseNum, long exp, long m)
    {
        BigInteger b = Mod(baseNum, m), result = BigInteger.One;
        if (exp == 0)
        {
            Steps.AddFormula("Exponent 0", $@"{baseNum}^0 \equiv 1 \pmod{{{m}}}", rule: "square and multiply");
            return 1;
        }
        Steps.AddFormula("Binary expansion of the exponent", $@"{exp} = ({Convert.ToString(exp, 2)})_2", rule: "square and multiply");
        for (int bit = 63 - BitOperations.LeadingZeroCount((ulong)exp); bit >= 0; bit--)
        {
            result = result * result % m;
            if (bit != 63 - BitOperations.LeadingZeroCount((ulong)exp))
            {
                Steps.AddFormula($"Square (bit {bit})", $@"r \leftarrow r^2 \equiv {result} \pmod{{{m}}}", rule: "square and multiply");
            }

            if (((exp >> bit) & 1) != 0)
            {
                result = result * b % m;
                Steps.AddFormula($"Multiply by the base (bit {bit} is 1)", $@"r \leftarrow r \cdot {b} \equiv {result} \pmod{{{m}}}", rule: "square and multiply");
            }
        }
        Steps.AddFormula("Result", $@"{baseNum}^{{{exp}}} \equiv {result} \pmod{{{m}}}", rule: "square and multiply");
        return (long)result;
    }

    /// <summary>Modular inverse without step reporting (used inside algorithms that report their own steps).</summary>
    private static long? QuietInverse(long a, long m)
    {
        long oldR = Mod(a, m), r = m, oldS = 1, t = 0;
        while (r != 0)
        {
            long q = oldR / r;
            (oldR, r) = (r, oldR - q * r);
            (oldS, t) = (t, oldS - q * t);
        }
        return oldR == 1 ? Mod(oldS, m) : null;
    }

    /// <summary>
    /// Modular multiplicative inverse: a^(-1) mod m
    /// Returns the inverse if it exists, null otherwise
    /// </summary>
    public static long? ModInverse(long a, long m)
    {
        if (m <= 0)
        {
            throw new ArgumentException("Modulus must be positive");
        }

        a = Mod(a, m);

        var (gcd, x, _) = ExtendedGCD(a, m);

        if (gcd != 1)
        {
            return null; // Inverse doesn't exist
        }

        return Mod(x, m);
    }

    /// <summary>
    /// Extended Euclidean algorithm
    /// Returns (gcd, x, y) such that ax + by = gcd(a, b), with gcd &gt;= 0 also for negative inputs
    /// </summary>
    /// <remarks>Iterative (no recursion depth); the Bezout coefficients are bounded by |a|, |b| and never overflow.</remarks>
    public static (long gcd, long x, long y) ExtendedGCD(long a, long b)
    {
        long oldR = a, r = b;
        long oldS = 1, s = 0;
        long oldT = 0, t = 1;

        while (r != 0)
        {
            long q = oldR / r;
            if (Steps.IsRecording)
            {
                Steps.AddFormula($"Divide {oldR} by {r}", $@"{oldR} = {q} \cdot {r} + {oldR - q * r}", rule: "extended Euclidean algorithm");
            }

            (oldR, r) = (r, oldR - q * r);
            (oldS, s) = (s, oldS - q * s);
            (oldT, t) = (t, oldT - q * t);
        }

        if (oldR < 0)
        {
            (oldR, oldS, oldT) = (-oldR, -oldS, -oldT); // gcd >= 0 also for negative inputs
        }

        if (Steps.IsRecording)
        {
            Steps.AddFormula("Bezout identity", $@"{oldR} = {a} \cdot ({oldS}) + {b} \cdot ({oldT})", rule: "extended Euclidean algorithm");
        }

        return (oldR, oldS, oldT);
    }

    /// <summary>
    /// Solves linear congruence: ax ≡ b (mod m)
    /// Returns all solutions modulo m in ascending order, or null if no solution exists
    /// </summary>
    public static List<long>? SolveLinearCongruence(long a, long b, long m)
    {
        if (m <= 0)
        {
            throw new ArgumentException("Modulus must be positive");
        }

        a = Mod(a, m);
        b = Mod(b, m);

        var (gcd, x, _) = ExtendedGCD(a, m); // gcd > 0 because a, m >= 0 and m > 0

        if (b % gcd != 0)
        {
            return null; // No solution exists
        }

        long step = m / gcd;
        long x0 = ModMul(x, b / gcd, step); // particular solution reduced modulo m/gcd

        // All solutions are x0 + k*(m/gcd) for k = 0, 1, ..., gcd-1 (all < m, ascending)
        var solutions = new List<long>(checked((int)Math.Min(gcd, Array.MaxLength)));
        for (long k = 0; k < gcd; k++)
        {
            solutions.Add(x0 + k * step);
        }

        return solutions;
    }

    /// <summary>
    /// Chinese Remainder Theorem
    /// Solves the system x ≡ a_i (mod m_i). Returns the unique solution in [0, lcm(m_1, ..., m_k)) (for pairwise coprime
    /// moduli [0, ∏m_i)), or null if the system is inconsistent.
    /// </summary>
    /// <remarks>
    /// Pairwise coprime moduli use the classical formula $x = \sum_i a_i M_i (M_i^{-1} \bmod m_i)$ with $M_i = M / m_i$;
    /// otherwise the congruences are merged one at a time as in
    /// <see cref="SolveCongruences(IReadOnlyList{BigInteger}, IReadOnlyList{BigInteger})"/> (solvable iff
    /// $\gcd(m_i, m_j) \mid a_i - a_j$ for all pairs).
    /// </remarks>
    /// <exception cref="OverflowException">The solution (or the product of the moduli) does not fit into a <see cref="long"/>.</exception>
    public static long? ChineseRemainderTheorem(long[] remainders, long[] moduli)
    {
        if (remainders.Length != moduli.Length)
        {
            throw new ArgumentException("Arrays must have same length");
        }

        int n = remainders.Length;

        foreach (var mod in moduli)
        {
            if (mod <= 0)
            {
                throw new ArgumentException("Moduli must be positive");
            }
        }

        // Check pairwise coprimality
        for (int i = 0; i < n; i++)
        {
            for (int j = i + 1; j < n; j++)
            {
                if (NumberTheoreticFunctions.GcdU((ulong)moduli[i], (ulong)moduli[j]) != 1)
                {
                    // Not pairwise coprime: merge the congruences (consistent iff the gcds divide the differences)
                    var merged = SolveCongruences(remainders.Select(r => (BigInteger)r).ToArray(), moduli.Select(m => (BigInteger)m).ToArray());
                    if (merged is null)
                    {
                        return null;
                    }

                    return merged.Residue <= long.MaxValue ? (long)merged.Residue : throw new OverflowException("CRT solution does not fit into a long.");
                }
            }
        }

        // Product of the moduli; BigInteger only if it does not fit into 63 bits.
        BigInteger bigM = BigInteger.One;
        foreach (var m in moduli)
        {
            bigM *= m;
        }

        if (Steps.IsRecording)
        {
            TraceCrt(remainders, moduli, bigM);
        }

        if (bigM > long.MaxValue)
        {
            BigInteger acc = BigInteger.Zero;
            for (int i = 0; i < n; i++)
            {
                BigInteger Mi = bigM / moduli[i];
                long inv = QuietInverse((long)(Mi % moduli[i]), moduli[i])!.Value;
                acc += (BigInteger)Mod(remainders[i], moduli[i]) * Mi * inv;
            }

            acc %= bigM;
            return acc <= long.MaxValue ? (long)acc : throw new OverflowException("CRT solution does not fit into a long.");
        }

        long M = (long)bigM;
        long result = 0;
        for (int i = 0; i < n; i++)
        {
            long Mi = M / moduli[i];
            long? yi = QuietInverse(Mi, moduli[i]);
            if (yi == null)
            {
                return null;
            }

            result = ModAdd(result, ModMul(ModMul(remainders[i], Mi, M), yi.Value, M), M);
        }

        return result;
    }

    /// <summary>Reports the construction $x = \sum a_i M_i y_i$ with $M_i = M/m_i$ and $M_i y_i \equiv 1 \pmod{m_i}$.</summary>
    private static void TraceCrt(long[] remainders, long[] moduli, BigInteger bigM)
    {
        Steps.AddFormula("Product of the moduli", $@"M = {bigM}", rule: "Chinese remainder theorem");
        BigInteger sum = BigInteger.Zero;
        for (int i = 0; i < moduli.Length; i++)
        {
            BigInteger Mi = bigM / moduli[i];
            long inv = QuietInverse((long)(Mi % moduli[i]), moduli[i])!.Value;
            var term = (BigInteger)Mod(remainders[i], moduli[i]) * Mi * inv;
            sum += term;
            using (Steps.Section($"Congruence x = {remainders[i]} mod {moduli[i]}"))
            {
                Steps.AddFormula("Partial modulus", $@"M_{{{i + 1}}} = M / {moduli[i]} = {Mi}", rule: "Chinese remainder theorem");
                Steps.AddFormula("Inverse of the partial modulus", $@"y_{{{i + 1}}} \equiv M_{{{i + 1}}}^{{-1}} \equiv {inv} \pmod{{{moduli[i]}}}", rule: "modular inverse");
                Steps.AddFormula("Summand", $@"a_{{{i + 1}}} M_{{{i + 1}}} y_{{{i + 1}}} = {term}", rule: "Chinese remainder theorem");
            }
        }
        Steps.AddFormula("Solution", $@"x \equiv {sum % bigM} \pmod{{{bigM}}}", rule: "Chinese remainder theorem");
    }

    /// <summary>
    /// Checks if a is a quadratic residue modulo p (prime)
    /// </summary>
    public static bool IsQuadraticResidue(long a, long p)
    {
        if (!PrimeNumbers.IsPrime(p))
        {
            throw new ArgumentException("p must be prime");
        }

        if (p == 2)
        {
            return Mod(a, 2) == 1; // 1 = 1^2 is the only unit square; 0 is excluded as for odd p
        }

        a = Mod(a, p);

        // Use Euler's criterion: a^((p-1)/2) ≡ 1 (mod p) iff a is QR
        return ModPow(a, (p - 1) / 2, p) == 1;
    }

    /// <summary>
    /// Legendre symbol (a/p)
    /// Returns 1 if a is quadratic residue mod p, -1 if not, 0 if a ≡ 0 (mod p)
    /// </summary>
    /// <remarks>
    /// For $p = 2$ the symbol is not defined by Euler's criterion; the value of the Kronecker symbol is returned
    /// ($0$ for even $a$, $1$ for $a \equiv \pm 1 \pmod 8$, $-1$ for $a \equiv \pm 3 \pmod 8$), see <see cref="KroneckerSymbol"/>.
    /// </remarks>
    public static int LegendreSymbol(long a, long p)
    {
        if (!PrimeNumbers.IsPrime(p))
        {
            throw new ArgumentException("p must be prime");
        }

        if (p == 2)
        {
            return KroneckerSymbol(a, 2);
        }

        a = Mod(a, p);
        if (a == 0)
        {
            return 0;
        }

        long result = ModPow(a, (p - 1) / 2, p);
        return result == p - 1 ? -1 : (int)result;
    }

    /// <summary>
    /// Jacobi symbol (a/n) - generalization of Legendre symbol
    /// </summary>
    public static int JacobiSymbol(long a, long n)
    {
        if (n <= 0 || n % 2 == 0)
        {
            throw new ArgumentException("n must be positive and odd");
        }

        a = Mod(a, n);
        int result = 1;

        while (a != 0)
        {
            int tz = BitOperations.TrailingZeroCount(a);
            if (tz != 0)
            {
                a >>= tz;
                long n8 = n & 7;
                if ((tz & 1) != 0 && (n8 == 3 || n8 == 5))
                {
                    result = -result;
                }
            }

            (a, n) = (n, a);
            if ((a & 3) == 3 && (n & 3) == 3)
            {
                result = -result;
            }

            a %= n;
        }

        return n == 1 ? result : 0;
    }

    /// <summary>
    /// Kronecker symbol $\left(\frac{a}{n}\right)$ for every integer $n$: the extension of the Jacobi symbol with
    /// $\left(\frac{a}{2}\right) = 0$ for even $a$, $1$ for $a \equiv \pm 1 \pmod 8$ and $-1$ for $a \equiv \pm 3 \pmod 8$,
    /// $\left(\frac{a}{-1}\right) = \operatorname{sign}(a)$ and $\left(\frac{a}{0}\right) = 1$ iff $a = \pm 1$. It is completely
    /// multiplicative in $n$.
    /// </summary>
    public static int KroneckerSymbol(long a, long n)
    {
        if (n == 0)
        {
            return a == 1 || a == -1 ? 1 : 0;
        }

        int result = 1;
        ulong un = n < 0 ? (ulong)(-(n + 1)) + 1 : (ulong)n;
        if (n < 0 && a < 0)
        {
            result = -result; // (a/-1) = sign(a)
        }

        int twos = BitOperations.TrailingZeroCount(un);
        un >>= twos;
        if (twos > 0)
        {
            if ((a & 1) == 0)
            {
                return 0;
            }

            long a8 = Mod(a, 8);
            if ((twos & 1) != 0 && (a8 == 3 || a8 == 5))
            {
                result = -result;
            }
        }

        if (un == 1)
        {
            return result;
        }

        return result * JacobiSymbol(a, (long)un);
    }

    /// <summary>
    /// Tonelli-Shanks algorithm for finding square roots modulo prime p
    /// Returns x such that x² ≡ a (mod p), or null if no solution
    /// </summary>
    public static long? ModSqrt(long a, long p)
    {
        if (!PrimeNumbers.IsPrime(p))
        {
            throw new ArgumentException("p must be prime");
        }

        a = Mod(a, p);

        if (a == 0)
        {
            return 0;
        }

        if (p == 2)
        {
            return a;
        }

        if (ModPow(a, (p - 1) / 2, p) != 1)
        {
            return null; // Euler's criterion: non-residue
        }

        if ((p & 3) == 3)
        {
            return ModPow(a, (p >> 2) + 1, p); // (p+1)/4 without overflow
        }

        // Tonelli-Shanks for p ≡ 1 (mod 4)
        long q = p - 1;
        int s = BitOperations.TrailingZeroCount(q);
        q >>= s;

        // Find quadratic non-residue
        long z = 2;
        while (ModPow(z, (p - 1) / 2, p) == 1)
        {
            z++;
        }

        long m = s;
        long c = ModPow(z, q, p);
        long t = ModPow(a, q, p);
        long r = ModPow(a, (q + 1) / 2, p);

        while (true)
        {
            if (t == 1)
            {
                return r;
            }

            // Find least i such that t^(2^i) = 1
            int i = 1;
            long temp = ModMul(t, t, p);
            while (temp != 1 && i < m)
            {
                temp = ModMul(temp, temp, p);
                i++;
            }

            long b = ModPow(c, 1L << (int)(m - i - 1), p);
            m = i;
            c = ModMul(b, b, p);
            t = ModMul(t, c, p);
            r = ModMul(r, b, p);
        }
    }

    /// <summary>
    /// Primitive root modulo n
    /// Returns the smallest primitive root, or null if none exists
    /// </summary>
    public static long? PrimitiveRoot(long n)
    {
        if (n <= 0)
        {
            return null;
        }

        if (n == 1)
        {
            return null;
        }

        if (n == 2)
        {
            return 1;
        }

        if (n == 4)
        {
            return 3;
        }

        // Primitive roots exist only for n = 1, 2, 4, p^k, 2p^k (p odd prime)
        if (!HasPrimitiveRoot(n))
        {
            return null;
        }

        long phi = NumberTheoreticFunctions.EulerTotient(n);
        var primeFactors = PrimeNumbers.PrimeFactorization(phi).Keys.ToArray();
        var exponents = new long[primeFactors.Length];
        for (int i = 0; i < exponents.Length; i++)
        {
            exponents[i] = phi / primeFactors[i];
        }

        for (long g = 2; g < n; g++)
        {
            if (NumberTheoreticFunctions.GCD(g, n) != 1)
            {
                continue;
            }

            bool isPrimitive = true;
            foreach (var e in exponents)
            {
                if (ModPow(g, e, n) == 1)
                {
                    isPrimitive = false;
                    break;
                }
            }

            if (isPrimitive)
            {
                return g;
            }
        }

        return null;
    }

    /// <summary>
    /// Checks if n has primitive roots (n = 1, 2, 4, p^k or 2p^k with p an odd prime)
    /// </summary>
    private static bool HasPrimitiveRoot(long n)
    {
        if (n == 1 || n == 2 || n == 4)
        {
            return true;
        }

        // 2p^k: strip a single factor 2 (n ≡ 2 mod 4), then test for an odd prime power
        if ((n & 3) == 2)
        {
            n >>= 1;
        }
        else if ((n & 1) == 0)
        {
            return false; // divisible by 4 (and n != 4)
        }

        var factors = PrimeNumbers.PrimeFactorization(n);
        return factors.Count == 1 && !factors.ContainsKey(2);
    }

    /// <summary>
    /// Discrete logarithm: finds x such that g^x ≡ h (mod p)
    /// Returns the smallest non-negative solution, or <c>null</c> if <paramref name="h"/> is not a power of <paramref name="g"/>.
    /// </summary>
    /// <remarks>
    /// For $p \le 2^{32}$ baby-step giant-step with $\lceil\sqrt{p-1}\,\rceil$ table entries; for larger $p$ the
    /// Pohlig–Hellman reduction of the <see cref="DiscreteLog(BigInteger, BigInteger, BigInteger, BigInteger?)"/> overload
    /// over the factorization of $p - 1$ (time about $\sqrt q$ for the largest prime factor $q$ of the order of $g$).
    /// </remarks>
    public static long? DiscreteLog(long g, long h, long p)
    {
        if (!PrimeNumbers.IsPrime(p))
        {
            throw new ArgumentException("p must be prime");
        }

        g = Mod(g, p);
        h = Mod(h, p);

        if (h == 1)
        {
            return 0;
        }

        if (g == 0)
        {
            return h == 0 ? 1 : null;
        }

        if (p - 1 > 1L << 32)
        {
            return (long?)DiscreteLog((BigInteger)g, h, p, p - 1);
        }

        // m = ceil(sqrt(p - 1)), computed exactly in integer arithmetic
        long m = (long)Math.Sqrt(p - 1);
        while (m * m < p - 1)
        {
            m++;
        }

        while (m > 1 && (m - 1) * (m - 1) >= p - 1)
        {
            m--;
        }

        var table = new Dictionary<long, long>((int)Math.Min(m, 1 << 24));

        // Baby steps: g^j for j = 0, 1, ..., m-1 (keep the smallest j for each value)
        long value = 1;
        for (long j = 0; j < m; j++)
        {
            if (value == h)
            {
                return j;
            }

            table.TryAdd(value, j);
            value = ModMul(value, g, p);
        }

        // Giant steps: h * (g^(-m))^i
        long? gInv = ModInverse(g, p);
        if (gInv == null)
        {
            return null;
        }

        long gamma = ModPow(gInv.Value, m, p);
        value = h;

        for (long i = 0; i < m; i++)
        {
            if (table.TryGetValue(value, out long j))
            {
                return i * m + j;
            }
            value = ModMul(value, gamma, p);
        }

        return null; // No solution found
    }

    /// <summary>
    /// Order of element a modulo n
    /// Returns smallest positive k such that a^k ≡ 1 (mod n)
    /// </summary>
    public static long? MultiplicativeOrder(long a, long n)
    {
        if (n <= 0)
        {
            return null;
        }

        if (NumberTheoreticFunctions.GCD(a, n) != 1)
        {
            return null;
        }

        if (n == 1)
        {
            return 1; // every integer is ≡ 1 (mod 1)
        }

        // The order divides φ(n): start at φ(n) and strip prime factors while a^(order/q) ≡ 1.
        long order = NumberTheoreticFunctions.EulerTotient(n);
        a = Mod(a, n);

        foreach (var q in PrimeNumbers.PrimeFactorization(order).Keys)
        {
            while (order % q == 0 && ModPow(a, order / q, n) == 1)
            {
                order /= q;
            }
        }

        return order;
    }
}
