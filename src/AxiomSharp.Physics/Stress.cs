using System.Globalization;
using AxiomSharp.Core.Algebra;

namespace AxiomSharp.Physics;

/// <summary>Whether a stress state is within the yield limit of a criterion.</summary>
public enum YieldVerdict
{
    /// <summary>The equivalent stress is above the yield stress.</summary>
    Yields,

    /// <summary>It equals the yield stress.</summary>
    AtYield,

    /// <summary>It is below the yield stress.</summary>
    Elastic,
}

/// <summary>Von Mises and Tresca side by side. Tresca is never below von Mises, so it is the more careful one.</summary>
/// <param name="VonMisesStress">$\sqrt{I_1^2-3I_2}$.</param>
/// <param name="TrescaStress">$\sigma_1-\sigma_3$.</param>
/// <param name="VonMises">Verdict by the distortion energy.</param>
/// <param name="Tresca">Verdict by the largest shear stress.</param>
public sealed record YieldComparison(SiResult<Pressure> VonMisesStress, SiResult<Pressure> TrescaStress, YieldVerdict VonMises, YieldVerdict Tresca);

/// <summary>A principal stress with its direction.</summary>
/// <param name="Stress">The stress; for a cubic that does not split, a trigonometric closed form.</param>
/// <param name="Directions">Vectors spanning the directions (one, or two or three for a repeated stress), not normalised.</param>
public sealed record PrincipalStress(SiResult<Pressure> Stress, ImmutableArray<ImmutableArray<Expression>> Directions)
{
    /// <inheritdoc />
    public override string ToString()
        => $"{Stress} along {string.Join(", ", Directions.Select(d => $"({string.Join(", ", d)})"))}";
}

/// <summary>A symmetric stress tensor in Pa with numeric entries.</summary>
public sealed class StressTensor
{
    private readonly Rational[,] _s;
    private ImmutableArray<PrincipalStress> _principal;

    private StressTensor(Rational sx, Rational sy, Rational sz, Rational xy, Rational yz, Rational zx)
        => _s = new[,] { { sx, xy, zx }, { xy, sy, yz }, { zx, yz, sz } };

    /// <summary>Plane stress: $\sigma_z=\tau_{xz}=\tau_{yz}=0$. Plain numbers mean Pa.</summary>
    public static StressTensor Plane(Si<Pressure> sx, Si<Pressure> sy, Si<Pressure> txy)
        => new(Number(sx, nameof(sx)), Number(sy, nameof(sy)), 0, Number(txy, nameof(txy)), 0, 0);

    /// <summary>The full tensor: normal stresses and the shear stresses $\tau_{xy},\tau_{yz},\tau_{zx}$.</summary>
    public static StressTensor Spatial(Si<Pressure> sx, Si<Pressure> sy, Si<Pressure> sz, Si<Pressure> txy, Si<Pressure> tyz, Si<Pressure> tzx)
        => new(Number(sx, nameof(sx)), Number(sy, nameof(sy)), Number(sz, nameof(sz)),
            Number(txy, nameof(txy)), Number(tyz, nameof(tyz)), Number(tzx, nameof(tzx)));

    internal static Rational Number<TKind>(Si<TKind> value, string name)
        where TKind : ISiKind
        => value.ValueOrNull?.Simplify() is ConstantExpression { IsApproximate: false, Value: var number }
            ? number : throw new ArgumentException($"The {TKind.Name} {name} must be an exact number.", name);

    /// <summary>The entry in row and column (0 = x).</summary>
    public SiResult<Pressure> this[int row, int column] => new(Expression.Constant(_s[row, column]));

    private Rational I1 => _s[0, 0] + _s[1, 1] + _s[2, 2];

    private Rational I2 => _s[0, 0] * _s[1, 1] + _s[1, 1] * _s[2, 2] + _s[2, 2] * _s[0, 0]
        - _s[0, 1] * _s[0, 1] - _s[1, 2] * _s[1, 2] - _s[0, 2] * _s[0, 2];

    private Rational I3 => _s[0, 0] * (_s[1, 1] * _s[2, 2] - _s[1, 2] * _s[1, 2])
        - _s[0, 1] * (_s[0, 1] * _s[2, 2] - _s[1, 2] * _s[0, 2])
        + _s[0, 2] * (_s[0, 1] * _s[1, 2] - _s[1, 1] * _s[0, 2]);

