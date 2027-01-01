namespace AxiomSharp.Colors;

public sealed partial class IccTransform
{
    // one of the devices converts by tables
    private bool Tabled => sourceTable is not null || destinationTable is not null;

    /// <summary>
    /// RGB device values of the source to CMYK of the destination. Values outside $[0,1]$ are clamped, as in
    /// <see cref="Convert{T}(T, T, T, int)"/>.
    /// </summary>
    public Cmyk<T> ToCmyk<T>(T r, T g, T b, int digits = RationalMath.DefaultDigits)
        where T : struct, INumber<T>
    {
        Require(IccColorSpace.Rgb, IccColorSpace.Cmyk);
        return Inks<T>([r, g, b], digits);
    }

    /// <summary>An sRGB colour to CMYK; the source of the transform has to be <see cref="IccDevice.Srgb"/>.</summary>
    public Cmyk<T> ToCmyk<T>(Srgb<T> color, int digits = RationalMath.DefaultDigits)
        where T : struct, INumber<T>
    {
        RequireSrgb(Source);
        return ToCmyk(color.R, color.G, color.B, digits);
    }

    /// <summary>A gray source value to CMYK.</summary>
    public Cmyk<T> ToCmyk<T>(T gray, int digits = RationalMath.DefaultDigits)
        where T : struct, INumber<T>
    {
        Require(IccColorSpace.Gray, IccColorSpace.Cmyk);
        return Inks<T>([gray], digits);
    }

    /// <summary>CMYK of the source to CMYK of the destination, through the connection space.</summary>
    public Cmyk<T> ToCmyk<T>(Cmyk<T> color, int digits = RationalMath.DefaultDigits)
        where T : struct, INumber<T>
    {
        Require(IccColorSpace.Cmyk, IccColorSpace.Cmyk);
        IccDevice.Require(color);
        return Inks<T>([color.C, color.M, color.Y, color.K], digits);
    }

    /// <summary>CMYK of the source to RGB device values of the destination.</summary>
    public (T R, T G, T B) ToRgb<T>(Cmyk<T> color, int digits = RationalMath.DefaultDigits)
        where T : struct, INumber<T>
    {
        Require(IccColorSpace.Cmyk, IccColorSpace.Rgb);
        IccDevice.Require(color);
        Span<T> output = new T[3];
        Run<T>([color.C, color.M, color.Y, color.K], output, digits);
        Steps.AddFormula($"{Intent} through the connection space", $"(R, G, B) = ({output[0]}, {output[1]}, {output[2]})");
        return (output[0], output[1], output[2]);
    }

    /// <summary>CMYK to an sRGB colour; the destination of the transform has to be <see cref="IccDevice.Srgb"/>.</summary>
    public Srgb<T> ToSrgb<T>(Cmyk<T> color, int digits = RationalMath.DefaultDigits)
        where T : struct, INumber<T>
    {
        RequireSrgb(Destination);
        var (r, g, b) = ToRgb(color, digits);
        return new(r, g, b);
    }

    /// <summary>
    /// True if the destination can reproduce the colour. A printer profile answers with its <c>gamt</c> table (inside where
    /// the table gives zero), which looks at the colour relative to the paper.
    /// </summary>
    /// <exception cref="NotSupportedException">The destination is a table device without <c>gamt</c>.</exception>
    public bool IsInGamut<T>(Cmyk<T> color, int digits = RationalMath.DefaultDigits)
        where T : struct, INumber<T>
    {
        Require(IccColorSpace.Cmyk, Destination.ColorSpace);
        IccDevice.Require(color);
        return InGamut<T>([color.C, color.M, color.Y, color.K], digits);
    }

    /// <summary>True if the destination can reproduce the sRGB colour; the source has to be <see cref="IccDevice.Srgb"/>.</summary>
    public bool IsInGamut<T>(Srgb<T> color, int digits = RationalMath.DefaultDigits)
        where T : struct, INumber<T>
    {
        RequireSrgb(Source);
        return IsInGamut(color.R, color.G, color.B, digits);
    }

