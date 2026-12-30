using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Solving;

namespace AxiomSharp.Calculus;

public static partial class ComplexAnalysis
{
    /// <summary>
    /// Exact residue calculus for functions $f(z) = R(z)\,e^{\lambda z}$ with a rational function $R = P/Q$ (rational
    /// coefficients) and a rational $\lambda$ (usually $0$).
    /// </summary>
    /// <remarks>
    /// <para>The poles are the roots $z_0$ of $Q$ (after cancelling common factors), computed exactly in fields
    /// $\mathbb{Q}(\sqrt d, i)$ or as radicals (binomial and simple irreducible cubic factors). At a pole of order $m$ the residue is</para>
    /// <para>$\operatorname{Res}_{z_0} f = \frac{1}{(m-1)!}\lim_{z\to z_0}\frac{d^{m-1}}{dz^{m-1}}\left[(z-z_0)^m f(z)\right]$,</para>
    /// <para>evaluated as the coefficient of $(z-z_0)^{m-1}$ in the Taylor expansion of $(z-z_0)^m f(z)$ (exact polynomial
    /// arithmetic, no limits needed). The residue theorem $\oint_C f\,dz = 2\pi i\sum \operatorname{Res}$ then gives contour
    /// integrals over circles and the real integrals $\int_{-\infty}^{\infty} R(x)\,dx$ and $\int_{-\infty}^{\infty} R(x)\,e^{iax}\,dx$.</para>
    /// </remarks>
    public static partial class ResidueCalculus
    {
        /// <summary>A pole with its order and residue.</summary>
        /// <param name="Location">$z_0$.</param>
        /// <param name="Order">Order $m$ of the pole.</param>
        /// <param name="Residue">$\operatorname{Res}_{z_0} f$.</param>
        public sealed record PoleResidue(ComplexExpression Location, int Order, ComplexExpression Residue);

        private sealed record Pole(AlgebraicNumber Location, int Order, AlgebraicNumber Factor, AlgebraicNumber Exponent);

        /// <summary>A simple pole at the root <c>Roots[Index]</c> of an irreducible cubic factor, with the residue $r(\rho)e^{\lambda\rho}$ in closed form.</summary>
        private sealed record CubicPole(IReadOnlyList<Rational> Cubic, int Index, CubicRoot Root, ComplexExpression Residue, int Order = 1);

        private static readonly Expression Zero = Expression.Constant(Rational.Zero);

        private static (Polynomial<Rational> Num, Polynomial<Rational> Den, Rational Lambda) Parse(Expression f, string z)
        {
            ArgumentNullException.ThrowIfNull(f);
            var groups = Transforms.SplitByExponential(f, z);
            if (groups.Count == 1 && groups[0].Kappa.Tidy() is ConstantExpression { Value: var lambda }
                && RationalFunctions.TryParse(groups[0].Part, z, out var num, out var den))
            {
                return (num, den, lambda);
            }

            throw new NotSupportedException("The function must be R(z) or R(z)·exp(λz) with a rational function R (rational coefficients) and rational λ.");
        }

