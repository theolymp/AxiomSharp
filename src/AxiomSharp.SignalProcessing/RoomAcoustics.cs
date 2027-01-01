using System.Runtime.CompilerServices;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Units.Quantities;

namespace AxiomSharp.SignalProcessing;

/// <summary>A boundary surface with its area in m² and its absorption coefficient in $[0, 1]$.</summary>
public readonly record struct RoomSurface(Rational Area, Rational Absorption);

/// <summary>
/// Statistical room acoustics in SI units. The speed of sound $c$ in m/s is always passed (<see cref="SpeedOfSound"/> is the
/// usual value); irrational results are exact expressions, to be evaluated to any number of digits.
/// </summary>
/// <example><code>RoomAcoustics.Sabine(100, [new(130, new Rational(1, 10))], 343).Evaluate(20)   // about 1.2 s</code></example>
public static class RoomAcoustics
{
    /// <summary>343 m/s, the speed of sound in air at about 20 °C.</summary>
    public static Rational SpeedOfSound { get; } = 343;

    /// <summary>The equivalent absorption area $A = \sum_i S_i \alpha_i$ (Sabine's sum).</summary>
    public static Rational AbsorptionArea(params ReadOnlySpan<RoomSurface> surfaces) => Sum(surfaces).Absorbing;

    /// <summary>The reverberation time after Sabine, $T = \frac{24\ln 10}{c}\frac VA$.</summary>
    public static Expression Sabine(Rational volume, ReadOnlySpan<RoomSurface> surfaces, Rational speedOfSound)
    {
        var (_, absorbing) = Sum(surfaces);
        return absorbing.IsZero
            ? throw new ArgumentException("Without absorption the sound does not decay.", nameof(surfaces))
            : C(24 * Positive(volume, nameof(volume)) / (Positive(speedOfSound, nameof(speedOfSound)) * absorbing)) * Expression.Log(C(10));
    }

    /// <summary>
    /// The reverberation time after Eyring, $T = \frac{24\ln 10}{c}\frac{V}{-S\ln(1-\bar\alpha)}$ with the mean absorption
    /// coefficient $\bar\alpha = A/S$, $0 &lt; \bar\alpha &lt; 1$.
    /// </summary>
    public static Expression Eyring(Rational volume, ReadOnlySpan<RoomSurface> surfaces, Rational speedOfSound)
    {
        var (area, absorbing) = Sum(surfaces);
        if (absorbing.IsZero || absorbing == area)
        {
            throw new ArgumentException("The mean absorption coefficient must lie strictly between 0 and 1.", nameof(surfaces));
        }

        return C(24 * Positive(volume, nameof(volume)) / (Positive(speedOfSound, nameof(speedOfSound)) * area))
            * Expression.Log(C(10)) / Expression.Log(C(area / (area - absorbing)));
    }

    /// <summary>The room constant $R = \frac{S\bar\alpha}{1-\bar\alpha} = \frac{AS}{S-A}$ in m².</summary>
    public static Rational RoomConstant(params ReadOnlySpan<RoomSurface> surfaces)
    {
        var (area, absorbing) = Sum(surfaces);
        return absorbing == area
            ? throw new ArgumentException("A totally absorbing room has no finite room constant.", nameof(surfaces))
            : absorbing * area / (area - absorbing);
    }

    /// <summary>
    /// The critical distance $\sqrt{QA/(16\pi)}$, where direct and reverberant sound are equally strong, for the directivity
    /// factor $Q$ and the absorption area (or room constant) $A$.
    /// </summary>
    public static Expression CriticalDistance(Rational directivity, Rational absorptionArea) =>
        Expression.Sqrt(C(Positive(directivity, nameof(directivity)) * Positive(absorptionArea, nameof(absorptionArea)) / 16) / Expression.Pi);

