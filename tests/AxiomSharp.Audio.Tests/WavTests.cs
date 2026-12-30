using System.Buffers.Binary;
using System.Text;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Streaming;
using AxiomSharp.TestSupport;

namespace AxiomSharp.Audio.Tests;

public class WavTests
{
    private static byte[] Chunk(string id, byte[] body, bool pad = true, uint? size = null)
    {
        var head = new byte[8];
        Encoding.ASCII.GetBytes(id, head);
        BinaryPrimitives.WriteUInt32LittleEndian(head.AsSpan(4), size ?? (uint)body.Length);
        return [.. head, .. body, .. new byte[pad ? body.Length & 1 : 0]];
    }

    private static byte[] File(string riff, params byte[][] chunks)
    {
        byte[] body = [.. "WAVE"u8, .. chunks.SelectMany(c => c)];
        return Chunk(riff, body, false);
    }

    private static byte[] Fmt(int tag = 1, int channels = 1, int rate = 8000, int bits = 16, int? align = null)
    {
        var b = new byte[16];
        BinaryPrimitives.WriteUInt16LittleEndian(b, (ushort)tag);
        BinaryPrimitives.WriteUInt16LittleEndian(b.AsSpan(2), (ushort)channels);
        BinaryPrimitives.WriteUInt32LittleEndian(b.AsSpan(4), (uint)rate);
        BinaryPrimitives.WriteUInt16LittleEndian(b.AsSpan(12), (ushort)(align ?? channels * bits / 8));
        BinaryPrimitives.WriteUInt16LittleEndian(b.AsSpan(14), (ushort)bits);
        return Chunk("fmt ", b);
    }

    private static AudioBuffer<double> Ramp(int channels, int frames) =>
        AudioBuffer<double>.Create(48000, channels == 1 ? ChannelLayout.Mono : channels == 2 ? ChannelLayout.Stereo : ChannelLayout.Surround51,
            frames, (c, s) =>
            {
                for (int n = 0; n < s.Length; n++)
                {
                    s[n] = (n * 7 + c * 3) % 64 / 64.0 - 0.5;
                }
            });

    private static void AssertSame(AudioBuffer<double> a, AudioBuffer<double> b)
    {
        Assert.Equal(a.Channels, b.Channels);
        Assert.Equal(a.Frames, b.Frames);
        Assert.Equal(a.SampleRate, b.SampleRate);
        for (int c = 0; c < a.Channels; c++)
        {
            Assert.Equal(a[c].ToArray(), b[c].ToArray());
        }
    }

    [Theory]
    [InlineData(SampleFormat.UInt8)]
    [InlineData(SampleFormat.Int16)]
    [InlineData(SampleFormat.Int24)]
    [InlineData(SampleFormat.Int32)]
    [InlineData(SampleFormat.Float32)]
    [InlineData(SampleFormat.Float64)]
    public void EveryFormatRoundTrips(SampleFormat format)
    {
        // multiples of 1/64 are exact in every format
        foreach (int channels in new[] { 1, 2, 6 })
        {
            var audio = Ramp(channels, 5001);
            var bytes = Wav.ToBytes(audio, format);
            Assert.Equal(0, bytes.Length % 2);
            Assert.Equal(bytes.Length - 8, BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(4)));
            int fact = bytes.AsSpan().IndexOf("fact"u8);
            Assert.Equal(format is SampleFormat.Float32 or SampleFormat.Float64, fact >= 0);
            if (fact >= 0)
            {
                Assert.Equal(5001, BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(fact + 8)));
            }

