using AxiomSharp.Core.Algebra;

namespace AxiomSharp.Calculus;

public static partial class Antiderivatives
{
    /// <summary>
    /// $\int\frac{A + Bx}{\sqrt{P(x)}}\,dx$ with rational $A, B$ and a square-free $P$ with rational coefficients, reduced to $F$ and $E$ (modulus $k$):
    /// a cubic with three rational roots, a quartic with four rational roots ($B = 0$) or a cubic with one rational root and a complex pair ($B = 0$).
    /// Each form holds on one interval where $P \gt 0$ (<see cref="RootForm.Intervals"/>); outside it the amplitude is not real.
    /// </summary>
    /// <remarks>
    /// <para><b>Three roots.</b> Write $P = a(x - e_1)(x - e_2)(x - e_3)$ with $e_1 \gt e_2 \gt e_3$ for $a \gt 0$ and $e_1 \lt e_2 \lt e_3$ for $a \lt 0$,
    /// $\sigma = \operatorname{sign} a$, $h = a(e_1 - e_3) \gt 0$ and $k^2 = \frac{e_2 - e_3}{e_1 - e_3}$. On the unbounded interval (beyond $e_1$)
    /// $\sin^2\varphi = \frac{e_1 - e_3}{x - e_3}$ gives $\frac{dx}{\sqrt P} = -\frac{2\sigma}{\sqrt h}\frac{d\varphi}{\Delta}$, $\Delta = \sqrt{1 - k^2\sin^2\varphi}$;
    /// between $e_3$ and $e_2$, $\sin^2\varphi = \frac{x - e_3}{e_2 - e_3}$ gives $+\frac{2\sigma}{\sqrt h}\frac{d\varphi}{\Delta}$. There $x = e_1 - (e_1 - e_3)\Delta^2$, so
    /// $\int\frac{x\,dx}{\sqrt P} = \frac{2\sigma}{\sqrt h}\left(e_1F - (e_1 - e_3)E\right)$. On the unbounded interval $x = e_3 + \frac{e_1 - e_3}{\sin^2\varphi}$ and
    /// $(\Delta\cot\varphi)' = -\frac{1}{\sin^2\varphi\,\Delta} + \frac1\Delta - \Delta$ give
    /// $\int\frac{x\,dx}{\sqrt P} = -\frac{2\sigma}{\sqrt h}\left(e_1F - (e_1 - e_3)E\right) + \frac{2\sqrt P}{a(x - e_3)}$.</para>
    /// <para><b>Four roots.</b> $P = a\prod(x - e_i)$ with the $e_i$ in cyclically decreasing order. $\sin^2\varphi = \frac{(e_2 - e_4)(x - e_1)}{(e_1 - e_4)(x - e_2)}$
    /// runs from $0$ at $e_1$ to $1$ at $e_4$ (through infinity if $e_4 \lt e_1$), $k^2 = \frac{(e_2 - e_3)(e_1 - e_4)}{(e_1 - e_3)(e_2 - e_4)}$ and
    /// $\frac{dx}{\sqrt P} = \frac{2}{\sqrt{a(e_1 - e_3)(e_2 - e_4)}}\frac{d\varphi}{\Delta}$.</para>
    /// <para><b>One root.</b> $P = a(x - r)(x^2 + bx + c)$, $\sigma = \operatorname{sign} a$, $s = \sqrt{r^2 + br + c}$, $d = \sigma(x - r) = s\tan^2\frac\varphi2$, that is
    /// $\cos\varphi = \frac{s - d}{s + d}$: then $\frac{dx}{\sqrt P} = \frac{\sigma}{\sqrt{|a|s}}\frac{d\varphi}{\Delta}$ with $k^2 = \frac12 - \frac{\sigma(2r + b)}{4s}$,
    /// valid on the whole set $d \gt 0$.</para>
    /// </remarks>
    private sealed record RootForm(
        (Rational? From, Rational? To)[] Intervals,
        Expression Modulus,
        Expression Coefficient,
        Func<Expression, Expression> Amplitude,
        Func<Rational?, (Expression? Phi, int Quarters)> End,
        string Substitution)
    {
        // coefficient * (first F - second E) + algebraic(x)
        public Expression First { get; init; } = Expression.Constant(Rational.One);
        public Expression? Second { get; init; }
        public Func<Expression, Expression>? Algebraic { get; init; }

        public Expression At(Expression x)
        {
            var phi = Amplitude(x);
            Expression sum = First * EllF(phi, Modulus);
            if (Second is not null)
            {
                sum -= Second * EllE(phi, Modulus);
            }

            var F = Coefficient * sum;
            return (Algebraic is null ? F : F + Algebraic(x)).Tidy();
        }

        // F at a finite point or at infinity (null); a multiple of π/2 is written with the complete integrals. Null: F is unbounded there
        public Expression? Value(Rational? at)
        {
            if (at is null && Algebraic is not null)
            {
                return null;
            }

            var (phi, quarters) = End(at);
            var f = phi is not null ? EllF(phi, Modulus) : quarters * Expression.Function("elliptick", Modulus);
            Expression sum = First * f;
            if (Second is not null)
            {
                var e = phi is not null ? EllE(phi, Modulus) : quarters * Expression.Function("elliptice", Modulus);
                sum -= Second * e;
            }

            var F = Coefficient * sum;
            // √P vanishes at a root, where the denominator of the algebraic term does not
            if (Algebraic is not null && at is { } t)
            {
                var term = Algebraic(Expression.Constant(t)).Tidy();
                F += term;
            }

            return F.Tidy();
        }

        public bool Covers(Rational? a, Rational? b) => Intervals.Any(i =>
            (i.From is not { } from || a is { } av && av >= from) && (i.To is not { } to || b is { } bv && bv <= to));
    }

