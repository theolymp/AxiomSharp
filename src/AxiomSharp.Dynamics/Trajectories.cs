using System.Globalization;

namespace AxiomSharp.Dynamics;

/// <summary>
/// A numerical trajectory of a flow. The values are approximations from the Dormand-Prince method: the tolerance bounds
/// the error of one step, not the accumulated error, and chaotic solutions lose all accuracy after a finite time.
/// </summary>
/// <typeparam name="T">The floating point type, such as <see cref="double"/>.</typeparam>
public sealed class Trajectory<T>
    where T : struct, IFloatingPointIeee754<T>
{
    private readonly ImmutableArray<VariableExpression> _states;

    internal Trajectory(ImmutableArray<VariableExpression> states, IntegrationRun<T> run) => (_states, Run) = (states, run);

    /// <summary>The integration behind the trajectory; the states are in the order of the equations.</summary>
    public IntegrationRun<T> Run { get; }

    /// <summary>The times of the accepted steps.</summary>
    public ImmutableArray<T> Times => Run.Times;

    /// <summary>The values of one state at <see cref="Times"/>.</summary>
    public ImmutableArray<T> this[VariableExpression state]
    {
        get
        {
            int i = Index(state);
            return [.. Run.States.Select(s => s[i])];
        }
    }

    /// <summary>The value of one state at any time of the run.</summary>
    public T At(T time, VariableExpression state) => Run.At(time)[Index(state)];

    /// <summary>
    /// Points of the phase portrait at <paramref name="count"/> equally spaced times, from the dense output: <c>run.Phase(x, y, 500)</c>.
    /// </summary>
    public ImmutableArray<(T X, T Y)> Phase(VariableExpression x, VariableExpression y, int count)
    {
        var (i, j) = (Index(x), Index(y));
        ArgumentOutOfRangeException.ThrowIfLessThan(count, 2);
        var (first, last) = (Times[0], Times[^1]);
        var points = ImmutableArray.CreateBuilder<(T, T)>(count);
        for (int k = 0; k < count; k++)
        {
            var time = k == count - 1 ? last : first + (last - first) * T.CreateChecked(k) / T.CreateChecked(count - 1);
            var s = Run.At(time);
            points.Add((s[i], s[j]));
        }

        return points.MoveToImmutable();
    }

    private int Index(VariableExpression state)
    {
        ArgumentNullException.ThrowIfNull(state);
        int i = Starts.IndexOf(_states, state);
        return i >= 0 ? i : throw new KeyNotFoundException($"{state} is not a state of the system.");
    }
}

/// <summary>How the computation of a Poincaré section ended.</summary>
public enum SectionStatus
{
    /// <summary>All requested points were found.</summary>
    Complete = 1,

    /// <summary>The time ran out first; this says nothing about later returns.</summary>
    TimeElapsed = 2,
}

/// <summary>The points where a numerical trajectory crosses a section in one direction.</summary>
public sealed class PoincareSection<T>
    where T : struct, IFloatingPointIeee754<T>
{
    private readonly ImmutableArray<VariableExpression> _states;
    private readonly ImmutableArray<ImmutableArray<T>> _points;

    internal PoincareSection(ImmutableArray<VariableExpression> states, IntegrationRun<T> run, int count)
    {
        _states = states;
        var crossings = run.Events.Where(e => e.Kind == ContactKind.Crossing).ToList();
        _points = [.. crossings.Select(e => e.State)];
        Times = [.. crossings.Select(e => e.Time)];
        Tangencies = [.. run.Events.Where(e => e.Kind == ContactKind.Touch).Select(e => e.Time)];
        Status = crossings.Count >= count ? SectionStatus.Complete : SectionStatus.TimeElapsed;
    }

    /// <summary>Whether all requested points were found.</summary>
    public SectionStatus Status { get; }

    /// <summary>The number of points.</summary>
    public int Count => _points.Length;

    /// <summary>The times of the crossings.</summary>
    public ImmutableArray<T> Times { get; }

    /// <summary>The times between successive crossings; on a periodic orbit that crosses once they are the period.</summary>
    public ImmutableArray<T> ReturnTimes => [.. Times.Skip(1).Select((t, k) => t - Times[k])];

    /// <summary>The times at which the trajectory touched the section without crossing it; these are no points of the section.</summary>
    public ImmutableArray<T> Tangencies { get; }

    /// <summary>The values of one state at the crossings.</summary>
    public ImmutableArray<T> this[VariableExpression state]
    {
        get
        {
            ArgumentNullException.ThrowIfNull(state);
            int i = Starts.IndexOf(_states, state);
            return i >= 0 ? [.. _points.Select(p => p[i])] : throw new KeyNotFoundException($"{state} is not a state of the system.");
        }
    }

    public override string ToString() => string.Create(CultureInfo.InvariantCulture, $"{Count} numerical section points ({Status})");
}

