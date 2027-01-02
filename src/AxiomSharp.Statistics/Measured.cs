using System.Globalization;
using System.Numerics;
using AxiomSharp.Units.Core;

namespace AxiomSharp.Statistics;

/// <summary>The distribution that a stated tolerance $\pm a$ stands for.</summary>
public enum ToleranceShape
{
    /// <summary>Not stated; never accepted.</summary>
    Unspecified,

    /// <summary>Every value within $\pm a$ is equally likely: variance $a^2/3$.</summary>
    Rectangular,

    /// <summary>Triangular with its peak at the nominal value: variance $a^2/6$.</summary>
    Triangular,

    /// <summary>Normal, with $a$ equal to $k$ standard deviations: variance $(a/k)^2$; the coverage factor $k$ must be given.</summary>
    Normal,
}

/// <summary>How a measured value is written.</summary>
public enum UncertaintyNotation
{
    /// <summary>Not stated; never accepted.</summary>
    Unspecified,

    /// <summary><c>1.234(5)</c>: the digits in parentheses are the uncertainty in units of the last digit.</summary>
    Parentheses,

    /// <summary><c>1.234 +/- 0.005</c>.</summary>
    PlusMinus,
}

// a quantity that was measured (or fitted) once; identity is the object, so the same source never counts twice
internal sealed class Source
{
    public required Expression Variance { get; init; }

    public Rational? DegreesOfFreedom { get; init; }

    // sources of one joint estimate (one fit) share a group: their degrees of freedom count once
    public object? Group { get; init; }

    // null: normal
    public ToleranceShape Shape { get; init; } = ToleranceShape.Normal;
}

internal readonly record struct Term(Source Source, Expression Sensitivity);

internal readonly record struct Link(Source First, Source Second, Expression Covariance);

/// <summary>
/// A measured value: best value $x$, standard uncertainty $u(x)$ (a standard deviation) and, where the uncertainty was itself
/// estimated from data, the degrees of freedom $\nu$.
/// </summary>
/// <remarks>
/// <para>
/// A measured value remembers which measurements it depends on, with the sensitivities $a_{s}$ to each, so that
/// $\operatorname{cov}(p,q)=\sum_{s,t}a_{ps}\,a_{qt}\,\operatorname{cov}(s,t)$. The same object used twice is one measurement:
/// <c>x - x</c> has uncertainty 0, while two objects with equal numbers are two independent measurements.
/// </para>
/// <para>
/// All values are kept exactly in coherent SI units: variances are rational when the input is rational, a standard uncertainty
/// is their square root as an expression. Arithmetic propagates linearly with exact partial derivatives; for formulas use
/// <see cref="UncertaintyPropagation"/>.
/// </para>
/// </remarks>
public sealed class Measured : IMathFormattable
{
    private const int WorkingDigits = 60;

    internal Measured(Expression value, PhysicalUnit unit, ImmutableArray<Term> terms, ImmutableArray<Link> links)
    {
        Value = value;
        Unit = unit;
        Terms = terms;
        Links = links;
        Variance = VarianceOf(terms, links);
        (DegreesOfFreedom, HasDefinedDegreesOfFreedom) = Freedom(terms, links, Variance);
    }

    internal ImmutableArray<Term> Terms { get; }

    internal ImmutableArray<Link> Links { get; }

    /// <summary>The best value in the coherent SI unit.</summary>
    public Expression Value { get; }

    /// <summary>The unit the value is shown in.</summary>
    public PhysicalUnit Unit { get; }

    /// <summary>$u^2$ in the square of the coherent SI unit.</summary>
    public Expression Variance { get; }

    /// <summary>$u=\sqrt{u^2}$ in the coherent SI unit, exact (a square root stays a root where it is irrational).</summary>
    public Expression StandardUncertainty => Root(Variance);

    /// <summary>
    /// The effective degrees of freedom (Welch-Satterthwaite) $\nu=u^4/\sum_g u_g^4/\nu_g$ over the measurements with finitely many;
    /// <c>null</c> means infinitely many, or undefined if <see cref="HasDefinedDegreesOfFreedom"/> is false.
    /// </summary>
    public Rational? DegreesOfFreedom { get; }

