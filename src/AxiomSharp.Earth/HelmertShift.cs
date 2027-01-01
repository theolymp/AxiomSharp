using AxiomSharp.Units.Core;

namespace AxiomSharp.Earth;

/// <summary>What the three rotations of a seven-parameter shift turn. The two conventions differ in their signs.</summary>
public enum RotationConvention
{
    /// <summary>The rotations turn the position vector; the frame stays.</summary>
    PositionVector = 1,

    /// <summary>The rotations turn the coordinate frame; the point stays. The signs are opposite to <see cref="PositionVector"/>.</summary>
    CoordinateFrame,
}

/// <summary>The scale difference $s$ of a shift: distances are multiplied by $1+s$. A plain number is the pure ratio $s$.</summary>
/// <param name="Value">The ratio, such as $6.7\cdot10^{-6}$.</param>
public readonly record struct ScaleDifference(Rational Value)
{
    /// <summary>A pure ratio.</summary>
    public static implicit operator ScaleDifference(Rational value) => new(value);

    /// <summary>A pure ratio.</summary>
    public static implicit operator ScaleDifference(decimal value) => new(Rational.FromDecimal(value));

    /// <summary>A pure ratio.</summary>
    public static implicit operator ScaleDifference(int value) => new(new Rational(value));
}

/// <summary>Short forms for the small units of datum shifts: <c>0.2m.ArcSeconds()</c>, <c>6.7m.PartsPerMillion()</c>.</summary>
public static class DatumShiftShortForms
{
    extension(decimal value)
    {
        /// <summary>An angle in seconds of arc.</summary>
        public Quantity ArcSeconds() => new(Rational.FromDecimal(value), "arcsec");

        /// <summary>A scale difference in millionths.</summary>
        public ScaleDifference PartsPerMillion() => new(Rational.FromDecimal(value) / 1_000_000);
    }

    extension(Rational value)
    {
        /// <summary>An angle in seconds of arc.</summary>
        public Quantity ArcSeconds() => new(value, "arcsec");

        /// <summary>A scale difference in millionths.</summary>
        public ScaleDifference PartsPerMillion() => new(value / 1_000_000);
    }
}

/// <summary>
/// The parameters of a Helmert transformation: translation $T$, small rotations $r$ and scale difference $s$. Plain numbers are
/// metres and radians.
/// </summary>
public sealed record HelmertParameters
{
    /// <summary>The parameters; rotations and scale are zero if not given.</summary>
    /// <param name="tx">The translation along $x$.</param>
    /// <param name="ty">The translation along $y$.</param>
    /// <param name="tz">The translation along $z$.</param>
    /// <param name="rx">The rotation about $x$.</param>
    /// <param name="ry">The rotation about $y$.</param>
    /// <param name="rz">The rotation about $z$.</param>
    /// <param name="scale">The scale difference.</param>
    public HelmertParameters(Si<Length> tx, Si<Length> ty, Si<Length> tz, Si<Angle> rx = default, Si<Angle> ry = default,
        Si<Angle> rz = default, ScaleDifference scale = default)
    {
        Tx = new(Numbered(tx.Value, nameof(tx)));
        Ty = new(Numbered(ty.Value, nameof(ty)));
        Tz = new(Numbered(tz.Value, nameof(tz)));
        Rx = new(Numbered(rx.ValueOrNull, nameof(rx)));
        Ry = new(Numbered(ry.ValueOrNull, nameof(ry)));
        Rz = new(Numbered(rz.ValueOrNull, nameof(rz)));
        if (scale.Value <= new Rational(-1))
        {
            throw new ArgumentOutOfRangeException(nameof(scale), "The scale factor 1 + s is positive.");
        }

        Scale = scale;
    }

    /// <summary>The translation along $x$.</summary>
    public SiResult<Length> Tx { get; }

    /// <summary>The translation along $y$.</summary>
    public SiResult<Length> Ty { get; }

    /// <summary>The translation along $z$.</summary>
    public SiResult<Length> Tz { get; }

    /// <summary>The rotation about $x$.</summary>
    public SiResult<Angle> Rx { get; }

    /// <summary>The rotation about $y$.</summary>
    public SiResult<Angle> Ry { get; }

    /// <summary>The rotation about $z$.</summary>
    public SiResult<Angle> Rz { get; }

    /// <summary>The scale difference.</summary>
    public ScaleDifference Scale { get; }

    private static Expression Numbered(Expression? value, string name)
    {
        var simplified = (value ?? EarthMath.Constant(Rational.Zero)).Simplify();
        return EarthMath.IsNumber(simplified)
            ? simplified
            : throw new ArgumentException($"The parameter {name} of a datum shift is a number, not {simplified}.", name);
    }
}

