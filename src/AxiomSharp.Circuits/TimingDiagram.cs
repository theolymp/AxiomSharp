using System.Globalization;
using System.Text;

namespace AxiomSharp.Circuits;

// stacked step curves, one lane per signal, written as SVG without a plotting library
internal static class TimingDiagram
{
    private const double PlotWidth = 640, Top = 10;

    public static string Svg(IReadOnlyList<(string Name, Rational Initial, IReadOnlyList<(Rational Time, Rational Value)> Changes)> lanes,
        Rational end, bool digital)
    {
        var last = lanes.SelectMany(l => l.Changes.Select(c => c.Time)).Append(end).Max();
        // a change at the very end needs some room to be seen
        var right = (last >= end ? last : end).ToDouble();
        if (last >= end || end.IsZero)
        {
            right += right > 0 ? NiceStep(right / 10) : 1;
        }

        // all lanes share one value scale, which always contains zero
        var values = lanes.SelectMany(l => l.Changes.Select(c => c.Value).Append(l.Initial)).Select(v => v.ToDouble()).Append(0).ToList();
        double low = values.Min(), high = digital ? 1 : values.Max();
        if (high <= low)
        {
            high = low + 1;
        }

        var step = digital ? 1 : NiceStep((high - low) / 3);
        low = Math.Floor((low / step) + 1e-9) * step;
        high = Math.Ceiling((high / step) - 1e-9) * step;
        var levels = Enumerable.Range(0, (int)Math.Round((high - low) / step) + 1).Select(i => low + (i * step)).ToList();

        double lane = digital ? 30 : 110, gap = digital ? 18 : 26;
        double nameWidth = 8.5 * lanes.Select(l => l.Name.Length).DefaultIfEmpty(0).Max();
        double labelWidth = 7 * levels.Max(v => Level(v).Length);
        double left = 8 + nameWidth + 12 + labelWidth + 8, width = left + PlotWidth + 16;
        double bottom = Top + (lanes.Count * (lane + gap)) - gap + 6, height = bottom + 38;
        double X(double t) => left + (PlotWidth * t / right);

        var sb = new StringBuilder();
        sb.AppendLine($"<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 {F(width)} {F(height)}\" width=\"{F(width)}\" height=\"{F(height)}\" "
            + "font-family=\"sans-serif\" font-size=\"12\" fill=\"currentColor\">");

        // times far from one are labelled in steps of a thousand, so that nanoseconds do not all read 0
        var tick = NiceStep(right / 10);
        int exponent = tick is >= 0.001 and < 1000 ? 0 : 3 * (int)Math.Floor(Math.Log10(tick * (1 + 1e-9)) / 3);
        double unit = Math.Pow(10, exponent);
        for (int i = 0; i * tick <= right * (1 + 1e-9); i++)
        {
            var x = F(X(i * tick));
            sb.AppendLine($"<line x1=\"{x}\" y1=\"{F(Top - 4)}\" x2=\"{x}\" y2=\"{F(bottom)}\" stroke=\"currentColor\" stroke-opacity=\"0.18\"/>");
            sb.AppendLine($"<text x=\"{x}\" y=\"{F(bottom + 15)}\" text-anchor=\"middle\">{F(i * tick / unit)}</text>");
        }

        sb.AppendLine($"<text x=\"{F(8 + nameWidth)}\" y=\"{F(bottom + 15)}\" text-anchor=\"end\" font-style=\"italic\">t</text>");
        if (exponent != 0)
        {
            sb.AppendLine($"<text x=\"{F(left + PlotWidth)}\" y=\"{F(bottom + 31)}\" text-anchor=\"end\">\u00d7 10<tspan dy=\"-4\" font-size=\"9\">{exponent}</tspan></text>");
        }

        for (int i = 0; i < lanes.Count; i++)
        {
            var (name, initial, changes) = lanes[i];
            double top = Top + (i * (lane + gap));
            double Y(double v) => top + (lane * (high - v) / (high - low));
            sb.AppendLine($"<text x=\"{F(8 + nameWidth)}\" y=\"{F(top + (lane / 2) + 5)}\" text-anchor=\"end\" font-size=\"14\">"
                + $"{System.Security.SecurityElement.Escape(name)}</text>");
            foreach (var level in levels)
            {
                sb.AppendLine($"<line x1=\"{F(left)}\" y1=\"{F(Y(level))}\" x2=\"{F(left + PlotWidth)}\" y2=\"{F(Y(level))}\" "
                    + $"stroke=\"currentColor\" stroke-opacity=\"{(level == 0 ? "0.4" : "0.15")}\" stroke-dasharray=\"3 3\"/>");
                sb.AppendLine($"<text x=\"{F(left - 8)}\" y=\"{F(Y(level) + 3.5)}\" text-anchor=\"end\" font-size=\"10\" fill-opacity=\"0.75\">{Level(level)}</text>");
            }

            var path = new StringBuilder($"M{F(left)} {F(Y(initial.ToDouble()))}");
            foreach (var (time, next) in changes)
            {
                path.Append(CultureInfo.InvariantCulture, $" H{F(X(time.ToDouble()))} V{F(Y(next.ToDouble()))}");
            }

            path.Append(CultureInfo.InvariantCulture, $" H{F(left + PlotWidth)}");
            sb.AppendLine($"<path d=\"{path}\" fill=\"none\" stroke=\"#2b7bd6\" stroke-width=\"2\" stroke-linejoin=\"miter\"/>");
        }

        return sb.Append("</svg>").ToString();
    }

    // the smallest of 1, 2, 5 times a power of ten that is at least the wanted distance
    private static double NiceStep(double wanted)
    {
        var power = Math.Pow(10, Math.Floor(Math.Log10(wanted)));
        return power * (wanted <= power ? 1 : wanted <= 2 * power ? 2 : wanted <= 5 * power ? 5 : 10);
    }

    private static string Level(double value) => Math.Abs(value) is 0 or (>= 0.01 and < 1e6) ? F(value) : value.ToString("G3", CultureInfo.InvariantCulture);

    private static string F(double value) => value.ToString("0.###", CultureInfo.InvariantCulture);
}
