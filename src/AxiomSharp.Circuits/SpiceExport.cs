using System.Collections.Immutable;
using System.Globalization;
using System.Numerics;
using System.Text;
using AxiomSharp.Control;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Circuits;

/// <summary>Settings of <see cref="SpiceExport.ToSpice"/>.</summary>
public sealed partial record SpiceOptions
{
    /// <summary>The first line of the netlist.</summary>
    public string Title { get; init; } = "circuit";

    /// <summary>The number of significant digits of a value that has no finite decimal form of this length, 1 to 100.</summary>
    public int Digits { get; init; } = 17;

    /// <summary>Numbers for the letters in the element values.</summary>
    public ImmutableDictionary<string, Rational> Values { get; init; } = ImmutableDictionary<string, Rational>.Empty;

    /// <summary>
    /// The finite gain of the voltage controlled source that stands for each ideal op-amp; <see langword="null"/> refuses op-amps,
    /// since SPICE has no ideal one. The results then differ from the ideal ones by about the inverse gain.
    /// </summary>
    public Expression? OpAmpGain { get; init; }

    /// <summary>Lines for analyses and output, for example <c>.op</c> or <c>.ac lin 1 159 159</c>.</summary>
    public ImmutableArray<string> Analyses { get; init; } = [];
}

/// <summary>A SPICE netlist with the names that it uses.</summary>
/// <param name="Code">The text of the netlist.</param>
/// <param name="Nodes">For every node name of the circuit the name in the netlist.</param>
/// <param name="Elements">For every element name of the circuit the name in the netlist.</param>
public sealed record SpiceNetlist(string Code, ImmutableDictionary<string, string> Nodes, ImmutableDictionary<string, string> Elements)
{
    /// <summary>The netlist.</summary>
    public override string ToString() => Code;
}

/// <summary>Netlists for circuit simulators and Verilog-A models.</summary>
public static class SpiceExport
{
    /// <summary>
    /// The circuit as a SPICE netlist. A source value $V$ is written as <c>DC V AC V</c>, a source with a phase or a frequency as
    /// <c>DC 0 AC V phase</c> with the phase in degrees. Current controlled sources read the current of a source of 0 V in series
    /// with the controlling element. An ideal transformer $v_1 = n v_2$, $i_2 = -n i_1$ is a pair of controlled sources, mutual
    /// inductance is the coupling factor $k = M/\sqrt{L_1 L_2}$, and an ideal op-amp is a voltage controlled source with
    /// <see cref="SpiceOptions.OpAmpGain"/>.
    /// </summary>
    /// <exception cref="ArgumentException">A value contains a letter without a number, or a coupling factor exceeds 1.</exception>
    /// <exception cref="NotSupportedException">An ideal op-amp without <see cref="SpiceOptions.OpAmpGain"/>.</exception>
    public static SpiceNetlist ToSpice(this Circuit circuit, SpiceOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(circuit);
        circuit.EnsureConnected();
        options ??= new();
        ArgumentOutOfRangeException.ThrowIfLessThan(options.Digits, 1, nameof(options));
        ArgumentOutOfRangeException.ThrowIfGreaterThan(options.Digits, 100, nameof(options));
        return new Writer(circuit, options).Write();
    }

