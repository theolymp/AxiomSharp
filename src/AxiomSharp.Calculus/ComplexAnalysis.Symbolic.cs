using System.Collections.Immutable;

namespace AxiomSharp.Calculus;

public static partial class ComplexAnalysis
{
    public static partial class Branches
    {
        private static Expression Normal(Expression e) => TrigRationalNormalizer.Normalize(e);

        /// <summary>The Gaussian rational value of <paramref name="z"/> when both parts are rational constants.</summary>
        private static ComplexOf<Rational>? AsGaussian(ComplexExpression z)
            => z.Real.Tidy() is ConstantExpression { Value: var a } && z.Imaginary.Tidy() is ConstantExpression { Value: var b } ? new ComplexOf<Rational>(a, b) : null;

        /// <summary>Sign of a constant expression ($0$ decided by the normal form), or <c>null</c> when it has free variables.</summary>
        private static int? Sign(Expression e)
        {
            if (!e.GetVariables().IsEmpty)
            {
                return null;
            }

            if (TrigRationalNormalizer.IsZero(e))
            {
                return 0;
            }

            return LimitAlgebra.Approximate(e) is { } v ? (v.IsZero ? 0 : v.IsPositive ? 1 : -1) : null;
        }

        /// <summary>
        /// Principal argument $\operatorname{Arg} z \in (-\pi, \pi]$ of a symbolic or algebraic $z = a + ib$ (for example
        /// $a = \sqrt2$, or parameters). Constant parts are decided by their signs ($\arctan\frac ba$, corrected by $\pm\pi$ in the
        /// left half-plane; axes exactly); with free variables the half-angle form
        /// $\operatorname{Arg} z = 2\arctan\frac{b}{|z| + a}$ is returned, valid off the negative real axis.
        /// </summary>
        public static Expression Argument(ComplexExpression z)
        {
            ArgumentNullException.ThrowIfNull(z);
            if (AsGaussian(z) is { } g)
            {
                return Argument(g);
            }

            var (a, b) = (Normal(z.Real), Normal(z.Imaginary));
            var pi = Expression.Pi;
            if (Sign(a) is { } sa && Sign(b) is { } sb)
            {
                if (sa == 0 && sb == 0)
                {
                    throw new ArgumentException("0 has no argument.");
                }

                if (sb == 0)
                {
                    return sa > 0 ? Zero : pi;
                }

                if (sa == 0)
                {
                    return (Expression.Constant(new Rational(sb, 2)) * pi).Tidy();
                }

                var atan = Expression.Atan(Normal(b / a));
                return sa > 0 ? atan : (sb > 0 ? atan + pi : atan - pi).Tidy();
            }
            var modulus = Expression.Sqrt(Normal(a * a + b * b));
            Steps.AddFormula("Half-angle form of the argument", "\\operatorname{Arg} z = 2\\arctan\\frac{b}{|z| + a}", "complex argument");
            return (Expression.Constant(2) * Expression.Atan(b / (modulus + a))).Tidy();
        }

        /// <summary>$\ln|z| = \frac12\ln(a^2 + b^2)$ for a symbolic $z$ (exact rational cases as for Gaussian rationals).</summary>
        public static Expression LnModulus(ComplexExpression z)
        {
            ArgumentNullException.ThrowIfNull(z);
            if (AsGaussian(z) is { } g)
            {
                return LnModulus(g);
            }

            var m2 = Normal(z.Real * z.Real + z.Imaginary * z.Imaginary);
            if (TrigRationalNormalizer.MonomialSquareRoot(m2) is { } m)
            {
                return Expression.Ln(m).Tidy();
            }

            return (Expression.Constant(new Rational(1, 2)) * Expression.Ln(m2)).Tidy();
        }

        /// <summary>The branch $\log_k z = \ln|z| + i(\operatorname{Arg} z + 2\pi k)$ for a symbolic or algebraic $z$.</summary>
        public static ComplexExpression Log(ComplexExpression z, int branch = 0)
        {
            ArgumentNullException.ThrowIfNull(z);
            if (AsGaussian(z) is { } g)
            {
                return Log(g, branch);
            }

            var theta = branch == 0 ? Argument(z) : (Argument(z) + Expression.Constant(2 * branch) * Expression.Pi).Tidy();
            var result = new ComplexExpression(LnModulus(z), theta);
            Steps.AddFormula($"Branch k = {branch} of the logarithm", $"\\log_{{{branch}}} z = {result.ToLatex()}", "complex logarithm");
            return result;
        }

