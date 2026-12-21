using System.Numerics;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.NumberTheory;

namespace AxiomSharp.Docs.Tests;

/// <summary>Samples for docs/modules/number-theory.md: arbitrary-size integers, continued fractions, Diophantine equations.</summary>
public class NumberTheoryBigExamples
{
    [Fact]
    public void BigPrimality()
    {
        #region BigPrimality
        BigInteger m127 = BigInteger.Pow(2, 127) - 1;
        bool prime = m127.IsPrime;                                               // true (Baillie–PSW)

        // smallest strong pseudoprime to all 13 bases 2, ..., 41: caught by the Lucas part of Baillie–PSW
        var psi13 = BigInteger.Parse("3317044064679887385961981");
        bool fooled = PrimeNumbers.IsStrongProbablePrime(psi13, 41);           // true
        bool composite = !psi13.IsPrime;                                       // true

        BigInteger next = BigInteger.Pow(2, 64).NextPrime;                     // 2^64 + 13

        // 2^67 - 1 = 193707721 · 761838257287 by Pollard–Brent rho
        var factors = (BigInteger.Pow(2, 67) - 1).Factorize();
        #endregion

        Assert.True(prime);
        Assert.True(fooled);
        Assert.True(composite);
        Assert.Equal(BigInteger.Pow(2, 64) + 13, next);
        Assert.Equal(new BigInteger[] { 193707721, 761838257287 }, factors.Keys.ToArray());
    }

    [Fact]
    public void BigEllipticCurves()
    {
        #region BigEllipticCurves
        // one call of the method itself: up to 200 curves with B1 = 2000 (and B2 = 100 B1); n if none succeeds
        var m = BigInteger.Parse("1000000000000037") * BigInteger.Parse("100000000000000003");
        BigInteger d = PrimeNumbers.EllipticCurveFactor(m, b1: 2_000, curves: 200);
        #endregion

        Assert.True(d == BigInteger.Parse("1000000000000037") || d == BigInteger.Parse("100000000000000003"));
    }

    [Fact]
    public void BigQuadraticSieve()
    {
        #region BigQuadraticSieve
        // (10^17 + 3)(10^19 + 51): two primes of 18 and 20 digits, out of reach for Pollard's rho
        var n = BigInteger.Parse("1000000000000000035100000000000000153");
        var steps = Steps.Capture(() => PrimeNumbers.PrimeFactorization(n));
        // steps.Value: {100000000000000003: 1, 10000000000000000051: 1}; one step reads
        // "Split by the self-initialising quadratic sieve" with the multiplier k and the size of the factor base

        // the sieve itself: a 50-digit product of two 25-digit primes in well under a second
        BigInteger p = PrimeNumbers.NextPrime(BigInteger.Pow(10, 24) * 3);
        BigInteger q = PrimeNumbers.NextPrime(BigInteger.Pow(10, 24) * 7);
        BigInteger factor = PrimeNumbers.QuadraticSieveFactor(p * q);           // p or q
        #endregion

        Assert.Equal(new[] { BigInteger.Parse("100000000000000003"), BigInteger.Parse("10000000000000000051") },
            steps.Value.Keys.ToArray());
        Assert.Contains(steps.Steps, s => s.Rule == "quadratic sieve");
        Assert.True(factor == p || factor == q);
    }

    [Fact]
    public void BigPrimalityProof()
    {
        #region BigPrimalityProof
        BigInteger m127 = BigInteger.Pow(2, 127) - 1;
        PrimalityCertificate? cert = PrimeNumbers.ProvePrime(m127);
        // cert.Method: Pocklington; cert.Factors: 2, 3^3, 7^2, 19, 43, 73, 127, 337, 5419, 92737 with witnesses a = 2, 3, ...
        // their product F is about 3.4e21 > sqrt(2^127 - 1)
        bool valid = cert!.Verify();                                         // re-checks every condition, recursively

        // 2^67 - 1 is composite: no certificate
        PrimalityCertificate? none = PrimeNumbers.ProvePrime(BigInteger.Pow(2, 67) - 1);
        #endregion

        Assert.Equal(PrimalityProofMethod.Pocklington, cert.Method);
        Assert.Equal(new BigInteger[] { 2, 3, 7, 19, 43, 73, 127, 337, 5419, 92737 }, cert.Factors.Select(f => f.Prime));
        Assert.True(cert.FactoredPart * cert.FactoredPart > m127);
        Assert.True(valid);
        Assert.Null(none);
    }

