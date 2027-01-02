using System.Collections.Immutable;
using System.Globalization;
using System.Numerics;
using System.Text;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Units.Core;

/// <summary>
/// A multiplicative unit of measurement: a symbol, its dimension and the exact factor $f$ with
/// $1\,\text{unit} = f\cdot(\text{coherent SI unit of that dimension})$. For example $1\ \mathrm{km/h} = \tfrac{5}{18}\ \mathrm{m/s}$.
/// </summary>
/// <remarks>
/// <para>
/// Units multiply and divide like the quantities they measure: factors multiply and dimension exponents add
/// (<c>N</c> $\cdot$ <c>m</c> has factor 1 and dimension $\mathrm{L^2 M T^{-2}}$). Two units are
/// <em>compatible</em> when their dimensions are equal; the conversion factor from $u$ to $v$ is then $f_u / f_v$.
/// </para>
/// <para>
/// <see cref="Parse(string)"/> reads unit expressions such as <c>kg*m/s^2</c>, <c>km/h</c>, <c>N·m</c>,
/// <c>J/(mol K)</c>, <c>m s⁻²</c> or <c>Hz^(-1/2)</c> (rational exponents).
/// </para>
/// <para>
/// Two extensions keep every unit exact. A unit may carry a power of $\pi$ in its factor, $f\cdot\pi^{k}$
/// (<see cref="PiPower"/>): the degree of angle is $\tfrac{1}{180}\pi\ \mathrm{rad}$, the parsec
/// $\tfrac{648000}{\pi}$ astronomical units. Conversions between units with the same
/// power of $\pi$ (degree, arc minute, gon, turn) stay exact rational numbers; only a conversion that changes the power of
/// $\pi$ (degree to radian) is approximated to <see cref="EvaluationContext.Digits"/> digits, and
/// <see cref="ConversionFactorExpression"/> returns it exactly as an <see cref="Expression"/>. An affine unit has an
/// <see cref="Offset"/> $o$ in addition: the SI value of $x$ is $(x + o)\,f$, so
/// $\vartheta/{}^\circ\mathrm{C} = T/\mathrm{K} - 273.15$ and $\vartheta/{}^\circ\mathrm{F} = \tfrac95\,T/\mathrm{K} - 459.67$. Inside
/// a product, quotient or power the offset is dropped, because there <c>°C</c> denotes a temperature difference
/// (<c>J/(kg·°C)</c> equals <c>J/(kg·K)</c>).
/// </para>
/// </remarks>
/// <param name="Symbol">The symbol as written (<c>"km/h"</c>).</param>
/// <param name="Factor">Exact factor to the coherent SI unit of the same dimension.</param>
/// <param name="Dimensions">Dimension of the unit.</param>
public sealed record PhysicalUnit(string Symbol, Rational Factor, Dimensions Dimensions) : IDimensional
{

    /// <summary>
    /// The power $k$ of $\pi$ in the factor: one unit equals $f\,\pi^{k}$ coherent SI units (1 for the degree of angle,
    /// $1^\circ = \tfrac{1}{180}\pi\ \mathrm{rad}$, $-1$ for the parsec; 0 for units without a $\pi$). A power of $\pi$
    /// alone does not say that the unit is angular: <c>km/s/Mpc</c> is a rate per time with $k = 1$.
    /// </summary>
    public int PiPower { get; init; }

    // the part of -PiPower that comes from the parsec, so that PiPower + ParsecPower counts the angle units only
    internal int ParsecPower { get; init; }

    /// <summary>
    /// The offset $o$ of an affine scale: a value $x$ in this unit is $(x + o)\,f$ in the coherent SI unit
    /// ($o = 273.15$ for °C, $o = 459.67$ for °F, 0 for multiplicative units).
    /// </summary>
    public Rational Offset { get; init; }   // default(Rational) is 0: no offset

    /// <summary>True for an affine scale such as °C or °F (non-zero <see cref="Offset"/>).</summary>
    public bool IsAffine => !Offset.IsZero;

    /// <summary>The full factor $f\,\pi^{k}$ as an exact expression.</summary>
    public Expression FactorExpression => PiPower == 0 ? Expression.Constant(Factor)
        : Factor * Expression.Pow(Expression.Pi, Expression.Constant(new Rational(PiPower)));

    /// <summary>The full factor $f\,\pi^{k}$ as a number: exact if $k = 0$, otherwise accurate to the digits of <paramref name="context"/>.</summary>
    public Rational FactorValue(EvaluationContext? context = null) => PiPower == 0 ? Factor
        : Factor * Rational.Pow(RationalMath.Pi((context ?? EvaluationContext.Empty).Digits + 5), PiPower);
    /// <inheritdoc/>
    public Dimensions GetDimensions() => Dimensions;

    /// <summary>True if both units measure the same dimension, so that a conversion exists.</summary>
    public bool IsCompatibleWith(PhysicalUnit other) => Dimensions == other.Dimensions;

    /// <summary>True if both units are the same unit under different symbols (equal dimension and factor), e.g. <c>N·m</c> and <c>J</c>.</summary>
    public bool IsEquivalentTo(PhysicalUnit other)
        => Dimensions == other.Dimensions && Factor == other.Factor && PiPower == other.PiPower && Offset == other.Offset;

    /// <summary>True if <see cref="ConversionFactorTo"/> is exact (both units carry the same power of $\pi$).</summary>
    public bool HasExactConversionTo(PhysicalUnit target) => PiPower == target.PiPower;

    /// <summary>
    /// The factor $f_\text{this}\pi^{k_\text{this}} / (f_\text{target}\pi^{k_\text{target}})$ by which a value (or a difference of
    /// values, for affine scales) in this unit is multiplied to express it in <paramref name="target"/>. Exact when both units
    /// carry the same power of $\pi$, otherwise accurate to the digits of <paramref name="context"/>.
    /// </summary>
    /// <exception cref="DimensionalAnalysisException">The dimensions differ.</exception>
    public Rational ConversionFactorTo(PhysicalUnit target, EvaluationContext? context = null)
    {
        RequireCompatible(target);
        var ratio = Factor / target.Factor;
        int k = PiPower - target.PiPower;
        return k == 0 ? ratio : ratio * Rational.Pow(RationalMath.Pi((context ?? EvaluationContext.Empty).Digits + 5), k);
    }

