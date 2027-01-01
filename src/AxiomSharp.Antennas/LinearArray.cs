using System.Numerics;

namespace AxiomSharp.Antennas;

/// <summary>A zero of an array factor: the direction cosine $u = \cos\theta$.</summary>
/// <param name="CosTheta">$\cos\theta$ of the zero.</param>
/// <param name="IsExact">False when the value rests on a rounded polynomial root.</param>
public sealed record ArrayZero(Expression CosTheta, bool IsExact = true);

/// <summary>
/// Isotropic sources on the $z$ axis: positions $z_n$ in wavelengths, amplitudes $w_n$ and phases $p_n$ in turns. With
/// $u = \cos\theta$ the array factor is
/// $$AF(\theta) = \sum_n w_n\, e^{2\pi i (z_n u + p_n)}.$$
/// </summary>
public sealed partial record LinearArray
{
    /// <summary>The largest number of sources.</summary>
    public const int MaxCount = 200;

    private enum Law
    {
        General,
        Uniform,
        Chebyshev,
    }

    private readonly Law _law;
    private readonly Expression? _x0;        // Chebyshev parameter
    private readonly Expression? _steering;  // c with p_n = -z_n c, null for other phases

    private LinearArray(ImmutableArray<Expression> positions, ImmutableArray<Expression> weights, ImmutableArray<Expression> phases,
        Expression? steering, Law law = Law.General, Expression? x0 = null)
    {
        if (positions.Length is < 1 or > MaxCount)
        {
            throw new ArgumentException($"An array has 1 to {MaxCount} sources.", nameof(positions));
        }

        if (weights.Length != positions.Length || phases.Length != positions.Length)
        {
            throw new ArgumentException("One weight and one phase per position.", nameof(weights));
        }

        (Positions, Weights, Phases, _steering, _law, _x0) = (positions, weights, phases, steering, law, x0);
    }

    /// <summary>Positions $z_n$ in wavelengths.</summary>
    public ImmutableArray<Expression> Positions { get; }

    /// <summary>Real amplitudes $w_n$.</summary>
    public ImmutableArray<Expression> Weights { get; }

    /// <summary>Phases $p_n$ in turns (1 = a full cycle).</summary>
    public ImmutableArray<Expression> Phases { get; }

    /// <summary>The number of sources.</summary>
    public int Count => Positions.Length;

    private static Expression N(long n, long d = 1) => Expression.Constant(new Rational(n, d));

    private static ImmutableArray<Expression> Zeroes(int n) => [.. Enumerable.Repeat(N(0), n)];

    private static ImmutableArray<Expression> Grid(int n, Expression spacing)
    {
        ArgumentNullException.ThrowIfNull(spacing);
        ArgumentOutOfRangeException.ThrowIfLessThan(n, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(n, MaxCount);
        if (spacing.Tidy() is ConstantExpression { Value: var d } && d <= Rational.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(spacing), d, "A spacing is positive.");
        }

        // centred on the origin
        return [.. Enumerable.Range(0, n).Select(i => (N((2 * i) - n + 1, 2) * spacing).Tidy())];
    }

    /// <summary>Arbitrary positions (wavelengths) and amplitudes, all in phase.</summary>
    public static LinearArray Of(IEnumerable<Expression> positions, IEnumerable<Expression> weights)
    {
        ArgumentNullException.ThrowIfNull(positions);
        ArgumentNullException.ThrowIfNull(weights);
        ImmutableArray<Expression> z = [.. positions];
        return new(z, [.. weights], Zeroes(z.Length), N(0));
    }

    /// <summary>Positions given with their unit and amplitudes, all in phase; a plain wavelength is in metres.</summary>
    public static LinearArray Of(IEnumerable<PhysicalLength> positions, IEnumerable<Expression> weights, Si<LengthKind> wavelength)
    {
        ArgumentNullException.ThrowIfNull(positions);
        var metres = Wavelengths.Of(wavelength);
        return Of(positions.Select(z => Wavelengths.Count(z, metres, positive: false, nameof(positions))), weights);
    }

