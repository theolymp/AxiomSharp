#nullable enable

using AxiomSharp.Core.Expressions;
using Expression = AxiomSharp.Core.Expressions.Expression;

namespace AxiomSharp.Core.Compilation;

/// <summary>
/// One run of a <see cref="CompiledRecursion{T}"/> with its own state. <c>Next</c> and <c>Process</c> give exactly the
/// same values, allocate nothing and take no locks; they are for one thread. <c>Set</c> may be called from any thread:
/// it publishes an immutable snapshot of all parameters, which the processing thread reads once per <c>Next</c> or
/// <c>Process</c> call, so parameters set together are never seen mixed. <c>Ramp</c> does the same, but the new value is
/// reached linearly over a number of samples, so that there is no step (click) in the output.
/// </summary>
/// <typeparam name="T">The number type of the program.</typeparam>
public sealed class RunningRecursion<T>
    where T : INumber<T>
{
    private readonly CompiledRecursion<T> _program;
    private readonly T[] _arguments;  // inputs, parameters, states
    private readonly T[] _results;    // outputs, next states
    private readonly int _firstState;
    private readonly Ramping[] _ramps;  // one per parameter, used by the processing thread only
    private Settings _published;
    private Settings _applied;
    private int _ramping;

    internal RunningRecursion(CompiledRecursion<T> program)
    {
        _program = program;
        int count = program.Parameters.Length;
        _published = _applied = new Settings(program.Parameters, new int[count], new int[count]);
        _ramps = new Ramping[count];
        _firstState = program.InputCount + program.Parameters.Length;
        _arguments = new T[_firstState + program.StateCount];
        _results = new T[program.OutputCount + program.StateCount];
        program.Parameters.CopyTo(_arguments, program.InputCount);
        Reset();
    }

    /// <summary>The program this instance runs.</summary>
    public CompiledRecursion<T> Program => _program;

    /// <summary>
    /// Returns to the initial state; parameters keep their values, and a running ramp jumps to its end. A change that no
    /// sample has seen yet still takes effect with the next one.
    /// </summary>
    public void Reset()
    {
        for (int i = 0; _ramping > 0 && i < _ramps.Length; i++)
        {
            if (_ramps[i].Length > 0)
            {
                _arguments[_program.InputCount + i] = _ramps[i].To;
                _ramps[i].Length = 0;
                _ramping--;
            }
        }

        var state = _arguments.AsSpan(_firstState);
        _program.Initial.CopyTo(state);
        _program.Step.Flush(state);
    }

    /// <summary>Sets one parameter.</summary>
    public void Set(Expression parameter, T value) => Set((parameter, value));

    /// <summary>Sets one parameter.</summary>
    public void Set(string parameter, T value)
    {
        ArgumentNullException.ThrowIfNull(parameter);
        int index = IndexOf(parameter);
        Publish(s => s.Change(index, value, 0));
    }

    /// <summary>Sets several parameters at once: a sample sees all of the new values or none.</summary>
    /// <exception cref="ArgumentException">The program has no such parameter.</exception>
    public void Set(params ReadOnlySpan<(Expression Parameter, T Value)> values)
    {
        Publish(Changes(values), 0);
    }

    /// <summary>
    /// Moves one parameter linearly to <paramref name="value"/>: the <paramref name="samples"/>-th sample that is processed
    /// after the change is picked up uses exactly <paramref name="value"/>, the earlier ones the steps in between, which
    /// start at the value in use at that moment. Zero samples is <c>Set</c>. A later <c>Set</c> or <c>Ramp</c> of the same
    /// parameter replaces the ramp; changes of other parameters do not disturb it. From a value that is infinite or NaN
    /// there is no ramp: the parameter jumps.
    /// </summary>
    /// <exception cref="ArgumentException">The program has no such parameter, or the value is infinite or NaN.</exception>
    /// <exception cref="ArgumentOutOfRangeException">A negative number of samples.</exception>
    public void Ramp(Expression parameter, T value, int samples) => Ramp(samples, (parameter, value));

    /// <inheritdoc cref="Ramp(Expression, T, int)"/>
    public void Ramp(string parameter, T value, int samples)
    {
        ArgumentNullException.ThrowIfNull(parameter);
        CheckRamp(value, samples);
        int index = IndexOf(parameter);
        Publish(s => s.Change(index, value, samples));
    }

    /// <summary>Ramps several parameters together over the same samples.</summary>
    /// <exception cref="ArgumentException">The program has no such parameter, or a value is infinite or NaN.</exception>
    /// <exception cref="ArgumentOutOfRangeException">A negative number of samples.</exception>
    public void Ramp(int samples, params ReadOnlySpan<(Expression Parameter, T Value)> values)
    {
        foreach (var (_, value) in values)
        {
            CheckRamp(value, samples);
        }

        Publish(Changes(values), samples);
    }

    /// <summary>The next output of a recursion without input.</summary>
    public T Next()
    {
        Check(0);
        Refresh();
        Advance();
        return _results[0];
    }

    /// <summary>Consumes one sample and returns one.</summary>
    public T Next(T x)
    {
        Check(1);
        Refresh();
        _arguments[0] = x;
        Advance();
        return _results[0];
    }

    /// <summary>Consumes one sample of each of two inputs and returns one.</summary>
    public T Next(T first, T second)
    {
        Check(2);
        Refresh();
        _arguments[0] = first;
        _arguments[1] = second;
        Advance();
        return _results[0];
    }

    /// <summary>One sample of every input and every output, in the order of the program.</summary>
    public void Next(ReadOnlySpan<T> inputs, Span<T> outputs)
    {
        if (inputs.Length != _program.InputCount || outputs.Length != _program.OutputCount)
        {
            throw new ArgumentException($"Expected {_program.InputCount} input(s) and room for {_program.OutputCount} output(s).");
        }

        Refresh();
        inputs.CopyTo(_arguments);
        Advance();
        _results.AsSpan(0, outputs.Length).CopyTo(outputs);
    }

    /// <summary>
    /// A block for one input and one output, or without input (then <paramref name="input"/> is empty). The spans have the
    /// same length and are the same memory or do not overlap.
    /// </summary>
    public void Process(ReadOnlySpan<T> input, Span<T> output)
    {
        bool hasInput = _program.InputCount != 0;
        if (_program.InputCount > 1 || _program.OutputCount != 1)
        {
            throw new InvalidOperationException($"The recursion has several inputs or outputs; use {nameof(ProcessPlanar)}.");
        }

        if (input.Length != (hasInput ? output.Length : 0))
        {
            throw new ArgumentException($"Input and output differ in length ({input.Length} and {output.Length}).", nameof(output));
        }

        if (input.Overlaps(output, out var offset) && offset != 0)
        {
            throw new ArgumentException("Input and output overlap partially; use the same memory or separate memory.");
        }

        Refresh();
        for (int i = 0; i < output.Length; i++)
        {
            if (hasInput)
            {
                _arguments[0] = input[i];
            }

            Advance();
            output[i] = _results[0];
        }
    }

    /// <summary>
    /// A block in planar layout: input <c>k</c> is <c>inputs.Slice(k * stride, count)</c> and output <c>k</c> is written to
    /// <c>outputs.Slice(k * stride, count)</c>. An output plane is the same memory as an input plane or does not overlap any.
    /// </summary>
    public void ProcessPlanar(ReadOnlySpan<T> inputs, Span<T> outputs, int count, int stride)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        ArgumentOutOfRangeException.ThrowIfLessThan(stride, count);
        if (count == 0)
        {
            return;
        }

        int m = _program.InputCount, p = _program.OutputCount;
        if (m > 0 && inputs.Length < ((long)(m - 1) * stride) + count)
        {
            throw new ArgumentException($"{m} input plane(s) of {count} values with stride {stride} are needed.", nameof(inputs));
        }

        if (outputs.Length < ((long)(p - 1) * stride) + count)
        {
            throw new ArgumentException($"{p} output plane(s) of {count} values with stride {stride} are needed.", nameof(outputs));
        }

        for (int o = 0; o < p; o++)
        {
            for (int k = 0; k < m; k++)
            {
                if (inputs.Slice(k * stride, count).Overlaps(outputs.Slice(o * stride, count), out var offset) && offset != 0)
                {
                    throw new ArgumentException("Input and output overlap partially; use the same memory or separate memory.");
                }
            }
        }

        Refresh();
        for (int i = 0; i < count; i++)
        {
            for (int k = 0; k < m; k++)
            {
                _arguments[k] = inputs[(k * stride) + i];
            }

            Advance();
            for (int o = 0; o < p; o++)
            {
                outputs[(o * stride) + i] = _results[o];
            }
        }
    }

    private void Refresh()
    {
        var snapshot = Volatile.Read(ref _published);
        if (snapshot == _applied)
        {
            return;
        }

        for (int i = 0; i < _ramps.Length; i++)
        {
            if (snapshot.Stamps[i] != _applied.Stamps[i])
            {
                Apply(i, snapshot.Values[i], snapshot.Lengths[i]);
            }
        }

        _applied = snapshot;
    }

    private void Apply(int i, T target, int length)
    {
        ref var ramp = ref _ramps[i];
        ref var current = ref _arguments[_program.InputCount + i];
        if (ramp.Length > 0)
        {
            ramp.Length = 0;
            _ramping--;
        }

        if (length == 0 || !T.IsFinite(current))
        {
            current = target;
        }
        else
        {
            ramp = new Ramping { From = current, To = target, Length = length };
            _ramping++;
        }
    }

    // before each sample; the position is counted in samples, so the block size does not matter
    private void StepRamps()
    {
        for (int i = 0; i < _ramps.Length; i++)
        {
            ref var ramp = ref _ramps[i];
            if (ramp.Length == 0)
            {
                continue;
            }

            ref var current = ref _arguments[_program.InputCount + i];
            if (++ramp.Done == ramp.Length)
            {
                current = ramp.To;
                ramp.Length = 0;
                _ramping--;
            }
            else
            {
                // a convex combination cannot overflow
                double part = (double)ramp.Done / ramp.Length;
                current = T.CreateTruncating(((1 - part) * double.CreateTruncating(ramp.From)) + (part * double.CreateTruncating(ramp.To)));
            }
        }
    }

    private void Advance()
    {
        if (_ramping > 0)
        {
            StepRamps();
        }

        _program.Step.Run(_arguments, _results);
        var state = _arguments.AsSpan(_firstState);
        _results.AsSpan(_program.OutputCount).CopyTo(state);
        _program.Step.Flush(state);
    }

    private (int Index, T Value)[] Changes(ReadOnlySpan<(Expression Parameter, T Value)> values)
    {
        var changes = new (int Index, T Value)[values.Length];
        for (int i = 0; i < values.Length; i++)
        {
            changes[i] = (IndexOf(Binding.NameOf(values[i].Parameter)), values[i].Value);
        }

        return changes;
    }

    private void Publish((int Index, T Value)[] changes, int samples) => Publish(s =>
    {
        foreach (var (index, value) in changes)
        {
            s.Change(index, value, samples);
        }
    });

    private void Publish(Action<Settings> change)
    {
        Settings old, next;
        do
        {
            old = Volatile.Read(ref _published);
            next = new Settings((T[])old.Values.Clone(), (int[])old.Lengths.Clone(), (int[])old.Stamps.Clone());
            change(next);
        }
        while (Interlocked.CompareExchange(ref _published, next, old) != old);
    }

    private static void CheckRamp(T value, int samples)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(samples);
        if (!T.IsFinite(value))
        {
            throw new ArgumentException("A ramp needs a finite value.", nameof(value));
        }
    }

    private int IndexOf(string name)
    {
        for (int i = 0; i < _program.ParameterNames.Count; i++)
        {
            if (_program.ParameterNames[i] == name)
            {
                return i;
            }
        }

        throw new ArgumentException($"There is no parameter {name}.", nameof(name));
    }

    private void Check(int inputs)
    {
        if (_program.InputCount != inputs || _program.OutputCount != 1)
        {
            throw new InvalidOperationException(
                $"The recursion has {_program.InputCount} input(s) and {_program.OutputCount} output(s).");
        }
    }

    // what a control thread publishes; never changed after that. The stamp tells a new change from a kept one.
    private sealed class Settings(T[] values, int[] lengths, int[] stamps)
    {
        public T[] Values { get; } = values;

        public int[] Lengths { get; } = lengths;

        public int[] Stamps { get; } = stamps;

        public void Change(int index, T value, int length)
        {
            Values[index] = value;
            Lengths[index] = length;
            Stamps[index]++;
        }
    }

    private struct Ramping
    {
        public T From;
        public T To;
        public int Length;  // 0: no ramp
        public int Done;
    }
}