/// <summary>
/// A Helmert transformation of earth-centred coordinates, $X_t = T + (1+s)\,R\,X_s$, with the linearised rotation matrix
/// $R = I + [r\times]$ for the position vector convention and $R = I - [r\times]$ for the coordinate frame convention, as
/// published parameters are meant. The way back is the exact inverse $X_s = R^{-1}(X_t - T)/(1+s)$, not the negated parameters.
/// </summary>
public sealed class HelmertShift : DatumShift
{
    /// <summary>A shift with seven parameters.</summary>
    /// <param name="source">The datum of $X_s$.</param>
    /// <param name="target">The datum of $X_t$.</param>
    /// <param name="parameters">The parameters.</param>
    /// <param name="convention">What the rotations turn.</param>
    /// <param name="accuracy">The stated accuracy, positive.</param>
    /// <param name="area">Where the parameters hold.</param>
    /// <param name="citation">Where they come from.</param>
    public HelmertShift(Datum source, Datum target, HelmertParameters parameters, RotationConvention convention,
        Si<Length> accuracy, AreaOfUse? area = null, string? citation = null)
        : base(source, target, Stated(accuracy), area, citation)
    {
        ArgumentNullException.ThrowIfNull(parameters);
        if (!Enum.IsDefined(convention))
        {
            throw new ArgumentOutOfRangeException(nameof(convention), "Choose a rotation convention: the signs depend on it.");
        }

        Parameters = parameters;
        Convention = convention;
    }

    /// <summary>
    /// DHDN to ETRS89 for the onshore territory of the former West Germany: EPSG transformation 1776, stated accuracy 3 m,
    /// position-vector convention. It is never applied unasked; pass it to <c>To</c> like any other shift. The area of use is
    /// the bounding box of the dataset (47.27° to 55.09° north, 5.86° to 13.84° east), which also takes in neighbouring land.
    /// </summary>
    /// <remarks>
    /// The parameters come unchanged from the EPSG Geodetic Parameter Dataset, owned by the International Association of Oil
    /// and Gas Producers (IOGP). The dataset is available free of charge and without warranty, and the data themselves may
    /// not be sold. Terms of use: https://epsg.org/terms-of-use.html.
    /// </remarks>
    public static HelmertShift DhdnToEtrs89 { get; } = new(Datum.Dhdn, Datum.Etrs89,
        new HelmertParameters(
            new Rational(5981, 10).Meters(), new Rational(737, 10).Meters(), new Rational(4182, 10).Meters(),
            0.202m.ArcSeconds(), 0.045m.ArcSeconds(), (-2.455m).ArcSeconds(), 6.7m.PartsPerMillion()),
        RotationConvention.PositionVector, 3.Meters(),
        new AreaOfUse(47.27m.Degrees(), 55.09m.Degrees(), 5.86m.Degrees(), 13.84m.Degrees()),
        "EPSG transformation 1776, DHDN to ETRS89 (2); EPSG Geodetic Parameter Dataset, owned by IOGP");

    /// <summary>A shift of the origin only (three parameters).</summary>
    public static HelmertShift Translation(Datum source, Datum target, Si<Length> tx, Si<Length> ty, Si<Length> tz,
        Si<Length> accuracy, AreaOfUse? area = null, string? citation = null) =>
        new(source, target, new HelmertParameters(tx, ty, tz), RotationConvention.PositionVector, accuracy, area, citation);

    /// <summary>The parameters.</summary>
    public HelmertParameters Parameters { get; }

    /// <summary>The convention of the rotations.</summary>
    public RotationConvention Convention { get; }

    /// <summary>The stated accuracy.</summary>
    public SiResult<Length> Accuracy => new(EarthMath.Constant(NominalAccuracy));

    private static Rational Stated(Si<Length> accuracy)
    {
        var value = accuracy.Value.Simplify();
        var number = EarthMath.IsNumber(value) ? value.Evaluate(30) : Rational.Zero;
        return number.Sign > 0
            ? number
            : throw new ArgumentOutOfRangeException(nameof(accuracy), $"The stated accuracy {value} m of a datum shift is positive.");
    }

    internal override ConversionStatus Apply(ref Geo geo, bool inverse, int work, out Rational accuracy)
    {
        accuracy = NominalAccuracy;
        var (from, to) = inverse ? (Target, Source) : (Source, Target);
        var (x, y, z) = from.Ellipsoid.Cartesian(geo, work);
        var (xt, yt, zt) = Transform(x, y, z, inverse, work);
        var (_, phi, lambda, height) = to.Ellipsoid.Foot(xt, yt, zt, work);
        geo = new(phi, lambda, height);
        return ConversionStatus.Converted;
    }

