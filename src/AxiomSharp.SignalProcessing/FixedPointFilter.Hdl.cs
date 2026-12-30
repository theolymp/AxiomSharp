using System.Globalization;
using System.Numerics;
using System.Text;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Logic;

namespace AxiomSharp.SignalProcessing;

public sealed partial class FixedPointFilter
{
    /// <summary>
    /// A synthesizable Verilog module with the ports <c>clk</c>, <c>rst</c> (synchronous), <c>x</c> and <c>y</c> (signed, signal
    /// format): at each rising edge it takes one sample and <c>y</c> shows the output of <see cref="Filter"/> for it. All sections
    /// are computed in the same cycle.
    /// </summary>
    public ExportedCode ToVerilog(string moduleName = "filter")
    {
        var (names, module) = Named(HdlLanguage.Verilog, moduleName);
        int word = Signal.WordLength, width = AccumulatorWidth(), shift = Coefficients.FractionBits;
        string Constant(BigInteger v) => $"{(v.Sign < 0 ? "-" : "")}{width}'sd{BigInteger.Abs(v).ToString(CultureInfo.InvariantCulture)}";
        var text = new StringBuilder($"// {Describe()}\n");
        text.Append($"module {module} (\n    input clk,\n    input rst,\n    input signed [{word - 1}:0] x,\n    output reg signed [{word - 1}:0] y\n);\n");
        var update = new StringBuilder();
        var clear = new StringBuilder();
        var input = "x";
        for (int i = 0; i < _raw.Length; i++)
        {
            var (b, a) = _raw[i];
            var output = $"s{i}_out";
            foreach (var (letter, count, source) in new[] { ('x', b.Length - 1, input), ('y', a.Length, output) })
            {
                for (int k = 1; k <= count; k++)
                {
                    text.Append($"    reg signed [{word - 1}:0] s{i}_{letter}{k} = 0;\n");
                    update.Append($"            s{i}_{letter}{k} <= {(k == 1 ? source : $"s{i}_{letter}{k - 1}")};\n");
                    clear.Append($"            s{i}_{letter}{k} <= 0;\n");
                }
            }

            var terms = b.Select((c, k) => (c, Signal: k == 0 ? input : $"s{i}_x{k}"))
                .Concat(a.Select((c, k) => (c: -c, Signal: $"s{i}_y{k + 1}")))
                .Where(t => !t.c.IsZero).Select(t => $"(({Constant(t.c)}) * {t.Signal})").ToList();
            text.Append($"    wire signed [{width - 1}:0] s{i}_acc = {(terms.Count == 0 ? Constant(0) : string.Join(" + ", terms))};\n");
            var rounded = $"s{i}_acc";
            if (shift > 0)
            {
                rounded = $"s{i}_q";
                text.Append(Rounding switch
                {
                    FixedPointRounding.Floor => $"    wire signed [{width - 1}:0] {rounded} = s{i}_acc >>> {shift};\n",
                    FixedPointRounding.NearestUp =>
                        $"    wire signed [{width - 1}:0] {rounded} = (s{i}_acc + {Constant(BigInteger.One << (shift - 1))}) >>> {shift};\n",
                    _ => $"    wire signed [{width - 1}:0] s{i}_t = s{i}_acc >>> {shift};\n"
                        + $"    wire s{i}_up = s{i}_acc[{shift - 1}] & (s{i}_t[0]{(shift > 1 ? $" | (|s{i}_acc[{shift - 2}:0])" : "")});\n"
                        + $"    wire signed [{width - 1}:0] {rounded} = s{i}_t + $signed({{{width - 1}'d0, s{i}_up}});\n",
                });
            }

            var cut = $"$signed({rounded}[{word - 1}:0])";
            text.Append(Overflow == FixedPointOverflow.Wrap ? $"    wire signed [{word - 1}:0] {output} = {cut};\n"
                : $"    wire signed [{word - 1}:0] {output} = {rounded} > $signed({Constant(Signal.MaximumRaw)}) ? {word}'sd{Signal.MaximumRaw}\n"
                    + $"        : {rounded} < $signed({Constant(Signal.MinimumRaw)}) ? -{word}'sd{-Signal.MinimumRaw} : {cut};\n");
            input = output;
        }

        text.Append($"    always @(posedge clk)\n        if (rst) begin\n{clear}            y <= 0;\n        end else begin\n{update}            y <= {input};\n        end\nendmodule\n");
        return new(text.ToString(), names);
    }

