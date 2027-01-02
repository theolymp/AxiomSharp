using System.Buffers;
using System.Numerics;

namespace AxiomSharp.AlgebraicStructures;

/// <summary>How the encoder ends a message.</summary>
public enum TrellisTermination
{
    /// <summary>As many zeros as the memory are appended, so the encoder ends in state $0$.</summary>
    ZeroTail = 0,

    /// <summary>The encoder stops after the last message bit in whatever state it is.</summary>
    Truncated,
}

/// <summary>A branch of the state diagram.</summary>
/// <param name="From">The state before; bit $m-k$ is the input of $k$ steps ago.</param>
/// <param name="Input">The input bit.</param>
/// <param name="Output">The output bits, one per generator.</param>
/// <param name="To">The state after.</param>
public sealed partial record TrellisBranch(int From, int Input, ImmutableArray<int> Output, int To)
{
    /// <summary>The number of ones in the output.</summary>
    public int Weight => Output.Sum();
}

/// <summary>
/// The weight enumerator $T(W)=\sum_d a_dW^d=P(W)/Q(W)$ of a convolutional code: $a_d$ counts the paths of output weight
/// $d$ that leave state $0$ and return to it for the first time.
/// </summary>
/// <param name="Numerator">The coefficients of $P$, constant term first.</param>
/// <param name="Denominator">The coefficients of $Q$, constant term first; $Q(0)=1$.</param>
/// <param name="Variable">The letter $W$.</param>
public sealed partial record WeightTransfer(ImmutableArray<BigInteger> Numerator, ImmutableArray<BigInteger> Denominator, VariableExpression Variable)
{
    /// <summary>The rational function as an expression in <see cref="Variable"/>.</summary>
    public Expression Value => (Polynomial(Numerator) / Polynomial(Denominator)).Simplify();

    /// <summary>The numbers $a_0,\dots,a_{\text{upTo}}$ from the recurrence that the denominator gives.</summary>
    public ImmutableArray<BigInteger> Spectrum(int upTo)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(upTo);
        var a = new BigInteger[upTo + 1];
        for (int d = 0; d <= upTo; d++)
        {
            var value = d < Numerator.Length ? Numerator[d] : BigInteger.Zero;
            for (int k = 1; k < Denominator.Length && k <= d; k++)
            {
                value -= Denominator[k] * a[d - k];
            }

            a[d] = value;
        }

        return [.. a];
    }

    private Expression Polynomial(ImmutableArray<BigInteger> coefficients)
    {
        Expression sum = Expression.Constant(0);
        for (int k = 0; k < coefficients.Length; k++)
        {
            if (!coefficients[k].IsZero)
            {
                sum += Expression.Constant(new Rational(coefficients[k])) * Expression.Pow(Variable, Expression.Constant(k));
            }
        }

        return sum.Simplify();
    }
}

/// <summary>A path through the trellis found by the Viterbi algorithm, with all surviving paths.</summary>
/// <typeparam name="T">The type of the metric.</typeparam>
public sealed class TrellisDecoding<T>
{
    private readonly int _memory;

    internal TrellisDecoding(byte[] decisions, int memory, ImmutableArray<int> message, ImmutableArray<int> codeword, ImmutableArray<int> states, T metric, bool isUnique)
    {
        Decisions = decisions;
        _memory = memory;
        Message = message;
        Codeword = codeword;
        States = states;
        Metric = metric;
        IsUnique = isUnique;
    }

    // the predecessor chosen for every step and state
    internal byte[] Decisions { get; }

    /// <summary>The decoded message, without the tail.</summary>
    public ImmutableArray<int> Message { get; }

    /// <summary>The code word of the chosen path, with the tail.</summary>
    public ImmutableArray<int> Codeword { get; }

    /// <summary>The states of the chosen path, beginning with $0$.</summary>
    public ImmutableArray<int> States { get; }

    /// <summary>
    /// For hard decisions the number of received bits that differ from the code word; for soft values the correlation
    /// $\sum_i(1-2c_i)r_i$, the largest of all code words.
    /// </summary>
    public T Metric { get; }

    /// <summary>Whether no other path has the same metric.</summary>
    public bool IsUnique { get; }

    /// <summary>The number of trellis steps.</summary>
    public int Steps => States.Length - 1;

