namespace AxiomSharp.Circuits;

/// <summary>
/// Sinusoidal steady state of a three-phase source feeding a load in star or delta. Vectors have the entries 1, 2, 3;
/// for voltages between lines they mean 12, 23, 31.
/// </summary>
public sealed class ThreePhaseSolution
{
    private readonly ExactField _field;
    private readonly Complex[] _source;
    private readonly Complex[] _voltages;
    private readonly Complex[] _currents;
    private readonly Complex[] _lineCurrents;

    private ThreePhaseSolution(ExactField field, PhaseConnection connection, Complex[] source, Complex[] voltages, Complex[] currents,
        Complex[] lineCurrents, Complex? shift, ImmutableArray<Condition> conditions)
    {
        (_field, Connection, _source, _voltages, _currents, _lineCurrents) = (field, connection, source, voltages, currents, lineCurrents);
        PhaseVoltages = [.. voltages.Select(field.Expr)];
        PhaseCurrents = [.. currents.Select(field.Expr)];
        LineVoltages = [.. Enumerable.Range(0, 3).Select(i => field.Expr(field.Sub(source[i], source[(i + 1) % 3])))];
        LineCurrents = [.. lineCurrents.Select(field.Expr)];
        NeutralCurrent = field.Expr(field.Add(field.Add(lineCurrents[0], lineCurrents[1]), lineCurrents[2]));
        StarPointShift = shift is { } s ? field.Expr(s) : null;
        Conditions = conditions;
        var powers = Enumerable.Range(0, 3).Select(i => field.Mul(voltages[i], currents[i].Conjugate())).ToArray();
        PhasePowers = [.. powers.Select(Power)];
        TotalPower = Power(field.Add(field.Add(powers[0], powers[1]), powers[2]));
    }

    /// <summary>The connection of the load.</summary>
    public PhaseConnection Connection { get; }

    /// <summary>The voltage across each element of the load.</summary>
    public ImmutableArray<ComplexExpression> PhaseVoltages { get; }

    /// <summary>The current through each element of the load.</summary>
    public ImmutableArray<ComplexExpression> PhaseCurrents { get; }

    /// <summary>$\underline U_{12}, \underline U_{23}, \underline U_{31}$.</summary>
    public ImmutableArray<ComplexExpression> LineVoltages { get; }

    /// <summary>The currents in the three lines, towards the load.</summary>
    public ImmutableArray<ComplexExpression> LineCurrents { get; }

    /// <summary>The current back through the neutral, $\underline I_1 + \underline I_2 + \underline I_3$; zero without one.</summary>
    public ComplexExpression NeutralCurrent { get; }

    /// <summary>The voltage of the load's star point against that of the source; null for a delta load.</summary>
    public ComplexExpression? StarPointShift { get; }

    /// <summary>What has to hold for the letters.</summary>
    public ImmutableArray<Condition> Conditions { get; }

    /// <summary>The power of each element.</summary>
    public ImmutableArray<PhasePower> PhasePowers { get; }

    /// <summary>The power of the load; $S = \sqrt{(\sum P)^2 + (\sum Q)^2}$.</summary>
    public PhasePower TotalPower { get; }

    /// <summary>$|\underline I_k|$ of the three lines.</summary>
    public ImmutableArray<Expression> LineCurrentMagnitudes => [.. _lineCurrents.Select(c => ThreePhaseMath.Magnitude(_field, c))];

    /// <summary>The magnitude of the voltage across each element.</summary>
    public ImmutableArray<Expression> PhaseVoltageMagnitudes => [.. _voltages.Select(c => ThreePhaseMath.Magnitude(_field, c))];

    private PhasePower Power(Complex s) =>
        new(_field.Expr(s.Re), _field.Expr(s.Im), ThreePhaseMath.Magnitude(_field, s));