    /// <summary>False if correlated measurements with finite degrees of freedom enter, for which the formula of Welch-Satterthwaite does not hold.</summary>
    public bool HasDefinedDegreesOfFreedom { get; }

    /// <summary>The value with its unit; rounded and marked approximate if it is irrational.</summary>
    public Quantity Quantity => InUnit(Value, Unit, offset: true);

    /// <summary>The standard uncertainty with its unit; rounded and marked approximate if it is irrational.</summary>
    public Quantity Uncertainty
    {
        get
        {
            var variance = Number(Variance);
            var root = StatSteps.Sqrt(variance, RationalMath.DefaultDigits);
            var factor = Unit.FactorValue();
            var exact = root * root == variance && Unit.PiPower == 0;
            return new Quantity(root / factor, Unit with { Offset = Rational.Zero }) { ApproximateDigits = exact ? 0 : RationalMath.DefaultDigits };
        }
    }

    #region Construction

    /// <summary>A value and its standard uncertainty; the uncertainty of a temperature is a difference, its offset is not applied.</summary>
    /// <exception cref="ArgumentException">The two units differ in dimension, or the uncertainty is negative.</exception>
    public static Measured Of(IQuantityConvertible value, IQuantityConvertible standardUncertainty, Rational? degreesOfFreedom = null)
    {
        var (center, unit) = Read(value);
        return Primitive(center, unit, Square(Spread(standardUncertainty, unit)), degreesOfFreedom, ToleranceShape.Normal);
    }

    /// <summary>A value without a unit and its standard uncertainty.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The uncertainty is negative.</exception>
    public static Measured Of(Rational value, Rational standardUncertainty, Rational? degreesOfFreedom = null)
    {
        Require(standardUncertainty, nameof(standardUncertainty), "standard uncertainty");
        return Primitive(Expression.Constant(value), PhysicalUnit.One, Expression.Constant(standardUncertainty * standardUncertainty), degreesOfFreedom, ToleranceShape.Normal);
    }

    /// <summary>
    /// The mean of repeated readings, $u^2=\frac{1}{n(n-1)}\sum(x_i-\bar x)^2$ (the variance of the mean), with $n-1$ degrees of freedom.
    /// </summary>
    /// <exception cref="ArgumentException">Fewer than two readings, or readings of different dimensions.</exception>
    public static Measured FromReadings<TQuantity>(params ReadOnlySpan<TQuantity> readings) where TQuantity : IQuantityConvertible
    {
        RequireTwo(readings.Length);
        var (first, unit) = Read(readings[0]);
        var values = new Rational[readings.Length];
        for (int i = 0; i < readings.Length; i++)
        {
            var (value, other) = Read(readings[i]);
            if (other.Dimensions != unit.Dimensions)
            {
                throw new ArgumentException($"Reading {i + 1} ({readings[i].ToQuantity()}) is not of the dimension of the first ({readings[0].ToQuantity()}).", nameof(readings));
            }

            values[i] = Number(value);
        }

        return Mean(values, unit);
    }

    /// <summary>The mean of repeated readings without a unit.</summary>
    /// <exception cref="ArgumentException">Fewer than two readings.</exception>
    public static Measured FromReadings(params ReadOnlySpan<Rational> readings)
    {
        RequireTwo(readings.Length);
        return Mean(readings, PhysicalUnit.One);
    }

    /// <summary>A nominal value with a tolerance $\pm a$ of a stated distribution; <see cref="ToleranceShape.Normal"/> needs <paramref name="coverageFactor"/>.</summary>
    /// <exception cref="ArgumentException">Units differ, the shape is unspecified, or the coverage factor does not fit the shape.</exception>
    public static Measured Within(IQuantityConvertible value, IQuantityConvertible halfWidth, ToleranceShape shape, Rational? coverageFactor = null)
    {
        var (center, unit) = Read(value);
        return Primitive(center, unit, Tolerance(Spread(halfWidth, unit), shape, coverageFactor), null, shape);
    }

