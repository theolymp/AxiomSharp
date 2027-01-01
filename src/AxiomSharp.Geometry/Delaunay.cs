using Point = AxiomSharp.Geometry.Shapes.Point;

namespace AxiomSharp.Geometry;

/// <summary>A Delaunay triangulation: no point lies strictly inside the circumcircle of a triangle.</summary>
/// <param name="Points">The input points.</param>
/// <param name="Triangles">Counter-clockwise triples of point indices (first occurrence of repeated points).</param>
/// <param name="IsCollinear">All points lie on one line (or there are fewer than three distinct points): no triangle exists.</param>
public sealed partial record DelaunayTriangulation(IReadOnlyList<Point> Points, IReadOnlyList<(int A, int B, int C)> Triangles, bool IsCollinear);

/// <summary>An edge of a Voronoi diagram, part of the perpendicular bisector of two sites.</summary>
/// <param name="SiteA">Index of the first site.</param>
/// <param name="SiteB">Index of the second site.</param>
/// <param name="Start">Index of a Voronoi vertex, or <c>null</c> if the edge is a full line.</param>
/// <param name="End">Index of the other vertex, or <c>null</c> for a ray or a full line.</param>
/// <param name="Through">A point of the edge's line: the midpoint of the two sites.</param>
/// <param name="Direction">Direction vector of the edge; a ray leaves <see cref="Start"/> in this direction.</param>
public sealed record VoronoiEdge(int SiteA, int SiteB, int? Start, int? End, Point Through, Point Direction);

/// <summary>The Voronoi cell of a site: the points at least as close to it as to every other site.</summary>
/// <param name="Site">Index of the site.</param>
/// <param name="Vertices">Indices of the Voronoi vertices counter-clockwise; for an unbounded cell a chain from ray to ray.</param>
/// <param name="IsBounded">Whether the cell is a polygon.</param>
/// <param name="StartRay">Direction from the first vertex to infinity (unbounded cell with vertices).</param>
/// <param name="EndRay">Direction from the last vertex to infinity (unbounded cell with vertices).</param>
/// <param name="Neighbours">The sites sharing a boundary piece of positive length with this cell.</param>
public sealed partial record VoronoiCell(int Site, IReadOnlyList<int> Vertices, bool IsBounded, Point? StartRay, Point? EndRay, IReadOnlyList<int> Neighbours);

/// <summary>The Voronoi diagram of a finite set of sites.</summary>
/// <param name="Sites">The input points.</param>
/// <param name="Vertices">The Voronoi vertices (rational circumcentres), each once.</param>
/// <param name="Edges">Segments, rays and, for collinear sites, lines.</param>
/// <param name="Cells">One cell per distinct site.</param>
public sealed partial record VoronoiDiagram(IReadOnlyList<Point> Sites, IReadOnlyList<Point> Vertices, IReadOnlyList<VoronoiEdge> Edges, IReadOnlyList<VoronoiCell> Cells);

/// <summary>Delaunay triangulation and Voronoi diagram with exact orientation and in-circle tests.</summary>
public static class Delaunay
{
    /// <summary>
    /// Triangulates the points in lexicographic order (each new point lies outside the hull of the earlier ones) and restores
    /// the empty-circle property by edge flips. For four or more points on a circle one of the Delaunay triangulations is
    /// returned. $O(n \log n)$ plus the flips, $O(n^2)$ in the worst case. No artificial enclosing triangle is used.
    /// </summary>
    /// <exception cref="ArgumentException">A point is not a plane point with rational coordinates.</exception>
    public static DelaunayTriangulation Triangulate(IReadOnlyList<Point> points)
    {
        var mesh = new Mesh(Exact2D.From(points, nameof(points)));
        var triangles = new List<(int, int, int)>();
        foreach (var ((a, b), c) in mesh.Opposite)
        {
            if (a < b && a < c)
            {
                triangles.Add((a, b, c));
            }
        }

        triangles.Sort();
        return new DelaunayTriangulation([.. points], triangles, mesh.IsCollinear);
    }

