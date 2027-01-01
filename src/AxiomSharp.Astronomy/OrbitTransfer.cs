using System.Collections.Immutable;
using AxiomSharp.Units.Quantities;

namespace AxiomSharp.Astronomy;

/// <summary>Which of the Hohmann and the bi-elliptic transfer between two circles needs less change of speed.</summary>
public enum TransferComparison
{
    /// <summary>The ratio of the radii contains letters or its sign against a limit is not decided.</summary>
    Undecided = 0,

    /// <summary>Radius ratio below $11.94\ldots$: no intermediate radius beats the Hohmann transfer.</summary>
    HohmannNeverLoses,

    /// <summary>Radius ratio between $11.94\ldots$ and $15.58\ldots$: it depends on the intermediate radius.</summary>
    DependsOnIntermediateRadius,

    /// <summary>Radius ratio above $15.58\ldots$: every intermediate radius beyond the larger circle wins.</summary>
    BiEllipticAlwaysWins,
}

/// <summary>A transfer by impulsive burns between coplanar circular orbits.</summary>
public sealed partial record TransferPlan
{
    internal TransferPlan(Expression[] burns, Expression duration, ImmutableArray<Condition> conditions)
    {
        Burns = [.. burns.Select(b => new SiResult<Speed>(b))];
        var total = burns.Select(b => Orbit.SignOf(b) switch { >= 0 => b, < 0 => -b, null => Fn.Abs(b) })
            .Aggregate((a, b) => a + b);
        TotalDeltaV = new(total.Simplify());
        Duration = new(duration);
        Conditions = conditions;
    }

    /// <summary>The changes of speed in order, positive along the motion, negative against it.</summary>
    public ImmutableArray<SiResult<Speed>> Burns { get; }

    /// <summary>The sum of the magnitudes of the burns.</summary>
    public SiResult<Speed> TotalDeltaV { get; }

    /// <summary>The time from the first to the last burn.</summary>
    public SiResult<Duration> Duration { get; }

    /// <summary>What has to hold for the letters; empty when everything was decided.</summary>
    public ImmutableArray<Condition> Conditions { get; }
}

/// <summary>Transfers between circular orbits and changes of the orbital plane.</summary>
public static class OrbitTransfer
{
    /// <summary>
    /// Two burns along half an ellipse touching both circles: $\Delta v_1 = \sqrt{\mu/r_1}\,(\sqrt{2r_2/(r_1+r_2)} - 1)$,
    /// $\Delta v_2 = \sqrt{\mu/r_2}\,(1 - \sqrt{2r_1/(r_1+r_2)})$, time $\pi\sqrt{a^3/\mu}$ with $a = (r_1+r_2)/2$.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">A value is provably not positive.</exception>
    public static TransferPlan Hohmann(Si<GravitationalParameter> mu, Si<Length> from, Si<Length> to)
    {
        var m = Positive(mu.Value, nameof(mu));
        var r1 = Positive(from.Value, nameof(from));
        var r2 = Positive(to.Value, nameof(to));
        Expression[] burns =
        [
            (Circular(m, r1) * (Expression.Sqrt(2 * r2 / (r1 + r2)) - 1)).Simplify(),
            (Circular(m, r2) * (1 - Expression.Sqrt(2 * r1 / (r1 + r2)))).Simplify(),
        ];
        var plan = new TransferPlan(burns, HalfPeriod(m, r1, r2).Simplify(), []);
        Steps.Add("Hohmann transfer: vis-viva on the ellipse with a = (r1 + r2)/2", plan.TotalDeltaV.Value, "two impulses");
        return plan;
    }

    /// <summary>
    /// Three burns over two half ellipses through the intermediate radius $r_b$, which is not below $r_1$ and $r_2$; the last
    /// burn brakes.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">A value is provably out of range.</exception>
    public static TransferPlan BiElliptic(Si<GravitationalParameter> mu, Si<Length> from, Si<Length> intermediate, Si<Length> to)
    {
        var m = Positive(mu.Value, nameof(mu));
        var r1 = Positive(from.Value, nameof(from));
        var rb = Positive(intermediate.Value, nameof(intermediate));
        var r2 = Positive(to.Value, nameof(to));
        var conditions = ImmutableArray.CreateBuilder<Condition>();
        foreach (var r in new[] { r1, r2 })
        {
            var sign = Orbit.SignOf(rb - r);
            if (sign < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(intermediate), $"The intermediate radius {rb} must not be below {r}.");
            }

            if (sign is null)
            {
                conditions.Add(new Condition.Relation(rb, RelationKind.GreaterOrEqual, r));
            }
        }

