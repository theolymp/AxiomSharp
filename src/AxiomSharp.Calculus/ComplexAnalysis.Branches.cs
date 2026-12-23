using System.Numerics;
using AxiomSharp.Core.Solving;

namespace AxiomSharp.Calculus;

public static partial class ComplexAnalysis
{
    /// <summary>
    /// Branches of the multivalued functions $\log z$, $z^{w}$ and $\sqrt[n]{z}$ for a Gaussian-rational $z = a + ib \ne 0$,
    /// as exact expressions ($\pi$, $\ln$, $\arctan$, roots stay symbolic).
    /// </summary>
    /// <remarks>
    /// <para>With the principal argument $\operatorname{Arg} z \in (-\pi, \pi]$ (branch cut along the negative real axis) the
    /// logarithm has the values</para>
    /// $$ \log_k z = \ln|z| + i\,(\operatorname{Arg} z + 2\pi k), \qquad k \in \mathbb{Z}, $$
    /// <para>$k = 0$ being the principal value $\operatorname{Log} z$. Powers are defined by $z^{w} = e^{w\log z}$, so
    /// $z^{w}_k = e^{w\log_k z}$: an integer $w$ gives one value, $w = p/q$ in lowest terms gives $q$ distinct values
    /// ($k = 0, \dots, q - 1$), any other $w$ infinitely many. For $w = c + id$,</para>
    /// $$ z^{w}_k = e^{c\ln|z| - d\theta_k}\bigl(\cos(d\ln|z| + c\theta_k) + i\sin(d\ln|z| + c\theta_k)\bigr), \qquad
    /// \theta_k = \operatorname{Arg} z + 2\pi k . $$
    /// </remarks>
    public static partial class Branches
    {
        private static readonly Expression Zero = Expression.Constant(Rational.Zero);

        /// <summary>
        /// Exact principal argument $\operatorname{Arg} z \in (-\pi, \pi]$: $0$, $\pi$, $\pm\frac{\pi}{2}$, $\pm\frac{\pi}{4}$,
        /// $\pm\frac{3\pi}{4}$ on the axes and diagonals, otherwise $\arctan\frac ba$ corrected by $\pm\pi$ in the left half-plane.
        /// </summary>
        public static Expression Argument(ComplexOf<Rational> z)
        {
            if (z.IsZero)
            {
                throw new ArgumentException("0 has no argument.");
            }

            var (a, b) = (z.Re, z.Im);
            var pi = Expression.Pi;
            Expression Frac(int p, int q) => (Expression.Constant(new Rational(p, q)) * pi).Tidy();
            if (b.IsZero)
            {
                return a.IsPositive ? Zero : pi;
            }

            if (a.IsZero)
            {
                return Frac(b.IsPositive ? 1 : -1, 2);
            }

            if (Rational.Abs(a) == Rational.Abs(b))
            {
                return a.IsPositive ? Frac(b.IsPositive ? 1 : -1, 4) : Frac(b.IsPositive ? 3 : -3, 4);
            }

            var atan = Expression.Atan(Expression.Constant(b / a));
            if (a.IsPositive)
            {
                return atan;
            }

            return (b.IsPositive ? atan + pi : atan - pi).Tidy();
        }

        /// <summary>$\ln|z|$ exactly: $\ln r$ if $|z| = r$ is rational, otherwise $\tfrac12\ln(a^2 + b^2)$.</summary>
        public static Expression LnModulus(ComplexOf<Rational> z)
        {
            if (z.IsZero)
            {
                throw new ArgumentException("ln|0| is undefined.");
            }

            var m2 = z.Re * z.Re + z.Im * z.Im;
            if (m2.IsOne)
            {
                return Zero;
            }

            if (PolynomialRoots.IsSquare(m2, out var r))
            {
                return Expression.Ln(Expression.Constant(r));
            }

            return (Expression.Constant(new Rational(1, 2)) * Expression.Ln(Expression.Constant(m2))).Tidy();
        }

        /// <summary>
        /// The branch $\log_k z = \ln|z| + i(\operatorname{Arg} z + 2\pi k)$ of the logarithm ($k = 0$: principal value).
        /// </summary>
        public static ComplexExpression Log(ComplexOf<Rational> z, int branch = 0)
        {
            var theta = Theta(z, branch);
            var result = new ComplexExpression(LnModulus(z), theta);
            Steps.AddFormula($"Branch k = {branch} of the logarithm",
                $"\\log_{{{branch}}} z = \\ln|z| + i(\\operatorname{{Arg}} z + 2\\pi k) = {result.ToLatex()}", "complex logarithm");
            return result;
        }

