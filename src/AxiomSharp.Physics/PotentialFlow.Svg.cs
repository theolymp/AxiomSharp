namespace AxiomSharp.Physics;

// drawings only: the lines of flow are traced in binary floating point
internal readonly record struct TracedTerm(FlowElement Kind, double Strength, double Angle, double X, double Y, double Power)
{
    public (double U, double V) Velocity(double x, double y)
    {
        var (dx, dy) = (x - X, y - Y);
        var r2 = (dx * dx) + (dy * dy);
        switch (Kind)
        {
            case FlowElement.Uniform:
                return (Strength * Math.Cos(Angle), Strength * Math.Sin(Angle));
            case FlowElement.Source:
                return (Strength * dx / (Math.Tau * r2), Strength * dy / (Math.Tau * r2));
            case FlowElement.Vortex:
                return (-Strength * dy / (Math.Tau * r2), Strength * dx / (Math.Tau * r2));
            case FlowElement.Doublet:
                var (p, q, k) = ((dx * dx) - (dy * dy), 2 * dx * dy, Strength / (Math.Tau * r2 * r2));
                return (-k * ((Math.Cos(Angle) * p) + (Math.Sin(Angle) * q)), k * ((Math.Sin(Angle) * p) - (Math.Cos(Angle) * q)));
            default:
                var polar = Math.Atan2(y, x);
                var (r, t) = (Math.Pow(Math.Sqrt((x * x) + (y * y)), Power - 1), (Power - 1) * (polar < 0 ? polar + Math.Tau : polar));
                return (Power * Strength * r * Math.Cos(t), -Power * Strength * r * Math.Sin(t));
        }
    }
}

public sealed partial class PotentialFlow
{
    private const int MostSteps = 1200;

    // a line of flow from a start point until it leaves the window, runs into a singularity or closes
    private static List<(double X, double Y)> Trace(Func<double, double, (double U, double V)> velocity, Func<double, double, bool> stop,
        (double X, double Y) start, double step, double direction)
    {
        var line = new List<(double, double)> { start };
        var (x, y) = start;
        (double, double) Unit(double px, double py)
        {
            var (u, v) = velocity(px, py);
            var n = Math.Sqrt((u * u) + (v * v));
            return n > 0 && double.IsFinite(n) ? (direction * u / n, direction * v / n) : (double.NaN, double.NaN);
        }

        for (var i = 0; i < MostSteps; i++)
        {
            var (ax, ay) = Unit(x, y);
            var (bx, by) = Unit(x + (step * ax / 2), y + (step * ay / 2));
            var (cx, cy) = Unit(x + (step * bx / 2), y + (step * by / 2));
            var (dx, dy) = Unit(x + (step * cx), y + (step * cy));
            var (nx, ny) = (x + (step * (ax + (2 * bx) + (2 * cx) + dx) / 6), y + (step * (ay + (2 * by) + (2 * cy) + dy) / 6));
            if (!double.IsFinite(nx) || !double.IsFinite(ny) || stop(nx, ny))
            {
                break;
            }

            (x, y) = (nx, ny);
            line.Add((x, y));
            if (i > 20 && Math.Abs(x - start.X) < step && Math.Abs(y - start.Y) < step)
            {
                line.Add(start);
                break;
            }
        }

        return line;
    }

