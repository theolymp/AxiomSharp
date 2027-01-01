using LinVector = AxiomSharp.LinearAlgebra.Vector;

namespace AxiomSharp.Physics;

/// <summary>
/// A vector-valued physical quantity $\vec q = (q_1, \dots, q_n)\,[q]$: exact <see cref="Rational"/> components in the
/// coherent SI unit of its dimension (force in N, momentum in kg·m/s, field strength in V/m, ...), stored as a
/// LinearAlgebra <see cref="LinVector"/>.
/// </summary>
/// <remarks>
/// Sum and difference require equal dimensions (<see cref="DimensionalAnalysisException"/> otherwise); the scalar
/// product $\vec a\cdot\vec b$, the vector product $\vec a\times\vec b$ and multiplication by a scalar <see cref="Quantity"/>
/// multiply the dimensions. All of them are exact; only <see cref="Magnitude"/> needs a square root (exact when
/// $\sum q_i^2$ is a rational square).
/// </remarks>
public sealed class VectorQuantity : IDimensional, IEquatable<VectorQuantity>, IMathFormattable
{
    private readonly ImmutableArray<Rational> _components;

    /// <summary>Creates a vector quantity from SI components and a dimension.</summary>
    public VectorQuantity(Dimensions dimensions, params Rational[] components)
    {
        if (components.Length == 0)
        {
            throw new ArgumentException("At least one component is required.", nameof(components));
        }

        Dimensions = dimensions;
        _components = [.. components];
    }

    /// <summary>
    /// Creates a vector quantity from a LinearAlgebra vector with constant components (evaluated exactly).
    /// </summary>
    /// <exception cref="ArgumentException">A component depends on a variable.</exception>
    public VectorQuantity(LinVector vector, Dimensions dimensions)
        : this(dimensions, [.. vector.Elements.Select(EvaluateConstant)]) { }

    /// <summary>Creates a vector quantity from components given in <paramref name="unit"/> (for example <c>"km/h"</c>); they are converted exactly to SI.</summary>
    public static VectorQuantity Of(string unit, params Rational[] components) => Of(PhysicalUnit.Parse(unit), components);

    /// <summary>Creates a vector quantity from components given in <paramref name="unit"/> (for example <see cref="PhysicalUnit.KilometerPerHour"/>); they are converted exactly to SI.</summary>
    /// <exception cref="ArgumentException">The unit is affine (°C, °F) or carries a power of $\pi$ (degrees): no exact component in SI.</exception>
    public static VectorQuantity Of(PhysicalUnit unit, params Rational[] components)
    {
        ArgumentNullException.ThrowIfNull(unit);
        ArgumentNullException.ThrowIfNull(components);
        if (unit.IsAffine || unit.PiPower != 0)
        {
            throw new ArgumentException($"Vector components cannot be given in {unit}: the SI values would not be exact multiples.", nameof(unit));
        }

        return new(unit.Dimensions, [.. components.Select(c => c * unit.Factor)]);
    }

    /// <summary>
    /// A vector from expressions in <paramref name="unit"/>, such as <c>Of("m", 3, Expression.Sqrt(3))</c>. The
    /// components are rationals: a rational expression is kept exactly, an irrational one is rounded to
    /// <see cref="RationalMath.DefaultDigits"/> digits.
    /// </summary>
    /// <exception cref="ArgumentException">A component contains letters.</exception>
    public static VectorQuantity Of(string unit, params Expression[] components) => Of(PhysicalUnit.Parse(unit), components);

    /// <inheritdoc cref="Of(string, Expression[])"/>
    public static VectorQuantity Of(PhysicalUnit unit, params Expression[] components)
    {
        ArgumentNullException.ThrowIfNull(components);
        return Of(unit, components.Select(c => EvaluateConstant(c.Simplify())).ToArray());
    }

