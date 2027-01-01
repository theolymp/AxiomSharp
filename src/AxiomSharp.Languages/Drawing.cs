using System.Globalization;
using System.Security;
using System.Text;

namespace AxiomSharp.Languages;

public sealed partial class FiniteAutomaton<TSymbol>
{
    /// <summary>The state diagram in the DOT language of Graphviz.</summary>
    public string ToDot()
    {
        static string Quote(string s) => "\"" + s.Replace("\\", "\\\\", StringComparison.Ordinal).Replace("\"", "\\\"", StringComparison.Ordinal) + "\"";
        var text = new StringBuilder("digraph {\n  rankdir=LR;\n");
        for (var i = 0; i < States.Length; i++)
        {
            text.Append(CultureInfo.InvariantCulture, $"  n{i} [label={Quote(States[i].Name)}, shape={(_accepting[i] ? "doublecircle" : "circle")}];\n");
        }

        foreach (var i in _start)
        {
            text.Append(CultureInfo.InvariantCulture, $"  s{i} [shape=point];\n  s{i} -> n{i};\n");
        }

        foreach (var ((from, to), label) in Edges())
        {
            text.Append(CultureInfo.InvariantCulture, $"  n{from} -> n{to} [label={Quote(label)}];\n");
        }

        return text.Append("}\n").ToString();
    }

    /// <summary>
    /// The state diagram as SVG: states on a circle, an arrow into each start state, a double circle for accepting states,
    /// the letters of parallel moves in one label. For large automata use <see cref="ToDot"/> with a layout program.
    /// </summary>
    /// <exception cref="StateLimitException">More than 40 states.</exception>
    public string ToSvg()
    {
        var n = States.Length;
        if (n > 40)
        {
            throw new StateLimitException($"A circle drawing of {n} states is unreadable; use ToDot() or Minimize() first.");
        }

        const double Radius = 22;
        var ring = n < 2 ? 0 : Math.Max(90, n * 80 / Math.Tau);
        var centre = ring + 100;
        var at = Enumerable.Range(0, n)
            .Select(i => (X: centre - (ring * Math.Cos(Math.Tau * i / n)), Y: centre - (ring * Math.Sin(Math.Tau * i / n))))
            .ToArray();
        var text = new StringBuilder();
        string F(double v) => v.ToString("0.#", CultureInfo.InvariantCulture);
        var side = F(2 * centre);
        text.Append(CultureInfo.InvariantCulture, $"<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"{side}\" height=\"{side}\" viewBox=\"0 0 {side} {side}\" font-family=\"sans-serif\" font-size=\"14\" fill=\"currentColor\">");
        text.Append("<defs><marker id=\"tip\" viewBox=\"0 0 10 10\" refX=\"10\" refY=\"5\" markerWidth=\"8\" markerHeight=\"8\" orient=\"auto\"><path d=\"M0 0L10 5L0 10z\"/></marker></defs>");

        // unit vector away from the middle of the drawing
        (double X, double Y) Out(int i) => n < 2 ? (0, -1) : ((at[i].X - centre) / ring, (at[i].Y - centre) / ring);
        void Path(string d) => text.Append(CultureInfo.InvariantCulture, $"<path d=\"{d}\" fill=\"none\" stroke=\"currentColor\" marker-end=\"url(#tip)\"/>");
        void Label(double x, double y, string label) => text.Append(CultureInfo.InvariantCulture, $"<text x=\"{F(x)}\" y=\"{F(y)}\" text-anchor=\"middle\" dominant-baseline=\"middle\">{SecurityElement.Escape(label)}</text>");

        var edges = Edges().ToList();
        foreach (var ((from, to), label) in edges)
        {
            var a = at[from];
            var b = at[to];
            if (from == to)
            {
                var (ux, uy) = Out(from);
                double Angle(double turn) => Math.Atan2(uy, ux) + turn;
                string Point(double turn, double r) => F(a.X + (r * Math.Cos(Angle(turn)))) + " " + F(a.Y + (r * Math.Sin(Angle(turn))));
                Path($"M{Point(-0.45, Radius)}C{Point(-0.55, 3 * Radius)} {Point(0.55, 3 * Radius)} {Point(0.45, Radius)}");
                Label(a.X + (ux * 3.1 * Radius), a.Y + (uy * 3.1 * Radius), label);
            }
            else
            {
                var (dx, dy) = (b.X - a.X, b.Y - a.Y);
                var length = Math.Sqrt((dx * dx) + (dy * dy));
                var (px, py) = (dy / length, -dx / length);
                var bend = edges.Any(e => e.Key == (to, from)) ? 24.0 : 0;
                var (mx, my) = (((a.X + b.X) / 2) + (2 * bend * px), ((a.Y + b.Y) / 2) + (2 * bend * py));
                (double X, double Y) Toward((double X, double Y) p)
                {
                    var (x, y) = (mx - p.X, my - p.Y);
                    var l = Math.Sqrt((x * x) + (y * y));
                    return (p.X + (Radius * x / l), p.Y + (Radius * y / l));
                }

                var s = Toward(a);
                var t = Toward(b);
                Path($"M{F(s.X)} {F(s.Y)}Q{F(mx)} {F(my)} {F(t.X)} {F(t.Y)}");
                Label(((a.X + b.X) / 2) + ((bend + 11) * px), ((a.Y + b.Y) / 2) + ((bend + 11) * py), label);
            }
        }

        for (var i = 0; i < n; i++)
        {
            var (x, y) = at[i];
            text.Append(CultureInfo.InvariantCulture, $"<circle cx=\"{F(x)}\" cy=\"{F(y)}\" r=\"{F(Radius)}\" fill=\"none\" stroke=\"currentColor\"/>");
            if (_accepting[i])
            {
                text.Append(CultureInfo.InvariantCulture, $"<circle cx=\"{F(x)}\" cy=\"{F(y)}\" r=\"{F(Radius - 4)}\" fill=\"none\" stroke=\"currentColor\"/>");
            }

            Label(x, y, States[i].Name);
        }

        foreach (var i in _start)
        {
            // from outside, turned against the loop of the same state
            var (ux, uy) = Out(i);
            var (sx, sy) = n < 2 ? (-1.0, 0.0) : (-uy, ux);
            var (vx, vy) = ((ux + sx) / Math.Sqrt(2), (uy + sy) / Math.Sqrt(2));
            if (n < 2)
            {
                (vx, vy) = (-1, 0);
            }

            Path($"M{F(at[i].X + (vx * 2.6 * Radius))} {F(at[i].Y + (vy * 2.6 * Radius))}L{F(at[i].X + (vx * Radius))} {F(at[i].Y + (vy * Radius))}");
        }

        return text.Append("</svg>").ToString();
    }

    // one label per ordered pair of states, letters in alphabet order, ε last
    private IEnumerable<KeyValuePair<(int From, int To), string>> Edges()
    {
        var labels = new SortedDictionary<(int, int), List<string>>();
        void Add(int from, int to, string label)
        {
            if (!labels.TryGetValue((from, to), out var list))
            {
                labels[(from, to)] = list = [];
            }

            list.Add(label);
        }

        for (var i = 0; i < States.Length; i++)
        {
            for (var k = 0; k < Alphabet.Length; k++)
            {
                foreach (var j in _moves[i][k])
                {
                    Add(i, j, Convert.ToString(Alphabet[k], CultureInfo.InvariantCulture) ?? string.Empty);
                }
            }

            foreach (var j in _empty[i])
            {
                Add(i, j, "ε");
            }
        }

        return labels.Select(e => KeyValuePair.Create(e.Key, string.Join(", ", e.Value)));
    }
}
