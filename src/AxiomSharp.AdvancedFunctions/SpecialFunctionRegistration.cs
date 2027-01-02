#nullable enable

using AxiomSharp.Core.Compilation;
using System.Globalization;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;

namespace AxiomSharp.AdvancedFunctions;

/// <summary>
/// Registers the special functions of <see cref="RationalSpecialFunctions"/> with Core's <see cref="FunctionRegistry"/>,
/// so that function expressions such as <c>Expression.Function("gamma", x)</c> can be evaluated with
/// <see cref="Expression.Evaluate(ReadOnlySpan{Binding})"/> at the accuracy of the <see cref="EvaluationContext"/>.
/// </summary>
/// <remarks>
/// Registration happens automatically, at the latest when an expression names a function that is not known yet; calling
/// <see cref="EnsureRegistered"/> is not necessary.
/// Registered names (case-insensitive): <c>gamma</c>, <c>lngamma</c>/<c>loggamma</c>/<c>ln_gamma</c>,
/// <c>digamma</c>/<c>psi</c>, <c>factorial</c> ($\Gamma(x+1)$), <c>erf</c>, <c>erfc</c>, <c>erfi</c>, <c>ei</c>, <c>zeta</c>,
/// <c>elliptick</c>, <c>elliptice</c>, <c>si</c>, <c>ci</c>, <c>cin</c>, <c>li</c>, <c>inverseerf</c>, and the Bessel functions of integer order $0 \le n \le 20$ as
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
        FunctionRegistry.Register("si", (x, c) => RationalSpecialFunctions.SineIntegral(x, c.Digits));
        FunctionRegistry.Register("ci", (x, c) => RationalSpecialFunctions.CosineIntegral(x, c.Digits));
        FunctionRegistry.Register("cin", (x, c) => RationalSpecialFunctions.EntireCosineIntegral(x, c.Digits));
        FunctionRegistry.Register("ei", (x, c) => RationalSpecialFunctions.Ei(x, c.Digits));
        FunctionRegistry.Register("inverseerf", (x, c) => RationalSpecialFunctions.InverseErf(x, c.Digits));
        FunctionRegistry.Register("li", (x, c) => LogarithmicIntegral(x, c.Digits));
        FunctionRegistry.Register("zeta", (x, c) => RationalSpecialFunctions.Zeta(x, c.Digits));
        FunctionRegistry.Register("elliptick", (x, c) => RationalSpecialFunctions.EllipticK(x, c.Digits));
        FunctionRegistry.Register("elliptice", (x, c) => RationalSpecialFunctions.EllipticE(x, c.Digits));

        RegisterSeveralArguments();

        for (int n = 0; n <= MaxRegisteredBesselOrder; n++)
        {
            int order = n;
            Register($"besselj", order, (x, c) => RationalSpecialFunctions.BesselJ(order, x, c.Digits));
            Register($"bessely", order, (x, c) => RationalSpecialFunctions.BesselY(order, x, c.Digits));
            Register($"besseli", order, (x, c) => RationalSpecialFunctions.BesselI(order, x, c.Digits));
            Register($"besselk", order, (x, c) => RationalSpecialFunctions.BesselK(order, x, c.Digits));
        }

        RegisterDouble();
    }

    // the double kernels of compiled functions; after the exact registrations, which would drop them
    private static void RegisterDouble()
    {
        static void Add(string name, Func<double, double> f) => FunctionRegistry.SetNumeric(name, new NumericKernel<double>(f, null));

        Add("gamma", DoubleSpecialFunctions.Gamma);
        Add("factorial", x => DoubleSpecialFunctions.Gamma(x + 1));
        foreach (var name in new[] { "lngamma", "loggamma", "ln_gamma" })
        {
            Add(name, DoubleSpecialFunctions.LnGamma);
        }

        Add("erf", DoubleSpecialFunctions.Erf);
        Add("erfc", DoubleSpecialFunctions.Erfc);
        for (int n = 0; n <= MaxRegisteredBesselOrder; n++)
        {
            int order = n;
            foreach (var name in new[] { $"{order}", $"[{order}]" })
            {
                Add("besselj" + name, x => DoubleSpecialFunctions.BesselJ(order, x));
                Add("bessely" + name, x => DoubleSpecialFunctions.BesselY(order, x));
                Add("besseli" + name, x => DoubleSpecialFunctions.BesselI(order, x));
                Add("besselk" + name, x => DoubleSpecialFunctions.BesselK(order, x));
            }
        }
    }

    private static void RegisterSeveralArguments()
    {
        static int Order(Rational n, string name) => n.IsInteger && System.Numerics.BigInteger.Abs(n.Numerator) <= 10_000
            ? (int)n.Numerator
            : throw new NotSupportedException($"{name} is only evaluable for integer order.");

        FunctionRegistry.Register("beta", 2, (x, c) => RationalSpecialFunctions.Beta(x[0], x[1], c.Digits));
        FunctionRegistry.Register("besselj", 2, (x, c) => RationalSpecialFunctions.BesselJ(Order(x[0], "besselj"), x[1], c.Digits));
        FunctionRegistry.Register("bessely", 2, (x, c) => RationalSpecialFunctions.BesselY(Order(x[0], "bessely"), x[1], c.Digits));
        FunctionRegistry.Register("besseli", 2, (x, c) => RationalSpecialFunctions.BesselI(Order(x[0], "besseli"), x[1], c.Digits));
        FunctionRegistry.Register("besselk", 2, (x, c) => RationalSpecialFunctions.BesselK(Order(x[0], "besselk"), x[1], c.Digits));
        FunctionRegistry.Register("polygamma", 2, (x, c) => RationalSpecialFunctions.Polygamma(Order(x[0], "polygamma"), x[1], c.Digits));
        FunctionRegistry.Register("ellipticf", 2, (x, c) => RationalSpecialFunctions.EllipticF(x[0], x[1], c.Digits));
        FunctionRegistry.Register("elliptice", 2, (x, c) => RationalSpecialFunctions.EllipticE(x[0], x[1], c.Digits));
        FunctionRegistry.Register("ellipticpi", 3, (x, c) => RationalSpecialFunctions.EllipticPi(x[0], x[1], x[2], c.Digits));
        FunctionRegistry.Register("hypergeometric1f1", 3,
            (x, c) => RationalSpecialFunctions.ConfluentHypergeometric1F1(x[0], x[1], x[2], c.Digits));
        FunctionRegistry.Register("hypergeometric2f1", 4,
            (x, c) => RationalSpecialFunctions.GaussHypergeometric2F1(x[0], x[1], x[2], x[3], c.Digits));
    }

    // li x = Ei(ln x); next to 1 the logarithm needs more digits, and for large x its error is multiplied by x / ln x
    private static Rational LogarithmicIntegral(Rational x, int digits)
    {
        if (x.IsNegative || x.IsOne)
        {
            throw new ArgumentOutOfRangeException(nameof(x), "li requires x ≥ 0 and x ≠ 1.");
        }

        if (x.IsZero)
        {
            return Rational.Zero;
        }

        int size = (int)(System.Numerics.BigInteger.Abs(x.Numerator) / x.Denominator).ToString(CultureInfo.InvariantCulture).Length;
        int working = Math.Min(RationalMath.MaxDigits, digits + size + 10);
        var log = RationalMath.Ln(x, working);
        while (working < RationalMath.MaxDigits
               && Rational.Abs(log) < new Rational(1, System.Numerics.BigInteger.Pow(10, Math.Max(0, working - digits - size - 5))))
        {
            working = Math.Min(RationalMath.MaxDigits, 2 * working);
            log = RationalMath.Ln(x, working);
        }

        return RationalSpecialFunctions.Ei(log, digits);
    }

    private static void Register(string prefix, int order, Func<Rational, EvaluationContext, Rational> f)
    {
        FunctionRegistry.Register($"{prefix}{order}", f);
        FunctionRegistry.Register($"{prefix}[{order}]", f);
    }
}
