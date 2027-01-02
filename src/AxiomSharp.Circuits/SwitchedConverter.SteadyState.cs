using System.Globalization;
using AxiomSharp.Visualization;

namespace AxiomSharp.Circuits;

/// <summary>The position of the switches during a part of a period.</summary>
public enum SwitchState
{
    /// <summary>The switch conducts.</summary>
    On,

    /// <summary>The switch is open, the diode conducts.</summary>
    Off,

    /// <summary>Both are open: no inductor current.</summary>
    Idle,
}

/// <summary>
/// One part of the period: a linear circuit. <see cref="Current"/> and <see cref="Voltage"/> give the inductor current and the
/// capacitor voltage at the time $t$ counted from <see cref="Start"/>.
/// </summary>
public sealed class ConverterSegment
{
    private readonly Expression _current, _voltage;

    internal ConverterSegment(SwitchState state, Expression start, Expression duration, LinearPair system, Expression current, Expression voltage,
        Rational numberStart, Rational numberDuration, Rational i0, Rational v0)
    {
        (State, Start, Duration, System, _current, _voltage) = (state, new(start), new(duration), system, current, voltage);
        (NumberStart, NumberDuration, I0, V0) = (numberStart, numberDuration, i0, v0);
    }

    /// <summary>The position of the switches.</summary>
    public SwitchState State { get; }

    /// <summary>When the part begins, in seconds.</summary>
    public SiResult<Duration> Start { get; }

    /// <summary>How long it lasts, in seconds.</summary>
    public SiResult<Duration> Duration { get; }

    internal LinearPair System { get; }

    internal Rational NumberStart { get; }

    internal Rational NumberDuration { get; }

    internal Rational I0 { get; }

    internal Rational V0 { get; }

    /// <summary>The inductor current in amperes as a function of the time since <see cref="Start"/>.</summary>
    public Expression Current(VariableExpression t) => Flow(t).Apply(_current, _voltage).First;

    /// <summary>The capacitor voltage in volts as a function of the time since <see cref="Start"/>.</summary>
    public Expression Voltage(VariableExpression t) => Flow(t).Apply(_current, _voltage).Second;

    private LinearPair.Flow Flow(VariableExpression t)
    {
        ArgumentNullException.ThrowIfNull(t);
        return System.At(t);
    }

    internal (Rational Current, Rational Voltage) At(Rational time, int digits) => System.At(time, digits).Apply(I0, V0);
}

/// <summary>
/// The periodic steady state of the piecewise linear circuit, capacitor ripple included. In continuous conduction the start
/// values and the segments are exact expressions; in discontinuous conduction the instant the current reaches zero solves a
/// transcendental equation, so values are rounded to the requested digits. Mean values, extrema and ripples are rounded numbers.
/// </summary>
public sealed class PeriodicSteadyState
{
    internal PeriodicSteadyState(ConductionMode mode, Rational period, ImmutableArray<ConverterSegment> segments, Expression initialCurrent,
        Expression initialVoltage, int digits)
    {
        (Mode, Period, Segments, Digits) = (mode, new(PowerNumbers.E(period)), segments, digits);
        (InitialCurrent, InitialVoltage) = (new(initialCurrent), new(initialVoltage));
        NumberPeriod = period;
    }

    /// <summary>Continuous or discontinuous, as the exact circuit behaves.</summary>
    public ConductionMode Mode { get; }

    /// <summary>The switching period in seconds.</summary>
    public SiResult<Duration> Period { get; }

    /// <summary>The parts of the period in order.</summary>
    public ImmutableArray<ConverterSegment> Segments { get; }

    /// <summary>The inductor current when the switch closes.</summary>
    public SiResult<ElectricCurrent> InitialCurrent { get; }

    /// <summary>The capacitor voltage when the switch closes.</summary>
    public SiResult<ElectricPotential> InitialVoltage { get; }

    private int Digits { get; }

    private Rational NumberPeriod { get; }

    /// <summary>The mean of the capacitor voltage.</summary>
    public SiResult<ElectricPotential> MeanVoltage { get; internal init; } = null!;

    /// <summary>The mean of the inductor current.</summary>
    public SiResult<ElectricCurrent> MeanCurrent { get; internal init; } = null!;

    /// <summary>The largest inductor current.</summary>
    public SiResult<ElectricCurrent> PeakCurrent { get; internal init; } = null!;

    /// <summary>The smallest inductor current.</summary>
    public SiResult<ElectricCurrent> MinimumCurrent { get; internal init; } = null!;

    /// <summary>Peak-to-peak inductor current.</summary>
    public SiResult<ElectricCurrent> CurrentRipple { get; internal init; } = null!;

    /// <summary>Peak-to-peak capacitor voltage.</summary>
    public SiResult<ElectricPotential> VoltageRipple { get; internal init; } = null!;

