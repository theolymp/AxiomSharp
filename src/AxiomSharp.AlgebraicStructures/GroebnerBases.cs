using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Solving;

namespace AxiomSharp.AlgebraicStructures;

/// <summary>
/// Multivariate division, S-polynomials and Gröbner bases over $\mathbb{Q}$ or any field (Buchberger's algorithm with the
/// Gebauer–Möller criteria and the sugar selection strategy).
/// </summary>
/// <remarks>
/// <para>
/// A finite set $G = \{g_1, \dots, g_s\}$ of an ideal $I$ is a Gröbner basis if the leading monomials of $G$ generate the
/// leading-monomial ideal of $I$; equivalently (Buchberger's criterion) every S-polynomial
/// $S(g_i, g_j) = \frac{x^\gamma}{\operatorname{LT}(g_i)} g_i - \frac{x^\gamma}{\operatorname{LT}(g_j)} g_j$,
/// $x^\gamma = \operatorname{lcm}(\operatorname{LM}(g_i), \operatorname{LM}(g_j))$, has remainder 0 on division by $G$.
/// The reduced Gröbner basis (monic, no term of any $g_i$ divisible by the leading monomial of another) is unique for a
/// given ideal and monomial order.
/// </para>
/// <para>
/// Pairs are discarded without reduction by the product criterion ($\operatorname{LM}(g_i)$, $\operatorname{LM}(g_j)$
/// coprime: the S-polynomial reduces to 0) and the chain criterion (some $g_k$ with $\operatorname{LM}(g_k) \mid x^\gamma$
/// whose pairs with $g_i$ and $g_j$ are treated), organised as in the update procedure of Gebauer and Möller. The pair with
/// the smallest sugar (the degree the S-polynomial would have if all inputs were homogenised) is reduced next.
/// </para>
/// <para>
/// Lexicographic and elimination bases of zero-dimensional ideals are computed in the graded reverse lexicographic order and
/// converted (see <see cref="Basis{T}(IEnumerable{MultivariatePolynomial{T}}, GroebnerAlgorithm)"/>).
/// </para>
/// </remarks>
public static partial class Groebner
{
    /// <summary>
    /// Division with remainder $f = \sum_i q_i f_i + r$: repeatedly the leading term of the rest is cancelled by the first
    /// divisor whose leading monomial divides it, or moved into $r$. No term of $r$ is divisible by any
    /// $\operatorname{LM}(f_i)$, and $\operatorname{LM}(q_i f_i) \le \operatorname{LM}(f)$.
    /// </summary>
    public static (IReadOnlyList<MultivariatePolynomial<T>> Quotients, MultivariatePolynomial<T> Remainder) Divide<T>(
        MultivariatePolynomial<T> f, IReadOnlyList<MultivariatePolynomial<T>> divisors)
    {
        ArgumentNullException.ThrowIfNull(f);
        ArgumentNullException.ThrowIfNull(divisors);
        var ring = f.Ring;
        foreach (var divisor in divisors)
        {
            ring = ring.Equals(divisor.Ring) ? ring.Join(divisor.Ring)
                : throw new ArgumentException("All polynomials must belong to the same ring.", nameof(divisors));
        }

        f = ring.Embed(f);
        var nonZero = divisors.Select(ring.Embed).ToList();
        var d = ring.Domain;
        var quotients = nonZero.Select(_ => new Dictionary<Monomial, T>()).ToArray();
        var rest = new Work<T>(f);
        var remainder = new List<(Monomial, T)>();
        while (rest.TryLeading(out var m, out var c))
        {
            int i = nonZero.FindIndex(d => !d.IsZero && d.LeadingMonomial.Divides(m));
            if (i < 0) { remainder.Add((m, c)); rest.Remove(m); continue; }
            WorkBudget.Current?.Charge(SearchStage.Elimination, (long)nonZero[i].Terms.Count * WorkBudget.Words(c));
            var q = m.Divide(nonZero[i].LeadingMonomial);
            var a = d.Multiply(c, Inverse(d, nonZero[i].LeadingCoefficient));
            quotients[i][q] = quotients[i].TryGetValue(q, out var old) ? d.Add(old, a) : a;
            rest.SubtractMultiple(a, q, nonZero[i]);
        }
        return ([.. quotients.Select(ring.FromDictionary)], ring.FromSorted(remainder));
    }

    /// <summary>The remainder of <paramref name="f"/> on division by <paramref name="basis"/> (for a Gröbner basis: the unique normal form).</summary>
    public static MultivariatePolynomial<T> NormalForm<T>(MultivariatePolynomial<T> f, IReadOnlyList<MultivariatePolynomial<T>> basis) => Reduce(f, basis);

    /// <summary>
    /// $S(f, g) = \frac{x^\gamma}{\operatorname{LT}(f)} f - \frac{x^\gamma}{\operatorname{LT}(g)} g$ with
    /// $x^\gamma = \operatorname{lcm}(\operatorname{LM}(f), \operatorname{LM}(g))$: the leading terms cancel.
    /// </summary>
    public static MultivariatePolynomial<T> SPolynomial<T>(MultivariatePolynomial<T> f, MultivariatePolynomial<T> g)
    {
        if (f.IsZero || g.IsZero)
        {
            throw new ArgumentException("S-polynomials need non-zero polynomials.");
        }

        var lcm = f.LeadingMonomial.Lcm(g.LeadingMonomial);
        var d = f.Ring.Domain;
        return Shift(f, lcm.Divide(f.LeadingMonomial), Inverse(d, f.LeadingCoefficient))
             - Shift(g, lcm.Divide(g.LeadingMonomial), Inverse(d, g.LeadingCoefficient));
    }

    /// <summary>True if every S-polynomial of <paramref name="basis"/> reduces to 0 (Buchberger's criterion).</summary>
    public static bool IsGroebnerBasis<T>(IReadOnlyList<MultivariatePolynomial<T>> basis)
    {
        var g = basis.Where(p => !p.IsZero).ToList();
        for (int i = 0; i < g.Count; i++)
        {
            for (int j = i + 1; j < g.Count; j++)
            {
                if (!Reduce(SPolynomial(g[i], g[j]), g).IsZero)
                {
                    return false;
                }
            }
        }

        return true;
    }

    /// <summary>
    /// The reduced Gröbner basis of the ideal generated by <paramref name="generators"/> with respect to their ring's monomial
    /// order, sorted by increasing leading monomial; $\{1\}$ for the whole ring, empty for the zero ideal.
    /// </summary>
    /// <exception cref="ArgumentException">The generators belong to different rings.</exception>
    public static IReadOnlyList<MultivariatePolynomial<T>> Basis<T>(IEnumerable<MultivariatePolynomial<T>> generators) =>
        Basis(generators, GroebnerAlgorithm.Buchberger);

