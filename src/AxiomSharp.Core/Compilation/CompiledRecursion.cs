#nullable enable

using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using Expression = AxiomSharp.Core.Expressions.Expression;

namespace AxiomSharp.Core.Compilation;

/// <summary>
/// An immutable recursion compiled for a fixed number type, in state form
/// $s_{n+1} = f(s_n, x_n, p)$, $y_n = g(s_n, x_n, p)$: inputs $x$, parameters $p$, states $s$ with exact initial values
/// and several outputs. All next states and outputs are computed from the old states. <see cref="Start"/> gives a running
/// instance with its own state. Constants, parameters and initial values are rounded once; a state whose magnitude is
/// below the smallest normal number of the type is set to zero. An infinite or NaN state stays until
/// <see cref="RunningRecursion{T}.Reset"/>.
/// </summary>
/// <typeparam name="T">The number type: <see cref="double"/>, <see cref="float"/> or <see cref="Half"/>.</typeparam>
public sealed class CompiledRecursion<T>
    where T : INumber<T>
{
    private readonly CompiledFunction<T> _step;

    internal CompiledRecursion(CompiledFunction<T> step, int inputs, IReadOnlyList<string> parameterNames, T[] parameters, T[] initial,
        int outputs)
    {
        _step = step;
        InputCount = inputs;
        ParameterNames = parameterNames;
        Parameters = parameters;
        Initial = initial;
        OutputCount = outputs;
    }

    /// <summary>The number of input sequences.</summary>
    public int InputCount { get; }

    /// <summary>The number of output sequences.</summary>
    public int OutputCount { get; }

    /// <summary>The number of state values.</summary>
    public int StateCount => Initial.Length;

    /// <summary>The names of the parameters that <see cref="RunningRecursion{T}.Set(Expression, T)"/> changes.</summary>
    public IReadOnlyList<string> ParameterNames { get; }

    internal T[] Parameters { get; }

    internal T[] Initial { get; }

    internal CompiledFunction<T> Step => _step;

    /// <summary>
    /// The source text of one self-contained C# file (C# 13 or lower, no reference to AxiomSharp) with a sealed partial
    /// class that runs this recursion: <c>Next</c>, <c>Process</c> (at most one input and one output), <c>Reset</c> and one
    /// settable property per parameter, to be set between calls on the same thread; there are no ramps. It gives the same
    /// bits as <see cref="RunningRecursion{T}"/> on the same operating system, architecture and runtime, apart from the sign
    /// and payload of a NaN, and clears subnormal states the same way.
    /// </summary>
    /// <param name="className">The name of the class.</param>
    /// <param name="namespaceName">The namespace; without one the class is global.</param>
    /// <exception cref="ArgumentException">A name is not usable in C#.</exception>
    /// <exception cref="NotSupportedException">As for <see cref="CompiledFunction{T}.ToCSharp"/>.</exception>
    public string ToCSharp(string className, string? namespaceName = null)
    {
        var initial = (T[])Initial.Clone();
        _step.Flush(initial);
        return CSharpExport.Recursion(_step.Export(), _step.Parameters, InputCount, [.. Parameters.Select(_step.Literal)],
            [.. initial.Select(_step.Literal)], OutputCount, _step.SmallestNormalLiteral, className, namespaceName);
    }

    /// <summary>Builds the compiled form, so that no sample is slowed by compilation; <see cref="Start"/> does it too.</summary>
    public CompiledRecursion<T> Prepare()
    {
        _step.Prepare();
        return this;
    }

    /// <summary>A new instance at the initial state, with the initial parameter values. Calls <see cref="Prepare"/>.</summary>
    public RunningRecursion<T> Start()
    {
        if (!_step.StaysInterpreted)
        {
            Prepare();
        }

        return new RunningRecursion<T>(this);
    }

    /// <summary>For tests: keeps this program on the interpreter.</summary>
    internal CompiledRecursion<T> KeepInterpreted()
    {
        _step.KeepInterpreted();
        return this;
    }
}

