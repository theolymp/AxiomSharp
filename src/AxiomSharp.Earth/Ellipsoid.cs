using AxiomSharp.Units.Core;

namespace AxiomSharp.Earth;

/// <summary>
/// An ellipsoid of revolution with semi-major (equatorial) axis $a$ and flattening $f = (a - b)/a$; $f = 0$ is a sphere.
/// The derived values $b = a(1-f)$, $e^2 = f(2-f)$, $e'^2 = e^2/(1-e^2)$ and $n = f/(2-f)$ are exact.
/// </summary>
public sealed partial record Ellipsoid
{
    /// <summary>The ellipsoid from the equatorial axis and the flattening.</summary>
    /// <param name="semiMajorAxis">The equatorial radius; a plain number is in metres; a letter is allowed.</param>
    /// <param name="flattening">The flattening $f &lt; 1$, such as <c>1 / 298.257223563m</c>; negative for a prolate ellipsoid.</param>
    public Ellipsoid(Si<Length> semiMajorAxis, Rational flattening)
    {
        var a = semiMajorAxis.Value.Simplify();
        if (EarthMath.IsNumber(a) && a.Evaluate(30).Sign <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(semiMajorAxis), $"The semi-major axis {a} m is not positive.");
        }

        if (flattening >= Rational.One)
        {
            throw new ArgumentOutOfRangeException(nameof(flattening), $"The flattening {flattening} is not below 1.");
        }

