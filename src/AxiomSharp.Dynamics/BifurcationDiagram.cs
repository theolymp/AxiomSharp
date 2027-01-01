namespace AxiomSharp.Dynamics;

/// <summary>Whether the orbit of one parameter value stayed finite.</summary>
public enum DiagramColumnStatus
{
    /// <summary>All values of the orbit are finite numbers.</summary>
    Finite = 1,

    /// <summary>The orbit left the finite numbers; the column has no points.</summary>
    Escaped = 2,
}

/// <summary>The orbit of one parameter value after the transient.</summary>
public sealed class DiagramColumn<T>
    where T : struct, IFloatingPointIeee754<T>
{
    private readonly ImmutableArray<VariableExpression> _states;
    private readonly ImmutableArray<ImmutableArray<T>> _points;

    internal DiagramColumn(T parameter, DiagramColumnStatus status, ImmutableArray<VariableExpression> states,
        ImmutableArray<ImmutableArray<T>> points)
        => (Parameter, Status, _states, _points) = (parameter, status, states, points);

    /// <summary>The parameter value.</summary>
    public T Parameter { get; }

    /// <summary>Finite or escaped.</summary>
    public DiagramColumnStatus Status { get; }

    /// <summary>The kept values of one state.</summary>
    public ImmutableArray<T> this[VariableExpression state]
    {
        get
        {
            ArgumentNullException.ThrowIfNull(state);
            int i = Starts.IndexOf(_states, state);
            return i >= 0 ? [.. _points.Select(p => p[i])] : throw new KeyNotFoundException($"{state} is not a state of the map.");
        }
    }
}

/// <summary>
/// The data of a bifurcation diagram: numerical orbits over a range of one parameter. A picture of finitely many iterates,
/// not a proof of periods or of chaos.
/// </summary>
public sealed class BifurcationDiagram<T>
    where T : struct, IFloatingPointIeee754<T>
{
    internal BifurcationDiagram(ImmutableArray<DiagramColumn<T>> columns) => Columns = columns;

    /// <summary>One column per parameter value, from the first to the last.</summary>
    public ImmutableArray<DiagramColumn<T>> Columns { get; }

    /// <summary>All points to draw: the parameter against the values of one state.</summary>
    public ImmutableArray<(T Parameter, T Value)> Points(VariableExpression state)
        => [.. Columns.SelectMany(c => c[state].Select(v => (c.Parameter, v)))];
}

public sealed partial class IteratedMap
{
    private const int MaxDiagramPoints = 10_000_000;

    /// <summary>
    /// The data of a bifurcation diagram over <paramref name="parameter"/>:
    /// <c>map.BifurcationDiagram&lt;double&gt;(r, 2.8, 4, 600, 1000, 200, (x, 0.5))</c>. Every column starts at the same values.
    /// </summary>
    /// <param name="parameter">The parameter that varies.</param>
    /// <param name="from">Its first value.</param>
    /// <param name="to">Its last value.</param>
    /// <param name="columns">The number of parameter values, equally spaced.</param>
    /// <param name="transient">The steps that are dropped.</param>
    /// <param name="keep">The steps that are kept.</param>
    /// <param name="values">A start value for every state and a value for every other parameter.</param>
    /// <exception cref="ArgumentException">A value is missing, given twice or not one of the map.</exception>
    public BifurcationDiagram<T> BifurcationDiagram<T>(VariableExpression parameter, T from, T to, int columns, int transient,
        int keep, params ReadOnlySpan<(VariableExpression Variable, T Value)> values)
        where T : struct, IFloatingPointIeee754<T>
    {
        ArgumentNullException.ThrowIfNull(parameter);
        int varied = Starts.IndexOf(Parameters, parameter);
        if (varied < 0)
        {
            throw new ArgumentException($"{parameter} is not a parameter of the map.", nameof(parameter));
        }

        ArgumentOutOfRangeException.ThrowIfLessThan(columns, 2);
        ArgumentOutOfRangeException.ThrowIfNegative(transient);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(keep);
        ArgumentOutOfRangeException.ThrowIfGreaterThan((long)columns * keep, MaxDiagramPoints, nameof(keep));
        if (!T.IsFinite(from) || !T.IsFinite(to))
        {
            throw new ArgumentException("The range of the parameter has to be finite.", nameof(from));
        }

        ImmutableArray<VariableExpression> needed = [.. States, .. Parameters.Where((_, i) => i != varied)];
        var given = new T[needed.Length];
        Starts.Read(needed, values, given, "map or other parameter");
        var arguments = new T[Dimension + Parameters.Length];
        Expression[] symbols = [.. States, .. Parameters];
        var rules = _next.Select(f => f.Compile<T>(symbols)).ToArray();
        var next = new T[Dimension];
        var result = ImmutableArray.CreateBuilder<DiagramColumn<T>>(columns);
        for (int column = 0; column < columns; column++)
        {
            var p = column == columns - 1 ? to : from + (to - from) * T.CreateChecked(column) / T.CreateChecked(columns - 1);
            given.AsSpan(0, Dimension).CopyTo(arguments);
            for (int i = 0, other = Dimension; i < Parameters.Length; i++)
            {
                arguments[Dimension + i] = i == varied ? p : given[other++];
            }

            var kept = ImmutableArray.CreateBuilder<ImmutableArray<T>>(keep);
            var status = DiagramColumnStatus.Finite;
            for (long k = 0; k < (long)transient + keep && status == DiagramColumnStatus.Finite; k++)
            {
                for (int i = 0; i < Dimension; i++)
                {
                    next[i] = rules[i].Invoke(arguments);
                    if (!T.IsFinite(next[i]))
                    {
                        status = DiagramColumnStatus.Escaped;
                    }
                }

                next.CopyTo(arguments, 0);
                if (k >= transient && status == DiagramColumnStatus.Finite)
                {
                    kept.Add([.. next]);
                }
            }

            result.Add(new(p, status, States, status == DiagramColumnStatus.Finite ? kept.ToImmutable() : []));
        }

        return new([.. result]);
    }
}