    /// <summary>
    /// The Voronoi diagram as the dual of the Delaunay triangulation: vertices are the circumcentres, triangles on a common
    /// circle share one vertex, hull edges give rays and collinear sites give parallel lines.
    /// </summary>
    /// <exception cref="ArgumentException">A point is not a plane point with rational coordinates.</exception>
    public static VoronoiDiagram Voronoi(IReadOnlyList<Point> sites)
    {
        var p = Exact2D.From(sites, nameof(sites));
        var mesh = new Mesh(p);
        var vertices = new List<P2>();
        var vertexOf = new Dictionary<P2, int>();
        var centre = new Dictionary<(int, int), int>();   // directed edge -> vertex of the triangle on its left
        foreach (var ((a, b), c) in mesh.Opposite)
        {
            var o = CircleGeometry.Circumcentre(p[a], p[b], p[c]);
            if (!vertexOf.TryGetValue(o, out int id))
            {
                vertexOf[o] = id = vertices.Count;
                vertices.Add(o);
            }

            centre[(a, b)] = id;
        }

        P2 Mid(int a, int b) => new((p[a].X + p[b].X) / 2, (p[a].Y + p[b].Y) / 2);
        static P2 RightNormal(P2 d) => new(d.Y, -d.X);

        var edges = new List<VoronoiEdge>();
        var neighbours = mesh.Order.ToDictionary(i => i, _ => new List<int>());
        void Add(int a, int b, int? start, int? end, P2 direction)
        {
            edges.Add(new VoronoiEdge(a, b, start, end, Exact2D.To(Mid(a, b)), Exact2D.To(direction)));
            neighbours[a].Add(b);
            neighbours[b].Add(a);
        }

        if (mesh.IsCollinear)
        {
            for (int i = 0; i + 1 < mesh.Order.Length; i++)
            {
                int a = mesh.Order[i], b = mesh.Order[i + 1];
                Add(a, b, null, null, RightNormal(p[b] - p[a]));
            }
        }
        else
        {
            foreach (var ((a, b), left) in centre)
            {
                if (!centre.TryGetValue((b, a), out int right))
                {
                    Add(a, b, left, null, RightNormal(p[b] - p[a]));
                }
                else if (a < b && left != right)
                {
                    Add(a, b, right, left, vertices[left] - vertices[right]);
                }
            }
        }

        var cells = new List<VoronoiCell>();
        foreach (var s in mesh.Order.Order())
        {
            if (mesh.IsCollinear)
            {
                cells.Add(new VoronoiCell(s, [], false, null, null, neighbours[s]));
                continue;
            }

            bool onHull = mesh.Next.TryGetValue(s, out int n);
            if (!onHull)
            {
                n = mesh.AnyNeighbour[s];
            }

            var chain = new List<int>();
            int start = n;
            while (mesh.Opposite.TryGetValue((s, n), out int m))
            {
                int v = centre[(s, n)];
                if (chain.Count == 0 || chain[^1] != v)
                {
                    chain.Add(v);
                }

                n = m;
                if (n == start)
                {
                    break;
                }
            }

            if (!onHull && chain.Count > 1 && chain[0] == chain[^1])
            {
                chain.RemoveAt(chain.Count - 1);
            }

            cells.Add(new VoronoiCell(
                s,
                chain,
                !onHull,
                onHull ? Exact2D.To(RightNormal(p[start] - p[s])) : null,
                onHull ? Exact2D.To(RightNormal(p[s] - p[mesh.Previous[s]])) : null,
                neighbours[s]));
        }

        return new VoronoiDiagram([.. sites], Exact2D.To(vertices), edges, cells);
    }

    /// <summary>Triangles as a map from each directed edge to the third corner on its left.</summary>
    private sealed class Mesh
    {
        private readonly P2[] _p;