    private bool InGamut<T>(ReadOnlySpan<T> device, int digits)
        where T : struct, INumber<T>
    {
        ColorDigits.Check(digits);
        var work = Guard(digits);
        var exact = new Rational[device.Length];
        for (var i = 0; i < device.Length; i++)
        {
            exact[i] = ColorMath<T>.Exact(device[i]);
        }

        // gamt and the matrix look at the colour relative to the media white
        var (x, y, z) = Source.ToXyzValues(exact, Source.ToPcsTable(IccIntent.RelativeColorimetric), work, SourceInterpolation);
        var tolerance = ColorMath<T>.IsIeee
            ? (Rational)new decimal(1, 0, 0, false, typeof(T) == typeof(double) ? (byte)9 : (byte)4)
            : new Rational(1, System.Numerics.BigInteger.Pow(10, digits));
        if (Destination.HasTables)
        {
            return Destination.GamutValue(x, y, z, work, Interpolation) <= tolerance;
        }

        var (r, g, b) = Destination.FromXyzMatrix.Apply(x, y, z);
        return Inside(r) && Inside(g) && Inside(b);

        bool Inside(Rational v) => v >= -tolerance && v <= 1 + tolerance;
    }

    private Cmyk<T> Inks<T>(ReadOnlySpan<T> device, int digits)
        where T : struct, INumber<T>
    {
        Span<T> output = new T[4];
        Run(device, output, digits);
        var result = new Cmyk<T>(output[0], output[1], output[2], output[3]);
        Steps.AddFormula($"{Intent} through the connection space", $"(C, M, Y, K) = ({result.C}, {result.M}, {result.Y}, {result.K})");
        return result;
    }

    private void Run<T>(ReadOnlySpan<T> source, Span<T> destination, int digits)
        where T : struct, INumber<T>
    {
        ColorDigits.Check(digits);
        foreach (var value in source)
        {
            ColorMath<T>.Require(value);
        }

        if (ColorMath<T>.IsIeee)
        {
            Span<double> a = stackalloc double[4];
            Span<double> b = stackalloc double[4];
            for (var i = 0; i < source.Length; i++)
            {
                a[i] = double.CreateChecked(source[i]);
            }

            RunDouble(a[..source.Length], b[..destination.Length]);
            for (var i = 0; i < destination.Length; i++)
            {
                destination[i] = T.CreateChecked(b[i]);
            }

            return;
        }

        var work = Guard(digits);
        var exact = new Rational[source.Length];
        for (var i = 0; i < source.Length; i++)
        {
            exact[i] = ColorMath<T>.Exact(source[i]);
        }

        var (x, y, z) = Source.ToXyzValues(exact, sourceTable, work, SourceInterpolation);
        var (ox, oy, oz) = Tabled ? (Rational.Zero, Rational.Zero, Rational.Zero) : (offset.X, offset.Y, offset.Z);
        var result = new Rational[destination.Length];
        if (Tabled)
        {
            Destination.FromXyzValues((x * scale.X) + ox, (y * scale.Y) + oy, (z * scale.Z) + oz, destinationTable, result, work, Interpolation);
        }
        else
        {
            // two matrix devices: the same product as in the other methods
            var v = Linear(exact[0], source.Length == 1 ? exact[0] : exact[1], source.Length == 1 ? exact[0] : exact[2], work);
            result[0] = Destination.Encoded(0, v.X, work);
            if (result.Length == 3)
            {
                (result[1], result[2]) = (Destination.Encoded(1, v.Y, work), Destination.Encoded(2, v.Z, work));
            }
        }

        for (var i = 0; i < destination.Length; i++)
        {
            destination[i] = ColorMath<T>.From(ColorDigits.Trim(result[i], digits));
        }
    }

    // tables only; no allocation
    private void RunDouble(ReadOnlySpan<double> source, Span<double> destination)
    {
        var (x, y, z) = Source.ToXyzValues(source, sourceTable, SourceInterpolation);
        Destination.FromXyzValues(x * scaleX, y * scaleY, z * scaleZ, destinationTable, destination, Interpolation);
    }

    private void Require(IccColorSpace source, IccColorSpace destination)
    {
        if (Source.ColorSpace != source || Destination.ColorSpace != destination)
        {
            throw new NotSupportedException(
                $"This converts {Source.ColorSpace} to {Destination.ColorSpace}, not {source} to {destination}.");
        }
    }

    private static void RequireRgb(IccDevice device, string hint)
    {
        if (device.ColorSpace == IccColorSpace.Cmyk)
        {
            throw new NotSupportedException($"A CMYK device needs typed colours. {hint}");
        }
    }

