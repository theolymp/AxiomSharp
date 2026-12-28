namespace AxiomSharp.Topology;

public sealed partial class SimplicialComplex
{
    private const int MaxNerveOverlap = 16;

    /// <summary>
    /// The nerve of a family of sets $U_0, \dots, U_{n-1}$: vertex $i$ stands for $U_i$, and $\{i_0, \dots, i_k\}$ is a simplex
    /// exactly if $U_{i_0} \cap \dots \cap U_{i_k} \ne \emptyset$. For a good cover (every non-empty intersection
    /// acyclic) its cohomology is the Čech cohomology of the covered space; that assumption is not checked here, see
    /// <see cref="CechNerve"/>. An empty set is no vertex.
    /// </summary>
    /// <param name="sets">The members of the family, given by their points.</param>
    /// <exception cref="NotSupportedException">A point lies in more than 16 members (the nerve would have over 65535 faces).</exception>
    public static SimplicialComplex Nerve<TPoint>(params IEnumerable<TPoint>[] sets) where TPoint : notnull
    {
        ArgumentNullException.ThrowIfNull(sets);
        var members = new Dictionary<TPoint, List<int>>();
        for (var i = 0; i < sets.Length; i++)
        {
            ArgumentNullException.ThrowIfNull(sets[i]);
            foreach (var point in sets[i].Distinct())
            {
                if (!members.TryGetValue(point, out var list))
                {
                    members[point] = list = [];
                }

                list.Add(i);
            }
        }

        var nerve = new SimplicialComplex();
        foreach (var list in members.Values)
        {
            if (list.Count > MaxNerveOverlap)
            {
                throw new NotSupportedException($"A point lies in more than {MaxNerveOverlap} members of the family.");
            }

            nerve.AddSorted([.. list]);
        }

        return nerve;
    }

    /// <summary>
    /// The nerve of a cover of this complex by subcomplexes, after proving that it computes Čech cohomology: the members cover
    /// the complex and every non-empty intersection has the integral homology of a point. By Leray's theorem the
    /// cohomology of the nerve (<see cref="IntegerCohomology"/>, <see cref="BettiNumbers"/>, <see cref="CupProductTable"/>)
    /// is then the cohomology of this complex, computed from the overlaps alone.
    /// </summary>
    /// <param name="cover">The subcomplexes $U_i$; vertex $i$ of the result stands for $U_i$.</param>
    /// <exception cref="ArgumentException">
    /// A member is not a subcomplex, the members do not cover the complex, or an intersection is not acyclic.
    /// </exception>
    /// <exception cref="NotSupportedException">A vertex lies in more than 16 members.</exception>
    public SimplicialComplex CechNerve(params SimplicialComplex[] cover)
    {
        ArgumentNullException.ThrowIfNull(cover);
        for (var i = 0; i < cover.Length; i++)
        {
            ArgumentNullException.ThrowIfNull(cover[i]);
            if (cover[i]._byDim.Values.SelectMany(s => s).Any(s => !Contains(s)))
            {
                throw new ArgumentException($"Member {i} is not a subcomplex.", nameof(cover));
            }
        }

        if (_byDim.Values.SelectMany(s => s).Any(s => !cover.Any(u => u.Contains(s))))
        {
            throw new ArgumentException("The members do not cover the complex.", nameof(cover));
        }

        var nerve = Nerve([.. cover.Select(u => u.Simplices(0).Select(v => v[0]))]);
        foreach (var overlap in nerve._byDim.Values.SelectMany(s => s))
        {
            var intersection = new SimplicialComplex();
            foreach (var simplex in cover[overlap[0]]._byDim.Values.SelectMany(s => s))
            {
                if (overlap.All(i => cover[i].Contains(simplex)))
                {
                    intersection.AddSorted(simplex);
                }
            }

            var homology = intersection.IntegerHomology();
            if (homology.Where((h, k) => h.Rank != (k == 0 ? 1 : 0) || !h.Torsion.IsEmpty).Any())
            {
                throw new ArgumentException(
                    $"The intersection of the members {string.Join(", ", overlap)} is not acyclic.", nameof(cover));
            }
        }

        return nerve;
    }
}