    /// <summary>The invariants $I_1, I_2, I_3$ in Pa, Pa², Pa³.</summary>
    public (Rational First, Rational Second, Rational Third) Invariants => (I1, I2, I3);

    /// <summary>The principal stresses, largest first, each with its directions.</summary>
    public ImmutableArray<PrincipalStress> Principal => _principal.IsDefault ? _principal = Solve() : _principal;

    /// <summary>The largest shear stress $(\sigma_1-\sigma_3)/2$.</summary>
    public SiResult<Pressure> MaximumShear => new(((Principal[0].Stress.Value - Principal[^1].Stress.Value) / 2).Simplify());

    /// <summary>The von Mises equivalent stress $\sqrt{I_1^2-3I_2}$.</summary>
    public SiResult<Pressure> VonMises => new(Fn.Sqrt(Expression.Constant(I1 * I1 - 3 * I2)).Simplify());

    /// <summary>The Tresca equivalent stress $\sigma_1-\sigma_3$.</summary>
    public SiResult<Pressure> Tresca => new((Principal[0].Stress.Value - Principal[^1].Stress.Value).Simplify());

    /// <summary>Compares both criteria with a yield stress (plain numbers mean Pa).</summary>
    public YieldComparison Compare(Si<Pressure> yield)
    {
        var limit = Number(yield, nameof(yield));
        if (limit <= Rational.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(yield), "The yield stress must be positive.");
        }

        var mises = (I1 * I1 - 3 * I2).CompareTo(limit * limit);
        var tresca = CompareTresca(limit);
        Steps.Add("von Mises: I1^2 - 3 I2 against the square of the yield stress; Tresca: the difference of the outer principal stresses",
            VonMises.Value, "yield criteria");
        return new(VonMises, Tresca, Verdict(mises), Verdict(tresca));

