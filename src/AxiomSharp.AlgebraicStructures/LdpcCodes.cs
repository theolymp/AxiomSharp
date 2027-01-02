using System.Buffers;
using System.Numerics;

namespace AxiomSharp.AlgebraicStructures;

/// <summary>The outcome of an iterative decoder.</summary>
public enum LdpcStatus
{
    /// <summary>No code word was found within the iteration limit.</summary>
    NotConverged = 0,

    /// <summary>All checks are satisfied; the word is a code word (not necessarily the one that was sent).</summary>
    Decoded,
}

/// <summary>The result of an iterative decoder.</summary>
/// <param name="Status">Whether all checks are satisfied.</param>
/// <param name="Word">The last hard decision.</param>
/// <param name="Iterations">The number of iterations that were run.</param>
public sealed partial record LdpcDecoding(LdpcStatus Status, ImmutableArray<int> Word, int Iterations);

/// <summary>
/// A binary code given by a sparse parity check matrix $H$: every check names the bits that must have even parity. The
/// Tanner graph joins each check to its bits. Rank, dimension and rate are exact, found by elimination over
/// $\mathrm{GF}(2)$.
/// </summary>
public sealed class LdpcCode
{
    /// <summary>The largest code length.</summary>
    public const int MaxLength = 1 << 14;

    private const double Clip = 30;

    // the edges are numbered check by check; for every bit its edges are listed in _bitEdges
    private readonly int[] _checkStart;
    private readonly int[] _edgeBit;
    private readonly int[] _bitStart;
    private readonly int[] _bitEdges;
    private readonly int[] _edgeCheck;
    private ulong[][]? _reduced;
    private int[]? _pivots;

    private LdpcCode(int length, ImmutableArray<ImmutableArray<int>> checks)
    {
        Length = length;
        Checks = checks;
        _checkStart = new int[checks.Length + 1];
        for (int c = 0; c < checks.Length; c++)
        {
            _checkStart[c + 1] = _checkStart[c] + checks[c].Length;
        }

        _edgeBit = new int[_checkStart[^1]];
        _edgeCheck = new int[_edgeBit.Length];
        _bitStart = new int[length + 1];
        for (int c = 0; c < checks.Length; c++)
        {
            for (int k = 0; k < checks[c].Length; k++)
            {
                _edgeBit[_checkStart[c] + k] = checks[c][k];
                _edgeCheck[_checkStart[c] + k] = c;
                _bitStart[checks[c][k] + 1]++;
            }
        }

        for (int b = 0; b < length; b++)
        {
            _bitStart[b + 1] += _bitStart[b];
        }

        _bitEdges = new int[_edgeBit.Length];
        var filled = new int[length];
        for (int e = 0; e < _edgeBit.Length; e++)
        {
            int b = _edgeBit[e];
            _bitEdges[_bitStart[b] + filled[b]++] = e;
        }
    }

    /// <summary>A code of a given length from the bit positions of every check, <c>LdpcCode.FromChecks(4, [0, 1], [1, 2, 3])</c>.</summary>
    /// <exception cref="ArgumentException">A check is empty, repeats a position or names one outside the code.</exception>
    public static LdpcCode FromChecks(int length, params ReadOnlySpan<int[]> checks)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(length, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(length, MaxLength);
        if (checks.Length == 0)
        {
            throw new ArgumentException("A code needs at least one check.", nameof(checks));
        }

        var list = ImmutableArray.CreateBuilder<ImmutableArray<int>>(checks.Length);
        for (int c = 0; c < checks.Length; c++)
        {
            ArgumentNullException.ThrowIfNull(checks[c], nameof(checks));
            var row = checks[c].Order().ToImmutableArray();
            if (row.Length == 0 || row[0] < 0 || row[^1] >= length || row.Distinct().Count() != row.Length)
            {
                throw new ArgumentException($"Check {c} needs distinct positions in 0..{length - 1}.", nameof(checks));
            }

            list.Add(row);
        }

        return new LdpcCode(length, list.MoveToImmutable());
    }

