#nullable enable

using System.Globalization;
using System.Net;
using System.Text;

namespace AxiomSharp.Visualization;

/// <summary>
/// Interactive plotting system that generates self-contained HTML/JavaScript pages
/// with zoom, pan, parameter sliders and function comparison.
/// </summary>
/// <remarks>
/// Function values are sampled in C# (exact <c>Rational</c> evaluation at the <c>double</c> abscissae, converted to
/// <c>double</c>). Where the function has a JavaScript translation (<see cref="JavaScriptTranslator"/>), the page also
/// re-samples it in the browser in <c>double</c> arithmetic when the range, the resolution or a parameter changes.
/// Every user-supplied text (title, variable, parameter and function names, colours) is HTML-encoded or written as a
/// JSON string literal, so it cannot break the page or its scripts. Undefined values (poles, domain gaps) are written as
/// <c>null</c> and appear as gaps in the curve.
/// </remarks>
public class InteractivePlotter : IDisposable
{
    private const string MathJax = "https://cdn.jsdelivr.net/npm/mathjax@3.2.2/es5/tex-mml-chtml.js";
    private const string ChartJs = "https://cdn.jsdelivr.net/npm/chart.js@4.4.1/dist/chart.umd.min.js";
    private const string HammerJs = "https://cdn.jsdelivr.net/npm/hammerjs@2.0.8/hammer.min.js";
    private const string ChartZoom = "https://cdn.jsdelivr.net/npm/chartjs-plugin-zoom@2.0.1/dist/chartjs-plugin-zoom.min.js";
    private const string PlotlyJs = "https://cdn.plot.ly/plotly-2.35.2.min.js";

    private readonly ExpressionRenderer _renderer;
    private readonly InteractiveOptions _options;

    /// <summary>Creates a plotter; <paramref name="options"/> defaults to <see cref="InteractiveOptions.Default"/>.</summary>
    public InteractivePlotter(InteractiveOptions? options = null)
    {
        _options = options ?? InteractiveOptions.Default;
        _renderer = new ExpressionRenderer();
    }

    /// <summary>
    /// Generate an interactive HTML plot of $y = f(x)$ with range and resolution controls, zoom, pan and PNG export.
    /// </summary>
    public string CreateInteractivePlot(Expression function, VariableExpression variable,
        double xMin = -10, double xMax = 10, string title = "Interactive Mathematical Plot")
    {
        ArgumentNullException.ThrowIfNull(function);
        ArgumentNullException.ThrowIfNull(variable);
        CheckRange(xMin, xMax, nameof(xMax));
        var plotId = NewId();
        var data = Sample(function, variable, xMin, xMax, 500);
        bool live = JavaScriptTranslator.TryTranslate(function, out var code);

        var html = new StringBuilder();
        BeginPage(html, title, chart: true);
        html.AppendLine("<div class=\"expression-display\">");
        html.AppendLine($"<div class=\"expression-latex\">$$f({Html(variable.Name)}) = {Html(_renderer.ToLatex(function))}$$</div>");
        html.AppendLine("</div>");
        html.AppendLine(RangeControls(xMin, xMax, live));
        html.AppendLine("<div class=\"plot-container\">");
        html.AppendLine($"<canvas id=\"plot-{plotId}\" width=\"{_options.Width}\" height=\"{_options.Height}\"></canvas>");
        html.AppendLine("</div>");
        html.AppendLine(InfoPanel(function, live));
        html.AppendLine("</div>");

        html.AppendLine("<script>");
        html.AppendLine(JavaScriptTranslator.Runtime);
        html.AppendLine($"const varName = {Str(variable.Name)};");
        html.AppendLine($"const f = {(live ? $"(v) => AX.num(() => {code})" : "null")};");
        html.AppendLine($"let currentData = {PointsJson(data)};");
        html.AppendLine(ChartSetup($"plot-{plotId}", $"[{{ label: {Str($"f({variable.Name})")}, data: currentData, borderColor: 'rgb(31, 119, 180)', fill: false, pointRadius: 0, borderWidth: 2, spanGaps: false }}]", xMin, xMax));
        html.AppendLine($$"""
function sample(fn, a, b, n) {
    const pts = [];
    for (let i = 0; i < n; i++) { const x = a + (b - a) * i / (n - 1); const v = {}; v[varName] = x; pts.push({ x: x, y: fn(v) }); }
    return pts;
}
function updatePlot() {
    const a = parseFloat(document.getElementById('x-min').value);
    const b = parseFloat(document.getElementById('x-max').value);
    const n = Math.max(2, parseInt(document.getElementById('resolution').value) || 500);
    if (!(a < b)) return;
    if (f) { currentData = sample(f, a, b, n); chart.data.datasets[0].data = currentData; }
    chart.data.datasets[0].borderWidth = parseInt(document.getElementById('line-width').value) || 2;
    chart.options.scales.x.min = a; chart.options.scales.x.max = b;
    chart.update();
    updateFunctionInfo();
}
function updateFunctionInfo() {
    const ys = currentData.map(p => p.y).filter(y => y !== null);
    const el = document.getElementById('statistics-info');
    if (ys.length === 0) { el.textContent = 'No defined values in this range.'; return; }
    const mean = ys.reduce((s, y) => s + y, 0) / ys.length;
    el.innerHTML = '<h4>Statistics (current samples)</h4>'
        + '<p><strong>y range:</strong> [' + Math.min(...ys).toFixed(3) + ', ' + Math.max(...ys).toFixed(3) + ']</p>'
        + '<p><strong>y mean:</strong> ' + mean.toFixed(3) + '</p>'
        + '<p><strong>Defined samples:</strong> ' + ys.length + ' of ' + currentData.length + '</p>';
}
initializeChart();
updateFunctionInfo();
""");
        html.AppendLine("</script>");
        EndPage(html);
        return html.ToString();
    }

