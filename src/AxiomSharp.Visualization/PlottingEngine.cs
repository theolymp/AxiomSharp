#nullable enable

using System.Globalization;
using System.Text;

namespace AxiomSharp.Visualization;

/// <summary>
/// High-performance plotting engine for mathematical functions and data visualization.
/// Supports 2D/3D plots, contour plots, vector fields, and interactive visualizations.
/// </summary>
public class PlottingEngine : IDisposable
{
    private SKSurface? _surface;
    private SKCanvas? _canvas;
    private readonly PlottingOptions _options;

    /// <summary>Creates an engine drawing on an in-memory <paramref name="width"/> x <paramref name="height"/> pixel RGBA surface.</summary>
    public PlottingEngine(int width = 800, int height = 600, PlottingOptions? options = null)
    {
        Width = width;
        Height = height;
        _options = options ?? PlottingOptions.Default;

        var info = new SKImageInfo(width, height, SKColorType.Rgba8888, SKAlphaType.Premul);
        _surface = SKSurface.Create(info);
        _canvas = _surface?.Canvas ?? throw new InvalidOperationException("Failed to create canvas");

        InitializeCanvas();
    }

    /// <summary>Surface width in pixels.</summary>
    public int Width { get; }
    /// <summary>Surface height in pixels.</summary>
    public int Height { get; }

    /// <summary>
    /// Plot a mathematical function y = f(x) over the specified domain. The graph is sampled with
    /// <see cref="CurveSampler.SampleFunction"/>, split at poles and jumps and clipped to the visible $y$ range, which is
    /// <see cref="PlotStyle.YMin"/>..<see cref="PlotStyle.YMax"/> or, with <see cref="PlotStyle.AutoScaleY"/>, the robust
    /// automatic range of <see cref="CurveSampler.AutoRange"/>.
    /// </summary>
    public PlotResult PlotFunction(Expression function, VariableExpression variable,
        double xMin, double xMax, int numPoints = 1000, PlotStyle? style = null, EvaluationContext? context = null)
    {
        style ??= PlotStyle.Default;
        var curve = CurveSampler.SampleFunction(function, variable, xMin, xMax,
            new SamplingOptions { Points = numPoints, YRange = style.AutoScaleY ? null : (style.YMin, style.YMax) }, context);
        var (yMin, yMax) = curve.YRange;

        using (var paint = CreatePaint(style.LineColor, style.LineWidth))
        {
            foreach (var branch in curve.Branches)
            {
                var points = branch.Points.Select(p => new SKPoint(TransformX(p.X, xMin, xMax), TransformY(p.Y, yMin, yMax))).ToList();
                if (points.Count > 1)
                {
                    DrawSmoothCurve(points, paint);
                }
            }
        }

        DrawAxes(xMin, xMax, yMin, yMax);
        DrawLabels($"y = {function}", xMin, xMax, yMin, yMax);

        var result = new PlotResult
        {
            PointCount = curve.DefinedCount,
            XRange = (xMin, xMax),
            YRange = (yMin, yMax),
            FunctionExpression = function.ToString()
        };
        result.Metadata["Discontinuities"] = curve.Discontinuities;
        result.Metadata["Branches"] = curve.Branches.Length;
        return result;
    }

    /// <summary>
    /// Plot a polar curve $r = r(\varphi)$ as $x = r\cos\varphi$, $y = r\sin\varphi$ (axes auto-scaled to the curve).
    /// </summary>
    public PlotResult PlotPolar(Expression radius, VariableExpression angle, double phiMin, double phiMax,
        int numPoints = 1000, PlotStyle? style = null, EvaluationContext? context = null)
    {
        style ??= PlotStyle.Default;
        var curve = CurveSampler.SamplePolar(radius, angle, phiMin, phiMax, new SamplingOptions { Points = numPoints }, context);
        var (xMin, xMax) = curve.XRange;
        var (yMin, yMax) = curve.YRange;
        using (var paint = CreatePaint(style.LineColor, style.LineWidth))
        {
            foreach (var branch in curve.Branches)
            {
                var points = branch.Points.Select(p => new SKPoint(TransformX(p.X, xMin, xMax), TransformY(p.Y, yMin, yMax))).ToList();
                if (points.Count > 1)
                {
                    DrawSmoothCurve(points, paint);
                }
            }
        }

        DrawAxes(xMin, xMax, yMin, yMax);
        DrawLabels($"r = {radius}", xMin, xMax, yMin, yMax);
        return new PlotResult
        {
            PointCount = curve.DefinedCount,
            XRange = (xMin, xMax),
            YRange = (yMin, yMax),
            FunctionExpression = $"Polar: r={radius}"
        };
    }

