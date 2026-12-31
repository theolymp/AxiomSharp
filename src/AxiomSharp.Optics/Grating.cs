namespace AxiomSharp.Optics;

/// <summary>
/// A grating with the line spacing $d$: $d(\sin\theta_m - \sin\theta_i) = m\lambda$. Both angles are measured in the
/// direction of travel, so order zero is the straight continuation of the incident beam.
/// </summary>
public sealed record Grating
{
    private const int MaxOrders = 100_000;

    /// <summary>A grating with the spacing $d$.</summary>
    public Grating(Expression spacing) => Spacing = OpticsMath.Positive(spacing, nameof(spacing));

    /// <summary>A grating with the spacing as a length (then wavelengths are lengths or metres).</summary>
    public Grating(Quantity spacing)
        : this(OpticsMath.Metres(spacing, nameof(spacing)))
    {
    }

    /// <summary>The line spacing $d$.</summary>
    public Expression Spacing { get; }

    /// <summary>A grating with so many lines per millimetre; the spacing is in metres.</summary>
    public static Grating FromLinesPerMillimetre(Expression lines) =>
        new((1 / (1000 * OpticsMath.Positive(lines, nameof(lines)))).Tidy());

    /// <summary>$\sin\theta_m = \sin\theta_i + m\lambda/d$.</summary>
    public Expression Sine(int order, Expression wavelength, Expression? incidence = null)
    {
        OpticsMath.Positive(wavelength, nameof(wavelength));
        var incident = incidence is null ? (Expression)0 : OpticsMath.CosSin(OpticsMath.QuarterRange(incidence, nameof(incidence))).Sin;
        return (incident + (order * wavelength / Spacing)).Tidy();
    }

    /// <summary>The angle of order $m$; an order that does not propagate is refused.</summary>
    public Expression Angle(int order, Expression wavelength, Expression? incidence = null)
    {
        var sine = Sine(order, wavelength, incidence);
        return OpticsMath.Sign((1 - OpticsMath.Square(sine)).Tidy()) is -1
            ? throw new InvalidOperationException($"Order {order} does not propagate: the sine would be {sine}.")
            : Fn.Asin(sine).Tidy();
    }

    /// <summary>The angle of order $m$ for a wavelength given as a length.</summary>
    public Expression Angle(int order, Quantity wavelength, Expression? incidence = null) =>
        Angle(order, OpticsMath.Metres(wavelength, nameof(wavelength)), incidence);

    /// <summary>All orders that propagate, grazing ones included; needs numbers.</summary>
    public IReadOnlyList<int> Orders(Expression wavelength, Expression? incidence = null)
    {
        var start = OpticsMath.Value(Sine(0, wavelength, incidence), 40);
        var ratio = OpticsMath.Value(Spacing / wavelength, 40);
        if (ratio > MaxOrders)
        {
            throw new InvalidOperationException($"More than {MaxOrders} orders.");
        }

        int limit = (int)Rational.Ceiling(2 * ratio).Numerator + 2;
        var orders = new List<int>();
        for (int m = -limit; m <= limit; m++)
        {
            // rough test first, the exact one only near grazing exit
            var rough = start + (m / ratio);
            var magnitude = rough < Rational.Zero ? -rough : rough;
            if (magnitude < new Rational(999_999, 1_000_000)
                || (magnitude < new Rational(1_000_001, 1_000_000)
                    && OpticsMath.Decided((1 - OpticsMath.Square(Sine(m, wavelength, incidence))).Tidy()) is 0 or 1))
            {
                orders.Add(m);
            }
        }

        return orders;
    }

    /// <summary>The resolving power $\lambda/\Delta\lambda = |m|N$ with $N$ illuminated lines.</summary>
    public static Expression ResolvingPower(int order, int lines)
    {
        ArgumentOutOfRangeException.ThrowIfZero(order);
        ArgumentOutOfRangeException.ThrowIfLessThan(lines, 1);
        return Expression.Constant(new Rational(System.Numerics.BigInteger.Abs(order) * lines, 1));
    }

    /// <summary>The smallest wavelength difference resolved, $\lambda/(|m|N)$.</summary>
    public static Expression MinimumResolvable(Expression wavelength, int order, int lines) =>
        (OpticsMath.Positive(wavelength, nameof(wavelength)) / ResolvingPower(order, lines)).Tidy();

    /// <summary>The angular dispersion $d\theta_m/d\lambda = m/(d\cos\theta_m)$; refused at grazing exit.</summary>
    public Expression AngularDispersion(int order, Expression wavelength, Expression? incidence = null)
    {
        var sine = Sine(order, wavelength, incidence);
        var radicand = (1 - OpticsMath.Square(sine)).Tidy();
        if (OpticsMath.Sign(radicand) is 0 or -1)
        {
            throw new InvalidOperationException($"Order {order} has no finite dispersion here: the sine is {sine}.");
        }

        return (order / (Spacing * Expression.Sqrt(radicand))).Tidy();
    }

    /// <summary>The range without overlap with the next order, $\lambda/|m|$.</summary>
    public static Expression FreeSpectralRange(Expression wavelength, int order)
    {
        ArgumentOutOfRangeException.ThrowIfZero(order);
        return (OpticsMath.Positive(wavelength, nameof(wavelength)) / Math.Abs(order)).Tidy();
    }
}
