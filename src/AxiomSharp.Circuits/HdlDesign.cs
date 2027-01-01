using System.Globalization;
using System.Numerics;
using System.Text;
using AxiomSharp.Logic;

namespace AxiomSharp.Circuits;

/// <summary>Verilog and VHDL for a single Boolean expression.</summary>
public static class HdlExport
{
    /// <summary>The expression as a combinational Verilog module with the output <paramref name="output"/>.</summary>
    /// <exception cref="ArgumentException">The output is also a variable of the expression.</exception>
    public static ExportedCode ToVerilog(this BooleanExpression expression, string output = "y", HdlOptions? options = null) =>
        Network(expression, output).ToVerilog(options);

    /// <summary>The expression as a combinational VHDL entity with the output <paramref name="output"/>.</summary>
    /// <exception cref="ArgumentException">The output is also a variable of the expression.</exception>
    public static ExportedCode ToVhdl(this BooleanExpression expression, string output = "y", HdlOptions? options = null) =>
        Network(expression, output).ToVhdl(options);

    private static GateNetwork Network(BooleanExpression expression, string output)
    {
        ArgumentNullException.ThrowIfNull(expression);
        ArgumentException.ThrowIfNullOrWhiteSpace(output);
        return expression.GetVariables().Contains(output)
            ? throw new ArgumentException($"{output} is a variable of the expression: choose another output name.", nameof(output))
            : [new Gate(output, expression, 0)];
    }
}

public sealed partial class GateNetwork
{
    /// <summary>
    /// The network, with the registers of the options, as a Verilog module. Without <see cref="HdlOptions.Delays"/> (default) it is
    /// synthesizable: continuous assignments and clocked processes. With delays, inertial delay is a delayed continuous assignment
    /// and transport delay a delayed non-blocking assignment in a process.
    /// </summary>
    /// <exception cref="ArgumentException">The options do not fit the network.</exception>
    /// <exception cref="NotSupportedException">
    /// In the simulation form: a delay has letters or is no multiple of the precision, inputs of a gate have different delays,
    /// transport delay has different rise and fall delays, or a register has a clock arrival time.
    /// </exception>
    public ExportedCode ToVerilog(HdlOptions? options = null)
    {
        var (network, scaled, _) = InHdlUnit(options ?? new(), []);
        return new HdlDesign(network, scaled, HdlLanguage.Verilog).Write();
    }

    /// <summary>
    /// The network, with the registers of the options, as a VHDL entity and architecture. Without <see cref="HdlOptions.Delays"/>
    /// (default) it is synthesizable. With delays, inertial and transport delay are the VHDL constructs of the same names, and generics
    /// <c>init_...</c> hold the values of the gate outputs before time 0 (computed for inputs 0).
    /// </summary>
    /// <exception cref="ArgumentException">The options do not fit the network.</exception>
    /// <exception cref="NotSupportedException">
    /// In the simulation form: a delay has letters or is no multiple of the precision, inputs of a gate have different delays, or a
    /// register has a clock arrival time.
    /// </exception>
    public ExportedCode ToVhdl(HdlOptions? options = null)
    {
        var (network, scaled, _) = InHdlUnit(options ?? new(), []);
        return new HdlDesign(network, scaled, HdlLanguage.Vhdl).Write();
    }

