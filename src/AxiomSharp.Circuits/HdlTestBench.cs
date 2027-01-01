using System.Globalization;
using System.Numerics;
using System.Text;
using AxiomSharp.Logic;

namespace AxiomSharp.Circuits;

public sealed partial class GateNetwork
{
    /// <summary>
    /// A self-checking test bench for the module of <c>ToVerilog</c> or <c>ToVhdl</c> with the same options. The expected values come
    /// from the exact simulation of <see cref="Simulate(SimulationOptions, ReadOnlySpan{ValueTuple{string, Waveform}})"/>. The last
    /// line that the run prints starts with <c>PASS</c> or <c>FAIL</c>.
    /// </summary>
    /// <remarks>
    /// <para>Without delays the inputs are applied one instant after the other and the settled outputs are compared.</para>
    /// <para>With delays every output is compared one tenth of the precision before and after each of its changes, and the number of
    /// its changes is counted, so a missing or an additional pulse is found; pulses of width zero are ignored. A Verilog bench lets the
    /// nets settle first and then applies the stimuli, which is impossible for a network with feedback.</para>
    /// <para>With registers the stimuli are read at the start of each clock cycle and the outputs are compared just before the rising
    /// edge in the middle of the cycle. This checks the function of the registers, not setup and hold times (see
    /// <see cref="AnalyzeClock"/>).</para>
    /// </remarks>
    /// <param name="language">The language.</param>
    /// <param name="options">The options of the design.</param>
    /// <param name="stimuli">One waveform for every input net.</param>
    /// <exception cref="ArgumentException">An input has no waveform, or the options do not fit.</exception>
    /// <exception cref="NotSupportedException">A time has letters or does not fit the precision, or the form cannot be tested.</exception>
    /// <exception cref="InvalidOperationException">The run never comes to rest and <see cref="HdlOptions.Until"/> is not set.</exception>
    public ExportedCode ToTestBench(HdlLanguage language, HdlOptions options, params ReadOnlySpan<(string Net, Waveform Wave)> stimuli)
    {
        ArgumentNullException.ThrowIfNull(options);
        if (!Enum.IsDefined(language))
        {
            throw new ArgumentOutOfRangeException(nameof(language), language, "Unknown language.");
        }

        var (network, scaled, converted) = InHdlUnit(options, stimuli.ToArray());
        return network.TestBench(language, scaled, converted);
    }

    /// <summary><see cref="ToTestBench(HdlLanguage, HdlOptions, ReadOnlySpan{ValueTuple{string, Waveform}})"/> with net objects.</summary>
    public ExportedCode ToTestBench(HdlLanguage language, HdlOptions options, (BooleanVariable Net, Waveform Wave) first,
        params ReadOnlySpan<(BooleanVariable Net, Waveform Wave)> more) => ToTestBench(language, options, ByName(first, more));

    private ExportedCode TestBench(HdlLanguage language, HdlOptions options, (string Net, Waveform Wave)[] stimuli)
    {
        var design = new HdlDesign(this, options, language);
        var waves = new Dictionary<string, Waveform>(StringComparer.Ordinal);
        foreach (var (net, wave) in stimuli)
        {
            ArgumentNullException.ThrowIfNull(wave);
            if (!design.Inputs.Contains(net) || !waves.TryAdd(net, wave))
            {
                throw new ArgumentException($"{net} is not an input net or has two waveforms.", nameof(stimuli));
            }
        }

        var missing = design.Inputs.FirstOrDefault(n => !waves.ContainsKey(n));
        if (missing is not null)
        {
            throw new ArgumentException($"The input {missing} has no waveform.", nameof(stimuli));
        }

        var bench = new HdlBench(design, language);
        if (design.Registers.Length > 0)
        {
            Clocked(bench, design, options, waves);
        }
        else if (options.Delays)
        {
            Timed(bench, design, language, options, waves);
        }
        else
        {
            Settled(bench, design, waves);
        }

        return bench.Write();
    }

    private bool HasFeedback()
    {
        _ = Ordered(out bool loop);
        return loop;
    }

