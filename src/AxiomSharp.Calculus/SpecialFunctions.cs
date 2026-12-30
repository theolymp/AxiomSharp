using System.Numerics;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Calculus;

/// <summary>
/// Special mathematical functions
/// </summary>
public static class SpecialFunctions
{
    /// <summary>
    /// Gamma function: Γ(z) = ∫₀^∞ t^(z-1) e^(-t) dt
    /// </summary>
    public static class Gamma
    {
        /// <summary>
        /// Gamma function expression
        /// </summary>
        public static Expression Function(Expression z)
        {
            // For positive integers: Γ(n) = (n-1)!
            if (z is ConstantExpression { Value: var n } && n.IsInteger && n > Rational.Zero && n <= 100_000)
            {
                return Expression.Constant(Factorial((int)n.Numerator - 1));
            }

            // For half-integers: Γ(n+1/2) = (2n)!/(4^n·n!)·√π
            if (z is AddExpression { Left: ConstantExpression { Value: var m }, Right: ConstantExpression { Value: var half } })
            {
                if (m.IsInteger && Rational.Abs(m) <= 100_000 && half == new Rational(1, 2))
                {
                    var nInt = (int)m.Numerator;
                    if (nInt >= 0)
                    {
                        var numerator = Factorial(2 * nInt);
                        var denominator = Rational.Power(new Rational(4), nInt) * Factorial(nInt);
                        return (Expression.Constant(numerator) / Expression.Constant(denominator)) *
                               new FunctionExpression(KnownFunctions.Sqrt, new FunctionExpression("pi", Expression.Constant(Rational.One)));
                    }
                }
            }

            // General case
            return new FunctionExpression("Gamma", z);
        }

        /// <summary>
        /// Logarithm of Gamma function: ln Γ(z)
        /// </summary>
        public static Expression LogGamma(Expression z)
        {
            return new FunctionExpression("LogGamma", z);
        }

        /// <summary>
        /// Digamma function (psi function): ψ(z) = d/dz ln Γ(z) = Γ'(z)/Γ(z)
        /// </summary>
        public static Expression Digamma(Expression z)
        {
            return new FunctionExpression("Digamma", z);
        }

        /// <summary>
        /// Incomplete Gamma function: γ(a,x) = ∫₀ˣ t^(a-1) e^(-t) dt
        /// </summary>
        public static Expression IncompleteGamma(Expression a, Expression x)
        {
            return CoreCompat.FunctionOf("IncompleteGamma", new Expression[] { a, x });
        }

        /// <summary>
        /// Properties and special values
        /// </summary>
        public static class Properties
        {
            // Γ(z+1) = z·Γ(z) (recurrence relation)
            /// <summary>Returns $z\,\Gamma(z)$, the value of $\Gamma(z + 1)$ by the recurrence relation.</summary>
            public static Expression Recurrence(Expression z)
            {
                return z * Function(z);
            }

            // Γ(z)·Γ(1-z) = π/sin(πz) (reflection formula)
            /// <summary>Returns $\pi / \sin(\pi z)$, the value of $\Gamma(z)\Gamma(1 - z)$ by the reflection formula.</summary>
            public static Expression Reflection(Expression z)
            {
                var pi = new FunctionExpression("pi", Expression.Constant(Rational.One));
                return pi / new FunctionExpression(KnownFunctions.Sin, pi * z);
            }

            // Γ(2z) = (2^(2z-1)/√π)·Γ(z)·Γ(z+1/2) (duplication formula)
            /// <summary>Returns $\dfrac{2^{2z-1}}{\sqrt{\pi}}\,\Gamma(z)\,\Gamma(z + \tfrac12)$, the value of $\Gamma(2z)$ by the duplication formula.</summary>
            public static Expression Duplication(Expression z)
            {
                var twoZ = 2 * z;
                var halfShift = z + Expression.Constant(new Rational(1, 2));
                var coefficient = Expression.Pow(2, twoZ - 1) /
                                 new FunctionExpression(KnownFunctions.Sqrt, new FunctionExpression("pi", Expression.Constant(Rational.One)));
                return coefficient * Function(z) * Function(halfShift);
            }
        }

