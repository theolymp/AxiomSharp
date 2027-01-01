using System.Collections.Immutable;

namespace AxiomSharp.Colors;

/// <summary>The content of one tag of an ICC profile.</summary>
public abstract record IccTagData
{
    private protected IccTagData()
    {
    }

    /// <summary>The four characters that name the type of the data, e.g. <c>curv</c>.</summary>
    public abstract string TypeSignature { get; }
}

/// <summary>
/// A tone curve of an ICC profile: it maps a device value in $[0, 1]$ to linear light in $[0, 1]$. <see cref="Evaluate{T}"/> goes
/// forward, <see cref="Invert{T}"/> back. Arguments outside $[0, 1]$ are clamped, results too.
/// </summary>
/// <remarks>
/// With rational numbers the value is exact for the identity, for tables (linear interpolation between the entries) and for
/// whole exponents; other powers are rounded to <c>digits</c> decimal places. The inverse is the smallest $x$ with $f(x) \ge y$,
/// except that $y \le f(0)$ gives 0 and $y \ge f(1)$ gives 1: flat parts at the ends map black to 0 and white to 1, a flat
/// part in between maps to its left end. A decreasing or constant curve has no inverse and is refused.
/// </remarks>
public abstract record IccCurve : IccTagData
{
    private const int MaxExponent = 64;

    // the parts of a parametric curve may step down by the rounding of their s15Fixed16 parameters
    private static readonly Rational StepTolerance = new(1, 4096);

    private protected IccCurve()
    {
    }

    /// <summary>$f(x) = x$.</summary>
    public static IccCurve Identity { get; } = new IccIdentityCurve();

    /// <summary>The sRGB curve as parametric function 3 with the exact constants of <see cref="SrgbTransfer"/>.</summary>
    public static IccCurve Srgb { get; } = IccParametricCurve.Create(
        3, new Rational(12, 5), new Rational(200, 211), new Rational(11, 211), new Rational(25, 323), new Rational(809, 20000));

    /// <summary>The pure power $x^{563/256}$ of Adobe RGB (1998).</summary>
    public static IccCurve AdobeRgb { get; } = new IccGammaCurve(new Rational(563, 256));

    /// <summary>The linear light of a device value.</summary>
    public T Evaluate<T>(T x, int digits = RationalMath.DefaultDigits)
        where T : struct, INumber<T>
    {
        ColorMath<T>.Require(x);
        ColorDigits.Check(digits);
        Validate(inverse: false);
        if (ColorMath<T>.IsIeee)
        {
            return T.CreateChecked(Forward(double.CreateChecked(x)));
        }

        return ColorMath<T>.From(ColorDigits.Trim(Forward(ColorMath<T>.Exact(x), ColorDigits.Work(digits)), digits));
    }

    /// <summary>The device value of a linear light.</summary>
    /// <exception cref="NotSupportedException">The curve has no inverse.</exception>
    public T Invert<T>(T y, int digits = RationalMath.DefaultDigits)
        where T : struct, INumber<T>
    {
        ColorMath<T>.Require(y);
        ColorDigits.Check(digits);
        Validate(inverse: true);
        if (ColorMath<T>.IsIeee)
        {
            return T.CreateChecked(Backward(double.CreateChecked(y)));
        }

        return ColorMath<T>.From(ColorDigits.Trim(Backward(ColorMath<T>.Exact(y), ColorDigits.Work(digits)), digits));
    }

    // g, a, b, c, d, e, f of  y = (a x + b)^g + e  for x >= d,  y = c x + f  below
    private protected virtual Rational[] Shape() => throw new NotSupportedException("A table has no parameters.");

    /// <summary>Throws with the reason if the curve cannot be used in this direction.</summary>
    internal virtual void Validate(bool inverse)
    {
        var s = Shape();
        var (g, a, c, d) = (s[0], s[1], s[3], s[4]);
        if (g <= 0 || g > MaxExponent)
        {
            throw new NotSupportedException($"A curve exponent of {g} is not supported; it must lie in (0, {MaxExponent}].");
        }

        if (!inverse)
        {
            return;
        }

        if (a <= 0 || (d > 0 && c < 0))
        {
            throw new NotSupportedException("The curve is not increasing, so it has no inverse.");
        }

        if (d > 0 && d <= 1 && Upper(s, d, 20) < Lower(s, d) - StepTolerance)
        {
            throw new NotSupportedException($"The curve steps down at {d}, so it is not monotone.");
        }

        if (Forward(Rational.Zero, 20) >= Forward(Rational.One, 20))
        {
            throw new NotSupportedException("The curve is constant or decreasing, so it has no inverse.");
        }
    }

    private static Rational Unit(Rational v) => v < 0 ? Rational.Zero : v > 1 ? Rational.One : v;

    private static Rational Lower(Rational[] s, Rational x) => Unit(s[3] * x + s[6]);

