namespace AxiomSharp.AlgebraicStructures;

/// <summary>A word decoded by <see cref="LinearCode{T}.SyndromeDecode"/>: a nearest codeword.</summary>
/// <param name="Codeword">A codeword at minimum Hamming distance from the received word.</param>
/// <param name="Error">The received word minus <paramref name="Codeword"/>.</param>
/// <param name="Distance">The Hamming weight of <paramref name="Error"/>.</param>
/// <param name="IsUnique">True if no other codeword is as close.</param>
public sealed partial record NearestCodeword<T>(IReadOnlyList<T> Codeword, IReadOnlyList<T> Error, int Distance, bool IsUnique);

/// <summary>
/// A linear $[n, k]$ code over a finite field $\mathrm{GF}(q)$: a $k$-dimensional subspace of $\mathrm{GF}(q)^n$, given by a
/// generator matrix (its rows span the code) or a parity-check matrix $H$ (the code is $\{c : Hc^T = 0\}$).
/// </summary>
/// <remarks>
/// All arithmetic is exact field arithmetic. <see cref="GeneratorMatrix"/> is the reduced row echelon form, and
/// <see cref="ParityCheckMatrix"/> a basis of the dual code. Weight distributions are found by enumerating the code or, via
/// the MacWilliams identity, its dual, whichever is smaller; codes where both have more than
/// <see cref="EnumerationLimit"/> words are rejected.
/// </remarks>
public sealed class LinearCode<T> where T : IEquatable<T>
{
    /// <summary>The largest number of words that is enumerated ($2^{22}$).</summary>
    public const int EnumerationLimit = 1 << 22;

    private readonly T[][] _generator;
    private readonly T[][] _check;
    private readonly int[] _pivots;
    private BigInteger[]? _weights;

    private LinearCode(Field<T> field, int length, T[][] generator, int[] pivots)
    {
        Field = field;
        Length = length;
        _generator = generator;
        _pivots = pivots;
        _check = [.. FieldLinearAlgebra.NullSpace(field, generator, length)];
    }

    /// <summary>The code spanned by the rows (dependent rows are allowed).</summary>
    public static LinearCode<T> FromGenerator(Field<T> field, IReadOnlyList<IReadOnlyList<T>> rows)
    {
        int length = Check(field, rows);
        var red = FieldLinearAlgebra.RowReduce(field, rows);
        return new LinearCode<T>(field, length, [.. red.Matrix.Take(red.Rank)], [.. red.PivotColumns]);
    }

    /// <summary>The code $\{c : Hc^T = 0\}$ of a parity-check matrix $H$ (dependent rows are allowed).</summary>
    public static LinearCode<T> FromParityCheck(Field<T> field, IReadOnlyList<IReadOnlyList<T>> rows)
    {
        int length = Check(field, rows);
        var basis = FieldLinearAlgebra.NullSpace(field, rows, length);
        if (basis.Count == 0)
        {
            return new LinearCode<T>(field, length, [], []);
        }

        return FromGenerator(field, basis);
    }

    private static int Check(Field<T> field, IReadOnlyList<IReadOnlyList<T>> rows)
    {
        ArgumentNullException.ThrowIfNull(field);
        ArgumentNullException.ThrowIfNull(rows);
        if (field.Order is null)
        {
            throw new ArgumentException("Codes are defined over finite fields.", nameof(field));
        }

        if (rows.Count == 0 || rows[0].Count == 0)
        {
            throw new ArgumentException("The matrix needs at least one row and one column.", nameof(rows));
        }

        if (rows.Any(r => r.Count != rows[0].Count || r.Any(x => !field.Contains(x))))
        {
            throw new ArgumentException("All rows need the same length and entries of the field.", nameof(rows));
        }

        return rows[0].Count;
    }

