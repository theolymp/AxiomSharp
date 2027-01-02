namespace AxiomSharp.Circuits;

public sealed partial record Circuit
{
    /// <summary>
    /// The scattering parameters between pairs of nodes at one frequency, by node analysis: every port is closed with its
    /// reference resistance, and one after the other is driven. Independent sources of the circuit are switched off.
    /// </summary>
    /// <param name="angularFrequency">$\omega$; a frequency in hertz converts with $2\pi$.</param>
    /// <param name="reference">The reference resistance of all ports.</param>
    /// <param name="ports">Each port as (plus, minus).</param>
    public ScatteringParameters Scattering(Si<AngularFrequency> angularFrequency, Si<ElectricResistance> reference,
        params ReadOnlySpan<(ConnectionPoint Plus, ConnectionPoint Minus)> ports) => Scattering(angularFrequency, [reference], ports);

    /// <summary>The scattering parameters with a reference resistance of its own for every port.</summary>
    /// <param name="angularFrequency">$\omega$.</param>
    /// <param name="references">One reference resistance per port.</param>
    /// <param name="ports">Each port as (plus, minus).</param>
    public ScatteringParameters Scattering(Si<AngularFrequency> angularFrequency, Si<ElectricResistance>[] references,
        params ReadOnlySpan<(ConnectionPoint Plus, ConnectionPoint Minus)> ports)
    {
        ArgumentNullException.ThrowIfNull(references);
        var z = ScatteringParameters.CheckReferences(references, ports.Length);
        var nodes = ports.ToArray().Select(p => (Plus: NodeOf(p.Plus), Minus: NodeOf(p.Minus))).ToArray();
        if (nodes.Any(p => p.Plus == p.Minus))
        {
            throw new ArgumentException("The two terminals of a port are the same node.", nameof(ports));
        }

        // node analysis takes rational functions only: roots and pi travel through it as letters
        var omega = angularFrequency.Value;
        var field = new ExactField(Elements.SelectMany(e => new[] { ValueOf(e) }).Concat(z).Append(omega));
        Expression Plain(Expression e) => field.Lettered(e);
        var off = Elements.Select(e => e switch
        {
            VoltageSource v => v with { Voltage = 0, AngularFrequency = default },
            CurrentSource c => c with { Current = 0, AngularFrequency = default },
            Resistor r => r with { Resistance = Plain(r.Resistance) },
            Capacitor c => c with { Capacitance = Plain(c.Capacitance) },
            Inductor l => l with { Inductance = Plain(l.Inductance) },
            _ => e,
        }).ToList();
        var letteredOmega = Plain(omega);
        var waves = new ComplexExpression[z.Length, z.Length];
        for (int driven = 0; driven < z.Length; driven++)
        {
            var source = new CircuitNode("zzsource");
            List<CircuitElement> elements = [.. off];
            for (int k = 0; k < z.Length; k++)
            {
                var (plus, minus) = nodes[k];
                if (k == driven)
                {
                    elements.Add(new VoltageSource("zzE", source, minus, (Expression)2));
                }

                elements.Add(new Resistor($"zzR{k}", k == driven ? source : plus, k == driven ? plus : minus, Plain(z[k])));
            }

            Circuit terminated = [.. elements];
            var solution = terminated.SolveAc(letteredOmega, AmplitudeScale.Rms);
            for (int i = 0; i < z.Length; i++)
            {
                var u = solution.Voltage(nodes[i].Plus, nodes[i].Minus);
                var wave = field.Of(u);
                waves[i, driven] = field.Expr(i == driven ? field.Sub(wave, field.ComplexOne) : wave);
            }
        }

        return ScatteringParameters.FromWaves(waves, z);
    }
}
