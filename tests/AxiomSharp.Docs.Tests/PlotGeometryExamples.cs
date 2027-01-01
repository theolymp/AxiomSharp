using AxiomSharp.Visualization;

namespace AxiomSharp.Docs.Tests;

/// <summary>Samples for the managed plotting section of docs/modules/visualization.md (no native library needed).</summary>
public class PlotGeometryExamples
{
    private static readonly VariableExpression X = new("x");
    private static readonly VariableExpression Y = new("y");

    [Fact]
    public void NiceTicks()
    {
        #region NiceTicks
        // range [-1.3, 7.8], at most 6 ticks: raw step 9.1 / 5 = 1.82 -> 2 * 10^0
        TickSet ticks = Ticks.Nice(-1.3, 7.8, maxTicks: 6);
        // ticks.Values = 0, 2, 4, 6 (multiples k*2 with ceil(-0.65) = 0 <= k <= floor(3.9) = 3)

        // [0, 0.7] with 8 ticks: raw step 0.1 -> exact step 1/10, labels with one decimal
        TickSet fine = Ticks.Nice(0, 0.7, maxTicks: 8);
        // fine.Labels = "0.0", "0.1", ..., "0.7"
        #endregion

        Assert.Equal(new Rational(2), ticks.Step);
        Assert.Equal([new Rational(0), new Rational(2), new Rational(4), new Rational(6)], ticks.Values.ToArray());
        Assert.Equal(new Rational(1, 10), fine.Step);
        Assert.Equal(new Rational(7, 10), fine.Values[^1]);   // exact, not 0.7000000000000001
        Assert.Equal(["0.0", "0.1", "0.2", "0.3", "0.4", "0.5", "0.6", "0.7"], fine.Labels.ToArray());
    }

    [Fact]
    public void ContourCircle()
    {
        #region ContourCircle
        // level line x^2 + y^2 = 1 on [-2, 2]^2 with grid spacing h = 0.1 (41 x 41 points)
        Expression f = X * X + Y * Y;
        ContourSet set = MarchingSquares.Contours(f, X, Y, -2, 2, -2, 2, nx: 41, ny: 41, levels: [1.0]);
        Polyline circle = set.Levels[0].Lines.Single();   // one closed polygon
        #endregion

        Assert.True(circle.IsClosed);
        // At a crossing P the interpolant L of g = x^2 + y^2 - 1 along the edge vanishes, and the interpolation error of a
        // quadratic with g'' = 2 on an edge of length h is at most h^2/8 * 2 = h^2/4. So |r^2 - 1| = |g(P)| <= h^2/4 and
        // |r - 1| = |g(P)| / (r + 1) < h^2/4 = 0.0025.
        foreach (var p in circle.Points)
        {
            Assert.True(Math.Abs(Math.Sqrt(p.X * p.X + p.Y * p.Y) - 1) < 0.0025, $"{p}");
        }
        // the polygon goes once around: the shoelace area is close to pi (inscribed polygon, slightly less)
        double area = 0;
        for (int i = 1; i < circle.Count; i++)
        {
            area += circle.Points[i - 1].X * circle.Points[i].Y - circle.Points[i].X * circle.Points[i - 1].Y;
        }

        Assert.InRange(Math.Abs(area) / 2, Math.PI - 0.02, Math.PI + 0.02);
    }

    [Fact]
    public void CompiledAndExactCurves()
    {
        #region CurveEvaluation
        var function = Fn.Sin(X) / X;

        // compiled double arithmetic, exact only where rounding would show
        SampledCurve fast = CurveSampler.SampleFunction(function, X, -10, 10);

        // every sample with the exact evaluator
        SampledCurve reference = CurveSampler.SampleFunction(function, X, -10, 10,
            new SamplingOptions { Evaluation = CurveEvaluation.Exact });
        #endregion

        Assert.Equal(reference.DefinedCount, fast.DefinedCount);
        var expected = reference.Unclipped.SelectMany(b => b.Points).ToArray();
        var actual = fast.Unclipped.SelectMany(b => b.Points).ToArray();
        Assert.Equal(expected.Length, actual.Length);
        for (int i = 0; i < expected.Length; i++)
        {
            Assert.Equal(expected[i].Y, actual[i].Y, 1e-12);
        }
    }

    [Fact]
    public void PoleAndJumpDetection()
    {
        #region PoleAndJumpDetection
        // tan x on [-2, 2]: poles at -pi/2 and pi/2 split the graph into three branches
        SampledCurve tan = CurveSampler.SampleFunction(Expression.Tan(X), X, -2, 2);
        // tan.Poles ~ [-1.5707963267948966, 1.5707963267948966], tan.Branches.Length == 3

        // floor(x) on [0.25, 3.25]: jumps at 1, 2, 3 (one-sided limits k - 1 and k)
        SampledCurve floor = CurveSampler.SampleFunction(Fn.Floor(X), X, 0.25, 3.25);
        #endregion

        Assert.Equal(2, tan.Poles.Length);
        Assert.True(Math.Abs(tan.Poles[0] + Math.PI / 2) < 1e-9);
        Assert.True(Math.Abs(tan.Poles[1] - Math.PI / 2) < 1e-9);
        Assert.Equal(3, tan.Branches.Length);
        Assert.All(tan.Branches.SelectMany(b => b.Points), p => Assert.True(tan.View.Contains(p)));

        Assert.Equal(3, floor.Discontinuities.Length);
        for (int k = 1; k <= 3; k++)
        {
            var d = floor.Discontinuities[k - 1];
            Assert.Equal(DiscontinuityKind.Jump, d.Kind);
            Assert.True(Math.Abs(d.Position - k) < 1e-9);
            Assert.Equal(k - 1, d.Left.Y);
            Assert.Equal(k, d.Right.Y);
        }
        Assert.Equal(4, floor.Branches.Length);
    }

