using AxiomSharp.Core.Expressions;

namespace AxiomSharp.Logic;

/// <summary>
/// A product term (implicant) over $n$ variables: the variables whose bit is set in <see cref="Mask"/> are
/// "don't care" (eliminated); on the remaining variables the term equals <see cref="Value"/>.
/// </summary>
/// <param name="Value">Bit pattern of the fixed variables (the first variable is the most significant bit).</param>
/// <param name="Mask">Bits that are eliminated (dashes).</param>
/// <param name="Minterms">The minterm indices (truth table rows) the implicant covers.</param>
public sealed partial record Implicant(int Value, int Mask, IReadOnlyList<int> Minterms)
{
    /// <summary>Number of literals of the term.</summary>
    public int LiteralCount(int variableCount) => variableCount - System.Numerics.BitOperations.PopCount((uint)Mask);

    /// <summary>The term as a string over {0, 1, -}, e.g. <c>1-0</c>.</summary>
    public string ToPattern(int variableCount)
    {
        var chars = new char[variableCount];
        for (int i = 0; i < variableCount; i++)
        {
            int bit = 1 << (variableCount - 1 - i);
            chars[i] = (Mask & bit) != 0 ? '-' : (Value & bit) != 0 ? '1' : '0';
        }
        return new string(chars);
    }
}

/// <summary>Result of a Quine-McCluskey minimization.</summary>
/// <param name="Variables">The variable names, sorted; the first is the most significant bit of a row index.</param>
/// <param name="MinTerms">Rows where the function is 1.</param>
/// <param name="DontCares">Rows that may be 0 or 1.</param>
/// <param name="PrimeImplicants">All prime implicants.</param>
/// <param name="Essential">Prime implicants that are the only cover of some minterm.</param>
/// <param name="Cover">A minimal cover (fewest terms, then fewest literals).</param>
/// <param name="Expression">The minimal sum of products (or product of sums for <see cref="QuineMcCluskey.MinimalCNF"/>).</param>
public sealed partial record MinimizationResult(
    IReadOnlyList<string> Variables,
    IReadOnlyList<int> MinTerms,
    IReadOnlyList<int> DontCares,
    IReadOnlyList<Implicant> PrimeImplicants,
    IReadOnlyList<Implicant> Essential,
    IReadOnlyList<Implicant> Cover,
    BooleanExpression Expression)
{
    /// <summary>
    /// All covers of minimal cost (equally many terms and literals), <see cref="Cover"/> first. Large instances (more than 62 candidate
    /// implicants, or a Petrick product above 200000 terms) are covered by an exact branch and bound search that lists every tie; if
    /// its second pass exceeds the node budget, only <see cref="Cover"/> is listed, and if the first pass exceeds it, <see cref="Cover"/>
    /// is a greedy cover that need not be minimal.
    /// </summary>
    public IReadOnlyList<IReadOnlyList<Implicant>> MinimalCovers { get; init; } = [Cover];

    /// <summary>The minimal sums of products, one per entry of <see cref="MinimalCovers"/>.</summary>
    public IReadOnlyList<BooleanExpression> MinimalExpressions
        => [.. MinimalCovers.Select(c => QuineMcCluskey.BuildExpression(Variables, c, negateLiterals: false))];
}

/// <summary>
/// Minimization of Boolean functions by the Quine-McCluskey method followed by Petrick's method.
/// </summary>
/// <remarks>
/// Phase 1 repeatedly merges implicants that differ in exactly one fixed bit (the groups are formed by the number of
/// ones) until no more merging is possible; the implicants that are never merged are the *prime implicants*.
/// Phase 2 chooses a cheapest set of prime implicants that covers all minterms: essential prime implicants first, then an
/// exhaustive search (Petrick's method with absorption) for the rest. Cost is the number of terms, then the number of
/// literals. The running time is exponential in the number of variables (at most 20 are accepted).
/// </remarks>
public static class QuineMcCluskey
{
    /// <summary>Largest number of variables accepted (the truth table has $2^n$ rows).</summary>
    public const int MaxVariables = 20;