    private static Rational Upper(Rational[] s, Rational x, int digits)
    {
        var u = s[1] * x + s[2];
        return Unit((u <= 0 ? Rational.Zero : Power(u, s[0], digits)) + s[5]);
    }

    // exact for whole exponents, x >= 0
    private static Rational Power(Rational x, Rational exponent, int digits)
    {
        if (exponent.IsInteger && exponent.Numerator <= MaxExponent)
        {
            return Rational.Pow(x, (int)exponent.Numerator);
        }

        return RationalMath.Pow(RationalMath.Round(x, digits + 10), exponent, digits);
    }

    internal virtual Rational Forward(Rational x, int digits)
    {
        var s = Shape();
        x = Unit(x);
        return x >= s[4] ? Upper(s, x, digits) : Lower(s, x);
    }

    internal virtual Rational Backward(Rational y, int digits)
    {
        var s = Shape();
        var (g, a, b, c, d, e, f) = (s[0], s[1], s[2], s[3], s[4], s[5], s[6]);
        if (y <= Forward(Rational.Zero, digits))
        {
            return 0;
        }

        if (y >= Forward(Rational.One, digits))
        {
            return 1;
        }

        if (d > 0 && c > 0 && y <= Lower(s, (d < 1 ? d : 1)))
        {
            var x = Unit((y - f) / c);
            return x < d ? x : d;
        }

        var root = y - e <= 0 ? Rational.Zero : Power(y - e, 1 / g, digits);
        var v = (root - b) / a;
        return Unit(v > d ? v : d);
    }

    internal virtual double Forward(double x)
    {
        var s = Doubles();
        x = Math.Clamp(x, 0, 1);
        var y = x >= s[4] ? Math.Pow(Math.Max((s[1] * x) + s[2], 0), s[0]) + s[5] : (s[3] * x) + s[6];
        return Math.Clamp(y, 0, 1);
    }

    internal virtual double Backward(double y)
    {
        var s = Doubles();
        if (y <= Forward(0.0))
        {
            return 0;
        }

        if (y >= Forward(1.0))
        {
            return 1;
        }

        var (g, a, b, c, d, e, f) = (s[0], s[1], s[2], s[3], s[4], s[5], s[6]);
        if (d > 0 && c > 0 && y <= (c * Math.Min(d, 1)) + f)
        {
            return Math.Clamp(Math.Min((y - f) / c, d), 0, 1);
        }

        return Math.Clamp(Math.Max((Math.Pow(Math.Max(y - e, 0), 1 / g) - b) / a, d), 0, 1);
    }

    private double[] Doubles() => cache.GetValue(this, static curve => Array.ConvertAll(curve.Shape(), r => r.ToDouble()));

    // outside the record, so that a copy made by `with` cannot inherit the parameters of its original
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<IccCurve, double[]> cache = new();
}

/// <summary>The curve $f(x) = x$, a <c>curv</c> tag without entries.</summary>
public sealed record IccIdentityCurve : IccCurve
{
    /// <inheritdoc/>
    public override string TypeSignature => "curv";

    internal override void Validate(bool inverse)
    {
    }

    internal override Rational Forward(Rational x, int digits) => x < 0 ? Rational.Zero : x > 1 ? Rational.One : x;

    internal override Rational Backward(Rational y, int digits) => Forward(y, digits);

    internal override double Forward(double x) => Math.Clamp(x, 0, 1);

    internal override double Backward(double y) => Math.Clamp(y, 0, 1);
}

/// <summary>The pure power $f(x) = x^\gamma$, a <c>curv</c> tag with one entry in u8Fixed8 (multiples of 1/256).</summary>
public sealed record IccGammaCurve(Rational Gamma) : IccCurve
{
    /// <inheritdoc/>
    public override string TypeSignature => "curv";

    private protected override Rational[] Shape() => [Gamma, 1, 0, 0, 0, 0, 0];
}

/// <summary>
/// A sampled curve: <c>curv</c> with two or more entries $t_i/65535$ at equal distances, interpolated linearly.
/// </summary>
public sealed partial record IccTableCurve : IccCurve
{
    /// <summary>Creates a curve from at least two entries.</summary>
    public IccTableCurve(params ImmutableArray<ushort> entries)
    {
        if (entries.IsDefault || entries.Length < 2)
        {
            throw new ArgumentException("A table curve needs at least two entries.", nameof(entries));
        }

        Entries = entries;
    }

    /// <summary>The samples, 65535 standing for 1.</summary>
    public ImmutableArray<ushort> Entries { get; }

    /// <inheritdoc/>
    public override string TypeSignature => "curv";

    /// <inheritdoc/>
    public bool Equals(IccTableCurve? other) => other is not null && Entries.AsSpan().SequenceEqual(other.Entries.AsSpan());

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine(Entries.Length, Entries[0], Entries[^1]);

