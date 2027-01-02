using System.Globalization;

namespace AxiomSharp.Logic;

public sealed partial class StateMachine<TState, TInput, TOutput>
{
    /// <summary>
    /// The state diagram as SVG: the states on a circle, the initial one with an incoming arrow. The labels are placed clear of each other, of the states
    /// and, where there is room, of other arrows; otherwise they get a white ground. The label of an arrow is the
    /// input, for a Mealy machine <c>input/output</c>; a Moore state shows its output below its name.
    /// </summary>
    /// <param name="label">The text of a state, input or output; <see cref="object.ToString"/> if left out.</param>
    public string ToSvg(Func<object, string>? label = null)
    {
        string Label(object value) => label?.Invoke(value) ?? Convert.ToString(value, CultureInfo.InvariantCulture) ?? "";
        static string F(double v) => v.ToString("0.##", CultureInfo.InvariantCulture);
        static string Esc(string t) => System.Security.SecurityElement.Escape(t);

        int n = States.Length;
        var names = States.Select(s => Label(s)).ToArray();
        var marks = Kind == StateMachineKind.Moore ? States.Select(s => Label(Output(s))).ToArray() : [];
        double radius = Math.Max(24, names.Concat(marks).Max(t => t.Length) * 4 + 8);
        var edges = new Dictionary<(int From, int To), List<string>>();
        for (int s = 0; s < n; s++)
        {
            for (int i = 0; i < Inputs.Length; i++)
            {
                var key = (s, _next[s, i]);
                if (!edges.TryGetValue(key, out var list))
                {
                    edges[key] = list = [];
                }

                list.Add(Kind == StateMachineKind.Moore ? Label(Inputs[i]) : $"{Label(Inputs[i])}/{Label(_output[s, i])}");
            }
        }

        var pairs = edges.Keys.ToArray();
        var texts = pairs.Select(k => edges[k]).ToArray();
        double longest = texts.Max(l => l.Max(t => t.Length)) * StateDiagramLayout.CharWidth;

        // widen the ring until every label finds a free place; dense machines keep the best of the tries
        var layout = StateDiagramLayout.Place(n, pairs, texts, radius, longest, 1);
        foreach (double scale in (ReadOnlySpan<double>)[1.3, 1.7, 2.2])
        {
            if (layout.Penalty == 0)
            {
                break;
            }

            var wider = StateDiagramLayout.Place(n, pairs, texts, radius, longest, scale);
            layout = wider.Penalty < layout.Penalty ? wider : layout;
        }

        var box = layout.Bounds;
        var svg = new System.Text.StringBuilder();
        svg.AppendLine($"<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"{F(box.Left)} {F(box.Top)} {F(box.Width)} {F(box.Height)}\" "
            + $"width=\"{F(box.Width)}\" height=\"{F(box.Height)}\" font-family=\"sans-serif\" font-size=\"13\" fill=\"currentColor\">");
        svg.AppendLine("<defs><marker id=\"arrow\" viewBox=\"0 0 10 10\" refX=\"9\" refY=\"5\" markerWidth=\"8\" markerHeight=\"8\" orient=\"auto\">"
            + "<path d=\"M0 0L10 5L0 10z\" fill=\"currentColor\"/></marker></defs>");
        void Text(double x, double y, string text, string fill = "")
            => svg.AppendLine($"<text x=\"{F(x)}\" y=\"{F(y)}\" text-anchor=\"middle\" dominant-baseline=\"middle\"{fill}>{Esc(text)}</text>");

        for (int e = 0; e < pairs.Length; e++)
        {
            var c = layout.Curves[e];
            string d = c.Length == 3
                ? $"M{F(c[0].X)} {F(c[0].Y)}Q{F(c[1].X)} {F(c[1].Y)} {F(c[2].X)} {F(c[2].Y)}"
                : $"M{F(c[0].X)} {F(c[0].Y)}C{F(c[1].X)} {F(c[1].Y)} {F(c[2].X)} {F(c[2].Y)} {F(c[3].X)} {F(c[3].Y)}";
            svg.AppendLine($"<path class=\"edge\" data-edge=\"{e}\" data-from=\"{pairs[e].From}\" data-to=\"{pairs[e].To}\" d=\"{d}\" "
                + "fill=\"none\" stroke=\"currentColor\" marker-end=\"url(#arrow)\"/>");
        }

        for (int s = 0; s < n; s++)
        {
            var (x, y) = layout.States[s];
            svg.AppendLine($"<circle cx=\"{F(x)}\" cy=\"{F(y)}\" r=\"{F(radius)}\" fill=\"none\" stroke=\"currentColor\" stroke-width=\"1.5\"/>");
            Text(x, marks.Length > 0 ? y - 8 : y, names[s]);
            if (marks.Length > 0)
            {
                svg.AppendLine($"<line x1=\"{F(x - (radius * 0.7))}\" y1=\"{F(y)}\" x2=\"{F(x + (radius * 0.7))}\" y2=\"{F(y)}\" stroke=\"#999\"/>");
                Text(x, y + 10, marks[s]);
            }
        }

        var (tail, tip) = layout.Initial;
        svg.AppendLine($"<path d=\"M{F(tail.X)} {F(tail.Y)}L{F(tip.X)} {F(tip.Y)}\" fill=\"none\" stroke=\"currentColor\" marker-end=\"url(#arrow)\"/>");

        // the labels come last, over the lines; one that could not be kept clear gets a white ground
        for (int e = 0; e < pairs.Length; e++)
        {
            var (r, covered) = layout.Labels[e];
            svg.AppendLine($"<rect class=\"label\" data-edge=\"{e}\" x=\"{F(r.Left)}\" y=\"{F(r.Top)}\" width=\"{F(r.Width)}\" height=\"{F(r.Height)}\" "
                + $"fill=\"{(covered ? "#fff" : "none")}\" stroke=\"none\"/>");
            for (int i = 0; i < texts[e].Count; i++)
            {
                Text(r.Left + (r.Width / 2), r.Top + 8.5 + (i * StateDiagramLayout.LineHeight), texts[e][i], covered ? " fill=\"#000\"" : "");
            }
        }

        svg.AppendLine("</svg>");
        return svg.ToString();
    }
}

// positions of the states, the curves of the arrows and the places of their labels
internal sealed class StateDiagramLayout
{
    public const double CharWidth = 7.8, LineHeight = 15;
    private const int Samples = 48;

