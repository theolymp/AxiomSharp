using System.Numerics;

namespace AxiomSharp.Statistics;

/// <summary>A Kullback-Leibler divergence. It is infinite if $P$ gives positive probability where $Q$ gives none.</summary>
/// <param name="IsInfinite">Whether the divergence is $+\infty$.</param>
/// <param name="Value">The exact expression; <c>null</c> if it is infinite.</param>
public sealed record Divergence(bool IsInfinite, Expression? Value);

/// <summary>A prefix code over the symbols $0,\dots,n-1$.</summary>
/// <param name="Words">The binary code word of every symbol.</param>
/// <param name="ExpectedLength">$\sum_i p_i\,\lvert w_i\rvert$, exact.</param>
public sealed partial record PrefixCode(IReadOnlyList<string> Words, Rational ExpectedLength);

/// <summary>
/// Information measures of finite distributions as exact expressions $\sum_i c_i\log_b p_i$. The base $b$ is $2$ (bits)
/// unless another one is given; terms with probability $0$ are $0$ by their limit. Logarithms are collected per prime
/// (factors up to $10^5$), so equal quantities cancel: independent variables have mutual information exactly $0$.
/// </summary>
public static class InformationMeasures
{
    private const int TrialDivisionLimit = 100_000;

    // coefficient of ln(prime) (or of the logarithm of an unfactored cofactor) in the measure
    private static void AddLog(SortedDictionary<BigInteger, Rational> terms, Rational coefficient, BigInteger n)
    {
        for (int p = 2; p <= TrialDivisionLimit && (long)p * p <= n; p++)
        {
            while ((n % p).IsZero)
            {
                terms[p] = terms.GetValueOrDefault(p) + coefficient;
                n /= p;
            }
        }

        if (n > 1)
        {
            terms[n] = terms.GetValueOrDefault(n) + coefficient;
        }
    }

    private static void AddTerm(SortedDictionary<BigInteger, Rational> terms, Rational coefficient, Rational argument)
    {
        AddLog(terms, coefficient, argument.Numerator);
        AddLog(terms, -coefficient, argument.Denominator);
    }

    private static Expression Constant(Rational value) => Expression.Constant(value);

    private static Expression Combine(SortedDictionary<BigInteger, Rational> terms, Expression? logBase)
    {
        var b = logBase ?? Constant(2);
        var nonZero = terms.Where(t => !t.Value.IsZero).ToList();
        if (nonZero.Count == 0)
        {
            return Constant(0);
        }

        // an integer base that is a power of the only prime gives a rational result
        if (b is ConstantExpression { Value: var rational } && rational.IsInteger && nonZero.Count == 1)
        {
            var power = nonZero[0].Key;
            for (int e = 1; power <= rational.Numerator; e++, power *= nonZero[0].Key)
            {
                if (power == rational.Numerator)
                {
                    return Constant(nonZero[0].Value / e);
                }
            }
        }

        Expression sum = Constant(0);
        Rational constant = Rational.Zero;
        foreach (var (argument, coefficient) in nonZero)
        {
            if (b is ConstantExpression { Value: var v } && v.IsInteger && v.Numerator == argument)
            {
                constant += coefficient;
            }
            else
            {
                sum += Constant(coefficient) * Expression.Log(Constant(argument));
            }
        }

        return (Constant(constant) + sum / Expression.Log(b)).Simplify();
    }

    // a base with a letter would need a condition that an expression cannot carry
    private static void CheckBase(Expression? logBase)
    {
        if (logBase is null)
        {
            return;
        }

        var value = logBase.Evaluate(EvaluationContext.Empty);
        if (value <= Rational.Zero || value.IsOne)
        {
            throw new ArgumentException("The base of a logarithm must be a positive constant different from 1", nameof(logBase));
        }
    }

    // -sum p ln p
    private static SortedDictionary<BigInteger, Rational> EntropyTerms(IEnumerable<Rational> p)
    {
        var terms = new SortedDictionary<BigInteger, Rational>();
        foreach (var x in p)
        {
            if (!x.IsZero)
            {
                AddTerm(terms, -x, x);
            }
        }

        return terms;
    }

    /// <summary>Entropy $H(X)=-\sum_ip_i\log_bp_i$.</summary>
    public static Expression Entropy(IReadOnlyList<Rational> distribution, Expression? logBase = null)
    {
        CheckBase(logBase);
        ProbabilityVector.Validate(distribution, nameof(distribution));
        return Combine(EntropyTerms(distribution), logBase);
    }