    [Fact]
    public void BigCongruences()
    {
        #region BigCongruences
        // gcd, Bezout and powers beyond 64 bits
        BigInteger g = NumberTheoreticFunctions.GCD((BigInteger)long.MinValue, 0);           // 2^63
        var (d, x, y) = ModularArithmetic.ExtendedGCD(new BigInteger(-4), 6);                 // d = 2 = -4·1 + 6·1
        BigInteger p = BigInteger.Pow(2, 89) - 1;
        BigInteger inv = ModularArithmetic.ModInverse(3, p)!.Value;                           // 3 · inv = 1 (mod p)
        BigInteger power = ModularArithmetic.ModPow(new BigInteger(3), -2, 7);                // 3^-2 = 5^2 = 4 (mod 7)

        // non-coprime moduli: x = 3 (mod 4), x = 5 (mod 6)  =>  x = 11 (mod 12)
        CongruenceClass? c = ModularArithmetic.SolveCongruences([3, 5], [4, 6]);
        CongruenceClass? none = ModularArithmetic.SolveCongruences([1, 2], [4, 6]);         // null: odd and even

        // discrete logarithm, also for composite moduli: 3^7 = 87 (mod 100)
        BigInteger? log = ModularArithmetic.DiscreteLog(new BigInteger(3), 87, 100);         // 7

        // Pohlig-Hellman: p - 1 = 2 (2^88 - 1) has only prime factors below 3·10^9, so a 27-digit exponent is
        // recovered from 3^x0 mod p in a few hundred thousand steps (the least solution is x0 mod ord(3))
        BigInteger x0 = BigInteger.Parse("123456789012345678901234567");
        BigInteger? big = ModularArithmetic.DiscreteLog(new BigInteger(3), BigInteger.ModPow(3, x0, p), p);
        #endregion

        Assert.Equal(BigInteger.Pow(2, 63), g);
        Assert.Equal(new BigInteger(2), d);
        Assert.Equal(d, -4 * x + 6 * y);
        Assert.Equal(BigInteger.One, 3 * inv % p);
        Assert.Equal(new BigInteger(4), power);
        Assert.Equal(new CongruenceClass(11, 12), c);
        Assert.Null(none);
        Assert.Equal(new BigInteger(7), log);
        Assert.Equal(x0 % ModularArithmetic.MultiplicativeOrder(new BigInteger(3), p)!.Value, big);
    }

    [Fact]
    public void IndexCalculusSample()
    {
        #region IndexCalculus
        // safe prime p = 2q + 1 with q = 144115188075860453 prime: the subgroup of order q (1.4·10^17) is far too large
        // for a baby-step table, so DiscreteLog switches to index calculus for that factor
        BigInteger q = BigInteger.Parse("144115188075860453");
        BigInteger p = 2 * q + 1;
        BigInteger x0 = BigInteger.Parse("123456789012345678");
        BigInteger? x = ModularArithmetic.DiscreteLog(new BigInteger(3), BigInteger.ModPow(3, x0, p), p);
        #endregion

        // the least solution is x0 reduced modulo the order of 3 (q or 2q)
        Assert.Equal(x0 % ModularArithmetic.MultiplicativeOrder(new BigInteger(3), p)!.Value, x);
    }

