using AxiomSharp.AlgebraicStructures;

namespace AxiomSharp.Docs.Tests;

public class CodingTheoryExamples
{
    [Fact]
    public void LinearCodes()
    {
        #region LinearCodes
        var code = LinearCode<int>.Hamming(new FiniteField(2), 3);        // the [7, 4] code
        var d = code.MinimumDistance();                                   // 3
        var weights = code.WeightDistribution();                          // 1, 0, 0, 7, 7, 0, 0, 1
        var dual = code.Dual().WeightDistribution();                      // 1, 0, 0, 0, 7, 0, 0, 0
        var sent = code.Encode([1, 0, 1, 1]);
        var received = sent.ToArray();
        received[2] ^= 1;
        var decoded = code.SyndromeDecode(received);                      // the sent word, distance 1, unique
        var limit = CodeBounds.Hamming(2, 7, 3);                          // 16: the code is perfect
        #endregion

        Assert.Equal(3, d);
        Assert.Equal(dual, CodeBounds.MacWilliams(weights, 2));
        Assert.Equal(new BigInteger[] { 1, 0, 0, 0, 7, 0, 0, 0 }, dual);
        Assert.Equal(sent, decoded.Codeword);
        Assert.True(decoded.IsUnique);
        Assert.Equal(code.Size, limit);
    }

    [Fact]
    public void CyclicCodesAndCrc()
    {
        #region CyclicCodes
        var cosets = CyclotomicCosets.Of(2, 15);                          // {0}, {1,2,4,8}, {3,6,12,9}, ...
        var bch = new BchCode(2, 15, 5);                                  // [15, 7], corrects 2 errors
        var rs = new ReedSolomonCode<int>(new FiniteField(929), 928, 920);
        var message = Enumerable.Range(1, 920).Select(i => i % 929).ToArray();
        var sent = rs.Code.Encode(message);
        var received = sent.ToArray();
        received[0] = 500;                                                // an error
        received[7] = 0;                                                  // an erasure
        var decoded = rs.Decode(received, erasures: [7]);                 // null if beyond 2v + f <= n - k
        var check = Crc.Crc32.Compute("123456789"u8);                     // 0xCBF43926
        #endregion

        Assert.Equal(5, cosets.Count);
        Assert.Equal((15, 7), (bch.Code.Length, bch.Code.Dimension));
        Assert.Equal(sent, decoded!.Codeword);
        Assert.Equal((1, 1), (decoded.Errors, decoded.Erasures));
        Assert.Equal(0xCBF43926UL, check);
    }
}