    /// <summary>
    /// The frequency above which three modes fall within the half-power bandwidth $3\ln 10/(\pi T)$ of a mode,
    /// $\sqrt{c^3 T/(4V\ln 10)}$ (from the leading term $4\pi V f^2/c^3$ of the modal density).
    /// </summary>
    public static Expression OverlapFrequency(Rational volume, Expression reverberationTime, Rational speedOfSound)
    {
        ArgumentNullException.ThrowIfNull(reverberationTime);
        if (reverberationTime.GetVariables().IsEmpty && !reverberationTime.Evaluate(40).IsPositive)
        {
            throw new ArgumentOutOfRangeException(nameof(reverberationTime), reverberationTime, "The reverberation time must be positive.");
        }
        var c = Positive(speedOfSound, nameof(speedOfSound));
        return Expression.Sqrt(C(c * c * c / (4 * Positive(volume, nameof(volume)))) * reverberationTime / Expression.Log(C(10)));
    }

    /// <summary>
    /// The sound pressure level of a source with the sound power level $L_W$ (re 1 pW) at the distance $r$ in free space,
    /// $L_W + 10\log_{10}\frac{Q}{4\pi r^2}$ (for a characteristic impedance of 400 Pa·s/m).
    /// </summary>
    public static Expression FreeFieldPressureLevel(Rational soundPowerLevel, Rational distance, Rational directivity) =>
        C(soundPowerLevel) + Decibels(Direct(distance, directivity));

    /// <summary>The same in a room with the room constant $R$: $L_W + 10\log_{10}\big(\frac{Q}{4\pi r^2} + \frac4R\big)$.</summary>
    public static Expression RoomPressureLevel(Rational soundPowerLevel, Rational distance, Rational directivity, Rational roomConstant) =>
        C(soundPowerLevel) + Decibels(Direct(distance, directivity) + C(4 / Positive(roomConstant, nameof(roomConstant))));

    /// <summary>The travel time $d/c$ in seconds.</summary>
    public static Rational Delay(Rational distance, Rational speedOfSound) => distance.IsNegative
        ? throw new ArgumentOutOfRangeException(nameof(distance), distance, "The distance must not be negative.")
        : distance / Positive(speedOfSound, nameof(speedOfSound));

    /// <summary>The distance $ct$ travelled in the time $t$.</summary>
    public static Rational Distance(Rational time, Rational speedOfSound) => time.IsNegative
        ? throw new ArgumentOutOfRangeException(nameof(time), time, "The time must not be negative.")
        : time * Positive(speedOfSound, nameof(speedOfSound));

    /// <summary>The delay $r/c$ for quantities: <c>RoomAcoustics.Delay(3.43.Meters(), 343.MetersPerSecond())</c>. A plain number is in m or m/s.</summary>
    [OverloadResolutionPriority(-1)]
    public static Duration<Rational> Delay(Si<Length> distance, Si<Speed> speedOfSound) =>
        new(Delay(Number(distance, nameof(distance)), Number(speedOfSound, nameof(speedOfSound))), DurationUnit.Second);

    /// <summary>The distance $ct$ for quantities: <c>RoomAcoustics.Distance(10.Milliseconds(), 343.MetersPerSecond())</c>. A plain number is in s or m/s.</summary>
    [OverloadResolutionPriority(-1)]
    public static Length<Rational> Distance(Si<Duration> time, Si<Speed> speedOfSound) =>
        new(Distance(Number(time, nameof(time)), Number(speedOfSound, nameof(speedOfSound))), LengthUnit.Meter);

    // a quantity given for a computation with rational numbers
    internal static Rational Number<TKind>(Si<TKind> quantity, string name)
        where TKind : ISiKind
    {
        var given = quantity.ValueOrNull ?? throw new ArgumentNullException(name, $"No {TKind.Name} was given for {name}.");
        return given.Simplify() is ConstantExpression { IsApproximate: false, Value: var value }
            ? value
            : throw new ArgumentException($"The {TKind.Name} {name} needs a rational number of SI units, not {given}.", name);
    }

    private static Expression Direct(Rational distance, Rational directivity)
    {
        var r = Positive(distance, nameof(distance));
        return C(Positive(directivity, nameof(directivity)) / (4 * r * r)) / Expression.Pi;
    }

