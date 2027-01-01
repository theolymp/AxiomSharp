namespace AxiomSharp.Earth;

/// <summary>A seismic station at a position of a plane map, in metres.</summary>
public sealed class SeismicStation
{
    private SeismicStation(Expression x, Expression y) => (X, Y) = (new(x), new(y));

    /// <summary>The first coordinate (east).</summary>
    public SiResult<Length> X { get; }

    /// <summary>The second coordinate (north).</summary>
    public SiResult<Length> Y { get; }

    /// <summary><c>SeismicStation.At(12.Kilometers(), 5.Kilometers())</c>.</summary>
    public static SeismicStation At(Si<Length> x, Si<Length> y) => new(x.Value.Simplify(), y.Value.Simplify());

    /// <inheritdoc/>
    public override string ToString() => $"({X.Value}, {Y.Value}) m";
}

/// <summary>What the observations say about the epicentre.</summary>
public enum EpicentreStatus
{
    /// <summary>The search did not come to a solution.</summary>
    NoSolution,

    /// <summary>Two places explain the observations equally well, as with stations on one straight line.</summary>
    Ambiguous,

    /// <summary>One place, with every observation met.</summary>
    Exact,

    /// <summary>The place with the least squared residuals.</summary>
    LeastSquares,
}

/// <summary>A possible epicentre.</summary>
/// <param name="X">The first coordinate.</param>
/// <param name="Y">The second coordinate.</param>
/// <param name="OriginTime">The time of the quake on the clock of the arrivals; null for a location from distances.</param>
/// <param name="Residuals">Observed minus modelled value per station in the given order: metres for distances, seconds for arrivals.</param>
public sealed record EpicentreSolution(SiResult<Length> X, SiResult<Length> Y, SiResult<Duration>? OriginTime, ImmutableArray<Expression> Residuals)
{
    /// <summary>A short text of the result.</summary>
    public override string ToString() => $"({X.Value}, {Y.Value})";
}

/// <summary>The result of a location.</summary>
/// <param name="Status">How much the observations determine.</param>
/// <param name="Solutions">One solution, two for <see cref="EpicentreStatus.Ambiguous"/>, none without a solution.</param>
/// <param name="Collinear">Whether all stations lie on one line; then a mirrored place fits as well as the found one.</param>
public sealed record EpicentreResult(EpicentreStatus Status, ImmutableArray<EpicentreSolution> Solutions, bool Collinear)
{
    /// <summary>A short text of the result.</summary>
    public override string ToString() => $"{Status}: {string.Join(" or ", Solutions)}";
}

/// <summary>Locating a quake in a plane with one wave speed. All values must be numbers.</summary>
public static class Epicentre
{
    private const int InputDigits = 60;

    /// <summary>The distance from the time between the P and the S wave, $d = \Delta t\, v_P v_S/(v_P - v_S)$.</summary>
    public static SiResult<Length> DistanceFromDelay(Si<Duration> sMinusP, Si<Speed> pSpeed, Si<Speed> sSpeed)
    {
        var delay = Inputs.NotNegative(sMinusP.Value, "delay of the S wave");
        var p = Inputs.Positive(pSpeed.Value, "P speed");
        var s = Inputs.Positive(sSpeed.Value, "S speed");
        var difference = Inputs.Positive(p - s, "difference of the P and the S speed");
        return new((delay * p * s / difference).Simplify());
    }

    /// <summary>
    /// The place from the distances to the stations. The differences of the circle equations are linear; consistent distances
    /// give the place exactly, others the least squared errors of the distances (a search over many starting points). On a
    /// straight line of stations there are two mirrored places.
    /// </summary>
    public static EpicentreResult FromDistances(params ReadOnlySpan<(SeismicStation Station, Si<Length> Distance)> observations)
    {
        var points = new (Rational X, Rational Y)[observations.Length];
        var d = new Rational[observations.Length];
        for (int i = 0; i < observations.Length; i++)
        {
            points[i] = Position(observations[i].Station);
            d[i] = EarthMath.Number(Inputs.NotNegative(observations[i].Distance.Value, "distance"), InputDigits, "distance");
        }

        return new LocationProblem(points, d, null, 30).Solve();
    }

