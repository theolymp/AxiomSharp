using System.Numerics;

namespace AxiomSharp.AlgebraicStructures;

/// <summary>
/// A finite group given by its elements and operation (equivalently its Cayley table). The constructor checks the
/// group axioms exactly: closure, a two-sided identity, two-sided inverses and associativity.
/// </summary>
/// <remarks>
/// Associativity is decided by Light's test: the set $A = \{a : (x a) y = x (a y)\ \forall x, y\}$ is closed under the
/// operation (for $a, b \in A$: $(x(ab))y = ((xa)b)y = (xa)(by) = x(a(by)) = x((ab)y)$), so it suffices to test the
/// $n^2$ pairs for each element of a generating set. The generators are chosen greedily (an element outside the span of the
/// previous ones); for a group every new generator at least doubles the subgroup, so at most $\log_2 n$ generators and
/// $O(n^2 \log n)$ products are needed instead of $n^3$. The table holds $n^2$ indices, which limits the order to
/// <see cref="MaxOrder"/> $= 4096$.
/// </remarks>
/// <typeparam name="T">Element type.</typeparam>
public sealed class CayleyTableGroup<T> : Group<T> where T : IEquatable<T>
{
    private readonly List<T> _elements;
    private readonly Dictionary<T, int> _index;
    private readonly int[,] _table;
    private readonly int[] _inverse;
    private readonly int _identity;
    private readonly string _symbol;

    /// <summary>The largest supported order (the table needs $n^2$ entries).</summary>
    public const int MaxOrder = 4096;

    /// <summary>Builds the group from its elements and operation; throws <see cref="ArgumentException"/> if an axiom fails.</summary>
    public CayleyTableGroup(IEnumerable<T> elements, Func<T, T, T> operation, string symbol = "·")
    {
        _elements = elements.Distinct().ToList();
        int n = _elements.Count;
        if (n == 0)
        {
            throw new ArgumentException("A group is not empty.", nameof(elements));
        }

        if (n > MaxOrder)
        {
            throw new ArgumentException($"Cayley-table groups are limited to {MaxOrder} elements.", nameof(elements));
        }

        _index = _elements.Select((e, i) => (e, i)).ToDictionary(x => x.e, x => x.i);
        _table = new int[n, n];
        for (int i = 0; i < n; i++)
        {
            for (int j = 0; j < n; j++)
            {
                var product = operation(_elements[i], _elements[j]);
                if (!_index.TryGetValue(product, out int k))
                {
                    throw new ArgumentException($"Not closed: {_elements[i]} {symbol} {_elements[j]} = {product} is not an element.", nameof(operation));
                }

                _table[i, j] = k;
            }
        }

        _symbol = symbol;
        (_identity, _inverse) = CheckAxioms(_table, i => _elements[i]!.ToString()!);
    }

    /// <summary>
    /// Builds the group on the elements $0, \dots, n-1$ from a Cayley table: <c>table[i, j]</c> is the product $i \cdot j$.
    /// </summary>
    public static CayleyTableGroup<int> FromTable(int[,] table)
    {
        int n = table.GetLength(0);
        if (table.GetLength(1) != n)
        {
            throw new ArgumentException("The Cayley table must be square.", nameof(table));
        }

        var copy = (int[,])table.Clone();
        return new CayleyTableGroup<int>(Enumerable.Range(0, n), (a, b) => copy[a, b]);
    }

    /// <summary>The Cayley table as indices into <see cref="Elements"/>: entry $(i,j)$ is the index of $g_i \cdot g_j$.</summary>
    public int[,] Table => (int[,])_table.Clone();

    /// <inheritdoc/>
    public override IEnumerable<T> Elements => _elements;
    /// <inheritdoc/>
    public override T Identity => _elements[_identity];
    /// <inheritdoc/>
    public override string OperationSymbol => _symbol;
    /// <inheritdoc/>
    public override int? Order => _elements.Count;
    /// <inheritdoc/>
    public override bool Contains(T element) => _index.ContainsKey(element);
    /// <inheritdoc/>
    public override T Operation(T left, T right) => _elements[_table[IndexOf(left), IndexOf(right)]];
    /// <inheritdoc/>
    public override T Inverse(T element) => _elements[_inverse[IndexOf(element)]];
    /// <summary>The axioms were verified exactly by the constructor.</summary>
    public override bool VerifyAxioms() => true;

    private int IndexOf(T element)
        => _index.TryGetValue(element, out int i) ? i : throw new ArgumentException($"{element} is not an element of the group.");

