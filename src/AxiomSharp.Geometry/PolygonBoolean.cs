using Point = AxiomSharp.Geometry.Shapes.Point;

namespace AxiomSharp.Geometry;

/// <summary>A connected piece of a plane region: an outer boundary (counter-clockwise) with holes (clockwise).</summary>
/// <param name="Outer">The outer boundary, a simple polygon.</param>
/// <param name="Holes">The boundaries of the holes, simple polygons; they may touch the outer boundary and each other in single points: a vertex of one loop
/// coincides with a vertex of the other or lies inside one of its edges.</param>
public sealed partial record PolygonRegion(IReadOnlyList<Point> Outer, IReadOnlyList<IReadOnlyList<Point>> Holes)
{
    /// <summary>Area of the region, holes removed.</summary>
    public Rational Area => Holes.Aggregate(PolygonGeometry.SignedArea(Outer), (sum, h) => sum + PolygonGeometry.SignedArea(h));
}

/// <summary>
/// Regularised Boolean operations of two simple polygons (either orientation). All edges are cut at all common points; a piece
/// belongs to the boundary of the result iff the operation gives different values on its two sides, which is known exactly
/// from the direction of the polygon edges covering it and from the position of its midpoint. Shared edges, touching vertices
/// and identical polygons need no special case. The result is a list of regions whose interiors are disjoint; parts without
/// area (a common edge or vertex of an intersection) are dropped. $O(nm)$ to find the $k$ intersection points and $O((c + h)(n + m + k))$ to
/// locate pieces, for $c$ non-crossing contacts and $h$ holes.
/// </summary>
public static class PolygonBoolean
{
    /// <summary>$A \cup B$.</summary>
    /// <exception cref="ArgumentException">A polygon is not simple.</exception>
    public static IReadOnlyList<PolygonRegion> Union(IReadOnlyList<Point> a, IReadOnlyList<Point> b) => Combine(a, b, (x, y) => x || y);

    /// <summary>$A \cap B$.</summary>
    /// <exception cref="ArgumentException">A polygon is not simple.</exception>
    public static IReadOnlyList<PolygonRegion> Intersection(IReadOnlyList<Point> a, IReadOnlyList<Point> b) => Combine(a, b, (x, y) => x && y);

    /// <summary>$A \setminus B$.</summary>
    /// <exception cref="ArgumentException">A polygon is not simple.</exception>
    public static IReadOnlyList<PolygonRegion> Difference(IReadOnlyList<Point> a, IReadOnlyList<Point> b) => Combine(a, b, (x, y) => x && !y);

    private static IReadOnlyList<PolygonRegion> Combine(IReadOnlyList<Point> first, IReadOnlyList<Point> second, Func<bool, bool, bool> operation)
    {
        P2[][] polygons = [PolygonGeometry.Simple(first, "a"), PolygonGeometry.Simple(second, "b")];
        foreach (var polygon in polygons)
        {
            if (PolygonGeometry.Area(polygon).IsNegative)
            {
                Array.Reverse(polygon);
            }
        }

        // Points common to both boundaries: in "crossing" the two edges cross in their interiors, in "contact" anything else happens.
        var crossing = new HashSet<P2>();
        var contact = new HashSet<P2>();
        var cuts = Cut(polygons[0], polygons[1], crossing, contact);

        // Piece (smaller end, larger end) -> +1 / -1 if an edge of polygon k runs forward / backward along it, else 0.
        var pieces = new Dictionary<(P2, P2), (int A, int B)>();
        for (int k = 0; k < 2; k++)
        {
            foreach (var list in cuts[k])
            {
                for (int i = 0; i + 1 < list.Length; i++)
                {
                    P2 u = list[i], v = list[i + 1];
                    if (u == v)
                    {
                        continue;
                    }

                    int direction = u.CompareTo(v) < 0 ? 1 : -1;
                    var key = direction > 0 ? (u, v) : (v, u);
                    pieces.TryGetValue(key, out var d);
                    pieces[key] = k == 0 ? (direction, d.B) : (d.A, direction);
                }
            }
        }

        // Whether a piece of one polygon which is not shared lies inside the other one. Walking along a boundary, the answer
        // changes only at common points: it flips at a proper crossing and is recomputed at any other contact.
        var inside = new Dictionary<(P2, P2), bool>();
        for (int k = 0; k < 2; k++)
        {
            bool? state = null;
            foreach (var list in cuts[k])
            {
                for (int i = 0; i + 1 < list.Length; i++)
                {
                    P2 u = list[i], v = list[i + 1];
                    if (u == v)
                    {
                        continue;
                    }

                    var key = u.CompareTo(v) < 0 ? (u, v) : (v, u);
                    var d = pieces[key];
                    if ((k == 0 ? d.B : d.A) != 0)
                    {
                        state = null;
                        continue;
                    }

                    if (contact.Contains(u))
                    {
                        state = null;
                    }
                    else if (crossing.Contains(u))
                    {
                        state = !state;
                    }

                    state ??= PolygonGeometry.Locate(polygons[1 - k], new P2((u.X + v.X) / 2, (u.Y + v.Y) / 2)) == PointLocation.Inside;
                    inside[key] = state.Value;
                }
            }
        }

        var outgoing = new Dictionary<P2, List<P2>>();
        foreach (var ((u, v), d) in pieces)
        {
            // A piece of only one polygon has a value in "inside"; a shared piece is decided by the two directions.
            bool other = inside.GetValueOrDefault((u, v));
            bool insideA = d.A == 0 && other;
            bool insideB = d.B == 0 && other;
            bool left = operation(d.A > 0 || insideA, d.B > 0 || insideB);
            bool right = operation(d.A < 0 || insideA, d.B < 0 || insideB);
            if (left != right)
            {
                var (from, to) = left ? (u, v) : (v, u);
                if (!outgoing.TryGetValue(from, out var targets))
                {
                    outgoing[from] = targets = [];
                }

                targets.Add(to);
            }
        }

        return Assemble(outgoing);
    }