    [Fact]
    public void SvgFunctionPlot()
    {
        #region SvgFunctionPlot
        var plot = new SvgPlot(640, 480) { Title = "y = 1/x" };
        SampledCurve hyperbola = plot.AddFunction(Expression.Constant(1) / X, X, -5, 5);
        string svg = plot.ToSvg();       // frame, axes, grid, ticks with labels, two branches, dashed asymptote x = 0
        #endregion

        Assert.Single(hyperbola.Poles);
        Assert.True(Math.Abs(hyperbola.Poles[0]) < 1e-9);
        Assert.StartsWith("<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"640\" height=\"480\"", svg);
        Assert.Equal(2, CountOf(svg, "<polyline"));
        Assert.Equal(1, CountOf(svg, "class=\"asymptote\""));
        Assert.Contains(">y = 1/x</text>", svg);
        // the view's x range is the sampled interval; nice ticks for [-5, 5] with at most 8 ticks have step 2 (10/7 -> 2)
        var layout = plot.Layout();
        Assert.Equal(new Rational(2), layout.XTicks.Step);
        Assert.Contains(">-4</text>", svg);
        Assert.Contains(">4</text>", svg);
    }

    [Fact]
    public void PolarAndParametric()
    {
        #region PolarAndParametric
        var phi = Expression.Variable("phi");
        var t = Expression.Variable("t");

        var plot = new SvgPlot(500, 500) { XLabel = null, YLabel = null };
        // cardioid r = 1 + cos(phi) (sets EqualAspect: one unit has the same length on both axes)
        SampledCurve cardioid = plot.AddPolar(1 + Expression.Cos(phi), phi, 0, 2 * Math.PI);
        // unit circle as parametric curve (cos t, sin t)
        SampledCurve circle = plot.AddParametric(Expression.Cos(t), Expression.Sin(t), t, 0, 2 * Math.PI,
            new SeriesStyle { Dash = 4 });
        string svg = plot.ToSvg();
        #endregion

        // cardioid: r = 1 + cos(phi) with cos(phi) = x/r gives r^2 = r + x, i.e. x^2 + y^2 = sqrt(x^2 + y^2) + x
        foreach (var p in cardioid.Unclipped.SelectMany(b => b.Points))
        {
            var r2 = p.X * p.X + p.Y * p.Y;
            Assert.True(Math.Abs(r2 - Math.Sqrt(r2) - p.X) < 1e-9, $"{p}");
        }
        foreach (var p in circle.Unclipped.SelectMany(b => b.Points))
        {
            Assert.True(Math.Abs(p.X * p.X + p.Y * p.Y - 1) < 1e-12);
        }

        Assert.Single(circle.Branches);
        // equal aspect: data units per pixel agree on both axes
        var L = plot.Layout();
        Assert.True(Math.Abs((L.View.XMax - L.View.XMin) / L.Width - (L.View.YMax - L.View.YMin) / L.Height) < 1e-12);
        Assert.Contains("stroke-dasharray=\"4\"", svg);
    }

    [Fact]
    public void ManagedPng()
    {
        #region ManagedPng
        var plot = new SvgPlot(320, 240);
        plot.AddFunction(X, X, 0, 10, new SeriesStyle { Color = "#ff0000" });
        RasterImage image = plot.ToRaster();          // pure managed: no Skia, works on any OS
        byte[] png = image.ToPng();                   // PNG with an RGBA zlib stream
        #endregion

        Assert.Equal(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }, png[..8]);
        // the IEND chunk always ends with the CRC-32 of the four bytes "IEND", AE 42 60 82
        Assert.Equal(new byte[] { 0, 0, 0, 0, (byte)'I', (byte)'E', (byte)'N', (byte)'D', 0xAE, 0x42, 0x60, 0x82 }, png[^12..]);
        Assert.Equal(new Rgba(255, 255, 255), image[0, 0]);      // background
        // the curve y = x through the middle of the plot area: layout centre maps to the data point (5, 5)
        var L = plot.Layout();
        var (cx, cy) = L.ToPixel(new PlotPoint(5, 5));
        var red = new Rgba(255, 0, 0);
        Assert.Contains(Enumerable.Range(-1, 3), d => image[(int)Math.Round(cx), (int)Math.Round(cy) + d] == red);
    }

    [Fact]
    public void RasterTextAndAntiAliasing()
    {
        #region RasterTextAndAntiAliasing
        var plot = new SvgPlot(320, 240) { Title = "y = x^2", AntiAlias = true, RasterText = true };   // both default
        plot.AddFunction(X * X, X, -2, 2);
        RasterImage image = plot.ToRaster();          // tick labels, title, axis labels and legend in a 5 x 7 font

        // the primitives can be used directly
        var canvas = new RasterImage(80, 20);
        canvas.DrawText("f(x)=1", 2, 2, new Rgba(0, 0, 0));
        canvas.DrawLineSmooth(2, 15.5, 70, 15.5, new Rgba(0, 0, 255));   // between two rows: both at 50 %
        #endregion

        Assert.Equal(320, image.Width);
        Assert.Equal(new Rgba(0, 0, 0), canvas[2 + 1, 2 + 1]);         // 'f' = 0x08, 0x7E, ...: column 1, row 1 is set
        Assert.InRange(canvas[30, 15].R, (byte)127, (byte)128);          // white blended halfway to blue
        Assert.Equal((byte)255, canvas[30, 15].B);
    }

    private static int CountOf(string s, string part)
    {
        int count = 0;
        for (int i = s.IndexOf(part, StringComparison.Ordinal); i >= 0; i = s.IndexOf(part, i + 1, StringComparison.Ordinal))
        {
            count++;
        }

        return count;
    }
}
