namespace AxiomSharp.Earth;

/// <summary>A conic projection: parallels are arcs of circles of radius $\rho(\varphi)$, meridians radii at the angle $n\,\Delta\lambda$.</summary>
public abstract record ConicProjection : MapProjection
{
    private protected ConicProjection(Ellipsoid ellipsoid, Si<Angle> firstParallel, Si<Angle> secondParallel,
        Si<Angle> originLatitude, Si<Angle> centralMeridian)
        : base(ellipsoid, centralMeridian)
    {
        FirstParallel = Parallel(firstParallel);
        SecondParallel = Parallel(secondParallel);
        var origin = originLatitude.ValueOrNull ?? EarthMath.Constant(Rational.Zero);
        OriginLatitude = new GeodeticPoint(origin, 0).Latitude;
        var sum = EarthMath.Number(FirstParallel.Value, 40, "standard parallel") + EarthMath.Number(SecondParallel.Value, 40, "standard parallel");
        if (EarthMath.Negligible(sum, 40))
        {
            throw new ArgumentException("Standard parallels symmetric to the equator give no cone: use a cylindrical projection.", nameof(secondParallel));
        }

        static SiResult<Angle> Parallel(Si<Angle> value)
        {
            var latitude = new GeodeticPoint(value, 0).Latitude;
            if (IsPole(EarthMath.Number(latitude.Value, 40, "standard parallel"), 40))
            {
                throw new ArgumentOutOfRangeException(nameof(value), "A standard parallel cannot be a pole.");
            }

            return latitude;
        }
    }

    /// <summary>The first standard parallel.</summary>
    public SiResult<Angle> FirstParallel { get; }

    /// <summary>The second standard parallel, which may equal the first.</summary>
    public SiResult<Angle> SecondParallel { get; }

    /// <summary>The latitude of the point at $x = y = 0$ on the central meridian.</summary>
    public SiResult<Angle> OriginLatitude { get; }

    // cone constant n and the radius of a parallel; rho has the sign of n
    private protected abstract (Rational N, Rational Rho, Rational Rate) Cone(Rational phi, int work, bool rate);

    private protected abstract Rational FromRadius(Rational n, Rational rho, int work);

    private protected Rational Parallel(Expression latitude, int work) => EarthMath.Number(latitude, work, "standard parallel");

    // m = cos(phi) / sqrt(1 - e^2 sin^2 phi)
    private protected Rational ParallelRadius(Rational phi, int work)
    {
        var (s, c) = EarthMath.SinCos(phi, work);
        return EarthMath.R(c / EarthMath.Sqrt(1 - (Ellipsoid.EccentricitySquared * s * s), work), work);
    }

    internal override ProjectedPoint Project(GeodeticPoint point, int digits, int work)
    {
        work += 10;
        var phi = EarthMath.Number(point.Latitude.Value, work, "latitude");
        var (n, rho, _) = Cone(phi, work, false);
        var origin = Cone(Parallel(OriginLatitude.Value, work), work, false).Rho;
        var (s, c) = EarthMath.SinCos(EarthMath.R(n * Difference(point, work), work), work);
        return Rounded(rho * s, origin - (rho * c), digits);
    }

    internal override (Rational Phi, Rational Lambda) Unproject(Rational x, Rational y, int work)
    {
        var (n, origin, _) = Cone(Parallel(OriginLatitude.Value, work), work, false);
        int sign = n.Sign;
        var dy = origin - y;
        var rho = EarthMath.Hypot(x, dy, work);
        if (EarthMath.Negligible(EarthMath.R(rho / Radius(work), work), work))
        {
            return (FromRadius(n, Rational.Zero, work), Rational.Zero);
        }

        var theta = EarthMath.Atan2(sign * x, sign * dy, work);
        if (rho < EarthMath.Edge && Rational.Abs(EarthMath.R(theta / n, work)) > RationalMath.Pi(work))
        {
            return (FromRadius(n, Rational.Zero, work), Rational.Zero);
        }

        var lambda = EarthMath.R(theta / n, work);
        if (Rational.Abs(lambda) - RationalMath.Pi(work) > EarthMath.Edge)
        {
            throw Outside("The place is in the gap of the cone: no point of the earth is shown there.");
        }

        return (FromRadius(n, sign * rho, work), lambda);
    }

