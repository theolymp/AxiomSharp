namespace AxiomSharp.Earth;

/// <summary>One point known in two datums.</summary>
/// <param name="Source">Its position in the source datum.</param>
/// <param name="Target">Its position in the target datum.</param>
public sealed record CommonPoint(Position Source, Position Target);

/// <summary>The difference between the given target position and the fitted one, in earth-centred coordinates.</summary>
/// <param name="X">Along $x$.</param>
/// <param name="Y">Along $y$.</param>
/// <param name="Z">Along $z$.</param>
public sealed record ShiftResidual(SiResult<Length> X, SiResult<Length> Y, SiResult<Length> Z);

/// <summary>
/// Helmert parameters estimated from points known in two datums by least squares. With $w = (1+s)\,r$ the model
/// $X_t - X_s = T + s X_s + w \times X_s$ is linear in $(T, s, w)$, so the normal equations are solved exactly.
/// </summary>
public sealed partial record HelmertFit
{
    private const int Work = 45;

    private HelmertFit(Datum source, Datum target, HelmertParameters parameters, RotationConvention convention,
        IReadOnlyList<ShiftResidual> residuals, Rational rms, Rational largest, int redundancy)
    {
        (Source, Target, Parameters, Convention, Residuals, Redundancy) = (source, target, parameters, convention, residuals, redundancy);
        RootMeanSquare = new(ConstantExpression.Approximately(RationalMath.Round(rms, 20), 20));
        LargestResidual = new(ConstantExpression.Approximately(RationalMath.Round(largest, 20), 20));
    }

    /// <summary>The source datum of the pairs.</summary>
    public Datum Source { get; }

    /// <summary>The target datum of the pairs.</summary>
    public Datum Target { get; }

    /// <summary>The estimated parameters, rounded to 24 decimals.</summary>
    public HelmertParameters Parameters { get; }

    /// <summary>The convention the rotations are given in.</summary>
    public RotationConvention Convention { get; }

    /// <summary>The residual of each pair, in the order given.</summary>
    public IReadOnlyList<ShiftResidual> Residuals { get; }

    /// <summary>The root of the mean squared length of the residuals.</summary>
    public SiResult<Length> RootMeanSquare { get; }

    /// <summary>The length of the largest residual.</summary>
    public SiResult<Length> LargestResidual { get; }

    /// <summary>The number of equations beyond the number of unknowns.</summary>
    public int Redundancy { get; }

    /// <summary>The seven parameters from at least three points that do not lie on one line.</summary>
    /// <param name="pairs">The points.</param>
    /// <param name="convention">The convention in which the rotations are wanted.</param>
    /// <exception cref="ArgumentException">Too few points, points on one line, or mixed datums.</exception>
    public static HelmertFit SevenParameters(IReadOnlyList<CommonPoint> pairs, RotationConvention convention)
    {
        if (!Enum.IsDefined(convention))
        {
            throw new ArgumentOutOfRangeException(nameof(convention), "Choose a rotation convention: the signs depend on it.");
        }

        return Fit(pairs, convention, true);
    }

    /// <summary>The translation alone (three parameters) from at least one point.</summary>
    /// <param name="pairs">The points.</param>
    public static HelmertFit Translation(IReadOnlyList<CommonPoint> pairs) => Fit(pairs, RotationConvention.PositionVector, false);

    /// <summary>The fitted shift with the accuracy the caller states for it.</summary>
    /// <param name="accuracy">The accuracy; not below the root mean square of the residuals.</param>
    /// <param name="area">Where the shift is meant to hold.</param>
    /// <exception cref="ArgumentOutOfRangeException">The accuracy claims more than the points show.</exception>
    public HelmertShift Shift(Si<Length> accuracy, AreaOfUse? area = null)
    {
        var stated = accuracy.Value.Evaluate(30);
        if (stated < RootMeanSquare.Value.Evaluate(30))
        {
            throw new ArgumentOutOfRangeException(nameof(accuracy),
                $"An accuracy of {accuracy.Value} m claims more than the residuals of the points show: {RootMeanSquare}.");
        }

        return new(Source, Target, Parameters, Convention, accuracy, area, "estimated from points");
    }