            var read = Wav.Read<double>(bytes);
            AssertSame(audio, read);
            Assert.Equal(channels == 6 ? 0x3Fu : channels == 2 ? 3u : 4u, read.Layout.SpeakerMask);
        }
    }

    // The body of 17 bytes is followed by a padding byte that the size does not count; the data chunk starts behind it.
    [Fact]
    public void ReadsAFormatChunkOfOddLength()
    {
        var file = File("RIFF", Chunk("fmt ", [.. Fmt().AsSpan(8, 16), 0]), Chunk("data", [0, 0x40, 0, 0x80]));
        using var reader = WavReader.Open(new MemoryStream(file));
        var values = new int[2];
        Assert.Equal(2, reader.ReadPcm(values));
        Assert.Equal([16384, -32768], values);
    }

    [Fact]
    public void ReadsAHandBuiltFileWithUnknownOddChunks()
    {
        var file = File("RIFF", Chunk("LIST", [1, 2, 3]), Fmt(), Chunk("note", [9]), Chunk("data", [0, 0x40, 0, 0x80, 0xFF, 0x7F]));
        using var reader = WavReader.Open(new MemoryStream(file));
        Assert.Equal((3L, (Rational)8000, SampleFormat.Int16, false), (reader.Frames, reader.SampleRate, reader.Format, reader.IsExtensible));
        var values = new int[3];
        Assert.Equal(3, reader.ReadPcm(values));
        Assert.Equal([16384, -32768, 32767], values);
        Assert.Equal(0, reader.ReadPcm(values));

        var pcm = Wav.ReadPcm(new MemoryStream(file));
        Assert.Equal(new Rational(32767, 32768), pcm[0, 2]);
        Assert.Equal(new Rational(3, 8000), pcm.Duration);
        Assert.Equal(new Rational(1, 2), pcm.ToSequence()[0]);
        using var copy = new MemoryStream();
        Wav.Write(copy, pcm);
        Assert.Equal(pcm.Values(0).ToArray(), Wav.ReadPcm(new MemoryStream(copy.ToArray())).Values(0).ToArray());
    }

    [Fact]
    public void ExtensibleFormatsCarryTheSpeakerMask()
    {
        var bytes = Wav.ToBytes(Ramp(6, 10), SampleFormat.Int24);
        using var reader = WavReader.Open(new MemoryStream(bytes));
        Assert.True(reader.IsExtensible);
        Assert.Equal(ChannelLayout.Surround51, reader.Layout);
    }

    [Theory]
    [InlineData(SampleFormat.Int24)]
    [InlineData(SampleFormat.Float32)]
    public void Rf64FilesRoundTrip(SampleFormat format)
    {
        var audio = Ramp(1, 101);
        using var stream = new MemoryStream();
        Wav.Write(stream, audio, format, Rf64Mode.Always);
        var bytes = stream.ToArray();
        Assert.Equal("RF64", Encoding.ASCII.GetString(bytes, 0, 4));
        Assert.Equal(uint.MaxValue, BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(4)));
        using var reader = WavReader.Open(new MemoryStream(bytes));
        Assert.True(reader.IsRf64);
        AssertSame(audio, reader.ReadAll<double>());
    }

    [Fact]
    public void AutoSwitchesToRf64BeyondTheRiffLimit()
    {
        var block = new float[1000];
        using var stream = new MemoryStream();
        using (var writer = new WavWriter(stream, SampleFormat.Int16, 8000, ChannelLayout.Mono, leaveOpen: true))
        {
            writer.RiffLimit = 1500;
            writer.Write<float>(block);
        }

        using var reader = WavReader.Open(new MemoryStream(stream.ToArray()));
        Assert.True(reader.IsRf64);
        Assert.Equal(1000, reader.Frames);

        using var plain = new WavWriter(new MemoryStream(), SampleFormat.Int16, 8000, ChannelLayout.Mono, rf64: Rf64Mode.Never);
        plain.RiffLimit = 1500;
        Assert.Throws<InvalidOperationException>(() => plain.Write<float>(block));
    }

    private sealed class ForwardOnly(Stream inner) : Stream
    {
        public override bool CanRead => inner.CanRead;
        public override bool CanSeek => false;
        public override bool CanWrite => inner.CanWrite;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
        public override void Flush() => inner.Flush();
        public override int Read(byte[] buffer, int offset, int count) => inner.Read(buffer, offset, Math.Min(count, 7));
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => inner.Write(buffer, offset, count);
    }

    [Fact]
    public async Task StreamsThatCannotSeekWorkSynchronouslyAndAsynchronously()
    {
        var audio = Ramp(2, 3000);
        using var memory = new MemoryStream();
        Assert.Throws<ArgumentException>(() => new WavWriter(new ForwardOnly(memory), SampleFormat.Float32, 48000, ChannelLayout.Stereo));
        var interleaved = new double[6000];
        audio.CopyInterleaved(interleaved);
        await using (var writer = new WavWriter(new ForwardOnly(memory), SampleFormat.Float32, 48000, ChannelLayout.Stereo, frames: 3000))
        {
            await writer.WriteAsync<double>(interleaved.AsMemory(0, 100));
            writer.Write<double>(interleaved.AsSpan(100));
        }

        var bytes = memory.ToArray();
        AssertSame(audio, Wav.Read<double>(new ForwardOnly(new MemoryStream(bytes))));
        AssertSame(audio, await Wav.ReadAsync<double>(new ForwardOnly(new MemoryStream(bytes))));
        AssertSame(audio, Wav.Read<double>(bytes.AsSpan()));
    }

    [Theory]
    [InlineData(16000)]
    [InlineData(40000)] // more than one block of the reader
    public async Task AnOpenDataSizeReadsToTheEndOfTheStream(int frames)
    {
        // 16-bit mono 1, 2, 3, ... and one byte of a frame that was not finished
        var body = new byte[2 * frames + 1];
        for (int n = 0; n < frames; n++)
        {
            BinaryPrimitives.WriteInt16LittleEndian(body.AsSpan(2 * n), (short)(n + 1));
        }

        var file = File("RIFF", Fmt(), Chunk("data", body, false, uint.MaxValue));
        using var known = WavReader.Open(new MemoryStream(file));
        using var unknown = WavReader.Open(new ForwardOnly(new MemoryStream(file)));
        Assert.Equal(((long?)frames, null), (known.Frames, unknown.Frames));

        var pcm = Wav.ReadPcm(new ForwardOnly(new MemoryStream(file)));
        Assert.Equal((frames, 1, (short)frames), (pcm.Frames, pcm.Values(0)[0], pcm.Values(0)[^1]));
        var expected = pcm.ToBuffer<double>();
        AssertSame(expected, known.ReadAll<double>());
        AssertSame(expected, unknown.ReadAll<double>());
        AssertSame(expected, await Wav.ReadAsync<double>(new ForwardOnly(new MemoryStream(file))));
    }

    [Fact]
    public void HostileHeadersAreRejected()
    {
        byte[] data = Chunk("data", new byte[4]);
        byte[][] files =
        [
            [1, 2, 3],
            File("RIFX", Fmt(), data),
            File("RIFF", data, Fmt()),
            File("RIFF", Fmt()),
            File("RIFF", Fmt(), Chunk("data", new byte[4], size: 4_000_000_000)),
            File("RIFF", Fmt(), Chunk("data", new byte[3])),
            File("RIFF", Fmt(channels: 0), data),
            File("RIFF", Fmt(channels: 60000, bits: 8, align: 60000), data),
            File("RIFF", Fmt(rate: 0), data),
            File("RIFF", Fmt(align: 0), data),
            File("RIFF", Fmt(bits: 0), data),
            File("RIFF", Fmt(tag: 85), data),
            File("RIFF", Fmt(tag: 0xFFFE), data),
            File("RIFF", Fmt(), Fmt(), data),
            File("RIFF", Chunk("junk", [1], size: uint.MaxValue)),
            File("RF64", Fmt(), Chunk("data", new byte[4], size: uint.MaxValue)),
            File("RF64", Chunk("ds64", new byte[8]), Fmt(), data),
            File("RF64", Chunk("ds64", [.. new byte[8], 0, 0, 0, 0, 0, 0, 0, 0x80, .. new byte[8]]), Fmt(), data),
        ];
        foreach (var file in files)
        {
            Assert.Throws<InvalidDataException>(() => WavReader.Open(new MemoryStream(file)));
        }
    }

    [Fact]
    public void DamagedFilesRaiseOnlyInvalidData()
    {
        var good = Wav.ToBytes(Ramp(2, 20), SampleFormat.Int24);
        var random = new Random(5);
        for (int i = 0; i < 4000; i++)
        {
            var bad = good[..(i < good.Length ? i : good.Length)];
            for (int k = random.Next(1, 4); i >= good.Length && k > 0; k--)
            {
                bad[random.Next(60)] = (byte)random.Next(256);
            }

            foreach (var stream in new Stream[] { new MemoryStream(bad), new ForwardOnly(new MemoryStream(bad)) })
            {
                var error = Record.Exception(() => Wav.Read<float>(stream));
                Assert.True(error is null or InvalidDataException, $"{i}: {error}");
            }
        }
    }

    [Fact]
    public void ADeclaredSizeDoesNotAllocateOnAStreamThatCannotSeek()
    {
        var file = File("RIFF", Fmt(), Chunk("data", new byte[4], size: 4_000_000_000));
        long before = GC.GetAllocatedBytesForCurrentThread();
        Assert.Throws<InvalidDataException>(() => Wav.Read<float>(new ForwardOnly(new MemoryStream(file))));
        Assert.InRange(GC.GetAllocatedBytesForCurrentThread() - before, 0, 1_000_000);
    }

    [Fact]
    public void StreamingDoesNotAllocatePerBlock()
    {
        // long enough that every measurement reads data
        var bytes = Wav.ToBytes(Ramp(2, 120000), SampleFormat.Int24);
        using var reader = WavReader.Open(new MemoryStream(bytes));
        using var target = new MemoryStream(new byte[1 << 20]);
        using var writer = new WavWriter(target, SampleFormat.Int16, 48000, ChannelLayout.Stereo);
        var block = new float[2000];
        var values = new int[2000];
        Pump(5);
        Assert.Equal(0, Allocated.Bytes(() => Pump(5)));

        void Pump(int blocks)
        {
            for (int i = 0; i < blocks; i++)
            {
                reader.Read(block);
                writer.Write<float>(block);
                reader.ReadPcm(values);
            }
        }
    }

    [Fact]
    public void WriterChecksItsArguments()
    {
        using var writer = new WavWriter(new MemoryStream(), SampleFormat.Int16, 8000, ChannelLayout.Stereo);
        Assert.Throws<ArgumentException>(() => writer.Write<float>(new float[3]));
        Assert.Throws<ArgumentOutOfRangeException>(() => writer.WritePcm([40000, 0]));
        Assert.Throws<ArgumentException>(() => writer.Write(Ramp(1, 2)));
        Assert.Throws<ArgumentException>(() => Wav.ToBytes(AudioBuffer<float>.Create(new Rational(1, 2), ChannelLayout.Mono, 1)));
    }

    private static byte[] Aiff(string type, int bits, string compression, byte[] samples, int frames)
    {
        byte[] Big(string id, byte[] body)
        {
            var head = new byte[8];
            Encoding.ASCII.GetBytes(id, head);
            BinaryPrimitives.WriteUInt32BigEndian(head.AsSpan(4), (uint)body.Length);
            return [.. head, .. body, .. new byte[body.Length & 1]];
        }

        // 44100 = 0xAC44, as an 80-bit float: exponent 16383 + 15, mantissa left-justified
        byte[] common = [0, 1, 0, 0, 0, (byte)frames, 0, (byte)bits, 0x40, 0x0E, 0xAC, 0x44, 0, 0, 0, 0, 0, 0];
        if (type == "AIFC")
        {
            common = [.. common, .. Encoding.ASCII.GetBytes(compression)];
        }

        byte[] body = [.. Encoding.ASCII.GetBytes(type), .. Big("COMM", common), .. Big("SSND", [.. new byte[8], .. samples])];
        return Big("FORM", body);
    }

    [Fact]
    public void ReadsAiffAndAifc()
    {
        using var reader = AiffReader.Open(new MemoryStream(Aiff("AIFF", 16, "", [0x40, 0, 0x80, 0], 2)));
        Assert.Equal(((Rational)44100, 2L), (reader.SampleRate, reader.Frames));
        Assert.Equal([0.5f, -1f], reader.ReadAll<float>()[0].ToArray());
        using var little = AiffReader.Open(new MemoryStream(Aiff("AIFC", 16, "sowt", [0, 0x40], 1)));
        Assert.Equal(0.5f, little.ReadAll<float>()[0][0]);
        using var bytes = AiffReader.Open(new MemoryStream(Aiff("AIFF", 8, "", [0x40, 0x80], 2)));
        var values = new int[2];
        bytes.ReadPcm(values);
        Assert.Equal([64, -128], values);
        Assert.Throws<InvalidDataException>(() => AiffReader.Open(new MemoryStream(Aiff("AIFF", 16, "", [0, 0], 2))));
        Assert.Throws<InvalidDataException>(() => AiffReader.Open(new MemoryStream(Aiff("AIFC", 16, "ima4", [0, 0], 1))));
    }
}
