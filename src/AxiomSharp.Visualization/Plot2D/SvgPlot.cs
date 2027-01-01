using System.Globalization;
using System.Security;
using System.Text;

namespace AxiomSharp.Visualization;

/// <summary>Stroke of a plot series.</summary>
public sealed record SeriesStyle
{
    /// <summary>Stroke colour as <c>#rrggbb</c>; <see langword="null"/> takes the next colour of the plot palette.</summary>
    public string? Color { get; init; }

    /// <summary>Stroke width in pixels.</summary>
    public double Width { get; init; } = 2;

    /// <summary>Dash length in pixels (0 = solid).</summary>
    public int Dash { get; init; }

    /// <summary>Legend entry (<see langword="null"/> = none).</summary>
    public string? Label { get; init; }
}

/// <summary>A set of polylines drawn with one style.</summary>
/// <param name="Lines">The polylines in data coordinates (clipped to the final view when rendered).</param>
/// <param name="Bounds">The data rectangle the series wants to be visible.</param>
/// <param name="Style">Stroke (with the resolved colour).</param>
/// <param name="Asymptotes">Abscissae of vertical asymptotes, drawn as dashed lines.</param>
public sealed partial record PlotSeries(ImmutableArray<Polyline> Lines, PlotRect Bounds, SeriesStyle Style, ImmutableArray<double> Asymptotes);

/// <summary>The resolved layout of a plot: view rectangle, ticks and the affine map to pixels.</summary>
/// <param name="View">The visible data rectangle.</param>
/// <param name="XTicks">Ticks of the horizontal axis.</param>
/// <param name="YTicks">Ticks of the vertical axis.</param>
/// <param name="Left">Left edge of the plot area in pixels.</param>
/// <param name="Top">Top edge of the plot area in pixels.</param>
/// <param name="Width">Width of the plot area in pixels.</param>
/// <param name="Height">Height of the plot area in pixels.</param>
public sealed record PlotLayout(PlotRect View, TickSet XTicks, TickSet YTicks, double Left, double Top, double Width, double Height)
{
    /// <summary>
    /// Maps data to pixel coordinates (the $y$ axis points down in pixels):
    /// $X = L + \frac{x - x_{\min}}{x_{\max} - x_{\min}}\,W$, $Y = T + \frac{y_{\max} - y}{y_{\max} - y_{\min}}\,H$.
    /// </summary>
    public (double X, double Y) ToPixel(PlotPoint p) =>
        (Left + (p.X - View.XMin) / (View.XMax - View.XMin) * Width,
         Top + (View.YMax - p.Y) / (View.YMax - View.YMin) * Height);
}

/// <summary>
/// A two-dimensional plot written as SVG (or rasterized to PNG) in pure managed code: function graphs split at poles and
/// jumps, parametric and polar curves, contour lines, frame, axes through the origin, grid, nice ticks with labels,
/// title, axis labels and legend. No native library is involved.
/// </summary>
public sealed class SvgPlot
{
    private static readonly string[] Palette =
        ["#1f77b4", "#d62728", "#2ca02c", "#ff7f0e", "#9467bd", "#8c564b", "#e377c2", "#17becf"];

    private readonly List<PlotSeries> _series = [];

    /// <summary>Creates an empty plot of the given size in pixels.</summary>
    public SvgPlot(int width = 640, int height = 480)
    {
        if (width < 100 || height < 80)
        {
            throw new ArgumentOutOfRangeException(nameof(width), "The plot needs at least 100 x 80 pixels.");
        }

        PixelWidth = width;
        PixelHeight = height;
    }

    /// <summary>Width of the image in pixels.</summary>
    public int PixelWidth { get; }

    /// <summary>Height of the image in pixels.</summary>
    public int PixelHeight { get; }

    /// <summary>Title above the plot area.</summary>
    public string? Title { get; set; }

    /// <summary>Label of the horizontal axis.</summary>
    public string? XLabel { get; set; } = "x";

    /// <summary>Label of the vertical axis.</summary>
    public string? YLabel { get; set; } = "y";

    /// <summary>Draw grid lines at the ticks.</summary>
    public bool ShowGrid { get; set; } = true;

    /// <summary>Draw dashed vertical lines at the poles of function graphs.</summary>
    public bool ShowAsymptotes { get; set; } = true;

    /// <summary>
    /// Anti-alias the curves in <see cref="ToRaster"/> (<see cref="RasterImage.DrawLineSmooth"/>); grid, axes and frame are
    /// axis-parallel and stay crisp. Default on.
    /// </summary>
    public bool AntiAlias { get; set; } = true;

