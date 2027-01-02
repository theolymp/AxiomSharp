namespace AxiomSharp.Circuits;

/// <summary>How three elements are connected.</summary>
public enum PhaseConnection
{
    /// <summary>Each element from its line to a common star point.</summary>
    Star,

    /// <summary>Each element between two lines: 1-2, 2-3, 3-1.</summary>
    Delta,
}

/// <summary>The order in which the phases follow each other.</summary>
public enum PhaseSequence
{
    /// <summary>1, 2, 3: phase 2 lags phase 1 by a third of a period.</summary>
    Positive,

    /// <summary>1, 3, 2: phase 2 leads phase 1 by a third of a period.</summary>
    Negative,
}

/// <summary>Whether a capacitor bank for a wanted power factor exists.</summary>
public enum CompensationStatus
{
    /// <summary>The sign of the reactive power depends on letters.</summary>
    Undecided,

    /// <summary>Capacitors of the stated size give the wanted power factor.</summary>
    Found,

    /// <summary>The power factor is already at least the wanted one.</summary>
    NotNeeded,

    /// <summary>The load already takes leading current: capacitors would make it worse.</summary>
    LoadIsCapacitive,
}

/// <summary>
/// A three-phase source. Voltages are RMS phasors; phase 1 of a balanced source has angle zero. A delta source is held
/// as the equivalent star, $u_1 = (u_{12} - u_{31})/3$.
/// </summary>
public sealed record ThreePhaseSource
{
    private ThreePhaseSource(ComplexExpression u1, ComplexExpression u2, ComplexExpression u3) => (U1, U2, U3) = (u1, u2, u3);

    /// <summary>The voltage of line 1 against the star point of the source.</summary>
    public ComplexExpression U1 { get; }

    /// <summary>The voltage of line 2 against the star point of the source.</summary>
    public ComplexExpression U2 { get; }

    /// <summary>The voltage of line 3 against the star point of the source.</summary>
    public ComplexExpression U3 { get; }

    /// <summary>A balanced source from the voltage of one phase against the star point.</summary>
    public static ThreePhaseSource Star(Si<ElectricPotential> phaseVoltage, PhaseSequence sequence = PhaseSequence.Positive)
    {
        var field = new ExactField([phaseVoltage.Value], 3);
        var a = ThreePhaseMath.Rotation(field);
        var u = new Complex(field.Of(phaseVoltage.Value), field.Zero);
        var lead = field.Expr(field.Mul(u, a));
        var lag = field.Expr(field.Mul(u, a.Conjugate()));
        var first = ComplexExpression.FromReal(phaseVoltage.Value);
        return sequence == PhaseSequence.Positive ? new(first, lag, lead) : new(first, lead, lag);
    }

    /// <summary>A balanced source from the voltage between two lines; the phase voltage is $U / \sqrt 3$.</summary>
    public static ThreePhaseSource Delta(Si<ElectricPotential> lineVoltage, PhaseSequence sequence = PhaseSequence.Positive)
    {
        var field = new ExactField([lineVoltage.Value], 3);
        return Star(field.Expr(field.Div(field.Of(lineVoltage.Value), field.Root(3))), sequence);
    }

    /// <summary>Any three phase voltages against the star point.</summary>
    public static ThreePhaseSource Star(ComplexExpression u1, ComplexExpression u2, ComplexExpression u3)
    {
        ArgumentNullException.ThrowIfNull(u1);
        ArgumentNullException.ThrowIfNull(u2);
        ArgumentNullException.ThrowIfNull(u3);
        return new(u1, u2, u3);
    }

    /// <summary>Any three voltages between the lines; they add to zero.</summary>
    /// <exception cref="ArgumentException">The three voltages do not add to zero.</exception>
    public static ThreePhaseSource Delta(ComplexExpression u12, ComplexExpression u23, ComplexExpression u31)
    {
        ArgumentNullException.ThrowIfNull(u12);
        ArgumentNullException.ThrowIfNull(u23);
        ArgumentNullException.ThrowIfNull(u31);
        var field = new ExactField([u12.Real, u12.Imaginary, u23.Real, u23.Imaginary, u31.Real, u31.Imaginary], 3);
        Complex a = field.Of(u12), b = field.Of(u23), c = field.Of(u31);
        var sum = field.Add(field.Add(a, b), c);
        if (!sum.IsZero)
        {
            throw new ArgumentException($"The voltages between the lines add to {field.Expr(sum)}, not to zero.", nameof(u31));
        }

        var third = new Complex(field.Of(new Rational(1, 3)), field.Zero);
        ComplexExpression Phase(Complex plus, Complex minus) => field.Expr(field.Mul(field.Sub(plus, minus), third));
        return new(Phase(a, c), Phase(b, a), Phase(c, b));
    }
}

