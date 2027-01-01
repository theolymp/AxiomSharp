using System.Globalization;
using System.Numerics;
using System.Text.RegularExpressions;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Units.Core;

/// <summary>
/// A physical quantity of any dimension: an exact <see cref="Rational"/> value together with a <see cref="PhysicalUnit"/>,
/// $q = \{q\}\,[q]$ (numerical value times unit). Unlike the typed quantities (<see cref="Quantities.Length{TNumber}"/>, ...),
/// its dimension is a run-time value, so products and quotients of arbitrary quantities are possible and checked.
/// </summary>
/// <remarks>
/// <list type="bullet">
/// <item><description>$q_1 \pm q_2$ requires equal dimensions; the result is expressed in the unit of $q_1$
/// (the value of $q_2$ is converted exactly first). Different dimensions raise a <see cref="DimensionalAnalysisException"/>.</description></item>
/// <item><description>$q_1 q_2$ and $q_1 / q_2$ multiply/divide values and units; exponents of the dimensions add/subtract.</description></item>
/// <item><description><see cref="ConvertTo(PhysicalUnit, EvaluationContext)"/> multiplies by the exact factor $f_\text{from}/f_\text{to}$ and
/// reports the factor chain through <see cref="Steps"/>.</description></item>
/// </list>
/// Equality (<c>==</c>) is record equality (same value and same unit symbol); use <see cref="IsEquivalentTo"/> or
/// <see cref="CompareTo"/> to compare physically.
/// </remarks>
/// <param name="Value">Numerical value in <paramref name="Unit"/>.</param>
/// <param name="Unit">The unit.</param>
public sealed record Quantity(Rational Value, PhysicalUnit Unit) : IQuantityConvertible, IComparable<Quantity>, IMathFormattable
{
    /// <summary>The decimals <see cref="Value"/> was computed to if it is only an approximation, otherwise 0. Arithmetic and unit
    /// conversion keep it; equality compares value and unit only.</summary>
    public int ApproximateDigits { get; init; }

    /// <summary>True if <see cref="Value"/> is a rounding: it is then printed with <c>≈</c> and decimals.</summary>
    public bool IsApproximate => ApproximateDigits > 0;

    /// <summary>Equal value and unit, whether approximate or not.</summary>
    public bool Equals(Quantity? other) => other is not null && Value == other.Value && Unit == other.Unit;

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine(Value, Unit);

    // the coarser of two accuracies, 0 for two exact values
    private static int Coarser(Quantity a, Quantity b)
        => a.ApproximateDigits == 0 ? b.ApproximateDigits : b.ApproximateDigits == 0 ? a.ApproximateDigits : Math.Min(a.ApproximateDigits, b.ApproximateDigits);

    /// <summary>Returns this quantity (it is already untyped).</summary>
    public Quantity ToQuantity() => this;

    /// <summary>Creates a quantity from a value and a unit expression such as <c>"km/h"</c> (see <see cref="PhysicalUnit.Parse(string)"/>).</summary>
    public Quantity(Rational value, string unit) : this(value, PhysicalUnit.Parse(unit)) { }

    /// <summary>The dimension of the quantity.</summary>
    public Dimensions Dimensions => Unit.Dimensions;

    /// <inheritdoc/>
    public Dimensions GetDimensions() => Unit.Dimensions;

    /// <summary>
    /// The value in the coherent SI unit of the dimension, $(\{q\} + o)\cdot f\,\pi^{k}$ (offset $o$ and power $k$ of $\pi$
    /// are 0 except for affine scales and angle units). Exact unless the unit carries a power of $\pi$, then accurate to the
    /// default digits (see <see cref="SIValueIn"/>).
    /// </summary>
    public Rational SIValue => SIValueIn(null);

    /// <summary>The SI value (see <see cref="SIValue"/>) with the accuracy of <paramref name="context"/> for units such as the degree.</summary>
    public Rational SIValueIn(EvaluationContext? context) => (Value + Unit.Offset) * Unit.FactorValue(context);

    /// <summary>The quantity in the coherent SI unit (<c>N</c>, <c>J</c>, <c>kg·m/s</c>, ...), see <see cref="PhysicalUnit.SI"/>.</summary>
    public Quantity ToSI(EvaluationContext? context = null) => ConvertTo(PhysicalUnit.SI(Dimensions), context);

    /// <summary>Creates a quantity from its value in the coherent SI unit of <paramref name="dimensions"/>.</summary>
    public static Quantity FromSI(Rational siValue, Dimensions dimensions) => new(siValue, PhysicalUnit.SI(dimensions));

