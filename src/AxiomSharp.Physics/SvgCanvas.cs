using System.Globalization;
using System.Text;

namespace AxiomSharp.Physics;

// a small SVG writer for the drawings of Physics, Chemistry and Biology: world coordinates, y upwards
internal sealed class SvgCanvas
{
    private const double Margin = 40;
    private readonly StringBuilder _body = new();
    private readonly double _x0, _y0, _sx, _sy;
    private readonly int _width, _height;

    public SvgCanvas(double xMin, double xMax, double yMin, double yMax, int width = 480, int height = 360, bool square = false)
    {
        var (dx, dy) = (Math.Max(xMax - xMin, 1e-300), Math.Max(yMax - yMin, 1e-300));
        (_width, _height, _x0, _y0) = (width, height, xMin, yMin);
        (_sx, _sy) = ((width - 2 * Margin) / dx, (height - 2 * Margin) / dy);
        if (square)
        {
            _sx = _sy = Math.Min(_sx, _sy);
        }
    }

    public double PixelX(double x) => X(x);

    public static double Number(Expression value) => value.Evaluate(20).ToDouble();

    private double X(double x) => Margin + (x - _x0) * _sx;

    private double Y(double y) => _height - Margin - (y - _y0) * _sy;

    private static string F(double v) => Math.Round(v, 2).ToString(CultureInfo.InvariantCulture);

    public void Line(double x1, double y1, double x2, double y2, string colour = "#222", bool dashed = false) =>
        _body.Append($"<line x1=\"{F(X(x1))}\" y1=\"{F(Y(y1))}\" x2=\"{F(X(x2))}\" y2=\"{F(Y(y2))}\" stroke=\"{colour}\"{(dashed ? " stroke-dasharray=\"4 3\"" : "")}/>\n");

    public void Polyline(IEnumerable<(double X, double Y)> points, string colour) =>
        _body.Append($"<polyline fill=\"none\" stroke=\"{colour}\" points=\"{string.Join(' ', points.Select(p => F(X(p.X)) + "," + F(Y(p.Y))))}\"/>\n");

    // radius in world units along x, or in pixels
    public void Circle(double x, double y, double radius, string colour = "#222", bool pixels = false, bool filled = false) =>
        _body.Append($"<circle cx=\"{F(X(x))}\" cy=\"{F(Y(y))}\" r=\"{F(pixels ? radius : radius * _sx)}\" fill=\"{(filled ? colour : "none")}\" stroke=\"{colour}\"/>\n");

    // dx and dy are pixels, dy downwards
    public void Text(double x, double y, string text, string colour = "#222", string anchor = "start", double dx = 0, double dy = 0) =>
        _body.Append($"<text x=\"{F(X(x) + dx)}\" y=\"{F(Y(y) - 3 + dy)}\" fill=\"{colour}\" font-size=\"11\" text-anchor=\"{anchor}\">{Escape(text)}</text>\n");

    // round values (1, 2 or 5 times a power of ten) in [low, high]
    public static IEnumerable<double> Ticks(double low, double high, int count = 5)
    {
        var raw = (high - low) / count;
        var power = Math.Pow(10, Math.Floor(Math.Log10(raw)));
        var step = power * (raw / power <= 1 ? 1 : raw / power <= 2 ? 2 : raw / power <= 5 ? 5 : 10);
        for (var k = Math.Ceiling(low / step - 1e-9); k * step <= high + step * 1e-9; k++)
        {
            yield return k * step;
        }
    }

    // a horizontal axis at height y with labelled ticks below it and the title under its end
    public void XAxis(double y, double low, double high, string title, int count = 5)
    {
        Line(low, y, high, y);
        foreach (var t in Ticks(low, high, count))
        {
            _body.Append($"<line x1=\"{F(X(t))}\" y1=\"{F(Y(y))}\" x2=\"{F(X(t))}\" y2=\"{F(Y(y) + 4)}\" stroke=\"#222\"/>\n");
            Text(t, y, Label(t), anchor: "middle", dy: 18);
        }

        Text(high, y, title, anchor: "end", dy: 32);
    }

    // a vertical axis at x with labelled ticks left of it and the title above it
    public void YAxis(double x, double low, double high, string title, int count = 5)
    {
        Line(x, low, x, high);
        foreach (var t in Ticks(low, high, count))
        {
            _body.Append($"<line x1=\"{F(X(x) - 4)}\" y1=\"{F(Y(t))}\" x2=\"{F(X(x))}\" y2=\"{F(Y(t))}\" stroke=\"#222\"/>\n");
            Text(x, t, Label(t), anchor: "end", dx: -6, dy: 7);
        }

        Text(x, high, title, anchor: "middle", dy: -12);
    }

    private static string Label(double value) => (value == 0 ? 0 : value).ToString("G6", CultureInfo.InvariantCulture);

    public static string Escape(string text) => text.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;");

    public static string Colour(int index) => (index % 6) switch { 0 => "#1f77b4", 1 => "#d62728", 2 => "#2ca02c", 3 => "#9467bd", 4 => "#ff7f0e", _ => "#17becf" };

    public override string ToString() =>
        $"<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"{_width}\" height=\"{_height}\" viewBox=\"0 0 {_width} {_height}\" font-family=\"sans-serif\">\n{_body}</svg>\n";
}
