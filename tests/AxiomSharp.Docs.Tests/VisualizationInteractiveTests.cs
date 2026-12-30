using System.Globalization;
using AxiomSharp.Visualization;
using SkiaSharp;

namespace AxiomSharp.Docs.Tests;

/// <summary>JavaScript translation, the interactive HTML pages and colours of <c>PlotFunctions</c>.</summary>
public class VisualizationInteractiveTests
{
    private static readonly VariableExpression X = new("x");
    private static Expression C(long n, long d = 1) => Expression.Constant(new Rational(n, d));

    [Fact]
    public void Translate_ArithmeticPowersAndFunctions()
    {
        Assert.Equal("((v[\"x\"]*v[\"x\"])+(1))", JavaScriptTranslator.Translate(X * X + C(1)));
        Assert.Equal("AX.pow(v[\"x\"],(3))", JavaScriptTranslator.Translate(Expression.Pow(X, C(3))));
        // a constant rational exponent keeps p and q so that the real odd root is taken for x < 0
        Assert.Equal("AX.rpow(v[\"x\"],2,3)", JavaScriptTranslator.Translate(Expression.Pow(X, C(2, 3))));
        Assert.Equal("Math.sin((-v[\"x\"]))", JavaScriptTranslator.Translate(Expression.Sin(-X)));
        Assert.Equal("(0.5)", JavaScriptTranslator.Translate(C(1, 2)));
        Assert.Equal("(Math.PI)", JavaScriptTranslator.Translate(new FunctionExpression("pi", C(0))));
        Assert.Equal("(1/Math.tan(w[\"t\"]))", JavaScriptTranslator.Translate(new FunctionExpression("cot", Expression.Variable("t")), "w"));
        Assert.False(JavaScriptTranslator.TryTranslate(new FunctionExpression("unknownfn", X), out _));
        Assert.Equal("AX.gamma(v[\"x\"])", JavaScriptTranslator.Translate(new FunctionExpression("gamma", X)));
        Assert.Equal("AX.bj(2,v[\"x\"])", JavaScriptTranslator.Translate(new FunctionExpression("besselj[2]", X)));
        Assert.Equal("AX.bk(20,v[\"x\"])", JavaScriptTranslator.Translate(new FunctionExpression("besselk20", X)));
        Assert.False(JavaScriptTranslator.TryTranslate(new FunctionExpression("besselj21", X), out _));
        Assert.Throws<ArgumentException>(() => JavaScriptTranslator.Translate(X, "a b"));
    }

    [Fact]
    public void Translate_SeveralArguments()
    {
        var y = Expression.Variable("y");
        Assert.Equal("Math.atan2(v[\"y\"],v[\"x\"])",
            JavaScriptTranslator.Translate(new MultiArgFunctionExpression("atan2", [y, X])));
        // the incomplete integral E(x, y) has no counterpart; translating only its first argument would give E(x)
        Assert.False(JavaScriptTranslator.TryTranslate(new MultiArgFunctionExpression("EllipticE", [X, y]), out _));
    }

    [Fact]
    public void Translate_VariableNamesAreStringLiterals()
    {
        // a name that would end the script element or the string is escaped (JSON string literal)
        var evil = Expression.Variable("a\"];</script><script>alert(1)//");
        var code = JavaScriptTranslator.Translate(evil + C(1));
        Assert.DoesNotContain("</script>", code);
        Assert.DoesNotContain("\"];", code);
        Assert.StartsWith("(v[\"a\\u0022];\\u003C/script\\u003E", code);
    }

    [Fact]
    public void Numbers_AreInvariantAndUndefinedValuesAreNull()
    {
        var previous = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("de-DE");
            Assert.Equal("0.25", JavaScriptTranslator.Number(0.25));
            Assert.Equal("null", JavaScriptTranslator.Number(double.NaN));
            Assert.Equal("null", JavaScriptTranslator.Number(double.PositiveInfinity));

            using var plotter = new InteractivePlotter();
            // bounds and values are written with a decimal point whatever the current culture
            var html = plotter.CreateInteractivePlot(C(1) / X, X, -0.5, 0.5);
            Assert.Contains("value=\"-0.5\"", html);            // no "-0,5" in German culture
            Assert.DoesNotContain("NaN", html);
            var gap = plotter.CreateInteractivePlot(Expression.Sqrt(X), X, -1, 1);
            Assert.Contains("\"y\":null", gap);                   // sqrt of a negative number: a gap, not an exception
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }

    [Fact]
    public void InteractivePlot_EscapesUserText()
    {
        using var plotter = new InteractivePlotter();
        var v = Expression.Variable("x<b>");
        var html = plotter.CreateInteractivePlot(v * v, v, title: "<script>alert(1)</script>");
        Assert.DoesNotContain("<script>alert(1)</script>", html);
        Assert.DoesNotContain("x<b>", html);
        Assert.Contains("&lt;script&gt;", html);
        // the function has a translation, so the page re-samples in the browser
        Assert.Contains("const f = (v) => AX.num(", html);
    }

    [Fact]
    public void InteractivePlot_WithoutTranslation_KeepsCSharpSamples()
    {
        using var plotter = new InteractivePlotter(new InteractiveOptions { EnableExport = false, EnableZoom = false, EnablePan = false });
        var html = plotter.CreateInteractivePlot(new FunctionExpression("unknownfn", X), X);
        Assert.Contains("const f = null;", html);
        Assert.DoesNotContain("exportPlot()\"", html);
        Assert.DoesNotContain("chartjs-plugin-zoom", html);
    }

    [Fact]
    public void ParameterExplorer_HasSlidersAndScript()
    {
        using var plotter = new InteractivePlotter();
        var a = Expression.Variable("a");
        var b = Expression.Variable("b");
        var html = plotter.CreateParameterExplorer(a * Expression.Sin(b * X), X,
            new() { ["a"] = (0, 2, 1), ["b"] = (0.5, 3, 1) });
        Assert.Contains("id=\"param-0\" min=\"0\" max=\"2\" step=\"0.01\" value=\"1\"", html);
        Assert.Contains("id=\"param-1\" min=\"0.5\" max=\"3\" step=\"0.0125\" value=\"1\"", html);
        Assert.Contains("(v[\"a\"]*Math.sin((v[\"b\"]*v[\"x\"])))", html);
        Assert.Contains("id=\"animate-param\"", html);
        Assert.DoesNotContain("would go here", html);

        // every free variable needs a slider; ranges must be valid
        Assert.Throws<ArgumentException>(() => plotter.CreateParameterExplorer(a * X, X, new()));
        Assert.Throws<ArgumentException>(() => plotter.CreateParameterExplorer(a * X, X, new() { ["a"] = (1, 1, 1) }));
        Assert.Throws<NotSupportedException>(() => plotter.CreateParameterExplorer(new FunctionExpression("unknownfn", X), X, new()));
    }

    [Fact]
    public void FunctionComparison_FindsIntersections()
    {
        // x^2 and x + 2 meet where x^2 - x - 2 = (x - 2)(x + 1) = 0: x = -1 and x = 2
        using var plotter = new InteractivePlotter();
        var html = plotter.CreateFunctionComparison(
            [(X * X, "square", "#1f77b4"), (X + C(2), "line", "red\" onload=\"x")], X, -3, 3);
        Assert.Contains("square = line at x ≈ -1,", html);
        Assert.Contains("square = line at x ≈ 2,", html);
        Assert.DoesNotContain("onload", html);                    // an unsafe colour is replaced
        Assert.Contains(", 9]</li>", html);                        // the sampled range of x^2 on [-3, 3] ends at 3^2 = 9

        // 1/x changes sign at its pole 0 but never meets the zero function: no intersection reported
        var pole = plotter.CreateFunctionComparison([(C(1) / X, "hyperbola", "blue"), (C(0), "zero", "black")], X, -1, 1);
        Assert.Contains("none in this range", pole);
    }

    [Fact]
    public void Surface_PlotlyRowsFollowY()
    {
        // z = x - 10 y on [0, 1]^2: the first row (y = 0) starts with 0 and ends with 1, the last row (y = 1) starts with -10
        using var plotter = new InteractivePlotter();
        var y = Expression.Variable("y");
        var html = plotter.CreateInteractive3DPlot(X - C(10) * y, X, y, 0, 1, 0, 1);
        Assert.Contains("z: [[0,", html);
        Assert.Contains(",1],[", html);
        Assert.Contains("],[-10,", html);
    }