    /// <summary>The conversion factor of <see cref="ConversionFactorTo"/> as an exact expression ($\pi/180$ from degree to radian).</summary>
    /// <exception cref="DimensionalAnalysisException">The dimensions differ.</exception>
    public Expression ConversionFactorExpression(PhysicalUnit target)
    {
        RequireCompatible(target);
        var ratio = Factor / target.Factor;
        int k = PiPower - target.PiPower;
        return k == 0 ? Expression.Constant(ratio) : ratio * Expression.Pow(Expression.Pi, Expression.Constant(new Rational(k)));
    }

    private void RequireCompatible(PhysicalUnit target)
    {
        if (!IsCompatibleWith(target))
        {
            throw new DimensionalAnalysisException($"Cannot convert {Symbol} [{Dimensions}] to {target.Symbol} [{target.Dimensions}].");
        }
    }

    /// <summary>Product of two units: factors multiply, dimension exponents add.</summary>
    public static PhysicalUnit operator *(PhysicalUnit a, PhysicalUnit b)
    {
        int pi = a.PiPower + b.PiPower, parsecs = a.ParsecPower + b.ParsecPower;
        if (a.IsOneSymbol && !a.IsAffine)
        {
            return b with { Factor = a.Factor * b.Factor, PiPower = pi, ParsecPower = parsecs };
        }

        if (b.IsOneSymbol && !b.IsAffine)
        {
            return a with { Factor = a.Factor * b.Factor, PiPower = pi, ParsecPower = parsecs };
        }

        return new(CombineSymbols($"{WrapProduct(a.Symbol)}·{WrapProduct(b.Symbol)}"), a.Factor * b.Factor, a.Dimensions * b.Dimensions) { PiPower = pi, ParsecPower = parsecs };
    }

    /// <summary>Quotient of two units: factors divide, dimension exponents subtract.</summary>
    public static PhysicalUnit operator /(PhysicalUnit a, PhysicalUnit b)
    {
        int pi = a.PiPower - b.PiPower, parsecs = a.ParsecPower - b.ParsecPower;
        if (b.IsOneSymbol && !b.IsAffine)
        {
            return a with { Factor = a.Factor / b.Factor, PiPower = pi, ParsecPower = parsecs };
        }

        return new(CombineSymbols($"{(a.IsOneSymbol ? "1" : WrapProduct(a.Symbol))}/{WrapQuotient(b.Symbol)}"), a.Factor / b.Factor, a.Dimensions / b.Dimensions) { PiPower = pi, ParsecPower = parsecs };
    }

    /// <summary>Integer power $u^k$: factor $f^k$, exponents times $k$.</summary>
    public PhysicalUnit Pow(int k)
    {
        if (k == 1)
        {
            return this;
        }

        if (k == 0)
        {
            return One;
        }

        return new(CombineSymbols($"{WrapPower(Symbol)}^{k}"), Rational.Pow(Factor, k), Dimensions.Power(k)) { PiPower = PiPower * k, ParsecPower = ParsecPower * k };
    }

    /// <summary>
    /// Rational power $u^{p/q}$: exponents times $p/q$ and factor $f^{p/q}$, for example $\mathrm{Hz}^{-1/2} = \mathrm{s}^{1/2}$
    /// or $(\mathrm{km^2})^{1/2} = \mathrm{km}$. The factor must stay exact: $f^{1/q}$ has to be rational and $k\,p/q$
    /// (the power of $\pi$) an integer.
    /// </summary>
    /// <exception cref="DimensionalAnalysisException">The factor of the power is irrational ($\mathrm{km}^{1/2}$ would need $\sqrt{1000}$).</exception>
    public PhysicalUnit Pow(Rational k)
    {
        if (k.IsInteger && BigInteger.Abs(k.Numerator) <= int.MaxValue)
        {
            return Pow((int)k.Numerator);
        }

        if (k.Denominator > int.MaxValue || BigInteger.Abs(k.Numerator) > int.MaxValue)
        {
            throw new DimensionalAnalysisException($"The exponent {k} is too large.");
        }

        int q = (int)k.Denominator, p = (int)k.Numerator;
        var root = RationalMath.Root(Factor, q);
        if (Rational.Pow(root, q) != Factor || PiPower * p % q != 0 || ParsecPower * p % q != 0)
        {
            throw new DimensionalAnalysisException(
                $"({Symbol})^({k}) has an irrational factor; convert to the coherent SI unit first (Quantity.Pow does this).");
        }

        return new(CombineSymbols($"{WrapPower(Symbol)}^{ExponentText(k)}"), Rational.Pow(root, p), Dimensions.Power(k))
        { PiPower = PiPower * p / q, ParsecPower = ParsecPower * p / q };
    }

    /// <summary>An exponent as written in a unit symbol: <c>2</c>, <c>-1</c>, <c>(1/2)</c>, <c>(-3/2)</c>.</summary>
    internal static string ExponentText(Rational k)
        => k.IsInteger ? k.Numerator.ToString(CultureInfo.InvariantCulture) : $"({k.Numerator}/{k.Denominator})";

    /// <summary>
    /// Collects the unit symbols of a composed symbol into $\prod_i u_i^{e_i}$: equal symbols are merged by adding exponents
    /// ($\mathrm{m}\cdot\mathrm{m} = \mathrm{m^2}$, $(\mathrm{m/s})\cdot\mathrm{s} = \mathrm{m}$), the symbols keep the order of their
    /// first appearance, and the result is written as numerator/denominator (<c>m·kg/s</c>, <c>1/s</c>, <c>m/(s·A)</c>). Different
    /// symbols of the same dimension are not merged (<c>N·m</c> stays, it is not renamed <c>J</c>). A symbol the reader does not
    /// understand is returned unchanged.
    /// </summary>
    private static string CombineSymbols(string symbol)
    {
        var factors = new List<(string Atom, Rational Exponent)>();
        int pos = 0;
        if (!ParseQuotient(symbol, ref pos, 1, factors) || pos != symbol.Length)
        {
            return symbol;
        }

        var merged = new List<(string Atom, Rational Exponent)>();
        foreach (var (atom, e) in factors)
        {
            if (atom == "1")
            {
                continue;
            }

            int i = merged.FindIndex(f => f.Atom == atom);
            if (i < 0)
            {
                merged.Add((atom, e));
            }
            else
            {
                merged[i] = (atom, merged[i].Exponent + e);
            }
        }
        string Power(string atom, Rational e) => e == 1 ? atom : $"{atom}^{ExponentText(e)}";
        var num = merged.Where(f => f.Exponent > 0).Select(f => Power(f.Atom, f.Exponent)).ToList();
        var den = merged.Where(f => f.Exponent < 0).Select(f => Power(f.Atom, -f.Exponent)).ToList();
        var result = num.Count == 0 ? "1" : string.Join("·", num);
        if (den.Count == 1)
        {
            result += "/" + den[0];
        }
        else if (den.Count > 1)
        {
            result += "/(" + string.Join("·", den) + ")";
        }

        return result;
    }

