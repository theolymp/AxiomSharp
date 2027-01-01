namespace AxiomSharp.Colors;

public sealed partial class IccDevice
{
    private static readonly string[] TableTags =
        ["A2B0", "A2B1", "A2B2", "B2A0", "B2A1", "B2A2", "D2B0", "D2B1", "D2B2", "D2B3", "B2D0", "B2D1", "B2D2", "B2D3"];

    private readonly IccLutData?[] toPcs = new IccLutData?[3];
    private readonly IccLutData?[] fromPcs = new IccLutData?[3];
    private readonly IccLutData? gamut;
    private readonly bool xyzTables;
    private ColorMatrix? inverse;

    private IccDevice(IccProfile profile, IccDevice? fallback, IccColorSpace space, IccXyz mediaWhite)
    {
        ColorSpace = space;
        Channels = space switch { IccColorSpace.Gray => 1, IccColorSpace.Rgb => 3, _ => 4 };
        MediaWhite = mediaWhite;
        hasMatrix = fallback is not null;
        matrix = fallback?.matrix ?? ColorMatrix.FromRows(0, 0, 0, 0, 0, 0, 0, 0, 0);
        curves = fallback?.curves ?? [];
        Lightness = fallback?.Lightness ?? false;
        xyzTables = profile.Header.ConnectionSpace == "XYZ ";
        for (var i = 0; i < 3; i++)
        {
            toPcs[i] = (IccLutData?)profile.Find($"A2B{i}");
            fromPcs[i] = (IccLutData?)profile.Find($"B2A{i}");
        }

        gamut = (IccLutData?)profile.Find("gamt");
    }

    /// <summary>The colour space of the device values.</summary>
    public IccColorSpace ColorSpace { get; }

    /// <summary>True if the device converts by the tables of a profile, at least in one direction.</summary>
    public bool HasTables => toPcs.Any(t => t is not null) || fromPcs.Any(t => t is not null);

    // a gray device only takes Y
    internal ColorMatrix FromXyzMatrix
        => inverse ??= Channels == 1 ? ColorMatrix.FromRows(0, 1, 0, 0, 1, 0, 0, 1, 0) : Matrix.Inverse();

    private static string? TableRefusal(IccProfile profile)
    {
        var h = profile.Header;
        var channels = h.ColorSpace switch { "GRAY" => 1, "RGB " => 3, "CMYK" => 4, _ => 0 };
        if (channels == 0)
        {
            return $"Only gray, RGB and CMYK profiles convert; the colour space is '{h.ColorSpace}'.";
        }

        if (h.ConnectionSpace is not ("XYZ " or "Lab "))
        {
            return $"The connection space '{h.ConnectionSpace}' is not supported.";
        }

        var found = false;
        foreach (var tag in profile.Tags)
        {
            var (inputs, outputs, type) = tag.Signature switch
            {
                "A2B0" or "A2B1" or "A2B2" => (channels, 3, typeof(IccLutAToBData)),
                "B2A0" or "B2A1" or "B2A2" => (3, channels, typeof(IccLutBToAData)),
                "gamt" => (3, 1, typeof(IccLutBToAData)),
                _ => (0, 0, typeof(void)),
            };
            if (inputs == 0)
            {
                continue;
            }

            found |= tag.Signature != "gamt";
            if (tag.Data is not IccLutData lut || (lut is IccStagedLutData && lut.GetType() != type))
            {
                return $"The tag '{tag.Signature}' has the wrong type '{tag.Data.TypeSignature}'.";
            }

            if (lut.Inputs != inputs || lut.Outputs != outputs)
            {
                return $"The tag '{tag.Signature}' converts {lut.Inputs} to {lut.Outputs} channels, not {inputs} to {outputs}.";
            }

            if (lut is IccLut8Data && h.ConnectionSpace == "XYZ ")
            {
                return $"The tag '{tag.Signature}' is an 8-bit table, which has no XYZ encoding.";
            }
        }

        return found ? null : "The profile has no A2B or B2A table that can be read.";
    }

