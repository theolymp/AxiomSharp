using System.Collections.Immutable;
using System.Numerics;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Combinatorics;

/// <summary>
/// A function that is a polynomial on every residue class: $p(n) = P_r(n)$ for $n \equiv r \pmod L$ with $L$ =
/// <see cref="Period"/>.
/// </summary>
public sealed class QuasiPolynomial
{
    private readonly ImmutableArray<ImmutableArray<Rational>> _pieces;

    internal QuasiPolynomial(ImmutableArray<ImmutableArray<Rational>> pieces) => _pieces = pieces;

    /// <summary>The period $L$.</summary>
    public int Period => _pieces.Length;

    /// <summary>The coefficients of $P_r$, constant term first.</summary>
    public ImmutableArray<Rational> Coefficients(int residue) => _pieces[residue];

    /// <summary>The polynomial $P_r$ in a variable.</summary>
    public Expression Polynomial(int residue, Expression n)
    {
        var sum = Expression.Constant(_pieces[residue][0]) as Expression;
        for (int i = 1; i < _pieces[residue].Length; i++)
        {
            if (!_pieces[residue][i].IsZero)
            {
                sum += Expression.Constant(_pieces[residue][i]) * (i == 1 ? n : Expression.Pow(n, Expression.Constant(new Rational(i))));
            }
        }

        return sum;
    }

    /// <summary>The value at $n \ge 0$.</summary>
    public BigInteger this[BigInteger n]
    {
        get
        {
            ArgumentOutOfRangeException.ThrowIfNegative(n.Sign, nameof(n));
            var piece = _pieces[(int)(n % Period)];
            var value = Rational.Zero;
            for (int i = piece.Length - 1; i >= 0; i--)
            {
                value = value * new Rational(n) + piece[i];
            }

            return value.Numerator;
        }
    }
}

/// <summary>
/// Integer partitions and compositions with restrictions: exact counts, generating functions and, for parts from a finite
/// set, a closed quasi-polynomial.
/// </summary>
public static class RestrictedPartitions
{
    private const long MaxWork = 50_000_000;
    private const int MaxParts = 1000;
    private const int MaxPartItems = 100_000;
    private const long MaxBits = 4_000_000_000;
    private const long MaxBitWork = 4_000_000_000;

    /// <summary>
    /// The number of partitions of $n$ into parts from a set, each part used any number of times (or at most once if
    /// <paramref name="distinct"/>).
    /// </summary>
    public static BigInteger Count(int n, IEnumerable<int> parts, bool distinct = false)
    {
        var set = Parts(parts);
        CheckTable(n, set.Length);
        return Table(n, set, distinct)[n];
    }