    /// <summary>
    /// The reduced Gröbner basis computed with the chosen <paramref name="algorithm"/> (both give the same unique reduced basis).
    /// </summary>
    /// <remarks>
    /// <para>
    /// For an order that does not compare total degrees first (<see cref="MonomialOrder.Lex"/>,
    /// <see cref="MonomialOrder.Elimination"/>) and a zero-dimensional ideal, <paramref name="algorithm"/> computes the graded
    /// reverse lexicographic basis, which is then converted to the order of the ring by linear algebra in the finite-dimensional
    /// quotient (FGLM, after Faugère, Gianni, Lazard and Mora). The conversion is exact, and the result is the same unique
    /// reduced basis; it avoids the coefficient growth of a direct lexicographic computation. Other ideals, and generators whose
    /// leading monomials are pairwise coprime (already a Gröbner basis), are treated directly in the order of the ring.
    /// </para>
    /// <para>
    /// <see cref="GroebnerAlgorithm.F4"/> treats all critical pairs of minimal sugar at once: the rows
    /// $\frac{x^\gamma}{\operatorname{LM}(g_i)} g_i$ and $\frac{x^\gamma}{\operatorname{LM}(g_j)} g_j$ of every pair are completed by
    /// symbolic preprocessing (for every monomial $m$ that occurs and is divisible by some $\operatorname{LM}(g)$, the reducer
    /// $\frac{m}{\operatorname{LM}(g)} g$ is added), and the resulting Macaulay matrix (columns = monomials in decreasing order) is
    /// brought to row echelon form by exact Gaussian elimination. The rows whose leading monomial is not the leading monomial of an
    /// input row are the new basis elements; every S-polynomial of the batch then top-reduces to 0 modulo the enlarged basis,
    /// which is Buchberger's criterion again. One sparse elimination replaces many polynomial reductions that share reducers.
    /// </para>
    /// </remarks>
    /// <exception cref="ArgumentException">The generators belong to different rings.</exception>
    public static IReadOnlyList<MultivariatePolynomial<T>> Basis<T>(IEnumerable<MultivariatePolynomial<T>> generators, GroebnerAlgorithm algorithm)
    {
        ArgumentNullException.ThrowIfNull(generators);
        var input = generators.ToList();
        if (input.Count == 0)
        {
            return [];
        }

        var ring = input[0].Ring;
        foreach (var p in input)
        {
            ring = ring.Equals(p.Ring) ? ring.Join(p.Ring)
                : throw new ArgumentException("All generators must belong to the same ring.", nameof(generators));
        }

        input = [.. input.Select(ring.Embed)];

        if (algorithm == GroebnerAlgorithm.Modular)
        {
            if (ring is MultivariatePolynomialRing<Rational> q && IsDegreeCompatible(q.Order)
                && TryModularBasis(q, [.. input.Cast<MultivariatePolynomial<Rational>>()], GroebnerAlgorithm.Buchberger, out var modular))
            {
                return (IReadOnlyList<MultivariatePolynomial<T>>)(object)modular;
            }

            algorithm = GroebnerAlgorithm.Buchberger;
        }

        return TryBasisByConversion(ring, input, algorithm, out var converted) ? converted : DirectBasis(ring, input, algorithm);
    }

    /// <summary>Buchberger's algorithm or F4 directly in the order of <paramref name="ring"/>.</summary>
    private static IReadOnlyList<MultivariatePolynomial<T>> DirectBasis<T>(MultivariatePolynomialRing<T> ring,
        List<MultivariatePolynomial<T>> input, GroebnerAlgorithm algorithm)
    {
        var polys = new List<MultivariatePolynomial<T>>();
        var sugar = new List<int>();
        var basis = new List<int>();
        var pairs = new List<Pair>();
        int reductions = 0, zeroReductions = 0, skipped = 0;

        bool Add(MultivariatePolynomial<T> h, int s)
        {
            h = h.MakeMonic();
            polys.Add(h);
            sugar.Add(s);
            int k = polys.Count - 1;
            if (h.IsConstant) { basis.Clear(); basis.Add(k); pairs.Clear(); return true; }
            skipped += Update(k);
            return false;
        }

        int Update(int h)
        {
            var lmH = polys[h].LeadingMonomial;
            int discarded = 0;
            var candidates = basis.Select(g => MakePair(h, g)).ToList();
            var kept = new List<Pair>();
            for (int c = 0; c < candidates.Count; c++)
            {
                var p = candidates[c];
                bool coprime = lmH.IsCoprimeTo(polys[p.J].LeadingMonomial);
                bool covered = !coprime && (candidates.Skip(c + 1).Any(q => q.Lcm.Divides(p.Lcm)) || kept.Any(q => q.Lcm.Divides(p.Lcm)));
                if (covered)
                {
                    discarded++;
                }
                else
                {
                    kept.Add(p);
                }
            }
            var fresh = new List<Pair>();
            foreach (var p in kept)
            {
                if (lmH.IsCoprimeTo(polys[p.J].LeadingMonomial))
                {
                    discarded++;       // product criterion
                }
                else
                {
                    fresh.Add(p);
                }
            }

            int before = pairs.Count;
            pairs.RemoveAll(p => lmH.Divides(p.Lcm)
                && !polys[p.I].LeadingMonomial.Lcm(lmH).Equals(p.Lcm)
                && !lmH.Lcm(polys[p.J].LeadingMonomial).Equals(p.Lcm));            // chain criterion on old pairs
            discarded += before - pairs.Count;
            pairs.AddRange(fresh);
            basis.RemoveAll(g => lmH.Divides(polys[g].LeadingMonomial));
            basis.Add(h);
            return discarded;
        }

        Pair MakePair(int i, int j)
        {
            var lcm = polys[i].LeadingMonomial.Lcm(polys[j].LeadingMonomial);
            int s = Math.Max(sugar[i] - polys[i].LeadingMonomial.TotalDegree, sugar[j] - polys[j].LeadingMonomial.TotalDegree) + lcm.TotalDegree;
            return new Pair(i, j, lcm, s);
        }

        using (Steps.Section(algorithm == GroebnerAlgorithm.F4 ? "F4 algorithm" : "Buchberger's algorithm"))
        {
            foreach (var f in input)
            {
                if (f.IsZero)
                {
                    continue;
                }

                var h = Reduce(f, Current());
                if (h.IsZero)
                {
                    continue;
                }

                if (Add(h, f.TotalDegree))
                {
                    return Finish();
                }
            }
            while (algorithm == GroebnerAlgorithm.F4 && pairs.Count > 0)
            {
                int minSugar = pairs.Min(p => p.Sugar);
                var batch = pairs.Where(p => p.Sugar == minSugar).ToList();
                pairs.RemoveAll(p => p.Sugar == minSugar);
                reductions += batch.Count;
                var fresh = MacaulayReduce(ring, batch.Select(p => (polys[p.I], polys[p.J], p.Lcm)), Current(), out int rows, out int columns);
                if (Steps.IsRecording)
                {
                    Steps.Add($"F4 step (sugar {minSugar}): {batch.Count} pairs, Macaulay matrix {rows} × {columns}, {fresh.Count} new elements", rule: "F4 reduction");
                }

                if (fresh.Count == 0)
                {
                    zeroReductions += batch.Count;
                }

                foreach (var h in fresh)
                {
                    if (Add(h, minSugar))
                    {
                        return Finish();
                    }
                }
            }
            while (pairs.Count > 0)
            {
                int best = 0;
                for (int k = 1; k < pairs.Count; k++)
                {
                    int c = pairs[k].Sugar.CompareTo(pairs[best].Sugar);
                    if (c < 0 || (c == 0 && ring.Order.Compare(pairs[k].Lcm, pairs[best].Lcm) < 0))
                    {
                        best = k;
                    }
                }
                WorkBudget.Current?.Charge(SearchStage.Elimination, pairs.Count);
                var pair = pairs[best];
                pairs.RemoveAt(best);
                reductions++;
                var h = Reduce(SPolynomial(polys[pair.I], polys[pair.J]), Current());
                if (h.IsZero) { zeroReductions++; continue; }
                if (Steps.IsRecording)
                {
                    Steps.AddFormula($"S-polynomial of g{pair.I + 1}, g{pair.J + 1} (sugar {pair.Sugar}) reduces to a new element",
                        $@"g_{{{polys.Count + 1}}} = {h.MakeMonic().ToLatex()}", "Buchberger step");
                }

                if (Add(h, pair.Sugar))
                {
                    return Finish();
                }
            }
            return Finish();
        }

        List<MultivariatePolynomial<T>> Current() => [.. basis.Select(i => polys[i])];

        IReadOnlyList<MultivariatePolynomial<T>> Finish()
        {
            var g = Current();
            if (g.Count == 1 && g[0].IsConstant)
            {
                Steps.Add("A non-zero constant lies in the ideal: the Gröbner basis is {1}", rule: "Buchberger's algorithm");
                return [ring.One];
            }
            var reduced = new List<MultivariatePolynomial<T>>();
            for (int i = 0; i < g.Count; i++)
            {
                var others = g.Where((_, k) => k != i).ToList();
                reduced.Add(Reduce(g[i], others).MakeMonic());
            }
            reduced.Sort((a, b) => ring.Order.Compare(a.LeadingMonomial, b.LeadingMonomial));
            if (Steps.IsRecording)
            {
                Steps.AddFormula($"Reduced Gröbner basis ({ring.Order}); {reductions} S-polynomials reduced ({zeroReductions} to zero), {skipped} pairs skipped by the criteria",
                    @"G = \left\{ " + string.Join(", ", reduced.Select(p => p.ToLatex())) + @" \right\}", "reduced Gröbner basis");
            }

            return reduced;
        }
    }

