using AxiomSharp.Core.Compilation;

namespace AxiomSharp.Visualization;

/// <summary>Kind of a detected break of a sampled curve.</summary>
public enum DiscontinuityKind
{
    /// <summary>The values grow without bound on approach (vertical asymptote of a graph), e.g. $1/x$ at $0$.</summary>
    Pole,
    /// <summary>Finite one-sided limits that differ, e.g. $\lfloor x \rfloor$ at an integer.</summary>
    Jump,
    /// <summary>A single undefined sample with equal one-sided limits (a hole), e.g. $\sin(x)/x$ at $0$; the curve is not split.</summary>
    Removable,
    /// <summary>The curve is undefined at the sample and the neighbourhood gives no further information (domain boundary).</summary>
    Undefined,
}

/// <summary>A break of a sampled curve at parameter (for graphs: abscissa) <paramref name="Position"/>.</summary>
/// <param name="Position">Parameter value where the curve breaks (accurate to the floating-point resolution).</param>
/// <param name="Kind">Pole, jump, hole or undefined sample.</param>
/// <param name="Left">Last curve point before the break (non-finite if unknown).</param>
/// <param name="Right">First curve point after the break (non-finite if unknown).</param>
public readonly record struct Discontinuity(double Position, DiscontinuityKind Kind, PlotPoint Left, PlotPoint Right);

/// <summary>How <see cref="CurveSampler"/> computes the values of a curve.</summary>
public enum CurveEvaluation
{
    /// <summary>
    /// Compiled <see cref="double"/> arithmetic with a running rounding error bound (the default): where the bound
    /// exceeds about $10^{-12}$ relative ($10^{-9}$ for values beyond $10^3$), e.g. by cancellation or next to a pole, that
    /// point is computed exactly. Functions without a compiled form (user functions, an unbound further variable) are
    /// computed exactly throughout.
    /// </summary>
    Compiled,

    /// <summary>
    /// Every value is computed by Core's exact evaluator at the exact rational value of the parameter, with the digits of
    /// the <see cref="EvaluationContext"/>. Much slower. The work per point is bounded: where an exponential, a power,
    /// <c>sinh</c> or <c>cosh</c> would exceed about $e^{5000}$, or the argument of <c>gamma</c> or <c>factorial</c> 1000,
    /// as for $e^{1/\tan x}$ next to 0, the curve has a gap.
    /// </summary>
    Exact,
}

/// <summary>Options of <see cref="CurveSampler"/>.</summary>
public sealed record SamplingOptions
{
    /// <summary>Default options (400 points).</summary>
    public static readonly SamplingOptions Default = new();

    /// <summary>How the values are computed (default: <see cref="CurveEvaluation.Compiled"/>).</summary>
    public CurveEvaluation Evaluation { get; init; }

    /// <summary>Number of equidistant parameter samples (at least 2).</summary>
    public int Points { get; init; } = 400;

    /// <summary>
    /// Jump threshold $J$ as a fraction of the view: consecutive points with a normalized distance above $J$ are checked
    /// for a discontinuity by bisection.
    /// </summary>
    public double JumpFraction { get; init; } = 0.25;

    /// <summary>Maximal number of bisection steps when a suspected break is refined.</summary>
    public int MaxRefinements { get; init; } = 60;

    /// <summary>
    /// A break whose remaining gap after refinement exceeds this many view heights is a pole, otherwise a jump.
    /// </summary>
    public double PoleRatio { get; init; } = 1000;

    /// <summary>Quantile $q$ used by <see cref="CurveSampler.AutoRange"/> to ignore outliers (values near poles).</summary>
    public double OutlierQuantile { get; init; } = 0.05;

    /// <summary>Fixed $x$ view range (graphs: defaults to the sampling interval; curves: automatic).</summary>
    public (double Min, double Max)? XRange { get; init; }

    /// <summary>Fixed $y$ view range (default: automatic, see <see cref="CurveSampler.AutoRange"/>).</summary>
    public (double Min, double Max)? YRange { get; init; }
}

