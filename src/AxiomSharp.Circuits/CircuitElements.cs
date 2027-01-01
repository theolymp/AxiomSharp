using AxiomSharp.Units.Quantities;

namespace AxiomSharp.Circuits;

/// <summary>
/// An element of a circuit. Its current is counted from <paramref name="First"/> through the element to <paramref name="Second"/>, its
/// voltage is $v(\text{First}) - v(\text{Second})$ (passive sign convention, for sources too), so $p = v i$ is the power the element
/// absorbs and is negative for an element that delivers power.
/// </summary>
/// <param name="Name">The unique name of the element.</param>
/// <param name="First">The first terminal.</param>
/// <param name="Second">The second terminal.</param>
public abstract record CircuitElement(string Name, CircuitNode First, CircuitNode Second);

/// <summary>A resistor, $v = R i$.</summary>
/// <param name="Name">The unique name of the element.</param>
/// <param name="First">The first terminal.</param>
/// <param name="Second">The second terminal.</param>
/// <param name="Resistance">$R$, a rational function of letters; not identically zero.</param>
public sealed record Resistor(string Name, CircuitNode First, CircuitNode Second, Expression Resistance) : CircuitElement(Name, First, Second)
{
    /// <summary>Resistor with its value given as a quantity with a unit.</summary>
    public Resistor(string name, CircuitNode first, CircuitNode second, Si<ElectricResistance> resistance)
        : this(name, first, second, resistance.Value) { }
}

/// <summary>A capacitor, $I(s) = sC V(s)$; open in DC.</summary>
/// <param name="Name">The unique name of the element.</param>
/// <param name="First">The first terminal.</param>
/// <param name="Second">The second terminal.</param>
/// <param name="Capacitance">$C$.</param>
public sealed record Capacitor(string Name, CircuitNode First, CircuitNode Second, Expression Capacitance) : CircuitElement(Name, First, Second)
{
    /// <summary>Capacitor with its value given as a quantity with a unit.</summary>
    public Capacitor(string name, CircuitNode first, CircuitNode second, Si<Capacitance> capacitance)
        : this(name, first, second, capacitance.Value) { }

    /// <summary>$v(\text{First}) - v(\text{Second})$ at $0^-$, read by the s-domain and transient analyses; <c>null</c> is zero.</summary>
    public Si<ElectricPotential> InitialVoltage { get; init; }
}

/// <summary>An inductor, $V(s) = sL I(s)$; a short in DC.</summary>
/// <param name="Name">The unique name of the element.</param>
/// <param name="First">The first terminal.</param>
/// <param name="Second">The second terminal.</param>
/// <param name="Inductance">$L$.</param>
public sealed record Inductor(string Name, CircuitNode First, CircuitNode Second, Expression Inductance) : CircuitElement(Name, First, Second)
{
    /// <summary>Inductor with its value given as a quantity with a unit.</summary>
    public Inductor(string name, CircuitNode first, CircuitNode second, Si<Inductance> inductance)
        : this(name, first, second, inductance.Value) { }

    /// <summary>The current from <c>First</c> to <c>Second</c> at $0^-$, read by the s-domain and transient analyses; <c>null</c> is zero.</summary>
    public Si<ElectricCurrent> InitialCurrent { get; init; }
}

/// <summary>An independent voltage source: $v(\text{First}) - v(\text{Second}) = U$.</summary>
/// <param name="Name">The unique name of the element.</param>
/// <param name="First">The positive terminal.</param>
/// <param name="Second">The negative terminal.</param>
/// <param name="Voltage">$U$; in the s-domain its Laplace transform (for steps and signals in time see <c>SolveTransient</c>).</param>
public sealed record VoltageSource(string Name, CircuitNode First, CircuitNode Second, Expression Voltage) : CircuitElement(Name, First, Second)
{
    /// <summary>VoltageSource with its value given as a quantity with a unit.</summary>
    public VoltageSource(string name, CircuitNode first, CircuitNode second, Si<ElectricPotential> voltage)
        : this(name, first, second, voltage.Value) { }

