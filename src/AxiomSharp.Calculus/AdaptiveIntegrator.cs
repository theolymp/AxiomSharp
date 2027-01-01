using System.Collections.Immutable;
using System.Globalization;
using System.Numerics;
using System.Runtime.InteropServices;

namespace AxiomSharp.Calculus;

/// <summary>
/// The right-hand side of $y' = f(t, y)$: writes $f(t, y)$ into <paramref name="rate"/>, which has the length of the state.
/// </summary>
public delegate void RateFunction<T>(T time, ReadOnlySpan<T> state, Span<T> rate);

/// <summary>A function $g(t, y)$ whose zeros are the events of an integration.</summary>
public delegate T EventFunction<T>(T time, ReadOnlySpan<T> state);

/// <summary>Which sign changes of an event function count, in the order in which the integration runs.</summary>
public enum CrossingDirection
{
    /// <summary>Both directions.</summary>
    Either,

    /// <summary>From negative to positive values.</summary>
    Rising,

    /// <summary>From positive to negative values.</summary>
    Falling,
}

/// <summary>How the solution meets the zero set of an event function.</summary>
public enum ContactKind
{
    /// <summary>The event function changes its sign.</summary>
    Crossing = 1,

    /// <summary>
    /// The event function reaches zero within the tolerance and turns back: tangency, or two crossings that the numerics
    /// cannot separate.
    /// </summary>
    Touch = 2,
}

/// <summary>An event to locate: the zeros of $g(t, y)$.</summary>
/// <param name="Function">The function $g$.</param>
/// <param name="Direction">The sign changes that count.</param>
/// <param name="StopAfter">The integration ends at this crossing number; 0 never ends it.</param>
public sealed record CrossingEvent<T>(EventFunction<T> Function, CrossingDirection Direction = CrossingDirection.Either, int StopAfter = 0);

/// <summary>One located event.</summary>
/// <param name="Event">The event that happened.</param>
/// <param name="Time">The time, located on the dense output; a numerical value.</param>
/// <param name="State">The state at that time.</param>
/// <param name="Kind">Crossing or touch.</param>
/// <param name="Direction">Rising or falling for a crossing; <see cref="CrossingDirection.Either"/> for a touch.</param>
public sealed partial record EventOccurrence<T>(CrossingEvent<T> Event, T Time, ImmutableArray<T> State, ContactKind Kind, CrossingDirection Direction);

/// <summary>Accuracy and limits of an adaptive integration.</summary>
public sealed record IntegrationOptions<T>
    where T : struct, IFloatingPointIeee754<T>
{
    /// <summary>The relative tolerance of one step; unset: $10^{-10}$, or 64 units in the last place of $T$ if that is larger.</summary>
    public T? RelativeTolerance { get; init; }

    /// <summary>The absolute tolerance of one step; unset: a hundredth of the relative one.</summary>
    public T? AbsoluteTolerance { get; init; }

    /// <summary>The longest step; unset: no limit.</summary>
    public T? MaximumStep { get; init; }

    /// <summary>The largest number of attempted steps.</summary>
    public int MaximumSteps { get; init; } = 1_000_000;
}

/// <summary>
/// A numerical solution of $y' = f(t, y)$: the accepted steps, the dense output of order 4 between them and the events.
/// The values are approximations; the tolerance limits the error of one step, not the accumulated error.
/// </summary>
public sealed class IntegrationRun<T>
    where T : struct, IFloatingPointIeee754<T>
{
    private readonly ImmutableArray<AdaptiveIntegrator.Segment<T>> _segments;

    internal IntegrationRun(ImmutableArray<T> times, ImmutableArray<ImmutableArray<T>> states,
        ImmutableArray<AdaptiveIntegrator.Segment<T>> segments, ImmutableArray<EventOccurrence<T>> events, bool stopped)
        => (Times, States, _segments, Events, StoppedByEvent) = (times, states, segments, events, stopped);

    /// <summary>The times of the accepted steps, from the start to the end.</summary>
    public ImmutableArray<T> Times { get; }

    /// <summary>The states at <see cref="Times"/>.</summary>
    public ImmutableArray<ImmutableArray<T>> States { get; }

    /// <summary>The crossings and touches in the order in which they happen.</summary>
    public ImmutableArray<EventOccurrence<T>> Events { get; }

    /// <summary>Whether an event ended the integration before the end time.</summary>
    public bool StoppedByEvent { get; }

    /// <summary>The state at a time between the first and the last of <see cref="Times"/>, by dense output.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The time is outside the run.</exception>
    public ImmutableArray<T> At(T time)
    {
        var (first, last) = (Times[0], Times[^1]);
        if (!(time >= T.Min(first, last) && time <= T.Max(first, last)))
        {
            throw new ArgumentOutOfRangeException(nameof(time), string.Create(CultureInfo.InvariantCulture,
                $"The time {time} is outside the run from {first} to {last}."));
        }

        if (_segments.IsEmpty)
        {
            return States[0];
        }

        bool forward = last > first;
        int low = 0, high = _segments.Length - 1;
        while (low < high)
        {
            int middle = (low + high) / 2;
            var end = Times[middle + 1];
            if (forward ? time > end : time < end)
            {
                low = middle + 1;
            }
            else
            {
                high = middle;
            }
        }

        var y = new T[States[0].Length];
        _segments[low].At(time, y);
        return [.. y];
    }
}