    private static bool IsDegreeCompatible(MonomialOrder order) => order == MonomialOrder.GradedReverseLex || order == MonomialOrder.GradedLex;

    private readonly record struct Pair(int I, int J, Monomial Lcm, int Sugar);

    /// <summary>
    /// One F4 step: builds the Macaulay matrix of the S-polynomial rows of <paramref name="pairs"/> with symbolic preprocessing
    /// against <paramref name="basis"/>, reduces it to row echelon form and returns the rows with new leading monomials.
    /// </summary>
    private static List<MultivariatePolynomial<T>> MacaulayReduce<T>(MultivariatePolynomialRing<T> ring,
        IEnumerable<(MultivariatePolynomial<T> F, MultivariatePolynomial<T> G, Monomial Lcm)> pairs,
        IReadOnlyList<MultivariatePolynomial<T>> basis, out int rowCount, out int columnCount)
    {
        var rows = new List<MultivariatePolynomial<T>>();
        var seen = new HashSet<(Monomial, MultivariatePolynomial<T>)>();
        bool AddRow(MultivariatePolynomial<T> g, Monomial shift)
        {
            if (!seen.Add((shift, g)))
            {
                return false;
            }

            rows.Add(Shift(g, shift, Inverse(ring.Domain, g.LeadingCoefficient)));
            return true;
        }
        foreach (var (f, g, lcm) in pairs)
        {
            AddRow(f, lcm.Divide(f.LeadingMonomial));
            AddRow(g, lcm.Divide(g.LeadingMonomial));
        }
        var inputLeads = new HashSet<Monomial>(rows.Select(r => r.LeadingMonomial));
        var done = new HashSet<Monomial>(inputLeads);
        var todo = new Stack<Monomial>(rows.SelectMany(r => r.Terms.Select(t => t.Monomial)));
        while (todo.Count > 0)                                       // symbolic preprocessing
        {
            var m = todo.Pop();
            if (!done.Add(m))
            {
                continue;
            }

            var reducer = basis.FirstOrDefault(b => b.LeadingMonomial.Divides(m));
            if (reducer is null || !AddRow(reducer, m.Divide(reducer.LeadingMonomial)))
            {
                continue;
            }

            inputLeads.Add(m);
            foreach (var t in rows[^1].Terms)
            {
                if (!done.Contains(t.Monomial))
                {
                    todo.Push(t.Monomial);
                }
            }
        }
        var columns = done.ToList();
        columns.Sort((a, b) => ring.Order.Compare(b, a));            // column 0 = largest monomial
        var index = new Dictionary<Monomial, int>(columns.Count);
        for (int c = 0; c < columns.Count; c++)
        {
            index[columns[c]] = c;
        }

        rowCount = rows.Count;
        columnCount = columns.Count;

        var d = ring.Domain;
        var pivots = new Dictionary<int, (int[] Cols, T[] Vals)>();
        foreach (var r in rows)
        {
            var cols = r.Terms.Select(t => index[t.Monomial]).ToArray();
            var vals = r.Terms.Select(t => t.Coefficient).ToArray();
            Array.Sort(cols, vals);
            while (cols.Length > 0 && pivots.TryGetValue(cols[0], out var pivot))
            {
                (cols, vals) = SubtractRow(d, cols, vals, vals[0], pivot.Cols, pivot.Vals);
            }

            if (cols.Length == 0)
            {
                continue;
            }

            var lead = vals[0];
            if (!d.AreEqual(lead, d.One))
            {
                var inverse = Inverse(d, lead);
                for (int k = 0; k < vals.Length; k++)
                {
                    vals[k] = d.Multiply(vals[k], inverse);
                }
            }
            pivots[cols[0]] = (cols, vals);
        }
        var fresh = new List<MultivariatePolynomial<T>>();
        foreach (var (lead, (cols, vals)) in pivots.OrderBy(p => p.Key))
        {
            if (!inputLeads.Contains(columns[lead]))
            {
                fresh.Add(ring.FromSorted([.. cols.Select((c, k) => (columns[c], vals[k]))]));
            }
        }

        return fresh;
    }

    /// <summary>The sparse row $a - c\,b$ (columns ascending).</summary>
    private static (int[] Cols, T[] Vals) SubtractRow<T>(ICoefficientRing<T> d, int[] ac, T[] av, T c, int[] bc, T[] bv)
    {
        WorkBudget.Current?.Charge(SearchStage.Elimination, (long)(ac.Length + bc.Length) * WorkBudget.Words(c));
        var cols = new List<int>(ac.Length + bc.Length);
        var vals = new List<T>(ac.Length + bc.Length);
        int i = 0, j = 0;
        while (i < ac.Length || j < bc.Length)
        {
            if (j == bc.Length || (i < ac.Length && ac[i] < bc[j])) { cols.Add(ac[i]); vals.Add(av[i++]); }
            else if (i == ac.Length || bc[j] < ac[i]) { cols.Add(bc[j]); vals.Add(d.Negate(d.Multiply(c, bv[j++]))); }
            else
            {
                var v = d.Subtract(av[i], d.Multiply(c, bv[j]));
                if (!d.IsZero(v)) { cols.Add(ac[i]); vals.Add(v); }
                i++; j++;
            }
        }
        return ([.. cols], [.. vals]);
    }

