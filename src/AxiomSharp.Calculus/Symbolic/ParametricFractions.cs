using AxiomSharp.AlgebraicStructures;
using AxiomSharp.Core.Algebra;

namespace AxiomSharp.Calculus;

using Poly = MultivariatePolynomial<Rational>;

/// <summary>
/// Partial fractions of a rational function $F(s)$ whose coefficients contain parameters. The denominator is factored over $\mathbb Q$ in $s$ and the
/// parameters, $F = P(s) + \sum_i \sum_l \frac{A_{il}(s)}{f_i(s)^l}$ with $\deg A_{il} \lt \deg f_i$, and the terms are translated one by one. Factors
/// with parameters must have degree 1 or 2 (cubics are split by their real roots first); an open sign of a discriminant gives one case per sign.
/// </summary>
internal sealed class ParametricFractions : ParameterField
{
    /// <summary>One term: $A / f^l$.</summary>
    /// <param name="Power">The exponent $l$.</param>
    /// <param name="A">Coefficients of the numerator, lowest first.</param>
    /// <param name="Factor">The coefficients of $f$, if they are rational numbers (with leading coefficient 1).</param>
    /// <param name="Half">The root of a linear $f$, or the mean $h$ of both roots.</param>
    /// <param name="Sign">For a quadratic $f = (s-h)^2 - \delta$ the sign of $\delta$ in this case.</param>
    /// <param name="Width">$\sqrt{|\delta|}$.</param>
    /// <param name="Constant">$f(0)$.</param>
    public sealed record Term(int Power, Expression[] A, Polynomial<Rational>? Factor, Expression Half, int Sign, Expression Width, Expression Constant)
    {
        /// <summary>Degree of $f$.</summary>
        public int Degree { get; init; }
        /// <summary>The exponent of $f$ in the denominator.</summary>
        public int Multiplicity { get; init; }
        /// <summary>For a factor of degree 5 and above with parameters: the coefficients of the monic $f$, lowest first; its roots are summed over.</summary>
        public Expression[]? Monic { get; init; }
        /// <summary>$\delta$.</summary>
        public Expression Delta => Sign switch { > 0 => (Width * Width).Tidy(), < 0 => (-(Width * Width)).Tidy(), _ => Zero };
        /// <summary>$A = B(s - h) + C$: the coefficient $C$.</summary>
        public Expression Centered => (A[0] + A[1] * Half).Tidy();
    }

    private sealed record Part(Poly Factor, int Multiplicity, Ratio[] Monic, Ratio[][] Digits);

    private ParametricFractions(Expression f, string s) : base(s, f)
    {
        Collect(f);
        Close();
    }

    /// <summary>
    /// The sum of the translated terms in every case, or <c>null</c> if a factor of the denominator is not supported. <paramref name="polynomial"/>
    /// translates the coefficient of $s^k$ in the polynomial part (<c>null</c>: not allowed). With <paramref name="divided"/> the
    /// fractions are those of $F(s)/s$.
    /// </summary>
    public static ParameterCases<T>? Translate<T>(Expression f, string s, Func<Expression, int, T>? polynomial, Func<Term, T?> term, Func<T, T, T> add, T zero,
        Func<T, Func<Expression, Expression>, T> map, bool divided = false) where T : class
    {
        List<ParameterCase<T>>? found;
        List<(string, Expression)> log = [];
        using (Steps.Suppress())
        {
            var g = f.Substitute(s, Expression.Variable(Lambda));
            if (divided)
            {
                g = g / Expression.Variable(Lambda);
            }

            try { found = new ParametricFractions(g, s).Run(g, s, polynomial, term, add, zero, divided, log); }
            catch (Exception e) when (e is NotSupportedException or ArithmeticException) { found = null; }
        }
        if (found is null && (Cubes(f, s, polynomial, term, add, zero, map, divided) ?? Quartics(f, s, polynomial, term, add, zero, map, divided)
            ?? Binomials(f, s, polynomial, term, add, zero, map, divided) ?? Trinomials(f, s, polynomial, term, add, zero, map, divided)) is { } split)
        {
            return split;
        }

        if (found is null)
        {
            // last resort: factors of degree 5 and above as sums over their roots, while their roots are simple
            log.Clear();
            using (Steps.Suppress())
            {
                var g = f.Substitute(s, Expression.Variable(Lambda));
                if (divided)
                {
                    g = g / Expression.Variable(Lambda);
                }

                try { found = new ParametricFractions(g, s).Run(g, s, polynomial, term, add, zero, divided, log, rootSums: true); }
                catch (Exception e) when (e is NotSupportedException or ArithmeticException) { found = null; }
            }
            if (found is null)
            {
                return null;
            }
        }
        foreach (var (title, e) in log)
        {
            Steps.Add(title, e, "partial fractions");
        }

        return new(found, map);
    }