    private static Expression Decibels(Expression ratio) => C(10) * Expression.Log(ratio) / Expression.Log(C(10));

    private static (Rational Area, Rational Absorbing) Sum(ReadOnlySpan<RoomSurface> surfaces)
    {
        if (surfaces.IsEmpty)
        {
            throw new ArgumentException("At least one surface is needed.", nameof(surfaces));
        }

        var (area, absorbing) = (Rational.Zero, Rational.Zero);
        foreach (var (s, a) in surfaces)
        {
            if (!s.IsPositive || a.IsNegative || a > 1)
            {
                throw new ArgumentOutOfRangeException(nameof(surfaces), "Areas must be positive, absorption coefficients in [0, 1].");
            }

            area += s;
            absorbing += s * a;
        }

        return (area, absorbing);
    }

    internal static Rational Positive(Rational value, string name) => value.IsPositive
        ? value
        : throw new ArgumentOutOfRangeException(name, value, "The value must be positive.");

    private static Expression C(Rational r) => Expression.Constant(r);
}

/// <summary>Which of the three indices of a room mode are non-zero: one, two or three.</summary>
public enum RoomModeKind
{
    /// <summary>One index: a wave between two opposite walls.</summary>
    Axial,

    /// <summary>Two indices.</summary>
    Tangential,

    /// <summary>Three indices.</summary>
    Oblique,
}

/// <summary>A mode of a rectangular room.</summary>
/// <param name="Nx">Half waves along the length.</param>
/// <param name="Ny">Half waves along the width.</param>
/// <param name="Nz">Half waves along the height.</param>
/// <param name="Frequency">The frequency in Hz as an exact expression.</param>
/// <param name="FrequencySquared">Its square, a rational, by which modes are compared.</param>
/// <param name="Degeneracy">The number of listed modes with this frequency.</param>
public sealed record RoomMode(int Nx, int Ny, int Nz, Expression Frequency, Rational FrequencySquared, int Degeneracy)
{
    /// <summary>Axial, tangential or oblique.</summary>
    public RoomModeKind Kind => (RoomModeKind)(Math.Min(Nx, 1) + Math.Min(Ny, 1) + Math.Min(Nz, 1) - 1);
}

/// <summary>A rectangular room with rigid walls; dimensions in m.</summary>
public sealed class RectangularRoom
{
    /// <summary>The largest number of index triples that <see cref="Modes"/> searches.</summary>
    public const int MaxSearch = 1_000_000;

    /// <summary>Creates the room from its length, width and height.</summary>
    public RectangularRoom(Rational length, Rational width, Rational height)
    {
        Length = RoomAcoustics.Positive(length, nameof(length));
        Width = RoomAcoustics.Positive(width, nameof(width));
        Height = RoomAcoustics.Positive(height, nameof(height));
    }

    /// <summary>A room from lengths: <c>new RectangularRoom(5.Meters(), 400.Centimeters(), 3)</c>. A plain number is in m.</summary>
    [OverloadResolutionPriority(-1)]
    public RectangularRoom(Si<Length> length, Si<Length> width, Si<Length> height)
        : this(RoomAcoustics.Number(length, nameof(length)), RoomAcoustics.Number(width, nameof(width)), RoomAcoustics.Number(height, nameof(height)))
    {
    }

    /// <summary>The length.</summary>
    public Rational Length { get; }

    /// <summary>The width.</summary>
    public Rational Width { get; }

    /// <summary>The height.</summary>
    public Rational Height { get; }

    /// <summary>The volume.</summary>
    public Rational Volume => Length * Width * Height;

    /// <summary>The area of floor, ceiling and walls.</summary>
    public Rational SurfaceArea => 2 * (Length * Width + Length * Height + Width * Height);