    /// <summary>Full reduction of $f$ modulo $G$ (every term, not only the leading one).</summary>
    internal static MultivariatePolynomial<T> Reduce<T>(MultivariatePolynomial<T> f, IReadOnlyList<MultivariatePolynomial<T>> basis)
    {
        var domain = f.Ring.Domain;
        var divisors = basis.Where(g => !g.IsZero).ToList();
        var rest = new Work<T>(f);
        var remainder = new List<(Monomial, T)>();
        while (rest.TryLeading(out var m, out var c))
        {
            var g = divisors.Find(g => g.LeadingMonomial.Divides(m));
            if (g is null) { remainder.Add((m, c)); rest.Remove(m); continue; }
            WorkBudget.Current?.Charge(SearchStage.Elimination, (long)g.Terms.Count * WorkBudget.Words(c));
            rest.SubtractMultiple(domain.Multiply(c, Inverse(domain, g.LeadingCoefficient)), m.Divide(g.LeadingMonomial), g);
        }
        return f.Ring.FromSorted(remainder);
    }

    private static MultivariatePolynomial<T> Shift<T>(MultivariatePolynomial<T> f, Monomial m, T c) =>
        f.Ring.FromSorted([.. f.Terms.Select(t => (t.Monomial.Multiply(m), f.Ring.Domain.Multiply(t.Coefficient, c)))]);

    // the inverse of a non-zero coefficient; Gröbner bases need a field
    private static T Inverse<T>(ICoefficientRing<T> d, T a) =>
        d.TryInverse(a, out var inverse) ? inverse
            : throw new InvalidOperationException($"{a} is not invertible: Gröbner bases need coefficients in a field.");

    /// <summary>A mutable polynomial sorted by decreasing monomial, for reductions.</summary>
    private sealed class Work<T>
    {
        private readonly SortedDictionary<Monomial, T> terms;
        private readonly ICoefficientRing<T> d;

        public Work(MultivariatePolynomial<T> f)
        {
            d = f.Ring.Domain;
            var order = f.Ring.Order;
            terms = new SortedDictionary<Monomial, T>(Comparer<Monomial>.Create((a, b) => order.Compare(b, a)));
            foreach (var (m, c) in f.Terms)
            {
                terms[m] = c;
            }
        }

        public bool TryLeading(out Monomial m, out T c)
        {
            foreach (var kv in terms) { m = kv.Key; c = kv.Value; return true; }
            m = null!;
            c = d.Zero;
            return false;
        }

        public void Remove(Monomial m) => terms.Remove(m);

        /// <summary>rest -= a x^q g</summary>
        public void SubtractMultiple(T a, Monomial q, MultivariatePolynomial<T> g)
        {
            foreach (var (m, c) in g.Terms)
            {
                var key = m.Multiply(q);
                var v = d.Subtract(terms.TryGetValue(key, out var old) ? old : d.Zero, d.Multiply(a, c));
                if (d.IsZero(v))
                {
                    terms.Remove(key);
                }
                else
                {
                    terms[key] = v;
                }
            }
        }
    }
}

/// <summary>The algorithm used by <see cref="Groebner.Basis{T}(IEnumerable{MultivariatePolynomial{T}}, GroebnerAlgorithm)"/>.</summary>
public enum GroebnerAlgorithm
{
    /// <summary>Buchberger's algorithm: one S-polynomial at a time, reduced by polynomial division.</summary>
    Buchberger,
    /// <summary>F4: batches of S-polynomials reduced together by Gaussian elimination of a Macaulay matrix.</summary>
    F4,
    /// <summary>
    /// Over $\mathbb{Q}$ and a graded order ($\text{grevlex}$, $\text{grlex}$): Buchberger's algorithm modulo several word primes, Chinese
    /// remaindering and rational reconstruction, verified exactly. Other cases use <see cref="Buchberger"/>.
    /// </summary>
    Modular,
}

/// <summary>The result of <see cref="PolynomialIdeal.Solve"/>.</summary>
/// <param name="Solutions">The rational points of the variety, one dictionary (variable → value) per point.</param>
/// <param name="IsComplete">
/// True if <see cref="Solutions"/> and <see cref="AlgebraicSolutions"/> together describe every complex solution; false only
/// if the factorisation of the eliminant over $\mathbb{Q}$ reached its search limit (a listed family may then be reducible).
/// </param>
/// <param name="LexicographicBasis">The reduced Gröbner basis for the lexicographic order (triangular form of the system).</param>
/// <param name="AlgebraicSolutions">
/// The irrational solutions, exactly: one <see cref="AlgebraicSolution"/> per irreducible factor of degree $d \ge 2$ of the
/// eliminant of the separating element, standing for $d$ conjugate points.
/// </param>
public sealed partial record PolynomialSystemSolution(
    IReadOnlyList<IReadOnlyDictionary<string, Rational>> Solutions,
    bool IsComplete,
    IReadOnlyList<MultivariatePolynomial<Rational>> LexicographicBasis,
    IReadOnlyList<AlgebraicSolution> AlgebraicSolutions)
{
    /// <summary>The number of distinct complex solutions: the rational points plus $d$ for every algebraic family of degree $d$.</summary>
    public int Count => Solutions.Count + AlgebraicSolutions.Sum(s => s.Count);
}

/// <summary>
/// A family of $d$ conjugate solutions of a polynomial system, given exactly in the number field
/// $K = \mathbb{Q}(\theta) = \mathbb{Q}[t]/(q)$, $q$ irreducible of degree $d$: every coordinate is $x_i = g_i(\theta)$ with
/// $g_i \in \mathbb{Q}[t]$ of degree $\lt d$, and the $d$ points are $(g_1(\theta_k), \dots, g_n(\theta_k))$ for the $d$ complex
/// roots $\theta_k$ of $q$ (the embeddings $\theta \mapsto \theta_k$ of $K$ into $\mathbb{C}$).
/// </summary>
/// <param name="Field">The number field $\mathbb{Q}[t]/(q)$.</param>
/// <param name="Coordinates">The coordinates $g_i(\theta)$, variable → element of <paramref name="Field"/>.</param>
public sealed partial record AlgebraicSolution(NumberField Field, IReadOnlyDictionary<string, NumberFieldElement> Coordinates)
{
    /// <summary>The number $d$ of conjugate points ($d = [K : \mathbb{Q}]$).</summary>
    public int Count => Field.Degree;

    /// <summary>The monic irreducible polynomial $q$ whose roots $\theta_k$ give the points.</summary>
    public Polynomial<Rational> MinimalPolynomial => Polynomial.Of([.. Field.Modulus]);

