#nullable enable

using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using Expression = AxiomSharp.Core.Expressions.Expression;

namespace AxiomSharp.Core.Compilation;

/// <summary>
/// One or several expressions compiled for a fixed number type: constants are rounded once from their exact values when
/// the function is compiled, and calls use that type's arithmetic. Results are therefore rounded values; special cases
/// give infinities and NaN, not exceptions. <see cref="decimal"/> is the exception to this: it supports only arithmetic,
/// integer powers, <c>abs</c> and <c>sign</c> and throws on overflow and division by zero. For exact results use
/// <see cref="Expression.Compile(Expression[])"/>. Instances are immutable and thread-safe, and calls do not allocate.
/// </summary>
/// <typeparam name="T">The number type: <see cref="double"/>, <see cref="float"/>, <see cref="Half"/> or <see cref="decimal"/>.</typeparam>
public sealed class CompiledFunction<T>
    where T : INumber<T>
{
    private readonly NumericEngine<T> _engine;

    internal CompiledFunction(NumericEngine<T> engine, IReadOnlyList<string> parameters, int outputs)
    {
        _engine = engine;
        Parameters = parameters;
        OutputCount = outputs;
    }

    /// <summary>For tests: the form that single calls run.</summary>
    internal bool IsCompiled => _engine.IsCompiled;

    // the step of a recursion: no argument checks, and the states are cleared in the type's own terms
    internal void Run(ReadOnlySpan<T> arguments, Span<T> results) => _engine.Run(arguments, results);

    internal void Flush(Span<T> states) => _engine.FlushSubnormals(states);

    internal bool StaysInterpreted { get; private set; }

    /// <summary>For tests: keeps this instance on the interpreter unless <see cref="Prepare"/> is called.</summary>
    internal CompiledFunction<T> KeepInterpreted()
    {
        _engine.KeepInterpreted();
        StaysInterpreted = true;
        return this;
    }

    /// <summary>The parameter names in argument order.</summary>
    public IReadOnlyList<string> Parameters { get; }

    /// <summary>The number of expressions that one call evaluates.</summary>
    public int OutputCount { get; }

    /// <summary>
    /// Builds the compiled form for single calls now instead of after the first 64 calls, and runs it once with zeros
    /// for all arguments, so that no later call is slowed by compilation. A registered user function is called by that run.
    /// Returns this instance.
    /// </summary>
    public CompiledFunction<T> Prepare()
    {
        _engine.Prepare();
        return this;
    }

    /// <summary>
    /// The source text of one self-contained C# file (C# 13 or lower, no reference to AxiomSharp) with a static class that
    /// computes this function: one method <c>Evaluate</c> with the parameters as arguments, or with two spans if there are
    /// several outputs. It gives the same bits as <see cref="Invoke(T)"/> and <see cref="InvokeInto"/> on the same
    /// operating system, architecture and runtime, apart from the sign and payload of a NaN; not as
    /// <see cref="InvokeBlock(ReadOnlySpan{T}, Span{T})"/>. The same function gives the same text.
    /// </summary>
    /// <param name="className">The name of the class.</param>
    /// <param name="namespaceName">The namespace; without one the class is global.</param>
    /// <exception cref="ArgumentException">A name is not usable in C#.</exception>
    /// <exception cref="NotSupportedException">
    /// The type is <see cref="decimal"/>, the function calls a user function, has more than 10000 instructions, or has an
    /// odd root whose exponent rounds to zero in the type.
    /// </exception>
    public string ToCSharp(string className, string? namespaceName = null)
        => CSharpExport.Function(_engine.Export(), Parameters, className, namespaceName);

    internal ExportedProgram Export() => _engine.Export();

    internal string Literal(T value) => _engine.Literal(value);

    internal string SmallestNormalLiteral => _engine.SmallestNormalLiteral;

    /// <summary>The value at <paramref name="x"/>, for one parameter and one output.</summary>
    public T Invoke(T x)
    {
        Check(1);
        return _engine.Run(x);
    }

    /// <summary>The value at two arguments, in parameter order.</summary>
    public T Invoke(T x, T y)
    {
        Check(2);
        return _engine.Run(x, y);
    }

    /// <summary>The value at three arguments, in parameter order.</summary>
    public T Invoke(T x, T y, T z)
    {
        Check(3);
        return _engine.Run(x, y, z);
    }

    /// <summary>The value at any number of arguments, in parameter order.</summary>
    public T Invoke(params ReadOnlySpan<T> arguments)
    {
        Check(arguments.Length);
        T result = default!;
        _engine.Run(arguments, new Span<T>(ref result));
        return result;
    }

    /// <summary>All outputs for one set of arguments, written to <paramref name="results"/>.</summary>
    public void InvokeInto(ReadOnlySpan<T> arguments, Span<T> results)
    {
        CheckArguments(arguments.Length);
        if (results.Length != OutputCount)
        {
            throw new ArgumentException($"Expected room for {OutputCount} result(s), got {results.Length}.", nameof(results));
        }

        _engine.Run(arguments, results);
    }

    /// <summary>
    /// <c>results[i] = f(x[i])</c>, computed in vectorised chunks, for one parameter and one output. The spans have the
    /// same length and are the same memory or do not overlap. Vectorised elementary functions may differ from
    /// <see cref="Invoke(T)"/> in the last few bits.
    /// </summary>
    public void InvokeBlock(ReadOnlySpan<T> x, Span<T> results)
    {
        Check(1);
        CheckBlock(x, results);
        _engine.RunBlock(x, default, results, x.Length, x.Length);
    }

    /// <summary>
    /// <c>results[i] = f(x[i], fixedParameters)</c>: the first parameter varies, the others stay as given for the whole
    /// block, and what depends only on them is computed once.
    /// </summary>
    public void InvokeBlock(ReadOnlySpan<T> x, ReadOnlySpan<T> fixedParameters, Span<T> results)
    {
        CheckArguments(fixedParameters.Length + 1);
        CheckSingleOutput();
        CheckBlock(x, results);
        _engine.RunBlock(x, fixedParameters, results, x.Length, x.Length);
    }

    /// <summary>
    /// Blocks in planar layout, for several varying parameters (ramps, channels) and several outputs: parameter <c>k</c>
    /// is <c>inputs.Slice(k * stride, count)</c> and output <c>k</c> is written to <c>outputs.Slice(k * stride, count)</c>.
    /// Each output plane is the same memory as an input plane or does not overlap any.
    /// </summary>
    public void InvokePlanar(ReadOnlySpan<T> inputs, Span<T> outputs, int count, int stride)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        ArgumentOutOfRangeException.ThrowIfLessThan(stride, count);
        if (count == 0)
        {
            return;
        }

        if (Parameters.Count > 0 && inputs.Length < ((long)(Parameters.Count - 1) * stride) + count)
        {
            throw new ArgumentException($"{Parameters.Count} input plane(s) of {count} values with stride {stride} are needed.", nameof(inputs));
        }

        if (outputs.Length < ((long)(OutputCount - 1) * stride) + count)
        {
            throw new ArgumentException($"{OutputCount} output plane(s) of {count} values with stride {stride} are needed.", nameof(outputs));
        }

        for (int o = 0; o < OutputCount; o++)
        {
            for (int k = 0; k < Parameters.Count; k++)
            {
                CheckOverlap(inputs.Slice(k * stride, count), outputs.Slice(o * stride, count));
            }
        }

        _engine.RunBlock(inputs, default, outputs, count, stride);
    }

    /// <summary>A delegate for a function of one parameter; calls <see cref="Prepare"/>.</summary>
    public Func<T, T> ToFunc1()
    {
        Check(1);
        _engine.Prepare();
        return (Func<T, T>)_engine.Delegate(1);
    }

    /// <summary>A delegate for a function of two parameters.</summary>
    public Func<T, T, T> ToFunc2()
    {
        Check(2);
        _engine.Prepare();
        return (Func<T, T, T>)_engine.Delegate(2);
    }

    /// <summary>A delegate for a function of three parameters.</summary>
    public Func<T, T, T, T> ToFunc3()
    {
        Check(3);
        _engine.Prepare();
        return (Func<T, T, T, T>)_engine.Delegate(3);
    }

    private void Check(int arguments)
    {
        CheckArguments(arguments);
        CheckSingleOutput();
    }

    private static void CheckBlock(ReadOnlySpan<T> x, Span<T> results)
    {
        if (x.Length != results.Length)
        {
            throw new ArgumentException($"Input and result differ in length ({x.Length} and {results.Length}).", nameof(results));
        }

        CheckOverlap(x, results);
    }

    private static void CheckOverlap(ReadOnlySpan<T> input, ReadOnlySpan<T> output)
    {
        if (input.Overlaps(output, out var offset) && offset != 0)
        {
            throw new ArgumentException("Input and output overlap partially; use the same memory or separate memory.");
        }
    }

    private void CheckSingleOutput()
    {
        if (OutputCount != 1)
        {
            throw new InvalidOperationException($"The function has {OutputCount} outputs; use {nameof(InvokeInto)}.");
        }
    }

    private void CheckArguments(int arguments)
    {
        if (arguments != Parameters.Count)
        {
            throw new ArgumentException($"Expected {Parameters.Count} argument(s), got {arguments}.");
        }
    }
}

