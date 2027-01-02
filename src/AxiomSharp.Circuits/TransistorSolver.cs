namespace AxiomSharp.Circuits;

// p + q sqrt(d): the drain current, and everything affine in it
internal readonly record struct DrainRoot(Rational P, Rational Q, Rational D)
{
    // value = a + b * current
    public DrainRoot Affine(Rational a, Rational b) => new(a + (b * P), b * Q, D);

    public int Sign
    {
        get
        {
            var p = Of(P);
            var q = D.IsZero ? 0 : Of(Q);
            if (q == 0)
            {
                return p;
            }

            if (p == 0 || p == q)
            {
                return q;
            }

            return p * Of((P * P) - (Q * Q * D));
        }
    }

    private static int Of(Rational value) => value.IsZero ? 0 : value.IsNegative ? -1 : 1;

    public Expression ToExpression() => Q.IsZero || D.IsZero ? Expression.Constant(P)
        : (Expression.Constant(P) + (Expression.Constant(Q) * Expression.Sqrt(Expression.Constant(D)))).Simplify();

    // the real roots of c2 x^2 + c1 x + c0
    public static IEnumerable<DrainRoot> Solve(Rational c2, Rational c1, Rational c0)
    {
        if (c2.IsZero)
        {
            if (!c1.IsZero)
            {
                yield return new(-c0 / c1, 0, 0);
            }

            yield break;
        }

        var d = (c1 * c1) - (4 * c2 * c0);
        if (d.IsNegative)
        {
            yield break;
        }

        yield return new(-c1 / (2 * c2), -Rational.One / (2 * c2), d);
        if (!d.IsZero)
        {
            yield return new(-c1 / (2 * c2), Rational.One / (2 * c2), d);
        }
    }
}

public sealed partial record Circuit
{
    private static readonly VariableExpression DrainLetter = Expression.Variable("I_transistor");

    private T Transistor<T>(Part part)
        where T : CircuitElement
    {
        var name = NameOf(part);
        EnsureConnected();
        var transistors = Elements.Where(e => e is Mosfet or BipolarTransistor).ToArray();
        if (transistors.Length != 1)
        {
            throw new NotSupportedException(
                $"The operating point is solved for a circuit with exactly one transistor, not {transistors.Length} ({string.Join(", ", transistors.Select(t => t.Name))}).");
        }

        return (T)this[name];
    }

    // replaces the transistor by the given elements
    private Circuit Replace(CircuitElement transistor, params CircuitElement[] by)
    {
        var elements = Elements.Where(e => e != transistor).ToList();
        elements.AddRange(by);
        return Create(elements.ToArray());
    }

    private static Expression Num(Rational value) => Expression.Constant(value);

    // V_GS and V_DS, mirrored for p-channel, as a + b I
    private (Rational A, Rational B, Rational C, Rational E) Load(Mosfet m)
    {
        var sign = m.Polarity == TransistorPolarity.Negative ? 1 : -1;
        var replaced = Replace(m, new CurrentSource(m.Name, m.First, m.Second, Num(sign) * DrainLetter));
        var connected = replaced.Elements.SelectMany(CircuitGraph.Terminals).ToHashSet();
        if (!m.Gate.IsGround && !connected.Contains(m.Gate))
        {
            throw new InvalidOperationException($"The gate of {m.Name} is connected to no other element.");
        }

        var solution = replaced.SolveDc();
        var gate = solution.Voltage(m.Gate, m.Second);
        var drain = solution.Voltage(m.First, m.Second);
        Rational At(Expression value, int current) =>
            TransistorValues.Number((Num(sign) * value.Substitute(DrainLetter.Name, Num(current))).Simplify(), $"voltage at {m.Name} (all element values)");
        var (g0, d0) = (At(gate, 0), At(drain, 0));
        return (g0, At(gate, 1) - g0, d0, At(drain, 1) - d0);
    }