    /// <summary>
    /// Plot multiple functions on the same axes, with a legend.
    /// </summary>
    /// <remarks>
    /// An entry whose <see cref="PlotStyle.LineColor"/> differs from the default colour (<see cref="PlotStyle.Default"/>)
    /// keeps it; entries with the default colour get the next colour of a palette of distinct colours. The returned
    /// $y$ range is the union of the ranges of all curves.
    /// </remarks>
    public PlotResult PlotFunctions(IEnumerable<(Expression Function, VariableExpression Variable, PlotStyle Style)> functions,
        double xMin, double xMax, int numPoints = 1000, EvaluationContext? context = null)
    {
        var list = functions.ToList();
        if (list.Count == 0)
        {
            return new PlotResult { XRange = (xMin, xMax) };
        }

        var allResults = new List<PlotResult>();
        var colors = GetDistinctColors(list.Count);
        var used = new List<SKColor>();
        int paletteIndex = 0;

        foreach (var (function, variable, baseStyle) in list)
        {
            var color = baseStyle.LineColor != PlotStyle.Default.LineColor
                ? baseStyle.LineColor
                : colors[paletteIndex++ % colors.Count];
            used.Add(color);
            var result = PlotFunction(function, variable, xMin, xMax, numPoints, baseStyle with { LineColor = color }, context);
            allResults.Add(result);
        }

        // Create combined legend
        DrawLegend(list.Select((f, i) => (f.Function.ToString(), used[i])).ToList());

        return new PlotResult
        {
            PointCount = allResults.Sum(r => r.PointCount),
            XRange = (xMin, xMax),
            YRange = (allResults.Min(r => r.YRange.Min), allResults.Max(r => r.YRange.Max)),
            FunctionExpression = string.Join(", ", allResults.Select(r => r.FunctionExpression))
        };
    }

    /// <summary>
    /// Create a parametric plot with x = f(t), y = g(t).
    /// </summary>
    public PlotResult PlotParametric(Expression xFunction, Expression yFunction, VariableExpression parameter,
        double tMin, double tMax, int numPoints = 1000, PlotStyle? style = null, EvaluationContext? context = null)
    {
        style ??= PlotStyle.Default;
        var fx = xFunction.Compile(context ?? EvaluationContext.Empty, parameter.Name);
        var fy = yFunction.Compile(context ?? EvaluationContext.Empty, parameter.Name);

        var points = new List<SKPoint>();
        var dt = (tMax - tMin) / (numPoints - 1);
        var xValues = new List<double>();
        var yValues = new List<double>();

        // Calculate parametric values
        for (int i = 0; i < numPoints; i++)
        {
            var t = tMin + i * dt;
            try
            {
                var tr = Rational.FromDouble(t);
                var x = fx.Invoke(tr).ToDouble();
                var y = fy.Invoke(tr).ToDouble();

                xValues.Add(x);
                yValues.Add(y);
            }
            catch
            {
                continue;
            }
        }

        if (xValues.Count == 0)
        {
            return new PlotResult();
        }

        var xMin = xValues.Min();
        var xMax = xValues.Max();
        var yMin = yValues.Min();
        var yMax = yValues.Max();

        // Transform to screen coordinates
        for (int i = 0; i < xValues.Count; i++)
        {
            var screenX = TransformX(xValues[i], xMin, xMax);
            var screenY = TransformY(yValues[i], yMin, yMax);
            points.Add(new SKPoint(screenX, screenY));
        }

        // Draw parametric curve
        if (points.Count > 1)
        {
            using var paint = CreatePaint(style.LineColor, style.LineWidth);
            DrawSmoothCurve(points, paint);
        }

        DrawAxes(xMin, xMax, yMin, yMax);
        DrawLabels($"x = {xFunction}, y = {yFunction}", xMin, xMax, yMin, yMax);

        return new PlotResult
        {
            PointCount = points.Count,
            XRange = (xMin, xMax),
            YRange = (yMin, yMax),
            FunctionExpression = $"Parametric: x={xFunction}, y={yFunction}"
        };
    }