    /// <summary>The value of <paramref name="f"/> at the family: $f(g_1(\theta), \dots, g_n(\theta)) \in K$ (0 for every equation of the system).</summary>
    public NumberFieldElement Evaluate(MultivariatePolynomial<Rational> f)
    {
        var sum = Field.Zero;
        foreach (var (m, c) in f.Terms)
        {
            var term = Field.FromRational(c);
            for (int i = 0; i < m.Count; i++)
            {
                if (m[i] > 0)
                {
                    term *= Coordinates[f.Ring.Variables[i]].Pow(m[i]);
                }
            }

            sum += term;
        }
        return sum;
    }

    /// <summary>
    /// The $d$ points as complex numbers, one dictionary per root $\theta_k$ of $q$ (<see cref="PolynomialRoots.RootsOfFactor"/>).
    /// When $q$ has exact roots in some $\mathbb{Q}(\sqrt{D}, i)$ (degree 2, some quartics) the coordinates are exact radicals
    /// (<see cref="PolynomialRoot.Exact"/>, <see cref="PolynomialRoot.Value"/>); otherwise they are rational approximations with the
    /// guaranteed radius $|g_i(\theta_k) - g_i(z)| \le r \sum_{j \ge 1} j\,|c_j|\,(|z| + r)^{j-1}$ for an approximation $z$ of
    /// $\theta_k$ with error $r$ (mean value bound), made at most $10^{-\text{digits}}$.
    /// </summary>
    public IReadOnlyList<IReadOnlyDictionary<string, PolynomialRoot>> Points(EvaluationContext? context = null)
    {
        int digits = (context ?? EvaluationContext.Empty).Digits;
        var factor = new FactorPower<Polynomial<Rational>>(Polynomial.Of([.. Field.Modulus]), 1, true);
        var roots = PolynomialRoots.RootsOfFactor(factor, context);
        if (roots.Any(r => !r.IsExact))
        {
            // sharpen the roots so that the propagated error (at most r F, F the bound for r = 1) stays below 10^-digits
            var worst = Rational.One;
            foreach (var r in roots)
            {
                foreach (var g in Coordinates.Values)
                {
                    var f = Propagation(g, r.Approximation, Rational.One);
                    if (f > worst)
                    {
                        worst = f;
                    }
                }
            }

            int extra = 1;
            for (var w = worst; w > 1; w /= 10)
            {
                extra++;
            }

            roots = PolynomialRoots.RootsOfFactor(factor, (context ?? EvaluationContext.Empty).WithDigits(digits + extra));
        }
        var result = new List<IReadOnlyDictionary<string, PolynomialRoot>>();
        foreach (var root in roots)
        {
            var point = new Dictionary<string, PolynomialRoot>();
            foreach (var (name, g) in Coordinates)
            {
                if (root.Exact is { } z)
                {
                    var v = AlgebraicNumber.Zero;
                    for (int k = g.Coefficients.Count - 1; k >= 0; k--)
                    {
                        v = v * z + g.Coefficients[k];
                    }

                    var approx = v.Approximate(digits + 2);
                    point[name] = new PolynomialRoot(v.IsRational ? v.A : approx.Re, v.IsReal ? Rational.Zero : approx.Im, Rational.Zero, 1, v);
                }
                else
                {
                    var value = g.Evaluate(root.Approximation);
                    var bound = Propagation(g, root.Approximation, root.ErrorBound);
                    point[name] = new PolynomialRoot(value.Re, root.Imaginary.IsZero ? Rational.Zero : value.Im, bound, 1, null);
                }
            }
            result.Add(point);
        }
        return result;
    }

    // r * sum_j j |c_j| (|z| + r)^(j-1), with |z| <= |Re z| + |Im z|
    private static Rational Propagation(NumberFieldElement g, ComplexOf<Rational> z, Rational r)
    {
        var radius = Rational.Abs(z.Re) + Rational.Abs(z.Im) + r;
        var sum = Rational.Zero;
        var power = Rational.One;
        for (int j = 1; j < g.Coefficients.Count; j++)
        {
            sum += j * Rational.Abs(g.Coefficients[j]) * power;
            power *= radius;
        }
        return r * sum;
    }
}

/// <summary>
/// An ideal $I = \langle f_1, \dots, f_s \rangle \subseteq K[x_1, \dots, x_n]$ over a field $K$, represented by its reduced
/// Gröbner basis: membership, equality, sums, products, intersections, elimination and radical membership. Over
/// $\mathbb{Q}$ use <see cref="PolynomialIdeal"/>, which also solves.
/// </summary>
/// <typeparam name="T">The coefficient field.</typeparam>
public class PolynomialIdeal<T> : IEquatable<PolynomialIdeal<T>>
{
    private IReadOnlyList<MultivariatePolynomial<T>>? basis;

    /// <summary>The ideal generated by <paramref name="generators"/> in <paramref name="ring"/>.</summary>
    public PolynomialIdeal(MultivariatePolynomialRing<T> ring, IEnumerable<MultivariatePolynomial<T>> generators)
    {
        ArgumentNullException.ThrowIfNull(ring);
        ArgumentNullException.ThrowIfNull(generators);
        var list = generators.ToList();
        Ring = list.Aggregate(ring, (joined, g) => joined.Equals(g.Ring) ? joined.Join(g.Ring) : joined);
        Generators = [.. list.Select(Ring.Embed)];
    }

    /// <summary>The ideal generated by <paramref name="generators"/> (at least one, all from the same ring).</summary>
    public PolynomialIdeal(params MultivariatePolynomial<T>[] generators)
        : this(generators.Length > 0 ? generators[0].Ring : throw new ArgumentException("Give the ring for an empty generator list.", nameof(generators)), generators) { }

    /// <summary>Creates an ideal of the same kind (the ℚ subclass keeps its solving members).</summary>
    protected virtual PolynomialIdeal<T> Create(MultivariatePolynomialRing<T> ring, IEnumerable<MultivariatePolynomial<T>> generators) =>
        new(ring, generators);

    /// <summary>The ring.</summary>
    public MultivariatePolynomialRing<T> Ring { get; }

    /// <summary>The given generators.</summary>
    public IReadOnlyList<MultivariatePolynomial<T>> Generators { get; }

    /// <summary>The reduced Gröbner basis for the ring's monomial order (computed on first use).</summary>
    public IReadOnlyList<MultivariatePolynomial<T>> GroebnerBasis => basis ??= Groebner.Basis(Generators);

    /// <summary>True if $I = \mathbb{Q}[x]$, i.e. $1 \in I$ (the system $f_1 = \dots = f_s = 0$ has no complex solution).</summary>
    public bool IsWholeRing => GroebnerBasis is [{ IsConstant: true, IsZero: false }];

    /// <summary>
    /// True if $\mathbb{Q}[x]/I$ is finite-dimensional (finitely many complex solutions): for every variable $x_i$ some
    /// leading monomial of the Gröbner basis is a pure power $x_i^{a}$. The whole ring counts as zero-dimensional.
    /// </summary>
    public bool IsZeroDimensional
    {
        get
        {
            var g = GroebnerBasis;
            if (IsWholeRing)
            {
                return true;
            }

            for (int i = 0; i < Ring.Variables.Count; i++)
            {
                if (!g.Any(p => p.LeadingMonomial[i] > 0 && p.LeadingMonomial[i] == p.LeadingMonomial.TotalDegree))
                {
                    return false;
                }
            }

            return true;
        }
    }