    // the currents that satisfy the equation of the region and its conditions, and what failed otherwise
    private static (DrainRoot? Current, string Reason) Try(Mosfet m, MosfetRegion region, (Rational A, Rational B, Rational C, Rational E) load)
    {
        var k = m.Factor.Value;
        var (u, b1, a2, b2) = (load.A - m.Threshold, load.B, load.C, load.E);
        switch (region)
        {
            case MosfetRegion.Cutoff:
                return u > 0 ? (null, $"V_GS = {load.A} exceeds the threshold {m.Threshold}.")
                    : a2.IsNegative ? (null, $"V_DS = {a2} is negative: reverse operation is not modelled.")
                    : (new DrainRoot(0, 0, 0), "V_GS does not exceed the threshold.");
            case MosfetRegion.Saturation:
                {
                    foreach (var i in DrainRoot.Solve(k * b1 * b1 / 2, (k * u * b1) - 1, k * u * u / 2))
                    {
                        var vov = i.Affine(u, b1);
                        // V_DS - V_ov
                        if (vov.Sign > 0 && i.Affine(a2 - u, b2 - b1).Sign >= 0)
                        {
                            return (i, "V_DS is at least V_GS - V_t.");
                        }
                    }

                    return (null, u <= 0 && b1 <= 0 ? "V_GS does not exceed the threshold." : "No current has V_GS > V_t and V_DS >= V_GS - V_t.");
                }

            default:
                {
                    var c2 = k * ((b1 * b2) - (b2 * b2 / 2));
                    var c1 = (k * ((u * b2) + (b1 * a2) - (a2 * b2))) - 1;
                    var c0 = k * ((u * a2) - (a2 * a2 / 2));
                    foreach (var i in DrainRoot.Solve(c2, c1, c0))
                    {
                        var vov = i.Affine(u, b1);
                        var vds = i.Affine(a2, b2);
                        if (vov.Sign > 0 && vds.Sign >= 0 && i.Affine(u - a2, b1 - b2).Sign > 0)
                        {
                            return (i, "V_DS is below V_GS - V_t.");
                        }
                    }

                    return (null, a2.IsNegative ? $"The supply drives V_DS = {a2} at zero current: reverse operation is not modelled."
                        : "No current has 0 <= V_DS < V_GS - V_t.");
                }
        }
    }

    /// <summary>Whether the MOSFET can be in the assumed region, with the reason.</summary>
    public RegionCheck<MosfetRegion> Check(MosfetPart transistor, MosfetRegion region)
    {
        if (!Enum.IsDefined(region))
        {
            throw new ArgumentOutOfRangeException(nameof(region), $"No region was given ({region}).");
        }

        var m = Transistor<Mosfet>(transistor);
        var (current, reason) = Try(m, region, Load(m));
        return new(region, current is not null, reason);
    }

    /// <summary>
    /// The DC operating point of a circuit with one MOSFET: capacitors open, inductors shorted. Every region is tried with the exact
    /// solution of the square law; the current is rational or contains one square root.
    /// </summary>
    /// <exception cref="NotSupportedException">Not exactly one transistor.</exception>
    /// <exception cref="InvalidOperationException">No region is consistent (e.g. reverse operation), or several currents are.</exception>
    /// <exception cref="ArgumentException">A value of the circuit is not a rational number.</exception>
    public MosfetOperatingPoint OperatingPoint(MosfetPart transistor)
    {
        var m = Transistor<Mosfet>(transistor);
        var load = Load(m);
        var found = new List<(MosfetRegion Region, DrainRoot Current)>();
        var reasons = new List<string>();
        foreach (var region in new[] { MosfetRegion.Cutoff, MosfetRegion.Saturation, MosfetRegion.Triode })
        {
            var (current, reason) = Try(m, region, load);
            if (current is { } i)
            {
                found.Add((region, i));
            }
            else
            {
                reasons.Add($"{region}: {reason}");
            }
        }

        if (found.Count != 1)
        {
            throw new InvalidOperationException(found.Count == 0
                ? $"{m.Name} has no operating point in this model. {string.Join(" ", reasons)}"
                : $"{m.Name} has several operating points ({string.Join(", ", found.Select(f => $"{f.Region}: {f.Current.ToExpression()} A"))}).");
        }

        var (state, drainCurrent) = found[0];
        var i0 = drainCurrent.ToExpression();
        var sign = m.Polarity == TransistorPolarity.Negative ? 1 : -1;
        var replaced = Replace(m, new CurrentSource(m.Name, m.First, m.Second, (Num(sign) * i0).Simplify()));
        var solved = Replace(m, new CurrentSource(m.Name, m.First, m.Second, Num(sign) * DrainLetter));
        var solution = solved.SolveDc();
        Expression At(Expression value) => value.Substitute(DrainLetter.Name, i0).Simplify();
        var gate = drainCurrent.Affine(load.A, load.B).ToExpression();
        var drain = drainCurrent.Affine(load.C, load.E).ToExpression();
        if (Steps.IsRecording)
        {
            Steps.AddFormula("Load seen by the transistor", $"V_{{GS}} = {load.A} + ({load.B})\\,I,\\quad V_{{DS}} = {load.C} + ({load.E})\\,I");
            Steps.AddFormula($"Region {state}", $"I = {i0.ToLatex()}");
        }

        return new(this, m, replaced, state, i0, gate, drain, solved, solution, At);
    }