        private static Rational Factorial(int n)
        {
            if (n < 0)
            {
                throw new ArgumentException("Factorial not defined for negative numbers");
            }

            if (n == 0 || n == 1)
            {
                return Rational.One;
            }

            Rational result = Rational.One;
            for (int i = 2; i <= n; i++)
            {
                result *= new Rational(i);
            }

            return result;
        }
    }

    /// <summary>
    /// Beta function: B(x,y) = ∫₀¹ t^(x-1) (1-t)^(y-1) dt
    /// </summary>
    public static class Beta
    {
        /// <summary>
        /// Beta function expression
        /// </summary>
        public static Expression Function(Expression x, Expression y)
        {
            // B(x,y) = Γ(x)·Γ(y)/Γ(x+y)
            return Gamma.Function(x) * Gamma.Function(y) / Gamma.Function(x + y);
        }

        /// <summary>
        /// Incomplete Beta function: B_x(a,b) = ∫₀ˣ t^(a-1) (1-t)^(b-1) dt
        /// </summary>
        public static Expression IncompleteBeta(Expression x, Expression a, Expression b)
        {
            return CoreCompat.FunctionOf("IncompleteBeta", new Expression[] { x, a, b });
        }

        /// <summary>
        /// Regularized Beta function: I_x(a,b) = B_x(a,b)/B(a,b)
        /// </summary>
        public static Expression RegularizedBeta(Expression x, Expression a, Expression b)
        {
            return IncompleteBeta(x, a, b) / Function(a, b);
        }
    }

    /// <summary>
    /// Error function and related functions
    /// </summary>
    public static class ErrorFunctions
    {
        /// <summary>
        /// Error function: erf(x) = (2/√π) ∫₀ˣ e^(-t²) dt
        /// </summary>
        public static Expression Erf(Expression x)
        {
            // Special values
            if (x is ConstantExpression { Value: var v })
            {
                if (v == Rational.Zero)
                {
                    return Expression.Constant(Rational.Zero);
                }
                // erf(∞) = 1, erf(-∞) = -1
            }

            return new FunctionExpression(KnownFunctions.Erf, x);
        }

        /// <summary>
        /// Complementary error function: erfc(x) = 1 - erf(x)
        /// </summary>
        public static Expression Erfc(Expression x)
        {
            return Expression.Constant(Rational.One) - Erf(x);
        }

        /// <summary>
        /// Imaginary error function: erfi(x) = -i·erf(ix)
        /// </summary>
        public static Expression Erfi(Expression x)
        {
            return new FunctionExpression(KnownFunctions.Erfi, x);
        }

        /// <summary>
        /// Inverse error function
        /// </summary>
        public static Expression InverseErf(Expression x)
        {
            return new FunctionExpression(KnownFunctions.InverseErf, x);
        }

        /// <summary>
        /// Dawson's integral: D(x) = e^(-x²) ∫₀ˣ e^(t²) dt
        /// </summary>
        public static Expression Dawson(Expression x)
        {
            return new FunctionExpression("Dawson", x);
        }
    }

    /// <summary>
    /// Bessel functions
    /// </summary>
    public static class Bessel
    {
        /// <summary>
        /// Bessel function of the first kind: J_n(x)
        /// </summary>
        public static Expression J(Expression n, Expression x)
        {
            // Special cases for integer orders
            if (n is ConstantExpression { Value: var order })
            {
                if (order == Rational.Zero)
                {
                    // J₀(0) = 1
                    if (x is ConstantExpression { Value: var xVal } && xVal == Rational.Zero)
                    {
                        return Expression.Constant(Rational.One);
                    }
                }
                else if (order == Rational.One)
                {
                    // J₁(0) = 0
                    if (x is ConstantExpression { Value: var xVal } && xVal == Rational.Zero)
                    {
                        return Expression.Constant(Rational.Zero);
                    }
                }
            }

            return new FunctionExpression($"BesselJ[{n}]", x);
        }

