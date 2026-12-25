#nullable enable

using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;

namespace AxiomSharp.AdvancedFunctions;

/// <summary>
/// Registers the special functions of <see cref="RationalSpecialFunctions"/> with Core's <see cref="FunctionRegistry"/>,
/// so that function expressions such as <c>Expression.Function("gamma", x)</c> can be evaluated with
/// <see cref="Expression.Evaluate(ReadOnlySpan{Binding})"/> at the accuracy of the <see cref="EvaluationContext"/>.
/// </summary>
/// <remarks>
/// Registration happens automatically when the assembly is loaded (module initializer); calling
/// <see cref="EnsureRegistered"/> is only needed when nothing else from this assembly has been used yet.
/// Registered names (case-insensitive): <c>gamma</c>, <c>lngamma</c>/<c>loggamma</c>/<c>ln_gamma</c>,
/// <c>digamma</c>/<c>psi</c>, <c>factorial</c> ($\Gamma(x+1)$), <c>erf</c>, <c>erfc</c>, <c>erfi</c>, <c>ei</c>, <c>zeta</c>,
/// <c>elliptick</c>, <c>elliptice</c>, and the Bessel functions of integer order $0 \le n \le 20$ as
/// <c>besselj0</c>, <c>besselj[0]</c>, … (likewise <c>bessely</c>, <c>besseli</c>, <c>besselk</c>).
/// </remarks>
public static class SpecialFunctionRegistration
{
    private static int _registered;

    /// <summary>The largest Bessel order registered under a unary name.</summary>
    public const int MaxRegisteredBesselOrder = 20;

    [ModuleInitializer]
    [SuppressMessage("Usage", "CA2255:The 'ModuleInitializer' attribute should not be used in libraries",
        Justification = "Registers evaluable function names once per process.")]
    internal static void Initialize() => EnsureRegistered();

    /// <summary>Registers all functions (idempotent, thread-safe).</summary>
    public static void EnsureRegistered()
    {
        if (Interlocked.Exchange(ref _registered, 1) == 1)
        {
            return;
        }

        FunctionRegistry.Register("gamma", (x, c) => RationalSpecialFunctions.Gamma(x, c.Digits));
        FunctionRegistry.Register("factorial", (x, c) => RationalSpecialFunctions.Gamma(x + 1, c.Digits));
        Func<Rational, EvaluationContext, Rational> lnGamma = (x, c) => RationalSpecialFunctions.LnGamma(x, c.Digits);
        foreach (var name in new[] { "lngamma", "loggamma", "ln_gamma" })
        {
            FunctionRegistry.Register(name, lnGamma);
        }

        Func<Rational, EvaluationContext, Rational> psi = (x, c) => RationalSpecialFunctions.Digamma(x, c.Digits);
        FunctionRegistry.Register("digamma", psi);
        FunctionRegistry.Register("psi", psi);
        for (int m = 1; m <= 20; m++)
        {
            int order = m;
            Register("polygamma", order, (x, c) => RationalSpecialFunctions.Polygamma(order, x, c.Digits));
        }

        FunctionRegistry.Register("erf", (x, c) => RationalSpecialFunctions.Erf(x, c.Digits));
        FunctionRegistry.Register("erfc", (x, c) => RationalSpecialFunctions.Erfc(x, c.Digits));
        FunctionRegistry.Register("erfi", (x, c) => RationalSpecialFunctions.Erfi(x, c.Digits));
        FunctionRegistry.Register("ei", (x, c) => RationalSpecialFunctions.Ei(x, c.Digits));
        FunctionRegistry.Register("zeta", (x, c) => RationalSpecialFunctions.Zeta(x, c.Digits));
        FunctionRegistry.Register("elliptick", (x, c) => RationalSpecialFunctions.EllipticK(x, c.Digits));
        FunctionRegistry.Register("elliptice", (x, c) => RationalSpecialFunctions.EllipticE(x, c.Digits));

        for (int n = 0; n <= MaxRegisteredBesselOrder; n++)
        {
            int order = n;
            Register($"besselj", order, (x, c) => RationalSpecialFunctions.BesselJ(order, x, c.Digits));
            Register($"bessely", order, (x, c) => RationalSpecialFunctions.BesselY(order, x, c.Digits));
            Register($"besseli", order, (x, c) => RationalSpecialFunctions.BesselI(order, x, c.Digits));
            Register($"besselk", order, (x, c) => RationalSpecialFunctions.BesselK(order, x, c.Digits));
        }
    }

    private static void Register(string prefix, int order, Func<Rational, EvaluationContext, Rational> f)
    {
        FunctionRegistry.Register($"{prefix}{order}", f);
        FunctionRegistry.Register($"{prefix}[{order}]", f);
    }
}
