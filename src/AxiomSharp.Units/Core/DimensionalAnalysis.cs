using System.Numerics;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Units.Quantities;

namespace AxiomSharp.Units.Core;

/// <summary>
/// Represents the dimensional structure of a physical quantity using SI base dimensions.
///.
/// </summary>
public readonly record struct Dimensions
{
    // Unset exponents (new() { Length = 1 }) are default(Rational), which is 0.
    private readonly Rational _l;
    private readonly Rational _m;
    private readonly Rational _t;
    private readonly Rational _i;
    private readonly Rational _th;
    private readonly Rational _n;
    private readonly Rational _j;


    /// <summary>Exponent of the Length dimension [L] (an exact rational number, usually an integer).</summary>
    public Rational Length { get => _l; init => _l = value; }

    /// <summary>Exponent of the Mass dimension [M] (an exact rational number, usually an integer).</summary>
    public Rational Mass { get => _m; init => _m = value; }

    /// <summary>Exponent of the Time dimension [T] (an exact rational number, usually an integer).</summary>
    public Rational Time { get => _t; init => _t = value; }

    /// <summary>Exponent of the Electric current dimension [I] (an exact rational number, usually an integer).</summary>
    public Rational ElectricCurrent { get => _i; init => _i = value; }

    /// <summary>Exponent of the Thermodynamic temperature dimension [Θ] (an exact rational number, usually an integer).</summary>
    public Rational Temperature { get => _th; init => _th = value; }

    /// <summary>Exponent of the Amount of substance dimension [N] (an exact rational number, usually an integer).</summary>
    public Rational AmountOfSubstance { get => _n; init => _n = value; }

    /// <summary>Exponent of the Luminous intensity dimension [J] (an exact rational number, usually an integer).</summary>
    public Rational LuminousIntensity { get => _j; init => _j = value; }

    /// <summary>
    /// Dimensionless constant (all exponents are 0)
    /// </summary>
    public static readonly Dimensions Dimensionless = new();

    /// <summary>
    /// Standard SI base dimensions
    /// </summary>
    public static readonly Dimensions LengthDimension = new() { Length = 1 };
    /// <summary>Dimension of the base quantity $[M]$: exponent 1 in Mass, 0 elsewhere.</summary>
    public static readonly Dimensions MassDimension = new() { Mass = 1 };
    /// <summary>Dimension of the base quantity $[T]$: exponent 1 in Time, 0 elsewhere.</summary>
    public static readonly Dimensions TimeDimension = new() { Time = 1 };
    /// <summary>Dimension of the base quantity $[I]$: exponent 1 in ElectricCurrent, 0 elsewhere.</summary>
    public static readonly Dimensions ElectricCurrentDimension = new() { ElectricCurrent = 1 };
    /// <summary>Dimension of the base quantity $[\Theta]$: exponent 1 in Temperature, 0 elsewhere.</summary>
    public static readonly Dimensions TemperatureDimension = new() { Temperature = 1 };
    /// <summary>Dimension of the base quantity $[N]$: exponent 1 in AmountOfSubstance, 0 elsewhere.</summary>
    public static readonly Dimensions AmountOfSubstanceDimension = new() { AmountOfSubstance = 1 };
    /// <summary>Dimension of the base quantity $[J]$: exponent 1 in LuminousIntensity, 0 elsewhere.</summary>
    public static readonly Dimensions LuminousIntensityDimension = new() { LuminousIntensity = 1 };

    /// <summary>
    /// Common derived dimensions
    /// </summary>
    public static readonly Dimensions AreaDimension = new() { Length = 2 }; // L²
    /// <summary>Volume: $[V] = \mathrm{L}^3$.</summary>
    public static readonly Dimensions VolumeDimension = new() { Length = 3 }; // L³
    /// <summary>Speed: $[v] = \mathrm{L\,T^{-1}}$.</summary>
    public static readonly Dimensions SpeedDimension = new() { Length = 1, Time = -1 }; // LT⁻¹
    /// <summary>Acceleration: $[a] = \mathrm{L\,T^{-2}}$.</summary>
    public static readonly Dimensions AccelerationDimension = new() { Length = 1, Time = -2 }; // LT⁻²
    /// <summary>Force: $[F] = \mathrm{M\,L\,T^{-2}}$.</summary>
    public static readonly Dimensions ForceDimension = new() { Length = 1, Mass = 1, Time = -2 }; // MLT⁻²
    /// <summary>Energy: $[E] = \mathrm{M\,L^{2}\,T^{-2}}$.</summary>
    public static readonly Dimensions EnergyDimension = new() { Length = 2, Mass = 1, Time = -2 }; // ML²T⁻²
    /// <summary>Power: $[P] = \mathrm{M\,L^{2}\,T^{-3}}$.</summary>
    public static readonly Dimensions PowerDimension = new() { Length = 2, Mass = 1, Time = -3 }; // ML²T⁻³
    /// <summary>Pressure: $[p] = \mathrm{M\,L^{-1}\,T^{-2}}$.</summary>
    public static readonly Dimensions PressureDimension = new() { Length = -1, Mass = 1, Time = -2 }; // ML⁻¹T⁻²
    /// <summary>Electric potential: $[U] = \mathrm{M\,L^{2}\,T^{-3}\,I^{-1}}$.</summary>
    public static readonly Dimensions ElectricPotentialDimension = new() { Length = 2, Mass = 1, Time = -3, ElectricCurrent = -1 }; // ML²T⁻³I⁻¹
    /// <summary>Electric resistance: $[R] = \mathrm{M\,L^{2}\,T^{-3}\,I^{-2}}$.</summary>
    public static readonly Dimensions ElectricResistanceDimension = new() { Length = 2, Mass = 1, Time = -3, ElectricCurrent = -2 }; // ML²T⁻³I⁻²
    /// <summary>Electric charge: $[Q] = \mathrm{T\,I}$.</summary>
    public static readonly Dimensions ElectricChargeDimension = new() { Time = 1, ElectricCurrent = 1 };
    /// <summary>Volumetric flow rate: $[\dot V] = \mathrm{L^{3}\,T^{-1}}$.</summary>
    public static readonly Dimensions VolumetricFlowRateDimension = new() { Length = 3, Time = -1 };
    /// <summary>Frequency: $[f] = \mathrm{T^{-1}}$.</summary>
    public static readonly Dimensions FrequencyDimension = new() { Time = -1 };
    /// <summary>Momentum: $[p] = \mathrm{M\,L\,T^{-1}}$.</summary>
    public static readonly Dimensions MomentumDimension = new() { Length = 1, Mass = 1, Time = -1 };
    /// <summary>Density: $[\rho] = \mathrm{M\,L^{-3}}$.</summary>
    public static readonly Dimensions DensityDimension = new() { Length = -3, Mass = 1 };
    /// <summary>Capacitance: $[C] = \mathrm{M^{-1}\,L^{-2}\,T^{4}\,I^{2}}$.</summary>
    public static readonly Dimensions CapacitanceDimension = new() { Length = -2, Mass = -1, Time = 4, ElectricCurrent = 2 };
    /// <summary>Magnetic flux density: $[B] = \mathrm{M\,T^{-2}\,I^{-1}}$.</summary>
    public static readonly Dimensions MagneticFluxDensityDimension = new() { Mass = 1, Time = -2, ElectricCurrent = -1 };
    /// <summary>Electric field strength: $[E] = \mathrm{M\,L\,T^{-3}\,I^{-1}}$.</summary>
    public static readonly Dimensions ElectricFieldDimension = new() { Length = 1, Mass = 1, Time = -3, ElectricCurrent = -1 };

    /// <summary>
    /// Multiply dimensions (add exponents)
    /// </summary>
    public static Dimensions operator *(Dimensions left, Dimensions right)
    {
        return new Dimensions
        {
            Length = left.Length + right.Length,
            Mass = left.Mass + right.Mass,
            Time = left.Time + right.Time,
            ElectricCurrent = left.ElectricCurrent + right.ElectricCurrent,
            Temperature = left.Temperature + right.Temperature,
            AmountOfSubstance = left.AmountOfSubstance + right.AmountOfSubstance,
            LuminousIntensity = left.LuminousIntensity + right.LuminousIntensity
        };
    }

    /// <summary>
    /// Divide dimensions (subtract exponents)
    /// </summary>
    public static Dimensions operator /(Dimensions left, Dimensions right)
    {
        return new Dimensions
        {
            Length = left.Length - right.Length,
            Mass = left.Mass - right.Mass,
            Time = left.Time - right.Time,
            ElectricCurrent = left.ElectricCurrent - right.ElectricCurrent,
            Temperature = left.Temperature - right.Temperature,
            AmountOfSubstance = left.AmountOfSubstance - right.AmountOfSubstance,
            LuminousIntensity = left.LuminousIntensity - right.LuminousIntensity
        };
    }

    /// <summary>Raises the dimension to an integer power (multiplies all exponents by <paramref name="exponent"/>).</summary>
    public Dimensions Power(int exponent) => Power(new Rational(exponent));

    /// <summary>
    /// Raises the dimension to a rational power (multiplies all exponents by <paramref name="exponent"/>), for example
    /// $(\mathrm{L})^{1/2} = \mathrm{L}^{1/2}$. Exponents stay exact rational numbers.
    /// </summary>
    public Dimensions Power(Rational exponent) => new()
    {
        Length = Length * exponent,
        Mass = Mass * exponent,
        Time = Time * exponent,
        ElectricCurrent = ElectricCurrent * exponent,
        Temperature = Temperature * exponent,
        AmountOfSubstance = AmountOfSubstance * exponent,
        LuminousIntensity = LuminousIntensity * exponent
    };

    /// <summary>Symbols of the seven base dimensions in the order of <see cref="ToArray"/>: L, M, T, I, Θ, N, J.</summary>
    public static IReadOnlyList<string> BaseSymbols { get; } = ["L", "M", "T", "I", "Θ", "N", "J"];

    /// <summary>The seven exponents in the order L, M, T, I, Θ, N, J.</summary>
    public Rational[] ToArray() => [Length, Mass, Time, ElectricCurrent, Temperature, AmountOfSubstance, LuminousIntensity];

    /// <summary>True if every exponent is an integer (the usual case; fractional exponents arise from roots).</summary>
    public bool HasIntegerExponents => ToArray().All(e => e.IsInteger);

    /// <summary>Builds a dimension from the seven exponents in the order L, M, T, I, Θ, N, J.</summary>
    /// <exception cref="ArgumentException">The span does not have seven entries.</exception>
    public static Dimensions FromArray(ReadOnlySpan<Rational> e)
    {
        if (e.Length != 7)
        {
            throw new ArgumentException("Seven exponents (L, M, T, I, Θ, N, J) are required.", nameof(e));
        }

        return new Dimensions
        {
            Length = e[0],
            Mass = e[1],
            Time = e[2],
            ElectricCurrent = e[3],
            Temperature = e[4],
            AmountOfSubstance = e[5],
            LuminousIntensity = e[6]
        };
    }

    /// <summary>Builds a dimension from seven integer exponents in the order L, M, T, I, Θ, N, J.</summary>
    /// <exception cref="ArgumentException">The span does not have seven entries.</exception>
    public static Dimensions FromArray(ReadOnlySpan<int> e)
    {
        if (e.Length != 7)
        {
            throw new ArgumentException("Seven exponents (L, M, T, I, Θ, N, J) are required.", nameof(e));
        }

        var r = new Rational[7];
        for (int i = 0; i < 7; i++)
        {
            r[i] = e[i];
        }

        return FromArray(r);
    }

    /// <summary>The $n$-th root of the dimension: all exponents divided by $n$ ($\sqrt{\mathrm{L}} = \mathrm{L}^{1/2}$).</summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="n"/> is less than 1.</exception>
    public Dimensions Root(int n)
    {
        if (n < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(n));
        }

        return Power(new Rational(1, n));
    }

    /// <summary>
    /// The $n$-th root of the dimension (see <see cref="Root"/>). Always succeeds since the exponents are rational;
    /// use <see cref="HasIntegerExponents"/> on the result to test for integer exponents.
    /// </summary>
    public bool TryRoot(int n, out Dimensions root)
    {
        root = Root(n);
        return true;
    }

    /// <summary>Equality of all seven exponents.</summary>
    public bool Equals(Dimensions other) =>
        Length == other.Length && Mass == other.Mass && Time == other.Time && ElectricCurrent == other.ElectricCurrent
        && Temperature == other.Temperature && AmountOfSubstance == other.AmountOfSubstance && LuminousIntensity == other.LuminousIntensity;

    /// <inheritdoc/>
    public override int GetHashCode() =>
        HashCode.Combine(Length, Mass, Time, ElectricCurrent, Temperature, AmountOfSubstance, LuminousIntensity);

    /// <summary>
    /// Check if dimensions are compatible (equal)
    /// </summary>
    public bool IsCompatibleWith(Dimensions other) => this == other;

    /// <summary>
    /// Check if this is a dimensionless quantity
    /// </summary>
    public bool IsDimensionless => this == Dimensionless;

    /// <summary>
    /// Formats the non-zero exponents, for example <c>M L T⁻²</c> for a force, or <c>1</c> if dimensionless. Integer
    /// exponents are written as superscripts, fractional ones as <c>^(p/q)</c> (<c>L^(1/2)</c>, <c>T^(-3/2)</c>).
    /// </summary>
    public override string ToString()
    {
        var parts = new List<string>();
        var e = ToArray();
        for (int i = 0; i < 7; i++)
        {
            if (!e[i].IsZero)
            {
                parts.Add(FormatDimension(BaseSymbols[i], e[i]));
            }
        }

        return parts.Count == 0 ? "1" : string.Join(" ", parts);
    }

    private static string FormatDimension(string symbol, Rational exponent)
    {
        if (!exponent.IsInteger)
        {
            return $"{symbol}^({exponent.Numerator}/{exponent.Denominator})";
        }

        var k = exponent.Numerator;
        return k == 1 ? symbol : k == -1 ? $"{symbol}⁻¹" : k > 0 ? $"{symbol}{ToSuperscript(k)}" : $"{symbol}⁻{ToSuperscript(-k)}";
    }

    private static string ToSuperscript(BigInteger value)
    {
        var sb = new System.Text.StringBuilder();
        foreach (char c in value.ToString(System.Globalization.CultureInfo.InvariantCulture))
        {
            sb.Append("⁰¹²³⁴⁵⁶⁷⁸⁹"[c - '0']);
        }

        return sb.ToString();
    }
}