        // speed at distance r on the ellipse with apsides r and other: sqrt(2 mu other / (r (r + other)))
        Expression At(Expression r, Expression other) => Expression.Sqrt(2 * m * other / (r * (r + other)));
        Expression[] burns =
        [
            (At(r1, rb) - Circular(m, r1)).Simplify(),
            (At(rb, r2) - At(rb, r1)).Simplify(),
            (Circular(m, r2) - At(r2, rb)).Simplify(),
        ];
        var plan = new TransferPlan(burns, (HalfPeriod(m, r1, rb) + HalfPeriod(m, rb, r2)).Simplify(), conditions.ToImmutable());
        Steps.Add("bi-elliptic transfer: two half ellipses meeting at the distance rb", plan.TotalDeltaV.Value, "three impulses");
        return plan;
    }

    /// <summary>
    /// Compares both transfers for the ratio $R \ge 1$ of the larger to the smaller radius. The Hohmann transfer never loses
    /// for $R^3 - (7+4\sqrt2)R^2 + (3+4\sqrt2)R - 1 \le 0$ (largest root $11.938\ldots$, where it equals the limit
    /// $r_b\to\infty$); every $r_b$ beyond the larger circle wins for $R^3 - 15R^2 - 9R - 1 \ge 0$ (root $15.581\ldots$,
    /// where the derivative by $r_b$ vanishes at $r_b = r_2$).
    /// </summary>
    public static TransferComparison Compare(Si<Length> from, Si<Length> to)
    {
        var r1 = Positive(from.Value, nameof(from));
        var r2 = Positive(to.Value, nameof(to));
        var order = Orbit.SignOf(r2 - r1);
        if (order is null)
        {
            return TransferComparison.Undecided;
        }

        var ratio = (order >= 0 ? r2 / r1 : r1 / r2).Simplify();
        var root2 = Expression.Sqrt(2);
        var square = Expression.Pow(ratio, 2);
        var cube = Expression.Pow(ratio, 3);
        return Orbit.SignOf(cube - (7 + 4 * root2) * square + (3 + 4 * root2) * ratio - 1) switch
        {
            <= 0 => TransferComparison.HohmannNeverLoses,
            null => TransferComparison.Undecided,
            _ => Orbit.SignOf(cube - 15 * square - 9 * ratio - 1) switch
            {
                < 0 => TransferComparison.DependsOnIntermediateRadius,
                null => TransferComparison.Undecided,
                _ => TransferComparison.BiEllipticAlwaysWins,
            },
        };
    }

    /// <summary>The burn that turns the plane by <paramref name="angle"/> at the speed $v$: $\Delta v = 2v\,|\sin(i/2)|$.</summary>
    public static SiResult<Speed> PlaneChange(Si<Speed> speed, Si<Angle> angle)
    {
        var sine = Expression.Sin(angle.Value / 2).Simplify();
        var magnitude = Orbit.SignOf(sine) switch { >= 0 => sine, < 0 => -sine, null => Fn.Abs(sine) };
        var burn = (2 * speed.Value * magnitude).Simplify();
        Steps.Add("plane change Δv = 2 v sin(i/2)", burn, "isosceles triangle of velocities");
        return new(burn);
    }

    /// <summary>
    /// One burn that changes the speed from $v_1$ to $v_2$ and the direction by $\theta$:
    /// $\Delta v = \sqrt{v_1^2 + v_2^2 - 2v_1v_2\cos\theta}$.
    /// </summary>
    public static SiResult<Speed> CombinedChange(Si<Speed> before, Si<Speed> after, Si<Angle> angle)
    {
        Expression v1 = before.Value, v2 = after.Value;
        var burn = Expression.Sqrt(Expression.Pow(v1, 2) + Expression.Pow(v2, 2) - 2 * v1 * v2 * Expression.Cos(angle.Value)).Simplify();
        Steps.Add("combined burn Δv² = v1² + v2² − 2 v1 v2 cos θ", burn, "law of cosines");
        return new(burn);
    }

    private static Expression Circular(Expression mu, Expression r) => Expression.Sqrt(mu / r);

    private static Expression HalfPeriod(Expression mu, Expression r1, Expression r2)
        => Expression.Pi * Expression.Sqrt(Expression.Pow((r1 + r2) / 2, 3) / mu);

    private static Expression Positive(Expression value, string name)
    {
        var v = value.Simplify();
        return Orbit.SignOf(v) <= 0
            ? throw new ArgumentOutOfRangeException(name, $"The {name} of a transfer must be positive, not {v}.")
            : v;
    }
}