    /// <summary>
    /// A cubic factor $s^3 + bs^2 + cs + d$ with parameters splits with its real roots. With $s = t - \frac b3$ it is $t^3 + Pt + Q$ and $\Delta = -4P^3 - 27Q^2$.
    /// $\Delta \gt 0$: three real roots $t_k = 2\sqrt{-P/3}\cos\left(\frac13\arccos\left(\frac{3Q}{2P}\sqrt{-3/P}\right) - \frac{2\pi k}{3}\right)$.
    /// $\Delta \lt 0$: one real root $\rho$ ($-2\sqrt{P/3}\sinh\left(\frac13\operatorname{arsinh}\left(\frac{3Q}{2P}\sqrt{3/P}\right)\right)$ for $P \gt 0$,
    /// $-2\operatorname{sgn}Q\sqrt{-P/3}\cosh\left(\frac13\operatorname{arcosh}\left(\frac{3|Q|}{-2P}\sqrt{-3/P}\right)\right)$ for $P \lt 0$) and the complex pair
    /// $(s - \alpha)^2 + \beta^2$ with $\alpha = -\frac{b + \rho}{2}$, $\beta^2 = c + b\rho + \rho^2 - \alpha^2$. The roots enter as new parameters with known signs and
    /// are replaced by these formulas afterwards; $s^3 + c$ uses $\rho = \sqrt[3]{|c|}$ directly.
    /// </summary>
    private static ParameterCases<T>? Cubes<T>(Expression f, string s, Func<Expression, int, T>? polynomial, Func<Term, T?> term, Func<T, T, T> add, T zero,
        Func<T, Func<Expression, Expression>, T> map, bool divided) where T : class
    {
        (Expression Factor, Expression B, Expression C, Expression D, int Multiplicity)? cubic;
        var g = f.Substitute(s, Expression.Variable(Lambda));
        try { cubic = new ParametricFractions(g, s).CubicFactor(g); }
        catch (Exception e) when (e is NotSupportedException or ArithmeticException) { return null; }
        if (cubic is not var (factor, b, c, d, m))
        {
            return null;
        }

        var x = Expression.Variable(s);
        var scope = new SymbolScope();
        var cases = new List<ParameterCase<T>>();
        Expression Lead(Expression p) => p.Differentiate(Lambda).Differentiate(Lambda).Differentiate(Lambda).Simplify() / 6;
        Requirement Sign(Expression e, RelationKind kind, string why) => new(new Condition.Relation(e.Tidy(), kind, Zero), why);
        bool Add(Expression split, Requirement[] own, params (VariableExpression Symbol, Expression Value)[] roots)
        {
            var replaced = (f * Expression.Pow(factor.Substitute(Lambda, x) / (Lead(factor) * split), m)).Tidy();
            if (Translate(replaced, s, polynomial, term, add, zero, map, divided) is not { } sub)
            {
                return false;
            }

            var names = roots.Select(r => r.Symbol.Name).ToHashSet();
            Expression Back(Expression e) => roots.Aggregate(e, (h, r) => h.Substitute(r.Symbol.Name, r.Value)).Tidy();
            foreach (var k in sub.Map(Back))
            {
                cases.Add(k with { Requirements = [.. k.Requirements.Where(q => q.Condition.Simplify() is not Condition.Constant { Value: true }), .. own] });
            }

            return true;
        }

        if (b.IsZero && c.IsZero)
        {
            var rho = scope.Variable(Fresh("ϱ"), Domain.PositiveReals);
            foreach (int sigma in new[] { 1, -1 })
            {
                Expression r = sigma * rho;
                var root = Expression.Pow((sigma * d).Tidy(), Expression.Constant(new Rational(1, 3)));
                if (!Add((x + r) * (x * x - r * x + rho * rho), [Sign(d, sigma > 0 ? RelationKind.Greater : RelationKind.Less, "sign of the cubic factor")], (rho, root)))
                {
                    return null;
                }
            }
            return new(cases, map);
        }

        var shift = (b / 3).Tidy();
        var P = (c - b * b / 3).Tidy();
        var Q = (2 * b * b * b / 27 - b * c / 3 + d).Tidy();
        var delta = (-4 * P * P * P - 27 * Q * Q).Tidy();
        // three real roots
        {
            var (r1, r2, r3) = (scope.Variable(Fresh("ϱ₁"), Domain.Reals), scope.Variable(Fresh("ϱ₂"), Domain.Reals), scope.Variable(Fresh("ϱ₃"), Domain.Reals));
            var angle = Expression.Acos(3 * Q / (2 * P) * Expression.Sqrt(-3 / P)) / 3;
            Expression Root(int k) => (2 * Expression.Sqrt(-P / 3) * Expression.Cos(angle - Expression.Constant(new Rational(2 * k, 3)) * Expression.Pi) - shift).Tidy();
            if (!Add((x - r1) * (x - r2) * (x - r3), [Sign(delta, RelationKind.Greater, "discriminant of the cubic factor")], (r1, Root(0)), (r2, Root(1)), (r3, Root(2))))
            {
                return null;
            }
        }
        // one real root and a complex pair
        var (rho1, alpha, beta) = (scope.Variable(Fresh("ϱ"), Domain.Reals), scope.Variable(Fresh("α"), Domain.Reals), scope.Variable(Fresh("β"), Domain.PositiveReals));
        var split1 = (x - rho1) * ((x - alpha) * (x - alpha) + beta * beta);
        Expression Arsinh(Expression z) => Expression.Ln(z + Expression.Sqrt(z * z + 1));
        Expression Arcosh(Expression z) => Expression.Ln(z + Expression.Sqrt(z * z - 1));
        var reals = new (Expression Root, Requirement[] Own)[]
        {
            (-2 * Expression.Sqrt(P / 3) * Expression.Sinh(Arsinh(3 * Q / (2 * P) * Expression.Sqrt(3 / P)) / 3), [Sign(P, RelationKind.Greater, "sign of P")]),
            (-2 * Expression.Sqrt(-P / 3) * Expression.Cosh(Arcosh(3 * Q / (-2 * P) * Expression.Sqrt(-3 / P)) / 3), [Sign(P, RelationKind.Less, "sign of P"), Sign(Q, RelationKind.Greater, "sign of Q")]),
            (2 * Expression.Sqrt(-P / 3) * Expression.Cosh(Arcosh(-3 * Q / (-2 * P) * Expression.Sqrt(-3 / P)) / 3), [Sign(P, RelationKind.Less, "sign of P"), Sign(Q, RelationKind.Less, "sign of Q")]),
        };
        foreach (var (t, own) in reals)
        {
            var rho = (t - shift).Tidy();
            var a = (-(b + rho) / 2).Tidy();
            var w = Expression.Sqrt((c + b * rho + rho * rho - a * a).Tidy());
            if (!Add(split1, [Sign(delta, RelationKind.Less, "discriminant of the cubic factor"), .. own], (rho1, rho), (alpha, a), (beta, w)))
            {
                return null;
            }
        }
        return new(cases, map);
    }

