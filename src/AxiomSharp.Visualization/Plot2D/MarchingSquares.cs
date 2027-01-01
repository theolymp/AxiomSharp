namespace AxiomSharp.Visualization;

/// <summary>A straight piece of a level line inside one grid cell.</summary>
public readonly record struct ContourSegment(PlotPoint Start, PlotPoint End);

/// <summary>The level lines of one contour value.</summary>
/// <param name="Level">The value $c$ of the level set $f(x, y) = c$.</param>
/// <param name="Lines">The joined polylines (closed ones repeat their first point at the end).</param>
public sealed partial record ContourLevel(double Level, ImmutableArray<Polyline> Lines);

/// <summary>Result of <see cref="MarchingSquares.Contours(Expression, VariableExpression, VariableExpression, double, double, double, double, int, int, IEnumerable{double}?, int, EvaluationContext?)"/>.</summary>
/// <param name="Levels">One entry per contour value.</param>
/// <param name="Xs">The grid abscissae $x_i$.</param>
/// <param name="Ys">The grid ordinates $y_j$.</param>
/// <param name="Values">The sampled values $f(x_i, y_j)$ (<see cref="double.NaN"/> where evaluation failed).</param>
/// <param name="ZRange">Smallest and largest finite sampled value.</param>
public sealed partial record ContourSet(ImmutableArray<ContourLevel> Levels, ImmutableArray<double> Xs, ImmutableArray<double> Ys,
    double[,] Values, (double Min, double Max) ZRange);

/// <summary>
/// Level lines $f(x, y) = c$ on a rectangular grid by the marching-squares method (floating-point, as all plotting).
/// </summary>
/// <remarks>
/// Every grid cell has four corners; a corner is "high" when its value is $\ge c$. A level line crosses an edge exactly
/// when the edge joins a high and a low corner, at the linearly interpolated point
/// $P = P_a + t\,(P_b - P_a)$, $t = (c - f_a)/(f_b - f_a)$. Cells with two crossed edges get one segment; cells with four
/// crossed edges (diagonally opposite high corners, the saddle cases) are resolved with the mean of the four corner values
/// as the value at the cell centre. Cells with a non-finite corner value are skipped. Segment end points are identified
/// by the grid edge they lie on, so the segments are joined into polylines without any floating-point comparison. A corner whose
/// value equals $c$ is itself the crossing of both adjacent edges (one shared key for the grid point), so a level line through grid
/// points is joined there, and pieces with both ends at the same grid point (zero length) are dropped.
/// </remarks>
public static class MarchingSquares
{
    private enum Edge { Bottom, Right, Top, Left }

    /// <summary>The segments of the level line $f = c$ for the grid values <c>values[i, j]</c> $= f(x_i, y_j)$.</summary>
    public static ImmutableArray<ContourSegment> Segments(double[,] values, IReadOnlyList<double> xs, IReadOnlyList<double> ys, double level)
        => [.. KeyedSegments(values, xs, ys, level).Select(s => new ContourSegment(s.A, s.B))];