/// <summary>
/// Interface for quantities that provide dimensional information
/// </summary>
public interface IDimensional
{
    /// <summary>
    /// Get the dimensional structure of this quantity
    /// </summary>
    Dimensions GetDimensions();
}

/// <summary>
/// Utility class for dimensional analysis validation and operations
/// </summary>
public static partial class DimensionalAnalysis
{
    /// <summary>
    /// Validate that two quantities have compatible dimensions for addition/subtraction
    /// </summary>
    public static bool AreAdditionCompatible(IDimensional left, IDimensional right)
    {
        return left.GetDimensions().IsCompatibleWith(right.GetDimensions());
    }

    /// <summary>
    /// Validate multiplication dimensions
    /// </summary>
    public static Dimensions MultiplicationResult(IDimensional left, IDimensional right)
    {
        return left.GetDimensions() * right.GetDimensions();
    }

    /// <summary>
    /// Validate division dimensions  
    /// </summary>
    public static Dimensions DivisionResult(IDimensional left, IDimensional right)
    {
        return left.GetDimensions() / right.GetDimensions();
    }

    /// <summary>
    /// Validate exponentiation dimensions
    /// </summary>
    public static Dimensions PowerResult(IDimensional quantity, int exponent)
    {
        return quantity.GetDimensions().Power(exponent);
    }