    internal override (Rational XPhi, Rational YPhi, Rational XLambda, Rational YLambda) Derivative(Rational phi, Rational lambda, int work)
    {
        var (n, rho, rate) = Cone(phi, work, true);
        var (s, c) = EarthMath.SinCos(EarthMath.R(n * lambda, work), work);
        return (EarthMath.R(rate * s, work), EarthMath.R(-rate * c, work), EarthMath.R(rho * n * c, work), EarthMath.R(rho * n * s, work));
    }
}

/// <summary>
/// Lambert's conformal conic projection with two standard parallels (which may be equal): $\rho = aF e^{-n\psi}$,
/// $n = \ln(m_1/m_2) / (\psi_2 - \psi_1)$, $m = \cos\varphi/\sqrt{1-e^2\sin^2\varphi}$. The pole opposite to the cone is not on the map.
/// </summary>
public sealed record LambertConformalConicProjection : ConicProjection
{
    /// <summary>The projection.</summary>
    /// <param name="ellipsoid">The sphere or ellipsoid.</param>
    /// <param name="firstParallel">The first standard parallel.</param>
    /// <param name="secondParallel">The second standard parallel.</param>
    /// <param name="originLatitude">The latitude of the origin; zero if not given.</param>
    /// <param name="centralMeridian">The central meridian; zero if not given.</param>
    /// <exception cref="ArgumentException">The parallels are symmetric to the equator, or one is a pole.</exception>
    public LambertConformalConicProjection(Ellipsoid ellipsoid, Si<Angle> firstParallel, Si<Angle> secondParallel,
        Si<Angle> originLatitude = default, Si<Angle> centralMeridian = default)
        : base(ellipsoid, firstParallel, secondParallel, originLatitude, centralMeridian)
    {
    }

    /// <inheritdoc/>
    public override bool IsConformal => true;

    private (Rational N, Rational F) Constants(int work)
    {
        var phi1 = Parallel(FirstParallel.Value, work);
        var phi2 = Parallel(SecondParallel.Value, work);
        var m1 = ParallelRadius(phi1, work);
        var psi1 = Ellipsoid.Isometric(phi1, work);
        var n = EarthMath.Negligible(phi1 - phi2, work)
            ? EarthMath.SinCos(phi1, work).Sin
            : EarthMath.R(RationalMath.Ln(EarthMath.R(m1 / ParallelRadius(phi2, work), work), work) / (Ellipsoid.Isometric(phi2, work) - psi1), work);
        var f = EarthMath.R(m1 * RationalMath.Exp(EarthMath.R(n * psi1, work), work) / n, work);
        return (n, f);
    }

    private protected override (Rational N, Rational Rho, Rational Rate) Cone(Rational phi, int work, bool rate)
    {
        var (n, f) = Constants(work);
        if (IsPole(phi, work))
        {
            return phi.Sign == n.Sign
                ? (n, Rational.Zero, Rational.Zero)
                : throw Outside("Lambert's conic projection cannot show the pole opposite to its cone.");
        }

        var rho = EarthMath.R(Radius(work) * f * RationalMath.Exp(EarthMath.R(-n * Ellipsoid.Isometric(phi, work), work), work), work);
        return (n, rho, rate ? EarthMath.R(-n * rho * IsometricRate(phi, work), work) : Rational.Zero);
    }

    private protected override Rational FromRadius(Rational n, Rational rho, int work)
    {
        if (rho.IsZero)
        {
            return n.Sign * RationalMath.Pi(work) / 2;
        }

        var (_, f) = Constants(work);
        var ratio = EarthMath.R(rho / (Radius(work) * f), work);
        if (ratio.Sign <= 0)
        {
            throw Outside("No point of the earth is shown there.");
        }

        var psi = EarthMath.R(-RationalMath.Ln(ratio, work) / n, work);
        return Rational.Abs(psi) <= 100 ? FromIsometric(psi, work) : throw Outside("The place is too close to a pole to be resolved.");
    }
}