    /// <summary>The level line $f = c$ as joined polylines.</summary>
    public static ImmutableArray<Polyline> Lines(double[,] values, IReadOnlyList<double> xs, IReadOnlyList<double> ys, double level)
    {
        var segments = KeyedSegments(values, xs, ys, level);
        var byKey = new Dictionary<long, List<int>>();
        for (int s = 0; s < segments.Count; s++)
        {
            Add(segments[s].KeyA, s);
            Add(segments[s].KeyB, s);
        }
        void Add(long key, int s)
        {
            if (!byKey.TryGetValue(key, out var list))
            {
                byKey[key] = list = [];
            }

            list.Add(s);
        }

        var used = new bool[segments.Count];
        var result = ImmutableArray.CreateBuilder<Polyline>();

        // open lines start at an end point that belongs to one segment only (grid boundary or skipped cell)
        foreach (var start in byKey.Where(kv => kv.Value.Count == 1).Select(kv => kv.Key).ToList())
        {
            if (!used[byKey[start][0]])
            {
                result.Add(Walk(start));
            }
        }

        for (int s = 0; s < segments.Count; s++)
        {
            if (!used[s])
            {
                result.Add(Walk(segments[s].KeyA));
            }
        }

        return result.ToImmutable();

        Polyline Walk(long key)
        {
            var pts = new List<PlotPoint>();
            var first = true;
            while (true)
            {
                int next = -1;
                foreach (var s in byKey[key])
                {
                    if (!used[s]) { next = s; break; }
                }

                if (next < 0)
                {
                    break;
                }

                used[next] = true;
                var seg = segments[next];
                var forward = seg.KeyA == key;
                if (first) { pts.Add(forward ? seg.A : seg.B); first = false; }
                pts.Add(forward ? seg.B : seg.A);
                key = forward ? seg.KeyB : seg.KeyA;
            }
            return new Polyline([.. pts]);
        }
    }

    /// <summary>
    /// Samples $f(x, y)$ on an $n_x \times n_y$ grid with Core's exact evaluator and computes the level lines for the
    /// given values, or for <paramref name="levelCount"/> values spaced evenly strictly between the smallest and the
    /// largest sample, $c_k = z_{\min} + k\,(z_{\max} - z_{\min})/(m + 1)$, $k = 1, \dots, m$.
    /// </summary>
    public static ContourSet Contours(Expression function, VariableExpression x, VariableExpression y,
        double xMin, double xMax, double yMin, double yMax, int nx = 60, int ny = 60,
        IEnumerable<double>? levels = null, int levelCount = 8, EvaluationContext? context = null)
    {
        if (nx < 2 || ny < 2)
        {
            throw new ArgumentOutOfRangeException(nameof(nx), "The grid needs at least 2 x 2 points.");
        }

        var f = function.Compile(context ?? EvaluationContext.Empty, x.Name, y.Name);
        var xs = Enumerable.Range(0, nx).Select(i => xMin + i * (xMax - xMin) / (nx - 1)).ToImmutableArray();
        var ys = Enumerable.Range(0, ny).Select(j => yMin + j * (yMax - yMin) / (ny - 1)).ToImmutableArray();
        var values = new double[nx, ny];
        double zMin = double.PositiveInfinity, zMax = double.NegativeInfinity;
        for (int i = 0; i < nx; i++)
        {
            var xr = PlotGeometry.ExactRational(xs[i]);
            for (int j = 0; j < ny; j++)
            {
                double z;
                try { z = f.Invoke(xr, PlotGeometry.ExactRational(ys[j])).ToDouble(); }
                catch (Exception e) when (e is ArithmeticException or ArgumentException or InvalidOperationException or NotSupportedException) { z = double.NaN; }
                values[i, j] = z;
                if (double.IsFinite(z)) { zMin = Math.Min(zMin, z); zMax = Math.Max(zMax, z); }
            }
        }
        if (!double.IsFinite(zMin))
        {
            (zMin, zMax) = (0, 0);
        }

        var levelList = levels?.ToList()
            ?? [.. Enumerable.Range(1, levelCount).Select(k => zMin + k * (zMax - zMin) / (levelCount + 1))];
        Steps.Add($"Sample f on a {nx} x {ny} grid; z ranges from {zMin:G6} to {zMax:G6}", function);
        Steps.AddFormula("Edge crossing by linear interpolation", @"t = \frac{c - f_a}{f_b - f_a}", rule: "marching squares");

        var result = ImmutableArray.CreateBuilder<ContourLevel>();
        foreach (var c in levelList)
        {
            var lines = Lines(values, xs, ys, c);
            Steps.Add($"Level c = {c:G6}: {lines.Length} line(s)");
            result.Add(new ContourLevel(c, lines));
        }
        return new ContourSet(result.ToImmutable(), xs, ys, values, (zMin, zMax));
    }