    /// <summary>The same with the wavelength (a length) or the frequency given as a <see cref="Quantity"/>; its unit decides.</summary>
    /// <exception cref="ArgumentException">The unit is neither a length nor a frequency.</exception>
    public static LinearArray Of(IEnumerable<PhysicalLength> positions, IEnumerable<Expression> weights, Quantity wavelengthOrFrequency) =>
        Wavelengths.IsFrequency(wavelengthOrFrequency, nameof(wavelengthOrFrequency))
            ? Of(positions, weights, (Si<FrequencyKind>)wavelengthOrFrequency)
            : Of(positions, weights, (Si<LengthKind>)wavelengthOrFrequency);

    /// <summary>Positions given with their unit and amplitudes, all in phase; a plain frequency is in hertz, wavelength in vacuum.</summary>
    public static LinearArray Of(IEnumerable<PhysicalLength> positions, IEnumerable<Expression> weights, Si<FrequencyKind> frequency)
    {
        ArgumentNullException.ThrowIfNull(positions);
        var metres = Wavelengths.OfFrequency(frequency);
        return Of(positions.Select(z => Wavelengths.Count(z, metres, positive: false, nameof(positions))), weights);
    }

    /// <summary>$n$ equal sources with the given spacing.</summary>
    public static LinearArray Uniform(int n, Expression spacing) =>
        new(Grid(n, spacing), [.. Enumerable.Repeat(N(1), n)], Zeroes(n), N(0), Law.Uniform);

    /// <summary><see cref="Uniform(int, Expression)"/> with a spacing given with its unit; a plain wavelength is in metres.</summary>
    public static LinearArray Uniform(int n, PhysicalLength spacing, Si<LengthKind> wavelength) =>
        Uniform(n, Wavelengths.Count(spacing, Wavelengths.Of(wavelength), positive: true, nameof(spacing)));

    /// <summary>The same with the wavelength (a length) or the frequency given as a <see cref="Quantity"/>; its unit decides.</summary>
    /// <exception cref="ArgumentException">The unit is neither a length nor a frequency.</exception>
    public static LinearArray Uniform(int n, PhysicalLength spacing, Quantity wavelengthOrFrequency) =>
        Wavelengths.IsFrequency(wavelengthOrFrequency, nameof(wavelengthOrFrequency))
            ? Uniform(n, spacing, (Si<FrequencyKind>)wavelengthOrFrequency)
            : Uniform(n, spacing, (Si<LengthKind>)wavelengthOrFrequency);

    /// <summary><see cref="Uniform(int, Expression)"/> with a spacing given with its unit; a plain frequency is in hertz, wavelength in vacuum.</summary>
    public static LinearArray Uniform(int n, PhysicalLength spacing, Si<FrequencyKind> frequency) =>
        Uniform(n, Wavelengths.Count(spacing, Wavelengths.OfFrequency(frequency), positive: true, nameof(spacing)));

    /// <summary>Binomial amplitudes $\binom{n-1}{k}$: $|AF| = |2\cos(\psi/2)|^{n-1}$.</summary>
    public static LinearArray Binomial(int n, Expression spacing)
    {
        var grid = Grid(n, spacing);
        var weights = ImmutableArray.CreateBuilder<Expression>(n);
        var c = BigInteger.One;
        for (int k = 0; k < n; k++)
        {
            weights.Add(Expression.Constant(new Rational(c)));
            c = c * (n - 1 - k) / (k + 1);
        }

        return new(grid, weights.ToImmutable(), Zeroes(n), N(0));
    }

    /// <summary><see cref="Binomial(int, Expression)"/> with a spacing given with its unit; a plain wavelength is in metres.</summary>
    public static LinearArray Binomial(int n, PhysicalLength spacing, Si<LengthKind> wavelength) =>
        Binomial(n, Wavelengths.Count(spacing, Wavelengths.Of(wavelength), positive: true, nameof(spacing)));