    // (A + Bx)/√P with a polynomial P of degree 3 or 4; null for every other integrand
    private static (Rational A, Rational B, Polynomial<Rational> P)? RootIntegrand(Expression f, string x)
    {
        static IEnumerable<Expression> All(Expression e) => e.GetChildren().SelectMany(All).Prepend(e);
        var radicand = All(f).OfType<PowerExpression>()
            .FirstOrDefault(e => e.Exponent is ConstantExpression { Value.Denominator: var d } && d == 2 && e.Base.DependsOn(x))?.Base;
        if (radicand is null || !RationalFunctions.TryParse(radicand, x, out var pn, out var pd) || pd.Degree != 0 || pn.Degree is not (3 or 4))
        {
            return null;
        }

        int halves = 0;
        Expression rest = Expression.Constant(Rational.One);
        bool Walk(Expression e, int sign)
        {
            switch (e)
            {
                case MultiplyExpression m: return Walk(m.Left, sign) && Walk(m.Right, sign);
                case DivideExpression d: return Walk(d.Left, sign) && Walk(d.Right, -sign);
                case NegateExpression n: rest = -rest; return Walk(n.Operand, sign);
                case PowerExpression p when p.Base.Equals(radicand) && p.Exponent is ConstantExpression { Value: var c } && (c.Denominator == 2 || c.Denominator.IsOne):
                    halves += sign * (int)(c * 2).Numerator; return true;
                default:
                    if (All(e).Any(d => d.Equals(radicand)))
                    {
                        return false;
                    }

                    rest = sign > 0 ? rest * e : rest / e;
                    return true;
            }
        }
        if (!Walk(f, 1) || halves != -1 || !RationalFunctions.TryParse(rest.Tidy(), x, out var an, out var ad) || ad.Degree != 0 || an.Degree > 1)
        {
            return null;
        }

        var P = pn.Scale(1 / pd[0]);
        return PolyMath.Gcd(P, P.Derivative()).Degree > 0 ? null : (an[0] / ad[0], an.Degree == 1 ? an[1] / ad[0] : Rational.Zero, P);
    }

