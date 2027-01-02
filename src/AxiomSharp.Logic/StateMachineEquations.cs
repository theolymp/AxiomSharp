using AxiomSharp.Core.Expressions;

namespace AxiomSharp.Logic;

/// <summary>How the states of a machine are written in bits.</summary>
public enum StateEncoding
{
    /// <summary>The number of the state in binary, the initial state is 0.</summary>
    Binary = 1,

    /// <summary>The Gray code of the number of the state, the initial state is 0.</summary>
    Gray = 2,

    /// <summary>One bit per state.</summary>
    OneHot = 3,
}

/// <summary>The kind of flip-flop that stores a state bit.</summary>
public enum FlipFlop
{
    /// <summary>$Q^+ = D$.</summary>
    D = 1,

    /// <summary>$Q^+ = Q \oplus T$.</summary>
    T = 2,

    /// <summary>$Q^+ = J\bar Q \lor \bar K Q$.</summary>
    Jk = 3,
}

/// <summary>The minimised equations of one state bit.</summary>
/// <param name="Bit">The state bit.</param>
/// <param name="Next">Its next value as a function of state and input bits.</param>
/// <param name="Input">The flip-flop input: D, T or J.</param>
/// <param name="K">The input K of a JK flip-flop, otherwise <c>null</c>.</param>
public sealed record StateBitEquations(BooleanVariable Bit, BooleanExpression Next, BooleanExpression Input, BooleanExpression? K);

/// <summary>
/// A state code no state uses, with the codes the equations lead to for every input (in the order of the inputs of the machine).
/// </summary>
/// <param name="Code">The unused code, the most significant bit first.</param>
/// <param name="Next">The next code for every input.</param>
/// <param name="Recovers">True if every input sequence leads back to a used code.</param>
public sealed record UnusedCode(string Code, ImmutableArray<string> Next, bool Recovers)
{
    /// <inheritdoc />
    public override string ToString() =>
        $"{Code} -> {string.Join(", ", Next)} ({(Recovers ? "recovers" : "does not recover")})";
}

/// <summary>
/// Codes, next-state, excitation and output equations of a state machine. Codes that no state or input uses are don't cares of
/// the minimisation; <see cref="UnusedCodes"/> says what the resulting logic does in the unused state codes.
/// </summary>
/// <remarks>Bit vectors are written with the most significant bit first, and the bit variables are listed in the same order.</remarks>
public sealed class StateEquations<TState, TInput, TOutput>
    where TState : notnull
    where TInput : notnull
    where TOutput : notnull
{
    private readonly Dictionary<TState, string> _codes;
    private readonly Dictionary<TInput, string> _inputCodes;
    private readonly Dictionary<TOutput, string> _outputCodes;

    internal StateEquations(StateEncoding encoding, FlipFlop flipFlop, Dictionary<TState, string> codes, Dictionary<TInput, string> inputCodes,
        Dictionary<TOutput, string> outputCodes, ImmutableArray<BooleanVariable> inputBits, ImmutableArray<StateBitEquations> bits,
        ImmutableArray<BooleanVariable> outputBits, ImmutableArray<BooleanExpression> outputs, ImmutableArray<UnusedCode> unused)
    {
        (Encoding, FlipFlop, _codes, _inputCodes, _outputCodes) = (encoding, flipFlop, codes, inputCodes, outputCodes);
        (InputBits, Bits, OutputBits, Outputs, UnusedCodes) = (inputBits, bits, outputBits, outputs, unused);
    }

    /// <summary>The state encoding.</summary>
    public StateEncoding Encoding { get; }

    /// <summary>The flip-flop the excitation equations are for.</summary>
    public FlipFlop FlipFlop { get; }

    /// <summary>The equations of the state bits.</summary>
    public ImmutableArray<StateBitEquations> Bits { get; }

    /// <summary>The state bits.</summary>
    public ImmutableArray<BooleanVariable> StateBits => [.. Bits.Select(b => b.Bit)];

    /// <summary>The input bits.</summary>
    public ImmutableArray<BooleanVariable> InputBits { get; }

    /// <summary>The output bits.</summary>
    public ImmutableArray<BooleanVariable> OutputBits { get; }

    /// <summary>The output equations, one per output bit; those of a Moore machine use state bits only.</summary>
    public ImmutableArray<BooleanExpression> Outputs { get; }

    /// <summary>The unused state codes.</summary>
    public ImmutableArray<UnusedCode> UnusedCodes { get; }

    /// <summary>The code of a state.</summary>
    public string Code(TState state) => _codes.TryGetValue(state, out var c) ? c
        : throw new ArgumentException($"{state} is not a state of the machine.", nameof(state));

    /// <summary>The code of an input.</summary>
    public string InputCode(TInput input) => _inputCodes.TryGetValue(input, out var c) ? c
        : throw new ArgumentException($"{input} is not an input of the machine.", nameof(input));

    /// <summary>The code of an output.</summary>
    public string OutputCode(TOutput output) => _outputCodes.TryGetValue(output, out var c) ? c
        : throw new ArgumentException($"{output} is not an output of the machine.", nameof(output));

    /// <inheritdoc/>
    public override string ToString()
    {
        var lines = new List<string>();
        foreach (var b in Bits)
        {
            lines.Add(FlipFlop switch
            {
                FlipFlop.D => $"D({b.Bit.Name}) = {b.Input}",
                FlipFlop.T => $"T({b.Bit.Name}) = {b.Input}",
                _ => $"J({b.Bit.Name}) = {b.Input}, K({b.Bit.Name}) = {b.K}",
            });
        }

        lines.AddRange(OutputBits.Zip(Outputs, (y, f) => $"{y.Name} = {f}"));
        return string.Join(Environment.NewLine, lines);
    }
}

