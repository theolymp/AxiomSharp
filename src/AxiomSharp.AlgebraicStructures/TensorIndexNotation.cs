namespace AxiomSharp.AlgebraicStructures;

/// <summary>
/// Index notation for <see cref="Tensor{TScalar}"/>: Kronecker delta, Levi-Civita symbol, Einstein summation, raising and
/// lowering indices with a metric, and the transformation of components under a change of basis.
/// </summary>
/// <remarks>
/// <para>A tensor of type $(r, s)$ has components $T^{i_1 \dots i_r}{}_{j_1 \dots j_s}$ (indices $0, \dots, n-1$); they are stored
/// with the upper indices first. In <see cref="Einstein(string, Tensor{TScalar}[])"/> a factor is labelled like <c>^ij_k</c> (upper $i, j$, lower $k$), and
/// a label that occurs once as an upper and once as a lower index is summed over (Einstein convention):
/// $A^{i}{}_{j} B^{j}{}_{k} = \sum_{j} A^{i}{}_{j} B^{j}{}_{k}$.</para>
/// <para>A metric is a symmetric invertible tensor $g_{ij}$ of type $(0, 2)$ with inverse $g^{ij}$
/// ($g^{ik} g_{kj} = \delta^{i}{}_{j}$). Lowering and raising are $T_{a} = g_{ab} T^{b}$ and $T^{a} = g^{ab} T_{b}$.</para>
/// </remarks>
public partial class Tensor<TScalar>
{
    /// <summary>The scalar field of the components.</summary>
    public IField<TScalar> Field => _field;

    /// <summary>The component $T^{i \dots}{}_{j \dots}$ (upper indices first).</summary>
    public TScalar this[params int[] indices] => GetComponent(indices);

    /// <summary>The value of a scalar, i.e. a tensor of type $(0, 0)$ such as a full contraction.</summary>
    /// <exception cref="InvalidOperationException">The tensor has indices.</exception>
    public TScalar ScalarValue => TotalDegree == 0 ? GetComponent() : throw new InvalidOperationException("Only a (0,0) tensor is a scalar.");

    /// <summary>A tensor of type $(r, s)$ whose components are given by a function of the index tuple (upper indices first).</summary>
    public static Tensor<TScalar> FromComponents(int contravariantDegree, int covariantDegree, int dimension, IField<TScalar> field,
        Func<int[], TScalar> component)
    {
        var t = new Tensor<TScalar>(contravariantDegree, covariantDegree, dimension, field);
        foreach (var index in AllIndices(contravariantDegree + covariantDegree, dimension))
        {
            t.SetComponent(component(index), index);
        }

        return t;
    }

    /// <summary>A tensor of type $(0, 2)$ (for example a metric $g_{ij}$) from the rows of its component matrix.</summary>
    public static Tensor<TScalar> Covariant2(IField<TScalar> field, TScalar[,] components)
    {
        int n = components.GetLength(0);
        if (components.GetLength(1) != n)
        {
            throw new ArgumentException("The component matrix must be square.", nameof(components));
        }

        return FromComponents(0, 2, n, field, ix => components[ix[0], ix[1]]);
    }

    /// <summary>A tensor of type $(1, 1)$ (a linear map $A^{i}{}_{j}$, row $i$, column $j$) from its matrix.</summary>
    public static Tensor<TScalar> Mixed11(IField<TScalar> field, TScalar[,] components)
    {
        int n = components.GetLength(0);
        if (components.GetLength(1) != n)
        {
            throw new ArgumentException("The component matrix must be square.", nameof(components));
        }

        return FromComponents(1, 1, n, field, ix => components[ix[0], ix[1]]);
    }

    /// <summary>A vector $v^{i}$ (type $(1, 0)$) from its components.</summary>
    public static Tensor<TScalar> Vector(IField<TScalar> field, params TScalar[] components)
        => FromComponents(1, 0, components.Length, field, ix => components[ix[0]]);

