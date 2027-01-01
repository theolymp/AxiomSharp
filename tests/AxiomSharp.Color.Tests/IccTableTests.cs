using System.Buffers.Binary;
using System.Collections.Immutable;
using AxiomSharp.Colors;
using AxiomSharp.Core.NumberSystems;
using Xunit;

namespace AxiomSharp.Color.Tests;

public class IccTableTests
{
    private static Rational Q(long n, long d = 1) => new(n, d);

    private static ImmutableArray<ushort> Codes(params int[] values) => [.. values.Select(v => (ushort)v)];

    private static IccTableCurve Ramp8 => new([.. Enumerable.Range(0, 256).Select(i => (ushort)(i * 257))]);

    private static IccTableCurve Ramp => new(0, 65535);

    // 1 input, 1 output, 2 grid points
    private static IccLut16Data Small16()
        => new([new IccTableCurve(0, 1000, 65535)], new IccColorTable([2], 1, Codes(10, 20)), [Ramp]);

    private static IccProfile With(params IccTag[] tags)
        => new() { Header = new IccHeader { ColorSpace = "CMYK", ConnectionSpace = "Lab ", DeviceClass = "prtr" }, Tags = [.. tags] };

    private static byte[] Bytes(IccTagData data) => With(new IccTag("A2B0", data)).Write();

    // the tag of the only entry starts behind header and tag table
    private const int TagStart = 144;

    private static IccStagedLutData Staged(bool toConnection)
    {
        var identity = IccCurve.Identity;
        ImmutableArray<IccCurve> three = [identity, new IccGammaCurve(2), IccParametricCurve.Create(3, 2, Q(1, 2), Q(1, 2), Q(1, 4), Q(1, 2))];
        ImmutableArray<IccCurve> device = [identity, identity, new IccTableCurve(0, 30000, 65535), identity];
        var grid = ImmutableArray.Create(2, 2, 2, 2);
        var matrix = new IccTableMatrix(ColorMatrix.FromRows(1, 0, 0, 0, Q(1, 2), 0, 0, 0, 1), (0, Q(1, 4), 0));
        if (toConnection)
        {
            var values = ImmutableArray.CreateRange(Enumerable.Range(0, 48).Select(i => (ushort)(i * 1000)));
            return new IccLutAToBData(three, new IccColorTable(grid, 3, values), device, matrix, three);
        }

        var table = new IccColorTable([2, 2, 2], 4, [.. Enumerable.Range(0, 32).Select(i => (ushort)(i * 257))], 1);
        return new IccLutBToAData(three, table, device, matrix, three);
    }

    public static TheoryData<string> Kinds => ["mft1", "mft2", "mAB ", "mBA ", "B only"];

    private static IccLutData Make(string kind) => kind switch
    {
        "mft1" => new IccLut8Data(
            [Ramp8, Ramp8, Ramp8],
            new IccColorTable([2, 2, 2], 1, Codes(0, 257, 514, 771, 1028, 1285, 1542, 65535), 1),
            [Ramp8],
            new IccTableMatrix(ColorMatrix.FromRows(1, 0, 0, 0, 1, 0, 0, 0, Q(1, 2)))),
        "mft2" => Small16(),
        "mAB " => Staged(true),
        "mBA " => Staged(false),
        _ => new IccLutAToBData([IccCurve.Identity, IccCurve.Identity, IccCurve.Identity]),
    };

    [Theory]
    [MemberData(nameof(Kinds))]
    public void TablesAreWrittenAndReadBackByteForByte(string kind)
    {
        var table = Make(kind);
        var file = Bytes(table);
        var read = IccProfile.Read(file);
        var data = Assert.IsAssignableFrom<IccLutData>(read.Find("A2B0"));
        Assert.Equal(table.GetType(), data.GetType());
        Assert.Equal<IccTagData>(table, data);
        Assert.Equal(table.Inputs, data.Inputs);
        Assert.Equal(table.Outputs, data.Outputs);
        Assert.Equal(table.Table, data.Table);
        Assert.Equal(file, read.Write());
    }

    [Fact]
    public void TheBytesOfMft2FollowTheLayout()
    {
        var file = Bytes(Small16());
        var tag = file.AsSpan(TagStart);
        // 52 bytes of header, 3 input entries, 2 table entries, 2 output entries
        Assert.Equal(52 + (7 * 2), BinaryPrimitives.ReadInt32BigEndian(file.AsSpan(140)));
        Assert.True(tag[..4].SequenceEqual("mft2"u8));
        Assert.Equal((1, 1, 2), (tag[8], tag[9], tag[10]));
        Assert.Equal(0x10000, BinaryPrimitives.ReadInt32BigEndian(tag[12..]));
        Assert.Equal(3, BinaryPrimitives.ReadUInt16BigEndian(tag[48..]));
        Assert.Equal(2, BinaryPrimitives.ReadUInt16BigEndian(tag[50..]));
        Assert.Equal(1000, BinaryPrimitives.ReadUInt16BigEndian(tag[54..]));
        Assert.Equal(20, BinaryPrimitives.ReadUInt16BigEndian(tag[60..]));
    }