    /// <summary>
    /// The place and the origin time from the arrival times of one wave. With three stations the circles give a quadratic
    /// equation and up to two exact places; more stations give one exact place for consistent data, else the least squared
    /// errors of the times.
    /// </summary>
    /// <param name="speed">The speed of the wave.</param>
    /// <param name="observations">Each station with the arrival time on a common clock.</param>
    public static EpicentreResult FromArrivals(Si<Speed> speed,
        params ReadOnlySpan<(SeismicStation Station, Si<Duration> Arrival)> observations)
    {
        var v = EarthMath.Number(Inputs.Positive(speed.Value, "speed"), InputDigits, "speed");
        var points = new (Rational X, Rational Y)[observations.Length];
        var t = new Rational[observations.Length];
        for (int i = 0; i < observations.Length; i++)
        {
            points[i] = Position(observations[i].Station);
            t[i] = EarthMath.Number(observations[i].Arrival.Value, InputDigits, "arrival time");
        }

        return new LocationProblem(points, t, v, 30).Solve();
    }

    private static (Rational, Rational) Position(SeismicStation station)
    {
        ArgumentNullException.ThrowIfNull(station);
        return (EarthMath.Number(station.X.Value, InputDigits, "coordinate"), EarthMath.Number(station.Y.Value, InputDigits, "coordinate"));
    }
}

// Everything is solved in coordinates P1 + lambda u + mu n, where u is a vector between two stations and n is u turned by a
// right angle: squared distances are L2 ((lambda - li)^2 + (mu - mi)^2) with rational li, mi.
internal sealed class LocationProblem
{
    private readonly (Rational L, Rational M)[] _s;
    private readonly Rational[] _observed;
    private readonly Rational? _speed;
    private readonly (Rational X, Rational Y) _origin;
    private readonly (Rational X, Rational Y) _u;
    private readonly Rational _l2;
    private readonly bool _collinear;
    private readonly int _digits;
    private readonly int _work;

    public LocationProblem((Rational X, Rational Y)[] points, Rational[] observed, Rational? speed, int digits)
    {
        (_observed, _speed, _digits, _work) = (observed, speed, digits, digits + 30);
        int needed = speed is null ? 2 : 3;
        if (points.Distinct().Count() < needed)
        {
            throw new ArgumentException($"At least {needed} stations at different places are needed.");
        }

        _origin = points[0];
        var other = points.First(p => p != points[0]);
        _u = (other.X - _origin.X, other.Y - _origin.Y);
        _l2 = _u.X * _u.X + _u.Y * _u.Y;
        _s = [.. points.Select(p => (((p.X - _origin.X) * _u.X + (p.Y - _origin.Y) * _u.Y) / _l2,
            ((p.Y - _origin.Y) * _u.X - (p.X - _origin.X) * _u.Y) / _l2))];
        _collinear = _s.All(s => s.M.IsZero);
    }

    public EpicentreResult Solve()
    {
        var exact = Closed();
        if (exact.Count > 0)
        {
            return new(exact.Count == 1 ? EpicentreStatus.Exact : EpicentreStatus.Ambiguous, [.. exact], _collinear);
        }

        return Fit();
    }