    /// <summary>
    /// A biquadratic factor $s^4 + ps^2 + q$ with parameters splits into two quadratics. With $\Delta = p^2 - 4q$:
    /// $\Delta \gt 0$ gives $(s^2 - u_1)(s^2 - u_2)$ with $u_{1,2} = \frac{-p \pm \sqrt\Delta}{2}$ (each quadratic then by its own sign);
    /// $\Delta \lt 0$ forces $q \gt 0$ and $2\sqrt q \gt p$, so $s^4 + ps^2 + q = (s^2 + \sqrt q)^2 - (2\sqrt q - p)s^2 = (s^2 - ks + r)(s^2 + ks + r)$ with
    /// $r = \sqrt q$, $k = \sqrt{2r - p}$. $\Delta = 0$ needs the values inserted first.
    /// </summary>
    /// <summary>
    /// A binomial factor $s^n + c$ ($n \ge 5$) with parameters splits by the sign of $c$. With $\varrho = \sqrt[n]{|c|}$ its roots are $\varrho e^{i\theta}$,
    /// $\theta = \frac{(2k+1)\pi}{n}$ for $c \gt 0$ and $\theta = \frac{2k\pi}{n}$ for $c \lt 0$; conjugate roots give real quadratics
    /// $(s - \varrho\cos\theta)^2 + \varrho^2\sin^2\theta$, the real roots $\pm\varrho$ linear factors.
    /// </summary>
    private static ParameterCases<T>? Binomials<T>(Expression f, string s, Func<Expression, int, T>? polynomial, Func<Term, T?> term, Func<T, T, T> add, T zero,
        Func<T, Func<Expression, Expression>, T> map, bool divided) where T : class
    {
        (Expression Factor, Expression C, int N, int Multiplicity)? binomial;
        var g = f.Substitute(s, Expression.Variable(Lambda));
        try { binomial = new ParametricFractions(g, s).BinomialFactor(g); }
        catch (Exception e) when (e is NotSupportedException or ArithmeticException) { return null; }
        if (binomial is not var (factor, c, n, m))
        {
            return null;
        }

        var x = Expression.Variable(s);
        var cases = new List<ParameterCase<T>>();
        var lead = factor;
        for (int i = 0; i < n; i++)
        {
            lead = lead.Differentiate(Lambda);
        }

        lead = (lead.Simplify() / Enumerable.Range(1, n).Aggregate(Expression.Constant(1), (p, i) => p * i)).Tidy();
        foreach (int sigma in new[] { 1, -1 })
        {
            var scope = new SymbolScope();
            var rho = scope.Variable(Fresh("ϱ"), Domain.PositiveReals);
            Expression split = Expression.Constant(1);
            var rootValue = Expression.Pow((sigma * c).Tidy(), Expression.Constant(new Rational(1, n)));
            var roots = new List<(VariableExpression Symbol, Expression Value)> { (rho, rootValue) };
            for (int k = 0; k < n; k++)
            {
                var theta = sigma > 0 ? new Rational(2 * k + 1, n) : new Rational(2 * k, n);
                if (theta > 1)
                {
                    break;
                }

                if (theta == 0) { split *= x - rho; continue; }
                if (theta == 1) { split *= x + rho; continue; }
                var (cos, sin) = (scope.Variable(Fresh("κ" + k), Domain.Reals), scope.Variable(Fresh("ω" + k), Domain.PositiveReals));
                split *= Expression.Pow(x - cos, 2) + sin;
                var angle = Expression.Constant(theta) * Expression.Pi;
                roots.Add((cos, rootValue * Expression.Cos(angle)));
                roots.Add((sin, Expression.Pow(rootValue * Expression.Sin(angle), 2)));
            }
            var replaced = (f * Expression.Pow(factor.Substitute(Lambda, x) / (lead * split), m)).Tidy();
            if (Translate(replaced, s, polynomial, term, add, zero, map, divided) is not { } sub)
            {
                return null;
            }

            Expression Back(Expression e) => roots.Aggregate(e, (h, r) => h.Substitute(r.Symbol.Name, r.Value)).Tidy();
            var own = new Requirement(new Condition.Relation(c.Tidy(), sigma > 0 ? RelationKind.Greater : RelationKind.Less, Zero), "sign of the binomial factor");
            foreach (var k in sub.Map(Back))
            {
                cases.Add(k with { Requirements = [.. k.Requirements.Where(q => q.Condition.Simplify() is not Condition.Constant { Value: true }), own] });
            }
        }
        return new(cases, map);
    }

