using AxiomSharp.Circuits;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Units.Quantities;

namespace AxiomSharp.Docs.Tests;

/// <summary>Samples for the machines, grids and converters of docs/modules/circuits.md.</summary>
public class MachinesExamples
{
    private static double D(Expression value) => value.Evaluate(20).ToDouble();

    [Fact]
    public void PerUnit()
    {
        #region PerUnit
        var transformerBase = PerUnitBase.ThreePhase(1_000_000, 400);
        var gridBase = PerUnitBase.ThreePhase(10_000_000, 400);
        var z = transformerBase.Impedance(ComplexImpedance.Of(0.008, 0.016));   // 0.05 + 0.1j
        var onGrid = z.On(gridBase);                                           // 0.5 + j
        var ohms = onGrid.Ohms;                                                // 0.008 + 0.016j again

        var transformer = PerUnitTransformer.ThreePhase(630_000, 20_000, 420, 0.01, 0.06);
        var between = transformer.Between(PerUnitBase.ThreePhase(1_000_000, 20_000), PerUnitBase.ThreePhase(1_000_000, 400));
        var ratio = between.Ratio;                                             // 20/21, off nominal
        #endregion

        Assert.Equal(Expression.Constant(new Rational(1, 20)), z.Value.Real);
        Assert.Equal(Expression.Constant(new Rational(1, 2)), onGrid.Value.Real);
        Assert.Equal(Expression.Constant(new Rational(1, 125)), ohms.Value.Real);
        Assert.Equal(new Rational(20, 21), ratio);
    }

    [Fact]
    public void LoadFlowOfThreeBuses()
    {
        #region LoadFlow
        var station = GridBus.Slack(20_000);
        var wind = GridBus.Generator(2_000_000, 20_100);
        var town = GridBus.Load(5_000_000, 2_000_000);
        var l1 = new GridLine(station, town, ComplexImpedance.Of(1, 3));
        var l2 = new GridLine(station, wind, ComplexImpedance.Of(2, 5));
        var l3 = new GridLine(wind, town, ComplexImpedance.Of(1, 2));

        var grid = LoadFlow.Solve(l1, l2, l3);
        var status = grid.Status;                    // Converged (other solutions may exist)
        var voltage = grid[town].Voltage;            // about 19.8 kV
        var losses = grid[l1].Losses;                // about 16 kW
        #endregion

        #region TwoBus
        var line = ComplexImpedance.Of(1, 0);
        var limit = LoadFlow.MaximumLoad(100, line, 1);   // 2500 W, exactly
        var at = LoadFlow.TwoBus(100, line, 2500);        // CollapseLimit, 50 V
        var half = LoadFlow.TwoBus(100, line, 1600);      // 80 V and 20 V
        #endregion

        Assert.Equal(LoadFlowStatus.Converged, status);
        Assert.Equal(19_800, D(voltage.Value), 100.0);
        Assert.Equal(16_400, D(losses.Value), 100.0);
        Assert.Equal(Expression.Constant(new Rational(2500)), limit.Value);
        Assert.Equal(TwoBusStatus.CollapseLimit, at.Status);
        Assert.Equal(Expression.Constant(new Rational(80)), half.Solutions[0].Magnitude.Value);
        Assert.Equal(Expression.Constant(new Rational(20)), half.Solutions[1].Magnitude.Value);
    }