        /// <summary>
        /// The branch $z^{w}_k = e^{w\log_k z}$ for symbolic or algebraic $z$ and $w = c + id$:
        /// $e^{c\ln|z| - d\theta_k}\bigl(\cos(d\ln|z| + c\theta_k) + i\sin(d\ln|z| + c\theta_k)\bigr)$, $\theta_k = \operatorname{Arg} z + 2\pi k$.
        /// </summary>
        public static ComplexExpression Power(ComplexExpression z, ComplexExpression w, int branch = 0)
        {
            ArgumentNullException.ThrowIfNull(z);
            ArgumentNullException.ThrowIfNull(w);
            if (AsGaussian(z) is { } gz && AsGaussian(w) is { } gw)
            {
                return Power(gz, gw, branch);
            }

            var lnr = LnModulus(z);
            var theta = branch == 0 ? Argument(z) : (Argument(z) + Expression.Constant(2 * branch) * Expression.Pi).Tidy();
            var (c, d) = (w.Real.Tidy(), w.Imaginary.Tidy());
            var magnitude = Expression.Exp((c * lnr - d * theta).Tidy());
            var angle = (d * lnr + c * theta).Tidy();
            var result = new ComplexExpression((magnitude * Expression.Cos(angle)).Tidy(), (magnitude * Expression.Sin(angle)).Tidy());
            Steps.AddFormula($"Branch k = {branch} of the power", $"z^{{w}} = e^{{w \\log_{{{branch}}} z}} = {result.ToLatex()}", "complex power");
            return result;
        }

        /// <summary>The $n$ values of $\sqrt[n]{z}$ for a symbolic or algebraic $z$ (branches $k = 0, \dots, n - 1$).</summary>
        public static IReadOnlyList<ComplexExpression> Roots(ComplexExpression z, int n)
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(n, 1);
            var w = ComplexExpression.FromReal(Expression.Constant(new Rational(1, n)));
            return [.. Enumerable.Range(0, n).Select(k => Power(z, w, k))];
        }
    }
}

/// <summary>
/// A Möbius transformation $T(z) = \frac{az + b}{cz + d}$ whose coefficients are complex expressions (algebraic numbers such as
/// $\sqrt2$, $\pi$, or parameters); the symbolic counterpart of <see cref="ComplexAnalysis.MobiusTransformation"/>.
/// All results are brought into the normal form of rational functions with roots and trigonometric functions; the
/// determinant is checked to be non-zero only when it is a constant.
/// </summary>
/// <param name="A">Coefficient $a$.</param>
/// <param name="B">Coefficient $b$.</param>
/// <param name="C">Coefficient $c$.</param>
/// <param name="D">Coefficient $d$.</param>
public sealed record SymbolicMobiusTransformation(ComplexExpression A, ComplexExpression B, ComplexExpression C, ComplexExpression D) : IMathFormattable
{
    private static readonly ComplexExpression Zero = ComplexExpression.FromReal(Expression.Constant(Rational.Zero));
    private static readonly ComplexExpression One = ComplexExpression.FromReal(Expression.Constant(Rational.One));

    private static Expression N(Expression e) => TrigRationalNormalizer.Normalize(e);
    private static ComplexExpression N(ComplexExpression e) => new(N(e.Real), N(e.Imaginary));
    private static bool IsZero(ComplexExpression e) => TrigRationalNormalizer.IsZero(e.Real) && TrigRationalNormalizer.IsZero(e.Imaginary);

    /// <summary>$p/q = p\bar q/|q|^2$ in normal form.</summary>
    internal static ComplexExpression Divide(ComplexExpression p, ComplexExpression q)
    {
        var conj = new ComplexExpression(q.Real, -q.Imaginary);
        var norm = N(q.Real * q.Real + q.Imaginary * q.Imaginary);
        var num = p * conj;
        return new(N(num.Real / norm), N(num.Imaginary / norm));
    }