    // With durations every time of the export is in seconds and is converted to HdlOptions.Unit; without them the plain
    // numbers count in that unit, as before. A mixture has no single reading and is refused.
    private (GateNetwork Network, HdlOptions Options, (string Net, Waveform Wave)[] Stimuli) InHdlUnit(HdlOptions options,
        (string Net, Waveform Wave)[] stimuli)
    {
        var registers = options.Registers.IsDefault ? [] : options.Registers;
        foreach (var net in registers.SelectMany(r => r?.Nets ?? []))
        {
            _ = NameOf(net);
        }

        var source = Gates.SelectMany(g => g.InputDelays.Values.Append(g.Delay)).Aggregate(TimeSource.None, (s, d) => s | d.Source);
        source = registers.Aggregate(source, (s, r) => s | r.Source);
        source = stimuli.Aggregate(source, (s, x) => s | (x.Wave?.Source ?? default));
        foreach (var time in new[] { options.Until, options.ClockPeriod })
        {
            if (time is not null)
            {
                source |= options.TimeSources.Contains(time) ? TimeSource.Quantity : TimeValue.SourceOfPlain(time);
            }
        }

        if (!source.HasFlag(TimeSource.Quantity))
        {
            return (this, options, stimuli);
        }

        // synthesis without a test bench writes no time, so nothing can be misread there
        if (source.HasFlag(TimeSource.Plain) && (options.Delays || stimuli.Length > 0))
        {
            throw new ArgumentException(
                "The export mixes durations with plain times: a plain number counts in HdlOptions.Unit there. Give all times as durations.",
                nameof(options));
        }

        var factor = new Rational(System.Numerics.BigInteger.Pow(10, -(int)options.Unit), System.Numerics.BigInteger.One);
        Expression Scale(Expression e) => (e * Expression.Constant(factor)).Simplify();
        var network = new GateNetwork([.. Gates.Select(g => g with
        {
            Delay = g.Delay.Scale(factor),
            InputDelays = g.InputDelays.ToImmutableDictionary(p => p.Key, p => p.Value.Scale(factor)),
        })]);
        var converted = options with
        {
            Registers = [.. registers.Select(r => new Register(r.Name, r.Data, r.Output)
            {
                Setup = Scale(r.Setup),
                Hold = Scale(r.Hold),
                ClockToOutput = r.ClockToOutput.Scale(factor),
                ClockArrival = Scale(r.ClockArrival),
            })],
            Until = options.Until is null ? null : Scale(options.Until),
            ClockPeriod = options.ClockPeriod is null ? null : Scale(options.ClockPeriod),
            TimeSources = [],
        };
        return (network, converted, [.. stimuli.Select(x => (x.Net, x.Wave.Scale(factor)))]);
    }

    internal GateNetwork WithoutDelays() => new([.. Gates.Select(g => new Gate(g.Output, g.Function, 0))]);

    // the values before time 0 as the simulation defines them
    internal Dictionary<string, bool> SettledValues(IReadOnlyDictionary<string, bool> inputs)
    {
        var values = Inputs.ToDictionary(n => n, n => inputs.GetValueOrDefault(n), StringComparer.Ordinal);
        foreach (var gate in Gates)
        {
            values[gate.Output] = false;
        }

        foreach (var gate in Ordered(out _))
        {
            values[gate.Output] = gate.Function.Evaluate(values);
        }

        return values;
    }
}

// the checked pieces of one export: ports, nets, names and delays in multiples of the precision
internal sealed class HdlDesign
{
    private readonly GateNetwork _network;
    private readonly HdlOptions _options;
    private readonly HdlLanguage _language;
    private readonly Dictionary<string, string> _generics;

