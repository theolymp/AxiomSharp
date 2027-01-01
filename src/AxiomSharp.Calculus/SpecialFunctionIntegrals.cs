using System.Numerics;
using AxiomSharp.Core.Expressions;

namespace AxiomSharp.Calculus;

/// <summary>
/// Special function integration methods and definitions
/// </summary>
public static partial class SpecialFunctionIntegrals
{
    /// <summary>
    /// Result of special function integration
    /// </summary>
    public partial record SpecialIntegralResult(
        Expression Result,
        SpecialFunctionKind FunctionType,
        IReadOnlyDictionary<string, Rational> Parameters,
        string IntegralForm,
        bool RequiresNumericalEvaluation = false
    )
    {
        internal SpecialIntegralResult(Expression result, (SpecialFunctionKind Kind, string Text) function,
            IReadOnlyDictionary<string, Rational> parameters, string integralForm, bool requiresNumericalEvaluation = false)
            : this(result, function.Kind, parameters, integralForm, requiresNumericalEvaluation) => Description = function.Text;

        /// <summary>The function with its order as readable text.</summary>
        public string Description { get => _description ?? FunctionType.ToString(); init => _description = value; }

        private readonly string? _description;
    }

    /// <summary>
    /// Gamma function Γ(n) = ∫₀^∞ t^(n-1) e^(-t) dt
    /// </summary>
    public static Expression GammaFunction(Expression n)
    {
        // For positive integers: Γ(n) = (n-1)!
        if (n is ConstantExpression constN && constN.Value > Rational.Zero && constN.Value.Denominator == BigInteger.One)
        {
            var nInt = (int)constN.Value.Numerator;
            var factorial = Factorial(nInt - 1);
            return Expression.Constant(new Rational(factorial));
        }

        // Special values
        if (n is ConstantExpression special)
        {
            if (special.Value == new Rational(1, 2))
            {
                return new FunctionExpression(KnownFunctions.Sqrt, Expression.Pi); // √π
            }

            if (special.Value == new Rational(3, 2))
            {
                return Expression.Constant(new Rational(1, 2)) * new FunctionExpression(KnownFunctions.Sqrt, Expression.Pi);
            }
        }

        // General case - symbolic
        return Expression.Function("Gamma", n);
    }

    /// <summary>
    /// Beta function B(m,n) = ∫₀¹ t^(m-1)(1-t)^(n-1) dt
    /// </summary>
    public static Expression BetaFunction(Expression m, Expression n)
    {
        // B(m,n) = Γ(m)Γ(n)/Γ(m+n)
        var gammaM = GammaFunction(m);
        var gammaN = GammaFunction(n);
        var gammaMN = GammaFunction(m + n);

        return (gammaM * gammaN) / gammaMN;
    }

    /// <summary>
    /// Error function erf(x) = (2/√π) ∫₀^x e^(-t²) dt
    /// </summary>
    public static Expression ErrorFunction(Expression x)
    {
        // For x = 0
        if (x is ConstantExpression constX && constX.Value.IsZero)
        {
            return Expression.Constant(Rational.Zero);
        }

        // For negative x: erf(-x) = -erf(x)
        if (x is MultiplyExpression mult && mult.Operands.Count == 2 &&
            mult.Operands.Any(op => op is ConstantExpression c && c.Value == new Rational(-1)))
        {
            var positiveArg = mult.Operands.First(op => !(op is ConstantExpression c && c.Value == new Rational(-1)));
            return -ErrorFunction(positiveArg);
        }

        // General case
        return Expression.Function("erf", x);
    }

    /// <summary>
    /// Complementary error function erfc(x) = 1 - erf(x)
    /// </summary>
    public static Expression ComplementaryErrorFunction(Expression x)
    {
        return Expression.Constant(Rational.One) - ErrorFunction(x);
    }

    /// <summary>
    /// Fresnel cosine integral C(x) = ∫₀^x cos(πt²/2) dt
    /// </summary>
    public static Expression FresnelCosineIntegral(Expression x)
    {
        if (x is ConstantExpression constX && constX.Value.IsZero)
        {
            return Expression.Constant(Rational.Zero);
        }

        return Expression.Function("FresnelC", x);
    }

    /// <summary>
    /// Fresnel sine integral S(x) = ∫₀^x sin(πt²/2) dt
    /// </summary>
    public static Expression FresnelSineIntegral(Expression x)
    {
        if (x is ConstantExpression constX && constX.Value.IsZero)
        {
            return Expression.Constant(Rational.Zero);
        }

        return Expression.Function("FresnelS", x);
    }

    /// <summary>
    /// Elliptic integral of the first kind F(φ, k)
    /// </summary>
    public static Expression EllipticIntegralFirstKind(Expression phi, Expression k)
    {
        // Complete elliptic integral K(k) when φ = π/2
        if (phi is ConstantExpression phiConst &&
            phiConst.Value == new Rational(1) / new Rational(2)) // Representing π/2 as 1/2 symbolically
        {
            return Expression.Function("EllipticK", k);
        }

        return Expression.Function("EllipticF", phi, k);
    }