    /// <summary>
    /// Converts to <paramref name="target"/>, $x' = (x + o)\,\dfrac{f\pi^{k}}{f'\pi^{k'}} - o'$; records the factor chain when
    /// steps are captured. Exact unless the powers of $\pi$ differ (degree to radian), then accurate to the digits of
    /// <paramref name="context"/>.
    /// </summary>
    /// <exception cref="DimensionalAnalysisException">The dimensions differ.</exception>
    public Quantity ConvertTo(PhysicalUnit target, EvaluationContext? context = null)
    {
        var factor = Unit.ConversionFactorTo(target, context);
        if (Unit.IsAffine || target.IsAffine)
        {
            var affine = new Quantity((Value + Unit.Offset) * factor - target.Offset, target) { ApproximateDigits = ApproximateDigits };
            if (Steps.IsRecording && Unit.Symbol != target.Symbol)
            {
                Steps.AddFormula($"Convert {Unit.Symbol} to {target.Symbol} (affine scales: shift, scale, shift back)",
                    $@"({LatexFormatter.Format(Value)} + {LatexFormatter.Format(Unit.Offset)})\cdot{LatexFormatter.Format(factor)} - {LatexFormatter.Format(target.Offset)} = {LatexFormatter.Format(affine.Value)}",
                    rule: "affine unit conversion");
            }

            return affine;
        }
        var result = new Quantity(Value * factor, target) { ApproximateDigits = ApproximateDigits };
        if (Steps.IsRecording && Unit.Symbol != target.Symbol)
        {
            var si = PhysicalUnit.SI(Dimensions).Symbol;
            Steps.AddFormula($"Factor of {Unit.Symbol} to the coherent SI unit {si}",
                $@"1\,{Tex(Unit)} = {FactorTex(Unit)}\,\text{{{si}}}", rule: "unit factor");
            Steps.AddFormula($"Factor of {target.Symbol} to {si}",
                $@"1\,{Tex(target)} = {FactorTex(target)}\,\text{{{si}}}", rule: "unit factor");
            Steps.AddFormula($"Convert {Unit.Symbol} to {target.Symbol}",
                $@"{LatexFormatter.Format(Value)}\,{Tex(Unit)} = {LatexFormatter.Format(Value)}\cdot\frac{{{FactorTex(Unit)}}}{{{FactorTex(target)}}}\,{Tex(target)} = {LatexFormatter.Format(result.Value)}\,{Tex(target)}",
                rule: "multiply by the conversion factor");
        }
        return result;
    }

    /// <summary>Converts to a unit given as text (see <see cref="PhysicalUnit.Parse(string)"/>).</summary>
    public Quantity ConvertTo(string unit, EvaluationContext? context = null) => ConvertTo(PhysicalUnit.Parse(unit), context);

    /// <summary>The numerical value in <paramref name="unit"/>.</summary>
    public Rational In(string unit) => ConvertTo(PhysicalUnit.Parse(unit)).Value;

    /// <summary>The numerical value in <paramref name="unit"/>.</summary>
    public Rational In(PhysicalUnit unit) => ConvertTo(unit).Value;

    /// <summary>True if both quantities describe the same physical amount (equal dimension and equal SI value).</summary>
    public bool IsEquivalentTo(Quantity other) => Dimensions == other.Dimensions && (Unit.PiPower == other.Unit.PiPower
        ? (Value + Unit.Offset) * Unit.Factor == (other.Value + other.Unit.Offset) * other.Unit.Factor
        : SIValue == other.SIValue);

    /// <summary>Compares two quantities of equal dimension by their SI values.</summary>
    /// <exception cref="DimensionalAnalysisException">The dimensions differ.</exception>
    public int CompareTo(Quantity? other)
    {
        if (other is null)
        {
            return 1;
        }

        Require(this, other, "compare");
        return SIValue.CompareTo(other.SIValue);
    }

    private static void RequireMultiplicative(Quantity a, string op)
    {
        if (a.Unit.IsAffine)
        {
            throw new DimensionalAnalysisException(
                $"Cannot {op} {a}: {a.Unit.Symbol} is an affine scale; convert to K first (or use Temperature<T> and TemperatureInterval<T>).");
        }
    }

    private static void Require(Quantity a, Quantity b, string op)
    {
        RequireMultiplicative(a, op);
        RequireMultiplicative(b, op);
        if (a.Dimensions != b.Dimensions)
        {
            throw new DimensionalAnalysisException(
                $"Cannot {op} {a} [{a.Dimensions}] and {b} [{b.Dimensions}]: the dimensions differ.");
        }
    }

    /// <summary>Sum in the unit of the left operand; requires equal dimensions.</summary>
    public static Quantity operator +(Quantity a, Quantity b)
    {
        Require(a, b, "add");
        return new(a.Value + b.Value * b.Unit.ConversionFactorTo(a.Unit), a.Unit) { ApproximateDigits = Coarser(a, b) };
    }