        /// <summary>
        /// Splits off the simple irreducible cubic factors $q$ of the denominator: $R = P_0/Q_0 + \sum_q N_q/q$ (the polynomial part is
        /// dropped, it has no poles). The residue of $N_q/q$ at a root $\rho$ of $q$ is $N_q(\rho)/q'(\rho) = r(\rho)$ with
        /// $r = N_q\,(q')^{-1} \bmod q$, times $e^{\lambda\rho}$ for $f = R\,e^{\lambda z}$.
        /// </summary>
        private static (Polynomial<Rational> Num, Polynomial<Rational> Den, List<CubicPole> Cubic) SplitCubic(
            Polynomial<Rational> num, Polynomial<Rational> den, AlgebraicNumber lambda)
        {
            using (Steps.Suppress())    // only a probe: the factorisation is reported with the roots
            {
                if (den.Degree < 3 || !PolynomialRoots.Factor(den.Coefficients).Factors.Any(f => f.Degree == 3 && f.IsIrreducible))
                {
                    return (num, den, []);
                }
            }

            (num, den) = RationalFunctions.Reduce(num, den);
            num = num.DivRem(den).Remainder;
            var split = Transforms.SplitCubicFactors(num, den)
                ?? throw new NotSupportedException("The irreducible cubic factors of the denominator could not be split off.");
            var poles = new List<CubicPole>();
            foreach (var part in split.Cubics)
            {
                Steps.Add(part.Multiplicity == 1
                    ? "Simple poles at the roots of an irreducible cubic factor q: Res = N(ρ)/q'(ρ) = r(ρ) with r = N·(q')⁻¹ mod q"
                    : $"Poles of order {part.Multiplicity} at the roots of an irreducible cubic factor q: Res = Σ_l a_(-l)(ρ) λ^(l-1)/(l-1)! from the principal part in Q(ρ)", rule: "residue");
                // residue of Σ_l a_{-l}(z - ρ)^{-l} · e^{λρ} Σ_k λ^k (z - ρ)^k/k! is e^{λρ} Σ_l a_{-l} λ^{l-1}/(l-1)!
                var (combinedRe, combinedIm) = (Polynomial.Of(), Polynomial.Of());
                AlgebraicNumber power = AlgebraicNumber.One;
                Rational fact = Rational.One;
                for (int l = 1; l <= part.Multiplicity; l++)
                {
                    if (l > 1) { power *= lambda; fact *= l - 1; }
                    combinedRe = combinedRe + (power.A / fact) * part.PrincipalPart[l - 1];
                    combinedIm = combinedIm + (power.C / fact) * part.PrincipalPart[l - 1];
                }
                var roots = CubicFormula.Roots(part.Factor.Coefficients);
                for (int index = 0; index < roots.Length; index++)
                {
                    var root = roots[index];
                    (Expression Re, Expression Im) At(Polynomial<Rational> p) => root.IsReal
                        ? (Transforms.AtRoot(p, root.RealPart), Zero)
                        : Transforms.AtComplexRoot(p, root.RealPart, root.ImaginaryPart);
                    var (re, im) = At(combinedRe);
                    if (!lambda.C.IsZero)
                    {
                        var (u, v) = At(combinedIm);
                        (re, im) = (re - v, im + u);
                    }

                    if (!lambda.IsZero)
                    {
                        // e^{λρ} with λ = a + ib, ρ = σ + iω: e^{aσ - bω}(cos(aω + bσ) + i sin(aω + bσ))
                        var (a, b) = (Expression.Constant(lambda.A), Expression.Constant(lambda.C));
                        var size = (a * root.RealPart - b * (root.IsReal ? Zero : root.ImaginaryPart)).Tidy();
                        var angle = (a * (root.IsReal ? Zero : root.ImaginaryPart) + b * root.RealPart).Tidy();
                        var e = Expression.Exp(size);
                        if (angle.IsZero)
                        {
                            (re, im) = (re * e, im * e);
                        }
                        else
                        {
                            var c = Expression.Cos(angle);
                            var sn = Expression.Sin(angle);
                            (re, im) = (e * (re * c - im * sn), e * (re * sn + im * c));
                        }
                    }

                    var residue = new ComplexExpression(re.Tidy(), im.Tidy());
                    poles.Add(new CubicPole(part.Factor.Coefficients, index, root, residue, part.Multiplicity));
                    if (Steps.IsRecording)
                    {
                        Steps.AddFormula("Simple pole at a root of an irreducible cubic",
                            "\\operatorname{Res}_{\\rho} f = " + residue.ToLatex(), "residue");
                    }
                }
            }
            return (split.Num, split.Den, poles);
        }

        /// <summary>Residues of $R(z)e^{\lambda z}$ (λ in $\mathbb{Q}(i)$): residue $= e^{\lambda z_0}\sum_{k} g_{m-1-k}\lambda^k/k!$.</summary>
        private static List<Pole> Compute(Polynomial<Rational> num, Polynomial<Rational> den, AlgebraicNumber lambda, string z)
        {
            var roots = AlgebraicRoots.Of(den)
                ?? throw new NotSupportedException("The denominator has an irreducible factor whose roots are not supported (only rational roots, quadratic factors, simple irreducible cubic factors and quartic factors with roots in Q(√d, i)).");
            return Compute(roots, (root, m) => AlgebraicRoots.PrincipalPart(num, den, root, m), lambda, z);
        }

        private static List<Pole> Compute(IEnumerable<AlgebraicRoot> roots, Func<AlgebraicNumber, int, AlgebraicNumber[]> principalPart,
            AlgebraicNumber lambda, string z)
        {
            var list = new List<Pole>();
            foreach (var root in roots)
            {
                int m = root.Multiplicity;
                var g = principalPart(root.Value, m);
                var sum = AlgebraicNumber.Zero;
                var power = AlgebraicNumber.One;
                Rational factorial = Rational.One;
                for (int k = 0; k < m; k++)
                {
                    if (k > 0) { power *= lambda; factorial *= k; }
                    sum += (1 / factorial) * (g[m - 1 - k] * power);
                }
                var exponent = lambda.IsZero ? AlgebraicNumber.Zero : lambda * root.Value;
                var pole = new Pole(root.Value, m, sum, exponent);
                list.Add(pole);
                if (Steps.IsRecording)
                {
                    var formula = m == 1
                        ? $"\\operatorname{{Res}}_{{{z}={root.Value.ToLatex()}}} f = \\lim_{{{z}\\to z_0}} ({z} - z_0) f({z})"
                        : $"\\operatorname{{Res}}_{{{z}={root.Value.ToLatex()}}} f = \\frac{{1}}{{{m - 1}!}}\\lim_{{{z}\\to z_0}}\\frac{{d^{{{m - 1}}}}}{{d{z}^{{{m - 1}}}}}\\left[({z} - z_0)^{{{m}}} f({z})\\right]";
                    Steps.AddFormula($"Pole of order {m}", $"{formula} = {ToComplexExpression(pole).ToLatex()}", "residue");
                }
            }
            return list;
        }

