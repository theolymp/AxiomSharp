using System.Collections.Immutable;
using System.Numerics;
using AxiomSharp.Core.Expressions;

namespace AxiomSharp.Topology;

/// <summary>
/// The topological type of a compact connected surface: by the classification theorem it is a sphere with $g$ handles
/// (orientable) or with $k$ crosscaps (non-orientable), minus $b$ open disks, and $\chi = 2 - 2g - b$ or $\chi = 2 - k - b$.
/// </summary>
/// <param name="IsOrientable">True for a sphere with handles.</param>
/// <param name="Genus">Number $g$ of handles (orientable) or $k$ of crosscaps (non-orientable).</param>
/// <param name="BoundaryComponents">Number $b$ of boundary circles.</param>
/// <param name="EulerCharacteristic">$\chi$ of the triangulation.</param>
public sealed record SurfaceClassification(bool IsOrientable, int Genus, int BoundaryComponents, int EulerCharacteristic)
{
    /// <summary>A readable name such as <c>torus</c>, <c>Klein bottle</c>, <c>Moebius strip</c> or <c>sphere with 3 handles and 1 boundary circle</c>.</summary>
    public string Name
    {
        get
        {
            var closed = (IsOrientable, Genus) switch
            {
                (true, 0) => "sphere",
                (true, 1) => "torus",
                (true, var g) => $"sphere with {g} handles",
                (false, 1) => "projective plane",
                (false, 2) => "Klein bottle",
                (false, var k) => $"sphere with {k} crosscaps",
            };
            return (closed, BoundaryComponents) switch
            {
                (_, 0) => closed,
                ("sphere", 1) => "disk",
                ("sphere", 2) => "annulus",
                ("projective plane", 1) => "Moebius strip",
                (_, var b) => $"{closed} with {b} boundary circle{(b == 1 ? "" : "s")}",
            };
        }
    }

    /// <inheritdoc />
    public override string ToString() => Name;
}

/// <summary>
/// A finite group presentation $\langle g_1, \ldots, g_n \mid r_1, \ldots, r_m \rangle$. A relator is a word in the generators: the
/// entry $+i$ stands for $g_i$ and $-i$ for $g_i^{-1}$ ($i$ is 1-based).
/// </summary>
public sealed class GroupPresentation
{
    /// <summary>Creates a presentation.</summary>
    public GroupPresentation(IReadOnlyList<string> generators, IEnumerable<int[]> relators)
    {
        Generators = generators.ToImmutableArray();
        Relators = relators.Select(r => r.ToImmutableArray()).ToImmutableArray();
        if (Relators.SelectMany(r => r).Any(x => x == 0 || Math.Abs(x) > Generators.Length))
        {
            throw new ArgumentException("A relator letter must be +-i for a generator index 1..n.");
        }
    }

    /// <summary>Generator names.</summary>
    public ImmutableArray<string> Generators { get; }

    /// <summary>Relators as signed 1-based generator indices.</summary>
    public ImmutableArray<ImmutableArray<int>> Relators { get; }

    /// <summary>True if there are no generators (the trivial group).</summary>
    public bool IsTrivial => Generators.IsEmpty;

    /// <summary>
    /// The abelianisation $G/[G,G]$: the cokernel of the exponent-sum matrix $E_{ij}$ (exponent sum of $g_j$ in $r_i$), i.e.
    /// $\mathbb{Z}^{n - \operatorname{rank} E} \oplus \bigoplus \mathbb{Z}/d_i$ with the invariant factors $d_i &gt; 1$ of $E$.
    /// </summary>
    public HomologyGroup Abelianization()
    {
        var m = new int[Relators.Length, Generators.Length];
        for (var i = 0; i < Relators.Length; i++)
        {
            foreach (var x in Relators[i])
            {
                m[i, Math.Abs(x) - 1] += Math.Sign(x);
            }
        }

        var factors = SimplicialComplex.InvariantFactors(m);
        return new HomologyGroup(Generators.Length - factors.Count, factors.Where(d => d > BigInteger.One).ToImmutableArray());
    }