    /// <summary>The Kronecker delta $\delta^{i}{}_{j}$ ($1$ for $i = j$, else $0$), the identity map as a $(1, 1)$ tensor.</summary>
    public static Tensor<TScalar> KroneckerDelta(int dimension, IField<TScalar> field)
        => FromComponents(1, 1, dimension, field, ix => ix[0] == ix[1] ? field.One! : field.Zero);

    /// <summary>
    /// The Levi-Civita symbol $\varepsilon_{i_1 \dots i_n}$ in dimension $n$: $+1$ for an even permutation of $(0, \dots, n-1)$,
    /// $-1$ for an odd one and $0$ if an index repeats (<see cref="PermutationSign"/>). Covariant (type $(0, n)$) by default,
    /// contravariant $\varepsilon^{i_1 \dots i_n}$ (type $(n, 0)$) on request; it has $n!$ non-zero components.
    /// </summary>
    public static Tensor<TScalar> LeviCivita(int dimension, IField<TScalar> field, bool contravariant = false)
    {
        var minusOne = field.AdditiveInverse(field.One!);
        var t = new Tensor<TScalar>(contravariant ? dimension : 0, contravariant ? 0 : dimension, dimension, field);
        foreach (var p in Permutations(dimension))
        {
            t.SetComponent(PermutationSign(p) > 0 ? field.One! : minusOne, p);
        }

        Steps.Add($"Levi-Civita symbol in dimension {dimension}: sign of each of the {Factorial(dimension)} permutations", rule: "Levi-Civita symbol");
        return t;
    }

    /// <summary>
    /// The sign of the index tuple as a permutation: $(-1)^{\text{number of inversions}}$ if all indices are distinct, else $0$
    /// (an inversion is a pair $k \lt l$ with $i_k \gt i_l$; each transposition changes their number by an odd amount).
    /// </summary>
    public static int PermutationSign(params int[] indices)
    {
        int inversions = 0;
        for (int k = 0; k < indices.Length; k++)
        {
            for (int l = k + 1; l < indices.Length; l++)
            {
                if (indices[k] == indices[l])
                {
                    return 0;
                }

                if (indices[k] > indices[l])
                {
                    inversions++;
                }
            }
        }

        return inversions % 2 == 0 ? 1 : -1;
    }