    /// <summary>
    /// A trinomial factor $s^{2m} + ps^m + q$ ($m \ge 3$) with parameters is quadratic in $u = s^m$ and splits by $\Delta = p^2 - 4q$.
    /// $\Delta \gt 0$: $(s^m - r_1)(s^m - r_2)$ with $r_{1,2} = \frac{-p \pm \sqrt\Delta}{2}$, two binomials. $\Delta \lt 0$: $u = \sqrt q\,e^{\pm i\varphi}$ with
    /// $\cos\varphi = -\frac{p}{2\sqrt q}$, so the roots are $\varrho e^{\pm i\theta_k}$ with $\varrho = \sqrt[2m]{q}$ and $\theta_k = \frac{\varphi + 2k\pi}{m}$, $k = 0, \dots, m - 1$:
    /// $m$ real quadratics $(s - \varrho\cos\theta_k)^2 + \varrho^2\sin^2\theta_k$.
    /// </summary>
    private static ParameterCases<T>? Trinomials<T>(Expression f, string s, Func<Expression, int, T>? polynomial, Func<Term, T?> term, Func<T, T, T> add, T zero,
        Func<T, Func<Expression, Expression>, T> map, bool divided) where T : class
    {
        (Expression Factor, Expression P, Expression Q, int M, int Multiplicity)? trinomial;
        var g = f.Substitute(s, Expression.Variable(Lambda));
        try { trinomial = new ParametricFractions(g, s).TrinomialFactor(g); }
        catch (Exception e) when (e is NotSupportedException or ArithmeticException) { return null; }
        if (trinomial is not var (factor, p, q, m, mult))
        {
            return null;
        }

        var x = Expression.Variable(s);
        var cases = new List<ParameterCase<T>>();
        var lead = factor;
        for (int i = 0; i < 2 * m; i++)
        {
            lead = lead.Differentiate(Lambda);
        }

        lead = (lead.Simplify() / Enumerable.Range(1, 2 * m).Aggregate(Expression.Constant(1), (e, i) => e * i)).Tidy();
        var delta = (p * p - 4 * q).Tidy();
        Expression Root(Expression e, int n) => Expression.Pow(e, Expression.Constant(new Rational(1, n)));
        foreach (int sigma in new[] { 1, -1 })
        {
            var scope = new SymbolScope();
            Expression split = Expression.Constant(1);
            var roots = new List<(VariableExpression Symbol, Expression Value)>();
            if (sigma > 0)
            {
                var (r1, r2) = (scope.Variable(Fresh("r1"), Domain.Reals), scope.Variable(Fresh("r2"), Domain.Reals));
                split = (Expression.Pow(x, m) - r1) * (Expression.Pow(x, m) - r2);
                roots.Add((r1, ((-p + Root(delta, 2)) / 2).Tidy()));
                roots.Add((r2, ((-p - Root(delta, 2)) / 2).Tidy()));
            }
            else
            {
                var rho = scope.Variable(Fresh("ϱ"), Domain.PositiveReals);
                var rootValue = Root(q, 2 * m);
                roots.Add((rho, rootValue));
                var phi = Expression.Acos((-p / (2 * Root(q, 2))).Tidy());
                for (int k = 0; k < m; k++)
                {
                    var (cos, sin) = (scope.Variable(Fresh("κ" + k), Domain.Reals), scope.Variable(Fresh("ω" + k), Domain.PositiveReals));
                    split *= Expression.Pow(x - cos, 2) + sin;
                    var angle = (phi + 2 * k * Expression.Pi) / m;
                    roots.Add((cos, rootValue * Expression.Cos(angle)));
                    roots.Add((sin, Expression.Pow(rootValue * Expression.Sin(angle), 2)));
                }
            }
            var replaced = (f * Expression.Pow(factor.Substitute(Lambda, x) / (lead * split), mult)).Tidy();
            if (Translate(replaced, s, polynomial, term, add, zero, map, divided) is not { } sub)
            {
                return null;
            }

            Expression Back(Expression e) => roots.Aggregate(e, (h, r) => h.Substitute(r.Symbol.Name, r.Value)).Tidy();
            var own = new Requirement(new Condition.Relation(delta, sigma > 0 ? RelationKind.Greater : RelationKind.Less, Zero), "discriminant of the trinomial factor");
            foreach (var k in sub.Map(Back))
            {
                cases.Add(k with { Requirements = [.. k.Requirements.Where(c => c.Condition.Simplify() is not Condition.Constant { Value: true }), own] });
            }
        }
        return new(cases, map);
    }

