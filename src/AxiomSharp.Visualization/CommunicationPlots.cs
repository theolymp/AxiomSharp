using System.Globalization;
using System.Security;
using System.Text;
using AxiomSharp.AlgebraicStructures;
using AxiomSharp.Statistics;

namespace AxiomSharp.Visualization;

/// <summary>Drawings for source coding, channel coding and modulation, as SVG.</summary>
public static class CommunicationPlots
{
    /// <summary>The largest number of leaves of a drawn code tree.</summary>
    public const int MaxLeaves = 256;

    /// <summary>The largest number of states of a drawn trellis.</summary>
    public const int MaxStates = 64;

    /// <summary>The largest number of steps of a drawn trellis.</summary>
    public const int MaxSteps = 100;

    /// <summary>The code tree of a Huffman code: probabilities in the nodes, code digits on the edges, symbols at the leaves.</summary>
    public static string Tree<T>(HuffmanCode<T> code) where T : notnull
    {
        ArgumentNullException.ThrowIfNull(code);
        int leaves = 0, depth = 0;
        Measure(code.Tree, 0);
        if (leaves > MaxLeaves)
        {
            throw new ArgumentException($"A drawn tree has at most {MaxLeaves} leaves.", nameof(code));
        }

        const double dx = 70, dy = 70, margin = 40;
        var (body, edges) = (new StringBuilder(), new StringBuilder());
        int next = 0;
        Draw(code.Tree, 0);
        body.Insert(0, edges); // below the nodes: an edge ends in the middle of its child
        return Document(2 * margin + Math.Max(0, leaves - 1) * dx, 2 * margin + depth * dy + 20, body);

        void Measure(CodeTree node, int level)
        {
            depth = Math.Max(depth, level);
            if (node.Children.Length == 0)
            {
                leaves++;
                return;
            }

            foreach (var child in node.Children)
            {
                Measure(child, level + 1);
            }
        }

        double Draw(CodeTree node, int level)
        {
            double y = margin + level * dy, x;
            if (node.Children.Length == 0)
            {
                x = margin + next++ * dx;
                var symbol = node.Symbol is int s ? code.Source.Symbols[s].ToString() ?? "" : "unused";
                Text(body, x, y + 30, symbol, "middle");
            }
            else
            {
                var children = new double[node.Children.Length];
                for (int i = 0; i < children.Length; i++)
                {
                    children[i] = Draw(node.Children[i], level + 1);
                }

                x = (children[0] + children[^1]) / 2;
                for (int i = 0; i < children.Length; i++)
                {
                    Line(edges, x, y, children[i], y + dy, "#555", 1.5, false);
                    bool outer = children[i] < x; // the digit stands on the outer side of its edge
                    Text(body, (x + children[i]) / 2 + (outer ? -5 : 5), y + dy / 2, i.ToString(CultureInfo.InvariantCulture), outer ? "end" : "start");
                }
            }

            body.Append(CultureInfo.InvariantCulture, $"<ellipse cx=\"{x:F1}\" cy=\"{y:F1}\" rx=\"22\" ry=\"12\" fill=\"#fff\" stroke=\"#1f77b4\"/>\n");
            Text(body, x, y + 4, node.Weight.ToString(), "middle");
            return x;
        }
    }