    /// <summary>
    /// Create an interactive 3D surface plot of $z = f(x, y)$ (Plotly) with range controls and contour options.
    /// </summary>
    public string CreateInteractive3DPlot(Expression function,
        VariableExpression xVar, VariableExpression yVar,
        double xMin = -5, double xMax = 5, double yMin = -5, double yMax = 5,
        string title = "Interactive 3D Surface Plot")
    {
        ArgumentNullException.ThrowIfNull(function);
        ArgumentNullException.ThrowIfNull(xVar);
        ArgumentNullException.ThrowIfNull(yVar);
        CheckRange(xMin, xMax, nameof(xMax));
        CheckRange(yMin, yMax, nameof(yMax));
        var plotId = NewId();
        const int resolution = 50;
        var xs = Grid(xMin, xMax, resolution);
        var ys = Grid(yMin, yMax, resolution);
        var f = function.Compile(xVar, yVar);
        // Plotly's surface takes z[j][i] = f(x_i, y_j) (rows follow y).
        var z = new string[resolution];
        for (int j = 0; j < resolution; j++)
        {
            z[j] = "[" + string.Join(",", xs.Select(x => Num(Eval(() => f.Invoke(Rational.FromDouble(x), Rational.FromDouble(ys[j])))))) + "]";
        }

        bool live = JavaScriptTranslator.TryTranslate(function, out var code);

        var html = new StringBuilder();
        BeginPage(html, title, chart: false);
        html.AppendLine("<div class=\"expression-display\">");
        html.AppendLine($"<div class=\"expression-latex\">$$f({Html(xVar.Name)},{Html(yVar.Name)}) = {Html(_renderer.ToLatex(function))}$$</div>");
        html.AppendLine("</div>");
        html.AppendLine($"""
<div class="controls-3d">
    <div class="control-group"><h4>{Html(xVar.Name)} range</h4>
        <label>Min: <input type="number" id="x3d-min" value="{Inv(xMin)}" step="0.1"></label>
        <label>Max: <input type="number" id="x3d-max" value="{Inv(xMax)}" step="0.1"></label></div>
    <div class="control-group"><h4>{Html(yVar.Name)} range</h4>
        <label>Min: <input type="number" id="y3d-min" value="{Inv(yMin)}" step="0.1"></label>
        <label>Max: <input type="number" id="y3d-max" value="{Inv(yMax)}" step="0.1"></label></div>
    <div class="control-group"><h4>Display</h4>
        <label><input type="checkbox" id="show-surface" checked> Surface</label>
        <label><input type="checkbox" id="show-wireframe"> Wireframe</label>
        <label><input type="checkbox" id="show-contours" checked> Contours</label></div>
    <div class="control-group"><h4>Actions</h4>
        <button class="btn btn-primary" onclick="update3DPlot()">Update Plot</button>
        <button class="btn btn-secondary" onclick="reset3DView()">Reset View</button>
        {(_options.EnableExport ? "<button class=\"btn btn-secondary\" onclick=\"export3DPlot()\">Export PNG</button>" : "")}</div>
</div>
""");
        if (!live)
        {
            html.AppendLine("<p class=\"note\">This function has no JavaScript translation: the surface keeps the values sampled when the page was generated.</p>");
        }

        html.AppendLine($"<div id=\"plot3d-{plotId}\" class=\"plot3d-container\"></div>");
        html.AppendLine("</div>");

        html.AppendLine("<script>");
        html.AppendLine(JavaScriptTranslator.Runtime);
        html.AppendLine($"const xName = {Str(xVar.Name)}, yName = {Str(yVar.Name)};");
        html.AppendLine($"const f = {(live ? $"(v) => AX.num(() => {code})" : "null")};");
        html.AppendLine($"let surface = {{ x: [{string.Join(",", xs.Select(Num))}], y: [{string.Join(",", ys.Select(Num))}], z: [{string.Join(",", z)}] }};");
        html.AppendLine($"const plotDiv = 'plot3d-{plotId}';");
        html.AppendLine($"const dark = {(IsDark ? "true" : "false")};");
        html.AppendLine($$"""
function trace() {
    const wire = document.getElementById('show-wireframe').checked;
    const lines = { show: wire, color: dark ? '#ddd' : '#333', width: 1 };
    return { x: surface.x, y: surface.y, z: surface.z, type: 'surface', colorscale: 'Viridis', name: 'f',
        opacity: document.getElementById('show-surface').checked ? 1 : 0.05,
        contours: { x: lines, y: lines, z: { show: document.getElementById('show-contours').checked, usecolormap: true, project: { z: true } } } };
}
function layout() {
    const axis = (t) => ({ title: t, showgrid: {{(_options.ShowGrid ? "true" : "false")}}, zeroline: {{(_options.ShowAxes ? "true" : "false")}} });
    return { title: {{Str(title)}}, paper_bgcolor: dark ? '#1e1e1e' : '#fff', font: { color: dark ? '#eee' : '#222' },
        scene: { xaxis: axis(xName), yaxis: axis(yName), zaxis: axis('f(' + xName + ', ' + yName + ')'), camera: { eye: { x: 1.5, y: 1.5, z: 1.5 } } },
        margin: { l: 0, r: 0, b: 0, t: 40 } };
}
function update3DPlot() {
    const x0 = parseFloat(document.getElementById('x3d-min').value), x1 = parseFloat(document.getElementById('x3d-max').value);
    const y0 = parseFloat(document.getElementById('y3d-min').value), y1 = parseFloat(document.getElementById('y3d-max').value);
    if (f && x0 < x1 && y0 < y1) {
        const n = 50, xs = [], ys = [], zs = [];
        for (let i = 0; i < n; i++) { xs.push(x0 + (x1 - x0) * i / (n - 1)); ys.push(y0 + (y1 - y0) * i / (n - 1)); }
        for (const y of ys) zs.push(xs.map(x => { const v = {}; v[xName] = x; v[yName] = y; return f(v); }));
        surface = { x: xs, y: ys, z: zs };
    }
    Plotly.react(plotDiv, [trace()], layout());
}
function reset3DView() { Plotly.relayout(plotDiv, { 'scene.camera': { eye: { x: 1.5, y: 1.5, z: 1.5 } } }); }
function export3DPlot() { Plotly.downloadImage(plotDiv, { format: 'png', width: 1200, height: 800, filename: 'surface' }); }
for (const id of ['show-surface', 'show-wireframe', 'show-contours']) document.getElementById(id).addEventListener('change', update3DPlot);
Plotly.newPlot(plotDiv, [trace()], layout(), { displaylogo: false });
""");
        html.AppendLine("</script>");
        EndPage(html);
        return html.ToString();
    }