public sealed partial class StateMachine<TState, TInput, TOutput>
{
    // state bits plus input bits the two-level minimisation is used for
    private const int MaxEquationBits = 12;

    /// <summary>
    /// Codes the states and minimises the next-state, excitation and output functions (Quine-McCluskey, unused codes as don't
    /// cares). Inputs and outputs are numbered in binary, in their natural order if they are comparable (enums, numbers,
    /// <c>false</c> before <c>true</c>) and otherwise in the order of first appearance. The state codes follow <see cref="States"/>.
    /// </summary>
    /// <exception cref="NotSupportedException">State and input bits together exceed 12.</exception>
    public StateEquations<TState, TInput, TOutput> Equations(StateEncoding encoding = StateEncoding.Binary, FlipFlop flipFlop = FlipFlop.D)
    {
        if (!Enum.IsDefined(encoding))
        {
            throw new ArgumentOutOfRangeException(nameof(encoding), encoding, "Unknown encoding.");
        }

        if (!Enum.IsDefined(flipFlop))
        {
            throw new ArgumentOutOfRangeException(nameof(flipFlop), flipFlop, "Unknown flip-flop.");
        }

        var inputs = Ordered(Inputs);
        var outputs = Ordered(_output.Cast<TOutput>().Distinct().ToImmutableArray());
        int states = States.Length;
        int n = encoding == StateEncoding.OneHot ? states : Width(states), k = Width(inputs.Length), m = Width(outputs.Length);
        if (n + k > MaxEquationBits)
        {
            throw new NotSupportedException(
                $"{n} state bits and {k} input bits are more than the {MaxEquationBits} bits of the two-level minimisation; minimise the machine or use a denser encoding.");
        }

        int CodeOf(int s) => encoding switch
        {
            StateEncoding.Binary => s,
            StateEncoding.Gray => s ^ (s >> 1),
            _ => 1 << s,
        };
        var codes = Enumerable.Range(0, states).Select(CodeOf).ToArray();
        var inputNumber = Inputs.Select(i => inputs.IndexOf(i)).ToArray();

        using var section = Steps.Section($"{encoding} state encoding with {flipFlop} flip-flops");
        var q = Variables("q", n);
        var x = Variables("x", k);
        var y = Variables("y", m);
        var both = (IReadOnlyList<BooleanExpression>)[.. q, .. x];

        // value of a function on a used row, or null for a don't care
        BooleanExpression Minimal(IReadOnlyList<BooleanExpression> variables, int rows, Func<int, bool?> value)
        {
            var ones = new List<int>();
            var free = new List<int>();
            for (int row = 0; row < rows; row++)
            {
                switch (value(row))
                {
                    case true: ones.Add(row); break;
                    case null: free.Add(row); break;
                }
            }

            return QuineMcCluskey.Minimize(variables, ones, free).Expression;
        }

        var stateOfCode = new Dictionary<int, int>();
        for (int s = 0; s < states; s++)
        {
            stateOfCode[codes[s]] = s;
        }

        var inputOfNumber = new int[inputs.Length];
        for (int i = 0; i < inputNumber.Length; i++)
        {
            inputOfNumber[inputNumber[i]] = i;
        }

        bool Used(int row, out int s, out int i)
        {
            i = -1;
            if (!stateOfCode.TryGetValue(row >> k, out s) || (row & ((1 << k) - 1)) >= inputs.Length)
            {
                return false;
            }

            i = inputOfNumber[row & ((1 << k) - 1)];
            return true;
        }

        var bits = ImmutableArray.CreateBuilder<StateBitEquations>(n);
        for (int b = 0; b < n; b++)
        {
            int shift = n - 1 - b;
            Func<int, bool?> Function(Func<bool, bool, bool?> excitation) => row => Used(row, out int s, out int i)
                ? excitation((codes[s] >> shift & 1) != 0, (codes[_next[s, i]] >> shift & 1) != 0)
                : null;
            var next = Minimal(both, 1 << (n + k), Function((_, to) => to));
            var input = flipFlop switch
            {
                FlipFlop.D => next,
                FlipFlop.T => Minimal(both, 1 << (n + k), Function((from, to) => from ^ to)),
                _ => Minimal(both, 1 << (n + k), Function((from, to) => from ? null : to)),
            };
            var reset = flipFlop == FlipFlop.Jk ? Minimal(both, 1 << (n + k), Function((from, to) => from ? !to : null)) : null;
            bits.Add(new((BooleanVariable)q[b], next, input, reset));
        }

        var outputNumber = outputs.Select((v, i) => (v, i)).ToDictionary(p => p.v, p => p.i);
        var equations = ImmutableArray.CreateBuilder<BooleanExpression>(m);
        for (int b = 0; b < m; b++)
        {
            int shift = m - 1 - b;
            bool Bit(int s, int i) => (outputNumber[_output[s, i]] >> shift & 1) != 0;
            equations.Add(Kind == StateMachineKind.Moore
                ? Minimal(q, 1 << n, row => stateOfCode.TryGetValue(row, out int s) ? Bit(s, 0) : null)
                : Minimal(both, 1 << (n + k), row => Used(row, out int s, out int i) ? Bit(s, i) : null));
        }

        var stateBits = bits.ToImmutable();
        return new(encoding, flipFlop,
            Enumerable.Range(0, states).ToDictionary(s => States[s], s => Binary(codes[s], n)),
            inputs.Select((v, i) => (v, i)).ToDictionary(p => p.v, p => Binary(p.i, k)),
            outputs.Select((v, i) => (v, i)).ToDictionary(p => p.v, p => Binary(p.i, m)),
            [.. x.Cast<BooleanVariable>()], stateBits, [.. y.Cast<BooleanVariable>()], equations.ToImmutable(),
            Unused(stateBits, [.. x.Cast<BooleanVariable>()], n, stateOfCode, inputNumber));
    }