    /// <summary>
    /// Create a contour plot for functions of two variables z = f(x, y).
    /// </summary>
    public PlotResult PlotContour(Expression function, VariableExpression xVar, VariableExpression yVar,
        double xMin, double xMax, double yMin, double yMax,
        int xResolution = 100, int yResolution = 100, int numContours = 10, EvaluationContext? context = null)
    {
        var f = function.Compile(context ?? EvaluationContext.Empty, xVar.Name, yVar.Name);
        var dx = (xMax - xMin) / (xResolution - 1);
        var dy = (yMax - yMin) / (yResolution - 1);
        var values = new double[xResolution, yResolution];
        var minZ = double.MaxValue;
        var maxZ = double.MinValue;

        // Calculate function values on grid
        for (int i = 0; i < xResolution; i++)
        {
            for (int j = 0; j < yResolution; j++)
            {
                var x = xMin + i * dx;
                var y = yMin + j * dy;

                try
                {
                    var z = f.Invoke(Rational.FromDouble(x), Rational.FromDouble(y)).ToDouble();
                    values[i, j] = z;
                    minZ = Math.Min(minZ, z);
                    maxZ = Math.Max(maxZ, z);
                }
                catch
                {
                    values[i, j] = double.NaN;
                }
            }
        }

        // Draw contour lines
        var contourLevels = GenerateContourLevels(minZ, maxZ, numContours);
        var colors = GenerateContourColors(numContours);

        for (int level = 0; level < contourLevels.Count; level++)
        {
            var contourValue = contourLevels[level];
            var contourPaint = CreatePaint(colors[level], 1.5f);
            DrawContourLevel(values, contourValue, xMin, xMax, yMin, yMax, xResolution, yResolution, contourPaint);
            contourPaint.Dispose();
        }

        // Draw color scale/legend
        DrawColorScale(minZ, maxZ, colors);
        DrawAxes(xMin, xMax, yMin, yMax);
        DrawLabels($"z = {function}", xMin, xMax, yMin, yMax);

        return new PlotResult
        {
            PointCount = xResolution * yResolution,
            XRange = (xMin, xMax),
            YRange = (yMin, yMax),
            ZRange = (minZ, maxZ),
            FunctionExpression = function.ToString()
        };
    }

    /// <summary>
    /// Plot vector field for 2D differential equations.
    /// </summary>
    public PlotResult PlotVectorField(Expression dxdt, Expression dydt,
        VariableExpression xVar, VariableExpression yVar,
        double xMin, double xMax, double yMin, double yMax,
        int xGrid = 20, int yGrid = 20, PlotStyle? style = null, EvaluationContext? context = null)
    {
        style ??= PlotStyle.Default;
        var fdx = dxdt.Compile(context ?? EvaluationContext.Empty, xVar.Name, yVar.Name);
        var fdy = dydt.Compile(context ?? EvaluationContext.Empty, xVar.Name, yVar.Name);

        var dx = (xMax - xMin) / (xGrid - 1);
        var dy = (yMax - yMin) / (yGrid - 1);
        var vectorCount = 0;

        using var vectorPaint = CreatePaint(style.LineColor, 1.0f);
        using var arrowPaint = CreatePaint(style.LineColor, 1.5f);

        for (int i = 0; i < xGrid; i++)
        {
            for (int j = 0; j < yGrid; j++)
            {
                var x = xMin + i * dx;
                var y = yMin + j * dy;

                try
                {
                    var xr = Rational.FromDouble(x);
                    var yr = Rational.FromDouble(y);
                    var vx = fdx.Invoke(xr, yr).ToDouble();
                    var vy = fdy.Invoke(xr, yr).ToDouble();

                    // Normalize vector for display
                    var magnitude = Math.Sqrt(vx * vx + vy * vy);
                    if (magnitude > 0)
                    {
                        var scale = Math.Min(dx, dy) * 0.4; // Scale factor for arrow length
                        vx = vx / magnitude * scale;
                        vy = vy / magnitude * scale;

                        var startX = TransformX(x, xMin, xMax);
                        var startY = TransformY(y, yMin, yMax);
                        var endX = TransformX(x + vx, xMin, xMax);
                        var endY = TransformY(y + vy, yMin, yMax);

                        // Draw vector arrow
                        Line(startX, startY, endX, endY, vectorPaint);
                        DrawArrowHead(startX, startY, endX, endY, arrowPaint);
                        vectorCount++;
                    }
                }
                catch
                {
                    continue;
                }
            }
        }

        DrawAxes(xMin, xMax, yMin, yMax);
        DrawLabels($"Vector Field: dx/dt = {dxdt}, dy/dt = {dydt}", xMin, xMax, yMin, yMax);

        return new PlotResult
        {
            PointCount = vectorCount,
            XRange = (xMin, xMax),
            YRange = (yMin, yMax),
            FunctionExpression = $"Vector field: ({dxdt}, {dydt})"
        };
    }