    private static ParameterCases<T>? Quartics<T>(Expression f, string s, Func<Expression, int, T>? polynomial, Func<Term, T?> term, Func<T, T, T> add, T zero,
        Func<T, Func<Expression, Expression>, T> map, bool divided) where T : class
    {
        (Expression Factor, Expression[] K, int Multiplicity)? quartic;
        var g = f.Substitute(s, Expression.Variable(Lambda));
        try { quartic = new ParametricFractions(g, s).QuarticFactor(g); }
        catch (Exception e) when (e is NotSupportedException or ArithmeticException) { return null; }
        if (quartic is not var (factor, K, m))
        {
            return null;
        }

        var (P, Q) = (K[2], K[0]);
        var x = Expression.Variable(s);
        var scope = new SymbolScope();
        var cases = new List<ParameterCase<T>>();
        var lead = (factor.Differentiate(Lambda).Differentiate(Lambda).Differentiate(Lambda).Differentiate(Lambda).Simplify() / 24).Tidy();
        Requirement Sign(Expression e, RelationKind kind, string why) => new(new Condition.Relation(e.Tidy(), kind, Zero), why);
        // sample: values of the new symbols inside the region of the split; a condition on the new symbols alone has the same truth value everywhere there
        bool Add(Expression split, Requirement[] own, Rational[]? sample, params (VariableExpression Symbol, Expression Value)[] roots)
        {
            var replaced = (f * Expression.Pow(factor.Substitute(Lambda, x) / (lead * split), m)).Tidy();
            if (Translate(replaced, s, polynomial, term, add, zero, map, divided) is not { } sub)
            {
                return false;
            }

            Expression Back(Expression e) => roots.Aggregate(e, (h, r) => h.Substitute(r.Symbol.Name, r.Value)).Tidy();
            var names = roots.Select(r => r.Symbol.Name).ToHashSet();
            // conditions on the new symbols alone (signs, distinct roots, complex roots of s^2 ± ks + r) follow from the construction
            bool Implied(Requirement q) => q.Condition is Condition.Relation r && r.Left.GetVariables().Concat(r.Right.GetVariables()).All(names.Contains);
            Expression AtSample(Expression e) => roots.Select((r, i) => (r.Symbol.Name, sample[i])).Aggregate(e, (h, v) => h.Substitute(v.Name, Expression.Constant(v.Item2)));
            bool Holds(Requirement q) => q.Condition is Condition.Relation r
                && (r with { Left = AtSample(r.Left), Right = AtSample(r.Right) }).Simplify() is Condition.Constant { Value: true };
            var kept = sample is null ? sub : new ParameterCases<T>([.. sub.Where(c => c.Requirements.Where(Implied).All(Holds))
                .Select(c => c with { Requirements = [.. c.Requirements.Where(q => !Implied(q))] })], map);
            foreach (var k in kept.Map(Back))
            {
                cases.Add(k with { Requirements = [.. k.Requirements.Where(q => q.Condition.Simplify() is not Condition.Constant { Value: true }), .. own] });
            }

            return true;
        }

        if (!K[3].IsZero || !K[1].IsZero)
        {
            return Ferrari(K) ? new(cases, map) : null;
        }

        var delta = (P * P - 4 * Q).Tidy();
        // Δ > 0: s^2 = u_{1,2}; with v_{1,2} = |u_{1,2}| the signs follow from those of q (product) and p (minus the sum)
        var (v1, v2) = (scope.Variable(Fresh("v₁"), Domain.PositiveReals), scope.Variable(Fresh("v₂"), Domain.PositiveReals));
        var root = Expression.Sqrt(delta);
        var (big, small) = (((root - P) / 2).Tidy(), ((root + P) / 2).Tidy());
        var positive = Sign(delta, RelationKind.Greater, "discriminant of the biquadratic factor");
        Rational[] distinct = [2, 1];
        if (!Add((x * x + v1) * (x * x + v2), [positive, Sign(Q, RelationKind.Greater, "sign of q"), Sign(P, RelationKind.Greater, "sign of p")], distinct,
                (v1, ((P + root) / 2).Tidy()), (v2, ((P - root) / 2).Tidy())))
        {
            return null;
        }

        if (!Add((x * x - v1) * (x * x - v2), [positive, Sign(Q, RelationKind.Greater, "sign of q"), Sign(P, RelationKind.Less, "sign of p")], distinct,
                (v1, big), (v2, ((-P - root) / 2).Tidy())))
        {
            return null;
        }

        if (!Add((x * x - v1) * (x * x + v2), [positive, Sign(Q, RelationKind.Less, "sign of q")], distinct, (v1, big), (v2, small)))
        {
            return null;
        }

        var (r, k) = (scope.Variable(Fresh("r"), Domain.PositiveReals), scope.Variable(Fresh("k"), Domain.PositiveReals));
        var rq = Expression.Sqrt(Q);
        // r = 1, k = 1: k^2 < 4r, as 2r - p < 4r follows from 2r = 2\sqrt q > |p|
        if (!Add((x * x - k * x + r) * (x * x + k * x + r), [Sign(delta, RelationKind.Less, "discriminant of the biquadratic factor")], [1, 1],
                (r, rq), (k, Expression.Sqrt((2 * rq - P).Tidy()))))
        {
            return null;
        }

        return new(cases, map);

        // s = t - b/4 gives t^4 + pt^2 + qt + r = (t^2 + y)^2 - (wt - q/(2w))^2 with w = \sqrt{2y - p}, y the largest root of the resolvent
        // y^3 - (p/2)y^2 - ry + pr/2 - q^2/8 (it lies above p/2, where the resolvent is -q^2/8 < 0)
        bool Ferrari(Expression[] k)
        {
            var (b, c, d, e) = (k[3], k[2], k[1], k[0]);
            var shift = (b / 4).Tidy();
            var p = (c - 3 * b * b / 8).Tidy();
            var q = (d - b * c / 2 + b * b * b / 8).Tidy();
            var r0 = (e - b * d / 4 + b * b * c / 16 - 3 * b * b * b * b / 256).Tidy();
            // resolvent with y = z + p/6: z^3 + Pz + Q
            var P3 = (-r0 - p * p / 12).Tidy();
            var Q3 = (-p * p * p / 108 + p * r0 / 3 - q * q / 8).Tidy();
            var delta3 = (-4 * P3 * P3 * P3 - 27 * Q3 * Q3).Tidy();
            Expression Arsinh(Expression z) => Expression.Ln(z + Expression.Sqrt(z * z + 1));
            Expression Arcosh(Expression z) => Expression.Ln(z + Expression.Sqrt(z * z - 1));
            var largest = new (Expression Root, Requirement[] Own)[]
            {
                (2 * Expression.Sqrt(-P3 / 3) * Expression.Cos(Expression.Acos(3 * Q3 / (2 * P3) * Expression.Sqrt(-3 / P3)) / 3),
                    [Sign(delta3, RelationKind.Greater, "discriminant of the resolvent cubic")]),
                (-2 * Expression.Sqrt(P3 / 3) * Expression.Sinh(Arsinh(3 * Q3 / (2 * P3) * Expression.Sqrt(3 / P3)) / 3),
                    [Sign(delta3, RelationKind.Less, "discriminant of the resolvent cubic"), Sign(P3, RelationKind.Greater, "sign of P")]),
                (-2 * Expression.Sqrt(-P3 / 3) * Expression.Cosh(Arcosh(3 * Q3 / (-2 * P3) * Expression.Sqrt(-3 / P3)) / 3),
                    [Sign(delta3, RelationKind.Less, "discriminant of the resolvent cubic"), Sign(P3, RelationKind.Less, "sign of P"), Sign(Q3, RelationKind.Greater, "sign of Q")]),
                (2 * Expression.Sqrt(-P3 / 3) * Expression.Cosh(Arcosh(-3 * Q3 / (-2 * P3) * Expression.Sqrt(-3 / P3)) / 3),
                    [Sign(delta3, RelationKind.Less, "discriminant of the resolvent cubic"), Sign(P3, RelationKind.Less, "sign of P"), Sign(Q3, RelationKind.Less, "sign of Q")]),
            };
            var (w, g1, g2) = (scope.Variable(Fresh("w"), Domain.PositiveReals), scope.Variable(Fresh("γ₁"), Domain.Reals), scope.Variable(Fresh("γ₂"), Domain.Reals));
            var X = x + shift;
            var split = (X * X - w * X + g1) * (X * X + w * X + g2);
            foreach (var (z, own) in largest)
            {
                var y = (z + p / 6).Tidy();
                var wy = Expression.Sqrt((2 * y - p).Tidy());
                if (!Add(split, own, null, (w, wy), (g1, (y + q / (2 * wy)).Tidy()), (g2, (y - q / (2 * wy)).Tidy())))
                {
                    return false;
                }
            }
            return true;
        }
    }

