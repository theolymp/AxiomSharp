using System.Numerics;
using AxiomSharp.NumberTheory;

namespace AxiomSharp.NumberTheory.Tests;

/// <summary>The elliptic-curve primality certificate: the verifier alone, with certificates built by brute-force point counting.</summary>
public class EllipticCurveProofTests
{
    // Naive affine group law on a small prime p, independent of the library code (only used to count points and find orders).
    private static (long X, long Y)? Add(long p, long a, (long X, long Y)? u, (long X, long Y)? v)
    {
        if (u is null) { return v; }
        if (v is null) { return u; }
        var (x1, y1) = u.Value;
        var (x2, y2) = v.Value;
        if (x1 == x2 && (y1 + y2) % p == 0) { return null; }
        long lambda = x1 == x2
            ? (3 * x1 % p * x1 + a) % p * Inv(2 * y1 % p, p) % p
            : ((y2 - y1) % p + p) % p * Inv(((x2 - x1) % p + p) % p, p) % p;
        long x3 = ((lambda * lambda - x1 - x2) % p + 2 * p) % p;
        long y3 = ((lambda * ((x1 - x3 + p) % p) - y1) % p + p) % p;
        return (x3, y3);
    }

    private static long Inv(long a, long p) => (long)BigInteger.ModPow(a, p - 2, p);

    private static long Count(long p, long a, long b)
    {
        long count = 1;   // infinity
        for (long x = 0; x < p; x++)
        {
            long rhs = (x * x % p * x + a * x + b) % p;
            count += rhs == 0 ? 1 : (BigInteger.ModPow(rhs, (p - 1) / 2, p) == 1 ? 2 : 0);
        }

        return count;
    }

    private static (long X, long Y) FindPoint(long p, long a, long b, long start)
    {
        for (long x = start; ; x++)
        {
            long rhs = (x * x % p * x + a * x + b) % p;
            for (long y = 0; y < p; y++)
            {
                if (y * y % p == rhs) { return (x % p, y); }
            }
        }
    }

    /// <summary>A valid certificate for the prime p: the first curve whose order has a prime factor above (p^(1/4) + 1)^2.</summary>
    private static PrimalityCertificate Build(long p)
    {
        long root = (long)Math.Ceiling(Math.Pow(p, 0.25) - 1e-9);
        while (root * root * root * root < p) { root++; }
        long bound = (root + 1) * (root + 1);
        for (long a = 1; a < 50; a++)
        {
            long b = 1;
            if ((4 * a * a % p * a + 27 * b * b) % p == 0) { continue; }
            long m = Count(p, a, b);
            for (long q = 2; q <= m; q++)
            {
                if (m % q != 0 || !PrimeNumbers.IsPrime(q) || q <= bound || q >= p) { continue; }
                var pt = FindPoint(p, a, b, 1);
                // The group has order m; the point is killed by m, and (m/q) P must not be the identity.
                (long X, long Y)? r = null;
                for (long i = 0; i < m / q; i++) { r = Add(p, a, r, pt); }
                if (r is null) { continue; }
                return new PrimalityCertificate(p, PrimalityProofMethod.EllipticCurve, [])
                {
                    Curve = new EllipticCurveStep(a, b, pt.X, pt.Y, m, q, PrimeNumbers.ProvePrime(q)!),
                };
            }
        }

        throw new InvalidOperationException("no curve found");
    }

    [Theory]
    [InlineData(1009)]
    [InlineData(10007)]
    [InlineData(1000003)]
    public void VerifierAcceptsCertificatesBuiltByPointCounting(long p)
    {
        // The order m was counted by brute force and a prime q | m above (p^(1/4) + 1)^2 was chosen, so the point (m/q) P
        // has exact order q; this certifies p independently of the library's own proofs.
        var cert = Build(p);
        Assert.True(cert.Verify());
    }

