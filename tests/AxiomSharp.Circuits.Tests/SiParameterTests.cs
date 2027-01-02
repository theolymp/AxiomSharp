using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Units.Core;
using AxiomSharp.Units.Quantities;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace AxiomSharp.Circuits.Tests;

/// <summary>Parts take a quantity or a plain number in the coherent SI unit.</summary>
public class SiParameterTests
{
    private static Expression Exactly(long numerator, long denominator = 1) => Expression.Constant(new Rational(numerator, denominator));

    private static Expression Ohms(Si<ElectricResistance> resistance) => resistance.Value;

    [Fact]
    public void EveryNumberTypeAndQuantityIsExactInOhms()
    {
        // 4.7 kOhm = 4700 ohm; 4.7 = 47/10
        Assert.Equal(Exactly(4700), Ohms(4700));
        Assert.Equal(Exactly(4700), Ohms(4700L));
        Assert.Equal(Exactly(47, 10), Ohms(4.7));
        Assert.Equal(Exactly(47, 10), Ohms(4.7f));
        Assert.Equal(Exactly(47, 10), Ohms(4.7m));
        Assert.Equal(Exactly(47, 10), Ohms(new Rational(47, 10)));
        Assert.Equal(Exactly(4700), Ohms(4.7.Kiloohms()));
        Assert.Equal(Exactly(4700), Ohms(4.7m.Kiloohms()));
        Assert.Equal(Exactly(4700), Ohms(new Rational(47, 10).Kiloohms()));
        Assert.Equal(Exactly(4000), Ohms(4.Kiloohms()));
        Assert.Equal(Exactly(4700), Ohms(ElectricResistance<float>.FromKiloohms(4.7f)));
        Assert.Equal(Exactly(4700), Ohms(new Quantity(4700, "Ω")));
    }

    [Fact]
    public void SymbolsStayAndPartsGetTheValueInTheSiUnit()
    {
        var r = Var.New();
        Assert.Equal(r, Ohms(r));
        var u = Part.VoltageSource(12.Volts());
        var r1 = Part.Resistor(4.7.Kiloohms());
        var c1 = Part.Capacitor(100.Nanofarads());
        Circuit circuit = [u & r1 & c1 & CircuitNode.Ground, u.B & CircuitNode.Ground];
        Assert.Equal(Exactly(4700), Assert.IsType<Resistor>(circuit.Elements.Single(e => e.Name == "r1")).Resistance);
        Assert.Equal(Exactly(1, 10_000_000), Assert.IsType<Capacitor>(circuit.Elements.Single(e => e.Name == "c1")).Capacitance);
        Assert.Equal(Exactly(12), Assert.IsType<VoltageSource>(circuit.Elements.Single(e => e.Name == "u")).Voltage);
    }

    [Fact]
    public void AnUntypedQuantityOfAnotherDimensionAndNoValueThrow()
    {
        var wrong = Assert.Throws<ArgumentException>(() => Part.Capacitor(new Quantity(3, "V")));
        Assert.Contains("is not a capacitance", wrong.Message);
        var unset = Assert.Throws<InvalidOperationException>(() => default(Si<ElectricResistance>).Value);
        Assert.Equal("No resistance was given (default value).", unset.Message);
        Assert.Throws<ArgumentException>(() => Ohms(double.NaN));
    }

    [Fact]
    public void FiftyHertzIsOneHundredPiRadiansPerSecond()
    {
        var u = Part.VoltageSource(1, null, 50.Hertz());
        var r = Part.Resistor(1.Kiloohms());
        var c = Part.Capacitor(10.Microfarads());
        Circuit.Nodes(out var a);
        Circuit low = [a & u & CircuitNode.Ground, a & r & c & CircuitNode.Ground];
        var omega = (100 * Expression.Pi).Simplify();

        var typed = low.SolveAc(50.Hertz(), AmplitudeScale.Peak);
        var plain = low.SolveAc(100 * Expression.Pi, AmplitudeScale.Peak);

        Assert.Equal(omega, typed.AngularFrequency);
        // divider: V_C = 1 / (1 + j omega R C) with omega R C = 100 pi * 1000 * 1e-5 = pi, so |V_C|^2 = 1 / (1 + pi^2)
        foreach (var ac in new[] { typed, plain })
        {
            var v = ac.Voltage(c);
            var square = ((v.Real * v.Real) + (v.Imaginary * v.Imaginary)).Evaluate();
            Assert.Equal(1 / (1 + (Math.PI * Math.PI)), square.ToDouble(), 1e-12);
        }

        // a source of 50 Hz is not one of 50 rad/s
        Assert.Throws<InvalidOperationException>(() => low.SolveAc(50, AmplitudeScale.Peak));
        var untyped = Assert.Throws<ArgumentException>(() => low.SolveAc(new Quantity(50, "Hz"), AmplitudeScale.Peak));
        Assert.Contains("angular frequency", untyped.Message);
    }

    [Fact]
    public void AnglesAsAngularFrequencyKeepTheSignRule()
    {
        var u = Part.VoltageSource(1);
        var r = Part.Resistor(1);
        Circuit.Nodes(out var a);
        Circuit loop = [a & u & CircuitNode.Ground, a & r & CircuitNode.Ground];
        Assert.Throws<ArgumentException>(() => loop.SolveAc(-2 * Expression.Pi, AmplitudeScale.Peak));

        // 3 - pi < 0 < pi - 2: the sign is that of the number, not of its coefficients
        Assert.Throws<ArgumentException>(() => loop.SolveAc(3 - Expression.Pi, AmplitudeScale.Peak));
        Assert.Throws<ArgumentException>(() => loop.SolveAc(Expression.Pi - Expression.Pi, AmplitudeScale.Peak));
        Assert.DoesNotContain(loop.SolveAc(Expression.Pi - 2, AmplitudeScale.Peak).Conditions, c => $"{c}".Contains('>'));

        // the sign of 2 pi f is open, so it stays a condition
        var f = Var.New();
        Assert.Contains(loop.SolveAc(2 * Expression.Pi * f, AmplitudeScale.Peak).Conditions, c => $"{c}".Contains('>'));
    }

