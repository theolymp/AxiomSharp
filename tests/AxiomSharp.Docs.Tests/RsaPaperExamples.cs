using System.Numerics;
using System.Security.Cryptography;
using System.Text;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.NumberTheory;

namespace AxiomSharp.Docs.Tests;

/// <summary>
/// The samples of docs/papers/rsa.md: the RSA scheme of 1978 line by line, with own numbers.
/// The expected values were computed independently with Python (pow, math.lcm, hashlib).
/// </summary>
public class RsaPaperExamples
{
    [Fact]
    public void KeyEncryptionAndSignature()
    {
        #region RsaPrimes
        BigInteger p = 1009, q = 2003;
        var both = p.IsPrime && q.IsPrime;   // True
        var n = p * q;                       // 2021027
        var phi = (p - 1) * (q - 1);         // 2018016
        #endregion

        Assert.True(both);
        Assert.Equal(2021027, n);
        Assert.Equal(2018016, phi);

        #region RsaExponents
        BigInteger e = 17;
        var coprime = e.Gcd(phi);                // 1
        var d = e.ModInverse(phi)!.Value;        // 712241
        #endregion

        Assert.Equal(1, coprime);
        Assert.Equal(712241, d);
        Assert.Equal(1, e * d % phi);

        #region RsaEuclid
        // e x + phi y = g = 1
        var (g, x, y) = ModularArithmetic.ExtendedGCD(e, phi);
        var fromBezout = x.Mod(phi);   // 712241
        #endregion

        Assert.Equal(1, g);
        Assert.Equal(1, e * x + phi * y);
        Assert.Equal(d, fromBezout);

        #region RsaLambda
        var lambda = (p - 1).Lcm(q - 1);              // 144144 = phi / 14
        var dShort = e.ModInverse(lambda)!.Value;     // 135665
        #endregion

        Assert.Equal(144144, lambda);
        Assert.Equal(135665, dShort);
        Assert.Equal(phi, 14 * lambda);

        #region RsaText
        // 18537
        var m = new BigInteger(Encoding.ASCII.GetBytes("Hi"), isUnsigned: true, isBigEndian: true);
        #endregion

        Assert.Equal(18537, m);   // 0x48 * 256 + 0x69

        #region RsaEncrypt
        var c = m.ModPow(e, n);      // 413316
        var back = c.ModPow(d, n);   // 18537
        // "Hi"
        var text = Encoding.ASCII.GetString(back.ToByteArray(isUnsigned: true, isBigEndian: true));
        #endregion

        Assert.Equal(413316, c);
        Assert.Equal(m, back);
        Assert.Equal("Hi", text);
        Assert.Equal(m, c.ModPow(dShort, n));

        #region RsaSign
        var s = m.ModPow(d, n);              // 357821
        var genuine = s.ModPow(e, n) == m;   // True
        // False: "Ho" instead of "Hi"
        var changed = s.ModPow(e, n) == m + 6;
        #endregion

        Assert.Equal(357821, s);
        Assert.True(genuine);
        Assert.False(changed);
    }

    [Fact]
    public void EveryResidueOfASmallKey()
    {
        #region RsaAllResidues
        BigInteger p = 11, q = 17, n = p * q, e = 7;   // n = 187
        var d = e.ModInverse((p - 1) * (q - 1))!.Value;              // 23
        var all = Enumerable.Range(0, (int)n).Select(i => (BigInteger)i).ToArray();

        var modP = all.All(m => m.ModPow(e * d, p) == m % p);        // True
        var modQ = all.All(m => m.ModPow(e * d, q) == m % q);        // True
        var modN = all.All(m => m.ModPow(e, n).ModPow(d, n) == m);   // True
        // 27 residues are not coprime to n
        var shared = all.Count(m => m.Gcd(n) != 1);
        #endregion

        Assert.Equal(23, d);
        Assert.True(modP && modQ && modN);
        Assert.Equal(27, shared);   // 17 multiples of 11 and 11 of 17, zero counted once
    }

    [Fact]
    public void Speed()
    {
        BigInteger p = 1009, q = 2003, n = p * q, e = 17, d = 712241, c = 413316;

        #region RsaCount
        static int Multiplications(BigInteger k) => (int)(k.GetBitLength() - 1 + BigInteger.PopCount(k) - 1);

        var encrypt = Multiplications(e);   // 5
        var decrypt = Multiplications(d);   // 29
        #endregion

        Assert.Equal(5, encrypt);
        Assert.Equal(29, decrypt);
        // The formula against the recorded operations; the record also lists the leading bit, 1 * c.
        var recorded = AxiomSharp.Core.Expressions.Steps.Capture(() => c.ModPow(d, n));
        Assert.Equal(decrypt + 1, recorded.Steps.Count(s => s.Description.StartsWith("Square", StringComparison.Ordinal) || s.Description.StartsWith("Multiply", StringComparison.Ordinal)));

        #region RsaCrt
        var dp = d % (p - 1);                                      // 593
        var dq = d % (q - 1);                                      // 1531
        var mp = c.ModPow(dp, p);                                  // 375
        var mq = c.ModPow(dq, q);                                  // 510
        // 18537
        var m = ModularArithmetic.SolveCongruences([mp, mq], [p, q])!.Residue;
        var halves = (Multiplications(dp), Multiplications(dq));   // (12, 18)
        #endregion

        Assert.Equal((593, 1531), ((int)dp, (int)dq));
        Assert.Equal((375, 510), ((int)mp, (int)mq));
        Assert.Equal(18537, m);
        Assert.Equal((12, 18), halves);
    }

