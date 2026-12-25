using System.Diagnostics;
using System.Numerics;
using AxiomSharp.NumberTheory;
using Xunit.Abstractions;

namespace AxiomSharp.NumberTheory.Tests;

/// <summary>The elliptic-curve primality proof generator (complex multiplication) and its class polynomials.</summary>
public class EllipticCurvePrimalityProofTests(ITestOutputHelper output)
{
    private static BigInteger[] Poly(params string[] coefficients) => coefficients.Select(BigInteger.Parse).ToArray();

    [Fact]
    public void ClassPolynomials_MatchKnownValues()
    {
        // Independent values (j-invariants of the class-number-one discriminants are the classical rational integers
        // 0, 1728, -3375, 8000, -32768, 54000, 287496, -884736, ...; the cubic ones are the standard Hilbert polynomials).
        Assert.Equal(Poly("0", "1"), HilbertClassPolynomials.Get(-3));
        Assert.Equal(Poly("-1728", "1"), HilbertClassPolynomials.Get(-4));
        Assert.Equal(Poly("3375", "1"), HilbertClassPolynomials.Get(-7));
        Assert.Equal(Poly("-8000", "1"), HilbertClassPolynomials.Get(-8));
        Assert.Equal(Poly("32768", "1"), HilbertClassPolynomials.Get(-11));
        Assert.Equal(Poly("-54000", "1"), HilbertClassPolynomials.Get(-12));
        Assert.Equal(Poly("-287496", "1"), HilbertClassPolynomials.Get(-16));
        Assert.Equal(Poly("884736", "1"), HilbertClassPolynomials.Get(-19));
        Assert.Equal(Poly("262537412640768000", "1"), HilbertClassPolynomials.Get(-163));
        Assert.Equal(Poly("12771880859375", "-5151296875", "3491750", "1"), HilbertClassPolynomials.Get(-23));
        Assert.Equal(Poly("1566028350940383", "-58682638134", "39491307", "1"), HilbertClassPolynomials.Get(-31));
    }

    [Fact]
    public void ClassPolynomials_HaveTheClassNumberAsDegree_AndAreMonic()
    {
        // h(-15) = 2, h(-47) = 5, h(-71) = 7 (reduced forms counted by hand elsewhere in the module).
        Assert.Equal(3, HilbertClassPolynomials.Get(-15)!.Length);
        Assert.Equal(6, HilbertClassPolynomials.Get(-47)!.Length);
        Assert.Equal(8, HilbertClassPolynomials.Get(-71)!.Length);
        // H_{-15}(x) = x^2 + 191025 x - 121287375.
        Assert.Equal(Poly("-121287375", "191025", "1"), HilbertClassPolynomials.Get(-15));
    }

    private static BigInteger PrimeAbove(int digits, int salt) =>
        PrimeNumbers.NextPrime(BigInteger.Pow(10, digits - 1) * 7 + salt * BigInteger.Pow(10, digits / 2));

    private static IEnumerable<PrimalityCertificate> Chain(PrimalityCertificate cert)
    {
        for (var c = cert; c.Method == PrimalityProofMethod.EllipticCurve; c = c.Curve!.Certificate)
        {
            yield return c;
        }
    }

    [Theory]
    [InlineData(30)]
    [InlineData(50)]
    [InlineData(70)]
    [InlineData(100)]
    public void Ecpp_ProvesPrimes(int digits)
    {
        // The numbers are probable primes (Baillie–PSW); the certificate is the proof: a chain of verified links that
        // ends below 3.317e24 where Miller–Rabin with 13 bases is exact. Every q of a link is smaller than its n.
        for (int i = 1; i <= (digits >= 100 ? 1 : 2); i++)
        {
            var n = PrimeAbove(digits, 12345 * i);
            Assert.True(PrimeNumbers.BailliePSW(n));
            var cert = PrimeNumbers.ProveByEllipticCurves(n);
            Assert.NotNull(cert);
            Assert.Equal(PrimalityProofMethod.EllipticCurve, cert.Method);
            Assert.Equal(n, cert.N);
            Assert.True(cert.Verify());
            var chain = Chain(cert).ToList();
            Assert.Equal(chain.Select(c => c.Curve!.Q), chain.Skip(1).Select(c => c.N).Append(chain[^1].Curve!.Certificate.N));
            Assert.All(chain, c => Assert.True(c.Curve!.Q < c.N));
            Assert.Equal(PrimalityProofMethod.DeterministicMillerRabin, chain[^1].Curve!.Certificate.Method);
        }
    }

    [Fact]
    public void Ecpp_ProvesPrimesThatTheNMinusOneMethodAlsoProves_AndBothCertificatesVerify()
    {
        // 2^127 - 1 and 2^89 - 1 are Mersenne primes (Lucas–Lehmer), and n - 1 is smooth enough for Pocklington.
        foreach (int e in new[] { 89, 107, 127 })
        {
            var n = BigInteger.Pow(2, e) - 1;
            Assert.True(PrimeNumbers.LucasLehmerTest(e));
            var viaCurves = PrimeNumbers.ProveByEllipticCurves(n);
            var viaFactors = PrimeNumbers.ProvePrime(n);
            Assert.NotNull(viaCurves);
            Assert.Equal(PrimalityProofMethod.EllipticCurve, viaCurves.Method);
            Assert.True(viaCurves.Verify());
            Assert.NotNull(viaFactors);
            Assert.NotEqual(PrimalityProofMethod.EllipticCurve, viaFactors.Method);   // the existing methods come first
            Assert.True(viaFactors.Verify());
        }
    }