    /// <summary>Creates the map from Gaussian-rational coefficients of a <see cref="ComplexAnalysis.MobiusTransformation"/>.</summary>
    public static SymbolicMobiusTransformation From(ComplexAnalysis.MobiusTransformation t)
    {
        ArgumentNullException.ThrowIfNull(t);
        static ComplexExpression E(ComplexOf<Rational> c) => new(Expression.Constant(c.Re), Expression.Constant(c.Im));
        return new(E(t.A), E(t.B), E(t.C), E(t.D));
    }

    /// <summary>$ad - bc$ in normal form.</summary>
    public ComplexExpression Determinant => N(A * D - B * C);

    /// <summary>$T(z)$ for a complex expression $z$ (<c>null</c> = $\infty$ in and out).</summary>
    public ComplexExpression? Apply(ComplexExpression? z)
    {
        if (z is null)
        {
            return IsZero(C) ? null : Divide(A, C);
        }

        var den = N(C * z + D);
        if (IsZero(den))
        {
            return null;
        }

        return Divide(N(A * z + B), den);
    }

    /// <summary>$(T\circ S)(z) = T(S(z))$, the product of the coefficient matrices.</summary>
    public SymbolicMobiusTransformation Compose(SymbolicMobiusTransformation inner)
    {
        ArgumentNullException.ThrowIfNull(inner);
        return new(N(A * inner.A + B * inner.C), N(A * inner.B + B * inner.D), N(C * inner.A + D * inner.C), N(C * inner.B + D * inner.D));
    }

    /// <summary>$T^{-1}(w) = \frac{dw - b}{-cw + a}$.</summary>
    public SymbolicMobiusTransformation Inverse() => new(D, N(Expression.Constant(-1) * B), N(Expression.Constant(-1) * C), A);

    /// <summary>The same map scaled so that the first non-zero of $c, d$ is 1.</summary>
    public SymbolicMobiusTransformation Normalized()
    {
        var s = !IsZero(C) ? C : D;
        return new(Divide(A, s), Divide(B, s), Divide(C, s), Divide(D, s));
    }

    /// <summary>True if the coefficients are proportional (all $2\times2$ minors of the two coefficient rows vanish).</summary>
    public bool IsSameMap(SymbolicMobiusTransformation other)
    {
        ArgumentNullException.ThrowIfNull(other);
        ComplexExpression[] p = [A, B, C, D], q = [other.A, other.B, other.C, other.D];
        for (int i = 0; i < 4; i++)
        {
            for (int j = i + 1; j < 4; j++)
            {
                if (!IsZero(N(p[i] * q[j] - p[j] * q[i])))
                {
                    return false;
                }
            }
        }

        return true;
    }

    /// <summary>The map sending $z_1, z_2, z_3$ to $0, 1, \infty$ (cross ratio; <c>null</c> = $\infty$).</summary>
    public static SymbolicMobiusTransformation ToZeroOneInfinity(ComplexExpression? z1, ComplexExpression? z2, ComplexExpression? z3)
    {
        var m = Expression.Constant(-1);
        if (z1 is null)
        {
            return new(Zero, N(z2! - z3!), One, N(m * z3!));
        }

        if (z2 is null)
        {
            return new(One, N(m * z1), One, N(m * z3!));
        }

        if (z3 is null)
        {
            return new(One, N(m * z1), Zero, N(z2 - z1));
        }

        var p = N(z2 - z3);
        var q = N(z2 - z1);
        return new(p, N(m * (z1 * p)), q, N(m * (z3 * q)));
    }

    /// <summary>The Möbius transformation with $T(z_k) = w_k$ (three distinct points and images; <c>null</c> = $\infty$).</summary>
    public static SymbolicMobiusTransformation FromThreePoints(ComplexExpression? z1, ComplexExpression? z2, ComplexExpression? z3,
        ComplexExpression? w1, ComplexExpression? w2, ComplexExpression? w3)
    {
        Steps.AddFormula("Invariance of the cross ratio",
            "\\frac{(w - w_1)(w_2 - w_3)}{(w - w_3)(w_2 - w_1)} = \\frac{(z - z_1)(z_2 - z_3)}{(z - z_3)(z_2 - z_1)}", "cross ratio");
        var t = ToZeroOneInfinity(w1, w2, w3).Inverse().Compose(ToZeroOneInfinity(z1, z2, z3)).Normalized();
        Steps.AddFormula("Möbius transformation", $"T(z) = {t.ToLatex()}");
        return t;
    }