    /// <summary>The same with the wavelength (a length) or the frequency given as a <see cref="Quantity"/>; its unit decides.</summary>
    /// <exception cref="ArgumentException">The unit is neither a length nor a frequency.</exception>
    public static LinearArray Binomial(int n, PhysicalLength spacing, Quantity wavelengthOrFrequency) =>
        Wavelengths.IsFrequency(wavelengthOrFrequency, nameof(wavelengthOrFrequency))
            ? Binomial(n, spacing, (Si<FrequencyKind>)wavelengthOrFrequency)
            : Binomial(n, spacing, (Si<LengthKind>)wavelengthOrFrequency);

    /// <summary><see cref="Binomial(int, Expression)"/> with a spacing given with its unit; a plain frequency is in hertz, wavelength in vacuum.</summary>
    public static LinearArray Binomial(int n, PhysicalLength spacing, Si<FrequencyKind> frequency) =>
        Binomial(n, Wavelengths.Count(spacing, Wavelengths.OfFrequency(frequency), positive: true, nameof(spacing)));

    /// <summary>
    /// Dolph-Chebyshev amplitudes with main lobe to side lobe amplitude ratio $R \gt 1$, a rational or algebraic number.
    /// Then $AF = T_M(x_0\cos(\psi/2))$, $M = n-1$, with
    /// $x_0 = \tfrac12\big((R+\sqrt{R^2-1})^{1/M} + (R-\sqrt{R^2-1})^{1/M}\big)$.
    /// </summary>
    public static LinearArray Chebyshev(int n, Expression spacing, Expression ratio)
    {
        ArgumentNullException.ThrowIfNull(ratio);
        ArgumentOutOfRangeException.ThrowIfLessThan(n, 2);
        if (ratio.Tidy() is ConstantExpression { Value: var r } && r <= Rational.One)
        {
            throw new ArgumentOutOfRangeException(nameof(ratio), r, "The ratio is larger than 1.");
        }

        var root = Expression.Sqrt((ratio * ratio) - 1);
        var exponent = N(1, n - 1);
        var x0 = (N(1, 2) * (Expression.Pow(ratio + root, exponent) + Expression.Pow(ratio - root, exponent))).Tidy();
        return ChebyshevAt(n, spacing, x0);
    }

    /// <summary><see cref="Chebyshev(int, Expression, Expression)"/> with a spacing given with its unit; a plain wavelength is in metres.</summary>
    public static LinearArray Chebyshev(int n, PhysicalLength spacing, Si<LengthKind> wavelength, Expression ratio) =>
        Chebyshev(n, Wavelengths.Count(spacing, Wavelengths.Of(wavelength), positive: true, nameof(spacing)), ratio);

    /// <summary>The same with the wavelength (a length) or the frequency given as a <see cref="Quantity"/>; its unit decides.</summary>
    /// <exception cref="ArgumentException">The unit is neither a length nor a frequency.</exception>
    public static LinearArray Chebyshev(int n, PhysicalLength spacing, Quantity wavelengthOrFrequency, Expression ratio) =>
        Wavelengths.IsFrequency(wavelengthOrFrequency, nameof(wavelengthOrFrequency))
            ? Chebyshev(n, spacing, (Si<FrequencyKind>)wavelengthOrFrequency, ratio)
            : Chebyshev(n, spacing, (Si<LengthKind>)wavelengthOrFrequency, ratio);

    /// <summary><see cref="Chebyshev(int, Expression, Expression)"/> with a spacing given with its unit; a plain frequency is in hertz, wavelength in vacuum.</summary>
    public static LinearArray Chebyshev(int n, PhysicalLength spacing, Si<FrequencyKind> frequency, Expression ratio) =>
        Chebyshev(n, Wavelengths.Count(spacing, Wavelengths.OfFrequency(frequency), positive: true, nameof(spacing)), ratio);

