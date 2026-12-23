using System.Numerics;
using AxiomSharp.Core.Solving;

namespace AxiomSharp.Calculus;

public static partial class ComplexAnalysis
{
    /// <summary>Type of a Möbius transformation by its normalised trace $\tau = (a + d)^2/(ad - bc)$.</summary>
    public enum MobiusType
    {
        /// <summary>$T(z) = z$.</summary>
        Identity,
        /// <summary>$\tau = 4$, one fixed point (conjugate to a translation $z \mapsto z + 1$).</summary>
        Parabolic,
        /// <summary>$\tau$ real, $0 \le \tau \lt 4$ (conjugate to a rotation $z \mapsto e^{i\alpha}z$).</summary>
        Elliptic,
        /// <summary>$\tau$ real, $\tau \gt 4$ (conjugate to a dilation $z \mapsto kz$, $k \gt 0$).</summary>
        Hyperbolic,
        /// <summary>All other $\tau$ (conjugate to $z \mapsto kz$ with $|k| \ne 1$, $k \notin \mathbb{R}$).</summary>
        Loxodromic,
    }

    /// <summary>A fixed point of a Möbius transformation: a point of the plane or $\infty$ (<see cref="Point"/> = <c>null</c>).</summary>
    /// <param name="Point">The fixed point as an exact complex expression, or <c>null</c> for $\infty$.</param>
    /// <param name="Multiplicity">1, or 2 for the single fixed point of a parabolic transformation.</param>
    public sealed record MobiusFixedPoint(ComplexExpression? Point, int Multiplicity)
    {
        /// <summary>True for the point $\infty$.</summary>
        public bool IsInfinity => Point is null;
    }

    /// <summary>
    /// The Möbius (linear fractional) transformation $T(z) = \frac{az + b}{cz + d}$ with exact Gaussian-rational coefficients
    /// and $ad - bc \ne 0$, acting on the extended plane $\hat{\mathbb{C}} = \mathbb{C}\cup\{\infty\}$ (a point is a
    /// <see cref="Complex"/>; <c>null</c> stands for $\infty$).
    /// </summary>
    /// <remarks>
    /// <para>$T(-d/c) = \infty$ and $T(\infty) = a/c$ (for $c = 0$: $T(\infty) = \infty$). Composition corresponds to the product
    /// of the coefficient matrices $\begin{pmatrix} a &amp; b \\ c &amp; d\end{pmatrix}$, the inverse to the inverse matrix
    /// $\begin{pmatrix} d &amp; -b \\ -c &amp; a\end{pmatrix}$. Möbius transformations are conformal, map circles and lines to
    /// circles and lines, and are determined by the images of three distinct points; they preserve the cross ratio.</para>
    /// </remarks>
    public sealed record MobiusTransformation : IMathFormattable
    {
        /// <summary>Coefficient $a$.</summary>
        public ComplexOf<Rational> A { get; }
        /// <summary>Coefficient $b$.</summary>
        public ComplexOf<Rational> B { get; }
        /// <summary>Coefficient $c$.</summary>
        public ComplexOf<Rational> C { get; }
        /// <summary>Coefficient $d$.</summary>
        public ComplexOf<Rational> D { get; }

        /// <summary>Creates $T(z) = (az + b)/(cz + d)$.</summary>
        /// <exception cref="ArgumentException">If $ad - bc = 0$.</exception>
        public MobiusTransformation(ComplexOf<Rational> a, ComplexOf<Rational> b, ComplexOf<Rational> c, ComplexOf<Rational> d)
        {
            if ((a * d - b * c).IsZero)
            {
                throw new ArgumentException("ad - bc must not be zero.");
            }

            A = a; B = b; C = c; D = d;
        }

        /// <summary>$ad - bc$.</summary>
        public ComplexOf<Rational> Determinant => A * D - B * C;

        /// <summary>The identity $z \mapsto z$.</summary>
        public static MobiusTransformation Identity { get; } = new(ComplexOf<Rational>.One, ComplexOf<Rational>.Zero, ComplexOf<Rational>.Zero, ComplexOf<Rational>.One);

        /// <summary>$T(z)$ on the extended plane (<c>null</c> = $\infty$), exact.</summary>
        public ComplexOf<Rational>? Apply(ComplexOf<Rational>? z)
        {
            if (z is not { } w)
            {
                return C.IsZero ? null : A / C;
            }

            var den = C * w + D;
            return den.IsZero ? null : (A * w + B) / den;
        }

        /// <summary>$(T \circ S)(z) = T(S(z))$: product of the coefficient matrices.</summary>
        public MobiusTransformation Compose(MobiusTransformation inner)
        {
            var r = new MobiusTransformation(A * inner.A + B * inner.C, A * inner.B + B * inner.D,
                C * inner.A + D * inner.C, C * inner.B + D * inner.D);
            Steps.AddFormula("Composition = product of the coefficient matrices",
                $"T \\circ S = \\frac{{({Latex(r.A)})z + ({Latex(r.B)})}}{{({Latex(r.C)})z + ({Latex(r.D)})}}", "Möbius composition");
            return r;
        }

