namespace AxiomSharp.Earth;

/// <summary>
/// The conformal transverse Mercator projection with the scale $k_0$ on the central meridian. The sphere formulas in the
/// conformal latitude $\chi$, $\xi' + i\eta'$, are corrected by the series $\xi + i\eta = \zeta' + \sum \alpha_j \sin 2j\zeta'$;
/// the coefficients are computed for the given ellipsoid to the requested precision. Then $x = x_0 + k_0 A\,\eta$ and
/// $y = y_0 + k_0 A\,\xi$, with $2\pi A$ the length of the meridian ellipse.
/// </summary>
public sealed record TransverseMercatorProjection : MapProjection
{
    /// <summary>The projection.</summary>
    /// <param name="ellipsoid">A sphere or an ellipsoid with $f \le 1/100$.</param>
    /// <param name="centralMeridian">The central meridian; zero if not given.</param>
    /// <param name="centralScale">The scale on the central meridian; one if not given.</param>
    /// <param name="falseEasting">The value of $x$ on the central meridian; zero if not given.</param>
    /// <param name="falseNorthing">The value of $y$ on the equator; zero if not given.</param>
    public TransverseMercatorProjection(Ellipsoid ellipsoid, Si<Angle> centralMeridian = default, Rational? centralScale = null,
        Si<Length> falseEasting = default, Si<Length> falseNorthing = default)
        : base(ellipsoid, centralMeridian)
    {
        if (ellipsoid.Flattening > new Rational(1, 100))
        {
            throw new NotSupportedException("The transverse Mercator series is implemented for flattenings up to 1/100.");
        }

        CentralScale = centralScale ?? Rational.One;
        if (CentralScale.Sign <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(centralScale), "The scale on the central meridian is positive.");
        }