    // names of the roots that enter as parameters: unique, since nested splits substitute them back by name
    private static int _fresh;
    private static string Fresh(string name) => name + "_" + System.Threading.Interlocked.Increment(ref _fresh);

    // a binomial factor s^n + c (n ≥ 5) with parameters: (factor, c of the monic factor, n, multiplicity)
    private (Expression Factor, Expression C, int N, int Multiplicity)? BinomialFactor(Expression g)
    {
        foreach (var p in Factors(Parse(g).D))
        {
            int n = p.Factor.DegreeIn(0);
            if (n < 5)
            {
                continue;
            }

            var k = Enumerable.Range(0, n + 1).Select(i => Coefficient(p.Factor, i)).ToArray();
            if (k[0].IsConstant || Enumerable.Range(1, n - 1).Any(i => !k[i].IsZero))
            {
                continue;
            }

            return (Back(p.Factor), (Back(k[0]) / Back(k[n])).Tidy(), n, p.Multiplicity);
        }
        return null;
    }

    // a trinomial factor s^2m + p s^m + q (m ≥ 3) with parameters: (factor, p, q of the monic factor, m, multiplicity)
    private (Expression Factor, Expression P, Expression Q, int M, int Multiplicity)? TrinomialFactor(Expression g)
    {
        foreach (var p in Factors(Parse(g).D))
        {
            int n = p.Factor.DegreeIn(0), m = n / 2;
            if (n < 6 || n % 2 != 0)
            {
                continue;
            }

            var k = Enumerable.Range(0, n + 1).Select(i => Coefficient(p.Factor, i)).ToArray();
            if (k.All(e => e.IsConstant) || k[m].IsZero || Enumerable.Range(1, n - 1).Any(i => i != m && !k[i].IsZero))
            {
                continue;
            }

            return (Back(p.Factor), (Back(k[m]) / Back(k[n])).Tidy(), (Back(k[0]) / Back(k[n])).Tidy(), m, p.Multiplicity);
        }
        return null;
    }

    // a quartic factor of the denominator with parameters: (factor, coefficients of s^0..s^4 of the monic factor, multiplicity); biquadratic ones first
    private (Expression Factor, Expression[] K, int Multiplicity)? QuarticFactor(Expression g)
    {
        (Expression, Expression[], int)? general = null;
        foreach (var p in Factors(Parse(g).D))
        {
            if (p.Factor.DegreeIn(0) != 4)
            {
                continue;
            }

            var k = Enumerable.Range(0, 5).Select(i => Coefficient(p.Factor, i)).ToArray();
            if (k.All(e => e.IsConstant))
            {
                continue;
            }

            Expression[] monic = [.. Enumerable.Range(0, 5).Select(i => (Back(k[i]) / Back(k[4])).Tidy())];
            if (k[3].IsZero && k[1].IsZero)
            {
                return (Back(p.Factor), monic, p.Multiplicity);
            }

            general ??= (Back(p.Factor), monic, p.Multiplicity);
        }
        return general;
    }

    // a cubic factor of the denominator with parameters: (factor, b, c, d of the monic factor, multiplicity)
    private (Expression Factor, Expression B, Expression C, Expression D, int Multiplicity)? CubicFactor(Expression g)
    {
        foreach (var p in Factors(Parse(g).D))
        {
            if (p.Factor.DegreeIn(0) != 3)
            {
                continue;
            }

            var k = Enumerable.Range(0, 4).Select(i => Coefficient(p.Factor, i)).ToArray();
            if (k.All(e => e.IsConstant))
            {
                continue;
            }

            Expression Monic(int i) => (Back(k[i]) / Back(k[3])).Tidy();
            return (Back(p.Factor), Monic(2), Monic(1), Monic(0), p.Multiplicity);
        }
        return null;
    }