        /// <summary>
        /// Bessel function of the second kind (Neumann function): Y_n(x)
        /// </summary>
        public static Expression Y(Expression n, Expression x)
        {
            return new FunctionExpression($"BesselY[{n}]", x);
        }

        /// <summary>
        /// Modified Bessel function of the first kind: I_n(x)
        /// </summary>
        public static Expression I(Expression n, Expression x)
        {
            // I_n(x) = i^(-n) J_n(ix)
            return new FunctionExpression($"BesselI[{n}]", x);
        }

        /// <summary>
        /// Modified Bessel function of the second kind: K_n(x)
        /// </summary>
        public static Expression K(Expression n, Expression x)
        {
            return new FunctionExpression($"BesselK[{n}]", x);
        }

        /// <summary>
        /// Hankel functions (Bessel functions of the third kind)
        /// </summary>
        public static Expression H1(Expression n, Expression x)
        {
            // H¹_n(x) = J_n(x) + i·Y_n(x)
            return J(n, x) + new FunctionExpression("i", Expression.Constant(Rational.One)) * Y(n, x);
        }

        /// <summary>Bessel function of the third kind (Hankel function) $H_n^{(2)}(x) = J_n(x) - i\,Y_n(x)$.</summary>
        public static Expression H2(Expression n, Expression x)
        {
            // H²_n(x) = J_n(x) - i·Y_n(x)
            return J(n, x) - new FunctionExpression("i", Expression.Constant(Rational.One)) * Y(n, x);
        }

        /// <summary>
        /// Recurrence relations
        /// </summary>
        public static class Recurrence
        {
            // J_{n-1}(x) + J_{n+1}(x) = (2n/x)·J_n(x)
            /// <summary>Returns $\frac{2n}{x} J_n(x)$, the value of $J_{n-1}(x) + J_{n+1}(x)$ by the Bessel recurrence.</summary>
            public static Expression ForwardBackward(Expression n, Expression x)
            {
                return (2 * n / x) * J(n, x);
            }

            // J_{n-1}(x) - J_{n+1}(x) = 2·J'_n(x)
            /// <summary>Returns $\tfrac12\bigl(J_{n-1}(x) - J_{n+1}(x)\bigr)$, which equals $J_n'(x)$.</summary>
            public static Expression Derivative(Expression n, Expression x)
            {
                return (J(n - 1, x) - J(n + 1, x)) / 2;
            }
        }
    }

    /// <summary>
    /// Legendre polynomials and functions
    /// </summary>
    public static class Legendre
    {
        /// <summary>
        /// Legendre polynomial: P_n(x)
        /// </summary>
        public static Expression P(Expression n, Expression x)
        {
            // First few Legendre polynomials
            if (n is ConstantExpression { Value: var order })
            {
                if (order == Rational.Zero)
                {
                    return Expression.Constant(Rational.One);
                }

                if (order == Rational.One)
                {
                    return x;
                }

                if (order == new Rational(2))
                {
                    return (3 * x * x - 1) / 2;
                }

                if (order == new Rational(3))
                {
                    return (5 * x * x * x - 3 * x) / 2;
                }
            }

            return new FunctionExpression($"LegendreP[{n}]", x);
        }

        /// <summary>
        /// Associated Legendre polynomial: P_n^m(x)
        /// </summary>
        public static Expression Associated(Expression n, Expression m, Expression x)
        {
            return new FunctionExpression($"LegendreP[{n},{m}]", x);
        }

        /// <summary>
        /// Legendre function of the second kind: Q_n(x)
        /// </summary>
        public static Expression Q(Expression n, Expression x)
        {
            return new FunctionExpression($"LegendreQ[{n}]", x);
        }