    public HdlDesign(GateNetwork network, HdlOptions options, HdlLanguage language)
    {
        (_network, _options, _language) = (network, options, language);
        ArgumentException.ThrowIfNullOrWhiteSpace(options.ModuleName);
        if (!Enum.IsDefined(options.Unit) || !Enum.IsDefined(options.Precision) || options.Precision > options.Unit)
        {
            throw new ArgumentException("The precision must be a unit not coarser than the time unit.", nameof(options));
        }

        var registers = options.Registers.IsDefault ? [] : options.Registers;
        Registers = registers;
        var driven = network.Gates.Select(g => g.Output).ToHashSet(StringComparer.Ordinal);
        var all = driven.Concat(network.Inputs).Concat(registers.Select(r => r.Output)).ToHashSet(StringComparer.Ordinal);
        if (registers.Select(r => r.Output).Distinct(StringComparer.Ordinal).Count() != registers.Length
            || registers.Any(r => driven.Contains(r.Output) || !all.Contains(r.Data)))
        {
            throw new ArgumentException("Every register needs an existing data net and an output of its own that no gate drives.", nameof(options));
        }

        Inputs = [.. network.Inputs.Where(n => registers.All(r => r.Output != n))];
        if (registers.Length > 0 && (all.Contains(options.Clock) || (options.Reset is { } r0 && (all.Contains(r0) || r0 == options.Clock))))
        {
            throw new ArgumentException("The clock and the reset need names that no net uses.", nameof(options));
        }

        var read = network.Gates.SelectMany(g => g.Inputs).ToHashSet(StringComparer.Ordinal);
        var drivenNets = network.Gates.Select(g => g.Output).Concat(registers.Select(r => r.Output)).ToList();
        if (options.Outputs.IsDefaultOrEmpty)
        {
            var unread = drivenNets.Where(n => !read.Contains(n)).ToList();
            Outputs = [.. unread.Count > 0 ? unread : drivenNets];
        }
        else
        {
            var wrong = options.Outputs.FirstOrDefault(n => !drivenNets.Contains(n));
            if (wrong is not null || options.Outputs.Distinct(StringComparer.Ordinal).Count() != options.Outputs.Length)
            {
                throw new ArgumentException($"Outputs must be different driven nets: {wrong}.", nameof(options));
            }

            Outputs = options.Outputs;
        }

        // nets that something inside reads; in VHDL an output port that is read gets an internal signal
        Read = [.. read.Concat(registers.Select(r => r.Data))];
        Names = new HdlNames(language);
        ModuleName = Names.Fresh(options.ModuleName);
        IEnumerable<string> ports = registers.Length == 0 ? [] : options.Reset is null ? [options.Clock] : [options.Clock, options.Reset];
        Names.Declare([.. Inputs, .. drivenNets, .. ports]);
        Internal = drivenNets.Where(n => Outputs.Contains(n) && Read.Contains(n) && language == HdlLanguage.Vhdl)
            .ToDictionary(n => n, n => Names.Fresh(Names[n] + "_s"), StringComparer.Ordinal);

        if (options.Delays)
        {
            Delays = network.Gates.ToDictionary(g => g.Output, Delay, StringComparer.Ordinal);
            ClockToOutput = registers.ToDictionary(r => r.Output, RegisterDelay, StringComparer.Ordinal);
        }
        else
        {
            Delays = [];
            ClockToOutput = [];
        }

        _generics = HasInitialGenerics
            ? network.Gates.ToDictionary(g => g.Output, g => Names.Fresh("init_" + Names[g.Output]), StringComparer.Ordinal)
            : [];
    }

    public ImmutableArray<Register> Registers { get; }

    public ImmutableArray<string> Inputs { get; }

    public ImmutableArray<string> Outputs { get; }

    public HashSet<string> Read { get; }

    public HdlNames Names { get; }

    public string ModuleName { get; }

    public Dictionary<string, string> Internal { get; }

    // rise and fall delay of every gate in multiples of the precision
    public Dictionary<string, (BigInteger Rise, BigInteger Fall)> Delays { get; }

    public Dictionary<string, BigInteger> ClockToOutput { get; }

    public GateNetwork Network => _network;

    public HdlTimeUnit Precision => _options.Precision;

    public bool HasInitialGenerics => _language == HdlLanguage.Vhdl && _options.Delays && _network.Gates.Length > 0;

    // the VHDL generic with the value of a gate output before time 0
    public string Generic(string output) => _generics[output];

    public BigInteger StepsPerUnit => BigInteger.Pow(10, _options.Unit - _options.Precision);

    public BigInteger Ticks(LinearTime time, string what)
    {
        if (!time.IsNumber)
        {
            throw new NotSupportedException($"{what} {time.ToExpression()} has letters: a hardware description needs numbers, substitute values first.");
        }

        var ticks = time.Constant * new Rational(StepsPerUnit, 1);
        return ticks.Denominator.IsOne ? ticks.Numerator : throw new NotSupportedException(
            $"{what} {time.Constant} is not a whole multiple of the precision ({_options.Precision} for steps of {_options.Unit}); it is not rounded.");
    }

