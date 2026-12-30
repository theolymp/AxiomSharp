using System.Buffers.Binary;
using System.Numerics;
using System.Numerics.Tensors;
using System.Runtime.InteropServices;

namespace AxiomSharp.Streaming;

/// <summary>
/// Conversions between stored samples and floating-point samples with full scale $[-1, 1)$, on spans owned by the caller and
/// without allocation. A $b$-bit integer $v$ stands for $v / 2^{b-1}$ (8 bit: the byte minus 128). The other way the value is
/// multiplied by $2^{b-1}$, rounded to the nearest integer with ties upwards, $\lfloor v + 1/2 \rfloor$, and saturated to
/// $[-2^{b-1}, 2^{b-1} - 1]$: the rule of a $b$-bit mid-tread quantiser, applied to the exact binary value. Infinities saturate,
/// NaN has no integer value and throws. Dither is off unless a <see cref="Dither"/> is passed. Floating-point formats pass every value unchanged, apart from the rounding to nearest of
/// <see cref="double"/> to <see cref="float"/>.
/// </summary>
/// <example><code>
/// SampleConvert.ToInt16&lt;float&gt;(block, pcm);        // 1.0f -> 32767
/// SampleConvert.FromInt16&lt;float&gt;(pcm, block);
/// </code></example>
public static class SampleConvert
{
    /// <summary>The number of bytes of one sample.</summary>
    public static int BytesPerSample(SampleFormat format) => format switch
    {
        SampleFormat.UInt8 => 1,
        SampleFormat.Int16 => 2,
        SampleFormat.Int24 => 3,
        SampleFormat.Int32 or SampleFormat.Float32 => 4,
        SampleFormat.Float64 => 8,
        _ => throw new ArgumentOutOfRangeException(nameof(format), format, "Unknown sample format."),
    };

    /// <summary>True for the integer formats.</summary>
    public static bool IsInteger(SampleFormat format) => BytesPerSample(format) > 0 && format <= SampleFormat.Int32;

    /// <summary>Unsigned 8-bit samples to floating point.</summary>
    public static void FromUInt8<T>(ReadOnlySpan<byte> source, Span<T> destination)
        where T : unmanaged, IBinaryFloatingPointIeee754<T>
    {
        destination = Room(source.Length, destination);
        var scale = T.CreateTruncating(1.0 / 128);
        for (int i = 0; i < source.Length; i++)
        {
            destination[i] = T.CreateTruncating(FromOffset(source[i])) * scale;
        }
    }

    /// <summary>16-bit samples to floating point.</summary>
    public static void FromInt16<T>(ReadOnlySpan<short> source, Span<T> destination)
        where T : unmanaged, IBinaryFloatingPointIeee754<T>
    {
        destination = Room(source.Length, destination);
        TensorPrimitives.ConvertTruncating(source, destination);
        TensorPrimitives.Multiply(destination, T.CreateTruncating(1.0 / 32768), destination);
    }

    /// <summary>Packed little-endian 24-bit samples (three bytes each) to floating point.</summary>
    public static void FromInt24<T>(ReadOnlySpan<byte> source, Span<T> destination)
        where T : unmanaged, IBinaryFloatingPointIeee754<T>
    {
        destination = Room(Whole(source.Length, 3), destination);
        var scale = T.CreateTruncating(1.0 / 8388608);
        for (int i = 0; i < destination.Length; i++)
        {
            destination[i] = T.CreateTruncating(Read24(source[(3 * i)..], false)) * scale;
        }
    }

    /// <summary>32-bit samples to floating point (rounded to nearest for <see cref="float"/>).</summary>
    public static void FromInt32<T>(ReadOnlySpan<int> source, Span<T> destination)
        where T : unmanaged, IBinaryFloatingPointIeee754<T>
    {
        destination = Room(source.Length, destination);
        TensorPrimitives.ConvertTruncating(source, destination);
        TensorPrimitives.Multiply(destination, T.CreateTruncating(1.0 / 2147483648), destination);
    }