    [Fact]
    public void Ecpp_IsDeterministic()
    {
        var n = PrimeAbove(60, 777);
        var a = PrimeNumbers.ProveByEllipticCurves(n)!;
        var b = PrimeNumbers.ProveByEllipticCurves(n)!;
        Assert.Equal(Chain(a).Select(c => (c.N, c.Curve!.A, c.Curve.B, c.Curve.X, c.Curve.Y, c.Curve.M, c.Curve.Q)),
            Chain(b).Select(c => (c.N, c.Curve!.A, c.Curve.B, c.Curve.X, c.Curve.Y, c.Curve.M, c.Curve.Q)));
    }

    [Fact]
    public void ProvePrime_UsesEllipticCurves_ForAPrimeWhoseNeighboursDoNotFactorCheaply()
    {
        // The next prime after 1 followed by 69 ones: n - 1 and n + 1 each keep a large composite cofactor after the
        // small fixed factoring effort, so the n -/+ 1 methods give way to the elliptic-curve search (the old order
        // needed about 20 s here for a Morrison proof). Independent check: the certificate verifies and its chain is genuine.
        var n = PrimeNumbers.NextPrime(BigInteger.Parse("1" + new string('1', 69)));
        var cert = PrimeNumbers.ProvePrime(n);
        Assert.NotNull(cert);
        Assert.Equal(PrimalityProofMethod.EllipticCurve, cert.Method);
        Assert.True(cert.Verify());
        Assert.True(Chain(cert).Count() >= 3);
    }

    [Fact]
    public void ProvePrime_KeepsThePocklingtonCertificate_ForAPrimeWithAnEasyNMinusOne()
    {
        // 2^127 - 1 is proven by Morrison/Pocklington through the trivial factorisations of its neighbours.
        var cert = PrimeNumbers.ProvePrime(BigInteger.Pow(2, 127) - 1);
        Assert.NotNull(cert);
        Assert.NotEqual(PrimalityProofMethod.EllipticCurve, cert.Method);
        Assert.True(cert.Verify());

        // A 50-digit prime whose n - 1 splits with the first rho steps keeps its n - 1 certificate.
        var n = PrimeNumbers.NextPrime(BigInteger.Parse("1" + new string('2', 49)));
        var easy = PrimeNumbers.ProvePrime(n);
        Assert.NotNull(easy);
        Assert.Equal(PrimalityProofMethod.Pocklington, easy.Method);
        Assert.True(easy.Verify());
    }

    [Fact]
    public void Ecpp_NeverCertifiesComposites()
    {
        // 3317044064679887385961981 is the least composite that is a strong pseudoprime to the 13 bases 2, ..., 41.
        // (6k+1)(12k+1)(18k+1) is a Carmichael number when all three factors are prime; so is each product of two primes.
        BigInteger limit = BigInteger.Parse("3317044064679887385961981");
        long k = 1_000_000_000;
        while (!(PrimeNumbers.IsPrime(6 * k + 1) && PrimeNumbers.IsPrime(12 * k + 1) && PrimeNumbers.IsPrime(18 * k + 1)))
        {
            k++;
        }

        BigInteger carmichael = (BigInteger)(6 * k + 1) * (12 * k + 1) * (18 * k + 1);
        Assert.True(BigInteger.ModPow(2, carmichael - 1, carmichael).IsOne);   // passes the Fermat test
        var semiprime = PrimeAbove(30, 5) * PrimeAbove(31, 9);
        foreach (var n in new[] { limit, carmichael, semiprime, BigInteger.Pow(PrimeAbove(20, 3), 2) })
        {
            Assert.Null(PrimeNumbers.ProveByEllipticCurves(n));
        }
    }

    [Fact]
    public void Ecpp_TamperedCertificatesAreRejected()
    {
        var cert = PrimeNumbers.ProveByEllipticCurves(PrimeAbove(50, 99))!;
        Assert.True(cert.Verify());
        var links = Chain(cert).ToList();
        Assert.True(links.Count >= 2);

        // Rebuilds the chain with the link at position `index` replaced.
        PrimalityCertificate Replace(int index, Func<PrimalityCertificate, PrimalityCertificate> change)
        {
            PrimalityCertificate tail = links[index].Curve!.Certificate;
            var current = change(links[index]);
            for (int i = index - 1; i >= 0; i--)
            {
                current = links[i] with { Curve = links[i].Curve! with { Certificate = current } };
            }

            return current;
        }

        foreach (int index in new[] { 0, links.Count - 1 })
        {
            var c = links[index].Curve!;
            var tampered = new List<Func<PrimalityCertificate, PrimalityCertificate>>
            {
                l => l with { N = l.N + 2 },
                l => l with { Curve = c with { A = c.A + 1 } },
                l => l with { Curve = c with { B = c.B + 1 } },
                l => l with { Curve = c with { X = c.X + 1 } },
                l => l with { Curve = c with { Y = c.Y + 1 } },
                l => l with { Curve = c with { M = c.M + 1 } },
                l => l with { Curve = c with { M = c.M + c.Q } },
                l => l with { Curve = c with { Q = c.Q + 2 } },
                l => l with { Curve = c with { Q = c.Q - 2, M = c.M - 2 } },
                l => l with { Curve = c with { Certificate = PrimeNumbers.ProvePrime(2)! } },
                l => l with { Curve = null },
                l => l with { Method = PrimalityProofMethod.Pocklington },
            };
            foreach (var change in tampered)
            {
                Assert.False(Replace(index, change).Verify());
            }

            // The opposite point -P lies on the same curve and has the same order: that certificate is still valid.
            Assert.True(Replace(index, l => l with { Curve = c with { Y = l.N - c.Y } }).Verify());
        }
    }
}