    private static IccDevice FromTables(IccProfile profile, IccXyz white)
    {
        var space = profile.Header.ColorSpace switch
        {
            "GRAY" => IccColorSpace.Gray,
            "RGB " => IccColorSpace.Rgb,
            _ => IccColorSpace.Cmyk,
        };
        var fallback = space != IccColorSpace.Cmyk && MatrixRefusal(profile) is null ? FromMatrix(profile, white) : null;
        return new(profile, fallback, space, white);
    }

    internal IccLutData? ToPcsTable(IccIntent intent) => Choose(toPcs, intent, "to");

    internal IccLutData? FromPcsTable(IccIntent intent) => Choose(fromPcs, intent, "from");

    // the table of the intent, else the perceptual one, else the matrix (null)
    private IccLutData? Choose(IccLutData?[] tables, IccIntent intent, string direction)
    {
        var index = intent switch { IccIntent.Perceptual => 0, IccIntent.Saturation => 2, _ => 1 };
        var table = tables[index] ?? tables[0];
        return table is null && !hasMatrix
            ? throw new NotSupportedException(
                $"The profile cannot convert {direction} the connection space with the intent {intent}: table and perceptual table are missing.")
            : table;
    }

    private IccPcsEncoding Encoding(IccLutData table)
        => xyzTables ? IccPcsEncoding.Xyz : table is IccLut16Data ? IccPcsEncoding.LabLegacy : IccPcsEncoding.Lab;

    // tetrahedral needs a table with three or four inputs somewhere; where there is none, asking for it is an error
    internal static void CheckInterpolation(IccInterpolation interpolation, IccLutData? first, IccLutData? second = null)
    {
        if (!Enum.IsDefined(interpolation))
        {
            throw new ArgumentOutOfRangeException(nameof(interpolation));
        }

        if (interpolation == IccInterpolation.Tetrahedral && first is not { Inputs: 3 or 4 } && second is not { Inputs: 3 or 4 })
        {
            throw new NotSupportedException("Tetrahedral interpolation needs a table with three or four inputs; none is involved.");
        }
    }

    // a one-input table next to a larger one is linear whatever was chosen
    private static IccInterpolation For(IccInterpolation interpolation, IccLutData table)
        => table.Inputs is 3 or 4 ? interpolation : IccInterpolation.Automatic;

    // device values to XYZ of the connection space; T is double or Rational
    internal (double X, double Y, double Z) ToXyzValues(ReadOnlySpan<double> device, IccLutData? table, IccInterpolation interpolation)
    {
        if (table is null)
        {
            var (x, y, z) = (Linear(0, device[0]), Channels == 1 ? 0 : Linear(1, device[1]), Channels == 1 ? 0 : Linear(2, device[2]));
            return Matrix.As<double>().Apply(x, y, z);
        }

        Span<double> pcs = stackalloc double[3];
        table.Run(device, pcs, For(interpolation, table), matrix: false, 0);
        return IccPcs.Decode(pcs[0], pcs[1], pcs[2], Encoding(table));
    }

    internal (Rational X, Rational Y, Rational Z) ToXyzValues(ReadOnlySpan<Rational> device, IccLutData? table, int work, IccInterpolation interpolation)
    {
        if (table is null)
        {
            var (r, g, b) = Channels == 1
                ? Linear(device[0], 0, 0, work)
                : Linear(device[0], device[1], device[2], work);
            return Matrix.Apply(r, g, b);
        }

        var pcs = new Rational[3];
        table.Run<Rational>(device, pcs, For(interpolation, table), matrix: false, work);
        return IccPcs.Decode(pcs[0], pcs[1], pcs[2], Encoding(table));
    }

    // XYZ of the connection space to device values
    internal void FromXyzValues(
        double x, double y, double z, IccLutData? table, Span<double> device, IccInterpolation interpolation)
    {
        if (table is null)
        {
            var (r, g, b) = FromXyzMatrix.As<double>().Apply(x, y, z);
            device[0] = Encoded(0, r);
            if (Channels == 3)
            {
                device[1] = Encoded(1, g);
                device[2] = Encoded(2, b);
            }

            return;
        }

        Span<double> pcs = stackalloc double[3];
        (pcs[0], pcs[1], pcs[2]) = IccPcs.Encode(x, y, z, Encoding(table));
        table.Run(pcs, device, For(interpolation, table), matrix: xyzTables, 0);
    }