    /// <summary><see cref="float"/> samples to another floating-point type.</summary>
    public static void FromSingle<T>(ReadOnlySpan<float> source, Span<T> destination)
        where T : unmanaged, IBinaryFloatingPointIeee754<T>
    {
        destination = Room(source.Length, destination);
        TensorPrimitives.ConvertTruncating(source, destination);
    }

    /// <summary><see cref="double"/> samples to another floating-point type.</summary>
    public static void FromDouble<T>(ReadOnlySpan<double> source, Span<T> destination)
        where T : unmanaged, IBinaryFloatingPointIeee754<T>
    {
        destination = Room(source.Length, destination);
        TensorPrimitives.ConvertTruncating(source, destination);
    }

    /// <summary>Floating point to <see cref="float"/>.</summary>
    public static void ToSingle<T>(ReadOnlySpan<T> source, Span<float> destination)
        where T : unmanaged, IBinaryFloatingPointIeee754<T>
    {
        destination = Room(source.Length, destination);
        TensorPrimitives.ConvertTruncating(source, destination);
    }

    /// <summary>Floating point to <see cref="double"/>.</summary>
    public static void ToDouble<T>(ReadOnlySpan<T> source, Span<double> destination)
        where T : unmanaged, IBinaryFloatingPointIeee754<T>
    {
        destination = Room(source.Length, destination);
        TensorPrimitives.ConvertTruncating(source, destination);
    }

    /// <summary>Floating point to unsigned 8-bit samples.</summary>
    public static void ToUInt8<T>(ReadOnlySpan<T> source, Span<byte> destination)
        where T : unmanaged, IBinaryFloatingPointIeee754<T>
    {
        destination = Room(source.Length, destination);
        for (int i = 0; i < source.Length; i++)
        {
            destination[i] = ToOffset(Quantize(source[i], 128));
        }
    }

    /// <summary>Floating point to 16-bit samples.</summary>
    public static void ToInt16<T>(ReadOnlySpan<T> source, Span<short> destination)
        where T : unmanaged, IBinaryFloatingPointIeee754<T>
    {
        destination = Room(source.Length, destination);
        int i = 0;
        if (typeof(T) == typeof(float) && Vector.IsHardwareAccelerated)
        {
            i = ToInt16Vectorized(MemoryMarshal.Cast<T, float>(source), destination);
        }

        for (; i < source.Length; i++)
        {
            destination[i] = (short)Quantize(source[i], 32768);
        }
    }

    // two float vectors make one short vector; scaling and x - floor(x) are exact in single precision
    private static int ToInt16Vectorized(ReadOnlySpan<float> source, Span<short> destination)
    {
        int width = Vector<float>.Count, i = 0;
        for (; i <= source.Length - 2 * width; i += 2 * width)
        {
            var a = new Vector<float>(source[i..]);
            var b = new Vector<float>(source[(i + width)..]);
            if (!Vector.EqualsAll(a, a) || !Vector.EqualsAll(b, b))
            {
                throw new ArgumentException("NaN has no integer sample value.", nameof(source));
            }

            Vector.Narrow(Round(a), Round(b)).CopyTo(destination[i..]);
        }

        return i;

        static Vector<int> Round(Vector<float> x)
        {
            var v = Vector.Min(Vector.Max(x * 32768f, new Vector<float>(-32768f)), new Vector<float>(32767f));
            var floor = Vector.Floor(v);
            var up = Vector.ConditionalSelect(Vector.GreaterThanOrEqual(v - floor, new Vector<float>(0.5f)), Vector<float>.One, Vector<float>.Zero);
            return Vector.ConvertToInt32(floor + up);
        }
    }

    /// <summary>Floating point to packed little-endian 24-bit samples.</summary>
    public static void ToInt24<T>(ReadOnlySpan<T> source, Span<byte> destination)
        where T : unmanaged, IBinaryFloatingPointIeee754<T>
    {
        destination = Room(checked(3 * source.Length), destination);
        for (int i = 0; i < source.Length; i++)
        {
            Write24(destination[(3 * i)..], Quantize(source[i], 8388608));
        }
    }

