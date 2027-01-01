using AxiomSharp.Units.Quantities;
using AxiomSharp.Calculus;
using AxiomSharp.Control;
using System.Collections;
using System.Runtime.CompilerServices;

namespace AxiomSharp.Circuits;

// the queries by the objects of the wiring: a part stands for its element, a pin for its node
public sealed partial record Circuit
{
    /// <summary>The element the part became in this circuit.</summary>
    /// <exception cref="ArgumentException">The part is not in this circuit, or is not one element.</exception>
    public CircuitElement this[Part part] => this[NameOf(part)];

    /// <inheritdoc cref="TransferFunction(string, CircuitNode)"/>
    public TransferFunction TransferFunction(string source, Pin pin) => TransferFunction(source, NodeOf(pin));

    /// <inheritdoc cref="TransferFunction(string, CircuitElement)"/>
    public TransferFunction TransferFunction(string source, Part part) => TransferFunction(source, this[part]);

    /// <inheritdoc cref="TransferFunction(string, CircuitNode)"/>
    public TransferFunction TransferFunction(Part source, CircuitNode node) => TransferFunction(NameOf(source), node);

    /// <inheritdoc cref="TransferFunction(string, CircuitElement)"/>
    public TransferFunction TransferFunction(Part source, CircuitElement element) => TransferFunction(NameOf(source), element);

    /// <inheritdoc cref="TransferFunction(string, CircuitNode)"/>
    public TransferFunction TransferFunction(Part source, Pin pin) => TransferFunction(NameOf(source), NodeOf(pin));

    /// <inheritdoc cref="TransferFunction(string, CircuitElement)"/>
    public TransferFunction TransferFunction(Part source, Part part) => TransferFunction(NameOf(source), this[part]);

    /// <inheritdoc cref="ParametricTransferFunction(string, CircuitNode)"/>
    public ParametricTransferFunction ParametricTransferFunction(string source, Pin pin) => ParametricTransferFunction(source, NodeOf(pin));

    /// <inheritdoc cref="ParametricTransferFunction(string, CircuitElement)"/>
    public ParametricTransferFunction ParametricTransferFunction(string source, Part part) => ParametricTransferFunction(source, this[part]);

    /// <inheritdoc cref="ParametricTransferFunction(string, CircuitNode)"/>
    public ParametricTransferFunction ParametricTransferFunction(Part source, CircuitNode node) => ParametricTransferFunction(NameOf(source), node);

    /// <inheritdoc cref="ParametricTransferFunction(string, CircuitElement)"/>
    public ParametricTransferFunction ParametricTransferFunction(Part source, CircuitElement element) => ParametricTransferFunction(NameOf(source), element);

    /// <inheritdoc cref="ParametricTransferFunction(string, CircuitNode)"/>
    public ParametricTransferFunction ParametricTransferFunction(Part source, Pin pin) => ParametricTransferFunction(NameOf(source), NodeOf(pin));

    /// <inheritdoc cref="ParametricTransferFunction(string, CircuitElement)"/>
    public ParametricTransferFunction ParametricTransferFunction(Part source, Part part) => ParametricTransferFunction(NameOf(source), this[part]);

    /// <inheritdoc cref="InputImpedance(string)"/>
    public Expression InputImpedance(Part source) => InputImpedance(NameOf(source));

    /// <inheritdoc cref="Thevenin(CircuitNode, CircuitNode)"/>
    public TheveninEquivalent Thevenin(ConnectionPoint a, ConnectionPoint b) => Thevenin(NodeOf(a), NodeOf(b));

    /// <inheritdoc cref="TheveninDc(CircuitNode, CircuitNode)"/>
    public TheveninEquivalent TheveninDc(ConnectionPoint a, ConnectionPoint b) => TheveninDc(NodeOf(a), NodeOf(b));

    /// <inheritdoc cref="Norton(CircuitNode, CircuitNode)"/>
    public NortonEquivalent Norton(ConnectionPoint a, ConnectionPoint b) => Norton(NodeOf(a), NodeOf(b));

    /// <inheritdoc cref="NortonDc(CircuitNode, CircuitNode)"/>
    public NortonEquivalent NortonDc(ConnectionPoint a, ConnectionPoint b) => NortonDc(NodeOf(a), NodeOf(b));

    /// <inheritdoc cref="TwoPort(ValueTuple{CircuitNode, CircuitNode}, ValueTuple{CircuitNode, CircuitNode})"/>
    public TwoPort TwoPort((ConnectionPoint A, ConnectionPoint B) port1, (ConnectionPoint A, ConnectionPoint B) port2) =>
        TwoPort((NodeOf(port1.A), NodeOf(port1.B)), (NodeOf(port2.A), NodeOf(port2.B)));

