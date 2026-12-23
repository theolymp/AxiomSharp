using System.Collections.Immutable;
using System.Numerics;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Combinatorics;

/// <summary>
/// Combinatorics operations.
/// Implements permutations, variations, combinations, and factorial operations
/// </summary>
public static class Combinatorics
{
    /// <summary>
    /// Computes n! (factorial) using exact BigInteger arithmetic
    /// </summary>
    public static BigInteger Factorial(int n)
    {
        if (n < 0)
        {
            throw new ArgumentException("Factorial is not defined for negative numbers", nameof(n));
        }

        if (n <= 1)
        {
            return 1;
        }

        BigInteger result = 1;
        for (int i = 2; i <= n; i++)
        {
            result *= i;
        }
        return result;
    }

    /// <summary>
    /// Computes double factorial n!! = n · (n-2) · (n-4) · ...
    /// </summary>
    public static BigInteger DoubleFactorial(int n)
    {
        if (n < -1)
        {
            throw new ArgumentException("Double factorial not defined for n < -1", nameof(n));
        }

        if (n <= 1)
        {
            return 1;
        }

        BigInteger result = 1;
        for (int i = n; i > 0; i -= 2)
        {
            result *= i;
        }
        return result;
    }

    /// <summary>
    /// Computes binomial coefficient (n choose k) = n! / (k!(n-k)!)
    /// </summary>
    public static BigInteger BinomialCoefficient(int n, int k)
    {
        if (k < 0 || k > n)
        {
            return 0;
        }

        if (k == 0 || k == n)
        {
            return 1;
        }

        // Optimize by using symmetry: C(n,k) = C(n,n-k)
        if (k > n - k)
        {
            k = n - k;
        }

        BigInteger result = 1;
        for (int i = 0; i < k; i++)
        {
            result = result * (n - i) / (i + 1);
        }

        return result;
    }

    /// <summary>
    /// Computes multinomial coefficient: n! / (k₁! · k₂! · ... · kₘ!)
    /// Used for permutations with repetition
    /// </summary>
    public static BigInteger MultinomialCoefficient(int n, params int[] k)
    {
        if (k.Any(ki => ki < 0))
        {
            throw new ArgumentException("The k values must not be negative", nameof(k));
        }

        if (k.Sum() != n)
        {
            throw new ArgumentException("Sum of k values must equal n");
        }

        var numerator = Factorial(n);
        var denominator = k.Aggregate(BigInteger.One, (acc, ki) => acc * Factorial(ki));

        return numerator / denominator;
    }

    /// <summary>
    /// Computes Stirling number of the second kind S(n,k)
    /// Number of ways to partition n objects into k non-empty subsets
    /// </summary>
    /// <remarks>
    /// Recurrence $S(n,k) = k\,S(n-1,k) + S(n-1,k-1)$. By convention $S(0,0) = 1$ and $S(n,0) = S(0,k) = 0$ otherwise.
    /// </remarks>
    public static BigInteger StirlingSecondKind(int n, int k)
    {
        if (n == 0 && k == 0)
        {
            return 1;
        }

        if (k > n || k <= 0 || n <= 0)
        {
            return 0;
        }

        if (k == 1 || k == n)
        {
            return 1;
        }

        // Use dynamic programming to avoid recomputation
        var dp = new BigInteger[n + 1, k + 1];

        // Base cases
        for (int i = 0; i <= n; i++)
        {
            dp[i, 0] = 0;
        }

        for (int j = 0; j <= k; j++)
        {
            dp[0, j] = 0;
        }

        dp[0, 0] = 1;

        // Fill the table using recurrence: S(n,k) = k*S(n-1,k) + S(n-1,k-1)
        for (int i = 1; i <= n; i++)
        {
            for (int j = 1; j <= Math.Min(i, k); j++)
            {
                dp[i, j] = j * dp[i - 1, j] + dp[i - 1, j - 1];
            }
        }

        return dp[n, k];
    }

    /// <summary>
    /// Computes Bell number B(n) - total number of partitions of n objects
    /// B(n) = Σₖ₌₀ⁿ S(n,k)
    /// </summary>
    public static BigInteger BellNumber(int n)
    {
        if (n == 0)
        {
            return 1;
        }

        BigInteger sum = 0;
        for (int k = 0; k <= n; k++)
        {
            sum += StirlingSecondKind(n, k);
        }
        return sum;
    }

    /// <summary>
    /// Computes Catalan number Cₙ = (1/(n+1)) * (2n choose n)
    /// Number of ways to parenthesize expressions, binary trees, etc.
    /// </summary>
    public static BigInteger CatalanNumber(int n)
    {
        if (n < 0)
        {
            return 0;
        }

        return BinomialCoefficient(2 * n, n) / (n + 1);
    }