    /// <summary>Difference in the unit of the left operand; requires equal dimensions.</summary>
    public static Quantity operator -(Quantity a, Quantity b)
    {
        Require(a, b, "subtract");
        return new(a.Value - b.Value * b.Unit.ConversionFactorTo(a.Unit), a.Unit) { ApproximateDigits = Coarser(a, b) };
    }

    /// <summary>Negation.</summary>
    public static Quantity operator -(Quantity a) => a with { Value = -a.Value };

    /// <summary>Product: values multiply, units multiply. Affine scales (°C, °F) are rejected.</summary>
    public static Quantity operator *(Quantity a, Quantity b)
    {
        RequireMultiplicative(a, "multiply"); RequireMultiplicative(b, "multiply");
        return new(a.Value * b.Value, a.Unit * b.Unit) { ApproximateDigits = Coarser(a, b) };
    }

    /// <summary>Quotient: values divide, units divide. Affine scales (°C, °F) are rejected.</summary>
    public static Quantity operator /(Quantity a, Quantity b)
    {
        RequireMultiplicative(a, "divide"); RequireMultiplicative(b, "divide");
        return new(a.Value / b.Value, a.Unit / b.Unit) { ApproximateDigits = Coarser(a, b) };
    }

    /// <summary>Scalar multiple.</summary>
    public static Quantity operator *(Rational k, Quantity a) => a with { Value = k * a.Value };

    /// <summary>Scalar multiple.</summary>
    public static Quantity operator *(Quantity a, Rational k) => a with { Value = k * a.Value };

    /// <summary>Division by a scalar.</summary>
    public static Quantity operator /(Quantity a, Rational k) => a with { Value = a.Value / k };

    /// <summary>Less than (by SI value; requires equal dimensions).</summary>
    public static bool operator <(Quantity a, Quantity b) => a.CompareTo(b) < 0;
    /// <summary>Greater than (by SI value; requires equal dimensions).</summary>
    public static bool operator >(Quantity a, Quantity b) => a.CompareTo(b) > 0;
    /// <summary>Less than or equal (by SI value; requires equal dimensions).</summary>
    public static bool operator <=(Quantity a, Quantity b) => a.CompareTo(b) <= 0;
    /// <summary>Greater than or equal (by SI value; requires equal dimensions).</summary>
    public static bool operator >=(Quantity a, Quantity b) => a.CompareTo(b) >= 0;

    /// <summary>Integer power $q^k$ (value and unit).</summary>
    public Quantity Pow(int k)
    {
        RequireMultiplicative(this, "raise to a power");
        return new(Rational.Pow(Value, k), Unit.Pow(k)) { ApproximateDigits = ApproximateDigits };
    }

    /// <summary>
    /// Rational power $q^{p/q}$: the dimension exponents are multiplied by $p/q$
    /// ($(\mathrm{m})^{1/2} = \mathrm{m^{1/2}}$). Integer exponents keep the unit; otherwise the result is expressed in the
    /// coherent SI unit of the new dimension, exact when the SI value is a perfect power and otherwise accurate to
    /// <see cref="EvaluationContext.Digits"/> digits.
    /// </summary>
    public Quantity Pow(Rational k, EvaluationContext? context = null)
    {
        if (k.IsInteger && BigInteger.Abs(k.Numerator) <= int.MaxValue)
        {
            return Pow((int)k.Numerator);
        }

        RequireMultiplicative(this, "raise to a power");
        int digits = (context ?? EvaluationContext.Empty).Digits;
        var si = SIValueIn(context);
        var power = RationalMath.Pow(si, k, digits);
        bool exact = !IsApproximate && k.Denominator <= 64 && BigInteger.Abs(k.Numerator) <= 64
            && Rational.Pow(power, (int)k.Denominator) == Rational.Pow(si, (int)k.Numerator);
        return new(power, PhysicalUnit.SI(Dimensions.Power(k))) { ApproximateDigits = exact ? 0 : digits };
    }

    /// <summary>
    /// The $n$-th root, expressed in the coherent SI unit of the root dimension: the exponents are divided by $n$
    /// ($\sqrt{\mathrm{m^2/s^2}} = \mathrm{m/s}$, $\sqrt{\mathrm{m}} = \mathrm{m^{1/2}}$); exact when the SI value is a perfect
    /// $n$-th power, otherwise accurate to <see cref="EvaluationContext.Digits"/> digits.
    /// </summary>
    public Quantity Root(int n, EvaluationContext? context = null)
    {
        RequireMultiplicative(this, "take a root of");
        var d = Dimensions.Root(n);
        int digits = (context ?? EvaluationContext.Empty).Digits;
        var si = SIValueIn(context);
        var root = RationalMath.Root(si, n, digits);
        bool exact = !IsApproximate && n > 0 && Rational.Pow(root, n) == si;
        return new(root, PhysicalUnit.SI(d)) { ApproximateDigits = exact ? 0 : digits };
    }