    internal readonly record struct Box(double Left, double Top, double Width, double Height)
    {
        public double Right => Left + Width;

        public double Bottom => Top + Height;

        public bool Overlaps(Box o) => Left < o.Right && o.Left < Right && Top < o.Bottom && o.Top < Bottom;

        public Box Grown(double by) => new(Left - by, Top - by, Width + (2 * by), Height + (2 * by));

        public double Gap((double X, double Y)[] line)
        {
            double best = double.MaxValue;
            foreach (var (x, y) in line)
            {
                double dx = x - Math.Clamp(x, Left, Right), dy = y - Math.Clamp(y, Top, Bottom);
                best = Math.Min(best, (dx * dx) + (dy * dy));
            }

            return Math.Sqrt(best);
        }

        public bool MeetsCircle((double X, double Y) c, double r)
        {
            double dx = c.X - Math.Clamp(c.X, Left, Right), dy = c.Y - Math.Clamp(c.Y, Top, Bottom);
            return (dx * dx) + (dy * dy) < r * r;
        }

        // the segment is clipped against the four sides
        public bool MeetsSegment((double X, double Y) a, (double X, double Y) b)
        {
            double enter = 0, leave = 1;
            return Clip(a.X, b.X - a.X, Left, Right, ref enter, ref leave) && Clip(a.Y, b.Y - a.Y, Top, Bottom, ref enter, ref leave);
        }

        public bool Meets((double X, double Y)[] line)
        {
            for (int i = 1; i < line.Length; i++)
            {
                if (MeetsSegment(line[i - 1], line[i]))
                {
                    return true;
                }
            }

            return false;
        }

        private static bool Clip(double from, double step, double low, double high, ref double enter, ref double leave)
        {
            if (Math.Abs(step) < 1e-12)
            {
                return from > low && from < high;
            }

            double first = (low - from) / step, second = (high - from) / step;
            enter = Math.Max(enter, Math.Min(first, second));
            leave = Math.Min(leave, Math.Max(first, second));
            return enter < leave;
        }
    }

    public required (double X, double Y)[] States { get; init; }

    public required (double X, double Y)[][] Curves { get; init; }

    public required ((double X, double Y) Tail, (double X, double Y) Tip) Initial { get; init; }