    /// <summary>
    /// The Hamming code of redundancy $r \ge 2$: the $\left[n, n-r, 3\right]$ code with $n = (q^r-1)/(q-1)$ whose parity-check
    /// matrix has as columns all non-zero vectors of $\mathrm{GF}(q)^r$ whose first non-zero entry is $1$. It is perfect.
    /// </summary>
    public static LinearCode<T> Hamming(Field<T> field, int redundancy)
    {
        ArgumentNullException.ThrowIfNull(field);
        ArgumentOutOfRangeException.ThrowIfLessThan(redundancy, 2);
        int q = field.Order ?? throw new ArgumentException("Codes are defined over finite fields.", nameof(field));
        if (BigInteger.Pow(q, redundancy) > 1 << 12)
        {
            throw new ArgumentException("Hamming codes are built for q^r <= 4096.", nameof(redundancy));
        }

        var elements = field.Elements.ToArray();
        var columns = new List<T[]>();
        foreach (var v in Vectors(elements, redundancy))
        {
            int first = Array.FindIndex(v, x => !x.Equals(field.Zero));
            if (first >= 0 && v[first].Equals(field.One))
            {
                columns.Add([.. v]);
            }
        }

        var rows = Enumerable.Range(0, redundancy).Select(i => (IReadOnlyList<T>)columns.Select(c => c[i]).ToArray()).ToList();
        return FromParityCheck(field, rows);
    }

    /// <summary>The symbol field $\mathrm{GF}(q)$.</summary>
    public Field<T> Field { get; }

    /// <summary>The length $n$ of the words.</summary>
    public int Length { get; }

    /// <summary>The dimension $k$.</summary>
    public int Dimension => _generator.Length;

    /// <summary>The number of codewords $q^k$.</summary>
    public BigInteger Size => BigInteger.Pow(Field.Order!.Value, Dimension);

    /// <summary>The generator matrix in reduced row echelon form ($k$ rows).</summary>
    public IReadOnlyList<IReadOnlyList<T>> GeneratorMatrix => [.. _generator.Select(r => (IReadOnlyList<T>)[.. r])];

    /// <summary>A parity-check matrix ($n-k$ rows).</summary>
    public IReadOnlyList<IReadOnlyList<T>> ParityCheckMatrix => [.. _check.Select(r => (IReadOnlyList<T>)[.. r])];

    /// <summary>The dual code $C^\perp = \{v : v \cdot c = 0 \text{ for all } c \in C\}$.</summary>
    public LinearCode<T> Dual()
    {
        if (_check.Length == 0)
        {
            return new LinearCode<T>(Field, Length, [], []);
        }

        return FromGenerator(Field, _check);
    }

    /// <summary>The codeword $m G$ of a message of $k$ symbols.</summary>
    public IReadOnlyList<T> Encode(IReadOnlyList<T> message)
    {
        CheckWord(message, Dimension);
        var word = Enumerable.Repeat(Field.Zero, Length).ToArray();
        for (int i = 0; i < Dimension; i++)
        {
            AddScaled(word, message[i], _generator[i]);
        }

        return word;
    }

    /// <summary>The message $m$ with $mG$ = <paramref name="codeword"/>, or null if it is not a codeword.</summary>
    public IReadOnlyList<T>? Message(IReadOnlyList<T> codeword)
        => Contains(codeword) ? [.. _pivots.Select(p => codeword[p])] : null;

    /// <summary>The syndrome $H w^T$ ($n-k$ symbols).</summary>
    public IReadOnlyList<T> Syndrome(IReadOnlyList<T> word)
    {
        CheckWord(word, Length);
        return [.. _check.Select(row => row.Zip(word, Field.Multiply).Aggregate(Field.Zero, Field.Add))];
    }

    /// <summary>True if the word is a codeword.</summary>
    public bool Contains(IReadOnlyList<T> word) => Syndrome(word).All(s => s.Equals(Field.Zero));

