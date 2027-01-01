using AxiomSharp.Core.Solving;

namespace AxiomSharp.Languages;

/// <summary>
/// The linear recurrence of the word counts: <c>a(n) = c1 a(n-1) + ... + ck a(n-k)</c> for <c>n &gt;= From</c>, with
/// <c>Initial</c> holding <c>a(0) ... a(From-1)</c>.
/// </summary>
public sealed partial record CountRecurrence(ImmutableArray<BigInteger> Coefficients, ImmutableArray<BigInteger> Initial, int From)
{
    /// <summary>The recurrence with its initial values, e.g. <c>a(n) = a(n-1) + a(n-2) for n &gt;= 2; a(0) = 1, a(1) = 2</c>.</summary>
    public override string ToString()
    {
        var right = CountText.Sum(Coefficients.Select((c, i) => (c, $"a(n-{i + 1})")));
        var initial = string.Join(", ", Initial.Take(8).Select((a, i) => $"a({i}) = {a}"));
        var more = Initial.Length > 8 ? $", ... ({Initial.Length} values)" : string.Empty;
        return $"a(n) = {right} for n >= {From}{(Initial.Length == 0 ? string.Empty : "; " + initial + more)}";
    }
}

/// <summary>The generating function <c>sum a(n) x^n = Numerator(x) / Denominator(x)</c>; coefficients from the constant term on.</summary>
public sealed partial record WordGeneratingFunction(ImmutableArray<BigInteger> Numerator, ImmutableArray<BigInteger> Denominator)
{
    /// <summary>The fraction in the variable <c>x</c>, e.g. <c>(1 + x) / (1 - x - x^2)</c>.</summary>
    public override string ToString()
    {
        static string Polynomial(ImmutableArray<BigInteger> c)
            => CountText.Sum(c.Select((a, i) => (a, i == 0 ? string.Empty : i == 1 ? "x" : $"x^{i}")));

        return Denominator.Length == 1 && Denominator[0].IsOne ? Polynomial(Numerator) : $"({Polynomial(Numerator)}) / ({Polynomial(Denominator)})";
    }

    /// <summary>The fraction as an expression in <paramref name="x"/>.</summary>
    public Expression Value(Expression x)
    {
        static Expression Sum(ImmutableArray<BigInteger> c, Expression x)
        {
            Expression? sum = null;
            for (var i = 0; i < c.Length; i++)
            {
                if (c[i].IsZero)
                {
                    continue;
                }

                Expression power = i == 1 ? x : Expression.Pow(x, Expression.Constant(new Rational(i)));
                var term = i == 0 ? Expression.Constant(new Rational(c[i])) : c[i].IsOne ? power : Expression.Constant(new Rational(c[i])) * power;
                sum = sum is null ? term : sum + term;
            }

            return sum ?? Expression.Constant(Rational.Zero);
        }

        ArgumentNullException.ThrowIfNull(x);
        return Denominator.Length == 1 && Denominator[0].IsOne ? Sum(Numerator, x) : Sum(Numerator, x) / Sum(Denominator, x);
    }
}

/// <summary>A summand <c>Coefficient * n^Power * Root^n</c>.</summary>
public sealed record CountTerm(AlgebraicNumber Coefficient, AlgebraicNumber Root, int Power);

/// <summary>The closed form of the word counts, valid for <c>n &gt;= From</c>.</summary>
public sealed partial record CountClosedForm(ImmutableArray<CountTerm> Terms, int From)
{
    /// <summary>The sum of the terms, each written as coefficient, power of <c>n</c> and power of the root.</summary>
    public override string ToString()
    {
        var terms = Terms.Take(8).Select(t => $"({t.Coefficient})"
            + (t.Power == 0 ? string.Empty : t.Power == 1 ? " n" : $" n^{t.Power}") + $" ({t.Root})^n");
        var more = Terms.Length > 8 ? $" + ... ({Terms.Length} terms)" : string.Empty;
        return $"a(n) = {(Terms.Length == 0 ? "0" : string.Join(" + ", terms) + more)} for n >= {From}";
    }

