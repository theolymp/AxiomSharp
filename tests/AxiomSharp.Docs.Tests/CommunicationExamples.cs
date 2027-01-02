using AxiomSharp.AlgebraicStructures;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Statistics;
using AxiomSharp.Visualization;

namespace AxiomSharp.Docs.Tests;

public class CommunicationExamples
{
    [Fact]
    public void SourceCoding()
    {
        #region SourceCoding
        var source = DiscreteSource.Of(('a', new Rational(2, 5)), ('b', new Rational(3, 10)),
            ('c', new Rational(1, 5)), ('d', new Rational(1, 10)));
        var huffman = source.Huffman();
        var mean = huffman.MeanLength;                      // 19/10 digits per symbol
        var entropy = source.Entropy();                     // exact; source.EntropyValue(30) has digits
        var bits = huffman.Encode("abad");                  // and huffman.Decode(bits) gives the message back
        var ternary = source.Huffman(radix: 3);
        var interval = source.Arithmetic("abad");           // interval.Low, interval.Width, interval.Word
        var ambiguous = CodeWordLists.UniquelyDecodable(
            CodeWord.Parse("0"), CodeWord.Parse("01"), CodeWord.Parse("10"));
        var counterexample = ambiguous.Counterexample;      // 010 = 0|10 = 01|0
        #endregion

        Assert.Equal(new Rational(19, 10), mean);
        Assert.Equal("abad", string.Concat(huffman.Decode(bits)));
        Assert.Equal("abad", string.Concat(source.ArithmeticDecode(interval.Word, 4)));
        // 2/5 * 3/10 * 2/5 * 1/10
        Assert.Equal(new Rational(3, 625), interval.Width);
        // with one unused leaf the two least probable symbols are merged first: word lengths 1, 1, 2, 2
        Assert.Equal(new Rational(13, 10), ternary.MeanLength);
        Assert.Equal(Decodability.Ambiguous, ambiguous.Status);
        Assert.Equal("010", counterexample.ToString());
        Assert.NotNull(entropy);
    }

    [Fact]
    public void Dictionaries()
    {
        #region DictionaryCompression
        var text = "abracadabra abracadabra";
        var tokens = Lz77.Compress(text);                   // (distance, length, next symbol)
        var phrases = Lz78.Compress(text);                  // (phrase number, next symbol)
        var codes = Lzw.Compress(text, "abcdr ");           // dictionary numbers over this alphabet
        var back = Lz77.Decompress<char>(tokens.AsSpan());
        #endregion

        Assert.Equal(text, string.Concat(back));
        Assert.Equal(text, string.Concat(Lz78.Decompress<char>(phrases.AsSpan())));
        Assert.Equal(text, string.Concat(Lzw.Decompress<char>(codes.AsSpan(), "abcdr ")));
        Assert.True(tokens.Length < text.Length / 2);
    }

    [Fact]
    public void Convolutional()
    {
        #region ConvolutionalCode
        var code = ConvolutionalCode.Of([0, 1, 2], [0, 2]);   // 1 + D + D^2 and 1 + D^2
        var free = code.FreeDistance;                          // 5
        var weights = code.TransferFunction();                 // W^5 / (1 - 2W)
        var sent = code.Encode([1, 0, 1, 1]);
        var received = sent.ToArray();
        received[1] ^= 1;
        received[6] ^= 1;
        var decoded = code.Decode(received);                   // message 1011, decoded.Metric == 2
        var other = decoded.Survivor(step: 3, state: 1);       // the surviving path into another state
        var soft = code.DecodeSoft<Rational>([.. sent.Select(c => (Rational)(1 - 2 * c))]);
        var trellis = CommunicationPlots.Trellis(code, decoded);   // SVG
        #endregion

        Assert.Equal(5, free);
        Assert.Equal([1, 0, 1, 1], decoded.Message.ToArray());
        Assert.Equal(2, decoded.Metric);
        Assert.Equal(4, other.Length);
        Assert.Equal([1, 0, 1, 1], soft.Message.ToArray());
        Assert.Equal(new System.Numerics.BigInteger(4), weights.Spectrum(7)[7]);
        Assert.StartsWith("<svg", trellis);
    }

    [Fact]
    public void Ldpc()
    {
        #region Ldpc
        var code = LdpcCode.ArrayCode(11, columnWeight: 3, rowWeight: 6);
        var rate = code.Rate;                       // exact, from the rank over GF(2)
        var girth = code.Girth;                     // 6: no cycles of length 4
        var word = code.Encode(new int[code.Dimension]);
        var received = word.ToArray();
        received[7] ^= 1;
        var flipped = code.BitFlip(received);       // LdpcStatus.Decoded
        var belief = code.SumProduct(received, new Rational(1, 20));
        #endregion

        Assert.Equal(6, girth);
        // three block rows with one common sum each lose two of the 33 checks: rank 31, dimension 35
        Assert.Equal(new Rational(35, 66), rate);
        Assert.Equal(LdpcStatus.Decoded, flipped.Status);
        Assert.Equal(word.ToArray(), belief.Word.ToArray());
    }

    [Fact]
    public void Modulation()
    {
        #region Modulation
        var qam = Constellation.SquareQam(16);
        var energy = qam.MeanEnergy;                        // 10
        var distance = qam.MinimumDistance;                 // 2
        var ratio = SignalToNoise.PerBitDecibels(10);       // Eb/N0 = 10 dB
        var errors = qam.BitErrorRate(ratio);               // Value, Kind = Exact, Formula in erfc
        var psk = Constellation.PhaseShift(8).SymbolErrorRate(ratio);   // Kind = UpperBound
        var link = LinkBudget.Of(1, 1_000_000, 290, PowerRatio.Decibels(-120));   // W, Hz, K
        var noise = link.NoisePower;                        // k T B, exact
        var capacity = link.Capacity;                       // B log2(1 + S/N)
        var pulse = new RaisedCosine(1, new Rational(1, 4));
        var eye = EyeDiagram.Of(pulse, [.. Enumerable.Range(0, 40).Select(i => (Rational)(i % 3 == 0 ? 1 : -1))]);
        var cloud = CommunicationPlots.Scatter(qam, ratio);
        var curves = CommunicationPlots.ErrorRates([Constellation.Bpsk, qam]);
        var picture = CommunicationPlots.Eye(eye);
        var tree = CommunicationPlots.Tree(DiscreteSource.Of(Rational.Half, new Rational(1, 4), new Rational(1, 4)).Huffman());
        #endregion

        Assert.Equal("10", energy.ToString());
        Assert.Equal("2", distance.ToString());
        Assert.Equal(ErrorRateKind.Exact, errors.Kind);
        Assert.Equal(ErrorRateKind.UpperBound, psk.Kind);
        // 1.380649e-23 J/K * 290 K * 1 MHz
        Assert.Equal(new Rational(40038821, 1) / Rational.Pow(10, 22), noise);
        Assert.NotNull(capacity);
        Assert.Equal(2, eye.Opening(), 1e-9);
        Assert.Contains("<polyline", cloud.ToSvg() + curves.ToSvg() + picture.ToSvg());
        Assert.StartsWith("<svg", tree);
    }
}