    [Fact]
    public void DegreesAreExactAndAbsentValuesStayAbsent()
    {
        var source = new VoltageSource("u", "a", "0", 12.Volts()) { Phase = 45.Degrees(), AngularFrequency = 2.RadiansPerSecond() };
        Assert.Equal((Expression.Pi / 4).Simplify(), source.Phase.Value);
        Assert.Equal(Exactly(2), source.AngularFrequency.Value);
        Expression? none = null;
        var capacitor = new Capacitor("c", "a", "0", 2.Picofarads()) { InitialVoltage = none };
        Assert.Null(capacitor.InitialVoltage.ValueOrNull);
        Assert.Equal(Exactly(1, 500_000_000_000), capacitor.Capacitance);
        Assert.Throws<InvalidOperationException>(() => Part.Resistor(none));
    }

    [Fact]
    public void LinesAndTreesTakeQuantities()
    {
        var line = new TransmissionLine(0.05.Kiloohms(), 2.Nanoseconds());
        Assert.Equal((Exactly(50), Exactly(2, 1_000_000_000)), (line.Impedance, line.Delay));
        // Z0 = sqrt(250 nH/m / 100 pF/m) = 50 ohm, delay = 1 m * sqrt(L' C') = 5 ns
        var perLength = TransmissionLine.FromPerLength(new Quantity(250, "nH/m"), new Quantity(100, "pF/m"), 1.Meters());
        Assert.Equal((Exactly(50), Exactly(5, 1_000_000_000)), (perLength.Impedance, perLength.Delay));
        // (50 - 17) ohm in series at the source
        Assert.Equal(Exactly(33), line.SeriesTermination(17.Ohms()));
        Assert.Throws<ArgumentException>(() => LineEnd.Resistor((-1).Ohms()));
        Assert.Throws<ArgumentException>(() => new TransmissionLine(0, 1));
    }

    [Theory]
    [InlineData("new Resistor(\"r\", \"a\", \"0\", 3.Volts())", "CS1503")]
    [InlineData("new Resistor(\"r\", \"a\", \"0\", 3)", null)]
    [InlineData("new Resistor(\"r\", \"a\", \"0\", x)", null)]
    [InlineData("new Resistor(\"r\", \"a\", \"0\", 3.Kiloohms())", null)]
    [InlineData("Part.VoltageSource(1, 50.Hertz())", "CS1503")]
    [InlineData("Part.VoltageSource(1, 45.Degrees(), 50.Hertz())", null)]
    [InlineData("Part.CurrentSource(1, null)", null)]
    [InlineData("Part.Capacitor(1, null)", null)]
    [InlineData("Part.Inductor(10.Millihenries(), 2.Amperes())", null)]
    [InlineData("Part.Inductor(10.Millihenries(), 2.Volts())", "CS1503")]
    [InlineData("Part.Resistor(3.Volts())", "CS1503")]
    [InlineData("Part.VoltageSource(2.Ohms())", "CS1503")]
    [InlineData("Part.Capacitor(2.Seconds())", "CS1503")]
    [InlineData("Part.Resistor(\"4k7\")", "CS1503")]
    [InlineData("Part.Resistor(4700)", null)]
    [InlineData("Part.Resistor(4.7)", null)]
    [InlineData("Part.Resistor(4.7m, \"load\")", null)]
    [InlineData("Part.Resistor(x)", null)]
    [InlineData("Part.Resistor(x + 1)", null)]
    [InlineData("Part.Resistor(4.7.Kiloohms())", null)]
    [InlineData("Part.Capacitor(1, 2)", null)]
    [InlineData("Part.Capacitor(1, 2.Volts(), \"c\")", null)]
    [InlineData("Part.VoltageSource(12, null)", null)]
    [InlineData("Part.VoltageSource(12.Volts(), x, 2, \"u\")", null)]
    [InlineData("new InductionMachine(230, 50, 2, new StatorWinding(1, 2), 60, new RotorWinding(1, 2))", null)]
    [InlineData("new InductionMachine(230, 50, 2, new RotorWinding(1, 2), 60, new StatorWinding(1, 2))", "CS1503")]
    [InlineData("DcMotor.PermanentMagnet(1.Ohms(), 2.Volts())", "CS1503")]
    [InlineData("GridBus.Load(10.Volts())", "CS1503")]
    [InlineData("LoadFlow.Solve(new GridLine(\"a\", \"b\", default))", "CS1503")]
    public void WhatCompiles(string expression, string? error)
    {
        var code = $$"""
            using AxiomSharp.Circuits;
            using AxiomSharp.Core.Expressions;
            using AxiomSharp.Units.Quantities;
            static class Sample
            {
                static object Run(VariableExpression x) => {{expression}};
            }
            """;
        var loaded = new[] { typeof(Part), typeof(Expression), typeof(Si<>) }.Select(t => t.Assembly.Location);
        var references = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator).Union(loaded)
            .Select(path => MetadataReference.CreateFromFile(path));
        var compilation = CSharpCompilation.Create("sample", [CSharpSyntaxTree.ParseText(code)], references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));

        var errors = compilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).ToList();

        Assert.Equal(error is null ? [] : [error], errors.Select(d => d.Id).Distinct());
    }
}