/// <summary>Creates <see cref="CompiledRecursion{T}"/> programs, from a state form or a difference equation.</summary>
public static class CompiledRecursion
{
    /// <summary>
    /// A recursion in state form. Example, a one-pole low-pass:
    /// <c>Create&lt;double&gt;([x], [(s, s + a * (x - s))], [s + a * (x - s)], [(a, 0.25)])</c>.
    /// </summary>
    /// <typeparam name="T"><see cref="double"/>, <see cref="float"/> or <see cref="Half"/>.</typeparam>
    /// <param name="inputs">The variables that get a new value with every sample.</param>
    /// <param name="states">Each state variable with the expression of its next value.</param>
    /// <param name="outputs">The results of a sample, computed from inputs, parameters and old states.</param>
    /// <param name="parameters">Variables with their initial values, changeable while running.</param>
    /// <param name="initial">Initial values of states; zero for states not listed.</param>
    /// <param name="context">Values of further variables, which are fixed, and user functions.</param>
    /// <param name="options">Rewrites that may change results; none by default.</param>
    /// <exception cref="ArgumentException">A variable is unknown or listed twice, or an initial value names no state.</exception>
    public static CompiledRecursion<T> Create<T>(IReadOnlyList<Expression> inputs, IReadOnlyList<(Expression State, Expression Next)> states,
        IReadOnlyList<Expression> outputs, IReadOnlyList<Binding>? parameters = null, IReadOnlyList<Binding>? initial = null,
        EvaluationContext? context = null, NumericCompileOptions? options = null)
        where T : INumber<T>
    {
        if (typeof(T) == typeof(decimal))
        {
            throw new NotSupportedException("Recursions are compiled for double, float or Half, not decimal.");
        }

        ArgumentNullException.ThrowIfNull(inputs);
        ArgumentNullException.ThrowIfNull(states);
        ArgumentNullException.ThrowIfNull(outputs);
        if (outputs.Count == 0)
        {
            throw new ArgumentException("At least one output is needed.", nameof(outputs));
        }

        parameters ??= [];
        var variables = new List<Expression>(inputs);
        variables.AddRange(parameters.Select(Variable));
        variables.AddRange(states.Select(s => s.State));
        var names = states.Select(s => Binding.NameOf(s.State)).ToList();
        var values = new T[states.Count];
        Array.Fill(values, T.Zero);
        foreach (var b in initial ?? [])
        {
            int i = names.IndexOf(b.Name);
            if (i < 0)
            {
                throw new ArgumentException($"There is no state {b.Name}.", nameof(initial));
            }

            values[i] = T.CreateChecked(b.Value);
        }

        var step = CompiledFunction.Create<T>([.. outputs, .. states.Select(s => s.Next)], variables, context, options);
        return new CompiledRecursion<T>(step, inputs.Count, [.. parameters.Select(p => p.Name)],
            [.. parameters.Select(p => T.CreateChecked(p.Value))], values, outputs.Count);

        static Expression Variable(Binding b) => b.Symbol is { } s ? new VariableExpression(s) : Expression.Variable(b.Name);
    }

    /// <summary>
    /// A difference equation $y_n = f(x_n, x_{n-1}, \dots, y_{n-1}, \dots)$, turned into states that hold the past
    /// samples. Example: <c>Difference&lt;double&gt;(y, a * y[1] + (1 - a) * x[0], [x], [(a, 0.9)])</c>.
    /// </summary>
    /// <typeparam name="T"><see cref="double"/>, <see cref="float"/> or <see cref="Half"/>.</typeparam>
    /// <param name="output">The sequence $y$ that the equation defines.</param>
    /// <param name="next">The right side; <c>output[0]</c> must not occur in it.</param>
    /// <param name="inputs">The input sequences.</param>
    /// <param name="parameters">Variables with their initial values.</param>
    /// <param name="initial">Past values, for example <c>(y[1], 1)</c>; zero if not listed.</param>
    /// <param name="context">Values of further variables, which are fixed, and user functions.</param>
    /// <param name="options">Rewrites that may change results; none by default.</param>
    /// <exception cref="ArgumentException">The equation is implicit, or an initial value names no past sample.</exception>
    public static CompiledRecursion<T> Difference<T>(SampleSequence output, Expression next, IReadOnlyList<SampleSequence> inputs,
        IReadOnlyList<Binding>? parameters = null, IReadOnlyList<Binding>? initial = null, EvaluationContext? context = null,
        NumericCompileOptions? options = null)
        where T : INumber<T>
    {
        ArgumentNullException.ThrowIfNull(output);
        ArgumentNullException.ThrowIfNull(next);
        ArgumentNullException.ThrowIfNull(inputs);
        var used = next.GetVariables();
        if (used.Contains($"{output.Name}[n]"))
        {
            throw new ArgumentException($"{output.Name}[0] occurs on the right side; solve the equation for it first.", nameof(next));
        }

        var states = new List<(Expression, Expression)>();
        foreach (var x in inputs)
        {
            for (int k = 1; k <= x.LargestDelay(used); k++)
            {
                states.Add((x[k], x[k - 1]));
            }
        }

        for (int k = 1; k <= output.LargestDelay(used); k++)
        {
            states.Add((output[k], k == 1 ? next : output[k - 1]));
        }

        return Create<T>([.. inputs.Select(x => x[0])], states, [next], parameters, initial, context, options);
    }
}
