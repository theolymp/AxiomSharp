#nullable enable

using System.Text;

namespace AxiomSharp.Visualization;

/// <summary>
/// High-quality mathematical expression renderer that converts AxiomSharp expressions
/// into properly formatted mathematical notation with support for LaTeX, MathML, and SVG output.
/// </summary>
public class ExpressionRenderer : IDisposable
{
    private readonly RenderingOptions _options;
    private SKSurface? _surface;
    private SKCanvas? _canvas;

    /// <summary>Creates a renderer; <paramref name="options"/> defaults to <see cref="RenderingOptions.Default"/>.</summary>
    public ExpressionRenderer(RenderingOptions? options = null)
    {
        _options = options ?? RenderingOptions.Default;
    }

    /// <summary>
    /// Render an expression to a bitmap image with proper mathematical formatting.
    /// </summary>
    public SKBitmap RenderToBitmap(Expression expression, int width = 400, int height = 100)
    {
        var info = new SKImageInfo(width, height, SKColorType.Rgba8888, SKAlphaType.Premul);
        _surface?.Dispose();
        _surface = SKSurface.Create(info);
        _canvas = _surface.Canvas;

        _canvas.Clear(_options.BackgroundColor);

        var renderContext = new RenderContext
        {
            Canvas = _canvas,
            FontSize = _options.BaseFontSize,
            X = _options.Margin,
            Y = height / 2,
            BaselineY = height / 2,
            Options = _options
        };

        RenderExpression(expression, renderContext);

        using var image = _surface.Snapshot();
        return SKBitmap.FromImage(image);
    }

    /// <summary>
    /// Converts the expression to LaTeX. This delegates to <see cref="LatexFormatter"/> of Core, which adds
    /// parentheses exactly where operator precedence requires them ($-(a+b)$, $a-(b+c)$, $(a+b)c$).
    /// </summary>
    public string ToLatex(Expression expression) => LatexFormatter.Format(expression);

    /// <summary>
    /// Presentation MathML of the expression (a <c>&lt;math&gt;</c> element). This delegates to
    /// <see cref="Expression.ToMathMl(bool)"/> of Core, which builds the same notation tree as <see cref="ToLatex"/>.
    /// </summary>
    public string ToMathML(Expression expression, bool display = false) => expression.ToMathMl(display);

    /// <summary>
    /// Typesets the expression as a standalone SVG document: variables in italics, fractions with a bar, exponents
    /// raised and smaller, square roots with a radical sign and parentheses where precedence requires them.
    /// The text is laid out with estimated glyph widths, so the page may be slightly wider than needed.
    /// <paramref name="width"/> and <paramref name="height"/> are minimum sizes; the picture grows with the formula.
    /// </summary>
    public string ToSVG(Expression expression, int width = 400, int height = 100)
    {
        const float size = 16;
        var box = Layout(expression, size);
        var w = Math.Max(width, (int)Math.Ceiling(box.Width) + 40);
        var h = Math.Max(height, (int)Math.Ceiling(box.Ascent + box.Descent) + 40);
        var y0 = (h - box.Ascent - box.Descent) / 2 + box.Ascent;

        var svg = new StringBuilder();
        svg.AppendLine($"<svg width=\"{w}\" height=\"{h}\" viewBox=\"0 0 {w} {h}\" xmlns=\"http://www.w3.org/2000/svg\">");
        svg.AppendLine("<defs>");
        svg.AppendLine("<style>");
        svg.AppendLine(".math-text { font-family: 'Times New Roman', serif; fill: currentColor; }");
        svg.AppendLine(".math-var { font-style: italic; }");
        svg.AppendLine("</style>");
        svg.AppendLine("</defs>");
        svg.AppendLine($"<g transform=\"translate(20,{N(y0)})\">{box.Svg}</g>");
        svg.AppendLine("</svg>");
        return svg.ToString();
    }