    /// <summary>
    /// Create a parameter explorer: $y = f(x; p_1, \dots, p_k)$ with one slider per parameter and an animation that
    /// sweeps a chosen parameter between its bounds.
    /// </summary>
    /// <param name="function">The function; every variable except <paramref name="variable"/> must be a parameter.</param>
    /// <param name="variable">The abscissa.</param>
    /// <param name="parameters">Slider range and initial value per parameter name.</param>
    /// <param name="xMin">Left end of the plotted range.</param>
    /// <param name="xMax">Right end of the plotted range.</param>
    /// <param name="title">Page title.</param>
    /// <exception cref="NotSupportedException">The function has no JavaScript translation (it is evaluated in the browser).</exception>
    /// <exception cref="ArgumentException">A variable of the function is neither the abscissa nor a parameter, or a slider range is empty.</exception>
    public string CreateParameterExplorer(Expression function, VariableExpression variable,
        Dictionary<string, (double min, double max, double initial)> parameters,
        double xMin = -10, double xMax = 10, string title = "Parameter Explorer")
    {
        ArgumentNullException.ThrowIfNull(function);
        ArgumentNullException.ThrowIfNull(variable);
        ArgumentNullException.ThrowIfNull(parameters);
        CheckRange(xMin, xMax, nameof(xMax));
        var unbound = function.GetVariables().Where(n => n != variable.Name && !parameters.ContainsKey(n)).ToList();
        if (unbound.Count > 0)
        {
            throw new ArgumentException($"No slider for the variable(s) {string.Join(", ", unbound)}.", nameof(parameters));
        }

        if (parameters.ContainsKey(variable.Name))
        {
            throw new ArgumentException("The abscissa cannot also be a parameter.", nameof(parameters));
        }

        var code = JavaScriptTranslator.Translate(function);
        var plist = parameters.ToList();
        foreach (var (name, (min, max, initial)) in plist)
        {
            if (!(min < max) || !double.IsFinite(min) || !double.IsFinite(max))
            {
                throw new ArgumentException($"Parameter '{name}' needs a finite range min < max.", nameof(parameters));
            }

            if (initial < min || initial > max)
            {
                throw new ArgumentException($"The initial value of '{name}' lies outside [{min}, {max}].", nameof(parameters));
            }
        }
        var explorerId = NewId();

        var html = new StringBuilder();
        BeginPage(html, title, chart: true);
        html.AppendLine("<div class=\"function-display\">");
        html.AppendLine($"<div class=\"expression-latex\">$$f({Html(variable.Name)}) = {Html(_renderer.ToLatex(function))}$$</div>");
        html.AppendLine("</div>");
        html.AppendLine("<div class=\"parameter-controls\">");
        html.AppendLine("<h3>Parameters</h3>");
        for (int i = 0; i < plist.Count; i++)
        {
            var (name, (min, max, initial)) = plist[i];
            html.AppendLine("<div class=\"parameter-control\">");
            html.AppendLine($"<label for=\"param-{i}\">{Html(name)}: <span id=\"value-{i}\">{initial.ToString("F2", CultureInfo.InvariantCulture)}</span></label>");
            html.AppendLine($"<input type=\"range\" id=\"param-{i}\" min=\"{Inv(min)}\" max=\"{Inv(max)}\" step=\"{Inv((max - min) / 200)}\" value=\"{Inv(initial)}\" class=\"parameter-slider\">");
            html.AppendLine("</div>");
        }
        html.AppendLine("</div>");
        html.AppendLine("<div class=\"plot-container\">");
        html.AppendLine($"<canvas id=\"explorer-{explorerId}\" width=\"{_options.Width}\" height=\"{_options.Height}\"></canvas>");
        html.AppendLine("</div>");
        if (_options.EnableAnimation && plist.Count > 0)
        {
            html.AppendLine("<div class=\"animation-controls\">");
            html.AppendLine("<h3>Animation</h3>");
            html.AppendLine("<label>Parameter: <select id=\"animate-param\">");
            for (int i = 0; i < plist.Count; i++)
            {
                html.AppendLine($"<option value=\"{i}\">{Html(plist[i].Key)}</option>");
            }

            html.AppendLine("</select></label>");
            html.AppendLine("<button id=\"play-btn\" class=\"btn btn-primary\">Play</button>");
            html.AppendLine("<button id=\"pause-btn\" class=\"btn btn-secondary\">Pause</button>");
            html.AppendLine("<button id=\"reset-btn\" class=\"btn btn-secondary\">Reset</button>");
            html.AppendLine("<label>Speed: <input type=\"range\" id=\"animation-speed\" min=\"1\" max=\"10\" value=\"5\"></label>");
            html.AppendLine("</div>");
        }
        html.AppendLine("</div>");

        html.AppendLine("<script>");
        html.AppendLine(JavaScriptTranslator.Runtime);
        html.AppendLine($"const varName = {Str(variable.Name)};");
        html.AppendLine($"const f = (v) => AX.num(() => {code});");
        html.AppendLine("const params = [" + string.Join(",", plist.Select(p =>
            $"{{ name: {Str(p.Key)}, min: {Num(p.Value.min)}, max: {Num(p.Value.max)}, initial: {Num(p.Value.initial)}, value: {Num(p.Value.initial)} }}")) + "];");
        html.AppendLine($"const xMin = {Num(xMin)}, xMax = {Num(xMax)}, samples = 500;");
        html.AppendLine("let currentData = [];");
        html.AppendLine(ChartSetup($"explorer-{explorerId}", "[{ label: 'f', data: currentData, borderColor: 'rgb(31, 119, 180)', fill: false, pointRadius: 0, borderWidth: 2 }]", xMin, xMax));
        html.AppendLine("""
function recompute() {
    const pts = [];
    for (let i = 0; i < samples; i++) {
        const x = xMin + (xMax - xMin) * i / (samples - 1);
        const v = {}; v[varName] = x;
        for (const p of params) v[p.name] = p.value;
        pts.push({ x: x, y: f(v) });
    }
    currentData = pts;
    chart.data.datasets[0].data = pts;
    chart.data.datasets[0].label = 'f(' + varName + ')' + params.map(p => ', ' + p.name + ' = ' + p.value.toFixed(2)).join('');
    chart.update('none');
}
function setParam(i, value) {
    params[i].value = value;
    document.getElementById('param-' + i).value = value;
    document.getElementById('value-' + i).textContent = value.toFixed(2);
    recompute();
}
params.forEach((p, i) => document.getElementById('param-' + i).addEventListener('input', e => setParam(i, parseFloat(e.target.value))));
let timer = null, direction = 1;
function step() {
    const sel = document.getElementById('animate-param');
    const i = parseInt(sel.value) || 0, p = params[i];
    if (!p) return;
    const speed = parseInt(document.getElementById('animation-speed').value) || 5;
    let value = p.value + direction * (p.max - p.min) * speed / 500;
    if (value >= p.max) { value = p.max; direction = -1; }
    if (value <= p.min) { value = p.min; direction = 1; }
    setParam(i, value);
}
if (document.getElementById('play-btn')) {
    document.getElementById('play-btn').addEventListener('click', () => { if (!timer) timer = setInterval(step, 40); });
    document.getElementById('pause-btn').addEventListener('click', () => { clearInterval(timer); timer = null; });
    document.getElementById('reset-btn').addEventListener('click', () => { clearInterval(timer); timer = null; direction = 1; params.forEach((p, i) => setParam(i, p.initial)); });
}
initializeChart();
recompute();
""");
        html.AppendLine("</script>");
        EndPage(html);
        return html.ToString();
    }

