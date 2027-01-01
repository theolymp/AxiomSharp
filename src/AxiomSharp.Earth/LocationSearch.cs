namespace AxiomSharp.Earth;

// The least-squares search for a place, in doubles and in units of the distance of two stations: residuals are
// o_i - |p - s_i|, for arrival times minus their mean (which is the best origin time times the speed). It only supplies
// starting points; the values that are returned to the caller come from the exact iteration.
internal sealed class LocationSearch(ImmutableArray<(double L, double M)> stations, ImmutableArray<double> observed, bool arrivals)
{
    private const double Far = 1e6;
    private const double Level = 1e-20;

    /// <summary>The origin time, times the speed, that fits the place best; zero for distances.</summary>
    public double Origin(double l, double m)
    {
        double sum = 0;
        for (int i = 0; arrivals && i < stations.Length; i++)
        {
            sum += observed[i] - Distance(l, m, i);
        }

        return sum / stations.Length;
    }

    /// <summary>
    /// The place with the smallest sum of squares, and a second one if a separate minimum is practically as low. Empty if
    /// the sum keeps falling towards infinity or no start settles.
    /// </summary>
    public IReadOnlyList<(double L, double M)> Best()
    {
        var found = new List<(double L, double M, double Cost)>();
        double escaped = double.PositiveInfinity;
        foreach (var (l, m) in Starts())
        {
            var end = Descend(l, m);
            if (Math.Abs(end.L) + Math.Abs(end.M) > Far)
            {
                escaped = Math.Min(escaped, end.Cost);
            }
            else if (end.Settled)
            {
                found.Add((end.L, end.M, end.Cost));
            }
        }

        if (found.Count == 0)
        {
            return [];
        }

        var best = found.MinBy(f => f.Cost);
        if (escaped < best.Cost * (1 - 1e-6) - Level)
        {
            return [];
        }

        List<(double L, double M)> places = [(best.L, best.M)];
        foreach (var other in found.OrderBy(f => f.Cost))
        {
            // a second minimum is separated from the first by a rise of the sum between them
            if (other.Cost <= best.Cost * (1 + 1e-6) + Level
                && Math.Abs(other.L - best.L) + Math.Abs(other.M - best.M) > 1e-4
                && Cost((other.L + best.L) / 2, (other.M + best.M) / 2) > 2 * Math.Max(other.Cost, best.Cost) + Level)
            {
                places.Add((other.L, other.M));
                break;
            }
        }

        return places;
    }

    private double Distance(double l, double m, int i) => double.Hypot(l - stations[i].L, m - stations[i].M);

    private double Cost(double l, double m)
    {
        var origin = Origin(l, m);
        double sum = 0;
        for (int i = 0; i < stations.Length; i++)
        {
            var r = observed[i] - origin - Distance(l, m, i);
            sum += r * r;
        }

        return sum;
    }

    // the centre, three rings around it and the closed solutions of groups of three stations
    private IEnumerable<(double L, double M)> Starts()
    {
        var (cl, cm) = (stations.Average(s => s.L), stations.Average(s => s.M));
        var radius = stations.Max(s => double.Hypot(s.L - cl, s.M - cm));
        yield return (cl, cm + radius / 3);
        yield return (cl, cm - radius / 3);
        foreach (var factor in new[] { 0.5, 2, 8 })
        {
            for (int k = 0; k < 8; k++)
            {
                var (sin, cos) = Math.SinCos((k + 0.3) * Math.PI / 4);
                yield return (cl + factor * radius * cos, cm + factor * radius * sin);
            }
        }

        foreach (var (i, j, k) in Triples())
        {
            foreach (var place in Closed(i, j, k))
            {
                yield return place;
            }
        }
    }

    // all groups of three for up to six stations, else a fixed selection of 24
    private IEnumerable<(int, int, int)> Triples()
    {
        int n = stations.Length;
        if (n <= 6)
        {
            for (int i = 0; i < n; i++)
            {
                for (int j = i + 1; j < n; j++)
                {
                    for (int k = j + 1; k < n; k++)
                    {
                        yield return (i, j, k);
                    }
                }
            }

            yield break;
        }

        for (int t = 0; t < 24; t++)
        {
            var (i, j, k) = (t % n, (t + n / 3) % n, (t + 2 * n / 3 + t / n) % n);
            if (i != j && j != k && i != k)
            {
                yield return (i, j, k);
            }
        }
    }