    /// <summary>Notation such as <c>&lt; a, b | a b a^-1 b^-1 &gt;</c>.</summary>
    public override string ToString()
    {
        string Letter(int x) => x > 0 ? Generators[x - 1] : Generators[-x - 1] + "^-1";
        var rel = Relators.Select(r => string.Join(" ", r.Select(Letter)));
        return $"< {string.Join(", ", Generators)} | {string.Join(", ", rel)} >";
    }
}

public sealed partial class SimplicialComplex
{
    /// <summary>
    /// A 9-vertex triangulation of the Klein bottle: the $3\times 3$ grid on the square with $(i, 3) \sim (i, 0)$ and
    /// $(3, j) \sim (0, 3 - j)$ (one pair of sides is glued with a flip); 18 triangles.
    /// </summary>
    public static SimplicialComplex KleinBottle()
    {
        static int L(int i, int j)
        {
            if (i == 3)
            {
                (i, j) = (0, (3 - j) % 3);
            }

            return 3 * i + j % 3;
        }
        var c = new SimplicialComplex();
        for (var i = 0; i < 3; i++)
        {
            for (var j = 0; j < 3; j++)
            {
                c.Add(L(i, j), L(i + 1, j), L(i + 1, j + 1));
                c.Add(L(i, j), L(i, j + 1), L(i + 1, j + 1));
            }
        }

        return c;
    }

    /// <summary>True if the complex contains the simplex with these vertices.</summary>
    public bool Contains(params int[] vertices)
    {
        var v = vertices.OrderBy(x => x).ToArray();
        return v.Length > 0 && _byDim.TryGetValue(v.Length - 1, out var s) && s.Contains(v);
    }

    /// <summary>The facets (maximal simplices), sorted by dimension and lexicographically.</summary>
    public IReadOnlyList<int[]> Facets()
    {
        var result = new List<int[]>();
        foreach (var (dim, set) in _byDim)
        {
            foreach (var s in set)
            {
                if (!_byDim.TryGetValue(dim + 1, out var up) || !up.Any(t => IsFace(s, t)))
                {
                    result.Add(s);
                }
            }
        }

        return result;
    }

    private static bool IsFace(int[] s, int[] t) => s.All(x => Array.BinarySearch(t, x) >= 0);

    /// <summary>True if every facet has dimension <see cref="Dimension"/>.</summary>
    public bool IsPure() => Facets().All(f => f.Length - 1 == Dimension);

    /// <summary>
    /// The link $\operatorname{lk}\sigma = \{\tau \in K : \tau\cap\sigma = \emptyset,\ \tau\cup\sigma \in K\}$ of a simplex $\sigma$ of the complex
    /// (empty for a facet).
    /// </summary>
    public SimplicialComplex Link(params int[] simplex)
    {
        if (!Contains(simplex))
        {
            throw new ArgumentException("The simplex is not in the complex.");
        }

        var s = simplex.OrderBy(x => x).ToArray();
        var link = new SimplicialComplex();
        foreach (var f in Facets())
        {
            if (IsFace(s, f))
            {
                var rest = f.Where(x => Array.BinarySearch(s, x) < 0).ToArray();
                if (rest.Length > 0)
                {
                    link.AddSorted(rest);
                }
            }
        }

        return link;
    }

    /// <summary>
    /// The boundary $\partial K$ of a pure $n$-complex: the complex generated by the $(n-1)$-simplices that lie in exactly one facet
    /// (empty for a closed pseudomanifold).
    /// </summary>
    public SimplicialComplex BoundaryComplex()
    {
        var b = new SimplicialComplex();
        if (Dimension < 1)
        {
            return b;
        }

        foreach (var (ridge, count) in RidgeDegrees())
        {
            if (count == 1)
            {
                b.AddSorted(ridge);
            }
        }

        return b;
    }

    private List<(int[] Ridge, int Count)> RidgeDegrees()
    {
        var n = Dimension;
        var top = Simplices(n);
        return Simplices(n - 1).Select(r => (r, top.Count(f => IsFace(r, f)))).ToList();
    }