    /// <summary>The same design as <see cref="ToVerilog"/> in VHDL-2008 with <c>numeric_std.signed</c> ports.</summary>
    public ExportedCode ToVhdl(string moduleName = "filter")
    {
        var (names, module) = Named(HdlLanguage.Vhdl, moduleName);
        int word = Signal.WordLength, width = AccumulatorWidth(), shift = Coefficients.FractionBits;
        string Constant(BigInteger v) => $"signed'(\"{Bits(v, width)}\")";
        var text = new StringBuilder($"-- {Describe()}\nlibrary ieee;\nuse ieee.std_logic_1164.all;\nuse ieee.numeric_std.all;\n\n");
        text.Append($"entity {module} is\n    port (\n        clk : in std_logic;\n        rst : in std_logic;\n");
        text.Append($"        x : in signed({word - 1} downto 0);\n        y : out signed({word - 1} downto 0)\n    );\nend entity {module};\n\n");
        text.Append($"architecture rtl of {module} is\n");
        var variables = new StringBuilder();
        var body = new StringBuilder();
        var update = new StringBuilder();
        var clear = new StringBuilder();
        var input = "x";
        for (int i = 0; i < _raw.Length; i++)
        {
            var (b, a) = _raw[i];
            var output = $"s{i}_out";
            variables.Append($"        variable {output} : signed({word - 1} downto 0);\n");
            variables.Append($"        variable s{i}_acc, s{i}_q : signed({width - 1} downto 0);\n");
            foreach (var (letter, count, source) in new[] { ('x', b.Length - 1, input), ('y', a.Length, output) })
            {
                for (int k = 1; k <= count; k++)
                {
                    text.Append($"    signal s{i}_{letter}{k} : signed({word - 1} downto 0) := (others => '0');\n");
                    update.Append($"                s{i}_{letter}{k} <= {(k == 1 ? source : $"s{i}_{letter}{k - 1}")};\n");
                    clear.Append($"                s{i}_{letter}{k} <= (others => '0');\n");
                }
            }

            body.Append($"                s{i}_acc := (others => '0');\n");
            foreach (var (c, signal) in b.Select((c, k) => (c, k == 0 ? input : $"s{i}_x{k}"))
                .Concat(a.Select((c, k) => (-c, $"s{i}_y{k + 1}"))).Where(t => !t.Item1.IsZero))
            {
                body.Append($"                s{i}_acc := s{i}_acc + resize({Constant(c)} * resize({signal}, {width}), {width});\n");
            }

            if (shift > 0 && Rounding == FixedPointRounding.NearestUp)
            {
                body.Append($"                s{i}_acc := s{i}_acc + {Constant(BigInteger.One << (shift - 1))};\n");
            }

            body.Append($"                s{i}_q := shift_right(s{i}_acc, {shift});\n");
            if (shift > 0 && Rounding == FixedPointRounding.NearestEven)
            {
                var sticky = shift > 1 ? $" or unsigned(s{i}_acc({shift - 2} downto 0)) /= 0" : "";
                body.Append($"                if s{i}_acc({shift - 1}) = '1' and (s{i}_q(0) = '1'{sticky}) then\n");
                body.Append($"                    s{i}_q := s{i}_q + 1;\n                end if;\n");
            }

            var cut = $"s{i}_q({word - 1} downto 0)";
            body.Append(Overflow == FixedPointOverflow.Wrap ? $"                {output} := {cut};\n"
                : $"                if s{i}_q > {Constant(Signal.MaximumRaw)} then\n                    {output} := signed'(\"{Bits(Signal.MaximumRaw, word)}\");\n"
                    + $"                elsif s{i}_q < {Constant(Signal.MinimumRaw)} then\n                    {output} := signed'(\"{Bits(Signal.MinimumRaw, word)}\");\n"
                    + $"                else\n                    {output} := {cut};\n                end if;\n");
            input = output;
        }

        text.Append($"begin\n    process (clk)\n{variables}    begin\n        if rising_edge(clk) then\n            if rst = '1' then\n");
        text.Append($"{clear}                y <= (others => '0');\n            else\n{body}{update}                y <= {input};\n");
        text.Append("            end if;\n        end if;\n    end process;\nend architecture rtl;\n");
        return new(text.ToString(), names);
    }