    private static void RequireSrgb(IccDevice device)
    {
        if (device != IccDevice.Srgb)
        {
            throw new NotSupportedException("The colour is typed as sRGB, but that side of the transform is not IccDevice.Srgb.");
        }
    }
}

/// <summary>
/// A soft proof: device values go to a printer and back to the screen, see <see cref="IccDevice.Proof"/>.
/// </summary>
public sealed class IccSoftProof
{
    internal IccSoftProof(IccTransform toPrinter, IccTransform toScreen) => (ToPrinter, ToScreen) = (toPrinter, toScreen);

    /// <summary>From the screen to the printer.</summary>
    public IccTransform ToPrinter { get; }

    /// <summary>From the printer back to the screen.</summary>
    public IccTransform ToScreen { get; }

    /// <summary>The screen values that show what the print looks like.</summary>
    public (T R, T G, T B) Convert<T>(T r, T g, T b, int digits = RationalMath.DefaultDigits)
        where T : struct, INumber<T>
    {
        if (ToPrinter.Destination.ColorSpace == IccColorSpace.Cmyk)
        {
            return ToScreen.ToRgb(ToPrinter.ToCmyk(r, g, b, digits), digits);
        }

        var (a, c, d) = ToPrinter.Convert(r, g, b, digits);
        return ToScreen.Convert(a, c, d, digits);
    }

    /// <summary>The proof of an sRGB colour; the screen has to be <see cref="IccDevice.Srgb"/>.</summary>
    public Srgb<T> Convert<T>(Srgb<T> color, int digits = RationalMath.DefaultDigits)
        where T : struct, INumber<T>
    {
        if (ToPrinter.Source != IccDevice.Srgb)
        {
            throw new NotSupportedException("The colour is typed as sRGB, but the screen of this proof is not IccDevice.Srgb.");
        }

        var (r, g, b) = Convert(color.R, color.G, color.B, digits);
        return new(r, g, b);
    }

    /// <summary>Interleaved pixels of bytes, like <see cref="IccTransform.Convert(ReadOnlySpan{byte}, Span{byte})"/>.</summary>
    public void Convert(ReadOnlySpan<byte> source, Span<byte> destination)
    {
        Count(source.Length, destination.Length);
        var (n, m) = (ToPrinter.Source.Channels, ToPrinter.Destination.Channels);
        Span<double> screen = stackalloc double[4];
        Span<double> ink = stackalloc double[4];
        for (var i = 0; i < source.Length / n; i++)
        {
            for (var c = 0; c < n; c++)
            {
                screen[c] = source[(n * i) + c] / 255.0;
            }

            ToPrinter.Convert((ReadOnlySpan<double>)screen[..n], ink[..m]);
            ToScreen.Convert((ReadOnlySpan<double>)ink[..m], screen[..n]);
            for (var c = 0; c < n; c++)
            {
                destination[(n * i) + c] = (byte)((Math.Clamp(screen[c], 0, 1) * 255) + 0.5);
            }
        }
    }

    /// <summary>Interleaved pixels in <c>float</c>.</summary>
    public void Convert(ReadOnlySpan<float> source, Span<float> destination)
    {
        Count(source.Length, destination.Length);
        var (n, m) = (ToPrinter.Source.Channels, ToPrinter.Destination.Channels);
        Span<float> ink = stackalloc float[4];
        for (var i = 0; i < source.Length / n; i++)
        {
            ToPrinter.Convert(source.Slice(n * i, n), ink[..m]);
            ToScreen.Convert((ReadOnlySpan<float>)ink[..m], destination.Slice(n * i, n));
        }
    }

    /// <summary>Interleaved pixels in <c>double</c>.</summary>
    public void Convert(ReadOnlySpan<double> source, Span<double> destination)
    {
        Count(source.Length, destination.Length);
        var (n, m) = (ToPrinter.Source.Channels, ToPrinter.Destination.Channels);
        Span<double> ink = stackalloc double[4];
        for (var i = 0; i < source.Length / n; i++)
        {
            ToPrinter.Convert(source.Slice(n * i, n), ink[..m]);
            ToScreen.Convert((ReadOnlySpan<double>)ink[..m], destination.Slice(n * i, n));
        }
    }

    private void Count(int source, int destination)
    {
        if (source % ToPrinter.Source.Channels != 0 || source != destination)
        {
            throw new ArgumentException(
                $"Source and destination hold {ToPrinter.Source.Channels} values per pixel and equally many pixels.",
                nameof(destination));
        }
    }
}
