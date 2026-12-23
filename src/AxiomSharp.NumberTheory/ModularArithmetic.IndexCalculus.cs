using System.Numerics;
using AxiomSharp.Core.Expressions;

namespace AxiomSharp.NumberTheory;

public static partial class ModularArithmetic
{
    /// <summary>Prime factors of the order above this bound use index calculus (when it applies) instead of baby-step giant-step.</summary>
    private static readonly BigInteger IndexCalculusThreshold = BigInteger.One << 40;

    /// <summary>Index calculus handles prime factors below this bound (linear algebra in 128-bit words).</summary>
    private static readonly BigInteger IndexCalculusMaxQ = BigInteger.One << 63;

    /// <summary>
    /// True if the prime-order subproblem for $q$ is solved by index calculus: $p$ prime, $q$ large, $q \parallel p - 1$.
    /// </summary>
    private static bool UseIndexCalculus(BigInteger p, BigInteger q) =>
        q > IndexCalculusThreshold && q < IndexCalculusMaxQ && (p - 1) % q == 0 && ((p - 1) / q % q) != 0 &&
        p < (BigInteger.One << 124) && PrimeNumbers.IsPrime(p);

    /// <summary>
    /// Index calculus in $\mathbb{F}_p^*$ for one prime $q \parallel p - 1$: the homomorphism
    /// $L : \mathbb{F}_p^* \to \mathbb{Z}/q$ with $a^{(p-1)/q} = \zeta^{L(a)}$, normalised by $L(g) = 1$.
    /// </summary>
    private sealed class IndexCalculus
    {
        private readonly BigInteger _p;
        private readonly BigInteger _g;
        private readonly ulong _q;
        private readonly int[] _primes;
        private readonly ulong[] _logs;
        private readonly BigInteger _sqrtP;

        public int FactorBaseSize => _primes.Length;
        public int Relations { get; private set; }

        public IndexCalculus(BigInteger g, BigInteger p, BigInteger q)
        {
            _p = p;
            _g = g;
            _q = (ulong)q;
            _sqrtP = Core.NumberSystems.RationalMath.IntegerSqrt(p);
            _primes = FactorBase(p);
            _logs = SolveFactorBase();
        }

        /// <summary>Smoothness bound $B = \exp\bigl(\tfrac12\sqrt{\ln p \,\ln\ln p}\bigr)$, at least 50.</summary>
        private static int[] FactorBase(BigInteger p)
        {
            double lnp = BigInteger.Log(p);
            int bound = (int)Math.Clamp(Math.Exp(0.5 * Math.Sqrt(lnp * Math.Log(lnp))), 50, 200_000);
            var composite = new bool[bound + 1];
            var list = new List<int>();
            for (int i = 2; i <= bound; i++)
            {
                if (composite[i])
                {
                    continue;
                }

                list.Add(i);
                for (long j = (long)i * i; j <= bound; j += i)
                {
                    composite[j] = true;
                }
            }
            return [.. list];
        }

        /// <summary>
        /// Writes $a \equiv u / v \pmod p$ with $|u|, |v| \le \sqrt p$ (extended Euclid stopped half-way) and factors both over
        /// the factor base; returns the exponent vector of $u/v$ (sign ignored, $L(-1) = 0$ since $(p-1)/q$ is even), or
        /// <c>null</c> if $u$ or $v$ is not smooth.
        /// </summary>
        private Dictionary<int, long>? SmoothQuotient(BigInteger a)
        {
            BigInteger r0 = _p, r1 = a, t0 = 0, t1 = 1;
            while (r1 > _sqrtP)
            {
                var quotient = BigInteger.DivRem(r0, r1, out var r2);
                (r0, r1) = (r1, r2);
                (t0, t1) = (t1, t0 - quotient * t1);
            }
            // a t1 ≡ r1 (mod p), so a ≡ r1 / t1
            var exponents = new Dictionary<int, long>();
            if (!Factor((ulong)r1, +1, exponents))
            {
                return null;
            }

            if (!Factor((ulong)BigInteger.Abs(t1), -1, exponents))
            {
                return null;
            }

            return exponents;
        }

        private bool Factor(ulong value, int sign, Dictionary<int, long> exponents)
        {
            for (int i = 0; i < _primes.Length && value > 1; i++)
            {
                ulong l = (ulong)_primes[i];
                if (value % l != 0)
                {
                    continue;
                }

                int e = 0;
                do { value /= l; e++; } while (value % l == 0);
                exponents[i] = exponents.GetValueOrDefault(i) + sign * e;
            }
            return value == 1;
        }