    /// <summary>
    /// The array code of a prime $p$: $H$ has $j\times k$ blocks of size $p$, block $(a,b)$ being the identity shifted by
    /// $ab$. Length $pk$, every bit lies in $j$ checks, every check has $k$ bits. Two checks share at most one bit, since
    /// $(a-a')(b-b')\not\equiv0 \pmod p$, so the Tanner graph has no cycles of length $4$.
    /// </summary>
    public static LdpcCode ArrayCode(int prime, int columnWeight, int rowWeight)
    {
        if (prime < 2 || prime > MaxLength || Enumerable.Range(2, Math.Max(0, (int)Math.Sqrt(prime) - 1)).Any(d => prime % d == 0))
        {
            throw new ArgumentException($"{prime} is not a prime up to {MaxLength}.", nameof(prime));
        }

        ArgumentOutOfRangeException.ThrowIfLessThan(columnWeight, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(columnWeight, prime);
        ArgumentOutOfRangeException.ThrowIfLessThan(rowWeight, columnWeight);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(rowWeight, prime);
        var checks = new int[columnWeight * prime][];
        for (int a = 0; a < columnWeight; a++)
        {
            for (int r = 0; r < prime; r++)
            {
                var row = new int[rowWeight];
                for (int b = 0; b < rowWeight; b++)
                {
                    row[b] = b * prime + (int)((r + (long)a * b) % prime);
                }

                checks[a * prime + r] = row;
            }
        }

        return FromChecks(checked(prime * rowWeight), checks);
    }

    /// <summary>The code length $n$.</summary>
    public int Length { get; }

    /// <summary>The checks, each one the sorted positions of its bits (the Tanner graph seen from the checks).</summary>
    public ImmutableArray<ImmutableArray<int>> Checks { get; }

    /// <summary>The checks a bit takes part in (the Tanner graph seen from the bits).</summary>
    public ImmutableArray<int> ChecksOf(int bit)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(bit);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(bit, Length);
        var checks = new int[_bitStart[bit + 1] - _bitStart[bit]];
        for (int i = 0; i < checks.Length; i++)
        {
            checks[i] = _edgeCheck[_bitEdges[_bitStart[bit] + i]];
        }

        return [.. checks];
    }

    /// <summary>The rank of $H$ over $\mathrm{GF}(2)$.</summary>
    public int Rank => Reduce().Pivots.Length;

    /// <summary>The dimension $n-\operatorname{rank}H$.</summary>
    public int Dimension => Length - Rank;

    /// <summary>The rate $k/n$.</summary>
    public Rational Rate => new(Dimension, Length);

    /// <summary>The length of the shortest cycle of the Tanner graph; null if the graph has no cycle.</summary>
    public int? Girth
    {
        get
        {
            // breadth first search from every bit node; nodes: bits first, then checks
            int nodes = Length + Checks.Length;
            var distance = new int[nodes];
            var via = new int[nodes];
            var queue = new int[nodes];
            int best = int.MaxValue;
            for (int root = 0; root < Length && best > 4; root++)
            {
                Array.Fill(distance, -1);
                distance[root] = 0;
                via[root] = -1;
                queue[0] = root;
                for (int head = 0, tail = 1; head < tail; head++)
                {
                    int u = queue[head];
                    if (2 * distance[u] + 1 >= best)
                    {
                        break;
                    }

                    bool isBit = u < Length;
                    int from = isBit ? _bitStart[u] : _checkStart[u - Length];
                    int to = isBit ? _bitStart[u + 1] : _checkStart[u - Length + 1];
                    for (int i = from; i < to; i++)
                    {
                        int e = isBit ? _bitEdges[i] : i;
                        if (e == via[u])
                        {
                            continue;
                        }

                        int v = isBit ? Length + _edgeCheck[e] : _edgeBit[e];
                        if (distance[v] < 0)
                        {
                            distance[v] = distance[u] + 1;
                            via[v] = e;
                            queue[tail++] = v;
                        }
                        else
                        {
                            best = Math.Min(best, distance[u] + distance[v] + 1);
                        }
                    }
                }
            }

            return best == int.MaxValue ? null : best;
        }
    }

    /// <summary>The parities of all checks; all zero exactly for code words.</summary>
    public ImmutableArray<int> Syndrome(ReadOnlySpan<int> word)
    {
        CheckWord(word);
        var syndrome = new int[Checks.Length];
        for (int e = 0; e < _edgeBit.Length; e++)
        {
            syndrome[_edgeCheck[e]] ^= word[_edgeBit[e]];
        }

        return [.. syndrome];
    }

    /// <summary>Whether the word satisfies all checks.</summary>
    public bool Contains(ReadOnlySpan<int> word)
    {
        CheckWord(word);
        return Satisfied(word);
    }

    /// <summary>The positions that carry the message in <see cref="Encode"/>.</summary>
    public ImmutableArray<int> MessagePositions
    {
        get
        {
            var pivots = Reduce().Pivots.ToHashSet();
            return [.. Enumerable.Range(0, Length).Where(i => !pivots.Contains(i))];
        }
    }

    /// <summary>The code word whose <see cref="MessagePositions"/> hold the message.</summary>
    public ImmutableArray<int> Encode(ReadOnlySpan<int> message)
    {
        var positions = MessagePositions;
        if (message.Length != positions.Length)
        {
            throw new ArgumentException($"The message has {positions.Length} bits.", nameof(message));
        }

        var word = new int[Length];
        var bits = new ulong[(Length + 63) / 64];
        for (int i = 0; i < message.Length; i++)
        {
            CheckBit(message[i]);
            word[positions[i]] = message[i];
            bits[positions[i] / 64] |= (ulong)message[i] << (positions[i] % 64);
        }

        var (rows, pivots) = Reduce();
        for (int r = 0; r < pivots.Length; r++)
        {
            int ones = 0;
            for (int w = 0; w < bits.Length; w++)
            {
                ones += BitOperations.PopCount(rows[r][w] & bits[w]);
            }

            word[pivots[r]] = ones & 1;
        }

        return [.. word];
    }