    [Fact]
    public void AForeignLayoutIsKeptByteForByte()
    {
        // mAB with B curves only, shared block layout: all three offsets name curves one behind the other, plus spare bytes
        var block = new byte[32 + 36 + 8];
        "mAB "u8.CopyTo(block);
        (block[8], block[9]) = (3, 3);
        BinaryPrimitives.WriteUInt32BigEndian(block.AsSpan(12), 32);
        for (var i = 0; i < 3; i++)
        {
            "curv"u8.CopyTo(block.AsSpan(32 + (12 * i)));
        }

        block[^1] = 7;
        var file = With(new IccTag("A2B0", new IccRawData([.. block]))).Write();
        var read = IccProfile.Read(file);
        Assert.IsType<IccLutAToBData>(read.Find("A2B0"));
        Assert.Equal(file, read.Write());
        Assert.NotEqual(Bytes(Make("B only")), file);
    }

    [Theory]
    [MemberData(nameof(Kinds))]
    public void EveryTruncationIsRefused(string kind)
    {
        var block = Bytes(Make(kind)).AsSpan(TagStart).ToArray();
        var full = BinaryPrimitives.ReadInt32BigEndian(Bytes(Make(kind)).AsSpan(140));
        for (var length = 8; length < full - 3; length++)
        {
            var cut = With(new IccTag("A2B0", new IccRawData([.. block.AsSpan(0, length)]))).Write();
            var error = Assert.Throws<IccFormatException>(() => IccProfile.Read(cut));
            Assert.Equal("A2B0", error.Tag);
        }
    }

    private static IccFormatException Damage(string kind, int at, params byte[] bytes)
    {
        var file = Bytes(Make(kind));
        bytes.CopyTo(file, TagStart + at);
        return Assert.Throws<IccFormatException>(() => IccProfile.Read(file));
    }

    [Fact]
    public void DamagedTablesNameTagAndOffset()
    {
        // 255 grid points in 15 dimensions must not be allocated
        var huge = Damage("mft2", 8, 15, 15, 255);
        Assert.Equal((TagStart + 10, "A2B0"), ((int)huge.Offset, huge.Tag));
        Assert.Equal(TagStart + 8, Damage("mft2", 8, 0).Offset);
        Assert.Equal(TagStart + 10, Damage("mft2", 10, 1).Offset);
        Assert.Equal(TagStart + 48, Damage("mft2", 48, 0, 1).Offset);
        Damage("mft2", 48, 255, 255);

        // offsets of mAB: behind the end, into the header, and two elements on top of each other
        Assert.Equal(TagStart + 12, Damage("mAB ", 12, 0, 1, 0, 0).Offset);
        Assert.Equal(TagStart + 16, Damage("mAB ", 16, 0, 0, 0, 4).Offset);
        var file = Bytes(Make("mAB "));
        var matrix = BinaryPrimitives.ReadUInt32BigEndian(file.AsSpan(TagStart + 16));
        BinaryPrimitives.WriteUInt32BigEndian(file.AsSpan(TagStart + 24), matrix - 4);
        var overlap = Assert.Throws<IccFormatException>(() => IccProfile.Read(file));
        Assert.Equal("A2B0", overlap.Tag);
        Damage("mAB ", 16, 0, 0, 0, 0); // matrix without M curves
        Damage("mBA ", 8, 16);
    }

    [Theory]
    [MemberData(nameof(Kinds))]
    public void RandomDamageGivesOnlyTheFormatException(string kind)
    {
        var file = Bytes(Make(kind));
        var random = new Random(79);
        for (var i = 0; i < 3000; i++)
        {
            var copy = (byte[])file.Clone();
            for (var k = random.Next(1, 5); k > 0; k--)
            {
                copy[TagStart + random.Next(Math.Min(copy.Length - TagStart, 200))] = (byte)random.Next(256);
            }

            try
            {
                IccProfile.Read(copy);
            }
            catch (IccFormatException)
            {
            }
        }
    }