    // the input values at time 0 and after every instant at which one changes
    private void Settled(HdlBench bench, HdlDesign design, Dictionary<string, Waveform> waves)
    {
        if (HasFeedback())
        {
            throw new NotSupportedException("A network with feedback has no settled values: set Delays for its test bench.");
        }

        var run = WithoutDelays().Simulate([.. design.Inputs.Select(n => (n, waves[n]))]);
        var instants = new List<LinearTime> { LinearTime.Zero };
        foreach (var time in design.Inputs.SelectMany(n => waves[n].Events).Select(e => e.Time))
        {
            if (!instants.Contains(time))
            {
                instants.Add(time);
            }
        }

        instants.Sort(LinearTime.Compare);
        var step = 100 * design.StepsPerUnit;    // ten time units for each vector
        for (int i = 0; i < instants.Count; i++)
        {
            var at = instants[i].ToExpression();
            foreach (var net in design.Inputs)
            {
                bench.Set(i * step, net, waves[net].At(at));
            }

            foreach (var net in design.Outputs)
            {
                bench.Check((i * step) + (step * 9 / 10), net, run[net].At(at));
            }
        }

        bench.Initial = design.Inputs.ToDictionary(n => n, n => waves[n].At(0), StringComparer.Ordinal);
        bench.End = instants.Count * step;
    }

    private void Timed(HdlBench bench, HdlDesign design, HdlLanguage language, HdlOptions options, Dictionary<string, Waveform> waves)
    {
        bool loop = HasFeedback();
        if (loop && language == HdlLanguage.Verilog)
        {
            throw new NotSupportedException("Verilog nets start unknown, so a loop would stay unknown: use the VHDL test bench.");
        }

        var run = Simulate(new SimulationOptions { Model = options.Model, Corner = options.Corner, Until = options.Until },
            [.. design.Inputs.Select(n => (n, waves[n]))]);
        if (options.Until is null && !run.IsSettled)
        {
            throw new InvalidOperationException($"The run repeats with the period {run.Period} and never ends: set Until.");
        }

        // bench ticks are tenths of the precision
        BigInteger At(LinearTime t) => 10 * design.Ticks(t, "A time");
        var one = 10 * design.StepsPerUnit;
        var slack = design.Delays.Values.Aggregate(BigInteger.Zero, (s, d) => s + (10 * BigInteger.Max(d.Rise, d.Fall))) + one;
        // Verilog: the nets leave the unknown state before the first stimulus
        var start = language == HdlLanguage.Verilog ? slack : BigInteger.Zero;
        var until = options.Until is null ? (BigInteger?)null : At(LinearTime.Parse(options.Until, "A time"));
        bench.Initial = design.Inputs.ToDictionary(n => n, n => waves[n].Initial, StringComparer.Ordinal);
        bench.Arm = start == 0 ? BigInteger.Zero : start - 5;

        var last = BigInteger.Zero;
        foreach (var net in design.Inputs)
        {
            foreach (var (time, value) in waves[net].Events)
            {
                var t = At(time);
                if (until is null || t <= until)
                {
                    bench.Set(start + t, net, value);
                    last = BigInteger.Max(last, t);
                }
            }
        }

        var changes = new Dictionary<string, List<(BigInteger Time, bool Value)>>(StringComparer.Ordinal);
        foreach (var net in design.Outputs)
        {
            var list = changes[net] = [];
            bool value = run[net].Initial;
            foreach (var instant in run[net].Events.GroupBy(e => At(e.Time)))
            {
                if (instant.Last().Value != value)
                {
                    value = instant.Last().Value;
                    list.Add((instant.Key, value));
                    last = BigInteger.Max(last, instant.Key);
                }
            }
        }

        var end = start + (until ?? (last + slack));
        foreach (var (net, list) in changes)
        {
            bool value = run[net].Initial;
            if (list.Count == 0 || list[0].Time > 0)
            {
                bench.Check(start + 1, net, value);
            }

            foreach (var (time, next) in list)
            {
                if (time > 0)
                {
                    bench.Check(start + time - 1, net, value);
                }

                value = next;
                bench.Check(start + time + 1, net, value);
            }

            bench.Check(end + 2, net, value);
            bench.Changes[net] = (run[net].Initial, list.Count);
        }

        bench.End = end + 4;
    }