    /// <summary>
    /// Einstein summation. <paramref name="specification"/> has the form <c>"^i_j,^j_k->^i_k"</c>: one index label string per
    /// factor (upper indices after <c>^</c>, then lower indices after <c>_</c>, one letter per index), then <c>-&gt;</c> and the labels
    /// of the result. Every label that occurs once as an upper and once as a lower index (in the same or different factors) is
    /// summed over $0, \dots, n-1$; every other label must occur exactly once in the factors and once, with the same position,
    /// in the result. An empty result (<c>"...->"</c>) gives a scalar as a $(0, 0)$ tensor.
    /// </summary>
    /// <exception cref="ArgumentException">Malformed specification, wrong number of indices, or a label that violates the convention.</exception>
    public static Tensor<TScalar> Einstein(string specification, params Tensor<TScalar>[] factors)
    {
        var parts = specification.Replace(" ", "").Split("->");
        if (parts.Length != 2)
        {
            throw new ArgumentException("The specification needs exactly one '->'.", nameof(specification));
        }

        var inputs = parts[0].Split(',');
        if (inputs.Length != factors.Length)
        {
            throw new ArgumentException($"{inputs.Length} index strings for {factors.Length} factors.", nameof(specification));
        }

        if (factors.Length == 0)
        {
            throw new ArgumentException("At least one factor is needed.", nameof(factors));
        }

        int n = factors[0].Dimension;
        var field = factors[0]._field;
        var labels = new List<(string Upper, string Lower)>();
        for (int f = 0; f < factors.Length; f++)
        {
            var (upper, lower) = ParseLabels(inputs[f]);
            if (factors[f].Dimension != n)
            {
                throw new ArgumentException("All factors need the same dimension.", nameof(factors));
            }

            if (upper.Length != factors[f].ContravariantDegree || lower.Length != factors[f].CovariantDegree)
            {
                throw new ArgumentException($"Factor {f + 1} has type ({factors[f].ContravariantDegree},{factors[f].CovariantDegree}) but labels '{inputs[f]}'.", nameof(specification));
            }

            labels.Add((upper, lower));
        }
        var (outUpper, outLower) = ParseLabels(parts[1]);
        var upperCount = labels.SelectMany(l => l.Upper).GroupBy(c => c).ToDictionary(g => g.Key, g => g.Count());
        var lowerCount = labels.SelectMany(l => l.Lower).GroupBy(c => c).ToDictionary(g => g.Key, g => g.Count());
        var all = upperCount.Keys.Union(lowerCount.Keys).ToList();
        var summed = new List<char>();
        foreach (var c in all)
        {
            int u = upperCount.GetValueOrDefault(c), l = lowerCount.GetValueOrDefault(c);
            if (u == 1 && l == 1)
            {
                if (outUpper.Contains(c) || outLower.Contains(c))
                {
                    throw new ArgumentException($"The summed label '{c}' cannot be free.", nameof(specification));
                }

                summed.Add(c);
            }
            else if (u + l == 1)
            {
                if (u == 1 ? !outUpper.Contains(c) : !outLower.Contains(c))
                {
                    throw new ArgumentException($"The free label '{c}' must appear in the result in the same position.", nameof(specification));
                }
            }
            else
            {
                throw new ArgumentException($"Label '{c}' occurs {u} time(s) up and {l} time(s) down; the convention allows one of each.", nameof(specification));
            }
        }
        var free = (outUpper + outLower).ToList();
        if (free.Distinct().Count() != free.Count || free.Any(c => !all.Contains(c)))
        {
            throw new ArgumentException("The result labels must be distinct free labels of the factors.", nameof(specification));
        }

        var order = free.Concat(summed).ToList();
        var position = order.Select((c, k) => (c, k)).ToDictionary(t => t.c, t => t.k);
        var maps = labels.Select(l => (l.Upper + l.Lower).Select(c => position[c]).ToArray()).ToList();
        var result = new Tensor<TScalar>(outUpper.Length, outLower.Length, n, field);
        foreach (var freeIndex in AllIndices(free.Count, n))
        {
            var sum = field.Zero;
            foreach (var summedIndex in AllIndices(summed.Count, n))
            {
                var assignment = freeIndex.Concat(summedIndex).ToArray();
                var product = field.One!;
                for (int f = 0; f < factors.Length && !product.Equals(field.Zero); f++)
                {
                    product = field.Multiply(product, factors[f].GetComponent([.. maps[f].Select(k => assignment[k])]));
                }

                sum = field.Add(sum, product);
            }
            result.SetComponent(sum, freeIndex);
        }
        if (Steps.IsRecording)
        {
            Steps.AddFormula($"Einstein summation over {(summed.Count == 0 ? "no index" : string.Join(", ", summed))}",
                $"{Latex(outUpper, outLower, "R")} = {string.Join(" ", labels.Select((l, f) => Latex(l.Upper, l.Lower, $"T_{{{f + 1}}}")))}",
                rule: "Einstein summation convention");
        }

        return result;
    }

    /// <summary>
    /// Contracts the tensor with itself over the given label string, e.g. <c>t.Einstein("^i_i")</c> for the trace; shorthand for
    /// <see cref="Einstein(string, Tensor{TScalar}[])"/> with the free labels in their order of appearance.
    /// </summary>
    public Tensor<TScalar> Einstein(string labels)
    {
        var (upper, lower) = ParseLabels(labels);
        var freeUpper = new string([.. upper.Where(c => !lower.Contains(c))]);
        var freeLower = new string([.. lower.Where(c => !upper.Contains(c))]);
        return Einstein($"{labels}->{(freeUpper.Length > 0 ? "^" + freeUpper : "")}{(freeLower.Length > 0 ? "_" + freeLower : "")}", this);
    }