    [Fact]
    public void ImpossibleTablesCannotBeBuilt()
    {
        Assert.Throws<ArgumentException>(() => new IccColorTable([2], 1, Codes(1)));
        Assert.Throws<ArgumentException>(() => new IccColorTable([1], 1, Codes(1)));
        Assert.Throws<ArgumentException>(() => new IccColorTable([2], 1, Codes(1, 2), 1));
        Assert.Throws<ArgumentException>(() => new IccColorTable([255, 255, 255, 255, 255], 3, Codes(1)));
        var table = new IccColorTable([2], 1, Codes(0, 65535));
        Assert.Throws<ArgumentException>(() => new IccLut16Data([], table, [Ramp]));
        Assert.Throws<ArgumentException>(() => new IccLut8Data([Ramp], table, [Ramp]));
        Assert.Throws<ArgumentException>(() => new IccLutAToBData([IccCurve.Identity], table));
        Assert.Throws<ArgumentException>(() => new IccLutAToBData(default));
        Assert.Throws<ArgumentException>(
            () => new IccLutAToBData([IccCurve.Identity], matrix: IccTableMatrix.Identity, mCurves: [IccCurve.Identity]));
    }

    [Fact]
    public void ConnectionSpaceCodes()
    {
        var w = IccProfile.ConnectionWhite;
        Rational N(int code) => Q(code, 65535);
        var white = (w.X, w.Y, w.Z);
        // version 4: L* = 100 is 0xFFFF and a* = 0 is 0x8080; version 2: 0xFF00 and 0x8000
        Assert.Equal(white, IccPcs.ToXyz(N(0xFFFF), N(0x8080), N(0x8080), IccPcsEncoding.Lab));
        Assert.Equal(white, IccPcs.ToXyz(N(0xFF00), N(0x8000), N(0x8000), IccPcsEncoding.LabLegacy));
        // the same codes read the other way are not white
        Assert.NotEqual(white, IccPcs.ToXyz(N(0xFF00), N(0x8000), N(0x8000), IccPcsEncoding.Lab));
        // 8 bits: a* = 0 is 128, the same number as 0x8080
        Assert.Equal(white, IccPcs.ToXyz(Q(255, 255), Q(128, 255), Q(128, 255), IccPcsEncoding.Lab));
        // XYZ: 0x8000 is 1
        Assert.Equal((Q(1), Q(1), Q(65535, 32768)), IccPcs.ToXyz(N(0x8000), N(0x8000), N(0xFFFF), IccPcsEncoding.Xyz));
        Assert.Equal((N(0x8000), N(0x8000), Q(1)), IccPcs.FromXyz(Q(1), Q(1), Q(3), IccPcsEncoding.Xyz));
        Assert.Equal((Q(1), Q(128, 255), Q(128, 255)), IccPcs.FromXyz(w.X, w.Y, w.Z, IccPcsEncoding.Lab));
        Assert.Equal((N(0xFF00), N(0x8000), N(0x8000)), IccPcs.FromXyz(w.X, w.Y, w.Z, IccPcsEncoding.LabLegacy));
        // black is L* = 0, a* = b* = 0
        Assert.Equal((Q(0), Q(128, 255), Q(128, 255)), IccPcs.FromXyz(Q(0), Q(0), Q(0), IccPcsEncoding.Lab));
        Assert.Throws<ArgumentOutOfRangeException>(() => IccPcs.ToXyz(0.0, 0.0, 0.0, default(IccPcsEncoding)));
    }

    [Fact]
    public void LabRoundTripsThroughXyz()
    {
        foreach (var encoding in new[] { IccPcsEncoding.Lab, IccPcsEncoding.LabLegacy })
        {
            foreach (var (l, a, b) in new[] { (0.5, 0.5, 0.5), (0.02, 0.4, 0.6), (0.9, 0.7, 0.3) })
            {
                var (x, y, z) = IccPcs.ToXyz(l, a, b, encoding);
                var back = IccPcs.FromXyz(x, y, z, encoding);
                Assert.Equal(l, back.N1, 1e-12);
                Assert.Equal(a, back.N2, 1e-12);
                Assert.Equal(b, back.N3, 1e-12);
                var exact = IccPcs.ToXyz(Rational.CreateChecked(l), Rational.CreateChecked(a), Rational.CreateChecked(b), encoding);
                Assert.Equal(x, exact.X.ToDouble(), 1e-12);
                var again = IccPcs.FromXyz(exact.X, exact.Y, exact.Z, encoding, 30);
                Assert.Equal(l, again.N1.ToDouble(), 1e-12);
                Assert.Equal(b, again.N3.ToDouble(), 1e-12);
            }
        }
    }
}