        private static (Expression? Re, Expression? ExpCos, Expression? ExpSin) ExponentialParts(AlgebraicNumber w)
        {
            var eu = w.RealSign == 0 ? null : Expression.Exp(w.RealExpression());
            if (w.ImaginarySign == 0)
            {
                return (eu, eu ?? Expression.Constant(Rational.One), null);
            }

            var v = w.ImaginaryExpression();
            return (eu, Transforms.Basis(eu, Expression.Cos(v)), Transforms.Basis(eu, Expression.Sin(v)));
        }

        /// <summary>Terms $(x + y\sqrt d)\cdot$basis of the real and imaginary parts of $\sum_k c_k\,e^{w_k}F_k$ (c = 1).</summary>
        private static (List<(Rational, Rational, Rational, Expression?)> Re, List<(Rational, Rational, Rational, Expression?)> Im)
            Parts(IEnumerable<Pole> poles, Expression? extra)
        {
            var re = new List<(Rational, Rational, Rational, Expression?)>();
            var im = new List<(Rational, Rational, Rational, Expression?)>();
            foreach (var p in poles)
            {
                var F = p.Factor;
                var (_, ec, es) = ExponentialParts(p.Exponent);
                var cosBasis = Transforms.Basis(extra, ec);
                re.Add((F.A, F.B, F.D, cosBasis));
                im.Add((F.C, F.E, F.D, cosBasis));
                if (es is not null)
                {
                    var sinBasis = Transforms.Basis(extra, es);
                    re.Add((-F.C, -F.E, F.D, sinBasis));
                    im.Add((F.A, F.B, F.D, sinBasis));
                }
            }
            return (Merge(re), Merge(im));
        }

        /// <summary>Adds the coefficients of equal basis expressions (exact cancellation, e.g. of conjugate residues).</summary>
        private static List<(Rational, Rational, Rational, Expression?)> Merge(List<(Rational X, Rational Y, Rational D, Expression? B)> terms)
        {
            var result = new List<(Rational X, Rational Y, Rational D, Expression? B)>();
            foreach (var t in terms)
            {
                int i = result.FindIndex(r => Equals(r.B, t.B) && (r.D == t.D || (r.Y.IsZero && t.Y.IsZero)));
                if (i < 0) { result.Add(t); continue; }
                var r0 = result[i];
                var d = r0.Y.IsZero ? t.D : r0.D;
                result[i] = (r0.X + t.X, r0.Y + t.Y, d, r0.B);
            }
            return result.Select(r => (r.X, r.Y, r.D, r.B)).ToList();
        }

        private static ComplexExpression ToComplexExpression(Pole p)
        {
            var (re, im) = Parts([p], null);
            return new ComplexExpression(Transforms.Combination(re), Transforms.Combination(im));
        }

        private static ComplexExpression ToComplexExpression(AlgebraicNumber a) => new(a.RealExpression(), a.ImaginaryExpression());

        /// <summary>Typed-variable form of the overload that takes the variable by name.</summary>
        public static IReadOnlyList<PoleResidue> Residues(Expression f, VariableExpression z)
            => SymbolIsolation.Distinct(f, z, (e, name) => Residues(e, name));

        /// <summary>
        /// All poles of $f(z) = R(z)\,e^{\lambda z}$ with their orders and exact residues (see <see cref="ResidueCalculus"/>).
        /// The coefficients of $R$ may lie in one field $\mathbb{Q}(\sqrt d, i)$ (square roots of rationals, the variable <c>i</c> as
        /// the imaginary unit); the poles may lie in it or be radicals, such as the roots of $z^3 - 2$. With letters as coefficients the result holds for general values of the letters,
        /// if <see cref="ResidueCases"/> has a single case without conditions.
        /// </summary>
        /// <exception cref="NotSupportedException">If $f$ has another form, a pole lies outside the field of the coefficients, or the poles depend on the signs of letters.</exception>
        public static IReadOnlyList<PoleResidue> Residues(Expression f, string z)
        {
            (Polynomial<Rational> Num, Polynomial<Rational> Den, Rational Lambda) parsed;
            try
            {
                parsed = Parse(f, z);
            }
            catch (NotSupportedException)
            {
                if (ParseComplexExponent(f, z) is { } turned)
                {
                    Steps.AddFormula("Function", $"f({z}) = {f.ToLatex()}");
                    return OfRationalCoefficients(turned.Num, turned.Den, turned.Lambda, z);
                }

                try
                {
                    return OtherCoefficients(f, z);
                }
                catch (NotSupportedException)
                {
                    if (RadicalPoles.TryResidues(f, z) is { } radical)
                    {
                        return radical;
                    }

                    throw;
                }
            }

            var (num, den, lambda) = parsed;
            Steps.AddFormula("Function", $"f({z}) = {f.ToLatex()}");
            return OfRationalCoefficients(num, den, AlgebraicNumber.Of(lambda), z);
        }