    /// <summary>
    /// For <see cref="Circuit.SolveAc(Si{AngularFrequency}, AmplitudeScale)"/>: the phase $\varphi$ in radians against $\cos\omega t$; the value is then the
    /// amplitude. <c>null</c> is zero.
    /// </summary>
    public Si<Angle> Phase { get; init; }

    /// <summary>The angular frequency $\omega \gt 0$ of this source, for <see cref="Circuit.SolveAc(AmplitudeScale)"/>.</summary>
    public Si<AngularFrequency> AngularFrequency { get; init; }
}

/// <summary>An independent current source that drives the current $J$ from <c>First</c> through itself to <c>Second</c>.</summary>
/// <param name="Name">The unique name of the element.</param>
/// <param name="First">The terminal the current is drawn from.</param>
/// <param name="Second">The terminal the current is pushed into.</param>
/// <param name="Current">$J$; in the s-domain its Laplace transform.</param>
public sealed record CurrentSource(string Name, CircuitNode First, CircuitNode Second, Expression Current) : CircuitElement(Name, First, Second)
{
    /// <summary>CurrentSource with its value given as a quantity with a unit.</summary>
    public CurrentSource(string name, CircuitNode first, CircuitNode second, Si<ElectricCurrent> current)
        : this(name, first, second, current.Value) { }

    /// <summary>
    /// For <see cref="Circuit.SolveAc(Si{AngularFrequency}, AmplitudeScale)"/>: the phase $\varphi$ in radians against $\cos\omega t$; the value is then the
    /// amplitude. <c>null</c> is zero.
    /// </summary>
    public Si<Angle> Phase { get; init; }

    /// <summary>The angular frequency $\omega \gt 0$ of this source, for <see cref="Circuit.SolveAc(AmplitudeScale)"/>.</summary>
    public Si<AngularFrequency> AngularFrequency { get; init; }
}

/// <summary>A voltage-controlled voltage source: $v(\text{First}) - v(\text{Second}) = \mu (v(c_+) - v(c_-))$.</summary>
/// <param name="Name">The unique name of the element.</param>
/// <param name="First">The positive terminal.</param>
/// <param name="Second">The negative terminal.</param>
/// <param name="ControlPositive">$c_+$; the control terminals draw no current.</param>
/// <param name="ControlNegative">$c_-$.</param>
/// <param name="Gain">$\mu$.</param>
public sealed record VoltageControlledVoltageSource(
    string Name, CircuitNode First, CircuitNode Second, CircuitNode ControlPositive, CircuitNode ControlNegative, Expression Gain)
    : CircuitElement(Name, First, Second);

/// <summary>A voltage-controlled current source: the current from <c>First</c> to <c>Second</c> is $g (v(c_+) - v(c_-))$.</summary>
/// <param name="Name">The unique name of the element.</param>
/// <param name="First">The terminal the current is drawn from.</param>
/// <param name="Second">The terminal the current is pushed into.</param>
/// <param name="ControlPositive">$c_+$; the control terminals draw no current.</param>
/// <param name="ControlNegative">$c_-$.</param>
/// <param name="Transconductance">$g$.</param>
public sealed record VoltageControlledCurrentSource(
    string Name, CircuitNode First, CircuitNode Second, CircuitNode ControlPositive, CircuitNode ControlNegative, Expression Transconductance)
    : CircuitElement(Name, First, Second)
{
    /// <summary>The source with its transconductance given as a quantity in siemens.</summary>
    public VoltageControlledCurrentSource(string name, CircuitNode first, CircuitNode second, CircuitNode controlPositive,
        CircuitNode controlNegative, Si<ElectricConductance> transconductance)
        : this(name, first, second, controlPositive, controlNegative, transconductance.Value) { }
}

/// <summary>A current-controlled voltage source: $v(\text{First}) - v(\text{Second}) = r i_c$.</summary>
/// <param name="Name">The unique name of the element.</param>
/// <param name="First">The positive terminal.</param>
/// <param name="Second">The negative terminal.</param>
/// <param name="Control">The name of the element whose current $i_c$ controls the source.</param>
/// <param name="Transresistance">$r$.</param>
public sealed record CurrentControlledVoltageSource(string Name, CircuitNode First, CircuitNode Second, string Control, Expression Transresistance)
    : CircuitElement(Name, First, Second)
{
    /// <summary>The source with its transresistance given as a quantity in ohms.</summary>
    public CurrentControlledVoltageSource(string name, CircuitNode first, CircuitNode second, string control, Si<ElectricResistance> transresistance)
        : this(name, first, second, control, transresistance.Value) { }
}