    /// <summary>The frequency $\frac c2\sqrt{(n_x/L_x)^2 + (n_y/L_y)^2 + (n_z/L_z)^2}$ of a mode.</summary>
    public Expression ModeFrequency(int nx, int ny, int nz, Rational speedOfSound)
    {
        if (nx < 0 || ny < 0 || nz < 0 || (nx | ny | nz) == 0)
        {
            throw new ArgumentOutOfRangeException(nameof(nx), "The indices must not be negative and not all zero.");
        }

        return Expression.Sqrt(Expression.Constant(Square(nx, ny, nz, RoomAcoustics.Positive(speedOfSound, nameof(speedOfSound)))));
    }

    /// <summary>The frequency of one mode for a speed quantity; a plain number is in m/s. The result is in Hz.</summary>
    [OverloadResolutionPriority(-1)]
    public Expression ModeFrequency(int nx, int ny, int nz, Si<Speed> speedOfSound) =>
        ModeFrequency(nx, ny, nz, RoomAcoustics.Number(speedOfSound, nameof(speedOfSound)));

    /// <summary>The modes up to a frequency: <c>room.Modes(100.Hertz(), 343.MetersPerSecond())</c>. A plain number is in Hz or m/s.</summary>
    [OverloadResolutionPriority(-1)]
    public IReadOnlyList<RoomMode> Modes(Si<Frequency> maxFrequency, Si<Speed> speedOfSound) =>
        Modes(RoomAcoustics.Number(maxFrequency, nameof(maxFrequency)), RoomAcoustics.Number(speedOfSound, nameof(speedOfSound)));

    /// <summary>
    /// All modes up to and including <paramref name="maxFrequency"/>, sorted by frequency (then by the indices). The bound and
    /// the degeneracies are decided exactly on the squared frequencies.
    /// </summary>
    public IReadOnlyList<RoomMode> Modes(Rational maxFrequency, Rational speedOfSound)
    {
        var f = RoomAcoustics.Positive(maxFrequency, nameof(maxFrequency));
        var c = RoomAcoustics.Positive(speedOfSound, nameof(speedOfSound));
        var (x, y, z) = (Bound(Length), Bound(Width), Bound(Height));
        if ((x + 1) * (y + 1) * (z + 1) > MaxSearch)
        {
            throw new ArgumentOutOfRangeException(nameof(maxFrequency), maxFrequency, "Too many modes; lower the frequency.");
        }

        var found = new List<(Rational Square, int Nx, int Ny, int Nz)>();
        var limit = f * f;
        for (int i = 0; i <= (int)x.Numerator; i++)
        {
            for (int j = 0; j <= (int)y.Numerator; j++)
            {
                for (int k = 0; k <= (int)z.Numerator; k++)
                {
                    var square = Square(i, j, k, c);
                    if (square > limit)
                    {
                        break;
                    }

                    if ((i | j | k) != 0)
                    {
                        found.Add((square, i, j, k));
                    }
                }
            }
        }

        found.Sort();
        var counts = found.CountBy(m => m.Square).ToDictionary();
        return [.. found.Select(m => new RoomMode(m.Nx, m.Ny, m.Nz, Expression.Sqrt(Expression.Constant(m.Square)), m.Square, counts[m.Square]))];

        Rational Bound(Rational dimension) => Rational.Floor(2 * f * dimension / c);
    }

    /// <summary>
    /// The smooth estimate of the number of modes up to $f$,
    /// $\frac{4\pi V f^3}{3c^3} + \frac{\pi S f^2}{4c^2} + \frac{L f}{8c}$ with the total edge length $L$.
    /// </summary>
    public Expression EstimatedModeCount(Rational frequency, Rational speedOfSound)
    {
        var u = RoomAcoustics.Positive(frequency, nameof(frequency)) / RoomAcoustics.Positive(speedOfSound, nameof(speedOfSound));
        var edges = 4 * (Length + Width + Height);
        return Expression.Constant(4 * Volume * u * u * u / 3 + SurfaceArea * u * u / 4) * Expression.Pi
            + Expression.Constant(edges * u / 8);
    }

    private Rational Square(int nx, int ny, int nz, Rational c)
    {
        var (a, b, h) = (nx / Length, ny / Width, nz / Height);
        return c * c / 4 * (a * a + b * b + h * h);
    }
}