    /// <summary>
    /// Create a comparison of several named, coloured functions with check boxes, their intersection points and
    /// their sampled ranges.
    /// </summary>
    /// <remarks>
    /// Intersections are located in C#: a sign change of $f_i - f_j$ between two neighbouring samples is refined by
    /// bisection (60 halvings in <c>double</c>); a sign change at which $\lvert f_i - f_j\rvert$ does not become small
    /// (a pole) is discarded. Intersections that touch without a sign change between samples are not found.
    /// </remarks>
    public string CreateFunctionComparison(List<(Expression Function, string Name, string Color)> functions,
        VariableExpression variable, double xMin = -10, double xMax = 10,
        string title = "Function Comparison Tool")
    {
        ArgumentNullException.ThrowIfNull(functions);
        ArgumentNullException.ThrowIfNull(variable);
        CheckRange(xMin, xMax, nameof(xMax));
        var comparisonId = NewId();
        const int samples = 500;
        var xs = Grid(xMin, xMax, samples);
        var compiled = functions.Select(f => f.Function.Compile(variable)).ToArray();
        double Value(int i, double x) => Eval(() => compiled[i].Invoke(Rational.FromDouble(x)));
        var values = compiled.Select((_, i) => xs.Select(x => Value(i, x)).ToArray()).ToArray();

        var html = new StringBuilder();
        BeginPage(html, title, chart: true);
        html.AppendLine("<div class=\"function-list\">");
        html.AppendLine("<h3>Functions</h3>");
        for (int i = 0; i < functions.Count; i++)
        {
            var (func, name, color) = functions[i];
            html.AppendLine("<div class=\"function-item\">");
            html.AppendLine($"<input type=\"checkbox\" id=\"func-{i}\" checked>");
            html.AppendLine($"<label for=\"func-{i}\" style=\"color: {Html(SafeColor(color))}\">");
            html.AppendLine($"{Html(name)}: $$f_{{{i + 1}}}({Html(variable.Name)}) = {Html(_renderer.ToLatex(func))}$$");
            html.AppendLine("</label>");
            html.AppendLine("</div>");
        }
        html.AppendLine("</div>");
        html.AppendLine("<div class=\"plot-container\">");
        html.AppendLine($"<canvas id=\"comparison-{comparisonId}\" width=\"{_options.Width}\" height=\"{_options.Height}\"></canvas>");
        html.AppendLine("</div>");

        html.AppendLine("<div class=\"analysis-panel\">");
        html.AppendLine("<h3>Function Analysis</h3>");
        html.AppendLine("<div id=\"intersection-points\"><h4>Intersections</h4><ul>");
        int found = 0;
        for (int i = 0; i < functions.Count; i++)
        {
            for (int j = i + 1; j < functions.Count; j++)
            {
                foreach (var x in Intersections(xs, values[i], values[j], t => Value(i, t) - Value(j, t)))
                {
                    found++;
                    html.AppendLine($"<li>{Html(functions[i].Name)} = {Html(functions[j].Name)} at x ≈ {x.ToString("G6", CultureInfo.InvariantCulture)}, y ≈ {Value(i, x).ToString("G6", CultureInfo.InvariantCulture)}</li>");
                }
            }
        }

        if (found == 0)
        {
            html.AppendLine("<li>none in this range</li>");
        }

        html.AppendLine("</ul></div>");
        html.AppendLine("<div id=\"function-properties\"><h4>Sampled ranges</h4><ul>");
        for (int i = 0; i < functions.Count; i++)
        {
            var defined = values[i].Where(double.IsFinite).ToArray();
            html.AppendLine(defined.Length == 0
                ? $"<li>{Html(functions[i].Name)}: undefined on the samples</li>"
                : $"<li>{Html(functions[i].Name)}: y ∈ [{defined.Min().ToString("G6", CultureInfo.InvariantCulture)}, {defined.Max().ToString("G6", CultureInfo.InvariantCulture)}]</li>");
        }
        html.AppendLine("</ul></div>");
        html.AppendLine("</div>");
        html.AppendLine("</div>");

        html.AppendLine("<script>");
        var datasets = functions.Select((f, i) =>
            $"{{ label: {Str(f.Name)}, data: {PointsJson(xs.Zip(values[i]).ToList())}, borderColor: {Str(SafeColor(f.Color))}, fill: false, pointRadius: 0, borderWidth: 2 }}");
        html.AppendLine(ChartSetup($"comparison-{comparisonId}", "[" + string.Join(",", datasets) + "]", xMin, xMax));
        html.AppendLine($"const count = {functions.Count};");
        html.AppendLine("""
for (let i = 0; i < count; i++)
    document.getElementById('func-' + i).addEventListener('change', e => { chart.setDatasetVisibility(i, e.target.checked); chart.update(); });
initializeChart();
""");
        html.AppendLine("</script>");
        EndPage(html);
        return html.ToString();
    }