    internal void FromXyzValues(
        Rational x, Rational y, Rational z, IccLutData? table, Span<Rational> device, int work, IccInterpolation interpolation)
    {
        if (table is null)
        {
            var (r, g, b) = FromXyzMatrix.Apply(x, y, z);
            device[0] = Encoded(0, r, work);
            if (Channels == 3)
            {
                device[1] = Encoded(1, g, work);
                device[2] = Encoded(2, b, work);
            }

            return;
        }

        var pcs = new Rational[3];
        (pcs[0], pcs[1], pcs[2]) = IccPcs.Encode(x, y, z, Encoding(table), work);
        table.Run<Rational>(pcs, device, For(interpolation, table), matrix: xyzTables, work);
    }

    // the value of the gamut table: zero means inside
    internal Rational GamutValue(Rational x, Rational y, Rational z, int work, IccInterpolation interpolation)
    {
        var table = gamut
            ?? throw new NotSupportedException("The profile has no gamut table (gamt), so it cannot tell what it can print.");
        var output = new Rational[1];
        FromXyzValues(x, y, z, table, output, work, interpolation);
        return output[0];
    }

    private (T X, T Y, T Z) ToConnection<T>(
        ReadOnlySpan<T> device, IccIntent intent, int digits, IccInterpolation interpolation)
        where T : struct, INumber<T>
    {
        if (!Enum.IsDefined(intent))
        {
            throw new ArgumentOutOfRangeException(nameof(intent));
        }

        ColorDigits.Check(digits);
        var table = ToPcsTable(intent);
        CheckInterpolation(interpolation, table);
        if (ColorMath<T>.IsIeee)
        {
            Span<double> values = stackalloc double[4];
            for (var i = 0; i < device.Length; i++)
            {
                values[i] = double.CreateChecked(device[i]);
            }

            var (x, y, z) = ToXyzValues(values[..device.Length], table, interpolation);
            return (T.CreateChecked(x), T.CreateChecked(y), T.CreateChecked(z));
        }

        var exact = new Rational[device.Length];
        for (var i = 0; i < device.Length; i++)
        {
            exact[i] = ColorMath<T>.Exact(device[i]);
        }

        var v = ToXyzValues(exact, table, IccTransform.Guard(digits), interpolation);
        return (Trim(v.X), Trim(v.Y), Trim(v.Z));

        T Trim(Rational value) => ColorMath<T>.From(ColorDigits.Trim(value, digits));
    }

    /// <summary>
    /// XYZ of the connection space (D50) of a CMYK colour. The absolute colorimetric intent gives the measured colour, scaled
    /// by the media white; the other intents are relative to the paper.
    /// </summary>
    public (T X, T Y, T Z) ToConnection<T>(
        Cmyk<T> color, IccIntent intent = IccIntent.RelativeColorimetric, int digits = RationalMath.DefaultDigits,
        IccInterpolation interpolation = IccInterpolation.Automatic)
        where T : struct, INumber<T>
    {
        RequireCmyk();
        Require(color);
        var (x, y, z) = ToConnection<T>([color.C, color.M, color.Y, color.K], intent, digits, interpolation);
        if (intent != IccIntent.AbsoluteColorimetric)
        {
            return (x, y, z);
        }

        var (w, d) = (MediaWhite, IccProfile.ConnectionWhite);
        return (x * ColorMath<T>.From(w.X / d.X), y * ColorMath<T>.From(w.Y / d.Y), z * ColorMath<T>.From(w.Z / d.Z));
    }