    [Fact]
    public void DirectCurrentMotor()
    {
        #region DcMotor
        var motor = DcMotor.PermanentMagnet(1, 0.5, inductance: 10.Millihenries(), inertia: 0.02);
        var point = motor.At(24, 2);              // 4 A, 40 rad/s, efficiency 5/6
        var needed = motor.VoltageFor(60, 2);     // 34 V

        var start = motor.StartUp(24, 2);
        var damping = start.Damping;              // Overdamped (decided exactly)
        var breakaway = start.BreakawayTime;      // the rotor stands until k i = 2 N m: 0.01 ln(6/5) s

        // a hoist drives the load torque also at standstill: 13 N m against 12 N m of starting torque
        var hoist = motor.StartUp(24, 13, LoadKind.Driving);
        var (current, speed) = start.At(100.Milliseconds());
        var picture = motor.SpeedTorquePlot(24);
        #endregion

        Assert.Equal(Expression.Constant(new Rational(5, 6)), point.Efficiency);
        Assert.Equal(Expression.Constant(new Rational(34)), needed.Value);
        Assert.Equal(DampingKind.Overdamped, damping);
        Assert.InRange(speed.ToDouble(), 28, 29);
        Assert.Equal(0.01 * Math.Log(1.2), breakaway!.Value.Evaluate(20).ToDouble(), 1e-15);
        Assert.Equal(StartStatus.RunsBackward, hoist.Status);
        Assert.InRange(current.ToDouble(), 4, 12);
        Assert.Contains("<svg", picture.ToSvg());
    }

    [Fact]
    public void InductionMachineCurve()
    {
        #region Induction
        var machine = new InductionMachine(230, 50.Hertz(), 2, new StatorWinding(1.5, 2), 60, new RotorWinding(1, 2.5));
        var breakdown = machine.Breakdown();                // exact torque and slip
        var rated = machine.At(0.04);                       // torque, current, power factor, efficiency
        var slips = machine.SlipsFor(10);                   // the two slips with 10 N·m
        var fan = LoadLine.Fan(20, 150);
        var running = machine.OperatingPoints(fan);         // with stability
        var picture = machine.TorquePlot(-1, 2, fan);
        #endregion

        Assert.Equal(MachineMode.Motor, rated.Mode);
        Assert.Equal(2, slips.Length);
        Assert.Contains(running, p => p.Stability == RunningStability.Stable);
        Assert.InRange(D(breakdown.Slip), 0.2, 0.25);
        Assert.InRange(D(breakdown.Torque.Value), 70, 85);
        Assert.Contains("<svg", picture.ToSvg());
    }

    [Fact]
    public void Converters()
    {
        #region Converter
        var buck = SwitchedConverter.Buck(12, 0.4, 100.Kilohertz(), 100.Microhenries(), 10.Microfarads(), 5);
        var ideal = buck.Analyze();                               // 4.8 V, continuous, ripple 0.288 A
        var duty = buck.DutyFor(5).Duty;                          // 5/12
        var inductance = buck.InductanceFor(0.2);                 // 144 µH
        var state = buck.SteadyState();                           // periodic state, capacitor ripple included
        var light = buck.WithLoad(500).SteadyState();             // Discontinuous: the voltage rises
        var picture = state.CurrentPlot();
        #endregion

        #region Pwm
        var pwm = new PulseWidthModulation(12, 0.25, 20.Kilohertz());
        var mean = pwm.Mean;                                      // 3 V
        var first = pwm.Amplitude(1);                             // 12 sqrt(2)/pi V
        var fourth = pwm.Amplitude(4);                            // 0
        #endregion

        Assert.Equal(Expression.Constant(new Rational(24, 5)), ideal.OutputVoltage.Value);
        Assert.Equal(ConductionMode.Continuous, ideal.Mode);
        Assert.Equal(Expression.Constant(new Rational(5, 12)), duty);
        Assert.Equal(144e-6, D(inductance.Value), 1e-12);
        Assert.Equal(4.8, D(state.MeanVoltage.Value), 1e-3);
        Assert.Equal(ConductionMode.Discontinuous, light.Mode);
        Assert.True(D(light.MeanVoltage.Value) > 4.9);
        Assert.Contains("<svg", picture.ToSvg());
        Assert.Equal(Expression.Constant(new Rational(3)), mean.Value);
        Assert.Equal(12 * Math.Sqrt(2) / Math.PI, D(first.Value), 1e-9);
        Assert.Equal(0, D(fourth.Value), 1e-12);
    }
}
