namespace AxiomSharp.Colors;

/// <summary>
/// Conversion from one device to another through the connection space:
/// $l_{dst} = M\,l_{src} + o$ between the linear values, clipped to $[0,1]$ before the inverse curves of the destination.
/// $M$ and $o$ are exact. The absolute colorimetric intent scales XYZ by the ratio of the media whites; black point
/// compensation maps the black of the source to the black of the destination while white stays,
/// $XYZ' = k\,XYZ + (1-k)\,XYZ_w$ with $k = (1 - Y_{dst})/(1 - Y_{src})$, and has no effect with the absolute intent. The black
/// point is neutral: the luminance of device black, at most that of $L^* = 50$. Perceptual and saturation behave like relative
/// colorimetric, a matrix profile has no separate tables for them.
/// <para>
/// A table device converts by the table of the intent, <c>A2B0</c>/<c>B2A0</c> perceptual, <c>A2B1</c>/<c>B2A1</c>
/// colorimetric, <c>A2B2</c>/<c>B2A2</c> saturation; a missing one is replaced by the perceptual table, and that by the matrix
/// of the profile if it has one. The absolute intent takes the colorimetric table and scales by the media whites. Black point
/// compensation is for matrix devices only.
/// </para>
/// </summary>
/// <remarks>
/// Scalar values: with rational numbers, everything that is rational stays exact; other powers are rounded to <c>digits</c>.
/// Spans: computed in <c>double</c> with tables that are built once per transform, without allocation per pixel.
/// </remarks>
public sealed partial class IccTransform
{
    private readonly ColorMatrix.Entries<double> matrix = null!; // unused with tables
    private readonly ColorMatrix? product;
    private readonly IccLutData? sourceTable;
    private readonly IccLutData? destinationTable;
    private readonly (Rational X, Rational Y, Rational Z) scale;
    private readonly double o1, o2, o3;
    private readonly double scaleX, scaleY, scaleZ;
    private readonly (Rational X, Rational Y, Rational Z) offset;
    private double[][]? bytes;
    private double[][]? words;
    private double[][]? byteSteps;
    private double[][]? wordSteps;

    internal IccTransform(IccDevice source, IccDevice destination, IccIntent intent, bool blackPointCompensation,
        IccInterpolation interpolation, IccInterpolation? sourceInterpolation)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(destination);
        if (!Enum.IsDefined(intent))
        {
            throw new ArgumentOutOfRangeException(nameof(intent));
        }

        (Source, Destination, Intent) = (source, destination, intent);
        (sourceTable, destinationTable) = (source.ToPcsTable(intent), destination.FromPcsTable(intent));
        if (destinationTable is null)
        {
            destination.RequireInverse();
        }

        IccDevice.CheckInterpolation(interpolation, sourceTable, destinationTable);
        IccDevice.CheckInterpolation(sourceInterpolation ?? IccInterpolation.Automatic, sourceTable);
        (Interpolation, SourceInterpolation) = (interpolation, sourceInterpolation ?? interpolation);
        if (Tabled && blackPointCompensation && intent != IccIntent.AbsoluteColorimetric)
        {
            throw new NotSupportedException("Black point compensation is not supported for table profiles.");
        }

        // XYZ' = diag(s) XYZ + t in the connection space
        var w = IccProfile.ConnectionWhite;
        (Rational X, Rational Y, Rational Z) s = (1, 1, 1);
        (Rational X, Rational Y, Rational Z) t = (0, 0, 0);
        if (intent == IccIntent.AbsoluteColorimetric)
        {
            var (a, b) = (source.MediaWhite, destination.MediaWhite);
            if (a.X <= 0 || a.Y <= 0 || a.Z <= 0 || b.X <= 0 || b.Y <= 0 || b.Z <= 0)
            {
                throw new NotSupportedException("A media white with a coordinate that is not positive.");
            }

            s = (a.X / b.X, a.Y / b.Y, a.Z / b.Z);
        }
        else if (blackPointCompensation)
        {
            var (from, to) = (BlackLuminance(source), BlackLuminance(destination));
            var k = (1 - to) / (1 - from);
            s = (k, k, k);
            t = ((1 - k) * w.X, (1 - k) * w.Y, (1 - k) * w.Z);
        }