        /// <summary>
        /// Rodrigues' formula: P_n(x) = (1/(2^n·n!))·d^n/dx^n[(x²-1)^n]
        /// </summary>
        public static Expression RodriguesFormula(Expression n, Expression x)
        {
            var xSquaredMinus1 = x * x - 1;
            var power = Expression.Pow(xSquaredMinus1, n);
            var derivative = new DerivativeExpression(
                power,
                x as VariableExpression ?? new VariableExpression("x"),
                n is ConstantExpression { Value: { IsInteger: true, IsNegative: false } order } && order <= int.MaxValue
                    ? (int)order.Numerator
                    : throw new ArgumentException("The degree must be a non-negative integer.", nameof(n))
            );

            var coefficient = Expression.Constant(Rational.One) /
                            (Expression.Pow(2, n) * Gamma.Function(n + 1));

            return coefficient * derivative;
        }

        /// <summary>
        /// Recurrence relation: (n+1)P_{n+1}(x) = (2n+1)xP_n(x) - nP_{n-1}(x)
        /// </summary>
        public static Expression Recurrence(Expression n, Expression x)
        {
            var Pn = P(n, x);
            var PnMinus1 = P(n - 1, x);
            return ((2 * n + 1) * x * Pn - n * PnMinus1) / (n + 1);
        }
    }

    /// <summary>
    /// Hermite polynomials
    /// </summary>
    public static class Hermite
    {
        /// <summary>
        /// Hermite polynomial (physicist's): H_n(x)
        /// </summary>
        public static Expression H(Expression n, Expression x)
        {
            // First few Hermite polynomials
            if (n is ConstantExpression { Value: var order })
            {
                if (order == Rational.Zero)
                {
                    return Expression.Constant(Rational.One);
                }

                if (order == Rational.One)
                {
                    return 2 * x;
                }

                if (order == new Rational(2))
                {
                    return 4 * x * x - 2;
                }

                if (order == new Rational(3))
                {
                    return 8 * x * x * x - 12 * x;
                }
            }

            return new FunctionExpression($"HermiteH[{n}]", x);
        }

        /// <summary>
        /// Hermite polynomial (probabilist's): He_n(x)
        /// </summary>
        public static Expression He(Expression n, Expression x)
        {
            // He_n(x) = 2^(-n/2) H_n(x/√2)
            var sqrtTwo = new FunctionExpression(KnownFunctions.Sqrt, Expression.Constant(new Rational(2)));
            var scaling = Expression.Pow(2, -n / 2);
            return scaling * H(n, x / sqrtTwo);
        }

        /// <summary>
        /// Generating function: exp(2xt - t²) = Σ H_n(x) t^n/n!
        /// </summary>
        public static Expression GeneratingFunction(Expression x, Expression t)
        {
            return new FunctionExpression(KnownFunctions.Exp, 2 * x * t - t * t);
        }
    }

    /// <summary>
    /// Laguerre polynomials
    /// </summary>
    public static class Laguerre
    {
        /// <summary>
        /// Laguerre polynomial: L_n(x)
        /// </summary>
        public static Expression L(Expression n, Expression x)
        {
            // First few Laguerre polynomials
            if (n is ConstantExpression { Value: var order })
            {
                if (order == Rational.Zero)
                {
                    return Expression.Constant(Rational.One);
                }

                if (order == Rational.One)
                {
                    return 1 - x;
                }

                if (order == new Rational(2))
                {
                    return (x * x - 4 * x + 2) / 2;
                }
            }

            return new FunctionExpression($"LaguerreL[{n}]", x);
        }

        /// <summary>
        /// Associated Laguerre polynomial: L_n^α(x)
        /// </summary>
        public static Expression Associated(Expression n, Expression alpha, Expression x)
        {
            return new FunctionExpression($"LaguerreL[{n},{alpha}]", x);
        }
    }