    /// <summary>
    /// Create a histogram for statistical data.
    /// </summary>
    public PlotResult PlotHistogram(IEnumerable<double> data, int bins = 20, PlotStyle? style = null)
    {
        style ??= PlotStyle.Default;
        var dataArray = data.ToArray();

        if (dataArray.Length == 0)
        {
            return new PlotResult();
        }

        var min = dataArray.Min();
        var max = dataArray.Max();
        if (max == min) { min -= 0.5; max += 0.5; }   // all values equal: one visible bin of width 1/bins around the value
        var binWidth = (max - min) / bins;
        var histogram = new int[bins];

        // Calculate histogram
        foreach (var value in dataArray)
        {
            var binIndex = (int)Math.Floor((value - min) / binWidth);
            if (binIndex >= bins)
            {
                binIndex = bins - 1;
            }

            if (binIndex >= 0)
            {
                histogram[binIndex]++;
            }
        }

        var maxCount = histogram.Max();

        // Draw histogram bars
        using var fillPaint = new SKPaint
        {
            Color = style.FillColor,
            Style = SKPaintStyle.Fill,
            IsAntialias = true
        };

        using var strokePaint = new SKPaint
        {
            Color = style.LineColor,
            Style = SKPaintStyle.Stroke,
            StrokeWidth = 1.0f,
            IsAntialias = true
        };

        var barWidth = Width * 0.8f / bins;
        var startX = Width * 0.1f;

        for (int i = 0; i < bins; i++)
        {
            var x = startX + i * barWidth;
            var height = (float)histogram[i] / maxCount * Height * 0.7f;
            var y = Height * 0.8f - height;

            var rect = new SKRect(x, y, x + barWidth - 2, Height * 0.8f);
            Rect(rect, fillPaint);
            Rect(rect, strokePaint);
        }

        // Draw labels and axes
        DrawHistogramAxes(min, max, maxCount);
        DrawLabels("Histogram", min, max, 0, maxCount);

        return new PlotResult
        {
            PointCount = dataArray.Length,
            XRange = (min, max),
            YRange = (0, maxCount),
            FunctionExpression = $"Histogram of {dataArray.Length} data points"
        };
    }

    /// <summary>
    /// Save the current plot to a file.
    /// </summary>
    public void SaveToFile(string filename, SKEncodedImageFormat format = SKEncodedImageFormat.Png, int quality = 90)
    {
        if (_surface == null)
        {
            throw new InvalidOperationException("Surface not initialized");
        }

        using var image = _surface.Snapshot();
        using var data = image.Encode(format, quality);
        using var stream = File.OpenWrite(filename);
        data.SaveTo(stream);
    }

    /// <summary>
    /// Exports everything drawn so far as a self-contained SVG document (vector graphics). Every primitive
    /// the engine draws on the raster surface (curves, axes, tick marks, text, bars, markers, arrows) is
    /// recorded as the matching SVG element with the same pixel coordinates, so the SVG and the PNG show the same plot.
    /// </summary>
    public string ExportToSVG()
    {
        var svg = new StringBuilder();
        svg.AppendLine($"<svg width=\"{Width}\" height=\"{Height}\" viewBox=\"0 0 {Width} {Height}\" xmlns=\"http://www.w3.org/2000/svg\">");
        svg.AppendLine("<!-- AxiomSharp Mathematical Plot -->");
        svg.AppendLine($"<rect width=\"{Width}\" height=\"{Height}\" fill=\"{Hex(SKColors.White)}\"/>");
        svg.Append(_svg);
        svg.AppendLine("</svg>");
        return svg.ToString();
    }