        FalseEasting = new((falseEasting.ValueOrNull ?? EarthMath.Constant(Rational.Zero)).Simplify());
        FalseNorthing = new((falseNorthing.ValueOrNull ?? EarthMath.Constant(Rational.Zero)).Simplify());
    }

    /// <summary>The scale $k_0$ on the central meridian.</summary>
    public Rational CentralScale { get; }

    /// <summary>The value of $x$ on the central meridian.</summary>
    public SiResult<Length> FalseEasting { get; }

    /// <summary>The value of $y$ on the equator.</summary>
    public SiResult<Length> FalseNorthing { get; }

    /// <inheritdoc/>
    public override bool IsConformal => true;

    // the coefficients of mu = chi + sum alpha sin(2j chi) and chi = mu - sum beta sin(2j mu), mu the rectifying latitude
    private (Rational[] Alpha, Rational[] Beta, Rational Radius) Series(int work)
    {
        var key = (Radius(work), Ellipsoid.Flattening, work);
        if (Computed.TryGetValue(key, out var series))
        {
            return series;
        }

        // a few figures and precisions are the normal case; a sweep over many starts the cache anew
        if (Computed.Count >= 64)
        {
            Computed.Clear();
        }

        return Computed.GetOrAdd(key, Compute(work));
    }

    private static readonly System.Collections.Concurrent.ConcurrentDictionary<(Rational, Rational, int), (Rational[], Rational[], Rational)> Computed = new();

    private (Rational[] Alpha, Rational[] Beta, Rational Radius) Compute(int work) => Ellipsoid.IsSphere
        ? ([], [], Radius(work))
        : TransverseMercatorSeries.Coefficients(Radius(work), Ellipsoid, work);

    // the sphere formulas: xi' + i eta' of the conformal latitude
    private (Rational Xi, Rational Eta) Sphere(Rational phi, Rational lambda, int work)
    {
        var half = RationalMath.Pi(work) / 2;
        if (IsPole(phi, work))
        {
            return (phi.Sign * half, Rational.Zero);
        }

        var exp = RationalMath.Exp(Ellipsoid.Isometric(phi, work), work);
        var t = EarthMath.R((exp - (1 / exp)) / 2, work);
        var (s, c) = EarthMath.SinCos(lambda, work);
        var across = EarthMath.Hypot(t, c, work);
        if (EarthMath.Negligible(across, work))
        {
            throw Outside("Transverse Mercator cannot show the two points of the equator 90 degrees from the central meridian.");
        }

        var u = EarthMath.R(s / across, work);
        var eta = EarthMath.R(RationalMath.Ln(EarthMath.R(Rational.Abs(u) + EarthMath.Sqrt(1 + (u * u), work), work), work), work);
        if (!Ellipsoid.IsSphere && eta > 1)
        {
            throw Outside("The point is too far from the central meridian for the transverse Mercator series on an ellipsoid.");
        }

        return (EarthMath.Atan2(t, c, work), u.Sign * eta);
    }

    internal override ProjectedPoint Project(GeodeticPoint point, int digits, int work)
    {
        work += 10;
        var (xi, eta) = Sphere(EarthMath.Number(point.Latitude.Value, work, "latitude"), Difference(point, work), work);
        var (alpha, _, radius) = Series(work);
        var (re, im, _, _) = TransverseMercatorSeries.Sum(alpha, xi, eta, work);
        var k0a = CentralScale * radius;
        return Rounded(
            EarthMath.Number(FalseEasting.Value, work, "false easting") + (k0a * (eta + im)),
            EarthMath.Number(FalseNorthing.Value, work, "false northing") + (k0a * (xi + re)),
            digits);
    }

    internal override (Rational Phi, Rational Lambda) Unproject(Rational x, Rational y, int work)
    {
        var (_, beta, radius) = Series(work);
        var k0a = CentralScale * radius;
        var eta = EarthMath.R((x - EarthMath.Number(FalseEasting.Value, work, "false easting")) / k0a, work);
        var xi = EarthMath.R((y - EarthMath.Number(FalseNorthing.Value, work, "false northing")) / k0a, work);
        var pi = RationalMath.Pi(work);
        if (Rational.Abs(xi) - pi > EarthMath.Edge || Rational.Abs(eta) > (Ellipsoid.IsSphere ? 100 : new Rational(101, 100)))
        {
            throw Outside("The place is outside the map.");
        }

        var (re, im, _, _) = TransverseMercatorSeries.Sum(beta, xi, eta, work);
        var (s, c) = EarthMath.SinCos(EarthMath.R(xi - re, work), work);
        var exp = RationalMath.Exp(EarthMath.R(eta - im, work), work);
        var sinh = EarthMath.R((exp - (1 / exp)) / 2, work);
        var across = EarthMath.Hypot(sinh, c, work);
        if (EarthMath.Negligible(across, work))
        {
            return (s.Sign * pi / 2, Rational.Zero);
        }

        var t = EarthMath.R(Rational.Abs(s) / across, work);
        var psi = EarthMath.R(RationalMath.Ln(EarthMath.R(t + EarthMath.Sqrt(1 + (t * t), work), work), work), work);
        return (s.Sign * FromIsometric(psi, work), EarthMath.Atan2(sinh, c, work));
    }

    // conformal: the complex derivative of y + i x by psi + i lambda is k0 A (1 + sum 2j alpha_j cos 2j zeta') / cosh(psi + i lambda)
    internal override (Rational XPhi, Rational YPhi, Rational XLambda, Rational YLambda) Derivative(Rational phi, Rational lambda, int work)
    {
        var (xi, eta) = Sphere(phi, lambda, work);
        var (alpha, _, radius) = Series(work);
        var (_, _, slopeRe, slopeIm) = TransverseMercatorSeries.Sum(alpha, xi, eta, work);
        var exp = RationalMath.Exp(Ellipsoid.Isometric(phi, work), work);
        var (s, c) = EarthMath.SinCos(lambda, work);
        var coshRe = EarthMath.R((exp + (1 / exp)) / 2 * c, work);
        var coshIm = EarthMath.R((exp - (1 / exp)) / 2 * s, work);
        var scale = CentralScale * radius / ((coshRe * coshRe) + (coshIm * coshIm));
        var re = EarthMath.R(scale * (((1 + slopeRe) * coshRe) + (slopeIm * coshIm)), work);
        var im = EarthMath.R(scale * ((slopeIm * coshRe) - ((1 + slopeRe) * coshIm)), work);
        var rate = IsometricRate(phi, work);
        return (EarthMath.R(im * rate, work), EarthMath.R(re * rate, work), re, -im);
    }
}
