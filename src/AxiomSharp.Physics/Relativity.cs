namespace AxiomSharp.Physics;

/// <summary>The sign of the interval between two events.</summary>
public enum IntervalKind
{
    /// <summary>$c^2\Delta t^2 &lt; |\Delta r|^2$: no signal connects the events.</summary>
    Spacelike,

    /// <summary>$c^2\Delta t^2 = |\Delta r|^2$.</summary>
    Lightlike,

    /// <summary>$c^2\Delta t^2 &gt; |\Delta r|^2$.</summary>
    Timelike,
}

/// <summary>Whether a two-body decay is possible.</summary>
public enum DecayKinematics
{
    /// <summary>The products are heavier than the parent.</summary>
    Forbidden,

    /// <summary>The products take the whole mass and stay at rest.</summary>
    AtThreshold,

    /// <summary>There is energy left for motion.</summary>
    Allowed,
}

/// <summary>A decay into two particles seen in the rest frame of the parent.</summary>
/// <param name="Status">Whether the decay is possible.</param>
/// <param name="FirstEnergy">Total energy of the first product, <c>null</c> if forbidden.</param>
/// <param name="SecondEnergy">Total energy of the second product.</param>
/// <param name="Momentum">The momentum of either product.</param>
public sealed record TwoBodyDecay(DecayKinematics Status, SiResult<Energy>? FirstEnergy, SiResult<Energy>? SecondEnergy, SiResult<Momentum>? Momentum)
{
    /// <inheritdoc />
    public override string ToString() => FirstEnergy is null ? $"{Status}" : $"{Status}: E1 = {FirstEnergy}, E2 = {SecondEnergy}, p = {Momentum}";
}

/// <summary>Special relativity with the exact speed of light $c = 299792458$ m/s.</summary>
public static class Relativity
{
    /// <summary>The speed of light in m/s.</summary>
    public static Rational SpeedOfLight { get; } = new(299792458);

    internal static Expression C => Expression.Constant(SpeedOfLight);

    /// <summary>A speed as a fraction of the speed of light, for example <c>new Rational(3, 5).OfLightSpeed()</c>.</summary>
    public static Si<Speed> OfLightSpeed(this Rational fraction) => (Expression)Expression.Constant(fraction * SpeedOfLight);

    /// <summary>The mass with a rest energy $E/c^2$; for masses given in MeV$/c^2$.</summary>
    public static Si<Mass> MassOfRestEnergy(Si<Energy> restEnergy) => (restEnergy.Value / Expression.Constant(SpeedOfLight * SpeedOfLight)).Simplify();

    internal static Expression NonNegative(Expression value, string name, string what)
    {
        var simple = value.Simplify();
        return simple is ConstantExpression { Value: var v } && v < Rational.Zero
            ? throw new ArgumentOutOfRangeException(name, $"The {what} is negative.")
            : simple;
    }

    /// <summary>The energies and the momentum of a two-body decay $M \to m_1 + m_2$ at rest.</summary>
    public static TwoBodyDecay Decay(Si<Mass> parent, Si<Mass> first, Si<Mass> second)
    {
        var m = NonNegative(parent.Value, nameof(parent), "mass");
        var a = NonNegative(first.Value, nameof(first), "mass");
        var b = NonNegative(second.Value, nameof(second), "mass");
        var excess = (m - a - b).Simplify();
        var sign = SignOf(excess);
        if (SignOf(m) <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(parent), "A decaying particle needs a positive mass.");
        }

        if (sign < 0)
        {
            return new(DecayKinematics.Forbidden, null, null, null);
        }