    /// <summary>The surviving path into a state after a number of steps, as a list of states from $0$.</summary>
    /// <exception cref="ArgumentException">No path reaches the state after so few steps.</exception>
    public ImmutableArray<int> Survivor(int step, int state)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(step);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(step, Steps);
        int count = 1 << _memory;
        ArgumentOutOfRangeException.ThrowIfNegative(state);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(state, count);
        if (step < _memory && (state & ((1 << (_memory - step)) - 1)) != 0)
        {
            throw new ArgumentException($"No path reaches state {state} after {step} steps.", nameof(state));
        }

        var path = new int[step + 1];
        path[step] = state;
        for (int t = step - 1; t >= 0; t--)
        {
            path[t] = ((path[t + 1] << 1) & (count - 1)) | Decisions[(long)t * count + path[t + 1]] & 1;
        }

        return [.. path];
    }

    /// <summary>The message and the metric.</summary>
    public override string ToString() => $"{string.Concat(Message)} (metric {Metric})";
}

/// <summary>
/// A feedforward convolutional code of rate $1/n$ over $\mathrm{GF}(2)$ with generator polynomials $g_1,\dots,g_n$ in the
/// delay $D$: output $j$ at time $t$ is $\sum_k g_{j,k}u_{t-k}$. The memory $m$ is the largest degree; the state holds the
/// last $m$ inputs, bit $m-k$ being $u_{t-k}$.
/// </summary>
public sealed class ConvolutionalCode
{
    /// <summary>The largest memory.</summary>
    public const int MaxMemory = 16;

    /// <summary>The largest number of generators.</summary>
    public const int MaxOutputs = 8;

    /// <summary>The largest product of states and generators for which the transfer function is computed.</summary>
    public const int TransferLimit = 512;

    private readonly int[] _masks;
    private readonly byte[] _outputs;

    /// <summary>A code from generator polynomials over $\mathrm{GF}(2)$ in the delay.</summary>
    /// <exception cref="ArgumentException">A coefficient is not $0$ or $1$, all polynomials are constant, or there are too many.</exception>
    public ConvolutionalCode(params ReadOnlySpan<Polynomial<int>> generators)
    {
        if (generators.Length is < 1 or > MaxOutputs)
        {
            throw new ArgumentException($"A code has 1 to {MaxOutputs} generators.", nameof(generators));
        }

        foreach (var g in generators)
        {
            ArgumentNullException.ThrowIfNull(g, nameof(generators));
            if (g.Domain.Characteristic != 2 || g.Coefficients.Any(c => c is not (0 or 1)))
            {
                throw new ArgumentException($"{g} is not a polynomial over GF(2).", nameof(generators));
            }
        }

        Generators = [.. generators];
        int memory = 0;
        foreach (var g in generators)
        {
            memory = Math.Max(memory, g.Degree);
        }

        if (memory is < 1 or > MaxMemory)
        {
            throw new ArgumentException($"The memory (the largest degree) lies in 1..{MaxMemory}.", nameof(generators));
        }

        Memory = memory;
        _masks = new int[generators.Length];
        for (int j = 0; j < generators.Length; j++)
        {
            var coefficients = generators[j].Coefficients;
            for (int k = 0; k < coefficients.Length; k++)
            {
                if (coefficients[k] == 1)
                {
                    _masks[j] |= 1 << (memory - k);
                }
            }
        }

        // output pattern of every register content, bit j for generator j
        _outputs = new byte[2 << memory];
        for (int r = 0; r < _outputs.Length; r++)
        {
            for (int j = 0; j < _masks.Length; j++)
            {
                _outputs[r] |= (byte)((BitOperations.PopCount((uint)(r & _masks[j])) & 1) << j);
            }
        }
    }

    /// <summary>
    /// A code from the delays of every generator: <c>ConvolutionalCode.Of([0, 1, 2], [0, 2])</c> has
    /// $g_1=1+D+D^2$ and $g_2=1+D^2$.
    /// </summary>
    public static ConvolutionalCode Of(params ReadOnlySpan<int[]> delays)
    {
        var ring = new PolynomialRing<int>(new FiniteField(2), "D");
        var generators = new Polynomial<int>[delays.Length];
        for (int j = 0; j < delays.Length; j++)
        {
            ArgumentNullException.ThrowIfNull(delays[j], nameof(delays));
            var coefficients = new int[MaxMemory + 1];
            foreach (var k in delays[j])
            {
                if (k is < 0 or > MaxMemory)
                {
                    throw new ArgumentOutOfRangeException(nameof(delays), k, $"A delay lies in 0..{MaxMemory}.");
                }

                coefficients[k] ^= 1;
            }

            generators[j] = ring.Create(coefficients);
        }

        return new ConvolutionalCode(generators);
    }