        static YieldVerdict Verdict(int sign) => sign > 0 ? YieldVerdict.Yields : sign == 0 ? YieldVerdict.AtYield : YieldVerdict.Elastic;
    }

    // sigma1 - sigma3 = y needs a pair of roots that differ by y, that is a common root of p(x) and p(x + y)
    private int CompareTresca(Rational limit)
    {
        var difference = Tresca.Value.Evaluate(80) - limit;
        if (Rational.Abs(difference) > new Rational(1, BigInteger.Pow(10, 50)) * (1 + limit))
        {
            return difference.CompareTo(Rational.Zero);
        }

        var p = Polynomial.Of(Characteristic());
        var shifted = Polynomial.Of([
            -I3 + I2 * limit - I1 * limit * limit + limit * limit * limit,
            I2 - 2 * I1 * limit + 3 * limit * limit,
            3 * limit - I1,
            1,
        ]);
        var a = p;
        var b = shifted;
        while (!b.IsZero)
        {
            (a, b) = (b, a % b);
        }

        return a.Degree > 0 ? 0 : difference.CompareTo(Rational.Zero);
    }

    private Rational[] Characteristic() => [-I3, I2, -I1, 1];

    private ImmutableArray<PrincipalStress> Solve()
    {
        var factors = PolynomialRoots.Factor(Characteristic()).Factors;
        var values = new List<(Expression Value, int Multiplicity)>();
        foreach (var factor in factors)
        {
            var coefficients = factor.Factor.Coefficients;
            if (factor.Degree == 3)
            {
                // three real roots of a symmetric matrix: q + 2 p cos((acos r + 2 pi k)/3)
                var q = I1 / 3;
                var square = (I1 * I1 - 3 * I2) / 9;
                var p = Fn.Sqrt(Expression.Constant(square)).Simplify();
                var determinant = -(q * q * q - I1 * q * q + I2 * q - I3);
                var r = (Expression.Constant(determinant / (2 * square)) / p).Simplify();
                for (var k = 0; k < 3; k++)
                {
                    values.Add(((Expression.Constant(q) + 2 * p * Fn.Cos((Fn.Acos(r) + 2 * k * Fn.Pi) / 3)).Simplify(), factor.Multiplicity));
                }
            }
            else if (factor.Degree == 1)
            {
                values.Add((Expression.Constant(-coefficients[0] / coefficients[1]), factor.Multiplicity));
            }
            else
            {
                var (b, c) = (coefficients[1] / coefficients[2], coefficients[0] / coefficients[2]);
                foreach (var root in PolynomialRoots.QuadraticRoots(b, c))
                {
                    values.Add((root.ToExpression(), factor.Multiplicity));
                }
            }
        }

        return [.. values.OrderByDescending(v => v.Value.Evaluate(60))
            .Select(v => new PrincipalStress(new(v.Value), Directions(v.Value, v.Multiplicity)))];
    }

    private ImmutableArray<ImmutableArray<Expression>> Directions(Expression value, int multiplicity)
    {
        if (multiplicity == 3)
        {
            return [[1, 0, 0], [0, 1, 0], [0, 0, 1]];
        }

        var m = new Expression[3, 3];
        for (var i = 0; i < 3; i++)
        {
            for (var j = 0; j < 3; j++)
            {
                m[i, j] = (Expression.Constant(_s[i, j]) - (i == j ? value : 0)).Simplify();
            }
        }

        if (multiplicity == 2)
        {
            // a repeated value is rational: the rank of A - lambda is 1 and any nonzero row is the normal of the plane
            var row = Enumerable.Range(0, 3).First(i => Enumerable.Range(0, 3).Any(j => !IsZero(m[i, j])));
            var n = new[] { m[row, 0], m[row, 1], m[row, 2] };
            var first = !IsZero(n[0]) || !IsZero(n[1]) ? new[] { (-n[1]).Simplify(), n[0], 0 } : [1, 0, 0];
            return [Reduce([.. first]), Reduce(Cross(n, first))];
        }

        // a simple value: every column of the adjugate is a multiple of the eigenvector; take the largest
        var best = default(ImmutableArray<Expression>);
        var size = Rational.Zero;
        for (var c = 0; c < 3; c++)
        {
            var column = Cross([m[(c + 1) % 3, 0], m[(c + 1) % 3, 1], m[(c + 1) % 3, 2]], [m[(c + 2) % 3, 0], m[(c + 2) % 3, 1], m[(c + 2) % 3, 2]]);
            var norm = column.Aggregate(Rational.Zero, (s, e) => s + Rational.Abs(e.Evaluate(30)));
            if (best.IsDefault || norm > size)
            {
                (best, size) = (column, norm);
            }
        }

        return [Reduce(best)];

        static bool IsZero(Expression e) => e.Expand().Simplify() is ConstantExpression { Value.IsZero: true };
    }

    // divides by the rational content: coprime integers (first nonzero one positive) where all entries are rational
    private static ImmutableArray<Expression> Reduce(ImmutableArray<Expression> vector)
    {
        var content = vector.Select(Content).Where(c => !c.IsZero).Aggregate(Rational.Zero, Gcd);
        if (content.IsZero)
        {
            return vector;
        }

        if (vector.All(e => e is ConstantExpression) && vector.Cast<ConstantExpression>().First(c => !c.Value.IsZero).Value < Rational.Zero)
        {
            content = -content;
        }

        return [.. vector.Select(e => (e / content).Expand().Simplify())];
    }

    private static Rational Content(Expression e) => e switch
    {
        ConstantExpression c => Rational.Abs(c.Value),
        AddExpression a => Gcd(Content(a.Left), Content(a.Right)),
        SubtractExpression a => Gcd(Content(a.Left), Content(a.Right)),
        NegateExpression n => Content(n.Operand),
        MultiplyExpression m => Content(m.Left) * Content(m.Right),
        DivideExpression { Right: ConstantExpression c } d => Content(d.Left) / Rational.Abs(c.Value),
        DivideExpression d => Content(d.Left),
        _ => Rational.One,
    };

    private static Rational Gcd(Rational a, Rational b)
    {
        if (a.IsZero || b.IsZero)
        {
            return a.IsZero ? b : a;
        }

        var numerator = BigInteger.GreatestCommonDivisor(a.Numerator, b.Numerator);
        var denominator = a.Denominator / BigInteger.GreatestCommonDivisor(a.Denominator, b.Denominator) * b.Denominator;
        return new Rational(numerator) / new Rational(denominator);
    }

    private static ImmutableArray<Expression> Cross(IReadOnlyList<Expression> a, IReadOnlyList<Expression> b) =>
    [
        (a[1] * b[2] - a[2] * b[1]).Expand().Simplify(),
        (a[2] * b[0] - a[0] * b[2]).Expand().Simplify(),
        (a[0] * b[1] - a[1] * b[0]).Expand().Simplify(),
    ];

    /// <summary>Normal and shear stress on the face whose normal is turned by an angle from the $x$ axis (in the $x$-$y$ plane).</summary>
    public (SiResult<Pressure> Normal, SiResult<Pressure> Shear) Rotated(Si<Angle> angle)
    {
        var a = angle.Value;
        var (c, s) = (Fn.Cos(2 * a), Fn.Sin(2 * a));
        var mean = Expression.Constant((_s[0, 0] + _s[1, 1]) / 2);
        var half = Expression.Constant((_s[0, 0] - _s[1, 1]) / 2);
        var t = Expression.Constant(_s[0, 1]);
        return (new((mean + half * c + t * s).Simplify()), new((t * c - half * s).Simplify()));
    }

    /// <summary>Centre and radius of Mohr's circle of the $x$-$y$ plane.</summary>
    public (SiResult<Pressure> Center, SiResult<Pressure> Radius) MohrCircle
    {
        get
        {
            var half = (_s[0, 0] - _s[1, 1]) / 2;
            return (new(Expression.Constant((_s[0, 0] + _s[1, 1]) / 2)),
                new(Fn.Sqrt(Expression.Constant(half * half + _s[0, 1] * _s[0, 1])).Simplify()));
        }
    }

    /// <summary>Mohr's circles of the three principal pairs as SVG, with the point of the $x$ face.</summary>
    public string ToSvg()
    {
        var pascal = Principal.SelectMany(p => Enumerable.Repeat(SvgCanvas.Number(p.Stress.Value), p.Directions.Length)).ToList();
        var largest = pascal.Max(Math.Abs);
        var (unit, size) = largest >= 1e9 ? ("GPa", 1e9) : largest >= 1e6 ? ("MPa", 1e6) : largest >= 1e3 ? ("kPa", 1e3) : ("Pa", 1.0);
        var s = pascal.Select(v => v / size).ToList();
        var (high, low, center) = (s[0], s[^1], (s[0] + s[^1]) / 2);
        var radius = Math.Max((high - low) / 2, Math.Max(Math.Abs(high), 1) * 0.05);
        var (left, right) = (Math.Min(center - radius, 0), Math.Max(center + radius, 0));
        var half = Math.Max(radius, (right - left) * 0.375) * 1.15;
        var side = left - (right - left) * 0.2; // the vertical axis stands beside the circles, clear of the labels
        var svg = new SvgCanvas(side, right, -half, half, 520, 420, square: true);
        svg.XAxis(-half, side, right, $"sigma in {unit}");
        svg.YAxis(side, -half, half, $"tau in {unit}");
        svg.Line(left, 0, right, 0);
        svg.Circle((s[0] + s[1]) / 2, 0, (s[0] - s[1]) / 2, "#999");
        svg.Circle((s[1] + s[2]) / 2, 0, (s[1] - s[2]) / 2, "#999");
        svg.Circle(center, 0, (high - low) / 2, "#1f77b4");
        if (high - low <= Math.Abs(high) * 1e-9)
        {
            svg.Circle(center, 0, 5, "#1f77b4", pixels: true, filled: true);
        }

        svg.Circle(_s[0, 0].ToDouble() / size, _s[0, 1].ToDouble() / size, 3, "#d62728", pixels: true, filled: true);

        // one label for equal values; a label too close to the one before it goes a line higher
        var groups = s.Select((v, i) => (Value: v, Name: $"s{i + 1}"))
            .GroupBy(p => p.Value.ToString("G4", CultureInfo.InvariantCulture))
            .Select(g => (g.First().Value, Text: $"{string.Join(" = ", g.Select(p => p.Name))} = {g.Key}"))
            .OrderBy(g => g.Value);
        var (previous, end, row) = (double.NegativeInfinity, 0.0, 0);
        foreach (var (value, text) in groups)
        {
            var (x, width) = (svg.PixelX(value), text.Length * 6.0);
            row = x - width / 2 < end && previous < x ? row + 1 : 0;
            (previous, end) = (x, x + width / 2 + 4);
            svg.Text(value, 0, text, anchor: "middle", dy: -14 * row - 2);
        }

        return svg.ToString();
    }

    /// <inheritdoc />
    public override string ToString() => $"[{_s[0, 0]}, {_s[0, 1]}, {_s[0, 2]}; {_s[1, 0]}, {_s[1, 1]}, {_s[1, 2]}; {_s[2, 0]}, {_s[2, 1]}, {_s[2, 2]}] Pa";
}