    /// <summary>XYZ of a CMYK colour relative to <paramref name="white"/>, adapted with the Bradford matrix.</summary>
    public Xyz<T> ToXyz<T>(
        Cmyk<T> color, IccIntent intent = IccIntent.RelativeColorimetric, int digits = RationalMath.DefaultDigits,
        WhitePoint white = WhitePoint.D65, IccInterpolation interpolation = IccInterpolation.Automatic)
        where T : struct, INumber<T>
    {
        var (x, y, z) = ToConnection(color, intent, digits, interpolation);
        var w = IccProfile.ConnectionWhite;
        var (a, b, c) = ColorSpaces.Adaptation((w.X, w.Y, w.Z), ColorSpaces.White(white)).Apply(x, y, z);
        Steps.AddFormula("CMYK to XYZ", $"(X, Y, Z) = ({a}, {b}, {c})");
        return new(a, b, c, white);
    }

    /// <summary>The unclipped sRGB value of a CMYK colour.</summary>
    public Srgb<T> ToSrgb<T>(
        Cmyk<T> color, IccIntent intent = IccIntent.RelativeColorimetric, int digits = RationalMath.DefaultDigits,
        IccInterpolation interpolation = IccInterpolation.Automatic)
        where T : struct, INumber<T>
        => ToXyz(color, intent, digits, interpolation: interpolation).ToLinearRgb().ToSrgb(digits);

    /// <summary>
    /// The CMYK value the profile gives for a colour, which is adapted from its white to the connection white first.
    /// </summary>
    public Cmyk<T> ToCmyk<T>(
        Xyz<T> color, IccIntent intent = IccIntent.RelativeColorimetric, int digits = RationalMath.DefaultDigits,
        IccInterpolation interpolation = IccInterpolation.Automatic)
        where T : struct, INumber<T>
    {
        RequireCmyk();
        if (!Enum.IsDefined(intent))
        {
            throw new ArgumentOutOfRangeException(nameof(intent));
        }

        ColorMath<T>.Require(color.X, color.Y, color.Z);
        ColorDigits.Check(digits);
        var w = IccProfile.ConnectionWhite;
        var (x, y, z) = ColorSpaces.Adaptation(ColorSpaces.White(color.White), (w.X, w.Y, w.Z)).Apply(color.X, color.Y, color.Z);
        var (a, b, c) = (ColorMath<T>.Exact(x), ColorMath<T>.Exact(y), ColorMath<T>.Exact(z));
        if (intent == IccIntent.AbsoluteColorimetric)
        {
            var m = MediaWhite;
            (a, b, c) = (a * w.X / m.X, b * w.Y / m.Y, c * w.Z / m.Z);
        }

        var values = new Rational[4];
        var table = FromPcsTable(intent);
        CheckInterpolation(interpolation, table);
        FromXyzValues(a, b, c, table, values, IccTransform.Guard(digits), interpolation);
        return new(Trim(values[0]), Trim(values[1]), Trim(values[2]), Trim(values[3]));

        T Trim(Rational value) => ColorMath<T>.From(ColorDigits.Trim(value, digits));
    }

    /// <summary>
    /// The soft proof of <paramref name="printer"/> on this device: to the printer with <paramref name="intent"/> and back with
    /// <paramref name="proofIntent"/> (relative colorimetric shows the paper as screen white, absolute colorimetric simulates
    /// the tint of the paper).
    /// </summary>
    public IccSoftProof Proof(
        IccDevice printer, IccIntent intent = IccIntent.RelativeColorimetric, IccIntent proofIntent = IccIntent.RelativeColorimetric,
        IccInterpolation interpolation = IccInterpolation.Automatic)
    {
        ArgumentNullException.ThrowIfNull(printer);
        return new(
            To(printer, intent, interpolation: interpolation), printer.To(this, proofIntent, interpolation: interpolation));
    }

    private void RequireCmyk()
    {
        if (ColorSpace != IccColorSpace.Cmyk)
        {
            throw new NotSupportedException($"This is a {ColorSpace} device, not a CMYK device.");
        }
    }

    internal static void Require<T>(Cmyk<T> color)
        where T : struct, INumber<T>
        => color.TotalInk(); // every ink in [0, 1]
}
