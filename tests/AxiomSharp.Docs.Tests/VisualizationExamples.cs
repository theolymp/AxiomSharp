using AxiomSharp.Visualization;

namespace AxiomSharp.Docs.Tests;

/// <summary>Samples for docs/modules/visualization.md (headless rendering only).</summary>
public class VisualizationExamples
{
    private static Expression Parabola()
    {
        var x = Expression.Variable("x");
        return Expression.Pow(x, Expression.Constant(new Rational(2))) / Expression.Constant(new Rational(3));
    }

    [Fact]
    public void LatexAndMathML()
    {
        #region LatexAndMathML
        using var renderer = new ExpressionRenderer();

        var x = Expression.Variable("x");
        Expression f = Expression.Sin(x) / Expression.Constant(2);

        string latex = renderer.ToLatex(f);     // \frac{\sin\left(x\right)}{2}
        string mathml = renderer.ToMathML(f);   // <math xmlns="http://www.w3.org/1998/Math/MathML">...</math>
        string svg = renderer.ToSVG(f, 300, 80);
        #endregion

        Assert.Contains("\\frac", latex);
        Assert.Contains("\\sin", latex);
        Assert.StartsWith("<math", mathml);
        Assert.StartsWith("<svg width=\"300\" height=\"80\"", svg);
    }