    /// <summary>
    /// Minimal disjunctive normal form (sum of products) of <paramref name="expression"/>; $\bot$ if it is unsatisfiable,
    /// $\top$ for a tautology.
    /// </summary>
    public static BooleanExpression MinimalDNF(BooleanExpression expression) => Minimize(expression).Expression;

    /// <summary>
    /// Minimal conjunctive normal form (product of sums): the minimal sum of products of the complement, negated by
    /// De Morgan's laws.
    /// </summary>
    public static BooleanExpression MinimalCNF(BooleanExpression expression)
    {
        using var section = Steps.Section("Minimal conjunctive normal form via the complement");
        var variables = SortedVariables(expression);
        var (ones, _) = TruthRows(expression, variables);
        var zeros = Enumerable.Range(0, 1 << variables.Count).Except(ones).ToList();
        var result = Minimize(variables, zeros, [], negateLiterals: true);
        return result.Expression;
    }

    /// <summary>Minimizes the function given by <paramref name="expression"/> (sum of products).</summary>
    public static MinimizationResult Minimize(BooleanExpression expression)
    {
        var variables = SortedVariables(expression);
        var (ones, _) = TruthRows(expression, variables);
        return Minimize(variables, ones, [], negateLiterals: false);
    }

    /// <summary>
    /// Minimizes the function over <paramref name="variables"/> that is 1 on <paramref name="minterms"/>, free on
    /// <paramref name="dontCares"/> and 0 elsewhere. Rows are numbered with the first variable as the most significant bit.
    /// </summary>
    public static MinimizationResult Minimize(IReadOnlyList<BooleanExpression> variables, IEnumerable<int> minterms, IEnumerable<int> dontCares)
        => Minimize(BooleanExpression.NamesOf(variables), minterms, dontCares, negateLiterals: false);

    /// <summary>The same with the variables given by name; prefer the variables themselves.</summary>
    public static MinimizationResult Minimize(IReadOnlyList<string> variables, IEnumerable<int> minterms, IEnumerable<int> dontCares)
        => Minimize(variables, minterms, dontCares, negateLiterals: false);

    private static List<string> SortedVariables(BooleanExpression e)
    {
        var variables = e.GetVariables().OrderBy(v => v, StringComparer.Ordinal).ToList();
        if (variables.Count > MaxVariables)
        {
            throw new ArgumentException($"At most {MaxVariables} variables are supported, got {variables.Count}.");
        }

        return variables;
    }

    private static (List<int> Ones, int Rows) TruthRows(BooleanExpression e, List<string> variables)
    {
        int n = variables.Count;
        var ones = new List<int>();
        var assignment = new Dictionary<string, bool>();
        for (int row = 0; row < (1 << n); row++)
        {
            for (int j = 0; j < n; j++)
            {
                assignment[variables[j]] = ((row >> (n - 1 - j)) & 1) == 1;
            }

            if (e.Evaluate(assignment))
            {
                ones.Add(row);
            }
        }
        return (ones, 1 << n);
    }