    // the linear equations from the differences with the first station, unknowns (lambda, mu, t0); mu drops out on a line
    private List<EpicentreSolution> Closed()
    {
        var rows = new List<Rational[]>();
        var (l1, m1) = _s[0];
        var v2 = _speed is { } v ? v * v : Rational.Zero;
        for (int i = 1; i < _s.Length; i++)
        {
            var (li, mi) = _s[i];
            var constant = li * li + mi * mi - l1 * l1 - m1 * m1;
            rows.Add(_speed is null
                ? [2 * _l2 * (li - l1), 2 * _l2 * (mi - m1), Rational.Zero, _l2 * constant - (_observed[i] * _observed[i] - _observed[0] * _observed[0])]
                : [2 * _l2 * (li - l1), 2 * _l2 * (mi - m1), -2 * v2 * (_observed[i] - _observed[0]),
                    _l2 * constant - v2 * (_observed[i] * _observed[i] - _observed[0] * _observed[0])]);
        }

        // unknowns that appear: lambda, mu unless collinear, t0 for arrivals
        int[] unknowns = _speed is null ? (_collinear ? [0] : [0, 1]) : (_collinear ? [0, 2] : [0, 1, 2]);
        var (pivots, consistent) = Reduce(rows, unknowns);
        if (!consistent)
        {
            return [];
        }

        var free = unknowns.Where(u => !pivots.ContainsKey(u)).ToArray();
        if (free.Length > 1 || (free.Length == 1 && (_speed is null || free[0] != 2)))
        {
            return [];
        }

        // every unknown as a + b t0
        (Rational A, Rational B) Of(int unknown) =>
            pivots.TryGetValue(unknown, out var row) ? (row[3], free.Length == 1 ? -row[2] : Rational.Zero)
            : unknown == 2 ? (Rational.Zero, Rational.One) : (Rational.Zero, Rational.Zero);

        var solutions = new List<EpicentreSolution>();
        var lambda = Of(0);
        var mu = _collinear ? default : Of(1);
        if (_speed is null)
        {
            var rest = _observed[0] * _observed[0] / _l2 - (lambda.A - l1) * (lambda.A - l1);
            if (_collinear)
            {
                if (rest.Sign < 0)
                {
                    return [];
                }

                var offset = Root(rest);
                solutions.Add(Solution(E(lambda.A), offset, null));
                if (!rest.IsZero)
                {
                    solutions.Add(Solution(E(lambda.A), (-offset).Simplify(), null));
                }
            }
            else if (((lambda.A - l1) * (lambda.A - l1) + (mu.A - m1) * (mu.A - m1)) * _l2 == _observed[0] * _observed[0])
            {
                solutions.Add(Solution(E(lambda.A), E(mu.A), null));
            }

            return solutions;
        }

        var times = free.Length == 0 ? [E(Of(2).A)] : Quadratic(lambda, mu, v2);
        var earliest = _observed.Min();
        foreach (var t0 in times)
        {
            if (t0.Evaluate(_work) > earliest + EarthMath.Tiny(_work - 10))
            {
                continue;
            }

            var l = (E(lambda.A) + E(lambda.B) * t0).Simplify();
            if (_collinear)
            {
                var rest = (E(v2 / _l2) * Squared(E(_observed[0]) - t0) - Squared(l - E(l1))).Simplify();
                var value = rest.Evaluate(_work);
                if (EarthMath.Negligible(value, _work - 10))
                {
                    solutions.Add(Solution(l, E(Rational.Zero), t0));
                }
                else if (value.Sign > 0)
                {
                    var offset = Fn.Sqrt(rest).Simplify();
                    solutions.Add(Solution(l, offset, t0));
                    solutions.Add(Solution(l, (-offset).Simplify(), t0));
                }
            }
            else
            {
                var m = (E(mu.A) + E(mu.B) * t0).Simplify();

                // with a fixed t0 the circle of the first station has not been used yet
                var circle = (E(_l2) * (Squared(l - E(l1)) + Squared(m - E(m1))) - E(v2) * Squared(E(_observed[0]) - t0)).Simplify();
                if (EarthMath.Negligible(circle.Evaluate(_work) / (1 + _l2), _work - 12))
                {
                    solutions.Add(Solution(l, m, t0));
                }
            }
        }

        return solutions.Count > 2 ? [] : solutions;
    }

    private static Expression E(Rational value) => EarthMath.Constant(value);

    private static Expression Squared(Expression value) => value * value;

    private static Expression Root(Rational value) => Fn.Sqrt(E(value)).Simplify();