    /// <summary>The same code as a <see cref="LinearCode{T}"/> over $\mathrm{GF}(2)$, for weights and minimum distance.</summary>
    public LinearCode<int> ToLinearCode()
    {
        var rows = new int[Checks.Length][];
        for (int c = 0; c < rows.Length; c++)
        {
            rows[c] = new int[Length];
            foreach (var b in Checks[c])
            {
                rows[c][b] = 1;
            }
        }

        return LinearCode<int>.FromParityCheck(new FiniteField(2), rows);
    }

    /// <summary>
    /// Bit flipping: in every iteration the bits that take part in the largest number of unsatisfied checks are flipped.
    /// </summary>
    public LdpcDecoding BitFlip(ReadOnlySpan<int> received, int maxIterations = 50)
    {
        CheckWord(received);
        ArgumentOutOfRangeException.ThrowIfNegative(maxIterations);
        var word = received.ToArray();
        var unsatisfied = new int[Length];
        var parity = new int[Checks.Length];
        for (int iteration = 0; ; iteration++)
        {
            Array.Clear(parity);
            for (int e = 0; e < _edgeBit.Length; e++)
            {
                parity[_edgeCheck[e]] ^= word[_edgeBit[e]];
            }

            Array.Clear(unsatisfied);
            int most = 0;
            for (int e = 0; e < _edgeBit.Length; e++)
            {
                most = Math.Max(most, unsatisfied[_edgeBit[e]] += parity[_edgeCheck[e]]);
            }

            if (most == 0 || iteration == maxIterations)
            {
                return new LdpcDecoding(most == 0 ? LdpcStatus.Decoded : LdpcStatus.NotConverged, [.. word], iteration);
            }

            for (int b = 0; b < Length; b++)
            {
                if (unsatisfied[b] == most)
                {
                    word[b] ^= 1;
                }
            }
        }
    }

    /// <summary>
    /// Sum-product decoding (belief propagation) of log-likelihood ratios $\ln\frac{P(0)}{P(1)}$, one per bit, in binary
    /// floating point. Messages are limited to $\pm30$. Exact on a Tanner graph without cycles, otherwise a heuristic.
    /// </summary>
    public LdpcDecoding SumProduct(ReadOnlySpan<double> likelihoods, int maxIterations = 50)
    {
        var word = new int[Length];
        var status = SumProduct(likelihoods, word, out int iterations, maxIterations);
        return new LdpcDecoding(status, [.. word], iterations);
    }

    /// <summary>Sum-product decoding of exact log-likelihood ratios (converted to floating point).</summary>
    public LdpcDecoding SumProduct(ReadOnlySpan<Rational> likelihoods, int maxIterations = 50)
    {
        var values = new double[likelihoods.Length];
        for (int i = 0; i < values.Length; i++)
        {
            values[i] = likelihoods[i].ToDouble();
        }

        return SumProduct(values, maxIterations);
    }

    /// <summary>Sum-product decoding of the output of a binary symmetric channel with crossover probability $p\in(0,1/2)$.</summary>
    public LdpcDecoding SumProduct(ReadOnlySpan<int> received, Rational crossover, int maxIterations = 50)
    {
        CheckWord(received);
        if (!crossover.IsPositive || crossover >= Rational.Half)
        {
            throw new ArgumentOutOfRangeException(nameof(crossover), crossover, "The crossover probability lies in (0, 1/2).");
        }

        double ratio = Math.Log(((1 - crossover) / crossover).ToDouble());
        var values = new double[Length];
        for (int i = 0; i < values.Length; i++)
        {
            values[i] = received[i] == 0 ? ratio : -ratio;
        }

        return SumProduct(values, maxIterations);
    }