/// <summary>
/// The explicit Runge-Kutta pair of Dormand and Prince: order 5 with an error estimate of order 4, adaptive step size,
/// dense output of order 4 and location of events. It is not suited to stiff equations.
/// </summary>
public static class AdaptiveIntegrator
{
    // samples of the event functions within one step; extrema between them are searched in addition
    private const int Samples = 8;

    /// <summary>
    /// Integrates $y' = f(t, y)$ from <paramref name="start"/> to <paramref name="end"/> (also backwards) and locates the events:
    /// <c>AdaptiveIntegrator.Integrate&lt;double&gt;((t, y, dy) => dy[0] = y[0], 0, [1.0], 1)</c>.
    /// A start on the zero set of an event function is not an event.
    /// </summary>
    /// <remarks>
    /// Events are found from 8 samples of each step and a search around every smallest absolute value; several zeros
    /// that show no such extremum within an eighth of a step can be missed, then limit <see cref="IntegrationOptions{T}.MaximumStep"/>.
    /// </remarks>
    /// <exception cref="ArgumentException">Empty or not finite values, or a tolerance or limit that is not positive.</exception>
    /// <exception cref="InvalidOperationException">The solution cannot be continued (singularity, stiff equation, too many steps).</exception>
    public static IntegrationRun<T> Integrate<T>(RateFunction<T> rate, T start, ReadOnlySpan<T> initial, T end,
        IntegrationOptions<T>? options = null, params ReadOnlySpan<CrossingEvent<T>> events)
        where T : struct, IFloatingPointIeee754<T>
    {
        ArgumentNullException.ThrowIfNull(rate);
        var (relative, absolute, longest, most) = Limits(options);
        var value = Checked(start, initial, end);
        var trackers = new Tracker<T>[events.Length];
        for (int i = 0; i < events.Length; i++)
        {
            ArgumentNullException.ThrowIfNull(events[i], nameof(events));
            ArgumentNullException.ThrowIfNull(events[i].Function, nameof(events));
            ArgumentOutOfRangeException.ThrowIfNegative(events[i].StopAfter, nameof(events));
            trackers[i] = new Tracker<T>(events[i], relative, absolute);
            trackers[i].Start(start, value);
        }

        var times = ImmutableArray.CreateBuilder<T>();
        var states = ImmutableArray.CreateBuilder<ImmutableArray<T>>();
        var segments = ImmutableArray.CreateBuilder<Segment<T>>();
        var found = ImmutableArray.CreateBuilder<EventOccurrence<T>>();
        times.Add(start);
        states.Add([.. value]);
        bool stopped = false;
        var here = new List<(EventOccurrence<T> Event, bool Stops)>();
        Run(rate, start, value, end, relative, absolute, longest, most, step =>
        {
            here.Clear();
            foreach (var tracker in trackers)
            {
                tracker.Scan(step, here);
            }

            var segment = step;
            bool forward = step.H > T.Zero;
            foreach (var (occurrence, stops) in forward ? here.OrderBy(o => o.Event.Time) : here.OrderByDescending(o => o.Event.Time))
            {
                found.Add(occurrence);
                if (stops)
                {
                    stopped = true;
                    times.Add(occurrence.Time);
                    states.Add(occurrence.State);
                    segments.Add(segment);
                    return false;
                }
            }

            times.Add(step.To);
            states.Add(ImmutableCollectionsMarshal.AsImmutableArray(step.Y1));     // never written again
            segments.Add(segment);
            return true;
        });

        return new IntegrationRun<T>(times.ToImmutable(), states.ToImmutable(), segments.ToImmutable(), found.ToImmutable(), stopped);
    }

