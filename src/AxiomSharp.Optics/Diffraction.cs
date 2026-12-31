using AxiomSharp.AdvancedFunctions;

namespace AxiomSharp.Optics;

/// <summary>
/// Fraunhofer diffraction at slits and circular openings and Fresnel diffraction at a straight edge. Intensities are
/// relative to the intensity on the axis (for the edge: to the undisturbed wave); angles are in radians.
/// </summary>
public static class Diffraction
{
    private const int MaxZero = 100;

    /// <summary>
    /// One slit of width $a$: $(\sin\beta/\beta)^2$ with $\beta = \pi a\sin\theta/\lambda$; one on the axis. With letters
    /// the expression holds for $\beta \ne 0$.
    /// </summary>
    public static Expression SingleSlit(Expression width, Expression wavelength, Expression angle)
    {
        OpticsMath.NotNegative(width, nameof(width));
        OpticsMath.Positive(wavelength, nameof(wavelength));
        var (_, sine) = OpticsMath.CosSin(OpticsMath.QuarterRange(angle, nameof(angle)));
        var beta = (Fn.Pi * width * sine / wavelength).Tidy();
        if (OpticsMath.IsZero(beta))
        {
            return 1;
        }

        return OpticsMath.Multiple(beta, Fn.Pi) is not null ? 0 : OpticsMath.Square(Fn.Sin(beta) / beta).Tidy();
    }

    /// <summary>One slit, lengths as quantities.</summary>
    public static Expression SingleSlit(Quantity width, Quantity wavelength, Expression angle) =>
        SingleSlit(OpticsMath.Metres(width, nameof(width)), OpticsMath.Metres(wavelength, nameof(wavelength)), angle);

    /// <summary>
    /// $N$ slits of width $a$ at the distance $d$:
    /// $\left(\dfrac{\sin N\gamma}{N\sin\gamma}\right)^2\left(\dfrac{\sin\beta}{\beta}\right)^2$ with
    /// $\gamma = \pi d\sin\theta/\lambda$. At the principal maxima the first factor is one. Width zero is allowed (ideal
    /// slits).
    /// </summary>
    public static Expression Slits(int count, Expression width, Expression separation, Expression wavelength, Expression angle)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(count, 1);
        OpticsMath.Positive(separation, nameof(separation));
        var envelope = SingleSlit(width, wavelength, angle);
        if (count > 1 && OpticsMath.Sign((separation - width).Tidy()) is -1)
        {
            throw new ArgumentOutOfRangeException(nameof(width), "The slits overlap: the width exceeds the separation.");
        }
        var (_, sine) = OpticsMath.CosSin(angle);
        var gamma = (Fn.Pi * separation * sine / wavelength).Tidy();
        if (count == 1 || OpticsMath.Multiple(gamma, Fn.Pi) is not null)
        {
            return envelope;
        }

        var n = Expression.Constant(count);
        if (OpticsMath.Multiple(n * gamma, Fn.Pi) is not null)
        {
            return 0;
        }

        // a denominator that vanishes without being recognised must not be divided by
        OpticsMath.Decided(Fn.Sin(gamma));