    // quotient := product ('/' product)* ; each '/' divides by the following product
    private static bool ParseQuotient(string s, ref int pos, int sign, List<(string, Rational)> factors)
    {
        if (!ParseProduct(s, ref pos, sign, factors))
        {
            return false;
        }

        while (pos < s.Length && s[pos] == '/')
        {
            pos++;
            if (!ParseFactor(s, ref pos, -sign, factors))
            {
                return false;
            }
        }
        return true;
    }

    private static bool ParseProduct(string s, ref int pos, int sign, List<(string, Rational)> factors)
    {
        if (!ParseFactor(s, ref pos, sign, factors))
        {
            return false;
        }

        while (pos < s.Length && s[pos] is '·' or '*' or '⋅' or '×')
        {
            pos++;
            if (!ParseFactor(s, ref pos, sign, factors))
            {
                return false;
            }
        }
        return true;
    }

    // factor := (atom | '(' quotient ')') ('^' integer)?
    private static bool ParseFactor(string s, ref int pos, int sign, List<(string, Rational)> factors)
    {
        var inner = new List<(string, Rational)>();
        if (pos < s.Length && s[pos] == '(')
        {
            pos++;
            if (!ParseQuotient(s, ref pos, 1, inner) || pos >= s.Length || s[pos] != ')')
            {
                return false;
            }

            pos++;
        }
        else
        {
            int start = pos;
            while (pos < s.Length && s[pos] is not ('·' or '*' or '⋅' or '×' or '/' or '^' or '(' or ')' or ' '))
            {
                pos++;
            }

            if (pos == start)
            {
                return false;
            }

            inner.Add((s[start..pos], 1));
        }
        Rational exponent = Rational.One;
        if (pos < s.Length && s[pos] == '^')
        {
            pos++;
            if (ReadExponent(s, ref pos) is not { } k)
            {
                return false;
            }

            exponent = k;
        }
        foreach (var (atom, e) in inner)
        {
            factors.Add((atom, sign * exponent * e));
        }

        return true;
    }

    /// <summary>
    /// Reads an exponent after <c>^</c>: an integer (<c>2</c>, <c>-1</c>, <c>+3</c>), a decimal (<c>0.5</c>, <c>-1.5</c>) or,
    /// in parentheses, a fraction or any of these (<c>(1/2)</c>, <c>(-3/2)</c>, <c>(2)</c>). Returns <c>null</c> on a syntax error.
    /// </summary>
    internal static Rational? ReadExponent(string s, ref int pos)
    {
        bool paren = pos < s.Length && s[pos] == '(';
        int p = paren ? pos + 1 : pos;
        while (paren && p < s.Length && s[p] == ' ')
        {
            p++;
        }

        int start = p;
        if (p < s.Length && s[p] is '-' or '+')
        {
            p++;
        }

        int digits = p;
        while (p < s.Length && char.IsAsciiDigit(s[p]))
        {
            p++;
        }

        if (p == digits)
        {
            return null;
        }

        if (p + 1 < s.Length && s[p] == '.' && char.IsAsciiDigit(s[p + 1]))
        {
            p++;
            while (p < s.Length && char.IsAsciiDigit(s[p]))
            {
                p++;
            }
        }
        else if (paren && p < s.Length && s[p] == '/')
        {
            p++;
            int d = p;
            while (p < s.Length && char.IsAsciiDigit(s[p]))
            {
                p++;
            }

            if (p == d)
            {
                return null;
            }
        }
        var text = s[start..p].TrimStart('+');
        int end = p;
        if (paren)
        {
            while (end < s.Length && s[end] == ' ')
            {
                end++;
            }

            if (end >= s.Length || s[end] != ')')
            {
                return null;
            }

            end++;
        }
        Rational value;
        try { value = Quantity.ParseExactNumber(text); }
        catch (Exception ex) when (ex is FormatException or DivideByZeroException) { return null; }
        pos = end;
        return value;
    }

    /// <summary>A copy with another symbol (for example to name <c>kg·m/s^2</c> "N").</summary>
    public PhysicalUnit WithSymbol(string symbol) => this with { Symbol = symbol };

    private bool IsOneSymbol => Symbol is "1" or "";
    private static bool IsAtomic(string s) => s.All(c => c != '·' && c != '/' && c != '^' && c != ' ');
    private static string WrapProduct(string s) => s.Contains('/') ? $"({s})" : s;
    private static string WrapQuotient(string s) => s.Contains('/') || s.Contains('·') ? $"({s})" : s;
    private static string WrapPower(string s) => IsAtomic(s) ? s : $"({s})";

    /// <inheritdoc/>
    public override string ToString() => Symbol;

    #region Catalogue

    private static Rational R(long n, long d = 1) => new(n, d);
    private static Rational Pow10(int e) => e >= 0 ? new Rational(BigInteger.Pow(10, e), BigInteger.One) : new Rational(BigInteger.One, BigInteger.Pow(10, -e));