    /// <summary>
    /// Computes Fibonacci number using exact arithmetic
    /// F(n) = F(n-1) + F(n-2) with F(0)=0, F(1)=1
    /// </summary>
    public static BigInteger FibonacciNumber(int n)
    {
        if (n < 0)
        {
            throw new ArgumentException("Fibonacci not defined for negative n");
        }

        if (n <= 1)
        {
            return n;
        }

        BigInteger a = 0, b = 1;
        for (int i = 2; i <= n; i++)
        {
            var temp = a + b;
            a = b;
            b = temp;
        }
        return b;
    }
}

/// <summary>
/// Permutation operations.
/// </summary>
public static class Permutations
{
    /// <summary>
    /// Number of permutations of n objects without repetition: P(n) = n!
    /// </summary>
    public static BigInteger WithoutRepetition(int n)
    {
        return Combinatorics.Factorial(n);
    }

    /// <summary>
    /// Number of permutations of n objects with repetition
    /// P(n₁, n₂, ..., nᵣ) = n! / (n₁! · n₂! · ... · nᵣ!)
    /// where n₁ + n₂ + ... + nᵣ = n
    /// </summary>
    public static BigInteger WithRepetition(params int[] repetitions)
    {
        int n = repetitions.Sum();
        return Combinatorics.MultinomialCoefficient(n, repetitions);
    }

    /// <summary>
    /// Generates all permutations of the given collection
    /// </summary>
    public static IEnumerable<ImmutableList<T>> Generate<T>(IEnumerable<T> items)
    {
        var list = items.ToList();

        if (list.Count <= 1)
        {
            yield return list.ToImmutableList();
            yield break;
        }

        for (int i = 0; i < list.Count; i++)
        {
            var current = list[i];
            var remaining = list.Where((_, index) => index != i);

            foreach (var perm in Generate(remaining))
            {
                yield return perm.Insert(0, current);
            }
        }
    }

    /// <summary>
    /// Generates the distinct arrangements of a multiset: equal elements are not distinguished, so the number of
    /// results is the multinomial coefficient $n!/(n_1! \cdots n_r!)$ (see <see cref="WithRepetition"/>).
    /// </summary>
    public static IEnumerable<ImmutableList<T>> GenerateDistinct<T>(IEnumerable<T> items) where T : notnull
    {
        var counts = new Dictionary<T, int>();
        var order = new List<T>();
        int total = 0;
        foreach (var item in items)
        {
            if (!counts.TryAdd(item, 1))
            {
                counts[item]++;
            }
            else
            {
                order.Add(item);
            }

            total++;
        }

        var current = new List<T>(total);
        return Recurse();

        IEnumerable<ImmutableList<T>> Recurse()
        {
            if (current.Count == total)
            {
                yield return current.ToImmutableList();
                yield break;
            }
            foreach (var item in order)
            {
                if (counts[item] == 0)
                {
                    continue;
                }

                counts[item]--;
                current.Add(item);
                foreach (var p in Recurse())
                {
                    yield return p;
                }

                current.RemoveAt(current.Count - 1);
                counts[item]++;
            }
        }
    }
}

/// <summary>
/// Variation operations.
/// </summary>
public static class Variations
{
    /// <summary>
    /// Number of variations of n objects taken k at a time without repetition
    /// V(n,k) = n! / (n-k)!
    /// </summary>
    public static BigInteger WithoutRepetition(int n, int k)
    {
        if (k > n || k < 0)
        {
            return 0;
        }

        if (k == 0)
        {
            return 1;
        }

        BigInteger result = 1;
        for (int i = 0; i < k; i++)
        {
            result *= (n - i);
        }
        return result;
    }

    /// <summary>
    /// Number of variations of n objects taken k at a time with repetition
    /// V(n,k) = nᵏ
    /// </summary>
    public static BigInteger WithRepetition(int n, int k)
    {
        if (n < 0 || k < 0)
        {
            return 0;
        }

        return BigInteger.Pow(n, k); // 0^0 = 1 (the empty word), 0^k = 0 for k > 0
    }

    /// <summary>
    /// Generates all variations of n objects taken k at a time without repetition
    /// </summary>
    public static IEnumerable<ImmutableList<T>> GenerateWithoutRepetition<T>(
        IEnumerable<T> items, int k)
    {
        var list = items.ToList();

        if (k == 0)
        {
            yield return ImmutableList<T>.Empty;
            yield break;
        }

        if (k > list.Count)
        {
            yield break;
        }

        for (int i = 0; i < list.Count; i++)
        {
            var current = list[i];
            var remaining = list.Where((_, index) => index != i);

            foreach (var variation in GenerateWithoutRepetition(remaining, k - 1))
            {
                yield return variation.Insert(0, current);
            }
        }
    }

    /// <summary>
    /// Generates all variations of n objects taken k at a time with repetition
    /// </summary>
    public static IEnumerable<ImmutableList<T>> GenerateWithRepetition<T>(
        IEnumerable<T> items, int k)
    {
        var list = items.ToList();

        if (k == 0)
        {
            yield return ImmutableList<T>.Empty;
            yield break;
        }

        foreach (var item in list)
        {
            foreach (var variation in GenerateWithRepetition(list, k - 1))
            {
                yield return variation.Insert(0, item);
            }
        }
    }
}