    private (Circuit Replaced, DcOperatingPoint Solution, Rational Ib, Rational Ic, Rational Vbe, Rational Vce) Solve(BipolarTransistor q, BipolarRegion region)
    {
        var sign = new Rational(q.Polarity == TransistorPolarity.Negative ? 1 : -1);
        var (be, ce) = ($"{q.Name}_be", q.Name);
        var zero = Num(0);
        CircuitElement[] by = region switch
        {
            BipolarRegion.Active =>
            [
                new VoltageSource(be, q.Base, q.Second, Num(sign * q.BaseEmitterVoltage)),
                new CurrentControlledCurrentSource(ce, q.First, q.Second, be, Num(q.CurrentGain)),
            ],
            BipolarRegion.Saturation =>
            [
                new VoltageSource(be, q.Base, q.Second, Num(sign * q.BaseEmitterVoltage)),
                new VoltageSource(ce, q.First, q.Second, Num(sign * q.SaturationVoltage)),
            ],
            _ => [new CurrentSource(be, q.Base, q.Second, zero), new CurrentSource(ce, q.First, q.Second, zero)],
        };
        var replaced = Replace(q, by);
        var solution = replaced.SolveDc();
        Rational Value(Expression e) => TransistorValues.Number(e, $"value at {q.Name} (all element values)");
        return (replaced, solution, Value(solution.Current(replaced[be])), Value(solution.Current(replaced[ce])),
            Value(solution.Voltage(q.Base, q.Second)), Value(solution.Voltage(q.First, q.Second)));
    }

    private static string? Against(BipolarTransistor q, BipolarRegion region, Rational ib, Rational ic, Rational vbe, Rational vce)
    {
        var sign = new Rational(q.Polarity == TransistorPolarity.Negative ? 1 : -1);
        (ib, ic, vbe, vce) = (ib * sign, ic * sign, vbe * sign, vce * sign);
        return region switch
        {
            BipolarRegion.Cutoff => vbe > q.BaseEmitterVoltage ? $"V_BE = {vbe} exceeds {q.BaseEmitterVoltage}."
                : vce.IsNegative ? $"V_CE = {vce} is negative: reverse operation is not modelled." : null,
            BipolarRegion.Active => ib.IsNegative ? $"The base current {ib} is negative."
                : vce < q.SaturationVoltage ? $"V_CE = {vce} is below the saturation voltage {q.SaturationVoltage}." : null,
            _ => ib.IsNegative ? $"The base current {ib} is negative."
                : ic.IsNegative ? $"The collector current {ic} is negative."
                : ic > q.CurrentGain * ib ? $"I_C = {ic} exceeds beta I_B = {q.CurrentGain * ib}." : null,
        };
    }

    /// <summary>Whether the transistor can be in the assumed region, with the reason.</summary>
    public RegionCheck<BipolarRegion> Check(BipolarPart transistor, BipolarRegion region)
    {
        if (!Enum.IsDefined(region))
        {
            throw new ArgumentOutOfRangeException(nameof(region), $"No region was given ({region}).");
        }

        var q = Transistor<BipolarTransistor>(transistor);
        try
        {
            var s = Solve(q, region);
            var against = Against(q, region, s.Ib, s.Ic, s.Vbe, s.Vce);
            return new(region, against is null, against ?? "The conditions of the region hold.");
        }
        catch (InvalidOperationException exception)
        {
            return new(region, false, exception.Message);
        }
    }

    /// <summary>The DC operating point of a circuit with one bipolar transistor, rational: every region is solved and checked.</summary>
    /// <exception cref="NotSupportedException">Not exactly one transistor.</exception>
    /// <exception cref="InvalidOperationException">No region is consistent, or the circuit cannot be solved.</exception>
    /// <exception cref="ArgumentException">A value of the circuit is not a rational number.</exception>
    public BipolarOperatingPoint OperatingPoint(BipolarPart transistor)
    {
        var q = Transistor<BipolarTransistor>(transistor);
        InvalidOperationException? failure = null;
        var reasons = new List<string>();
        foreach (var region in new[] { BipolarRegion.Active, BipolarRegion.Saturation, BipolarRegion.Cutoff })
        {
            try
            {
                var s = Solve(q, region);
                if (Against(q, region, s.Ib, s.Ic, s.Vbe, s.Vce) is { } against)
                {
                    reasons.Add($"{region}: {against}");
                    continue;
                }

                if (Steps.IsRecording)
                {
                    Steps.AddFormula($"Region {region}", $"I_B = {s.Ib},\\quad I_C = {s.Ic},\\quad V_{{CE}} = {s.Vce}");
                }

                return new(this, q, s.Replaced, s.Solution, region, Num(s.Ib), Num(s.Ic), Num(s.Vbe), Num(s.Vce));
            }
            catch (InvalidOperationException exception)
            {
                failure ??= exception;
                reasons.Add($"{region}: {exception.Message}");
            }
        }

        throw new InvalidOperationException($"{q.Name} has no operating point in this model. {string.Join(" ", reasons)}", failure);
    }
}