    /// <summary>
    /// Dolph-Chebyshev amplitudes from the parameter $x_0 \gt 1$: rational amplitudes for rational $x_0$, side lobe ratio
    /// $R = T_{n-1}(x_0)$ (<see cref="SideLobeRatio"/>).
    /// </summary>
    public static LinearArray ChebyshevAt(int n, Expression spacing, Expression x0)
    {
        ArgumentNullException.ThrowIfNull(x0);
        ArgumentOutOfRangeException.ThrowIfLessThan(n, 2);
        var grid = Grid(n, spacing);
        if (x0.Tidy() is ConstantExpression { Value: var x } && x <= Rational.One)
        {
            throw new ArgumentOutOfRangeException(nameof(x0), x, "x0 is larger than 1.");
        }

        int m = n - 1;
        var t = ChebyshevCoefficients(m);
        var weights = ImmutableArray.CreateBuilder<Expression>(n);
        for (int k = 0; k < n; k++)
        {
            // the term x0^j cos^j(psi/2) spreads binomially over the positions
            int offset = Math.Abs((2 * k) - m);
            Expression sum = N(0);
            for (int j = offset; j <= m; j += 2)
            {
                var factor = new Rational(t[j] * Binomial(j, (j - offset) / 2), BigInteger.One << j);
                var power = x0 is ConstantExpression { Value: var v }
                    ? Expression.Constant(factor * Rational.Pow(v, j))
                    : Expression.Constant(factor) * Expression.Pow(x0, N(j));
                sum += power;
            }

            weights.Add(sum.Tidy());
        }

        return new(grid, weights.ToImmutable(), Zeroes(n), N(0), Law.Chebyshev, x0);
    }

    private static BigInteger[] ChebyshevCoefficients(int m)
    {
        BigInteger[] previous = [1], current = [0, 1];
        if (m == 0)
        {
            return previous;
        }

        for (int k = 2; k <= m; k++)
        {
            var next = new BigInteger[k + 1];
            for (int i = 0; i < current.Length; i++)
            {
                next[i + 1] += 2 * current[i];
            }

            for (int i = 0; i < previous.Length; i++)
            {
                next[i] -= previous[i];
            }

            (previous, current) = (current, next);
        }

        return current;
    }

    private static BigInteger Binomial(int n, int k)
    {
        var c = BigInteger.One;
        for (int i = 0; i < k; i++)
        {
            c = c * (n - i) / (i + 1);
        }

        return c;
    }

    /// <summary><see cref="ChebyshevAt(int, Expression, Expression)"/> with a spacing given with its unit; a plain wavelength is in metres.</summary>
    public static LinearArray ChebyshevAt(int n, PhysicalLength spacing, Si<LengthKind> wavelength, Expression x0) =>
        ChebyshevAt(n, Wavelengths.Count(spacing, Wavelengths.Of(wavelength), positive: true, nameof(spacing)), x0);

    /// <summary>The same with the wavelength (a length) or the frequency given as a <see cref="Quantity"/>; its unit decides.</summary>
    /// <exception cref="ArgumentException">The unit is neither a length nor a frequency.</exception>
    public static LinearArray ChebyshevAt(int n, PhysicalLength spacing, Quantity wavelengthOrFrequency, Expression x0) =>
        Wavelengths.IsFrequency(wavelengthOrFrequency, nameof(wavelengthOrFrequency))
            ? ChebyshevAt(n, spacing, (Si<FrequencyKind>)wavelengthOrFrequency, x0)
            : ChebyshevAt(n, spacing, (Si<LengthKind>)wavelengthOrFrequency, x0);