    public required (Box Area, bool Covered)[] Labels { get; init; }

    public required int Penalty { get; init; }

    public required Box Bounds { get; init; }

    public static StateDiagramLayout Place(int n, (int From, int To)[] pairs, List<string>[] texts, double radius, double longest, double scale)
    {
        double ring = n == 1 ? 0 : scale * Math.Max(Math.Max(130, n * ((2 * radius) + longest + 30) / (2 * Math.PI)), radius + longest);
        var at = Enumerable.Range(0, n).Select(s =>
        {
            double angle = Math.PI + (2 * Math.PI * s / n);
            return (X: ring * Math.Cos(angle), Y: ring * Math.Sin(angle));
        }).ToArray();

        var curves = new (double X, double Y)[pairs.Length][];
        var lines = new (double X, double Y)[pairs.Length][];
        var present = pairs.ToHashSet();
        for (int e = 0; e < pairs.Length; e++)
        {
            var (from, to) = pairs[e];
            curves[e] = from == to
                ? Loop(at[from], n == 1 ? -Math.PI / 2 : Math.Atan2(at[from].Y, at[from].X), radius)
                : Arc(at[from], at[to], present.Contains((to, from)) ? 34 * scale : 0, radius);
            lines[e] = Enumerable.Range(0, Samples + 1).Select(i => At(curves[e], (double)i / Samples)).ToArray();
        }

        var initial = Arrow(at[0], n == 1 ? Math.PI : Math.Atan2(at[0].Y, at[0].X), radius, lines);
        (double X, double Y)[] arrow = [initial.Tail, initial.Tip];
        var labels = new (Box Area, bool Covered)[pairs.Length];
        var placed = new List<Box>();
        int penalty = 0;

        // loops have the fewest free places and go first
        foreach (int e in Enumerable.Range(0, pairs.Length).OrderBy(e => pairs[e].From == pairs[e].To ? 0 : 1).ThenBy(e => e))
        {
            double width = (texts[e].Max(t => t.Length) * CharWidth) + 4, height = (texts[e].Count * LineHeight) + 2;
            var best = (Score: double.MaxValue, Area: default(Box), Hard: 0, Unclear: 0);
            foreach (double distance in (ReadOnlySpan<double>)[3, 10, 20, 32, 48, 68, 92, 120, 160])
            {
                foreach (double t in (ReadOnlySpan<double>)[0.5, 0.4, 0.6, 0.3, 0.7, 0.22, 0.78, 0.15, 0.85])
                {
                    foreach (int side in (ReadOnlySpan<int>)[-1, 1])
                    {
                        var p = At(curves[e], t);
                        var q = At(curves[e], t + 0.01);
                        double ux = q.X - p.X, uy = q.Y - p.Y, u = Math.Sqrt((ux * ux) + (uy * uy));
                        double nx = -side * uy / u, ny = side * ux / u;
                        double off = distance + (Math.Abs(nx) * width / 2) + (Math.Abs(ny) * height / 2);
                        var area = new Box(p.X + (nx * off) - (width / 2), p.Y + (ny * off) - (height / 2), width, height);
                        int blocked = placed.Count(area.Overlaps) + at.Count(c => area.MeetsCircle(c, radius + 2));
                        int crossed = lines.Count(area.Meets) + (area.Meets(arrow) ? 1 : 0);
                        double score = (1000 * blocked) + (100 * crossed) + distance + (20 * Math.Abs(t - 0.5)) + (side > 0 ? 1 : 0);
                        int unclear = (Ambiguous(area, e, lines) ? 1 : 0) + (placed.Any(area.Grown(6).Overlaps) ? 1 : 0);
                        score += 60 * unclear;
                        if (score < best.Score)
                        {
                            best = (score, area, (1000 * blocked) + (10 * crossed), unclear);
                        }
                    }
                }

                // farther places cannot beat a clear one that is this near
                if (best.Score < distance + 30 && best.Unclear == 0)
                {
                    break;
                }
            }

            placed.Add(best.Area);
            labels[e] = (best.Area, best.Hard > 0);
            penalty += best.Hard + best.Unclear;
        }

        var points = lines.SelectMany(l => l)
            .Concat(at.SelectMany(c => new[] { (X: c.X - radius, Y: c.Y - radius), (X: c.X + radius, Y: c.Y + radius) }))
            .Concat(labels.SelectMany(l => new[] { (X: l.Area.Left, Y: l.Area.Top), (X: l.Area.Right, Y: l.Area.Bottom) }))
            .Append(initial.Tail)
            .ToList();
        double left = points.Min(p => p.X) - 10, top = points.Min(p => p.Y) - 10;
        return new StateDiagramLayout
        {
            States = at,
            Curves = curves,
            Initial = initial,
            Labels = labels,
            Penalty = penalty,
            Bounds = new Box(left, top, points.Max(p => p.X) + 10 - left, points.Max(p => p.Y) + 10 - top),
        };
    }