    /// <summary>
    /// True for a <em>pseudomanifold</em> (with boundary): pure of dimension $n \ge 1$, every $(n-1)$-simplex lies in one or two
    /// $n$-simplices, and any two $n$-simplices are joined by a chain of $n$-simplices meeting in $(n-1)$-simplices.
    /// </summary>
    public bool IsPseudomanifold()
    {
        if (Dimension < 1 || !IsPure())
        {
            return false;
        }

        if (RidgeDegrees().Any(r => r.Count > 2))
        {
            return false;
        }

        return FacetComponents().Count == 1;
    }

    private List<List<int[]>> FacetComponents()
    {
        var facets = Simplices(Dimension);
        var seen = new bool[facets.Count];
        var components = new List<List<int[]>>();
        for (var start = 0; start < facets.Count; start++)
        {
            if (seen[start])
            {
                continue;
            }

            var comp = new List<int[]>();
            var queue = new Queue<int>([start]);
            seen[start] = true;
            while (queue.Count > 0)
            {
                var a = queue.Dequeue();
                comp.Add(facets[a]);
                for (var b = 0; b < facets.Count; b++)
                {
                    if (!seen[b] && facets[a].Intersect(facets[b]).Count() == Dimension) { seen[b] = true; queue.Enqueue(b); }
                }
            }
            components.Add(comp);
        }
        return components;
    }

    /// <summary>
    /// True if the $n$-simplices can be oriented coherently: two $n$-simplices sharing an $(n-1)$-face $\rho$ must induce opposite
    /// orientations on $\rho$. With sorted vertices, omitting the vertex at position $i$ induces the sign $(-1)^i$; the orientation
    /// signs are propagated through the shared faces and a contradiction proves non-orientability. Requires every $(n-1)$-simplex
    /// to lie in at most two $n$-simplices (otherwise <see cref="InvalidOperationException"/>).
    /// </summary>
    public bool IsOrientable()
    {
        var n = Dimension;
        if (n < 1)
        {
            return true;
        }

        if (!IsPure() || RidgeDegrees().Any(r => r.Count > 2))
        {
            throw new InvalidOperationException("Orientability is defined here for pure complexes whose (n-1)-faces lie in at most two n-simplices.");
        }

        var facets = Simplices(n);
        var sign = new int[facets.Count];
        // ridge key -> (facet index, induced sign) of the facets containing it
        var byRidge = new Dictionary<string, List<(int Facet, int Sign)>>();
        for (var f = 0; f < facets.Count; f++)
        {
            for (var i = 0; i <= n; i++)
            {
                var key = Key(facets[f].Where((_, j) => j != i).ToArray());
                if (!byRidge.TryGetValue(key, out var list))
                {
                    byRidge[key] = list = [];
                }

                list.Add((f, i % 2 == 0 ? 1 : -1));
            }
        }

        for (var start = 0; start < facets.Count; start++)
        {
            if (sign[start] != 0)
            {
                continue;
            }

            sign[start] = 1;
            var queue = new Queue<int>([start]);
            while (queue.Count > 0)
            {
                var f = queue.Dequeue();
                for (var i = 0; i <= n; i++)
                {
                    var list = byRidge[Key(facets[f].Where((_, j) => j != i).ToArray())];
                    if (list.Count < 2)
                    {
                        continue;
                    }

                    var (mine, other) = list[0].Facet == f ? (list[0], list[1]) : (list[1], list[0]);
                    var required = -sign[f] * mine.Sign * other.Sign; // sign[f]*e_f = -sign[g]*e_g
                    if (sign[other.Facet] == 0) { sign[other.Facet] = required; queue.Enqueue(other.Facet); }
                    else if (sign[other.Facet] != required)
                    {
                        Steps.Add($"Facets [{Key(facets[f])}] and [{Key(facets[other.Facet])}] force opposite orientations: not orientable", rule: "orientation propagation");
                        return false;
                    }
                }
            }
        }
        Steps.Add($"Coherent orientation of all {facets.Count} {n}-simplices found", rule: "orientation propagation");
        return true;
    }