/// <summary>
/// Albers' equal-area conic projection: $\rho = a\sqrt{C - nq}/n$ with $n = (m_1^2 - m_2^2)/(q_2 - q_1)$,
/// $C = m_1^2 + n q_1$ and the authalic function $q$, on a sphere $q = 2\sin\varphi$.
/// </summary>
public sealed record AlbersEqualAreaProjection : ConicProjection
{
    /// <summary>The projection.</summary>
    /// <param name="ellipsoid">The sphere or ellipsoid.</param>
    /// <param name="firstParallel">The first standard parallel.</param>
    /// <param name="secondParallel">The second standard parallel.</param>
    /// <param name="originLatitude">The latitude of the origin; zero if not given.</param>
    /// <param name="centralMeridian">The central meridian; zero if not given.</param>
    /// <exception cref="ArgumentException">The parallels are symmetric to the equator, or one is a pole.</exception>
    public AlbersEqualAreaProjection(Ellipsoid ellipsoid, Si<Angle> firstParallel, Si<Angle> secondParallel,
        Si<Angle> originLatitude = default, Si<Angle> centralMeridian = default)
        : base(ellipsoid, firstParallel, secondParallel, originLatitude, centralMeridian)
    {
    }

    /// <inheritdoc/>
    public override bool IsEqualArea => true;

    // q as a function of u = sin(phi)
    private Rational Q(Rational u, int work)
    {
        var e2 = Ellipsoid.EccentricitySquared;
        if (e2.IsZero)
        {
            return 2 * u;
        }

        var e = EarthMath.Sqrt(e2, work);
        return EarthMath.R((1 - e2) * ((u / (1 - (e2 * u * u))) + (EarthMath.Atanh(EarthMath.R(e * u, work), work) / e)), work);
    }

    private Rational QRate(Rational u, int work)
    {
        var e2 = Ellipsoid.EccentricitySquared;
        var w = 1 - (e2 * u * u);
        return EarthMath.R(2 * (1 - e2) / (w * w), work);
    }

    private (Rational N, Rational C) Constants(int work)
    {
        var phi1 = Parallel(FirstParallel.Value, work);
        var phi2 = Parallel(SecondParallel.Value, work);
        var u1 = EarthMath.SinCos(phi1, work).Sin;
        var m1 = ParallelRadius(phi1, work);
        var m2 = ParallelRadius(phi2, work);
        var n = EarthMath.Negligible(phi1 - phi2, work)
            ? u1
            : EarthMath.R(((m1 * m1) - (m2 * m2)) / (Q(EarthMath.SinCos(phi2, work).Sin, work) - Q(u1, work)), work);
        return (n, EarthMath.R((m1 * m1) + (n * Q(u1, work)), work));
    }

    private protected override (Rational N, Rational Rho, Rational Rate) Cone(Rational phi, int work, bool rate)
    {
        var (n, c) = Constants(work);
        var (s, cos) = EarthMath.SinCos(phi, work);
        var a = Radius(work);
        var rho = EarthMath.R(a * EarthMath.Sqrt(c - (n * Q(s, work)), work) / n, work);
        var slope = rate ? EarthMath.R(-a * a * QRate(s, work) * cos / (2 * n * rho), work) : Rational.Zero;
        return (n, rho, slope);
    }

    private protected override Rational FromRadius(Rational n, Rational rho, int work)
    {
        var (_, c) = Constants(work);
        var t = EarthMath.R(rho * n / Radius(work), work);
        var q = EarthMath.R((c - (t * t)) / n, work);
        var pole = Q(Rational.One, work);
        var half = RationalMath.Pi(work) / 2;
        if (EarthMath.Negligible(Rational.Abs(q) - pole, work) || (Rational.Abs(q) > pole && Rational.Abs(q) - pole < EarthMath.Edge))
        {
            return q.Sign * half;
        }

        if (Rational.Abs(q) > pole)
        {
            throw Outside("No point of the earth is shown there: the place is beyond a pole.");
        }

        var u = EarthMath.R(q / pole, work);
        for (int i = 0; i < 100; i++)
        {
            var step = EarthMath.R((q - Q(u, work)) / QRate(u, work), work);
            u += step;
            if (EarthMath.Negligible(step, work))
            {
                return EarthMath.Atan2(u, EarthMath.Sqrt(1 - (u * u), work), work);
            }
        }

        throw new InvalidOperationException("The latitude did not converge.");
    }
}