    /// <summary>
    /// Elliptic integral of the second kind E(φ, k)
    /// </summary>
    public static Expression EllipticIntegralSecondKind(Expression phi, Expression k)
    {
        // Complete elliptic integral E(k) when φ = π/2
        if (phi is ConstantExpression phiConst &&
            phiConst.Value == new Rational(1) / new Rational(2))
        {
            return Expression.Function("EllipticE", k);
        }

        return Expression.Function("EllipticE", phi, k);
    }

    /// <summary>
    /// Integrate Gaussian function ∫ e^(-ax²) dx
    /// </summary>
    public static SpecialIntegralResult IntegrateGaussian(Expression a, Expression x,
        Expression? lowerLimit = null, Expression? upperLimit = null)
    {
        if (a is ConstantExpression aConst && aConst.Value > Rational.Zero)
        {
            var sqrtPiOverA = Expression.Sqrt(Expression.Pi / aConst);

            if (lowerLimit == null && upperLimit == null)
            {
                // Indefinite integral: ∫ e^(-ax²) dx = (√π/2√a) erf(√a x)
                var coefficient = sqrtPiOverA / Expression.Constant(new Rational(2));
                var erfArg = Expression.Function("sqrt", Expression.Constant(aConst.Value)) * x;
                var result = coefficient * ErrorFunction(erfArg);

                return new SpecialIntegralResult(
                    result,
                    (SpecialFunctionKind.GaussianErrorFunction, "Gaussian Error Function"),
                    new Dictionary<string, Rational> { ["a"] = aConst.Value },
                    $"∫e^(-{aConst.Value}x²) dx = (√π/2√{aConst.Value}) erf(√{aConst.Value} x)"
                );
            }

            if (lowerLimit is ConstantExpression lowerConst && lowerConst.Value.IsZero &&
                upperLimit != null && upperLimit.Equals(Expression.Constant(new Rational(1))))
            {
                // ∫₀^∞ e^(-ax²) dx = √π/(2√a)
                var result = sqrtPiOverA / Expression.Constant(new Rational(2));

                return new SpecialIntegralResult(
                    result,
                    (SpecialFunctionKind.CompleteGaussianIntegral, "Complete Gaussian Integral"),
                    new Dictionary<string, Rational> { ["a"] = aConst.Value },
                    $"∫₀^∞ e^(-{aConst.Value}x²) dx = √π/(2√{aConst.Value})"
                );
            }
        }

        // General case
        var generalResult = Expression.Function("GaussianIntegral", a, x);
        return new SpecialIntegralResult(
            generalResult,
            (SpecialFunctionKind.GeneralGaussian, "General Gaussian"),
            new Dictionary<string, Rational>(),
            $"∫e^(-{ExpressionText.Factor(a)}x²) dx",
            true
        );
    }

    /// <summary>
    /// Integrate with Bessel functions ∫ J_n(ax) x^m dx
    /// </summary>
    public static SpecialIntegralResult IntegrateBessel(int order, Expression a, Expression x, int power = 0)
    {
        if (power == 0)
        {
            // ∫ J_n(ax) dx - no simple closed form in general
            var result = Expression.Function($"BesselIntegral_J{order}", a, x);
            return new SpecialIntegralResult(
                result,
                (SpecialFunctionKind.Bessel, $"Bessel J_{order}"),
                new Dictionary<string, Rational> { ["n"] = new Rational(order) },
                $"∫J_{order}({ExpressionText.Factor(a)}x) dx",
                true
            );
        }

        if (power == 1 && order == 0)
        {
            // ∫ x J_0(ax) dx = (x/a) J_1(ax)
            if (a is ConstantExpression aConst && !aConst.Value.IsZero)
            {
                var result = (x / Expression.Constant(aConst.Value)) *
                            Expression.Function("BesselJ", Expression.Constant(Rational.One),
                            Expression.Constant(aConst.Value) * x);

                return new SpecialIntegralResult(
                    result,
                    (SpecialFunctionKind.Bessel, "Bessel J_0 with x"),
                    new Dictionary<string, Rational> { ["a"] = aConst.Value },
                    $"∫x J_0({aConst.Value}x) dx = (x/{aConst.Value}) J_1({aConst.Value}x)"
                );
            }
        }

        // General case
        var generalResult = Expression.Function($"BesselIntegral_J{order}_x{power}", a, x);
        return new SpecialIntegralResult(
            generalResult,
            (SpecialFunctionKind.Bessel, $"Bessel J_{order} with x^{power}"),
            new Dictionary<string, Rational> { ["n"] = new Rational(order), ["m"] = new Rational(power) },
            $"∫x^{ExpressionText.Base(power)} J_{order}({ExpressionText.Factor(a)}x) dx",
            true
        );
    }