    private static HelmertFit Fit(IReadOnlyList<CommonPoint> pairs, RotationConvention convention, bool seven)
    {
        ArgumentNullException.ThrowIfNull(pairs);
        if (pairs.Count < (seven ? 3 : 1))
        {
            throw new ArgumentException($"The fit needs at least {(seven ? 3 : 1)} points, not {pairs.Count}.", nameof(pairs));
        }

        var (source, target) = (pairs[0].Source.System.Datum, pairs[0].Target.System.Datum);
        if (source == target)
        {
            throw new ArgumentException($"Both positions of the pairs are in {source.Name}.", nameof(pairs));
        }

        var points = new List<(Rational[] From, Rational[] To)>();
        foreach (var pair in pairs)
        {
            if (pair.Source.System.Datum != source || pair.Target.System.Datum != target)
            {
                throw new ArgumentException($"Every pair goes from {source.Name} to {target.Name}.", nameof(pairs));
            }

            points.Add((Cartesian(pair.Source), Cartesian(pair.Target)));
        }

        if (seven && OnOneLine(points))
        {
            throw new ArgumentException("The points lie on one line (or on top of each other): the rotation about it is free.", nameof(pairs));
        }

        int unknowns = seven ? 7 : 3;
        var normal = new Rational[unknowns, unknowns + 1];
        foreach (var (from, to) in points)
        {
            var (x, y, z) = (from[0], from[1], from[2]);
            Rational[][] rows = [[1, 0, 0, x, 0, z, -y], [0, 1, 0, y, -z, 0, x], [0, 0, 1, z, y, -x, 0]];
            for (int row = 0; row < 3; row++)
            {
                for (int i = 0; i < unknowns; i++)
                {
                    for (int j = 0; j < unknowns; j++)
                    {
                        normal[i, j] += rows[row][i] * rows[row][j];
                    }

                    normal[i, unknowns] += rows[row][i] * (to[row] - from[row]);
                }
            }
        }

        var solved = Solve(normal, unknowns);
        var p = new Rational[7];
        Array.Fill(p, Rational.Zero);
        solved.CopyTo(p, 0);

        var residuals = new List<ShiftResidual>();
        var (sum, largest) = (Rational.Zero, Rational.Zero);
        foreach (var (from, to) in points)
        {
            var (x, y, z) = (from[0], from[1], from[2]);
            Rational[] fitted =
            [
                x + p[0] + (p[3] * x) + (p[5] * z) - (p[6] * y),
                y + p[1] + (p[3] * y) - (p[4] * z) + (p[6] * x),
                z + p[2] + (p[3] * z) + (p[4] * y) - (p[5] * x),
            ];
            var d = new Rational[3];
            for (int i = 0; i < 3; i++)
            {
                d[i] = RationalMath.Round(to[i] - fitted[i], 24);
            }

            var square = (d[0] * d[0]) + (d[1] * d[1]) + (d[2] * d[2]);
            sum += square;
            largest = square > largest ? square : largest;
            residuals.Add(new(new(Places.Carry(d[0], 20)), new(Places.Carry(d[1], 20)), new(Places.Carry(d[2], 20))));
        }

        var sign = convention == RotationConvention.PositionVector ? 1 : -1;
        var m = 1 + p[3];
        Expression Value(Rational value) => Places.Carry(value, 24);
        var parameters = new HelmertParameters(Value(p[0]), Value(p[1]), Value(p[2]),
            Value(sign * p[4] / m), Value(sign * p[5] / m), Value(sign * p[6] / m), new ScaleDifference(RationalMath.Round(p[3], 24)));
        return new(source, target, parameters, convention, residuals, EarthMath.Sqrt(sum / points.Count, Work),
            EarthMath.Sqrt(largest, Work), (3 * points.Count) - unknowns);
    }

    private static Rational[] Cartesian(Position position)
    {
        var (x, y, z) = position.System.Datum.Ellipsoid.Cartesian(position.ToGeo(Work), Work);
        return [RationalMath.Round(x, 24), RationalMath.Round(y, 24), RationalMath.Round(z, 24)];
    }

    // no triangle over the first point and the one farthest from it has a height above a millionth of that distance
    private static bool OnOneLine(List<(Rational[] From, Rational[] To)> points)
    {
        var first = points[0].From;
        var offsets = points.Select(p => new[] { p.From[0] - first[0], p.From[1] - first[1], p.From[2] - first[2] }).ToList();
        static Rational Square(Rational[] v) => (v[0] * v[0]) + (v[1] * v[1]) + (v[2] * v[2]);
        var longest = offsets.MaxBy(Square)!;
        var length = Square(longest);
        var limit = length * length * new Rational(1, 1_000_000_000_000);
        return length.IsZero || offsets.All(v => Square(
            [(v[1] * longest[2]) - (v[2] * longest[1]), (v[2] * longest[0]) - (v[0] * longest[2]), (v[0] * longest[1]) - (v[1] * longest[0])]) <= limit);
    }

    private static Rational[] Solve(Rational[,] m, int n)
    {
        for (int column = 0; column < n; column++)
        {
            int pivot = column;
            while (pivot < n && m[pivot, column].IsZero)
            {
                pivot++;
            }

            if (pivot == n)
            {
                throw new ArgumentException("The points do not determine the parameters.", nameof(m));
            }

            for (int j = column; j <= n; j++)
            {
                (m[column, j], m[pivot, j]) = (m[pivot, j], m[column, j]);
            }

            for (int row = 0; row < n; row++)
            {
                if (row == column || m[row, column].IsZero)
                {
                    continue;
                }

                var factor = m[row, column] / m[column, column];
                for (int j = column; j <= n; j++)
                {
                    m[row, j] -= factor * m[column, j];
                }
            }
        }

        var result = new Rational[n];
        for (int i = 0; i < n; i++)
        {
            result[i] = m[i, n] / m[i, i];
        }

        return result;
    }
}