    private (BigInteger, BigInteger) Delay(Gate gate)
    {
        BigInteger Of(GateDelay d, bool rising) => Ticks(d.Value(rising, _options.Corner), $"A delay of the gate {gate.Output}:");
        var (rise, fall) = (Of(gate.Delay, true), Of(gate.Delay, false));
        if (gate.InputDelays.Values.Any(d => Of(d, true) != rise || Of(d, false) != fall))
        {
            throw new NotSupportedException(
                $"The gate {gate.Output} has different delays from different inputs; a delayed signal assignment has one delay. Use buffer gates.");
        }

        if (_language == HdlLanguage.Verilog && _options.Model == DelayModel.Transport && rise != fall)
        {
            throw new NotSupportedException(
                $"Transport delay with different rise and fall delays (gate {gate.Output}) has no Verilog construct that cancels overtaken changes; use VHDL.");
        }

        return (rise, fall);
    }

    private BigInteger RegisterDelay(Register register)
    {
        if (!LinearTime.Parse(register.ClockArrival, "A clock arrival time").IsZero)
        {
            throw new NotSupportedException($"The register {register.Name} has a clock arrival time; the export has one clock without skew.");
        }

        var range = register.ClockToOutput;
        return Ticks(range.Value(_options.Corner), $"The clock-to-output delay of {register.Name}:");
    }

    // a number of precision steps in the time unit, as a finite decimal
    private string InUnits(BigInteger ticks)
    {
        int decimals = _options.Unit - _options.Precision;
        var whole = BigInteger.DivRem(ticks, StepsPerUnit, out var rest);
        return rest.IsZero ? whole.ToString(CultureInfo.InvariantCulture)
            : $"{whole.ToString(CultureInfo.InvariantCulture)}.{rest.ToString(CultureInfo.InvariantCulture).PadLeft(decimals, '0').TrimEnd('0')}";
    }

    public static string TimeText(HdlTimeUnit unit, int extraDecades = 0)
    {
        int exponent = (int)unit + extraDecades;
        int group = (int)Math.Floor(exponent / 3.0) * 3;
        string name = group switch { -15 => "fs", -12 => "ps", -9 => "ns", -6 => "us", -3 => "ms", _ => "s" };
        return $"{(exponent - group) switch { 0 => "1", 1 => "10", _ => "100" }}{name}";
    }

    public string Timescale() => $"`timescale {TimeText(_options.Unit)}/{TimeText(_options.Precision)}";

    public string Value(BooleanExpression e, Func<string, string> net) => _language == HdlLanguage.Verilog
        ? e switch
        {
            BooleanConstant c => c.Value ? "1'b1" : "1'b0",
            BooleanVariable v => net(v.Name),
            NotExpression n => $"~{Operand(n.Operand, net)}",
            AndExpression a => $"{Operand(a.Left, net)} & {Operand(a.Right, net)}",
            OrExpression o => $"{Operand(o.Left, net)} | {Operand(o.Right, net)}",
            XorExpression x => $"{Operand(x.Left, net)} ^ {Operand(x.Right, net)}",
            IffExpression i => $"~({Operand(i.Left, net)} ^ {Operand(i.Right, net)})",
            ImpliesExpression i => $"~{Operand(i.Antecedent, net)} | {Operand(i.Consequent, net)}",
            _ => throw new NotSupportedException($"No Verilog operator for {e}."),
        }
        : e switch
        {
            BooleanConstant c => c.Value ? "'1'" : "'0'",
            BooleanVariable v => net(v.Name),
            NotExpression n => $"not {Operand(n.Operand, net)}",
            AndExpression a => $"{Operand(a.Left, net)} and {Operand(a.Right, net)}",
            OrExpression o => $"{Operand(o.Left, net)} or {Operand(o.Right, net)}",
            XorExpression x => $"{Operand(x.Left, net)} xor {Operand(x.Right, net)}",
            IffExpression i => $"{Operand(i.Left, net)} xnor {Operand(i.Right, net)}",
            ImpliesExpression i => $"(not {Operand(i.Antecedent, net)}) or {Operand(i.Consequent, net)}",
            _ => throw new NotSupportedException($"No VHDL operator for {e}."),
        };