    /// <summary>
    /// Generate interactive HTML with MathJax for dynamic mathematical expressions.
    /// </summary>
    public string ToInteractiveHTML(Expression expression, string title = "Mathematical Expression")
    {
        var html = new System.Text.StringBuilder();
        html.AppendLine("<!DOCTYPE html>");
        html.AppendLine("<html>");
        html.AppendLine("<head>");
        title = System.Net.WebUtility.HtmlEncode(title);
        html.AppendLine($"<title>{title}</title>");
        html.AppendLine("<script id=\"MathJax-script\" async src=\"https://cdn.jsdelivr.net/npm/mathjax@3.2.2/es5/tex-mml-chtml.js\"></script>");
        html.AppendLine("<style>");
        html.AppendLine("body { font-family: Arial, sans-serif; margin: 40px; }");
        html.AppendLine(".expression { font-size: 1.5em; margin: 20px 0; padding: 20px; border: 1px solid #ccc; background: #f9f9f9; }");
        html.AppendLine(".metadata { margin: 10px 0; color: #666; }");
        html.AppendLine("</style>");
        html.AppendLine("</head>");
        html.AppendLine("<body>");
        html.AppendLine($"<h1>{title}</h1>");
        html.AppendLine("<div class=\"expression\">");
        html.AppendLine($"$$\\displaystyle {ToLatex(expression)}$$");
        html.AppendLine("</div>");

        // Add expression metadata
        var variables = expression.GetVariables();
        if (!variables.IsEmpty)
        {
            html.AppendLine("<div class=\"metadata\">");
            html.AppendLine($"<strong>Variables:</strong> {string.Join(", ", variables.Select(System.Net.WebUtility.HtmlEncode))}");
            html.AppendLine("</div>");
        }

        html.AppendLine("<div class=\"metadata\">");
        html.AppendLine($"<strong>Expression Type:</strong> {expression.GetType().Name}");
        html.AppendLine($"<br><strong>Is Constant:</strong> {expression.IsConstant}");
        html.AppendLine("</div>");

        html.AppendLine("</body>");
        html.AppendLine("</html>");
        return html.ToString();
    }

    private void RenderExpression(Expression expression, RenderContext context)
    {
        switch (expression)
        {
            case ConstantExpression constant:
                RenderConstant(constant, context);
                break;
            case VariableExpression variable:
                RenderVariable(variable, context);
                break;
            case AddExpression add:
                RenderBinaryOperation(add.Left, "+", add.Right, context);
                break;
            case SubtractExpression sub:
                RenderBinaryOperation(sub.Left, "-", sub.Right, context);
                break;
            case MultiplyExpression mul:
                RenderMultiplication(mul, context);
                break;
            case DivideExpression div:
                RenderFraction(div.Left, div.Right, context);
                break;
            case PowerExpression pow:
                RenderPower(pow.Base, pow.Exponent, context);
                break;
            case NegateExpression neg:
                RenderNegation(neg.Operand, context);
                break;
            case FunctionExpression func:
                RenderFunction(func, context);
                break;
            default:
                RenderText(expression.ToString(), context);
                break;
        }
    }

    private void RenderConstant(ConstantExpression constant, RenderContext context)
    {
        var text = FormatConstant(constant.Value);
        RenderText(text, context);
    }

    private void RenderVariable(VariableExpression variable, RenderContext context)
    {
        using var paint = CreateTextPaint(context.FontSize, SKColors.Black, true); // Italics for variables
        var bounds = new SKRect();
        paint.MeasureText(variable.Name, ref bounds);

        context.Canvas.DrawText(variable.Name, context.X, context.Y, paint);
        context.X += bounds.Width + context.Options.Spacing;
    }

    private void RenderBinaryOperation(Expression left, string op, Expression right, RenderContext context)
    {
        RenderExpression(left, context);

        using var opPaint = CreateTextPaint(context.FontSize, SKColors.Black);
        var opBounds = new SKRect();
        opPaint.MeasureText(op, ref opBounds);

        context.Canvas.DrawText(op, context.X, context.Y, opPaint);
        context.X += opBounds.Width + context.Options.Spacing;

        RenderExpression(right, context);
    }

    private void RenderMultiplication(MultiplyExpression mul, RenderContext context)
    {
        RenderExpression(mul.Left, context);

        // Use implicit multiplication (space) or explicit dot based on context
        bool needsExplicitSymbol = ShouldShowMultiplicationSymbol(mul.Left, mul.Right);

        if (needsExplicitSymbol)
        {
            RenderText("·", context);
        }
        else
        {
            context.X += context.Options.Spacing / 2; // Half space for implicit multiplication
        }

        RenderExpression(mul.Right, context);
    }

