namespace AxiomSharp.Physics;

/// <summary>
/// An aerofoil as the image of a circle under the Joukowsky map $\zeta = z + b^2/z$. The circle passes through $z = b$, which
/// becomes the sharp trailing edge, and the circulation is the one that leaves the edge smoothly (Kutta's condition).
/// </summary>
/// <remarks>
/// With the centre $(\mu_x, \mu_y)$, $\mu_x \le 0$, the radius is $a = \sqrt{(b - \mu_x)^2 + \mu_y^2}$; $\mu_x$ gives thickness,
/// $\mu_y$ camber. The counterclockwise circulation is $\Gamma = -4\pi U ((b - \mu_x)\sin\alpha + \mu_y\cos\alpha)$. The model is
/// frictionless: it has no drag, does not separate and therefore never stalls; it holds for small angles of attack only.
/// </remarks>
public sealed class JoukowskiAerofoil
{
    private readonly Expression _speed, _angle;
    private readonly Rational _b, _x, _y;

    /// <summary>The aerofoil in a stream of speed <paramref name="speed"/> at the angle of attack <paramref name="angle"/>.</summary>
    public JoukowskiAerofoil(Si<Speed> speed, Si<Angle> angle, Si<Length> parameter, Si<Length> centreX = default, Si<Length> centreY = default)
    {
        (_speed, _angle) = (speed.Value, angle.Value);
        _b = Number(parameter.Value, "parameter b");
        _x = Number(centreX.ValueOrNull ?? 0, "centre");
        _y = Number(centreY.ValueOrNull ?? 0, "centre");
        if (!_b.IsPositive)
        {
            throw new ArgumentOutOfRangeException(nameof(parameter), $"The parameter b must be positive, not {_b}.");
        }

        if (_x.IsPositive)
        {
            throw new ArgumentOutOfRangeException(nameof(centreX),
                $"The centre of the circle must not lie right of the origin ({_x} > 0): the point -b would be outside the circle.");
        }
    }

    private static Rational Number(Expression value, string what) =>
        value.Simplify() is ConstantExpression { IsApproximate: false } c ? c.Value
            : throw new ArgumentException($"The {what} must be an exact rational number, not {value}.");

    private static Expression C(Rational value) => Expression.Constant(value);

    /// <summary>The radius $a$ of the circle.</summary>
    public SiResult<Length> Radius => new(Expression.Sqrt(C(((_b - _x) * (_b - _x)) + (_y * _y))).Simplify());

    // a sin(alpha + beta), beta = asin(mu_y / a)
    private Expression Turned => ((Expression.Sin(_angle) * C(_b - _x)) + (Expression.Cos(_angle) * C(_y))).Simplify();

    /// <summary>The circulation, counterclockwise; negative for a wing that lifts upwards.</summary>
    public SiResult<Circulation> Circulation => new((C(-4) * Expression.Pi * _speed * Turned).Simplify());

    /// <summary>The lift per length $L' = -\rho U \Gamma = 4\pi\rho U^2 a \sin(\alpha+\beta)$, perpendicular to the stream.</summary>
    public SiResult<ForcePerLength> LiftPerLength(Si<FluidDensity> density) =>
        new((-(density.Value * _speed * Circulation.Value)).Simplify());