    /// <summary>
    /// A self-checking test bench for <see cref="ToVerilog"/> or <see cref="ToVhdl"/> with the same module name: reset, then one
    /// input sample per clock, each output compared bit for bit with <see cref="Filter"/>. The last line that it prints starts
    /// with <c>PASS</c> or <c>FAIL</c>.
    /// </summary>
    /// <exception cref="ArgumentException">There is no input.</exception>
    public ExportedCode ToTestBench(HdlLanguage language, ReadOnlySpan<Rational> input, string moduleName = "filter")
    {
        if (input.Length == 0)
        {
            throw new ArgumentException("A test bench needs input samples.", nameof(input));
        }

        var (names, module) = Named(language, moduleName);
        var x = new BigInteger[input.Length];
        for (int i = 0; i < x.Length; i++)
        {
            x[i] = Raw(input[i]);
        }

        var y = Run(x);
        int word = Signal.WordLength;
        var text = new StringBuilder();
        if (language == HdlLanguage.Verilog)
        {
            string Value(BigInteger v) => $"{word}'b{Bits(v, word)}";
            text.Append($"`timescale 1ns/1ns\nmodule {module}_tb;\n    reg clk = 0;\n    reg rst = 1;\n    reg signed [{word - 1}:0] x = 0;\n");
            text.Append($"    wire signed [{word - 1}:0] y;\n    integer errors = 0;\n    {module} dut (.clk(clk), .rst(rst), .x(x), .y(y));\n");
            text.Append("    initial begin\n        #5 clk = 1;\n        #5 clk = 0; rst = 0;\n");
            for (int n = 0; n < x.Length; n++)
            {
                text.Append($"        x = {Value(x[n])};\n        #5 clk = 1;\n        #5 if (y !== {Value(y[n])}) begin errors = errors + 1; $display(\"mismatch at sample {n}\"); end\n        clk = 0;\n");
            }

            text.Append("        if (errors == 0) $display(\"PASS\");\n        else $display(\"FAIL with %0d errors\", errors);\n        $finish(0);\n    end\nendmodule\n");
        }
        else
        {
            string Value(BigInteger v) => $"\"{Bits(v, word)}\"";
            text.Append($"library ieee;\nuse ieee.std_logic_1164.all;\nuse ieee.numeric_std.all;\n\nentity {module}_tb is\nend entity {module}_tb;\n\n");
            text.Append($"architecture test of {module}_tb is\n    signal clk : std_logic := '0';\n    signal rst : std_logic := '1';\n");
            text.Append($"    signal x : signed({word - 1} downto 0) := (others => '0');\n    signal y : signed({word - 1} downto 0);\nbegin\n");
            text.Append($"    dut : entity work.{module} port map (clk => clk, rst => rst, x => x, y => y);\n\n");
            text.Append("    stimuli : process\n        variable errors : natural := 0;\n    begin\n        wait for 5 ns;\n        clk <= '1';\n        wait for 5 ns;\n        clk <= '0';\n        rst <= '0';\n");
            for (int n = 0; n < x.Length; n++)
            {
                text.Append($"        x <= {Value(x[n])};\n        wait for 5 ns;\n        clk <= '1';\n        wait for 5 ns;\n");
                text.Append($"        if y /= signed'({Value(y[n])}) then\n            errors := errors + 1;\n            report \"mismatch at sample {n}\" severity error;\n        end if;\n        clk <= '0';\n");
            }

            text.Append("        if errors = 0 then\n            report \"PASS\";\n        else\n            report \"FAIL with \" & integer'image(errors) & \" errors\" severity failure;\n        end if;\n        std.env.finish;\n    end process;\nend architecture test;\n");
        }

        return new(text.ToString(), names);
    }

    private static (System.Collections.Immutable.ImmutableDictionary<string, string>, string) Named(HdlLanguage language, string moduleName)
    {
        var names = new HdlNames(language);
        foreach (var port in (string[])["clk", "rst", "x", "y", "dut", "errors", "stimuli"])
        {
            names.Fresh(port);
        }

        names.Declare(moduleName);
        return (names.Map, names[moduleName]);
    }

    private string Describe() =>
        $"{_raw.Length} direct form I section(s), signal {Signal}, coefficients {Coefficients}, rounding {Rounding}, overflow {Overflow}";

    // two's complement, most significant bit first
    private static string Bits(BigInteger value, int width)
    {
        var bits = value.Sign < 0 ? (BigInteger.One << width) + value : value;
        return string.Create(width, bits, static (span, v) =>
        {
            for (int i = 0; i < span.Length; i++)
            {
                span[i] = (v >> (span.Length - 1 - i)).IsEven ? '0' : '1';
            }
        });
    }

    // wide enough for every sum of products of values of the two formats, so the accumulator is exact
    private int AccumulatorWidth()
    {
        var largest = _raw.Max(s => (s.B.Concat(s.A).Aggregate(BigInteger.Zero, (sum, c) => sum + BigInteger.Abs(c)) << (Signal.WordLength - 1))
            + (BigInteger.One << Coefficients.FractionBits));
        return (int)Math.Max(largest.GetBitLength() + 1, Math.Max(Signal.WordLength, Coefficients.WordLength)) + 1;
    }
}
