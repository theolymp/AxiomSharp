using System.Globalization;

namespace AxiomSharp.Dynamics;

/// <summary>The points $x_0, x_1, \dots, x_N$ of an iteration.</summary>
/// <typeparam name="T">The number type.</typeparam>
public sealed class MapOrbit<T>
{
    private readonly ImmutableArray<VariableExpression> _states;
    private readonly ImmutableArray<ImmutableArray<T>> _points;

    internal MapOrbit(ImmutableArray<VariableExpression> states, ImmutableArray<ImmutableArray<T>> points)
        => (_states, _points) = (states, points);

    /// <summary>The number of points, the start included.</summary>
    public int Length => _points.Length;

    /// <summary>The values of the state at the steps $0, \dots, N$.</summary>
    /// <exception cref="KeyNotFoundException">It is not a state of the map.</exception>
    public ImmutableArray<T> this[VariableExpression state]
    {
        get
        {
            ArgumentNullException.ThrowIfNull(state);
            for (int i = 0; i < _states.Length; i++)
            {
                if (_states[i].Symbol == state.Symbol)
                {
                    return [.. _points.Select(p => p[i])];
                }
            }

            throw new KeyNotFoundException($"{state} is not a state of the map.");
        }
    }

    /// <summary>
    /// The corners of the cobweb diagram of a map with one state: $(x_0, x_0), (x_0, x_1), (x_1, x_1), (x_1, x_2), \dots$
    /// </summary>
    /// <exception cref="InvalidOperationException">The map has several states.</exception>
    public ImmutableArray<(T X, T Y)> Cobweb
    {
        get
        {
            if (_states.Length != 1)
            {
                throw new InvalidOperationException($"A cobweb diagram needs one state, this map has {_states.Length}.");
            }

            var corners = ImmutableArray.CreateBuilder<(T, T)>((2 * _points.Length) - 1);
            corners.Add((_points[0][0], _points[0][0]));
            for (int k = 1; k < _points.Length; k++)
            {
                corners.Add((_points[k - 1][0], _points[k][0]));
                corners.Add((_points[k][0], _points[k][0]));
            }

            return corners.ToImmutable();
        }
    }
}

/// <summary>A map compiled for fast iteration in a number type, with the parameters inserted.</summary>
/// <typeparam name="T">The number type, such as <see cref="double"/>.</typeparam>
public sealed class CompiledMap<T>
    where T : System.Numerics.INumber<T>
{
    private readonly ImmutableArray<VariableExpression> _states;
    private readonly Core.Compilation.CompiledFunction<T>[] _next;
    private readonly T[] _parameters;

    internal CompiledMap(IteratedMap map, Core.Compilation.CompiledFunction<T>[] next, T[] parameters)
        => (Map, _states, _next, _parameters) = (map, map.States, next, parameters);

    internal IteratedMap Map { get; }

    internal ReadOnlySpan<T> ParameterValues => _parameters;

    internal void Step(T[] arguments, T[] next)
    {
        for (int i = 0; i < next.Length; i++)
        {
            next[i] = _next[i].Invoke(arguments);
        }
    }

    // the states from the given values, followed by the parameters
    internal T[] Arguments(ReadOnlySpan<(VariableExpression State, T Value)> start)
    {
        var arguments = new T[_states.Length + _parameters.Length];
        Starts.Read(_states, start, arguments, "map");
        _parameters.CopyTo(arguments, _states.Length);
        return arguments;
    }

    /// <summary>Iterates <paramref name="steps"/> times: <c>compiled.Orbit(1000, (x, 0.2))</c>.</summary>
    /// <exception cref="ArgumentException">Not one value per state.</exception>
    public MapOrbit<T> Orbit(int steps, params ReadOnlySpan<(VariableExpression State, T Value)> start)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(steps);
        var arguments = Arguments(start);
        var points = ImmutableArray.CreateBuilder<ImmutableArray<T>>(steps + 1);
        points.Add([.. arguments.AsSpan(0, _states.Length)]);
        var next = new T[_states.Length];
        for (int k = 0; k < steps; k++)
        {
            Step(arguments, next);
            next.CopyTo(arguments, 0);
            points.Add([.. next]);
        }

        return new MapOrbit<T>(_states, points.MoveToImmutable());
    }
}

public sealed partial class IteratedMap
{
    private const long MaxBits = 1_000_000;