    internal static (int Identity, int[] Inverse) CheckAxioms(int[,] table, Func<int, string> name)
    {
        int n = table.GetLength(0);
        int identity = -1;
        for (int e = 0; e < n && identity < 0; e++)
        {
            bool ok = true;
            for (int a = 0; a < n && ok; a++)
            {
                ok = table[e, a] == a && table[a, e] == a;
            }

            if (ok)
            {
                identity = e;
            }
        }
        if (identity < 0)
        {
            throw new ArgumentException("There is no identity element.");
        }

        var inverse = new int[n];
        for (int a = 0; a < n; a++)
        {
            inverse[a] = -1;
            for (int b = 0; b < n; b++)
            {
                if (table[a, b] == identity && table[b, a] == identity) { inverse[a] = b; break; }
            }

            if (inverse[a] < 0)
            {
                throw new ArgumentException($"{name(a)} has no inverse.");
            }
        }
        foreach (var g in GreedyGenerators(n, identity, (a, b) => table[a, b]))   // Light's associativity test
        {
            for (int a = 0; a < n; a++)
            {
                int ag = table[a, g];
                for (int c = 0; c < n; c++)
                {
                    if (table[ag, c] != table[a, table[g, c]])
                    {
                        throw new ArgumentException($"Not associative: ({name(a)} {name(g)}) {name(c)} ≠ {name(a)} ({name(g)} {name(c)}).");
                    }
                }
            }
        }

        return (identity, inverse);
    }

    /// <summary>
    /// Indices of a generating set of $\{0, \dots, n-1\}$ under <paramref name="op"/>: each generator is the first element not
    /// yet reached by right multiplications of the identity with the previous generators.
    /// </summary>
    internal static List<int> GreedyGenerators(int n, int identity, Func<int, int, int> op)
    {
        var reached = new bool[n];
        var span = new List<int> { identity };
        reached[identity] = true;
        var generators = new List<int>();
        for (int g = 0; g < n; g++)
        {
            if (reached[g])
            {
                continue;
            }

            generators.Add(g);
            for (int i = 0; i < span.Count; i++)
            {
                foreach (var s in generators)
                {
                    int p = op(span[i], s);
                    if (!reached[p]) { reached[p] = true; span.Add(p); }
                }
            }
        }
        return generators;
    }
}

/// <summary>A subgroup $H \le G$, carrying the operation of its parent group.</summary>
/// <typeparam name="T">Element type.</typeparam>
public sealed class Subgroup<T> : Group<T> where T : IEquatable<T>
{
    private readonly List<T> _elements;
    private readonly HashSet<T> _set;

    internal Subgroup(IGroup<T> parent, List<T> elements)
    {
        Parent = parent;
        _elements = elements;
        _set = [.. elements];
    }

    /// <summary>The group $G$ containing this subgroup.</summary>
    public IGroup<T> Parent { get; }
    /// <inheritdoc/>
    public override IEnumerable<T> Elements => _elements;
    /// <inheritdoc/>
    public override T Identity => Parent.Identity;
    /// <inheritdoc/>
    public override string OperationSymbol => Parent.OperationSymbol;
    /// <inheritdoc/>
    public override int? Order => _elements.Count;
    /// <inheritdoc/>
    public override bool Contains(T element) => _set.Contains(element);
    /// <inheritdoc/>
    public override T Operation(T left, T right) => Parent.Operation(left, right);
    /// <inheritdoc/>
    public override T Inverse(T element) => Parent.Inverse(element);
    /// <summary>Lists the elements, e.g. <c>{e, r^2}</c>.</summary>
    public override string ToString() => "{" + string.Join(", ", _elements) + "}";
}

/// <summary>A coset $gH$ (or $Hg$): a set of group elements with a representative. Equal cosets compare equal.</summary>
/// <typeparam name="T">Element type.</typeparam>
public sealed class Coset<T> : IEquatable<Coset<T>> where T : IEquatable<T>
{
    internal Coset(T representative, IReadOnlyList<T> elements)
    {
        Representative = representative;
        Elements = elements;
        Set = [.. elements];
    }

    /// <summary>A representative $g$ of the coset.</summary>
    public T Representative { get; }
    /// <summary>The elements of the coset.</summary>
    public IReadOnlyList<T> Elements { get; }
    internal ImmutableHashSet<T> Set { get; }

    /// <summary>True if <paramref name="element"/> lies in the coset.</summary>
    public bool Contains(T element) => Set.Contains(element);
    /// <summary>Set equality.</summary>
    public bool Equals(Coset<T>? other) => other is not null && Set.SetEquals(other.Set);
    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is Coset<T> c && Equals(c);
    /// <summary>Order-independent hash of the elements.</summary>
    public override int GetHashCode() => Set.Aggregate(Set.Count, (h, e) => h ^ e.GetHashCode());
    /// <summary>The representative followed by <c>H</c>, e.g. <c>(1 2)H</c>.</summary>
    public override string ToString() => $"{Representative}H";
}

/// <summary>
/// The quotient group $G/N$ of a finite group by a normal subgroup $N$: the cosets $gN$ with $(aN)(bN) = (ab)N$; its order is
/// $[G:N] = |G|/|N|$.
/// </summary>
/// <typeparam name="T">Element type of $G$.</typeparam>
public sealed class QuotientGroup<T> : Group<Coset<T>> where T : IEquatable<T>
{
    private readonly IGroup<T> _group;
    private readonly List<Coset<T>> _cosets;
    private readonly Dictionary<T, Coset<T>> _cosetOf = [];