    /// <summary>
    /// Get the expected result type for multiplication of two quantity types
    /// </summary>
    public static Type? GetMultiplicationResultType(Type leftType, Type rightType)
    {
        // Handle known inter-quantity operations
        return (leftType, rightType) switch
        {
            // Length × Length → Area
            _ when IsLengthType(leftType) && IsLengthType(rightType) => typeof(Area<>),

            // Area × Length → Volume  
            _ when IsAreaType(leftType) && IsLengthType(rightType) => typeof(Volume<>),
            _ when IsLengthType(leftType) && IsAreaType(rightType) => typeof(Volume<>),

            // Speed × Time → Length
            _ when IsSpeedType(leftType) && IsDurationType(rightType) => typeof(Length<>),

            // Mass × Acceleration → Force
            _ when IsMassType(leftType) && IsAccelerationType(rightType) => typeof(Force<>),

            // Force × Length → Energy
            _ when IsForceType(leftType) && IsLengthType(rightType) => typeof(Energy<>),

            // Power × Time → Energy
            _ when IsPowerType(leftType) && IsDurationType(rightType) => typeof(Energy<>),

            // Voltage × Current → Power
            _ when IsElectricPotentialType(leftType) && IsElectricCurrentType(rightType) => typeof(Power<>),
            _ when IsElectricCurrentType(leftType) && IsElectricPotentialType(rightType) => typeof(Power<>),

            // Current × Time → ElectricCharge
            _ when IsElectricCurrentType(leftType) && IsDurationType(rightType) => typeof(ElectricCharge<>),

            _ => null
        };
    }