    // ---- helpers ----------------------------------------------------------------------------------------------------

    private bool IsDark => string.Equals(_options.Theme, "dark", StringComparison.OrdinalIgnoreCase);

    private static string NewId() => Guid.NewGuid().ToString("N")[..8];

    private static void CheckRange(double a, double b, string name)
    {
        if (!double.IsFinite(a) || !double.IsFinite(b) || !(a < b))
        {
            throw new ArgumentException("The range needs finite bounds with min < max.", name);
        }
    }

    private static string Html(string text) => WebUtility.HtmlEncode(text);
    private static string Str(string text) => JavaScriptTranslator.StringLiteral(text);
    private static string Num(double value) => JavaScriptTranslator.Number(value);
    private static string Inv(double value) => value.ToString("R", CultureInfo.InvariantCulture);

    /// <summary>Colours are inserted into a CSS attribute; anything but a plain colour token is replaced.</summary>
    private static string SafeColor(string color) =>
        !string.IsNullOrEmpty(color) && color.All(c => char.IsAsciiLetterOrDigit(c) || c is '#' or '(' or ')' or ',' or '.' or ' ' or '%')
            ? color : "black";

    private static double[] Grid(double a, double b, int n)
    {
        var xs = new double[n];
        for (int i = 0; i < n; i++)
        {
            xs[i] = a + (b - a) * i / (n - 1);
        }

        xs[n - 1] = b;
        return xs;
    }