    /// <summary>
    /// True for a <em>homology manifold</em> of dimension $n = $ <see cref="Dimension"/>: pure, and the link of every simplex $\sigma$ of
    /// dimension $k$ has the integral homology of the sphere $S^{n-k-1}$ (interior) or of a point (boundary). Every combinatorial
    /// manifold is one; works in every dimension.
    /// </summary>
    public bool IsHomologyManifold()
    {
        var n = Dimension;
        if (n < 0 || !IsPure())
        {
            return false;
        }

        for (var k = 0; k <= n; k++)
        {
            foreach (var s in Simplices(k))
            {
                var link = Link(s);
                if (!HasSphereHomology(link, n - k - 1) && !HasPointHomology(link))
                {
                    Steps.Add($"The link of [{Key(s)}] is neither a homology {n - k - 1}-sphere nor acyclic", rule: "link condition");
                    return false;
                }
            }
        }

        return true;
    }

    private static bool HasSphereHomology(SimplicialComplex k, int d)
    {
        if (d < 0)
        {
            return k.Dimension < 0;
        }

        if (k.Dimension != d)
        {
            return false;
        }

        var h = k.IntegerHomology();
        for (var i = 0; i <= d; i++)
        {
            var expected = i == 0 || i == d ? 1 : 0;
            if (d == 0 && i == 0)
            {
                expected = 2;
            }

            if (h[i].Rank != expected || !h[i].Torsion.IsEmpty)
            {
                return false;
            }
        }
        return true;
    }

    private static bool HasPointHomology(SimplicialComplex k) =>
        k.Dimension >= 0 && k.IntegerHomology().Select((g, i) => i == 0 ? g.Rank == 1 && g.Torsion.IsEmpty : g.IsTrivial).All(b => b);

    /// <summary>
    /// True for a <em>combinatorial manifold</em> (possibly with boundary) of dimension $n$: pure, and the link of every vertex is a
    /// triangulated $(n-1)$-sphere or $(n-1)$-ball. For $n \le 3$ this is decided: spheres and balls of dimension $d \le 2$ are
    /// recognised exactly (a $d$-sphere is a connected closed combinatorial $d$-manifold with the homology of $S^d$, a $d$-ball a
    /// connected combinatorial $d$-manifold with trivial reduced homology whose boundary is a $(d-1)$-sphere). For $n \ge 4$ the
    /// answer is <c>true</c> only if bistellar moves prove every link (coned off along its boundary) to be a PL sphere, and
    /// <c>false</c> if a link fails to be a pseudomanifold with the homology of a sphere or ball.
    /// </summary>
    /// <exception cref="NotSupportedException">$n \ge 4$ and the links could neither be proved nor disproved.</exception>
    public bool IsCombinatorialManifold()
    {
        var n = Dimension;
        if (n < 0)
        {
            return false;
        }

        if (!IsPure())
        {
            return false;
        }

        if (n >= 4)
        {
            return HasCertifiedManifoldLinks(n);
        }

        foreach (var v in Simplices(0))
        {
            var link = Link(v);
            if (!IsCombinatorialSphere(link, n - 1) && !IsCombinatorialBall(link, n - 1))
            {
                Steps.Add($"The link of vertex {v[0]} is neither a {n - 1}-sphere nor a {n - 1}-ball", rule: "link condition");
                return false;
            }
        }
        return true;
    }

    private static bool IsCombinatorialSphere(SimplicialComplex k, int d) => d switch
    {
        < 0 => k.Dimension < 0,
        0 => k.Dimension == 0 && k.Simplices(0).Count == 2,
        _ => k.Dimension == d && k.IsCombinatorialManifold() && k.BoundaryComplex().Dimension < 0 && HasSphereHomology(k, d),
    };

    private static bool IsCombinatorialBall(SimplicialComplex k, int d) => d switch
    {
        < 0 => false,
        0 => k.Dimension == 0 && k.Simplices(0).Count == 1,
        _ => k.Dimension == d && k.IsCombinatorialManifold() && HasPointHomology(k) && IsCombinatorialSphere(k.BoundaryComplex(), d - 1),
    };