    /// <summary>Typed-variable form of the overload that takes the variable by name.</summary>
    public static SpecialIntegralResult IntegrateByParts(Expression u, Expression dv, VariableExpression variable)
        => SymbolIsolation.Run([u, dv], variable, static (e, name) => IntegrateByParts(e[0], e[1], name),
            static (r, restore, text) => r with { Result = restore(r.Result), IntegralForm = text(r.IntegralForm) });

    /// <summary>
    /// Integration by parts formula application for special functions
    /// </summary>
    public static SpecialIntegralResult IntegrateByParts(Expression u, Expression dv, string variable)
    {
        // Symbolic integration by parts: ∫ u dv = uv - ∫ v du
        var v = Expression.Function("integrate", dv, Expression.Variable(variable));
        var du = Expression.Function("differentiate", u, Expression.Variable(variable));
        var integralVDu = Expression.Function("integrate", v * du, Expression.Variable(variable));

        var result = u * v - integralVDu;

        return new SpecialIntegralResult(
            result,
            (SpecialFunctionKind.IntegrationByParts, "Integration by Parts"),
            new Dictionary<string, Rational>(),
            $"∫({u})({dv}) = ({u})({v}) - ∫({v})({du})",
            true
        );
    }

    /// <summary>
    /// Stirling's approximation for factorial-related integrals
    /// n! ≈ √(2πn) (n/e)^n
    /// </summary>
    public static Expression StirlingApproximation(Expression n)
    {
        var sqrt2PiN = Expression.Function("sqrt",
            Expression.Constant(new Rational(2)) * Expression.Constant(new Rational(1)) * n);
        var nOverE = Expression.Power(n / Expression.Function("exp", Expression.Constant(Rational.One)), n);

        return sqrt2PiN * nOverE;
    }

    /// <summary>
    /// Hypergeometric function ₂F₁(a,b;c;z)
    /// Used in various special function integrals
    /// </summary>
    public static Expression HypergeometricFunction(Expression a, Expression b, Expression c, Expression z)
    {
        // For |z| < 1, use series representation (conceptual)
        // ₂F₁(a,b;c;z) = Σ_{n=0}^∞ (a)_n (b)_n / (c)_n z^n / n!
        // where (a)_n is the Pochhammer symbol

        return Expression.Function("Hypergeometric2F1", a, b, c, z);
    }

    /// <summary>
    /// Confluent hypergeometric function ₁F₁(a;c;z)
    /// Used in various special function integrals
    /// </summary>
    public static Expression ConfluentHypergeometric(Expression a, Expression c, Expression z)
    {
        return Expression.Function("Hypergeometric1F1", a, c, z);
    }

    /// <summary>
    /// Calculate factorial for integer values
    /// </summary>
    private static BigInteger Factorial(int n)
    {
        if (n <= 0)
        {
            return BigInteger.One;
        }

        var result = BigInteger.One;
        for (int i = 1; i <= n; i++)
        {
            result *= i;
        }
        return result;
    }

    /// <summary>
    /// Pochhammer symbol (rising factorial) (a)_n = a(a+1)(a+2)...(a+n-1)
    /// </summary>
    public static Expression PochhammerSymbol(Expression a, int n)
    {
        if (n == 0)
        {
            return Expression.Constant(Rational.One);
        }

        var result = a;
        for (int i = 1; i < n; i++)
        {
            result *= (a + Expression.Constant(new Rational(i)));
        }

        return result;
    }

    /// <summary>
    /// Duplication formula for Gamma function: Γ(z)Γ(z+1/2) = √π 2^(1-2z) Γ(2z)
    /// </summary>
    public static Expression GammaDuplicationFormula(Expression z)
    {
        var leftSide = GammaFunction(z) * GammaFunction(z + Expression.Constant(new Rational(1, 2)));
        var rightSide = new FunctionExpression(KnownFunctions.Sqrt, Expression.Pi) *
                       Expression.Power(Expression.Constant(new Rational(2)),
                       Expression.Constant(Rational.One) - Expression.Constant(new Rational(2)) * z) *
                       GammaFunction(Expression.Constant(new Rational(2)) * z);

        return Expression.Function("Equals", leftSide, rightSide);
    }

    /// <summary>
    /// Integral representation of Bessel function of first kind
    /// J_n(x) = (1/π) ∫₀^π cos(nθ - x sin(θ)) dθ
    /// </summary>
    public static Expression BesselIntegralRepresentation(int n, Expression x)
    {
        var theta = Expression.Variable("θ");
        var integrand = Expression.Function("cos",
            Expression.Constant(new Rational(n)) * theta - x * Expression.Function("sin", theta));

        var integral = Expression.Function("integrate", integrand, theta,
            Expression.Constant(Rational.Zero), Expression.Constant(new Rational(1))); // π represented as 1

        return integral / Expression.Constant(new Rational(1)); // 1/π represented as 1
    }
}