    /// <summary>Normalised trace $\tau = (a + d)^2/(ad - bc)$ (its value classifies the map, see <see cref="Classify"/>).</summary>
    public ComplexExpression NormalizedTraceSquared => Divide(N((A + D) * (A + D)), Determinant);

    /// <summary>
    /// Classification by $\tau$ when it is a constant: elliptic ($0 \le \tau \lt 4$), parabolic ($\tau = 4$, decided exactly by
    /// the normal form), hyperbolic ($\tau \gt 4$), otherwise loxodromic; <c>null</c> when $\tau$ depends on parameters.
    /// </summary>
    public ComplexAnalysis.MobiusType? Classify()
    {
        if (IsZero(B) && IsZero(C) && IsZero(N(A - D)))
        {
            return ComplexAnalysis.MobiusType.Identity;
        }

        var tau = NormalizedTraceSquared;
        if (!tau.Real.GetVariables().IsEmpty || !tau.Imaginary.GetVariables().IsEmpty)
        {
            return null;
        }

        if (!TrigRationalNormalizer.IsZero(tau.Imaginary))
        {
            return ComplexAnalysis.MobiusType.Loxodromic;
        }

        if (TrigRationalNormalizer.IsZero(N(tau.Real - Expression.Constant(4))))
        {
            return ComplexAnalysis.MobiusType.Parabolic;
        }

        if (LimitAlgebra.Approximate(tau.Real) is not { } t)
        {
            return null;
        }

        if (!t.IsNegative && t < 4)
        {
            return ComplexAnalysis.MobiusType.Elliptic;
        }

        return t > 4 ? ComplexAnalysis.MobiusType.Hyperbolic : ComplexAnalysis.MobiusType.Loxodromic;
    }

    /// <summary>
    /// The fixed points $T(z) = z$: for $c = 0$, $\infty$ and (if $a \ne d$) $b/(d - a)$; otherwise
    /// $z = \frac{a - d \pm\sqrt\Delta}{2c}$ with $\Delta = (a - d)^2 + 4bc = p + iq$ and the exact root
    /// $\sqrt\Delta = \sqrt{(|\Delta| + p)/2} + i\operatorname{sgn}(q)\sqrt{(|\Delta| - p)/2}$. Parameters are treated as generic
    /// (an expression that is not identically zero counts as non-zero).
    /// </summary>
    /// <exception cref="InvalidOperationException">For the identity (every point is fixed).</exception>
    /// <exception cref="NotSupportedException">The case of the square root depends on parameters: use <see cref="FixedPointCases"/>.</exception>
    public IReadOnlyList<ComplexAnalysis.MobiusFixedPoint> FixedPoints()
        => FixedPointCases() is [var only] ? only.Value : throw new NotSupportedException("The fixed points depend on the signs of parameters: use FixedPointCases.");

    /// <summary>
    /// The fixed points (see <see cref="FixedPoints"/>) for every sign of the real and the imaginary part of $\Delta$ that the real parameters leave open:
    /// for $z \mapsto \frac{a}{z}$ they are $\pm\sqrt a$ for $a \gt 0$ and $\pm i\sqrt{-a}$ for $a \lt 0$.
    /// </summary>
    /// <exception cref="InvalidOperationException">For the identity (every point is fixed).</exception>
    public ParameterCases<ImmutableArray<ComplexAnalysis.MobiusFixedPoint>> FixedPointCases()
        => new(Cases(), static (points, f) => [.. points.Select(p => p.Point is { } z ? p with { Point = new(f(z.Real), f(z.Imaginary)) } : p)]);

