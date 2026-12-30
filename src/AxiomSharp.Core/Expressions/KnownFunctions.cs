using System.Collections.Frozen;

namespace AxiomSharp.Core.Expressions;

/// <summary>
/// The names of the functions the library knows, one canonical name per function. Code that creates or recognises a
/// <see cref="FunctionExpression"/> uses these constants; to build one, use the typed members of <see cref="Fn"/>.
/// </summary>
/// <remarks>
/// Function nodes are not renamed when they are built: <c>arcsin(x)</c> and <c>asin(x)</c> stay different nodes with the
/// same value. <see cref="Canonical"/> and <see cref="Is"/> treat the spellings alike.
/// </remarks>
public static class KnownFunctions
{
    public const string Sin = "sin";
    public const string Cos = "cos";
    public const string Tan = "tan";
    public const string Cot = "cot";
    public const string Sec = "sec";
    public const string Csc = "csc";
    public const string Asin = "asin";
    public const string Acos = "acos";
    public const string Atan = "atan";
    public const string Acot = "acot";
    public const string Asec = "asec";
    public const string Acsc = "acsc";
    public const string Atan2 = "atan2";
    public const string Sinh = "sinh";
    public const string Cosh = "cosh";
    public const string Tanh = "tanh";
    public const string Coth = "coth";
    public const string Sech = "sech";
    public const string Csch = "csch";
    public const string Asinh = "arsinh";
    public const string Acosh = "arcosh";
    public const string Atanh = "artanh";
    public const string Acoth = "arcoth";
    public const string Asech = "arsech";
    public const string Acsch = "arcsch";
    public const string Exp = "exp";
    public const string Ln = "ln";
    public const string Log10 = "log10";
    public const string Log2 = "log2";
    public const string Sqrt = "sqrt";
    public const string Cbrt = "cbrt";
    public const string Abs = "abs";
    public const string Sign = "sign";
    public const string Floor = "floor";
    public const string Ceiling = "ceil";
    public const string Round = "round";
    public const string Fraction = "frac";
    public const string Heaviside = "heaviside";
    public const string Delta = "delta";
    public const string Rect = "rect";
    public const string Kronecker = "kronecker";
    public const string Gamma = "gamma";
    public const string LnGamma = "lngamma";
    public const string Digamma = "digamma";
    public const string Polygamma = "polygamma";
    public const string Factorial = "factorial";
    public const string Beta = "beta";
    public const string Zeta = "zeta";
    public const string Erf = "erf";
    public const string Erfc = "erfc";
    public const string Erfi = "erfi";
    public const string InverseErf = "InverseErf";
    public const string Ei = "ei";
    public const string Li = "li";
    public const string Si = "si";
    public const string Ci = "ci";
    public const string Cin = "cin";
    public const string LambertW = "lambertw";
    public const string LambertWm1 = "lambertwm";
    public const string PolyLog = "polylog";
    public const string EllipticK = "EllipticK";
    public const string EllipticE = "EllipticE";
    public const string EllipticF = "EllipticF";
    public const string EllipticPi = "EllipticPi";
    public const string BesselJ = "besselj";
    public const string BesselY = "bessely";
    public const string BesselI = "besseli";
    public const string BesselK = "besselk";
    public const string Hypergeometric1F1 = "Hypergeometric1F1";
    public const string Hypergeometric2F1 = "Hypergeometric2F1";