    private List<ParameterCase<T>>? Run<T>(Expression f, string s, Func<Expression, int, T>? polynomial, Func<Term, T?> translate, Func<T, T, T> add, T zero,
        bool divided, List<(string, Expression)> log, bool rootSums = false) where T : class
    {
        var whole = Parse(f);
        Expression Shown(Expression e) => e.Substitute(Lambda, Expression.Variable(s));
        log.Add(("Factored denominator", Shown(MultivariatePolynomials.Factor(whole.D).Factors
            .Aggregate(Expression.Constant(MultivariatePolynomials.Factor(whole.D).Unit), (e, p) => e * Expression.Pow(Back(p.Factor), p.Multiplicity))).Tidy()));
        var needs = new List<Requirement>();
        Need(needs, Coefficient(whole.D, whole.D.DegreeIn(0)), "denominator");

        var factors = Factors(whole.D).Where(p => p.Factor.DegreeIn(0) > 0).ToList();
        var content = Ratio.Of(_ring.One, Coefficient(whole.D, whole.D.DegreeIn(0)));
        var numerator = Array(whole.N).Select(c => c * content).ToArray();
        var monic = factors.Select(p => Monic(Array(p.Factor))).ToList();
        var denominator = factors.Select((p, i) => Power(monic[i], p.Multiplicity)).Aggregate(Constant(1), Times);
        var (quotient, rest) = Divide(numerator, denominator);
        if (quotient.Length > 0 && polynomial is null)
        {
            return null;
        }

        var start = zero;
        for (int k = 0; k < quotient.Length; k++)
        {
            if (!quotient[k].IsZero)
            {
                start = add(start, polynomial!(Back(quotient[k]), k));
            }
        }

        for (int i = 0; i < factors.Count; i++)
        {
            for (int j = 0; j < i; j++)
            {
                var common = Resultant(Array(factors[i].Factor), Array(factors[j].Factor)).N;
                if (Sign(common) == 0)
                {
                    return null;
                }

                Need(needs, common, "different poles");
            }
        }

        var parts = new List<Part>();
        for (int i = 0; i < factors.Count; i++)
        {
            var power = Power(monic[i], factors[i].Multiplicity);
            var others = Divide(denominator, power).Quotient;
            var a = Divide(Times(rest, Inverse(others, power)), power).Remainder;
            var digits = new Ratio[factors[i].Multiplicity][];
            for (int l = factors[i].Multiplicity; l >= 1; l--)
            {
                (a, digits[l - 1]) = Divide(a, monic[i]);
            }

            parts.Add(new(factors[i].Factor, factors[i].Multiplicity, monic[i], digits));
        }

        var cases = new List<(List<Requirement> Needs, T Sum)> { (needs, start) };
        foreach (var part in parts)
        {
            int degree = part.Monic.Length - 1;
            var rational = part.Monic.All(c => c.N.IsConstant && c.D.IsConstant) ? Polynomial.Of([.. part.Monic.Select(Value)]) : null;
            bool summed = rational is null && degree >= 5 && rootSums;
            if (rational is null && degree > 2 && !summed)
            {
                return null;
            }

            if (summed)
            {
                var slope = Trim([.. part.Monic.Skip(1).Select((c, k) => c * new Ratio(_ring.Constant(k + 1), _ring.One))]);
                var simple = Resultant(part.Monic, slope).N;
                if (Sign(simple) == 0)
                {
                    return null;
                }

                Need(needs, simple, "simple roots");
            }
            var split = rational is null && degree == 2 ? Discriminant(Coefficient(part.Factor, 2), Coefficient(part.Factor, 1), Coefficient(part.Factor, 0)) : null;
            var half = split?.Half ?? (degree == 1 ? Back(-part.Monic[0]) : Zero);
            if (divided && rational is null && (degree == 2 || part.Multiplicity > 1))
            {
                Need(needs, Coefficient(part.Factor, 0), "pole at 0");
            }

            var next = new List<(List<Requirement>, T)>();
            foreach (int sign in split?.Signs ?? [0])
            {
                var sum = zero;
                var width = split is null || sign == 0 ? Zero : split.Root(sign);
                for (int l = 1; l <= part.Multiplicity; l++)
                {
                    var a = part.Digits[l - 1];
                    if (a.Length == 0)
                    {
                        continue;
                    }

                    var one = new Term(l, [.. Enumerable.Range(0, degree).Select(k => k < a.Length ? Back(a[k]) : Zero)], rational, half, sign, width, Back(part.Monic[0]))
                    { Degree = degree, Multiplicity = part.Multiplicity, Monic = summed ? [.. part.Monic.Select(Back)] : null };
                    if (translate(one) is not { } value)
                    {
                        return null;
                    }

                    sum = add(sum, value);
                }
                var own = new List<Requirement>();
                if (split is not null && !split.Open.IsConstant)
                {
                    Add(own, split.Open, sign == 0 ? RelationKind.Equal : sign == split.Sign ? RelationKind.Greater : RelationKind.Less, "discriminant");
                }

                if (split is not null && sign != 0)
                {
                    own.AddRange(split.Distinct);
                }

                next.AddRange(cases.Where(c => ParameterRules.Merge(c.Needs, own) is not null).Select(c => (ParameterRules.Merge(c.Needs, own)!, add(c.Sum, sum))));
            }
            if (next.Count > 9)
            {
                return null;
            }

            cases = next;
        }
        return [.. cases.Select(c => new ParameterCase<T>(c.Sum, [.. ParameterRules.Merge(c.Needs, needs) ?? c.Needs]))];
    }