    internal override void Validate(bool inverse)
    {
        if (!inverse)
        {
            return;
        }

        for (var i = 1; i < Entries.Length; i++)
        {
            if (Entries[i] < Entries[i - 1])
            {
                throw new NotSupportedException($"The table curve decreases at entry {i}, so it is not monotone.");
            }
        }

        if (Entries[0] == Entries[^1])
        {
            throw new NotSupportedException("The table curve is constant, so it has no inverse.");
        }
    }

    internal override Rational Forward(Rational x, int digits)
    {
        var last = Entries.Length - 1;
        var p = (x < 0 ? Rational.Zero : x > 1 ? Rational.One : x) * last;
        var i = Math.Min((int)Rational.Floor(p).Numerator, last - 1);
        return (Entries[i] + ((p - i) * (Entries[i + 1] - Entries[i]))) / 65535;
    }

    internal override Rational Backward(Rational y, int digits)
    {
        var v = y * 65535;
        if (v <= Entries[0])
        {
            return 0;
        }

        if (v >= Entries[^1])
        {
            return 1;
        }

        // the first entry at or above v
        var (low, high) = (0, Entries.Length - 1);
        while (high - low > 1)
        {
            var middle = (low + high) / 2;
            if (Entries[middle] < v)
            {
                low = middle;
            }
            else
            {
                high = middle;
            }
        }

        return (low + ((v - Entries[low]) / (Entries[high] - Entries[low]))) / (Entries.Length - 1);
    }

    internal override double Forward(double x)
    {
        var last = Entries.Length - 1;
        var p = Math.Clamp(x, 0, 1) * last;
        var i = Math.Min((int)p, last - 1);
        return (Entries[i] + ((p - i) * (Entries[i + 1] - Entries[i]))) / 65535;
    }

    internal override double Backward(double y)
    {
        var v = y * 65535;
        if (v <= Entries[0])
        {
            return 0;
        }

        if (v >= Entries[^1])
        {
            return 1;
        }

        var (low, high) = (0, Entries.Length - 1);
        while (high - low > 1)
        {
            var middle = (low + high) / 2;
            if (Entries[middle] < v)
            {
                low = middle;
            }
            else
            {
                high = middle;
            }
        }

        return (low + ((v - Entries[low]) / (Entries[high] - Entries[low]))) / (Entries.Length - 1);
    }
}

/// <summary>
/// The parametric curve type <c>para</c>. With the parameters $g, a, b, c, d, e, f$ in this order, function 0 is $x^g$;
/// 1 is $(ax+b)^g$ for $x \ge -b/a$ and 0 below; 2 is $(ax+b)^g + c$ for $x \ge -b/a$ and $c$ below; 3 is $(ax+b)^g$ for
/// $x \ge d$ and $cx$ below; 4 is $(ax+b)^g + e$ for $x \ge d$ and $cx + f$ below. Results are clamped to $[0,1]$ and a
/// negative base counts as 0.
/// </summary>
public sealed partial record IccParametricCurve : IccCurve
{
    private static ReadOnlySpan<int> Counts => [1, 3, 4, 5, 7];

    private IccParametricCurve(int function, ImmutableArray<Rational> parameters) => (Function, Parameters) = (function, parameters);

    /// <summary>The function type, 0 to 4.</summary>
    public int Function { get; }

    /// <summary>The parameters in the order $g, a, b, c, d, e, f$, as many as the function takes (1, 3, 4, 5, 7).</summary>
    public ImmutableArray<Rational> Parameters { get; }

    /// <inheritdoc/>
    public override string TypeSignature => "para";

    /// <summary>The number of parameters of a function type.</summary>
    public static int ParameterCount(int function)
        => function is >= 0 and <= 4 ? Counts[function] : throw new ArgumentOutOfRangeException(nameof(function), "The function type is 0 to 4.");

    /// <summary>Creates a parametric curve.</summary>
    public static IccParametricCurve Create(int function, params ImmutableArray<Rational> parameters)
    {
        var count = ParameterCount(function);
        if (parameters.IsDefault || parameters.Length != count)
        {
            throw new ArgumentException($"Function {function} takes {count} parameters.", nameof(parameters));
        }

        return new(function, parameters);
    }

    /// <inheritdoc/>
    public bool Equals(IccParametricCurve? other)
        => other is not null && Function == other.Function && Parameters.AsSpan().SequenceEqual(other.Parameters.AsSpan());

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine(Function, Parameters[0]);

    private protected override Rational[] Shape()
    {
        var p = Parameters;
        var g = p[0];
        if (Function == 0)
        {
            return [g, 1, 0, 0, 0, 0, 0];
        }

        var (a, b) = (p[1], p[2]);
        var threshold = a == 0 ? Rational.Zero : -b / a;
        return Function switch
        {
            1 => [g, a, b, 0, threshold, 0, 0],
            2 => [g, a, b, 0, threshold, p[3], p[3]],
            3 => [g, a, b, p[3], p[4], 0, 0],
            _ => [g, a, b, p[3], p[4], p[5], p[6]],
        };
    }
}