    /// <summary>Saves <see cref="ExportToSVG"/> to a file (UTF-8).</summary>
    public void SaveSvg(string filename) => File.WriteAllText(filename, ExportToSVG(), new UTF8Encoding(false));

    private readonly StringBuilder _svg = new();

    private static string Hex(SKColor c) => $"#{c.Red:x2}{c.Green:x2}{c.Blue:x2}";

    private static string F(float v) => v.ToString("0.##", CultureInfo.InvariantCulture);

    private void Line(float x1, float y1, float x2, float y2, SKPaint paint)
    {
        _canvas!.DrawLine(x1, y1, x2, y2, paint);
        _svg.AppendLine($"<line x1=\"{F(x1)}\" y1=\"{F(y1)}\" x2=\"{F(x2)}\" y2=\"{F(y2)}\" stroke=\"{Hex(paint.Color)}\" stroke-width=\"{F(paint.StrokeWidth)}\"/>");
    }

    private void Text(string text, float x, float y, SKPaint paint)
    {
        _canvas!.DrawText(text, x, y, paint);
        var weight = paint.Typeface?.IsBold == true ? " font-weight=\"bold\"" : "";
        _svg.AppendLine($"<text x=\"{F(x)}\" y=\"{F(y)}\" font-family=\"{System.Security.SecurityElement.Escape(_options.FontFamily)}, sans-serif\" font-size=\"{F(paint.TextSize)}\"{weight} fill=\"{Hex(paint.Color)}\">{System.Security.SecurityElement.Escape(text)}</text>");
    }

    private void Rect(SKRect rect, SKPaint paint)
    {
        _canvas!.DrawRect(rect, paint);
        var style = paint.Style == SKPaintStyle.Stroke
            ? $"fill=\"none\" stroke=\"{Hex(paint.Color)}\" stroke-width=\"{F(paint.StrokeWidth)}\""
            : $"fill=\"{Hex(paint.Color)}\"";
        _svg.AppendLine($"<rect x=\"{F(rect.Left)}\" y=\"{F(rect.Top)}\" width=\"{F(rect.Width)}\" height=\"{F(rect.Height)}\" {style}/>");
    }

    private void Circle(float x, float y, float radius, SKPaint paint)
    {
        _canvas!.DrawCircle(x, y, radius, paint);
        _svg.AppendLine($"<circle cx=\"{F(x)}\" cy=\"{F(y)}\" r=\"{F(radius)}\" fill=\"{Hex(paint.Color)}\"/>");
    }

    private void InitializeCanvas()
    {
        _canvas!.Clear(SKColors.White);
    }

    private float TransformX(double x, double xMin, double xMax)
    {
        var margin = Width * 0.1f;
        return margin + (float)((x - xMin) / (xMax - xMin) * (Width - 2 * margin));
    }

    private float TransformY(double y, double yMin, double yMax)
    {
        var margin = Height * 0.1f;
        return Height - margin - (float)((y - yMin) / (yMax - yMin) * (Height - 2 * margin));
    }

    private bool IsValidPoint(float x, float y)
    {
        return !float.IsNaN(x) && !float.IsNaN(y) && !float.IsInfinity(x) && !float.IsInfinity(y);
    }

    private SKPaint CreatePaint(SKColor color, float width)
    {
        return new SKPaint
        {
            Color = color,
            Style = SKPaintStyle.Stroke,
            StrokeWidth = width,
            IsAntialias = true,
            StrokeCap = SKStrokeCap.Round,
            StrokeJoin = SKStrokeJoin.Round
        };
    }