        var e1 = ((m * m + a * a - b * b) * C * C / (2 * m)).Simplify();
        var e2 = ((m * m - a * a + b * b) * C * C / (2 * m)).Simplify();
        var p = sign == 0 ? Expression.Constant(Rational.Zero)
            : (Fn.Sqrt(((m * m - (a + b) * (a + b)) * (m * m - (a - b) * (a - b))).Expand().Simplify()) * C / (2 * m)).Simplify();
        Steps.Add("two-body decay: E1 = (M^2 + m1^2 - m2^2) c^2/(2M), p from the Kallen function", p, "relativistic kinematics");
        return new(sign == 0 ? DecayKinematics.AtThreshold : DecayKinematics.Allowed, new(e1), new(e2), new(p));
    }

    /// <summary>
    /// The smallest kinetic energy of a projectile on a target at rest that can produce the given particles:
    /// $T = ((\sum m_f)^2 - (m_a+m_b)^2)c^2/(2m_b)$, zero if the products are not heavier than the two.
    /// </summary>
    public static SiResult<Energy> ThresholdEnergy(Si<Mass> projectile, Si<Mass> target, params ReadOnlySpan<Si<Mass>> products)
    {
        var a = NonNegative(projectile.Value, nameof(projectile), "mass");
        var b = NonNegative(target.Value, nameof(target), "mass");
        if (SignOf(b) <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(target), "The target at rest needs a positive mass.");
        }

        if (products.IsEmpty)
        {
            throw new ArgumentException("There are no products.", nameof(products));
        }

        Expression sum = 0;
        foreach (var product in products)
        {
            sum += NonNegative(product.Value, nameof(products), "mass");
        }

        sum = sum.Simplify();
        if (SignOf((sum - a - b).Simplify()) <= 0)
        {
            return new(Expression.Constant(Rational.Zero));
        }

        var energy = ((sum * sum - (a + b) * (a + b)) * C * C / (2 * b)).Simplify();
        Steps.Add("threshold: the products move together in the centre of momentum frame", energy, "relativistic kinematics");
        return new(energy);
    }

    // sign of a number without letters; a value that is zero to 60 digits and not rational is refused
    internal static int SignOf(Expression value)
    {
        var simple = value.Simplify();
        if (simple is ConstantExpression { IsApproximate: false } constant)
        {
            return constant.Value.CompareTo(Rational.Zero);
        }

        if (simple.GetVariables().Count > 0)
        {
            throw new ArgumentException($"{simple} contains letters: a number is needed to decide the sign.");
        }

        var number = simple.Evaluate(80);
        if (Rational.Abs(number) > new Rational(1, BigInteger.Pow(10, 60)))
        {
            return number.CompareTo(Rational.Zero);
        }

        var expanded = simple.Expand().Simplify();
        return expanded is ConstantExpression { IsApproximate: false, Value.IsZero: true }
            ? 0
            : throw new InvalidOperationException($"The sign of {simple} cannot be decided.");
    }
}

/// <summary>A four-momentum $(E, \vec p)$: energy in J and momentum in kg m/s.</summary>
public sealed record FourMomentum
{
    private FourMomentum(Expression energy, Expression x, Expression y, Expression z)
        => (Energy, Px, Py, Pz) = (new(energy.Simplify()), new(x.Simplify()), new(y.Simplify()), new(z.Simplify()));

    /// <summary>The total energy.</summary>
    public SiResult<Energy> Energy { get; }

    /// <summary>Momentum along $x$.</summary>
    public SiResult<Momentum> Px { get; }

    /// <summary>Momentum along $y$.</summary>
    public SiResult<Momentum> Py { get; }

    /// <summary>Momentum along $z$.</summary>
    public SiResult<Momentum> Pz { get; }

    /// <summary>From energy and momentum; plain numbers mean J and kg m/s.</summary>
    public static FourMomentum Of(Si<Energy> energy, Si<Momentum> px, Si<Momentum> py = default, Si<Momentum> pz = default)
        => new(Relativity.NonNegative(energy.Value, nameof(energy), "energy"), px.Value, py.ValueOrNull ?? 0, pz.ValueOrNull ?? 0);

    /// <summary>A particle at rest, $E = mc^2$.</summary>
    public static FourMomentum AtRest(Si<Mass> mass)
        => new(Relativity.NonNegative(mass.Value, nameof(mass), "mass") * Relativity.C * Relativity.C, 0, 0, 0);

    /// <summary>A massive particle with a velocity: $E = \gamma mc^2$, $\vec p = \gamma m \vec v$.</summary>
    public static FourMomentum Moving(Si<Mass> mass, Si<Speed> vx, Si<Speed> vy = default, Si<Speed> vz = default)
        => LorentzTransformation.Boost(vx, vy, vz).Apply(AtRest(mass));