    private static double Eval(Func<Rational> f)
    {
        try
        {
            var y = f().ToDouble();
            return double.IsFinite(y) ? y : double.NaN;
        }
        catch (Exception e) when (e is ArithmeticException or ArgumentException or InvalidOperationException or NotSupportedException)
        {
            return double.NaN;
        }
    }

    private static List<(double x, double y)> Sample(Expression function, VariableExpression variable, double a, double b, int n)
    {
        var f = function.Compile(variable);
        return Grid(a, b, n).Select(x => (x, Eval(() => f.Invoke(Rational.FromDouble(x))))).ToList();
    }

    private static string PointsJson(IReadOnlyList<(double x, double y)> points) =>
        "[" + string.Join(",", points.Select(p => $"{{\"x\":{Num(p.x)},\"y\":{Num(p.y)}}}")) + "]";

    internal static List<double> Intersections(double[] xs, double[] fi, double[] fj, Func<double, double> g)
    {
        var result = new List<double>();
        for (int k = 0; k < xs.Length; k++)
        {
            double dk = fi[k] - fj[k];
            if (!double.IsFinite(dk))
            {
                continue;
            }

            if (dk == 0) { result.Add(xs[k]); continue; }
            if (k + 1 >= xs.Length)
            {
                continue;
            }

            double dn = fi[k + 1] - fj[k + 1];
            if (!double.IsFinite(dn) || dn == 0 || Math.Sign(dk) == Math.Sign(dn))
            {
                continue;
            }

            double a = xs[k], b = xs[k + 1], ga = dk;
            for (int it = 0; it < 60 && b - a > 0; it++)
            {
                double m = 0.5 * (a + b);
                double gm = g(m);
                if (!double.IsFinite(gm)) { a = double.NaN; break; }
                if (gm == 0) { a = b = m; break; }
                if (Math.Sign(gm) == Math.Sign(ga)) { a = m; ga = gm; }
                else
                {
                    b = m;
                }
            }
            if (double.IsNaN(a))
            {
                continue;
            }

            double root = 0.5 * (a + b);
            if (Math.Abs(root) < 1e-12 * (xs[^1] - xs[0]))
            {
                root = 0;          // print a root at the origin as 0
            }

            double scale = 1 + Math.Max(Math.Abs(dk), Math.Abs(dn));
            if (Math.Abs(g(root)) <= 1e-6 * scale)
            {
                result.Add(root); // a pole changes sign without |g| becoming small
            }
        }
        return result;
    }