    private string Operand(BooleanExpression e, Func<string, string> net) =>
        e is BooleanConstant or BooleanVariable ? Value(e, net) : $"({Value(e, net)})";

    public ExportedCode Write()
    {
        var text = new StringBuilder();
        if (_language == HdlLanguage.Verilog)
        {
            Verilog(text);
        }
        else
        {
            Vhdl(text);
        }

        return new(text.ToString(), Names.Map);
    }

    private void Head(StringBuilder text, string comment)
    {
        text.Append(comment).Append(_options.Delays ? " simulation model with delays\n" : " synthesizable, without delays\n");
        foreach (var line in Names.Renamed(comment))
        {
            text.Append(line).Append('\n');
        }
    }

    private void Verilog(StringBuilder text)
    {
        Head(text, "//");
        if (_options.Delays)
        {
            text.Append(Timescale()).Append('\n');
        }

        bool transport = _options.Delays && _options.Model == DelayModel.Transport;
        var registered = Registers.Select(r => r.Output).ToHashSet(StringComparer.Ordinal);
        string Kind(string net) => registered.Contains(net) || transport ? "reg" : "wire";
        string Initial(string net) => registered.Contains(net) ? " = 1'b0" : "";
        var ports = new List<string>();
        if (Registers.Length > 0)
        {
            ports.Add($"input {Names[_options.Clock]}");
            if (_options.Reset is { } reset)
            {
                ports.Add($"input {Names[reset]}");
            }
        }

        ports.AddRange(Inputs.Select(n => $"input {Names[n]}"));
        ports.AddRange(Outputs.Select(n => $"output {Kind(n)} {Names[n]}{Initial(n)}"));
        text.Append("module ").Append(ModuleName).Append(" (\n    ").AppendJoin(",\n    ", ports).Append("\n);\n");
        foreach (var net in _network.Gates.Select(g => g.Output).Concat(Registers.Select(r => r.Output)).Where(n => !Outputs.Contains(n)))
        {
            text.Append($"    {Kind(net)} {Names[net]}{Initial(net)};\n");
        }

        foreach (var gate in _network.Gates)
        {
            var target = Names[gate.Output];
            var value = Value(gate.Function, n => Names[n]);
            var (rise, fall) = _options.Delays ? Delays[gate.Output] : default;
            if (transport)
            {
                var inputs = gate.Inputs;
                var delay = rise.IsZero ? "" : $"#{InUnits(rise)} ";
                text.Append(inputs.Length == 0 ? $"    initial {target} <= {delay}{value};\n"
                    : $"    always begin\n        {target} <= {delay}{value};\n        @({string.Join(" or ", inputs.Select(n => Names[n]))});\n    end\n");
            }
            else
            {
                var delay = rise.IsZero && fall.IsZero ? "" : rise == fall ? $"#{InUnits(rise)} " : $"#({InUnits(rise)}, {InUnits(fall)}) ";
                text.Append($"    assign {delay}{target} = {value};\n");
            }
        }

        foreach (var register in Registers)
        {
            var q = Names[register.Output];
            var delay = _options.Delays && !ClockToOutput[register.Output].IsZero ? $"#{InUnits(ClockToOutput[register.Output])} " : "";
            var data = Names[register.Data];
            text.Append($"    always @(posedge {Names[_options.Clock]})\n");
            text.Append(_options.Reset is { } reset
                ? $"        if ({Names[reset]}) {q} <= {delay}1'b0;\n        else {q} <= {delay}{data};\n"
                : $"        {q} <= {delay}{data};\n");
        }

        text.Append("endmodule\n");
    }

