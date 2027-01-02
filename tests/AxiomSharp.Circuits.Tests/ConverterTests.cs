using System.Numerics;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Units.Quantities;

namespace AxiomSharp.Circuits.Tests;

/// <summary>Switched converters against a numerical integration of the switched circuit.</summary>
public class ConverterTests
{
    // classical Runge-Kutta over many periods with the diode clamping the current at zero; mean and ripple of the last period
    private static (double Mean, double Ripple, double Current) Simulate(ConverterTopology topology, double input, double duty,
        double frequency, double l, double c, double r, int periods)
    {
        const int Steps = 2000;
        double dt = 1 / frequency / Steps, i = 0, v = 0, sum = 0, min = double.MaxValue, max = double.MinValue, sumI = 0;
        for (int p = 0; p < periods; p++)
        {
            for (int k = 0; k < Steps; k++)
            {
                bool on = k < duty * Steps - 0.5;
                (double, double) F(double ci, double cv)
                {
                    bool conducting = on || ci > 0;
                    double across = topology switch
                    {
                        ConverterTopology.Buck => on ? input - cv : -cv,
                        ConverterTopology.Boost => on ? input : input - cv,
                        _ => on ? input : -cv,
                    };
                    double into = topology == ConverterTopology.Buck ? ci : on ? 0 : ci;
                    return (conducting ? across / l : 0, (into - cv / r) / c);
                }

                var (a1, b1) = F(i, v);
                var (a2, b2) = F(i + a1 * dt / 2, v + b1 * dt / 2);
                var (a3, b3) = F(i + a2 * dt / 2, v + b2 * dt / 2);
                var (a4, b4) = F(i + a3 * dt, v + b3 * dt);
                i += (a1 + 2 * a2 + 2 * a3 + a4) * dt / 6;
                v += (b1 + 2 * b2 + 2 * b3 + b4) * dt / 6;
                i = on ? i : Math.Max(0, i);
                if (p == periods - 1)
                {
                    sum += v;
                    sumI += i;
                    min = Math.Min(min, v);
                    max = Math.Max(max, v);
                }
            }
        }

        return (sum / Steps, max - min, sumI / Steps);
    }

    [Theory]
    [InlineData(ConverterTopology.Buck, 5, 100, 10)]
    [InlineData(ConverterTopology.Boost, 20, 100, 10)]
    [InlineData(ConverterTopology.BuckBoost, 10, 100, 10)]
    [InlineData(ConverterTopology.Buck, 200, 10, 1)]
    [InlineData(ConverterTopology.Boost, 200, 10, 2)]
    [InlineData(ConverterTopology.BuckBoost, 200, 10, 2)]
    public void TheSteadyStateIsThatOfTheSwitchedCircuit(ConverterTopology topology, int load, int microhenries, int microfarads)
    {
        var duty = new Rational(2, 5);
        var converter = topology switch
        {
            ConverterTopology.Buck => SwitchedConverter.Buck(12, duty, 100.Kilohertz(), microhenries.Microhenries(), microfarads.Microfarads(), load),
            ConverterTopology.Boost => SwitchedConverter.Boost(12, duty, 100.Kilohertz(), microhenries.Microhenries(), microfarads.Microfarads(), load),
            _ => SwitchedConverter.BuckBoost(12, duty, 100.Kilohertz(), microhenries.Microhenries(), microfarads.Microfarads(), load),
        };

        var state = converter.SteadyState(10);
        var (mean, ripple, current) = Simulate(topology, 12, 0.4, 1e5, microhenries * 1e-6, microfarads * 1e-6, load, 600);

        Assert.Equal(load >= 200 ? ConductionMode.Discontinuous : ConductionMode.Continuous, state.Mode);
        var v = state.MeanVoltage.Value.Evaluate().ToDouble();
        Assert.Equal(mean, v, 5e-3 * mean);
        Assert.Equal(ripple, state.VoltageRipple.Value.Evaluate().ToDouble(), 2e-2 * ripple);
        Assert.Equal(current, state.MeanCurrent.Value.Evaluate().ToDouble(), 1e-2 * current);

        // power balance: what the source delivers is what the load turns into heat, mean of v^2 over R
        var input = state.InputPower.Value.Evaluate().ToDouble();
        var square = Enumerable.Range(0, 400)
            .Select(k => state.At(new Rational(k, 400) / 100_000).Voltage.ToDouble())
            .Average(x => x * x);
        Assert.Equal(square / load, input, 2e-3 * input);
    }