    internal QuotientGroup(IGroup<T> group, Subgroup<T> normal, List<Coset<T>> cosets)
    {
        _group = group;
        Normal = normal;
        _cosets = cosets;
        foreach (var c in cosets)
        {
            foreach (var e in c.Elements)
            {
                _cosetOf[e] = c;
            }
        }
    }

    /// <summary>The normal subgroup $N$.</summary>
    public Subgroup<T> Normal { get; }
    /// <summary>The coset $gN$ containing $g$.</summary>
    public Coset<T> CosetOf(T element) => _cosetOf[element];
    /// <inheritdoc/>
    public override IEnumerable<Coset<T>> Elements => _cosets;
    /// <inheritdoc/>
    public override Coset<T> Identity => _cosetOf[_group.Identity];
    /// <inheritdoc/>
    public override string OperationSymbol => _group.OperationSymbol;
    /// <inheritdoc/>
    public override int? Order => _cosets.Count;
    /// <inheritdoc/>
    public override bool Contains(Coset<T> element) => _cosets.Contains(element);
    /// <summary>$(aN)(bN) = (ab)N$, well defined because $N$ is normal.</summary>
    public override Coset<T> Operation(Coset<T> left, Coset<T> right)
        => _cosetOf[_group.Operation(left.Representative, right.Representative)];
    /// <summary>$(aN)^{-1} = a^{-1}N$.</summary>
    public override Coset<T> Inverse(Coset<T> element) => _cosetOf[_group.Inverse(element.Representative)];
}

/// <summary>The result of checking Lagrange's theorem $|G| = [G:H] \cdot |H|$ for a subgroup.</summary>
/// <param name="GroupOrder">$|G|$.</param>
/// <param name="SubgroupOrder">$|H|$.</param>
/// <param name="Index">The number of left cosets $[G:H]$.</param>
/// <param name="CosetsPartitionGroup">True if the left cosets are pairwise disjoint, of size $|H|$, and cover $G$.</param>
public sealed record LagrangeCheck(int GroupOrder, int SubgroupOrder, int Index, bool CosetsPartitionGroup)
{
    /// <summary>True if $|G| = [G:H] \cdot |H|$ and the cosets partition $G$.</summary>
    public bool Holds => CosetsPartitionGroup && GroupOrder == Index * SubgroupOrder;
}

/// <summary>
/// Algorithms for finite groups given as <see cref="IGroup{T}"/>: element orders, generated subgroups, cosets, Lagrange's
/// theorem, normality, quotient groups, centre and conjugacy classes. All methods enumerate the group, so they need a
/// finite group with an enumerable carrier set.
/// </summary>
public static class GroupTheory
{
    /// <summary>
    /// A generating set of a finite group chosen greedily: each generator is the first listed element outside the subgroup
    /// generated by the previous ones. Every new generator at least doubles that subgroup (Lagrange), so there are at most
    /// $\log_2 |G|$ generators.
    /// </summary>
    public static IReadOnlyList<T> GeneratingSet<T>(this IGroup<T> group, IEnumerable<T>? elements = null) where T : IEquatable<T>
        => GreedyGenerators(elements ?? group.Elements, group.Identity, group.Operation);

    internal static List<T> GreedyGenerators<T>(IEnumerable<T> elements, T identity, Func<T, T, T> op) where T : IEquatable<T>
    {
        var reached = new HashSet<T> { identity };
        var span = new List<T> { identity };
        var generators = new List<T>();
        foreach (var g in elements)
        {
            if (reached.Contains(g))
            {
                continue;
            }

            generators.Add(g);
            for (int i = 0; i < span.Count; i++)
            {
                foreach (var s in generators)
                {
                    var p = op(span[i], s);
                    if (reached.Add(p))
                    {
                        span.Add(p);
                    }
                }
            }
        }
        return generators;
    }

    /// <summary>The order of $a$: the least $k \ge 1$ with $a^k = e$.</summary>
    public static int ElementOrder<T>(this IGroup<T> group, T a) where T : IEquatable<T>
    {
        int limit = RequireFinite(group);
        var power = a;
        for (int k = 1; k <= limit; k++)
        {
            if (power.Equals(group.Identity))
            {
                return k;
            }

            power = group.Operation(power, a);
        }
        throw new InvalidOperationException($"{a} has no finite order ≤ |G|; the group operation is inconsistent.");
    }

    /// <summary>
    /// The subgroup $\langle g_1, \dots, g_k \rangle$: the closure of $\{e, g_1, \dots, g_k\}$ under multiplication by the
    /// generators (in a finite group inverses are powers, so this is the generated subgroup).
    /// </summary>
    public static Subgroup<T> GenerateSubgroup<T>(this IGroup<T> group, params T[] generators) where T : IEquatable<T>
    {
        RequireFinite(group);
        var elements = new List<T> { group.Identity };
        var seen = new HashSet<T> { group.Identity };
        for (int i = 0; i < elements.Count; i++)
        {
            foreach (var g in generators)
            {
                var product = group.Operation(elements[i], g);
                if (seen.Add(product))
                {
                    elements.Add(product);
                }
            }
        }

        Steps.Add($"Subgroup generated by {string.Join(", ", generators)}: order {elements.Count}", rule: "generated subgroup");
        return new Subgroup<T>(group, elements);
    }