    /// <summary>Draw tick labels, title, axis labels and legend into <see cref="ToRaster"/> with the bitmap font. Default on.</summary>
    public bool RasterText { get; set; } = true;

    /// <summary>Same scale on both axes (circles look round), needed for polar and most parametric plots.</summary>
    public bool EqualAspect { get; set; }

    /// <summary>Widen the view to the enclosing tick multiples (default off: the view is the data range) (see <see cref="Ticks.NiceRange"/>).</summary>
    public bool NiceBounds { get; set; }

    /// <summary>Maximal number of ticks per axis.</summary>
    public int MaxTicks { get; set; } = 8;

    /// <summary>Fixed horizontal view range (default: union of the series).</summary>
    public (double Min, double Max)? XRange { get; set; }

    /// <summary>Fixed vertical view range (default: union of the series).</summary>
    public (double Min, double Max)? YRange { get; set; }

    /// <summary>Prefix of the element ids (clip path), to keep several plots on one HTML page apart.</summary>
    public string Id { get; set; } = "plot";

    /// <summary>The series added so far.</summary>
    public IReadOnlyList<PlotSeries> Series => _series;

    /// <summary>Samples $y = f(x)$ with <see cref="CurveSampler.SampleFunction"/> and adds its branches.</summary>
    public SampledCurve AddFunction(Expression function, VariableExpression variable, double xMin, double xMax,
        SeriesStyle? style = null, SamplingOptions? options = null, EvaluationContext? context = null)
    {
        var curve = CurveSampler.SampleFunction(function, variable, xMin, xMax, options, context);
        AddCurve(curve, style ?? new SeriesStyle { Label = $"y = {function}" });
        return curve;
    }

    /// <summary>Samples the parametric curve $(x(t), y(t))$ and adds it.</summary>
    public SampledCurve AddParametric(Expression x, Expression y, VariableExpression parameter, double tMin, double tMax,
        SeriesStyle? style = null, SamplingOptions? options = null, EvaluationContext? context = null)
    {
        var curve = CurveSampler.SampleParametric(x, y, parameter, tMin, tMax, options, context);
        AddCurve(curve, style);
        return curve;
    }

    /// <summary>Samples the polar curve $r = r(\varphi)$ and adds it (and sets <see cref="EqualAspect"/>).</summary>
    public SampledCurve AddPolar(Expression radius, VariableExpression angle, double phiMin, double phiMax,
        SeriesStyle? style = null, SamplingOptions? options = null, EvaluationContext? context = null)
    {
        var curve = CurveSampler.SamplePolar(radius, angle, phiMin, phiMax, options, context);
        EqualAspect = true;
        AddCurve(curve, style);
        return curve;
    }

    /// <summary>Computes level lines with <see cref="MarchingSquares.Contours"/> and adds one series per level (colours from blue to red).</summary>
    public ContourSet AddContours(Expression function, VariableExpression x, VariableExpression y,
        double xMin, double xMax, double yMin, double yMax, int levelCount = 8, IEnumerable<double>? levels = null,
        int resolution = 60, double width = 1.5, EvaluationContext? context = null)
    {
        var set = MarchingSquares.Contours(function, x, y, xMin, xMax, yMin, yMax, resolution, resolution, levels, levelCount, context);
        var bounds = new PlotRect(xMin, xMax, yMin, yMax);
        for (int k = 0; k < set.Levels.Length; k++)
        {
            var s = set.Levels.Length == 1 ? 0.0 : (double)k / (set.Levels.Length - 1);
            var color = $"#{(int)(40 + 200 * s):x2}{60:x2}{(int)(240 - 200 * s):x2}";
            _series.Add(new PlotSeries(set.Levels[k].Lines, bounds, new SeriesStyle { Color = color, Width = width }, []));
        }
        return set;
    }

    /// <summary>Adds a sampled curve; its view becomes the wanted bounds and its poles the asymptotes.</summary>
    public void AddCurve(SampledCurve curve, SeriesStyle? style = null)
        => AddLines(curve.Unclipped, curve.View, style, curve.Poles);

    /// <summary>Adds arbitrary polylines in data coordinates.</summary>
    public void AddLines(IEnumerable<Polyline> lines, PlotRect bounds, SeriesStyle? style = null, IEnumerable<double>? asymptotes = null)
    {
        style ??= new SeriesStyle();
        if (style.Color is null)
        {
            style = style with { Color = Palette[_series.Count % Palette.Length] };
        }

        _series.Add(new PlotSeries([.. lines], bounds, style, [.. asymptotes ?? []]));
    }