    [Fact]
    public void PlotFunctions_KeepsExplicitLineColours()
    {
        using var engine = new PlottingEngine(300, 200);
        engine.PlotFunctions(
        [
            (X, X, PlotStyle.Default with { LineColor = SKColors.DarkGreen }),
            (X * X, X, PlotStyle.Default),
        ], -1, 1, 50);
        var svg = engine.ExportToSVG();
        Assert.Contains("#006400", svg);                          // the explicit dark green
        Assert.Contains("#0000ff", svg);                          // the first palette colour for the default style
        Assert.Equal(0, engine.PlotFunctions([], -1, 1).PointCount);
    }

    /// <summary>
    /// The browser runtime of the special functions agrees with Core's evaluation (40 digits, then rounded to double)
    /// to $10^{-12}$ relative (or $10^{-14}$ absolute near zeros). The script is run with Node.js when it is installed;
    /// without Node the numerical part cannot be checked and only the translation is asserted above.
    /// </summary>
    [Fact]
    public void Runtime_SpecialFunctions_AgreeWithCoreEvaluation()
    {
        AxiomSharp.AdvancedFunctions.SpecialFunctionRegistration.EnsureRegistered();
        var cases = new (string Name, Rational X)[]
        {
            ("gamma", new(1, 2)), ("gamma", new(43, 10)), ("gamma", new(-3, 2)), ("factorial", new(5)), ("lngamma", new(21, 2)),
            ("digamma", new(1)), ("digamma", new(-1, 3)), ("erf", new(1)), ("erf", new(-3)), ("erfc", new(3)), ("erfc", new(1, 2)),
            ("zeta", new(2)), ("zeta", new(1, 2)), ("zeta", new(-1)), ("zeta", new(-5, 2)), ("elliptick", new(1, 2)),
            ("elliptice", new(9, 10)), ("besselj0", new(1)), ("besselj[5]", new(30)), ("bessely1", new(2)),
            ("bessely[2]", new(5)), ("bessely0", new(1, 100)), ("besseli2", new(3)), ("besselk0", new(1, 100)),
            ("besselk[1]", new(2)),
        };
        var script = new System.Text.StringBuilder(JavaScriptTranslator.Runtime).AppendLine();
        foreach (var (name, x) in cases)
        {
            var code = JavaScriptTranslator.Translate(new FunctionExpression(name, X));
            script.AppendLine($"{{ const v = {{ \"x\": {x.ToDouble().ToString("R", CultureInfo.InvariantCulture)} }}; console.log(({code}).toPrecision(17)); }}");
        }
        // impulse functions: H(-1) = 0, H(0) = 1, rect(1/2) = 1/2, rect(0.7) = 0, kronecker(0) = 1; delta(0) undefined
        script.AppendLine("console.log([AX.step(-1), AX.step(0), AX.rect(0.5), AX.rect(0.7), AX.kron(0), AX.num(() => AX.delta(0))].join(' '));");
        var output = RunNode(script.ToString());
        if (output is null)
        {
            return;   // Node.js not installed
        }

        Assert.Equal(cases.Length + 1, output.Length);
        Assert.Equal("0 1 0.5 0 1 ", output[^1] + " ");
        for (int i = 0; i < cases.Length; i++)
        {
            var (name, x) = cases[i];
            var expected = new FunctionExpression(name, X).Evaluate(EvaluationContext.Of(X.Is(x)).WithDigits(40)).ToDouble();
            var actual = double.Parse(output[i], CultureInfo.InvariantCulture);
            Assert.True(Math.Abs(actual - expected) <= 1e-12 * Math.Abs(expected) + 1e-14, $"{name}({x}): {actual} vs {expected}");
        }
    }

    private static string[]? RunNode(string script)
    {
        var path = Path.Combine(Path.GetTempPath(), $"axiom-js-{Guid.NewGuid():N}.js");
        File.WriteAllText(path, script);
        try
        {
            using var p = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("node", $"\"{path}\"")
            {
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
            });
            if (p is null)
            {
                return null;
            }

            var stdout = p.StandardOutput.ReadToEnd();
            p.WaitForExit(60_000);
            Assert.True(p.ExitCode == 0, p.StandardError.ReadToEnd());
            return stdout.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        }
        catch (System.ComponentModel.Win32Exception)
        {
            return null;
        }
        finally
        {
            File.Delete(path);
        }
    }
}