    private void DrawSmoothCurve(List<SKPoint> points, SKPaint paint)
    {
        if (points.Count < 2)
        {
            return;
        }

        using var path = new SKPath();
        path.MoveTo(points[0]);

        // Use quadratic Bézier curves for smooth interpolation
        for (int i = 1; i < points.Count - 1; i++)
        {
            var midPoint = new SKPoint(
                (points[i].X + points[i + 1].X) / 2,
                (points[i].Y + points[i + 1].Y) / 2
            );
            path.QuadTo(points[i], midPoint);
        }

        if (points.Count > 1)
        {
            path.LineTo(points[points.Count - 1]);
        }

        _canvas!.DrawPath(path, paint);

        var d = new StringBuilder();
        d.Append(CultureInfo.InvariantCulture, $"M{F(points[0].X)} {F(points[0].Y)}");
        for (int i = 1; i < points.Count - 1; i++)
        {
            var mx = (points[i].X + points[i + 1].X) / 2;
            var my = (points[i].Y + points[i + 1].Y) / 2;
            d.Append(CultureInfo.InvariantCulture, $" Q{F(points[i].X)} {F(points[i].Y)} {F(mx)} {F(my)}");
        }
        d.Append(CultureInfo.InvariantCulture, $" L{F(points[^1].X)} {F(points[^1].Y)}");
        _svg.AppendLine($"<path d=\"{d}\" fill=\"none\" stroke=\"{Hex(paint.Color)}\" stroke-width=\"{F(paint.StrokeWidth)}\" stroke-linecap=\"round\" stroke-linejoin=\"round\"/>");
    }

    private void DrawAxes(double xMin, double xMax, double yMin, double yMax)
    {
        using var axisPaint = new SKPaint
        {
            Color = SKColors.Black,
            Style = SKPaintStyle.Stroke,
            StrokeWidth = 2.0f,
            IsAntialias = true
        };

        var margin = Width * 0.1f;

        // X-axis
        if (yMin <= 0 && yMax >= 0)
        {
            var y = TransformY(0, yMin, yMax);
            Line(margin, y, Width - margin, y, axisPaint);
        }

        // Y-axis
        if (xMin <= 0 && xMax >= 0)
        {
            var x = TransformX(0, xMin, xMax);
            Line(x, margin, x, Height - margin, axisPaint);
        }

        // Draw tick marks and grid
        DrawTickMarks(xMin, xMax, yMin, yMax);
    }

    private void DrawTickMarks(double xMin, double xMax, double yMin, double yMax)
    {
        using var tickPaint = new SKPaint
        {
            Color = SKColors.Gray,
            Style = SKPaintStyle.Stroke,
            StrokeWidth = 1.0f,
            IsAntialias = true
        };

        using var textPaint = new SKPaint
        {
            Color = SKColors.Black,
            TextSize = 12,
            IsAntialias = true,
            Typeface = SKTypeface.Default
        };

        // X-axis ticks
        var numXTicks = 10;
        var xStep = (xMax - xMin) / numXTicks;
        for (int i = 0; i <= numXTicks; i++)
        {
            var xValue = xMin + i * xStep;
            var x = TransformX(xValue, xMin, xMax);
            Line(x, Height * 0.9f - 5, x, Height * 0.9f + 5, tickPaint);
            Text($"{xValue:F1}", x - 10, Height * 0.9f + 20, textPaint);
        }

        // Y-axis ticks
        var numYTicks = 8;
        var yStep = (yMax - yMin) / numYTicks;
        for (int i = 0; i <= numYTicks; i++)
        {
            var yValue = yMin + i * yStep;
            var y = TransformY(yValue, yMin, yMax);
            Line(Width * 0.1f - 5, y, Width * 0.1f + 5, y, tickPaint);
            Text($"{yValue:F1}", 5, y + 4, textPaint);
        }
    }

    private void DrawLabels(string title, double xMin, double xMax, double yMin, double yMax)
    {
        using var titlePaint = new SKPaint
        {
            Color = SKColors.Black,
            TextSize = 16,
            IsAntialias = true,
            Typeface = SKTypeface.FromFamilyName("Arial", SKFontStyle.Bold)
        };

        using var labelPaint = new SKPaint
        {
            Color = SKColors.Black,
            TextSize = 14,
            IsAntialias = true,
            Typeface = SKTypeface.Default
        };

        // Title
        var titleWidth = titlePaint.MeasureText(title);
        Text(title, (Width - titleWidth) / 2, 30, titlePaint);

        // Axis labels
        Text("x", Width - 20, Height * 0.9f + 20, labelPaint);
        Text("y", Width * 0.1f - 20, 20, labelPaint);
    }

    private List<SKColor> GetDistinctColors(int count)
    {
        var colors = new List<SKColor>
        {
            SKColors.Blue, SKColors.Red, SKColors.Green, SKColors.Orange,
            SKColors.Purple, SKColors.Brown, SKColors.Pink, SKColors.Gray,
            SKColors.Olive, SKColors.Cyan, SKColors.Magenta, SKColors.Yellow
        };

        return colors.Take(Math.Max(count, colors.Count)).ToList();
    }