    /// <summary>
    /// Resolves the view: the union of the series bounds (or <see cref="XRange"/>/<see cref="YRange"/>), widened to tick
    /// multiples when <see cref="NiceBounds"/> is set and to a common scale when <see cref="EqualAspect"/> is set.
    /// </summary>
    public PlotLayout Layout()
    {
        double left = 64, right = 16, top = Title is null ? 16 : 36, bottom = XLabel is null ? 32 : 48;
        double pw = PixelWidth - left - right, ph = PixelHeight - top - bottom;

        var xr = XRange ?? (_series.Count == 0 ? (-1, 1) : (_series.Min(s => s.Bounds.XMin), _series.Max(s => s.Bounds.XMax)));
        var yr = YRange ?? (_series.Count == 0 ? (-1, 1) : (_series.Min(s => s.Bounds.YMin), _series.Max(s => s.Bounds.YMax)));
        if (xr.Item1 == xr.Item2)
        {
            xr = (xr.Item1 - 1, xr.Item2 + 1);
        }

        if (yr.Item1 == yr.Item2)
        {
            yr = (yr.Item1 - 1, yr.Item2 + 1);
        }

        if (NiceBounds)
        {
            if (XRange is null)
            {
                xr = Ticks.NiceRange(xr.Item1, xr.Item2, MaxTicks);
            }

            if (YRange is null)
            {
                yr = Ticks.NiceRange(yr.Item1, yr.Item2, MaxTicks);
            }
        }
        if (EqualAspect)
        {
            double ux = (xr.Item2 - xr.Item1) / pw, uy = (yr.Item2 - yr.Item1) / ph;
            if (ux > uy) { var c = (yr.Item1 + yr.Item2) / 2; var half = ux * ph / 2; yr = (c - half, c + half); }
            else if (uy > ux) { var c = (xr.Item1 + xr.Item2) / 2; var half = uy * pw / 2; xr = (c - half, c + half); }
        }
        int xTicks = Math.Max(2, Math.Min(MaxTicks, (int)(pw / 60) + 1));
        int yTicks = Math.Max(2, Math.Min(MaxTicks, (int)(ph / 40) + 1));
        var view = new PlotRect(xr.Item1, xr.Item2, yr.Item1, yr.Item2);
        return new PlotLayout(view, Ticks.Nice(view.XMin, view.XMax, xTicks), Ticks.Nice(view.YMin, view.YMax, yTicks), left, top, pw, ph);
    }