/// <summary>Three impedances in star or delta: $Z_1, Z_2, Z_3$ or $Z_{12}, Z_{23}, Z_{31}$.</summary>
public sealed record ThreePhaseLoad
{
    private ThreePhaseLoad(PhaseConnection connection, ComplexImpedance first, ComplexImpedance second, ComplexImpedance third)
    {
        foreach (var z in (ReadOnlySpan<ComplexImpedance>)[first, second, third])
        {
            if (!z.IsOpen && z.Value is { Real: var r, Imaginary: var x } && IsNothing(r) && IsNothing(x))
            {
                throw new ArgumentException("A load of zero ohms is a short circuit; use SequenceNetwork.Fault for a fault.");
            }
        }

        (Connection, First, Second, Third) = (connection, first, second, third);
    }

    /// <summary>Star or delta.</summary>
    public PhaseConnection Connection { get; }

    /// <summary>$Z_1$ or $Z_{12}$.</summary>
    public ComplexImpedance First { get; }

    /// <summary>$Z_2$ or $Z_{23}$.</summary>
    public ComplexImpedance Second { get; }

    /// <summary>$Z_3$ or $Z_{31}$.</summary>
    public ComplexImpedance Third { get; }

    private static bool IsNothing(Expression e) => e is ConstantExpression { Value: var v } && v == Rational.Zero;

    /// <summary>Three equal impedances in star.</summary>
    public static ThreePhaseLoad Star(ComplexImpedance each) => new(PhaseConnection.Star, each, each, each);

    /// <summary>Three impedances in star.</summary>
    public static ThreePhaseLoad Star(ComplexImpedance z1, ComplexImpedance z2, ComplexImpedance z3) => new(PhaseConnection.Star, z1, z2, z3);

    /// <summary>Three equal impedances in delta.</summary>
    public static ThreePhaseLoad Delta(ComplexImpedance each) => new(PhaseConnection.Delta, each, each, each);

    /// <summary>Three impedances in delta, between the lines 1-2, 2-3 and 3-1.</summary>
    public static ThreePhaseLoad Delta(ComplexImpedance z12, ComplexImpedance z23, ComplexImpedance z31) => new(PhaseConnection.Delta, z12, z23, z31);

    private ExactField Field() => new(((ReadOnlySpan<ComplexImpedance>)[First, Second, Third]).ToArray()
        .Where(z => !z.IsOpen).SelectMany(z => new[] { z.Value.Real, z.Value.Imaginary }), 3);

    /// <summary>The equivalent star: $Z_1 = Z_{12} Z_{31} / (Z_{12} + Z_{23} + Z_{31})$ and cyclically.</summary>
    /// <exception cref="InvalidOperationException">A branch is open or the three add to zero.</exception>
    public ThreePhaseLoad ToStar()
    {
        if (Connection == PhaseConnection.Star)
        {
            return this;
        }

        var field = Field();
        Complex a = field.Of(First.Value), b = field.Of(Second.Value), c = field.Of(Third.Value);
        var sum = field.Add(field.Add(a, b), c);
        if (sum.IsZero)
        {
            throw new InvalidOperationException("The delta impedances add to zero: there is no equivalent star.");
        }

        ComplexImpedance Over(Complex x, Complex y) => field.Expr(field.Div(field.Mul(x, y), sum));
        return Star(Over(a, c), Over(b, a), Over(c, b));
    }

