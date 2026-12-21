using System.Globalization;
using System.Numerics;
using AxiomSharp.Core.Expressions;

namespace AxiomSharp.Units.Core;

/// <summary>
/// Reports the factor chain of a unit conversion through <see cref="Steps"/>. The quantity types call this from
/// <c>ToUnit</c>, so a conversion made inside <c>Steps.Capture(...)</c> yields a readable derivation:
/// factor of the source unit, value in the SI base unit, factor of the target unit, result.
/// </summary>
internal static class UnitSteps
{
    private static string Num<TNumber>(TNumber value) where TNumber : INumber<TNumber>
    {
        var text = value is IFormattable f ? f.ToString(null, CultureInfo.InvariantCulture) : value.ToString() ?? "";
        var slash = text.IndexOf('/');
        return slash > 0 ? $@"\frac{{{text[..slash]}}}{{{text[(slash + 1)..]}}}" : text;
    }

    private static string Unit(string symbol) => $@"\,\text{{{symbol}}}";

    /// <summary>Records the three steps of a multiplicative conversion $x\,u \to x f_u\,u_0 \to x f_u / f_v\,v$.</summary>
    public static void Report<TNumber>(
        TNumber value, string fromSymbol, TNumber fromFactor, string baseSymbol,
        TNumber baseValue, TNumber toFactor, string toSymbol, TNumber result)
        where TNumber : INumber<TNumber>
    {
        Steps.AddFormula($"Factor of the source unit to the SI base unit ({fromSymbol} to {baseSymbol})",
            $@"1{Unit(fromSymbol)} = {Num(fromFactor)}{Unit(baseSymbol)}", rule: "unit factor");
        Steps.AddFormula($"Express the value in the base unit {baseSymbol}",
            $@"{Num(value)}{Unit(fromSymbol)} = {Num(value)} \cdot {Num(fromFactor)}{Unit(baseSymbol)} = {Num(baseValue)}{Unit(baseSymbol)}",
            rule: "multiply by the source factor");
        Steps.AddFormula($"Divide by the factor of the target unit ({toSymbol} to {baseSymbol})",
            $@"1{Unit(toSymbol)} = {Num(toFactor)}{Unit(baseSymbol)}, \quad {Num(baseValue)}{Unit(baseSymbol)} \,/\, {Num(toFactor)} = {Num(result)}{Unit(toSymbol)}",
            rule: "divide by the target factor");
    }

    /// <summary>Records an affine temperature conversion through kelvin.</summary>
    public static void ReportAffine<TNumber>(
        TNumber value, string fromSymbol, TNumber kelvin, TNumber result, string toSymbol)
        where TNumber : INumber<TNumber>
    {
        Steps.AddFormula($"Convert {fromSymbol} to kelvin (offset and factor of the scale)",
            $@"T_{{\mathrm{{K}}}} = {Num(kelvin)}", rule: "affine conversion");
        Steps.AddFormula($"Convert kelvin to {toSymbol}",
            $@"{Num(value)}{Unit(fromSymbol)} = {Num(result)}{Unit(toSymbol)}", rule: "affine conversion");
    }
}