        // R(z) e^{(a + ib)z} with rational a, b != 0 and rational coefficients of R
        private static (Polynomial<Rational> Num, Polynomial<Rational> Den, AlgebraicNumber Lambda)? ParseComplexExponent(Expression f, string z)
        {
            var (rational, lambda, shift) = (Zero, Zero, Zero);
            try
            {
                (rational, lambda, shift) = SplitExponential(f, z);
            }
            catch (NotSupportedException)
            {
                return null;
            }

            return !lambda.IsZero && shift.IsZero && TryLinearExponent(lambda * Expression.Variable(z), z, out var a, out var b, out _)
                && !b.IsZero && RationalFunctions.TryParse(rational, z, out var num, out var den)
                ? (num, den, new AlgebraicNumber(a, Rational.Zero, b, Rational.Zero, Rational.One))
                : null;
        }

        private static List<PoleResidue> OfRationalCoefficients(Polynomial<Rational> num, Polynomial<Rational> den, AlgebraicNumber l, string z)
        {
            try
            {
                var (n0, d0, cubic) = SplitCubic(num, den, l);
                return [.. Compute(n0, d0, l, z)
                    .Select(p => new PoleResidue(ToComplexExpression(p.Location), p.Order, ToComplexExpression(p))),
                    .. cubic.Select(p => new PoleResidue(new ComplexExpression(p.Root.RealPart, p.Root.ImaginaryPart), p.Order, p.Residue))];
            }
            catch (NotSupportedException) when (l.IsZero || HasOnlyLinearAndBinomialFactors(den))
            {
                return AtRootsOf(num, den, l.A, l.C);
            }
        }

        // coefficients in Q(√d, i), or letters with the same poles for all general values
        private static IReadOnlyList<PoleResidue> OtherCoefficients(Expression f, string z)
        {
            var groups = Transforms.SplitByExponential(f, z);
            if (groups.Count == 1 && groups[0].Kappa.Tidy() is ConstantExpression { Value: var lambda }
                && AlgebraicRationalFunction.TryParse(groups[0].Part, z) is { } r)
            {
                Steps.AddFormula("Function", $"f({z}) = {f.ToLatex()}");
                AlgebraicNumber[] num = [.. r.Num.Coefficients], den = [.. r.Den.Coefficients];
                try
                {
                    return [.. Compute(r.Roots(), (root, m) => AlgebraicRoots.PrincipalPart(num, den, root, m), AlgebraicNumber.Of(lambda), z)
                        .Select(p => new PoleResidue(ToComplexExpression(p.Location), p.Order, ToComplexExpression(p)))];
                }
                catch (Exception e) when (e is InvalidOperationException or NotSupportedException)
                {
                    if (AtSquareRoots(f, z) is { } roots)
                    {
                        return roots;
                    }

                    if (e is NotSupportedException)
                    {
                        throw;
                    }

                    throw new NotSupportedException("The exponential factor and a pole need two different square roots.", e);
                }
            }

            // square roots of numbers would be read as independent letters by the case analysis, and i as a real one
            var letters = f.GetSymbols().Select(s => new VariableExpression(s)).DistinctBy(v => v.Name).ToList();
            var x = letters.FirstOrDefault(v => v.Name == z);
            if (x is null || letters.Count == 1 || letters.Any(v => v.Name == "i") || HasNumericRoot(f))
            {
                throw new NotSupportedException("The function must be R(z) or R(z)·exp(λz) with a rational function R whose coefficients lie in one field Q(√d, i) "
                    + "or are real letters, and a rational λ.");
            }

            var cases = ResidueCases(f, x);
            if (cases is [var only] && only.Requirements.All(q => q.Condition.Simplify() is Condition.Constant { Value: true } or Condition.Relation { Kind: RelationKind.NotEqual }))
            {
                return only.Value;
            }

            throw new NotSupportedException("The poles depend on the signs of the parameters: use ResidueCases, or declare the signs. Cases: "
                + string.Join("; ", cases.Select(c => string.Join(", ", c.Requirements.Select(q => q.Condition)))));

            // poles that are square roots outside the field of the coefficients, without letters: found by the case analysis
            static IReadOnlyList<PoleResidue>? AtSquareRoots(Expression f, string z)
            {
                var symbols = f.GetSymbols().Select(s => new VariableExpression(s)).DistinctBy(v => v.Name).ToList();
                if (symbols is not [var variable] || variable.Name != z)
                {
                    return null;
                }

                try
                {
                    return ResidueCases(f, variable) is [var only]
                           && only.Requirements.All(q => q.Condition.Simplify() is Condition.Constant { Value: true } or Condition.Relation { Kind: RelationKind.NotEqual })
                           && only.Value.All(p => SquareRootsOnly(p.Location.Real) && SquareRootsOnly(p.Location.Imaginary))
                        ? only.Value
                        : null;
                }
                catch (Exception e) when (e is InvalidOperationException or NotSupportedException)
                {
                    return null;
                }
            }

            static bool SquareRootsOnly(Expression e)
                => (e is not PowerExpression { Right: ConstantExpression { Value: { IsInteger: false } k } } || k == new Rational(1, 2))
                   && e.GetChildren().All(SquareRootsOnly);

            static bool HasNumericRoot(Expression e) => e switch
            {
                FunctionExpression { FunctionName: KnownFunctions.Sqrt } g when g.Argument.GetVariables().IsEmpty => true,
                PowerExpression { Right: ConstantExpression { Value.IsInteger: false } } p when p.Left.GetVariables().IsEmpty => true,
                _ => e.GetChildren().Any(HasNumericRoot),
            };
        }