    private void RenderFraction(Expression numerator, Expression denominator, RenderContext context)
    {
        var startX = context.X;
        var originalFontSize = context.FontSize;
        var fractionFontSize = originalFontSize * 0.8f;

        // Calculate dimensions for proper centering
        var numContext = context with { FontSize = fractionFontSize, Y = context.Y - originalFontSize * 0.3f };
        var denContext = context with { FontSize = fractionFontSize, Y = context.Y + originalFontSize * 0.5f };

        // Render numerator
        var numStartX = context.X;
        RenderExpression(numerator, numContext);
        var numWidth = context.X - numStartX;

        // Reset X for denominator
        context.X = numStartX;
        RenderExpression(denominator, denContext);
        var denWidth = context.X - numStartX;

        // Draw fraction line
        var fractionWidth = Math.Max(numWidth, denWidth) + context.Options.Spacing;
        using var linePaint = new SKPaint
        {
            Color = SKColors.Black,
            StrokeWidth = 1.0f,
            Style = SKPaintStyle.Stroke
        };

        context.Canvas.DrawLine(startX, context.BaselineY, startX + fractionWidth, context.BaselineY, linePaint);

        context.X = startX + fractionWidth + context.Options.Spacing;
    }

    private void RenderPower(Expression baseExpr, Expression exponent, RenderContext context)
    {
        RenderExpression(baseExpr, context);

        // Render exponent in smaller font, raised position
        var superscriptContext = context with
        {
            FontSize = context.FontSize * 0.7f,
            Y = context.Y - context.FontSize * 0.4f
        };

        RenderExpression(exponent, superscriptContext);
    }

    private void RenderNegation(Expression operand, RenderContext context)
    {
        RenderText("-", context);
        RenderExpression(operand, context);
    }

    private void RenderFunction(FunctionExpression func, RenderContext context)
    {
        // Render function name
        RenderText(func.FunctionName, context);

        // Render parentheses and argument
        RenderText("(", context);
        RenderExpression(func.Argument, context);
        RenderText(")", context);
    }

    private void RenderText(string text, RenderContext context)
    {
        using var paint = CreateTextPaint(context.FontSize, SKColors.Black);
        var bounds = new SKRect();
        paint.MeasureText(text, ref bounds);

        context.Canvas.DrawText(text, context.X, context.Y, paint);
        context.X += bounds.Width + context.Options.Spacing;
    }

    private SKPaint CreateTextPaint(float fontSize, SKColor color, bool italic = false)
    {
        var fontStyle = italic ? SKFontStyle.Italic : SKFontStyle.Normal;
        return new SKPaint
        {
            Color = color,
            TextSize = fontSize,
            IsAntialias = true,
            Typeface = SKTypeface.FromFamilyName(_options.FontFamily, fontStyle)
        };
    }

    private static string FormatConstant(Rational value)
        => value.Denominator == 1 ? value.Numerator.ToString() : $"{value.Numerator}/{value.Denominator}";

    private bool ShouldShowMultiplicationSymbol(Expression left, Expression right)
    {
        // Show explicit symbol between constants
        if (left is ConstantExpression && right is ConstantExpression)
        {
            return true;
        }

        // Show symbol before parentheses
        if (right is BinaryExpression)
        {
            return true;
        }

        return false;
    }

    private static string Esc(string text) => System.Security.SecurityElement.Escape(text) ?? "";

    // Precedence for parenthesization: 1 sum, 2 product, 3 unary minus, 4 power, 5 atom
    private static int Prec(Expression e) => e switch
    {
        AddExpression or SubtractExpression => 1,
        MultiplyExpression => 2,
        NegateExpression => 3,
        ConstantExpression c when c.Value.IsNegative => 3,
        PowerExpression => 4,
        _ => 5,
    };

    // ---- SVG typesetting: a small box layout (text, fractions, exponents, roots, parentheses) ----

    /// <summary>A laid-out piece: <c>Svg</c> is drawn with its origin on the left end of the baseline.</summary>
    private readonly record struct Box(float Width, float Ascent, float Descent, string Svg);

