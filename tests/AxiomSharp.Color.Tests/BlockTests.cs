using AxiomSharp.Colors;

namespace AxiomSharp.Color.Tests;

public class BlockTests
{
    private static readonly byte[] Bytes = [.. Enumerable.Range(0, 1028).Select(i => (byte)(i * 37))];

    [Fact]
    public void TransferMatchesTheScalarPathAndReturnsEveryByte()
    {
        var all = Enumerable.Range(0, 256).Select(i => (byte)i).ToArray();
        var linear = new float[256];
        var precise = new double[256];
        var back = new byte[256];
        ColorBlocks.SrgbToLinear(all, linear);
        ColorBlocks.SrgbToLinear(all, precise);
        ColorBlocks.LinearToSrgb(linear, back);
        Assert.Equal(all, back);
        Assert.Equal(SrgbTransfer.ToLinear(128 / 255.0), precise[128]);
        ColorBlocks.LinearToSrgb([-1f, 2f], back.AsSpan(0, 2));
        Assert.Equal((0, 255), (back[0], back[1]));
        Assert.Throws<ArgumentException>(() => ColorBlocks.LinearToSrgb([float.NaN], new byte[1]));
        Assert.Throws<ArgumentException>(() => ColorBlocks.SrgbToLinear(all, new float[3]));
    }

    [Fact]
    public void ReorderMatchesPacking()
    {
        var pixels = Enumerable.Range(0, 35).Select(i => (uint)i * 0x9E3779B1u).ToArray();
        var result = new uint[pixels.Length];
        foreach (var from in Enum.GetValues<PixelOrder>())
        {
            foreach (var to in Enum.GetValues<PixelOrder>())
            {
                ColorBlocks.Reorder(pixels, from, result, to);
                Assert.Equal(pixels.Select(p => PixelPacking.Pack(PixelPacking.Unpack(p, from), to)), result);
            }
        }

        Assert.Throws<ArgumentOutOfRangeException>(() => ColorBlocks.Reorder(pixels, (PixelOrder)9, result, PixelOrder.Rgba));
    }

    [Fact]
    public void PremultiplyMatchesTheScalarPathAlsoInPlace()
    {
        var data = Bytes.ToArray();
        ColorBlocks.PremultiplyRgbaBytes(data, data);
        for (var i = 0; i < data.Length; i += 4)
        {
            var expected = PremultipliedAlpha.Premultiply(new Rgba32(Bytes[i], Bytes[i + 1], Bytes[i + 2], Bytes[i + 3]));
            Assert.Equal(expected, new Rgba32(data[i], data[i + 1], data[i + 2], data[i + 3]));
        }

        Assert.Throws<ArgumentException>(() => ColorBlocks.PremultiplyRgbaBytes(new byte[5], new byte[5]));
    }

    [Fact]
    public void OklabBlocksDoNotAllocate()
    {
        var source = new Srgb<float>[64];
        Array.Fill(source, new Srgb<float>(0.4f, 0.2f, 0.6f));
        var lab = new Oklab<float>[64];
        var back = new Srgb<float>[64];
        ColorBlocks.ToOklab(source, lab);
        ColorBlocks.ToSrgb(lab, back);
        Assert.Equal(source[0].ToOklab(), lab[63]);
        Assert.Equal(0.4f, back[63].R, 1e-5f);

        var before = GC.GetAllocatedBytesForCurrentThread();
        ColorBlocks.ToOklab(source, lab);
        ColorBlocks.ToSrgb(lab, back);
        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
    }
}