    private void Vhdl(StringBuilder text)
    {
        Head(text, "--");
        text.Append("library ieee;\nuse ieee.std_logic_1164.all;\n\nentity ").Append(ModuleName).Append(" is\n");
        var settled = _network.SettledValues(ImmutableDictionary<string, bool>.Empty);
        if (HasInitialGenerics)
        {
            text.Append("    generic (\n        ")
                .AppendJoin(";\n        ", _network.Gates.Select(g => $"{Generic(g.Output)} : std_logic := '{(settled[g.Output] ? 1 : 0)}'"))
                .Append("\n    );\n");
        }

        var registered = Registers.Select(r => r.Output).ToHashSet(StringComparer.Ordinal);
        string Initial(string net) => registered.Contains(net) ? " := '0'" : _generics.TryGetValue(net, out var g) ? $" := {g}" : "";
        var ports = new List<string>();
        if (Registers.Length > 0)
        {
            ports.Add($"{Names[_options.Clock]} : in std_logic");
            if (_options.Reset is { } reset)
            {
                ports.Add($"{Names[reset]} : in std_logic");
            }
        }

        ports.AddRange(Inputs.Select(n => $"{Names[n]} : in std_logic"));
        ports.AddRange(Outputs.Select(n => $"{Names[n]} : out std_logic{(Internal.ContainsKey(n) ? "" : Initial(n))}"));
        if (ports.Count > 0)
        {
            text.Append("    port (\n        ").AppendJoin(";\n        ", ports).Append("\n    );\n");
        }

        text.Append($"end entity {ModuleName};\n\narchitecture rtl of {ModuleName} is\n");
        string Signal(string net) => Internal.TryGetValue(net, out var s) ? s : Names[net];
        foreach (var net in _network.Gates.Select(g => g.Output).Concat(Registers.Select(r => r.Output))
            .Where(n => !Outputs.Contains(n) || Internal.ContainsKey(n)))
        {
            text.Append($"    signal {Signal(net)} : std_logic{Initial(net)};\n");
        }

        text.Append("begin\n");
        foreach (var (net, signal) in Internal.OrderBy(p => p.Value, StringComparer.Ordinal))
        {
            text.Append($"    {Names[net]} <= {signal};\n");
        }

        var precision = TimeText(_options.Precision)[1..];
        int scale = TimeText(_options.Precision).StartsWith("100", StringComparison.Ordinal) ? 100 : 1;
        string After(BigInteger ticks) => ticks.IsZero ? "" : $" after {(ticks * scale).ToString(CultureInfo.InvariantCulture)} {precision}";
        foreach (var gate in _network.Gates)
        {
            var target = Signal(gate.Output);
            var value = Value(gate.Function, Signal);
            var (rise, fall) = _options.Delays ? Delays[gate.Output] : default;
            var transport = _options.Delays && _options.Model == DelayModel.Transport && !(rise.IsZero && fall.IsZero) ? "transport " : "";
            text.Append(rise == fall ? $"    {target} <= {transport}{value}{After(rise)};\n"
                : $"    {target} <= {transport}'1'{After(rise)} when ({value}) = '1' else '0'{After(fall)};\n");
        }

        foreach (var register in Registers)
        {
            var q = Signal(register.Output);
            var clock = Names[_options.Clock];
            var after = _options.Delays ? After(ClockToOutput[register.Output]) : "";
            var transport = after.Length > 0 ? "transport " : "";
            var assignment = $"{q} <= {transport}{Signal(register.Data)}{after};";
            text.Append($"    process ({clock})\n    begin\n        if rising_edge({clock}) then\n");
            text.Append(_options.Reset is { } reset
                ? $"            if {Names[reset]} = '1' then\n                {q} <= {transport}'0'{after};\n            else\n                {assignment}\n            end if;\n"
                : $"            {assignment}\n");
            text.Append("        end if;\n    end process;\n");
        }

        text.Append("end architecture rtl;\n");
    }
}