        public Mesh(P2[] p)
        {
            _p = p;
            var first = new Dictionary<P2, int>();
            for (int i = 0; i < p.Length; i++)
            {
                first.TryAdd(p[i], i);
            }

            Order = [.. first.Values];
            Array.Sort(Order, (i, j) => p[i].CompareTo(p[j]));
            Build();
            foreach (var (a, b) in Opposite.Keys)
            {
                AnyNeighbour[a] = b;
            }
        }

        public int[] Order { get; }
        public bool IsCollinear { get; private set; }
        public Dictionary<(int, int), int> Opposite { get; } = [];
        public Dictionary<int, int> Next { get; } = [];
        public Dictionary<int, int> Previous { get; } = [];
        public Dictionary<int, int> AnyNeighbour { get; } = [];

        private void Build()
        {
            var order = Order;
            int k = 2;
            while (k < order.Length && Exact2D.Orient(_p[order[0]], _p[order[1]], _p[order[k]]) == 0)
            {
                k++;
            }

            if (k >= order.Length)
            {
                IsCollinear = true;
                return;
            }

            // The first point off the line sees the whole chain: a fan, which is the only triangulation of these points.
            int apex = order[k];
            bool left = Exact2D.Orient(_p[order[0]], _p[order[1]], _p[apex]) > 0;
            var ring = order.Take(k).ToList();
            if (!left)
            {
                ring.Reverse();
            }

            for (int i = 0; i + 1 < ring.Count; i++)
            {
                Add(ring[i], ring[i + 1], apex);
            }

            ring.Add(apex);
            for (int i = 0; i < ring.Count; i++)
            {
                Link(ring[i], ring[(i + 1) % ring.Count]);
            }

            var stack = new Stack<(int, int)>();
            for (int i = k + 1; i < order.Length; i++)
            {
                Insert(order[i], order[i - 1], stack);
            }
        }

        private void Link(int a, int b)
        {
            Next[a] = b;
            Previous[b] = a;
        }

        private void Add(int a, int b, int c)
        {
            Opposite[(a, b)] = c;
            Opposite[(b, c)] = a;
            Opposite[(c, a)] = b;
        }

        private void Remove(int a, int b, int c)
        {
            Opposite.Remove((a, b));
            Opposite.Remove((b, c));
            Opposite.Remove((c, a));
        }

        private bool Visible(int a, int b, int point) => Exact2D.Orient(_p[a], _p[b], _p[point]) < 0;

        /// <summary><paramref name="last"/> is the lexicographically largest earlier point, a hull vertex next to the visible edges.</summary>
        private void Insert(int point, int last, Stack<(int, int)> stack)
        {
            int start = last, end = last;
            while (Visible(Previous[start], start, point))
            {
                start = Previous[start];
            }

            while (Visible(end, Next[end], point))
            {
                end = Next[end];
            }

            for (int u = start; u != end;)
            {
                int v = Next[u];
                Add(v, u, point);
                stack.Push((u, v));
                if (u != start)
                {
                    Next.Remove(u);
                    Previous.Remove(u);
                }

                u = v;
            }

            Link(start, point);
            Link(point, end);
            Legalise(stack);
        }

        private void Legalise(Stack<(int, int)> stack)
        {
            while (stack.TryPop(out var edge))
            {
                var (a, b) = edge;
                if (!Opposite.TryGetValue((a, b), out int c) || !Opposite.TryGetValue((b, a), out int d)
                    || CircleGeometry.InCircle(_p[a], _p[b], _p[c], _p[d]) <= 0)
                {
                    continue;
                }

                Remove(a, b, c);
                Remove(b, a, d);
                Add(a, d, c);
                Add(d, b, c);
                stack.Push((a, d));
                stack.Push((d, b));
                stack.Push((b, c));
                stack.Push((c, a));
            }
        }
    }
}