    /// <summary>Writes the plot as a standalone SVG document.</summary>
    public string ToSvg()
    {
        var L = Layout();
        var sb = new StringBuilder();
        sb.Append(CultureInfo.InvariantCulture,
            $"<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"{PixelWidth}\" height=\"{PixelHeight}\" viewBox=\"0 0 {PixelWidth} {PixelHeight}\" font-family=\"sans-serif\">\n");
        sb.Append(CultureInfo.InvariantCulture, $"<rect width=\"{PixelWidth}\" height=\"{PixelHeight}\" fill=\"#ffffff\"/>\n");
        sb.Append(CultureInfo.InvariantCulture,
            $"<defs><clipPath id=\"{Esc(Id)}-area\"><rect x=\"{F(L.Left)}\" y=\"{F(L.Top)}\" width=\"{F(L.Width)}\" height=\"{F(L.Height)}\"/></clipPath></defs>\n");

        double bottomY = L.Top + L.Height, rightX = L.Left + L.Width;
        if (ShowGrid)
        {
            sb.Append("<g class=\"grid\" stroke=\"#e6e6e6\" stroke-width=\"1\">\n");
            foreach (var t in L.XTicks.Values) { var X = L.ToPixel(new(t.ToDouble(), L.View.YMin)).X; sb.Append(LineEl(X, L.Top, X, bottomY)); }
            foreach (var t in L.YTicks.Values) { var Y = L.ToPixel(new(L.View.XMin, t.ToDouble())).Y; sb.Append(LineEl(L.Left, Y, rightX, Y)); }
            sb.Append("</g>\n");
        }

        sb.Append("<g class=\"axes\" stroke=\"#000000\" stroke-width=\"1\">\n");
        if (L.View.YMin <= 0 && L.View.YMax >= 0) { var Y = L.ToPixel(new(0, 0)).Y; sb.Append(LineEl(L.Left, Y, rightX, Y)); }
        if (L.View.XMin <= 0 && L.View.XMax >= 0) { var X = L.ToPixel(new(0, 0)).X; sb.Append(LineEl(X, L.Top, X, bottomY)); }
        sb.Append("</g>\n");

        sb.Append(CultureInfo.InvariantCulture, $"<g class=\"series\" clip-path=\"url(#{Esc(Id)}-area)\" fill=\"none\" stroke-linejoin=\"round\" stroke-linecap=\"round\">\n");
        foreach (var s in _series)
        {
            var dash = s.Style.Dash > 0 ? $" stroke-dasharray=\"{s.Style.Dash}\"" : "";
            foreach (var line in s.Lines)
            {
                foreach (var piece in PlotGeometry.Clip(line, L.View))
                {
                    sb.Append("<polyline points=\"");
                    for (int i = 0; i < piece.Count; i++)
                    {
                        var (X, Y) = L.ToPixel(piece.Points[i]);
                        if (i > 0)
                        {
                            sb.Append(' ');
                        }

                        sb.Append(F(X)).Append(',').Append(F(Y));
                    }
                    sb.Append(CultureInfo.InvariantCulture, $"\" stroke=\"{Esc(s.Style.Color!)}\" stroke-width=\"{F(s.Style.Width)}\"{dash}/>\n");
                }
            }

            if (ShowAsymptotes)
            {
                foreach (var a in s.Asymptotes.Where(a => a >= L.View.XMin && a <= L.View.XMax))
                {
                    var X = L.ToPixel(new(a, 0)).X;
                    sb.Append(CultureInfo.InvariantCulture,
                        $"<line class=\"asymptote\" x1=\"{F(X)}\" y1=\"{F(L.Top)}\" x2=\"{F(X)}\" y2=\"{F(bottomY)}\" stroke=\"#888888\" stroke-width=\"1\" stroke-dasharray=\"5 4\"/>\n");
                }
            }
        }
        sb.Append("</g>\n");

        sb.Append(CultureInfo.InvariantCulture,
            $"<rect class=\"frame\" x=\"{F(L.Left)}\" y=\"{F(L.Top)}\" width=\"{F(L.Width)}\" height=\"{F(L.Height)}\" fill=\"none\" stroke=\"#444444\" stroke-width=\"1\"/>\n");

        sb.Append("<g class=\"ticks\" font-size=\"11\" fill=\"#000000\">\n");
        foreach (var t in L.XTicks.Values)
        {
            var X = L.ToPixel(new(t.ToDouble(), L.View.YMin)).X;
            sb.Append(LineEl(X, bottomY, X, bottomY + 5, "#444444"));
            sb.Append(CultureInfo.InvariantCulture, $"<text x=\"{F(X)}\" y=\"{F(bottomY + 17)}\" text-anchor=\"middle\">{L.XTicks.Format(t)}</text>\n");
        }
        foreach (var t in L.YTicks.Values)
        {
            var Y = L.ToPixel(new(L.View.XMin, t.ToDouble())).Y;
            sb.Append(LineEl(L.Left - 5, Y, L.Left, Y, "#444444"));
            sb.Append(CultureInfo.InvariantCulture, $"<text x=\"{F(L.Left - 8)}\" y=\"{F(Y + 4)}\" text-anchor=\"end\">{L.YTicks.Format(t)}</text>\n");
        }
        sb.Append("</g>\n");

        if (Title is not null)
        {
            sb.Append(CultureInfo.InvariantCulture, $"<text class=\"title\" x=\"{F(PixelWidth / 2.0)}\" y=\"24\" text-anchor=\"middle\" font-size=\"16\" font-weight=\"bold\">{Esc(Title)}</text>\n");
        }

        if (XLabel is not null)
        {
            sb.Append(CultureInfo.InvariantCulture, $"<text class=\"xlabel\" x=\"{F(L.Left + L.Width / 2)}\" y=\"{F(PixelHeight - 10.0)}\" text-anchor=\"middle\" font-size=\"13\" font-style=\"italic\">{Esc(XLabel)}</text>\n");
        }

        if (YLabel is not null)
        {
            double yx = 16, yy = L.Top + L.Height / 2;
            sb.Append(CultureInfo.InvariantCulture, $"<text class=\"ylabel\" x=\"{F(yx)}\" y=\"{F(yy)}\" text-anchor=\"middle\" font-size=\"13\" font-style=\"italic\" transform=\"rotate(-90 {F(yx)} {F(yy)})\">{Esc(YLabel)}</text>\n");
        }

        var legend = _series.Where(s => s.Style.Label is not null).ToList();
        if (legend.Count > 0)
        {
            double lx = rightX - 10, ly = L.Top + 10;
            var w = 34 + 7 * legend.Max(s => s.Style.Label!.Length);
            sb.Append(CultureInfo.InvariantCulture,
                $"<g class=\"legend\" font-size=\"12\"><rect x=\"{F(lx - w)}\" y=\"{F(ly)}\" width=\"{F(w)}\" height=\"{F(8 + 18 * legend.Count)}\" fill=\"#ffffff\" fill-opacity=\"0.85\" stroke=\"#bbbbbb\"/>\n");
            for (int i = 0; i < legend.Count; i++)
            {
                var y = ly + 16 + 18 * i;
                sb.Append(LineEl(lx - w + 6, y - 4, lx - w + 26, y - 4, Esc(legend[i].Style.Color!), legend[i].Style.Width));
                sb.Append(CultureInfo.InvariantCulture, $"<text x=\"{F(lx - w + 30)}\" y=\"{F(y)}\">{Esc(legend[i].Style.Label!)}</text>\n");
            }
            sb.Append("</g>\n");
        }
        sb.Append("</svg>\n");
        return sb.ToString();
    }