        /// <summary>$T^{-1}(w) = \frac{dw - b}{-cw + a}$.</summary>
        public MobiusTransformation Inverse() => new(D, -B, -C, A);

        /// <summary>
        /// True if both describe the same map (coefficients proportional: $(a, b, c, d) = \lambda(a', b', c', d')$).
        /// </summary>
        public bool IsSameMap(MobiusTransformation other)
            => (A * other.B - B * other.A).IsZero && (A * other.C - C * other.A).IsZero && (A * other.D - D * other.A).IsZero
               && (B * other.C - C * other.B).IsZero && (B * other.D - D * other.B).IsZero && (C * other.D - D * other.C).IsZero;

        /// <summary>
        /// The map sending $z_1, z_2, z_3$ to $0, 1, \infty$, i.e. $z \mapsto (z, z_1, z_2, z_3) =
        /// \frac{(z - z_1)(z_2 - z_3)}{(z - z_3)(z_2 - z_1)}$ (cross ratio; a factor with $\infty$ is omitted).
        /// </summary>
        /// <exception cref="ArgumentException">If two points coincide.</exception>
        public static MobiusTransformation ToZeroOneInfinity(ComplexOf<Rational>? z1, ComplexOf<Rational>? z2, ComplexOf<Rational>? z3)
        {
            if (Equals(z1, z2) || Equals(z1, z3) || Equals(z2, z3))
            {
                throw new ArgumentException("The three points must be distinct.");
            }

            if (z1 is null)
            {
                return new(ComplexOf<Rational>.Zero, z2!.Value - z3!.Value, ComplexOf<Rational>.One, -z3.Value);
            }

            if (z2 is null)
            {
                return new(ComplexOf<Rational>.One, -z1.Value, ComplexOf<Rational>.One, -z3!.Value);
            }

            if (z3 is null)
            {
                return new(ComplexOf<Rational>.One, -z1.Value, ComplexOf<Rational>.Zero, z2.Value - z1.Value);
            }

            var p = z2.Value - z3.Value;
            var q = z2.Value - z1.Value;
            return new(p, -z1.Value * p, q, -z3.Value * q);
        }

        /// <summary>Cross ratio $(z, z_1, z_2, z_3) = \frac{(z - z_1)(z_2 - z_3)}{(z - z_3)(z_2 - z_1)}$ on the extended plane, exact.</summary>
        public static ComplexOf<Rational>? CrossRatio(ComplexOf<Rational>? z, ComplexOf<Rational>? z1, ComplexOf<Rational>? z2, ComplexOf<Rational>? z3) => ToZeroOneInfinity(z1, z2, z3).Apply(z);

        /// <summary>
        /// The unique Möbius transformation with $T(z_k) = w_k$ for three distinct points $z_k$ and three distinct images $w_k$
        /// (any of them may be $\infty$ = <c>null</c>): $T = S_w^{-1}\circ S_z$, where $S_z$, $S_w$ send the points to
        /// $0, 1, \infty$; equivalently $(w, w_1, w_2, w_3) = (z, z_1, z_2, z_3)$.
        /// </summary>
        public static MobiusTransformation FromThreePoints(ComplexOf<Rational>? z1, ComplexOf<Rational>? z2, ComplexOf<Rational>? z3, ComplexOf<Rational>? w1, ComplexOf<Rational>? w2, ComplexOf<Rational>? w3)
        {
            Steps.AddFormula("Invariance of the cross ratio",
                "\\frac{(w - w_1)(w_2 - w_3)}{(w - w_3)(w_2 - w_1)} = \\frac{(z - z_1)(z_2 - z_3)}{(z - z_3)(z_2 - z_1)}", "cross ratio");
            var sz = ToZeroOneInfinity(z1, z2, z3);
            var sw = ToZeroOneInfinity(w1, w2, w3);
            var t = sw.Inverse().Compose(sz).Normalized();
            Steps.AddFormula("Möbius transformation", $"T(z) = {t.ToLatex()}");
            return t;
        }

        /// <summary>The same map scaled so that the first non-zero of $c, d$ is 1 (a normal form for display).</summary>
        public MobiusTransformation Normalized()
        {
            var s = !C.IsZero ? C : D;
            return new MobiusTransformation(A / s, B / s, C / s, D / s);
        }

        /// <summary>Normalised trace $\tau = (a + d)^2/(ad - bc)$, invariant under scaling and conjugation.</summary>
        public ComplexOf<Rational> NormalizedTraceSquared => (A + D) * (A + D) / Determinant;