/// <summary>A sampled curve, split into continuous branches.</summary>
/// <param name="Branches">The branches clipped to the view rectangle (<see cref="View"/>).</param>
/// <param name="Unclipped">The branches before clipping (including the refined points next to a break, which can be huge near a pole).</param>
/// <param name="Discontinuities">Detected breaks in parameter order.</param>
/// <param name="View">The view rectangle.</param>
/// <param name="SampleCount">Number of equidistant samples.</param>
/// <param name="DefinedCount">Number of samples where the curve is defined.</param>
public sealed partial record SampledCurve(ImmutableArray<Polyline> Branches, ImmutableArray<Polyline> Unclipped,
    ImmutableArray<Discontinuity> Discontinuities, PlotRect View, int SampleCount, int DefinedCount)
{
    /// <summary>The $x$ range of the view.</summary>
    public (double Min, double Max) XRange => (View.XMin, View.XMax);

    /// <summary>The $y$ range of the view.</summary>
    public (double Min, double Max) YRange => (View.YMin, View.YMax);

    /// <summary>The positions of the poles (vertical asymptotes of a graph).</summary>
    public ImmutableArray<double> Poles => [.. Discontinuities.Where(d => d.Kind == DiscontinuityKind.Pole).Select(d => d.Position)];
}

/// <summary>
/// Samples function graphs $y = f(x)$, parametric curves $(x(t), y(t))$ and polar curves $r = r(\varphi)$ and splits them
/// at poles, jumps and undefined points. Values are <see cref="double"/> (plotting is inherently floating-point);
/// <see cref="SamplingOptions.Evaluation"/> chooses between compiled and exact computation.
/// </summary>
/// <remarks>
/// Two consecutive samples $P_i$, $P_{i+1}$ are compared with the view-normalized distance
/// $d(P, Q) = \max\bigl(|Q_x - P_x|/w,\ |Q_y - P_y|/h\bigr)$ ($w$, $h$ the width and height of the view).
/// When $d > J$ the parameter interval is bisected, keeping the half with the larger distance. If the distance drops below
/// $J/2$ the curve is continuous there (only steep); if the interval shrinks to the floating-point resolution while the
/// gap remains, there is a break: a <see cref="DiscontinuityKind.Pole"/> when the gap exceeds
/// <see cref="SamplingOptions.PoleRatio"/> view sizes, a <see cref="DiscontinuityKind.Jump"/> otherwise.
/// </remarks>
public static class CurveSampler
{
    /// <summary>Samples the graph of $y = f(x)$ on $[x_{\min}, x_{\max}]$.</summary>
    public static SampledCurve SampleFunction(Expression function, VariableExpression variable, double xMin, double xMax,
        SamplingOptions? options = null, EvaluationContext? context = null)
    {
        options ??= SamplingOptions.Default;
        var f = Compile(function, variable, options, context);
        Steps.Add($"Sample y = f({variable.Name}) at {options.Points} points on [{xMin:G6}, {xMax:G6}]", function);
        return Sample(t => new PlotPoint(t, f(t)), xMin, xMax, options with { XRange = options.XRange ?? (xMin, xMax) });
    }

    /// <summary>Samples the parametric curve $(x(t), y(t))$, $t \in [t_{\min}, t_{\max}]$.</summary>
    public static SampledCurve SampleParametric(Expression x, Expression y, VariableExpression parameter, double tMin, double tMax,
        SamplingOptions? options = null, EvaluationContext? context = null)
    {
        options ??= SamplingOptions.Default;
        var fx = Compile(x, parameter, options, context);
        var fy = Compile(y, parameter, options, context);
        Steps.Add($"Sample the parametric curve at {options.Points} values of {parameter.Name} in [{tMin:G6}, {tMax:G6}]");
        return Sample(t => new PlotPoint(fx(t), fy(t)), tMin, tMax, options);
    }

    /// <summary>
    /// Samples the polar curve $r = r(\varphi)$, $\varphi \in [\varphi_{\min}, \varphi_{\max}]$, as the parametric curve
    /// $x = r(\varphi)\cos\varphi$, $y = r(\varphi)\sin\varphi$ (negative $r$ is drawn opposite to the direction $\varphi$).
    /// </summary>
    public static SampledCurve SamplePolar(Expression radius, VariableExpression angle, double phiMin, double phiMax,
        SamplingOptions? options = null, EvaluationContext? context = null)
    {
        options ??= SamplingOptions.Default;
        var r = Compile(radius, angle, options, context);
        Steps.AddFormula("Polar to Cartesian coordinates", @"x = r(\varphi)\cos\varphi, \quad y = r(\varphi)\sin\varphi");
        return Sample(phi => { var rr = r(phi); return new PlotPoint(rr * Math.Cos(phi), rr * Math.Sin(phi)); }, phiMin, phiMax, options);
    }