    /// <summary>The mean power drawn from the source, which equals the power in the load.</summary>
    public SiResult<Power> InputPower { get; internal init; } = null!;

    /// <summary>Inductor current and capacitor voltage at a time in seconds; the state repeats with the period.</summary>
    public (Rational Current, Rational Voltage) At(Si<Duration> time)
    {
        var t = PowerNumbers.Number(time, "time");
        var periods = t / NumberPeriod;
        var whole = System.Numerics.BigInteger.Divide(periods.Numerator, periods.Denominator);
        if (periods.IsNegative && whole * periods.Denominator != periods.Numerator)
        {
            whole -= 1;
        }

        t -= new Rational(whole) * NumberPeriod;
        var segment = Segments.LastOrDefault(s => s.NumberStart <= t) ?? Segments[0];
        var (i, v) = segment.At(t - segment.NumberStart, Digits + PowerNumbers.Guard);
        return (RationalMath.Round(i, Digits), RationalMath.Round(v, Digits));
    }

    /// <summary>The inductor current over two periods as a picture; the time in microseconds.</summary>
    public SvgPlot CurrentPlot() => Plot("Inductor current", "i in A", first: true);

    /// <summary>The capacitor voltage over two periods as a picture; the time in microseconds.</summary>
    public SvgPlot VoltagePlot() => Plot("Output voltage", "v in V", first: false);

    private SvgPlot Plot(string title, string label, bool first)
    {
        var points = new List<PlotPoint>();
        double period = NumberPeriod.ToDouble();
        for (int turn = 0; turn < 2; turn++)
        {
            foreach (var segment in Segments)
            {
                for (int k = 0; k <= 60; k++)
                {
                    var tau = segment.NumberDuration * k / 60;
                    var (i, v) = segment.At(tau, 16);
                    var time = (turn * period + segment.NumberStart.ToDouble() + tau.ToDouble()) * 1e6;
                    points.Add(new(time, (first ? i : v).ToDouble()));
                }
            }
        }

        double min = points.Min(p => p.Y), max = points.Max(p => p.Y);
        double margin = max > min ? (max - min) / 10 : 1;
        var bounds = new PlotRect(0, 2 * period * 1e6, min - margin, max + margin);
        var plot = new SvgPlot(390, 260) { Title = title, XLabel = "t in µs", YLabel = label, Id = first ? "current" : "voltage" };
        plot.AddLines([new Polyline([.. points])], bounds, new SeriesStyle { Width = 2 });
        return plot;
    }
}

public sealed partial class SwitchedConverter
{
    private (LinearPair On, LinearPair Off, LinearPair Idle) Systems()
    {
        Rational il = 1 / L, ic = 1 / C, decay = -1 / (R * C), drive = Input / L;
        var idle = new LinearPair(0, 0, 0, decay, 0, 0);
        return Topology switch
        {
            ConverterTopology.Buck => (new(0, -il, ic, decay, drive, 0), new(0, -il, ic, decay, 0, 0), idle),
            ConverterTopology.Boost => (new(0, 0, 0, decay, drive, 0), new(0, -il, ic, decay, drive, 0), idle),
            _ => (new(0, 0, 0, decay, drive, 0), new(0, -il, ic, decay, 0, 0), idle),
        };
    }