    /// <summary>
    /// Classifies a connected triangulated surface (a combinatorial 2-manifold, possibly with boundary) by orientability, Euler
    /// characteristic and the number $b$ of boundary circles: $g = (2 - \chi - b)/2$ handles if orientable, otherwise
    /// $k = 2 - \chi - b$ crosscaps.
    /// </summary>
    public SurfaceClassification ClassifySurface()
    {
        if (Dimension != 2 || !IsCombinatorialManifold() || !IsConnected())
        {
            throw new InvalidOperationException("The complex is not a connected triangulated surface.");
        }

        var chi = EulerCharacteristic();
        var boundary = BoundaryComplex();
        var b = boundary.Dimension < 0 ? 0 : boundary.BettiNumbers()[0];
        var orientable = IsOrientable();
        var genus = orientable ? (2 - chi - b) / 2 : 2 - chi - b;
        var result = new SurfaceClassification(orientable, genus, b, chi);
        Steps.Add($"chi = {chi}, b = {b}, {(orientable ? $"orientable: g = (2 - chi - b)/2 = {genus}" : $"non-orientable: k = 2 - chi - b = {genus}")}: {result.Name}",
            rule: "classification of surfaces");
        return result;
    }

    /// <summary>
    /// Integral cohomology $H^k(K;\mathbb{Z})$ for $k = 0, \ldots, \dim K$ by the universal coefficient theorem
    /// $H^k \cong \operatorname{Hom}(H_k, \mathbb{Z}) \oplus \operatorname{Ext}(H_{k-1}, \mathbb{Z}) \cong \mathbb{Z}^{\beta_k} \oplus T_{k-1}$,
    /// where $T_{k-1}$ is the torsion of $H_{k-1}$ (the torsion moves up one degree).
    /// </summary>
    public IReadOnlyList<HomologyGroup> IntegerCohomology()
    {
        var h = IntegerHomology();
        var result = new List<HomologyGroup>();
        for (var k = 0; k < h.Count; k++)
        {
            var g = new HomologyGroup(h[k].Rank, k == 0 ? [] : h[k - 1].Torsion);
            Steps.Add($"H^{k} = Z^beta_{k} + T_{k - 1} = {g}", rule: "universal coefficient theorem");
            result.Add(g);
        }
        return result;
    }

    /// <summary>
    /// A presentation of the fundamental group $\pi_1(K, v_0)$ of a connected complex (edge-path group), with $v_0$ the smallest vertex.
    /// A spanning tree $T$ of the 1-skeleton is chosen; every edge $[a, b]$ ($a &lt; b$) outside $T$ is a generator $g_{ab}$ (tree edges are
    /// trivial), and every triangle $[a, b, c]$ gives the relator $g_{ab}\,g_{bc}\,g_{ac}^{-1}$. The presentation is then shortened by
    /// Tietze moves: free and cyclic reduction, and elimination of a generator that occurs exactly once in some relator. Higher
    /// simplices do not change $\pi_1$. The abelianisation of the result equals $H_1(K;\mathbb{Z})$.
    /// </summary>
    public GroupPresentation FundamentalGroup()
    {
        if (!IsConnected())
        {
            throw new InvalidOperationException("The fundamental group needs a connected complex.");
        }

        var vertices = Simplices(0).Select(v => v[0]).ToList();
        var edges = Simplices(1);
        var adjacency = vertices.ToDictionary(v => v, _ => new List<int>());
        foreach (var e in edges) { adjacency[e[0]].Add(e[1]); adjacency[e[1]].Add(e[0]); }
        var tree = new HashSet<string>();
        var visited = new HashSet<int> { vertices[0] };
        var queue = new Queue<int>([vertices[0]]);
        while (queue.Count > 0)
        {
            var a = queue.Dequeue();
            foreach (var b in adjacency[a].Order())
            {
                if (visited.Add(b)) { tree.Add(Key([Math.Min(a, b), Math.Max(a, b)])); queue.Enqueue(b); }
            }
        }
        var generatorIndex = new Dictionary<string, int>();
        var names = new List<string>();
        foreach (var e in edges)
        {
            if (!tree.Contains(Key(e)))
            {
                names.Add($"g{e[0]}_{e[1]}");
                generatorIndex[Key(e)] = names.Count;
            }
        }

        Steps.Add($"Spanning tree with {tree.Count} edges; {names.Count} generators from the other edges", rule: "edge-path group");
        var relators = new List<List<int>>();
        foreach (var t in Simplices(2))
        {
            var word = new List<int>();
            void Push(int a, int b, int s) { if (generatorIndex.TryGetValue(Key([a, b]), out var g)) { word.Add(s * g); } }
            Push(t[0], t[1], 1);
            Push(t[1], t[2], 1);
            Push(t[0], t[2], -1);
            relators.Add(word);
        }
        return Tietze(names, relators);
    }