    private void BeginPage(StringBuilder html, string title, bool chart)
    {
        bool zoom = chart && (_options.EnableZoom || _options.EnablePan);
        var (bg, panel, text, border) = IsDark ? ("#121212", "#1e1e1e", "#e8e8e8", "#444") : ("#f5f5f5", "#ffffff", "#222222", "#dddddd");
        html.AppendLine("<!DOCTYPE html>");
        html.AppendLine("<html>");
        html.AppendLine("<head>");
        html.AppendLine("<meta charset=\"UTF-8\">");
        html.AppendLine("<meta name=\"viewport\" content=\"width=device-width, initial-scale=1.0\">");
        html.AppendLine($"<title>{Html(title)}</title>");
        html.AppendLine($"<script id=\"MathJax-script\" async src=\"{MathJax}\"></script>");
        if (chart)
        {
            html.AppendLine($"<script src=\"{ChartJs}\"></script>");
        }

        if (zoom)
        {
            html.AppendLine($"<script src=\"{HammerJs}\"></script>");
            html.AppendLine($"<script src=\"{ChartZoom}\"></script>");
        }
        if (!chart)
        {
            html.AppendLine($"<script src=\"{PlotlyJs}\"></script>");
        }

        html.AppendLine($$"""
<style>
    body { font-family: Arial, sans-serif; margin: 0; padding: 20px; background: {{bg}}; color: {{text}}; }
    .container { max-width: 1400px; margin: 0 auto; background: {{panel}}; padding: 30px; border-radius: 10px; }
    .expression-display, .function-display { text-align: center; margin: 20px 0; padding: 20px; border: 1px solid {{border}}; border-radius: 5px; }
    .controls-panel, .controls-3d { display: flex; gap: 20px; margin: 20px 0; flex-wrap: wrap; }
    .control-group { flex: 1; min-width: 200px; }
    .control-group label { display: block; margin-bottom: 5px; }
    .plot-container { text-align: center; margin: 30px 0; overflow-x: auto; }
    .plot-container canvas { border: 1px solid {{border}}; border-radius: 5px; max-width: 100%; }
    .plot3d-container { height: 600px; margin: 20px 0; }
    .info-panel, .analysis-panel, .parameter-controls, .animation-controls { margin-top: 20px; padding: 20px; border: 1px solid {{border}}; border-radius: 5px; }
    .parameter-slider { width: 100%; }
    .btn { padding: 10px 20px; margin: 5px; border: none; border-radius: 5px; cursor: pointer; font-size: 14px; }
    .btn-primary { background: #1f77b4; color: white; }
    .btn-secondary { background: #6c757d; color: white; }
    .note { font-style: italic; }
</style>
""");
        html.AppendLine("</head>");
        html.AppendLine("<body>");
        html.AppendLine("<div class=\"container\">");
        html.AppendLine($"<h1>{Html(title)}</h1>");
    }

    private static void EndPage(StringBuilder html)
    {
        html.AppendLine("</body>");
        html.AppendLine("</html>");
    }