        /// <summary>Classification by $\tau$ (see <see cref="MobiusType"/>), exact.</summary>
        public MobiusType Classify()
        {
            if (B.IsZero && C.IsZero && A == D)
            {
                return MobiusType.Identity;
            }

            var tau = NormalizedTraceSquared;
            if (!tau.Im.IsZero)
            {
                return MobiusType.Loxodromic;
            }

            var t = tau.Re;
            if (t == 4)
            {
                return MobiusType.Parabolic;
            }

            if (!t.IsNegative && t < 4)
            {
                return MobiusType.Elliptic;
            }

            return t > 4 ? MobiusType.Hyperbolic : MobiusType.Loxodromic;
        }

        /// <summary>
        /// The fixed points $T(z) = z$: the roots of $cz^2 + (d - a)z - b = 0$, i.e.
        /// $z = \frac{a - d \pm\sqrt{(a - d)^2 + 4bc}}{2c}$ for $c \ne 0$; for $c = 0$, $\infty$ and (if $a \ne d$) $b/(d - a)$.
        /// The square root is exact (rational, Gaussian-rational, $\sqrt{q}$ or the nested form
        /// $\sqrt{(|\Delta| + p)/2} + i\operatorname{sgn}(q)\sqrt{(|\Delta| - p)/2}$ for $\Delta = p + iq$).
        /// </summary>
        /// <exception cref="InvalidOperationException">For the identity (every point is fixed).</exception>
        public IReadOnlyList<MobiusFixedPoint> FixedPoints()
        {
            if (Classify() == MobiusType.Identity)
            {
                throw new InvalidOperationException("Every point is a fixed point of the identity.");
            }

            Steps.AddFormula("Fixed point equation", "cz^2 + (d - a)z - b = 0", "fixed points");
            if (C.IsZero)
            {
                if (A == D)
                {
                    return [new MobiusFixedPoint(null, 2)];
                }

                var p = B / (D - A);
                return [new MobiusFixedPoint(null, 1), new MobiusFixedPoint(Of(p), 1)];
            }
            var amd = A - D;
            var disc = amd * amd + 4 * B * C;
            Steps.AddFormula("Discriminant", $"\\Delta = (a - d)^2 + 4bc = {Latex(disc)}");
            if (disc.IsZero)
            {
                return [new MobiusFixedPoint(Of(amd / (2 * C)), 2)];
            }

            var root = SqrtExpression(disc);
            var inv = (2 * C).Reciprocal();
            var center = Of(amd * inv);
            var scaled = Of(inv) * root;
            return [new MobiusFixedPoint((center + scaled).Tidy(), 1), new MobiusFixedPoint((center - scaled).Tidy(), 1)];
        }

        /// <summary>$T$ as an expression in <paramref name="z"/>, with the variable <c>i</c> as imaginary unit.</summary>
        public Expression ToExpression(Expression z)
        {
            Expression E(ComplexOf<Rational> c) => AlgebraicNumber.Of(c).ToExpression();
            var num = C.IsZero ? (E(A / D) * z + E(B / D)) : (E(A) * z + E(B));
            if (C.IsZero)
            {
                return num.Tidy();
            }

            return (num / (E(C) * z + E(D))).Tidy();
        }

        /// <summary>LaTeX $\frac{az + b}{cz + d}$.</summary>
        public string ToLatex() => C.IsZero
            ? $"({Latex(A / D)})z + ({Latex(B / D)})"
            : $"\\frac{{({Latex(A)})z + ({Latex(B)})}}{{({Latex(C)})z + ({Latex(D)})}}";

        /// <inheritdoc/>
        public override string ToString() => ToLatex();

        private static string Latex(ComplexOf<Rational> c) => AlgebraicNumber.Of(c).ToLatex();

        private static ComplexExpression Of(ComplexOf<Rational> c) => new(Expression.Constant(c.Re), Expression.Constant(c.Im));
    }

    /// <summary>Exact $\sqrt{p + iq}$ (principal value) as a complex expression.</summary>
    internal static ComplexExpression SqrtExpression(ComplexOf<Rational> w)
    {
        if (Branches.SqrtExact(w) is { } exact)
        {
            return new(Expression.Constant(exact.Re), Expression.Constant(exact.Im));
        }

        var p = w.Re;
        var q = w.Im;
        if (q.IsZero)
        {
            return p.IsPositive
                ? new ComplexExpression(Expression.Sqrt(Expression.Constant(p)), Expression.Constant(Rational.Zero))
                : new ComplexExpression(Expression.Constant(Rational.Zero), Expression.Sqrt(Expression.Constant(-p)));
        }
        // |w| = sqrt(p^2 + q^2); Re = sqrt((|w| + p)/2), Im = sgn(q) sqrt((|w| - p)/2)
        Expression modulus = PolynomialRoots.IsSquare(p * p + q * q, out var m)
            ? Expression.Constant(m) : Expression.Sqrt(Expression.Constant(p * p + q * q));
        var half = Expression.Constant(new Rational(1, 2));
        var re = Expression.Sqrt(half * (modulus + Expression.Constant(p))).Tidy();
        var im = Expression.Sqrt(half * (modulus - Expression.Constant(p))).Tidy();
        return new ComplexExpression(re, q.IsNegative ? (-im).Tidy() : im);
    }
}