    /// <summary>
    /// The exact iteration from a start with rational values for every state and parameter:
    /// <c>logistic.Orbit(5, (x, new Rational(1, 3)), (r, 4))</c>.
    /// </summary>
    /// <remarks>
    /// For a map of degree $d$ the number of digits grows about $d$-fold in every step. Use <see cref="Compile{T}"/> for long
    /// runs.
    /// </remarks>
    /// <exception cref="ArgumentException">A value is missing, superfluous or given twice.</exception>
    /// <exception cref="NotSupportedException">The map is not rational apart from absolute values.</exception>
    /// <exception cref="InvalidOperationException">A division by zero, or a number with more than 1000000 bits.</exception>
    public MapOrbit<Rational> Orbit(int steps, params ReadOnlySpan<(VariableExpression Variable, Rational Value)> start)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(steps);
        var values = new Dictionary<string, Rational>();
        foreach (var (variable, value) in start)
        {
            var own = States.Concat(Parameters).FirstOrDefault(v => v.Symbol == variable.Symbol)
                ?? throw new ArgumentException($"{variable} does not occur in the map.", nameof(start));
            if (!values.TryAdd(own.Name, value))
            {
                throw new ArgumentException($"{variable} is given twice.", nameof(start));
            }
        }

        if (States.Concat(Parameters).FirstOrDefault(v => !values.ContainsKey(v.Name)) is { } missing)
        {
            throw new ArgumentException($"The value of {missing} is missing.", nameof(start));
        }

        var points = ImmutableArray.CreateBuilder<ImmutableArray<Rational>>();
        points.Add([.. States.Select(x => values[x.Name])]);
        for (int k = 1; k <= steps; k++)
        {
            ImmutableArray<Rational> next;
            try
            {
                next = [.. _next.Select(f => Exact(f, values))];
            }
            catch (DivideByZeroException)
            {
                throw new InvalidOperationException($"Step {k} divides by zero.");
            }

            for (int i = 0; i < Dimension; i++)
            {
                if (next[i].Numerator.GetBitLength() + next[i].Denominator.GetBitLength() > MaxBits)
                {
                    throw new InvalidOperationException(string.Create(CultureInfo.InvariantCulture,
                        $"Step {k} needs more than {MaxBits} bits: take fewer exact steps or use Compile."));
                }

                values[States[i].Name] = next[i];
            }

            points.Add(next);
        }

        return new MapOrbit<Rational>(States, points.ToImmutable());
    }

    private static Rational Exact(Expression e, Dictionary<string, Rational> values) => e switch
    {
        ConstantExpression c => c.Value,
        VariableExpression v => values[v.Name],
        NegateExpression n => -Exact(n.Operand, values),
        AddExpression a => Exact(a.Left, values) + Exact(a.Right, values),
        SubtractExpression s => Exact(s.Left, values) - Exact(s.Right, values),
        MultiplyExpression m => Exact(m.Left, values) * Exact(m.Right, values),
        DivideExpression d => Divide(Exact(d.Left, values), Exact(d.Right, values)),
        PowerExpression { Exponent: ConstantExpression { Value: { IsInteger: true } k } } p when Rational.Abs(k) <= 64
            => k.IsNegative ? Divide(Rational.One, Rational.Pow(Exact(p.Base, values), -(int)k.Numerator))
                : Rational.Pow(Exact(p.Base, values), (int)k.Numerator),
        FunctionExpression { FunctionName: "abs" } f => Rational.Abs(Exact(f.Argument, values)),
        _ => throw new NotSupportedException($"{e} is not rational: there is no exact iteration, use Compile."),
    };

    private static Rational Divide(Rational a, Rational b) => b.IsZero ? throw new DivideByZeroException() : a / b;

    /// <summary>
    /// The map compiled for fast iteration with values for the parameters: <c>logistic.Compile((r, 3.7))</c>.
    /// </summary>
    /// <exception cref="ArgumentException">Not one value per parameter.</exception>
    public CompiledMap<T> Compile<T>(params ReadOnlySpan<(VariableExpression Parameter, T Value)> parameters)
        where T : System.Numerics.INumber<T>
    {
        var values = new T[Parameters.Length];
        var given = new bool[Parameters.Length];
        foreach (var (parameter, value) in parameters)
        {
            int i = 0;
            while (i < Parameters.Length && Parameters[i].Symbol != parameter.Symbol)
            {
                i++;
            }

            if (i == Parameters.Length || given[i])
            {
                throw new ArgumentException($"{parameter} is not a parameter of the map or is given twice.", nameof(parameters));
            }

            (values[i], given[i]) = (value, true);
        }

        if (given.Contains(false))
        {
            throw new ArgumentException($"A value for each of the {Parameters.Length} parameters is needed.", nameof(parameters));
        }

        Expression[] arguments = [.. States, .. Parameters];
        return new CompiledMap<T>(this, [.. _next.Select(f => f.Compile<T>(arguments))], values);
    }
}