    // the forms of the integrand, the default (an unbounded interval, or else the upper one) first
    private static List<RootForm> RootForms(Rational A, Rational B, Polynomial<Rational> P)
    {
        static Expression C(Rational v) => Expression.Constant(v);
        var roots = P.RationalRoots().Distinct().OrderDescending().ToList();
        var a = P[P.Degree];
        var root = Expression.Sqrt(P.ToExpression(Expression.Variable("_x_")));
        var forms = new List<RootForm>();
        if (P.Degree == 4)
        {
            if (roots.Count != 4 || !B.IsZero)
            {
                return forms;
            }

            var (r1, r2, r3, r4) = (roots[0], roots[1], roots[2], roots[3]);
            if (a > 0)
            {
                forms.Add(Four(r1, r2, r3, r4, [(r1, null), (null, r4)]));
                forms.Add(Four(r3, r4, r1, r2, [(r3, r2)]));
            }
            else
            {
                forms.Add(Four(r2, r3, r4, r1, [(r2, r1)]));
                forms.Add(Four(r4, r1, r2, r3, [(r4, r3)]));
            }

            return forms;

            RootForm Four(Rational e1, Rational e2, Rational e3, Rational e4, (Rational?, Rational?)[] intervals)
            {
                var alpha = (e2 - e4) / (e1 - e4);
                Rational Square(Rational? t) => t is { } v ? alpha * (v - e1) / (v - e2) : alpha;
                var k2 = (e2 - e3) * (e1 - e4) / ((e1 - e3) * (e2 - e4));
                return new RootForm(intervals, Expression.Sqrt(C(k2)).Tidy(),
                    C(2 * A) / Expression.Sqrt(C(a * (e1 - e3) * (e2 - e4))),
                    v => Expression.Asin(Expression.Sqrt((C(alpha) * (v - C(e1)) / (v - C(e2))).Tidy())),
                    t => Sine(Square(t)),
                    $@"\sin^2\varphi = \frac{{{LatexFormatter.Format(alpha)}\,(x - ({LatexFormatter.Format(e1)}))}}{{x - ({LatexFormatter.Format(e2)})}},\; k^2 = {LatexFormatter.Format(k2)}");
            }
        }

        if (roots.Count == 3)
        {
            int sigma = a > 0 ? 1 : -1;
            var (e1, e2, e3) = a > 0 ? (roots[0], roots[1], roots[2]) : (roots[2], roots[1], roots[0]);
            var k2 = (e2 - e3) / (e1 - e3);
            var modulus = Expression.Sqrt(C(k2)).Tidy();
            var scale = C(2 * sigma) / Expression.Sqrt(C(a * (e1 - e3)));
            var second = B.IsZero ? null : C(B * (e1 - e3));
            // beyond e1
            forms.Add(new RootForm([a > 0 ? (e1, null) : (null, e1)], modulus, -scale,
                v => Expression.Asin(Expression.Sqrt((C(e1 - e3) / (v - C(e3))).Tidy())),
                t => Sine(t is { } v ? (e1 - e3) / (v - e3) : Rational.Zero),
                $@"\sin^2\varphi = \frac{{{LatexFormatter.Format(e1 - e3)}}}{{x - ({LatexFormatter.Format(e3)})}},\; k^2 = {LatexFormatter.Format(k2)}")
            {
                First = C(A + B * e1),
                Second = second,
                Algebraic = B.IsZero ? null : v => C(2 * B / a) * root.Substitute("_x_", v) / (v - C(e3)),
            });
            // between e3 and e2
            forms.Add(new RootForm([a > 0 ? (e3, e2) : (e2, e3)], modulus, scale,
                v => Expression.Asin(Expression.Sqrt(((v - C(e3)) / C(e2 - e3)).Tidy())),
                t => Sine((t!.Value - e3) / (e2 - e3)),
                $@"\sin^2\varphi = \frac{{x - ({LatexFormatter.Format(e3)})}}{{{LatexFormatter.Format(e2 - e3)}}},\; k^2 = {LatexFormatter.Format(k2)}")
            {
                First = C(A + B * e1),
                Second = second,
            });
            return forms;
        }

        if (roots.Count != 1 || !B.IsZero)
        {
            return forms;
        }

        var r = roots[0];
        var (b, c) = (P[2] / a + r, P[1] / a + r * (P[2] / a + r));
        if (b * b - 4 * c >= 0)
        {
            return forms;
        }

        int sign = a > 0 ? 1 : -1;
        var s = Expression.Sqrt(C(r * r + b * r + c)).Tidy();
        var k = Expression.Sqrt((C(new Rational(1, 2)) - C(sign * (2 * r + b) / 4) / s).Tidy()).Tidy();
        Expression Cosine(Expression v)
        {
            var d = (C(sign) * (v - C(r))).Tidy();
            return (s - d) / (s + d);
        }
        forms.Add(new RootForm([sign > 0 ? (r, null) : (null, r)], k,
            C(sign * A) / Expression.Sqrt((C(Rational.Abs(a)) * s).Tidy()),
            v => Expression.Acos(Cosine(v).Tidy()),
            t => t is not { } v ? (null, 2) : v == r ? (null, 0) : (Expression.Acos(Cosine(C(v)).Tidy()), 0),
            $@"\cos\varphi = \frac{{s - d}}{{s + d}},\; d = {LatexFormatter.Format((C(sign) * (Expression.Variable("x") - C(r))).Tidy())},\; s = {s.ToLatex()},\; k = {k.ToLatex()}"));
        return forms;

        // the amplitude arcsin √q for q in [0, 1]
        static (Expression? Phi, int Quarters) Sine(Rational q) =>
            q.IsZero ? (null, 0) : q.IsOne ? (null, 1) : (Expression.Asin(Expression.Sqrt(Expression.Constant(q))).Tidy(), 0);
    }