    /// <summary>For every edge of both polygons its end points and all points shared with the other polygon, in order.</summary>
    private static List<P2[]>[] Cut(P2[] a, P2[] b, HashSet<P2> crossing, HashSet<P2> contact)
    {
        var onA = a.Select((p, i) => new List<P2> { p, a[(i + 1) % a.Length] }).ToArray();
        var onB = b.Select((p, i) => new List<P2> { p, b[(i + 1) % b.Length] }).ToArray();
        for (int i = 0; i < a.Length; i++)
        {
            P2 p = a[i], q = a[(i + 1) % a.Length];
            Rational minX = Exact2D.Min(p.X, q.X), maxX = Exact2D.Max(p.X, q.X), minY = Exact2D.Min(p.Y, q.Y), maxY = Exact2D.Max(p.Y, q.Y);
            for (int j = 0; j < b.Length; j++)
            {
                P2 r = b[j], s = b[(j + 1) % b.Length];
                if ((r.X < minX && s.X < minX) || (r.X > maxX && s.X > maxX) || (r.Y < minY && s.Y < minY) || (r.Y > maxY && s.Y > maxY))
                {
                    continue;
                }

                var denominator = Exact2D.Cross(q - p, s - r);
                if (!denominator.IsZero)
                {
                    var t = Exact2D.Cross(r - p, s - r) / denominator;
                    var u = Exact2D.Cross(r - p, q - p) / denominator;
                    if (t >= Rational.Zero && t <= Rational.One && u >= Rational.Zero && u <= Rational.One)
                    {
                        var x = p + t * (q - p);
                        onA[i].Add(x);
                        onB[j].Add(x);
                        bool proper = t > Rational.Zero && t < Rational.One && u > Rational.Zero && u < Rational.One;
                        (proper ? crossing : contact).Add(x);
                    }
                }
                else
                {
                    // Parallel edges: end points lying on the other edge (only if the edges are collinear).
                    foreach (var x in new[] { r, s })
                    {
                        if (Exact2D.OnSegment(x, p, q))
                        {
                            onA[i].Add(x);
                            contact.Add(x);
                        }
                    }

                    foreach (var x in new[] { p, q })
                    {
                        if (Exact2D.OnSegment(x, r, s))
                        {
                            onB[j].Add(x);
                            contact.Add(x);
                        }
                    }
                }
            }
        }

        static P2[] InOrder(List<P2> points)
        {
            // The lexicographic order is monotone along a segment.
            bool forward = points[0].CompareTo(points[1]) < 0;
            var sorted = points.ToArray();
            Array.Sort(sorted);
            if (!forward)
            {
                Array.Reverse(sorted);
            }

            return sorted;
        }

        return [onA.Select(InOrder).ToList(), onB.Select(InOrder).ToList()];
    }

    /// <summary>Order of the directions $d$, $e$ by the clockwise angle from <paramref name="reference"/>.</summary>
    private static int Clockwise(P2 reference, P2 d, P2 e)
    {
        int Half(P2 v)
        {
            int c = Exact2D.Cross(reference, v).CompareTo(Rational.Zero);
            return c < 0 ? 0 : c > 0 ? 2 : Exact2D.Dot(reference, v).IsNegative ? 1 : 3;
        }

        int h = Half(d), k = Half(e);
        return h != k ? h.CompareTo(k) : Exact2D.Cross(d, e).CompareTo(Rational.Zero);
    }