    [Fact]
    public void PlotFunctionToPng()
    {

        #region PlotFunctionToPng
        using var engine = new PlottingEngine(400, 300);

        // Samples y = x^2 / 3 at 200 points on [-5, 5] and draws curve, axes and label:
        PlotResult result = engine.PlotFunction(Parabola(), Expression.Variable("x"),
            xMin: -5, xMax: 5, numPoints: 200,
            style: new PlotStyle { YMin = -2, YMax = 10 });

        // Encode the in-memory surface without touching the file system:
        var path = Path.Combine(Path.GetTempPath(), $"plot-{Guid.NewGuid():N}.png");
        engine.SaveToFile(path);
        #endregion

        try
        {
            Assert.Equal(200, result.PointCount);
            Assert.Equal((-5.0, 5.0), result.XRange);
            Assert.Equal((-2.0, 10.0), result.YRange);
            var bytes = File.ReadAllBytes(path);
            Assert.Equal(0x89, bytes[0]);                       // PNG signature
            Assert.Equal((byte)'P', bytes[1]);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void HistogramAndBitmap()
    {

        #region HistogramAndBitmap
        using var engine = new PlottingEngine(320, 240);
        var data = Enumerable.Range(0, 100).Select(i => Math.Sin(i * 0.37) * 3 + 5);

        PlotResult hist = engine.PlotHistogram(data, bins: 10);   // hist.PointCount == 100

        using var renderer = new ExpressionRenderer(new RenderingOptions { BaseFontSize = 24f });
        using SkiaSharp.SKBitmap bitmap = renderer.RenderToBitmap(Parabola(), width: 200, height: 60);
        #endregion

        Assert.Equal(100, hist.PointCount);
        Assert.Equal(200, bitmap.Width);
        Assert.Equal(60, bitmap.Height);
    }

    [Fact]
    public void InteractiveHtml()
    {

        #region InteractiveHtml
        using var plotter = new InteractivePlotter(new InteractiveOptions { Width = 640, Height = 400 });

        // A self-contained HTML page (canvas + JavaScript) with the function sampled at 500 points:
        string html = plotter.CreateInteractivePlot(Parabola(), Expression.Variable("x"),
            xMin: -4, xMax: 4, title: "A parabola");

        // f(x) = a sin(b x) with one slider per parameter (min, max, initial); the browser re-evaluates
        // the translated function a*sin(b*x) whenever a slider moves or the animation sweeps a parameter.
        var x = Expression.Variable("x");
        var a = Expression.Variable("a");
        var b = Expression.Variable("b");
        string explorer = plotter.CreateParameterExplorer(a * Expression.Sin(b * x), x,
            new() { ["a"] = (0, 2, 1), ["b"] = (0.5, 3, 1) }, xMin: -6, xMax: 6);
        string js = JavaScriptTranslator.Translate(a * Expression.Sin(b * x));   // (v["a"]*Math.sin((v["b"]*v["x"])))
        #endregion

        Assert.StartsWith("<!DOCTYPE html>", html);
        Assert.Contains("A parabola", html);
        Assert.Contains("width=\"640\"", html);
        Assert.Equal("(v[\"a\"]*Math.sin((v[\"b\"]*v[\"x\"])))", js);
        Assert.Contains(js, explorer);
        Assert.Contains("id=\"param-1\"", explorer);
    }

    [Fact]
    public void ExpressionPage()
    {
        #region ExpressionPage
        using var renderer = new ExpressionRenderer();

        // One HTML page: the formula typeset via MathJax plus the list of variables.
        string page = renderer.ToInteractiveHTML(Parabola(), "Parabola");
        #endregion

        Assert.StartsWith("<!DOCTYPE html>", page);
        Assert.Contains("<title>Parabola</title>", page);
        Assert.Contains("\\frac", page);
    }

    [Fact]
    public void LatexParentheses()
    {
        #region LatexParentheses
        using var renderer = new ExpressionRenderer();
        var (a, b, c) = Expression.Variables("a", "b", "c");

        string negated = renderer.ToLatex(-(a + b));          // -\left(a + b\right)
        string difference = renderer.ToLatex(a - (b + c));    // a - \left(b + c\right)
        string product = renderer.ToLatex((a + b) * c);       // \left(a + b\right) \cdot c  (or juxtaposition)
        #endregion

        Assert.Equal("-\\left(a + b\\right)", negated);
        Assert.Equal("a - \\left(b + c\\right)", difference);
        Assert.StartsWith("\\left(a + b\\right)", product);
    }

    [Fact]
    public void SvgExport()
    {
        #region SvgExport
        using var engine = new PlottingEngine(400, 300);
        engine.PlotFunction(Parabola(), Expression.Variable("x"), -5, 5, numPoints: 100,
            style: new PlotStyle { YMin = -2, YMax = 10 });

        // The same plot as vector graphics: curve path, axes, ticks and labels as SVG elements.
        string svg = engine.ExportToSVG();
        #endregion

        Assert.StartsWith("<svg width=\"400\" height=\"300\"", svg);
        Assert.Contains("<path d=\"M", svg);                 // the curve
        Assert.Contains("<line ", svg);                       // axes and ticks
        Assert.Contains("<text ", svg);                       // tick labels and title
        Assert.Contains("y = ", svg);
        Assert.EndsWith("</svg>\n", svg.Replace("\r\n", "\n"));
    }

    [Fact]
    public void SvgExportOfHistogramHasBars()
    {
        using var engine = new PlottingEngine(320, 240);
        engine.PlotHistogram([1.0, 2, 2, 3, 3, 3], bins: 3);
        var svg = engine.ExportToSVG();
        Assert.Equal(6, System.Text.RegularExpressions.Regex.Matches(svg, "<rect x=").Count);   // 3 bars, each filled and outlined
    }

    [Fact]
    public void PlotThroughCompiledExpressionUsesContext()
    {
        // 'a' is not the plotted variable: it is bound by the evaluation context.
        var x = Expression.Variable("x");
        var f = Expression.Variable("a") * x;
        using var engine = new PlottingEngine(200, 200);
        var result = engine.PlotFunction(f, x, -1, 1, numPoints: 50, context: EvaluationContext.Empty.With("a", 2));
        Assert.Equal(50, result.PointCount);

        // an unbound name is reported instead of silently producing an empty plot
        Assert.Throws<ArgumentException>(() => engine.PlotFunction(f, x, -1, 1, numPoints: 5));
    }

    [Fact]
    public void HistogramOfEqualValuesIsDefined()
    {
        using var engine = new PlottingEngine(200, 200);
        var result = engine.PlotHistogram([4.0, 4.0, 4.0], bins: 5);
        Assert.Equal(3, result.PointCount);
        Assert.Equal((3.5, 4.5), result.XRange);
    }

    [Fact]
    public void SvgOfCompoundExpressionTypesetsFractionAndRoot()
    {
        using var renderer = new ExpressionRenderer();
        var x = Expression.Variable("x");
        var svg = renderer.ToSVG(Expression.Sqrt(x * x + 1) / (x + 2));
        Assert.Contains("<line ", svg);          // fraction bar
        Assert.Contains("<path ", svg);          // radical sign
        Assert.Contains("math-var", svg);
    }

    [Fact]
    public void XmlAndHtmlSpecialCharactersAreEscaped()
    {
        using var renderer = new ExpressionRenderer();
        var weird = Expression.Variable("a<b&c");
        Assert.DoesNotContain("<mi>a<b", renderer.ToMathML(weird));
        Assert.Contains("a&lt;b&amp;c", renderer.ToMathML(weird));
        Assert.Contains("&lt;script&gt;", renderer.ToInteractiveHTML(weird, "<script>"));
        Assert.DoesNotContain("polyfill.io", renderer.ToInteractiveHTML(weird));
    }

    [Fact]
    public void InteractivePagesPinTheirScriptsAndNeedNoSkia()
    {
        using var plotter = new InteractivePlotter();
        var x = Expression.Variable("x");
        var html = plotter.CreateInteractivePlot(x, x);
        Assert.DoesNotContain("polyfill.io", html);
        Assert.Matches(@"chart\.js@\d+\.\d+\.\d+", html);
        var html3d = plotter.CreateInteractive3DPlot(x, x, Expression.Variable("y"));
        Assert.DoesNotContain("plotly-latest", html3d);
    }
}