    private void Clocked(HdlBench bench, HdlDesign design, HdlOptions options, Dictionary<string, Waveform> waves)
    {
        if (HasFeedback())
        {
            throw new NotSupportedException("A test bench with registers needs a network without combinational loops.");
        }

        var one = 10 * design.StepsPerUnit;
        var needed = 2 * (design.Delays.Values.Aggregate(BigInteger.Zero, (s, d) => s + (10 * BigInteger.Max(d.Rise, d.Fall)))
            + (design.ClockToOutput.Count == 0 ? 0 : 10 * design.ClockToOutput.Values.Max()) + one);
        BigInteger period;
        if (options.ClockPeriod is null)
        {
            period = BigInteger.Max(10 * one, needed);
        }
        else
        {
            var given = LinearTime.Parse(options.ClockPeriod, "The clock period");
            period = 10 * design.Ticks(given, "The clock period");
            if (period < needed || !period.IsEven)
            {
                throw new ArgumentException($"The clock period {options.ClockPeriod} is shorter than twice the sum of all delays plus two time steps.", nameof(options));
            }
        }

        // the stimuli are read in model time at the start of each cycle
        Expression CycleTime(int k) => new Rational(k * period, 10 * design.StepsPerUnit);
        BigInteger lastChange = waves.Values.SelectMany(w => w.Events).Select(e => 10 * design.Ticks(e.Time, "A time")).Append(0).Max();
        var cycles = options.Cycles ?? (lastChange / period) + 3;
        if (cycles < 1 || cycles > 100_000)
        {
            throw new ArgumentException("The number of clock cycles must be between 1 and 100000.", nameof(options));
        }

        var flat = WithoutDelays();
        var state = design.Registers.ToDictionary(r => r.Output, _ => false, StringComparer.Ordinal);
        for (int k = 0; k < (int)cycles; k++)
        {
            var at = CycleTime(k);
            var values = design.Inputs.ToDictionary(n => n, n => waves[n].At(at), StringComparer.Ordinal);
            var run = flat.Simulate([.. Inputs.Select(n => (n, Waveform.Constant(values.TryGetValue(n, out var v) ? v : state[n])))]);
            bool Value(string net) => state.TryGetValue(net, out var q) ? q
                : values.TryGetValue(net, out var v) ? v : run[net].Initial;
            var begin = k * period;
            bool reset = k == 0 && options.Reset is not null;
            if (options.Reset is { } name)
            {
                bench.Set(begin, name, reset);
            }

            bench.Set(begin, options.Clock, false);
            foreach (var net in design.Inputs)
            {
                bench.Set(begin, net, values[net]);
            }

            foreach (var net in design.Outputs)
            {
                bench.Check(begin + (period / 2) - 1, net, Value(net));
            }

            bench.Set(begin + (period / 2), options.Clock, true);
            var next = design.Registers.ToDictionary(r => r.Output, r => !reset && Value(r.Data), StringComparer.Ordinal);
            state = next;
        }

        bench.Initial = design.Inputs.ToDictionary(n => n, n => waves[n].At(0), StringComparer.Ordinal);
        bench.Initial[options.Clock] = false;
        if (options.Reset is { } r)
        {
            bench.Initial[r] = true;
        }

        bench.End = (int)cycles * period;
    }
}

// a test bench as a list of timed assignments and checks; times are tenths of the precision
internal sealed class HdlBench(HdlDesign design, HdlLanguage language)
{
    private readonly List<(BigInteger Time, bool IsCheck, string Net, bool Value)> _steps = [];

    public Dictionary<string, bool> Initial { get; set; } = [];

    // the expected number of changes of an output from Arm on
    public Dictionary<string, (bool Initial, int Count)> Changes { get; } = new(StringComparer.Ordinal);

    public BigInteger Arm { get; set; }

    public BigInteger End { get; set; }