    /// <summary>The subgroup with the given elements; throws <see cref="ArgumentException"/> if they do not form one.</summary>
    public static Subgroup<T> AsSubgroup<T>(this IGroup<T> group, IEnumerable<T> elements) where T : IEquatable<T>
    {
        var list = elements.Distinct().ToList();
        if (!group.IsSubgroup(list))
        {
            throw new ArgumentException("The elements do not form a subgroup.", nameof(elements));
        }

        return new Subgroup<T>(group, list);
    }

    /// <summary>Subgroup test: $H \ne \emptyset$, $H \subseteq G$ and $a b^{-1} \in H$ for all $a, b \in H$.</summary>
    public static bool IsSubgroup<T>(this IGroup<T> group, IEnumerable<T> subset) where T : IEquatable<T>
    {
        var h = subset.ToHashSet();
        if (h.Count == 0 || !h.All(group.Contains))
        {
            return false;
        }

        foreach (var a in h)
        {
            foreach (var b in h)
            {
                if (!h.Contains(group.Operation(a, group.Inverse(b))))
                {
                    return false;
                }
            }
        }

        return true;
    }

    /// <summary>The left coset $aH = \{ah : h \in H\}$.</summary>
    public static Coset<T> LeftCoset<T>(this IGroup<T> group, T a, IGroup<T> subgroup) where T : IEquatable<T>
        => new(a, subgroup.Elements.Select(h => group.Operation(a, h)).ToList());

    /// <summary>The right coset $Ha = \{ha : h \in H\}$.</summary>
    public static Coset<T> RightCoset<T>(this IGroup<T> group, T a, IGroup<T> subgroup) where T : IEquatable<T>
        => new(a, subgroup.Elements.Select(h => group.Operation(h, a)).ToList());

    /// <summary>The distinct left cosets $aH$, each represented by its first element in the order of <c>Elements</c>.</summary>
    public static IReadOnlyList<Coset<T>> LeftCosets<T>(this IGroup<T> group, IGroup<T> subgroup) where T : IEquatable<T>
        => Cosets(group, subgroup, left: true);

    /// <summary>The distinct right cosets $Ha$.</summary>
    public static IReadOnlyList<Coset<T>> RightCosets<T>(this IGroup<T> group, IGroup<T> subgroup) where T : IEquatable<T>
        => Cosets(group, subgroup, left: false);

    private static List<Coset<T>> Cosets<T>(IGroup<T> group, IGroup<T> subgroup, bool left) where T : IEquatable<T>
    {
        RequireFinite(group);
        var covered = new HashSet<T>();
        var result = new List<Coset<T>>();
        foreach (var a in group.Elements)
        {
            if (covered.Contains(a))
            {
                continue;
            }

            var coset = left ? group.LeftCoset(a, subgroup) : group.RightCoset(a, subgroup);
            result.Add(coset);
            covered.UnionWith(coset.Elements);
        }
        return result;
    }

    /// <summary>The index $[G:H]$, the number of left cosets.</summary>
    public static int Index<T>(this IGroup<T> group, IGroup<T> subgroup) where T : IEquatable<T> => group.LeftCosets(subgroup).Count;

    /// <summary>
    /// Verifies Lagrange's theorem for $H \le G$: the left cosets partition $G$ into $[G:H]$ classes of size $|H|$, so
    /// $|G| = [G:H] \cdot |H|$ and $|H|$ divides $|G|$.
    /// </summary>
    public static LagrangeCheck CheckLagrange<T>(this IGroup<T> group, IGroup<T> subgroup) where T : IEquatable<T>
    {
        int n = RequireFinite(group);
        int h = subgroup.Elements.Count();
        var cosets = group.LeftCosets(subgroup);
        var union = new HashSet<T>();
        bool partition = true;
        foreach (var c in cosets)
        {
            partition &= c.Set.Count == h;
            foreach (var e in c.Set)
            {
                partition &= union.Add(e);
            }
        }
        partition &= union.Count == n;
        var result = new LagrangeCheck(n, h, cosets.Count, partition);
        Steps.AddFormula("Lagrange's theorem", $@"|G| = {n} = [G:H] \cdot |H| = {cosets.Count} \cdot {h}", "Lagrange's theorem");
        return result;
    }

    /// <summary>Normality test $N \trianglelefteq G$: $g n g^{-1} \in N$ for all $g \in G$, $n \in N$ (equivalently $gN = Ng$).</summary>
    public static bool IsNormalSubgroup<T>(this IGroup<T> group, IGroup<T> subgroup) where T : IEquatable<T>
    {
        RequireFinite(group);
        foreach (var g in group.Elements)
        {
            var gInverse = group.Inverse(g);
            foreach (var n in subgroup.Elements)
            {
                if (!subgroup.Contains(group.Operation(group.Operation(g, n), gInverse)))
                {
                    Steps.Add($"{g} {n} {g}⁻¹ is not in the subgroup: not normal", rule: "normal subgroup test");
                    return false;
                }
            }
        }
        return true;
    }

