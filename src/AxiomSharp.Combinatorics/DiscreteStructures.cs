using System.Numerics;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Combinatorics;

/// <summary>
/// Combinatorics and discrete mathematics structures
/// Based on comprehensive discrete mathematics theory
/// </summary>
public static class DiscreteStructures
{
    #region Basic Combinatorics

    /// <summary>
    /// Factorial function n! = n * (n-1) * ... * 1
    /// </summary>
    public static BigInteger Factorial(int n)
    {
        if (n < 0)
        {
            throw new ArgumentException("Factorial undefined for negative numbers");
        }

        BigInteger result = 1;
        for (int i = 2; i <= n; i++)
        {
            result *= i;
        }
        return result;
    }

    /// <summary>
    /// Binomial coefficient C(n,k) = n! / (k! * (n-k)!)
    /// "n choose k"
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

        // Optimize by using smaller k
        k = Math.Min(k, n - k);

        BigInteger result = 1;
        for (int i = 0; i < k; i++)
        {
            result = result * (n - i) / (i + 1);
        }

        return result;
    }

    /// <summary>
    /// Multinomial coefficient n! / (k1! * k2! * ... * km!)
    /// </summary>
    public static BigInteger MultinomialCoefficient(int n, params int[] k)
    {
        if (k.Sum() != n)
        {
            throw new ArgumentException("Sum of k values must equal n");
        }

        var numerator = Factorial(n);
        var denominator = BigInteger.One;

        foreach (var ki in k)
        {
            denominator *= Factorial(ki);
        }

        return numerator / denominator;
    }

    /// <summary>
    /// Stirling numbers of the second kind S(n,k)
    /// Number of ways to partition n objects into k non-empty subsets
    /// </summary>
    public static BigInteger StirlingSecondKind(int n, int k)
    {
        if (n == 0 && k == 0)
        {
            return 1;
        }

        if (n == 0 || k == 0 || k > n)
        {
            return 0;
        }

        if (k == 1 || k == n)
        {
            return 1;
        }

        // Use recurrence: S(n,k) = k*S(n-1,k) + S(n-1,k-1)
        var dp = new BigInteger[n + 1, k + 1];
        dp[0, 0] = 1;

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
    /// Bell numbers B(n) = sum of Stirling numbers S(n,k) for k=0 to n
    /// Number of ways to partition n objects
    /// </summary>
    public static BigInteger BellNumber(int n)
    {
        if (n == 0)
        {
            return 1;
        }

        var bell = new BigInteger[n + 1];
        bell[0] = 1;

        for (int i = 1; i <= n; i++)
        {
            bell[i] = 0;
            for (int k = 0; k < i; k++)
            {
                bell[i] += BinomialCoefficient(i - 1, k) * bell[k];
            }
        }

        return bell[n];
    }

    /// <summary>
    /// Catalan numbers C(n) = (1/(n+1)) * C(2n,n)
    /// </summary>
    public static BigInteger CatalanNumber(int n)
    {
        if (n < 0)
        {
            return 0;
        }

        if (n <= 1)
        {
            return 1;
        }

        return BinomialCoefficient(2 * n, n) / (n + 1);
    }

    /// <summary>
    /// Fibonacci numbers F(n) = F(n-1) + F(n-2)
    /// </summary>
    public static BigInteger Fibonacci(int n)
    {
        if (n < 0)
        {
            throw new ArgumentException("Fibonacci undefined for negative numbers");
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

    /// <summary>
    /// Lucas numbers L(n) = L(n-1) + L(n-2) with L(0)=2, L(1)=1
    /// </summary>
    public static BigInteger LucasNumber(int n)
    {
        if (n < 0)
        {
            throw new ArgumentException("Lucas numbers undefined for negative numbers");
        }

        if (n == 0)
        {
            return 2;
        }

        if (n == 1)
        {
            return 1;
        }

        BigInteger a = 2, b = 1;
        for (int i = 2; i <= n; i++)
        {
            var temp = a + b;
            a = b;
            b = temp;
        }

        return b;
    }

    #endregion

    #region Partitions and Compositions

    /// <summary>
    /// Number of integer partitions of n
    /// </summary>
    public static BigInteger PartitionCount(int n)
    {
        if (n < 0)
        {
            return 0;
        }

        if (n == 0)
        {
            return 1;
        }

        var dp = new BigInteger[n + 1];
        dp[0] = 1;

        for (int i = 1; i <= n; i++)
        {
            for (int j = i; j <= n; j++)
            {
                dp[j] += dp[j - i];
            }
        }

        return dp[n];
    }

    /// <summary>
    /// Generates all integer partitions of n
    /// </summary>
    public static List<List<int>> GeneratePartitions(int n)
    {
        var partitions = new List<List<int>>();
        GeneratePartitionsRecursive(n, n, new List<int>(), partitions);
        return partitions;
    }

    private static void GeneratePartitionsRecursive(int n, int max, List<int> current, List<List<int>> result)
    {
        if (n == 0)
        {
            result.Add(new List<int>(current));
            return;
        }

        for (int i = Math.Min(n, max); i >= 1; i--)
        {
            current.Add(i);
            GeneratePartitionsRecursive(n - i, i, current, result);
            current.RemoveAt(current.Count - 1);
        }
    }

    /// <summary>
    /// Number of compositions of n into k parts
    /// </summary>
    public static BigInteger CompositionCount(int n, int k)
    {
        if (n < 0 || k < 0)
        {
            return 0;
        }

        if (n == 0 && k == 0)
        {
            return 1;
        }

        if (n == 0 || k == 0)
        {
            return 0;
        }

        return BinomialCoefficient(n - 1, k - 1);
    }

    /// <summary>
    /// Generates all compositions of n into k parts
    /// </summary>
    public static List<List<int>> GenerateCompositions(int n, int k)
    {
        var compositions = new List<List<int>>();
        if (n <= 0 || k <= 0)
        {
            return compositions;
        }

        GenerateCompositionsRecursive(n, k, new List<int>(), compositions);
        return compositions;
    }

    private static void GenerateCompositionsRecursive(int n, int k, List<int> current, List<List<int>> result)
    {
        if (k == 1)
        {
            if (n > 0)
            {
                current.Add(n);
                result.Add(new List<int>(current));
                current.RemoveAt(current.Count - 1);
            }
            return;
        }

        for (int i = 1; i < n; i++)
        {
            current.Add(i);
            GenerateCompositionsRecursive(n - i, k - 1, current, result);
            current.RemoveAt(current.Count - 1);
        }
    }

    #endregion

    #region Permutations

    /// <summary>
    /// Number of permutations P(n,k) = n! / (n-k)!
    /// </summary>
    public static BigInteger PermutationCount(int n, int k)
    {
        if (k < 0 || k > n)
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
    /// Generates all permutations of the given collection
    /// </summary>
    public static List<List<T>> GeneratePermutations<T>(IEnumerable<T> collection)
    {
        var items = collection.ToList();
        var permutations = new List<List<T>>();

        GeneratePermutationsRecursive(items, 0, permutations);
        return permutations;
    }

    private static void GeneratePermutationsRecursive<T>(List<T> items, int start, List<List<T>> result)
    {
        if (start == items.Count)
        {
            result.Add(new List<T>(items));
            return;
        }

        for (int i = start; i < items.Count; i++)
        {
            // Swap
            (items[start], items[i]) = (items[i], items[start]);

            GeneratePermutationsRecursive(items, start + 1, result);

            // Backtrack
            (items[start], items[i]) = (items[i], items[start]);
        }
    }

    /// <summary>
    /// Generates k-permutations of n elements
    /// </summary>
    public static List<List<T>> GenerateKPermutations<T>(IEnumerable<T> collection, int k)
    {
        var items = collection.ToList();
        var permutations = new List<List<T>>();

        GenerateKPermutationsRecursive(items, k, new List<T>(), new bool[items.Count], permutations);
        return permutations;
    }

    private static void GenerateKPermutationsRecursive<T>(List<T> items, int k, List<T> current,
        bool[] used, List<List<T>> result)
    {
        if (current.Count == k)
        {
            result.Add(new List<T>(current));
            return;
        }

        for (int i = 0; i < items.Count; i++)
        {
            if (!used[i])
            {
                used[i] = true;
                current.Add(items[i]);

                GenerateKPermutationsRecursive(items, k, current, used, result);

                current.RemoveAt(current.Count - 1);
                used[i] = false;
            }
        }
    }

    #endregion

    #region Derangements

    /// <summary>
    /// Number of derangements of n objects
    /// Derangement = permutation where no element appears in its original position
    /// </summary>
    public static BigInteger DerangementCount(int n)
    {
        if (n < 0)
        {
            return 0;
        }

        if (n == 0)
        {
            return 1;
        }

        if (n == 1)
        {
            return 0;
        }

        // Use recurrence: D(n) = (n-1) * (D(n-1) + D(n-2))
        BigInteger prev2 = 1; // D(0)
        BigInteger prev1 = 0; // D(1)

        for (int i = 2; i <= n; i++)
        {
            var current = (i - 1) * (prev1 + prev2);
            prev2 = prev1;
            prev1 = current;
        }

        return prev1;
    }

    /// <summary>
    /// Generates all derangements of [1, 2, ..., n]
    /// </summary>
    public static List<List<int>> GenerateDerangements(int n)
    {
        var result = new List<List<int>>();
        if (n < 0)
        {
            return result;
        }

        var current = new List<int>(n);
        var used = new bool[n + 1];

        // Backtracking: position i never receives the value i, so no permutation is built just to be discarded.
        void Place(int position)
        {
            if (position > n)
            {
                result.Add(new List<int>(current));
                return;
            }
            for (int v = 1; v <= n; v++)
            {
                if (used[v] || v == position)
                {
                    continue;
                }

                used[v] = true;
                current.Add(v);
                Place(position + 1);
                current.RemoveAt(current.Count - 1);
                used[v] = false;
            }
        }

        Place(1);
        return result;
    }

    #endregion

    #region Set Operations

    /// <summary>
    /// Generates the power set of a collection
    /// </summary>
    public static List<List<T>> PowerSet<T>(IEnumerable<T> collection)
    {
        var items = collection.ToList();
        var powerSet = new List<List<T>>();

        int n = items.Count;
        for (int i = 0; i < (1 << n); i++)
        {
            var subset = new List<T>();
            for (int j = 0; j < n; j++)
            {
                if ((i & (1 << j)) != 0)
                {
                    subset.Add(items[j]);
                }
            }
            powerSet.Add(subset);
        }

        return powerSet;
    }

    /// <summary>
    /// Generates all k-combinations of n elements
    /// </summary>
    public static List<List<T>> GenerateCombinations<T>(IEnumerable<T> collection, int k)
    {
        var items = collection.ToList();
        var combinations = new List<List<T>>();

        GenerateCombinationsRecursive(items, k, 0, new List<T>(), combinations);
        return combinations;
    }

    private static void GenerateCombinationsRecursive<T>(List<T> items, int k, int start,
        List<T> current, List<List<T>> result)
    {
        if (current.Count == k)
        {
            result.Add(new List<T>(current));
            return;
        }

        for (int i = start; i < items.Count; i++)
        {
            current.Add(items[i]);
            GenerateCombinationsRecursive(items, k, i + 1, current, result);
            current.RemoveAt(current.Count - 1);
        }
    }

    /// <summary>
    /// Cartesian product of multiple sets
    /// </summary>
    public static List<List<T>> CartesianProduct<T>(params IEnumerable<T>[] sets)
    {
        if (sets.Length == 0)
        {
            return new List<List<T>> { new List<T>() };
        }

        var result = new List<List<T>> { new List<T>() };

        foreach (var set in sets)
        {
            var newResult = new List<List<T>>();
            foreach (var combination in result)
            {
                foreach (var item in set)
                {
                    var newCombination = new List<T>(combination) { item };
                    newResult.Add(newCombination);
                }
            }
            result = newResult;
        }

        return result;
    }

    #endregion

    #region Inclusion-Exclusion Principle

    /// <summary>
    /// Calculates the size of a union by the inclusion-exclusion principle
    /// $\lvert \bigcup A_i \rvert = \sum_{\emptyset \ne I} (-1)^{\lvert I \rvert + 1} \lvert \bigcap_{i \in I} A_i \rvert$.
    /// </summary>
    /// <remarks>
    /// Every subset $I$ of indices starts its intersection from the first set <em>of that subset</em>. One step per
    /// subset size is reported through <see cref="Steps"/>. At most 30 sets are supported.
    /// </remarks>
    public static int InclusionExclusionUnion<T>(params ISet<T>[] sets)
    {
        if (sets.Length == 0)
        {
            return 0;
        }

        if (sets.Length > 30)
        {
            throw new ArgumentException("At most 30 sets are supported", nameof(sets));
        }

        int n = sets.Length;
        var bySize = new int[n + 1]; // sum of the intersection sizes per subset size

        for (int mask = 1; mask < (1 << n); mask++)
        {
            HashSet<T>? intersection = null;
            int bitCount = 0;

            for (int i = 0; i < n; i++)
            {
                if ((mask & (1 << i)) == 0)
                {
                    continue;
                }

                bitCount++;
                if (intersection is null)
                {
                    intersection = new HashSet<T>(sets[i]);
                }
                else
                {
                    intersection.IntersectWith(sets[i]);
                }
            }

            bySize[bitCount] += intersection!.Count;
        }

        int result = 0;
        for (int size = 1; size <= n; size++)
        {
            int sign = size % 2 == 1 ? 1 : -1;
            result += sign * bySize[size];
            if (Steps.IsRecording)
            {
                Steps.AddFormula($"Intersections of {size} set(s): sizes add up to {bySize[size]}",
                    $@"{(sign > 0 ? "+" : "-")}\,{bySize[size]}", rule: "inclusion-exclusion");
            }
        }

        if (Steps.IsRecording)
        {
            Steps.AddFormula("Size of the union", $@"\left|\bigcup A_i\right| = {result}", rule: "inclusion-exclusion");
        }

        return result;
    }

    #endregion

    #region Recurrence Relations

    /// <summary>
    /// Solves linear homogeneous recurrence relations
    /// Example: a(n) = c1*a(n-1) + c2*a(n-2) + ... + ck*a(n-k)
    /// </summary>
    public static BigInteger SolveLinearRecurrence(int n, BigInteger[] initialValues, BigInteger[] coefficients)
    {
        if (n < initialValues.Length)
        {
            return initialValues[n];
        }

        var dp = new BigInteger[n + 1];
        for (int i = 0; i < initialValues.Length; i++)
        {
            dp[i] = initialValues[i];
        }

        for (int i = initialValues.Length; i <= n; i++)
        {
            dp[i] = 0;
            for (int j = 0; j < coefficients.Length; j++)
            {
                dp[i] += coefficients[j] * dp[i - 1 - j];
            }
        }

        return dp[n];
    }

    #endregion

    #region Generating Functions

    /// <summary>
    /// Coefficient of x^n in the expansion of (1-x)^(-k)
    /// Used for generating functions
    /// </summary>
    public static BigInteger NegativeBinomialCoefficient(int n, int k)
    {
        return BinomialCoefficient(n + k - 1, k - 1);
    }

    /// <summary>
    /// Power series coefficients $c_0, \dots, c_{t-1}$ of the rational function $N(x)/D(x)$, where
    /// <paramref name="numerator"/> and <paramref name="denominator"/> list the polynomial coefficients in
    /// ascending powers ($N = \sum a_i x^i$). They follow from $\sum_{j} d_j c_{m-j} = a_m$, i.e.
    /// $c_m = (a_m - \sum_{j \ge 1} d_j c_{m-j}) / d_0$. The constant term $d_0$ must not be zero.
    /// </summary>
    public static List<Rational> SeriesCoefficients(Rational[] numerator, Rational[] denominator, int terms)
    {
        if (denominator.Length == 0 || denominator[0].IsZero)
        {
            throw new ArgumentException("The constant term of the denominator must not be zero", nameof(denominator));
        }

        if (terms < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(terms));
        }

        var c = new List<Rational>(terms);
        for (int m = 0; m < terms; m++)
        {
            var value = m < numerator.Length ? numerator[m] : Rational.Zero;
            for (int j = 1; j <= m && j < denominator.Length; j++)
            {
                value -= denominator[j] * c[m - j];
            }

            value /= denominator[0];
            c.Add(value);
            if (Steps.IsRecording)
            {
                Steps.AddValue($"Coefficient of x^{m}", $"c_{{{m}}}", value);
            }
        }
        return c;
    }

    /// <summary>
    /// Integer coefficients of the rational generating function $N(x)/D(x)$; see <see cref="SeriesCoefficients"/>.
    /// </summary>
    /// <exception cref="InvalidOperationException">A coefficient is not an integer.</exception>
    public static List<BigInteger> ExtractCoefficients(Rational[] numerator, Rational[] denominator, int terms)
    {
        return SeriesCoefficients(numerator, denominator, terms).Select(r =>
        {
            if (r.Denominator != BigInteger.One)
            {
                throw new InvalidOperationException($"Coefficient {r} is not an integer; use SeriesCoefficients");
            }

            return r.Numerator;
        }).ToList();
    }

    #endregion

    #region Lattice Paths

    /// <summary>
    /// Number of lattice paths from (0,0) to (m,n) using only right and up moves
    /// </summary>
    public static BigInteger LatticePathCount(int m, int n)
    {
        return BinomialCoefficient(m + n, m);
    }

    /// <summary>
    /// Number of Dyck paths of length 2n
    /// Paths from (0,0) to (2n,0) that never go below x-axis
    /// </summary>
    public static BigInteger DyckPathCount(int n)
    {
        return CatalanNumber(n);
    }

    /// <summary>
    /// Generates all lattice paths from (0,0) to (m,n)
    /// </summary>
    public static List<string> GenerateLatticePaths(int m, int n)
    {
        var paths = new List<string>();
        GenerateLatticePathsRecursive(m, n, "", paths);
        return paths;
    }

    private static void GenerateLatticePathsRecursive(int m, int n, string current, List<string> result)
    {
        if (m == 0 && n == 0)
        {
            result.Add(current);
            return;
        }

        if (m > 0)
        {
            GenerateLatticePathsRecursive(m - 1, n, current + "R", result);
        }

        if (n > 0)
        {
            GenerateLatticePathsRecursive(m, n - 1, current + "U", result);
        }
    }

    #endregion
}
