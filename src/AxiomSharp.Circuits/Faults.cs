namespace AxiomSharp.Circuits;

/// <summary>A short circuit at a bus of a three-phase system.</summary>
public enum FaultKind
{
    /// <summary>All three phases together (each through the fault impedance).</summary>
    ThreePhase,

    /// <summary>Phase 2 to phase 3.</summary>
    LineToLine,

    /// <summary>Phase 1 to ground.</summary>
    LineToGround,

    /// <summary>Phases 2 and 3 to each other and to ground.</summary>
    DoubleLineToGround,
}

/// <summary>Currents and voltages at the faulted bus.</summary>
/// <param name="Kind">The fault.</param>
/// <param name="SequenceCurrents">$I_0, I_1, I_2$ into the fault.</param>
/// <param name="SequenceVoltages">$U_0, U_1, U_2$ at the bus.</param>
/// <param name="Currents">The currents of the phases 1, 2, 3 into the fault.</param>
/// <param name="Voltages">The voltages of the phases against ground.</param>
/// <param name="GroundCurrent">The current into ground, $3 I_0$.</param>
/// <param name="Conditions">What has to hold for the letters.</param>
public sealed partial record FaultResult(
    FaultKind Kind,
    SymmetricalComponents SequenceCurrents,
    SymmetricalComponents SequenceVoltages,
    ImmutableArray<ComplexExpression> Currents,
    ImmutableArray<ComplexExpression> Voltages,
    ComplexExpression GroundCurrent,
    ImmutableArray<Condition> Conditions);

/// <summary>A bus seen through its three sequence impedances, fed by the voltage it had before the fault.</summary>
/// <param name="Voltage">The phase voltage before the fault (RMS, angle zero).</param>
/// <param name="Positive">$Z_1$.</param>
/// <param name="Negative">$Z_2$.</param>
/// <param name="ZeroSequence">$Z_0$; <see cref="ComplexImpedance.Open"/> when no zero-sequence current has a path.</param>
public sealed record SequenceNetwork(Si<ElectricPotential> Voltage, ComplexImpedance Positive, ComplexImpedance Negative, ComplexImpedance ZeroSequence)
{
    /// <summary>
    /// Connects the sequence networks as the fault demands: positive alone (three-phase), positive and negative against
    /// each other (line to line), all three in series (line to ground), negative and zero in parallel behind the positive
    /// one (double line to ground).
    /// </summary>
    /// <param name="kind">The fault.</param>
    /// <param name="through">The fault impedance; zero when omitted.</param>
    /// <exception cref="InvalidOperationException">The current would be unlimited.</exception>
    public FaultResult Fault(FaultKind kind, ComplexImpedance? through = null)
    {
        var zf = through ?? 0;
        var given = new[] { Positive, Negative, ZeroSequence, zf }.Where(z => !z.IsOpen)
            .SelectMany(z => new[] { z.Value.Real, z.Value.Imaginary }).Append(Voltage.Value);
        var f = new ExactField(given, 3);
        Complex e = new(f.Of(Voltage.Value), f.Zero), z1 = f.Of(Positive.Value), z2 = f.Of(Negative.Value);
        var link = zf.IsOpen ? throw new ArgumentException("An open fault impedance is no fault.", nameof(through)) : f.Of(zf.Value);
        var three = new Complex(f.Of(new Rational(3)), f.Zero);
        bool noZero = ZeroSequence.IsOpen;
        var z0 = noZero ? f.ComplexZero : f.Of(ZeroSequence.Value);
        var conditions = new List<Condition>();
        Complex Over(Complex top, Complex bottom)
        {
            var norm = f.SquaredAbs(bottom);
            if (norm.IsZero)
            {
                throw new InvalidOperationException($"The {kind} fault current is unlimited: the impedances in its path add to zero.");
            }

            if (f.Expr(norm) is var expression && !expression.GetVariables().IsEmpty)
            {
                conditions.Add(CircuitSystem.NotZero(expression));
            }

            return f.Div(top, bottom);
        }

        Complex i0 = f.ComplexZero, i1, i2 = f.ComplexZero;
        switch (kind)
        {
            case FaultKind.ThreePhase:
                i1 = Over(e, f.Add(z1, link));
                break;
            case FaultKind.LineToLine:
                i1 = Over(e, f.Add(f.Add(z1, z2), link));
                i2 = -i1;
                break;
            case FaultKind.LineToGround:
                i1 = noZero ? f.ComplexZero : Over(e, f.Add(f.Add(z1, z2), f.Add(z0, f.Mul(three, link))));
                i0 = i2 = i1;
                break;
            case FaultKind.DoubleLineToGround:
                if (noZero)
                {
                    i1 = Over(e, f.Add(z1, z2));
                    i2 = -i1;
                    break;
                }

                var ground = f.Add(z0, f.Mul(three, link));
                var both = f.Add(z2, ground);
                var parallel = Over(f.Mul(z2, ground), both);
                i1 = Over(e, f.Add(z1, parallel));
                i2 = -Over(f.Mul(i1, ground), both);
                i0 = -Over(f.Mul(i1, z2), both);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unknown fault.");
        }

        if (Steps.IsRecording)
        {
            Steps.AddFormula($"Sequence currents, {kind}",
                $"I_0 = {f.Expr(i0).ToLatex()},\\ I_1 = {f.Expr(i1).ToLatex()},\\ I_2 = {f.Expr(i2).ToLatex()}");
        }

        var u1 = f.Sub(e, f.Mul(z1, i1));
        var u2 = -f.Mul(z2, i2);
        var u0 = !noZero ? -f.Mul(z0, i0)
            : kind == FaultKind.LineToGround ? -f.Add(u1, u2)
            : kind == FaultKind.DoubleLineToGround ? u1
            : f.ComplexZero;
        var currents = new SymmetricalComponents(f.Expr(i0), f.Expr(i1), f.Expr(i2));
        var voltages = new SymmetricalComponents(f.Expr(u0), f.Expr(u1), f.Expr(u2));
        var (ia, ib, ic) = currents.ToPhases();
        var (ua, ub, uc) = voltages.ToPhases();
        return new(kind, currents, voltages, [ia, ib, ic], [ua, ub, uc], f.Expr(f.Mul(three, i0)), [.. conditions.Distinct()]);
    }
}