    /// <summary>
    /// Validate an equation for dimensional consistency
    /// </summary>
    public static ValidationResult ValidateEquation(IDimensional leftSide, IDimensional rightSide)
    {
        var leftDims = leftSide.GetDimensions();
        var rightDims = rightSide.GetDimensions();

        if (leftDims.IsCompatibleWith(rightDims))
        {
            return new ValidationResult(true, $"Dimensionally consistent: {leftDims}");
        }

        return new ValidationResult(false, $"Dimensional mismatch: {leftDims} ≠ {rightDims}");
    }

    // Type checking helper methods
    private static bool IsLengthType(Type type) => IsGenericTypeOf(type, typeof(Length<>));
    private static bool IsAreaType(Type type) => IsGenericTypeOf(type, typeof(Area<>));
    private static bool IsMassType(Type type) => IsGenericTypeOf(type, typeof(Mass<>));
    private static bool IsDurationType(Type type) => IsGenericTypeOf(type, typeof(Duration<>));
    private static bool IsSpeedType(Type type) => IsGenericTypeOf(type, typeof(Speed<>));
    private static bool IsAccelerationType(Type type) => IsGenericTypeOf(type, typeof(Acceleration<>));
    private static bool IsForceType(Type type) => IsGenericTypeOf(type, typeof(Force<>));
    private static bool IsPowerType(Type type) => IsGenericTypeOf(type, typeof(Power<>));
    private static bool IsElectricPotentialType(Type type) => IsGenericTypeOf(type, typeof(ElectricPotential<>));
    private static bool IsElectricCurrentType(Type type) => IsGenericTypeOf(type, typeof(ElectricCurrent<>));

    private static bool IsGenericTypeOf(Type type, Type genericTypeDefinition)
    {
        return type.IsGenericType && type.GetGenericTypeDefinition() == genericTypeDefinition;
    }
}

/// <summary>
/// Result of dimensional validation
/// </summary>
public readonly record struct ValidationResult(bool IsValid, string Message);

/// <summary>
/// Exception thrown when dimensional analysis detects an error
/// </summary>
public class DimensionalAnalysisException : InvalidOperationException
{
    /// <summary>Creates the exception with a message.</summary>
    public DimensionalAnalysisException(string message) : base(message) { }
    /// <summary>Creates the exception with a message and an inner exception.</summary>
    public DimensionalAnalysisException(string message, Exception innerException) : base(message, innerException) { }
}