    private static ImmutableArray<UnusedCode> Unused(ImmutableArray<StateBitEquations> bits, ImmutableArray<BooleanVariable> inputBits,
        int n, Dictionary<int, int> used, int[] inputNumber)
    {
        var next = new Dictionary<int, int[]>();
        for (int code = 0; code < (1 << n); code++)
        {
            if (used.ContainsKey(code))
            {
                continue;
            }

            var row = new int[inputNumber.Length];
            for (int i = 0; i < inputNumber.Length; i++)
            {
                var values = new Dictionary<string, bool>(StringComparer.Ordinal);
                for (int b = 0; b < n; b++)
                {
                    values[bits[b].Bit.Name] = (code >> (n - 1 - b) & 1) != 0;
                }

                for (int b = 0; b < inputBits.Length; b++)
                {
                    values[inputBits[b].Name] = (inputNumber[i] >> (inputBits.Length - 1 - b) & 1) != 0;
                }

                for (int b = 0; b < n; b++)
                {
                    if (bits[b].Next.Evaluate(values))
                    {
                        row[i] |= 1 << (n - 1 - b);
                    }
                }
            }

            next[code] = row;
        }

        // a code recovers if all its successors are used or recover; iterate to the least fixed point
        var recovers = new HashSet<int>();
        bool changed = true;
        while (changed)
        {
            changed = false;
            foreach (var (code, row) in next)
            {
                if (!recovers.Contains(code) && row.All(t => used.ContainsKey(t) || recovers.Contains(t)))
                {
                    changed = recovers.Add(code);
                }
            }
        }

        return [.. next.OrderBy(p => p.Key).Select(p => new UnusedCode(Binary(p.Key, n), [.. p.Value.Select(t => Binary(t, n))], recovers.Contains(p.Key)))];
    }

    private static int Width(int count) => Math.Max(1, System.Numerics.BitOperations.Log2((uint)Math.Max(1, count - 1)) + (count > 1 ? 1 : 0));

    private static string Binary(int value, int width) => Convert.ToString(value, 2).PadLeft(width, '0');

    private static IReadOnlyList<BooleanExpression> Variables(string prefix, int count) =>
        [.. Enumerable.Range(0, count).Select(i => BooleanExpression.Variable($"{prefix}{count - 1 - i}"))];

    private static ImmutableArray<T> Ordered<T>(ImmutableArray<T> values) =>
        typeof(IComparable).IsAssignableFrom(typeof(T)) ? [.. values.Order()] : values;
}