        SemiMajorAxis = new(a);
        Flattening = flattening;
    }

    /// <summary>The ellipsoid from both axes, numbers: $f = (a-b)/a$.</summary>
    public static Ellipsoid FromAxes(Si<Length> semiMajorAxis, Si<Length> semiMinorAxis)
    {
        var a = semiMajorAxis.Value.Simplify();
        var b = semiMinorAxis.Value.Simplify();
        if (a is not ConstantExpression { Value: var x } || b is not ConstantExpression { Value: var y } || x.Sign <= 0 || y.Sign <= 0)
        {
            throw new ArgumentException($"Both axes must be positive rational numbers, not {a} and {b}.", nameof(semiMinorAxis));
        }

        return new(semiMajorAxis, (x - y) / x);
    }

    /// <summary>The sphere of the given radius.</summary>
    public static Ellipsoid Sphere(Si<Length> radius) => new(radius, Rational.Zero);

    /// <summary>The ellipsoid of the World Geodetic System 1984: $a = 6378137$ m and $1/f = 298.257223563$, both fixed by definition.</summary>
    public static Ellipsoid Wgs84 { get; } = new(new Rational(6_378_137), Rational.One / new Rational(298_257_223_563, 1_000_000_000));

    /// <summary>
    /// The ellipsoid of the Geodetic Reference System 1980: $a = 6378137$ m and $1/f = 298.257222101$. Its flattening follows
    /// from the defining constants of that system; this is the conventional value to nine decimals.
    /// </summary>
    public static Ellipsoid Grs80 { get; } = new(new Rational(6_378_137), Rational.One / new Rational(298_257_222_101, 1_000_000_000));

    /// <summary>The ellipsoid of Bessel 1841: $a = 6377397.155$ m and $1/f = 299.1528128$, the conventional values in metres.</summary>
    public static Ellipsoid Bessel1841 { get; } = new(new Rational(6_377_397_155, 1000), Rational.One / new Rational(2_991_528_128, 10_000_000));

    /// <summary>The equatorial radius $a$.</summary>
    public SiResult<Length> SemiMajorAxis { get; }

    /// <summary>The polar radius $b = a(1-f)$.</summary>
    public SiResult<Length> SemiMinorAxis => new((A * (1 - F)).Simplify());

    /// <summary>The flattening $f$.</summary>
    public Rational Flattening { get; }

    /// <summary>The squared eccentricity $e^2 = f(2-f)$.</summary>
    public Rational EccentricitySquared => Flattening * (2 - Flattening);

    /// <summary>The squared second eccentricity $e'^2 = e^2/(1-e^2)$.</summary>
    public Rational SecondEccentricitySquared => EccentricitySquared / (1 - EccentricitySquared);

    /// <summary>The third flattening $n = f/(2-f) = (a-b)/(a+b)$.</summary>
    public Rational ThirdFlattening => Flattening / (2 - Flattening);

    /// <summary>True for $f = 0$.</summary>
    public bool IsSphere => Flattening.IsZero;

    internal Expression A => SemiMajorAxis.Value;

    private Expression F => EarthMath.Constant(Flattening);

    private Expression E2 => EarthMath.Constant(EccentricitySquared);

    private Expression W(Expression latitude) => Expression.Sqrt(1 - E2 * Expression.Pow(Fn.Sin(latitude), 2));

    /// <summary>The radius of curvature along the meridian, $M = a(1-e^2)/(1-e^2\sin^2\varphi)^{3/2}$.</summary>
    public SiResult<Length> MeridianRadius(Si<Angle> latitude) =>
        new((A * (1 - E2) / Expression.Pow(W(latitude.Value), 3)).Simplify());

    /// <summary>The radius of curvature across the meridian (prime vertical), $N = a/\sqrt{1-e^2\sin^2\varphi}$.</summary>
    public SiResult<Length> PrimeVerticalRadius(Si<Angle> latitude) => new((A / W(latitude.Value)).Simplify());

    /// <summary>The Gaussian radius $\sqrt{MN} = a\sqrt{1-e^2}/(1-e^2\sin^2\varphi)$.</summary>
    public SiResult<Length> GaussianRadius(Si<Angle> latitude) =>
        new((A * Expression.Sqrt(1 - E2) / (1 - E2 * Expression.Pow(Fn.Sin(latitude.Value), 2))).Simplify());

    /// <summary>
    /// The radius of the sphere with the same area:
    /// $R^2 = \frac{a^2}{2}\left(1 + (1-e^2)\frac{\operatorname{artanh} e}{e}\right)$, with $\arctan$ and $|e|$ for a prolate ellipsoid.
    /// </summary>
    public SiResult<Length> AuthalicRadius
    {
        get
        {
            var e2 = EccentricitySquared;
            if (e2.IsZero)
            {
                return SemiMajorAxis;
            }

            var e = Expression.Sqrt(EarthMath.Constant(Rational.Abs(e2)));
            var inverse = e2.Sign > 0 ? Fn.Atanh(e) : Fn.Atan(e);
            var radius = (A * Expression.Sqrt((1 + (1 - E2) * inverse / e) / 2)).Simplify();
            Steps.Add("Radius of the sphere with the area of the ellipsoid", radius, "authalic radius");
            return new(radius);
        }
    }

    /// <summary>
    /// The length of the meridian from the equator to <paramref name="latitude"/>,
    /// $b\int_0^\beta\sqrt{1+e'^2\sin^2 t}\,dt$ with the reduced latitude $\tan\beta = (1-f)\tan\varphi$; negative in the south.
    /// Exact ($a\varphi$) on a sphere, otherwise rounded to <paramref name="digits"/> decimals of a metre.
    /// </summary>
    /// <exception cref="NotSupportedException">There are letters and the ellipsoid is not a sphere.</exception>
    public SiResult<Length> MeridianArc(Si<Angle> latitude, int digits = RationalMath.DefaultDigits)
    {
        int work = EarthMath.Work(digits);
        if (IsSphere)
        {
            return new((A * latitude.Value).Simplify());
        }

        var a = EarthMath.Number(A, work, "semi-major axis");
        var beta = ReducedLatitude(EarthMath.Number(latitude.Value, work, "latitude"), work);
        var arc = Meridian(work).At(beta) * a * (1 - Flattening);
        return new(EarthMath.Rounded(arc, digits));
    }

    internal PeriodicIntegral Meridian(int work) => Distance(SecondEccentricitySquared, work);

    // the integral of sqrt(1 + k2 sin^2): distances along a geodesic in units of b
    internal static PeriodicIntegral Distance(Rational k2, int work) =>
        new(s => EarthMath.Sqrt(1 + k2 * s, work), PeriodicIntegral.Ratio(k2.ToDouble()), work);

    // tan beta = (1 - f) tan phi, kept in [-pi/2, pi/2]
    internal Rational ReducedLatitude(Rational latitude, int work)
    {
        var (s, c) = EarthMath.SinCos(latitude, work);
        return EarthMath.Atan2((1 - Flattening) * s, Rational.Abs(c), work);
    }

    /// <summary>
    /// The earth-centred coordinates $x = (N+h)\cos\varphi\cos\lambda$, $y = (N+h)\cos\varphi\sin\lambda$,
    /// $z = (N(1-e^2)+h)\sin\varphi$, exact, letters allowed.
    /// </summary>
    public CartesianPoint ToCartesian(GeodeticPoint point)
    {
        ArgumentNullException.ThrowIfNull(point);
        var (phi, lambda, h) = (point.Latitude.Value, point.Longitude.Value, point.Height.Value);
        var n = PrimeVerticalRadius(phi).Value;
        var p = (n + h) * Fn.Cos(phi);
        var result = new CartesianPoint(
            new((p * Fn.Cos(lambda)).Simplify()),
            new((p * Fn.Sin(lambda)).Simplify()),
            new(((n * (1 - E2) + h) * Fn.Sin(phi)).Simplify()));
        Steps.Add("Coordinates from the prime vertical radius N", result.X.Value, "geodetic to Cartesian");
        return result;
    }

    /// <summary>
    /// Latitude, longitude and height of an earth-centred point, to <paramref name="digits"/> decimals. The foot of the normal
    /// $(a^2p/(t+a^2),\; b^2z/(t+b^2))$ in the meridian plane lies on the ellipse; its one root $t &gt; -b^2$ is found by
    /// Newton's method from the left, where the function is convex and decreasing.
    /// </summary>
    /// <exception cref="NotSupportedException">The ellipsoid is prolate, a coordinate has letters, or the point is the centre of a sphere.</exception>
    public GeodeticInversion ToGeodetic(CartesianPoint point, int digits = RationalMath.DefaultDigits)
    {
        ArgumentNullException.ThrowIfNull(point);
        int work = EarthMath.Work(digits) + digits;
        if (Flattening.Sign < 0)
        {
            throw new NotSupportedException("The way back to geodetic coordinates needs a sphere or an oblate ellipsoid.");
        }

        var a = EarthMath.Number(A, work, "semi-major axis");
        var x = EarthMath.Number(point.X.Value, work, "x coordinate");
        var y = EarthMath.Number(point.Y.Value, work, "y coordinate");
        var z = EarthMath.Number(point.Z.Value, work, "z coordinate");
        var (status, phi, lambda, h) = Foot(x, y, z, work);
        var result = new GeodeticPoint(
            EarthMath.Latitude(phi, digits, work), EarthMath.Longitude(lambda, digits, work, EarthMath.Rounded(lambda, digits)),
            EarthMath.Rounded(h, digits));
        return new(status, result, digits);
    }

    // x, y, z of a geodetic position, numbers only
    internal (Rational X, Rational Y, Rational Z) Cartesian(Geo geo, int work)
    {
        var a = EarthMath.Number(A, work, "semi-major axis");
        var (s, c) = EarthMath.SinCos(geo.Phi, work);
        var (sl, cl) = EarthMath.SinCos(geo.Lambda, work);
        var n = EarthMath.R(a / EarthMath.Sqrt(1 - (EccentricitySquared * s * s), work), work);
        var p = EarthMath.R((n + geo.Height) * c, work);
        return (EarthMath.R(p * cl, work), EarthMath.R(p * sl, work), EarthMath.R(((n * (1 - EccentricitySquared)) + geo.Height) * s, work));
    }

    // the geodetic coordinates of an earth-centred point, unrounded
    internal (CartesianStatus Status, Rational Phi, Rational Lambda, Rational Height) Foot(Rational x, Rational y, Rational z, int work)
    {
        var a = EarthMath.Number(A, work, "semi-major axis");
        var b = EarthMath.R(a * (1 - Flattening), work);
        var p = EarthMath.Hypot(x, y, work);
        bool onAxis = EarthMath.Negligible(p / a, work), inPlane = EarthMath.Negligible(z / a, work);
        var pi = RationalMath.Pi(work);
        var lambda = onAxis ? Rational.Zero : EarthMath.Atan2(y, x, work);
        Rational phi, h;
        var status = CartesianStatus.Unique;
        if (onAxis && inPlane && IsSphere)
        {
            throw new NotSupportedException("The centre of a sphere has no latitude: every point of the surface is equally near.");
        }

        if (onAxis)
        {
            (phi, h) = (z.Sign < 0 && !inPlane ? -pi / 2 : pi / 2, Rational.Abs(z) - b);
            status = inPlane ? CartesianStatus.SeveralNearest : CartesianStatus.PolarAxis;
        }
        else if (IsSphere)
        {
            (phi, h) = (EarthMath.Atan2(z, p, work), EarthMath.Hypot(p, z, work) - a);
        }
        else if (inPlane)
        {
            var edge = (a * a - b * b) / a;
            if (p >= edge)
            {
                (phi, h) = (Rational.Zero, p - a);
            }
            else
            {
                // two mirrored feet with cos(beta) = a p / (a^2 - b^2)
                var cb = p / edge;
                var sb = EarthMath.Sqrt(1 - cb * cb, work);
                phi = EarthMath.Atan2(a * sb, b * cb, work);
                h = -EarthMath.Hypot(a * cb - p, b * sb, work);
                status = CartesianStatus.SeveralNearest;
            }
        }
        else
        {
            var az = Rational.Abs(z);
            var t = EarthMath.R(b * az - b * b, work);
            var limit = EarthMath.Tiny(work - 8) * a * a;
            for (int i = 0; ; i++)
            {
                if (i > 400)
                {
                    throw new NotSupportedException($"The latitude did not converge; the point is too close to the singular edge.");
                }

                var u = a * p / (t + a * a);
                var v = b * az / (t + b * b);
                var value = u * u + v * v - 1;
                var slope = -2 * (u * u / (t + a * a) + v * v / (t + b * b));
                var step = EarthMath.R(value / slope, work);
                t = EarthMath.R(t - step, work);
                if (Rational.Abs(step) <= limit)
                {
                    break;
                }
            }

            var x0 = a * a * p / (t + a * a);
            var z0 = b * b * az / (t + b * b);
            phi = EarthMath.Atan2(z0 * a * a, x0 * b * b, work);
            h = EarthMath.Hypot(p - x0, az - z0, work) * t.Sign;
            phi = z.Sign < 0 ? -phi : phi;
        }

        return (status, phi, lambda, h);
    }
}