    // L2 ((lambda - l1)^2 + (mu - m1)^2) = v^2 (t1 - t0)^2 as a quadratic in t0
    private List<Expression> Quadratic((Rational A, Rational B) lambda, (Rational A, Rational B) mu, Rational v2)
    {
        if (_collinear)
        {
            return [];
        }

        var (l1, m1) = _s[0];
        var t1 = _observed[0];
        var (a0, b0) = (lambda.A - l1, mu.A - m1);
        var a = _l2 * (lambda.B * lambda.B + mu.B * mu.B) - v2;
        var b = 2 * _l2 * (a0 * lambda.B + b0 * mu.B) + 2 * v2 * t1;
        var c = _l2 * (a0 * a0 + b0 * b0) - v2 * t1 * t1;
        if (a.IsZero)
        {
            return b.IsZero ? [] : [E(-c / b)];
        }

        var discriminant = b * b - 4 * a * c;
        if (discriminant.Sign < 0)
        {
            return [];
        }

        var root = Root(discriminant);
        List<Expression> roots = [((E(-b) - root) / E(2 * a)).Simplify()];
        if (!discriminant.IsZero)
        {
            roots.Add(((E(-b) + root) / E(2 * a)).Simplify());
        }

        return roots;
    }

    // reduced row echelon form over the rationals
    private static (Dictionary<int, Rational[]> Pivots, bool Consistent) Reduce(List<Rational[]> rows, int[] unknowns)
    {
        var pivots = new Dictionary<int, Rational[]>();
        var open = rows.Select(r => (Rational[])r.Clone()).ToList();
        foreach (var column in unknowns)
        {
            var pivot = open.Find(r => !r[column].IsZero);
            if (pivot is null)
            {
                continue;
            }

            open.Remove(pivot);
            var scale = pivot[column];
            for (int k = 0; k < 4; k++)
            {
                pivot[k] /= scale;
            }

            foreach (var row in open.Concat(pivots.Values))
            {
                var factor = row[column];
                for (int k = 0; k < 4 && !factor.IsZero; k++)
                {
                    row[k] -= factor * pivot[k];
                }
            }

            pivots[column] = pivot;
        }

        return (pivots, open.All(r => r[3].IsZero));
    }

    private (Rational X, Rational Y) Map(Rational l, Rational m) => (_origin.X + l * _u.X - m * _u.Y, _origin.Y + l * _u.Y + m * _u.X);

    private EpicentreSolution Solution(Expression lambda, Expression mu, Expression? origin)
    {
        var x = (E(_origin.X) + lambda * E(_u.X) - mu * E(_u.Y)).Simplify();
        var y = (E(_origin.Y) + lambda * E(_u.Y) + mu * E(_u.X)).Simplify();

        // exact solutions meet every observation
        ImmutableArray<Expression> residuals = [.. _s.Select(_ => E(Rational.Zero))];
        return new(new(x), new(y), origin is null ? null : new(origin), residuals);
    }

    // The sum of squares can have several minima. A search in doubles over many starts finds the lowest ones; only those
    // are then refined by Levenberg-Marquardt in rational arithmetic.
    private EpicentreResult Fit()
    {
        var scale = Math.Sqrt(_l2.ToDouble());
        double first = _speed is null ? 0 : _observed.Min().ToDouble();
        var search = new LocationSearch([.. _s.Select(s => (s.L.ToDouble(), s.M.ToDouble()))],
            [.. _observed.Select(o => _speed is { } w ? (o.ToDouble() - first) * w.ToDouble() / scale : o.ToDouble() / scale)],
            _speed is not null);

        var solutions = new List<EpicentreSolution>();
        bool mirrored = false;
        foreach (var (l, m) in search.Best())
        {
            // on a line of stations the line itself is left unchanged by every step
            bool onLine = _collinear && Math.Abs(m) < 1e-6;
            var (rl, rm) = (Rational.FromDouble(l), onLine ? Rational.Zero : Rational.FromDouble(_collinear ? Math.Abs(m) : m));
            Rational[] start = _speed is { } v
                ? [rl, rm, _observed.Min() + Rational.FromDouble(search.Origin(l, m) * scale) / v]
                : [rl, rm];
            if (Descend(start) is not var (p, _))
            {
                continue;
            }

            if (_collinear && !EarthMath.Negligible(p[1], _digits))
            {
                p[1] = Rational.Abs(p[1]);
                solutions = [Rounded(p), Rounded([p[0], -p[1], .. p.Skip(2)])];
                mirrored = true;
                break;
            }

            solutions.Add(Rounded(p));
            if (_collinear)
            {
                break;
            }
        }

        var status = solutions.Count == 0 ? EpicentreStatus.NoSolution
            : mirrored || solutions.Count > 1 ? EpicentreStatus.Ambiguous : EpicentreStatus.LeastSquares;
        return new(status, [.. solutions], _collinear);
    }