    /// <summary>
    /// Lowers the upper index number <paramref name="upperIndex"/> (0-based among the upper indices) with the metric:
    /// $T^{\dots}{}_{\dots a} = g_{ab}\, T^{\dots b \dots}{}_{\dots}$. The lowered index becomes the last lower index.
    /// </summary>
    public Tensor<TScalar> LowerIndex(int upperIndex, Tensor<TScalar> metric)
    {
        RequireMetric(metric);
        if (upperIndex < 0 || upperIndex >= ContravariantDegree)
        {
            throw new ArgumentOutOfRangeException(nameof(upperIndex));
        }

        var (u, l) = Labels(ContravariantDegree, CovariantDegree);
        var summed = u[upperIndex];
        var resultUpper = u.Remove(upperIndex, 1);
        return Einstein($"{Spec(u, l)},_Z{summed}->{Spec(resultUpper, l + "Z")}", this, metric);
    }

    /// <summary>
    /// Raises the lower index number <paramref name="lowerIndex"/> with the inverse metric:
    /// $T^{\dots a}{}_{\dots} = g^{ab}\, T^{\dots}{}_{\dots b \dots}$. The raised index becomes the last upper index.
    /// </summary>
    public Tensor<TScalar> RaiseIndex(int lowerIndex, Tensor<TScalar> metric)
    {
        if (lowerIndex < 0 || lowerIndex >= CovariantDegree)
        {
            throw new ArgumentOutOfRangeException(nameof(lowerIndex));
        }

        var inverse = InverseMetric(metric);
        var (u, l) = Labels(ContravariantDegree, CovariantDegree);
        var summed = l[lowerIndex];
        var resultLower = l.Remove(lowerIndex, 1);
        return Einstein($"{Spec(u, l)},^Z{summed}->{Spec(u + "Z", resultLower)}", this, inverse);
    }

    /// <summary>
    /// The inverse metric $g^{ij}$ (type $(2, 0)$) of a metric $g_{ij}$, from the inverse of its component matrix (Gaussian
    /// elimination over the field); it satisfies $g^{ik} g_{kj} = \delta^{i}{}_{j}$.
    /// </summary>
    /// <exception cref="ArgumentException">$g$ is not a symmetric $(0, 2)$ tensor or is degenerate.</exception>
    public static Tensor<TScalar> InverseMetric(Tensor<TScalar> metric)
    {
        RequireMetric(metric);
        int n = metric.Dimension;
        var rows = Enumerable.Range(0, n).Select(i => (IReadOnlyList<TScalar>)[.. Enumerable.Range(0, n).Select(j => metric.GetComponent(i, j))]).ToList();
        var inverse = FieldLinearAlgebra.Inverse(metric._field, rows);
        return FromComponents(2, 0, n, metric._field, ix => inverse[ix[0]][ix[1]]);
    }

    /// <summary>
    /// The components in a new basis $b'_j = \sum_i P^{i}{}_{j}\, b_i$ (column $j$ of <paramref name="basisChange"/> holds the old
    /// coordinates of $b'_j$): upper indices transform with $P^{-1}$, lower ones with $P$,
    /// $T'^{i}{}_{j} = (P^{-1})^{i}{}_{a}\, T^{a}{}_{b}\, P^{b}{}_{j}$ (and likewise for every index). Contractions such as the trace
    /// are invariant.
    /// </summary>
    public Tensor<TScalar> ChangeBasis(TScalar[,] basisChange)
    {
        int n = Dimension;
        if (basisChange.GetLength(0) != n || basisChange.GetLength(1) != n)
        {
            throw new ArgumentException($"Expected a {n}×{n} matrix.", nameof(basisChange));
        }

        var rows = Enumerable.Range(0, n).Select(i => (IReadOnlyList<TScalar>)[.. Enumerable.Range(0, n).Select(j => basisChange[i, j])]).ToList();
        var inv = FieldLinearAlgebra.Inverse(_field, rows);
        var p = Mixed11(_field, basisChange);
        var pInv = FromComponents(1, 1, n, _field, ix => inv[ix[0]][ix[1]]);
        var result = this;
        int r = ContravariantDegree, s = CovariantDegree;
        for (int k = 0; k < r; k++)
        {
            var (u, l) = Labels(r, s);
            var newUpper = u.Remove(k, 1).Insert(k, "Z");
            result = Einstein($"{Spec(u, l)},^Z_{u[k]}->{Spec(newUpper, l)}", result, pInv);
        }
        for (int k = 0; k < s; k++)
        {
            var (u, l) = Labels(r, s);
            var newLower = l.Remove(k, 1).Insert(k, "Z");
            result = Einstein($"{Spec(u, l)},^{l[k]}_Z->{Spec(u, newLower)}", result, p);
        }
        return result;
    }