    /// <summary>
    /// The number $A_w$ of codewords of Hamming weight $w$, for $w = 0, \dots, n$. Enumerates the code, or the dual code followed
    /// by <see cref="CodeBounds.MacWilliams"/>.
    /// </summary>
    /// <exception cref="InvalidOperationException">Both the code and its dual are larger than <see cref="EnumerationLimit"/>.</exception>
    public IReadOnlyList<BigInteger> WeightDistribution() => [.. Weights()];

    private BigInteger[] Weights()
    {
        if (_weights is not null)
        {
            return _weights;
        }

        int q = Field.Order!.Value;
        bool direct = Dimension <= Length - Dimension;
        var basis = direct ? _generator : _check;
        if (BigInteger.Pow(q, basis.Length) > EnumerationLimit)
        {
            throw new InvalidOperationException($"The code and its dual have more than {EnumerationLimit} words.");
        }

        var counts = new BigInteger[Length + 1];
        var elements = Field.Elements.ToArray();
        foreach (var message in Vectors(elements, basis.Length))
        {
            var word = Enumerable.Repeat(Field.Zero, Length).ToArray();
            for (int i = 0; i < basis.Length; i++)
            {
                AddScaled(word, message[i], basis[i]);
            }

            counts[Weight(word)]++;
        }

        return _weights = direct ? counts : [.. CodeBounds.MacWilliams(counts, q)];
    }

    /// <summary>The exact minimum distance $d$ (the least weight of a non-zero codeword).</summary>
    /// <exception cref="InvalidOperationException">The code is zero, or too large to enumerate (see <see cref="WeightDistribution"/>).</exception>
    public int MinimumDistance()
    {
        if (Dimension == 0)
        {
            throw new InvalidOperationException("The zero code has no minimum distance.");
        }

        var weights = Weights();
        int d = 1;
        while (weights[d].IsZero)
        {
            d++;
        }

        return d;
    }

    /// <summary>The weight enumerator $W_C(x, y) = \sum_w A_w x^{n-w} y^w$.</summary>
    public Expression WeightEnumerator(string x = "x", string y = "y")
        => WeightEnumerator(Expression.Variable(x), Expression.Variable(y));

    /// <summary>The weight enumerator in the variables <paramref name="x"/> and <paramref name="y"/> themselves.</summary>
    public Expression WeightEnumerator(VariableExpression x, VariableExpression y)
    {
        ArgumentNullException.ThrowIfNull(x);
        ArgumentNullException.ThrowIfNull(y);
        var weights = Weights();
        Expression vx = x, vy = y;
        Expression sum = Expression.Constant(Rational.Zero);
        for (int w = 0; w <= Length; w++)
        {
            if (!weights[w].IsZero)
            {
                sum += Expression.Constant(new Rational(weights[w]))
                    * Expression.Pow(vx, Expression.Constant(new Rational(Length - w)))
                    * Expression.Pow(vy, Expression.Constant(new Rational(w)));
            }
        }

        return sum.Simplify();
    }

    /// <summary>
    /// Decodes to a nearest codeword by searching a coset leader: the error patterns are tried by increasing weight until one has the
    /// syndrome of the received word. All patterns of that weight are examined to report whether the answer is unique.
    /// </summary>
    /// <exception cref="InvalidOperationException">More than <see cref="EnumerationLimit"/> patterns would be needed.</exception>
    public NearestCodeword<T> SyndromeDecode(IReadOnlyList<T> received)
    {
        var target = Syndrome(received);
        var nonzero = Field.Elements.Where(a => !a.Equals(Field.Zero)).ToArray();
        long tried = 0;
        var error = Enumerable.Repeat(Field.Zero, Length).ToArray();
        T[]? found = null;
        int matches = 0;
        for (int weight = 0; weight <= Length; weight++)
        {
            Search(0, weight);
            if (found is not null)
            {
                var codeword = received.Zip(found, (r, e) => Field.Add(r, Field.AdditiveInverse(e))).ToArray();
                return new NearestCodeword<T>(codeword, found, weight, matches == 1);
            }
        }

        throw new InvalidOperationException("Every syndrome has a coset leader (unreachable).");

        void Search(int start, int remaining)
        {
            if (remaining == 0)
            {
                if (++tried > EnumerationLimit)
                {
                    throw new InvalidOperationException($"More than {EnumerationLimit} error patterns would be needed.");
                }

                if (Syndrome(error).SequenceEqual(target))
                {
                    matches++;
                    found ??= [.. error];
                }

                return;
            }

            for (int i = start; i <= Length - remaining && matches < 2; i++)
            {
                foreach (var a in nonzero)
                {
                    error[i] = a;
                    Search(i + 1, remaining - 1);
                }

                error[i] = Field.Zero;
            }
        }
    }