    private void DrawLegend(List<(string Label, SKColor Color)> items)
    {
        var legendX = Width * 0.75f;
        var legendY = Height * 0.15f;
        var lineHeight = 20;

        using var legendPaint = new SKPaint
        {
            Color = SKColors.Black,
            TextSize = 12,
            IsAntialias = true,
            Typeface = SKTypeface.Default
        };

        for (int i = 0; i < items.Count; i++)
        {
            var y = legendY + i * lineHeight;

            // Draw color indicator
            using var colorPaint = CreatePaint(items[i].Color, 3.0f);
            Line(legendX, y, legendX + 20, y, colorPaint);

            // Draw label
            Text(items[i].Label, legendX + 25, y + 4, legendPaint);
        }
    }

    private List<double> GenerateContourLevels(double minZ, double maxZ, int numContours)
    {
        var levels = new List<double>();
        // strictly between the extreme values: the levels z_min and z_max themselves touch the grid only in single points
        var step = (maxZ - minZ) / (numContours + 1);

        for (int i = 1; i <= numContours; i++)
        {
            levels.Add(minZ + i * step);
        }

        return levels;
    }

    private List<SKColor> GenerateContourColors(int numColors)
    {
        var colors = new List<SKColor>();

        for (int i = 0; i < numColors; i++)
        {
            var hue = (float)(i * 360.0 / numColors);
            colors.Add(SKColor.FromHsv(hue, 80, 80));
        }

        return colors;
    }

    private void DrawContourLevel(double[,] values, double level, double xMin, double xMax,
        double yMin, double yMax, int xRes, int yRes, SKPaint paint)
    {
        // marching squares: real level lines with linearly interpolated edge crossings
        var xs = Enumerable.Range(0, xRes).Select(i => xMin + i * (xMax - xMin) / (xRes - 1)).ToArray();
        var ys = Enumerable.Range(0, yRes).Select(j => yMin + j * (yMax - yMin) / (yRes - 1)).ToArray();
        foreach (var line in MarchingSquares.Lines(values, xs, ys, level))
        {
            for (int k = 1; k < line.Count; k++)
            {
                Line(TransformX(line.Points[k - 1].X, xMin, xMax), TransformY(line.Points[k - 1].Y, yMin, yMax),
                     TransformX(line.Points[k].X, xMin, xMax), TransformY(line.Points[k].Y, yMin, yMax), paint);
            }
        }
    }

    private void DrawColorScale(double minZ, double maxZ, List<SKColor> colors)
    {
        var scaleX = Width * 0.9f;
        var scaleY = Height * 0.15f;
        var scaleHeight = Height * 0.4f;
        var scaleWidth = 20;

        var stepHeight = scaleHeight / colors.Count;

        for (int i = 0; i < colors.Count; i++)
        {
            var rect = new SKRect(scaleX, scaleY + i * stepHeight,
                                scaleX + scaleWidth, scaleY + (i + 1) * stepHeight);

            using var colorPaint = new SKPaint
            {
                Color = colors[i],
                Style = SKPaintStyle.Fill
            };

            Rect(rect, colorPaint);
        }

        // Add scale labels
        using var textPaint = new SKPaint
        {
            Color = SKColors.Black,
            TextSize = 10,
            IsAntialias = true
        };

        Text($"{maxZ:F2}", scaleX + scaleWidth + 5, scaleY + 5, textPaint);
        Text($"{minZ:F2}", scaleX + scaleWidth + 5, scaleY + scaleHeight, textPaint);
    }

    private void DrawArrowHead(float startX, float startY, float endX, float endY, SKPaint paint)
    {
        var dx = endX - startX;
        var dy = endY - startY;
        var length = Math.Sqrt(dx * dx + dy * dy);

        if (length < 0.1)
        {
            return;
        }

        var arrowLength = 8;
        var arrowAngle = Math.PI / 6; // 30 degrees

        var ux = dx / length;
        var uy = dy / length;

        var arrowX1 = endX - arrowLength * (ux * Math.Cos(arrowAngle) + uy * Math.Sin(arrowAngle));
        var arrowY1 = endY - arrowLength * (uy * Math.Cos(arrowAngle) - ux * Math.Sin(arrowAngle));

        var arrowX2 = endX - arrowLength * (ux * Math.Cos(arrowAngle) - uy * Math.Sin(arrowAngle));
        var arrowY2 = endY - arrowLength * (uy * Math.Cos(arrowAngle) + ux * Math.Sin(arrowAngle));

        Line(endX, endY, (float)arrowX1, (float)arrowY1, paint);
        Line(endX, endY, (float)arrowX2, (float)arrowY2, paint);
    }