        /// <summary>Typed-variable form of the overload that takes the variable by name.</summary>
        public static IReadOnlyList<PoleResidue> Residues(Expression f, VariableExpression z, ComplexOf<Rational> center, Rational radius)
            => SymbolIsolation.Distinct(f, z, (e, name) => Residues(e, name, center, radius));

        /// <summary>
        /// The poles of $f = g/h$ with $|z - c| \lt r$, their orders and exact residues, nearest first; $g$ is entire elementary
        /// (polynomials, $\exp$, $\sin$, $\cos$, $\sinh$, $\cosh$) and $h$ a product of powers of polynomials with roots in
        /// quadratic fields, of $\sin$, $\cos$, $\sinh$, $\cosh$ of $az+b$ ($a \ne 0$ rational, $b = p + q\pi$), of $s\,e^{az+b} + t$ ($s$, $t \ne 0$ rational, such as $2e^z - 4$)
        /// and of exponentials ($\tan$, $\cot$ and the like count as quotients). Removable singularities are left out. Poles up to
        /// order 8 are also computed off the real axis. There a numerator with unknown zeros (a sum such as $e^z + z$) is
        /// differentiated and evaluated at the denominator zero, which lowers the order of the pole by the order of its own zero:
        /// a value counts as zero if it simplifies to zero and as nonzero if it differs from zero at 50 digits; if neither can
        /// be shown the list is refused.
        /// </summary>
        /// <exception cref="ArgumentException">If a singularity lies on the circle.</exception>
        /// <exception cref="NotSupportedException">If the singularities cannot be located or a residue cannot be computed exactly.</exception>
        public static IReadOnlyList<PoleResidue> Residues(Expression f, string z, ComplexOf<Rational> center, Rational radius)
        {
            ArgumentNullException.ThrowIfNull(f);
            return radius.IsPositive ? ElementaryQuotient.Parse(f, z).Inside(center, radius)
                : throw new ArgumentOutOfRangeException(nameof(radius), "The radius must be positive.");
        }

        /// <summary>Typed-variable form of the overload that takes the variable by name.</summary>
        public static ComplexOf<Rational> Residue(Expression f, VariableExpression z, ComplexOf<Rational> point)
            => SymbolIsolation.Distinct(f, z, (e, name) => Residue(e, name, point));

        /// <summary>
        /// Exact residue of a rational function $f = P/Q$ (rational coefficients) at a point $z_0 = a + ib$ with rational $a, b$ (0 if $z_0$ is not a pole).
        /// </summary>
        /// <exception cref="NotSupportedException">If $f$ is not a rational function with rational coefficients.</exception>
        public static ComplexOf<Rational> Residue(Expression f, string z, ComplexOf<Rational> point)
        {
            var (num, den, lambda) = Parse(f, z);
            if (!lambda.IsZero)
            {
                throw new NotSupportedException("Use Residues for functions with an exponential factor (their residues are not in Q(i)).");
            }

            var z0 = new AlgebraicNumber(point.Re, Rational.Zero, point.Im, Rational.Zero, Rational.One);
            int m = 0;
            var d = den;
            while (d.Degree >= 0 && AlgebraicRoots.Evaluate(d, z0).IsZero && !d.IsZero) { m++; d = d.Derivative(); }
            if (m == 0)
            {
                Steps.Add("The point is not a pole: the function is analytic there and the residue is 0");
                return ComplexOf<Rational>.Zero;
            }
            var g = AlgebraicRoots.PrincipalPart(num, den, z0, m);
            var r = g[m - 1];
            if (Steps.IsRecording)
            {
                Steps.AddFormula($"Pole of order {m}: coefficient of (z - z_0)^{{{m - 1}}} in the Taylor expansion of (z - z_0)^{{{m}}} f(z)",
                    $"\\operatorname{{Res}}_{{{z}={z0.ToLatex()}}} f = {r.ToLatex()}", "residue");
            }

            return new ComplexOf<Rational>(r.A, r.C);
        }