    /// <summary>Sum-product decoding into a buffer without allocations (the working arrays are pooled).</summary>
    public LdpcStatus SumProduct(ReadOnlySpan<double> likelihoods, Span<int> word, out int iterations, int maxIterations = 50)
    {
        if (likelihoods.Length != Length || word.Length != Length)
        {
            throw new ArgumentException($"The code has length {Length}.", nameof(likelihoods));
        }

        ArgumentOutOfRangeException.ThrowIfNegative(maxIterations);
        foreach (var x in likelihoods)
        {
            if (double.IsNaN(x))
            {
                throw new ArgumentException("A likelihood ratio is not a number.", nameof(likelihoods));
            }
        }

        int edges = _edgeBit.Length;
        var buffer = ArrayPool<double>.Shared.Rent(2 * edges);
        try
        {
            var toCheck = buffer.AsSpan(0, edges);
            var toBit = buffer.AsSpan(edges, edges);
            for (int e = 0; e < edges; e++)
            {
                toCheck[e] = Math.Clamp(likelihoods[_edgeBit[e]], -Clip, Clip);
            }

            for (int b = 0; b < Length; b++)
            {
                word[b] = likelihoods[b] < 0 ? 1 : 0;
            }

            for (iterations = 0; ; iterations++)
            {
                if (Satisfied(word))
                {
                    return LdpcStatus.Decoded;
                }

                if (iterations == maxIterations)
                {
                    return LdpcStatus.NotConverged;
                }

                UpdateChecks(toCheck, toBit);
                for (int b = 0; b < Length; b++)
                {
                    double total = Math.Clamp(likelihoods[b], -Clip, Clip);
                    for (int i = _bitStart[b]; i < _bitStart[b + 1]; i++)
                    {
                        total += toBit[_bitEdges[i]];
                    }

                    word[b] = total < 0 ? 1 : 0;
                    for (int i = _bitStart[b]; i < _bitStart[b + 1]; i++)
                    {
                        int e = _bitEdges[i];
                        toCheck[e] = Math.Clamp(total - toBit[e], -Clip, Clip);
                    }
                }
            }
        }
        finally
        {
            ArrayPool<double>.Shared.Return(buffer);
        }
    }

    // message to bit i: 2 atanh of the product of tanh(x / 2) over the other bits, by products from both ends
    private void UpdateChecks(ReadOnlySpan<double> toCheck, Span<double> toBit)
    {
        for (int c = 0; c < Checks.Length; c++)
        {
            double forward = 1;
            for (int e = _checkStart[c]; e < _checkStart[c + 1]; e++)
            {
                toBit[e] = forward;
                forward *= Math.Tanh(toCheck[e] / 2);
            }

            double backward = 1;
            for (int e = _checkStart[c + 1] - 1; e >= _checkStart[c]; e--)
            {
                double product = toBit[e] * backward;
                backward *= Math.Tanh(toCheck[e] / 2);
                toBit[e] = Math.Clamp(Math.Log((1 + product) / (1 - product)), -Clip, Clip);
            }
        }
    }

    private bool Satisfied(ReadOnlySpan<int> word)
    {
        for (int c = 0; c < Checks.Length; c++)
        {
            int parity = 0;
            for (int e = _checkStart[c]; e < _checkStart[c + 1]; e++)
            {
                parity ^= word[_edgeBit[e]];
            }

            if (parity != 0)
            {
                return false;
            }
        }

        return true;
    }

    private (ulong[][] Rows, int[] Pivots) Reduce()
    {
        if (_reduced is { } done && _pivots is { } found)
        {
            return (done, found);
        }

        int words = (Length + 63) / 64;
        var rows = new ulong[Checks.Length][];
        for (int c = 0; c < rows.Length; c++)
        {
            rows[c] = new ulong[words];
            foreach (var b in Checks[c])
            {
                rows[c][b / 64] |= 1UL << (b % 64);
            }
        }

        var pivots = new List<int>();
        int rank = 0;
        for (int column = 0; column < Length && rank < rows.Length; column++)
        {
            int word = column / 64;
            ulong bit = 1UL << (column % 64);
            int pivot = rank;
            while (pivot < rows.Length && (rows[pivot][word] & bit) == 0)
            {
                pivot++;
            }

            if (pivot == rows.Length)
            {
                continue;
            }

            (rows[rank], rows[pivot]) = (rows[pivot], rows[rank]);
            for (int r = 0; r < rows.Length; r++)
            {
                if (r != rank && (rows[r][word] & bit) != 0)
                {
                    for (int w = 0; w < words; w++)
                    {
                        rows[r][w] ^= rows[rank][w];
                    }
                }
            }

            pivots.Add(column);
            rank++;
        }

        _pivots = [.. pivots];
        _reduced = rows[..rank];
        return (_reduced, _pivots);
    }

    private void CheckWord(ReadOnlySpan<int> word)
    {
        if (word.Length != Length)
        {
            throw new ArgumentException($"The code has length {Length}.", nameof(word));
        }

        foreach (var bit in word)
        {
            CheckBit(bit);
        }
    }

    private static void CheckBit(int bit)
    {
        if ((uint)bit > 1)
        {
            throw new ArgumentOutOfRangeException(nameof(bit), bit, "A bit is 0 or 1.");
        }
    }

    /// <summary>Length, checks and edges.</summary>
    public override string ToString() => $"LDPC code of length {Length} with {Checks.Length} checks and {_edgeBit.Length} edges";
}