    /// <inheritdoc cref="ToStateSpace(IReadOnlyList{CircuitNode}, IReadOnlyList{string})"/>
    public CircuitStateSpace ToStateSpace(IReadOnlyList<ConnectionPoint> voltages, IReadOnlyList<Part>? currents = null)
    {
        ArgumentNullException.ThrowIfNull(voltages);
        return ToStateSpace([.. voltages.Select(NodeOf)], currents is null ? null : [.. currents.Select(NameOf)]);
    }
}

public abstract partial class CircuitResult
{
    /// <summary>The voltage across the part, $v_A - v_B$: the voltage of its element.</summary>
    /// <exception cref="ArgumentException">The part is not in this circuit, or is not one element.</exception>
    public Expression Voltage(Part part)
    {
        var element = _system.Circuit[part];
        return Voltage(element.First, element.Second);
    }

    /// <inheritdoc cref="Voltage(CircuitNode)"/>
    public Expression Voltage(Pin pin) => Voltage(_system.Circuit.NodeOf(pin));

    /// <inheritdoc cref="Voltage(CircuitNode, CircuitNode)"/>
    public Expression Voltage(ConnectionPoint a, ConnectionPoint b) => Voltage(_system.Circuit.NodeOf(a), _system.Circuit.NodeOf(b));

    /// <inheritdoc cref="Current(string)"/>
    public Expression Current(Part part) => Current(_system.Circuit[part]);

    /// <inheritdoc cref="SecondaryCurrent(string)"/>
    public Expression SecondaryCurrent(Part transformer) => SecondaryCurrent(_system.Circuit.NameOf(transformer));

}

public sealed partial class DcOperatingPoint
{
    /// <inheritdoc cref="Power(string)"/>
    public Expression Power(Part part) => Power(System.Circuit.NameOf(part));

}

public sealed partial class AcSolution
{
    /// <summary>The phasor of the voltage across the part, from A to B.</summary>
    public ComplexExpression Voltage(Part part)
    {
        var element = _circuit[part];
        return Voltage(element.First, element.Second);
    }

    /// <inheritdoc cref="Voltage(CircuitNode)"/>
    public ComplexExpression Voltage(Pin pin) => Voltage(_circuit.NodeOf(pin));

    /// <inheritdoc cref="Voltage(CircuitNode, CircuitNode)"/>
    public ComplexExpression Voltage(ConnectionPoint a, ConnectionPoint b) => Voltage(_circuit.NodeOf(a), _circuit.NodeOf(b));

    /// <inheritdoc cref="Current(string)"/>
    public ComplexExpression Current(Part part) => Current(_circuit.NameOf(part));

    /// <inheritdoc cref="Impedance(string)"/>
    public ComplexExpression Impedance(Part part) => Impedance(_circuit.NameOf(part));

    /// <inheritdoc cref="InputImpedance(string)"/>
    public ComplexExpression InputImpedance(Part part) => InputImpedance(_circuit.NameOf(part));

    /// <inheritdoc cref="ComplexPower(string)"/>
    public ComplexExpression ComplexPower(Part part) => ComplexPower(_circuit.NameOf(part));

    /// <inheritdoc cref="ActivePower(string)"/>
    public Expression ActivePower(Part part) => ActivePower(_circuit.NameOf(part));

    /// <inheritdoc cref="ReactivePower(string)"/>
    public Expression ReactivePower(Part part) => ReactivePower(_circuit.NameOf(part));

    /// <inheritdoc cref="ApparentPower(string)"/>
    public Expression ApparentPower(Part part) => ApparentPower(_circuit.NameOf(part));

    /// <inheritdoc cref="PowerFactor(string)"/>
    public Expression PowerFactor(Part part) => PowerFactor(_circuit.NameOf(part));

    /// <inheritdoc cref="VoltageAt(CircuitNode, VariableExpression)"/>
    public Expression VoltageAt(Part part, VariableExpression t) => Time(Voltage(part), t);

    /// <inheritdoc cref="VoltageAt(CircuitNode, VariableExpression)"/>
    public Expression VoltageAt(Pin pin, VariableExpression t) => Time(Voltage(pin), t);

    /// <inheritdoc cref="CurrentAt(string, VariableExpression)"/>
    public Expression CurrentAt(Part part, VariableExpression t) => Time(Current(part), t);

}

public sealed partial class AcSuperposition
{
    /// <inheritdoc cref="VoltageAt(CircuitNode, VariableExpression)"/>
    public Expression VoltageAt(Part part, VariableExpression t) => Sum(Solutions.Select(s => s.VoltageAt(part, t)));