    /// <summary>The dimensionless unit 1.</summary>
    public static PhysicalUnit One { get; } = new("1", Rational.One, Dimensions.Dimensionless);
    /// <summary>Metre (m).</summary>
    public static PhysicalUnit Meter { get; } = new("m", Rational.One, Dimensions.LengthDimension);
    /// <summary>Kilogram (kg).</summary>
    public static PhysicalUnit Kilogram { get; } = new("kg", Rational.One, Dimensions.MassDimension);
    /// <summary>Second (s).</summary>
    public static PhysicalUnit Second { get; } = new("s", Rational.One, Dimensions.TimeDimension);
    /// <summary>Ampere (A).</summary>
    public static PhysicalUnit Ampere { get; } = new("A", Rational.One, Dimensions.ElectricCurrentDimension);
    /// <summary>Kelvin (K).</summary>
    public static PhysicalUnit Kelvin { get; } = new("K", Rational.One, Dimensions.TemperatureDimension);
    /// <summary>Mole (mol).</summary>
    public static PhysicalUnit Mole { get; } = new("mol", Rational.One, Dimensions.AmountOfSubstanceDimension);
    /// <summary>Candela (cd).</summary>
    public static PhysicalUnit Candela { get; } = new("cd", Rational.One, Dimensions.LuminousIntensityDimension);
    /// <summary>Newton, $1\ \mathrm{N} = 1\ \mathrm{kg\,m\,s^{-2}}$.</summary>
    public static PhysicalUnit Newton { get; } = new("N", Rational.One, Dimensions.ForceDimension);
    /// <summary>Joule, $1\ \mathrm{J} = 1\ \mathrm{N\,m}$.</summary>
    public static PhysicalUnit Joule { get; } = new("J", Rational.One, Dimensions.EnergyDimension);
    /// <summary>Watt, $1\ \mathrm{W} = 1\ \mathrm{J/s}$.</summary>
    public static PhysicalUnit Watt { get; } = new("W", Rational.One, Dimensions.PowerDimension);
    /// <summary>Pascal, $1\ \mathrm{Pa} = 1\ \mathrm{N/m^2}$.</summary>
    public static PhysicalUnit Pascal { get; } = new("Pa", Rational.One, Dimensions.PressureDimension);
    /// <summary>Coulomb, $1\ \mathrm{C} = 1\ \mathrm{A\,s}$.</summary>
    public static PhysicalUnit Coulomb { get; } = new("C", Rational.One, Dimensions.ElectricChargeDimension);
    /// <summary>Volt, $1\ \mathrm{V} = 1\ \mathrm{W/A}$.</summary>
    public static PhysicalUnit Volt { get; } = new("V", Rational.One, Dimensions.ElectricPotentialDimension);
    /// <summary>Ohm, $1\ \Omega = 1\ \mathrm{V/A}$.</summary>
    public static PhysicalUnit Ohm { get; } = new("Ω", Rational.One, Dimensions.ElectricResistanceDimension);
    /// <summary>Farad, $1\ \mathrm{F} = 1\ \mathrm{C/V}$.</summary>
    public static PhysicalUnit Farad { get; } = new("F", Rational.One, Dimensions.CapacitanceDimension);
    /// <summary>Tesla, $1\ \mathrm{T} = 1\ \mathrm{V\,s/m^2}$.</summary>
    public static PhysicalUnit Tesla { get; } = new("T", Rational.One, Dimensions.MagneticFluxDensityDimension);
    /// <summary>Hertz, $1\ \mathrm{Hz} = 1\ \mathrm{s^{-1}}$.</summary>
    public static PhysicalUnit Hertz { get; } = new("Hz", Rational.One, Dimensions.FrequencyDimension);

    private static readonly Dimensions L = Dimensions.LengthDimension, Mm = Dimensions.MassDimension, T = Dimensions.TimeDimension;

    // symbol -> (factor, dimension, accepts SI prefixes)
    private static readonly Dictionary<string, (Rational Factor, Dimensions Dims, bool Prefixable, int PiPower, Rational Offset)> Units = BuildUnits();

    private static Dictionary<string, (Rational, Dimensions, bool, int, Rational)> BuildUnits()
    {
        var u = new Dictionary<string, (Rational, Dimensions, bool, int, Rational)>(StringComparer.Ordinal);
        void Add(string s, Rational f, Dimensions d, bool p = false) => u[s] = (f, d, p, 0, Rational.Zero);
        var none = Dimensions.Dimensionless;
        // SI base units (gram carries the prefixes of the kilogram)
        Add("m", 1, L, true); Add("g", R(1, 1000), Mm, true); Add("s", 1, T, true); Add("A", 1, Dimensions.ElectricCurrentDimension, true);
        Add("K", 1, Dimensions.TemperatureDimension, true); Add("mol", 1, Dimensions.AmountOfSubstanceDimension, true);
        Add("cd", 1, Dimensions.LuminousIntensityDimension, true);
        // derived SI units with special names
        Add("N", 1, Dimensions.ForceDimension, true); Add("J", 1, Dimensions.EnergyDimension, true);
        Add("W", 1, Dimensions.PowerDimension, true); Add("Pa", 1, Dimensions.PressureDimension, true);
        Add("C", 1, Dimensions.ElectricChargeDimension, true); Add("V", 1, Dimensions.ElectricPotentialDimension, true);
        Add("Ω", 1, Dimensions.ElectricResistanceDimension, true); Add("ohm", 1, Dimensions.ElectricResistanceDimension, true);
        Add("S", 1, Dimensions.Dimensionless / Dimensions.ElectricResistanceDimension, true);
        Add("F", 1, Dimensions.CapacitanceDimension, true); Add("T", 1, Dimensions.MagneticFluxDensityDimension, true);
        Add("Wb", 1, Dimensions.MagneticFluxDensityDimension * L.Power(2), true);
        Add("H", 1, Dimensions.MagneticFluxDensityDimension * L.Power(2) / Dimensions.ElectricCurrentDimension, true);
        Add("Hz", 1, Dimensions.FrequencyDimension, true);
        Add("rad", 1, none, true); Add("sr", 1, none);
        // non-SI units accepted for use with the SI and common engineering units (all exact by definition)
        Add("L", R(1, 1000), L.Power(3), true); Add("l", R(1, 1000), L.Power(3), true);
        Add("min", 60, T); Add("h", 3600, T); Add("d", 86400, T);
        Add("t", 1000, Mm); Add("ha", 10000, L.Power(2)); Add("bar", 100000, Dimensions.PressureDimension, true);
        Add("eV", new Rational(1_602_176_634, BigInteger.Pow(10, 28)), Dimensions.EnergyDimension, true);
        Add("Wh", 3600, Dimensions.EnergyDimension, true); Add("cal", R(4184, 1000), Dimensions.EnergyDimension, true);
        Add("atm", 101325, Dimensions.PressureDimension); Add("Torr", R(101325, 760), Dimensions.PressureDimension);
        Add("in", R(254, 10000), L); Add("ft", R(3048, 10000), L); Add("yd", R(9144, 10000), L);
        Add("mi", R(1609344, 1000), L); Add("nmi", 1852, L); Add("kn", R(1852, 3600), Dimensions.SpeedDimension);
        Add("lb", R(45359237, 100000000), Mm); Add("oz", R(45359237, 1600000000), Mm);
        var lbf = R(45359237, 100000000) * R(980665, 100000);
        Add("lbf", lbf, Dimensions.ForceDimension); Add("psi", lbf / (R(254, 10000) * R(254, 10000)), Dimensions.PressureDimension);
        Add("gal", R(3785411784, 1000000000000), L.Power(3));
        Add("qt", R(3785411784, 4000000000000), L.Power(3)); Add("pt", R(3785411784, 8000000000000), L.Power(3));
        Add("ac", R(316160658, 78125), L.Power(2)); Add("wk", 604800, T);
        Add("st", 14 * R(45359237, 100000000), Mm); Add("slug", lbf / R(3048, 10000), Mm);
        Add("gn", R(196133, 20000), L / T.Power(2)); Add("kgf", R(196133, 20000), Dimensions.ForceDimension);
        Add("tf", R(196133, 20), Dimensions.ForceDimension); Add("dyn", R(1, 100000), Dimensions.ForceDimension);
        Add("pdl", R(45359237, 100000000) * R(3048, 10000), Dimensions.ForceDimension);
        Add("erg", R(1, 10000000), Dimensions.EnergyDimension); Add("BTU", R(52752792631, 50000000), Dimensions.EnergyDimension);
        Add("hp", 550 * lbf * R(3048, 10000), Dimensions.PowerDimension);
        Add("e", new Rational(1_602_176_634, BigInteger.Pow(10, 28)), Dimensions.ElectricChargeDimension);
        Add("%", R(1, 100), none);
        // astronomy: the astronomical unit, the light year of one Julian year and the parsec (648000/pi au)
        var au = new Rational(149_597_870_700);
        var julian = new Rational(31_557_600);
        Add("au", au, L); Add("yr", julian, T, true); Add("ly", 299_792_458 * julian, L, true);
        u["pc"] = (648000 * au, L, true, -1, Rational.Zero);
        // angles: factor times pi (1° = pi/180 rad)
        void AddAngle(string s, Rational f) => u[s] = (f, none, false, 1, Rational.Zero);
        AddAngle("°", R(1, 180)); AddAngle("deg", R(1, 180)); AddAngle("′", R(1, 10800)); AddAngle("arcmin", R(1, 10800));
        AddAngle("″", R(1, 648000)); AddAngle("arcsec", R(1, 648000)); AddAngle("gon", R(1, 200)); AddAngle("rev", 2);
        // affine temperature scales: T/K = (x + o) f
        void AddAffine(string s, Rational f, Rational o) => u[s] = (f, Dimensions.TemperatureDimension, false, 0, o);
        AddAffine("°C", 1, R(27315, 100)); AddAffine("℃", 1, R(27315, 100)); AddAffine("degC", 1, R(27315, 100));
        AddAffine("°F", R(5, 9), R(45967, 100)); AddAffine("℉", R(5, 9), R(45967, 100)); AddAffine("degF", R(5, 9), R(45967, 100));
        return u;
    }

