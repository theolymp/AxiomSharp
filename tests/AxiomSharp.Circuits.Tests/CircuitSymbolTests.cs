using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using Xunit;

namespace AxiomSharp.Circuits.Tests;

/// <summary>Every result of a circuit with own variables (<c>Var.New()</c>) carries exactly those variables.</summary>
public class CircuitSymbolTests
{
    private readonly VariableExpression u = Var.New(), r = Var.New(), c = Var.New(), t = Var.New();

    private static Circuit Net(params CircuitElement[] elements) => Circuit.Create(elements);

    private Circuit LowPass() => Net(
        new VoltageSource("u", "in", "0", u),
        new Resistor("R", "in", "out", r),
        new Capacitor("C", "out", "0", c));

    // only symbols that went in (and the Laplace variable), and at least one of them
    private void Own(params Expression[] results)
    {
        var symbols = results.SelectMany(e => e.GetSymbols()).Distinct().ToList();
        Assert.NotEmpty(symbols);
        Assert.All(symbols, s => Assert.Contains(s, new[] { u.Symbol, r.Symbol, c.Symbol, t.Symbol, Circuit.S.Symbol }));
    }

    private void Own(IEnumerable<Condition> conditions) => Own([.. conditions.SelectMany(Sides)]);

    private static IEnumerable<Expression> Sides(Condition condition) => condition switch
    {
        Condition.Relation x => [x.Left, x.Right],
        Condition.Conjunction x => Sides(x.Left).Concat(Sides(x.Right)),
        Condition.Disjunction x => Sides(x.Left).Concat(Sides(x.Right)),
        Condition.Negation x => Sides(x.Operand),
        _ => [],
    };

    [Fact]
    public void TransferFunctionImpedanceAndStability()
    {
        var circuit = LowPass();
        var h = circuit.ParametricTransferFunction("u", "out");
        Own(h.Numerator, h.Denominator);
        // H = 1/(s r c + 1) = 1/11 at r = 2, c = 5, s = 1
        Assert.Equal(new Rational(1, 11), (h.Numerator / h.Denominator).Evaluate(r.Is(2), c.Is(5), Circuit.S.Is(1)));
        // Z = r + 1/(s c)
        var z = circuit.InputImpedance("u");
        Own(z);
        Assert.Equal(new Rational(11, 5), z.Evaluate(r.Is(2), c.Is(5), Circuit.S.Is(1)));
        Own(circuit.ModePolynomial());
        var stability = circuit.StabilityConditions();
        Own([stability.Condition]);
    }

    [Fact]
    public void LaplaceDcAndTransient()
    {
        var solution = LowPass().SolveLaplace();
        Own(solution.Determinant, solution.Voltage("out", "0"), solution.Current("R"));
        Own(solution.Conditions);
        var transient = LowPass().SolveTransient(t);
        Own(transient.VoltageTransform("out"));
        Own(transient.Voltage("out"));
        Own(transient.Conditions);
        var dc = Net(
            new VoltageSource("u", "in", "0", u),
            new Resistor("R", "in", "out", r),
            new Resistor("R2", "out", "0", c)).SolveDc();
        // the divider u c/(r + c)
        Assert.Equal(3, dc.Voltage("out", "0").Evaluate(u.Is(9), r.Is(2), c.Is(1)));
    }

    [Fact]
    public void AcEquivalentsAndTwoPort()
    {
        var ac = LowPass().SolveAc(t, AmplitudeScale.Peak);
        var v = ac.Voltage("out", "0");
        Own(v.Real, v.Imaginary);
        Own(ac.Conditions);
        var thevenin = LowPass().Thevenin("out", "0");
        Own(thevenin.Voltage, thevenin.Impedance);
        var norton = LowPass().Norton("out", "0");
        Own(norton.Current, norton.Admittance);
        var two = LowPass().TwoPort(("in", "0"), ("out", "0"));
        var z = two.Z();
        Own(z[0, 0], z[1, 1]);
    }

    [Fact]
    public void TwoVariablesWithOneNameAreRefused()
    {
        var circuit = Net(
            new VoltageSource("u", "in", "0", 1),
            new Resistor("R", "in", "out", Var.New("r")),
            new Resistor("R2", "out", "0", Var.New("r")));
        Assert.Contains("'r'", Assert.Throws<ArgumentException>(() => circuit.SolveDc()).Message);
    }

    [Fact]
    public void DelaysCarryTheLettersThatWentIn()
    {
        RcTree ladder = [new("a", "in", r, c)];
        Own(ladder.ElmoreDelay("a"));
        var half = LowPass().SolveTransient(t).TimeToReach("out", u / 2);
        Own(half.Time, half.TimeConstant);
        Own(half.Conditions);
        // the gate delays r and r: the arrival is 2 r, and r.Is substitutes into it
        GateNetwork net = [new Gate("n", "NOT a", r), new Gate("y", "NOT n", r)];
        var arrival = net.AnalyzeTiming().Arrival("y");
        Own(arrival.Value);
        Assert.Equal(8, arrival.Value.Evaluate(r.Is(4)));
        Assert.Equal(8, arrival.For(r.Is(4)));
    }
}