    /// <summary><see cref="ChebyshevAt(int, Expression, Expression)"/> with a spacing given with its unit; a plain frequency is in hertz, wavelength in vacuum.</summary>
    public static LinearArray ChebyshevAt(int n, PhysicalLength spacing, Si<FrequencyKind> frequency, Expression x0) =>
        ChebyshevAt(n, Wavelengths.Count(spacing, Wavelengths.OfFrequency(frequency), positive: true, nameof(spacing)), x0);

    /// <summary>The main to side lobe amplitude ratio $T_{n-1}(x_0)$ of a Chebyshev array, otherwise null.</summary>
    public Expression? SideLobeRatio
    {
        get
        {
            if (_law != Law.Chebyshev)
            {
                return null;
            }

            var t = ChebyshevCoefficients(Count - 1);
            Expression sum = N(0);
            for (int j = 0; j < t.Length; j++)
            {
                if (!t[j].IsZero)
                {
                    sum += _x0 is ConstantExpression { Value: var v }
                        ? Expression.Constant(new Rational(t[j]) * Rational.Pow(v, j))
                        : Expression.Constant(new Rational(t[j])) * Expression.Pow(_x0!, N(j));
                }
            }

            return sum.Tidy();
        }
    }

    /// <summary>The same positions with other amplitudes (phases are kept).</summary>
    public LinearArray WithWeights(params Expression[] weights)
    {
        ArgumentNullException.ThrowIfNull(weights);
        return new(Positions, [.. weights], Phases, _steering);
    }

    /// <summary>Arbitrary phases in turns.</summary>
    public LinearArray WithPhases(params Expression[] turns)
    {
        ArgumentNullException.ThrowIfNull(turns);
        return new(Positions, Weights, [.. turns], null, _law, _x0);
    }

    /// <summary>Phases given as angles (a full turn is $360^\circ$), converted exactly to turns.</summary>
    public LinearArray WithPhases<TNumber>(params Angle<TNumber>[] angles)
        where TNumber : System.Numerics.INumber<TNumber>, IComparable<TNumber>
    {
        ArgumentNullException.ThrowIfNull(angles);
        return WithPhases([.. angles.Select(a => (((Si<AngleKind>)a).Value * Expression.Pow(Expression.Pi, -1) / 2).Tidy())]);
    }

    /// <summary>Steers the main beam to $\cos\theta_0 = c$, $|c| \le 1$: phases $p_n = -z_n c$.</summary>
    public LinearArray SteeredTo(Expression cosTheta0)
    {
        ArgumentNullException.ThrowIfNull(cosTheta0);
        if (cosTheta0.Tidy() is ConstantExpression { Value: var c } && Rational.Abs(c) > Rational.One)
        {
            throw new ArgumentOutOfRangeException(nameof(cosTheta0), c, "A direction cosine lies in [-1, 1].");
        }

        return new(Positions, Weights, [.. Positions.Select(z => (N(-1) * z * cosTheta0).Tidy())], cosTheta0.Tidy(), _law, _x0);
    }

    /// <summary>The array factor at the direction cosine $u$, real and imaginary part.</summary>
    public ComplexExpression FactorAt(Expression u)
    {
        ArgumentNullException.ThrowIfNull(u);
        Expression re = N(0), im = N(0);
        for (int n = 0; n < Count; n++)
        {
            var angle = (2 * Fn.Pi * ((Positions[n] * u) + Phases[n])).Tidy();
            re += Weights[n] * Fn.Cos(angle);
            im += Weights[n] * Fn.Sin(angle);
        }

        return new(re.Tidy(), im.Tidy());
    }

    /// <summary>The array factor at the angle $\theta$ from the axis (a plain number is in radians).</summary>
    public ComplexExpression Factor(Si<AngleKind> theta) => FactorAt(Fn.Cos(Wavelengths.Angle(theta, nameof(theta))));

    /// <summary>$|AF(\theta)|^2$.</summary>
    public Expression Power(Si<AngleKind> theta)
    {
        var f = Factor(theta);
        return ((f.Real * f.Real) + (f.Imaginary * f.Imaginary)).Tidy();
    }