    private static readonly (string Prefix, int Exponent)[] Prefixes =
    [
        ("da", 1), ("Y", 24), ("Z", 21), ("E", 18), ("P", 15), ("T", 12), ("G", 9), ("M", 6), ("k", 3), ("h", 2),
        ("d", -1), ("c", -2), ("m", -3), ("µ", -6), ("μ", -6), ("u", -6), ("n", -9), ("p", -12), ("f", -15),
        ("a", -18), ("z", -21), ("y", -24),
    ];

    /// <summary>Symbols of all units the parser knows (without prefixed forms).</summary>
    public static IReadOnlyCollection<string> KnownSymbols => Units.Keys;

    /// <summary>
    /// The units the parser knows for a dimension, from the smallest to the largest, without prefixed forms (the kilogram is
    /// listed, as the SI unit of mass): <c>PhysicalUnit.Known(Dimensions.LengthDimension)</c> gives <c>in</c>, <c>ft</c>,
    /// <c>m</c>, <c>au</c>, … Units with several spellings appear once.
    /// </summary>
    public static ImmutableArray<KnownUnit> Known(Dimensions dimensions)
    {
        var symbols = Units.Where(u => u.Value.Dims == dimensions)
            .DistinctBy(u => (u.Value.Factor, u.Value.PiPower, u.Value.Offset))
            .Select(u => u.Key);
        if (dimensions == Dimensions.MassDimension)
        {
            symbols = symbols.Append("kg");
        }

        return [.. symbols.Select(s => Parse(s))
            .OrderBy(u => u.Factor.ToDouble() * Math.Pow(Math.PI, u.PiPower))
            .Select(u => new KnownUnit(u, u.PiPower == 0))];
    }

    /// <summary>The units the parser knows for the dimension of this unit.</summary>
    public ImmutableArray<KnownUnit> SameDimensionUnits() => Known(Dimensions);

