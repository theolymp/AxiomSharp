using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Solving;

namespace AxiomSharp.Calculus;

public static partial class Transforms
{
    public static partial class Fourier
    {
        /// <summary>
        /// $\mathcal{F}\{P/Q\}(\omega)$ for a rational function with $\deg Q \ge \deg P + 1$ and no real poles, symbolically in $\omega$
        /// by the residue theorem (Jordan's lemma).
        /// </summary>
        /// <remarks>
        /// For $\omega \gt 0$ the factor $e^{-i\omega z}$ decays in the lower half-plane:
        /// $F(\omega) = -2\pi i\sum_{\operatorname{Im} z_k \lt 0}\operatorname{Res}_{z_k}\bigl(R(z)e^{-i\omega z}\bigr)$; for $\omega \lt 0$
        /// $F(\omega) = 2\pi i\sum_{\operatorname{Im} z_k \gt 0}\operatorname{Res}_{z_k}$. At a pole $z_0 = a + ib$ of order $m$,
        /// $\operatorname{Res} = e^{-i\omega z_0}\sum_{k=0}^{m-1} g_{m-1-k}\frac{(-i\omega)^k}{k!}$ with the Taylor coefficients $g_j$ of
        /// $(z - z_0)^m R(z)$, and $e^{-i\omega z_0} = e^{b\omega}(\cos a\omega - i\sin a\omega)$. Poles must be rational, roots of
        /// quadratic factors or of quartic factors with roots in $\mathbb{Q}(\sqrt d, i)$; other irreducible factors without real roots give a
        /// <see cref="AxiomSharp.Core.Solving.RootSumExpression"/>. Even $R$ gives $F(\omega) = F_+(|\omega|)$, odd
        /// $R$ gives $\operatorname{sgn}(\omega)F_+(|\omega|)$; otherwise $F = u(\omega)F_+(\omega) + (1 - u(\omega))F_-(\omega)$.
        /// </remarks>
        private static ComplexExpression? RationalTransform(Polynomial<Rational> num, Polynomial<Rational> den, string t, Expression omega)
        {
            (num, den) = RationalFunctions.Reduce(num, den);
            if (num.IsZero || den.Degree < num.Degree + 1)
            {
                return null;
            }

            if (den.Degree > 3 && SplitCubicFactors(num, den, higher: true) is { } split && split.Cubics.Any(p => p.IsRootSum))
            {
                if (split.Cubics.Any(p => HalfPlaneSums.HasRealRoot(p.Factor)))
                {
                    return null;
                }
                // F(ω) = Re J(|ω|) - i sgn(ω) Im J(|ω|) with J(w) = ∫ R e^{iwt} dt
                var (reJ, imJ) = (Zero, Zero);
                foreach (var part in split.Cubics)
                {
                    var (r, i) = HalfPlaneSums.Integral(part, Expression.Abs(omega));
                    (reJ, imJ) = (reJ + r, imJ + i);
                }
                var rest0 = split.Num.IsZero ? new ComplexExpression(Zero, Zero) : RationalTransform(split.Num, split.Den, t, omega);
                if (rest0 is null)
                {
                    return null;
                }

                Polynomial<Rational> Mirror(Polynomial<Rational> p) => Polynomial.Of([.. p.Coefficients.Select((c, k) => k % 2 == 0 ? c : -c)]);
                var (left, right) = (Mirror(num) * den, num * Mirror(den));
                bool evenR = left.Equals(right), oddR = left.Equals(Rational.NegativeOne * right);
                return new ComplexExpression(oddR ? Zero : (rest0.Real + reJ).Tidy(), evenR ? Zero : (rest0.Imaginary - Expression.Function("sign", omega) * imJ).Tidy());
            }
            var roots = Antiderivatives.Quiet(() => AlgebraicRoots.Of(den));
            if (roots is null)
            {
                return null;                                                   // unsupported factor
            }
            // real poles: Cauchy principal value (simple) or Hadamard finite part (multiple), both as half residues
            if (roots.Any(r => r.Value.ImaginarySign == 0))
            {
                Steps.AddFormula("Real poles: principal value / finite part (half residues on the real axis)",
                    @"\operatorname{PV}\!\int R(t)e^{-i\omega t}dt = -2\pi i\sum_{\operatorname{Im} z_k \lt 0}\operatorname{Res} - \pi i\sum_{z_k \in \mathbb{R}}\operatorname{Res}\ (\omega \gt 0)",
                    "principal value");
            }

            var neg = Polynomial.Of(Enumerable.Range(0, num.Degree + 1).Select(k => k % 2 == 0 ? num[k] : -num[k]));
            var negDen = Polynomial.Of(Enumerable.Range(0, den.Degree + 1).Select(k => k % 2 == 0 ? den[k] : -den[k]));
            bool even = (neg * den).Equals(num * negDen);
            bool odd = !even && (neg * den).Equals(Rational.NegativeOne * (num * negDen));

            Steps.AddFormula("Rational function: residue theorem",
                @"F(\omega) = -2\pi i \sum_{\operatorname{Im} z_k \lt 0}\operatorname{Res}_{z_k}\left(R(z)e^{-i\omega z}\right)\ (\omega \gt 0), \quad F(\omega) = 2\pi i \sum_{\operatorname{Im} z_k \gt 0}\operatorname{Res}_{z_k}\ (\omega \lt 0)",
                "residue theorem");
            if (even || odd)
            {
                var w = Expression.Abs(omega);
                var plus = HalfPlaneTransform(num, den, roots, lower: true, w);
                if (even)
                {
                    return plus;
                }

                var sign = Expression.Function("sign", omega);
                return new ComplexExpression(sign * plus.Real, sign * plus.Imaginary);
            }
            var positive = HalfPlaneTransform(num, den, roots, lower: true, omega);
            var negative = HalfPlaneTransform(num, den, roots, lower: false, omega);
            var step = Heaviside(omega);
            var rest = One - step;
            return new ComplexExpression(step * positive.Real + rest * negative.Real, step * positive.Imaginary + rest * negative.Imaginary);
        }