    // a label about as near to a foreign arrow as to its own is read wrongly
    private static bool Ambiguous(Box area, int own, (double X, double Y)[][] lines)
    {
        double mine = area.Gap(lines[own]);
        for (int e = 0; e < lines.Length; e++)
        {
            if (e != own && area.Gap(lines[e]) < mine + 8)
            {
                return true;
            }
        }

        return false;
    }

    private static double Distance((double X, double Y) p, (double X, double Y)[] line)
    {
        double best = double.MaxValue;
        foreach (var q in line)
        {
            best = Math.Min(best, Math.Sqrt(((p.X - q.X) * (p.X - q.X)) + ((p.Y - q.Y) * (p.Y - q.Y))));
        }

        return best;
    }

    // a point of a quadratic (3 points) or cubic (4 points) Bezier curve
    private static (double X, double Y) At((double X, double Y)[] c, double t)
    {
        Span<(double X, double Y)> work = stackalloc (double, double)[c.Length];
        c.CopyTo(work);
        for (int level = c.Length - 1; level > 0; level--)
        {
            for (int i = 0; i < level; i++)
            {
                work[i] = (work[i].X + (t * (work[i + 1].X - work[i].X)), work[i].Y + (t * (work[i + 1].Y - work[i].Y)));
            }
        }

        return work[0];
    }

    // a loop that points away from the centre
    private static (double X, double Y)[] Loop((double X, double Y) a, double outward, double radius)
    {
        (double X, double Y) P(double r, double angle) => (a.X + (r * Math.Cos(angle)), a.Y + (r * Math.Sin(angle)));
        return [P(radius, outward - 0.5), P(radius + 55, outward - 0.55), P(radius + 55, outward + 0.55), P(radius, outward + 0.5)];
    }

    // the control point lies beside the middle of the chord, on the right of the direction of travel
    private static (double X, double Y)[] Arc((double X, double Y) a, (double X, double Y) b, double bend, double radius)
    {
        double dx = b.X - a.X, dy = b.Y - a.Y, length = Math.Sqrt((dx * dx) + (dy * dy));
        var control = (X: ((a.X + b.X) / 2) - (dy / length * 2 * bend), Y: ((a.Y + b.Y) / 2) + (dx / length * 2 * bend));
        (double X, double Y) Rim((double X, double Y) node)
        {
            double vx = control.X - node.X, vy = control.Y - node.Y, v = Math.Sqrt((vx * vx) + (vy * vy));
            return (node.X + (radius * vx / v), node.Y + (radius * vy / v));
        }

        return [Rim(a), control, Rim(b)];
    }

    // the initial arrow takes the direction farthest from the other arrows, outwards if that is free
    private static ((double X, double Y) Tail, (double X, double Y) Tip) Arrow((double X, double Y) state, double outward, double radius,
        (double X, double Y)[][] lines)
    {
        var best = (Room: -1.0, Tail: state, Tip: state);
        foreach (double turn in (ReadOnlySpan<double>)[0, 0.7, -0.7, 1.4, -1.4, 2.1, -2.1])
        {
            double angle = outward + turn, x = Math.Cos(angle), y = Math.Sin(angle);
            var tail = (X: state.X + ((radius + 34) * x), Y: state.Y + ((radius + 34) * y));
            var tip = (X: state.X + (radius * x), Y: state.Y + (radius * y));
            double room = 24;
            for (int i = 0; i <= 4; i++)
            {
                var p = (tip.X + ((tail.X - tip.X) * i / 4), tip.Y + ((tail.Y - tip.Y) * i / 4));
                foreach (var line in lines)
                {
                    room = Math.Min(room, Distance(p, line));
                }
            }

            if (room > best.Room)
            {
                best = (room, tail, tip);
            }
        }

        return (best.Tail, best.Tip);
    }
}