    internal static (T Relative, T Absolute, T Longest, int Steps) Limits<T>(IntegrationOptions<T>? options)
        where T : struct, IFloatingPointIeee754<T>
    {
        var epsilon = T.BitIncrement(T.One) - T.One;
        var relative = options?.RelativeTolerance ?? T.Max(T.CreateChecked(1e-10), T.CreateChecked(64) * epsilon);
        var absolute = options?.AbsoluteTolerance ?? relative / T.CreateChecked(100);
        var longest = options?.MaximumStep ?? T.PositiveInfinity;
        int steps = options?.MaximumSteps ?? 1_000_000;
        if (!(relative > T.Zero && T.IsFinite(relative)) || !(absolute > T.Zero && T.IsFinite(absolute)) || !(longest > T.Zero) || steps <= 0)
        {
            throw new ArgumentException("Tolerances, the longest step and the number of steps have to be positive.", nameof(options));
        }

        return (relative, absolute, longest, steps);
    }

    private static T[] Checked<T>(T start, ReadOnlySpan<T> initial, T end)
        where T : struct, IFloatingPointIeee754<T>
    {
        if (initial.IsEmpty)
        {
            throw new ArgumentException("The initial state is empty.", nameof(initial));
        }

        if (!T.IsFinite(start) || !T.IsFinite(end))
        {
            throw new ArgumentException("The times have to be finite numbers.", nameof(start));
        }

        foreach (var v in initial)
        {
            if (!T.IsFinite(v))
            {
                throw new ArgumentException("The initial state has to consist of finite numbers.", nameof(initial));
            }
        }

        return initial.ToArray();
    }

    // v' = rate(t, v) from (at, value) to the argument "to"; onStep sees every accepted step and ends the run with false
    internal static T[] Run<T>(RateFunction<T> rate, T at, T[] value, T to, T relative, T absolute, T longest, int most,
        Func<Segment<T>, bool>? onStep)
        where T : struct, IFloatingPointIeee754<T>
    {
        int n = value.Length;
        var given = value;
        var (b, c, e) = (Table<T>.B, Table<T>.C, Table<T>.E);
        var epsilon = T.BitIncrement(T.One) - T.One;
        var smallest = T.Max(T.CreateChecked(1e-13), T.CreateChecked(8) * epsilon);
        var h = (to - at) / T.CreateChecked(20);
        // the buffers of one step: the stages in between share one array, the end value and the stages k (7 rows of n,
        // one flat array) are handed to the step when it is kept, and replaced then
        var stage = new T[n];
        var next = new T[n];
        var k = new T[7 * n];
        for (int steps = 0; at != to; steps++)
        {
            if (steps > most || T.Abs(h) < smallest * (T.One + T.Abs(at)))
            {
                throw new InvalidOperationException(string.Create(CultureInfo.InvariantCulture,
                    $"The numerical solution cannot be continued beyond {double.CreateSaturating(at):G6} (singularity or stiff equation)."));
            }

            if (T.Abs(h) > longest)
            {
                h = T.CopySign(longest, h);
            }

            if ((to - at) * T.CreateChecked(T.Sign(h)) < T.Abs(h))
            {
                h = to - at;
            }

            var error = T.PositiveInfinity;
            try
            {
                for (int s = 0; s < 7; s++)
                {
                    var point = s == 6 ? next : stage;
                    for (int i = 0; i < n; i++)
                    {
                        var sum = T.Zero;
                        for (int j = 0; j < b[s].Length; j++)
                        {
                            sum += b[s][j] * k[j * n + i];
                        }

                        point[i] = value[i] + h * sum;
                    }

                    var row = k.AsSpan(s * n, n);
                    row.Clear();
                    rate(at + c[s] * h, point, row);
                }

                var largest = T.Zero;
                for (int i = 0; i < n; i++)
                {
                    var sum = T.Zero;
                    for (int j = 0; j < 7; j++)
                    {
                        sum += e[j] * k[j * n + i];
                    }

                    var component = T.Abs(h * sum) / (absolute + relative * T.Max(T.Abs(value[i]), T.Abs(next[i])));
                    // Max propagates NaN: a value outside the domain makes the step smaller
                    largest = T.Max(largest, T.IsFinite(next[i]) ? component : T.PositiveInfinity);
                }

                error = largest;
            }
            catch (Exception ex) when (ex is ArithmeticException or ArgumentException) { }          // outside the domain: a smaller step

            var used = h;
            var measure = double.CreateSaturating(error);
            h *= T.CreateChecked(double.IsFinite(measure) ? Math.Clamp(0.9 * Math.Pow(measure + 1e-16, -0.2), 0.2, 5) : 0.2);
            if (error <= T.One)
            {
                bool last = used == to - at;
                var arrived = last ? to : at + used;
                if (onStep is null)
                {
                    // nobody keeps the step: the old value becomes the next buffer, unless it is the caller's array
                    var free = ReferenceEquals(value, given) ? new T[n] : value;
                    (at, value, next) = (arrived, next, free);
                    continue;
                }

                if (!onStep(new Segment<T>(at, used, arrived, value, next, k)))
                {
                    return next;
                }

                (at, value, next, k) = (arrived, next, new T[n], new T[7 * n]);
            }
        }

        return value;
    }