        /// <summary>Typed-variable form of the overload that takes the variable by name.</summary>
        public static ComplexExpression ContourIntegral(Expression f, VariableExpression z, ComplexOf<Rational> center, Rational radius)
            => SymbolIsolation.Distinct(f, z, (e, name) => ContourIntegral(e, name, center, radius));

        /// <summary>
        /// $\oint_{|z - c| = r} f(z)\,dz = 2\pi i \sum_{|z_k - c| \lt r}\operatorname{Res}_{z_k} f$ (counter-clockwise) for
        /// $f = R(z)e^{\lambda z}$; which poles lie inside the circle is decided exactly. For an irreducible factor without simple roots
        /// the residues are summed over all roots when all lie inside, and taken at the single roots $\operatorname{RootOf}(g, k)$ inside when the circle separates them.
        /// </summary>
        /// <para>Other quotients $g/h$ of entire elementary functions (see <see cref="Residues(Expression, string, ComplexOf{Rational}, Rational)"/>)
        /// are summed over the poles inside.</para>
        /// <exception cref="ArgumentException">If a pole lies on the circle.</exception>
        /// <exception cref="NotSupportedException">If the singularities cannot be located or a residue cannot be computed exactly.</exception>
        public static ComplexExpression ContourIntegral(Expression f, string z, ComplexOf<Rational> center, Rational radius)
        {
            if (!radius.IsPositive)
            {
                throw new ArgumentOutOfRangeException(nameof(radius), "The radius must be positive.");
            }

            Steps.AddFormula("Residue theorem", $"\\oint_{{|{z} - c| = r}} f\\,d{z} = 2\\pi i \\sum_{{|z_k - c| \\lt r}} \\operatorname{{Res}}_{{z_k}} f");
            (Polynomial<Rational> Num, Polynomial<Rational> Den, Rational Lambda) parsed;
            try
            {
                parsed = Parse(f, z);
            }
            catch (NotSupportedException)
            {
                var poles = ElementaryQuotient.Parse(f, z).Inside(center, radius);
                Expression realSum = Zero, imaginarySum = Zero;
                foreach (var p in poles)
                {
                    realSum += p.Residue.Real;
                    imaginarySum += p.Residue.Imaginary;
                }

                return new ComplexExpression((-2 * Expression.Pi * imaginarySum).Tidy(), (2 * Expression.Pi * realSum).Tidy());
            }

            var (num, den, lambda) = parsed;
            var c = new AlgebraicNumber(center.Re, Rational.Zero, center.Im, Rational.Zero, Rational.One);
            var inside = new List<Pole>();
            var l = AlgebraicNumber.Of(lambda);
            var (rootSum, rootSumIm, restNum, restDen) = WholeFactors(num, den, lambda, center, radius);
            // 2πi (S + iT) = -2πT + 2πi S
            if (restNum.IsZero && !(rootSum.IsZero && rootSumIm.IsZero))
            {
                return new ComplexExpression((-2 * Expression.Pi * rootSumIm).Tidy(), (2 * Expression.Pi * rootSum).Tidy());
            }

            (num, den) = (restNum, restDen);
            var (n0, d0, cubic) = SplitCubic(num, den, l);
            var cubicInside = cubic.Where(p => InsideCircle(p, center, radius)).ToList();
            foreach (var p in Compute(n0, d0, l, z))
            {
                var dist = (p.Location - c).AbsSquared;   // real: x + y√d
                int sign = AlgebraicNumber.SurdSign(dist.A - radius * radius, dist.B, dist.D);
                if (sign == 0)
                {
                    throw new ArgumentException($"The pole {p.Location.ToLatex()} lies on the circle.");
                }

                if (sign < 0)
                {
                    inside.Add(p);
                }
            }
            Steps.Add(inside.Count + cubicInside.Count == 0 ? "No pole lies inside the circle: the integral is 0 (Cauchy's integral theorem)"
                : $"{inside.Count + cubicInside.Count} pole(s) inside the circle: "
                  + string.Join(", ", inside.Select(p => p.Location.ToLatex()).Concat(cubicInside.Select(p => p.Root.Value.ToLatex()))));
            var (re, im) = Parts(inside, Expression.Pi);
            // 2πi (Re + i Im) = -2π Im + i 2π Re
            var result = new ComplexExpression(Transforms.Combination(Scale(im, -2)), Transforms.Combination(Scale(re, 2)));
            if (cubicInside.Count > 0)
            {
                var sumRe = cubicInside.Select(p => p.Residue.Real).Aggregate((a, b) => a + b);
                var sumIm = cubicInside.Select(p => p.Residue.Imaginary).Aggregate((a, b) => a + b);
                var twoPi = Expression.Constant(new Rational(2)) * Expression.Pi;
                result = new ComplexExpression((result.Real - twoPi * sumIm).Tidy(), (result.Imaginary + twoPi * sumRe).Tidy());
            }
            if (!rootSum.IsZero || !rootSumIm.IsZero)
            {
                result = new ComplexExpression((result.Real - 2 * Expression.Pi * rootSumIm).Tidy(), (result.Imaginary + 2 * Expression.Pi * rootSum).Tidy());
            }

            Steps.AddFormula("Result", $"\\oint f\\,d{z} = {result.ToLatex()}");
            return result;
        }