/// <summary>
/// Combination operations.
/// </summary>
public static class Combinations
{
    /// <summary>
    /// Number of combinations of n objects taken k at a time without repetition
    /// C(n,k) = (n choose k) = n! / (k!(n-k)!)
    /// </summary>
    public static BigInteger WithoutRepetition(int n, int k)
    {
        return Combinatorics.BinomialCoefficient(n, k);
    }

    /// <summary>
    /// Number of combinations of n objects taken k at a time with repetition
    /// C(n,k) = ((n+k-1) choose k)
    /// </summary>
    public static BigInteger WithRepetition(int n, int k)
    {
        if (n < 0 || k < 0)
        {
            return 0;
        }

        if (k == 0)
        {
            return 1; // exactly one empty selection, also from the empty set
        }

        if (n == 0)
        {
            return 0;
        }

        return Combinatorics.BinomialCoefficient(n + k - 1, k);
    }

    /// <summary>
    /// Generates all combinations of n objects taken k at a time without repetition
    /// </summary>
    public static IEnumerable<ImmutableList<T>> GenerateWithoutRepetition<T>(
        IEnumerable<T> items, int k)
    {
        var list = items.ToList();

        if (k == 0)
        {
            yield return ImmutableList<T>.Empty;
            yield break;
        }

        if (k > list.Count)
        {
            yield break;
        }

        for (int i = 0; i <= list.Count - k; i++)
        {
            var current = list[i];
            var remaining = list.Skip(i + 1);

            foreach (var combination in GenerateWithoutRepetition(remaining, k - 1))
            {
                yield return combination.Insert(0, current);
            }
        }
    }

    /// <summary>
    /// Generates all combinations of n objects taken k at a time with repetition
    /// </summary>
    public static IEnumerable<ImmutableList<T>> GenerateWithRepetition<T>(
        IEnumerable<T> items, int k)
    {
        var list = items.ToList();

        if (k == 0)
        {
            yield return ImmutableList<T>.Empty;
            yield break;
        }

        for (int i = 0; i < list.Count; i++)
        {
            var current = list[i];
            var remaining = list.Skip(i); // Allow repetition

            foreach (var combination in GenerateWithRepetition(remaining, k - 1))
            {
                yield return combination.Insert(0, current);
            }
        }
    }
}

/// <summary>
/// Pascal's triangle for computing binomial coefficients efficiently
/// </summary>
public class PascalsTriangle
{
    private readonly List<List<BigInteger>> _triangle;

    /// <summary>Builds the first <paramref name="maxRows"/> rows ($n = 0, \dots, \text{maxRows}-1$) of Pascal's triangle.</summary>
    public PascalsTriangle(int maxRows = 100)
    {
        _triangle = new List<List<BigInteger>>();
        GenerateTriangle(maxRows);
    }

    private void GenerateTriangle(int rows)
    {
        for (int n = _triangle.Count; n < rows; n++)
        {
            var row = new List<BigInteger>(n + 1);

            for (int k = 0; k <= n; k++)
            {
                if (k == 0 || k == n)
                {
                    row.Add(1);
                }
                else
                {
                    // Pascal's identity: C(n,k) = C(n-1,k-1) + C(n-1,k)
                    row.Add(_triangle[n - 1][k - 1] + _triangle[n - 1][k]);
                }
            }

            _triangle.Add(row);
            if (Steps.IsRecording)
            {
                Steps.AddFormula($"Row {n} of the triangle", string.Join(@" \; ", row), rule: "Pascal identity");
            }
        }
    }

    /// <summary>
    /// Gets binomial coefficient (n choose k) from Pascal's triangle
    /// </summary>
    public BigInteger GetBinomialCoefficient(int n, int k)
    {
        if (n < 0 || k < 0 || k > n)
        {
            return 0;
        }

        if (n >= _triangle.Count)
        {
            // Expand triangle if needed
            GenerateTriangle(n + 1);
        }

        return _triangle[n][k];
    }

    /// <summary>
    /// Gets a complete row of Pascal's triangle
    /// </summary>
    /// <remarks>
    /// Rows beyond those built in the constructor are appended on demand.
    /// </remarks>
    public IReadOnlyList<BigInteger> GetRow(int n)
    {
        if (n < 0)
        {
            return new List<BigInteger>();
        }

        if (n >= _triangle.Count)
        {
            GenerateTriangle(n + 1);
        }

        return _triangle[n].AsReadOnly();
    }

    /// <summary>
    /// Computes binomial expansion coefficients for (a + b)^n
    /// Returns coefficients for a^n, a^(n-1)b, ..., ab^(n-1), b^n
    /// </summary>
    public IReadOnlyList<BigInteger> BinomialExpansionCoefficients(int n)
    {
        return GetRow(n);
    }
}
