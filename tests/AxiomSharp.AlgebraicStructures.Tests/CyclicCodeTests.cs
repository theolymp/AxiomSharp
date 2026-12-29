using System.Numerics;
using System.Text;
using AxiomSharp.AlgebraicStructures;
using Xunit;

namespace AxiomSharp.AlgebraicStructures.Tests;

public class CyclicCodeTests
{
    [Fact]
    public void CosetsAndBchGenerators()
    {
        Assert.Equal(new[] { new[] { 0 }, new[] { 1, 2, 4, 8 }, new[] { 3, 6, 12, 9 }, new[] { 5, 10 }, new[] { 7, 14, 13, 11 } },
            CyclotomicCosets.Of(2, 15));
        var bch = new BchCode(2, 15, 5);
        // two cosets of size 4: degree 8, dimension 7
        Assert.Equal((15, 7), (bch.Code.Length, bch.Code.Dimension));
        Assert.Equal(5, bch.Code.ToLinearCode().MinimumDistance());
        Assert.Equal(5, new BchCode(2, 15, 7).Code.Dimension);
        Assert.Throws<ArgumentException>(() => new BchCode(2, 14, 3));
    }

    [Theory]
    [InlineData(2, 15, 5)]
    [InlineData(2, 15, 6)]
    [InlineData(3, 8, 4)]
    [InlineData(5, 12, 5)]
    public void BchDecodingIsCompleteWithinTheRadiusAndNeverWrong(int p, int n, int delta)
    {
        var bch = new BchCode(p, n, delta);
        var linear = bch.Code.ToLinearCode();
        var random = new Random(7);
        for (int trial = 0; trial < 150; trial++)
        {
            var sent = bch.Code.Encode([.. Enumerable.Range(0, bch.Code.Dimension).Select(_ => random.Next(p))]);
            Assert.True(linear.Contains(sent));
            var received = sent.ToArray();
            var positions = Enumerable.Range(0, n).OrderBy(_ => random.Next()).ToArray();
            int erasures = random.Next(delta + 1), errors = random.Next(delta);
            foreach (var i in positions.Take(erasures))
            {
                received[i] = random.Next(p);
            }

            foreach (var i in positions.Skip(erasures).Take(errors))
            {
                received[i] = (received[i] + 1 + random.Next(p - 1)) % p;
            }

            var result = bch.Decode(received, positions.Take(erasures).ToArray());
            if (2 * errors + erasures < delta)
            {
                Assert.Equal(sent, result!.Codeword);
                Assert.Equal(errors, result.Errors);
            }
            else if (result is not null)
            {
                Assert.True(linear.Contains(result.Codeword));
                Assert.True(2 * result.Errors + erasures < delta);
            }
        }
    }

    [Fact]
    public void ReedSolomonOverGF16CorrectsErrorsAndErasures()
    {
        var gf = new GaloisField(2, 4);
        var rs = new ReedSolomonCode<Polynomial<int>>(gf, 15, 9);
        Assert.Equal(7, rs.MinimumDistance);
        var elements = gf.Elements.ToArray();
        var random = new Random(3);
        for (int trial = 0; trial < 200; trial++)
        {
            var sent = rs.Code.Encode([.. Enumerable.Range(0, 9).Select(_ => elements[random.Next(16)])]);
            var received = sent.ToArray();
            var positions = Enumerable.Range(0, 15).OrderBy(_ => random.Next()).ToArray();
            int erasures = random.Next(8), errors = random.Next(6);
            foreach (var i in positions.Take(erasures))
            {
                received[i] = elements[random.Next(16)];
            }

            foreach (var i in positions.Skip(erasures).Take(errors))
            {
                received[i] = gf.Add(received[i], elements[1 + random.Next(15)]);
            }

            var result = rs.Decode(received, positions.Take(erasures).ToArray());
            if (2 * errors + erasures <= 6)
            {
                Assert.Equal(sent, result!.Codeword);
                Assert.Equal((errors, erasures), (result.Errors, result.Erasures));
            }
            else if (result is not null)
            {
                Assert.True(rs.Code.Contains(result.Codeword));
                Assert.True(2 * result.Errors + erasures <= 6);
            }
        }
    }