    private static string N(float v) => v.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);

    private static Box TextBox(string text, float size, bool italic = false)
    {
        var width = text.Sum(ch => ch switch { ' ' => 0.25f, 'i' or 'l' or 'j' or '.' or ',' or '(' or ')' => 0.3f, 'm' or 'w' => 0.8f, '+' or '-' or '\u2212' or '=' or '\u00B7' => 0.6f, _ => 0.52f }) * size;
        var cls = italic ? "math-text math-var" : "math-text";
        return new Box(width, size * 0.75f, size * 0.25f,
            $"<text x=\"0\" y=\"0\" font-size=\"{N(size)}\" class=\"{cls}\">{Esc(text)}</text>");
    }

    private static Box Row(IReadOnlyList<Box> boxes, float gap)
    {
        var x = 0f; float asc = 0, desc = 0;
        var sb = new StringBuilder();
        for (int i = 0; i < boxes.Count; i++)
        {
            if (i > 0)
            {
                x += gap;
            }

            sb.Append($"<g transform=\"translate({N(x)},0)\">{boxes[i].Svg}</g>");
            x += boxes[i].Width;
            asc = Math.Max(asc, boxes[i].Ascent);
            desc = Math.Max(desc, boxes[i].Descent);
        }
        return new Box(x, asc, desc, sb.ToString());
    }

    private static Box Shift(Box b, float dx, float dy)
        => b with { Svg = $"<g transform=\"translate({N(dx)},{N(dy)})\">{b.Svg}</g>" };

    private static Box Paren(Box inner, float size)
    {
        var h = inner.Ascent + inner.Descent;
        var w = size * 0.35f;
        var top = -inner.Ascent - 1; var bottom = inner.Descent + 1;
        var mid = (top + bottom) / 2;
        var left = $"<path d=\"M{N(w)} {N(top)} Q0 {N(mid)} {N(w)} {N(bottom)}\" fill=\"none\" stroke=\"currentColor\" stroke-width=\"1\"/>";
        var rightX = w + inner.Width;
        var right = $"<path d=\"M{N(rightX)} {N(top)} Q{N(rightX + w)} {N(mid)} {N(rightX)} {N(bottom)}\" fill=\"none\" stroke=\"currentColor\" stroke-width=\"1\"/>";
        return new Box(inner.Width + 2 * w + 2, inner.Ascent + 1, inner.Descent + 1,
            left + $"<g transform=\"translate({N(w + 1)},0)\">{inner.Svg}</g>" + right);
    }

    private Box Operand(Expression e, float size, bool parenthesize)
    {
        var box = Layout(e, size);
        return parenthesize ? Paren(box, size) : box;
    }

    private Box Layout(Expression e, float size)
    {
        var gap = size * 0.15f;
        switch (e)
        {
            case ConstantExpression c when c.Value.IsInteger:
                return TextBox(c.Value.Numerator.ToString().Replace("-", "\u2212"), size);
            case ConstantExpression c:
                {
                    var small = size * 0.8f;
                    var n = TextBox(System.Numerics.BigInteger.Abs(c.Value.Numerator).ToString(), small);
                    var d = TextBox(c.Value.Denominator.ToString(), small);
                    var frac = Fraction(n, d, size);
                    return c.Value.IsNegative ? Row([TextBox("\u2212", size), frac], gap) : frac;
                }
            case VariableExpression v:
                return TextBox(v.Name, size, italic: true);
            case AddExpression a:
                return Row([Layout(a.Left, size), TextBox("+", size), Layout(a.Right, size)], gap);
            case SubtractExpression sub:
                return Row([Layout(sub.Left, size), TextBox("\u2212", size), Operand(sub.Right, size, Prec(sub.Right) <= 1)], gap);
            case MultiplyExpression m:
                {
                    var l = Operand(m.Left, size, Prec(m.Left) < 2);
                    var r = Operand(m.Right, size, Prec(m.Right) < 2);
                    return ShouldShowMultiplicationSymbol(m.Left, m.Right)
                        ? Row([l, TextBox("\u00B7", size), r], gap)
                        : Row([l, r], gap);
                }
            case DivideExpression d:
                return Fraction(Layout(d.Left, size * 0.8f), Layout(d.Right, size * 0.8f), size);
            case PowerExpression p:
                {
                    var b = Operand(p.Base, size, Prec(p.Base) < 5);
                    var x = Layout(p.Exponent, size * 0.7f);
                    var dy = -(b.Ascent * 0.6f + x.Descent);
                    var exp = Shift(x, 0, dy);
                    return new Box(b.Width + x.Width + 1, Math.Max(b.Ascent, x.Ascent - dy), b.Descent,
                        b.Svg + $"<g transform=\"translate({N(b.Width + 1)},0)\">{exp.Svg}</g>");
                }
            case NegateExpression n:
                return Row([TextBox("\u2212", size), Operand(n.Operand, size, Prec(n.Operand) < 3)], gap);
            case FunctionExpression f when f.FunctionName == KnownFunctions.Sqrt:
                {
                    var r = Layout(f.Argument, size);
                    var tick = size * 0.4f;
                    var top = -(r.Ascent + 3);
                    var path = $"<path d=\"M0 {N(-size * 0.25f)} L{N(tick * 0.4f)} 0 L{N(tick)} {N(top)} L{N(tick + r.Width + 3)} {N(top)}\" fill=\"none\" stroke=\"currentColor\" stroke-width=\"1\"/>";
                    return new Box(tick + r.Width + 3, r.Ascent + 4, r.Descent,
                        path + $"<g transform=\"translate({N(tick + 1)},0)\">{r.Svg}</g>");
                }
            case FunctionExpression f:
                return Row([TextBox(f.FunctionName, size), Paren(Layout(f.Argument, size), size)], 0);
            default:
                return TextBox(e.ToString(), size);
        }
    }

    private static Box Fraction(Box numerator, Box denominator, float size)
    {
        var axis = -size * 0.3f;
        var width = Math.Max(numerator.Width, denominator.Width) + 6;
        var numY = axis - 3 - numerator.Descent;
        var denY = axis + 3 + denominator.Ascent;
        var svg = $"<g transform=\"translate({N((width - numerator.Width) / 2)},{N(numY)})\">{numerator.Svg}</g>"
                + $"<g transform=\"translate({N((width - denominator.Width) / 2)},{N(denY)})\">{denominator.Svg}</g>"
                + $"<line x1=\"0\" y1=\"{N(axis)}\" x2=\"{N(width)}\" y2=\"{N(axis)}\" stroke=\"currentColor\" stroke-width=\"1\"/>";
        return new Box(width, -numY + numerator.Ascent, denY + denominator.Descent, svg);
    }

    /// <summary>Releases the Skia surface held by the renderer.</summary>
    public void Dispose()
    {
        _canvas?.Dispose();
        _surface?.Dispose();
    }
}