    /// <inheritdoc cref="VoltageAt(CircuitNode, VariableExpression)"/>
    public Expression VoltageAt(Pin pin, VariableExpression t) => Sum(Solutions.Select(s => s.VoltageAt(pin, t)));

    /// <inheritdoc cref="CurrentAt(string, VariableExpression)"/>
    public Expression CurrentAt(Part part, VariableExpression t) => Sum(Solutions.Select(s => s.CurrentAt(part, t)));

    /// <inheritdoc cref="ActivePower(string)"/>
    public Expression ActivePower(Part part) => Sum(Solutions.Select(s => s.ActivePower(part)));

}

public sealed partial class TransientSolution
{
    /// <summary>As <see cref="VoltageTransform(CircuitNode)"/>, for the voltage across the part, from A to B.</summary>
    public Expression VoltageTransform(Part part) => Across(part).ToExpression();

    /// <inheritdoc cref="VoltageTransform(CircuitNode)"/>
    public Expression VoltageTransform(Pin pin) => VoltageTransform(_system.Circuit.NodeOf(pin));

    /// <summary>As <see cref="InitialVoltage(CircuitNode)"/>, for the voltage across the part, from A to B.</summary>
    public Expression InitialVoltage(Part part) => Split(Across(part)).Start;

    /// <inheritdoc cref="InitialVoltage(CircuitNode)"/>
    public Expression InitialVoltage(Pin pin) => InitialVoltage(_system.Circuit.NodeOf(pin));

    /// <summary>As <see cref="VoltageImpulses(CircuitNode)"/>, for the voltage across the part, from A to B.</summary>
    public ImmutableArray<Expression> VoltageImpulses(Part part) => Split(Across(part)).Impulses;

    /// <inheritdoc cref="VoltageImpulses(CircuitNode)"/>
    public ImmutableArray<Expression> VoltageImpulses(Pin pin) => VoltageImpulses(_system.Circuit.NodeOf(pin));

    /// <summary>As <see cref="VoltageCases(CircuitNode)"/>, for the voltage across the part, from A to B.</summary>
    public ParameterCases<Expression> VoltageCases(Part part) => Inverse(Split(Across(part)).Proper);

    /// <inheritdoc cref="VoltageCases(CircuitNode)"/>
    public ParameterCases<Expression> VoltageCases(Pin pin) => VoltageCases(_system.Circuit.NodeOf(pin));

    /// <inheritdoc cref="Voltage(CircuitNode)"/>
    public Expression Voltage(Part part) => Single(VoltageCases(part), $"the voltage of {part}");

    /// <inheritdoc cref="Voltage(CircuitNode)"/>
    public Expression Voltage(Pin pin) => Voltage(_system.Circuit.NodeOf(pin));

    /// <inheritdoc cref="CurrentTransform(string)"/>
    public Expression CurrentTransform(Part part) => CurrentTransform(_system.Circuit.NameOf(part));

    /// <inheritdoc cref="Current(string)"/>
    public Expression Current(Part part) => Current(_system.Circuit.NameOf(part));

    /// <inheritdoc cref="CurrentCases(string)"/>
    public ParameterCases<Expression> CurrentCases(Part part) => CurrentCases(_system.Circuit.NameOf(part));

    /// <inheritdoc cref="InitialCurrent(string)"/>
    public Expression InitialCurrent(Part part) => InitialCurrent(_system.Circuit.NameOf(part));

    /// <inheritdoc cref="CurrentImpulses(string)"/>
    public ImmutableArray<Expression> CurrentImpulses(Part part) => CurrentImpulses(_system.Circuit.NameOf(part));

    /// <inheritdoc cref="TimeToReach(CircuitNode, Si{ElectricPotential})"/>
    public ThresholdTime TimeToReach(Part part, Si<ElectricPotential> level) => TimeToReach(Across(part), level.Value, $"{part}");

    /// <inheritdoc cref="TimeToReach(CircuitNode, Si{ElectricPotential})"/>
    public ThresholdTime TimeToReach(Pin pin, Si<ElectricPotential> level) => TimeToReach(_system.Circuit.NodeOf(pin), level);

    /// <inheritdoc cref="RiseTime(CircuitNode)"/>
    public ThresholdTime RiseTime(Part part) => RiseTime(Across(part), $"{part}");

    /// <inheritdoc cref="RiseTime(CircuitNode)"/>
    public ThresholdTime RiseTime(Pin pin) => RiseTime(_system.Circuit.NodeOf(pin));

    private Ratio Across(Part part)
    {
        var element = _system.Circuit[part];
        return _system.Value(_system.VoltageForm(element.First, element.Second));
    }
}