        /// <summary>
        /// $|\rho - c| \lt r$ for a root of an irreducible cubic, decided from approximations of increasing accuracy; if the distance
        /// stays within the rounding margin up to 240 digits the decision is refused.
        /// </summary>
        private static bool InsideCircle(CubicPole pole, ComplexOf<Rational> center, Rational radius)
        {
            for (int digits = 30; digits <= 240; digits *= 2)
            {
                var z = digits == 30 ? pole.Root.Approximation : CubicFormula.Roots(pole.Cubic, digits)[pole.Index].Approximation;
                var d = Dist(z, center) - radius * radius;
                var margin = new Rational(System.Numerics.BigInteger.One, System.Numerics.BigInteger.Pow(10, digits - 6)) * (1 + Rational.Abs(radius) + Dist(center, ComplexOf<Rational>.Zero));
                if (Rational.Abs(d) > margin)
                {
                    return d.IsNegative;
                }
            }
            throw new ArgumentException($"Cannot decide whether the pole {pole.Root.Value.ToLatex()} lies inside the circle (it is too close to it).");
        }

        private static Rational Dist(ComplexOf<Rational> x, ComplexOf<Rational> y)
        {
            var d = x - y;
            return d.Re * d.Re + d.Im * d.Im;
        }

        private static IEnumerable<(Rational, Rational, Rational, Expression?)> Scale(List<(Rational X, Rational Y, Rational D, Expression? B)> terms, Rational k)
            => terms.Select(t => (k * t.X, k * t.Y, t.D, t.B));

        /// <summary>Typed-variable form of the overload that takes the variable by name.</summary>
        public static Expression RealIntegral(Expression f, VariableExpression x)
            => SymbolIsolation.Run(f, x, (e__, n__) => RealIntegral(e__, n__));

        /// <summary>
        /// $\int_{-\infty}^{\infty} R(x)\,dx = 2\pi i\sum_{\operatorname{Im} z_k \gt 0}\operatorname{Res}_{z_k} R$ for a rational function with
        /// $\deg Q \ge \deg P + 2$ and no real poles (the integral over the large half circle vanishes). An irreducible factor without simple
        /// roots, such as $x^4 + 2$, gives a <see cref="AxiomSharp.Core.Solving.RootSumExpression"/>. Parameters: <see cref="RealIntegralCases"/>.
        /// </summary>
        /// <exception cref="ArgumentException">If the integral diverges (degree condition or real poles).</exception>
        public static Expression RealIntegral(Expression f, string x)
        {
            var (num, den, lambda) = Parse(f, x);
            if (!lambda.IsZero)
            {
                throw new NotSupportedException("Use FourierIntegral for R(x)·e^{iax}; a real exponential makes the integral diverge.");
            }

            if (num.IsZero)
            {
                return Zero;
            }

            if (den.Degree < num.Degree + 2)
            {
                throw new ArgumentException("The integral diverges: the degree of the denominator must exceed that of the numerator by at least 2.");
            }

            return HalfPlane(num, den, AlgebraicNumber.Zero, x, upper: true, "\\int_{-\\infty}^{\\infty} R(x)\\,dx = 2\\pi i \\sum_{\\operatorname{Im} z_k \\gt 0} \\operatorname{Res}_{z_k} R").Real;
        }

        /// <summary>Typed-variable form of the overload that takes the variable by name.</summary>
        public static ComplexExpression FourierIntegral(Expression f, VariableExpression x, Rational frequency)
            => SymbolIsolation.Distinct(f, x, (e, name) => FourierIntegral(e, name, frequency));

