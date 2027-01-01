namespace AxiomSharp.Optics;

/// <summary>
/// A Jones vector $(E_x, E_y)$ of a fully polarised wave with fields varying as $e^{-i\omega t}$. Right circular light
/// (clockwise for the observer looking into the beam) is $(1, -i)/\sqrt2$.
/// </summary>
/// <remarks>Parameters with a unit take quantities such as <c>500.Nanometers()</c> or <c>30.Degrees()</c>; a plain angle is in radians.</remarks>
public sealed record JonesVector(ComplexExpression X, ComplexExpression Y)
{
    /// <summary>Linear polarisation along $x$.</summary>
    public static JonesVector Horizontal => Linear(0);

    /// <summary>Linear polarisation along $y$.</summary>
    public static JonesVector Vertical => Linear(Fn.Pi / 2);

    /// <summary>Right circular.</summary>
    public static JonesVector RightCircular => Circular(-1);

    /// <summary>Left circular.</summary>
    public static JonesVector LeftCircular => Circular(1);

    /// <summary>Linear polarisation at the angle $\theta$ to the $x$ axis.</summary>
    public static JonesVector Linear(Si<AngleKind> angle)
    {
        var (c, s) = OpticsMath.CosSin(OpticsMath.Given(angle, nameof(angle)));
        return new(OpticsMath.Real(c), OpticsMath.Real(s));
    }

    /// <summary>$|E_x|^2 + |E_y|^2$.</summary>
    public Expression Intensity => (OpticsMath.NormSquared(X) + OpticsMath.NormSquared(Y)).Tidy();

    /// <summary>The wave behind the element.</summary>
    public JonesVector Through(JonesMatrix element)
    {
        ArgumentNullException.ThrowIfNull(element);
        return new(OpticsMath.Clean((element.M11 * X) + (element.M12 * Y)), OpticsMath.Clean((element.M21 * X) + (element.M22 * Y)));
    }

    /// <summary>
    /// The Stokes vector: $S_0 = |E_x|^2 + |E_y|^2$, $S_1 = |E_x|^2 - |E_y|^2$, $S_2 = 2\operatorname{Re}(E_xE_y^*)$,
    /// $S_3 = 2\operatorname{Im}(E_xE_y^*)$ (positive for right circular).
    /// </summary>
    public StokesVector ToStokes()
    {
        var product = X * OpticsMath.Conjugate(Y);
        return new StokesVector(Intensity, (OpticsMath.NormSquared(X) - OpticsMath.NormSquared(Y)).Tidy(),
            (2 * product.Real).Tidy(), (2 * product.Imaginary).Tidy());
    }

    private static JonesVector Circular(int sign)
    {
        var half = (Fn.Sqrt(2) / 2).Tidy();
        return new(OpticsMath.Real(half), new ComplexExpression(0, (sign * half).Tidy()));
    }
}

/// <summary>A Jones matrix; <c>a.Then(b)</c> passes $a$ first. Angles are measured from the $x$ axis towards $y$.</summary>
/// <remarks>Parameters with a unit take quantities such as <c>500.Nanometers()</c> or <c>30.Degrees()</c>; a plain angle is in radians.</remarks>
public sealed record JonesMatrix(ComplexExpression M11, ComplexExpression M12, ComplexExpression M21, ComplexExpression M22)
{
    /// <summary>No element.</summary>
    public static JonesMatrix Identity => Real(1, 0, 0, 1);

    /// <summary>An ideal linear polariser with the axis at $\theta$.</summary>
    public static JonesMatrix Polariser(Si<AngleKind> angle)
    {
        var (cc, cs, ss) = Products(OpticsMath.Given(angle, nameof(angle)));
        return Real(cc, cs, cs, ss);
    }

    /// <summary>A rotation of the polarisation by $\theta$ (optical activity).</summary>
    public static JonesMatrix Rotator(Si<AngleKind> angle)
    {
        var (c, s) = OpticsMath.CosSin(OpticsMath.Given(angle, nameof(angle)));
        return Real(c, (-s).Tidy(), s, c);
    }

    /// <summary>A wave plate with the retardance $\delta$ and the fast axis at $\theta$: $R(\theta)\,\mathrm{diag}(1, e^{i\delta})\,R(-\theta)$.</summary>
    public static JonesMatrix Retarder(Si<AngleKind> retardance, Si<AngleKind> axis)
    {
        var delta = OpticsMath.Given(retardance, nameof(retardance));
        var (cc, cs, ss) = Products(OpticsMath.Given(axis, nameof(axis)));
        var (cd, sd) = OpticsMath.CosSin(delta);
        var off = new ComplexExpression((cs * (1 - cd)).Tidy(), (-cs * sd).Tidy());
        return new(
            new((cc + (ss * cd)).Tidy(), (ss * sd).Tidy()),
            off,
            off,
            new((ss + (cc * cd)).Tidy(), (cc * sd).Tidy()));
    }

    /// <summary>$\delta = \pi/2$.</summary>
    public static JonesMatrix QuarterWave(Si<AngleKind> axis) => Retarder((Expression)(Fn.Pi / 2), axis);

    /// <summary>$\delta = \pi$.</summary>
    public static JonesMatrix HalfWave(Si<AngleKind> axis) => Retarder((Expression)Fn.Pi, axis);

    /// <summary>This element followed by <paramref name="next"/>.</summary>
    public JonesMatrix Then(JonesMatrix next)
    {
        ArgumentNullException.ThrowIfNull(next);
        return next * this;
    }

    /// <summary>The matrix product; the right element is passed first.</summary>
    public static JonesMatrix operator *(JonesMatrix left, JonesMatrix right)
    {
        ArgumentNullException.ThrowIfNull(left);
        ArgumentNullException.ThrowIfNull(right);
        return new(
            OpticsMath.Clean((left.M11 * right.M11) + (left.M12 * right.M21)),
            OpticsMath.Clean((left.M11 * right.M12) + (left.M12 * right.M22)),
            OpticsMath.Clean((left.M21 * right.M11) + (left.M22 * right.M21)),
            OpticsMath.Clean((left.M21 * right.M12) + (left.M22 * right.M22)));
    }

    /// <summary>The same as <c>left * right</c>.</summary>
    public static JonesMatrix Multiply(JonesMatrix left, JonesMatrix right) => left * right;

    // cos^2, cos sin and sin^2 through the double angle, which stays rational more often
    private static (Expression, Expression, Expression) Products(Expression angle)
    {
        var (c, s) = OpticsMath.CosSin((2 * angle).Tidy());
        return (((1 + c) / 2).Tidy(), (s / 2).Tidy(), ((1 - c) / 2).Tidy());
    }

    private static JonesMatrix Real(Expression a, Expression b, Expression c, Expression d) =>
        new(OpticsMath.Real(a), OpticsMath.Real(b), OpticsMath.Real(c), OpticsMath.Real(d));
}
