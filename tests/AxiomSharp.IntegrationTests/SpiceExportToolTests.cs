using System.Globalization;
using System.Text.RegularExpressions;
using AxiomSharp.Circuits;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.IntegrationTests;

// the netlists in ngspice, compared with the exact DC and AC solutions
public partial class SpiceExportToolTests
{
    private static Expression N(int n, int d = 1) => Expression.Constant(new Rational(n, d));

    private static readonly Circuit Network =
    [
        new VoltageSource("V1", "in", "0", 10),
        new Resistor("R1", "in", "a", 100),
        new Resistor("R2", "a", "0", 220),
        new Capacitor("C1", "a", "0", N(1, 100000)),
        new Inductor("L1", "a", "b", N(1, 10)),
        new Inductor("L2", "c", "0", N(2, 5)),
        new MutualInductance("M", "L1", "L2", N(-1, 8)),
        new Resistor("R3", "b", "0", 330),
        new Resistor("R4", "c", "0", 470),
        new VoltageControlledVoltageSource("E1", "d", "0", "a", "b", 3),
        new Resistor("R5", "d", "e", 1000),
        new CurrentControlledCurrentSource("F1", "e", "0", "R5", N(1, 2)),
        new Resistor("R6", "e", "0", 1500),
        new CurrentControlledVoltageSource("H1", "f", "0", "V1", 50),
        new VoltageControlledCurrentSource("G1", "g", "0", "f", "0", N(1, 500)),
        new Resistor("R7", "f", "g", 2200),
        new Resistor("R8", "g", "0", 680),
        new IdealTransformer("T1", "p", "0", "s", "0", 4),
        new Resistor("R9", "e", "p", 560),
        new Resistor("R10", "s", "0", 56),
        new CurrentSource("I1", "0", "g", N(1, 1000)),
    ];

    private static readonly string[] Nodes = ["a", "b", "c", "d", "e", "f", "g", "p", "s"];

    [GeneratedRegex(@"^(\w+) = (\S+)", RegexOptions.Multiline)]
    private static partial Regex Result();

    private static Dictionary<string, double> Simulate(Circuit circuit, string analysis, IEnumerable<string> expressions,
        SpiceOptions? options = null)
    {
        var lines = expressions.Select((e, i) => $"let r{i} = {e}\nprint r{i}");
        var netlist = circuit.ToSpice((options ?? new()) with
        {
            Analyses = [".control", "set numdgt=15", analysis, .. lines, ".endc"],
        });
        var output = ExternalTools.Run([("net.cir", netlist.Code)], ("ngspice", "-b net.cir"));
        return Result().Matches(output).ToDictionary(m => m.Groups[1].Value,
            m => double.Parse(m.Groups[2].Value.TrimEnd(','), CultureInfo.InvariantCulture));
    }

    private static void Close(Expression expected, double actual)
    {
        var value = expected.Evaluate(EvaluationContext.Empty.WithDigits(30)).ToDouble();
        Assert.True(Math.Abs(value - actual) <= 1e-7 * (1 + Math.Abs(value)), $"expected {value}, ngspice {actual}");
    }

    [ToolFact("ngspice")]
    public void TheOperatingPointIsTheExactOne()
    {
        var dc = Network.SolveDc();
        var results = Simulate(Network, "op", Nodes.Select(n => $"v({n})"));
        for (int i = 0; i < Nodes.Length; i++)
        {
            Close(dc.Voltage(Nodes[i]), results[$"r{i}"]);
        }
    }

    [ToolFact("ngspice")]
    public void TheAcSolutionIsTheExactOne()
    {
        var ac = Network.SolveAc(1000, AmplitudeScale.Peak);
        var frequency = (500 / Math.PI).ToString("R", CultureInfo.InvariantCulture);
        var results = Simulate(Network, $"ac lin 1 {frequency} {frequency}",
            Nodes.SelectMany(n => new[] { $"real(v({n}))", $"imag(v({n}))" }));
        for (int i = 0; i < Nodes.Length; i++)
        {
            var v = ac.Voltage(Nodes[i]);
            Close(v.Real, results[$"r{2 * i}"]);
            Close(v.Imaginary, results[$"r{(2 * i) + 1}"]);
        }
    }
}