    /// <summary>The outline and the lines of flow as SVG, axes in metres. Drawn in floating point; no result is read from it.</summary>
    public string ToSvg(int lines = 17)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(lines, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(lines, 200);
        var (u, alpha) = (SvgCanvas.Number(_speed), SvgCanvas.Number(_angle));
        var (b, cx, cy) = (_b.ToDouble(), _x.ToDouble(), _y.ToDouble());
        var a = Math.Sqrt(((b - cx) * (b - cx)) + (cy * cy));
        var gamma = SvgCanvas.Number(Circulation.Value);
        TracedTerm[] terms =
        [
            new(FlowElement.Uniform, u, alpha, 0, 0, 0),
            new(FlowElement.Doublet, Math.Tau * u * a * a, 2 * alpha, cx, cy, 0),
            new(FlowElement.Vortex, gamma, 0, cx, cy, 0),
        ];
        (double, double) Map(double x, double y)
        {
            var k = b * b / ((x * x) + (y * y));
            return (x * (1 + k), y * (1 - k));
        }

        var outline = Enumerable.Range(0, 241)
            .Select(i => Map(cx + (a * Math.Cos(Math.Tau * i / 240)), cy + (a * Math.Sin(Math.Tau * i / 240)))).ToArray();
        var chord = outline.Max(p => p.Item1) - outline.Min(p => p.Item1);
        var (x0, x1, y0, y1) = (-chord, chord, -0.7 * chord, 0.7 * chord);
        var step = chord / 150;
        var svg = new SvgCanvas(x0, x1, y0, y1, 640, 480, square: true);
        for (var i = 0; i < lines; i++)
        {
            // seeds left of the window in the plane of the circle, where the map is almost the identity
            var line = new List<(double, double)>();
            var (x, y) = (1.1 * x0, y0 + ((y1 - y0) * (i + 0.5) / lines));
            for (var n = 0; n < 2000 && x < 1.1 * x1; n++)
            {
                (double, double) Unit(double px, double py)
                {
                    double vx = 0, vy = 0;
                    foreach (var t in terms)
                    {
                        var (p, q) = t.Velocity(px, py);
                        (vx, vy) = (vx + p, vy + q);
                    }

                    var length = Math.Sqrt((vx * vx) + (vy * vy));
                    return (vx / length, vy / length);
                }

                var (ax, ay) = Unit(x, y);
                var (bx, by) = Unit(x + (step * ax / 2), y + (step * ay / 2));
                (x, y) = (x + (step * bx), y + (step * by));
                if (!double.IsFinite(x) || !double.IsFinite(y) || (((x - cx) * (x - cx)) + ((y - cy) * (y - cy))) < a * a)
                {
                    break;
                }

                var (mx, my) = Map(x, y);
                if (mx >= x0 && mx <= x1 && my >= y0 && my <= y1)
                {
                    line.Add((mx, my));
                }
            }

            if (line.Count > 1)
            {
                svg.Polyline(line, SvgCanvas.Colour(0));
            }
        }

        svg.Polyline(outline, "#222");
        svg.XAxis(y0, x0, x1, "x in m");
        svg.YAxis(x0, y0, y1, "y in m");
        return svg.ToString();
    }

    /// <summary>The point of the surface that belongs to the angle <paramref name="theta"/> on the circle.</summary>
    public FlowPoint Surface(Si<Angle> theta)
    {
        var a = Radius.Value;
        var x = (C(_x) + (a * Expression.Cos(theta.Value))).Simplify();
        var y = (C(_y) + (a * Expression.Sin(theta.Value))).Simplify();
        var k = C(_b * _b) / ((x * x) + (y * y));
        return new(new((x * (C(1) + k)).Simplify()), new((y * (C(1) - k)).Simplify()));
    }

    /// <summary>The speed the flow leaves the trailing edge with: $U b |\cos(\alpha+\beta)| / a$, the limit of the quotient there.</summary>
    public SiResult<Speed> TrailingEdgeSpeed
    {
        get
        {
            var square = C(((_b - _x) * (_b - _x)) + (_y * _y));
            var cos = (Expression.Cos(_angle) * C(_b - _x)) - (Expression.Sin(_angle) * C(_y));
            return new((_speed * C(_b) * Fn.Abs(cos) / square).Simplify());
        }
    }

    /// <summary>
    /// The pressure coefficient on the surface at the circle angle <paramref name="theta"/>:
    /// $c_p = 1 - 4 (\sin(\theta-\alpha) + \sin(\alpha+\beta))^2 |z|^4 / |z^2 - b^2|^2$. At the trailing edge the quotient is
    /// $0/0$: use <see cref="TrailingEdgeSpeed"/> there.
    /// </summary>
    public Expression PressureCoefficient(Si<Angle> theta)
    {
        var a = Radius.Value;
        var t = theta.Value;
        var x = C(_x) + (a * Expression.Cos(t));
        var y = C(_y) + (a * Expression.Sin(t));
        var r2 = (x * x) + (y * y);
        var re = (x * x) - (y * y) - C(_b * _b);
        var im = C(2) * x * y;
        var speed = C(2) * (Expression.Sin(t - _angle) + (Turned / a));
        return (C(1) - (speed * speed * r2 * r2 / ((re * re) + (im * im)))).Simplify();
    }
}