    private (Rational X, Rational Y, Rational Z) Transform(Rational x, Rational y, Rational z, bool inverse, int work)
    {
        var p = Parameters;
        Rational Number(Expression value) => EarthMath.Number(value, work, "parameter of the shift");
        var sign = Convention == RotationConvention.PositionVector ? 1 : -1;
        var (rx, ry, rz) = (sign * Number(p.Rx.Value), sign * Number(p.Ry.Value), sign * Number(p.Rz.Value));
        var (tx, ty, tz) = (Number(p.Tx.Value), Number(p.Ty.Value), Number(p.Tz.Value));
        var m = 1 + p.Scale.Value;
        if (!inverse)
        {
            return (EarthMath.R(tx + (m * (x - (rz * y) + (ry * z))), work),
                EarthMath.R(ty + (m * ((rz * x) + y - (rx * z))), work),
                EarthMath.R(tz + (m * ((rx * y) - (ry * x) + z)), work));
        }

        // (I + [r x])^-1 v = (v - r x v + (r . v) r) / (1 + |r|^2)
        var (u, v, w) = ((x - tx) / m, (y - ty) / m, (z - tz) / m);
        var dot = (rx * u) + (ry * v) + (rz * w);
        var det = 1 + (rx * rx) + (ry * ry) + (rz * rz);
        return (EarthMath.R((u - ((ry * w) - (rz * v)) + (dot * rx)) / det, work),
            EarthMath.R((v - ((rz * u) - (rx * w)) + (dot * ry)) / det, work),
            EarthMath.R((w - ((rx * v) - (ry * u)) + (dot * rz)) / det, work));
    }
}

/// <summary>A point in time as a decimal year, for coordinates on moving plates.</summary>
public sealed record Epoch
{
    /// <summary>The epoch.</summary>
    /// <param name="year">The decimal year, 1900 to 2200.</param>
    public Epoch(Rational year)
    {
        if (year < new Rational(1900) || year > new Rational(2200))
        {
            throw new ArgumentOutOfRangeException(nameof(year), $"The epoch {year} is not a year between 1900 and 2200.");
        }

        Year = year;
    }

    /// <summary>The decimal year.</summary>
    public Rational Year { get; }
}

/// <summary>
/// Fourteen parameters: seven at a reference epoch $t_0$ and their yearly rates; at the epoch $t$ each is
/// $p(t) = p(t_0) + \dot p\,(t - t_0)$. It is not a <see cref="DatumShift"/> itself: <see cref="At"/> gives the shift of an epoch.
/// </summary>
public sealed class TimeDependentHelmert
{
    /// <summary>The parameters and rates.</summary>
    /// <param name="source">The source datum.</param>
    /// <param name="target">The target datum.</param>
    /// <param name="atReference">The parameters at the reference epoch.</param>
    /// <param name="perYear">Their change per year.</param>
    /// <param name="reference">The reference epoch.</param>
    /// <param name="convention">What the rotations turn.</param>
    /// <param name="accuracy">The stated accuracy.</param>
    /// <param name="area">Where the parameters hold.</param>
    /// <param name="citation">Where they come from.</param>
    public TimeDependentHelmert(Datum source, Datum target, HelmertParameters atReference, HelmertParameters perYear,
        Epoch reference, RotationConvention convention, Si<Length> accuracy, AreaOfUse? area = null, string? citation = null)
    {
        ArgumentNullException.ThrowIfNull(atReference);
        ArgumentNullException.ThrowIfNull(perYear);
        ArgumentNullException.ThrowIfNull(reference);
        AtReference = atReference;
        PerYear = perYear;
        Reference = reference;
        var checkedShift = new HelmertShift(source, target, atReference, convention, accuracy, area, citation);
        (Source, Target, Convention, Area, Citation, Accuracy) =
            (source, target, convention, area, citation, checkedShift.Accuracy);
    }

    /// <summary>The source datum.</summary>
    public Datum Source { get; }

    /// <summary>The target datum.</summary>
    public Datum Target { get; }

    /// <summary>The parameters at the reference epoch.</summary>
    public HelmertParameters AtReference { get; }

    /// <summary>The yearly rates.</summary>
    public HelmertParameters PerYear { get; }

    /// <summary>The reference epoch.</summary>
    public Epoch Reference { get; }

    /// <summary>The convention of the rotations.</summary>
    public RotationConvention Convention { get; }

    /// <summary>The stated accuracy.</summary>
    public SiResult<Length> Accuracy { get; }

    /// <summary>Where the parameters hold.</summary>
    public AreaOfUse? Area { get; }

    /// <summary>Where they come from.</summary>
    public string? Citation { get; }

    /// <summary>The seven-parameter shift at an epoch: that of the coordinates to be converted.</summary>
    /// <param name="epoch">The epoch.</param>
    public HelmertShift At(Epoch epoch)
    {
        ArgumentNullException.ThrowIfNull(epoch);
        var years = epoch.Year - Reference.Year;
        var t = EarthMath.Constant(years);
        var (p, r) = (AtReference, PerYear);
        Expression Move(Expression value, Expression rate) => (value + (t * rate)).Simplify();
        var parameters = new HelmertParameters(
            Move(p.Tx.Value, r.Tx.Value), Move(p.Ty.Value, r.Ty.Value), Move(p.Tz.Value, r.Tz.Value),
            Move(p.Rx.Value, r.Rx.Value), Move(p.Ry.Value, r.Ry.Value), Move(p.Rz.Value, r.Rz.Value),
            new ScaleDifference(p.Scale.Value + (years * r.Scale.Value)));
        return new(Source, Target, parameters, Convention, Accuracy, Area, Citation);
    }
}