    /// <summary>Pattern multiplication: an element lying along the array axis times the array factor.</summary>
    public ComplexExpression Pattern(Antenna element, Si<AngleKind> theta)
    {
        CheckElement(element);
        return element.Pattern(theta) * Factor(theta);
    }

    private static void CheckElement(Antenna element)
    {
        ArgumentNullException.ThrowIfNull(element);
        if (element.Kind == AntennaKind.Monopole)
        {
            throw new NotSupportedException("A monopole stands on a ground plane and cannot be stacked along the axis.");
        }
    }

    /// <summary>The spacing $d$ of equally spaced sources in ascending order, otherwise null.</summary>
    public Expression? Spacing
    {
        get
        {
            if (Count < 2)
            {
                return null;
            }

            var d = (Positions[1] - Positions[0]).Tidy();
            for (int n = 2; n < Count; n++)
            {
                if (!(Positions[n] - Positions[0] - (n * d)).Tidy().Equals(N(0)))
                {
                    return null;
                }
            }

            return d;
        }
    }

    private Expression UniformSpacing() => Spacing ?? throw new InvalidOperationException("Equally spaced sources are needed.");

    /// <summary>
    /// The array factor of equally spaced sources as a polynomial $\sum_n w_n z^n$ in $z = e^{i\psi}$,
    /// $\psi = 2\pi(d\cos\theta + \delta)$, up to a factor of modulus 1; $\delta$ is the common phase step.
    /// </summary>
    public Expression Polynomial(VariableExpression z)
    {
        ArgumentNullException.ThrowIfNull(z);
        UniformSpacing();
        PhaseStep();
        Expression sum = N(0);
        for (int n = 0; n < Count; n++)
        {
            sum += Weights[n] * Expression.Pow(z, N(n));
        }

        return sum.Tidy();
    }

    private Expression PhaseStep()
    {
        var step = Count < 2 ? N(0) : (Phases[1] - Phases[0]).Tidy();
        for (int n = 2; n < Count; n++)
        {
            if (!(Phases[n] - Phases[0] - (n * step)).Tidy().Equals(N(0)))
            {
                throw new InvalidOperationException("A constant phase step between neighbours is needed.");
            }
        }

        return step;
    }

    /// <summary>
    /// The limit for the spacing without grating lobes when the beam points to $\cos\theta_0 = c$:
    /// no further maximum of full height appears iff $d \lt 1/(1+|c|)$.
    /// </summary>
    public static Expression GratingLimit(Expression cosTheta0)
    {
        ArgumentNullException.ThrowIfNull(cosTheta0);
        return (1 / (1 + Expression.Abs(cosTheta0))).Tidy();
    }

    private Rational NumberOf(Expression e, string what) => e.Tidy() is ConstantExpression { Value: var v }
        ? v
        : throw new InvalidOperationException($"A number is needed as {what}, not {e}.");

    /// <summary>
    /// The directions $\cos\theta = c + m/d$, $m \ne 0$, in $[-1, 1]$ where the array factor reaches the height of the main
    /// beam again. Needs numbers for the spacing and the steering.
    /// </summary>
    public ImmutableArray<Rational> GratingLobes()
    {
        var d = NumberOf(UniformSpacing(), "spacing");
        var c = -NumberOf(PhaseStep(), "phase step") / d;
        CheckAperture(d * (Count - 1));
        var result = ImmutableArray.CreateBuilder<Rational>();
        for (var m = Rational.Ceiling((-1 - c) * d); m <= Rational.Floor((1 - c) * d); m += 1)
        {
            if (!m.IsZero)
            {
                result.Add(c + (m / d));
            }
        }

        return result.ToImmutable();
    }

    private static void CheckAperture(Rational length)
    {
        if (Rational.Abs(length) > 200)
        {
            throw new InvalidOperationException("Zeros, lobes and searches are computed for arrays up to 200 wavelengths.");
        }
    }
}