    /// <summary>The quotient group $G/N$; throws <see cref="ArgumentException"/> if $N$ is not normal.</summary>
    public static QuotientGroup<T> Quotient<T>(this IGroup<T> group, Subgroup<T> normal) where T : IEquatable<T>
    {
        if (!group.IsNormalSubgroup(normal))
        {
            throw new ArgumentException("The subgroup is not normal.", nameof(normal));
        }

        var cosets = Cosets(group, normal, left: true);
        Steps.Add($"Quotient group G/N of order {cosets.Count} = |G|/|N|", rule: "quotient group");
        return new QuotientGroup<T>(group, normal, cosets);
    }

    /// <summary>The centre $Z(G) = \{z : zg = gz \ \forall g\}$.</summary>
    public static Subgroup<T> Center<T>(this IGroup<T> group) where T : IEquatable<T>
    {
        RequireFinite(group);
        var all = group.Elements.ToList();
        var z = all.Where(a => all.All(g => group.Operation(a, g).Equals(group.Operation(g, a)))).ToList();
        return new Subgroup<T>(group, z);
    }

    /// <summary>The conjugacy classes $\{g a g^{-1} : g \in G\}$; their sizes divide $|G|$ (class equation).</summary>
    public static IReadOnlyList<IReadOnlyList<T>> ConjugacyClasses<T>(this IGroup<T> group) where T : IEquatable<T>
    {
        RequireFinite(group);
        var all = group.Elements.ToList();
        var covered = new HashSet<T>();
        var result = new List<IReadOnlyList<T>>();
        foreach (var a in all)
        {
            if (covered.Contains(a))
            {
                continue;
            }

            var cls = all.Select(g => group.Operation(group.Operation(g, a), group.Inverse(g))).Distinct().ToList();
            covered.UnionWith(cls);
            result.Add(cls);
        }
        return result;
    }

    /// <summary>True if some element generates $G$, i.e. has order $|G|$.</summary>
    public static bool IsCyclic<T>(this IGroup<T> group) where T : IEquatable<T>
    {
        int n = RequireFinite(group);
        return group.Elements.Any(a => group.ElementOrder(a) == n);
    }

    private static int RequireFinite<T>(IGroup<T> group) where T : IEquatable<T>
        => group.Order ?? throw new NotSupportedException("The group algorithms need a finite group.");
}

/// <summary>
/// A permutation $\sigma$ of $\{1, \dots, n\}$. Composition follows the convention of mappings:
/// $(\sigma \circ \tau)(i) = \sigma(\tau(i))$, i.e. $\tau$ is applied first.
/// </summary>
public sealed class Permutation : IEquatable<Permutation>
{
    private readonly int[] _images; // 0-based: _images[i] = sigma(i+1) - 1

    private Permutation(int[] images) => _images = images;

    /// <summary>The degree $n$ (number of points).</summary>
    public int Degree => _images.Length;

    /// <summary>The identity permutation of $\{1, \dots, n\}$.</summary>
    public static Permutation Identity(int n) => new(Enumerable.Range(0, n).ToArray());

    /// <summary>The permutation with $\sigma(i) =$ <c>images[i-1]</c> (one-line notation, 1-based).</summary>
    public static Permutation FromImages(params int[] images)
    {
        var a = images.Select(x => x - 1).ToArray();
        if (a.Any(x => x < 0 || x >= a.Length) || a.Distinct().Count() != a.Length)
        {
            throw new ArgumentException("The images must be a rearrangement of 1..n.", nameof(images));
        }

        return new(a);
    }

    /// <summary>The product of disjoint or overlapping cycles on $\{1, \dots, n\}$, applied right to left.</summary>
    public static Permutation FromCycles(int n, params int[][] cycles)
    {
        var result = Identity(n);
        for (int c = cycles.Length - 1; c >= 0; c--)
        {
            var cycle = cycles[c];
            var a = Enumerable.Range(0, n).ToArray();
            if (cycle.Any(x => x < 1 || x > n) || cycle.Distinct().Count() != cycle.Length)
            {
                throw new ArgumentException($"Invalid cycle ({string.Join(" ", cycle)}) for degree {n}.", nameof(cycles));
            }

            for (int i = 0; i < cycle.Length; i++)
            {
                a[cycle[i] - 1] = cycle[(i + 1) % cycle.Length] - 1;
            }

            result = new Permutation(a).Compose(result);
        }
        return result;
    }

    /// <summary>Parses cycle notation such as <c>(1 2 3)(4 5)</c> (spaces or commas inside a cycle; <c>()</c> is the identity).</summary>
    public static Permutation Parse(string cycleNotation, int n)
    {
        var cycles = new List<int[]>();
        foreach (var part in cycleNotation.Split(')', StringSplitOptions.RemoveEmptyEntries))
        {
            var body = part.Trim().TrimStart('(');
            if (body.Length == 0)
            {
                continue;
            }

            cycles.Add(body.Split([' ', ','], StringSplitOptions.RemoveEmptyEntries).Select(int.Parse).ToArray());
        }
        return FromCycles(n, [.. cycles]);
    }