    /// <summary>
    /// The vector in the plane with a magnitude and an angle against the $x$ axis, counterclockwise:
    /// $(m\cos\varphi,\ m\sin\varphi)$, such as <c>Of(10.Newtons().ToQuantity(), 30.Degrees())</c>. A plain number as angle means
    /// radians. Irrational components are rounded to <see cref="RationalMath.DefaultDigits"/> digits.
    /// </summary>
    /// <exception cref="ArgumentException">The angle contains letters.</exception>
    public static VectorQuantity Of(Quantity magnitude, Si<Angle> angle)
    {
        var size = magnitude.SIValue;
        return new(magnitude.Dimensions,
            EvaluateConstant((size * Expression.Cos(angle.Value)).Simplify()),
            EvaluateConstant((size * Expression.Sin(angle.Value)).Simplify()));
    }

    private static Rational EvaluateConstant(Expression e)
    {
        if (!e.GetVariables().IsEmpty)
        {
            throw new ArgumentException($"Component '{e}' is not constant; bind its variables first.");
        }

        return e.Evaluate(EvaluationContext.Empty);
    }

    /// <summary>The dimension of every component.</summary>
    public Dimensions Dimensions { get; }

    /// <inheritdoc/>
    public Dimensions GetDimensions() => Dimensions;

    /// <summary>The coherent SI unit of the components (see <see cref="PhysicalUnit.SI"/>).</summary>
    public PhysicalUnit Unit => PhysicalUnit.SI(Dimensions);

    /// <summary>Number of components.</summary>
    public int Count => _components.Length;

    /// <summary>The SI components.</summary>
    public ImmutableArray<Rational> Components => _components;

    /// <summary>The $i$-th component (zero-based) in SI.</summary>
    public Rational this[int i] => _components[i];

    /// <summary>The $i$-th component as a scalar <see cref="Quantity"/>.</summary>
    public Quantity Component(int i) => new(_components[i], Unit);

    /// <summary>The components expressed in <paramref name="unit"/> (exact conversion).</summary>
    public Rational[] In(string unit) => In(PhysicalUnit.Parse(unit));

    /// <summary>The components expressed in <paramref name="unit"/>.</summary>
    /// <exception cref="ArgumentException">The unit is affine (°C, °F): a vector component has no zero point.</exception>
    public Rational[] In(PhysicalUnit unit)
    {
        ArgumentNullException.ThrowIfNull(unit);
        if (unit.IsAffine)
        {
            throw new ArgumentException($"Vector components cannot be given in {unit}: it has a shifted zero point.", nameof(unit));
        }

        var f = Unit.ConversionFactorTo(unit);
        return [.. _components.Select(c => c * f)];
    }

    /// <summary>The components as a LinearAlgebra vector of constants.</summary>
    public LinVector ToVector() => new([.. _components.Select(c => (Expression)c)]);

    private static void RequireSame(VectorQuantity a, VectorQuantity b, string op)
    {
        if (a.Dimensions != b.Dimensions)
        {
            throw new DimensionalAnalysisException($"Cannot {op} vectors of dimension [{a.Dimensions}] and [{b.Dimensions}].");
        }

        if (a.Count != b.Count)
        {
            throw new ArgumentException($"Cannot {op} vectors with {a.Count} and {b.Count} components.");
        }
    }

    /// <summary>Vector sum (equal dimensions required).</summary>
    public static VectorQuantity operator +(VectorQuantity a, VectorQuantity b)
    {
        RequireSame(a, b, "add");
        return new(a.ToVector() + b.ToVector(), a.Dimensions);
    }

    /// <summary>Vector difference (equal dimensions required).</summary>
    public static VectorQuantity operator -(VectorQuantity a, VectorQuantity b)
    {
        RequireSame(a, b, "subtract");
        return new(a.ToVector() - b.ToVector(), a.Dimensions);
    }

    /// <summary>Negation.</summary>
    public static VectorQuantity operator -(VectorQuantity a) => new(a.Dimensions, [.. a._components.Select(c => -c)]);

    /// <summary>Multiplication by a scalar quantity: $k\,\vec a$ with dimension $[k][\vec a]$.</summary>
    public static VectorQuantity operator *(Quantity k, VectorQuantity a)
        => new(a.ToVector().ScalarMultiply(k.SIValue), k.Dimensions * a.Dimensions);

    /// <summary>Multiplication by a scalar quantity.</summary>
    public static VectorQuantity operator *(VectorQuantity a, Quantity k) => k * a;

    /// <summary>Multiplication by a pure number.</summary>
    public static VectorQuantity operator *(Rational k, VectorQuantity a) => new(a.Dimensions, [.. a._components.Select(c => k * c)]);