/// <summary>A current-controlled current source: the current from <c>First</c> to <c>Second</c> is $\beta i_c$.</summary>
/// <param name="Name">The unique name of the element.</param>
/// <param name="First">The terminal the current is drawn from.</param>
/// <param name="Second">The terminal the current is pushed into.</param>
/// <param name="Control">The name of the element whose current $i_c$ controls the source.</param>
/// <param name="Gain">$\beta$.</param>
public sealed record CurrentControlledCurrentSource(string Name, CircuitNode First, CircuitNode Second, string Control, Expression Gain)
    : CircuitElement(Name, First, Second);

/// <summary>
/// An ideal operational amplifier: no current into the inputs, and the output drives whatever current makes both inputs equal. The
/// element current is counted from the output into the amplifier to ground.
/// </summary>
/// <remarks>
/// The model is the equation $v_+ = v_-$; it is the same with the inputs swapped, so it cannot tell negative from positive feedback
/// and says nothing about the stability of a real amplifier.
/// </remarks>
/// <param name="Name">The unique name of the element.</param>
/// <param name="NonInverting">The input $+$.</param>
/// <param name="Inverting">The input $-$.</param>
/// <param name="Output">The output.</param>
public sealed record IdealOpAmp(string Name, CircuitNode NonInverting, CircuitNode Inverting, CircuitNode Output)
    : CircuitElement(Name, Output, CircuitNode.Ground);

/// <summary>
/// The magnetic coupling of two inductors of the circuit, $V_1 = sL_1 I_1 + sM I_2$ and $V_2 = sM I_1 + sL_2 I_2$. <b>Dot convention:</b> the
/// dot of each inductor is at its first terminal, so currents that enter both first terminals add their fluxes for $M \gt 0$; a negative $M$
/// puts the dots on opposite ends. $M^2 = L_1 L_2$ (coupling factor 1) is allowed, a larger $M^2$ is not. It has no terminals and no current of its own.
/// </summary>
/// <param name="Name">The unique name of the element.</param>
/// <param name="FirstInductor">The name of the first inductor.</param>
/// <param name="SecondInductor">The name of the second inductor.</param>
/// <param name="Mutual">$M = k\sqrt{L_1 L_2}$.</param>
public sealed record MutualInductance(string Name, string FirstInductor, string SecondInductor, Expression Mutual)
    : CircuitElement(Name, CircuitNode.Ground, CircuitNode.Ground)
{
    /// <summary>The coupling with its mutual inductance given as a quantity in henries.</summary>
    public MutualInductance(string name, string firstInductor, string secondInductor, Si<Inductance> mutual)
        : this(name, firstInductor, secondInductor, mutual.Value) { }
}

/// <summary>
/// An ideal transformer with $n = N_1/N_2$: $v_1 = n v_2$ and $i_2 = -n i_1$, both currents counted into the first terminal of their winding
/// (the dotted ends are <c>First</c> and <c>SecondaryFirst</c>). It stores and consumes nothing and, as a model, also transforms DC.
/// Voltage and current of the element are those of the primary.
/// </summary>
/// <param name="Name">The unique name of the element.</param>
/// <param name="First">The dotted terminal of the primary.</param>
/// <param name="Second">The other terminal of the primary.</param>
/// <param name="SecondaryFirst">The dotted terminal of the secondary.</param>
/// <param name="SecondarySecond">The other terminal of the secondary.</param>
/// <param name="Ratio">$n$, not zero.</param>
public sealed record IdealTransformer(
    string Name, CircuitNode First, CircuitNode Second, CircuitNode SecondaryFirst, CircuitNode SecondarySecond, Expression Ratio)
    : CircuitElement(Name, First, Second);