    private static GroupPresentation Tietze(List<string> names, List<List<int>> relators)
    {
        var alive = Enumerable.Repeat(true, names.Count + 1).ToArray();
        alive[0] = false;
        relators = relators.Select(CyclicReduce).Where(r => r.Count > 0).ToList();
        while (true)
        {
            // eliminate a generator occurring exactly once in a (shortest such) relator: r = u g^e w  =>  g = (w u)^{-e}
            var best = -1;
            var bestGen = 0;
            for (var i = 0; i < relators.Count; i++)
            {
                if (best >= 0 && relators[i].Count >= relators[best].Count)
                {
                    continue;
                }

                var g = relators[i].GroupBy(Math.Abs).FirstOrDefault(grp => grp.Count() == 1)?.Key ?? 0;
                if (g != 0) { best = i; bestGen = g; }
            }
            if (best < 0)
            {
                break;
            }

            var r = relators[best];
            var pos = r.FindIndex(x => Math.Abs(x) == bestGen);
            var e = Math.Sign(r[pos]);
            // rotate so that g^e is first: g^e * rest = 1  =>  g = rest^{-1} (e = 1) or g = rest (e = -1)
            var rest = r.Skip(pos + 1).Concat(r.Take(pos)).ToList();
            var replacement = e == 1 ? Inverse(rest) : rest;
            relators.RemoveAt(best);
            alive[bestGen] = false;
            relators = relators
                .Select(w => CyclicReduce(w.SelectMany(x => Math.Abs(x) != bestGen ? [x] : x > 0 ? replacement : Inverse(replacement)).ToList()))
                .Where(w => w.Count > 0).ToList();
            Steps.Add($"Tietze move: eliminate {names[bestGen - 1]}", rule: "Tietze transformation");
        }
        // renumber the surviving generators, drop duplicate relators
        var map = new int[names.Count + 1];
        var survivors = new List<string>();
        for (var g = 1; g <= names.Count; g++)
        {
            if (alive[g]) { survivors.Add(names[g - 1]); map[g] = survivors.Count; }
        }

        var unique = new List<int[]>();
        foreach (var w in relators)
        {
            var mapped = w.Select(x => Math.Sign(x) * map[Math.Abs(x)]).ToArray();
            if (!unique.Any(u => SameCyclicWord(u, mapped)))
            {
                unique.Add(mapped);
            }
        }
        return new GroupPresentation(survivors, unique);
    }

    private static List<int> Inverse(List<int> w) => Enumerable.Reverse(w).Select(x => -x).ToList();

    private static List<int> CyclicReduce(List<int> w)
    {
        var stack = new List<int>();
        foreach (var x in w)
        {
            if (stack.Count > 0 && stack[^1] == -x)
            {
                stack.RemoveAt(stack.Count - 1);
            }
            else
            {
                stack.Add(x);
            }
        }

        int lo = 0, hi = stack.Count - 1;
        while (lo < hi && stack[lo] == -stack[hi]) { lo++; hi--; }
        return stack.GetRange(lo, hi - lo + 1);
    }

    private static bool SameCyclicWord(int[] a, int[] b)
    {
        if (a.Length != b.Length)
        {
            return false;
        }

        var inv = b.Reverse().Select(x => -x).ToArray();
        for (var s = 0; s < a.Length; s++)
        {
            if (Enumerable.Range(0, a.Length).All(i => a[(i + s) % a.Length] == b[i]) ||
                Enumerable.Range(0, a.Length).All(i => a[(i + s) % a.Length] == inv[i]))
            {
                return true;
            }
        }

        return a.Length == 0;
    }
}