    private EpicentreSolution Rounded(Rational[] p)
    {
        var (x, y) = Map(p[0], p[1]);
        var residuals = Residuals(p).Select(r => EarthMath.Rounded(r, _digits)).ToImmutableArray();
        return new(new(EarthMath.Rounded(x, _digits)), new(EarthMath.Rounded(y, _digits)),
            _speed is null ? null : new(EarthMath.Rounded(p[2], _digits)), residuals);
    }

    private Rational Distance(Rational[] p, int i)
    {
        var (dl, dm) = (p[0] - _s[i].L, p[1] - _s[i].M);
        return EarthMath.Sqrt(EarthMath.R(_l2 * (dl * dl + dm * dm), _work), _work);
    }

    private Rational[] Residuals(Rational[] p) =>
        [.. _s.Select((_, i) => EarthMath.R(_speed is { } v ? _observed[i] - p[2] - Distance(p, i) / v : _observed[i] - Distance(p, i), _work))];

    private Rational Cost(Rational[] p) => EarthMath.R(Residuals(p).Aggregate(Rational.Zero, (a, r) => a + r * r), _work);

    private (Rational[] P, Rational Cost)? Descend(Rational[] p)
    {
        int n = p.Length;
        var damping = Rational.One / 1000;
        var cost = Cost(p);
        var small = EarthMath.Tiny(_digits + 3);
        for (int iteration = 0; iteration < 200; iteration++)
        {
            var residuals = Residuals(p);
            var jacobian = new Rational[_s.Length][];
            for (int i = 0; i < _s.Length; i++)
            {
                var distance = Distance(p, i);
                var row = new Rational[n];
                if (distance.IsZero)
                {
                    row[0] = row[1] = Rational.Zero;
                }
                else
                {
                    var scale = _l2 / distance / (_speed ?? Rational.One);
                    row[0] = EarthMath.R(-scale * (p[0] - _s[i].L), _work);
                    row[1] = EarthMath.R(-scale * (p[1] - _s[i].M), _work);
                }

                if (n == 3)
                {
                    row[2] = -Rational.One;
                }

                jacobian[i] = row;
            }

            var matrix = new List<Rational[]>();
            for (int r = 0; r < n; r++)
            {
                var line = new Rational[4];
                for (int c = 0; c < 3; c++)
                {
                    line[c] = c < n ? EarthMath.R(jacobian.Aggregate(Rational.Zero, (a, j) => a + j[r] * j[c]), _work) : Rational.Zero;
                }

                line[r] = EarthMath.R(line[r] * (1 + damping) + EarthMath.Tiny(_work - 5), _work);
                line[3] = EarthMath.R(-jacobian.Select((j, i) => j[r] * residuals[i]).Aggregate(Rational.Zero, (a, x) => a + x), _work);
                matrix.Add(line);
            }

            var (pivots, _) = Reduce(matrix, [.. Enumerable.Range(0, n)]);
            if (pivots.Count < n)
            {
                return null;
            }

            var next = p.Select((value, k) => EarthMath.R(value + pivots[k][3], _work)).ToArray();
            var size = Enumerable.Range(0, n).Max(k => Rational.Abs(pivots[k][3]));
            var nextCost = Cost(next);
            if (nextCost <= cost)
            {
                (p, cost, damping) = (next, nextCost, EarthMath.R(damping / 10, _work));
            }
            else
            {
                damping = damping * 10 + Rational.One / 1000;
            }

            if (size < small)
            {
                return (p, cost);
            }
        }

        return null;
    }
}