    [Fact]
    public void VerifierRejectsEveryTamperedField()
    {
        var cert = Build(10007);
        var c = cert.Curve!;
        Assert.True(cert.Verify());

        PrimalityCertificate With(EllipticCurveStep s) => cert with { Curve = s };
        Assert.False(With(c with { A = c.A + 1 }).Verify());
        Assert.False(With(c with { B = c.B + 1 }).Verify());
        Assert.False(With(c with { X = c.X + 1 }).Verify());
        Assert.False(With(c with { Y = c.Y + 1 }).Verify());
        Assert.False(With(c with { Y = 10007 - c.Y + 1 }).Verify());
        Assert.False(With(c with { M = c.M + c.Q }).Verify());           // still divisible by Q but not the group order
        Assert.False(With(c with { M = c.M + 1 }).Verify());             // Q no longer divides M
        Assert.False(With(c with { Q = c.Q + 1 }).Verify());
        Assert.False(With(c with { Q = c.Q * 2, M = c.M * 2 }).Verify());   // Q no longer prime
        Assert.False(With(c with { A = -c.A }).Verify());                // out of range
        Assert.False(With(c with { Certificate = PrimeNumbers.ProvePrime(1000003)! }).Verify());   // certifies the wrong number
        Assert.False((cert with { N = 10009 }).Verify());
        Assert.False((cert with { Curve = null }).Verify());
        Assert.False((cert with { Factors = [new PocklingtonFactor(2, 1, 2, PrimeNumbers.ProvePrime(2)!)] }).Verify());
        Assert.False((cert with { Method = PrimalityProofMethod.Pocklington }).Verify());
    }

    [Fact]
    public void VerifierRejectsASmallQ()
    {
        // 10007 is prime, but a prime q below (p^(1/4) + 1)^2 = 121 proves nothing: the condition must be enforced.
        long p = 1009;
        for (long a = 1; a < 100; a++)
        {
            long m = Count(p, a, 1);
            foreach (long q in new long[] { 2, 3, 5, 7, 11, 13, 17, 19 })
            {
                if (m % q != 0) { continue; }
                var pt = FindPoint(p, a, 1, 1);
                var cert = new PrimalityCertificate(p, PrimalityProofMethod.EllipticCurve, [])
                {
                    Curve = new EllipticCurveStep(a, 1, pt.X, pt.Y, m, q, PrimeNumbers.ProvePrime(q)!),
                };
                Assert.False(cert.Verify());
            }
        }
    }

    [Fact]
    public void VerifierRejectsCompositesAndPseudoprimes()
    {
        // Carmichael numbers, strong pseudoprimes to base 2 and 3 odd composites coprime to 6, and a square of a prime.
        // For each, random curves with a point on them (b chosen so that the point lies on the curve) and every prime q above
        // the bound are tried with several cofactors; no combination may verify, because for composite n the theorem
        // forces some prime factor p <= sqrt(n) for which q would divide the order of a curve of size <= (sqrt(p) + 1)^2.
        var composites = new BigInteger[] { 1105, 2465, 2821, 6601, 8911, 2047 * 1, 3277, 4033, 4681, 8321, 10201, 25326001 };
        var rng = new Random(12345);
        foreach (var n in composites)
        {
            if (!BigInteger.GreatestCommonDivisor(n, 6).IsOne) { continue; }
            double bound = Math.Pow(Math.Pow((double)n, 0.25) + 1, 2);
            var qs = Enumerable.Range((int)bound, 3000)
                .Where(q => PrimeNumbers.IsPrime(q)).Take(120).ToList();
            for (int trial = 0; trial < 12; trial++)
            {
                BigInteger a = rng.NextInt64(1, (long)BigInteger.Min(n, 1_000_000)), x = rng.NextInt64(1, (long)BigInteger.Min(n, 1_000_000));
                BigInteger y = rng.NextInt64(1, (long)BigInteger.Min(n, 1_000_000));
                BigInteger b = ((y * y - x * x * x - a * x) % n + n) % n;
                foreach (int q in qs)
                {
                    foreach (int k in new[] { 1, 2, 3, 4, 6 })
                    {
                        var cert = new PrimalityCertificate(n, PrimalityProofMethod.EllipticCurve, [])
                        {
                            Curve = new EllipticCurveStep(a, b, x, y, (BigInteger)q * k, q, PrimeNumbers.ProvePrime(q)!),
                        };
                        Assert.False(cert.Verify(), $"{n} verified with a={a} b={b} x={x} y={y} q={q} k={k}");
                    }
                }
            }
        }
    }

    [Fact]
    public void ProvePrime_StillRejectsComposites_AndOldCertificatesAreUnchanged()
    {
        Assert.Null(PrimeNumbers.ProvePrime(25326001));
        var cert = PrimeNumbers.ProvePrime(BigInteger.Pow(2, 127) - 1);
        Assert.NotNull(cert);
        Assert.Equal(PrimalityProofMethod.Pocklington, cert.Method);
        Assert.Null(cert.Curve);
    }
}