    private static MinimizationResult Minimize(IReadOnlyList<string> variables, IEnumerable<int> minterms, IEnumerable<int> dontCares, bool negateLiterals)
    {
        int n = variables.Count;
        if (n > MaxVariables)
        {
            throw new ArgumentException($"At most {MaxVariables} variables are supported, got {n}.");
        }

        var ones = minterms.Distinct().Order().ToList();
        var free = dontCares.Distinct().Where(d => !ones.Contains(d)).Order().ToList();
        if (ones.Concat(free).Any(m => m < 0 || m >= (1 << n)))
        {
            throw new ArgumentOutOfRangeException(nameof(minterms), "A minterm index is outside the truth table.");
        }

        using var section = Steps.Section("Quine-McCluskey");
        Steps.AddFormula("Minterms", $@"\sum m({string.Join(", ", ones)})" + (free.Count > 0 ? $@" + d({string.Join(", ", free)})" : ""),
            "truth table");

        var primes = FindPrimeImplicants(n, ones, free);
        var coverable = ones.ToList();
        IReadOnlyList<Implicant> essential;
        IReadOnlyList<IReadOnlyList<Implicant>> covers;

        if (coverable.Count == 0)
        {
            essential = []; covers = [[]];
        }
        else
        {
            (essential, covers) = ChooseCover(primes, coverable, n);
        }
        var cover = covers[0];

        BooleanExpression expression = BuildExpression(variables, cover, negateLiterals);
        if (Steps.IsRecording)
        {
            Steps.AddFormula("Result", BooleanNormalForms.ToLatex(expression), negateLiterals ? "minimal product of sums" : "minimal sum of products");
        }

        return new MinimizationResult(variables, ones, free, primes, essential, cover, expression) { MinimalCovers = covers };
    }

    private static List<Implicant> FindPrimeImplicants(int n, List<int> ones, List<int> free)
    {
        // current generation: (value, mask) -> minterms covered
        var current = new Dictionary<(int Value, int Mask), List<int>>();
        foreach (var m in ones.Concat(free))
        {
            current[(m, 0)] = [m];
        }

        var primes = new List<Implicant>();
        int round = 0;
        while (current.Count > 0)
        {
            using var roundSection = Steps.Section($"Merge round {round++}: implicants with {round - 1} dash(es)");
            var next = new Dictionary<(int Value, int Mask), List<int>>();
            var merged = new HashSet<(int, int)>();

            // group by number of ones in the fixed bits; only neighbouring groups can merge
            var groups = current.Keys.GroupBy(k => System.Numerics.BitOperations.PopCount((uint)k.Value)).ToDictionary(g => g.Key, g => g.ToList());
            foreach (var (count, items) in groups.OrderBy(g => g.Key))
            {
                if (!groups.TryGetValue(count + 1, out var higher))
                {
                    continue;
                }

                foreach (var a in items)
                {
                    foreach (var b in higher)
                    {
                        if (a.Mask != b.Mask)
                        {
                            continue;
                        }

                        int diff = a.Value ^ b.Value;
                        if (System.Numerics.BitOperations.PopCount((uint)diff) != 1)
                        {
                            continue;
                        }

                        var key = (a.Value & ~diff, a.Mask | diff);
                        merged.Add(a); merged.Add(b);
                        if (!next.ContainsKey(key))
                        {
                            next[key] = MergeSorted(current[a], current[b]);
                        }

                        if (Steps.IsRecording)
                        {
                            Steps.AddFormula($"Merge {new Implicant(a.Value, a.Mask, []).ToPattern(n)} and {new Implicant(b.Value, b.Mask, []).ToPattern(n)}",
                                new Implicant(key.Item1, key.Item2, []).ToPattern(n), "adjacency (x p or x not p = x)");
                        }
                    }
                }
            }

            foreach (var (key, minterms) in current)
            {
                if (!merged.Contains(key))
                {
                    var prime = new Implicant(key.Value, key.Mask, minterms);
                    primes.Add(prime);
                    if (Steps.IsRecording)
                    {
                        Steps.AddFormula("Prime implicant", prime.ToPattern(n) + $@" \; \text{{covers }} {string.Join(", ", minterms)}", "prime implicant");
                    }
                }
            }

            current = next;
        }
        return primes;
    }