    /// <summary>True if both tensors have the same type, dimension and components.</summary>
    public bool HasSameComponents(Tensor<TScalar> other)
        => other.ContravariantDegree == ContravariantDegree && other.CovariantDegree == CovariantDegree && other.Dimension == Dimension
           && _components.Count == other._components.Count
           && _components.All(kv => other._components.TryGetValue(kv.Key, out var v) && v.Equals(kv.Value));

    private static void RequireMetric(Tensor<TScalar> metric)
    {
        if (metric.ContravariantDegree != 0 || metric.CovariantDegree != 2)
        {
            throw new ArgumentException("A metric is a tensor of type (0, 2).", nameof(metric));
        }

        int n = metric.Dimension;
        for (int i = 0; i < n; i++)
        {
            for (int j = i + 1; j < n; j++)
            {
                if (!metric.GetComponent(i, j).Equals(metric.GetComponent(j, i)))
                {
                    throw new ArgumentException("A metric must be symmetric.", nameof(metric));
                }
            }
        }
    }

    private static (string Upper, string Lower) ParseLabels(string text)
    {
        string upper = "", lower = "";
        int k = 0;
        if (k < text.Length && text[k] == '^')
        {
            k++; while (k < text.Length && char.IsLetter(text[k]))
            {
                upper += text[k++];
            }
        }
        if (k < text.Length && text[k] == '_')
        {
            k++; while (k < text.Length && char.IsLetter(text[k]))
            {
                lower += text[k++];
            }
        }
        if (k != text.Length)
        {
            throw new ArgumentException($"Index labels '{text}' must have the form ^abc_def (upper indices first).", nameof(text));
        }

        return (upper, lower);
    }

    // labels a, b, c, ... for the indices of a tensor (Z is reserved for helper indices)
    private static (string Upper, string Lower) Labels(int r, int s)
    {
        const string letters = "abcdefghijklmnopqrstuvwxy";
        if (r + s > letters.Length)
        {
            throw new NotSupportedException("Too many indices.");
        }

        return (letters[..r], letters[r..(r + s)]);
    }

    private static string Spec(string upper, string lower)
        => (upper.Length > 0 ? "^" + upper : "") + (lower.Length > 0 ? "_" + lower : "");

    private static string Latex(string upper, string lower, string name)
        => $"{name}{(upper.Length > 0 ? $"^{{{upper}}}" : "")}{(lower.Length > 0 ? $"{{}}_{{{lower}}}" : "")}";

    internal static IEnumerable<int[]> AllIndices(int length, int dimension)
    {
        var index = new int[length];
        if (length > 0 && dimension == 0)
        {
            yield break;
        }

        while (true)
        {
            yield return (int[])index.Clone();
            int k = length - 1;
            while (k >= 0 && ++index[k] == dimension) { index[k] = 0; k--; }
            if (k < 0)
            {
                yield break;
            }
        }
    }

    private static IEnumerable<int[]> Permutations(int n)
    {
        var p = Enumerable.Range(0, n).ToArray();
        while (true)
        {
            yield return (int[])p.Clone();
            int i = n - 2;
            while (i >= 0 && p[i] >= p[i + 1])
            {
                i--;
            }

            if (i < 0)
            {
                yield break;
            }

            int j = n - 1;
            while (p[j] <= p[i])
            {
                j--;
            }

            (p[i], p[j]) = (p[j], p[i]);
            Array.Reverse(p, i + 1, n - i - 1);
        }
    }

    private static long Factorial(int n) => n <= 1 ? 1 : n * Factorial(n - 1);
}