    /// <summary>
    /// The normal form of $f$ modulo $I$: the remainder on division by the Gröbner basis, a canonical representative of
    /// $f + I$.
    /// </summary>
    public MultivariatePolynomial<T> NormalForm(MultivariatePolynomial<T> f) => Groebner.Reduce(Ring.Embed(f), GroebnerBasis);

    /// <summary>Ideal membership: $f \in I$ iff its normal form is 0.</summary>
    public bool Contains(MultivariatePolynomial<T> f) => NormalForm(f).IsZero;

    /// <summary>$J \subseteq I$ (every generator of $J$ lies in $I$).</summary>
    public bool Contains(PolynomialIdeal<T> other) => other.Generators.All(Contains);

    /// <summary>
    /// Radical membership: $f \in \sqrt{I}$ (some power of $f$ lies in $I$, i.e. $f$ vanishes on every complex solution)
    /// iff $1 \in I + \langle 1 - t f \rangle \subseteq \mathbb{Q}[x, t]$.
    /// </summary>
    public bool RadicalContains(MultivariatePolynomial<T> f)
    {
        var t = FreshName();
        var big = new MultivariatePolynomialRing<T>(Ring.Domain, Ring.Order, [.. Ring.Variables, t]).Adopt(Ring);
        var gens = Generators.Select(big.Embed).Append(big.One - big.Variable(t) * big.Embed(f));
        return Create(big, gens).IsWholeRing;
    }

    /// <summary>
    /// The elimination ideal $I \cap \mathbb{Q}[\text{remaining variables}]$, computed with a block order that ranks the
    /// eliminated variables first: the Gröbner basis elements free of them form a Gröbner basis of the elimination ideal.
    /// Geometrically its zero set is the closure of the projection of the solution set.
    /// </summary>
    public PolynomialIdeal<T> Eliminate(params string[] variables)
    {
        foreach (var v in variables)
        {
            Ring.IndexOf(v);
        }

        var rest = Ring.Variables.Where(v => !variables.Contains(v)).ToArray();
        var block = new MultivariatePolynomialRing<T>(Ring.Domain, MonomialOrder.Elimination(variables.Length), [.. variables, .. rest]).Adopt(Ring);
        var g = Groebner.Basis(Generators.Select(block.Embed));
        var target = new MultivariatePolynomialRing<T>(Ring.Domain, Ring.Order, rest).Adopt(Ring);
        var kept = g.Where(p => Enumerable.Range(0, variables.Length).All(i => p.LeadingMonomial[i] == 0)).Select(target.Embed).ToList();
        if (Steps.IsRecording)
        {
            Steps.AddFormula($"Elimination of {string.Join(", ", variables)}: the basis elements free of them",
                (typeof(T) == typeof(Rational) ? @"I \cap \mathbb{Q}[" : @"I \cap K[") + string.Join(", ", rest) + @"] = \left\langle " + string.Join(", ", kept.Select(p => p.ToLatex())) + @" \right\rangle",
                "elimination theorem");
        }

        return Create(target, kept);
    }

    /// <summary>The elimination ideal for typed variables: <c>ideal.Eliminate(x, y)</c>.</summary>
    public PolynomialIdeal<T> Eliminate(params VariableList variables)
    {
        foreach (var v in variables)
        {
            if (Ring.Variables.Contains(v.Name) && (!Ring.Holds(v.Symbol) || variables.Count(w => w.Name == v.Name) > 1))
            {
                throw new ArgumentException(
                    $"'{v.Name}' names several variables; {Ring} has one variable of that name.", nameof(variables));
            }
        }

        return Eliminate(variables.Names);
    }

    /// <summary>$I + J = \langle f_i, g_j \rangle$.</summary>
    public static PolynomialIdeal<T> operator +(PolynomialIdeal<T> a, PolynomialIdeal<T> b) => a.Create(a.Ring, a.Generators.Concat(b.Generators));

    /// <summary>$I J = \langle f_i g_j \rangle$.</summary>
    public static PolynomialIdeal<T> operator *(PolynomialIdeal<T> a, PolynomialIdeal<T> b) =>
        a.Create(a.Ring, a.Generators.SelectMany(f => b.Generators.Select(g => f * a.Ring.Embed(g))));

    /// <summary>$I \cap J = (tI + (1 - t)J) \cap \mathbb{Q}[x]$ (elimination of an auxiliary variable $t$).</summary>
    public PolynomialIdeal<T> Intersect(PolynomialIdeal<T> other)
    {
        var t = FreshName();
        var big = new MultivariatePolynomialRing<T>(Ring.Domain, Ring.Order, [.. Ring.Variables, t]).Adopt(Ring);
        var tv = big.Variable(t);
        var gens = Generators.Select(f => tv * big.Embed(f)).Concat(other.Generators.Select(g => (big.One - tv) * big.Embed(g)));
        var eliminated = Create(big, gens).Eliminate(t);
        return Create(Ring, eliminated.Generators.Select(g => Ring.Embed(g)));
    }

    /// <summary>
    /// The dimension of $\mathbb{Q}[x]/I$ as a vector space for a zero-dimensional ideal: the number of standard monomials
    /// (monomials not divisible by any leading monomial of the Gröbner basis), which form a basis of the quotient. It is the
    /// number of complex solutions counted with multiplicity ($0$ for the whole ring).
    /// </summary>
    /// <exception cref="InvalidOperationException">The ideal is not zero-dimensional.</exception>
    public int QuotientDimension => StandardMonomials(GroebnerBasis).Count;


    private protected void RequireZeroDimensional()
    {
        if (!IsZeroDimensional)
        {
            throw new InvalidOperationException("The ideal is not zero-dimensional: the quotient is infinite-dimensional.");
        }
    }

    // monomials not divisible by any leading monomial, inside the box given by the pure powers x_i^{a_i}
    private protected static List<Monomial> StandardMonomials(IReadOnlyList<MultivariatePolynomial<T>> basis)
    {
        if (basis is [{ IsConstant: true, IsZero: false }])
        {
            return [];
        }

        var ring = basis[0].Ring;
        int n = ring.Variables.Count;
        var bounds = new int[n];
        for (int i = 0; i < n; i++)
        {
            int best = int.MaxValue;
            foreach (var g in basis)
            {
                if (g.LeadingMonomial[i] > 0 && g.LeadingMonomial[i] == g.LeadingMonomial.TotalDegree)
                {
                    best = Math.Min(best, g.LeadingMonomial[i]);
                }
            }

            if (best == int.MaxValue)
            {
                throw new InvalidOperationException("The ideal is not zero-dimensional: the quotient is infinite-dimensional.");
            }

            bounds[i] = best;
        }
        var leading = basis.Select(g => g.LeadingMonomial).ToList();
        var result = new List<Monomial>();
        var e = new int[n];
        while (true)
        {
            var m = new Monomial((int[])e.Clone());
            if (!leading.Any(l => l.Divides(m)))
            {
                result.Add(m);
            }

            int k = 0;
            while (k < n && ++e[k] == bounds[k]) { e[k] = 0; k++; }
            if (k == n)
            {
                break;
            }
        }
        return result;
    }


