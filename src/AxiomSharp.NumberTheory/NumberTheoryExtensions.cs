using System.Numerics;

namespace AxiomSharp.NumberTheory;

/// <summary>
/// Short forms for integers: <c>n.IsPrime</c>, <c>n.Factorize()</c>, <c>a.Gcd(b)</c>, <c>a.Mod(m)</c>,
/// <c>a.ModPow(e, m)</c>, <c>a.ModInverse(m)</c>, <c>n.Totient</c>. Every member forwards to
/// <see cref="PrimeNumbers"/>, <see cref="ModularArithmetic"/> or <see cref="NumberTheoreticFunctions"/>;
/// the <see cref="long"/> overloads use the 64-bit kernels, the <see cref="BigInteger"/> overloads the big-integer ones.
/// </summary>
public static class NumberTheoryExtensions
{
    extension(long n)
    {
        /// <summary>Primality (deterministic Miller–Rabin, exact for every 64-bit value).</summary>
        public bool IsPrime => PrimeNumbers.IsPrime(n);

        /// <summary>The smallest prime greater than <c>n</c>.</summary>
        public long NextPrime => PrimeNumbers.NextPrime(n);

        /// <summary>Prime factorization as <c>{ prime: exponent }</c>.</summary>
        public Dictionary<long, int> Factorize() => PrimeNumbers.PrimeFactorization(n);

        /// <summary>Euler's $\varphi(n)$.</summary>
        public long Totient => NumberTheoreticFunctions.EulerTotient(n);

        /// <summary>Number of divisors $d(n)$.</summary>
        public long DivisorCount => NumberTheoreticFunctions.DivisorCount(n);

        /// <summary>All positive divisors in ascending order.</summary>
        public List<long> Divisors() => NumberTheoreticFunctions.GetDivisors(n);

        /// <summary>Greatest common divisor (non-negative).</summary>
        public long Gcd(long other) => NumberTheoreticFunctions.GCD(n, other);

        /// <summary>Least common multiple.</summary>
        public long Lcm(long other) => NumberTheoreticFunctions.LCM(n, other);

        /// <summary>The residue of <c>n</c> modulo <paramref name="m"/> in $[0, m)$, also for negative <c>n</c> (<c>-1 % 5</c> is <c>-1</c>, <c>(-1).Mod(5)</c> is 4).</summary>
        public long Mod(long m)
        {
            if (m <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(m), "The modulus must be positive");
            }

            long r = n % m;
            return r < 0 ? r + m : r;
        }

        /// <summary>$n^e \bmod m$ by square-and-multiply.</summary>
        public long ModPow(long exponent, long m) => ModularArithmetic.ModPow(n, exponent, m);

        /// <summary>The inverse of <c>n</c> modulo <paramref name="m"/>, or <c>null</c> if $\gcd(n, m) \ne 1$.</summary>
        public long? ModInverse(long m) => ModularArithmetic.ModInverse(n, m);
    }

    // C# binds an extension receiver only through identity/reference/boxing conversions, so `561.IsPrime` needs its own int overload.
    extension(int n)
    {
        /// <summary>Primality, see <see cref="PrimeNumbers.IsPrime(long)"/>.</summary>
        public bool IsPrime => PrimeNumbers.IsPrime(n);

        /// <summary>The smallest prime greater than <c>n</c>.</summary>
        public long NextPrime => PrimeNumbers.NextPrime(n);

        /// <summary>Prime factorization as <c>{ prime: exponent }</c>.</summary>
        public Dictionary<long, int> Factorize() => PrimeNumbers.PrimeFactorization(n);

        /// <summary>Euler's $\varphi(n)$.</summary>
        public long Totient => NumberTheoreticFunctions.EulerTotient(n);

        /// <summary>Number of divisors $d(n)$.</summary>
        public long DivisorCount => NumberTheoreticFunctions.DivisorCount(n);

        /// <summary>All positive divisors in ascending order.</summary>
        public List<long> Divisors() => NumberTheoreticFunctions.GetDivisors(n);

        /// <summary>Greatest common divisor (non-negative).</summary>
        public long Gcd(long other) => NumberTheoreticFunctions.GCD(n, other);

        /// <summary>Least common multiple.</summary>
        public long Lcm(long other) => NumberTheoreticFunctions.LCM(n, other);

        /// <summary>The residue of <c>n</c> modulo <paramref name="m"/> in $[0, m)$.</summary>
        public int Mod(int m) => (int)((long)n).Mod(m);

        /// <summary>$n^e \bmod m$.</summary>
        public long ModPow(long exponent, long m) => ModularArithmetic.ModPow(n, exponent, m);

        /// <summary>The inverse of <c>n</c> modulo <paramref name="m"/>, or <c>null</c> if $\gcd(n, m) \ne 1$.</summary>
        public long? ModInverse(long m) => ModularArithmetic.ModInverse(n, m);
    }

    extension(BigInteger n)
    {
        /// <summary>Primality (Miller–Rabin and Lucas, see <see cref="PrimeNumbers.IsPrime(BigInteger)"/>).</summary>
        public bool IsPrime => PrimeNumbers.IsPrime(n);

        /// <summary>The smallest prime greater than <c>n</c>.</summary>
        public BigInteger NextPrime => PrimeNumbers.NextPrime(n);

        /// <summary>Prime factorization as <c>{ prime: exponent }</c>.</summary>
        public Dictionary<BigInteger, int> Factorize() => PrimeNumbers.PrimeFactorization(n);

        /// <summary>Euler's $\varphi(n)$.</summary>
        public BigInteger Totient => NumberTheoreticFunctions.EulerTotient(n);

        /// <summary>Greatest common divisor (non-negative).</summary>
        public BigInteger Gcd(BigInteger other) => NumberTheoreticFunctions.GCD(n, other);

        /// <summary>Least common multiple.</summary>
        public BigInteger Lcm(BigInteger other) => NumberTheoreticFunctions.LCM(n, other);

        /// <summary>The residue of <c>n</c> modulo <paramref name="m"/> in $[0, m)$.</summary>
        public BigInteger Mod(BigInteger m)
        {
            if (m.Sign <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(m), "The modulus must be positive");
            }

            var r = BigInteger.Remainder(n, m);
            return r.Sign < 0 ? r + m : r;
        }

        /// <summary>$n^e \bmod m$.</summary>
        public BigInteger ModPow(BigInteger exponent, BigInteger m) => ModularArithmetic.ModPow(n, exponent, m);

        /// <summary>The inverse of <c>n</c> modulo <paramref name="m"/>, or <c>null</c> if $\gcd(n, m) \ne 1$.</summary>
        public BigInteger? ModInverse(BigInteger m) => ModularArithmetic.ModInverse(n, m);
    }
}
