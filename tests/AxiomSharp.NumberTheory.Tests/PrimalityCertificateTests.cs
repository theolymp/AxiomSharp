using System.Numerics;
using AxiomSharp.NumberTheory;

namespace AxiomSharp.NumberTheory.Tests;

/// <summary>n - 1 primality proofs (Pocklington, Brillhart–Lehmer–Selfridge) and their verification.</summary>
public class PrimalityCertificateTests
{
    private static readonly BigInteger M89 = BigInteger.Pow(2, 89) - 1;
    private static readonly BigInteger M127 = BigInteger.Pow(2, 127) - 1;

    [Fact]
    public void ProvePrime_MersennePrimes_ByPocklington()
    {
        // 2^127 - 2 = 2 · 3^3 · 7^2 · 19 · 43 · 73 · 127 · 337 · 5419 · 92737 · 649657 · 77158673929. Trial division up to
        // 10^5 already gives F = (2^127 - 2) / (649657 · 77158673929), about 3.4e21 > sqrt(2^127), so Pocklington's theorem
        // applies; primality of 2^127 - 1 is independently known (Lucas–Lehmer).
        Assert.True(PrimeNumbers.LucasLehmerTest(127));
        Assert.Equal(M127 - 1, 2 * BigInteger.Pow(3, 3) * 49 * 19 * 43 * 73 * 127 * 337 * 5419 * 92737 * 649657 * new BigInteger(77158673929));
        var cert = PrimeNumbers.ProvePrime(M127);
        Assert.NotNull(cert);
        Assert.Equal(PrimalityProofMethod.Pocklington, cert.Method);
        Assert.Equal((M127 - 1) / (649657 * new BigInteger(77158673929)), cert.FactoredPart);
        Assert.Equal(new BigInteger[] { 2, 3, 7, 19, 43, 73, 127, 337, 5419, 92737 },
            cert.Factors.Select(f => f.Prime));
        Assert.Equal(3, cert.Factors.Single(f => f.Prime == 3).Exponent);
        Assert.True(cert.Verify());

        var cert89 = PrimeNumbers.ProvePrime(M89);
        Assert.NotNull(cert89);
        Assert.True(cert89.Verify());
    }

    [Fact]
    public void ProvePrime_RecursiveCertificateForALargePrimeFactor()
    {
        // n = k (2^127 - 1) + 1 with the least even k making n a probable prime: the factor 2^127 - 1 of n - 1 is above
        // the Miller–Rabin range and gets its own Pocklington certificate.
        BigInteger k = 2;
        while (!PrimeNumbers.BailliePSW(k * M127 + 1))
        {
            k += 2;
        }

        var n = k * M127 + 1;
        var cert = PrimeNumbers.ProvePrime(n);
        Assert.NotNull(cert);
        Assert.True(cert.Verify());
        var big = cert.Factors.Single(f => f.Prime == M127);
        Assert.Equal(PrimalityProofMethod.Pocklington, big.Certificate.Method);
    }

    [Fact]
    public void ProvePrime_BrillhartLehmerSelfridge_WithAnUnfactoredCofactor()
    {
        // n - 1 = 2^130 · m · R with R the product of two 36-digit primes: F = 2^130 · m (about 1.4e39) is above n^(1/3)
        // (n is about 3e111) but below sqrt(n), so only the Brillhart–Lehmer–Selfridge criterion can finish the proof.
        var r = PrimeNumbers.NextPrime(BigInteger.Pow(10, 35) * 3) * PrimeNumbers.NextPrime(BigInteger.Pow(10, 35) * 7);
        BigInteger mult = 1;
        while (!PrimeNumbers.BailliePSW((BigInteger.One << 130) * mult * r + 1))
        {
            mult += 2;
        }

        var n = (BigInteger.One << 130) * mult * r + 1;
        var cert = PrimeNumbers.ProvePrime(n);
        Assert.NotNull(cert);
        Assert.Equal(PrimalityProofMethod.BrillhartLehmerSelfridge, cert.Method);
        var f = cert.FactoredPart;
        Assert.True(BigInteger.Pow(f, 3) >= n && f * f < n);
        Assert.True(cert.Verify());
    }