    /// <summary>
    /// A Verilog-A module with one input and one output voltage whose transfer function is $H(s)$, written with
    /// <c>laplace_nd</c> and the coefficients in ascending powers of $s$. Both polynomials are multiplied by the least common
    /// denominator, so that the coefficients are integers where possible.
    /// </summary>
    /// <exception cref="NotSupportedException">$H(s)$ is improper.</exception>
    public static string ToVerilogA(this TransferFunction transfer, string moduleName = "transfer", int digits = 17)
    {
        ArgumentNullException.ThrowIfNull(transfer);
        ArgumentException.ThrowIfNullOrWhiteSpace(moduleName);
        ArgumentOutOfRangeException.ThrowIfLessThan(digits, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(digits, 100);
        if (!transfer.IsProper)
        {
            throw new NotSupportedException("An improper transfer function has no laplace_nd form.");
        }

        if (!(char.IsAsciiLetter(moduleName[0]) || moduleName[0] == '_') || !moduleName.All(c => char.IsAsciiLetterOrDigit(c) || c == '_'))
        {
            throw new ArgumentException($"{moduleName} is not an identifier.", nameof(moduleName));
        }

        var scale = transfer.Numerator.Coefficients.Concat(transfer.Denominator.Coefficients)
            .Aggregate(BigInteger.One, (lcm, c) => lcm / BigInteger.GreatestCommonDivisor(lcm, c.Denominator) * c.Denominator);
        var rounded = false;
        string List(IEnumerable<Rational> coefficients) => string.Join(", ", coefficients.Select(c =>
        {
            var (text, exact) = Decimal(c * new Rational(scale, BigInteger.One), digits);
            rounded |= !exact;
            return text.Contains('.') || text.Contains('e') ? text : text + ".0";
        }).DefaultIfEmpty("0.0"));
        var numerator = List(transfer.Numerator.Coefficients);
        var denominator = List(transfer.Denominator.Coefficients);
        var note = rounded ? $"// coefficients rounded to {digits} significant digits\n" : "";
        return $"`include \"disciplines.vams\"\n\n{note}module {moduleName}(in, out);\n    input in;\n    output out;\n"
            + $"    electrical in, out;\n\n    analog\n        V(out) <+ laplace_nd(V(in), '{{{numerator}}}, '{{{denominator}}});\nendmodule\n";
    }

    // decimal text with at most `digits` significant digits, and whether it is the exact value
    private static (string Text, bool Exact) Decimal(Rational value, int digits)
    {
        if (value.Numerator.IsZero)
        {
            return ("0", true);
        }

        BigInteger p = BigInteger.Abs(value.Numerator), q = value.Denominator;
        static BigInteger Ten(int n) => BigInteger.Pow(10, n);

        // 10^lead <= p/q < 10^(lead + 1)
        int lead = p.ToString(CultureInfo.InvariantCulture).Length - q.ToString(CultureInfo.InvariantCulture).Length;
        if (lead >= 0 ? p < q * Ten(lead) : p * Ten(-lead) < q)
        {
            lead--;
        }

        int exponent = lead - digits + 1;
        var (numerator, denominator) = exponent >= 0 ? (p, q * Ten(exponent)) : (p * Ten(-exponent), q);
        var mantissa = BigInteger.DivRem(numerator, denominator, out var rest);
        bool exact = rest.IsZero;
        if (2 * rest >= denominator)
        {
            mantissa++;
        }

        while ((mantissa % 10).IsZero)
        {
            mantissa /= 10;
            exponent++;
        }

        var figures = mantissa.ToString(CultureInfo.InvariantCulture);
        int point = figures.Length + exponent;    // figures in front of the decimal point
        var text = point is < -5 or > 15
            ? $"{figures}e{exponent.ToString(CultureInfo.InvariantCulture)}"
            : exponent >= 0 ? figures + new string('0', exponent)
            : point > 0 ? figures[..point] + "." + figures[point..]
            : "0." + new string('0', -point) + figures;
        return (value.Numerator.Sign < 0 ? "-" + text : text, exact);
    }

    private sealed class Writer
    {
        private readonly Circuit _circuit;
        private readonly SpiceOptions _options;
        private readonly Dictionary<string, string> _nodes = new(StringComparer.Ordinal);
        private readonly Dictionary<string, string> _elements = new(StringComparer.Ordinal);
        private readonly HashSet<string> _usedNodes = new(StringComparer.OrdinalIgnoreCase) { "0", "gnd" };
        private readonly HashSet<string> _usedElements = new(StringComparer.OrdinalIgnoreCase);
        private readonly List<string> _rounded = [];
        private readonly StringBuilder _body = new();

        public Writer(Circuit circuit, SpiceOptions options) => (_circuit, _options) = (circuit, options);

        public SpiceNetlist Write()
        {
            foreach (var element in _circuit.Elements)
            {
                char letter = element switch
                {
                    Resistor => 'R',
                    Capacitor => 'C',
                    Inductor => 'L',
                    VoltageSource => 'V',
                    CurrentSource => 'I',
                    VoltageControlledVoltageSource or IdealOpAmp or IdealTransformer => 'E',
                    VoltageControlledCurrentSource => 'G',
                    CurrentControlledVoltageSource => 'H',
                    CurrentControlledCurrentSource => 'F',
                    MutualInductance => 'K',
                    _ => throw new NotSupportedException($"{element.Name} has no SPICE form."),
                };
                var name = Legal(element.Name);
                _elements[element.Name] = Fresh(_usedElements, char.ToUpperInvariant(name[0]) == letter ? name : $"{letter}_{name}");
            }

            // elements whose current controls a source get a 0 V source in series at the first terminal
            var controls = _circuit.Elements.Select(e => e switch
            {
                CurrentControlledVoltageSource h => h.Control,
                CurrentControlledCurrentSource f => f.Control,
                _ => null,
            }).OfType<string>().ToHashSet(StringComparer.Ordinal);
            var sense = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var element in _circuit.Elements)
            {
                if (element is IdealTransformer || (controls.Contains(element.Name) && element is not VoltageSource and not MutualInductance))
                {
                    sense[element.Name] = Fresh(_usedElements, $"V_sense_{Legal(element.Name)}");
                }
                else if (element is VoltageSource)
                {
                    sense[element.Name] = _elements[element.Name];
                }
            }

            foreach (var element in _circuit.Elements)
            {
                Element(element, sense);
            }

            var text = new StringBuilder($"* {_options.Title.ReplaceLineEndings(" ")}\n");
            if (_rounded.Count > 0)
            {
                text.Append($"* rounded to {_options.Digits} significant digits: {string.Join(", ", _rounded.Distinct())}\n");
            }

            text.Append(_body);
            foreach (var line in _options.Analyses)
            {
                text.Append(line).Append('\n');
            }

            text.Append(".end\n");
            return new(text.ToString(), _nodes.ToImmutableDictionary(), _elements.ToImmutableDictionary());
        }

        private void Element(CircuitElement element, Dictionary<string, string> sense)
        {
            var name = _elements[element.Name];
            if (element is MutualInductance m)
            {
                Coupling(m, name);
                return;
            }

            if (element is IdealOpAmp o)
            {
                var gain = _options.OpAmpGain ?? throw new NotSupportedException(
                    $"SPICE has no ideal op-amp for {o.Name}: set SpiceOptions.OpAmpGain to use a source with a finite gain.");
                _body.Append($"* {name}: op-amp with finite gain\n");
            }

            string first = Node(element.First), second = Node(element.Second);
            if (sense.TryGetValue(element.Name, out var probe) && element is not VoltageSource)
            {
                var middle = Fresh(_usedNodes, $"sense_{Legal(element.Name)}");
                _body.Append($"{probe} {first} {middle} 0\n");
                first = middle;
            }

            if (element is IdealTransformer t)
            {
                string s1 = Node(t.SecondaryFirst), s2 = Node(t.SecondarySecond);
                var ratio = Number(t.Ratio, name);
                _body.Append($"{name} {first} {second} {s1} {s2} {ratio}\n");
                var mirror = Fresh(_usedElements, $"F_{Legal(t.Name)}");
                _body.Append($"{mirror} {s1} {s2} {probe} {Number(-t.Ratio, mirror)}\n");
                return;
            }

            var rest = element switch
            {
                Resistor r => Number(r.Resistance, name),
                Capacitor c => Number(c.Capacitance, name) + (c.InitialVoltage.ValueOrNull is { } v ? $" ic={Number(v, name)}" : ""),
                Inductor l => Number(l.Inductance, name) + (l.InitialCurrent.ValueOrNull is { } i ? $" ic={Number(i, name)}" : ""),
                VoltageSource v => Source(v.Voltage, v.Phase.ValueOrNull, v.AngularFrequency.ValueOrNull, name),
                CurrentSource i => Source(i.Current, i.Phase.ValueOrNull, i.AngularFrequency.ValueOrNull, name),
                VoltageControlledVoltageSource e => $"{Node(e.ControlPositive)} {Node(e.ControlNegative)} {Number(e.Gain, name)}",
                VoltageControlledCurrentSource g => $"{Node(g.ControlPositive)} {Node(g.ControlNegative)} {Number(g.Transconductance, name)}",
                CurrentControlledVoltageSource h => $"{sense[h.Control]} {Number(h.Transresistance, name)}",
                CurrentControlledCurrentSource f => $"{sense[f.Control]} {Number(f.Gain, name)}",
                IdealOpAmp a => $"{Node(a.NonInverting)} {Node(a.Inverting)} {Number(_options.OpAmpGain!, name)}",
                _ => throw new NotSupportedException($"{element.Name} has no SPICE form."),
            };
            _body.Append($"{name} {first} {second} {rest}\n");
        }

        private void Coupling(MutualInductance m, string name)
        {
            var (first, second) = ((Inductor)_circuit[m.FirstInductor], (Inductor)_circuit[m.SecondInductor]);
            var square = Value(m.Mutual * m.Mutual / (first.Inductance * second.Inductance), name);
            if (square > Rational.One)
            {
                throw new ArgumentException($"The coupling factor of {m.Name} exceeds 1.");
            }

            var mutual = Value(m.Mutual, name);
            if (mutual.Numerator.IsZero)
            {
                _body.Append($"* {name}: no coupling\n");
                return;
            }

            var factor = Expression.Sqrt(Expression.Constant(square));
            _body.Append($"{name} {_elements[first.Name]} {_elements[second.Name]} {Number(mutual.Numerator.Sign < 0 ? -factor : factor, name)}\n");
        }

        private string Source(Expression value, Expression? phase, Expression? frequency, string name)
        {
            var text = Number(value, name);
            if (phase is null && frequency is null)
            {
                return $"DC {text} AC {text}";
            }

            var degrees = phase is null ? "0" : Number(phase * 180 / Expression.Pi, name);
            var note = frequency is null ? "" : $"    ; {Number(frequency, name)} rad/s";
            return $"DC 0 AC {text} {degrees}{note}";
        }

        private Rational Value(Expression expression, string name, int extra = 10)
        {
            var simple = expression.Simplify();
            if (simple is ConstantExpression constant)
            {
                return constant.Value;
            }

            var missing = simple.GetVariables().Where(v => !_options.Values.ContainsKey(v)).Order(StringComparer.Ordinal).ToList();
            if (missing.Count > 0)
            {
                throw new ArgumentException($"{name} needs numbers for {string.Join(", ", missing)}: set SpiceOptions.Values.");
            }

            var context = EvaluationContext.Empty.WithDigits(_options.Digits + extra);
            foreach (var (letter, value) in _options.Values)
            {
                context = context.With(letter, value);
            }

            return simple.Evaluate(context);
        }

        private string Number(Expression expression, string name)
        {
            var value = Value(expression, name);
            var (text, exact) = Decimal(value, _options.Digits);

            // functions such as a square root or pi give other digits with a higher precision
            if (!exact || value != Value(expression, name, 20))
            {
                _rounded.Add(name);
            }

            return text;
        }

        private string Node(CircuitNode node)
        {
            if (node.IsGround)
            {
                return _nodes[node.Name] = "0";
            }

            if (!_nodes.TryGetValue(node.Name, out var written))
            {
                _nodes[node.Name] = written = Fresh(_usedNodes, Legal(node.Name));
            }

            return written;
        }

        private static string Legal(string name)
        {
            var text = new string([.. name.Select(c => char.IsAsciiLetterOrDigit(c) ? c : '_')]);
            return text.Length == 0 ? "n" : text;
        }

        private static string Fresh(HashSet<string> used, string wanted)
        {
            var name = wanted;
            for (int i = 2; !used.Add(name); i++)
            {
                name = $"{wanted}_{i}";
            }

            return name;
        }
    }
}