    /// <summary>The number of partitions of $n$ into distinct parts.</summary>
    public static BigInteger DistinctCount(int n)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(n);
        CheckTable(n, n);
        return Table(n, [.. Enumerable.Range(1, n)], true)[n];
    }

    /// <summary>The number of partitions of $n$ into at most $k$ parts (conjugation: into parts of size at most $k$).</summary>
    public static BigInteger CountAtMostParts(int n, int k)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(n);
        ArgumentOutOfRangeException.ThrowIfNegative(k);
        k = Math.Min(n, k);
        CheckTable(n, k);
        return Table(n, [.. Enumerable.Range(1, k)], false)[n];
    }

    /// <summary>The number of compositions of $n$ (ordered sums) with parts from a set.</summary>
    public static BigInteger CompositionCount(int n, IEnumerable<int> parts)
    {
        var set = Parts(parts);
        CheckWork(n, set.Length);
        if (set is not [var smallest, ..] || n < smallest)
        {
            return n == 0 ? BigInteger.One : BigInteger.Zero;
        }

        // only the last max(part) values are needed; a count of compositions of m has at most m bits
        int window = Math.Min(set[^1], n) + 1;
        long limbs = (long)n / 64 + 1;
        if ((long)window * n > MaxBits || (double)n * set.Length * limbs > MaxBitWork)
        {
            throw new ArgumentOutOfRangeException(nameof(n), "The counts for this n and these parts are too large.");
        }

        var count = new BigInteger[window];
        count[0] = BigInteger.One;
        for (int m = 1; m <= n; m++)
        {
            var sum = BigInteger.Zero;
            foreach (int part in set.TakeWhile(part => part <= m))
            {
                sum += count[(m - part) % window];
            }

            count[m % window] = sum;
        }

        return count[n % window];
    }

    /// <summary>$\sum_n p_S(n)\,x^n = \prod_{a\in S} 1/(1-x^a)$, or $\prod_{a\in S}(1+x^a)$ for distinct parts.</summary>
    public static Expression GeneratingFunction(IEnumerable<int> parts, Expression x, bool distinct = false)
    {
        var one = Expression.Constant(Rational.One);
        Expression product = one;
        bool first = true;
        foreach (int part in Parts(parts))
        {
            var factor = distinct ? one + Power(x, part) : one - Power(x, part);
            product = first ? factor : product * factor;
            first = false;
        }

        return distinct ? product : one / product;
    }

    /// <summary>The generating function of partitions into at most $k$ parts, $\prod_{i=1}^{k} 1/(1-x^i)$.</summary>
    public static Expression AtMostPartsGeneratingFunction(int k, Expression x)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(k);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(k, MaxParts);
        return GeneratingFunction(Enumerable.Range(1, k), x);
    }

    /// <summary>The generating function of compositions with parts from a set, $1/(1-\sum_{a\in S}x^a)$.</summary>
    public static Expression CompositionGeneratingFunction(IEnumerable<int> parts, Expression x)
    {
        var one = Expression.Constant(Rational.One);
        Expression denominator = one;
        foreach (int part in Parts(parts))
        {
            denominator -= Power(x, part);
        }

        return one / denominator;
    }

    /// <summary>
    /// The number of partitions of $n \ge 0$ into parts from a finite set as a quasi-polynomial. Its period divides the
    /// least common multiple $L$ of the parts and its degree is $\lvert S\rvert - 1$: the generating function is
    /// $N(x)/(1-x^L)^{\lvert S\rvert}$ with $\deg N \lt \lvert S\rvert L$. Throws if $L\lvert S\rvert \gt 100000$.
    /// </summary>
    public static QuasiPolynomial Formula(IEnumerable<int> parts)
    {
        var set = Parts(parts);
        if (set.Length == 0)
        {
            throw new ArgumentException("The set of parts must not be empty.", nameof(parts));
        }

        const int limit = 100_000;
        long lcm = 1;
        foreach (int part in set)
        {
            lcm = lcm / (long)BigInteger.GreatestCommonDivisor(lcm, part) * part;
            if (lcm > limit || lcm * set.Length > limit || set.Length > 60)
            {
                throw new ArgumentException("The quasi-polynomial is too large (lcm of the parts times their number above 100000).", nameof(parts));
            }
        }

        int period = (int)lcm, size = set.Length;
        var table = Table(period * size - 1, set, false);
        var pieces = ImmutableArray.CreateBuilder<ImmutableArray<Rational>>(period);
        for (int r = 0; r < period; r++)
        {
            // Newton forward differences of q(j) = p(r + jL), j = 0 .. size - 1
            var differences = new BigInteger[size];
            for (int j = 0; j < size; j++)
            {
                differences[j] = table[r + j * period];
            }

            for (int order = 1; order < size; order++)
            {
                for (int j = size - 1; j >= order; j--)
                {
                    differences[j] -= differences[j - 1];
                }
            }

            // sum of differences[j] * binomial((n - r)/L, j), expanded in powers of n
            var coefficients = new Rational[size];
            var basis = new Rational[size];
            basis[0] = Rational.One;
            for (int j = 0; j < size; j++)
            {
                for (int i = 0; i <= j; i++)
                {
                    coefficients[i] += basis[i] * new Rational(differences[j]);
                }

                if (j == size - 1)
                {
                    break;
                }

                // basis *= (n - r - jL) / ((j + 1) L)
                var shift = new Rational(r + (long)j * period);
                var scale = new Rational((long)(j + 1) * period);
                for (int i = j + 1; i >= 0; i--)
                {
                    basis[i] = ((i > 0 ? basis[i - 1] : Rational.Zero) - shift * basis[i]) / scale;
                }
            }

            pieces.Add([.. coefficients]);
        }

        return new QuasiPolynomial(pieces.MoveToImmutable());
    }

    private static Expression Power(Expression x, int exponent)
        => exponent == 1 ? x : Expression.Pow(x, Expression.Constant(new Rational(exponent)));

    private static ImmutableArray<int> Parts(IEnumerable<int> parts)
    {
        var items = parts.Take(MaxPartItems + 1).ToArray();
        if (items.Length > MaxPartItems)
        {
            throw new ArgumentException($"The set of parts is too long (more than {MaxPartItems} items).", nameof(parts));
        }

        var set = items.Distinct().Order().ToImmutableArray();
        if (set.Length > MaxParts || set is [<= 0, ..])
        {
            throw new ArgumentException($"Parts must be positive and at most {MaxParts} of them.", nameof(parts));
        }

        return set;
    }

    private static void CheckWork(int n, int parts)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(n);
        if (((long)n + 1) * Math.Max(1, parts) > MaxWork)
        {
            throw new ArgumentOutOfRangeException(nameof(n), "n times the number of parts is too large.");
        }
    }

    // a table of n + 1 partition counts: log2 p(m) is below both 3.71 sqrt(m) and (number of parts) * log2(m + 1)
    private static void CheckTable(int n, int parts)
    {
        CheckWork(n, parts);
        double bits = Math.Min(3.71 * Math.Sqrt(n), parts * Math.Log2((double)n + 1));
        if (((double)n + 1) * (bits + 256) > MaxBits)
        {
            throw new ArgumentOutOfRangeException(nameof(n), "The table of counts would be too large.");
        }
    }

    private static BigInteger[] Table(int n, ImmutableArray<int> parts, bool distinct)
    {
        var count = new BigInteger[n + 1];
        count[0] = BigInteger.One;
        foreach (int part in parts.TakeWhile(part => part <= n))
        {
            if (distinct)
            {
                for (int m = n; m >= part; m--)
                {
                    count[m] += count[m - part];
                }
            }
            else
            {
                for (int m = part; m <= n; m++)
                {
                    count[m] += count[m - part];
                }
            }
        }

        return count;
    }
}