    /// <summary>A nominal value without a unit with a tolerance $\pm a$.</summary>
    /// <exception cref="ArgumentException">The shape is unspecified, or the coverage factor does not fit the shape.</exception>
    public static Measured Within(Rational value, Rational halfWidth, ToleranceShape shape, Rational? coverageFactor = null)
    {
        Require(halfWidth, nameof(halfWidth), "half width");
        return Primitive(Expression.Constant(value), PhysicalUnit.One, Tolerance(Expression.Constant(halfWidth), shape, coverageFactor), null, shape);
    }

    internal static Measured Primitive(Expression value, PhysicalUnit unit, Expression variance, Rational? degreesOfFreedom, ToleranceShape shape)
    {
        if (degreesOfFreedom is { } nu && nu <= Rational.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(degreesOfFreedom), $"The degrees of freedom must be positive, not {nu}.");
        }

        var source = new Source { Variance = variance, DegreesOfFreedom = degreesOfFreedom, Shape = shape };
        return new(value, unit, [new(source, Expression.Constant(Rational.One))], []);
    }

    private static void RequireTwo(int count)
    {
        if (count < 2)
        {
            throw new ArgumentException($"A mean with an uncertainty needs at least 2 readings, not {count}.", "readings");
        }
    }

    private static Measured Mean(ReadOnlySpan<Rational> values, PhysicalUnit unit)
    {
        var n = new Rational(values.Length);
        var sum = Rational.Zero;
        foreach (var v in values)
        {
            sum += v;
        }

        var mean = sum / n;
        var squares = Rational.Zero;
        foreach (var v in values)
        {
            squares += (v - mean) * (v - mean);
        }

        var variance = squares / (n * (n - Rational.One));
        Steps.AddFormula("Mean of the readings and the variance of the mean",
            $@"\bar x = {StatSteps.Num(mean)},\quad u^2(\bar x) = \frac{{1}}{{n(n-1)}}\sum (x_i-\bar x)^2 = {StatSteps.Num(variance)}", "variance of the mean");
        return Primitive(Expression.Constant(mean), unit, Expression.Constant(variance), n - Rational.One, ToleranceShape.Normal);
    }

    private static Expression Tolerance(Expression halfWidth, ToleranceShape shape, Rational? coverageFactor)
    {
        if (shape == ToleranceShape.Normal)
        {
            var k = coverageFactor ?? throw new ArgumentException("A normal tolerance needs its coverage factor.", nameof(coverageFactor));
            return k > Rational.Zero
                ? (Square(halfWidth) / Expression.Constant(k * k)).Simplify()
                : throw new ArgumentOutOfRangeException(nameof(coverageFactor), $"The coverage factor must be positive, not {k}.");
        }

        if (coverageFactor is not null)
        {
            throw new ArgumentException($"A {shape} tolerance has no coverage factor.", nameof(coverageFactor));
        }

        var divisor = shape switch
        {
            ToleranceShape.Rectangular => 3,
            ToleranceShape.Triangular => 6,
            _ => throw new ArgumentException($"State the distribution of the tolerance ({nameof(ToleranceShape)}), not {shape}.", nameof(shape)),
        };
        return (Square(halfWidth) / Expression.Constant(new Rational(divisor))).Simplify();
    }

    private static Expression Square(Expression e) => (e * e).Simplify();

    internal static (Expression Value, PhysicalUnit Unit) Read(IQuantityConvertible quantity)
    {
        ArgumentNullException.ThrowIfNull(quantity);
        var q = quantity.ToQuantity();
        return (AxiomSharp.Units.Quantities.SiReading.Of(q), q.Unit);
    }

    // an uncertainty or half width in SI units: a difference, so without the offset of the scale
    private static Expression Spread(IQuantityConvertible spread, PhysicalUnit unit)
    {
        ArgumentNullException.ThrowIfNull(spread);
        var q = spread.ToQuantity();
        if (q.Dimensions != unit.Dimensions)
        {
            throw new ArgumentException($"The uncertainty {q} is not of the dimension of the value in {unit.Symbol}.", nameof(spread));
        }

        Require(q.Value, nameof(spread), "uncertainty");
        return AxiomSharp.Units.Quantities.SiReading.Of(q with { Unit = q.Unit with { Offset = Rational.Zero } });
    }

    private static void Require(Rational value, string parameter, string what)
    {
        if (value < Rational.Zero)
        {
            throw new ArgumentOutOfRangeException(parameter, $"A {what} cannot be negative: {value}.");
        }
    }

    #endregion

    #region Covariance

    /// <summary>The covariance $\operatorname{cov}(p,q)$ with another measured value, in SI units; 0 if they share no measurement.</summary>
    public Expression Covariance(Measured other)
    {
        ArgumentNullException.ThrowIfNull(other);
        return Covariance(Terms, other.Terms, [.. Links, .. other.Links]);
    }

    /// <summary>The correlation coefficient $r=\operatorname{cov}(p,q)/(u_p u_q)$.</summary>
    /// <exception cref="InvalidOperationException">One of the two has uncertainty 0.</exception>
    public Expression Correlation(Measured other)
    {
        var covariance = Covariance(other);
        var product = (Variance * other.Variance).Simplify();
        return Number(product).IsZero
            ? throw new InvalidOperationException("A correlation with a value of uncertainty 0 is not defined.")
            : (covariance / Root(product)).Simplify();
    }

    internal static Expression Covariance(ImmutableArray<Term> a, ImmutableArray<Term> b, ImmutableArray<Link> links)
    {
        Expression sum = Expression.Constant(Rational.Zero);
        foreach (var s in a)
        {
            foreach (var t in b)
            {
                var c = ReferenceEquals(s.Source, t.Source) ? s.Source.Variance : Between(links, s.Source, t.Source);
                if (c is not null)
                {
                    sum += s.Sensitivity * t.Sensitivity * c;
                }
            }
        }

        return sum.Simplify();
    }

    private static Expression? Between(ImmutableArray<Link> links, Source a, Source b)
    {
        foreach (var link in links)
        {
            if (ReferenceEquals(link.First, a) && ReferenceEquals(link.Second, b) || ReferenceEquals(link.First, b) && ReferenceEquals(link.Second, a))
            {
                return link.Covariance;
            }
        }

        return null;
    }

    internal static Expression VarianceOf(ImmutableArray<Term> terms, ImmutableArray<Link> links) => Covariance(terms, terms, links);

    // Welch-Satterthwaite over groups: a group is a joint estimate (a fit) or a single measurement
    private static (Rational?, bool) Freedom(ImmutableArray<Term> terms, ImmutableArray<Link> links, Expression variance)
    {
        var finite = terms.Where(t => t.Source.DegreesOfFreedom is not null && !Number(t.Sensitivity).IsZero).ToList();
        if (finite.Count == 0)
        {
            return (null, true);
        }

        foreach (var link in links)
        {
            if (!ReferenceEquals(link.First.Group ?? link.First, link.Second.Group ?? link.Second) && !Number(link.Covariance).IsZero
                && (link.First.DegreesOfFreedom ?? link.Second.DegreesOfFreedom) is not null
                && terms.Any(t => ReferenceEquals(t.Source, link.First)) && terms.Any(t => ReferenceEquals(t.Source, link.Second)))
            {
                return (null, false);
            }
        }

        var total = Number(variance);
        var denominator = Rational.Zero;
        foreach (var group in finite.GroupBy(t => t.Source.Group ?? t.Source, ReferenceEqualityComparer.Instance))
        {
            ImmutableArray<Term> part = [.. group];
            var v = Number(Covariance(part, part, links));
            denominator += v * v / part[0].Source.DegreesOfFreedom!.Value;
        }

        return denominator.IsZero ? (null, true) : (Short(total * total / denominator), true);
    }

    // keeps exact values of moderate size and rounds the long ones of irrational inputs
    private static Rational Short(Rational x)
        => x.Denominator.GetBitLength() <= 128 ? x : Rational.FromDouble(x.ToDouble());

    #endregion

    #region Coverage

    /// <summary>
    /// The coverage factor $k$ for a level of confidence $p$: the quantile $(1+p)/2$ of Student's t distribution with
    /// <see cref="DegreesOfFreedom"/>, of the normal distribution for infinitely many (rounded).
    /// </summary>
    /// <exception cref="InvalidOperationException">The degrees of freedom are undefined.</exception>
    public Rational CoverageFactor(Rational confidence)
    {
        if (confidence <= Rational.Zero || confidence >= Rational.One)
        {
            throw new ArgumentOutOfRangeException(nameof(confidence), $"A level of confidence lies between 0 and 1, not {confidence}.");
        }

        if (!HasDefinedDegreesOfFreedom)
        {
            throw new InvalidOperationException("The degrees of freedom are undefined (correlated estimated uncertainties): choose a coverage factor.");
        }

        var p = (Rational.One + confidence) / 2;
        return DegreesOfFreedom is { } nu ? new StudentTDistribution(nu).Quantile(p) : new NormalDistribution(Rational.Zero, Rational.One).Quantile(p);
    }

    /// <summary>The expanded uncertainty $U=k\,u$ in the coherent SI unit.</summary>
    public Expression Expanded(Rational coverageFactor) => coverageFactor > Rational.Zero
        ? (Expression.Constant(coverageFactor) * StandardUncertainty).Simplify()
        : throw new ArgumentOutOfRangeException(nameof(coverageFactor), $"The coverage factor must be positive, not {coverageFactor}.");

    #endregion

    #region Arithmetic

    /// <summary>The sum; units must agree.</summary>
    public static Measured operator +(Measured a, Measured b) => Same(a, b, (a.Value + b.Value).Simplify(), One, One);

    /// <summary>The difference; units must agree.</summary>
    public static Measured operator -(Measured a, Measured b) => Same(a, b, (a.Value - b.Value).Simplify(), One, Expression.Constant(-Rational.One));

    /// <summary>The negative.</summary>
    public static Measured operator -(Measured a) => a.Scaled(Expression.Constant(-Rational.One), a.Unit);

    /// <summary>The product.</summary>
    public static Measured operator *(Measured a, Measured b)
        => Combine(a, b, (a.Value * b.Value).Simplify(), PhysicalUnit.SI(a.Unit.Dimensions * b.Unit.Dimensions), b.Value, a.Value);

    /// <summary>The quotient.</summary>
    /// <exception cref="DivideByZeroException">The divisor is 0.</exception>
    public static Measured operator /(Measured a, Measured b)
    {
        RequireNonzero(b.Value);
        return Combine(a, b, (a.Value / b.Value).Simplify(), PhysicalUnit.SI(a.Unit.Dimensions / b.Unit.Dimensions),
            (One / b.Value).Simplify(), (-a.Value / (b.Value * b.Value)).Simplify());
    }

    /// <summary>Multiplication by an exact number.</summary>
    public static Measured operator *(Rational k, Measured a) => a.Scaled(Expression.Constant(k), a.Unit);

    /// <summary>Multiplication by an exact number.</summary>
    public static Measured operator *(Measured a, Rational k) => k * a;

    /// <summary>Division by an exact number.</summary>
    public static Measured operator /(Measured a, Rational k) => (Rational.One / k) * a;

    private static Expression One => Expression.Constant(Rational.One);

    private static void RequireNonzero(Expression divisor)
    {
        if (Number(divisor).IsZero)
        {
            throw new DivideByZeroException("The measured divisor has the value 0.");
        }
    }

    private static Measured Same(Measured a, Measured b, Expression value, Expression da, Expression db)
        => a.Unit.Dimensions == b.Unit.Dimensions
            ? Combine(a, b, value, a.Unit with { Offset = Rational.Zero }, da, db)
            : throw new DimensionalAnalysisException($"Cannot add {a.Unit.Symbol} and {b.Unit.Symbol}.");

    private static Measured Combine(Measured a, Measured b, Expression value, PhysicalUnit unit, Expression da, Expression db)
    {
        var terms = Merge([(da, a.Terms), (db, b.Terms)]);
        return new(value, unit, terms, Union(a.Links, b.Links));
    }

    private Measured Scaled(Expression factor, PhysicalUnit unit)
        => new((factor * Value).Simplify(), unit with { Offset = Rational.Zero }, Merge([(factor, Terms)]), Links);

    // the sensitivities of one source add up, which is what makes x - x vanish
    internal static ImmutableArray<Term> Merge(ReadOnlySpan<(Expression Factor, ImmutableArray<Term> Terms)> parts)
    {
        var order = new List<Source>();
        var sums = new Dictionary<Source, Expression>(ReferenceEqualityComparer.Instance);
        foreach (var (factor, terms) in parts)
        {
            foreach (var term in terms)
            {
                var add = factor * term.Sensitivity;
                if (sums.TryGetValue(term.Source, out var old))
                {
                    sums[term.Source] = old + add;
                }
                else
                {
                    order.Add(term.Source);
                    sums[term.Source] = add;
                }
            }
        }

        return [.. order.Select(s => new Term(s, sums[s].Simplify()))];
    }

    internal static ImmutableArray<Link> Union(ImmutableArray<Link> a, ImmutableArray<Link> b)
    {
        var result = a.ToBuilder();
        foreach (var link in b)
        {
            var old = Between(a, link.First, link.Second);
            if (old is null)
            {
                result.Add(link);
            }
            else if (!Number((old - link.Covariance).Simplify()).IsZero)
            {
                throw new ArgumentException("Two different correlations are stated for the same pair of measurements.");
            }
        }

        return result.ToImmutable();
    }

    #endregion

    #region Numbers and text

    internal static Rational Number(Expression e, int digits = WorkingDigits)
        => e is ConstantExpression c ? c.Value : e.Simplify() is ConstantExpression s ? s.Value : e.Evaluate(digits);

    // sqrt(x) exactly where x is a square, otherwise the symbolic root
    internal static Expression Root(Expression square)
    {
        if (square.Simplify() is ConstantExpression c)
        {
            if (c.Value < Rational.Zero)
            {
                throw new InvalidOperationException($"A variance of {c.Value} is not possible: the stated correlations contradict each other.");
            }

            var root = StatSteps.Sqrt(c.Value);
            if (root * root == c.Value && !c.IsApproximate)
            {
                return Expression.Constant(root);
            }

            return c.IsApproximate ? ConstantExpression.Approximately(root, RationalMath.DefaultDigits) : Expression.Sqrt(c);
        }

        return Expression.Sqrt(square).Simplify();
    }

    internal static Quantity InUnit(Expression si, PhysicalUnit unit, bool offset)
    {
        var number = Number(si);
        var value = number / unit.FactorValue(EvaluationContext.Empty.WithDigits(WorkingDigits)) - (offset ? unit.Offset : Rational.Zero);
        var exact = unit.PiPower == 0 && si.Simplify() is ConstantExpression { IsApproximate: false };
        return new Quantity(value, offset ? unit : unit with { Offset = Rational.Zero }) { ApproximateDigits = exact ? 0 : RationalMath.DefaultDigits };
    }

    /// <summary><c>1.234(5) V</c>: parentheses notation with two significant digits of the uncertainty.</summary>
    public override string ToString() => ToString(UncertaintyNotation.Parentheses);

    /// <summary>
    /// The value in <see cref="Unit"/>, rounded to the last of <paramref name="significantDigits"/> significant digits of the
    /// uncertainty (halves away from zero). Only the text is rounded, never the stored value.
    /// </summary>
    public string ToString(UncertaintyNotation notation, int significantDigits = 2)
    {
        var (value, uncertainty) = Rounded(notation, significantDigits);
        var unit = Unit.Dimensions.IsDimensionless && Unit.Factor == Rational.One && Unit.PiPower == 0 ? "" : " " + Unit.Symbol;
        if (uncertainty is null)
        {
            return value + unit + " (exact)";
        }

        return notation == UncertaintyNotation.Parentheses ? $"{value}({uncertainty}){unit}"
            : unit.Length == 0 ? $"{value} +/- {uncertainty}" : $"({value} +/- {uncertainty}){unit}";
    }

    /// <inheritdoc/>
    public string ToString(string? format, IFormatProvider? formatProvider) => ToString();

    /// <summary>LaTeX with $\pm$ and the unit.</summary>
    public string ToLatex()
    {
        var (value, uncertainty) = Rounded(UncertaintyNotation.PlusMinus, 2);
        var body = uncertainty is null ? value : $@"{value} \pm {uncertainty}";
        return Unit.Dimensions.IsDimensionless ? body : $@"\left({body}\right)\,\mathrm{{{Unit.Symbol.Replace("*", @"\,")}}}";
    }

    private (string Value, string? Uncertainty) Rounded(UncertaintyNotation notation, int significantDigits)
    {
        if (notation is not (UncertaintyNotation.Parentheses or UncertaintyNotation.PlusMinus))
        {
            throw new ArgumentException($"State the notation ({nameof(UncertaintyNotation)}), not {notation}.", nameof(notation));
        }

        if (significantDigits is < 1 or > 20)
        {
            throw new ArgumentOutOfRangeException(nameof(significantDigits), $"1 to 20 significant digits, not {significantDigits}.");
        }

        var context = EvaluationContext.Empty.WithDigits(WorkingDigits);
        var factor = Unit.FactorValue(context);
        var value = Number(Value) / factor - Unit.Offset;
        var variance = Number(Variance) / (factor * factor);
        var u = StatSteps.Sqrt(variance, 40);
        if (u.IsZero)
        {
            return (RationalMath.DecimalText(value, 15), null);
        }

        int decimals = significantDigits - 1 - Magnitude(u);
        var units = RoundUnits(u, decimals);
        if (units >= BigInteger.Pow(10, significantDigits))
        {
            units = RoundUnits(u, --decimals);
        }

        var text = Fixed(RoundUnits(value, decimals), decimals);
        var spread = notation == UncertaintyNotation.Parentheses && decimals > 0 && units < BigInteger.Pow(10, decimals) ? units.ToString(CultureInfo.InvariantCulture) : Fixed(units, decimals);
        return (text, spread);
    }

    // floor(log10 x) for x > 0
    private static int Magnitude(Rational x)
    {
        int m = x.Numerator.ToString(CultureInfo.InvariantCulture).Length - x.Denominator.ToString(CultureInfo.InvariantCulture).Length;
        return x < Rational.Pow(new Rational(10), m) ? m - 1 : m;
    }

    // x * 10^decimals rounded to a whole number, halves away from zero
    private static BigInteger RoundUnits(Rational x, int decimals)
    {
        var scaled = x * Rational.Pow(new Rational(10), decimals);
        var (q, r) = BigInteger.DivRem(BigInteger.Abs(scaled.Numerator), scaled.Denominator);
        if (2 * r >= scaled.Denominator)
        {
            q++;
        }

        return scaled < Rational.Zero ? -q : q;
    }

    // units * 10^(-decimals) as a decimal text
    private static string Fixed(BigInteger units, int decimals)
    {
        if (decimals <= 0)
        {
            return (units * BigInteger.Pow(10, -decimals)).ToString(CultureInfo.InvariantCulture);
        }

        var digits = BigInteger.Abs(units).ToString(CultureInfo.InvariantCulture).PadLeft(decimals + 1, '0');
        return (units.Sign < 0 ? "-" : "") + digits[..^decimals] + "." + digits[^decimals..];
    }

    #endregion
}
