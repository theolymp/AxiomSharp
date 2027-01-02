using AxiomSharp.Visualization;

namespace AxiomSharp.Circuits;

/// <summary>
/// The Smith chart: the plane of the reflection coefficient $\Gamma = (z - 1)/(z + 1)$ with $z = Z/Z_0$. Lines of constant
/// resistance $r$ become circles with centre $r/(r+1)$ and radius $1/(r+1)$, lines of constant reactance $x$ arcs of circles
/// with centre $1 + j/x$ and radius $1/|x|$. Points are drawn in floating point.
/// </summary>
public sealed class SmithChart
{
    private const int Samples = 90;

    private static readonly double[] Resistances = [0, 0.2, 0.5, 1, 2, 5];

    private static readonly double[] Reactances = [0.2, 0.5, 1, 2, 5];

    private readonly double _reference;
    private readonly List<(ImmutableArray<PlotPoint> Points, SeriesStyle Style)> _paths = [];

    /// <summary>A chart normalised to <paramref name="reference"/>.</summary>
    public SmithChart(Si<ElectricResistance> reference) => _reference = Number(ScatteringParameters.Positive(reference));

    /// <summary>The title of the plot.</summary>
    public string Title { get; set; } = "Smith chart";

    private static double Number(Expression e)
    {
        var value = e.GetVariables().IsEmpty
            ? Real.FromExpression(e).ToDouble()
            : throw new InvalidOperationException($"A Smith chart needs numbers; {e} has letters.");
        return value;
    }

    private (double Re, double Im) Gamma(double r, double x)
    {
        double below = ((r + _reference) * (r + _reference)) + (x * x);
        return ((((r - _reference) * (r + _reference)) + (x * x)) / below, 2 * x * _reference / below);
    }

    private PlotPoint Point(double r, double x)
    {
        var (re, im) = Gamma(r, x);
        return new(re, im);
    }

    private (double R, double X) Read(ComplexImpedance z) =>
        z.IsOpen ? (double.PositiveInfinity, 0) : (Number(z.Value.Real), Number(z.Value.Imaginary));

    private SmithChart Add(IEnumerable<PlotPoint> points, string? label, string color)
    {
        _paths.Add(([.. points], new SeriesStyle { Color = color, Width = 2, Label = label }));
        return this;
    }

    private string NextColor() => ((string[])["#1f77b4", "#d62728", "#2ca02c", "#9467bd", "#ff7f0e"])[_paths.Count % 5];

    /// <summary>A path through impedances, for example a load over a list of frequencies.</summary>
    public SmithChart AddImpedances(IEnumerable<ComplexImpedance> impedances, string? label = null)
    {
        ArgumentNullException.ThrowIfNull(impedances);
        return Add(impedances.Select(Read).Select(z => double.IsInfinity(z.R) ? new PlotPoint(1, 0) : Point(z.R, z.X)), label, NextColor());
    }

    /// <summary>A path through the reflection coefficients at port 1 of each network (a frequency sweep).</summary>
    public SmithChart AddSweep(IEnumerable<ScatteringParameters> networks, string? label = null)
    {
        ArgumentNullException.ThrowIfNull(networks);
        return Add(networks.Select(n => n.S11).Select(s => new PlotPoint(Number(s.Real), Number(s.Imaginary))), label, NextColor());
    }

    /// <summary>The way from the load to the input of an L-section, one arc for each element.</summary>
    public SmithChart AddMatching(MatchingNetwork network, string? label = null)
    {
        ArgumentNullException.ThrowIfNull(network);
        var (r, x) = Read(network.Load);
        var color = NextColor();
        var omega = network.AngularFrequency;
        foreach (var element in network.Elements)
        {
            var series = element.Position == MatchingPosition.Series;
            var value = element.Capacitance is { } c
                ? series ? -1 / (omega * c) : omega * c
                : series ? omega * element.Inductance! : -1 / (omega * element.Inductance!);
            double add = Number(value.Simplify());
            var points = new PlotPoint[Samples + 1];
            double nr = r, nx = x;
            for (int i = 0; i <= Samples; i++)
            {
                double part = add * i / Samples;
                if (series)
                {
                    (nr, nx) = (r, x + part);
                }
                else
                {
                    double n = (r * r) + (x * x);
                    double g = r / n, s = (-x / n) + part, m = (g * g) + (s * s);
                    (nr, nx) = (g / m, -s / m);
                }

                points[i] = Point(nr, nx);
            }

            Add(points, label, color);
            label = null;
            (r, x) = (nr, nx);
        }

        return this;
    }

    /// <summary>A circle in the reflection plane, such as a stability circle.</summary>
    public SmithChart AddCircle(StabilityCircle circle, string? label = null)
    {
        ArgumentNullException.ThrowIfNull(circle);
        return Add(Arc(Number(circle.Center.Real), Number(circle.Center.Imaginary), Number(circle.Radius), 0, 2 * Math.PI), label, NextColor());
    }

    private static IEnumerable<PlotPoint> Arc(double x, double y, double radius, double from, double to) =>
        Enumerable.Range(0, Samples + 1).Select(i => from + ((to - from) * i / Samples))
            .Select(a => new PlotPoint(x + (radius * Math.Cos(a)), y + (radius * Math.Sin(a))));

    /// <summary>The plot with grid and paths.</summary>
    public SvgPlot ToPlot()
    {
        var bounds = new PlotRect(-1.1, 1.1, -1.1, 1.1);
        var plot = new SvgPlot(640, 640) { Title = Title, XLabel = "Re Γ", YLabel = "Im Γ", EqualAspect = true, ShowGrid = false };
        plot.XRange = (bounds.XMin, bounds.XMax);
        plot.YRange = (bounds.YMin, bounds.YMax);
        var grid = new SeriesStyle { Color = "#bbbbbb", Width = 1 };
        var lines = new List<Polyline> { new([new(-1, 0), new(1, 0)]) };
        foreach (double r in Resistances)
        {
            double c = r / (r + 1);
            lines.Add(new([.. Arc(c, 0, 1 - c, 0, 2 * Math.PI)]));
        }

        foreach (double x in Reactances)
        {
            // z = r + jx for r from 0 upwards stays inside the unit circle
            var upper = Enumerable.Range(0, Samples + 1).Select(i => (double)i / Samples)
                .Select(t => t < 1 ? Point(_reference * t / (1 - t), _reference * x) : new PlotPoint(1, 0)).ToImmutableArray();
            lines.Add(new(upper));
            lines.Add(new([.. upper.Select(p => new PlotPoint(p.X, -p.Y))]));
        }

        plot.AddLines(lines, bounds, grid);
        foreach (var (points, style) in _paths)
        {
            plot.AddLines([new Polyline(points)], bounds, style);
        }

        return plot;
    }

    /// <summary>The chart as an SVG document.</summary>
    public string ToSvg() => ToPlot().ToSvg();
}