    /// <summary>Floating point to 32-bit samples.</summary>
    public static void ToInt32<T>(ReadOnlySpan<T> source, Span<int> destination)
        where T : unmanaged, IBinaryFloatingPointIeee754<T>
    {
        destination = Room(source.Length, destination);
        for (int i = 0; i < source.Length; i++)
        {
            destination[i] = Quantize(source[i], 2147483648);
        }
    }

    /// <summary>
    /// Stored bytes of the given format to floating point. The length of the source must be a whole number of samples; the
    /// destination receives one value per sample.
    /// </summary>
    public static void Decode<T>(ReadOnlySpan<byte> source, SampleFormat format, Span<T> destination, bool bigEndian = false)
        where T : unmanaged, IBinaryFloatingPointIeee754<T>
    {
        int size = BytesPerSample(format);
        destination = Room(Whole(source.Length, size), destination);
        if (format == SampleFormat.UInt8)
        {
            FromUInt8(source, destination);
        }
        else if (bigEndian != BitConverter.IsLittleEndian && format != SampleFormat.Int24)
        {
            // stored in the byte order of the machine: reinterpret
            switch (format)
            {
                case SampleFormat.Int16:
                    FromInt16(MemoryMarshal.Cast<byte, short>(source), destination);
                    break;
                case SampleFormat.Int32:
                    FromInt32(MemoryMarshal.Cast<byte, int>(source), destination);
                    break;
                case SampleFormat.Float32:
                    FromSingle(MemoryMarshal.Cast<byte, float>(source), destination);
                    break;
                default:
                    FromDouble(MemoryMarshal.Cast<byte, double>(source), destination);
                    break;
            }
        }
        else
        {
            for (int i = 0; i < destination.Length; i++)
            {
                var b = source[(size * i)..];
                destination[i] = format switch
                {
                    SampleFormat.Float32 => T.CreateTruncating(bigEndian ? BinaryPrimitives.ReadSingleBigEndian(b) : BinaryPrimitives.ReadSingleLittleEndian(b)),
                    SampleFormat.Float64 => T.CreateTruncating(bigEndian ? BinaryPrimitives.ReadDoubleBigEndian(b) : BinaryPrimitives.ReadDoubleLittleEndian(b)),
                    _ => T.CreateTruncating(ReadInteger(b, format, bigEndian) * Math.ScaleB(1, 1 - 8 * size)),
                };
            }
        }
    }

    /// <summary>Floating point to stored little-endian bytes of the given format.</summary>
    public static void Encode<T>(ReadOnlySpan<T> source, SampleFormat format, Span<byte> destination)
        where T : unmanaged, IBinaryFloatingPointIeee754<T>
    {
        int size = BytesPerSample(format);
        destination = Room(checked(size * source.Length), destination);
        if (format == SampleFormat.UInt8)
        {
            ToUInt8(source, destination);
        }
        else if (format == SampleFormat.Int24)
        {
            ToInt24(source, destination);
        }
        else if (BitConverter.IsLittleEndian)
        {
            switch (format)
            {
                case SampleFormat.Int16:
                    ToInt16(source, MemoryMarshal.Cast<byte, short>(destination));
                    break;
                case SampleFormat.Int32:
                    ToInt32(source, MemoryMarshal.Cast<byte, int>(destination));
                    break;
                case SampleFormat.Float32:
                    ToSingle(source, MemoryMarshal.Cast<byte, float>(destination));
                    break;
                default:
                    ToDouble(source, MemoryMarshal.Cast<byte, double>(destination));
                    break;
            }
        }
        else
        {
            throw new PlatformNotSupportedException("Encoding needs a little-endian machine.");
        }
    }