    private static string Interval((Rational? From, Rational? To) i) =>
        $@"({(i.From is { } a ? LatexFormatter.Format(a) : @"-\infty")}, {(i.To is { } b ? LatexFormatter.Format(b) : @"\infty")})";

    private static Expression RootAntiderivative(RootForm form, string x)
    {
        var F = form.At(Expression.Variable(x));
        Steps.AddFormula("Elliptic substitution at the roots of the radicand",
            $@"{form.Substitution}, \text{{ valid for }} x \in {string.Join(@" \cup ", form.Intervals.Select(Interval))}");
        return F;
    }

    // the antiderivative on the default interval of the integrand
    private static Expression? EllipticAtRoots(Expression f, string x)
    {
        try
        {
            return RootIntegrand(f, x) is var (A, B, P) && RootForms(A, B, P) is [var form, ..]
                && RootAntiderivative(form, x) is var F && Verify(F, f, x) ? F : null;
        }
        catch (Exception e) when (e is ArithmeticException or ArgumentException or NotSupportedException or InvalidOperationException)
        {
            return null;
        }
    }

    // the form whose interval contains [a, b] (null: infinity); not where one of the other Legendre forms is real between a and b
    private static RootForm? FormCovering(Expression f, string x, Rational? a, Rational? b)
    {
        if (RootIntegrand(f, x) is not var (A, B, P) || RootForms(A, B, P).FirstOrDefault(g => g.Covers(a, b)) is not { } form)
        {
            return null;
        }

        if (Quiet(() => TryLegendre(f, x)) is { } other)
        {
            var inside = a is { } l ? b is { } u ? (l + u) / 2 : l + 1 : b is { } v ? v - 1 : Rational.Zero;
            try
            {
                _ = other.Evaluate(EvaluationContext.Of((x, inside)).WithDigits(20));
                return null;
            }
            catch (Exception e) when (e is ArithmeticException or ArgumentException or NotSupportedException)
            {
                // the other form is not real there
            }
        }

        return form;
    }

    /// <summary>The elliptic antiderivative that is valid on $[a, b]$, or <c>null</c> if the integrand is not one of the forms at the roots.</summary>
    internal static Expression? EllipticOnInterval(Expression f, string x, Rational a, Rational b) =>
        FormCovering(f.Tidy(), x, Rational.Min(a, b), Rational.Max(a, b)) is { } form ? RootAntiderivative(form, x) : null;

    /// <summary>
    /// $\int_a^b$ with $[a, b]$ (<c>null</c>: infinity) inside the closure of one interval where $P \gt 0$, from the values of $F$ and $E$ at the ends;
    /// <c>null</c> for other integrands and where the integral diverges.
    /// </summary>
    internal static Expression? EllipticDefinite(Expression f, string x, Rational? a, Rational? b)
    {
        if (FormCovering(f, x, a, b) is not { } form || form.Value(b) is not { } upper || form.Value(a) is not { } lower)
        {
            return null;
        }

        var value = (upper - lower).Tidy();
        RootAntiderivative(form, x);
        Steps.AddFormula("Values at the ends", $@"\int = {value.ToLatex()}");
        return value;
    }
}