    /// <summary>The periodic steady state of the switched circuit.</summary>
    /// <param name="digits">Decimal places of the rounded values, 1 to 200.</param>
    /// <exception cref="InvalidOperationException">No steady state was found.</exception>
    public PeriodicSteadyState SteadyState(int digits = 12)
    {
        PowerNumbers.CheckDigits(digits);
        int work = digits + 30;
        var (on, off, idle) = Systems();
        Rational period = 1 / Rate, onTime = Duty * period, offTime = period - onTime;
        var first = on.At(onTime, work);
        var second = off.At(offTime, work);

        // x0 = Phi2 (Phi1 x0 + g1) + g2
        Rational m11 = second.P11 * first.P11 + second.P12 * first.P21, m12 = second.P11 * first.P12 + second.P12 * first.P22;
        Rational m21 = second.P21 * first.P11 + second.P22 * first.P21, m22 = second.P21 * first.P12 + second.P22 * first.P22;
        var (h1, h2) = second.Apply(first.G1, first.G2);
        var determinant = (1 - m11) * (1 - m22) - m12 * m21;
        if (determinant.IsZero)
        {
            throw new InvalidOperationException("The circuit has no isolated periodic state at this accuracy: ask for more digits.");
        }

        var i0 = RationalMath.Round(((1 - m22) * h1 + m12 * h2) / determinant, work);
        var v0 = RationalMath.Round((m21 * h1 + (1 - m11) * h2) / determinant, work);
        var (i1, v1) = first.Apply(i0, v0);
        var on1 = new ConverterSegment(SwitchState.On, PowerNumbers.E(0), PowerNumbers.E(onTime), on, null!, null!, 0, onTime, i0, v0);
        var off1 = new ConverterSegment(SwitchState.Off, PowerNumbers.E(onTime), PowerNumbers.E(offTime), off, null!, null!, onTime, offTime, i1, v1);

        var (lowest, _) = Extremes([on1, off1], work, current: true);
        if (RationalMath.Round(lowest, digits).IsNegative)
        {
            return Discontinuous(on, off, idle, period, onTime, v0, digits);
        }

        // the exact start values of the continuous case
        var a = on.At(PowerNumbers.E(onTime));
        var b = off.At(PowerNumbers.E(offTime));
        Expression e11 = b.P11 * a.P11 + b.P12 * a.P21, e12 = b.P11 * a.P12 + b.P12 * a.P22;
        Expression e21 = b.P21 * a.P11 + b.P22 * a.P21, e22 = b.P21 * a.P12 + b.P22 * a.P22;
        var (f1, f2) = b.Apply(a.G1, a.G2);
        var one = PowerNumbers.E(1);
        var det = (one - e11) * (one - e22) - e12 * e21;
        var current = ((one - e22) * f1 + e12 * f2) / det;
        var voltage = (e21 * f1 + (one - e11) * f2) / det;
        var (atOffCurrent, atOffVoltage) = a.Apply(current, voltage);
        var segments = ImmutableArray.Create(
            new ConverterSegment(SwitchState.On, PowerNumbers.E(0), PowerNumbers.E(onTime), on, current, voltage, 0, onTime, i0, v0),
            new ConverterSegment(SwitchState.Off, PowerNumbers.E(onTime), PowerNumbers.E(offTime), off, atOffCurrent, atOffVoltage, onTime, offTime, i1, v1));
        var mode = RationalMath.Round(lowest, digits).IsZero ? ConductionMode.Boundary : ConductionMode.Continuous;
        return Finish(mode, period, segments, current, voltage, digits);
    }

    private PeriodicSteadyState Discontinuous(LinearPair on, LinearPair off, LinearPair idle, Rational period, Rational onTime, Rational guess, int digits)
    {
        int work = digits + 30;
        var first = on.At(onTime, work);
        var offTime = period - onTime;

        // one period from (0, v): the instant the diode current ends, then the voltage at the end
        (Rational End, Rational Off, Rational I1, Rational V1, Rational V2) Period(Rational v)
        {
            var (i1, v1) = first.Apply(0, v);
            var lasts = ZeroCurrent(off, i1, v1, offTime, work);
            var (_, v2) = off.At(lasts, work).Apply(i1, v1);
            return (idle.At(offTime - lasts, work).Apply(0, v2).Second, lasts, i1, v1, v2);
        }

        // secant iteration on F(v) - v
        Rational x0 = guess.IsPositive ? guess : Input, x1 = x0 * new Rational(101, 100);
        Rational f0 = Period(x0).End - x0, f1 = Period(x1).End - x1;
        var tolerance = new Rational(1, System.Numerics.BigInteger.Pow(10, digits + 8));
        for (int k = 0; Rational.Abs(f1) > tolerance; k++)
        {
            if (k == 60 || f1 == f0)
            {
                throw new InvalidOperationException("No periodic state of discontinuous conduction was found.");
            }

            var next = RationalMath.Round(x1 - f1 * (x1 - x0) / (f1 - f0), work);
            if (!next.IsPositive)
            {
                next = x1 / 2;
            }

            (x0, f0) = (x1, f1);
            (x1, f1) = (next, Period(next).End - next);
        }

        var (_, lasting, current, voltage, atIdle) = Period(x1);
        var idleStart = onTime + lasting;
        var v0 = PowerNumbers.Rounded(x1, digits + 8);
        var duration = PowerNumbers.Rounded(lasting, digits + 8);
        var segments = ImmutableArray.Create(
            new ConverterSegment(SwitchState.On, PowerNumbers.E(0), PowerNumbers.E(onTime), on, PowerNumbers.E(0), v0, 0, onTime, 0, x1),
            new ConverterSegment(SwitchState.Off, PowerNumbers.E(onTime), duration, off,
                PowerNumbers.Rounded(current, digits + 8), PowerNumbers.Rounded(voltage, digits + 8), onTime, lasting, current, voltage),
            new ConverterSegment(SwitchState.Idle, PowerNumbers.Rounded(idleStart, digits + 8),
                PowerNumbers.Rounded(period - idleStart, digits + 8), idle, PowerNumbers.E(0), PowerNumbers.Rounded(atIdle, digits + 8),
                idleStart, period - idleStart, 0, atIdle));
        return Finish(ConductionMode.Discontinuous, period, segments, PowerNumbers.E(0), v0, digits);
    }