        /// <summary>
        /// $\int_{-\infty}^{\infty} R(x)\,e^{iax}\,dx$ for a rational $R$ with $\deg Q \ge \deg P + 1$, no real poles and $a \ne 0$
        /// (Jordan's lemma): $2\pi i\sum_{\operatorname{Im} z_k \gt 0}\operatorname{Res}(R e^{iaz})$ for $a \gt 0$ and
        /// $-2\pi i\sum_{\operatorname{Im} z_k \lt 0}$ for $a \lt 0$. The real part is $\int R\cos ax\,dx$, the imaginary part $\int R\sin ax\,dx$.
        /// </summary>
        public static ComplexExpression FourierIntegral(Expression f, string x, Rational frequency)
        {
            var (num, den, lambda) = Parse(f, x);
            if (!lambda.IsZero)
            {
                throw new NotSupportedException("R(x) must be a rational function.");
            }

            if (frequency.IsZero)
            {
                return ComplexExpression.FromReal(RealIntegral(f, x));
            }

            if (num.IsZero)
            {
                return ComplexExpression.FromReal(Zero);
            }

            if (den.Degree < num.Degree + 1)
            {
                throw new ArgumentException("The integral diverges: the degree of the denominator must exceed that of the numerator.");
            }

            var ia = new AlgebraicNumber(Rational.Zero, Rational.Zero, frequency, Rational.Zero, Rational.One);
            return HalfPlane(num, den, ia, x, upper: frequency.IsPositive,
                frequency.IsPositive
                    ? "\\int_{-\\infty}^{\\infty} R(x)e^{iax}\\,dx = 2\\pi i \\sum_{\\operatorname{Im} z_k \\gt 0} \\operatorname{Res}_{z_k}\\left(R(z)e^{iaz}\\right)"
                    : "\\int_{-\\infty}^{\\infty} R(x)e^{iax}\\,dx = -2\\pi i \\sum_{\\operatorname{Im} z_k \\lt 0} \\operatorname{Res}_{z_k}\\left(R(z)e^{iaz}\\right)");
        }

        private static ComplexExpression HalfPlane(Polynomial<Rational> num, Polynomial<Rational> den, AlgebraicNumber lambda, string x, bool upper, string theorem)
        {
            (num, den) = RationalFunctions.Reduce(num, den);
            if (theorem.Length > 0)
            {
                Steps.AddFormula("Residue theorem", theorem);
            }
            // factors without simple roots: the sum over the half-plane becomes a sum over all roots
            var (sumRe, sumIm) = (Zero, Zero);
            (Polynomial<Rational> Num, Polynomial<Rational> Den, List<Transforms.CubicPart> Cubics)? probe;
            using (Steps.Suppress())    // only a probe: the factorisation is reported with the roots
            {
                probe = Transforms.SplitCubicFactors(num.DivRem(den).Remainder, den, higher: true);
            }

            if (probe is { } split && split.Cubics.Any(p => p.IsRootSum))
            {
                if (split.Cubics.Any(p => HalfPlaneSums.HasRealRoot(p.Factor)))
                {
                    throw new ArgumentException("The integrand has a pole on the real axis (a real root of an irreducible factor); the integral diverges.");
                }

                foreach (var part in split.Cubics)
                {
                    var (r, i) = HalfPlaneSums.Integral(part, Expression.Constant(Rational.Abs(lambda.C)));
                    (sumRe, sumIm) = (sumRe + r, upper ? sumIm + i : sumIm - i);
                }
                Steps.AddFormula("Roots without a simple closed form: sum over all roots with $i\\operatorname{sgn}(\\operatorname{Im}\\alpha) = -\\sqrt{-\\alpha^2}/\\alpha$", sumRe.Tidy().ToLatex(), "residue theorem");
                if (split.Num.IsZero)
                {
                    return new ComplexExpression(sumRe.Tidy(), sumIm.Tidy());
                }

                (num, den) = (split.Num, split.Den);
            }
            var (n0, d0, cubic) = SplitCubic(num, den, lambda);
            // an irreducible cubic factor always has a real root
            if (cubic.Count > 0)
            {
                throw new ArgumentException("The integrand has a pole on the real axis (a real root of an irreducible cubic factor); the integral diverges.");
            }

            var poles = Compute(n0, d0, lambda, x);
            if (poles.Any(p => p.Location.ImaginarySign == 0))
            {
                throw new ArgumentException("The integrand has a pole on the real axis; the integral diverges.");
            }

            var chosen = poles.Where(p => p.Location.ImaginarySign == (upper ? 1 : -1)).ToList();
            Steps.Add($"Poles in the {(upper ? "upper" : "lower")} half-plane: " + string.Join(", ", chosen.Select(p => $"${p.Location.ToLatex()}$")));
            var (re, im) = Parts(chosen, Expression.Pi);
            int k = upper ? 1 : -1;
            var result = new ComplexExpression(Transforms.Combination(Scale(im, -2 * k)), Transforms.Combination(Scale(re, 2 * k)));
            if (!sumRe.IsZero || !sumIm.IsZero)
            {
                result = new ComplexExpression((result.Real + sumRe).Tidy(), (result.Imaginary + sumIm).Tidy());
            }

            Steps.AddFormula("Result", $"\\int_{{-\\infty}}^{{\\infty}} = {result.ToLatex()}");
            return result;
        }
    }
}