    /// <summary>
    /// Resolves a single unit symbol, with an optional SI prefix (<c>km</c>, <c>mA</c>, <c>µs</c>, <c>kWh</c>, <c>MPa</c>).
    /// Exact symbols take precedence over prefixed readings (<c>Pa</c> is the pascal, <c>min</c> the minute, <c>cd</c> the candela).
    /// </summary>
    public static bool TryResolveSymbol(string symbol, [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out PhysicalUnit? unit)
    {
        if (Units.TryGetValue(symbol, out var e))
        {
            // the parsec is the only unit with a negative power of pi, and it is not an angle
            unit = new(symbol, e.Factor, e.Dims) { PiPower = e.PiPower, ParsecPower = Math.Max(0, -e.PiPower), Offset = e.Offset };
            return true;
        }
        foreach (var (p, exp) in Prefixes)
        {
            if (symbol.Length > p.Length && symbol.StartsWith(p, StringComparison.Ordinal)
                && Units.TryGetValue(symbol[p.Length..], out var b) && b.Prefixable)
            {
                unit = new(symbol, Pow10(exp) * b.Factor, b.Dims) { PiPower = b.PiPower, ParsecPower = Math.Max(0, -b.PiPower) };
                return true;
            }
        }

        unit = null;
        return false;
    }

    #endregion

    #region Parsing

    /// <summary>
    /// Parses a unit expression. Grammar: factors separated by <c>*</c>, <c>·</c>, <c>⋅</c>, a space (all multiplication)
    /// or <c>/</c> (division, left-associative: <c>m/s/s</c> $= \mathrm{m\,s^{-2}}$); each factor is a unit symbol with
    /// optional SI prefix, the number <c>1</c>, or a parenthesised expression, optionally followed by an exponent:
    /// an integer <c>^2</c>, <c>^-1</c>, <c>²</c>, <c>⁻¹</c>, a decimal <c>^0.5</c>, <c>^-1.5</c>, or a fraction in parentheses
    /// <c>^(1/2)</c>, <c>^(-3/2)</c>. A fractional power must leave the factor rational (<c>Hz^(-1/2)</c>, <c>km^(2/3)</c>
    /// $= 100\ \mathrm{m^{2/3}}$; not <c>km^(1/2)</c>). Angles: <c>°</c>/<c>deg</c>, <c>′</c>/<c>arcmin</c>, <c>″</c>/<c>arcsec</c>,
    /// <c>gon</c>, <c>rev</c>; affine temperature scales: <c>°C</c>/<c>degC</c>/<c>℃</c>, <c>°F</c>/<c>degF</c>/<c>℉</c>.
    /// </summary>
    /// <exception cref="FormatException">The text is not a valid unit expression (unknown symbol, syntax, irrational factor).</exception>
    public static PhysicalUnit Parse(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var p = new Parser(text);
        var u = p.ParseAll();
        return u with { Symbol = text.Trim() };
    }

    /// <summary>Tries to parse a unit expression (see <see cref="Parse(string)"/>).</summary>
    public static bool TryParse(string? text, [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out PhysicalUnit? unit)
    {
        unit = null;
        if (text is null)
        {
            return false;
        }

        try { unit = Parse(text); return true; }
        catch (FormatException) { return false; }
    }

    private sealed class Parser(string text)
    {
        private int _pos;

        public PhysicalUnit ParseAll()
        {
            SkipSpaces();
            if (_pos >= text.Length)
            {
                return One;
            }

            var u = ParseProduct();
            SkipSpaces();
            if (_pos < text.Length)
            {
                throw Error($"unexpected '{text[_pos]}'");
            }

            return u;
        }

        private PhysicalUnit ParseProduct()
        {
            var u = ParsePower();
            while (true)
            {
                int save = _pos;
                bool hadSpace = SkipSpaces();
                if (_pos >= text.Length || text[_pos] == ')') { _pos = save; return u; }
                char c = text[_pos];
                if (c is '*' or '·' or '⋅' or '×') { _pos++; SkipSpaces(); u *= ParsePower(); }
                else if (c == '/') { _pos++; SkipSpaces(); u /= ParsePower(); }
                else if (hadSpace)
                {
                    u *= ParsePower();
                }
                else
                {
                    throw Error($"unexpected '{c}'");
                }
            }
        }

        private PhysicalUnit ParsePower()
        {
            var u = ParseAtom();
            SkipSpaces(peekOnly: true);
            if (_pos < text.Length && text[_pos] == '^')
            {
                _pos++;
                if (ReadExponent(text, ref _pos) is not { } k)
                {
                    throw Error("exponent expected after '^' (integer, decimal or fraction in parentheses such as ^(1/2))");
                }

                if (u.IsAffine)
                {
                    u = u with { Offset = Rational.Zero };
                }

                try { return u.Pow(k); }
                catch (DimensionalAnalysisException ex) { throw Error(ex.Message); }
            }
            if (_pos < text.Length && IsSuperscript(text[_pos]))
            {
                int sign = 1, k = 0;
                if (text[_pos] == '⁻') { sign = -1; _pos++; }
                else if (text[_pos] == '⁺')
                {
                    _pos++;
                }

                int digits = 0;
                while (_pos < text.Length && SuperscriptDigit(text[_pos]) is int d and >= 0) { k = 10 * k + d; _pos++; digits++; }
                if (digits == 0)
                {
                    throw Error("superscript digits expected");
                }

                if (u.IsAffine)
                {
                    u = u with { Offset = Rational.Zero };
                }

                return u.Pow(sign * k);
            }
            return u;
        }

        private PhysicalUnit ParseAtom()
        {
            if (_pos >= text.Length)
            {
                throw Error("unit expected");
            }

            char c = text[_pos];
            if (c == '(')
            {
                _pos++; SkipSpaces();
                var inner = ParseProduct();
                SkipSpaces();
                if (_pos >= text.Length || text[_pos] != ')')
                {
                    throw Error("')' expected");
                }

                _pos++;
                return inner;
            }
            if (c == '1' && (_pos + 1 >= text.Length || !char.IsAsciiDigit(text[_pos + 1]))) { _pos++; return One; }
            int start = _pos;
            while (_pos < text.Length && IsSymbolChar(text[_pos]))
            {
                _pos++;
            }

            if (_pos == start)
            {
                throw Error($"unit symbol expected at '{c}'");
            }

            var symbol = text[start.._pos];
            if (!TryResolveSymbol(symbol, out var unit))
            {
                throw Error($"unknown unit '{symbol}'");
            }

            return unit;
        }

        private static bool IsSymbolChar(char c) => char.IsLetter(c) || c is 'Ω' or 'µ' or '%' or '°' or '′' or '″' or '℃' or '℉';
        private static bool IsSuperscript(char c) => c is '⁻' or '⁺' || SuperscriptDigit(c) >= 0;
        private static int SuperscriptDigit(char c) => c switch
        {
            '⁰' => 0,
            '¹' => 1,
            '²' => 2,
            '³' => 3,
            '⁴' => 4,
            '⁵' => 5,
            '⁶' => 6,
            '⁷' => 7,
            '⁸' => 8,
            '⁹' => 9,
            _ => -1
        };

        private bool SkipSpaces(bool peekOnly = false)
        {
            int start = _pos;
            while (_pos < text.Length && char.IsWhiteSpace(text[_pos]))
            {
                _pos++;
            }

            if (peekOnly && _pos < text.Length && text[_pos] != '^')
            {
                _pos = start;
            }

            return _pos > start;
        }

        private FormatException Error(string message) => new($"Invalid unit '{text}': {message} (position {_pos}).");
    }

    #endregion

    #region Coherent SI units

    private static readonly (Dimensions Dims, string Symbol)[] NamedSI =
    [
        (Dimensions.ForceDimension, "N"), (Dimensions.EnergyDimension, "J"), (Dimensions.PowerDimension, "W"),
        (Dimensions.PressureDimension, "Pa"), (Dimensions.ElectricChargeDimension, "C"), (Dimensions.ElectricPotentialDimension, "V"),
        (Dimensions.ElectricResistanceDimension, "Ω"), (Dimensions.CapacitanceDimension, "F"),
        (Dimensions.MagneticFluxDensityDimension, "T"), (Dimensions.FrequencyDimension, "Hz"),
    ];

    private static readonly string[] BaseUnitSymbols = ["m", "kg", "s", "A", "K", "mol", "cd"];

    /// <summary>
    /// The coherent SI unit (factor 1) of a dimension. Uses the special name where one exists (N, J, W, Pa, C, V, Ω, F, T, Hz),
    /// otherwise a product of base units such as <c>kg·m^2/s</c>.
    /// </summary>
    public static PhysicalUnit SI(Dimensions dimensions)
    {
        foreach (var (d, s) in NamedSI)
        {
            if (d == dimensions)
            {
                return new(s, Rational.One, dimensions);
            }
        }

        if (dimensions.IsDimensionless)
        {
            return One;
        }

        var e = dimensions.ToArray();
        // order: kg, m, s, A, K, mol, cd reads most naturally (kg·m^2/s^2)
        int[] order = [1, 0, 2, 3, 4, 5, 6];
        var num = new List<string>(); var den = new List<string>();
        foreach (var i in order)
        {
            if (e[i].IsZero)
            {
                continue;
            }

            var a = Rational.Abs(e[i]);
            var s = a == 1 ? BaseUnitSymbols[i] : $"{BaseUnitSymbols[i]}^{ExponentText(a)}";
            (e[i] > 0 ? num : den).Add(s);
        }
        var sb = new StringBuilder(num.Count == 0 ? "1" : string.Join("·", num));
        if (den.Count == 1)
        {
            sb.Append('/').Append(den[0]);
        }
        else if (den.Count > 1)
        {
            sb.Append("/(").Append(string.Join("·", den)).Append(')');
        }

        return new(sb.ToString(), Rational.One, dimensions);
    }

    #endregion

    #region Further named units

    /// <summary>The unit <c>mm</c>.</summary>
    public static PhysicalUnit Millimeter => field ??= Parse("mm");
    /// <summary>The unit <c>cm</c>.</summary>
    public static PhysicalUnit Centimeter => field ??= Parse("cm");
    /// <summary>The unit <c>µm</c>.</summary>
    public static PhysicalUnit Micrometer => field ??= Parse("µm");
    /// <summary>The unit <c>nm</c>.</summary>
    public static PhysicalUnit Nanometer => field ??= Parse("nm");
    /// <summary>The unit <c>km</c>.</summary>
    public static PhysicalUnit Kilometer => field ??= Parse("km");
    /// <summary>The unit <c>in</c>.</summary>
    public static PhysicalUnit Inch => field ??= Parse("in");
    /// <summary>The unit <c>ft</c>.</summary>
    public static PhysicalUnit Foot => field ??= Parse("ft");
    /// <summary>The unit <c>yd</c>.</summary>
    public static PhysicalUnit Yard => field ??= Parse("yd");
    /// <summary>The unit <c>mi</c>.</summary>
    public static PhysicalUnit Mile => field ??= Parse("mi");
    /// <summary>The unit <c>nmi</c>.</summary>
    public static PhysicalUnit NauticalMile => field ??= Parse("nmi");
    /// <summary>The unit <c>g</c>.</summary>
    public static PhysicalUnit Gram => field ??= Parse("g");
    /// <summary>The unit <c>mg</c>.</summary>
    public static PhysicalUnit Milligram => field ??= Parse("mg");
    /// <summary>The unit <c>t</c>.</summary>
    public static PhysicalUnit Tonne => field ??= Parse("t");
    /// <summary>The unit <c>lb</c>.</summary>
    public static PhysicalUnit Pound => field ??= Parse("lb");
    /// <summary>The unit <c>oz</c>.</summary>
    public static PhysicalUnit Ounce => field ??= Parse("oz");
    /// <summary>The unit <c>ms</c>.</summary>
    public static PhysicalUnit Millisecond => field ??= Parse("ms");
    /// <summary>The unit <c>µs</c>.</summary>
    public static PhysicalUnit Microsecond => field ??= Parse("µs");
    /// <summary>The unit <c>ns</c>.</summary>
    public static PhysicalUnit Nanosecond => field ??= Parse("ns");
    /// <summary>The unit <c>min</c>.</summary>
    public static PhysicalUnit Minute => field ??= Parse("min");
    /// <summary>The unit <c>h</c>.</summary>
    public static PhysicalUnit Hour => field ??= Parse("h");
    /// <summary>The unit <c>d</c>.</summary>
    public static PhysicalUnit Day => field ??= Parse("d");
    /// <summary>The unit <c>wk</c>.</summary>
    public static PhysicalUnit Week => field ??= Parse("wk");
    /// <summary>The Julian year <c>yr</c> of 365.25 days.</summary>
    public static PhysicalUnit JulianYear => field ??= Parse("yr");
    /// <summary>The astronomical unit <c>au</c>, 149597870700 m.</summary>
    public static PhysicalUnit AstronomicalUnit => field ??= Parse("au");
    /// <summary>The light year <c>ly</c>: the way of light in one Julian year.</summary>
    public static PhysicalUnit LightYear => field ??= Parse("ly");
    /// <summary>The parsec <c>pc</c>, $648000/\pi$ astronomical units.</summary>
    public static PhysicalUnit Parsec => field ??= Parse("pc");
    /// <summary>The unit <c>m^2</c>.</summary>
    public static PhysicalUnit SquareMeter => field ??= Parse("m^2");
    /// <summary>The unit <c>m^3</c>.</summary>
    public static PhysicalUnit CubicMeter => field ??= Parse("m^3");
    /// <summary>The unit <c>ha</c>.</summary>
    public static PhysicalUnit Hectare => field ??= Parse("ha");
    /// <summary>The unit <c>L</c>.</summary>
    public static PhysicalUnit Liter => field ??= Parse("L");
    /// <summary>The unit <c>mL</c>.</summary>
    public static PhysicalUnit Milliliter => field ??= Parse("mL");
    /// <summary>The unit <c>m/s</c>.</summary>
    public static PhysicalUnit MeterPerSecond => field ??= Parse("m/s");
    /// <summary>The unit <c>m/s^2</c>.</summary>
    public static PhysicalUnit MeterPerSecondSquared => field ??= Parse("m/s^2");
    /// <summary>The unit <c>km/h</c>.</summary>
    public static PhysicalUnit KilometerPerHour => field ??= Parse("km/h");
    /// <summary>The unit <c>mi/h</c>.</summary>
    public static PhysicalUnit MilePerHour => field ??= Parse("mi/h");
    /// <summary>The unit <c>kn</c>.</summary>
    public static PhysicalUnit Knot => field ??= Parse("kn");
    /// <summary>The unit <c>kN</c>.</summary>
    public static PhysicalUnit Kilonewton => field ??= Parse("kN");
    /// <summary>The unit <c>N*m</c>.</summary>
    public static PhysicalUnit NewtonMeter => field ??= Parse("N*m");
    /// <summary>The unit <c>kPa</c>.</summary>
    public static PhysicalUnit Kilopascal => field ??= Parse("kPa");
    /// <summary>The unit <c>MPa</c>.</summary>
    public static PhysicalUnit Megapascal => field ??= Parse("MPa");
    /// <summary>The unit <c>bar</c>.</summary>
    public static PhysicalUnit Bar => field ??= Parse("bar");
    /// <summary>The unit <c>atm</c>.</summary>
    public static PhysicalUnit Atmosphere => field ??= Parse("atm");
    /// <summary>The unit <c>psi</c>.</summary>
    public static PhysicalUnit PoundPerSquareInch => field ??= Parse("psi");
    /// <summary>The unit <c>kJ</c>.</summary>
    public static PhysicalUnit Kilojoule => field ??= Parse("kJ");
    /// <summary>The unit <c>MJ</c>.</summary>
    public static PhysicalUnit Megajoule => field ??= Parse("MJ");
    /// <summary>The unit <c>Wh</c>.</summary>
    public static PhysicalUnit WattHour => field ??= Parse("Wh");
    /// <summary>The unit <c>kWh</c>.</summary>
    public static PhysicalUnit KilowattHour => field ??= Parse("kWh");
    /// <summary>The unit <c>cal</c>.</summary>
    public static PhysicalUnit Calorie => field ??= Parse("cal");
    /// <summary>The unit <c>kcal</c>.</summary>
    public static PhysicalUnit Kilocalorie => field ??= Parse("kcal");
    /// <summary>The unit <c>eV</c>.</summary>
    public static PhysicalUnit ElectronVolt => field ??= Parse("eV");
    /// <summary>The unit <c>mW</c>.</summary>
    public static PhysicalUnit Milliwatt => field ??= Parse("mW");
    /// <summary>The unit <c>kW</c>.</summary>
    public static PhysicalUnit Kilowatt => field ??= Parse("kW");
    /// <summary>The unit <c>MW</c>.</summary>
    public static PhysicalUnit Megawatt => field ??= Parse("MW");
    /// <summary>The unit <c>hp</c>.</summary>
    public static PhysicalUnit Horsepower => field ??= Parse("hp");
    /// <summary>The unit <c>kHz</c>.</summary>
    public static PhysicalUnit Kilohertz => field ??= Parse("kHz");
    /// <summary>The unit <c>MHz</c>.</summary>
    public static PhysicalUnit Megahertz => field ??= Parse("MHz");
    /// <summary>The unit <c>GHz</c>.</summary>
    public static PhysicalUnit Gigahertz => field ??= Parse("GHz");
    /// <summary>The unit <c>THz</c>.</summary>
    public static PhysicalUnit Terahertz => field ??= Parse("THz");
    /// <summary>The unit <c>mA</c>.</summary>
    public static PhysicalUnit Milliampere => field ??= Parse("mA");
    /// <summary>The unit <c>µA</c>.</summary>
    public static PhysicalUnit Microampere => field ??= Parse("µA");
    /// <summary>The unit <c>mV</c>.</summary>
    public static PhysicalUnit Millivolt => field ??= Parse("mV");
    /// <summary>The unit <c>kV</c>.</summary>
    public static PhysicalUnit Kilovolt => field ??= Parse("kV");
    /// <summary>The unit <c>mΩ</c>.</summary>
    public static PhysicalUnit Milliohm => field ??= Parse("mΩ");
    /// <summary>The unit <c>kΩ</c>.</summary>
    public static PhysicalUnit Kiloohm => field ??= Parse("kΩ");
    /// <summary>The unit <c>MΩ</c>.</summary>
    public static PhysicalUnit Megaohm => field ??= Parse("MΩ");
    /// <summary>The unit <c>S</c>.</summary>
    public static PhysicalUnit Siemens => field ??= Parse("S");
    /// <summary>The unit <c>mF</c>.</summary>
    public static PhysicalUnit Millifarad => field ??= Parse("mF");
    /// <summary>The unit <c>µF</c>.</summary>
    public static PhysicalUnit Microfarad => field ??= Parse("µF");
    /// <summary>The unit <c>nF</c>.</summary>
    public static PhysicalUnit Nanofarad => field ??= Parse("nF");
    /// <summary>The unit <c>pF</c>.</summary>
    public static PhysicalUnit Picofarad => field ??= Parse("pF");
    /// <summary>The unit <c>H</c>.</summary>
    public static PhysicalUnit Henry => field ??= Parse("H");
    /// <summary>The unit <c>mH</c>.</summary>
    public static PhysicalUnit Millihenry => field ??= Parse("mH");
    /// <summary>The unit <c>µH</c>.</summary>
    public static PhysicalUnit Microhenry => field ??= Parse("µH");
    /// <summary>The unit <c>Wb</c>.</summary>
    public static PhysicalUnit Weber => field ??= Parse("Wb");
    /// <summary>The unit <c>A*h</c>.</summary>
    public static PhysicalUnit AmpereHour => field ??= Parse("A*h");
    /// <summary>The unit <c>mA*h</c>.</summary>
    public static PhysicalUnit MilliampereHour => field ??= Parse("mA*h");
    /// <summary>The unit <c>rad</c>.</summary>
    public static PhysicalUnit Radian => field ??= Parse("rad");
    /// <summary>The unit <c>sr</c>.</summary>
    public static PhysicalUnit Steradian => field ??= Parse("sr");
    /// <summary>The unit <c>°</c>.</summary>
    public static PhysicalUnit Degree => field ??= Parse("°");
    /// <summary>The unit <c>rev</c>.</summary>
    public static PhysicalUnit Revolution => field ??= Parse("rev");
    /// <summary>The unit <c>%</c>.</summary>
    public static PhysicalUnit Percent => field ??= Parse("%");
    /// <summary>The unit <c>°C</c>.</summary>
    public static PhysicalUnit DegreeCelsius => field ??= Parse("°C");
    /// <summary>The unit <c>°F</c>.</summary>
    public static PhysicalUnit DegreeFahrenheit => field ??= Parse("°F");

    /// <summary>A quantity of <paramref name="value"/> in <paramref name="unit"/>: <c>100 * PhysicalUnit.Millimeter</c>.</summary>
    public static Quantity operator *(Rational value, PhysicalUnit unit)
    {
        ArgumentNullException.ThrowIfNull(unit);
        return new(value, unit);
    }

    #endregion
}

/// <summary>A unit of <see cref="PhysicalUnit.Known(Dimensions)"/>.</summary>
/// <param name="Unit">The unit.</param>
/// <param name="IsExactInSi">
/// <c>true</c> if the factor to the SI unit is rational. <c>false</c> if it contains $\pi$ (angle units, parsec): the
/// conversion to SI is then approximated, while conversions between units with the same power of $\pi$ stay exact.
/// </param>
public sealed record KnownUnit(PhysicalUnit Unit, bool IsExactInSi)
{
    /// <inheritdoc/>
    public override string ToString() => IsExactInSi ? Unit.Symbol : Unit.Symbol + " (times pi)";
}