    public void Set(BigInteger time, string net, bool value) => _steps.Add((time, false, net, value));

    public void Check(BigInteger time, string net, bool value) => _steps.Add((time, true, net, value));

    public ExportedCode Write()
    {
        var names = design.Names;
        var bench = names.Fresh(design.ModuleName + "_tb");
        var instance = names.Fresh("dut");
        var errors = names.Fresh("errors");
        var counted = Changes.Keys.ToDictionary(n => n,
            n => (Count: names.Fresh("count_" + names[n]), Last: names.Fresh("last_" + names[n]), Monitor: names.Fresh("monitor_" + names[n])),
            StringComparer.Ordinal);
        var precision = (int)design.StepsPerUnit;
        var inputs = Initial.Keys.ToList();
        var outputs = design.Outputs;
        var text = new StringBuilder();
        var steps = _steps.OrderBy(s => s.Time).ThenBy(s => s.IsCheck).ToList();
        if (language == HdlLanguage.Verilog)
        {
            Verilog(text, bench, instance, errors, counted, inputs, outputs, steps);
        }
        else
        {
            Vhdl(text, bench, instance, errors, counted, inputs, outputs, steps);
        }

        return new(text.ToString(), names.Map);
    }

    private string Literal(bool value) => language == HdlLanguage.Verilog ? (value ? "1'b1" : "1'b0") : (value ? "'1'" : "'0'");

    private void Verilog(StringBuilder text, string bench, string instance, string errors,
        Dictionary<string, (string Count, string Last, string Monitor)> counted, List<string> inputs, ImmutableArray<string> outputs,
        List<(BigInteger Time, bool IsCheck, string Net, bool Value)> steps)
    {
        var names = design.Names;
        var unit = HdlDesign.TimeText(design.Precision, -1);
        static string Delay(BigInteger t) => $"#(64'd{t.ToString(CultureInfo.InvariantCulture)})";
        text.Append($"`timescale {unit}/{unit}\nmodule {bench};\n");
        foreach (var net in inputs)
        {
            text.Append($"    reg {names[net]} = {Literal(Initial[net])};\n");
        }

        foreach (var net in outputs)
        {
            text.Append($"    wire {names[net]};\n");
        }

        text.Append($"    integer {errors} = 0;\n");
        foreach (var (net, c) in counted)
        {
            text.Append($"    integer {c.Count} = 0;\n    reg {c.Last};\n");
            text.Append($"    always @({names[net]}) begin : {c.Monitor}\n");
            text.Append($"        if ($time >= 64'd{Arm}) begin\n            #1;\n            if ({names[net]} !== {c.Last}) begin\n");
            text.Append($"                {c.Count} = {c.Count} + 1;\n                {c.Last} = {names[net]};\n            end\n        end\n    end\n");
        }

        text.Append($"    {design.ModuleName} {instance} (")
            .AppendJoin(", ", inputs.Concat(outputs).Select(n => $".{names[n]}({names[n]})")).Append(");\n    initial begin\n");
        var now = BigInteger.Zero;
        void Advance(BigInteger to)
        {
            if (to > now)
            {
                text.Append($"        {Delay(to - now)};\n");
                now = to;
            }
        }

        bool armed = counted.Count == 0;
        void ArmNow()
        {
            armed = true;
            Advance(Arm);
            foreach (var (net, c) in counted)
            {
                text.Append($"        {c.Last} = {Literal(Changes[net].Initial)};\n");
            }
        }

        foreach (var (time, isCheck, net, value) in steps)
        {
            if (!armed && time >= Arm)
            {
                ArmNow();
            }

            Advance(time);
            text.Append(isCheck
                ? $"        if ({names[net]} !== {Literal(value)}) begin {errors} = {errors} + 1; $display(\"mismatch of {names[net]} at %0t\", $time); end\n"
                : $"        {names[net]} = {Literal(value)};\n");
        }

        if (!armed)
        {
            ArmNow();
        }

        Advance(End);
        foreach (var (net, c) in counted)
        {
            text.Append($"        if ({c.Count} != {Changes[net].Count}) begin {errors} = {errors} + 1; $display(\"{names[net]} changed %0d times, expected {Changes[net].Count}\", {c.Count}); end\n");
        }

        text.Append($"        if ({errors} == 0) $display(\"PASS\");\n        else $display(\"FAIL with %0d errors\", {errors});\n");
        text.Append("        $finish(0);\n    end\nendmodule\n");
    }