    // the coefficients, each the correctly rounded quotient of two integers
    private static class Table<T>
        where T : struct, IFloatingPointIeee754<T>
    {
        public static readonly T[][] B =
        [
            [], [Q(1, 5)], [Q(3, 40), Q(9, 40)], [Q(44, 45), Q(-56, 15), Q(32, 9)],
            [Q(19372, 6561), Q(-25360, 2187), Q(64448, 6561), Q(-212, 729)],
            [Q(9017, 3168), Q(-355, 33), Q(46732, 5247), Q(49, 176), Q(-5103, 18656)],
            [Q(35, 384), Q(0, 1), Q(500, 1113), Q(125, 192), Q(-2187, 6784), Q(11, 84)],
        ];

        public static readonly T[] C = [Q(0, 1), Q(1, 5), Q(3, 10), Q(4, 5), Q(8, 9), Q(1, 1), Q(1, 1)];

        public static readonly T[] E =
            [Q(71, 57600), Q(0, 1), Q(-71, 16695), Q(71, 1920), Q(-17253, 339200), Q(22, 525), Q(-1, 40)];

        // dense output of order 4
        public static readonly T[] D =
        [
            Q(-12715105075, 11282082432), Q(0, 1), Q(87487479700, 32700410799), Q(-10690763975, 1880347072),
            Q(701980252875, 199316789632), Q(-1453857185, 822651844), Q(69997945, 29380423),
        ];

        private static T Q(long p, long q) => T.CreateChecked((double)p / q);
    }

    // one accepted step with its stages: the interpolation polynomial is built on first use
    internal sealed class Segment<T>(T from, T h, T to, T[] y0, T[] y1, T[] stages)
        where T : struct, IFloatingPointIeee754<T>
    {
        private T[]? _k = stages;

        public T From => from;

        public T H => h;

        public T To => to;

        public T[] Y0 => y0;

        public T[] Y1 => y1;

        // the four rows of the dense output, computed on first use
        private T[][] Dense => field ??= Coefficients();

        public void At(T time, Span<T> y)
        {
            var theta = (time - from) / h;
            if (theta == T.Zero || time == to)
            {
                (time == to ? y1 : y0).CopyTo(y);
                return;
            }

            var r = Dense;
            var rest = T.One - theta;
            for (int i = 0; i < y.Length; i++)
            {
                y[i] = y0[i] + theta * (r[0][i] + rest * (r[1][i] + theta * (r[2][i] + rest * r[3][i])));
            }
        }

        private T[][] Coefficients()
        {
            var k = _k!;
            var d = Table<T>.D;
            T[][] r = [new T[y0.Length], new T[y0.Length], new T[y0.Length], new T[y0.Length]];
            for (int i = 0; i < y0.Length; i++)
            {
                var difference = y1[i] - y0[i];
                var bend = h * k[i] - difference;
                var sum = T.Zero;
                for (int j = 0; j < 7; j++)
                {
                    sum += d[j] * k[j * y0.Length + i];
                }

                (r[0][i], r[1][i], r[2][i], r[3][i]) = (difference, bend, difference - h * k[6 * y0.Length + i] - bend, h * sum);
            }

            _k = null;
            return r;
        }
    }