    /// <summary>The image $\sigma(i)$ of the point $i \in \{1, \dots, n\}$.</summary>
    public int this[int point] => _images[point - 1] + 1;

    /// <summary>0-based image, for the group algorithms.</summary>
    internal int Map(int point0) => _images[point0];

    /// <summary>True for the identity permutation.</summary>
    public bool IsIdentity
    {
        get
        {
            for (int i = 0; i < _images.Length; i++)
            {
                if (_images[i] != i)
                {
                    return false;
                }
            }

            return true;
        }
    }

    /// <summary>One-line notation $(\sigma(1), \dots, \sigma(n))$.</summary>
    public ImmutableArray<int> Images => [.. _images.Select(x => x + 1)];

    /// <summary>The composition $\sigma \circ \tau$ ($\tau$ first).</summary>
    public Permutation Compose(Permutation other)
    {
        if (other.Degree != Degree)
        {
            throw new ArgumentException("Permutations of different degree.", nameof(other));
        }

        return new(other._images.Select(i => _images[i]).ToArray());
    }

    /// <summary>$\sigma \circ \tau$.</summary>
    public static Permutation operator *(Permutation left, Permutation right) => left.Compose(right);

    /// <summary>The inverse $\sigma^{-1}$.</summary>
    public Permutation Inverse()
    {
        var a = new int[Degree];
        for (int i = 0; i < Degree; i++)
        {
            a[_images[i]] = i;
        }

        return new(a);
    }

    /// <summary>The disjoint cycles of length $\ge 2$, each starting with its smallest point, sorted by that point.</summary>
    public IReadOnlyList<IReadOnlyList<int>> Cycles
    {
        get
        {
            var seen = new bool[Degree];
            var result = new List<IReadOnlyList<int>>();
            for (int i = 0; i < Degree; i++)
            {
                if (seen[i])
                {
                    continue;
                }

                var cycle = new List<int>();
                for (int j = i; !seen[j]; j = _images[j]) { seen[j] = true; cycle.Add(j + 1); }
                if (cycle.Count > 1)
                {
                    result.Add(cycle);
                }
            }
            return result;
        }
    }

    /// <summary>The order: the least common multiple of the cycle lengths.</summary>
    public int Order => Cycles.Aggregate(1, (l, c) => (int)(l / (int)BigInteger.GreatestCommonDivisor(l, c.Count) * c.Count));

    /// <summary>
    /// The sign $\operatorname{sgn}\sigma = (-1)^{n - c}$ with $c$ the number of cycles including fixed points; a cycle of
    /// length $k$ is a product of $k - 1$ transpositions.
    /// </summary>
    public int Sign => Cycles.Sum(c => c.Count - 1) % 2 == 0 ? 1 : -1;

    /// <summary>True for even permutations ($\operatorname{sgn} = 1$).</summary>
    public bool IsEven => Sign == 1;

    /// <inheritdoc/>
    public bool Equals(Permutation? other) => other is not null && _images.AsSpan().SequenceEqual(other._images);
    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is Permutation p && Equals(p);
    /// <inheritdoc/>
    public override int GetHashCode()
    {
        var h = new HashCode();
        foreach (var x in _images)
        {
            h.Add(x);
        }

        return h.ToHashCode();
    }

    /// <summary>Cycle notation, e.g. <c>(1 2 3)(4 5)</c>; the identity is <c>()</c>.</summary>
    public override string ToString()
    {
        var cycles = Cycles;
        return cycles.Count == 0 ? "()" : string.Concat(cycles.Select(c => "(" + string.Join(" ", c) + ")"));
    }
}
/// <summary>
/// A permutation group: the subgroup of $S_n$ generated by given permutations, represented by a base and strong generating
/// set computed with the Schreier–Sims algorithm (the elements are not stored).
/// </summary>
/// <remarks>
/// <para>
/// A base is a sequence of points $b_1, \dots, b_k$ whose pointwise stabiliser is trivial. It defines the stabiliser chain
/// $G = G^{(1)} \ge G^{(2)} \ge \dots \ge G^{(k+1)} = 1$, $G^{(i+1)} = \{g \in G^{(i)} : g(b_i) = b_i\}$. With the basic orbits
/// $\Delta_i = G^{(i)} b_i$ and a transversal $u_\beta \in G^{(i)}$, $u_\beta(b_i) = \beta$, every element is uniquely
/// $g = u^{(1)} u^{(2)} \cdots u^{(k)}$, hence $|G| = \prod_i |\Delta_i|$ (orbit–stabiliser theorem).
/// </para>
/// <para>
/// A generating set $S$ is strong if $S \cap G^{(i)}$ generates $G^{(i)}$ for every $i$. By Schreier's lemma $G^{(i+1)}$ is
/// generated by the Schreier generators $u_{s(\beta)}^{-1}\, s\, u_\beta$ ($\beta \in \Delta_i$, $s \in S \cap G^{(i)}$). The
/// algorithm sifts every Schreier generator through the lower levels ($g \mapsto u_{g(b_j)}^{-1} g$ while $g(b_j) \in \Delta_j$);
/// a non-trivial residue is added to $S$ (extending the base by a moved point if necessary) and the affected levels are
/// rebuilt. When all Schreier generators sift to the identity the set is strong. Membership is the same sifting:
/// $g \in G$ iff it sifts to the identity. The cost is polynomial in the degree, so groups such as $S_{30}$ or the Rubik's
/// cube group are handled; only <see cref="Elements"/> enumerates.
/// </para>
/// </remarks>
public sealed class PermutationGroup : Group<Permutation>
{
    private readonly List<int> _base = [];                                  // 0-based base points
    private readonly List<List<Permutation>> _strong = [];                  // S ∩ G^(i) per level
    private readonly List<Dictionary<int, Permutation>> _transversal = [];  // β ↦ u_β per level
    private readonly Permutation _identity;