    private void Vhdl(StringBuilder text, string bench, string instance, string errors,
        Dictionary<string, (string Count, string Last, string Monitor)> counted, List<string> inputs, ImmutableArray<string> outputs,
        List<(BigInteger Time, bool IsCheck, string Net, bool Value)> steps)
    {
        var names = design.Names;
        var precision = HdlDesign.TimeText(design.Precision, -1);
        var unit = precision.TrimStart('0', '1');
        int scale = int.Parse(precision[..^unit.Length], CultureInfo.InvariantCulture);
        string Time(BigInteger t) => $"{(t * scale).ToString(CultureInfo.InvariantCulture)} {unit}";
        text.Append("library ieee;\nuse ieee.std_logic_1164.all;\n\n");
        text.Append($"entity {bench} is\nend entity {bench};\n\narchitecture test of {bench} is\n");
        foreach (var net in inputs)
        {
            text.Append($"    signal {names[net]} : std_logic := {Literal(Initial[net])};\n");
        }

        foreach (var net in outputs)
        {
            text.Append($"    signal {names[net]} : std_logic;\n");
        }

        foreach (var (_, c) in counted)
        {
            text.Append($"    signal {c.Count} : natural := 0;\n");
        }

        text.Append($"begin\n    {instance} : entity work.{design.ModuleName}");
        if (design.HasInitialGenerics)
        {
            var settled = design.Network.SettledValues(Initial);
            text.Append("\n        generic map (")
                .AppendJoin(", ", design.Network.Gates.Select(g => $"{design.Generic(g.Output)} => {Literal(settled[g.Output])}")).Append(')');
        }

        var ports = inputs.Concat(outputs).ToList();
        if (ports.Count > 0)
        {
            text.Append("\n        port map (").AppendJoin(", ", ports.Select(n => $"{names[n]} => {names[n]}")).Append(')');
        }

        text.Append(";\n\n");
        foreach (var (net, c) in counted)
        {
            text.Append($"    {c.Monitor} : process\n        variable previous : std_logic;\n    begin\n");
            text.Append($"        previous := {Literal(Changes[net].Initial)};\n        loop\n            wait on {names[net]};\n            wait for {Time(1)};\n");
            text.Append($"            if {names[net]} /= previous then\n                {c.Count} <= {c.Count} + 1;\n                previous := {names[net]};\n");
            text.Append("            end if;\n        end loop;\n    end process;\n\n");
        }

        text.Append($"    stimuli : process\n        variable {errors} : natural := 0;\n    begin\n");
        var now = BigInteger.Zero;
        void Advance(BigInteger to)
        {
            if (to > now)
            {
                text.Append($"        wait for {Time(to - now)};\n");
                now = to;
            }
        }

        foreach (var (time, isCheck, net, value) in steps)
        {
            Advance(time);
            text.Append(isCheck
                ? $"        if {names[net]} /= {Literal(value)} then\n            {errors} := {errors} + 1;\n            report \"mismatch of {names[net]}\" severity error;\n        end if;\n"
                : $"        {names[net]} <= {Literal(value)};\n");
        }

        Advance(End);
        foreach (var (net, c) in counted)
        {
            text.Append($"        if {c.Count} /= {Changes[net].Count} then\n            {errors} := {errors} + 1;\n            report \"{names[net]} changed \" & integer'image({c.Count}) & \" times, expected {Changes[net].Count}\" severity error;\n        end if;\n");
        }

        text.Append($"        if {errors} = 0 then\n            report \"PASS\";\n        else\n            report \"FAIL with \" & integer'image({errors}) & \" errors\" severity failure;\n        end if;\n");
        text.Append("        std.env.finish;\n    end process;\nend architecture test;\n");
    }
}