    private void DrawHistogramAxes(double xMin, double xMax, int maxCount)
    {
        using var axisPaint = new SKPaint
        {
            Color = SKColors.Black,
            Style = SKPaintStyle.Stroke,
            StrokeWidth = 2.0f
        };

        // Draw axes
        Line(Width * 0.1f, Height * 0.8f, Width * 0.9f, Height * 0.8f, axisPaint);
        Line(Width * 0.1f, Height * 0.1f, Width * 0.1f, Height * 0.8f, axisPaint);
    }

    /// <summary>Releases the Skia surface.</summary>
    public void Dispose()
    {
        _canvas?.Dispose();
        _surface?.Dispose();
    }
}

/// <summary>
/// Configuration options for plotting appearance and behavior.
/// </summary>
public record PlottingOptions
{
    /// <summary>Shared default options.</summary>
    public static readonly PlottingOptions Default = new();

    /// <summary>Background colour.</summary>
    public SKColor BackgroundColor { get; init; } = SKColors.White;
    /// <summary>Grid line colour.</summary>
    public SKColor GridColor { get; init; } = SKColors.LightGray;
    /// <summary>Draws the grid.</summary>
    public bool ShowGrid { get; init; } = true;
    /// <summary>Draws the axes.</summary>
    public bool ShowAxes { get; init; } = true;
    /// <summary>Enables anti-aliasing.</summary>
    public bool AntiAlias { get; init; } = true;
    /// <summary>Font family for labels.</summary>
    public string FontFamily { get; init; } = "Arial";
    /// <summary>Default line width in pixels.</summary>
    public float DefaultLineWidth { get; init; } = 2.0f;
}

/// <summary>
/// Styling options for plot elements.
/// </summary>
public record PlotStyle
{
    /// <summary>Shared default style.</summary>
    public static readonly PlotStyle Default = new();

    /// <summary>Line colour.</summary>
    public SKColor LineColor { get; init; } = SKColors.Blue;
    /// <summary>Fill colour for filled plots such as histograms.</summary>
    public SKColor FillColor { get; init; } = SKColors.LightBlue;
    /// <summary>Line width in pixels.</summary>
    public float LineWidth { get; init; } = 2.0f;
    /// <summary>Lower bound of the visible $y$ range (default $-10$).</summary>
    public double YMin { get; init; } = -10;
    /// <summary>Upper bound of the visible $y$ range (default $10$).</summary>
    public double YMax { get; init; } = 10;
    /// <summary>Ignore <see cref="YMin"/>/<see cref="YMax"/> and choose the $y$ range from the samples (outliers next to poles are cut off).</summary>
    public bool AutoScaleY { get; init; }
    /// <summary>Draws a marker at each sample point.</summary>
    public bool ShowPoints { get; init; } = false;
    /// <summary>Marker size in pixels.</summary>
    public float PointSize { get; init; } = 3.0f;
}

/// <summary>
/// Result of a plotting operation containing metadata and statistics.
/// </summary>
public partial record PlotResult
{
    /// <summary>Number of points actually drawn (for histograms the number of data values).</summary>
    public int PointCount { get; init; }
    /// <summary>Plotted $x$ range.</summary>
    public (double Min, double Max) XRange { get; init; }
    /// <summary>Plotted $y$ range.</summary>
    public (double Min, double Max) YRange { get; init; }
    /// <summary>Plotted $z$ range (contour plots), if any.</summary>
    public (double Min, double Max)? ZRange { get; init; }
    /// <summary>Text form of the plotted expression(s).</summary>
    public string FunctionExpression { get; init; } = string.Empty;
    /// <summary>Time spent rendering.</summary>
    public TimeSpan RenderTime { get; init; }
    /// <summary>Additional result data.</summary>
    public Dictionary<string, object> Metadata { get; init; } = new();
}