    private int Weight(T[] word) => word.Count(a => !a.Equals(Field.Zero));

    private void AddScaled(T[] word, T factor, T[] row)
    {
        if (factor.Equals(Field.Zero))
        {
            return;
        }

        for (int j = 0; j < word.Length; j++)
        {
            word[j] = Field.Add(word[j], Field.Multiply(factor, row[j]));
        }
    }

    private void CheckWord(IReadOnlyList<T> word, int length)
    {
        ArgumentNullException.ThrowIfNull(word);
        if (word.Count != length || word.Any(x => !Field.Contains(x)))
        {
            throw new ArgumentException($"A word of {length} field elements is required.", nameof(word));
        }
    }

    private static IEnumerable<T[]> Vectors(T[] elements, int length)
    {
        var index = new int[length];
        var vector = Enumerable.Repeat(elements[0], length).ToArray();
        while (true)
        {
            yield return vector;
            int i = 0;
            while (i < length && index[i] == elements.Length - 1)
            {
                index[i] = 0;
                vector[i] = elements[0];
                i++;
            }

            if (i == length)
            {
                yield break;
            }

            vector[i] = elements[++index[i]];
        }
    }

    /// <summary>Returns <c>[n, k] code over GF(q)</c>.</summary>
    public override string ToString() => $"[{Length}, {Dimension}] code over {Field}";
}

/// <summary>Bounds on the size of block codes of length $n$ and minimum distance $d$ over an alphabet of $q$ symbols.</summary>
public static class CodeBounds
{
    /// <summary>The number of words in a Hamming ball, $V_q(n, r) = \sum_{i=0}^{r} \binom{n}{i} (q-1)^i$.</summary>
    public static BigInteger BallVolume(int q, int n, int radius)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(q, 2);
        ArgumentOutOfRangeException.ThrowIfNegative(n);
        ArgumentOutOfRangeException.ThrowIfNegative(radius);
        BigInteger sum = 0, term = 1;
        for (int i = 0; i <= Math.Min(radius, n); i++)
        {
            sum += term;
            term = term * (n - i) * (q - 1) / (i + 1);
        }