    /// <summary>The group $\langle g_1, \dots, g_k \rangle \le S_n$.</summary>
    public PermutationGroup(int degree, params Permutation[] generators)
    {
        if (degree < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(degree));
        }

        if (generators.Any(g => g.Degree != degree))
        {
            throw new ArgumentException("All generators must have the given degree.", nameof(generators));
        }

        Degree = degree;
        Generators = generators;
        _identity = Permutation.Identity(degree);
        SchreierSims([.. generators.Where(g => !g.IsIdentity).Distinct()]);
        Size = _transversal.Aggregate(BigInteger.One, (p, t) => p * t.Count);
    }

    private void SchreierSims(List<Permutation> generators)
    {
        foreach (var g in generators)
        {
            if (_base.All(b => g.Map(b) == b))
            {
                _base.Add(FirstMoved(g));
            }
        }

        for (int i = 0; i < _base.Count; i++)
        {
            int level = i;
            _strong.Add([.. generators.Where(g => Enumerable.Range(0, level).All(j => g.Map(_base[j]) == _base[j]))]);
            _transversal.Add(Orbit(i));
        }
        int current = _base.Count - 1;
        while (current >= 0)
        {
            int next = current - 1;
            foreach (var (beta, u) in _transversal[current].ToList())
            {
                foreach (var s in _strong[current].ToList())
                {
                    var schreier = _transversal[current][s.Map(beta)].Inverse() * s * u;
                    if (schreier.IsIdentity)
                    {
                        continue;
                    }

                    var (residue, drop) = Sift(schreier, current + 1);
                    if (drop == _base.Count && residue.IsIdentity)
                    {
                        continue;
                    }

                    if (drop == _base.Count)
                    {
                        _base.Add(FirstMoved(residue));
                        _strong.Add([]);
                        _transversal.Add([]);
                    }
                    for (int l = current + 1; l <= drop; l++)
                    {
                        _strong[l].Add(residue);
                        _transversal[l] = Orbit(l);
                    }
                    next = drop;
                    break;
                }
                if (next != current - 1)
                {
                    break;
                }
            }
            current = next;
        }
    }

    private static int FirstMoved(Permutation g)
    {
        for (int i = 0; i < g.Degree; i++)
        {
            if (g.Map(i) != i)
            {
                return i;
            }
        }

        throw new InvalidOperationException("The identity moves no point.");
    }

    /// <summary>The basic orbit $\Delta_l$ with transversal $u_\beta$, $u_\beta(b_l) = \beta$.</summary>
    private Dictionary<int, Permutation> Orbit(int level)
    {
        var t = new Dictionary<int, Permutation> { [_base[level]] = _identity };
        var queue = new Queue<int>([_base[level]]);
        while (queue.Count > 0)
        {
            int beta = queue.Dequeue();
            foreach (var s in _strong[level])
            {
                int gamma = s.Map(beta);
                if (t.ContainsKey(gamma))
                {
                    continue;
                }

                t[gamma] = s * t[beta];
                queue.Enqueue(gamma);
            }
        }
        return t;
    }

    /// <summary>Sifts $g$ from the given level: the residue and the level where it left the chain (base length if it passed all).</summary>
    private (Permutation Residue, int Level) Sift(Permutation g, int from)
    {
        for (int l = from; l < _base.Count; l++)
        {
            if (!_transversal[l].TryGetValue(g.Map(_base[l]), out var u))
            {
                return (g, l);
            }

            g = u.Inverse() * g;
        }
        return (g, _base.Count);
    }

    /// <summary>The symmetric group $S_n$ of order $n!$, generated by $(1\,2)$ and $(1\,2\,\dots\,n)$.</summary>
    public static PermutationGroup Symmetric(int n)
        => n == 1 ? new(1) : new(n, Permutation.FromCycles(n, [1, 2]), Permutation.FromCycles(n, [.. Enumerable.Range(1, n)]));

    /// <summary>The alternating group $A_n$ of the even permutations, order $n!/2$, generated by the 3-cycles $(1\,2\,k)$.</summary>
    public static PermutationGroup Alternating(int n)
        => n < 3 ? new(n) : new(n, [.. Enumerable.Range(3, n - 2).Select(k => Permutation.FromCycles(n, [1, 2, k]))]);

    /// <summary>The cyclic group $C_n = \langle (1\,2\,\dots\,n) \rangle$ of order $n$.</summary>
    public static PermutationGroup Cyclic(int n)
        => n == 1 ? new(1) : new(n, Permutation.FromCycles(n, [.. Enumerable.Range(1, n)]));

    /// <summary>
    /// The dihedral group $D_n$ ($n \ge 3$) acting on the vertices $1, \dots, n$ of a regular $n$-gon: the rotation
    /// $r = (1\,2\,\dots\,n)$ and the reflection $s: i \mapsto n + 2 - i \pmod n$ fixing vertex 1; order $2n$.
    /// </summary>
    public static PermutationGroup Dihedral(int n)
    {
        if (n < 3)
        {
            throw new ArgumentOutOfRangeException(nameof(n), "D_n needs n >= 3.");
        }

        var rotation = Permutation.FromCycles(n, [.. Enumerable.Range(1, n)]);
        var reflection = Permutation.FromImages([.. Enumerable.Range(1, n).Select(i => i == 1 ? 1 : n + 2 - i)]);
        return new(n, rotation, reflection);
    }

    /// <summary>The degree $n$ of the permuted set.</summary>
    public int Degree { get; }
    /// <summary>The generators.</summary>
    public IReadOnlyList<Permutation> Generators { get; }

    /// <summary>The exact group order $|G| = \prod_i |\Delta_i|$ from the stabiliser chain.</summary>
    public BigInteger Size { get; }

    /// <summary>The base points $b_1, \dots, b_k$ (1-based); their pointwise stabiliser is trivial.</summary>
    public IReadOnlyList<int> Base => [.. _base.Select(b => b + 1)];

    /// <summary>The strong generating set $S$ (the generators and the sifted Schreier generators that were added).</summary>
    public IReadOnlyList<Permutation> StrongGenerators => [.. _strong.SelectMany(s => s).Distinct()];

    /// <summary>The basic orbit lengths $|\Delta_1|, \dots, |\Delta_k|$, i.e. the indices $[G^{(i)} : G^{(i+1)}]$.</summary>
    public IReadOnlyList<int> BasicOrbitLengths => [.. _transversal.Select(t => t.Count)];

    /// <summary>
    /// The elements as products $u^{(1)} u^{(2)} \cdots u^{(k)}$ of transversal elements (each element exactly once, the identity
    /// first); enumerated lazily, groups with at most $10^6$ elements are cached after the first enumeration.
    /// </summary>
    public override IEnumerable<Permutation> Elements => Size <= CacheLimit ? (_cache ??= [.. Enumerate()]) : Enumerate();

    private const int CacheLimit = 1_000_000;
    private List<Permutation>? _cache;

    private IEnumerable<Permutation> Enumerate()
    {
        var levels = _transversal.Select(t => t.Values.OrderBy(u => u.IsIdentity ? 0 : 1).ToArray()).ToArray();
        var index = new int[levels.Length];
        while (true)
        {
            var g = _identity;
            for (int l = levels.Length - 1; l >= 0; l--)
            {
                g = levels[l][index[l]] * g;
            }

            yield return g;
            int k = levels.Length - 1;
            while (k >= 0 && ++index[k] == levels[k].Length)
            {
                index[k--] = 0;
            }

            if (k < 0)
            {
                yield break;
            }
        }
    }

    /// <inheritdoc/>
    public override Permutation Identity => _identity;
    /// <inheritdoc/>
    public override string OperationSymbol => "∘";
    /// <summary>The order $|G|$, or <c>null</c> when it exceeds <see cref="int.MaxValue"/> (use <see cref="Size"/>).</summary>
    public override int? Order => Size <= int.MaxValue ? (int)Size : null;
    /// <summary>Membership by sifting through the stabiliser chain: $g \in G$ iff the residue is the identity.</summary>
    public override bool Contains(Permutation element)
    {
        ArgumentNullException.ThrowIfNull(element);
        if (element.Degree != Degree)
        {
            return false;
        }

        var (residue, level) = Sift(element, 0);
        return level == _base.Count && residue.IsIdentity;
    }
    /// <inheritdoc/>
    public override Permutation Operation(Permutation left, Permutation right) => left * right;
    /// <inheritdoc/>
    public override Permutation Inverse(Permutation element) => element.Inverse();
    /// <summary>True if the generators commute pairwise (then all elements do).</summary>
    public override bool IsCommutative =>
        Generators.All(a => Generators.All(b => (a * b).Equals(b * a)));
    /// <summary>Composition of permutations is associative, and the generated set is a group by construction.</summary>
    public override bool VerifyAxioms() => true;
    /// <summary>Lists the generators, e.g. <c>⟨(1 2), (1 2 3)⟩</c>.</summary>
    public override string ToString() => "⟨" + string.Join(", ", Generators) + "⟩";
}