    private string RangeControls(double xMin, double xMax, bool live) => $"""
<div class="controls-panel">
    <div class="control-group"><label for="x-min">x min:</label><input type="number" id="x-min" value="{Inv(xMin)}" step="0.1"></div>
    <div class="control-group"><label for="x-max">x max:</label><input type="number" id="x-max" value="{Inv(xMax)}" step="0.1"></div>
    <div class="control-group"><label for="resolution">Resolution:</label><input type="number" id="resolution" value="500" min="2" max="5000" step="100"{(live ? "" : " disabled")}></div>
    <div class="control-group"><label for="line-width">Line width:</label><input type="range" id="line-width" min="1" max="5" value="2" step="1"></div>
</div>
<div class="button-group">
    <button class="btn btn-primary" onclick="updatePlot()">Update Plot</button>
    <button class="btn btn-secondary" onclick="resetZoom()">Reset Zoom</button>
    {(_options.EnableExport ? "<button class=\"btn btn-secondary\" onclick=\"exportPlot()\">Export PNG</button>" : "")}
</div>
""";

    private static string InfoPanel(Expression function, bool live) => $"""
<div class="info-panel">
    <h3>Function Information</h3>
    <p><strong>Variables:</strong> {Html(string.Join(", ", function.GetVariables().Order(StringComparer.Ordinal)))}</p>
    <p><strong>Expression:</strong> {Html(function.ToString())}</p>
    <p><strong>Evaluation:</strong> {(live ? "re-sampled in the browser (double arithmetic) when the range changes" : "sampled in C# when the page was generated (no JavaScript translation); a new range only rescales the view")}</p>
    <div id="statistics-info"></div>
</div>
""";

    /// <summary>The Chart.js set-up shared by the 2D pages: defines <c>chart</c>, <c>initializeChart</c>, <c>resetZoom</c>, <c>exportPlot</c>.</summary>
    private string ChartSetup(string canvasId, string datasets, double xMin, double xMax)
    {
        string grid = IsDark ? "#444" : "#e0e0e0";
        string text = IsDark ? "#e8e8e8" : "#222";
        string position = _options.ShowAxes ? "'center'" : "undefined";
        string show = _options.ShowGrid ? "true" : "false";
        string pan = _options.EnablePan ? "true" : "false";
        string zoom = _options.EnableZoom ? "true" : "false";
        return $$"""
let chart;
function initializeChart() {
    const ctx = document.getElementById({{Str(canvasId)}}).getContext('2d');
    chart = new Chart(ctx, {
        type: 'line',
        data: { datasets: {{datasets}} },
        options: {
            responsive: false, animation: false, parsing: true,
            scales: {
                x: { type: 'linear', position: {{position}}, min: {{Num(xMin)}}, max: {{Num(xMax)}}, grid: { display: {{show}}, color: '{{grid}}' }, ticks: { color: '{{text}}' } },
                y: { type: 'linear', position: {{position}}, grid: { display: {{show}}, color: '{{grid}}' }, ticks: { color: '{{text}}' } }
            },
            interaction: { intersect: false, mode: 'nearest' },
            plugins: {
                legend: { position: 'top', labels: { color: '{{text}}' } },
                zoom: { pan: { enabled: {{pan}}, mode: 'xy' }, zoom: { wheel: { enabled: {{zoom}} }, pinch: { enabled: {{zoom}} }, mode: 'xy' } }
            }
        }
    });
}
function resetZoom() { if (chart && chart.resetZoom) chart.resetZoom(); }
function exportPlot() { const link = document.createElement('a'); link.download = 'plot.png'; link.href = chart.toBase64Image(); link.click(); }
""";
    }

    /// <summary>Releases the internal renderer.</summary>
    public void Dispose()
    {
        _renderer?.Dispose();
        GC.SuppressFinalize(this);
    }
}

/// <summary>
/// Options for interactive plotting features.
/// </summary>
public record InteractiveOptions
{
    /// <summary>Shared default options.</summary>
    public static readonly InteractiveOptions Default = new();

    /// <summary>Canvas width in pixels.</summary>
    public int Width { get; init; } = 800;
    /// <summary>Canvas height in pixels.</summary>
    public int Height { get; init; } = 600;
    /// <summary>Enables wheel and pinch zoom (Chart.js zoom plugin) in the 2D pages.</summary>
    public bool EnableZoom { get; init; } = true;
    /// <summary>Enables panning in the 2D pages.</summary>
    public bool EnablePan { get; init; } = true;
    /// <summary>Shows a grid.</summary>
    public bool ShowGrid { get; init; } = true;
    /// <summary>Draws the coordinate axes through the origin (otherwise at the edges of the plot).</summary>
    public bool ShowAxes { get; init; } = true;
    /// <summary>Adds an image export button to the generated page.</summary>
    public bool EnableExport { get; init; } = true;
    /// <summary>Adds the animation controls to the parameter explorer.</summary>
    public bool EnableAnimation { get; init; } = true;
    /// <summary>Colour theme, <c>light</c> (default) or <c>dark</c>.</summary>
    public string Theme { get; init; } = "light";
}
