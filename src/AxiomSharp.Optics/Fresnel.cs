namespace AxiomSharp.Optics;

/// <summary>The two linear polarisations at an interface.</summary>
public enum Polarisation
{
    /// <summary>Electric field perpendicular to the plane of incidence.</summary>
    S,

    /// <summary>Electric field in the plane of incidence.</summary>
    P,
}

/// <summary>
/// Fresnel coefficients of a plane interface from a transparent medium $n_1$ to $n_2$ at the angle of incidence $\theta$.
/// </summary>
/// <remarks>
/// With $c_1 = \cos\theta$ and $c_2 = \sqrt{1 - (n_1\sin\theta/n_2)^2}$:
/// $$r_s = \frac{n_1c_1 - n_2c_2}{n_1c_1 + n_2c_2},\quad r_p = \frac{n_2c_1 - n_1c_2}{n_2c_1 + n_1c_2},\quad
/// t_s = \frac{2n_1c_1}{n_1c_1 + n_2c_2},\quad t_p = \frac{2n_1c_1}{n_2c_1 + n_1c_2},$$
/// so $r_p = -r_s$ at normal incidence. $R = |r|^2$ and $T = \frac{n_2 c_2}{n_1 c_1}|t|^2$ with $R + T = 1$. Beyond the
/// critical angle $c_2 = i\sqrt{(n_1\sin\theta/n_2)^2 - 1}$, $|r| = 1$ and the transmitted wave is evanescent. An absorbing
/// second medium is supported at normal incidence.
/// </remarks>
/// <remarks>Parameters with a unit take quantities such as <c>500.Nanometers()</c> or <c>30.Degrees()</c>; a plain angle is in radians.</remarks>
public sealed partial record FresnelCoefficients
{
    private readonly Expression _n1;
    private readonly RefractiveIndex _n2;
    private readonly Expression _c1;
    private readonly Expression _c2;    // |c2| in total reflection

    private FresnelCoefficients(Expression n1, RefractiveIndex n2, Expression c1, Expression c2, bool total, ImmutableArray<Condition> conditions) =>
        (_n1, _n2, _c1, _c2, IsTotalReflection, Conditions) = (n1, n2, c1, c2, total, conditions);

    /// <summary>True beyond the critical angle.</summary>
    public bool IsTotalReflection { get; }

    /// <summary>What letters have to satisfy.</summary>
    public ImmutableArray<Condition> Conditions { get; }

    /// <summary>The coefficients at normal incidence (<paramref name="incidence"/> null) or at an angle in radians.</summary>
    public static FresnelCoefficients At(Expression n1, RefractiveIndex n2, Si<AngleKind>? incidence = null)
    {
        OpticsMath.Positive(n1, nameof(n1));
        if (incidence?.ValueOrNull is not { } angle || OpticsMath.IsZero(angle))
        {
            return new(n1, n2, 1, 1, false, []);
        }

        OpticsMath.NotNegative(angle, nameof(incidence));
        if (OpticsMath.Sign((angle - Fn.Pi / 2).Tidy()) >= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(incidence), "The angle of incidence lies below pi/2.");
        }

        if (!n2.IsTransparent)
        {
            throw new NotSupportedException("An absorbing medium is supported at normal incidence only.");
        }

        var (cosine, sineIncidence) = OpticsMath.CosSin(angle);
        var sine = (n1 * sineIncidence / n2.N).Tidy();
        var radicand = (1 - OpticsMath.Square(sine)).Tidy();
        var sign = OpticsMath.Decided(radicand);
        var total = sign < 0;
        var c2 = Expression.Sqrt(total ? (-radicand).Tidy() : radicand).Tidy();
        ImmutableArray<Condition> conditions = sign is null ? [radicand > 0] : [];
        if (angle.GetVariables().Count > 0)
        {
            conditions = [.. conditions, angle >= 0, angle < (Fn.Pi / 2).Tidy()];
        }

        return new(n1, n2, cosine, c2, total, conditions);
    }

    /// <summary>The amplitude reflection coefficient.</summary>
    public ComplexExpression Reflection(Polarisation polarisation)
    {
        var n1 = OpticsMath.Real(_n1);
        var c1 = OpticsMath.Real(_c1);
        var n2 = _n2.Complex;
        var c2 = IsTotalReflection ? new ComplexExpression(0, _c2) : OpticsMath.Real(_c2);
        var (a, b) = polarisation == Polarisation.S ? (n1 * c1, n2 * c2) : (n2 * c1, n1 * c2);
        return OpticsMath.Divide(a - b, a + b);
    }

    /// <summary>The amplitude transmission coefficient.</summary>
    /// <exception cref="InvalidOperationException">Total reflection: the transmitted wave is evanescent.</exception>
    public ComplexExpression Transmission(Polarisation polarisation)
    {
        RequireTransmission();
        var n1 = OpticsMath.Real(_n1);
        var c1 = OpticsMath.Real(_c1);
        var n2 = _n2.Complex;
        var c2 = OpticsMath.Real(_c2);
        var denominator = polarisation == Polarisation.S ? n1 * c1 + n2 * c2 : n2 * c1 + n1 * c2;
        return OpticsMath.Divide(2 * _n1 * c1, denominator);
    }

    private void RequireTransmission()
    {
        if (IsTotalReflection)
        {
            throw new InvalidOperationException("Total internal reflection: the transmitted wave is evanescent and carries no power away.");
        }
    }

    /// <summary>The reflected part of the power, $|r|^2$.</summary>
    public Expression Reflectance(Polarisation polarisation) =>
        IsTotalReflection ? 1 : OpticsMath.NormSquared(Reflection(polarisation));

    /// <summary>The transmitted part of the power, $\operatorname{Re}(n_2) c_2/(n_1 c_1)\,|t|^2$ (0 for total reflection).</summary>
    public Expression Transmittance(Polarisation polarisation) => IsTotalReflection
        ? 0
        : (_n2.N * _c2 / (_n1 * _c1) * OpticsMath.NormSquared(Transmission(polarisation))).Tidy();

    /// <summary>The reflectance of unpolarised light, the mean of s and p.</summary>
    public Expression UnpolarisedReflectance() => ((Reflectance(Polarisation.S) + Reflectance(Polarisation.P)) / 2).Tidy();

    /// <summary>
    /// The phase of the reflected wave in total reflection, $-2\arctan(n_2|c_2|/(n_1c_1))$ for s and
    /// $-2\arctan(n_1|c_2|/(n_2c_1))$ for p.
    /// </summary>
    /// <exception cref="InvalidOperationException">No total reflection: take the argument of <see cref="Reflection"/>.</exception>
    public SiResult<AngleKind> TotalReflectionPhase(Polarisation polarisation)
    {
        if (!IsTotalReflection)
        {
            throw new InvalidOperationException("The phase formula belongs to total reflection; otherwise use Reflection.");
        }

        var ratio = polarisation == Polarisation.S ? _n2.N * _c2 / (_n1 * _c1) : _n1 * _c2 / (_n2.N * _c1);
        return new((-2 * Fn.Atan(ratio.Tidy())).Tidy());
    }
}