    /// <summary>The lines of flow in the window as SVG, axes in metres. Drawn in floating point; no result is read from it.</summary>
    /// <exception cref="ArgumentException">The window is empty.</exception>
    public string ToSvg(Rational xMin, Rational xMax, Rational yMin, Rational yMax, int lines = 17)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(lines, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(lines, 200);
        if (xMin >= xMax || yMin >= yMax)
        {
            throw new ArgumentException($"The window [{xMin}, {xMax}] x [{yMin}, {yMax}] is empty.");
        }

        var (x0, x1, y0, y1) = (xMin.ToDouble(), xMax.ToDouble(), yMin.ToDouble(), yMax.ToDouble());
        var terms = _terms.Select(t => new TracedTerm(t.Kind, SvgCanvas.Number(t.Strength), SvgCanvas.Number(t.Angle),
            t.X.ToDouble(), t.Y.ToDouble(), t.Power.ToDouble())).ToArray();
        (double, double) Velocity(double x, double y)
        {
            double u = 0, v = 0;
            foreach (var t in terms)
            {
                var (a, b) = t.Velocity(x, y);
                (u, v) = (u + a, v + b);
            }

            return (u, v);
        }

        var radius = _body?.Radius.ToDouble() ?? 0;
        var step = (x1 - x0) / 250;
        var poles = terms.Where(t => t.Kind is FlowElement.Source or FlowElement.Vortex or FlowElement.Doublet).ToArray();
        // the widest opening pi/n among the corners
        var corners = terms.Where(t => t.Kind == FlowElement.Corner).ToArray();
        var opening = corners.Length > 0 ? Math.PI / corners.Max(t => t.Power) : Math.Tau;
        bool Outside(double x, double y)
        {
            var angle = Math.Atan2(y, x);
            return (angle < 0 ? angle + Math.Tau : angle) > opening;
        }

        bool Stop(double x, double y) => x < x0 || x > x1 || y < y0 || y > y1 || (corners.Length > 0 && opening < Math.Tau && Outside(x, y))
            || (radius > 0 && (x * x) + (y * y) < radius * radius)
            || (radius == 0 && poles.Any(p => p.Kind != FlowElement.Vortex && Math.Abs(x - p.X) < step && Math.Abs(y - p.Y) < step));

        var seeds = new List<(double X, double Y)>();
        var border = new List<(double X, double Y)>();
        var uniform = terms.Any(t => t.Kind == FlowElement.Uniform && t.Strength != 0);
        foreach (var p in poles.Where(_ => radius == 0))
        {
            if (p.Kind == FlowElement.Vortex && !uniform)
            {
                seeds.AddRange(Enumerable.Range(1, lines / 2).Select(i => (p.X + ((x1 - p.X) * i / ((lines / 2) + 1)), p.Y)));
            }
            else if (p.Kind != FlowElement.Vortex)
            {
                seeds.AddRange(Enumerable.Range(0, lines).Select(i =>
                    (p.X + (2 * step * Math.Cos(Math.Tau * (i + 0.5) / lines)), p.Y + (2 * step * Math.Sin(Math.Tau * (i + 0.5) / lines)))));
            }
        }

        if (uniform || terms.Any(t => t.Kind == FlowElement.Corner))
        {
            for (var i = 0; i < lines; i++)
            {
                var s = (i + 0.5) / lines;
                var y = y0 + ((y1 - y0) * s);
                border.Add((x0 + step, y));
                border.Add((x1 - step, y));
                if (!uniform)
                {
                    var x = x0 + ((x1 - x0) * s);
                    border.Add((x, y0 + step));
                    border.Add((x, y1 - step));
                }
            }
        }

        var svg = new SvgCanvas(x0, x1, y0, y1, 640, 480, square: true);
        var drawn = new List<(double X, double Y)>();
        var apart = (y1 - y0) / (3 * lines);
        foreach (var (seed, fromBorder) in seeds.Select(p => (p, false)).Concat(border.Select(p => (p, true))))
        {
            if (Stop(seed.X, seed.Y)
                || (fromBorder && drawn.Any(p => Math.Abs(p.X - seed.X) < apart && Math.Abs(p.Y - seed.Y) < apart)))
            {
                continue;
            }

            foreach (var direction in new[] { 1.0, -1.0 })
            {
                var line = Trace(Velocity, Stop, seed, step, direction);
                if (line.Count > 1)
                {
                    svg.Polyline(line, SvgCanvas.Colour(0));
                    drawn.AddRange(line);
                }
            }
        }

        if (corners.Length > 0)
        {
            // the walls, up to the edge of the window
            foreach (var angle in new[] { 0.0, opening })
            {
                var (cos, sin) = (Math.Cos(angle), Math.Sin(angle));
                var reach = 0.0;
                var most = Math.Max(Math.Abs(x0), Math.Abs(x1)) + Math.Max(Math.Abs(y0), Math.Abs(y1));
                while (reach < most && (reach + step) * cos >= x0 - 1e-9 && (reach + step) * cos <= x1 + 1e-9
                    && (reach + step) * sin >= y0 - 1e-9 && (reach + step) * sin <= y1 + 1e-9)
                {
                    reach += step;
                }

                svg.Polyline([(0, 0), (reach * cos, reach * sin)], "#222");
            }
        }

        if (radius > 0)
        {
            svg.Polyline(Enumerable.Range(0, 121).Select(i => (radius * Math.Cos(Math.Tau * i / 120), radius * Math.Sin(Math.Tau * i / 120))), "#222");
        }

        svg.XAxis(y0, x0, x1, "x in m");
        svg.YAxis(x0, y0, y1, "y in m");
        return svg.ToString();
    }
}