    /// <summary>The two-wattmeter method.</summary>
    /// <exception cref="InvalidOperationException">A current flows in the neutral: the method needs three wires.</exception>
    public TwoWattmeterReading TwoWattmeters()
    {
        var f = _field;
        var neutral = f.Add(f.Add(_lineCurrents[0], _lineCurrents[1]), _lineCurrents[2]);
        if (!neutral.IsZero)
        {
            throw new InvalidOperationException(
                $"Two wattmeters give the power only without neutral current; here it is {f.Expr(neutral)}.");
        }

        var first = f.Mul(f.Sub(_source[0], _source[1]), _lineCurrents[0].Conjugate()).Re;
        var second = f.Mul(f.Sub(_source[2], _source[1]), _lineCurrents[2].Conjugate()).Re;
        var a = ThreePhaseMath.Rotation(f);
        bool balanced = f.Sub(_source[1], f.Mul(_source[0], a.Conjugate())).IsZero && f.Sub(_source[2], f.Mul(_source[0], a)).IsZero
            && f.Sub(_lineCurrents[1], f.Mul(_lineCurrents[0], a.Conjugate())).IsZero
            && f.Sub(_lineCurrents[2], f.Mul(_lineCurrents[0], a)).IsZero;
        return new(f.Expr(first), f.Expr(second), f.Expr(f.Add(first, second)),
            balanced ? f.Expr(f.Mul(f.Root(3), f.Sub(second, first))) : null);
    }

    /// <summary>
    /// Capacitors that raise the (inductive) power factor of the total power to <paramref name="powerFactor"/>:
    /// $Q_C = Q - P \sqrt{1 - \lambda^2}/\lambda$, each capacitor $C = Q_C / (3 \omega U^2)$ with $U$ the voltage across it
    /// (line voltage in delta, line voltage over $\sqrt 3$ in star).
    /// </summary>
    /// <param name="frequency">The frequency of the supply in hertz.</param>
    /// <param name="powerFactor">The wanted $\lambda$, with $0 \lt \lambda \le 1$.</param>
    /// <param name="capacitors">How the capacitors are connected.</param>
    /// <exception cref="InvalidOperationException">The source is not balanced.</exception>
    public PowerFactorCompensation Compensate(Si<Frequency> frequency, Rational powerFactor, PhaseConnection capacitors)
    {
        if (powerFactor <= Rational.Zero || powerFactor > Rational.One)
        {
            throw new ArgumentOutOfRangeException(nameof(powerFactor), powerFactor, "A power factor lies in (0, 1].");
        }

        var f = new ExactField(
            PhasePowers.SelectMany(p => new[] { p.Active, p.Reactive })
                .Concat(LineVoltages.SelectMany(u => new[] { u.Real, u.Imaginary }))
                .Append(frequency.Value).Append(Expression.Pi)
                .Append(Expression.Sqrt(Expression.Constant(Rational.One - (powerFactor * powerFactor)))), 3);
        Ratio p = f.Of(TotalPower.Active), q = f.Of(TotalPower.Reactive);
        var squares = LineVoltages.Select(u => f.SquaredAbs(f.Of(u))).ToArray();
        if (!f.Sub(squares[0], squares[1]).IsZero || !f.Sub(squares[0], squares[2]).IsZero)
        {
            throw new InvalidOperationException("Equal capacitors need a balanced source: the three voltages between the lines differ.");
        }

        var wanted = Expression.Sqrt(Expression.Constant(Rational.One - (powerFactor * powerFactor))).Simplify();
        var bank = f.Sub(q, f.Mul(p, f.Of(wanted * Expression.Constant(Rational.One / powerFactor))));
        var status = (f.Sign(q), f.Sign(bank)) switch
        {
            ( < 0, _) => CompensationStatus.LoadIsCapacitive,
            (_, <= 0) => CompensationStatus.NotNeeded,
            (_, > 0) => CompensationStatus.Found,
            _ => CompensationStatus.Undecided,
        };
        if (status is CompensationStatus.LoadIsCapacitive or CompensationStatus.NotNeeded)
        {
            return new(status, capacitors, null, null);
        }

        var omega = f.Mul(f.Mul(f.Of(new Rational(2)), f.Of(Expression.Pi)), f.Of(frequency.Value));
        var voltage = capacitors == PhaseConnection.Delta ? squares[0] : f.Div(squares[0], f.Of(new Rational(3)));
        var capacitance = f.Div(bank, f.Mul(f.Mul(f.Of(new Rational(3)), omega), voltage));
        return new(status, capacitors, f.Expr(bank), f.Expr(capacitance));
    }