    private static List<PolygonRegion> Assemble(Dictionary<P2, List<P2>> outgoing)
    {
        var used = new HashSet<(P2, P2)>();
        var loops = new List<List<P2>>();
        foreach (var (start, targets) in outgoing.OrderBy(e => e.Key))
        {
            foreach (var target in targets.Order())
            {
                if (used.Contains((start, target)))
                {
                    continue;
                }

                var walk = new List<P2>();
                P2 u = start, v = target;
                while (used.Add((u, v)))
                {
                    walk.Add(u);
                    // The region lies left of u -> v; its sector at v ends at the first edge clockwise from v -> u.
                    var back = u - v;
                    var options = outgoing[v];
                    var next = options[0];
                    for (int i = 1; i < options.Count; i++)
                    {
                        if (Clockwise(back, options[i] - v, next - v) < 0)
                        {
                            next = options[i];
                        }
                    }

                    (u, v) = (v, next);
                }

                SplitAtRepeatedVertices(walk, loops);
            }
        }

        var cleaned = loops.Select(RemoveCollinear).ToList();
        var outers = cleaned.Where(IsCounterClockwise).ToList();
        var holes = outers.Select(_ => new List<IReadOnlyList<Point>>()).ToList();
        var boxes = outers.Select(o => (MinX: o.Min(v => v.X), MaxX: o.Max(v => v.X), MinY: o.Min(v => v.Y), MaxY: o.Max(v => v.Y))).ToList();
        foreach (var loop in cleaned.Where(l => !IsCounterClockwise(l)))
        {
            // Pieces do not overlap, so the midpoint of a hole edge is strictly inside or outside every other loop.
            var mid = new P2((loop[0].X + loop[1].X) / 2, (loop[0].Y + loop[1].Y) / 2);
            var around = Enumerable.Range(0, outers.Count)
                .Where(i => mid.X > boxes[i].MinX && mid.X < boxes[i].MaxX && mid.Y > boxes[i].MinY && mid.Y < boxes[i].MaxY).ToList();

            // Every hole has an outer boundary around it: a single candidate needs no test.
            if (around.Count > 1)
            {
                around.RemoveAll(i => PolygonGeometry.Locate(outers[i], mid) != PointLocation.Inside);
            }

            if (around.Count == 0)
            {
                throw new InvalidOperationException("A hole without an outer boundary.");
            }

            // Outer boundaries around a hole are nested; the innermost one has the smallest area.
            int best = around.Count == 1 ? around[0] : around.MinBy(i => PolygonGeometry.Area(outers[i]));
            holes[best].Add(Exact2D.To(loop));
        }

        return outers.Select((o, i) => new PolygonRegion(Exact2D.To(o), holes[i])).ToList();
    }

    /// <summary>The orientation of a simple loop without collinear vertices is the turn at its smallest vertex.</summary>
    private static bool IsCounterClockwise(List<P2> loop)
    {
        int i = 0;
        for (int k = 1; k < loop.Count; k++)
        {
            if (loop[k].CompareTo(loop[i]) < 0)
            {
                i = k;
            }
        }

        return Exact2D.Orient(loop[(i + loop.Count - 1) % loop.Count], loop[i], loop[(i + 1) % loop.Count]) > 0;
    }

    /// <summary>A closed walk which touches itself in vertices is decomposed into simple loops.</summary>
    private static void SplitAtRepeatedVertices(List<P2> walk, List<List<P2>> loops)
    {
        var stack = new List<P2>();
        var position = new Dictionary<P2, int>();
        foreach (var v in walk)
        {
            if (position.TryGetValue(v, out int k))
            {
                var loop = stack.GetRange(k, stack.Count - k);
                loops.Add(loop);
                for (int i = k + 1; i < stack.Count; i++)
                {
                    position.Remove(stack[i]);
                }

                stack.RemoveRange(k + 1, stack.Count - k - 1);
            }
            else
            {
                position[v] = stack.Count;
                stack.Add(v);
            }
        }

        loops.Add(stack);
    }

    private static List<P2> RemoveCollinear(List<P2> loop)
        => loop.Where((v, i) => Exact2D.Orient(loop[(i + loop.Count - 1) % loop.Count], v, loop[(i + 1) % loop.Count]) != 0).ToList();
}