    private IReadOnlyList<ParameterCase<ImmutableArray<ComplexAnalysis.MobiusFixedPoint>>> Cases()
    {
        static ParameterCase<ImmutableArray<ComplexAnalysis.MobiusFixedPoint>> Case(IEnumerable<Requirement> needs, params ImmutableArray<ComplexAnalysis.MobiusFixedPoint> points)
            => new(points, [.. needs]);
        static Requirement Need(Expression e, RelationKind kind, string reason) => new(new Condition.Relation(e, kind, Expression.Constant(Rational.Zero)).Simplify(), reason);
        var amd = N(A - D);
        if (IsZero(C))
        {
            if (!IsZero(amd))
            {
                return [Case([], new(null, 1), new(Divide(B, N(D - A)), 1))];
            }

            return IsZero(B) ? throw new InvalidOperationException("Every point is a fixed point of the identity.") : [Case([], new ComplexAnalysis.MobiusFixedPoint(null, 2))];
        }
        var twoC = N(Expression.Constant(2) * C);
        var center = Divide(amd, twoC);
        var disc = N(amd * amd + Expression.Constant(4) * (B * C));
        var basic = new List<Requirement>();
        if (N(C.Real * C.Real + C.Imaginary * C.Imaginary) is var size && !size.GetVariables().IsEmpty && !Assumptions.IsNonZero(size))
        {
            basic.Add(Need(C.IsReal ? N(C.Real) : size, RelationKind.NotEqual, "coefficient c"));
        }

        if (IsZero(disc))
        {
            return [Case(basic, new ComplexAnalysis.MobiusFixedPoint(center, 2))];
        }

        var (p, q) = (disc.Real, disc.Imaginary);

        // every sign of an expression that its parameters leave open, with the condition
        static IEnumerable<(int Sign, Requirement? Need)> Signs(Expression e)
            => Sign(e) is { } known ? [(known, null)]
                : [(1, Need(e, RelationKind.Greater, "discriminant")), (-1, Need(e, RelationKind.Less, "discriminant")), (0, Need(e, RelationKind.Equal, "discriminant"))];
        var found = new List<ParameterCase<ImmutableArray<ComplexAnalysis.MobiusFixedPoint>>>();
        foreach (var (signQ, needQ) in Signs(q))
        {
            foreach (var (signP, needP) in signQ != 0 ? [(1, null)] : Signs(p))
            {
                if (ParameterRules.Merge(basic, new[] { needQ, needP }.OfType<Requirement>()) is not { } needs || needs.Any(r => r.Condition is Condition.Constant { Value: false }))
                {
                    continue;
                }

                needs.RemoveAll(r => r.Condition is Condition.Constant);
                if (signQ == 0 && signP == 0) { found.Add(Case(needs, new ComplexAnalysis.MobiusFixedPoint(center, 2))); continue; }
                var scaled = Divide(One, twoC) * Sqrt(p, q, signP, signQ);
                found.Add(Case(needs, new((center + scaled).Tidy(), 1), new((center - scaled).Tidy(), 1)));
            }
        }

        return found;
    }

    /// <summary>A square root of $p + iq \ne 0$ for given signs of both parts.</summary>
    private static ComplexExpression Sqrt(Expression p, Expression q, int signP, int signQ)
    {
        if (signQ == 0)
        {
            return signP > 0 ? ComplexExpression.FromReal(Expression.Sqrt(p)) : new(Expression.Constant(Rational.Zero), Expression.Sqrt(N(-p)));
        }

        var abs = Expression.Sqrt(N(p * p + q * q));
        var im = Expression.Sqrt((abs - p) / 2);
        return new(Expression.Sqrt((abs + p) / 2), signQ > 0 ? im : -im);
    }

    // null if the parameters decide
    private static int? Sign(Expression e)
        => TrigRationalNormalizer.IsZero(e) ? 0
            : !e.GetVariables().IsEmpty ? (Assumptions.IsPositive(e) ? 1 : Assumptions.IsNegative(e) ? -1 : null)
            : LimitAlgebra.Approximate(e) is { IsZero: false } v ? (v.IsNegative ? -1 : 1)
            : throw new NotSupportedException($"The sign of {e} is not known, so the square root of the discriminant is not determined.");

    /// <summary>LaTeX $\frac{az + b}{cz + d}$.</summary>
    public string ToLatex() => $"\\frac{{({A.ToLatex()})z + ({B.ToLatex()})}}{{({C.ToLatex()})z + ({D.ToLatex()})}}";

    /// <inheritdoc/>
    public override string ToString() => ToLatex();
}
