namespace AxiomSharp.Earth;

/// <summary>
/// Mercator's conformal cylindrical projection: $x = a\,\Delta\lambda$, $y = a\,\psi$ with the isometric latitude
/// $\psi = \operatorname{artanh}\sin\varphi - e\,\operatorname{artanh}(e\sin\varphi)$. The poles are not on the map.
/// </summary>
public sealed record MercatorProjection : MapProjection
{
    /// <summary>The projection.</summary>
    /// <param name="ellipsoid">The sphere or ellipsoid.</param>
    /// <param name="centralMeridian">The central meridian; zero if not given.</param>
    public MercatorProjection(Ellipsoid ellipsoid, Si<Angle> centralMeridian = default)
        : base(ellipsoid, centralMeridian)
    {
    }

    /// <inheritdoc/>
    public override bool IsConformal => true;

    internal override ProjectedPoint Project(GeodeticPoint point, int digits, int work)
    {
        var phi = point.Latitude.Value;
        if (EarthMath.IsNumber(phi) && IsPole(phi.Evaluate(work), work))
        {
            throw Outside("Mercator's projection cannot show a pole.");
        }

        var psi = Fn.Atanh(Fn.Sin(phi));
        if (!Ellipsoid.IsSphere)
        {
            var e = Fn.Sqrt(EarthMath.Constant(Ellipsoid.EccentricitySquared));
            psi -= e * Fn.Atanh(e * Fn.Sin(phi));
        }

        return Exact(Ellipsoid.A * DifferenceExpression(point), Ellipsoid.A * psi);
    }

    internal override (Rational Phi, Rational Lambda) Unproject(Rational x, Rational y, int work)
    {
        var a = Radius(work);
        var lambda = EarthMath.R(x / a, work);
        if (Rational.Abs(lambda) - RationalMath.Pi(work) > EarthMath.Edge)
        {
            throw Outside("The coordinate x is beyond the edge of the map.");
        }

        var psi = EarthMath.R(y / a, work);
        if (Rational.Abs(psi) > 100)
        {
            throw Outside("The coordinate y is farther than 100 radii from the equator: not supported.");
        }

        return (FromIsometric(psi, work), lambda);
    }

    internal override (Rational XPhi, Rational YPhi, Rational XLambda, Rational YLambda) Derivative(Rational phi, Rational lambda, int work)
    {
        var a = Radius(work);
        return (Rational.Zero, EarthMath.R(a * IsometricRate(phi, work), work), a, Rational.Zero);
    }
}

/// <summary>
/// The sinusoidal equal-area projection of a sphere: $x = R\,\Delta\lambda\cos\varphi$, $y = R\,\varphi$. Parallels are true
/// to scale.
/// </summary>
public sealed record SinusoidalProjection : MapProjection
{
    /// <summary>The projection.</summary>
    /// <param name="sphere">The sphere.</param>
    /// <param name="centralMeridian">The central meridian; zero if not given.</param>
    /// <exception cref="NotSupportedException">The figure is not a sphere.</exception>
    public SinusoidalProjection(Ellipsoid sphere, Si<Angle> centralMeridian = default)
        : base(sphere, centralMeridian)
    {
        if (!sphere.IsSphere)
        {
            throw new NotSupportedException("The sinusoidal projection is implemented for spheres only.");
        }
    }

    /// <inheritdoc/>
    public override bool IsEqualArea => true;

    internal override ProjectedPoint Project(GeodeticPoint point, int digits, int work)
    {
        var phi = point.Latitude.Value;
        return Exact(Ellipsoid.A * DifferenceExpression(point) * Fn.Cos(phi), Ellipsoid.A * phi);
    }

    internal override (Rational Phi, Rational Lambda) Unproject(Rational x, Rational y, int work)
    {
        var a = Radius(work);
        var phi = EarthMath.R(y / a, work);
        var half = RationalMath.Pi(work) / 2;
        if (IsPole(phi, work) && EarthMath.Negligible(EarthMath.R(x / a, work), work))
        {
            return (phi.Sign < 0 ? -half : half, Rational.Zero);
        }

        if (Rational.Abs(phi) >= half)
        {
            throw Outside("The coordinate y is beyond a pole.");
        }

        var lambda = EarthMath.R(x / (a * EarthMath.SinCos(phi, work).Cos), work);
        if (Rational.Abs(lambda) - (2 * half) > EarthMath.Edge)
        {
            throw Outside("The place is outside the outline of the map.");
        }

        return (phi, lambda);
    }

    internal override (Rational XPhi, Rational YPhi, Rational XLambda, Rational YLambda) Derivative(Rational phi, Rational lambda, int work)
    {
        var a = Radius(work);
        var (s, c) = EarthMath.SinCos(phi, work);
        return (EarthMath.R(-a * lambda * s, work), a, EarthMath.R(a * c, work), Rational.Zero);
    }
}