        private ulong ModQ(long e) => e >= 0 ? (ulong)e % _q : (_q - (ulong)(-e) % _q) % _q;
        private ulong ModQ(BigInteger e) => (ulong)BigInteger.Remainder(e % _q + _q, _q);
        private ulong Mul(ulong a, ulong b) => (ulong)((UInt128)a * b % _q);
        private ulong Sub(ulong a, ulong b) => a >= b ? a - b : a + (_q - b);
        private ulong Inverse(ulong a) => (ulong)BigInteger.ModPow(a, _q - 2, _q);

        /// <summary>
        /// Collects relations $g^k \ell \equiv \prod \ell_i^{e_i} \pmod p$, i.e. $k + L(\ell) = \sum e_i L(\ell_i)$, reduces them
        /// to row echelon form modulo $q$ as they arrive and solves for all $L(\ell_i)$ by back substitution.
        /// </summary>
        private ulong[] SolveFactorBase()
        {
            int f = _primes.Length;
            var pivots = new ulong[f][];
            int missing = f;
            var random = new Random(20261122);
            BigInteger k = (BigInteger)random.NextInt64(1, long.MaxValue) % (_p - 1);
            BigInteger gk = BigInteger.ModPow(_g, k, _p);
            long trials = 0, maxTrials = 400_000_000;
            int target = 0;
            while (missing > 0)
            {
                if (++trials > maxTrials)
                {
                    throw new InvalidOperationException("Index calculus found too few smooth relations.");
                }
                // aim the relation at a factor-base prime that has no pivot yet, so that every column is covered
                while (pivots[target] is not null)
                {
                    target = (target + 1) % f;
                }

                k++;
                gk = gk * _g % _p;
                var exps = SmoothQuotient(gk * _primes[target] % _p);
                if (exps is null)
                {
                    continue;
                }

                exps[target] = exps.GetValueOrDefault(target) - 1;
                var row = new ulong[f + 1];
                foreach (var (i, e) in exps)
                {
                    row[i] = ModQ(e);
                }

                row[f] = ModQ(k);
                Relations++;
                if (Insert(row, pivots))
                {
                    missing--;
                }

                target = (target + 1) % f;
            }

            var logs = new ulong[f];
            for (int c = f - 1; c >= 0; c--)
            {
                ulong v = pivots[c][f];
                for (int j = c + 1; j < f; j++)
                {
                    if (pivots[c][j] != 0)
                    {
                        v = Sub(v, Mul(pivots[c][j], logs[j]));
                    }
                }

                logs[c] = v;
            }
            return logs;
        }

        /// <summary>Reduces a row by the existing pivots; stores it (normalised) as a new pivot and returns true if independent.</summary>
        private bool Insert(ulong[] row, ulong[][] pivots)
        {
            int f = pivots.Length;
            for (int c = 0; c < f; c++)
            {
                if (row[c] == 0)
                {
                    continue;
                }

                if (pivots[c] is { } pivot)
                {
                    ulong factor = row[c];
                    for (int j = c; j <= f; j++)
                    {
                        if (pivot[j] != 0)
                        {
                            row[j] = Sub(row[j], Mul(factor, pivot[j]));
                        }
                    }

                    continue;
                }
                ulong inv = Inverse(row[c]);
                for (int j = c; j <= f; j++)
                {
                    row[j] = Mul(row[j], inv);
                }

                pivots[c] = row;
                return true;
            }
            return false;
        }

        /// <summary>$L(h)$: find $j$ with $h g^j$ smooth, then $L(h) = \sum e_i L(\ell_i) - j$.</summary>
        public BigInteger Log(BigInteger h)
        {
            BigInteger a = h % _p;
            for (long j = 0; j < 400_000_000; j++, a = a * _g % _p)
            {
                if (SmoothQuotient(a) is not { } exps)
                {
                    continue;
                }

                ulong v = Sub(0, ModQ(j));
                foreach (var (i, e) in exps)
                {
                    v = (ulong)(((UInt128)v + Mul(ModQ(e), _logs[i])) % _q);
                }

                return v;
            }
            throw new InvalidOperationException("Index calculus found no smooth representation.");
        }
    }

    /// <summary>
    /// The digit $d = \log_\gamma(t)$ for $\gamma = g^{m/q}$ of prime order $q$ by index calculus:
    /// $d = L(t) / L(\gamma)$ with $L(\gamma) = m/q \bmod q$.
    /// </summary>
    private static BigInteger? IndexCalculusDigit(IndexCalculus table, BigInteger target, BigInteger m, BigInteger q)
    {
        if (target.IsOne)
        {
            return BigInteger.Zero;
        }

        BigInteger lt = table.Log(target);
        BigInteger lgamma = Mod(m / q, q);
        return Mod(lt * ModInverse(lgamma, q)!.Value, q);
    }
}