    [Fact]
    public void ProvePrime_RejectsComposites_AndVerifyRejectsForgedCertificates()
    {
        // psi_13 = 1287836182261 · 2575672364521 passes Miller–Rabin to all bases up to 41.
        var psi13 = BigInteger.Parse("3317044064679887385961981");
        Assert.Null(PrimeNumbers.ProvePrime(psi13));
        Assert.Null(PrimeNumbers.ProvePrime(M127 * 3));
        Assert.Null(PrimeNumbers.ProvePrime(BigInteger.Pow(2, 67) - 1));

        var cert = PrimeNumbers.ProvePrime(M127)!;
        // a composite in place of N (2^127 + 1 is divisible by 3)
        Assert.False((cert with { N = M127 + 2 }).Verify());
        // witness 1 never satisfies gcd(a^((N-1)/q) - 1, N) = 1
        var forged = cert.Factors.Select((f, i) => i == 0 ? f with { Witness = 1 } : f).ToList();
        Assert.False((cert with { Factors = forged }).Verify());
        // dropping the largest prime of F leaves F + 1 < sqrt(N): Pocklington no longer applies
        Assert.False((cert with { Factors = cert.Factors.Take(cert.Factors.Count - 1).ToList() }).Verify());
        // a "prime" whose own certificate is wrong (5421 = 3 · 13 · 139)
        var badSub = cert.Factors.Select(f => f.Prime == 5419
            ? f with { Prime = 5421, Certificate = new PrimalityCertificate(5421, PrimalityProofMethod.DeterministicMillerRabin, []) } : f).ToList();
        Assert.False((cert with { Factors = badSub }).Verify());
    }

    [Fact]
    public void BlsCriterion_RejectsProductOfTwoPrimesCongruentToOneModF()
    {
        // n = (aF + 1)(bF + 1) with F = 2^40 and a + b odd, so v_2(n - 1) = 40. An element of order exactly 2^40 modulo both
        // primes (combined by the Chinese remainder theorem) passes both witness conditions for q = 2, so only the
        // Brillhart–Lehmer–Selfridge test can expose n: c2 = ab, c1 = a + b, and c1^2 - 4 c2 = (a - b)^2 is a square.
        BigInteger f = BigInteger.One << 40;
        int a = 0, b = 0;
        for (int i = 1; i < 60 && b == 0; i++)
        {
            for (int j = i + 1; j < 60 && b == 0; j += 2)
            {
                if ((i + j) % 2 == 1 && PrimeNumbers.IsPrime(i * f + 1) && PrimeNumbers.IsPrime(j * f + 1)) { a = i; b = j; }
            }
        }

        Assert.True(b > 0);
        BigInteger p1 = a * f + 1, p2 = b * f + 1, n = p1 * p2;

        static BigInteger OrderTwoPow40(BigInteger p)
        {
            for (BigInteger g = 2; ; g++)
            {
                var x = BigInteger.ModPow(g, (p - 1) >> 40, p);
                if (!BigInteger.ModPow(x, BigInteger.One << 39, p).IsOne)
                {
                    return x;
                }
            }
        }
        var x1 = OrderTwoPow40(p1);
        var x2 = OrderTwoPow40(p2);
        var crt = ModularArithmetic.SolveCongruences([x1, x2], [p1, p2])!;
        BigInteger w = crt.Residue;
        Assert.True(BigInteger.ModPow(w, n - 1, n).IsOne);
        Assert.True(BigInteger.GreatestCommonDivisor(BigInteger.ModPow(w, (n - 1) / 2, n) - 1, n).IsOne);

        var fake = new PrimalityCertificate(n, PrimalityProofMethod.BrillhartLehmerSelfridge,
            [new PocklingtonFactor(2, 40, w, new PrimalityCertificate(2, PrimalityProofMethod.DeterministicMillerRabin, []))]);
        Assert.False(fake.Verify());
        Assert.Null(PrimeNumbers.ProvePrime(n));
    }

    [Fact]
    public void ProvePrime_LargeSmoothNPlusOne_ProvesAndVerifies()
    {
        // n = 3 · 2^216 − 1 is prime (66 digits) and n + 1 = 3 · 2^216 is completely factored. The public proof takes the
        // n − 1 branch first; its factoring of 3 · 2^215 − 1 succeeds, so this checks the result, not the method. The
        // Morrison branch itself is covered by the direct tests below.
        BigInteger n = 3 * BigInteger.Pow(2, 216) - 1;
        var cert = PrimeNumbers.ProvePrime(n);
        Assert.NotNull(cert);
        Assert.True(cert.Verify());
        Assert.Equal(n, cert.N);
    }