/// <summary>The arrangement of the three gauges of a strain rosette.</summary>
public enum RosetteKind
{
    /// <summary>Gauges at $0^\circ, 45^\circ, 90^\circ$.</summary>
    Rectangular,

    /// <summary>Gauges at $0^\circ, 60^\circ, 120^\circ$.</summary>
    Delta,
}

/// <summary>A plane strain state: $\varepsilon_x$, $\varepsilon_y$ and the engineering shear $\gamma_{xy}$.</summary>
public sealed record PlaneStrain(Expression Ex, Expression Ey, Expression Gamma)
{
    /// <summary>From the readings of a rosette in the order of the gauge angles.</summary>
    public static PlaneStrain FromRosette(RosetteKind kind, Rational a, Rational b, Rational c)
    {
        Expression Value(Rational r) => Expression.Constant(r);
        return kind switch
        {
            RosetteKind.Rectangular => new(Value(a), Value(c), Value(2 * b - a - c)),
            RosetteKind.Delta => new(Value(a), Value((2 * b + 2 * c - a) / 3), (Value(2 * (b - c)) / Fn.Sqrt(3)).Simplify()),
            _ => throw new ArgumentOutOfRangeException(nameof(kind)),
        };
    }

    /// <summary>The principal strains $\tfrac{\varepsilon_x+\varepsilon_y}{2}\pm\sqrt{(\tfrac{\varepsilon_x-\varepsilon_y}{2})^2+(\tfrac{\gamma}{2})^2}$.</summary>
    public (Expression Largest, Expression Smallest) Principal
    {
        get
        {
            var mean = ((Ex + Ey) / 2).Simplify();
            var square = (Expression.Pow((Ex - Ey) / 2, 2) + Expression.Pow(Gamma / 2, 2)).Expand().Simplify();
            var radius = Fn.Sqrt(square).Simplify();
            return ((mean + radius).Simplify(), (mean - radius).Simplify());
        }
    }

