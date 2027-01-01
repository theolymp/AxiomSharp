using AxiomSharp.Units.Quantities;

namespace AxiomSharp.Biology;

/// <summary>What is at the far end of a finite cable.</summary>
public enum CableEnd
{
    /// <summary>A closed end: no current leaves along the axis.</summary>
    Sealed = 1,

    /// <summary>An end held at the resting voltage.</summary>
    Clamped = 2,
}

/// <summary>
/// A passive nerve fibre as a cylinder in the steady state: $\lambda^2 V'' = V$ with the length constant
/// $\lambda = \sqrt{R_m a / (2 R_i)}$. Voltages are counted from rest.
/// </summary>
public sealed class NerveCable
{
    /// <summary>The cable.</summary>
    /// <param name="radius">The radius $a$ (m).</param>
    /// <param name="membrane">The resistance of the membrane times its area $R_m$ (Ω·m²).</param>
    /// <param name="inside">The resistivity $R_i$ of the inside (Ω·m).</param>
    /// <param name="capacitance">The capacitance per area $C_m$ (F/m²).</param>
    public NerveCable(Si<Length> radius, Si<MembraneResistance> membrane, Si<Resistivity> inside, Si<CapacitancePerArea> capacitance)
    {
        Radius = BiologyMath.Positive(radius.Value, nameof(radius), "The radius");
        Membrane = BiologyMath.Positive(membrane.Value, nameof(membrane), "The membrane resistance");
        Inside = BiologyMath.Positive(inside.Value, nameof(inside), "The resistivity");
        Capacitance = BiologyMath.Positive(capacitance.Value, nameof(capacitance), "The capacitance per area");
    }

    /// <summary>$a$ in m.</summary>
    public Expression Radius { get; }

    /// <summary>$R_m$ in Ω·m².</summary>
    public Expression Membrane { get; }

    /// <summary>$R_i$ in Ω·m.</summary>
    public Expression Inside { get; }

    /// <summary>$C_m$ in F/m².</summary>
    public Expression Capacitance { get; }

    /// <summary>$\lambda = \sqrt{R_m a/(2R_i)}$.</summary>
    public SiResult<Length> LengthConstant => new(Fn.Sqrt((Membrane * Radius / (2 * Inside)).Simplify()).Simplify());

    /// <summary>$\tau = R_m C_m$, independent of the radius.</summary>
    public SiResult<Duration> TimeConstant => new((Membrane * Capacitance).Simplify());

    // the axial resistance of one length constant, R_i lambda / (pi a^2)
    private Expression Characteristic => (Inside * LengthConstant.Value / (Expression.Pi * Radius * Radius)).Simplify();

    /// <summary>The input resistance of a cable that starts at the electrode and never ends, $R_i \lambda / (\pi a^2)$.</summary>
    public SiResult<ElectricResistance> SemiInfiniteInputResistance => new(Characteristic);

    /// <summary>The input resistance in the middle of a cable that is infinite both ways: half of the semi-infinite one.</summary>
    public SiResult<ElectricResistance> InfiniteInputResistance => new((Characteristic / 2).Simplify());

    /// <summary>The input resistance at one end of a cable of finite length: $R_\infty \coth(L/\lambda)$ sealed, $R_\infty\tanh(L/\lambda)$ clamped.</summary>
    public SiResult<ElectricResistance> InputResistance(Si<Length> length, CableEnd end)
    {
        var l = BiologyMath.Positive(length.Value, nameof(length), "The length");
        var x = (l / LengthConstant.Value).Simplify();
        var factor = Check(end) == CableEnd.Sealed ? Fn.Cosh(x) / Fn.Sinh(x) : Fn.Sinh(x) / Fn.Cosh(x);
        return new((Characteristic * factor).Simplify());
    }

    /// <summary>$V(x)/V(0) = e^{-|x|/\lambda}$ at a distance from the electrode on an infinite cable.</summary>
    public Expression Attenuation(Si<Length> distance)
    {
        var x = BiologyMath.NotNegative(distance.Value, nameof(distance), "The distance");
        return Expression.Exp(-x / LengthConstant.Value).Simplify();
    }

    /// <summary>
    /// $V(x)/V(0)$ on a finite cable fed at $x = 0$: $\cosh\frac{L-x}{\lambda}/\cosh\frac L\lambda$ with a sealed end,
    /// $\sinh\frac{L-x}{\lambda}/\sinh\frac L\lambda$ with a clamped one.
    /// </summary>
    public Expression Attenuation(Si<Length> distance, Si<Length> length, CableEnd end)
    {
        var x = BiologyMath.NotNegative(distance.Value, nameof(distance), "The distance");
        var l = BiologyMath.Positive(length.Value, nameof(length), "The length");
        var beyond = (l - x).Simplify();
        if (beyond.GetVariables().Count == 0 && BiologyMath.Sign(beyond) is -1)
        {
            throw new ArgumentOutOfRangeException(nameof(distance), $"The distance {x} m lies beyond the end of the cable at {l} m.");
        }

        var lambda = LengthConstant.Value;
        var (near, whole) = ((beyond / lambda).Simplify(), (l / lambda).Simplify());
        var ratio = Check(end) == CableEnd.Sealed ? Fn.Cosh(near) / Fn.Cosh(whole) : Fn.Sinh(near) / Fn.Sinh(whole);
        return ratio.Simplify();
    }

    private static CableEnd Check(CableEnd end) => end is CableEnd.Sealed or CableEnd.Clamped
        ? end
        : throw new ArgumentOutOfRangeException(nameof(end), $"{end} is no end of a cable: Sealed or Clamped.");
}