    [Fact]
    public void ContinuousStartValuesAreExactAndPeriodic()
    {
        var converter = SwitchedConverter.Buck(12, new Rational(1, 2), 100.Kilohertz(), 100.Microhenries(), 10.Microfarads(), 5);
        var state = converter.SteadyState();
        var t = Var.New();
        var last = state.Segments[^1];
        var end = last.Duration.Value.Evaluate(30);

        // the end of the off part is the start of the on part
        var current = last.Current(t).Substitute(t, Expression.Constant(end)).Evaluate(20);
        Assert.Equal(state.InitialCurrent.Value.Evaluate(20).ToDouble(), current.ToDouble(), 1e-12);
    }

    [Fact]
    public void TheDesignsAreInverseToTheAnalysis()
    {
        var converter = SwitchedConverter.Boost(12, new Rational(1, 2), 100.Kilohertz(), 100.Microhenries(), 100.Microfarads(), 20);

        var duty = converter.DutyFor(48);
        Assert.Equal(ConductionMode.Continuous, duty.Mode);
        Assert.Equal(Expression.Constant(new Rational(3, 4)), duty.Duty);
        var l = converter.InductanceFor(0.5).Value;
        // ripple of the boost: U D T / L, so L = 12 * 1/2 * 10 us / 0.5 A = 120 uH
        Assert.Equal(Expression.Constant(new Rational(12, 100_000)), l);
    }

    [Theory]
    [InlineData(ConverterTopology.Buck)]
    [InlineData(ConverterTopology.Boost)]
    [InlineData(ConverterTopology.BuckBoost)]
    public void TheDutyOfTheRadicalOutputComesBack(ConverterTopology topology)
    {
        var converter = topology switch
        {
            ConverterTopology.Buck => SwitchedConverter.Buck(12, 0.4, 100.Kilohertz(), 10.Microhenries(), 10.Microfarads(), 200),
            ConverterTopology.Boost => SwitchedConverter.Boost(12, 0.4, 100.Kilohertz(), 10.Microhenries(), 10.Microfarads(), 200),
            _ => SwitchedConverter.BuckBoost(12, 0.4, 100.Kilohertz(), 10.Microhenries(), 10.Microfarads(), 200),
        };

        var design = converter.DutyFor(converter.Analyze().OutputVoltage.Value);

        Assert.Equal(ConductionMode.Discontinuous, design.Mode);
        Assert.Equal(0.4, design.Duty.Evaluate(30).ToDouble(), 1e-12);
    }

    [Fact]
    public void AtTheBoundaryTheModeSaysSo()
    {
        // buck: 2 L f / R = 1 - D for R = 40, L = 100 uH, f = 100 kHz, D = 1/2
        var converter = SwitchedConverter.Buck(12, new Rational(1, 2), 100.Kilohertz(), 100.Microhenries(), 10.Microfarads(), 40);
        Assert.Equal(ConductionMode.Boundary, converter.Analyze().Mode);
    }

    [Fact]
    public void PulseWidthCoefficientsAreTheFourierIntegrals()
    {
        var pwm = new PulseWidthModulation(10, new Rational(3, 10), 1.Kilohertz(), -2);
        for (int n = 1; n <= 7; n++)
        {
            var sum = Complex.Zero;
            for (int k = 0; k < 100_000; k++)
            {
                var x = (k + 0.5) / 100_000;
                sum += (x < 0.3 ? 10 : -2) * Complex.Exp(new Complex(0, -2 * Math.PI * n * x));
            }

            var exact = pwm.Coefficient(n);
            Assert.Equal(sum.Real / 100_000, exact.Real.Evaluate().ToDouble(), 1e-8);
            Assert.Equal(sum.Imaginary / 100_000, exact.Imaginary.Evaluate().ToDouble(), 1e-8);
            Assert.Equal(2 * sum.Magnitude / 100_000, pwm.Amplitude(n).Value.Evaluate().ToDouble(), 1e-8);
        }
    }

    [Fact]
    public void MisuseThrows()
    {
        Assert.ThrowsAny<ArgumentException>(() => SwitchedConverter.Buck(12, 1, 100.Kilohertz(), 1, 1, 1));
        Assert.ThrowsAny<ArgumentException>(() => SwitchedConverter.Buck(-12, new Rational(1, 2), 100.Kilohertz(), 1, 1, 1));
        Assert.ThrowsAny<ArgumentException>(() => SwitchedConverter.Buck(12, new Rational(1, 2), 0, 1, 1, 1));
        Assert.ThrowsAny<ArgumentException>(() => SwitchedConverter.Buck(double.NaN, new Rational(1, 2), 1, 1, 1, 1));
        var converter = SwitchedConverter.Buck(12, new Rational(1, 2), 100.Kilohertz(), 100.Microhenries(), 10.Microfarads(), 5);
        Assert.ThrowsAny<Exception>(() => converter.DutyFor(13));
        Assert.ThrowsAny<ArgumentException>(() => converter.SteadyState(0));
    }
}