    private protected string FreshName()
    {
        var name = "t";
        while (Ring.Variables.Contains(name))
        {
            name += "_";
        }

        return name;
    }

    /// <summary>Two ideals of the same ring are equal iff their reduced Gröbner bases coincide.</summary>
    public bool Equals(PolynomialIdeal<T>? other) =>
        other is not null && Ring.Equals(other.Ring) && GroebnerBasis.SequenceEqual(other.GroebnerBasis);

    /// <inheritdoc/>
    public override bool Equals(object? obj) => Equals(obj as PolynomialIdeal<T>);

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        var h = new HashCode();
        foreach (var g in GroebnerBasis)
        {
            h.Add(g);
        }

        return h.ToHashCode();
    }

    /// <summary>E.g. <c>&lt;x^2 - y, x*y - 1&gt;</c>.</summary>
    public override string ToString() => "<" + string.Join(", ", Generators) + ">";
}

/// <summary>
/// An ideal of $\mathbb{Q}[x_1, \dots, x_n]$: everything of <see cref="PolynomialIdeal{T}"/> plus minimal polynomials and exact
/// solving of polynomial systems.
/// </summary>
public sealed partial class PolynomialIdeal : PolynomialIdeal<Rational>
{
    /// <summary>The ideal generated by <paramref name="generators"/> in <paramref name="ring"/>.</summary>
    public PolynomialIdeal(MultivariatePolynomialRing<Rational> ring, IEnumerable<MultivariatePolynomial<Rational>> generators) : base(ring, generators) { }

    /// <summary>The ideal generated by <paramref name="generators"/> (at least one, all from the same ring).</summary>
    public PolynomialIdeal(params MultivariatePolynomial<Rational>[] generators) : base(generators) { }

    /// <inheritdoc/>
    protected override PolynomialIdeal<Rational> Create(MultivariatePolynomialRing<Rational> ring, IEnumerable<MultivariatePolynomial<Rational>> generators) =>
        new PolynomialIdeal(ring, generators);

    /// <inheritdoc cref="PolynomialIdeal{T}.Eliminate(string[])"/>
    public new PolynomialIdeal Eliminate(params string[] variables) => (PolynomialIdeal)base.Eliminate(variables);

    /// <inheritdoc cref="PolynomialIdeal{T}.Eliminate(VariableList)"/>
    public new PolynomialIdeal Eliminate(params VariableList variables) => (PolynomialIdeal)base.Eliminate(variables);

    /// <inheritdoc cref="PolynomialIdeal{T}.Intersect(PolynomialIdeal{T})"/>
    public new PolynomialIdeal Intersect(PolynomialIdeal<Rational> other) => (PolynomialIdeal)base.Intersect(other);

    /// <summary>$I + J = \langle f_i, g_j \rangle$.</summary>
    public static PolynomialIdeal operator +(PolynomialIdeal a, PolynomialIdeal b) => (PolynomialIdeal)((PolynomialIdeal<Rational>)a + b);

    /// <summary>$I J = \langle f_i g_j \rangle$.</summary>
    public static PolynomialIdeal operator *(PolynomialIdeal a, PolynomialIdeal b) => (PolynomialIdeal)((PolynomialIdeal<Rational>)a * b);

    /// <summary>
    /// The minimal polynomial of $f$ in $\mathbb{Q}[x]/I$ for a zero-dimensional ideal: the monic $p$ of least degree with
    /// $p(f) \in I$, found as the first linear dependency among the normal forms of $1, f, f^2, \dots$ (at most
    /// <see cref="PolynomialIdeal{T}.QuotientDimension"/> steps). For $f = x_i$ it generates the elimination ideal $I \cap \mathbb{Q}[x_i]$; its
    /// roots are exactly the values of $f$ at the solutions.
    /// </summary>
    /// <exception cref="InvalidOperationException">The ideal is not zero-dimensional, or it is the whole ring.</exception>
    public Polynomial<Rational> MinimalPolynomial(MultivariatePolynomial<Rational> f)
    {
        if (IsWholeRing)
        {
            throw new InvalidOperationException("The quotient by the whole ring is zero; there is no minimal polynomial.");
        }

        RequireZeroDimensional();
        return new PowerBasis().MinimalPolynomial(Ring.Embed(f), GroebnerBasis);
    }