    /// <summary>The square of the invariant mass $(E^2 - p^2c^2)/c^4$ in kg²; negative for spacelike sums.</summary>
    public Expression MassSquared
    {
        get
        {
            var c = Relativity.C;
            var (e, x, y, z) = (Energy.Value, Px.Value, Py.Value, Pz.Value);
            return ((e * e - (x * x + y * y + z * z) * c * c) / Expression.Pow(c, 4)).Expand().Simplify();
        }
    }

    /// <summary>The invariant mass $\sqrt{E^2 - p^2c^2}/c^2$.</summary>
    /// <exception cref="InvalidOperationException">The four-momentum is spacelike.</exception>
    public SiResult<Mass> InvariantMass
    {
        get
        {
            var square = MassSquared;
            var sign = Relativity.SignOf(square);
            return sign < 0 ? throw new InvalidOperationException("The four-momentum is spacelike: there is no real mass.")
                : new(sign == 0 ? Expression.Constant(Rational.Zero) : Fn.Sqrt(square).Simplify());
        }
    }

    /// <summary>Total four-momentum.</summary>
    public static FourMomentum operator +(FourMomentum a, FourMomentum b)
    {
        ArgumentNullException.ThrowIfNull(a);
        ArgumentNullException.ThrowIfNull(b);
        return new(a.Energy.Value + b.Energy.Value, a.Px.Value + b.Px.Value, a.Py.Value + b.Py.Value, a.Pz.Value + b.Pz.Value);
    }

    internal static FourMomentum Raw(Expression energy, Expression x, Expression y, Expression z) => new(energy, x, y, z);

    /// <inheritdoc />
    public override string ToString() => $"E = {Energy}, p = ({Px}, {Py}, {Pz})";
}

/// <summary>An event: a time and a place.</summary>
public sealed record SpacetimeEvent
{
    /// <summary>A time (plain numbers mean s) and coordinates (plain numbers mean m).</summary>
    public SpacetimeEvent(Si<Duration> t, Si<Length> x = default, Si<Length> y = default, Si<Length> z = default)
        => (T, X, Y, Z) = (t.Value.Simplify(), (x.ValueOrNull ?? 0).Simplify(), (y.ValueOrNull ?? 0).Simplify(), (z.ValueOrNull ?? 0).Simplify());

    /// <summary>The time in s.</summary>
    public Expression T { get; }

    /// <summary>In m.</summary>
    public Expression X { get; }

    /// <summary>In m.</summary>
    public Expression Y { get; }

    /// <summary>In m.</summary>
    public Expression Z { get; }

    /// <summary>The kind of the interval to another event.</summary>
    public IntervalKind IntervalTo(SpacetimeEvent other) => Relativity.SignOf(Squared(other)) switch
    {
        > 0 => IntervalKind.Timelike,
        0 => IntervalKind.Lightlike,
        _ => IntervalKind.Spacelike,
    };

    // c^2 dt^2 - |dr|^2
    internal Expression Squared(SpacetimeEvent other)
    {
        ArgumentNullException.ThrowIfNull(other);
        var (t, x, y, z) = (other.T - T, other.X - X, other.Y - Y, other.Z - Z);
        return (Relativity.C * Relativity.C * t * t - x * x - y * y - z * z).Expand().Simplify();
    }
}

/// <summary>A path through events with straight pieces between them.</summary>
public sealed class Worldline
{
    /// <summary>Events in the order of time.</summary>
    /// <exception cref="ArgumentException">Fewer than two events, time not increasing or a piece faster than light.</exception>
    public Worldline(params ReadOnlySpan<SpacetimeEvent> events)
    {
        Events = [.. events];
        if (Events.Length < 2)
        {
            throw new ArgumentException("A path needs two events or more.", nameof(events));
        }

        for (var i = 1; i < Events.Length; i++)
        {
            if (Relativity.SignOf(Events[i].T - Events[i - 1].T) <= 0)
            {
                throw new ArgumentException($"The time of event {i + 1} does not follow that of event {i}.", nameof(events));
            }

            if (Events[i - 1].IntervalTo(Events[i]) == IntervalKind.Spacelike)
            {
                throw new ArgumentException($"The piece from event {i} to event {i + 1} is faster than light.", nameof(events));
            }
        }
    }

    /// <summary>The events.</summary>
    public ImmutableArray<SpacetimeEvent> Events { get; }