    /// <summary>The sorted union of two sorted minterm lists (the lists of two merged implicants are disjoint; equal entries are kept once).</summary>
    private static List<int> MergeSorted(List<int> a, List<int> b)
    {
        var r = new List<int>(a.Count + b.Count);
        int i = 0, j = 0;
        while (i < a.Count && j < b.Count)
        {
            int x = a[i], y = b[j];
            if (x < y) { r.Add(x); i++; }
            else if (y < x) { r.Add(y); j++; }
            else { r.Add(x); i++; j++; }
        }
        for (; i < a.Count; i++)
        {
            r.Add(a[i]);
        }

        for (; j < b.Count; j++)
        {
            r.Add(b[j]);
        }

        return r;
    }

    private static (List<Implicant> Essential, IReadOnlyList<IReadOnlyList<Implicant>> Covers) ChooseCover(List<Implicant> primes, List<int> minterms, int n)
    {
        // Essential primes: the only cover of some minterm
        var essential = new List<Implicant>();
        var sets = new Dictionary<Implicant, HashSet<int>>(primes.Count);
        foreach (var p in primes)
        {
            sets[p] = p.Minterms.ToHashSet();
        }

        foreach (var m in minterms)
        {
            var covering = primes.Where(p => sets[p].Contains(m)).ToList();
            if (covering.Count == 1 && !essential.Contains(covering[0]))
            {
                essential.Add(covering[0]);
            }
        }
        if (Steps.IsRecording)
        {
            foreach (var e in essential)
            {
                Steps.AddFormula("Essential prime implicant", e.ToPattern(n), "covering table");
            }
        }

        var covered = new HashSet<int>(essential.SelectMany(e => e.Minterms));
        var remaining = minterms.Where(m => !covered.Contains(m)).ToList();
        var remainingSet = remaining.ToHashSet();
        var candidates = primes.Where(p => !essential.Contains(p) && remainingSet.Overlaps(sets[p])).ToList();

        if (remaining.Count == 0)
        {
            return (essential, [[.. essential]]);
        }

        if (candidates.Count > 62)
        {
            return (essential, WithEssential(essential, BoundedCover(candidates, remaining, n, "More than 62 candidates")));
        }

        // Petrick's method: product over minterms of (sum of covering primes), expanded with absorption.
        // Each product term is a bit set over `candidates`.
        var terms = new List<ulong> { 0UL };
        foreach (var m in remaining)
        {
            var options = Enumerable.Range(0, candidates.Count).Where(i => sets[candidates[i]].Contains(m)).ToList();
            var expanded = new HashSet<ulong>();
            foreach (var t in terms)
            {
                foreach (var o in options)
                {
                    expanded.Add(t | (1UL << o));
                }
            }

            terms = Absorb(expanded);
            if (terms.Count > 200_000)
            {
                return (essential, WithEssential(essential, BoundedCover(candidates, remaining, n, "Petrick's product exceeds 200000 terms")));
            }
        }

        // cheapest product terms: fewest implicants, then fewest literals; absorption keeps every irredundant cover, so all ties are here
        List<Implicant> Pick(ulong t) => [.. candidates.Where((_, i) => (t >> i & 1) == 1)];
        var cheapest = terms.GroupBy(t => (System.Numerics.BitOperations.PopCount(t), Pick(t).Sum(c => c.LiteralCount(n))))
            .MinBy(g => g.Key)!.Order().Select(Pick).ToList();
        if (Steps.IsRecording)
        {
            Steps.Add($"Petrick's method chooses {cheapest[0].Count} further implicant(s): " + string.Join(", ", cheapest[0].Select(c => c.ToPattern(n))), rule: "Petrick's method");
        }

        if (Steps.IsRecording && cheapest.Count > 1)
        {
            Steps.Add($"{cheapest.Count} covers have the same minimal cost", rule: "Petrick's method");
        }

        return (essential, WithEssential(essential, cheapest));
    }

    private static IReadOnlyList<IReadOnlyList<Implicant>> WithEssential(List<Implicant> essential, List<List<Implicant>> chosen)
        => [.. chosen.Select(c => (IReadOnlyList<Implicant>)[.. essential, .. c])];