    [Fact]
    public void ReedSolomonDecodingAgainstAllCodewordsOverGF7()
    {
        var rs = new ReedSolomonCode<int>(new FiniteField(7), 6, 2);
        var codewords = (from a in Enumerable.Range(0, 7) from b in Enumerable.Range(0, 7) select rs.Code.Encode([a, b])).ToList();
        var random = new Random(11);
        for (int trial = 0; trial < 500; trial++)
        {
            var received = Enumerable.Range(0, 6).Select(_ => random.Next(7)).ToArray();
            var near = codewords.Where(c => c.Where((x, i) => x != received[i]).Count() <= 2).ToList();
            var result = rs.Decode(received);
            if (near.Count == 0)
            {
                Assert.Null(result);
            }
            else
            {
                Assert.Equal(Assert.Single(near), result!.Codeword);
            }
        }
    }

    [Theory]
    [InlineData("crc32", 0xCBF43926UL)]
    [InlineData("crc16", 0x29B1UL)]
    [InlineData("crc8", 0xF4UL)]
    public void CrcCheckValuesAgreeWithPolynomialDivision(string name, ulong expected)
    {
        var crc = name == "crc32" ? Crc.Crc32 : name == "crc16" ? Crc.Crc16Ccitt : Crc.Crc8;
        var data = Encoding.ASCII.GetBytes("123456789");
        Assert.Equal(expected, crc.Compute(data));
        Assert.Equal(expected, ByDivision(crc, data));
    }

    [Theory]
    [InlineData(1, 1UL)]
    [InlineData(5, 0x05UL)]
    [InlineData(12, 0x80FUL)]
    [InlineData(64, 0x42F0E1EBA9EA3693UL)]
    public void CrcOfAnyWidthAgreesWithPolynomialDivision(int width, ulong polynomial)
    {
        ulong mask = ulong.MaxValue >> (64 - width);
        var random = new Random(width);
        foreach (var reflect in new[] { false, true })
        {
            var crc = new Crc(width, polynomial, mask, reflect, reflect, mask);
            var data = new byte[random.Next(1, 20)];
            random.NextBytes(data);
            Assert.Equal(ByDivision(crc, data), crc.Compute(data));
        }
    }

    // second route: (I x^L + M x^w) mod (x^w + p) on big integers as GF(2) polynomials
    private static ulong ByDivision(Crc crc, byte[] data)
    {
        BigInteger message = 0;
        foreach (var value in data)
        {
            for (int i = 0; i < 8; i++)
            {
                message = (message << 1) | ((value >> (crc.ReflectInput ? i : 7 - i)) & 1);
            }
        }

        var dividend = (new BigInteger(crc.Initial) << (8 * data.Length)) ^ (message << crc.Width);
        var divisor = (BigInteger.One << crc.Width) | crc.Polynomial;
        for (int bit = 8 * data.Length + crc.Width + 1; bit >= crc.Width; bit--)
        {
            if (!((dividend >> bit) & 1).IsZero)
            {
                dividend ^= divisor << (bit - crc.Width);
            }
        }

        var remainder = (ulong)dividend;
        if (crc.ReflectOutput)
        {
            ulong reflected = 0;
            for (int i = 0; i < crc.Width; i++)
            {
                reflected |= ((remainder >> i) & 1) << (crc.Width - 1 - i);
            }

            remainder = reflected;
        }

        return remainder ^ crc.XorOutput;
    }
}

public class CyclicCodeLimitTests
{
    [Fact]
    public void TheSplittingFieldLimitAlsoHoldsForDegreeOne()
        => Assert.Throws<ArgumentException>(() => new BchCode(65537, 2, 2));

    [Fact]
    public void CyclicCodesNeedAFiniteField()
    {
        var field = new RationalField();
        var generator = new PolynomialRing<AxiomSharp.Core.NumberSystems.Rational>(field).Create([-1, 1]);
        Assert.Throws<ArgumentException>(() => new CyclicCode<AxiomSharp.Core.NumberSystems.Rational>(field, 3, generator));
    }
}