/// <summary>Creates <see cref="CompiledFunction{T}"/> instances, also with several outputs.</summary>
public static class CompiledFunction
{
    /// <summary>
    /// Compiles several expressions of the same parameters into one function; subexpressions that the outputs share are
    /// computed once.
    /// </summary>
    /// <typeparam name="T"><see cref="double"/>, <see cref="float"/>, <see cref="Half"/> or <see cref="decimal"/>.</typeparam>
    /// <param name="outputs">The expressions, one result each.</param>
    /// <param name="parameters">The variables that become arguments.</param>
    /// <param name="context">Values of the other variables and user functions.</param>
    /// <param name="options">Rewrites that may change results; none by default.</param>
    /// <exception cref="ArgumentException">A variable is neither a parameter nor bound in the context.</exception>
    /// <exception cref="NotSupportedException">The type, or a function or node of an expression, has no compiled form.</exception>
    public static CompiledFunction<T> Create<T>(IReadOnlyList<Expression> outputs, IReadOnlyList<Expression> parameters, EvaluationContext? context = null,
        NumericCompileOptions? options = null)
        where T : INumber<T>
    {
        ArgumentNullException.ThrowIfNull(outputs);
        ArgumentNullException.ThrowIfNull(parameters);
        if (typeof(T) != typeof(double) && typeof(T) != typeof(float) && typeof(T) != typeof(Half) && typeof(T) != typeof(decimal))
        {
            throw new NotSupportedException(
                $"Compile<{typeof(T).Name}> is not supported: use double, float, Half or decimal, or Compile(...) for exact results.");
        }

        if (outputs.Count == 0)
        {
            throw new ArgumentException("At least one output is needed.", nameof(outputs));
        }

        var values = context ?? EvaluationContext.Empty;
        var rewrites = options ?? NumericCompileOptions.Default;
        if (rewrites.Horner && parameters is [VariableExpression variable])
        {
            outputs = [.. outputs.Select(o => Horner(o, variable))];
        }

        NumericEngine<T> engine;
        NumericTape tape;
        if (typeof(T) == typeof(double))
        {
            engine = (NumericEngine<T>)(object)Ieee<double>(outputs, parameters, values, rewrites, out tape);
        }
        else if (typeof(T) == typeof(float))
        {
            engine = (NumericEngine<T>)(object)Ieee<float>(outputs, parameters, values, rewrites, out tape);
        }
        else if (typeof(T) == typeof(Half))
        {
            engine = (NumericEngine<T>)(object)Ieee<Half>(outputs, parameters, values, rewrites, out tape);
        }
        else
        {
            tape = new NumericTape(outputs, parameters, values, _ => false);
            engine = (NumericEngine<T>)(object)new DecimalEngine(tape);
        }

        return new CompiledFunction<T>(engine, tape.ParameterNames, outputs.Count);
    }