    /// <summary>
    /// The equivalent delta: $Z_{12} = (Z_1 Z_2 + Z_2 Z_3 + Z_3 Z_1) / Z_3$ and cyclically; with one open branch of the star
    /// only the impedance between the other two lines remains.
    /// </summary>
    public ThreePhaseLoad ToDelta()
    {
        if (Connection == PhaseConnection.Delta)
        {
            return this;
        }

        var field = Field();
        ReadOnlySpan<ComplexImpedance> star = [First, Second, Third];
        var delta = new ComplexImpedance[3];
        int open = First.IsOpen ? 0 : Second.IsOpen ? 1 : Third.IsOpen ? 2 : -1;
        if (open >= 0)
        {
            delta[0] = delta[1] = delta[2] = ComplexImpedance.Open;
            int i = (open + 1) % 3, j = (open + 2) % 3;
            if (!star[i].IsOpen && !star[j].IsOpen)
            {
                delta[i] = field.Expr(field.Add(field.Of(star[i].Value), field.Of(star[j].Value)));
            }
        }
        else
        {
            Complex a = field.Of(First.Value), b = field.Of(Second.Value), c = field.Of(Third.Value);
            var pairs = field.Add(field.Add(field.Mul(a, b), field.Mul(b, c)), field.Mul(c, a));
            ComplexImpedance By(Complex z) => pairs.IsZero
                ? throw new InvalidOperationException("The star has no equivalent delta: its admittances add to zero.")
                : field.Expr(field.Div(pairs, z));
            (delta[0], delta[1], delta[2]) = (By(c), By(a), By(b));
        }

        return Delta(delta[0], delta[1], delta[2]);
    }
}

/// <summary>The conductor between the star points of source and load.</summary>
public readonly record struct Neutral
{
    private Neutral(ComplexImpedance? impedance, bool solid) => (Impedance, IsSolid) = (impedance, solid);

    /// <summary>No neutral conductor (three wires); also the default.</summary>
    public static Neutral None => default;

    /// <summary>A neutral without impedance: both star points have the same potential.</summary>
    public static Neutral Solid => new(null, true);

    /// <summary>A neutral with an impedance.</summary>
    public static Neutral Through(ComplexImpedance impedance) => new(impedance, false);

    /// <summary>The impedance of the conductor, null for none and for a solid one.</summary>
    public ComplexImpedance? Impedance { get; }

    /// <summary>Whether the conductor has no impedance.</summary>
    public bool IsSolid { get; }
}

/// <summary>Power taken by one element or by the whole load: $\underline S = P + jQ = \underline U \, \underline I^*$.</summary>
/// <param name="Active">$P$ in watts.</param>
/// <param name="Reactive">$Q$ in var, positive for an inductive load.</param>
/// <param name="Apparent">$S = \sqrt{P^2 + Q^2}$ in VA.</param>
public sealed record PhasePower(Expression Active, Expression Reactive, Expression Apparent)
{
    /// <summary>$P / S$, null when no power at all flows.</summary>
    public Expression? PowerFactor => Apparent is ConstantExpression { Value: var s } && s == Rational.Zero ? null : (Active / Apparent).Simplify();
}

/// <summary>
/// The readings of two wattmeters in a three-wire system: current of line 1 with $u_{12}$ and current of line 3 with
/// $u_{32}$. Their sum is the active power of any load.
/// </summary>
/// <param name="First">$\mathrm{Re}(\underline U_{12} \underline I_1^*)$.</param>
/// <param name="Second">$\mathrm{Re}(\underline U_{32} \underline I_3^*)$.</param>
/// <param name="Total">The active power.</param>
/// <param name="ReactiveIfBalanced">$Q = \sqrt 3\,(W_2 - W_1)$ for a balanced load on a balanced positive-sequence source, else null.</param>
public sealed record TwoWattmeterReading(Expression First, Expression Second, Expression Total, Expression? ReactiveIfBalanced);

/// <summary>A capacitor bank for a wanted power factor.</summary>
/// <param name="Status">Whether there is one.</param>
/// <param name="Connection">How the three capacitors are connected.</param>
/// <param name="ReactivePower">The reactive power the bank supplies, in var; null without a bank.</param>
/// <param name="Capacitance">The capacitance of each of the three capacitors in farads; null without a bank.</param>
public sealed record PowerFactorCompensation(CompensationStatus Status, PhaseConnection Connection, Expression? ReactivePower, Expression? Capacitance);

internal static class ThreePhaseMath
{
    // a = -1/2 + j sqrt(3)/2
    public static Complex Rotation(ExactField field) =>
        new(field.Of(new Rational(-1, 2)), field.Mul(field.Of(new Rational(1, 2)), field.Root(3)));

    public static Expression Magnitude(ExactField field, Complex z) => Expression.Sqrt(field.Expr(field.SquaredAbs(z))).Simplify();
}
