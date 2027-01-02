using AxiomSharp.Visualization;

namespace AxiomSharp.Circuits;

/// <summary>
/// One part of a start, in which the rotor stands or turns in one direction (without any friction the single moving part may
/// cross zero speed). <see cref="Current"/> and <see cref="Speed"/> take the time $t$ counted from <see cref="Start"/>.
/// </summary>
public sealed class DcPhase
{
    private readonly Expression _current;

    internal DcPhase(RotorState state, Expression start, Rational numberStart, Expression initial, Rational numberInitial,
        LinearPair? system, Rational decay, Rational limit)
    {
        (State, Start, _current) = (state, new(start), initial);
        (NumberStart, NumberInitial, System, Decay, Limit) = (numberStart, numberInitial, system, decay, limit);
    }

    /// <summary>Whether the rotor stands, turns forward or turns backwards.</summary>
    public RotorState State { get; }

    /// <summary>When the part begins, in seconds after switching on.</summary>
    public SiResult<Duration> Start { get; }

    internal Rational NumberStart { get; }

    private Rational NumberInitial { get; }

    // null while the rotor stands: i = Limit + (i0 - Limit) exp(Decay t)
    private LinearPair? System { get; }

    private Rational Decay { get; }

    private Rational Limit { get; }

    /// <summary>The armature current in amperes.</summary>
    public Expression Current(VariableExpression t)
    {
        ArgumentNullException.ThrowIfNull(t);
        return System is null
            ? PowerNumbers.E(Limit) + (_current - PowerNumbers.E(Limit)) * Expression.Exp(PowerNumbers.E(Decay) * t)
            : System.At(t).Apply(_current, PowerNumbers.E(Rational.Zero)).First;
    }

    /// <summary>The angular speed in rad/s.</summary>
    public Expression Speed(VariableExpression t)
    {
        ArgumentNullException.ThrowIfNull(t);
        return System is null ? PowerNumbers.E(Rational.Zero) : System.At(t).Apply(_current, PowerNumbers.E(Rational.Zero)).Second;
    }

    internal (Rational Current, Rational Speed) At(Rational time, int digits) => System is null
        ? (Limit + (NumberInitial - Limit) * RationalMath.Exp(RationalMath.Round(Decay * time, digits), digits), Rational.Zero)
        : System.At(time, digits).Apply(NumberInitial, 0);
}

/// <summary>
/// The start of a direct current motor from standstill, as a sequence of parts. The breakaway from rest is exact; the instants
/// of a change of direction under a driving load solve transcendental equations and are rounded.
/// </summary>
public sealed class DcStart
{
    // the digits of the computed instants
    private const int Work = 40;

    private DcStart(ImmutableArray<DcPhase> phases, DampingKind damping, Rational finalCurrent, Rational finalSpeed)
    {
        (Phases, Damping) = (phases, damping);
        (FinalCurrent, FinalSpeed) = (new(PowerNumbers.E(finalCurrent)), new(PowerNumbers.E(finalSpeed)));
        Status = finalSpeed.IsZero ? StartStatus.StaysAtRest : finalSpeed.IsPositive ? StartStatus.Runs : StartStatus.RunsBackward;
    }

    /// <summary>Whether the motor runs, stays at rest or is driven backwards in the end.</summary>
    public StartStatus Status { get; }

    /// <summary>The parts in order; the last one lasts forever.</summary>
    public ImmutableArray<DcPhase> Phases { get; }

    /// <summary>Whether the transient of the turning machine oscillates.</summary>
    public DampingKind Damping { get; }

    /// <summary>The current the start tends to.</summary>
    public SiResult<ElectricCurrent> FinalCurrent { get; }

    /// <summary>The speed the start tends to.</summary>
    public SiResult<AngularFrequency> FinalSpeed { get; }

    /// <summary>When the rotor first moves: $-\\frac LR \\ln(1 - R I_b / U)$ with the breakaway current $I_b$; null if it never does.</summary>
    public SiResult<Duration>? BreakawayTime
    {
        get
        {
            var moving = Phases.FirstOrDefault(p => p.State != RotorState.AtRest);
            return moving is null ? null : moving.Start;
        }
    }

    // holding: friction and resisting load, against any motion; active: the torque that keeps its direction
    internal static DcStart Solve(Rational r, Rational k, Rational l, Rational j, Rational u, Rational holding, Rational active)
    {
        var turning = Pair(r, k, l, j, u, 0);
        var damping = turning.Discriminant.IsNegative ? DampingKind.Underdamped
            : turning.Discriminant.IsZero ? DampingKind.Critical : DampingKind.Overdamped;
        Rational limit = u / r, decay = -r / l;
        var phases = ImmutableArray.CreateBuilder<DcPhase>();
        Rational start = 0, current = 0;
        Expression startExact = PowerNumbers.E(Rational.Zero), currentExact = PowerNumbers.E(Rational.Zero);
        while (phases.Count < 64)
        {
            var drive = k * current - active;
            var direction = drive > holding || (drive == holding && limit > current) ? 1
                : drive < -holding || (drive == -holding && limit < current) ? -1
                : 0;
            if (direction == 0)
            {
                var last = k * limit - active;
                phases.Add(new(RotorState.AtRest, startExact, start, currentExact, current, null, decay, limit));
                if (Rational.Abs(last) <= holding)
                {
                    return new(phases.ToImmutable(), damping, limit, 0);
                }

                // the current reaches the value at which the torques exceed what holds
                var threshold = (last.IsPositive ? active + holding : active - holding) / k;
                var ratio = (limit - threshold) / (limit - current);
                var lasts = RationalMath.Round(-(l / r) * RationalMath.Ln(ratio, Work + 6), Work);
                var first = phases.Count == 1;
                start += lasts;
                startExact = first
                    ? (PowerNumbers.E(-(l / r)) * Expression.Ln(PowerNumbers.E(ratio))).Simplify()
                    : PowerNumbers.Rounded(start, Work - 12);
                (current, currentExact) = (threshold, PowerNumbers.E(threshold));
                continue;
            }

            // without friction nothing changes at zero speed: one linear solution for all time
            var system = Pair(r, k, l, j, u, (active + direction * holding) / j);
            var (finalCurrent, finalSpeed) = system.Equilibrium;
            var state = (holding.IsZero ? !finalSpeed.IsNegative : direction > 0) ? RotorState.Forward : RotorState.Backward;
            var stop = holding.IsZero ? null : FirstStop(system, current, direction);
            phases.Add(new(state, startExact, start, currentExact, current, system, decay, limit));
            if (stop is not { } time)
            {
                return new(phases.ToImmutable(), damping, finalCurrent, finalSpeed);
            }

            current = RationalMath.Round(system.At(time, Work).Apply(current, 0).First, Work - 8);
            currentExact = PowerNumbers.Rounded(current, Work - 12);
            start += time;
            startExact = PowerNumbers.Rounded(start, Work - 12);
        }

        throw new InvalidOperationException("The rotor changes its direction too often: the start is not computed.");
    }