    [Fact]
    public void ContinuedFractionSamples()
    {
        #region ContinuedFractions
        IReadOnlyList<BigInteger> terms = ContinuedFractions.Expand(415.Over(93));  // [4; 2, 6, 7]
        IReadOnlyList<Rational> conv = ContinuedFractions.Convergents(terms);                // 4, 9/2, 58/13, 415/93

        PeriodicContinuedFraction sqrt23 = ContinuedFractions.ExpandSquareRoot(23);         // [4; (1, 3, 1, 8)]
        IReadOnlyList<Rational> approx = sqrt23.Convergents(5);                             // 4, 5, 19/4, 24/5, 211/44
        #endregion

        Assert.Equal(new BigInteger[] { 4, 2, 6, 7 }, terms);
        Assert.Equal(new[] { new Rational(4), new Rational(9, 2), new Rational(58, 13), new Rational(415, 93) }, conv);
        Assert.Equal(new BigInteger[] { 1, 3, 1, 8 }, sqrt23.Period);
        Assert.Equal(new Rational(211, 44), approx[^1]);
        Assert.Equal(new Rational(24, 5), approx[3]);   // end of the first period: 24^2 - 23 · 5^2 = 576 - 575 = 1
    }

    [Fact]
    public void DiophantineSamples()
    {
        #region Diophantine
        // 12x + 42y = 30  =>  x = 6 + 7t, y = -1 - 2t
        LinearDiophantineSolution s = DiophantineEquations.SolveLinear(12, 42, 30)!;
        var t = Expression.Variable("t");
        var (x, y) = s.General(t);                                          // 6 + 7t, -1 - 2t

        PellSolution fundamental = DiophantineEquations.SolvePell(61);      // (1766319049, 226153980)
        PellSolution? minusOne = DiophantineEquations.SolveNegativePell(13); // (18, 5): 324 - 325 = -1
        var next = DiophantineEquations.PellSolutions(2).Take(3).ToList();  // (3,2), (17,12), (99,70)

        var steps = Steps.Capture(() => DiophantineEquations.SolvePell(13)); // period, convergent, check
        #endregion

        Assert.Equal((new BigInteger(6), new BigInteger(-1), new BigInteger(7), new BigInteger(-2)), (s.X0, s.Y0, s.StepX, s.StepY));
        Assert.Equal(new Rational(20), x.Evaluate(t.Is(2)));
        Assert.Equal(new Rational(-5), y.Evaluate(t.Is(2)));
        Assert.Equal(new PellSolution(1766319049, 226153980), fundamental);
        Assert.Equal(new PellSolution(18, 5), minusOne);
        Assert.Equal(new PellSolution(99, 70), next[2]);
        Assert.Equal(new PellSolution(649, 180), steps.Value);
        Assert.NotEmpty(steps.Steps);
    }

    [Fact]
    public void BigArithmeticFunctions()
    {
        #region BigArithmeticFunctions
        BigInteger m89 = BigInteger.Pow(2, 89) - 1;                                   // a Mersenne prime
        BigInteger n = 15 * m89;                                                      // 3 · 5 · m89
        int mu = NumberTheoreticFunctions.MoebiusFunction(n);                         // -1
        BigInteger sigma = NumberTheoreticFunctions.DivisorSum(n);                    // 4 · 6 · 2^89
        BigInteger lambda = NumberTheoreticFunctions.CarmichaelLambda(n);             // lcm(2, 4, m89 - 1) = 2^90 - 4

        // p = 2^64 - 2^32 + 1 with p - 1 = 2^32 · 3 · 5 · 17 · 257 · 65537: Tonelli–Shanks needs up to 32 rounds
        BigInteger p = BigInteger.Pow(2, 64) - BigInteger.Pow(2, 32) + 1;
        BigInteger root = ModularArithmetic.ModSqrt(10, p)!.Value;                    // root^2 = 10 (mod p)
        BigInteger? order = ModularArithmetic.MultiplicativeOrder(2, p);              // 192, since 2^96 = -1
        BigInteger? g = ModularArithmetic.PrimitiveRoot(p);                           // 7
        #endregion

        Assert.Equal(-1, mu);
        Assert.Equal(24 * BigInteger.Pow(2, 89), sigma);
        Assert.Equal(BigInteger.Pow(2, 90) - 4, lambda);
        Assert.Equal(new BigInteger(10), root * root % p);
        Assert.Equal(new BigInteger(192), order);
        Assert.Equal(new BigInteger(7), g);
    }
}