        private static ComplexExpression HalfPlaneTransform(Polynomial<Rational> num, Polynomial<Rational> den,
            List<AlgebraicRoot> roots, bool lower, Expression w)
        {
            var re = new List<(Rational X, Rational Y, Rational D, Expression? B)>();
            var im = new List<(Rational X, Rational Y, Rational D, Expression? B)>();
            // prefactor -2πi (lower half-plane, ω > 0) or +2πi (upper, ω < 0); π goes into the basis
            var prefactor = lower ? AlgebraicNumber.Gaussian(Rational.Zero, -2) : AlgebraicNumber.Gaussian(Rational.Zero, 2);
            var minusI = AlgebraicNumber.Gaussian(Rational.Zero, Rational.NegativeOne);
            foreach (var root in roots.Where(r => r.Value.ImaginarySign == (lower ? -1 : 1) || r.Value.ImaginarySign == 0))
            {
                int m = root.Multiplicity;
                // a pole on the real axis contributes half its residue (principal value, or Hadamard finite part for order m > 1, the mean of the two shifts t ± i0)
                var half = root.Value.ImaginarySign == 0 ? new Rational(1, 2) : Rational.One;
                var g = AlgebraicRoots.PrincipalPart(num, den, root.Value, m);
                var a = root.Value.Re;                         // real part (as a real algebraic number)
                var b = root.Value.Im;
                bool flip = a.RealSign < 0;                    // cos(aω) = cos(|a|ω), sin(aω) = -sin(|a|ω)
                var absA = flip ? -a : a;
                var exponent = b.IsZero ? null : Expression.Exp((b.RealExpression() * w).Tidy());
                Expression? cos = absA.IsZero ? null : Expression.Cos((absA.RealExpression() * w).Tidy());
                Expression? sin = absA.IsZero ? null : Expression.Sin((absA.RealExpression() * w).Tidy());
                var power = AlgebraicNumber.One;
                Rational factorial = Rational.One;
                for (int k = 0; k < m; k++)
                {
                    if (k > 0) { power *= minusI; factorial *= k; }
                    var kappa = (half / factorial) * (prefactor * (g[m - 1 - k] * power));
                    Expression? wk = k == 0 ? null : k == 1 ? w : Expression.Pow(w, C(k));
                    var baseFactor = Basis(Expression.Pi, wk, exponent);
                    // (κr + iκi)(cos - i sin) with sin → -sin when a < 0
                    var kr = kappa.Re;
                    var ki = kappa.Im;
                    re.Add((kr.A, kr.B, kr.D, Basis(baseFactor, cos)));
                    im.Add((ki.A, ki.B, ki.D, Basis(baseFactor, cos)));
                    if (sin is not null)
                    {
                        var s = flip ? -1 : 1;
                        re.Add((s * ki.A, s * ki.B, ki.D, Basis(baseFactor, sin)));
                        im.Add((-s * kr.A, -s * kr.B, kr.D, Basis(baseFactor, sin)));
                    }
                }
            }
            return new ComplexExpression(Combination(MergeTerms(re)), Combination(MergeTerms(im)));
        }

        /// <summary>Adds the coefficients of equal basis expressions (conjugate poles cancel or double exactly).</summary>
        private static List<(Rational, Rational, Rational, Expression?)> MergeTerms(List<(Rational X, Rational Y, Rational D, Expression? B)> terms)
        {
            var result = new List<(Rational X, Rational Y, Rational D, Expression? B)>();
            foreach (var term in terms)
            {
                int i = result.FindIndex(r => Equals(r.B, term.B) && (r.D == term.D || r.Y.IsZero || term.Y.IsZero));
                if (i < 0) { result.Add(term); continue; }
                var r0 = result[i];
                result[i] = (r0.X + term.X, r0.Y + term.Y, r0.Y.IsZero ? term.D : r0.D, r0.B);
            }
            return result.Select(r => (r.X, r.Y, r.D, r.B)).ToList();
        }
    }
}