    /// <summary>The number of words of length <paramref name="n"/>, computed from the terms.</summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="n"/> is below <see cref="From"/>.</exception>
    public BigInteger At(int n)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(n, From);
        var sum = AlgebraicNumber.Zero;
        foreach (var term in Terms)
        {
            sum += term.Coefficient * new Rational(BigInteger.Pow(n, term.Power)) * term.Root.Pow(n);
        }

        return sum.IsRational && sum.A.Denominator.IsOne ? sum.A.Numerator : throw new InvalidOperationException("The closed form did not give an integer.");
    }

    /// <summary>The sum as an expression in <paramref name="n"/>.</summary>
    public Expression Value(Expression n)
    {
        ArgumentNullException.ThrowIfNull(n);
        Expression? sum = null;
        foreach (var term in Terms)
        {
            var value = term.Coefficient.ToExpression();
            if (term.Power > 0)
            {
                value *= term.Power == 1 ? n : Expression.Pow(n, Expression.Constant(new Rational(term.Power)));
            }

            if (term.Root != AlgebraicNumber.One)
            {
                value *= Expression.Pow(term.Root.ToExpression(), n);
            }

            sum = sum is null ? value : sum + value;
        }

        return sum ?? Expression.Constant(Rational.Zero);
    }
}

public sealed partial class FiniteAutomaton<TSymbol>
{
    private const int RecurrenceStates = 400;

    /// <summary>The number of accepted words of length <paramref name="length"/>, exactly.</summary>
    public BigInteger CountWords(int length, LanguageLimit? limit = null)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(length);
        var bound = LanguageLimit.Or(limit);
        var table = Minimal(bound);
        if (length <= 20_000 || table.Size > RecurrenceStates)
        {
            return Counts(table, length, bound, all: false)[0];
        }

        var recurrence = Recurrence(table, bound);
        var (c, from) = (recurrence.Coefficients, recurrence.From);
        var k = c.Length;
        if (k == 0)
        {
            return BigInteger.Zero;
        }

        // x^m modulo the characteristic polynomial; the recurrence holds from index `from`, so the window starts at from - k
        var values = recurrence.Initial.ToList();
        while (values.Count < from + k)
        {
            values.Add(Enumerable.Range(0, k).Aggregate(BigInteger.Zero, (s, i) => s + (c[i] * values[values.Count - 1 - i])));
        }

        var m = length - (from - k);
        var power = new BigInteger[k];
        power[0] = 1;
        for (var bit = 30; bit >= 0; bit--)
        {
            bound.Cancellation.ThrowIfCancellationRequested();
            var square = new BigInteger[2 * k];
            for (var i = 0; i < k; i++)
            {
                for (var j = 0; j < k && !power[i].IsZero; j++)
                {
                    square[i + j] += power[i] * power[j];
                }
            }

            if (((m >> bit) & 1) != 0)
            {
                Array.Copy(square, 0, square, 1, square.Length - 1);
                square[0] = 0;
            }

            for (var d = square.Length - 1; d >= k; d--)
            {
                for (var i = 0; i < k; i++)
                {
                    square[d - 1 - i] += c[i] * square[d];
                }
            }

            power = square[..k];
        }