    /// <summary>
    /// Solves $f_1 = \dots = f_s = 0$ exactly for a zero-dimensional ideal: all complex solutions, the rational ones as
    /// rational points and the others as <see cref="AlgebraicSolution"/> families over number fields (radical by Seidenberg's
    /// lemma, a separating linear form $u$, the coordinates as polynomials in $u$, and the factorisation of the minimal
    /// polynomial of $u$; see the module documentation).
    /// </summary>
    /// <exception cref="InvalidOperationException">The ideal is not zero-dimensional (infinitely many solutions; see <see cref="Decompose"/>).</exception>
    public PolynomialSystemSolution Solve()
    {
        var lexRing = Ring.WithOrder(MonomialOrder.Lex);
        var lexBasis = Groebner.Basis(Generators.Select(lexRing.Embed));
        var lexIdeal = new PolynomialIdeal(lexRing, lexBasis);
        if (!lexIdeal.IsZeroDimensional)
        {
            throw new InvalidOperationException("The ideal is not zero-dimensional: the system has infinitely many complex solutions (see Decompose).");
        }

        var solutions = new List<IReadOnlyDictionary<string, Rational>>();
        var families = new List<AlgebraicSolution>();
        if (lexIdeal.IsWholeRing)
        {
            return new PolynomialSystemSolution(solutions, true, lexBasis, families);
        }

        int n = Ring.Variables.Count;

        // 1. radical: add the square-free parts of the eliminants p_i(x_i) (Seidenberg's lemma)
        var basis = lexBasis;
        var q = RationalPolynomials.Ring;
        var extra = new List<MultivariatePolynomial<Rational>>();
        for (int i = 0; i < n; i++)
        {
            var p = new PowerBasis().MinimalPolynomial(lexRing.Variable(i), basis);
            if (q.IsSquareFree(p))
            {
                continue;
            }

            var reduced = q.MakeMonic(q.DivideExact(p, q.Gcd(p, p.Derivative())));
            extra.Add(FromUnivariate(lexRing, i, reduced));
            if (Steps.IsRecording)
            {
                Steps.AddFormula($"Eliminant in {Ring.Variables[i]} has repeated roots: add its square-free part",
                    $@"{p.ToLatex()} \;\to\; {reduced.ToLatex()}", "radical (Seidenberg)");
            }
        }
        if (extra.Count > 0)
        {
            // from the generators: their graded basis is far cheaper than one of the lexicographic basis with its large coefficients
            basis = Groebner.Basis(Generators.Select(lexRing.Embed).Concat(extra));
        }

        int dimension = StandardMonomials(basis).Count;
        Steps.Add($"The radical has {dimension} standard monomials: the system has {dimension} distinct complex solutions", rule: "dimension of the quotient");

        // 2. separating element u: its minimal polynomial has degree dim Q[x]/sqrt(I)
        PowerBasis? powers = null;
        Polynomial<Rational>? minimal = null;
        MultivariatePolynomial<Rational>? u = null;
        foreach (var candidate in SeparatingCandidates(lexRing, dimension))
        {
            var pb = new PowerBasis();
            var m = pb.MinimalPolynomial(candidate, basis);
            if (m.Degree != dimension)
            {
                continue;
            }

            (powers, minimal, u) = (pb, m, candidate);
            break;
        }
        if (powers is null || minimal is null || u is null)
        {
            throw new InvalidOperationException("No separating linear form was found.");
        }

        if (Steps.IsRecording)
        {
            Steps.AddFormula($"Separating element u = {u}: its minimal polynomial (in x = u) has degree {dimension}",
                $"q = {minimal.ToLatex()}", "separating element");
        }

        // 3. coordinates x_i = g_i(u) in the basis 1, u, ..., u^(D-1) of the quotient
        var coordinates = new Polynomial<Rational>[n];
        for (int i = 0; i < n; i++)
        {
            coordinates[i] = powers.Express(Groebner.Reduce(lexRing.Variable(i), basis));
            if (Steps.IsRecording)
            {
                Steps.AddFormula($"Coordinate {Ring.Variables[i]} as a polynomial in x = u", $"{Ring.Variables[i]} = {coordinates[i].ToLatex()}",
                    "rational univariate representation");
            }
        }

        // 4. one solution family per irreducible factor of q
        var factorisation = RationalPolynomials.Factor(minimal);
        foreach (var factor in factorisation.Factors)
        {
            if (factor.Factor.Degree == 1)
            {
                var root = -factor.Factor[0] / factor.Factor[1];
                var point = new Dictionary<string, Rational>();
                for (int i = 0; i < n; i++)
                {
                    point[Ring.Variables[i]] = coordinates[i].Evaluate(root);
                }

                solutions.Add(point);
                Steps.Add($"u = {root}: rational solution ({string.Join(", ", point.Values)})", rule: "rational univariate representation");
                continue;
            }
            var field = new NumberField([.. factor.Factor.Coefficients]);
            var values = new Dictionary<string, NumberFieldElement>();
            for (int i = 0; i < n; i++)
            {
                values[Ring.Variables[i]] = field.FromPolynomial([.. coordinates[i].Coefficients]);
            }

            families.Add(new AlgebraicSolution(field, values));
            if (Steps.IsRecording)
            {
                Steps.AddFormula($"{factor.Factor.Degree} conjugate solutions, θ a root of {factor.Factor}",
                    string.Join(@",\; ", values.Select(v => $"{v.Key} = {AlgebraicNumberField.Format(v.Value, latex: true)}")), "number field");
            }
        }
        return new PolynomialSystemSolution(solutions, factorisation.IsComplete, lexBasis, families);
    }

    // x_n, x_{n-1}, ..., x_1, then x_n + c x_{n-1} + c^2 x_{n-2} + ... for c = 1, 2, ...: for D distinct points at most
    // (n - 1) D (D - 1) / 2 values of c fail to separate them (each pair excludes the roots of a polynomial of degree <= n - 1 in c)
    private static IEnumerable<MultivariatePolynomial<Rational>> SeparatingCandidates(MultivariatePolynomialRing<Rational> ring, int dimension)
    {
        int n = ring.Variables.Count;
        for (int i = n - 1; i >= 0; i--)
        {
            yield return ring.Variable(i);
        }

        long limit = (long)(n - 1) * dimension * (dimension - 1) / 2 + 1;
        for (long c = 1; c <= limit; c++)
        {
            var form = ring.Zero;
            var weight = Rational.One;
            for (int i = n - 1; i >= 0; i--)
            {
                form += weight * ring.Variable(i);
                weight *= c;
            }
            yield return form;
        }
    }

    private static MultivariatePolynomial<Rational> FromUnivariate(MultivariatePolynomialRing<Rational> ring, int variable, Polynomial<Rational> p)
    {
        var result = ring.Zero;
        var x = ring.Variable(variable);
        for (int k = p.Degree; k >= 0; k--)
        {
            result = result * x + p[k];
        }

        return result;
    }
    /// <summary>
    /// Incremental row echelon form of the normal forms of $1, u, u^2, \dots$ in $\mathbb{Q}[x]/I$; each row remembers
    /// which combination of powers it is.
    /// </summary>
    private sealed class PowerBasis
    {
        private readonly List<(Monomial Pivot, Dictionary<Monomial, Rational> Row, Rational[] Combination)> rows = [];

        /// <summary>Adds the normal forms of $u^k$ until one depends on the previous ones; the dependency is the minimal polynomial.</summary>
        public Polynomial<Rational> MinimalPolynomial(MultivariatePolynomial<Rational> u, IReadOnlyList<MultivariatePolynomial<Rational>> basis)
        {
            var power = Groebner.Reduce(u.Ring.One, basis);
            for (int k = 0; ; k++)
            {
                var combination = new Rational[k + 1];
                Array.Fill(combination, Rational.Zero);
                combination[k] = Rational.One;
                var v = ToDictionary(power);
                WorkBudget.Current?.Charge(SearchStage.Elimination, (rows.Count + 1L) * (v.Count + 1));
                Eliminate(v, combination);
                if (v.Count == 0)
                {
                    return Polynomial.Of(combination);
                }

                rows.Add((v.Keys.First(), v, combination));
                power = Groebner.Reduce(power * u, basis);
            }
        }

        /// <summary>The coefficients $a_k$ with $v = \sum_k a_k u^k$ (the rows must span $v$).</summary>
        public Polynomial<Rational> Express(MultivariatePolynomial<Rational> value)
        {
            var combination = new Rational[rows.Count];
            Array.Fill(combination, Rational.Zero);
            var v = ToDictionary(value);
            Eliminate(v, combination);
            if (v.Count != 0)
            {
                throw new InvalidOperationException("The value is not in the span of the powers.");
            }

            return Polynomial.Of([.. combination.Select(c => -c)]);
        }

        private void Eliminate(Dictionary<Monomial, Rational> v, Rational[] combination)
        {
            foreach (var (pivot, row, rowCombination) in rows)
            {
                if (!v.TryGetValue(pivot, out var a))
                {
                    continue;
                }

                var f = a / row[pivot];
                WorkBudget.Current?.Charge(SearchStage.Elimination, (long)row.Count * WorkBudget.Words(f));
                foreach (var (m, c) in row)
                {
                    var value = (v.TryGetValue(m, out var old) ? old : Rational.Zero) - f * c;
                    if (value.IsZero)
                    {
                        v.Remove(m);
                    }
                    else
                    {
                        v[m] = value;
                    }
                }
                for (int j = 0; j < rowCombination.Length; j++)
                {
                    combination[j] -= f * rowCombination[j];
                }
            }
        }

        private static Dictionary<Monomial, Rational> ToDictionary(MultivariatePolynomial<Rational> p)
        {
            var d = new Dictionary<Monomial, Rational>();
            foreach (var (m, c) in p.Terms)
            {
                d[m] = c;
            }

            return d;
        }
    }
}