    /// <summary>Floating point to unsigned 8-bit samples with dither; null or <see cref="SignalProcessing.DitherKind.None"/> adds none.</summary>
    public static void ToUInt8<T>(ReadOnlySpan<T> source, Span<byte> destination, Dither? dither)
        where T : unmanaged, IBinaryFloatingPointIeee754<T>
    {
        if (dither is null || dither.Kind == SignalProcessing.DitherKind.None)
        {
            ToUInt8(source, destination);
            return;
        }

        destination = Room(source.Length, destination);
        for (int i = 0; i < source.Length; i++)
        {
            destination[i] = ToOffset(Quantize(source[i], 128, dither.Next()));
        }
    }

    /// <summary>Floating point to 16-bit samples with dither; null or <see cref="SignalProcessing.DitherKind.None"/> adds none.</summary>
    public static void ToInt16<T>(ReadOnlySpan<T> source, Span<short> destination, Dither? dither)
        where T : unmanaged, IBinaryFloatingPointIeee754<T>
    {
        if (dither is null || dither.Kind == SignalProcessing.DitherKind.None)
        {
            ToInt16(source, destination);
            return;
        }

        destination = Room(source.Length, destination);
        for (int i = 0; i < source.Length; i++)
        {
            destination[i] = (short)Quantize(source[i], 32768, dither.Next());
        }
    }

    /// <summary>Floating point to packed 24-bit samples with dither; null or <see cref="SignalProcessing.DitherKind.None"/> adds none.</summary>
    public static void ToInt24<T>(ReadOnlySpan<T> source, Span<byte> destination, Dither? dither)
        where T : unmanaged, IBinaryFloatingPointIeee754<T>
    {
        if (dither is null || dither.Kind == SignalProcessing.DitherKind.None)
        {
            ToInt24(source, destination);
            return;
        }

        destination = Room(checked(3 * source.Length), destination);
        for (int i = 0; i < source.Length; i++)
        {
            Write24(destination[(3 * i)..], Quantize(source[i], 8388608, dither.Next()));
        }
    }

    /// <summary>Floating point to 32-bit samples with dither; null or <see cref="SignalProcessing.DitherKind.None"/> adds none.</summary>
    public static void ToInt32<T>(ReadOnlySpan<T> source, Span<int> destination, Dither? dither)
        where T : unmanaged, IBinaryFloatingPointIeee754<T>
    {
        if (dither is null || dither.Kind == SignalProcessing.DitherKind.None)
        {
            ToInt32(source, destination);
            return;
        }

        destination = Room(source.Length, destination);
        for (int i = 0; i < source.Length; i++)
        {
            destination[i] = Quantize(source[i], 2147483648, dither.Next());
        }
    }

    /// <summary>
    /// <see cref="Encode{T}(ReadOnlySpan{T}, SampleFormat, Span{byte})"/> with dither for the integer formats; the
    /// floating-point formats are not rounded to a grid and ignore it.
    /// </summary>
    public static void Encode<T>(ReadOnlySpan<T> source, SampleFormat format, Span<byte> destination, Dither? dither)
        where T : unmanaged, IBinaryFloatingPointIeee754<T>
    {
        if (dither is null || dither.Kind == SignalProcessing.DitherKind.None || !IsInteger(format))
        {
            Encode(source, format, destination);
            return;
        }

        destination = Room(checked(BytesPerSample(format) * source.Length), destination);
        if (format == SampleFormat.UInt8)
        {
            ToUInt8(source, destination, dither);
        }
        else if (format == SampleFormat.Int24)
        {
            ToInt24(source, destination, dither);
        }
        else if (!BitConverter.IsLittleEndian)
        {
            throw new PlatformNotSupportedException("Encoding needs a little-endian machine.");
        }
        else if (format == SampleFormat.Int16)
        {
            ToInt16(source, MemoryMarshal.Cast<byte, short>(destination), dither);
        }
        else
        {
            ToInt32(source, MemoryMarshal.Cast<byte, int>(destination), dither);
        }
    }