    /// <summary>The time a clock shows on this path, $\sum \sqrt{\Delta t^2 - |\Delta r|^2/c^2}$.</summary>
    public SiResult<Duration> ProperTime
    {
        get
        {
            Expression sum = 0;
            for (var i = 1; i < Events.Length; i++)
            {
                var squared = (Events[i - 1].Squared(Events[i]) / (Relativity.C * Relativity.C)).Simplify();
                var piece = Relativity.SignOf(squared) == 0 ? (Expression)0 : Fn.Sqrt(squared).Simplify();
                Steps.Add($"proper time of piece {i}", piece, "proper time");
                sum += piece;
            }

            return new(sum.Simplify());
        }
    }

    /// <summary>
    /// The Minkowski diagram of the path: $x$ to the right and $ct$ upwards, the light cone of the first event and, if a
    /// frame speed along $x$ is given, the axes of that frame.
    /// </summary>
    public string ToSvg(Si<Speed> frame = default)
    {
        var c = Relativity.SpeedOfLight.ToDouble();
        var points = Events.Select(e => (X: SvgCanvas.Number(e.X), Y: c * SvgCanvas.Number(e.T))).ToList();
        var origin = points[0];
        var reach = points.Max(p => Math.Max(Math.Abs(p.X - origin.X), Math.Abs(p.Y - origin.Y)));
        var svg = new SvgCanvas(origin.X - reach, origin.X + reach, Math.Min(origin.Y, 0), origin.Y + reach, 480, 360, square: true);
        svg.Line(origin.X - reach, origin.Y, origin.X + reach, origin.Y);
        svg.Line(origin.X, origin.Y, origin.X, origin.Y + reach);
        svg.Line(origin.X, origin.Y, origin.X + reach, origin.Y + reach, "#e6a700", dashed: true);
        svg.Line(origin.X, origin.Y, origin.X - reach, origin.Y + reach, "#e6a700", dashed: true);
        svg.Text(origin.X + reach, origin.Y, "x", anchor: "end");
        svg.Text(origin.X, origin.Y + reach, "ct");
        if (frame.ValueOrNull is { } speed)
        {
            var beta = SvgCanvas.Number(speed) / c;
            if (Math.Abs(beta) >= 1)
            {
                throw new ArgumentOutOfRangeException(nameof(frame), "A frame moves slower than light.");
            }

            svg.Line(origin.X, origin.Y, origin.X + reach, origin.Y + beta * reach, "#2ca02c");
            svg.Line(origin.X, origin.Y, origin.X + beta * reach, origin.Y + reach, "#2ca02c");
            svg.Text(origin.X + reach, origin.Y + beta * reach, "x'", "#2ca02c", "end");
            svg.Text(origin.X + beta * reach, origin.Y + reach, "ct'", "#2ca02c");
        }

        svg.Polyline(points, "#1f77b4");
        foreach (var p in points)
        {
            svg.Circle(p.X, p.Y, 3, "#1f77b4", pixels: true, filled: true);
        }

        return svg.ToString();
    }

    /// <inheritdoc />
    public override string ToString() => $"worldline of {Events.Length} events from t = {Events[0].T} to t = {Events[^1].T}";
}

/// <summary>
/// A Lorentz transformation of $(ct, x, y, z)$ as an exact $4\times 4$ matrix, active: a boost by $\beta$ gives a particle at
/// rest the velocity $\beta c$. The factor $\gamma$ stays a square root where it is irrational.
/// </summary>
public sealed class LorentzTransformation
{
    private readonly ImmutableArray<Expression> _m;

    private LorentzTransformation(ImmutableArray<Expression> entries) => _m = entries;

    /// <summary>The entry in row and column, $0$ being time.</summary>
    public Expression this[int row, int column]
        => (uint)row < 4 && (uint)column < 4 ? _m[4 * row + column] : throw new ArgumentOutOfRangeException(nameof(row));

    /// <summary>The identity.</summary>
    public static LorentzTransformation Identity { get; } = Build((i, j) => i == j ? 1 : 0);

    private static LorentzTransformation Build(Func<int, int, Expression> entry)
        => new([.. Enumerable.Range(0, 16).Select(k => entry(k / 4, k % 4).Simplify())]);