    /// <summary>
    /// The trellis of a decoding: all branches (solid for input $0$, dashed for input $1$), the surviving path into every
    /// state of the last step and the chosen path.
    /// </summary>
    public static string Trellis<T>(ConvolutionalCode code, TrellisDecoding<T> decoding)
    {
        ArgumentNullException.ThrowIfNull(code);
        ArgumentNullException.ThrowIfNull(decoding);
        int states = code.States, steps = decoding.Steps;
        if (states > MaxStates || steps > MaxSteps)
        {
            throw new ArgumentException($"A drawn trellis has at most {MaxStates} states and {MaxSteps} steps.", nameof(code));
        }

        const double dx = 80, dy = 55, left = 60, top = 30;
        var body = new StringBuilder();
        double X(int t) => left + t * dx;
        double Y(int s) => top + s * dy;
        var reached = new bool[states];
        reached[0] = true;
        for (int t = 0; t < steps; t++)
        {
            var next = new bool[states];
            for (int s = 0; s < states; s++)
            {
                for (int u = 0; reached[s] && u < 2; u++)
                {
                    var branch = code.Branch(s, u);
                    next[branch.To] = true;
                    Line(body, X(t), Y(s), X(t + 1), Y(branch.To), "#bbb", 1, u == 1);
                }
            }

            reached = next;
        }

        for (int end = 0; end < states; end++)
        {
            if (reached[end])
            {
                var path = decoding.Survivor(steps, end);
                for (int t = 0; t < steps; t++)
                {
                    Line(body, X(t), Y(path[t]), X(t + 1), Y(path[t + 1]), "#1f77b4", 1.5, path[t + 1] >> (code.Memory - 1) == 1);
                }
            }
        }

        for (int t = 0; t < steps; t++)
        {
            int from = decoding.States[t], to = decoding.States[t + 1];
            var branch = code.Branch(from, to >> (code.Memory - 1));
            Line(body, X(t), Y(from), X(t + 1), Y(to), "#d62728", 3.5, branch.Input == 1);
            Text(body, (X(t) + X(t + 1)) / 2, top - 12, string.Concat(branch.Output), "middle");
        }

        for (int t = 0; t <= steps; t++)
        {
            for (int s = 0; s < states; s++)
            {
                body.Append(CultureInfo.InvariantCulture, $"<circle cx=\"{X(t):F1}\" cy=\"{Y(s):F1}\" r=\"4\" fill=\"#333\"/>\n");
            }
        }

        for (int s = 0; s < states; s++)
        {
            // the most recent input is written first
            Text(body, left - 12, Y(s) + 4, Convert.ToString(s, 2).PadLeft(code.Memory, '0'), "end");
        }

        return Document(left + steps * dx + 30, top + (states - 1) * dy + 30, body);
    }

    /// <summary>
    /// A constellation with samples of the received values at a signal-to-noise ratio: white Gaussian noise of variance
    /// $N_0/2$ per dimension, drawn from a seeded generator.
    /// </summary>
    public static SvgPlot Scatter(Constellation constellation, SignalToNoise ratio, int samplesPerPoint = 100, int seed = 1)
    {
        ArgumentNullException.ThrowIfNull(constellation);
        ArgumentOutOfRangeException.ThrowIfNegative(samplesPerPoint);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(samplesPerPoint, 100_000 / constellation.Size);
        var context = EvaluationContext.Empty.WithDigits(20);
        double Number(Expression e) => e.Evaluate(context).ToDouble();
        double gamma = Number(ratio.Linear) * (ratio.IsPerBit
            ? constellation.BitsPerSymbol ?? throw new ArgumentException("A ratio per bit needs a power of two points.", nameof(ratio))
            : 1);
        double sigma = Math.Sqrt(Number(constellation.MeanEnergy) / (2 * gamma));
        var points = new List<PlotPoint>(constellation.Size);
        foreach (var p in constellation.Points)
        {
            points.Add(new PlotPoint(Number(p.I), Number(p.Q)));
        }

        double reach = points.Max(p => Math.Max(Math.Abs(p.X), Math.Abs(p.Y))) + 3 * Math.Max(sigma, 0.1);
        var bounds = new PlotRect(-reach, reach, -reach, reach);
        var random = new Random(seed);
        var noise = new List<Polyline>();
        double dot = reach / 300;
        foreach (var p in points)
        {
            for (int k = 0; k < samplesPerPoint; k++)
            {
                double radius = sigma * Math.Sqrt(-2 * Math.Log(1 - random.NextDouble()));
                double angle = 2 * Math.PI * random.NextDouble();
                double x = p.X + radius * Math.Cos(angle), y = p.Y + radius * Math.Sin(angle);
                noise.Add(new Polyline([new PlotPoint(x - dot, y), new PlotPoint(x + dot, y)]));
            }
        }

        double mark = reach / 40;
        var marks = new List<Polyline>();
        foreach (var p in points)
        {
            marks.Add(new Polyline([new PlotPoint(p.X - mark, p.Y), new PlotPoint(p.X + mark, p.Y)]));
            marks.Add(new Polyline([new PlotPoint(p.X, p.Y - mark), new PlotPoint(p.X, p.Y + mark)]));
        }

        var plot = new SvgPlot(520, 520) { Title = $"{constellation.Name}, {ratio}", XLabel = "I", YLabel = "Q", EqualAspect = true };
        plot.AddLines(noise, bounds, new SeriesStyle { Label = "received" });
        plot.AddLines(marks, bounds, new SeriesStyle { Label = "sent", Width = 3 });
        return plot;
    }

