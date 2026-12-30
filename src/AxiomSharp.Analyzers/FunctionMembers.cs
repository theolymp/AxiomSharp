using System;
using System.Collections.Generic;

namespace AxiomSharp.Analyzers;

/// <summary>
/// The canonical function names for which <c>Fn.Member(x)</c> builds exactly the node of the string (AXS0007).
/// <c>sqrt</c> is missing on purpose: <c>Fn.Sqrt</c> builds a power.
/// </summary>
internal static class FunctionMembers
{
    public static readonly IReadOnlyDictionary<string, string> ByName = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["sin"] = "Sin",
        ["cos"] = "Cos",
        ["tan"] = "Tan",
        ["cot"] = "Cot",
        ["sec"] = "Sec",
        ["csc"] = "Csc",
        ["asin"] = "Asin",
        ["acos"] = "Acos",
        ["atan"] = "Atan",
        ["acot"] = "Acot",
        ["asec"] = "Asec",
        ["acsc"] = "Acsc",
        ["sinh"] = "Sinh",
        ["cosh"] = "Cosh",
        ["tanh"] = "Tanh",
        ["coth"] = "Coth",
        ["sech"] = "Sech",
        ["csch"] = "Csch",
        ["arsinh"] = "Asinh",
        ["arcosh"] = "Acosh",
        ["artanh"] = "Atanh",
        ["arcoth"] = "Acoth",
        ["arsech"] = "Asech",
        ["arcsch"] = "Acsch",
        ["exp"] = "Exp",
        ["ln"] = "Ln",
        ["log10"] = "Log10",
        ["log2"] = "Log2",
        ["cbrt"] = "Cbrt",
        ["abs"] = "Abs",
        ["sign"] = "Sign",
        ["floor"] = "Floor",
        ["ceil"] = "Ceiling",
        ["round"] = "Round",
        ["frac"] = "Fraction",
        ["heaviside"] = "Heaviside",
        ["delta"] = "Delta",
        ["rect"] = "Rect",
        ["kronecker"] = "Kronecker",
        ["gamma"] = "Gamma",
        ["lngamma"] = "LnGamma",
        ["digamma"] = "Digamma",
        ["factorial"] = "Factorial",
        ["zeta"] = "Zeta",
        ["erf"] = "Erf",
        ["erfc"] = "Erfc",
        ["erfi"] = "Erfi",
        ["InverseErf"] = "InverseErf",
        ["ei"] = "Ei",
        ["li"] = "Li",
        ["si"] = "Si",
        ["ci"] = "Ci",
        ["cin"] = "Cin",
        ["lambertw"] = "LambertW",
        ["lambertwm"] = "LambertWm1",
        ["EllipticK"] = "EllipticK",
        ["EllipticE"] = "EllipticE",
    };
}