/// <summary>
/// Configuration options for mathematical expression rendering.
/// </summary>
public record RenderingOptions
{
    /// <summary>Shared default options.</summary>
    public static readonly RenderingOptions Default = new();

    /// <summary>Font family used for bitmap rendering.</summary>
    public string FontFamily { get; init; } = "Times New Roman";
    /// <summary>Base font size in pixels; indices and exponents are drawn smaller.</summary>
    public float BaseFontSize { get; init; } = 16.0f;
    /// <summary>Text colour.</summary>
    public SKColor TextColor { get; init; } = SKColors.Black;
    /// <summary>Background colour of the bitmap.</summary>
    public SKColor BackgroundColor { get; init; } = SKColors.White;
    /// <summary>Horizontal spacing between rendered tokens in pixels.</summary>
    public float Spacing { get; init; } = 4.0f;
    /// <summary>Left margin of the rendered expression in pixels.</summary>
    public float Margin { get; init; } = 10.0f;
    /// <summary>Enables anti-aliased, subpixel text.</summary>
    public bool HighQuality { get; init; } = true;
}

/// <summary>
/// Context for rendering mathematical expressions.
/// </summary>
internal record RenderContext
{
    /// <summary>Target canvas.</summary>
    public required SKCanvas Canvas { get; init; }
    /// <summary>Options in effect.</summary>
    public required RenderingOptions Options { get; init; }
    /// <summary>Current font size in pixels.</summary>
    public float FontSize { get; init; }
    /// <summary>Current horizontal pen position.</summary>
    public float X { get; set; }
    /// <summary>Vertical position.</summary>
    public float Y { get; init; }
    /// <summary>Baseline position.</summary>
    public float BaselineY { get; init; }
}

/// <summary>
/// Context for SVG generation.
/// </summary>
internal record SvgContext
{
    /// <summary>Current horizontal pen position.</summary>
    public float X { get; set; }
    /// <summary>Vertical position.</summary>
    public float Y { get; set; }
    /// <summary>Current font size in pixels.</summary>
    public float FontSize { get; set; }
}