    /// <summary>Square root (see <see cref="Root"/>).</summary>
    public Quantity Sqrt(EvaluationContext? context = null) => Root(2, context);

    /// <summary>The value of a dimensionless quantity as a number (after converting units such as <c>%</c> or <c>km/m</c>).</summary>
    /// <exception cref="DimensionalAnalysisException">The quantity is not dimensionless.</exception>
    public Rational ToNumber(EvaluationContext? context = null) => Dimensions.IsDimensionless
        ? SIValueIn(context)
        : throw new DimensionalAnalysisException($"{this} is not dimensionless [{Dimensions}].");

    private static readonly Regex NumberPrefix = new(@"^\s*([+-]?(?:\d+(?:\.\d*)?|\.\d+)(?:[eE][+-]?\d+)?(?:/\d+(?![.\w]))?)", RegexOptions.CultureInvariant);

    /// <summary>
    /// Parses <c>"value unit"</c>: an exact decimal (<c>9.81</c>, <c>1.5e3</c>) or fraction (<c>1/3</c>) followed by a
    /// unit expression, for example <c>"72 km/h"</c> or <c>"9.81 m/s^2"</c>. A missing unit means dimensionless.
    /// </summary>
    /// <exception cref="FormatException">The text has no leading number or an invalid unit.</exception>
    public static Quantity Parse(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var m = NumberPrefix.Match(text);
        if (!m.Success)
        {
            throw new FormatException($"Invalid quantity '{text}': a leading number is expected.");
        }

        var value = ParseExactNumber(m.Groups[1].Value);
        var unitText = text[m.Length..].Trim();
        if (unitText.StartsWith('/'))
        {
            unitText = "1" + unitText;
        }

        return new(value, unitText.Length == 0 ? PhysicalUnit.One : PhysicalUnit.Parse(unitText));
    }

    /// <summary>Tries to parse a quantity (see <see cref="Parse(string)"/>).</summary>
    public static bool TryParse(string? text, [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out Quantity? quantity)
    {
        quantity = null;
        if (text is null)
        {
            return false;
        }

        try { quantity = Parse(text); return true; }
        catch (FormatException) { return false; }
    }

    /// <summary>Parses an exact decimal number with optional exponent, or a fraction <c>a/b</c>, to a <see cref="Rational"/>.</summary>
    public static Rational ParseExactNumber(string s)
    {
        s = s.Trim();
        int slash = s.IndexOf('/');
        if (slash > 0)
        {
            return ParseExactNumber(s[..slash]) / ParseExactNumber(s[(slash + 1)..]);
        }

        int exp = 0;
        int e = s.IndexOfAny(['e', 'E']);
        if (e >= 0) { exp = int.Parse(s[(e + 1)..], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture); s = s[..e]; }
        bool negative = s.StartsWith('-');
        s = s.TrimStart('+', '-');
        int dot = s.IndexOf('.');
        string digits = dot < 0 ? s : s[..dot] + s[(dot + 1)..];
        if (dot >= 0)
        {
            exp -= s.Length - dot - 1;
        }

        if (digits.Length == 0)
        {
            throw new FormatException($"Invalid number '{s}'.");
        }

        var n = BigInteger.Parse(digits, CultureInfo.InvariantCulture);
        if (negative)
        {
            n = -n;
        }

        return exp >= 0 ? new Rational(n * BigInteger.Pow(10, exp), BigInteger.One) : new Rational(n, BigInteger.Pow(10, -exp));
    }

    private static string Tex(PhysicalUnit u) => $@"\text{{{u.Symbol}}}";

    private static string FactorTex(PhysicalUnit u) => u.PiPower == 0 ? LatexFormatter.Format(u.Factor) : u.FactorExpression.ToLatex();

    /// <summary>LaTeX form <c>72\,\text{km/h}</c>.</summary>
    public string ToLatex()
    {
        var number = IsApproximate ? @"\approx " + TexDecimal(RationalMath.DecimalText(Value, ApproximateDigits)) : LatexFormatter.Format(Value);
        return Unit.Symbol is "1" or "" ? number : $@"{number}\,{Tex(Unit)}";
    }

    // 1.5E-30 as a power of ten
    private static string TexDecimal(string text)
        => text.Split('E') is [var mantissa, var exponent] ? $@"{mantissa} \cdot 10^{{{int.Parse(exponent, System.Globalization.CultureInfo.InvariantCulture)}}}" : text;

    /// <summary>Formats as <c>"value unit"</c>: an exact value as it is (fractions as <c>a/b</c>), an approximation as <c>≈</c>
    /// and decimals.</summary>
    public override string ToString()
    {
        var number = IsApproximate ? "≈ " + RationalMath.DecimalText(Value, ApproximateDigits) : Value.ToString();
        return Unit.Symbol is "1" or "" ? number : $"{number} {Unit.Symbol}";
    }
}