        // for two slits sin 2g / (2 sin g) = cos g
        var factor = count == 2 ? Fn.Cos(gamma) : Fn.Sin((n * gamma).Tidy()) / (n * Fn.Sin(gamma));
        return (OpticsMath.Square(factor) * envelope).Tidy();
    }

    /// <summary>Two slits: $\cos^2\gamma$ times the single slit.</summary>
    public static Expression DoubleSlit(Expression width, Expression separation, Expression wavelength, Expression angle) =>
        Slits(2, width, separation, wavelength, angle);

    /// <summary>The angle of the $m$-th dark fringe of one slit, $\sin\theta = m\lambda/a$.</summary>
    public static Expression SingleSlitMinimum(int order, Expression width, Expression wavelength)
    {
        ArgumentOutOfRangeException.ThrowIfZero(order);
        OpticsMath.Positive(width, nameof(width));
        OpticsMath.Positive(wavelength, nameof(wavelength));
        var sine = (order * wavelength / width).Tidy();
        return OpticsMath.Sign((1 - OpticsMath.Square(sine)).Tidy()) is -1
            ? throw new InvalidOperationException($"There is no minimum of order {order}: the sine would be {sine}.")
            : Fn.Asin(sine).Tidy();
    }

    /// <summary>
    /// The Airy pattern of a circular opening of diameter $D$: $(2J_1(x)/x)^2$ with $x = \pi D\sin\theta/\lambda$.
    /// </summary>
    public static Expression CircularAperture(Expression diameter, Expression wavelength, Expression angle)
    {
        OpticsMath.Positive(diameter, nameof(diameter));
        OpticsMath.Positive(wavelength, nameof(wavelength));
        var (_, sine) = OpticsMath.CosSin(OpticsMath.QuarterRange(angle, nameof(angle)));
        var x = (Fn.Pi * diameter * sine / wavelength).Tidy();
        return OpticsMath.IsZero(x) ? 1 : OpticsMath.Square(2 * Fn.BesselJ(1, x) / x).Tidy();
    }

    /// <summary>The $k$-th positive zero of $J_1$ (dark ring $k$ of the Airy pattern), rounded to <paramref name="digits"/> decimals.</summary>
    public static Rational BesselZero(int order, int digits)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(order, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(order, MaxZero);
        OpticsMath.Check(digits);
        return RationalMath.Round(Zero(order, digits + 10), digits);
    }

    // Newton's method from (k + 1/4) pi, with J1' = J0 - J1/x
    private static Rational Zero(int order, int working)
    {
        var x = RationalMath.Round(RationalMath.Pi(20) * new Rational((4 * order) + 1, 4), 15);
        var tolerance = new Rational(1, System.Numerics.BigInteger.Pow(10, working - 4));
        int precision = 20;
        while (true)
        {
            var j1 = RationalSpecialFunctions.BesselJ(1, x, precision);
            var slope = RationalSpecialFunctions.BesselJ(0, x, precision) - (j1 / x);
            var step = j1 / slope;
            x = RationalMath.Round(x - step, precision);
            if (precision == working && step < tolerance && -step < tolerance)
            {
                return x;
            }

            precision = Math.Min(working, precision * 2);
        }
    }

    /// <summary>
    /// The sine of the angle of the first dark ring, $j_{11}\lambda/(\pi D) \approx 1.22\lambda/D$ (the Rayleigh limit of
    /// resolution), rounded to <paramref name="digits"/> decimals.
    /// </summary>
    public static Rational FirstDarkRingSine(Expression diameter, Expression wavelength, int digits)
    {
        OpticsMath.Positive(diameter, nameof(diameter));
        OpticsMath.Positive(wavelength, nameof(wavelength));
        OpticsMath.Check(digits);
        var ratio = OpticsMath.Value(wavelength / diameter, digits + 10);
        var sine = Zero(1, digits + 10) * ratio / RationalMath.Pi(digits + 10);
        return sine > Rational.One
            ? throw new InvalidOperationException("There is no dark ring: the opening is too small for the wavelength.")
            : RationalMath.Round(sine, digits);
    }

    /// <summary>The variable of the straight edge, $v = x\sqrt{2/(\lambda z)}$; $x$ is positive in the lit region, $z$ the distance of the screen.</summary>
    public static Expression EdgeParameter(Expression position, Expression wavelength, Expression distance)
    {
        ArgumentNullException.ThrowIfNull(position);
        OpticsMath.Positive(wavelength, nameof(wavelength));
        OpticsMath.Positive(distance, nameof(distance));
        return (position * Fn.Sqrt(2 / (wavelength * distance))).Tidy();
    }

    /// <summary>
    /// The intensity behind a straight edge in the Fresnel approximation,
    /// $\tfrac12\left[(C(v) + \tfrac12)^2 + (S(v) + \tfrac12)^2\right]$: a quarter at the geometrical shadow boundary.
    /// </summary>
    public static Expression Edge(Expression parameter)
    {
        ArgumentNullException.ThrowIfNull(parameter);
        if (OpticsMath.IsZero(parameter))
        {
            return Expression.Constant(new Rational(1, 4));
        }

        var half = Expression.Constant(new Rational(1, 2));
        return (half * (OpticsMath.Square(SpecialFunctionIntegrals.FresnelCosineIntegral(parameter) + half)
            + OpticsMath.Square(SpecialFunctionIntegrals.FresnelSineIntegral(parameter) + half))).Tidy();
    }

    /// <summary>The intensity behind a straight edge, rounded to <paramref name="digits"/> decimals.</summary>
    public static Rational Edge(Expression parameter, int digits)
    {
        ArgumentNullException.ThrowIfNull(parameter);
        OpticsMath.Check(digits);
        var v = OpticsMath.Value(parameter, digits + 10);
        var half = new Rational(1, 2);
        var c = FresnelIntegral.C(v, digits + 5) + half;
        var s = FresnelIntegral.S(v, digits + 5) + half;
        return RationalMath.Round(half * ((c * c) + (s * s)), digits);
    }
}