    /// <summary>
    /// Bit error rates over $E_b/N_0$ in decibels, on a logarithmic axis ($\log_{10}$ of the rate). For constellations
    /// without an exact formula the curve is the bound or approximation of <see cref="Constellation.BitErrorRate"/>.
    /// </summary>
    public static SvgPlot ErrorRates(IEnumerable<Constellation> constellations, int fromDecibels = 0, int toDecibels = 16)
    {
        ArgumentNullException.ThrowIfNull(constellations);
        if (toDecibels <= fromDecibels || toDecibels - fromDecibels > 100)
        {
            throw new ArgumentOutOfRangeException(nameof(toDecibels), toDecibels, "The range spans 1 to 100 decibels.");
        }

        var plot = new SvgPlot { Title = "Bit error rate", XLabel = "Eb/N0 in dB", YLabel = "log10 BER" };
        foreach (var constellation in constellations)
        {
            var points = ImmutableArray.CreateBuilder<PlotPoint>();
            var kind = ErrorRateKind.Unknown;
            for (int db = fromDecibels; db <= toDecibels; db++)
            {
                var rate = constellation.BitErrorRate(SignalToNoise.PerBitDecibels(db), 6);
                kind = rate.Kind;
                double value = rate.Value.ToDouble();
                if (value > 1e-12)
                {
                    points.Add(new PlotPoint(db, Math.Log10(value)));
                }
            }

            if (points.Count > 1)
            {
                var bounds = new PlotRect(fromDecibels, toDecibels, points.Min(p => p.Y), points.Max(p => p.Y));
                var label = kind == ErrorRateKind.Exact ? constellation.Name : $"{constellation.Name} ({(kind == ErrorRateKind.UpperBound ? "bound" : "approximation")})";
                plot.AddLines([new Polyline(points.ToImmutable())], bounds, new SeriesStyle { Label = label });
            }
        }

        return plot;
    }

    /// <summary>An eye diagram: all traces of two symbol periods on top of each other.</summary>
    public static SvgPlot Eye(EyeDiagram eye)
    {
        ArgumentNullException.ThrowIfNull(eye);
        var lines = new List<Polyline>(eye.Traces.Length);
        double low = double.PositiveInfinity, high = double.NegativeInfinity;
        foreach (var trace in eye.Traces)
        {
            var points = new PlotPoint[trace.Length];
            for (int s = 0; s < points.Length; s++)
            {
                points[s] = new PlotPoint((s - eye.SamplesPerSymbol) / (double)eye.SamplesPerSymbol, trace[s]);
                low = Math.Min(low, trace[s]);
                high = Math.Max(high, trace[s]);
            }

            lines.Add(new Polyline([.. points]));
        }

        var plot = new SvgPlot { Title = "Eye diagram", XLabel = "t / T", YLabel = "amplitude" };
        plot.AddLines(lines, new PlotRect(-1, 1, low, high), new SeriesStyle { Width = 1 });
        return plot;
    }

    private static void Line(StringBuilder svg, double x1, double y1, double x2, double y2, string color, double width, bool dashed)
        => svg.Append(CultureInfo.InvariantCulture, $"<line x1=\"{x1:F1}\" y1=\"{y1:F1}\" x2=\"{x2:F1}\" y2=\"{y2:F1}\" stroke=\"{color}\" stroke-width=\"{width}\"{(dashed ? " stroke-dasharray=\"6 4\"" : "")}/>\n");

    private static void Text(StringBuilder svg, double x, double y, string text, string anchor)
        => svg.Append(CultureInfo.InvariantCulture, $"<text x=\"{x:F1}\" y=\"{y:F1}\" text-anchor=\"{anchor}\">{SecurityElement.Escape(text)}</text>\n");

    private static string Document(double width, double height, StringBuilder body)
        => string.Create(CultureInfo.InvariantCulture, $"<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"{width:F0}\" height=\"{height:F0}\" viewBox=\"0 0 {width:F0} {height:F0}\" font-family=\"sans-serif\" font-size=\"11\">\n{body}</svg>\n");
}