    private static List<List<Implicant>> BoundedCover(List<Implicant> candidates, List<int> remaining, int n, string reason)
    {
        // Petrick's product is not feasible: exact branch and bound on (implicant count, literal count); the greedy cover
        // seeds the bound and is returned only if the node budget runs out.
        var chosen = new List<Implicant>();
        var left = remaining.ToHashSet();
        while (left.Count > 0)
        {
            var pick = candidates.OrderByDescending(c => c.Minterms.Count(left.Contains)).ThenBy(c => c.LiteralCount(n)).First();
            chosen.Add(pick);
            left.ExceptWith(pick.Minterms);
        }
        var exact = BranchAndBoundCover(candidates, remaining, n, chosen);
        if (exact is null)
        {
            Steps.Add($"{reason}: node budget exceeded, greedy cover with {chosen.Count} further implicant(s)", rule: "greedy covering");
            return [chosen];
        }
        Steps.Add($"{reason}: branch and bound finds a minimal cover with {exact[0].Count} further implicant(s)"
            + (exact.Count > 1 ? $"; {exact.Count} covers of the same cost" : ""), rule: "branch and bound covering");
        return exact;
    }

    /// <summary>
    /// All covers of <paramref name="remaining"/> with minimal cost (implicant count, then literal count), the first one being the
    /// optimum found by the first search; null when that search exceeds its node budget. The second search lists every cover of
    /// the optimal cost; if it exceeds its budget only the optimum is returned.
    /// </summary>
    internal static List<List<Implicant>>? BranchAndBoundCover(List<Implicant> candidates, List<int> remaining, int n, List<Implicant> seed)
    {
        const long NodeBudget = 2_000_000;
        int r = remaining.Count, k = candidates.Count;
        var index = new Dictionary<int, int>();
        for (int i = 0; i < r; i++)
        {
            index[remaining[i]] = i;
        }

        var covers = new int[k][];
        var byRow = new List<int>[r];
        for (int i = 0; i < r; i++)
        {
            byRow[i] = [];
        }

        for (int c = 0; c < k; c++)
        {
            covers[c] = [.. candidates[c].Minterms.Where(index.ContainsKey).Select(m => index[m])];
            foreach (var row in covers[c])
            {
                byRow[row].Add(c);
            }
        }
        int maxSize = covers.Max(c => c.Length);
        var lits = candidates.Select(c => c.LiteralCount(n)).ToArray();
        var count = new int[r];
        var path = new List<int>();
        var blocked = new bool[k];
        var rowOrder = Enumerable.Range(0, r).OrderBy(i => byRow[i].Count).ToArray();
        List<int>? best = null;
        int bestCount = seed.Count + 1, bestLits = int.MaxValue;   // the greedy size is only a bound; it need not be optimal
        var ties = new List<List<int>>();
        var seen = new HashSet<string>();
        bool enumerate = false;   // false: find the optimum; true: list all covers of the optimal cost
        long nodes = 0;
        bool aborted = false;

        static string Key(List<int> set) => string.Join(',', set.Order());

        void Dfs(int uncovered, int used, int literals)
        {
            if (aborted)
            {
                return;
            }

            if (++nodes > NodeBudget) { aborted = true; return; }
            if (uncovered == 0)
            {
                if (!enumerate)
                {
                    if (used < bestCount || (used == bestCount && literals < bestLits)) { best = [.. path]; bestCount = used; bestLits = literals; }
                }
                else if (used == bestCount && literals == bestLits && seen.Add(Key(path)))
                {
                    ties.Add([.. path]);
                }

                return;
            }
            // lower bound: rows whose candidate sets are pairwise disjoint each need their own implicant
            Array.Clear(blocked);
            int independent = 0;
            foreach (int i in rowOrder)
            {
                if (count[i] != 0)
                {
                    continue;
                }

                bool free = true;
                foreach (int c in byRow[i])
                {
                    if (blocked[c]) { free = false; break; }
                }

                if (!free)
                {
                    continue;
                }

                independent++;
                foreach (int c in byRow[i])
                {
                    blocked[c] = true;
                }
            }
            int lower = used + Math.Max(independent, (uncovered + maxSize - 1) / maxSize);
            // a partial cover with more literals than the optimum cannot be a tie, one with equal literals still can
            if (lower > bestCount || (lower == bestCount && (enumerate ? literals > bestLits : literals >= bestLits)))
            {
                return;
            }

            int row = -1, fewest = int.MaxValue;
            for (int i = 0; i < r; i++)
            {
                if (count[i] == 0 && byRow[i].Count < fewest) { fewest = byRow[i].Count; row = i; }
            }

            foreach (int c in byRow[row].OrderByDescending(c => covers[c].Count(x => count[x] == 0)).ThenBy(c => lits[c]))
            {
                int gained = 0;
                foreach (int x in covers[c])
                {
                    if (count[x]++ == 0)
                    {
                        gained++;
                    }
                }

                path.Add(c);
                Dfs(uncovered - gained, used + 1, literals + lits[c]);
                path.RemoveAt(path.Count - 1);
                foreach (int x in covers[c])
                {
                    count[x]--;
                }
            }
        }

        Dfs(r, 0, 0);
        if (aborted || best is null)
        {
            return null;
        }

        var optimum = best!;
        ties.Add([.. optimum]);
        seen.Add(Key(optimum));

        enumerate = true;
        nodes = 0;
        aborted = false;
        Dfs(r, 0, 0);
        if (aborted)
        {
            return [[.. optimum.Select(c => candidates[c])]];
        }

        return [.. ties.Select(t => t.Select(c => candidates[c]).ToList())];
    }