        return sum;
    }

    /// <summary>The Singleton bound: a code has at most $q^{n-d+1}$ words.</summary>
    public static BigInteger Singleton(int q, int n, int d)
    {
        Check(q, n, d);
        return BigInteger.Pow(q, n - d + 1);
    }

    /// <summary>The Hamming (sphere-packing) bound: at most $\lfloor q^n / V_q(n, \lfloor (d-1)/2 \rfloor) \rfloor$ words.</summary>
    public static BigInteger Hamming(int q, int n, int d)
    {
        Check(q, n, d);
        return BigInteger.Pow(q, n) / BallVolume(q, n, (d - 1) / 2);
    }

    /// <summary>The Gilbert bound: a code with at least $\lceil q^n / V_q(n, d-1) \rceil$ words exists.</summary>
    public static BigInteger GilbertVarshamov(int q, int n, int d)
    {
        Check(q, n, d);
        var volume = BallVolume(q, n, d - 1);
        return (BigInteger.Pow(q, n) + volume - 1) / volume;
    }

    /// <summary>
    /// The Varshamov bound for linear codes over $\mathrm{GF}(q)$ ($q$ a prime power): the largest $k$ with
    /// $V_q(n-1, d-2) \lt q^{n-k}$, so that a linear $[n, k]$ code of distance at least $d$ exists (0 if only the zero code is guaranteed).
    /// </summary>
    public static int VarshamovDimension(int q, int n, int d)
    {
        Check(q, n, d);
        if (!IsPrimePower(q))
        {
            throw new ArgumentException("Linear codes need a prime power q.", nameof(q));
        }

        if (d == 1)
        {
            return n;
        }

        var volume = BallVolume(q, n - 1, d - 2);
        int redundancy = 0;
        BigInteger power = 1;
        while (power <= volume)
        {
            power *= q;
            redundancy++;
        }

        return Math.Max(0, n - redundancy);
    }

    /// <summary>
    /// The MacWilliams identity: from the weight distribution $(A_w)$ of a linear code over $\mathrm{GF}(q)$ the distribution of the dual,
    /// $B_j = \frac{1}{|C|} \sum_w A_w K_j(w)$ with the Krawtchouk numbers
    /// $K_j(w) = \sum_s (-1)^s (q-1)^{j-s} \binom{w}{s} \binom{n-w}{j-s}$; equivalently $W_{C^\perp}(x, y) = W_C(x + (q-1)y, x - y)/|C|$.
    /// </summary>
    /// <exception cref="ArgumentException">The numbers are not the weight distribution of a linear code.</exception>
    public static IReadOnlyList<BigInteger> MacWilliams(IReadOnlyList<BigInteger> distribution, int q)
    {
        ArgumentNullException.ThrowIfNull(distribution);
        ArgumentOutOfRangeException.ThrowIfLessThan(q, 2);
        int n = distribution.Count - 1;
        if (n < 0 || distribution.Any(a => a.Sign < 0) || distribution[0] != 1)
        {
            throw new ArgumentException("A weight distribution starts with A_0 = 1 and has no negative entries.", nameof(distribution));
        }

        BigInteger size = 0;
        foreach (var a in distribution)
        {
            size += a;
        }

        var choose = new BigInteger[n + 1][];
        for (int i = 0; i <= n; i++)
        {
            choose[i] = new BigInteger[n + 1];
            choose[i][0] = 1;
            for (int j = 1; j <= i; j++)
            {
                choose[i][j] = choose[i - 1][j - 1] + choose[i - 1][j];
            }
        }

        var dual = new BigInteger[n + 1];
        for (int j = 0; j <= n; j++)
        {
            BigInteger sum = 0;
            for (int w = 0; w <= n; w++)
            {
                if (distribution[w].IsZero)
                {
                    continue;
                }

                BigInteger k = 0;
                for (int s = 0; s <= j && s <= w; s++)
                {
                    var term = BigInteger.Pow(q - 1, j - s) * choose[w][s] * choose[n - w][j - s];
                    k += (s & 1) == 0 ? term : -term;
                }

                sum += distribution[w] * k;
            }

            dual[j] = BigInteger.DivRem(sum, size, out var rest);
            if (!rest.IsZero || dual[j].Sign < 0)
            {
                throw new ArgumentException("The numbers are not the weight distribution of a linear code.", nameof(distribution));
            }
        }

        return dual;
    }

    internal static bool IsPrimePower(int q)
    {
        if (q < 2)
        {
            return false;
        }

        int p = 2;
        while ((long)p * p <= q && q % p != 0)
        {
            p++;
        }

        if (q % p != 0)
        {
            return true;
        }

        while (q % p == 0)
        {
            q /= p;
        }

        return q == 1;
    }

    private static void Check(int q, int n, int d)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(q, 2);
        ArgumentOutOfRangeException.ThrowIfLessThan(n, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(d, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(d, n);
    }
}