    // the first time the inductor current reaches zero while the diode conducts
    private static Rational ZeroCurrent(LinearPair off, Rational i, Rational v, Rational longest, int work)
    {
        const int Parts = 64;
        var previous = Rational.Zero;
        for (int k = 1; k <= Parts; k++)
        {
            var time = longest * k / Parts;
            if (off.At(time, work).Apply(i, v).First.IsNegative)
            {
                return PowerNumbers.Bisect(s => off.At(s, work).Apply(i, v).First, previous, time, work - 8);
            }

            previous = time;
        }

        return longest;
    }

    // smallest and largest value of the current or the voltage: the ends and the zeros of the derivative
    private static (Rational Lowest, Rational Highest) Extremes(ReadOnlySpan<ConverterSegment> segments, int work, bool current)
    {
        Rational lowest = default, highest = default;
        bool any = false;
        foreach (var segment in segments)
        {
            var s = segment.System;
            var turns = Rational.Zero;
            if (s.Discriminant.IsNegative && !s.Determinant.IsZero)
            {
                turns = RationalMath.Sqrt(-s.Discriminant, 12) * segment.NumberDuration;
            }

            var fine = 4 * turns;
            int parts = 16 + (fine > 2000 ? 2000 : (int)(fine.Numerator / fine.Denominator));
            Rational Slope(Rational time)
            {
                var (i, v) = segment.At(time, work);
                var (di, dv) = s.Derivative(i, v);
                return current ? di : dv;
            }

            void Take(Rational time)
            {
                var (i, v) = segment.At(time, work);
                var value = current ? i : v;
                if (!any || value < lowest)
                {
                    lowest = value;
                }

                if (!any || value > highest)
                {
                    highest = value;
                }

                any = true;
            }

            Take(0);
            var previousTime = Rational.Zero;
            var previous = Slope(0);
            for (int k = 1; k <= parts; k++)
            {
                var time = segment.NumberDuration * k / parts;
                var slope = Slope(time);
                if (!previous.IsZero && !slope.IsZero && previous.IsNegative != slope.IsNegative)
                {
                    Take(PowerNumbers.Bisect(Slope, previousTime, time, work - 12));
                }

                Take(time);
                (previousTime, previous) = (time, slope);
            }
        }

        return (lowest, highest);
    }

    private PeriodicSteadyState Finish(ConductionMode mode, Rational period, ImmutableArray<ConverterSegment> segments, Expression current,
        Expression voltage, int digits)
    {
        int work = digits + 30;
        Rational sumI = default, sumV = default, drawn = default;
        foreach (var segment in segments)
        {
            var s = segment.System;
            var time = segment.NumberDuration;
            var (i1, v1) = segment.At(time, work);
            Rational integralI, integralV;
            if (s.Determinant.IsZero)
            {
                integralI = segment.I0 * time + s.B1 * time * time / 2;
                integralV = (v1 - segment.V0 - s.B2 * time) / s.A22;
            }
            else
            {
                Rational r1 = i1 - segment.I0 - s.B1 * time, r2 = v1 - segment.V0 - s.B2 * time;
                integralI = (s.A22 * r1 - s.A12 * r2) / s.Determinant;
                integralV = (s.A11 * r2 - s.A21 * r1) / s.Determinant;
            }

            sumI += integralI;
            sumV += integralV;
            if (Topology == ConverterTopology.Boost || segment.State == SwitchState.On)
            {
                drawn += integralI;
            }
        }

        var (lowI, highI) = Extremes(segments.AsSpan(), work, current: true);
        var (lowV, highV) = Extremes(segments.AsSpan(), work, current: false);
        Expression R(Rational x) => PowerNumbers.Rounded(x, digits);
        var state = new PeriodicSteadyState(mode, period, segments, current, voltage, digits)
        {
            MeanCurrent = new(R(sumI / period)),
            MeanVoltage = new(R(sumV / period)),
            PeakCurrent = new(R(highI)),
            MinimumCurrent = new(R(lowI)),
            CurrentRipple = new(R(highI - lowI)),
            VoltageRipple = new(R(highV - lowV)),
            InputPower = new(R(Input * drawn / period)),
        };
        if (Steps.IsRecording)
        {
            var culture = CultureInfo.InvariantCulture;
            Steps.AddFormula($"{Topology}: the state repeats after one period",
                $"x(0) = \\Phi_{{off}}\\,(\\Phi_{{on}}\\,x(0) + g_{{on}}) + g_{{off}}\\Rightarrow\\text{{{mode}}}");
            Steps.AddFormula("Mean output voltage",
                string.Create(culture, $"\\bar v = {(sumV / period).ToDouble():G6}\\,\\mathrm V"), approximate: true);
        }

        return state;
    }
}