    /// <summary>The generator polynomials.</summary>
    public ImmutableArray<Polynomial<int>> Generators { get; }

    /// <summary>The memory $m$.</summary>
    public int Memory { get; }

    /// <summary>The number $n$ of output bits per input bit.</summary>
    public int Outputs => Generators.Length;

    /// <summary>The number of states $2^m$.</summary>
    public int States => 1 << Memory;

    /// <summary>The greatest common divisor of the generators.</summary>
    public Polynomial<int> CommonDivisor
    {
        get
        {
            var ring = new PolynomialRing<int>(new FiniteField(2), "D");
            var gcd = ring.Create(Generators[0].Coefficients);
            foreach (var g in Generators.Skip(1))
            {
                gcd = ring.Gcd(gcd, ring.Create(g.Coefficients));
            }

            return gcd;
        }
    }

    /// <summary>
    /// Whether infinitely many input errors can come from finitely many channel errors. This happens exactly if the
    /// greatest common divisor of the generators is not a power of $D$ (equivalently the state diagram has a cycle of
    /// weight $0$ besides the zero loop).
    /// </summary>
    public bool IsCatastrophic => CommonDivisor.Coefficients.Count(c => c != 0) != 1;

    /// <summary>The state diagram: two branches from every state.</summary>
    public ImmutableArray<TrellisBranch> StateDiagram()
    {
        var branches = ImmutableArray.CreateBuilder<TrellisBranch>(2 * States);
        for (int s = 0; s < States; s++)
        {
            for (int u = 0; u < 2; u++)
            {
                branches.Add(Branch(s, u));
            }
        }

        return branches.ToImmutable();
    }

    /// <summary>The branch that leaves a state with an input bit.</summary>
    public TrellisBranch Branch(int state, int input)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(state);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(state, States);
        CheckBit(input, nameof(input));
        int r = (input << Memory) | state;
        var output = new int[Outputs];
        for (int j = 0; j < output.Length; j++)
        {
            output[j] = (_outputs[r] >> j) & 1;
        }