    /// <summary>
    /// Robust automatic range of sampled values: with the empirical quantiles $q_l$, $q_h$ of order $q$ and $1 - q$, the
    /// range is $[\min, \max]$ unless $\max - \min &gt; 5\,(q_h - q_l)$ (outliers such as values next to a pole); then it is
    /// $[q_l - \tfrac12(q_h - q_l),\ q_h + \tfrac12(q_h - q_l)]$ intersected with $[\min, \max]$. A constant sample $c$
    /// gives $[c - 1, c + 1]$; values that differ only by rounding ($\max - \min \le 10^{-11} \max(|\min|, |\max|)$) count as
    /// constant.
    /// </summary>
    public static (double Min, double Max) AutoRange(IEnumerable<double> values, double quantile = 0.05)
    {
        var v = values.Where(double.IsFinite).Order().ToArray();
        if (v.Length == 0)
        {
            return (-1, 1);
        }

        double lo = v[0], hi = v[^1];
        double ql = v[(int)Math.Floor(quantile * (v.Length - 1))];
        double qh = v[(int)Math.Ceiling((1 - quantile) * (v.Length - 1))];
        if (qh > ql && hi - lo > 5 * (qh - ql))
        {
            var pad = (qh - ql) / 2;
            (lo, hi) = (Math.Max(lo, ql - pad), Math.Min(hi, qh + pad));
        }
        return hi - lo <= 1e-11 * Math.Max(Math.Abs(lo), Math.Abs(hi)) ? (lo - 1, hi + 1) : (lo, hi);
    }

    private static Func<double, double> Compile(Expression e, VariableExpression v, SamplingOptions options, EvaluationContext? context)
    {
        if (!Enum.IsDefined(options.Evaluation))
        {
            throw new ArgumentOutOfRangeException(nameof(options), options.Evaluation, "Unknown curve evaluation.");
        }

        var exact = Exact(e, v, context);
        if (options.Evaluation == CurveEvaluation.Exact || GuardedDouble.TryCompile(e, v, context ?? EvaluationContext.Empty) is not { } compiled)
        {
            return exact;
        }

        return t => compiled.TryEvaluate(t, out var value) ? value : exact(t);
    }

    private static Func<double, double> Exact(Expression e, VariableExpression v, EvaluationContext? context)
    {
        var exact = e.Compile(context ?? EvaluationContext.Empty, v.Name);   // reports an unbound variable
        var tooLarge = TooLarge(e, v, context);
        return t =>
        {
            try
            {
                if (tooLarge?.Invoke(PlotGeometry.ExactRational(t)) == true)
                {
                    return double.NaN;   // the exact value would be astronomically large: a gap, not a guess
                }

                var value = exact.Invoke(PlotGeometry.ExactRational(t)).ToDouble();
                return double.IsFinite(value) ? value : double.NaN;
            }
            catch (Exception ex) when (ex is ArithmeticException or ArgumentException or InvalidOperationException or NotSupportedException or OverflowException)
            {
                return double.NaN;   // outside the domain (division by zero, logarithm of a negative number, ...)
            }
        };
    }

    // e^5000 has some 7200 bits, milliseconds per value; no double comes near it
    private const int MaxLogarithm = 5000, MaxFactorial = 1000;

    // whether computing e at the point means a number beyond these bounds; inner parts are asked first, so that every
    // value computed here is itself within them. Null if e has no such part.
    private static Func<Rational, bool>? TooLarge(Expression e, VariableExpression v, EvaluationContext? context)
    {
        var checks = e.GetChildren().Select(c => TooLarge(c, v, context)).OfType<Func<Rational, bool>>().ToList();

        Func<Rational, double> Value(Expression part)
        {
            var compiled = part.Compile(context ?? EvaluationContext.Empty, v.Name);
            return t => Math.Abs(compiled.Invoke(t).ToDouble());
        }

        switch (e)
        {
            case FunctionExpression { FunctionName: "exp" } f:
                var exponent = f.Argument.Compile(context ?? EvaluationContext.Empty, v.Name);
                checks.Add(t => exponent.Invoke(t).ToDouble() > MaxLogarithm);
                break;
            case FunctionExpression { FunctionName: "sinh" or "cosh" } f:
                var size = Value(f.Argument);
                checks.Add(t => size(t) > MaxLogarithm);
                break;
            case FunctionExpression { FunctionName: "gamma" or "factorial" } f:
                var n = Value(f.Argument);
                checks.Add(t => n(t) > MaxFactorial);
                break;
            case PowerExpression p:
                var (b, x) = (Value(p.Base), Value(p.Exponent));
                checks.Add(t => b(t) is > 0 and var size && x(t) * Math.Abs(Math.Log(size)) > MaxLogarithm);
                break;
        }

        return checks.Count == 0 ? null : t => checks.Any(check => check(t));
    }