    // x = (i, w) with L i' = u - R i - k w and J w' = k i - torque
    private static LinearPair Pair(Rational r, Rational k, Rational l, Rational j, Rational u, Rational torqueOverJ) =>
        new(-r / l, -k / l, k / j, 0, u / l, -torqueOverJ);

    // the first time after the beginning of a part at which the speed returns to zero, null if never
    private static Rational? FirstStop(LinearPair system, Rational current, int direction)
    {
        var final = direction * system.Equilibrium.Second;
        bool oscillates = system.Discriminant.IsNegative;

        // real exponents: at most one further zero, and it exists exactly if the speed has to change its sign
        if (!oscillates && !final.IsNegative)
        {
            return null;
        }

        Rational Speed(Rational t) => direction * system.At(t, Work).Apply(current, 0).Second;
        Rational Slope(Rational t)
        {
            var (i, w) = system.At(t, Work).Apply(current, 0);
            return direction * system.Derivative(i, w).Second;
        }

        var step = RationalMath.Round(oscillates
            ? RationalMath.Pi(20) / RationalMath.Sqrt(-system.Discriminant, 20) / 8
            : 1 / (4 * (Rational.Abs(system.Half) + RationalMath.Sqrt(system.Discriminant, 20))), 20);
        Rational previous = step / 4096, time = step;

        // two periods of an oscillation contain its deepest swing; real exponents are searched by doubling
        int steps = oscillates ? 32 : 40;
        for (int n = 1; n <= steps; n++)
        {
            if (!Speed(time).IsPositive)
            {
                return PowerNumbers.Bisect(Speed, previous, time, 24);
            }

            if (oscillates && Slope(previous).IsNegative && Slope(time).IsPositive)
            {
                var lowest = PowerNumbers.Bisect(Slope, previous, time, 16);
                if (!Speed(lowest).IsPositive)
                {
                    return PowerNumbers.Bisect(Speed, previous, lowest, 24);
                }
            }

            previous = time;
            time = oscillates ? step * (n + 1) : time * 2;
        }

        return null;
    }

    /// <summary>Current and speed at a time, rounded.</summary>
    /// <param name="time">The time since switching on, not negative.</param>
    /// <param name="digits">Decimal places, 1 to 200.</param>
    public (Rational Current, Rational Speed) At(Si<Duration> time, int digits = 12)
    {
        var t = PowerNumbers.NotNegative(time, "time");
        PowerNumbers.CheckDigits(digits);
        var (i, w) = Value(t, digits + PowerNumbers.Guard);
        return (RationalMath.Round(i, digits), RationalMath.Round(w, digits));
    }

    private (Rational Current, Rational Speed) Value(Rational time, int digits)
    {
        var phase = Phases.Last(p => p.NumberStart <= time);
        return phase.At(time - phase.NumberStart, digits);
    }

    /// <summary>Current and speed over time until <paramref name="until"/> as two pictures.</summary>
    public (SvgPlot Current, SvgPlot Speed) Plots(Si<Duration> until)
    {
        var end = PowerNumbers.Positive(until, "end time");
        var times = Enumerable.Range(0, 201).Select(n => end * n / 200)
            .Concat(Phases.Select(p => p.NumberStart).Where(t => t < end))
            .Distinct()
            .Order();
        var current = new List<PlotPoint>();
        var speed = new List<PlotPoint>();
        foreach (var time in times)
        {
            var (i, w) = Value(time, 16);
            current.Add(new(time.ToDouble(), i.ToDouble()));
            speed.Add(new(time.ToDouble(), w.ToDouble()));
        }

        return (Picture(current, "Armature current", "i in A", "dc-current"), Picture(speed, "Speed", "ω in rad/s", "dc-run"));
    }

    private static SvgPlot Picture(List<PlotPoint> points, string title, string label, string id)
    {
        double min = Math.Min(0, points.Min(p => p.Y)), max = Math.Max(0, points.Max(p => p.Y));
        double margin = max > min ? (max - min) / 10 : 1;
        var plot = new SvgPlot(390, 260) { Title = title, XLabel = "t in s", YLabel = label, Id = id };
        plot.AddLines([new Polyline([.. points])], new PlotRect(0, points[^1].X, min < 0 ? min - margin : 0, max + margin),
            new SeriesStyle { Width = 2 });
        return plot;
    }
}