    private readonly record struct KeyedSegment(PlotPoint A, long KeyA, PlotPoint B, long KeyB);

    private static List<KeyedSegment> KeyedSegments(double[,] v, IReadOnlyList<double> xs, IReadOnlyList<double> ys, double c)
    {
        int nx = v.GetLength(0), ny = v.GetLength(1);
        if (xs.Count != nx || ys.Count != ny)
        {
            throw new ArgumentException("The coordinate lists must match the grid size.");
        }

        var list = new List<KeyedSegment>();
        for (int i = 0; i < nx - 1; i++)
        {
            for (int j = 0; j < ny - 1; j++)
            {
                double bl = v[i, j], br = v[i + 1, j], tr = v[i + 1, j + 1], tl = v[i, j + 1];
                if (!double.IsFinite(bl) || !double.IsFinite(br) || !double.IsFinite(tr) || !double.IsFinite(tl))
                {
                    continue;
                }

                int index = (bl >= c ? 1 : 0) | (br >= c ? 2 : 0) | (tr >= c ? 4 : 0) | (tl >= c ? 8 : 0);
                switch (index)
                {
                    case 0 or 15: break;
                    case 1 or 14: Seg(Edge.Left, Edge.Bottom); break;
                    case 2 or 13: Seg(Edge.Bottom, Edge.Right); break;
                    case 3 or 12: Seg(Edge.Left, Edge.Right); break;
                    case 4 or 11: Seg(Edge.Right, Edge.Top); break;
                    case 6 or 9: Seg(Edge.Bottom, Edge.Top); break;
                    case 7 or 8: Seg(Edge.Left, Edge.Top); break;
                    case 5 or 10:
                        // saddle: the centre value decides whether the high corners are connected through the cell
                        var centreHigh = (bl + br + tr + tl) / 4 >= c;
                        if ((index == 5) == centreHigh) { Seg(Edge.Bottom, Edge.Right); Seg(Edge.Top, Edge.Left); }
                        else { Seg(Edge.Left, Edge.Bottom); Seg(Edge.Right, Edge.Top); }
                        break;
                }

                void Seg(Edge a, Edge b)
                {
                    var (pa, ka) = Cross(a);
                    var (pb, kb) = Cross(b);
                    if (ka != kb)
                    {
                        list.Add(new KeyedSegment(pa, ka, pb, kb));   // both ends on one grid point: zero length
                    }
                }

                // the crossing on an edge; a corner whose value equals c is the crossing itself (shared vertex key)
                (PlotPoint, long) Cross(Edge e)
                {
                    var (i0, j0, i1, j1) = e switch
                    {
                        Edge.Bottom => (i, j, i + 1, j),
                        Edge.Top => (i, j + 1, i + 1, j + 1),
                        Edge.Left => (i, j, i, j + 1),
                        _ => (i + 1, j, i + 1, j + 1),
                    };
                    double f0 = v[i0, j0], f1 = v[i1, j1];
                    if (f0 == c)
                    {
                        return (new PlotPoint(xs[i0], ys[j0]), VertexKey(i0, j0));
                    }

                    if (f1 == c)
                    {
                        return (new PlotPoint(xs[i1], ys[j1]), VertexKey(i1, j1));
                    }

                    var point = j0 == j1
                        ? new PlotPoint(Lerp(xs[i0], xs[i1], f0, f1), ys[j0])
                        : new PlotPoint(xs[i0], Lerp(ys[j0], ys[j1], f0, f1));
                    // horizontal edge (i, j)-(i+1, j) -> 3k, vertical edge (i, j)-(i, j+1) -> 3k + 1, grid point -> 3k + 2
                    return (point, ((long)j0 * nx + i0) * 3 + (j0 == j1 ? 0 : 1));
                }

                long VertexKey(int a, int b) => ((long)b * nx + a) * 3 + 2;
            }
        }
        return list;

        double Lerp(double p, double q, double fp, double fq) => p + (c - fp) / (fq - fp) * (q - p);
    }
}