    private static SampledCurve Sample(Func<double, PlotPoint> curve, double t0, double t1, SamplingOptions o)
    {
        if (o.Points < 2)
        {
            throw new ArgumentOutOfRangeException(nameof(o), "At least two samples are needed.");
        }

        if (!(t1 > t0))
        {
            throw new ArgumentException("The parameter interval must satisfy min < max.");
        }

        int n = o.Points;
        var ts = new double[n];
        var pts = new PlotPoint[n];
        for (int i = 0; i < n; i++)
        {
            ts[i] = i == n - 1 ? t1 : t0 + i * (t1 - t0) / (n - 1);
            pts[i] = curve(ts[i]);
        }

        var xr = o.XRange ?? AutoRange(pts.Select(p => p.X), o.OutlierQuantile);
        var yr = o.YRange ?? AutoRange(pts.Where(p => p.IsFinite).Select(p => p.Y), o.OutlierQuantile);
        var view = new PlotRect(xr.Min, xr.Max, yr.Min, yr.Max);
        double w = xr.Max > xr.Min ? xr.Max - xr.Min : 1, h = yr.Max > yr.Min ? yr.Max - yr.Min : 1;
        double Dist(PlotPoint p, PlotPoint q) => Math.Max(Math.Abs(q.X - p.X) / w, Math.Abs(q.Y - p.Y) / h);

        double cx = (xr.Min + xr.Max) / 2, cy = (yr.Min + yr.Max) / 2;
        double Outside(PlotPoint p) => Math.Max(Math.Abs(p.X - cx) / w, Math.Abs(p.Y - cy) / h);
        double J = o.JumpFraction;

        // poles of even order (1/x^2) do not change sign: look for local maxima of the distance from the view
        // that lie far outside and locate them by ternary search
        var forced = new Dictionary<int, Discontinuity>();   // break between sample k-1 and k
        for (int i = 1; i < n - 1; i++)
        {
            if (!pts[i - 1].IsFinite || !pts[i].IsFinite || !pts[i + 1].IsFinite)
            {
                continue;
            }

            double oi = Outside(pts[i]);
            if (oi <= 2 || oi < Outside(pts[i - 1]) || oi < Outside(pts[i + 1]))
            {
                continue;
            }

            double a = ts[i - 1], b = ts[i + 1];
            for (int k = 0; k < 200 && b - a > 0; k++)
            {
                double m1 = a + (b - a) / 3, m2 = b - (b - a) / 3;
                if (m1 <= a || m2 >= b || m1 >= m2)
                {
                    break;
                }

                var p1 = curve(m1); var p2 = curve(m2);
                double o1 = p1.IsFinite ? Outside(p1) : double.PositiveInfinity;
                double o2 = p2.IsFinite ? Outside(p2) : double.PositiveInfinity;
                if (o1 < o2)
                {
                    a = m1;
                }
                else
                {
                    b = m2;
                }
            }
            var pl = curve(a); var pr = curve(b);
            double peak = Math.Max(pl.IsFinite ? Outside(pl) : double.PositiveInfinity, pr.IsFinite ? Outside(pr) : double.PositiveInfinity);
            if (peak > o.PoleRatio)
            {
                var pos = a + (b - a) / 2;
                forced[pos < ts[i] ? i : i + 1] = new Discontinuity(pos, DiscontinuityKind.Pole, pl, pr);
            }
        }

        var branches = new List<Polyline>();
        var disc = new List<Discontinuity>();
        var current = new List<PlotPoint>();
        void Flush()
        {
            if (current.Count > 0)
            {
                branches.Add(new Polyline([.. current]));
            }

            current.Clear();
        }
        void Break(Discontinuity d)
        {
            if (d.Left.IsFinite && current.Count > 0)
            {
                current.Add(d.Left);
            }

            Flush();
            if (d.Right.IsFinite && d.Kind is DiscontinuityKind.Pole or DiscontinuityKind.Jump)
            {
                current.Add(d.Right);
            }

            disc.Add(d);
            Report(d);
        }

        int defined = 0;
        for (int i = 0; i < n; i++)
        {
            var p = pts[i];
            if (!p.IsFinite)
            {
                // probe closely on both sides of the undefined sample
                var probe = (t1 - t0) / (n - 1) * 1e-6;
                var left = i > 0 ? curve(ts[i] - probe) : new PlotPoint(double.NaN, double.NaN);
                var right = i < n - 1 ? curve(ts[i] + probe) : new PlotPoint(double.NaN, double.NaN);
                if (left.IsFinite && right.IsFinite && Outside(left) < 10 && Outside(right) < 10 && Dist(left, right) < J / 2)
                {
                    disc.Add(new Discontinuity(ts[i], DiscontinuityKind.Removable, left, right));
                    Report(disc[^1]);
                    continue;       // a hole: keep the branch connected
                }
                bool pole = (left.IsFinite && Outside(left) > o.PoleRatio) || (right.IsFinite && Outside(right) > o.PoleRatio);
                if (i > 0 && i < n - 1 && pts[i - 1].IsFinite)   // report a run of undefined samples once
                {
                    Break(new Discontinuity(ts[i], pole ? DiscontinuityKind.Pole : DiscontinuityKind.Undefined, left, right));
                }
                else
                {
                    Flush();
                }

                continue;
            }

            defined++;
            if (current.Count > 0 && i > 0 && pts[i - 1].IsFinite)
            {
                if (forced.TryGetValue(i, out var f))
                {
                    Break(f);
                }
                else if (Dist(pts[i - 1], p) > J && Refine(curve, ts[i - 1], ts[i], pts[i - 1], p, Dist, Outside, o) is { } found)
                {
                    Break(found);
                }
            }
            current.Add(p);
        }
        Flush();

        var unclipped = branches.Where(b => b.Count > 0).ToImmutableArray();
        var clipped = unclipped.SelectMany(b => PlotGeometry.Clip(b, view)).ToImmutableArray();
        return new SampledCurve(clipped, unclipped, [.. disc], view, n, defined);
    }