    private static readonly FrozenDictionary<string, string> Aliases = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        ["arcsin"] = Asin,
        ["arccos"] = Acos,
        ["arctan"] = Atan,
        ["arccot"] = Acot,
        ["arcsec"] = Asec,
        ["arccsc"] = Acsc,
        ["asinh"] = Asinh,
        ["arcsinh"] = Asinh,
        ["acosh"] = Acosh,
        ["arccosh"] = Acosh,
        ["atanh"] = Atanh,
        ["arctanh"] = Atanh,
        ["acoth"] = Acoth,
        ["arccoth"] = Acoth,
        ["asech"] = Asech,
        ["arcsech"] = Asech,
        ["acsch"] = Acsch,
        ["arccsch"] = Acsch,
        ["log"] = Ln,
        ["lg"] = Log10,
        ["ld"] = Log2,
        ["lb"] = Log2,
        ["sgn"] = Sign,
        ["signum"] = Sign,
        ["ceiling"] = Ceiling,
        ["step"] = Heaviside,
        ["loggamma"] = LnGamma,
        ["ln_gamma"] = LnGamma,
        ["psi"] = Digamma,
    }.ToFrozenDictionary(StringComparer.OrdinalIgnoreCase);

    /// <summary>All canonical names.</summary>
    public static IReadOnlyList<string> Names { get; } =
    [
        Sin,
        Cos,
        Tan,
        Cot,
        Sec,
        Csc,
        Asin,
        Acos,
        Atan,
        Acot,
        Asec,
        Acsc,
        Atan2,
        Sinh,
        Cosh,
        Tanh,
        Coth,
        Sech,
        Csch,
        Asinh,
        Acosh,
        Atanh,
        Acoth,
        Asech,
        Acsch,
        Exp,
        Ln,
        Log10,
        Log2,
        Sqrt,
        Cbrt,
        Abs,
        Sign,
        Floor,
        Ceiling,
        Round,
        Fraction,
        Heaviside,
        Delta,
        Rect,
        Kronecker,
        Gamma,
        LnGamma,
        Digamma,
        Polygamma,
        Factorial,
        Beta,
        Zeta,
        Erf,
        Erfc,
        Erfi,
        InverseErf,
        Ei,
        Li,
        Si,
        Ci,
        Cin,
        LambertW,
        LambertWm1,
        PolyLog,
        EllipticK,
        EllipticE,
        EllipticF,
        EllipticPi,
        BesselJ,
        BesselY,
        BesselI,
        BesselK,
        Hypergeometric1F1,
        Hypergeometric2F1
    ];

    private static readonly FrozenDictionary<string, string> ByName = Names.ToFrozenDictionary(n => n, StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// The canonical name for a spelling in any letter case, for example <c>arctan</c> gives <c>atan</c>; an unknown name
    /// (a function of your own) is returned unchanged.
    /// </summary>
    public static string Canonical(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        return Aliases.TryGetValue(name, out var canonical) || ByName.TryGetValue(name, out canonical) ? canonical : name;
    }

    /// <summary>
    /// True if <paramref name="node"/> calls the function <paramref name="name"/> (any spelling) with
    /// <paramref name="arguments"/> arguments: <c>EllipticE</c> is $E(k)$ with one and $E(\varphi, k)$ with two.
    /// </summary>
    public static bool Is(Expression node, string name, int arguments = 1)
    {
        ArgumentNullException.ThrowIfNull(node);
        return node is FunctionExpression f
            && (f.GetType() == typeof(FunctionExpression) ? arguments == 1 : f.GetChildren().Count == arguments)
            && Canonical(f.FunctionName) == Canonical(name);
    }

    // The package that registers a function of this name, or null if Core evaluates it or nobody does.
    internal static string? Package(string name) => Canonical(name) switch
    {
        Gamma or LnGamma or Digamma or Beta or Zeta or Erf or Erfc or Erfi or InverseErf or Ei or Li or Si or Ci or Cin
            or EllipticK or EllipticE or EllipticF or EllipticPi or Hypergeometric1F1 or Hypergeometric2F1 => "AxiomSharp.AdvancedFunctions",
        Heaviside or Delta or Rect => "AxiomSharp.Calculus",
        var n when n.StartsWith(Polygamma, StringComparison.Ordinal) || n.StartsWith("bessel", StringComparison.Ordinal)
            => "AxiomSharp.AdvancedFunctions",
        _ => null,
    };
}
