using AxiomSharp.Core.NumberSystems;
using System.Globalization;
using System.Text;

namespace AxiomSharp.Optimization;

// a Gantt chart: one row per label, bars from start to end in seconds, marks for releases and deadlines
internal static class ScheduleChart
{
    public static string Svg(IReadOnlyList<string> rows, IEnumerable<(int Row, Rational Start, Rational End, bool Strong, string? Text)> bars,
        Rational length, IEnumerable<(int Row, Rational Time, bool Release)> marks)
    {
        static string F(double v) => v.ToString("0.##", CultureInfo.InvariantCulture);
        static string Esc(string t) => System.Security.SecurityElement.Escape(t);

        // the unit in which the length is at least 1
        var (factor, unit) = length >= 172800 ? (new Rational(1, 86400), "d") : length >= 7200 ? (new Rational(1, 3600), "h")
            : length >= 300 ? (new Rational(1, 60), "min") : length >= 1 ? (Rational.One, "s") : length * 1000 >= 1 ? (new Rational(1000), "ms")
            : length * 1_000_000 >= 1 ? (new Rational(1_000_000), "µs") : (new Rational(1_000_000_000), "ns");
        double total = (length * factor).ToDouble();
        double left = (rows.Count == 0 ? 0 : rows.Max(r => r.Length) * 8) + 20, plot = 620, row = 34, top = 8;
        double X(Rational t) => left + (plot * (t * factor).ToDouble() / total);
        double bottom = top + (rows.Count * row), width = left + plot + 52, height = bottom + 40;
        var svg = new StringBuilder();
        svg.AppendLine($"<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 {F(width)} {F(height)}\" width=\"{F(width)}\" height=\"{F(height)}\" "
            + "font-family=\"sans-serif\" font-size=\"13\" fill=\"currentColor\">");
        for (int i = 0; i < rows.Count; i++)
        {
            double y = top + (i * row);
            svg.AppendLine($"<text x=\"{F(left - 8)}\" y=\"{F(y + (row / 2))}\" text-anchor=\"end\" dominant-baseline=\"central\">{Esc(rows[i])}</text>");
            svg.AppendLine($"<line x1=\"{F(left)}\" y1=\"{F(y + row - 5)}\" x2=\"{F(left + plot)}\" y2=\"{F(y + row - 5)}\" stroke=\"#999\"/>");
        }

        foreach (var (r, start, end, strong, text) in bars)
        {
            double y = top + (r * row) + 7, x = X(start), w = Math.Max(0.5, X(end) - x);
            svg.AppendLine($"<rect x=\"{F(x)}\" y=\"{F(y)}\" width=\"{F(w)}\" height=\"{F(row - 12)}\" fill=\"{(strong ? "#d9534f" : "#4a7fc1")}\" stroke=\"currentColor\" stroke-width=\"0.5\"/>");
            if (text is not null && w > text.Length * 7)
            {
                svg.AppendLine($"<text x=\"{F(x + (w / 2))}\" y=\"{F(y + ((row - 12) / 2))}\" text-anchor=\"middle\" dominant-baseline=\"central\" fill=\"#fff\">{Esc(text)}</text>");
            }
        }

        foreach (var (r, time, release) in marks)
        {
            double y = top + (r * row), x = X(time);

            // an arrow up at a release, an arrow down at a deadline
            svg.AppendLine(release
                ? $"<path d=\"M{F(x)} {F(y + row - 5)}V{F(y + 3)}m-3 5l3-5l3 5\" fill=\"none\" stroke=\"currentColor\"/>"
                : $"<path d=\"M{F(x)} {F(y + 3)}V{F(y + row - 5)}m-3-5l3 5l3-5\" fill=\"none\" stroke=\"#d9534f\" stroke-width=\"3\"/>");
        }

        // about ten ticks at round numbers
        double step = Math.Pow(10, Math.Floor(Math.Log10(total / 5)));
        step *= total / step > 20 ? 5 : total / step > 10 ? 2 : 1;
        for (int i = 0; i * step <= total * (1 + 1e-9); i++)
        {
            double x = left + (plot * i * step / total);
            svg.AppendLine($"<line x1=\"{F(x)}\" y1=\"{F(bottom)}\" x2=\"{F(x)}\" y2=\"{F(bottom + 5)}\" stroke=\"currentColor\"/>");
            svg.AppendLine($"<text x=\"{F(x)}\" y=\"{F(bottom + 19)}\" text-anchor=\"middle\">{F(i * step)}</text>");
        }

        svg.AppendLine($"<text x=\"{F(left + plot + 20)}\" y=\"{F(bottom + 19)}\">{unit}</text>");
        svg.AppendLine("</svg>");
        return svg.ToString();
    }
}