    /// <summary>The boost to a velocity below the speed of light; plain numbers mean m/s.</summary>
    /// <exception cref="ArgumentOutOfRangeException">A speed of light or more.</exception>
    public static LorentzTransformation Boost(Si<Speed> vx, Si<Speed> vy = default, Si<Speed> vz = default)
    {
        Expression[] beta =
        [
            (vx.Value / Relativity.C).Simplify(), ((vy.ValueOrNull ?? 0) / Relativity.C).Simplify(), ((vz.ValueOrNull ?? 0) / Relativity.C).Simplify(),
        ];
        return FromBeta(beta);
    }

    private static LorentzTransformation FromBeta(Expression[] beta)
    {
        var square = (beta[0] * beta[0] + beta[1] * beta[1] + beta[2] * beta[2]).Expand().Simplify();
        if (Relativity.SignOf((1 - square).Simplify()) <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(beta), "A boost needs a speed below that of light.");
        }

        if (Relativity.SignOf(square) == 0)
        {
            return Identity;
        }

        var gamma = (1 / Fn.Sqrt((1 - square).Simplify())).Simplify();
        return Build((i, j) => i == 0 && j == 0 ? gamma
            : i == 0 ? gamma * beta[j - 1]
            : j == 0 ? gamma * beta[i - 1]
            : (i == j ? 1 : 0) + (gamma - 1) * beta[i - 1] * beta[j - 1] / square);
    }

    /// <summary>First <paramref name="right"/>, then <paramref name="left"/>.</summary>
    public static LorentzTransformation operator *(LorentzTransformation left, LorentzTransformation right)
    {
        ArgumentNullException.ThrowIfNull(left);
        ArgumentNullException.ThrowIfNull(right);
        return Build((i, j) => left[i, 0] * right[0, j] + left[i, 1] * right[1, j] + left[i, 2] * right[2, j] + left[i, 3] * right[3, j]);
    }

    /// <summary>The inverse $\eta\Lambda^T\eta$.</summary>
    public LorentzTransformation Inverse => Build((i, j) => (i == 0) == (j == 0) ? this[j, i] : -this[j, i]);

    /// <summary>The four-momentum after the transformation.</summary>
    public FourMomentum Apply(FourMomentum momentum)
    {
        ArgumentNullException.ThrowIfNull(momentum);
        var c = Relativity.C;
        Expression[] v = [momentum.Energy.Value / c, momentum.Px.Value, momentum.Py.Value, momentum.Pz.Value];
        var w = Times(v);
        return FourMomentum.Raw(w[0] * c, w[1], w[2], w[3]);
    }

    /// <summary>The event after the transformation.</summary>
    public SpacetimeEvent Apply(SpacetimeEvent point)
    {
        ArgumentNullException.ThrowIfNull(point);
        var w = Times([Relativity.C * point.T, point.X, point.Y, point.Z]);
        return new((w[0] / Relativity.C).Simplify(), w[1], w[2], w[3]);
    }

    private Expression[] Times(Expression[] v)
        => [.. Enumerable.Range(0, 4).Select(i => (this[i, 0] * v[0] + this[i, 1] * v[1] + this[i, 2] * v[2] + this[i, 3] * v[3]).Simplify())];

    /// <summary>
    /// $\Lambda = B(\vec w)\,R$: a rotation followed by a boost. For two boosts in different directions $R$ is not the
    /// identity (the Wigner rotation).
    /// </summary>
    /// <returns>The boost, its velocity in units of $c$, the rotation and the cosine of the rotation angle.</returns>
    public (LorentzTransformation Boost, ImmutableArray<Expression> Beta, LorentzTransformation Rotation, Expression CosAngle) Decompose()
    {
        Expression[] beta = [(this[1, 0] / this[0, 0]).Simplify(), (this[2, 0] / this[0, 0]).Simplify(), (this[3, 0] / this[0, 0]).Simplify()];
        var boost = FromBeta(beta);
        var rotation = boost.Inverse * this;
        var cos = ((rotation[1, 1] + rotation[2, 2] + rotation[3, 3] - 1) / 2).Simplify();
        Steps.Add("the time column gives the boost velocity, what remains is a rotation", cos, "Wigner rotation");
        return (boost, [.. beta], rotation, cos);
    }

    /// <inheritdoc />
    public override string ToString() => "[" + string.Join("; ", Enumerable.Range(0, 4).Select(i => string.Join(", ", _m.Skip(4 * i).Take(4)))) + "]";
}