    [Fact]
    public void Morrison_CompositesAndLucasPseudoprimes_AreNeverProven()
    {
        // The Morrison branch is called directly (it does not test primality itself). For every odd composite up to 6000
        // and the Lucas pseudoprimes 5459, 5777, 10877, the Lucas hypotheses must fail for every (P, Q) tried: the
        // theorem says a composite with F | n + 1, (F - 1)^2 > n and these conditions cannot exist.
        var lucasPseudoprimes = new BigInteger[] { 5459, 5777, 10877 };
        foreach (var c in lucasPseudoprimes)
        {
            Assert.False(IsPrimeSimple(c));
            Assert.Null(PrimeNumbers.ProveByLucasFactoredPart(c));
        }
        for (int n = 3; n <= 6000; n += 2)
        {
            if (IsPrimeSimple(n))
            {
                var cert = PrimeNumbers.ProveByLucasFactoredPart(n);
                if (cert is not null)
                {
                    Assert.True(cert.Verify());
                }

                continue;
            }
            Assert.Null(PrimeNumbers.ProveByLucasFactoredPart(n));
        }
    }

    [Fact]
    public void Morrison_PrimesWithSmoothNPlusOne_AreProvenAndVerify()
    {
        // Most primes below 6000 have a completely factored n + 1 and the search finds (P, Q) for them; each certificate
        // must verify. Other primes stay unproven within the search range.
        int proven = 0;
        for (int n = 3; n <= 6000; n += 2)
        {
            if (!IsPrimeSimple(n))
            {
                continue;
            }

            var cert = PrimeNumbers.ProveByLucasFactoredPart(n);
            if (cert is null)
            {
                continue;
            }

            proven++;
            Assert.Equal(PrimalityProofMethod.Morrison, cert.Method);
            Assert.True(cert.Verify());
        }
        Assert.True(proven >= 10, $"only {proven} primes proven");
    }

    [Fact]
    public void VerifyPrimalityCertificate_RejectsTamperedMorrisonCertificates()
    {
        // n = 239 is prime and n + 1 = 240 = 2^4 · 3 · 5 is completely factored.
        var cert = PrimeNumbers.ProveByLucasFactoredPart(239);
        Assert.NotNull(cert);
        Assert.True(cert.Verify());
        var l = cert.Lucas!;
        Assert.False(new PrimalityCertificate(239, PrimalityProofMethod.Morrison, cert.Factors)
        { Lucas = null }.Verify());
        Assert.False(new PrimalityCertificate(239, PrimalityProofMethod.Morrison, cert.Factors)
        { Lucas = new LucasParameters(l.P + 1, l.Q) }.Verify());
        Assert.False(new PrimalityCertificate(239, PrimalityProofMethod.Morrison, cert.Factors.Take(1).ToList())
        { Lucas = l }.Verify());
        Assert.False(new PrimalityCertificate(239, PrimalityProofMethod.Pocklington, cert.Factors)
        { Lucas = l }.Verify());
    }

    private static bool IsPrimeSimple(BigInteger n)
    {
        if (n < 2)
        {
            return false;
        }

        for (BigInteger d = 2; d * d <= n; d++)
        {
            if ((n % d).IsZero)
            {
                return false;
            }
        }

        return true;
    }

    [Fact]
    public void Tampered_certificates_are_rejected_without_recursing()
    {
        // a certificate that lists itself as the proof of a factor must be refused, not followed
        var factors = new List<PocklingtonFactor>();
        var cyclic = new PrimalityCertificate(101, PrimalityProofMethod.Pocklington, factors);
        factors.Add(new PocklingtonFactor(101, 1, 2, cyclic));
        Assert.False(cyclic.Verify());

        // 5 divides 101 - 1 = 100, but no exponent above the bit length of 100 can divide it
        var five = new PrimalityCertificate(5, PrimalityProofMethod.DeterministicMillerRabin, []);
        Assert.False(new PrimalityCertificate(101, PrimalityProofMethod.Pocklington, [new PocklingtonFactor(5, int.MaxValue, 2, five)]).Verify());
    }

    [Fact]
    public void The_n_plus_1_search_finds_parameters_when_2_to_11_are_residues()
    {
        // 12! - 1 = 479001599 is prime and -1 mod 9240 = 8*3*5*7*11, so 2, 3, 5, 7 and 11 are quadratic residues modulo it
        var certificate = PrimeNumbers.ProveByLucasFactoredPart(479001599);
        Assert.NotNull(certificate);
        Assert.True(certificate.Verify());
    }
}