    private static Expression Horner(Expression f, VariableExpression x)
    {
        // small expressions only: the conversion walks the tree recursively
        if (!IsSmall(f) || !Polynomial.TryFrom(f, x, out var p) || p.Degree < 2)
        {
            return f;
        }

        Expression result = Expression.Constant(p[p.Degree]);
        for (int i = p.Degree - 1; i >= 0; i--)
        {
            result *= x;
            if (!p[i].IsZero)
            {
                result += Expression.Constant(p[i]);
            }
        }

        return result;
    }

    private static bool IsSmall(Expression f)
    {
        var open = new Stack<Expression>();
        open.Push(f);
        for (int seen = 0; open.TryPop(out var e); seen++)
        {
            if (seen > 500)
            {
                return false;
            }

            if (e is BinaryExpression b)
            {
                open.Push(b.Left);
                open.Push(b.Right);
            }
            else if (e is NegateExpression n)
            {
                open.Push(n.Operand);
            }
        }

        return true;
    }

    private static IeeeEngine<TI> Ieee<TI>(IReadOnlyList<Expression> outputs, IReadOnlyList<Expression> parameters,
        EvaluationContext context, NumericCompileOptions options, out NumericTape tape)
        where TI : unmanaged, IFloatingPointIeee754<TI>
    {
        tape = new NumericTape(outputs, parameters, context, name => context.FindNumeric<TI>(name) is not null);
        return new(tape, [.. tape.Functions.Select(name => context.FindNumeric<TI>(name)!)], options);
    }
}