    // ---- polynomials in the unknown, lowest coefficient first, without leading zeros ------------------------

    private Ratio[] Constant(int c) => [new(_ring.Constant(c), _ring.One)];

    private static Rational Value(Ratio r) => r.N.IsZero ? Rational.Zero : r.N.LeadingCoefficient / r.D.LeadingCoefficient;

    private Ratio[] Array(Poly p) => Trim([.. Enumerable.Range(0, p.IsZero ? 0 : p.DegreeIn(0) + 1).Select(k => new Ratio(Coefficient(p, k), _ring.One))]);

    private static Ratio[] Trim(Ratio[] p)
    {
        int n = p.Length;
        while (n > 0 && p[n - 1].IsZero)
        {
            n--;
        }

        return p[..n];
    }

    private static Ratio[] Monic(Ratio[] p) => [.. p.Select(c => c / p[^1])];

    private Ratio[] Times(Ratio[] a, Ratio[] b)
    {
        if (a.Length == 0 || b.Length == 0)
        {
            return [];
        }

        var r = Enumerable.Repeat(new Ratio(_ring.Zero, _ring.One), a.Length + b.Length - 1).ToArray();
        for (int i = 0; i < a.Length; i++)
        {
            for (int j = 0; j < b.Length; j++)
            {
                r[i + j] += a[i] * b[j];
            }
        }

        return Trim(r);
    }

    private Ratio[] Power(Ratio[] p, int n) => Enumerable.Repeat(p, n).Aggregate(Constant(1), Times);

    private (Ratio[] Quotient, Ratio[] Remainder) Divide(Ratio[] a, Ratio[] b)
    {
        if (a.Length < b.Length)
        {
            return ([], a);
        }

        var rest = (Ratio[])a.Clone();
        var q = new Ratio[a.Length - b.Length + 1];
        for (int k = q.Length - 1; k >= 0; k--)
        {
            q[k] = rest[k + b.Length - 1] / b[^1];
            for (int j = 0; j < b.Length; j++)
            {
                rest[k + j] -= q[k] * b[j];
            }
        }
        return (Trim(q), Trim(rest));
    }

    // a^-1 modulo m (Bézout identity)
    private Ratio[] Inverse(Ratio[] a, Ratio[] m)
    {
        var (r0, r1, t0, t1) = (m, Divide(a, m).Remainder, System.Array.Empty<Ratio>(), Constant(1));
        while (r1.Length > 1)
        {
            var (q, r) = Divide(r0, r1);
            var product = Times(q, t1);
            var t = Enumerable.Range(0, Math.Max(t0.Length, product.Length)).Select(k =>
                k >= product.Length ? t0[k] : k >= t0.Length ? -product[k] : t0[k] - product[k]).ToArray();
            (r0, r1, t0, t1) = (r1, r, t1, Trim(t));
        }
        return [.. t1.Select(c => c / r1[0])];
    }

    // the resultant up to its sign
    private Ratio Resultant(Ratio[] a, Ratio[] b)
    {
        if (a.Length < b.Length)
        {
            (a, b) = (b, a);
        }

        var result = Constant(1)[0];
        while (b.Length > 1)
        {
            var r = Divide(a, b).Remainder;
            for (int k = 0; k < a.Length - Math.Max(r.Length, 1); k++)
            {
                result *= b[^1];
            }

            (a, b) = (b, r);
        }
        if (b.Length == 0)
        {
            return new(_ring.Zero, _ring.One);
        }

        for (int k = 1; k < a.Length; k++)
        {
            result *= b[0];
        }

        return result;
    }
}

/// <summary>Conditions of several cases together.</summary>
internal static class ParameterRules
{
    /// <summary>Both lists of conditions without repetitions, or <c>null</c> if they contradict each other.</summary>
    public static List<Requirement>? Merge(IEnumerable<Requirement> a, IEnumerable<Requirement> b)
    {
        var all = new List<Requirement>();
        foreach (var r in a.Concat(b))
        {
            if (all.Any(o => o.Condition.Equals(r.Condition)))
            {
                continue;
            }

            if (r.Condition is Condition.Relation q)
            {
                int i = all.FindIndex(o => o.Condition is Condition.Relation p && p.Left.Equals(q.Left) && p.Right.Equals(q.Right));
                if (i >= 0)
                {
                    var kind = ((Condition.Relation)all[i].Condition).Kind;
                    bool Strict(RelationKind k) => k is RelationKind.Less or RelationKind.Greater;
                    if (q.Kind == RelationKind.NotEqual && Strict(kind))
                    {
                        continue;
                    }

                    if (kind == RelationKind.NotEqual && Strict(q.Kind)) { all[i] = r; continue; }
                    return null;
                }
            }
            all.Add(r);
        }
        return all;
    }

    /// <summary>Every combination of two cases that do not contradict each other.</summary>
    public static List<ParameterCase<T>> Combine<T>(IReadOnlyList<ParameterCase<T>> a, IReadOnlyList<ParameterCase<T>> b, Func<T, T, T> add)
        => [.. a.SelectMany(p => b, (p, q) => (p, q, Needs: Merge(p.Requirements, q.Requirements))).Where(c => c.Needs is not null)
            .Select(c => new ParameterCase<T>(add(c.p.Value, c.q.Value), [.. c.Needs!]))];
}