    /// <summary>The direction of the largest principal strain from the $x$ axis, $\tfrac12\operatorname{atan2}(\gamma, \varepsilon_x-\varepsilon_y)$.</summary>
    /// <exception cref="InvalidOperationException">All directions are principal.</exception>
    public SiResult<Angle> PrincipalAngle => (Ex - Ey).Simplify() is var d && Gamma.Simplify() is ConstantExpression { Value.IsZero: true }
        && d is ConstantExpression { Value.IsZero: true }
        ? throw new InvalidOperationException("The strain is the same in every direction.")
        : new((Fn.Atan2(Gamma, d) / 2).Simplify());
}

/// <summary>Stresses in Pa of the $x$-$y$ plane with $\sigma_z=0$, as formulas.</summary>
public sealed record PlaneStressState(SiResult<Pressure> Sx, SiResult<Pressure> Sy, SiResult<Pressure> Txy);

/// <summary>A strain tensor: normal strains and tensor shear strains $\varepsilon_{xy}=\gamma_{xy}/2$.</summary>
public sealed record StrainTensor(Expression Xx, Expression Yy, Expression Zz, Expression Xy, Expression Yz, Expression Zx);

/// <summary>A stress tensor given by formulas, in Pa.</summary>
public sealed record StressComponents(SiResult<Pressure> Xx, SiResult<Pressure> Yy, SiResult<Pressure> Zz,
    SiResult<Pressure> Xy, SiResult<Pressure> Yz, SiResult<Pressure> Zx);

