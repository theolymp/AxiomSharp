using System.Globalization;
using System.Text;
using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Quantum;

// the real roots of the polynomials of the states, which are all simple
internal static class OrbitalRoots
{
    public static IEnumerable<Rational> Of(Rational[] coefficients, int digits)
    {
        var p = Polynomial.Of(coefficients);
        if (p.IsConstant)
        {
            yield break;
        }

        var sturm = p.SturmSequence();
        var width = new Rational(1, System.Numerics.BigInteger.Pow(10, digits + 2));
        foreach (var interval in p.IsolateRoots())
        {
            var (lo, hi) = interval;
            if (p.SignAt(hi) == 0)
            {
                yield return hi;
                continue;
            }

            while (hi - lo > width)
            {
                // on the decimal grid, so that the numbers stay short
                var mid = RationalMath.Round((lo + hi) / 2, digits + 5);
                var sign = p.SignAt(mid);
                if (sign == 0)
                {
                    (lo, hi) = (mid, mid);
                }
                else if (sign == p.SignAt(hi))
                {
                    hi = mid;
                }
                else
                {
                    lo = mid;
                }
            }

            yield return RationalMath.Round((lo + hi) / 2, digits);
        }
    }
}

// a grid of signed values as coloured squares with two axes
internal static class OrbitalSvg
{
    public static string Draw(double[,] values, double largest, double half, string across, string up, string title)
    {
        const double Left = 60, Top = 30, Size = 420;
        var cells = values.GetLength(0);
        var cell = Size / cells;
        // neighbouring cells share their rounded edge, so that no seam and no overlap shows
        double Edge(double start, int index) => Math.Round(start + (index * cell), 2);
        static string F(double v) => Math.Round(v, 2).ToString(CultureInfo.InvariantCulture);
        var svg = new StringBuilder();
        svg.Append($"<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"500\" height=\"500\" viewBox=\"0 0 500 500\" font-family=\"sans-serif\" font-size=\"11\">\n");
        svg.Append($"<text x=\"{F(Left + (Size / 2))}\" y=\"18\" text-anchor=\"middle\">{title}</text>\n");
        for (var i = 0; i < cells; i++)
        {
            for (var k = 0; k < cells; k++)
            {
                var strength = largest > 0 ? Math.Pow(Math.Abs(values[i, k]) / largest, 0.5) : 0;
                if (strength < 0.04)
                {
                    continue;
                }

                svg.Append($"<rect shape-rendering=\"crispEdges\" x=\"{F(Edge(Left, i))}\" y=\"{F(Edge(Top, cells - 1 - k))}\" width=\"{F(Edge(Left, i + 1) - Edge(Left, i))}\" height=\"{F(Edge(Top, cells - k) - Edge(Top, cells - 1 - k))}\" fill=\"{(values[i, k] > 0 ? "#1f77b4" : "#d62728")}\" fill-opacity=\"{F(strength)}\"/>\n");
            }
        }

        svg.Append($"<rect x=\"{F(Left)}\" y=\"{F(Top)}\" width=\"{F(Size)}\" height=\"{F(Size)}\" fill=\"none\" stroke=\"#222\"/>\n");
        var raw = half / 2.5;
        var power = Math.Pow(10, Math.Floor(Math.Log10(raw)));
        var step = power * (raw / power <= 1 ? 1 : raw / power <= 2 ? 2 : raw / power <= 5 ? 5 : 10);
        for (var n = Math.Ceiling(-half / step); n * step <= half; n++)
        {
            var at = (n * step + half) / (2 * half) * Size;
            var label = F(n * step);
            svg.Append($"<line x1=\"{F(Left + at)}\" y1=\"{F(Top + Size)}\" x2=\"{F(Left + at)}\" y2=\"{F(Top + Size + 4)}\" stroke=\"#222\"/>\n");
            svg.Append($"<text x=\"{F(Left + at)}\" y=\"{F(Top + Size + 16)}\" text-anchor=\"middle\">{label}</text>\n");
            svg.Append($"<line x1=\"{F(Left - 4)}\" y1=\"{F(Top + Size - at)}\" x2=\"{F(Left)}\" y2=\"{F(Top + Size - at)}\" stroke=\"#222\"/>\n");
            svg.Append($"<text x=\"{F(Left - 7)}\" y=\"{F(Top + Size - at + 4)}\" text-anchor=\"end\">{label}</text>\n");
        }

        svg.Append($"<text x=\"{F(Left + (Size / 2))}\" y=\"{F(Top + Size + 34)}\" text-anchor=\"middle\">{across}</text>\n");
        svg.Append($"<text x=\"16\" y=\"{F(Top + (Size / 2))}\" text-anchor=\"middle\" transform=\"rotate(-90 16 {F(Top + (Size / 2))})\">{up}</text>\n");
        return svg.Append("</svg>\n").ToString();
    }
}