    /// <summary>
    /// Chebyshev polynomials
    /// </summary>
    public static class Chebyshev
    {
        /// <summary>
        /// Chebyshev polynomial of the first kind: T_n(x)
        /// </summary>
        public static Expression T(Expression n, Expression x)
        {
            // T_n(cos θ) = cos(nθ)
            // First few polynomials
            if (n is ConstantExpression { Value: var order })
            {
                if (order == Rational.Zero)
                {
                    return Expression.Constant(Rational.One);
                }

                if (order == Rational.One)
                {
                    return x;
                }

                if (order == new Rational(2))
                {
                    return 2 * x * x - 1;
                }

                if (order == new Rational(3))
                {
                    return 4 * x * x * x - 3 * x;
                }
            }

            return new FunctionExpression($"ChebyshevT[{n}]", x);
        }

        /// <summary>
        /// Chebyshev polynomial of the second kind: U_n(x)
        /// </summary>
        public static Expression U(Expression n, Expression x)
        {
            // U_n(cos θ) = sin((n+1)θ)/sin(θ)
            return new FunctionExpression($"ChebyshevU[{n}]", x);
        }
    }

    /// <summary>
    /// Hypergeometric functions
    /// </summary>
    public static class Hypergeometric
    {
        /// <summary>
        /// Hypergeometric function: ₂F₁(a,b;c;z)
        /// </summary>
        public static Expression F2_1(Expression a, Expression b, Expression c, Expression z)
        {
            // ₂F₁(a,b;c;z) = Σ (a)_n (b)_n / ((c)_n n!) z^n
            // where (x)_n is Pochhammer symbol

            // ₂F₁(a,b;c;z) - Gauss hypergeometric function
            return new MultiArgFunctionExpression("Hypergeometric2F1", [a, b, c, z]);
        }

        /// <summary>
        /// Confluent hypergeometric function: ₁F₁(a;c;z) (Kummer's function)
        /// </summary>
        public static Expression F1_1(Expression a, Expression c, Expression z)
        {
            // ₁F₁(a;c;z) - Confluent hypergeometric function
            return new MultiArgFunctionExpression("Hypergeometric1F1", [a, c, z]);
        }

        /// <summary>
        /// Generalized hypergeometric function: ₚFₑ
        /// </summary>
        public static Expression GeneralF(Expression[] a, Expression[] b, Expression z)
        {
            var p = a.Length;
            var q = b.Length;
            var args = a.Concat(b).Append(z).ToArray();
            return CoreCompat.FunctionOf($"Hypergeometric{p}F{q}", args);
        }
    }

    /// <summary>
    /// Elliptic integrals and functions
    /// </summary>
    public static class Elliptic
    {
        /// <summary>
        /// Complete elliptic integral of the first kind: K(k)
        /// </summary>
        public static Expression K(Expression k)
        {
            // K(k) = ∫₀^(π/2) dθ/√(1 - k²sin²θ)
            return new FunctionExpression(KnownFunctions.EllipticK, k);
        }

        /// <summary>
        /// Complete elliptic integral of the second kind: E(k)
        /// </summary>
        public static Expression E(Expression k)
        {
            // E(k) = ∫₀^(π/2) √(1 - k²sin²θ) dθ
            return new FunctionExpression(KnownFunctions.EllipticE, k);
        }

        /// <summary>
        /// Incomplete elliptic integral of the first kind: F(φ,k)
        /// </summary>
        public static Expression F(Expression phi, Expression k)
        {
            // F(φ,k) = ∫[0,φ] 1/√(1-k²sin²t) dt
            return new MultiArgFunctionExpression("EllipticF", [phi, k]);
        }

        /// <summary>
        /// Incomplete elliptic integral of the second kind: E(φ,k)
        /// </summary>
        public static Expression EIncomplete(Expression phi, Expression k)
        {
            // E(φ,k) = ∫[0,φ] √(1-k²sin²t) dt  
            return new MultiArgFunctionExpression("EllipticE", [phi, k]);
        }

        /// <summary>
        /// Complete elliptic integral of the third kind: Π(n,k)
        /// </summary>
        public static Expression Pi(Expression n, Expression k)
        {
            // Π(n,k) - complete elliptic integral of third kind
            return new MultiArgFunctionExpression("EllipticPi", [n, Expression.Pi / 2, k]);   // Π(n; π/2, k), same argument order as Integrate
        }
    }
}