    private static Discontinuity? Refine(Func<double, PlotPoint> curve, double a, double b, PlotPoint pa, PlotPoint pb,
        Func<PlotPoint, PlotPoint, double> dist, Func<PlotPoint, double> outside, SamplingOptions o)
    {
        for (int k = 0; k < o.MaxRefinements; k++)
        {
            var m = a + (b - a) / 2;
            if (m <= a || m >= b)
            {
                break;                 // floating-point resolution reached
            }

            var pm = curve(m);
            if (!pm.IsFinite)
            {
                return new Discontinuity(m, Math.Max(outside(pa), outside(pb)) > o.PoleRatio ? DiscontinuityKind.Pole : DiscontinuityKind.Undefined, pa, pb);
            }

            if (dist(pa, pm) >= dist(pm, pb)) { b = m; pb = pm; } else { a = m; pa = pm; }
            if (dist(pa, pb) < o.JumpFraction / 2)
            {
                return null;    // continuous, only steep
            }
        }
        var gap = dist(pa, pb);
        if (gap < o.JumpFraction / 2)
        {
            return null;
        }

        return new Discontinuity(a + (b - a) / 2, gap > o.PoleRatio ? DiscontinuityKind.Pole : DiscontinuityKind.Jump, pa, pb);
    }

    private static void Report(Discontinuity d)
    {
        if (!Steps.IsRecording)
        {
            return;
        }

        Steps.Add(d.Kind switch
        {
            DiscontinuityKind.Pole => $"Pole (vertical asymptote) near {d.Position:G10}: split the curve",
            DiscontinuityKind.Jump => $"Jump near {d.Position:G10} from {d.Left.Y:G6} to {d.Right.Y:G6}: split the curve",
            DiscontinuityKind.Removable => $"Removable gap at {d.Position:G10}: undefined point, the curve continues",
            _ => $"Undefined at {d.Position:G10}: split the curve",
        }, rule: "discontinuity detection");
    }
}