    internal static ThreePhaseSolution Solve(ThreePhaseSource source, ThreePhaseLoad load, Neutral neutral)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(load);
        ImmutableArray<ComplexImpedance> impedances = [load.First, load.Second, load.Third];
        var through = neutral.Impedance;
        var given = impedances.Append(through ?? ComplexImpedance.Open).Where(z => !z.IsOpen).Select(z => z.Value)
            .Concat([source.U1, source.U2, source.U3]);
        var field = new ExactField(given.SelectMany(z => new[] { z.Real, z.Imaginary }), 3);
        var conditions = new List<Condition>();
        Complex[] u = [field.Of(source.U1), field.Of(source.U2), field.Of(source.U3)];
        Complex Admittance(ComplexImpedance z)
        {
            if (z.IsOpen)
            {
                return field.ComplexZero;
            }

            var value = field.Of(z.Value);
            Require(field.SquaredAbs(value), "The impedance is zero.");
            return field.Div(field.ComplexOne, value);
        }

        void Require(Ratio nonzero, string message)
        {
            if (nonzero.IsZero)
            {
                throw new InvalidOperationException(message);
            }

            var e = field.Expr(nonzero);
            if (!e.GetVariables().IsEmpty)
            {
                conditions.Add(CircuitSystem.NotZero(e));
            }
        }

        var y = impedances.Select(Admittance).ToArray();
        if (load.Connection == PhaseConnection.Delta)
        {
            if (neutral != Neutral.None)
            {
                throw new ArgumentException("A delta load has no star point for a neutral conductor.", nameof(neutral));
            }

            var across = Enumerable.Range(0, 3).Select(i => field.Sub(u[i], u[(i + 1) % 3])).ToArray();
            var through3 = across.Select((v, i) => field.Mul(v, y[i])).ToArray();
            var lines = Enumerable.Range(0, 3).Select(i => field.Sub(through3[i], through3[(i + 2) % 3])).ToArray();
            return new(field, load.Connection, u, across, through3, lines, null, [.. conditions.Distinct()]);
        }

        var shift = field.ComplexZero;
        bool solid = neutral.IsSolid
            || (through is { IsOpen: false } t && t.Value is var v0 && field.Of(v0).IsZero);
        if (!solid)
        {
            var total = field.Add(field.Add(y[0], y[1]), y[2]);
            if (through is { } zn)
            {
                total = field.Add(total, Admittance(zn));
            }

            Require(field.SquaredAbs(total), "The potential of the star point is not determined: the admittances at it add to zero.");
            var injected = Enumerable.Range(0, 3).Aggregate(field.ComplexZero, (sum, i) => field.Add(sum, field.Mul(u[i], y[i])));
            shift = field.Div(injected, total);
        }

        var voltages = u.Select(v => field.Sub(v, shift)).ToArray();
        var currents = voltages.Select((v, i) => field.Mul(v, y[i])).ToArray();
        return new(field, load.Connection, u, voltages, currents, currents, shift, [.. conditions.Distinct()]);
    }
}

/// <summary>Three-phase systems in the sinusoidal steady state; all phasors are RMS values.</summary>
public static class ThreePhaseSystems
{
    /// <summary>
    /// Solves source and load. Without a neutral, or with one of impedance $Z_N$, the star point moves to
    /// $\underline U_N = \sum \underline U_k \underline Y_k / (\sum \underline Y_k + \underline Y_N)$.
    /// </summary>
    /// <param name="source">The supply.</param>
    /// <param name="load">The load.</param>
    /// <param name="neutral">The neutral conductor; none by default.</param>
    public static ThreePhaseSolution Feed(this ThreePhaseSource source, ThreePhaseLoad load, Neutral neutral = default)
    {
        var solved = ThreePhaseSolution.Solve(source, load, neutral);
        if (Steps.IsRecording)
        {
            Steps.AddFormula("Shift of the star point", $"U_N = {solved.StarPointShift?.ToLatex() ?? "0"}");
            Steps.AddFormula("Line currents", string.Join(",\\ ", solved.LineCurrents.Select((c, i) => $"I_{i + 1} = {c.ToLatex()}")));
            Steps.AddFormula("Total power",
                $"P = {solved.TotalPower.Active.ToLatex()},\\ Q = {solved.TotalPower.Reactive.ToLatex()}");
        }

        return solved;
    }
}