        return Enumerable.Range(0, k).Aggregate(BigInteger.Zero, (s, i) => s + (power[i] * values[from - k + i]));
    }

    /// <summary>The shortest linear recurrence of the word counts.</summary>
    /// <exception cref="StateLimitException">The minimal automaton has more than 400 states.</exception>
    public CountRecurrence Recurrence(LanguageLimit? limit = null)
    {
        var bound = LanguageLimit.Or(limit);
        return Recurrence(Minimal(bound), bound);
    }

    /// <summary>The generating function of the word counts as a reduced fraction of polynomials.</summary>
    public WordGeneratingFunction GeneratingFunction(LanguageLimit? limit = null)
    {
        var recurrence = Recurrence(limit);
        ImmutableArray<BigInteger> denominator = [BigInteger.One, .. recurrence.Coefficients.Select(c => -c)];
        var numerator = new List<BigInteger>();
        for (var n = 0; n < recurrence.From; n++)
        {
            var sum = BigInteger.Zero;
            for (var i = 0; i <= n && i < denominator.Length; i++)
            {
                sum += denominator[i] * recurrence.Initial[n - i];
            }

            numerator.Add(sum);
        }

        while (numerator.Count > 0 && numerator[^1].IsZero)
        {
            numerator.RemoveAt(numerator.Count - 1);
        }

        return new([.. numerator], denominator);
    }

    /// <summary>
    /// The word counts as a sum of powers of the characteristic roots, or <c>null</c> if the roots have no exact form in one
    /// quadratic extension (rationals, one square root, with or without i).
    /// </summary>
    public CountClosedForm? ClosedForm(LanguageLimit? limit = null)
    {
        var recurrence = Recurrence(limit);
        var k = recurrence.Coefficients.Length;
        var from = recurrence.From;
        if (k == 0)
        {
            return new([], from);
        }

        var roots = PolynomialRoots.Roots(Characteristic(recurrence));
        if (roots.Any(r => r.Exact is null) || roots.Where(r => r.Exact!.Value.Field != Rational.One).Select(r => r.Exact!.Value.Field).Distinct().Count() > 1)
        {
            return null;
        }

        var unknowns = roots.SelectMany(r => Enumerable.Range(0, r.Multiplicity).Select(j => (Root: r.Exact!.Value, Power: j))).ToList();
        var values = recurrence.Initial.ToList();
        while (values.Count < from + k)
        {
            values.Add(Enumerable.Range(0, k).Aggregate(BigInteger.Zero, (s, i) => s + (recurrence.Coefficients[i] * values[values.Count - 1 - i])));
        }

        var matrix = Enumerable.Range(from, k).Select(n => unknowns
            .Select(u => new Rational(BigInteger.Pow(n, u.Power)) * u.Root.Pow(n))
            .Append(new Rational(values[n]))
            .ToArray()).ToArray();
        for (var column = 0; column < k; column++)
        {
            var pivot = Array.FindIndex(matrix, column, row => !row[column].IsZero);
            (matrix[column], matrix[pivot]) = (matrix[pivot], matrix[column]);
            var inverse = matrix[column][column].Reciprocal();
            matrix[column] = [.. matrix[column].Select(v => v * inverse)];
            for (var row = 0; row < k; row++)
            {
                var factor = matrix[row][column];
                if (row != column && !factor.IsZero)
                {
                    matrix[row] = [.. matrix[row].Select((v, j) => v - (factor * matrix[column][j]))];
                }
            }
        }

        return new([.. unknowns.Select((u, i) => new CountTerm(matrix[i][k], u.Root, u.Power)).Where(t => !t.Coefficient.IsZero)], from);
    }

    /// <summary>
    /// The growth rate <c>lim sup a(n)^(1/n)</c>, an algebraic number: the largest real characteristic root (by Pringsheim no
    /// root is larger in modulus). It is 0 for a finite language.
    /// </summary>
    public Expression GrowthRate(LanguageLimit? limit = null)
    {
        var recurrence = Recurrence(limit);
        if (recurrence.Coefficients.IsEmpty)
        {
            return Expression.Constant(Rational.Zero);
        }

        var candidates = new List<(Rational Approximation, Expression Value)>();
        foreach (var factor in PolynomialRoots.Factor(Characteristic(recurrence)).Factors)
        {
            var coefficients = factor.Factor.Coefficients;
            if (factor.Factor.Degree <= 2)
            {
                candidates.AddRange(PolynomialRoots.RootsOfFactor(factor).Where(r => r.IsReal).Select(r => (r.Real, r.Exact!.Value.RealExpression())));
            }
            else
            {
                candidates.AddRange(RootOfExpression.AllRoots([.. coefficients]).Where(r => r.IsReal).Select(r => (r.Approximate(40).Value.Re, (Expression)r)));
            }
        }

        return candidates.MaxBy(c => c.Approximation).Value;
    }

    /// <summary>The accepted words by length, within one length in alphabet order; endless for an infinite language.</summary>
    public IEnumerable<ImmutableArray<TSymbol>> Words(LanguageLimit? limit = null)
    {
        var bound = LanguageLimit.Or(limit);
        var table = Minimal(bound);
        var longest = table.LongestWord();

        // live[r][s]: from s an accepting state is reached in exactly r moves
        var live = new List<bool[]> { table.Accepting };

        // depth first without recursion, so long words do not exhaust the stack
        IEnumerable<ImmutableArray<TSymbol>> Extend(int length)
        {
            var state = new int[length + 1];
            var next = new int[length + 1];
            var word = new TSymbol[length];
            state[0] = table.Start;
            var depth = 0;
            while (depth >= 0)
            {
                bound.Cancellation.ThrowIfCancellationRequested();
                if (depth == length)
                {
                    yield return [.. word];
                    depth--;
                }
                else if (next[depth] == Alphabet.Length)
                {
                    next[depth--] = 0;
                }
                else
                {
                    var k = next[depth]++;
                    var target = table.Next(state[depth], k);
                    if (live[length - depth - 1][target])
                    {
                        word[depth] = Alphabet[k];
                        state[++depth] = target;
                    }
                }
            }
        }

        for (var n = 0; longest is null || n <= longest; n++)
        {
            if (n > 0)
            {
                var last = live[n - 1];
                live.Add([.. Enumerable.Range(0, table.Size).Select(s => Enumerable.Range(0, table.Letters).Any(k => last[table.Next(s, k)]))]);
            }

            if (live[n][table.Start])
            {
                foreach (var found in Extend(n))
                {
                    yield return found;
                }
            }
        }
    }

    /// <summary>A word of this length, every accepted one equally likely; <c>null</c> if there is none.</summary>
    /// <exception cref="StateLimitException">The table of length times states would exceed two million numbers.</exception>
    public ImmutableArray<TSymbol>? RandomWord(int length, Random random, LanguageLimit? limit = null)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(length);
        ArgumentNullException.ThrowIfNull(random);
        var bound = LanguageLimit.Or(limit);
        var table = Minimal(bound);
        if ((long)(length + 1) * table.Size > 2_000_000)
        {
            throw new StateLimitException("A uniform word of this length needs more than two million counts.");
        }

        // count[r][s]: words of length r from s
        var count = new BigInteger[length + 1][];
        count[0] = [.. table.Accepting.Select(a => a ? BigInteger.One : BigInteger.Zero)];
        for (var r = 1; r <= length; r++)
        {
            bound.Cancellation.ThrowIfCancellationRequested();
            count[r] = [.. Enumerable.Range(0, table.Size).Select(s => Enumerable.Range(0, table.Letters)
                .Aggregate(BigInteger.Zero, (sum, k) => sum + count[r - 1][table.Next(s, k)]))];
        }

        var state = table.Start;
        if (count[length][state].IsZero)
        {
            return null;
        }

        var index = Below(count[length][state], random);
        var word = ImmutableArray.CreateBuilder<TSymbol>(length);
        for (var r = length; r > 0; r--)
        {
            for (var k = 0; ; k++)
            {
                var next = table.Next(state, k);
                if (index < count[r - 1][next])
                {
                    word.Add(Alphabet[k]);
                    state = next;
                    break;
                }

                index -= count[r - 1][next];
            }
        }

        return word.MoveToImmutable();
    }

    // uniform in [0, bound) by rejection
    private static BigInteger Below(BigInteger bound, Random random)
    {
        var bits = (int)bound.GetBitLength();
        var bytes = new byte[(bits + 7) / 8];
        while (true)
        {
            random.NextBytes(bytes);
            bytes[^1] &= (byte)(0xFF >> ((bytes.Length * 8) - bits));
            var value = new BigInteger(bytes, isUnsigned: true);
            if (value < bound)
            {
                return value;
            }
        }
    }

    // a(0) ... a(length), or only a(length)
    private static BigInteger[] Counts(TransitionTable table, int length, LanguageLimit limit, bool all)
    {
        var useful = table.Useful();
        var edges = Enumerable.Range(0, table.Size)
            .SelectMany(s => Enumerable.Range(0, table.Letters).Select(k => (From: s, To: table.Next(s, k))))
            .Where(e => useful[e.From] && useful[e.To])
            .ToArray();
        var result = new BigInteger[all ? length + 1 : 1];
        var paths = new BigInteger[table.Size];
        var next = new BigInteger[table.Size];
        paths[table.Start] = 1;
        for (var n = 0; n <= length; n++)
        {
            limit.Cancellation.ThrowIfCancellationRequested();
            if (all || n == length)
            {
                var sum = BigInteger.Zero;
                for (var s = 0; s < table.Size; s++)
                {
                    if (table.Accepting[s])
                    {
                        sum += paths[s];
                    }
                }

                result[all ? n : 0] = sum;
            }

            if (n == length)
            {
                break;
            }

            Array.Clear(next);
            foreach (var (from, to) in edges)
            {
                if (!paths[from].IsZero)
                {
                    next[to] += paths[from];
                }
            }

            (paths, next) = (next, paths);
        }

        return result;
    }

    // Berlekamp-Massey over the rationals. A d-state automaton gives a recurrence of length at most d, so 2d terms determine
    // the shortest one; for an integer sequence its coefficients are integers (Fatou).
    private static CountRecurrence Recurrence(TransitionTable table, LanguageLimit limit)
    {
        if (table.Size > RecurrenceStates)
        {
            throw new StateLimitException($"The recurrence is only computed up to {RecurrenceStates} states of the minimal automaton, not {table.Size}.");
        }

        var terms = Counts(table, (2 * table.Size) + 1, limit, all: true);
        List<Rational> current = [Rational.One], previous = [Rational.One];
        var (length, shift, last) = (0, 1, Rational.One);
        for (var n = 0; n < terms.Length; n++)
        {
            limit.Cancellation.ThrowIfCancellationRequested();
            var discrepancy = new Rational(terms[n]);
            for (var i = 1; i <= length && i < current.Count; i++)
            {
                discrepancy += current[i] * new Rational(terms[n - i]);
            }

            if (discrepancy.IsZero)
            {
                shift++;
                continue;
            }

            var saved = current.ToList();
            var scale = discrepancy / last;
            while (current.Count < previous.Count + shift)
            {
                current.Add(Rational.Zero);
            }

            for (var i = 0; i < previous.Count; i++)
            {
                current[i + shift] -= scale * previous[i];
            }

            if (2 * length <= n)
            {
                (length, previous, last, shift) = (n + 1 - length, saved, discrepancy, 1);
            }
            else
            {
                shift++;
            }
        }

        while (current[^1].IsZero)
        {
            current.RemoveAt(current.Count - 1);
        }

        return new([.. current.Skip(1).Select(c => -c.Numerator)], [.. terms.Take(length)], length);
    }

    // x^k - c1 x^(k-1) - ... - ck, from the constant term on
    private static List<Rational> Characteristic(CountRecurrence recurrence)
        => [.. recurrence.Coefficients.Reverse().Select(c => new Rational(-c)), Rational.One];
}

// sums with integer coefficients as one writes them: zero left out, one and the sign taken into the operator
file static class CountText
{
    public static string Sum(IEnumerable<(BigInteger Coefficient, string Factor)> terms)
    {
        var text = new System.Text.StringBuilder();
        var shown = 0;
        var total = 0;
        foreach (var (c, factor) in terms)
        {
            if (c.IsZero || ++total > 8)
            {
                continue;
            }

            var magnitude = BigInteger.Abs(c);
            text.Append(shown++ == 0 ? (c.Sign < 0 ? "-" : string.Empty) : (c.Sign < 0 ? " - " : " + "));
            text.Append(factor.Length == 0 ? magnitude.ToString() : magnitude.IsOne ? factor : $"{magnitude} {factor}");
        }

        if (total > shown)
        {
            text.Append(" + ... (").Append(total).Append(" terms)");
        }

        return shown == 0 ? "0" : text.ToString();
    }
}