    /// <summary>
    /// Rasterizes the same picture (grid, axes, frame, ticks, curves, asymptotes and, with <see cref="RasterText"/>, tick
    /// labels, title, axis labels and legend in the 5 x 7 <see cref="BitmapFont"/>) into a managed
    /// <see cref="RasterImage"/>; encode it with <see cref="RasterImage.ToPng"/>. Curves are anti-aliased when
    /// <see cref="AntiAlias"/> is set.
    /// </summary>
    public RasterImage ToRaster()
    {
        var L = Layout();
        var img = new RasterImage(PixelWidth, PixelHeight);
        double bottomY = L.Top + L.Height, rightX = L.Left + L.Width;
        var grid = new Rgba(230, 230, 230);
        var black = new Rgba(0, 0, 0);
        var frame = new Rgba(68, 68, 68);
        if (ShowGrid)
        {
            foreach (var t in L.XTicks.Values) { var X = L.ToPixel(new(t.ToDouble(), 0)).X; img.DrawLine(X, L.Top, X, bottomY, grid); }
            foreach (var t in L.YTicks.Values) { var Y = L.ToPixel(new(0, t.ToDouble())).Y; img.DrawLine(L.Left, Y, rightX, Y, grid); }
        }
        if (L.View.YMin <= 0 && L.View.YMax >= 0) { var Y = L.ToPixel(new(0, 0)).Y; img.DrawLine(L.Left, Y, rightX, Y, black); }
        if (L.View.XMin <= 0 && L.View.XMax >= 0) { var X = L.ToPixel(new(0, 0)).X; img.DrawLine(X, L.Top, X, bottomY, black); }
        foreach (var s in _series)
        {
            var c = Rgba.FromHex(s.Style.Color!);
            var thick = Math.Max(1, (int)Math.Round(s.Style.Width));
            foreach (var line in s.Lines)
            {
                foreach (var piece in PlotGeometry.Clip(line, L.View))
                {
                    for (int i = 1; i < piece.Count; i++)
                    {
                        var (x0, y0) = L.ToPixel(piece.Points[i - 1]);
                        var (x1, y1) = L.ToPixel(piece.Points[i]);
                        if (AntiAlias)
                        {
                            img.DrawLineSmooth(x0, y0, x1, y1, c, Math.Max(1, s.Style.Width), s.Style.Dash);
                        }
                        else
                        {
                            img.DrawLine(x0, y0, x1, y1, c, thick, s.Style.Dash);
                        }
                    }
                }
            }

            if (ShowAsymptotes)
            {
                foreach (var a in s.Asymptotes.Where(a => a >= L.View.XMin && a <= L.View.XMax))
                {
                    var X = L.ToPixel(new(a, 0)).X;
                    img.DrawLine(X, L.Top, X, bottomY, new Rgba(136, 136, 136), 1, 5);
                }
            }
        }
        img.DrawLine(L.Left, L.Top, rightX, L.Top, frame);
        img.DrawLine(L.Left, bottomY, rightX, bottomY, frame);
        img.DrawLine(L.Left, L.Top, L.Left, bottomY, frame);
        img.DrawLine(rightX, L.Top, rightX, bottomY, frame);
        foreach (var t in L.XTicks.Values) { var X = L.ToPixel(new(t.ToDouble(), 0)).X; img.DrawLine(X, bottomY, X, bottomY + 5, frame); }
        foreach (var t in L.YTicks.Values) { var Y = L.ToPixel(new(0, t.ToDouble())).Y; img.DrawLine(L.Left - 5, Y, L.Left, Y, frame); }
        if (RasterText)
        {
            DrawRasterText(img, L, black);
        }

        return img;
    }