    private static List<ulong> Absorb(HashSet<ulong> sets)
    {
        var sorted = sets.OrderBy(s => System.Numerics.BitOperations.PopCount(s)).ToList();
        var result = new List<ulong>();
        foreach (var s in sorted)
        {
            if (!result.Any(r => (r & s) == r))
            {
                result.Add(s);   // s is a superset of a smaller term: absorbed
            }
        }

        return result;
    }

    internal static BooleanExpression BuildExpression(IReadOnlyList<string> variables, IReadOnlyList<Implicant> cover, bool negateLiterals)
    {
        int n = variables.Count;
        if (cover.Count == 0)
        {
            return negateLiterals ? BooleanExpression.True : BooleanExpression.False;   // no minterms (or no zeros for CNF)
        }

        var terms = new List<BooleanExpression>();
        foreach (var implicant in cover.OrderBy(i => i.Value).ThenBy(i => i.Mask))
        {
            var literals = new List<BooleanExpression>();
            for (int i = 0; i < n; i++)
            {
                int bit = 1 << (n - 1 - i);
                if ((implicant.Mask & bit) != 0)
                {
                    continue;
                }

                bool positive = (implicant.Value & bit) != 0;
                // CNF: a term of the complement function (x1 and not x2) becomes the clause (not x1 or x2)
                if (negateLiterals)
                {
                    positive = !positive;
                }

                var v = BooleanExpression.Variable(variables[i]);
                literals.Add(positive ? v : v.Not());
            }
            if (negateLiterals)
            {
                terms.Add(literals.Count == 0 ? BooleanExpression.False : literals.Aggregate((a, b) => a.Or(b)));
            }
            else
            {
                terms.Add(literals.Count == 0 ? BooleanExpression.True : literals.Aggregate((a, b) => a.And(b)));
            }
        }

        if (negateLiterals)
        {
            return terms.Any(t => t is BooleanConstant { Value: false }) ? BooleanExpression.False : terms.Aggregate((a, b) => a.And(b));
        }

        return terms.Any(t => t is BooleanConstant { Value: true }) ? BooleanExpression.True : terms.Aggregate((a, b) => a.Or(b));
    }
}