    /// <summary>Stored bytes of an integer format to the integers they hold (8 bit: the byte minus 128). Nothing is rounded.</summary>
    public static void DecodeIntegers(ReadOnlySpan<byte> source, SampleFormat format, Span<int> destination, bool bigEndian = false)
    {
        int size = IntegerBytes(format);
        destination = Room(Whole(source.Length, size), destination);
        for (int i = 0; i < destination.Length; i++)
        {
            destination[i] = ReadInteger(source[(size * i)..], format, bigEndian);
        }
    }

    /// <summary>Integers of the depth of the format to stored little-endian bytes, unchanged.</summary>
    /// <exception cref="ArgumentOutOfRangeException">A value does not fit into the format.</exception>
    public static void EncodeIntegers(ReadOnlySpan<int> source, SampleFormat format, Span<byte> destination)
    {
        int size = IntegerBytes(format);
        destination = Room(checked(size * source.Length), destination);
        long max = (1L << (8 * size - 1)) - 1;
        for (int i = 0; i < source.Length; i++)
        {
            int v = source[i];
            if (v > max || v < -max - 1)
            {
                throw new ArgumentOutOfRangeException(nameof(source), v, "A value does not fit into the format.");
            }

            var b = destination[(size * i)..];
            switch (format)
            {
                case SampleFormat.UInt8:
                    b[0] = ToOffset(v);
                    break;
                case SampleFormat.Int16:
                    BinaryPrimitives.WriteInt16LittleEndian(b, (short)v);
                    break;
                case SampleFormat.Int24:
                    Write24(b, v);
                    break;
                default:
                    BinaryPrimitives.WriteInt32LittleEndian(b, v);
                    break;
            }
        }
    }

    private static int IntegerBytes(SampleFormat format) => IsInteger(format)
        ? BytesPerSample(format)
        : throw new ArgumentException("Not an integer format.", nameof(format));

    private static int ReadInteger(ReadOnlySpan<byte> b, SampleFormat format, bool bigEndian) => format switch
    {
        SampleFormat.UInt8 => FromOffset(b[0]),
        SampleFormat.Int16 => bigEndian ? BinaryPrimitives.ReadInt16BigEndian(b) : BinaryPrimitives.ReadInt16LittleEndian(b),
        SampleFormat.Int24 => Read24(b, bigEndian),
        _ => bigEndian ? BinaryPrimitives.ReadInt32BigEndian(b) : BinaryPrimitives.ReadInt32LittleEndian(b),
    };

    private static int Read24(ReadOnlySpan<byte> b, bool bigEndian) => bigEndian ? Join24(b[0], b[1], b[2]) : Join24(b[2], b[1], b[0]);

    private static void Write24(Span<byte> b, int v)
    {
        b[2] = Byte24(v, 2);
        b[1] = Byte24(v, 1);
        b[0] = Byte24(v, 0);
    }

    // the integer kernels are proved in tools/prove
    private static int Join24(byte high, byte middle, byte low) => ((sbyte)high << 16) | (middle << 8) | low;

    private static byte Byte24(int v, int index) => (byte)(v >> (8 * index));

    private static int FromOffset(byte stored) => stored - 128;

    private static byte ToOffset(int v) => (byte)(v + 128);

    // floor(x * scale + 1/2), saturated; x - floor(x) is compared instead of adding 1/2, which could round up
    private static int Quantize<T>(T x, double scale, double noise = 0)
        where T : unmanaged, IBinaryFloatingPointIeee754<T>
    {
        double v = (double.CreateTruncating(x) * scale) + noise;
        if (double.IsNaN(v))
        {
            throw new ArgumentException("NaN has no integer sample value.", nameof(x));
        }

        v = Math.Clamp(v, -scale, scale - 1);
        double floor = Math.Floor(v);
        return (int)(v - floor >= 0.5 ? floor + 1 : floor);
    }

    private static int Whole(int bytes, int size) => bytes % size == 0
        ? bytes / size
        : throw new ArgumentException("The bytes do not hold whole samples.", nameof(bytes));

    private static Span<TItem> Room<TItem>(int count, Span<TItem> destination) => destination.Length >= count
        ? destination[..count]
        : throw new ArgumentException($"The destination needs room for {count} elements.", nameof(destination));
}