        private static Expression Theta(ComplexOf<Rational> z, int branch)
            => branch == 0 ? Argument(z) : (Argument(z) + Expression.Constant(2 * branch) * Expression.Pi).Tidy();

        /// <summary>
        /// Number of distinct values of $z^{w}$ ($z \ne 0$): 1 for an integer $w$, $q$ for a rational $w = p/q$ in lowest terms,
        /// <c>null</c> (infinitely many) otherwise.
        /// </summary>
        public static int? DistinctPowerValues(ComplexOf<Rational> w)
        {
            if (!w.Im.IsZero)
            {
                return null;
            }

            var q = w.Re.Denominator;
            return q <= int.MaxValue ? (int)q : null;
        }

        /// <summary>
        /// The branch $z^{w}_k = e^{w\log_k z}$ ($k = 0$: principal value). Integer exponents give the exact Gaussian rational
        /// $z^{n}$ (every branch).
        /// </summary>
        public static ComplexExpression Power(ComplexOf<Rational> z, ComplexOf<Rational> w, int branch = 0)
        {
            if (z.IsZero)
            {
                if (w.Im.IsZero && w.Re.IsPositive)
                {
                    return ComplexExpression.FromReal(Zero);
                }

                throw new ArgumentException("0^w is defined only for real w > 0.");
            }
            if (w.Im.IsZero && w.Re.IsInteger && BigInteger.Abs(w.Re.Numerator) <= 1 << 16)
            {
                var p = ConformalMappings.PowerMapping(z, w.Re);
                return new ComplexExpression(Expression.Constant(p.Re), Expression.Constant(p.Im));
            }
            var lnr = LnModulus(z);
            var theta = Theta(z, branch);
            var c = Expression.Constant(w.Re);
            var d = Expression.Constant(w.Im);
            Expression magnitude;
            Expression angle;
            if (w.Im.IsZero)
            {
                var m2 = z.Re * z.Re + z.Im * z.Im;
                magnitude = m2.IsOne ? Expression.Constant(Rational.One)
                    : Expression.Pow(Expression.Constant(m2), Expression.Constant(w.Re / 2)).Tidy();
                angle = (c * theta).Tidy();
            }
            else
            {
                magnitude = Expression.Exp((c * lnr - d * theta).Tidy());
                angle = (d * lnr + c * theta).Tidy();
            }
            var result = new ComplexExpression((magnitude * Expression.Cos(angle)).Tidy(), (magnitude * Expression.Sin(angle)).Tidy());
            Steps.AddFormula($"Branch k = {branch} of the power",
                $"z^{{w}} = e^{{w \\log_{{{branch}}} z}} = {result.ToLatex()}", "complex power");
            return result;
        }

        /// <summary>
        /// All $n$ values of $\sqrt[n]{z}$: $|z|^{1/n}\bigl(\cos\frac{\operatorname{Arg} z + 2\pi k}{n} + i\sin\frac{\operatorname{Arg} z + 2\pi k}{n}\bigr)$,
        /// $k = 0, \dots, n - 1$ (the first one is the principal root).
        /// </summary>
        public static IReadOnlyList<ComplexExpression> Roots(ComplexOf<Rational> z, int n)
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(n, 1);
            var w = new ComplexOf<Rational>(new Rational(1, n));
            Steps.AddFormula($"The {n} values of the root",
                $"\\sqrt[{n}]{{z}} = |z|^{{1/{n}}} e^{{i(\\operatorname{{Arg}} z + 2\\pi k)/{n}}}, \\quad k = 0, \\dots, {n - 1}", "roots of a complex number");
            return [.. Enumerable.Range(0, n).Select(k => Power(z, w, k))];
        }

        /// <summary>Exact principal $\sqrt z$ if it is a Gaussian rational, otherwise <c>null</c>.</summary>
        public static ComplexOf<Rational>? SqrtExact(ComplexOf<Rational> z)
        {
            var (p, q) = (z.Re, z.Im);
            if (z.IsZero)
            {
                return ComplexOf<Rational>.Zero;
            }

            if (!PolynomialRoots.IsSquare(p * p + q * q, out var m))
            {
                return null;
            }
            // x^2 = (m + p)/2, y = q/(2x)
            if (!PolynomialRoots.IsSquare((m + p) / 2, out var x))
            {
                return null;
            }

            if (x.IsZero)   // p = -m, q = 0: sqrt of a negative real
            {
                return PolynomialRoots.IsSquare(-p, out var t) ? new ComplexOf<Rational>(Rational.Zero, t) : null;
            }

            return new ComplexOf<Rational>(x, q / (2 * x));
        }
    }
}