    // the differences of the circle equations are linear in the place and, for arrivals, in the origin time s:
    // l = a + b s, m = c + d s, and the circle of the first station is then a quadratic in s
    private IEnumerable<(double L, double M)> Closed(int i, int j, int k)
    {
        var (l0, m0) = stations[i];
        double o0 = observed[i];
        (double A, double B, double C, double D) Row(int x)
        {
            var (l, m) = stations[x];
            var o = observed[x];
            return (2 * (l - l0), 2 * (m - m0), l * l + m * m - l0 * l0 - m0 * m0 - (o * o - o0 * o0), arrivals ? 2 * (o - o0) : 0);
        }

        var (p, q) = (Row(j), Row(k));
        var det = p.A * q.B - p.B * q.A;
        if (Math.Abs(det) < 1e-12)
        {
            yield break;
        }

        var (a, b) = ((p.C * q.B - p.B * q.C) / det, (p.D * q.B - p.B * q.D) / det);
        var (c, d) = ((p.A * q.C - p.C * q.A) / det, (p.A * q.D - p.D * q.A) / det);
        if (!arrivals)
        {
            yield return (a, c);
            yield break;
        }

        var (u, w) = (a - l0, c - m0);
        var (qa, qb, qc) = (b * b + d * d - 1, 2 * (u * b + w * d + o0), u * u + w * w - o0 * o0);
        var root = Math.Sqrt(Math.Max(0, qb * qb - 4 * qa * qc));
        foreach (var s in new[] { (-qb + root) / (2 * qa), (-qb - root) / (2 * qa) })
        {
            if (double.IsFinite(s))
            {
                yield return (a + b * s, c + d * s);
            }
        }
    }

    // Levenberg-Marquardt in the two coordinates of the place
    private (double L, double M, double Cost, bool Settled) Descend(double l, double m)
    {
        double damping = 1e-3, cost = Cost(l, m);
        var rows = new (double L, double M, double R)[stations.Length];
        for (int iteration = 0; iteration < 500 && Math.Abs(l) + Math.Abs(m) <= Far; iteration++)
        {
            var origin = Origin(l, m);
            double meanL = 0, meanM = 0;
            for (int i = 0; i < stations.Length; i++)
            {
                var distance = Distance(l, m, i);
                rows[i] = distance == 0 ? (0, 0, observed[i] - origin)
                    : ((stations[i].L - l) / distance, (stations[i].M - m) / distance, observed[i] - origin - distance);
                (meanL, meanM) = (meanL + rows[i].L / stations.Length, meanM + rows[i].M / stations.Length);
            }

            double ll = 0, lm = 0, mm = 0, gl = 0, gm = 0;
            foreach (var row in rows)
            {
                var (jl, jm) = arrivals ? (row.L - meanL, row.M - meanM) : (row.L, row.M);
                (ll, lm, mm, gl, gm) = (ll + jl * jl, lm + jl * jm, mm + jm * jm, gl + jl * row.R, gm + jm * row.R);
            }

            var (dl, dm) = (ll * (1 + damping) + 1e-300, mm * (1 + damping) + 1e-300);
            var det = dl * dm - lm * lm;
            var (sl, sm) = ((lm * gm - dm * gl) / det, (lm * gl - dl * gm) / det);
            var next = Cost(l + sl, m + sm);
            if (next <= cost)
            {
                (l, m, cost, damping) = (l + sl, m + sm, next, Math.Max(damping / 10, 1e-12));
            }
            else
            {
                damping *= 10;
            }

            if (Math.Abs(sl) + Math.Abs(sm) <= 1e-12 * (1 + Math.Abs(l) + Math.Abs(m)))
            {
                return (l, m, cost, true);
            }
        }

        return (l, m, cost, false);
    }
}