/// <summary>A flow compiled for numerical work in a floating point type, with the parameters inserted.</summary>
/// <typeparam name="T">The number type, such as <see cref="double"/>.</typeparam>
public sealed class CompiledFlow<T>
    where T : struct, IFloatingPointIeee754<T>
{
    private readonly Core.Compilation.CompiledFunction<T>[] _rates;
    private readonly T[] _parameters;

    internal CompiledFlow(DynamicalSystem system, Core.Compilation.CompiledFunction<T>[] rates, T[] parameters,
        IntegrationOptions<T>? options)
        => (System, _rates, _parameters, Options) = (system, rates, parameters, options);

    internal DynamicalSystem System { get; }

    /// <summary>Tolerances and limits of the integration; unset: those of <see cref="IntegrationOptions{T}"/>.</summary>
    public IntegrationOptions<T>? Options { get; }

    /// <summary>The same flow integrated with other tolerances or limits.</summary>
    public CompiledFlow<T> With(IntegrationOptions<T> options)
    {
        ArgumentNullException.ThrowIfNull(options);
        return new(System, _rates, _parameters, options);
    }

    /// <summary>
    /// The numerical trajectory from time 0 to <paramref name="duration"/> (negative: backwards):
    /// <c>flow.Trajectory(20, (x, 1), (y, 0))</c>.
    /// </summary>
    /// <exception cref="ArgumentException">Not exactly one finite value per state.</exception>
    /// <exception cref="InvalidOperationException">The solution cannot be continued up to the end.</exception>
    public Trajectory<T> Trajectory(T duration, params ReadOnlySpan<(VariableExpression State, T Value)> start)
    {
        var initial = Initial(start);
        return new(System.States, AdaptiveIntegrator.Integrate(Rate(), T.Zero, initial, duration, Options));
    }

    /// <summary>
    /// The first <paramref name="count"/> crossings of the zero set of <paramref name="section"/> in one direction within the
    /// time <paramref name="duration"/>, located on the dense output:
    /// <c>flow.Poincare(y, CrossingDirection.Falling, 20, 200, (x, 2), (y, 0))</c>. A start on the section is no point of it.
    /// </summary>
    /// <exception cref="ArgumentException">The section contains another variable than states and parameters, or a wrong start.</exception>
    public PoincareSection<T> Poincare(Expression section, CrossingDirection direction, int count, T duration,
        params ReadOnlySpan<(VariableExpression State, T Value)> start)
    {
        ArgumentNullException.ThrowIfNull(section);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(count);
        var states = System.States;
        var parameters = System.Parameters;
        foreach (var symbol in section.GetSymbols())
        {
            if (states.All(s => s.Symbol != symbol) && parameters.All(p => p.Symbol != symbol))
            {
                throw new ArgumentException($"The section contains {new VariableExpression(symbol)}, which the system does not.", nameof(section));
            }
        }

        var g = section.Compile<T>([.. states, .. parameters]);
        var arguments = new T[states.Length + parameters.Length];
        _parameters.CopyTo(arguments, states.Length);
        var crossing = new CrossingEvent<T>((t, y) =>
        {
            y.CopyTo(arguments);
            return g.Invoke(arguments);
        }, direction, count);
        var initial = Initial(start);
        return new(states, AdaptiveIntegrator.Integrate(Rate(), T.Zero, initial, duration, Options, crossing), count);
    }

    internal T[] Initial(ReadOnlySpan<(VariableExpression State, T Value)> start)
    {
        var initial = new T[System.Dimension];
        Starts.Read(System.States, start, initial, "system");
        return initial;
    }

    // a new function every time: it holds its own argument buffer
    internal RateFunction<T> Rate()
    {
        var arguments = new T[_rates.Length + _parameters.Length];
        _parameters.CopyTo(arguments, _rates.Length);
        return (t, y, rate) =>
        {
            y[.._rates.Length].CopyTo(arguments);
            for (int i = 0; i < _rates.Length; i++)
            {
                rate[i] = _rates[i].Invoke(arguments);
            }
        };
    }

    // the state together with a tangent vector: v' = J(y) v
    internal RateFunction<T> Variational()
    {
        int n = _rates.Length;
        var jacobian = System.Jacobian;
        Expression[] symbols = [.. System.States, .. System.Parameters];
        var entries = new Core.Compilation.CompiledFunction<T>[n, n];
        for (int r = 0; r < n; r++)
        {
            for (int c = 0; c < n; c++)
            {
                entries[r, c] = jacobian[r, c].Compile<T>(symbols);
            }
        }

        var rate = Rate();
        var arguments = new T[n + _parameters.Length];
        _parameters.CopyTo(arguments, n);
        return (t, y, dy) =>
        {
            rate(t, y, dy);
            y[..n].CopyTo(arguments);
            for (int r = 0; r < n; r++)
            {
                var sum = T.Zero;
                for (int c = 0; c < n; c++)
                {
                    sum += entries[r, c].Invoke(arguments) * y[n + c];
                }

                dy[n + r] = sum;
            }
        };
    }
}

public sealed partial class DynamicalSystem
{
    /// <summary>
    /// The system compiled for numerical work, with a value for every parameter:
    /// <c>system.Compile&lt;double&gt;((mu, 1))</c>.
    /// </summary>
    /// <exception cref="ArgumentException">Not exactly one value per parameter.</exception>
    public CompiledFlow<T> Compile<T>(params ReadOnlySpan<(VariableExpression Parameter, T Value)> parameters)
        where T : struct, IFloatingPointIeee754<T>
    {
        var values = new T[Parameters.Length];
        var given = new bool[Parameters.Length];
        foreach (var (parameter, value) in parameters)
        {
            ArgumentNullException.ThrowIfNull(parameter, nameof(parameters));
            int i = Starts.IndexOf(Parameters, parameter);
            if (i < 0 || given[i] || !T.IsFinite(value))
            {
                throw new ArgumentException($"{parameter} is not a parameter of the system, is given twice or is not finite.", nameof(parameters));
            }

            (values[i], given[i]) = (value, true);
        }

        if (given.Contains(false))
        {
            throw new ArgumentException($"A value for each of the {Parameters.Length} parameters is needed.", nameof(parameters));
        }

        Expression[] symbols = [.. States, .. Parameters];
        return new CompiledFlow<T>(this, [.. _rates.Select(f => f.Compile<T>(symbols))], values, null);
    }
}
