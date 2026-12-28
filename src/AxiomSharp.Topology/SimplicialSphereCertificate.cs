using AxiomSharp.Core.Expressions;

namespace AxiomSharp.Topology;

// Combinatorial manifolds of dimension n >= 4. A closed complex that bistellar moves turn into the boundary of a simplex is a
// PL sphere. A vertex link with boundary is a PL ball if coning off its boundary gives such a sphere (the complement of the
// open star of a vertex in a PL sphere is a PL ball). Failing to find the moves proves nothing.
public sealed partial class SimplicialComplex
{
    private const int MoveLimit = 4000;
    private const int TabuLength = 12;

    private bool HasCertifiedManifoldLinks(int n)
    {
        var unresolved = -1;
        foreach (var v in Simplices(0))
        {
            var link = Link(v);
            var facets = link.Facets().ToList();
            var ridges = Ridges(facets);
            if (link.Dimension != n - 1 || !link.IsPure() || ridges.Values.Any(r => r.Count > 2))
            {
                return Reject(v[0]);
            }

            var boundary = ridges.Values.Where(r => r.Count == 1).Select(r => r.Ridge).ToList();
            if (boundary.Count > 0)
            {
                var apex = link.Simplices(0).Max(x => x[0]) + 1;
                facets.AddRange(boundary.Select(f => f.Append(apex).ToArray()));
                if (Ridges(facets).Values.Any(r => r.Count != 2))
                {
                    return Reject(v[0]);
                }
            }

            var homology = FromFacets([.. facets]).IntegerHomology();
            if (homology.Where((h, k) => h.Rank != (k == 0 || k == n - 1 ? 1 : 0) || !h.Torsion.IsEmpty).Any())
            {
                return Reject(v[0]);
            }

            if (unresolved < 0 && !ReducesToSimplexBoundary(facets, n - 1))
            {
                unresolved = v[0];      // another link may still disprove the property
            }
        }

        return unresolved < 0
            ? true
            : throw new NotSupportedException(
                $"The link of vertex {unresolved} has the homology of a sphere or ball, but no bistellar moves were found that prove it to be one.");

        static bool Reject(int vertex)
        {
            Steps.Add($"The link of vertex {vertex} is neither a sphere nor a ball", rule: "link condition");
            return false;
        }
    }

    private static Dictionary<string, (int[] Ridge, int Count)> Ridges(List<int[]> facets)
    {
        var ridges = new Dictionary<string, (int[] Ridge, int Count)>();
        foreach (var facet in facets)
        {
            for (var i = 0; i < facet.Length; i++)
            {
                int[] ridge = [.. facet[..i], .. facet[(i + 1)..]];
                var key = string.Join(',', ridge);
                ridges[key] = (ridge, ridges.TryGetValue(key, out var old) ? old.Count + 1 : 1);
            }
        }

        return ridges;
    }

    // Bistellar moves on a closed pseudomanifold of dimension d: if the facets around the face A are those of A * (boundary of
    // B) and B is not a face, they are replaced by (boundary of A) * B. Moves that lower the number of facets come first, else
    // a random one; the random sequence is fixed, so the answer is reproducible.
    private static bool ReducesToSimplexBoundary(List<int[]> start, int d)
    {
        var facets = start.ToDictionary(f => string.Join(',', f));
        var random = new Random(1);
        var removedFaces = new Queue<string>();      // tabu: a move must not restore one of the last removed faces
        for (var step = 0; step < MoveLimit; step++)
        {
            if (facets.Count == d + 2 && facets.Values.SelectMany(f => f).Distinct().Count() == d + 2)
            {
                return true;
            }

            var stars = new Dictionary<string, (int[] Face, List<int[]> Star)>();
            foreach (var facet in facets.Values)
            {
                for (var mask = 1; mask < (1 << facet.Length) - 1; mask++)
                {
                    int[] face = [.. facet.Where((_, i) => (mask & (1 << i)) != 0)];
                    var key = string.Join(',', face);
                    if (!stars.TryGetValue(key, out var entry))
                    {
                        stars[key] = entry = (face, []);
                    }

                    entry.Star.Add(facet);
                }
            }

            var moves = new List<(int[] A, int[] B, List<int[]> Star)>();
            foreach (var (face, star) in stars.Values)
            {
                // a face of dimension i needs d - i + 1 facets and as many further vertices
                if (star.Count != d + 2 - face.Length)
                {
                    continue;
                }

                int[] other = [.. star.SelectMany(f => f).Distinct().Except(face).Order()];
                if (other.Length == star.Count && !stars.ContainsKey(string.Join(',', other))
                    && !facets.ContainsKey(string.Join(',', other)) && !removedFaces.Contains(string.Join(',', other)))
                {
                    moves.Add((face, other, star));
                }
            }

            if (moves.Count == 0)
            {
                if (removedFaces.Count == 0)
                {
                    return false;
                }

                removedFaces.Clear();
                continue;
            }

            var reducing = moves.Where(m => m.A.Length < m.B.Length).ToList();
            var (a, b, removed) = reducing.Count > 0
                ? reducing.OrderBy(m => m.A.Length).First()
                : moves[random.Next(moves.Count)];
            foreach (var facet in removed)
            {
                facets.Remove(string.Join(',', facet));
            }

            removedFaces.Enqueue(string.Join(',', a));
            if (removedFaces.Count > TabuLength)
            {
                removedFaces.Dequeue();
            }

            foreach (var vertex in a)
            {
                int[] facet = [.. a.Where(x => x != vertex).Concat(b).Order()];
                facets[string.Join(',', facet)] = facet;
            }
        }

        return false;
    }
}