    private static (Rational[] Rows, Rational[] Columns) Marginals(Rational[,] joint)
    {
        ArgumentNullException.ThrowIfNull(joint);
        ProbabilityVector.Validate(joint.Cast<Rational>(), nameof(joint));
        var rows = new Rational[joint.GetLength(0)];
        var columns = new Rational[joint.GetLength(1)];
        for (int i = 0; i < rows.Length; i++)
        {
            for (int j = 0; j < columns.Length; j++)
            {
                rows[i] += joint[i, j];
                columns[j] += joint[i, j];
            }
        }

        return (rows, columns);
    }

    /// <summary>Joint entropy $H(X,Y)$ of a joint distribution with $X$ in the rows.</summary>
    public static Expression JointEntropy(Rational[,] joint, Expression? logBase = null)
    {
        CheckBase(logBase);
        Marginals(joint);
        return Combine(EntropyTerms(joint.Cast<Rational>()), logBase);
    }

    /// <summary>Conditional entropy $H(Y\mid X)=H(X,Y)-H(X)$; $X$ are the rows of <paramref name="joint"/>.</summary>
    public static Expression ConditionalEntropy(Rational[,] joint, Expression? logBase = null)
    {
        CheckBase(logBase);
        var (rows, _) = Marginals(joint);
        var terms = EntropyTerms(joint.Cast<Rational>());
        foreach (var (prime, coefficient) in EntropyTerms(rows))
        {
            terms[prime] = terms.GetValueOrDefault(prime) - coefficient;
        }

        return Combine(terms, logBase);
    }

    /// <summary>Mutual information $I(X;Y)=\sum p_{ij}\log_b\frac{p_{ij}}{p_{i\cdot}p_{\cdot j}}$.</summary>
    public static Expression MutualInformation(Rational[,] joint, Expression? logBase = null)
    {
        CheckBase(logBase);
        var (rows, columns) = Marginals(joint);
        var terms = new SortedDictionary<BigInteger, Rational>();
        for (int i = 0; i < rows.Length; i++)
        {
            for (int j = 0; j < columns.Length; j++)
            {
                if (!joint[i, j].IsZero)
                {
                    AddTerm(terms, joint[i, j], joint[i, j] / (rows[i] * columns[j]));
                }
            }
        }

        return Combine(terms, logBase);
    }

    /// <summary>Kullback-Leibler divergence $D(P\,\|\,Q)=\sum_ip_i\log_b\frac{p_i}{q_i}$.</summary>
    public static Divergence KullbackLeibler(IReadOnlyList<Rational> p, IReadOnlyList<Rational> q, Expression? logBase = null)
    {
        CheckBase(logBase);
        if (p.Count != q.Count)
        {
            throw new ArgumentException("Both distributions need the same number of values", nameof(q));
        }

        ProbabilityVector.Validate(p, nameof(p));
        ProbabilityVector.Validate(q, nameof(q));
        var terms = new SortedDictionary<BigInteger, Rational>();
        for (int i = 0; i < p.Count; i++)
        {
            if (p[i].IsZero)
            {
                continue;
            }

            if (q[i].IsZero)
            {
                return new Divergence(true, null);
            }

            AddTerm(terms, p[i], p[i] / q[i]);
        }

        return new Divergence(false, Combine(terms, logBase));
    }

    /// <summary>
    /// A binary Huffman code: a prefix code of minimal expected length. Ties are broken by the order of creation, so the
    /// result is reproducible. A single symbol gets the empty word.
    /// </summary>
    public static PrefixCode HuffmanCode(IReadOnlyList<Rational> distribution)
    {
        ProbabilityVector.Validate(distribution, nameof(distribution));
        var words = new string[distribution.Count];
        Array.Fill(words, "");
        var queue = new PriorityQueue<List<int>, (Rational Weight, int Order)>();
        for (int i = 0; i < words.Length; i++)
        {
            queue.Enqueue([i], (distribution[i], i));
        }

        for (int order = words.Length; queue.Count > 1; order++)
        {
            queue.TryDequeue(out var first, out var a);
            queue.TryDequeue(out var second, out var b);
            foreach (var i in first!)
            {
                words[i] = "1" + words[i];
            }

            foreach (var i in second!)
            {
                words[i] = "0" + words[i];
            }

            first.AddRange(second);
            queue.Enqueue(first, (a.Weight + b.Weight, order));
        }

        var length = Rational.Zero;
        for (int i = 0; i < words.Length; i++)
        {
            length += distribution[i] * words[i].Length;
        }

        return new PrefixCode(words, length);
    }
}