/// <summary>Hooke's law of an isotropic material. No material data is shipped.</summary>
public sealed class IsotropicMaterial
{
    /// <summary>Young's modulus (plain numbers mean Pa) and Poisson's ratio.</summary>
    /// <exception cref="ArgumentOutOfRangeException">A modulus that is not positive, or a ratio outside $(-1, 1/2)$.</exception>
    public IsotropicMaterial(Si<Pressure> youngsModulus, Rational poissonsRatio)
    {
        E = StressTensor.Number(youngsModulus, nameof(youngsModulus));
        Nu = poissonsRatio;
        if (E <= Rational.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(youngsModulus), "Young's modulus must be positive.");
        }

        if (Nu <= -Rational.One || Nu >= new Rational(1, 2))
        {
            throw new ArgumentOutOfRangeException(nameof(poissonsRatio), $"Poisson's ratio {Nu} is not in (-1, 1/2).");
        }
    }

    private Rational E { get; }

    private Rational Nu { get; }

    /// <summary>Young's modulus $E$.</summary>
    public SiResult<Pressure> YoungsModulus => new(Expression.Constant(E));

    /// <summary>The shear modulus $G = E/(2(1+\nu))$.</summary>
    public SiResult<Pressure> ShearModulus => new(Expression.Constant(E / (2 * (1 + Nu))));

    /// <summary>The bulk modulus $K = E/(3(1-2\nu))$.</summary>
    public SiResult<Pressure> BulkModulus => new(Expression.Constant(E / (3 * (1 - 2 * Nu))));

    /// <summary>$\varepsilon = ((1+\nu)\sigma - \nu\,\mathrm{tr}\,\sigma\,I)/E$.</summary>
    public StrainTensor Strain(StressTensor stress)
    {
        ArgumentNullException.ThrowIfNull(stress);
        var s = stress;
        return Strain(new StressComponents(s[0, 0], s[1, 1], s[2, 2], s[0, 1], s[1, 2], s[2, 0]));
    }

    /// <summary>Strains from stresses given as formulas.</summary>
    public StrainTensor Strain(StressComponents stress)
    {
        ArgumentNullException.ThrowIfNull(stress);
        var trace = stress.Xx.Value + stress.Yy.Value + stress.Zz.Value;
        Expression Normal(Expression s) => (((1 + Nu) * s - Nu * trace) / E).Expand().Simplify();
        Expression Shear(Expression s) => ((1 + Nu) / E * s).Simplify();
        return new(Normal(stress.Xx.Value), Normal(stress.Yy.Value), Normal(stress.Zz.Value),
            Shear(stress.Xy.Value), Shear(stress.Yz.Value), Shear(stress.Zx.Value));
    }

    /// <summary>$\sigma = \lambda\,\mathrm{tr}\,\varepsilon\,I + 2G\varepsilon$.</summary>
    public StressComponents Stress(StrainTensor strain)
    {
        ArgumentNullException.ThrowIfNull(strain);
        var lambda = E * Nu / ((1 + Nu) * (1 - 2 * Nu));
        var shear = E / (1 + Nu);
        var trace = strain.Xx + strain.Yy + strain.Zz;
        SiResult<Pressure> Normal(Expression e) => new((lambda * trace + shear * e).Expand().Simplify());
        SiResult<Pressure> Shear(Expression e) => new((shear * e).Simplify());
        return new(Normal(strain.Xx), Normal(strain.Yy), Normal(strain.Zz), Shear(strain.Xy), Shear(strain.Yz), Shear(strain.Zx));
    }

    /// <summary>The stresses of a free surface with measured strains ($\sigma_z=0$).</summary>
    public PlaneStressState PlaneStress(PlaneStrain strain)
    {
        ArgumentNullException.ThrowIfNull(strain);
        var factor = E / (1 - Nu * Nu);
        return new(new((factor * (strain.Ex + Nu * strain.Ey)).Expand().Simplify()),
            new((factor * (strain.Ey + Nu * strain.Ex)).Expand().Simplify()),
            new((E / (2 * (1 + Nu)) * strain.Gamma).Simplify()));
    }

    /// <inheritdoc />
    public override string ToString() => $"E = {E} Pa, nu = {Nu}";
}