    // the signs of one event function along the run
    private sealed class Tracker<T>(CrossingEvent<T> watched, T relative, T absolute)
        where T : struct, IFloatingPointIeee754<T>
    {
        private int _sign;          // the last sign that was not zero
        private int _count;
        private T _largest;
        private bool _onZero;       // a zero since that sign
        private T _zeroTime;
        private T[] _zero = [];
        private T[] _y = [];

        private T Tolerance => T.CreateChecked(10) * (absolute + relative * _largest);

        public void Start(T time, T[] state)
        {
            _y = new T[state.Length];
            var g = Value(time, state);
            _sign = T.Abs(g) <= Tolerance ? 0 : T.Sign(g);
        }

        private T Value(T time, ReadOnlySpan<T> state)
        {
            var g = watched.Function(time, state);
            if (!T.IsFinite(g))
            {
                throw new InvalidOperationException(string.Create(CultureInfo.InvariantCulture,
                    $"The event function is not a finite number at {double.CreateSaturating(time):G6}."));
            }

            _largest = T.Max(_largest, T.Abs(g));
            return g;
        }

        private T Value(Segment<T> step, T time)
        {
            step.At(time, _y);
            return Value(time, _y);
        }

        public void Scan(Segment<T> step, List<(EventOccurrence<T>, bool)> found)
        {
            var points = new List<(T Time, T G)>(Samples + 3);
            for (int j = 0; j <= Samples; j++)
            {
                var time = j == Samples ? step.To : step.From + step.H * T.CreateChecked(j) / T.CreateChecked(Samples);
                points.Add((time, Value(step, time)));
            }

            var extrema = new List<(T Time, T G)>();
            for (int j = 0; j <= Samples; j++)
            {
                var (a, b) = (points[Math.Max(j - 1, 0)], points[Math.Min(j + 1, Samples)]);
                int sign = T.Sign(points[j].G);
                var size = T.Abs(points[j].G);
                if (sign != 0 && T.Sign(a.G) == sign && T.Sign(b.G) == sign && size <= T.Abs(a.G) && size <= T.Abs(b.G)
                    && (a.G != points[j].G || b.G != points[j].G) && Extremum(step, a.Time, b.Time, sign) is { } extremum)
                {
                    extrema.Add(extremum);
                }
            }

            foreach (var x in extrema)
            {
                int at = 1;
                while (at < points.Count - 1 && (step.H > T.Zero ? points[at].Time < x.Time : points[at].Time > x.Time))
                {
                    at++;
                }

                if (points[at].Time != x.Time && points[at - 1].Time != x.Time)
                {
                    points.Insert(at, x);
                }
            }

            for (int j = 1; j < points.Count; j++)
            {
                var (time, g) = points[j];
                int sign = T.Sign(g);
                if (sign == 0)
                {
                    if (!_onZero)
                    {
                        step.At(time, _y);
                        (_onZero, _zeroTime, _zero) = (true, time, [.. _y]);
                    }

                    continue;
                }

                if (_sign != 0 && sign != _sign)
                {
                    var (when, state) = _onZero ? (_zeroTime, _zero) : Root(step, points[j - 1].Time, time, _sign);
                    var direction = sign > 0 ? CrossingDirection.Rising : CrossingDirection.Falling;
                    if (watched.Direction == CrossingDirection.Either || watched.Direction == direction)
                    {
                        _count++;
                        found.Add((new EventOccurrence<T>(watched, when, [.. state], ContactKind.Crossing, direction), _count == watched.StopAfter));
                    }
                }
                else if (_sign != 0 && _onZero)
                {
                    found.Add((new EventOccurrence<T>(watched, _zeroTime, [.. _zero], ContactKind.Touch, CrossingDirection.Either), false));
                }

                (_sign, _onZero) = (sign, false);
            }
        }

        // golden section for the smallest sign * g strictly inside (a, b): a value beyond zero, a zero for a touch, or nothing
        private (T Time, T G)? Extremum(Segment<T> step, T a, T b, int sign)
        {
            var s = T.CreateChecked(sign);
            var ratio = T.CreateChecked(0.6180339887498949);
            var (low, high) = (a, b);
            var (p, q) = (high - ratio * (high - low), low + ratio * (high - low));
            var (gp, gq) = (s * Value(step, p), s * Value(step, q));
            for (int i = 0; i < 60; i++)
            {
                if (gp < gq)
                {
                    (high, q, gq) = (q, p, gp);
                    p = high - ratio * (high - low);
                    gp = s * Value(step, p);
                }
                else
                {
                    (low, p, gp) = (p, q, gq);
                    q = low + ratio * (high - low);
                    gq = s * Value(step, q);
                }
            }

            var (time, least) = gp < gq ? (p, gp) : (q, gq);
            var margin = T.Abs(b - a) * T.CreateChecked(1e-3);
            bool inside = T.Abs(time - a) > margin && T.Abs(time - b) > margin;
            if (inside && T.Abs(least) <= Tolerance)
            {
                return (time, T.Zero);
            }

            return least < T.Zero ? (time, s * least) : null;
        }

        private (T Time, T[] State) Root(Segment<T> step, T a, T b, int sign)
        {
            for (int i = 0; i < 200; i++)
            {
                var middle = a + (b - a) / T.CreateChecked(2);
                if (middle == a || middle == b)
                {
                    break;
                }

                if (T.Sign(Value(step, middle)) == sign)
                {
                    a = middle;
                }
                else
                {
                    b = middle;
                }
            }

            step.At(b, _y);
            return (b, [.. _y]);
        }
    }
}