        return new TrellisBranch(state, input, [.. output], r >> 1);
    }

    /// <summary>The code bits of a message, $n$ per step.</summary>
    public ImmutableArray<int> Encode(ReadOnlySpan<int> message, TrellisTermination termination = TrellisTermination.ZeroTail)
    {
        int steps = message.Length + Tail(termination);
        var code = new int[steps * Outputs];
        int state = 0;
        for (int t = 0; t < steps; t++)
        {
            int u = t < message.Length ? message[t] : 0;
            CheckBit(u, nameof(message));
            int r = (u << Memory) | state;
            for (int j = 0; j < Outputs; j++)
            {
                code[t * Outputs + j] = (_outputs[r] >> j) & 1;
            }

            state = r >> 1;
        }

        return System.Runtime.InteropServices.ImmutableCollectionsMarshal.AsImmutableArray(code);
    }

    /// <summary>
    /// The smallest weight of a path that leaves state $0$ and returns to it, found by a shortest path search. For codes
    /// that are not catastrophic this is the smallest distance of two code words.
    /// </summary>
    public int FreeDistance
    {
        get
        {
            var best = new int[States];
            Array.Fill(best, int.MaxValue);
            var queue = new PriorityQueue<int, int>();
            var first = Branch(0, 1);
            best[first.To] = first.Weight;
            queue.Enqueue(first.To, first.Weight);
            while (queue.TryDequeue(out var state, out var weight))
            {
                if (state == 0)
                {
                    return weight;
                }

                if (weight > best[state])
                {
                    continue;
                }

                for (int u = 0; u < 2; u++)
                {
                    int r = (u << Memory) | state;
                    int next = weight + BitOperations.PopCount(_outputs[r]);
                    if (next < best[r >> 1])
                    {
                        best[r >> 1] = next;
                        queue.Enqueue(r >> 1, next);
                    }
                }
            }

            // state 0 is reached from every state by zeros
            throw new InvalidOperationException("No path returns to state 0.");
        }
    }

    /// <summary>
    /// The numbers $a_0,\dots,a_{\text{upTo}}$ of first-return paths by weight, by counting the paths weight by weight.
    /// </summary>
    /// <exception cref="InvalidOperationException">The code is catastrophic: there are infinitely many paths of one weight.</exception>
    public ImmutableArray<BigInteger> WeightSpectrum(int upTo)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(upTo);
        var order = ZeroOrder();
        int n = Outputs;
        // counts[d % (n + 1), state]: partial paths of weight d that are now in the state
        var counts = new BigInteger[n + 1][];
        for (int i = 0; i < counts.Length; i++)
        {
            counts[i] = new BigInteger[States];
        }

        var spectrum = new BigInteger[upTo + 1];
        var first = Branch(0, 1);
        if (first.To == 0)
        {
            if (first.Weight <= upTo)
            {
                spectrum[first.Weight] += 1;
            }
        }
        else
        {
            counts[first.Weight % (n + 1)][first.To] = 1;
        }

        for (int d = 0; d <= upTo; d++)
        {
            var current = counts[d % (n + 1)];
            foreach (var state in order)
            {
                var count = current[state];
                if (count.IsZero)
                {
                    continue;
                }

                for (int u = 0; u < 2; u++)
                {
                    int r = (u << Memory) | state;
                    int next = d + BitOperations.PopCount(_outputs[r]);
                    if (next > upTo)
                    {
                        continue;
                    }

                    if (r >> 1 == 0)
                    {
                        spectrum[next] += count;
                    }
                    else
                    {
                        counts[next % (n + 1)][r >> 1] += count;
                    }
                }
            }

            Array.Clear(current);
        }

        return [.. spectrum];
    }

    // the nonzero states ordered so that every branch of weight 0 goes forward
    private int[] ZeroOrder()
    {
        var incoming = new int[States];
        for (int s = 1; s < States; s++)
        {
            for (int u = 0; u < 2; u++)
            {
                int r = (u << Memory) | s;
                if (_outputs[r] == 0 && r >> 1 != 0)
                {
                    incoming[r >> 1]++;
                }
            }
        }

        var order = new List<int>(States);
        for (int s = 1; s < States; s++)
        {
            if (incoming[s] == 0)
            {
                order.Add(s);
            }
        }

        for (int i = 0; i < order.Count; i++)
        {
            for (int u = 0; u < 2; u++)
            {
                int r = (u << Memory) | order[i];
                if (_outputs[r] == 0 && r >> 1 != 0 && --incoming[r >> 1] == 0)
                {
                    order.Add(r >> 1);
                }
            }
        }

        return order.Count == States - 1
            ? [.. order]
            : throw new InvalidOperationException($"The code with the generators {string.Join(", ", Generators)} is catastrophic: a cycle of weight 0 gives infinitely many paths of one weight.");
    }

    /// <summary>
    /// The weight enumerator as an exact rational function. Numerator and denominator have degrees at most
    /// $M=2^m n$, so the sequence of the $a_d$ obeys a recurrence of order at most $M+1$, which $2M+2$ terms determine
    /// (Berlekamp-Massey); the fraction comes out in lowest terms.
    /// </summary>
    /// <exception cref="InvalidOperationException">The code is catastrophic, or larger than <see cref="TransferLimit"/>.</exception>
    public WeightTransfer TransferFunction(VariableExpression? variable = null)
    {
        int bound = States * Outputs;
        if (bound > TransferLimit)
        {
            throw new InvalidOperationException($"The transfer function is computed up to states times generators = {TransferLimit}.");
        }

        var a = WeightSpectrum(2 * bound + 1);
        var connection = BerlekampMassey(a);
        var denominator = new BigInteger[connection.Count];
        for (int k = 0; k < denominator.Length; k++)
        {
            denominator[k] = connection[k].IsInteger
                ? connection[k].Numerator
                : throw new InvalidOperationException("The denominator is not integral.");
        }

        var numerator = new BigInteger[bound + 1];
        for (int d = 0; d <= bound; d++)
        {
            for (int k = 0; k < denominator.Length && k <= d; k++)
            {
                numerator[d] += denominator[k] * a[d - k];
            }
        }

        return new WeightTransfer(Trim(numerator), Trim(denominator), variable ?? Expression.Variable("W"));
    }

    private static ImmutableArray<BigInteger> Trim(BigInteger[] c)
    {
        int length = c.Length;
        while (length > 1 && c[length - 1].IsZero)
        {
            length--;
        }

        return [.. c.AsSpan(0, length)];
    }

    private static List<Rational> BerlekampMassey(ImmutableArray<BigInteger> a)
    {
        var current = new List<Rational> { Rational.One };
        var previous = new List<Rational> { Rational.One };
        int length = 0, shift = 1;
        var last = Rational.One;
        for (int i = 0; i < a.Length; i++)
        {
            Rational discrepancy = new(a[i]);
            for (int k = 1; k <= length && k < current.Count; k++)
            {
                if (!current[k].IsZero)
                {
                    discrepancy += current[k] * new Rational(a[i - k]);
                }
            }

            if (discrepancy.IsZero)
            {
                shift++;
                continue;
            }

            var old = new List<Rational>(current);
            var factor = discrepancy / last;
            while (current.Count < previous.Count + shift)
            {
                current.Add(Rational.Zero);
            }

            for (int k = 0; k < previous.Count; k++)
            {
                current[k + shift] -= factor * previous[k];
            }

            if (2 * length <= i)
            {
                length = i + 1 - length;
                previous = old;
                last = discrepancy;
                shift = 1;
            }
            else
            {
                shift++;
            }
        }

        return current;
    }

    /// <summary>Maximum likelihood decoding of hard decisions: a code word nearest to the received bits (Viterbi).</summary>
    /// <exception cref="ArgumentException">The length does not fit the code and the termination, or a value is not a bit.</exception>
    public TrellisDecoding<int> Decode(ReadOnlySpan<int> received, TrellisTermination termination = TrellisTermination.ZeroTail)
    {
        var soft = new int[received.Length];
        for (int i = 0; i < soft.Length; i++)
        {
            CheckBit(received[i], nameof(received));
            soft[i] = 1 - 2 * received[i];
        }

        var path = DecodeSoft<int>(soft, termination);
        int distance = 0;
        for (int i = 0; i < received.Length; i++)
        {
            distance += received[i] ^ path.Codeword[i];
        }

        return new TrellisDecoding<int>(path.Decisions, Memory, path.Message, path.Codeword, path.States, distance, path.IsUnique);
    }

    /// <summary>
    /// Soft decision decoding: one value per code bit, positive for a likely $0$ and negative for a likely $1$ (a
    /// log-likelihood ratio, or the received BPSK value over Gaussian noise). The path of the largest correlation
    /// $\sum_i(1-2c_i)r_i$ is the most likely code word.
    /// </summary>
    public TrellisDecoding<T> DecodeSoft<T>(ReadOnlySpan<T> soft, TrellisTermination termination = TrellisTermination.ZeroTail)
        where T : INumber<T>
    {
        int steps = CheckLength(soft.Length, termination);
        int count = States;
        var decisions = new byte[(long)steps * count];
        var states = new int[steps + 1];
        var (metric, unique) = Run(soft, termination, decisions, states);
        var message = new int[steps - Tail(termination)];
        for (int t = 0; t < message.Length; t++)
        {
            message[t] = states[t + 1] >> (Memory - 1);
        }

        var codeword = new int[steps * Outputs];
        for (int t = 0; t < steps; t++)
        {
            int r = ((states[t + 1] >> (Memory - 1)) << Memory) | states[t];
            for (int j = 0; j < Outputs; j++)
            {
                codeword[t * Outputs + j] = (_outputs[r] >> j) & 1;
            }
        }

        return new TrellisDecoding<T>(decisions, Memory, [.. message], [.. codeword], [.. states], metric, unique);
    }

    /// <summary>
    /// Soft decision decoding into a buffer without allocations (the working arrays are pooled). Returns the number of
    /// message bits written.
    /// </summary>
    public int DecodeSoft<T>(ReadOnlySpan<T> soft, Span<int> message, TrellisTermination termination = TrellisTermination.ZeroTail)
        where T : INumber<T>
    {
        int steps = CheckLength(soft.Length, termination);
        int length = steps - Tail(termination);
        if (message.Length < length)
        {
            throw new ArgumentException($"The buffer needs {length} places.", nameof(message));
        }

        var decisions = ArrayPool<byte>.Shared.Rent(checked(steps * States));
        var states = ArrayPool<int>.Shared.Rent(steps + 1);
        try
        {
            Run(soft, termination, decisions, states);
            for (int t = 0; t < length; t++)
            {
                message[t] = states[t + 1] >> (Memory - 1);
            }

            return length;
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(decisions);
            ArrayPool<int>.Shared.Return(states);
        }
    }

    // add, compare, select: the metric is the correlation, kept as the sum over the ones of the code word, which is minimised
    private (T Metric, bool IsUnique) Run<T>(ReadOnlySpan<T> soft, TrellisTermination termination, Span<byte> decisions, Span<int> path)
        where T : INumber<T>
    {
        int count = States, mask = count - 1, n = Outputs, m = Memory;
        int steps = soft.Length / n;
        var pool = ArrayPool<T>.Shared;
        var old = pool.Rent(count);
        var next = pool.Rent(count);
        var branch = pool.Rent(1 << n);
        var ties = ArrayPool<bool>.Shared.Rent(2 * count);
        try
        {
            old[0] = T.Zero;
            var oldTies = ties.AsSpan(0, count);
            var newTies = ties.AsSpan(count, count);
            oldTies.Clear();
            var total = T.Zero;
            for (int t = 0; t < steps; t++)
            {
                branch[0] = T.Zero;
                for (int p = 1; p < 1 << n; p++)
                {
                    int j = BitOperations.TrailingZeroCount(p);
                    branch[p] = branch[p & (p - 1)] + soft[t * n + j];
                }

                for (int j = 0; j < n; j++)
                {
                    total += soft[t * n + j];
                }

                var row = decisions.Slice(t * count, count);
                // before step t a state is reached only if its lowest m - t bits are zero
                int unreached = t < m ? (1 << (m - t)) - 1 : 0;
                for (int s = 0; s < count; s++)
                {
                    if (t + 1 < m && (s & ((1 << (m - t - 1)) - 1)) != 0)
                    {
                        row[s] = 0;
                        continue;
                    }

                    int input = s >> (m - 1);
                    int low = (s << 1) & mask;
                    int chosen = 0;
                    bool tie;
                    var best = old[low] + branch[_outputs[(input << m) | low]];
                    tie = oldTies[low];
                    if (((low | 1) & unreached) == 0)
                    {
                        var other = old[low | 1] + branch[_outputs[(input << m) | low | 1]];
                        if (other < best)
                        {
                            best = other;
                            chosen = 1;
                            tie = oldTies[low | 1];
                        }
                        else if (other == best)
                        {
                            tie = true;
                        }
                    }

                    next[s] = best;
                    row[s] = (byte)chosen;
                    newTies[s] = tie;
                }

                (old, next) = (next, old);
                var swap = oldTies;
                oldTies = newTies;
                newTies = swap;
            }

            int end = 0;
            bool unique = !oldTies[0];
            if (termination == TrellisTermination.Truncated)
            {
                for (int s = 1; s < count; s++)
                {
                    if (steps < m && (s & ((1 << (m - steps)) - 1)) != 0)
                    {
                        continue;
                    }

                    if (old[s] < old[end])
                    {
                        end = s;
                        unique = !oldTies[s];
                    }
                    else if (old[s] == old[end])
                    {
                        unique = false;
                    }
                }
            }

            var metric = total - old[end] - old[end];
            path[steps] = end;
            for (int t = steps - 1; t >= 0; t--)
            {
                path[t] = ((path[t + 1] << 1) & mask) | decisions[t * count + path[t + 1]];
            }

            return (metric, unique);
        }
        finally
        {
            bool references = System.Runtime.CompilerServices.RuntimeHelpers.IsReferenceOrContainsReferences<T>();
            pool.Return(old, references);
            pool.Return(next, references);
            pool.Return(branch, references);
            ArrayPool<bool>.Shared.Return(ties);
        }
    }

    private int Tail(TrellisTermination termination) => termination switch
    {
        TrellisTermination.ZeroTail => Memory,
        TrellisTermination.Truncated => 0,
        _ => throw new ArgumentOutOfRangeException(nameof(termination), termination, "Unknown termination."),
    };

    private int CheckLength(int length, TrellisTermination termination)
    {
        int tail = Tail(termination);
        if (length % Outputs != 0 || length / Outputs < tail)
        {
            throw new ArgumentException($"{length} values do not fit a code of rate 1/{Outputs} with {tail} tail steps.", nameof(length));
        }

        return length / Outputs;
    }

    private static void CheckBit(int bit, string name)
    {
        if ((uint)bit > 1)
        {
            throw new ArgumentOutOfRangeException(name, bit, "A bit is 0 or 1.");
        }
    }

    /// <summary>The rate and the generators.</summary>
    public override string ToString() => $"rate 1/{Outputs} convolutional code ({string.Join(", ", Generators)})";
}