        scale = s;
        (scaleX, scaleY, scaleZ) = (s.X.ToDouble(), s.Y.ToDouble(), s.Z.ToDouble());
        if (Tabled)
        {
            return;
        }

        var inverse = destination.FromXyzMatrix;
        product = inverse * ColorMatrix.FromRows(s.X, 0, 0, 0, s.Y, 0, 0, 0, s.Z) * source.Matrix;
        offset = inverse.Apply(t.X, t.Y, t.Z);
        matrix = product.As<double>();
        (o1, o2, o3) = (offset.X.ToDouble(), offset.Y.ToDouble(), offset.Z.ToDouble());
    }

    /// <summary>The source device.</summary>
    public IccDevice Source { get; }

    /// <summary>The destination device.</summary>
    public IccDevice Destination { get; }

    /// <summary>The rendering intent.</summary>
    public IccIntent Intent { get; }

    /// <summary>
    /// The interpolation of the tables behind the connection space, the gamut table included, and of the source table
    /// unless <see cref="SourceInterpolation"/> was given. It concerns tables with three or four inputs: a matrix or a table
    /// with one input has nothing to choose, so <see cref="IccInterpolation.Multilinear"/> has no effect there, and
    /// <see cref="IccInterpolation.Tetrahedral"/> is refused if neither side has a table to apply it to.
    /// </summary>
    public IccInterpolation Interpolation { get; }

    /// <summary>
    /// The interpolation of the source table, the same as <see cref="Interpolation"/> unless given separately. LittleCMS
    /// interpolates the source table tetrahedrally and a table behind a Lab connection space multilinearly.
    /// </summary>
    public IccInterpolation SourceInterpolation { get; }

    /// <summary>The exact matrix $M$ from linear source values to linear destination values.</summary>
    /// <exception cref="NotSupportedException">A device converts by tables.</exception>
    public ColorMatrix Matrix => product ?? throw new NotSupportedException("A conversion by tables has no matrix.");

    /// <summary>The exact offset $o$, zero without black point compensation.</summary>
    /// <exception cref="NotSupportedException">A device converts by tables.</exception>
    public (Rational X, Rational Y, Rational Z) Offset
        => Tabled ? throw new NotSupportedException("A conversion by tables has no offset.") : offset;

    /// <summary>
    /// The linear destination values before clipping; a gray source takes <paramref name="r"/> only, a gray destination gives
    /// the same value three times.
    /// </summary>
    public (T R, T G, T B) ToLinear<T>(T r, T g, T b, int digits = RationalMath.DefaultDigits)
        where T : struct, INumber<T>
    {
        if (Tabled)
        {
            throw new NotSupportedException("A conversion by tables has no linear values.");
        }

        ColorMath<T>.Require(r, g, b);
        ColorDigits.Check(digits);
        if (ColorMath<T>.IsIeee)
        {
            var (x, y, z) = Linear(double.CreateChecked(r), double.CreateChecked(g), double.CreateChecked(b));
            return (T.CreateChecked(x), T.CreateChecked(y), T.CreateChecked(z));
        }

        var v = Linear(ColorMath<T>.Exact(r), ColorMath<T>.Exact(g), ColorMath<T>.Exact(b), Guard(digits));
        return (Trim(v.X), Trim(v.Y), Trim(v.Z));

        T Trim(Rational value) => ColorMath<T>.From(ColorDigits.Trim(value, digits));
    }

    /// <summary>Device values of the source to device values of the destination, clipped to its gamut.</summary>
    public (T R, T G, T B) Convert<T>(T r, T g, T b, int digits = RationalMath.DefaultDigits)
        where T : struct, INumber<T>
    {
        RequireRgb(Source, "Use ToRgb, ToSrgb or ToCmyk with a Cmyk<T>.");
        RequireRgb(Destination, "Use ToCmyk for a CMYK destination.");
        ColorMath<T>.Require(r, g, b);
        ColorDigits.Check(digits);
        var gray = Destination.Channels == 1;
        (T, T, T) result;
        if (Tabled)
        {
            Span<T> output = new T[3];
            Run<T>(Source.Channels == 1 ? [r] : [r, g, b], output[..Destination.Channels], digits);
            result = gray ? (output[0], output[0], output[0]) : (output[0], output[1], output[2]);
        }
        else if (ColorMath<T>.IsIeee)
        {
            var (x, y, z) = Linear(double.CreateChecked(r), double.CreateChecked(g), double.CreateChecked(b));
            var first = T.CreateChecked(Destination.Encoded(0, x));
            result = gray ? (first, first, first) : (first, T.CreateChecked(Destination.Encoded(1, y)), T.CreateChecked(Destination.Encoded(2, z)));
        }
        else
        {
            var work = Guard(digits);
            var v = Linear(ColorMath<T>.Exact(r), ColorMath<T>.Exact(g), ColorMath<T>.Exact(b), work);
            var first = Encode(0, v.X);
            result = gray ? (first, first, first) : (first, Encode(1, v.Y), Encode(2, v.Z));

            T Encode(int channel, Rational value) => ColorMath<T>.From(ColorDigits.Trim(Destination.Encoded(channel, value, work), digits));
        }

        Steps.AddFormula($"{Intent} through the connection space", $"(R, G, B) = ({result.Item1}, {result.Item2}, {result.Item3})");
        return result;
    }

    /// <summary>A gray source value to the destination.</summary>
    public (T R, T G, T B) Convert<T>(T gray, int digits = RationalMath.DefaultDigits)
        where T : struct, INumber<T>
        => Source.Channels == 1
            ? Convert(gray, gray, gray, digits)
            : throw new NotSupportedException("The source needs three values.");

    /// <summary>True if the colour lies inside the gamut of the destination, up to $10^{-digits}$ (double: $10^{-9}$).</summary>
    public bool IsInGamut<T>(T r, T g, T b, int digits = RationalMath.DefaultDigits)
        where T : struct, INumber<T>
    {
        RequireRgb(Source, "Use IsInGamut with a Cmyk<T>.");
        if (Tabled || Destination.Channels == 4)
        {
            return InGamut<T>(Source.Channels == 1 ? [r] : [r, g, b], digits);
        }

        var (x, y, z) = ToLinear(r, g, b, digits);
        var tolerance = ColorMath<T>.IsIeee
            ? (Rational)new decimal(1, 0, 0, false, typeof(T) == typeof(double) ? (byte)9 : (byte)4)
            : new Rational(1, System.Numerics.BigInteger.Pow(10, digits));
        return Inside(x) && Inside(y) && Inside(z);

        bool Inside(T value)
        {
            var v = ColorMath<T>.Exact(value);
            return v >= -tolerance && v <= 1 + tolerance;
        }
    }

    /// <summary>
    /// Interleaved pixels of bytes (255 is 1): <see cref="IccDevice.Channels"/> values per pixel on each side. Each result is
    /// the code nearest to the converted value.
    /// </summary>
    public void Convert(ReadOnlySpan<byte> source, Span<byte> destination)
    {
        var count = Count(source.Length, destination.Length);
        if (Tabled)
        {
            Span<double> a = stackalloc double[4];
            Span<double> b = stackalloc double[4];
            var (n, m) = (Source.Channels, Destination.Channels);
            for (var i = 0; i < count; i++)
            {
                for (var c = 0; c < n; c++)
                {
                    a[c] = source[(n * i) + c] / 255.0;
                }

                RunDouble(a[..n], b[..m]);
                for (var c = 0; c < m; c++)
                {
                    destination[(m * i) + c] = (byte)((Math.Clamp(b[c], 0, 1) * 255) + 0.5);
                }
            }

            return;
        }

        var from = bytes ??= Table(255);
        var steps = byteSteps ??= Halves(255);
        var (s, d) = (Source.Channels, Destination.Channels);
        for (var i = 0; i < count; i++)
        {
            var (x, y, z) = s == 1
                ? Mix(from[0][source[i]], 0, 0)
                : Mix(from[0][source[3 * i]], from[1][source[(3 * i) + 1]], from[2][source[(3 * i) + 2]]);
            destination[d * i] = (byte)Code(steps[0], x);
            if (d == 3)
            {
                destination[(3 * i) + 1] = (byte)Code(steps[1], y);
                destination[(3 * i) + 2] = (byte)Code(steps[2], z);
            }
        }
    }

    /// <summary>Interleaved pixels of 16-bit values (65535 is 1), like the byte version.</summary>
    public void Convert(ReadOnlySpan<ushort> source, Span<ushort> destination)
    {
        var count = Count(source.Length, destination.Length);
        if (Tabled)
        {
            Span<double> a = stackalloc double[4];
            Span<double> b = stackalloc double[4];
            var (n, m) = (Source.Channels, Destination.Channels);
            for (var i = 0; i < count; i++)
            {
                for (var c = 0; c < n; c++)
                {
                    a[c] = source[(n * i) + c] / 65535.0;
                }

                RunDouble(a[..n], b[..m]);
                for (var c = 0; c < m; c++)
                {
                    destination[(m * i) + c] = (ushort)((Math.Clamp(b[c], 0, 1) * 65535) + 0.5);
                }
            }

            return;
        }

        var from = words ??= Table(65535);
        var steps = wordSteps ??= Halves(65535);
        var (s, d) = (Source.Channels, Destination.Channels);
        for (var i = 0; i < count; i++)
        {
            var (x, y, z) = s == 1
                ? Mix(from[0][source[i]], 0, 0)
                : Mix(from[0][source[3 * i]], from[1][source[(3 * i) + 1]], from[2][source[(3 * i) + 2]]);
            destination[d * i] = (ushort)Code(steps[0], x);
            if (d == 3)
            {
                destination[(3 * i) + 1] = (ushort)Code(steps[1], y);
                destination[(3 * i) + 2] = (ushort)Code(steps[2], z);
            }
        }
    }

    /// <summary>Interleaved pixels in <c>float</c>; inputs outside $[0,1]$ are clamped, NaN is an error.</summary>
    public void Convert(ReadOnlySpan<float> source, Span<float> destination)
    {
        var count = Count(source.Length, destination.Length);
        var (s, d) = (Source.Channels, Destination.Channels);
        if (Tabled)
        {
            Span<double> a = stackalloc double[4];
            Span<double> b = stackalloc double[4];
            for (var i = 0; i < count; i++)
            {
                for (var c = 0; c < s; c++)
                {
                    a[c] = source[(s * i) + c];
                    if (double.IsNaN(a[c]))
                    {
                        throw new ArgumentException("A colour value is not a number.");
                    }
                }

                RunDouble(a[..s], b[..d]);
                for (var c = 0; c < d; c++)
                {
                    destination[(d * i) + c] = (float)b[c];
                }
            }

            return;
        }

        for (var i = 0; i < count; i++)
        {
            var (x, y, z) = s == 1 ? Linear(source[i], 0, 0) : Linear(source[3 * i], source[(3 * i) + 1], source[(3 * i) + 2]);
            destination[d * i] = (float)Destination.Encoded(0, x);
            if (d == 3)
            {
                destination[(3 * i) + 1] = (float)Destination.Encoded(1, y);
                destination[(3 * i) + 2] = (float)Destination.Encoded(2, z);
            }
        }
    }

    /// <summary>Interleaved pixels in <c>double</c>, like the <c>float</c> version.</summary>
    public void Convert(ReadOnlySpan<double> source, Span<double> destination)
    {
        var count = Count(source.Length, destination.Length);
        var (s, d) = (Source.Channels, Destination.Channels);
        if (Tabled)
        {
            Span<double> a = stackalloc double[4];
            Span<double> b = stackalloc double[4];
            for (var i = 0; i < count; i++)
            {
                for (var c = 0; c < s; c++)
                {
                    a[c] = source[(s * i) + c];
                    if (double.IsNaN(a[c]))
                    {
                        throw new ArgumentException("A colour value is not a number.");
                    }
                }

                RunDouble(a[..s], b[..d]);
                for (var c = 0; c < d; c++)
                {
                    destination[(d * i) + c] = b[c];
                }
            }

            return;
        }

        for (var i = 0; i < count; i++)
        {
            var (x, y, z) = s == 1 ? Linear(source[i], 0, 0) : Linear(source[3 * i], source[(3 * i) + 1], source[(3 * i) + 2]);
            destination[d * i] = Destination.Encoded(0, x);
            if (d == 3)
            {
                destination[(3 * i) + 1] = Destination.Encoded(1, y);
                destination[(3 * i) + 2] = Destination.Encoded(2, z);
            }
        }
    }

    // digits of the linear values: an inverse power multiplies the error near black
    internal static int Guard(int digits) => (3 * digits) + 10;

    private static Rational BlackLuminance(IccDevice device)
    {
        var (r, g, b) = device.Linear(0, 0, 0, 40);
        var y = device.Matrix.Apply(r, g, b).Y;
        var limit = Rational.Pow(new Rational(66, 116), 3);
        return y < 0 ? Rational.Zero : y > limit ? limit : y;
    }

    private (Rational X, Rational Y, Rational Z) Linear(Rational r, Rational g, Rational b, int digits)
    {
        var (x, y, z) = Source.Linear(r, g, b, digits);
        var v = Matrix.Apply(x, y, z);
        return (v.X + offset.X, v.Y + offset.Y, v.Z + offset.Z);
    }

    private (double X, double Y, double Z) Linear(double r, double g, double b)
    {
        if (double.IsNaN(r + g + b))
        {
            throw new ArgumentException("A colour value is not a number.");
        }

        return Source.Channels == 1
            ? Mix(Source.Linear(0, r), 0, 0)
            : Mix(Source.Linear(0, r), Source.Linear(1, g), Source.Linear(2, b));
    }

    private (double X, double Y, double Z) Mix(double r, double g, double b)
    {
        var (x, y, z) = matrix.Apply(r, g, b);
        return (x + o1, y + o2, z + o3);
    }

    private int Count(int source, int destination)
    {
        if (source % Source.Channels != 0)
        {
            throw new ArgumentException($"The source holds {Source.Channels} values per pixel.", nameof(source));
        }

        var count = source / Source.Channels;
        if ((long)count * Destination.Channels != destination)
        {
            throw new ArgumentException($"The destination must have {(long)count * Destination.Channels} values.", nameof(destination));
        }

        return count;
    }

    private double[][] Table(int max)
    {
        var tables = new double[Source.Channels][];
        for (var c = 0; c < tables.Length; c++)
        {
            tables[c] = new double[max + 1];
            for (var i = 0; i <= max; i++)
            {
                tables[c][i] = Source.Linear(c, i / (double)max);
            }
        }

        return tables;
    }

    // per channel: the linear values of black, of the halves between two codes and of white
    private double[][] Halves(int max)
    {
        var tables = new double[Destination.Channels][];
        for (var c = 0; c < tables.Length; c++)
        {
            var t = new double[max + 2];
            t[0] = Destination.Linear(c, 0.0);
            for (var k = 0; k < max; k++)
            {
                t[k + 1] = Math.Max(t[k], Destination.Linear(c, (k + 0.5) / max));
            }

            t[max + 1] = Destination.Linear(c, 1.0);
            tables[c] = t;
        }

        return tables;
    }

    // the number of halves below the value
    private static int Code(double[] steps, double linear)
    {
        var max = steps.Length - 2;
        if (linear <= steps[0])
        {
            return 0;
        }

        if (linear >= steps[max + 1])
        {
            return max;
        }

        var (low, high) = (0, max);
        while (low < high)
        {
            var middle = (low + high + 1) / 2;
            if (linear > steps[middle])
            {
                low = middle;
            }
            else
            {
                high = middle - 1;
            }
        }

        return low;
    }
}