    /// <summary>Multiplication by a pure number from the right: <c>v * 2</c>.</summary>
    public static VectorQuantity operator *(VectorQuantity a, Rational k) => k * a;

    /// <summary>Division by a pure number: <c>v / 2</c>.</summary>
    public static VectorQuantity operator /(VectorQuantity a, Rational k) => new(a.Dimensions, [.. a._components.Select(c => c / k)]);

    /// <summary>Splits a two-component vector: <c>var (x, y) = v</c> (the components in SI units).</summary>
    public void Deconstruct(out Rational x, out Rational y)
    {
        if (Count != 2)
        {
            throw new InvalidOperationException($"Deconstruction into 2 values needs 2 components, the vector has {Count}.");
        }

        (x, y) = (_components[0], _components[1]);
    }

    /// <summary>Splits a three-component vector: <c>var (x, y, z) = v</c> (the components in SI units).</summary>
    public void Deconstruct(out Rational x, out Rational y, out Rational z)
    {
        if (Count != 3)
        {
            throw new InvalidOperationException($"Deconstruction into 3 values needs 3 components, the vector has {Count}.");
        }

        (x, y, z) = (_components[0], _components[1], _components[2]);
    }

    /// <summary>Division by a scalar quantity: dimension $[\vec a]/[k]$.</summary>
    public static VectorQuantity operator /(VectorQuantity a, Quantity k)
        => new(a.Dimensions / k.Dimensions, [.. a._components.Select(c => c / k.SIValue)]);

    /// <summary>Scalar product $\vec a\cdot\vec b = \sum_i a_i b_i$ (dimension $[\vec a][\vec b]$).</summary>
    public Quantity Dot(VectorQuantity other)
    {
        if (Count != other.Count)
        {
            throw new ArgumentException("The vectors have different lengths.", nameof(other));
        }

        return Quantity.FromSI(EvaluateConstant(ToVector().DotProduct(other.ToVector())), Dimensions * other.Dimensions);
    }

    /// <summary>
    /// Vector product $\vec a\times\vec b = (a_2 b_3 - a_3 b_2,\ a_3 b_1 - a_1 b_3,\ a_1 b_2 - a_2 b_1)$ of two
    /// three-component vectors (dimension $[\vec a][\vec b]$).
    /// </summary>
    public VectorQuantity Cross(VectorQuantity other)
    {
        if (Count != 3 || other.Count != 3)
        {
            throw new InvalidOperationException("The vector product needs three components.");
        }

        return new(ToVector().CrossProduct(other.ToVector()), Dimensions * other.Dimensions);
    }

    /// <summary>The squared magnitude $|\vec a|^2 = \sum_i a_i^2$ (always exact).</summary>
    public Quantity MagnitudeSquared => Dot(this);

    /// <summary>
    /// The magnitude $|\vec a| = \sqrt{\sum_i a_i^2}$; exact when the sum is a rational square, otherwise accurate to
    /// <see cref="EvaluationContext.Digits"/> digits.
    /// </summary>
    public Quantity Magnitude(EvaluationContext? context = null)
        => Quantity.FromSI(RationalMath.Sqrt(MagnitudeSquared.SIValue, (context ?? EvaluationContext.Empty).Digits), Dimensions);

    /// <summary>LaTeX column form $(1, 2, 3)^{\mathsf T}\,\mathrm{N}$.</summary>
    public string ToLatex()
        => $@"\begin{{pmatrix}} {string.Join(@" \\ ", _components.Select(LatexFormatter.Format))} \end{{pmatrix}}"
           + (Unit.Symbol == "1" ? "" : $@"\,\text{{{Unit.Symbol}}}");

    /// <inheritdoc/>
    public bool Equals(VectorQuantity? other)
        => other is not null && Dimensions == other.Dimensions && _components.SequenceEqual(other._components);

    /// <inheritdoc/>
    public override bool Equals(object? obj) => Equals(obj as VectorQuantity);

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine(Dimensions, _components.Length > 0 ? _components[0] : Rational.Zero);

    /// <inheritdoc/>
    public override string ToString() => $"({string.Join(", ", _components)}) {Unit.Symbol}";
}
