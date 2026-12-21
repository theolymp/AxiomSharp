#nullable enable

using AxiomSharp.Core.Expressions;

namespace AxiomSharp.Calculus;

/// <summary>
/// Special functions directly on <see cref="Expression"/>: <c>Expression.Erf(x)</c>, <c>Expression.BesselJ(0, x)</c>. They build the same
/// expressions as the classes in <see cref="SpecialFunctions"/>.
/// </summary>
public static class ExpressionSpecialFunctions
{
    extension(Expression)
    {
        /// <summary>$\ln\Gamma(z)$.</summary>
        public static Expression LogGamma(Expression z) => SpecialFunctions.Gamma.LogGamma(z);

        /// <summary>The beta function $B(x, y)$.</summary>
        public static Expression Beta(Expression x, Expression y) => SpecialFunctions.Beta.Function(x, y);

        /// <summary>The error function $\operatorname{erf} x$.</summary>
        public static Expression Erf(Expression x) => SpecialFunctions.ErrorFunctions.Erf(x);

        /// <summary>$\operatorname{erfc} x = 1 - \operatorname{erf} x$.</summary>
        public static Expression Erfc(Expression x) => SpecialFunctions.ErrorFunctions.Erfc(x);

        /// <summary>The imaginary error function $\operatorname{erfi} x$.</summary>
        public static Expression Erfi(Expression x) => SpecialFunctions.ErrorFunctions.Erfi(x);

        /// <summary>The Bessel function $J_n(x)$.</summary>
        public static Expression BesselJ(Expression n, Expression x) => SpecialFunctions.Bessel.J(n, x);

        /// <summary>The Bessel function $Y_n(x)$.</summary>
        public static Expression BesselY(Expression n, Expression x) => SpecialFunctions.Bessel.Y(n, x);

        /// <summary>The modified Bessel function $I_n(x)$.</summary>
        public static Expression BesselI(Expression n, Expression x) => SpecialFunctions.Bessel.I(n, x);

        /// <summary>The modified Bessel function $K_n(x)$.</summary>
        public static Expression BesselK(Expression n, Expression x) => SpecialFunctions.Bessel.K(n, x);

        /// <summary>The Legendre polynomial $P_n(x)$.</summary>
        public static Expression LegendreP(Expression n, Expression x) => SpecialFunctions.Legendre.P(n, x);

        /// <summary>The Hermite polynomial $H_n(x)$.</summary>
        public static Expression HermiteH(Expression n, Expression x) => SpecialFunctions.Hermite.H(n, x);

        /// <summary>The Laguerre polynomial $L_n(x)$.</summary>
        public static Expression LaguerreL(Expression n, Expression x) => SpecialFunctions.Laguerre.L(n, x);

        /// <summary>The Chebyshev polynomial $T_n(x)$.</summary>
        public static Expression ChebyshevT(Expression n, Expression x) => SpecialFunctions.Chebyshev.T(n, x);

        /// <summary>The Chebyshev polynomial $U_n(x)$.</summary>
        public static Expression ChebyshevU(Expression n, Expression x) => SpecialFunctions.Chebyshev.U(n, x);

        /// <summary>The complete elliptic integral $K(k)$.</summary>
        public static Expression EllipticK(Expression k) => SpecialFunctions.Elliptic.K(k);

        /// <summary>The complete elliptic integral $E(k)$.</summary>
        public static Expression EllipticE(Expression k) => SpecialFunctions.Elliptic.E(k);
    }
}