    /// <summary>Tick labels (centred below / right-aligned left of the ticks), title (scale 2), axis labels and legend.</summary>
    private void DrawRasterText(RasterImage img, PlotLayout L, Rgba black)
    {
        const int h = BitmapFont.GlyphHeight;
        double bottomY = L.Top + L.Height, rightX = L.Left + L.Width;
        foreach (var t in L.XTicks.Values)
        {
            var label = L.XTicks.Format(t);
            var X = L.ToPixel(new(t.ToDouble(), 0)).X;
            img.DrawText(label, (int)Math.Round(X - BitmapFont.MeasureWidth(label) / 2.0), (int)bottomY + 8, black);
        }
        foreach (var t in L.YTicks.Values)
        {
            var label = L.YTicks.Format(t);
            var Y = L.ToPixel(new(0, t.ToDouble())).Y;
            img.DrawText(label, (int)L.Left - 8 - BitmapFont.MeasureWidth(label), (int)Math.Round(Y - h / 2.0), black);
        }
        if (Title is not null)
        {
            img.DrawText(Title, (PixelWidth - BitmapFont.MeasureWidth(Title, 2)) / 2, 10, black, 2);
        }

        if (XLabel is not null)
        {
            img.DrawText(XLabel, (int)Math.Round(L.Left + L.Width / 2 - BitmapFont.MeasureWidth(XLabel) / 2.0), PixelHeight - 10 - h, black);
        }

        if (YLabel is not null)
        {
            img.DrawText(YLabel, 12, (int)Math.Round(L.Top + L.Height / 2 + BitmapFont.MeasureWidth(YLabel) / 2.0), black, vertical: true);
        }

        var legend = _series.Where(s => s.Style.Label is not null).ToList();
        if (legend.Count == 0)
        {
            return;
        }

        int w = 34 + legend.Max(s => BitmapFont.MeasureWidth(s.Style.Label!));
        int lx = (int)rightX - 10 - w, ly = (int)L.Top + 10;
        int boxH = 8 + 14 * legend.Count;
        for (int y = ly; y < ly + boxH; y++)
        {
            for (int x = lx; x < lx + w; x++)
            {
                img.Blend(x, y, new Rgba(255, 255, 255), 0.85);   // like fill-opacity 0.85
            }
        }

        var border = new Rgba(187, 187, 187);
        img.DrawLine(lx, ly, lx + w, ly, border); img.DrawLine(lx, ly + boxH, lx + w, ly + boxH, border);
        img.DrawLine(lx, ly, lx, ly + boxH, border); img.DrawLine(lx + w, ly, lx + w, ly + boxH, border);
        for (int i = 0; i < legend.Count; i++)
        {
            int y = ly + 12 + 14 * i;
            var c = Rgba.FromHex(legend[i].Style.Color!);
            img.DrawLine(lx + 6, y, lx + 26, y, c, Math.Max(1, (int)Math.Round(legend[i].Style.Width)));
            img.DrawText(legend[i].Style.Label!, lx + 30, y - h / 2, black);
        }
    }

    /// <summary>Writes <see cref="ToSvg"/> to a file (UTF-8 without byte order mark).</summary>
    public void SaveSvg(string path) => File.WriteAllText(path, ToSvg(), new UTF8Encoding(false));

    /// <summary>Writes <see cref="ToRaster"/> as PNG to a file.</summary>
    public void SavePng(string path) => ToRaster().SavePng(path);

    private static string F(double v) => v.ToString("0.##", CultureInfo.InvariantCulture);

    private static string Esc(string s) => SecurityElement.Escape(s) ?? "";

    private static string LineEl(double x1, double y1, double x2, double y2, string? stroke = null, double? width = null)
    {
        var st = stroke is null ? "" : $" stroke=\"{stroke}\"";
        var w = width is null ? "" : $" stroke-width=\"{F(width.Value)}\"";
        return $"<line x1=\"{F(x1)}\" y1=\"{F(y1)}\" x2=\"{F(x2)}\" y2=\"{F(y2)}\"{st}{w}/>\n";
    }
}