    [Fact]
    public void FactoringBreaksTheKey()
    {
        BigInteger n = 2024987, e = 65537;
        var c = new BigInteger(28523).ModPow(e, n);   // "ok" = 0x6F6B

        #region RsaFactor
        var factors = n.Factorize().Keys.Order().ToArray();   // 1013, 1999
        var phi = (factors[0] - 1) * (factors[1] - 1);        // 2021976
        var d = e.ModInverse(phi)!.Value;                     // 1506185
        var stolen = c.ModPow(d, n);   // 28523, the text "ok"
        #endregion

        Assert.Equal([1013, 1999], factors);
        Assert.Equal(2021976, phi);
        Assert.Equal(1506185, d);
        Assert.Equal(1059782, c);
        Assert.Equal(28523, stolen);
    }

    [Fact]
    public void SmallExponent()
    {
        #region RsaCubeRoot
        BigInteger n = 2021027, m = 101;
        // 1030301, smaller than n: nothing was reduced
        var c = m.ModPow(3, n);
        var root = RationalMath.IntegerRoot(c, 3);   // 101
        #endregion

        Assert.Equal(1030301, c);
        Assert.Equal(m, root);

        #region RsaBroadcast
        // three receivers, all with e = 3
        BigInteger[] moduli = [1013 * 1439, 1163 * 1721, 1289 * 2063];
        BigInteger secret = 26479;                      // "go"
        // 724545, 1492904, 2418112
        var sent = moduli.Select(k => secret.ModPow(3, k)).ToArray();

        // 18565418300239
        var cube = ModularArithmetic.SolveCongruences(sent, moduli)!.Residue;
        var read = RationalMath.IntegerRoot(cube, 3);   // 26479
        #endregion

        Assert.Equal([724545, 1492904, 2418112], sent);
        Assert.Equal(BigInteger.Parse("18565418300239"), cube);
        Assert.Equal(secret, read);
        Assert.All(moduli, k => Assert.True(secret < k && BigInteger.Pow(secret, 3) > k));
        Assert.All(new BigInteger[] { 1013, 1439, 1163, 1721, 1289, 2063 }, k => Assert.True(k.IsPrime && (k - 1).Gcd(3) == 1));
    }

    #region RsaGenerate
    // Reproducible, therefore worthless as a secret: four SHA-256 blocks give 1024 bits, the top two are set.
    private static BigInteger Prime(string label)
    {
        byte[] hash = [.. Enumerable.Range(0, 4).SelectMany(i => SHA256.HashData(Encoding.ASCII.GetBytes($"AxiomSharp RSA {label}/{i}")))];
        var k = new BigInteger(hash, isUnsigned: true, isBigEndian: true) | ((BigInteger)3 << 1022);
        do
        {
            k = k.NextPrime;
        }
        while ((k - 1).Gcd(65537) != 1);

        return k;
    }
    #endregion

    [Fact]
    public void RealSizeAndDotNet()
    {
        #region RsaRealSize
        BigInteger p = Prime("p"), q = Prime("q"), n = p * q, e = 65537;
        var d = e.ModInverse((p - 1) * (q - 1))!.Value;
        var m = new BigInteger(Encoding.UTF8.GetBytes("A full-size key works like the small one."), isUnsigned: true, isBigEndian: true);
        var bits = n.GetBitLength();                        // 2048
        var roundTrip = m.ModPow(e, n).ModPow(d, n) == m;   // True
        #endregion

        Assert.Equal(2048, bits);
        Assert.True(roundTrip);
        // The distance from the hash value to the prime, computed with Python (Miller-Rabin).
        Assert.Equal(78, p - Start("p"));
        Assert.Equal(39, q - Start("q"));

        #region RsaDotNet
        static byte[] Bytes(BigInteger x, int length)
        {
            var b = x.ToByteArray(isUnsigned: true, isBigEndian: true);
            return [.. new byte[length - b.Length], .. b];
        }

        using var rsa = RSA.Create();
        rsa.ImportParameters(new RSAParameters
        {
            Modulus = Bytes(n, 256),
            Exponent = Bytes(e, 3),
            D = Bytes(d, 256),
            P = Bytes(p, 128),
            Q = Bytes(q, 128),
            DP = Bytes(d % (p - 1), 128),
            DQ = Bytes(d % (q - 1), 128),
            InverseQ = Bytes(q.ModInverse(p)!.Value, 128),
        });

        byte[] data = Encoding.UTF8.GetBytes("signed by .NET");
        var signature = new BigInteger(rsa.SignData(data, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1), isUnsigned: true, isBigEndian: true);
        // 00 01 FF ... FF 00, then the description of the hash
        var block = Bytes(signature.ModPow(e, n), 256);
        #endregion

        byte[] digestInfo = Convert.FromHexString("3031300D060960864801650304020105000420");   // SHA-256 in DER
        byte[] expected = [0, 1, .. Enumerable.Repeat((byte)0xFF, 256 - 3 - digestInfo.Length - 32), 0, .. digestInfo, .. SHA256.HashData(data)];
        Assert.Equal(expected, block);
        // PKCS#1 v1.5 signatures are deterministic, so the other direction must agree as well.
        Assert.Equal(signature, new BigInteger(expected, isUnsigned: true, isBigEndian: true).ModPow(d, n));
    }

    private static BigInteger Start(string label) =>
        new BigInteger([.. Enumerable.Range(0, 4).SelectMany(i => SHA256.HashData(Encoding.ASCII.GetBytes($"AxiomSharp RSA {label}/{i}")))], isUnsigned: true, isBigEndian: true)
        | ((BigInteger)3 << 1022);
}
