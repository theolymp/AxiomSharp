using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Solving;

namespace AxiomSharp.Calculus;

public static partial class Antiderivatives
{
    /// <summary>
    /// $\int R(x)\,P(x)^{h/2}\,dx$ with a square-free cubic or quartic $P$ with rational coefficients, odd $h$ and a rational function $R$ whose denominator
    /// splits into rational linear factors: reduced to $F$, $E$ (modulus $k$) and $\Pi$ plus elementary terms. The reduction is described in <see cref="ReducedRoot"/>,
    /// the substitutions below. Each form holds on the intervals of <see cref="RootForm.Intervals"/>, where $P \gt 0$ and no term is singular.
    /// </summary>
    /// <remarks>
    /// <para><b>Three roots.</b> Write $P = a(x - e_1)(x - e_2)(x - e_3)$ with $e_1 \gt e_2 \gt e_3$ for $a \gt 0$ and $e_1 \lt e_2 \lt e_3$ for $a \lt 0$,
    /// $\sigma = \operatorname{sign} a$, $h = a(e_1 - e_3) \gt 0$ and $k^2 = \frac{e_2 - e_3}{e_1 - e_3}$. On the unbounded interval (beyond $e_1$)
    /// $\sin^2\varphi = \frac{e_1 - e_3}{x - e_3}$ gives $\frac{dx}{\sqrt P} = -\frac{2\sigma}{\sqrt h}\frac{d\varphi}{\Delta}$, $\Delta = \sqrt{1 - k^2\sin^2\varphi}$;
    /// between $e_3$ and $e_2$, $\sin^2\varphi = \frac{x - e_3}{e_2 - e_3}$ gives $+\frac{2\sigma}{\sqrt h}\frac{d\varphi}{\Delta}$. There $x = e_1 - (e_1 - e_3)\Delta^2$, so
    /// $\int\frac{x\,dx}{\sqrt P} = \frac{2\sigma}{\sqrt h}\left(e_1F - (e_1 - e_3)E\right)$. On the unbounded interval $x = e_3 + \frac{e_1 - e_3}{\sin^2\varphi}$ and
    /// $(\Delta\cot\varphi)' = -\frac{1}{\sin^2\varphi\,\Delta} + \frac1\Delta - \Delta$ give
    /// $\int\frac{x\,dx}{\sqrt P} = -\frac{2\sigma}{\sqrt h}\left(e_1F - (e_1 - e_3)E\right) + \frac{2\sqrt P}{a(x - e_3)}$.</para>
    /// <para><b>Three roots, pole $\frac{1}{x - p}$.</b> With the first substitution $\frac{1}{x - p} = \frac{1}{p - e_3}\left(\frac{1}{1 - m\sin^2\varphi} - 1\right)$,
    /// $m = \frac{p - e_3}{e_1 - e_3}$, regular for $x$ beyond $p$. Between $e_1$ and $p$ use $\sin^2\varphi = \frac{x - e_1}{x - e_2}$ (same $k$, opposite sign), where
    /// $\frac{1}{x - p} = \frac{1}{e_2 - p} + \frac{e_2 - e_1}{(e_1 - p)(e_2 - p)}\,\frac{1}{1 - m\sin^2\varphi}$, $m = \frac{e_2 - p}{e_1 - p}$. The bounded interval is handled likewise.</para>
    /// <para><b>Four roots.</b> $P = a\prod(x - e_i)$ with the $e_i$ in cyclically decreasing order. $\sin^2\varphi = \frac{(e_2 - e_4)(x - e_1)}{(e_1 - e_4)(x - e_2)}$
    /// runs from $0$ at $e_1$ to $1$ at $e_4$ (through infinity if $e_4 \lt e_1$), $k^2 = \frac{(e_2 - e_3)(e_1 - e_4)}{(e_1 - e_3)(e_2 - e_4)}$ and
    /// $\frac{dx}{\sqrt P} = \frac{2}{\sqrt{a(e_1 - e_3)(e_2 - e_4)}}\frac{d\varphi}{\Delta}$.</para>
    /// <para><b>Four roots, third kind.</b> Solving for $x$ gives $x = e_2 + \frac{e_1 - e_2}{1 - n\sin^2\varphi}$, $n = \frac{e_1 - e_4}{e_2 - e_4}$. For a pole,
    /// $x - p = \frac{(e_1 - p)(1 - m\sin^2\varphi)}{1 - n\sin^2\varphi}$ with $m = n\frac{e_2 - p}{e_1 - p}$, hence
    /// $\frac{1}{x - p} = \frac{1}{e_2 - p} - \frac{e_1 - e_2}{(e_1 - p)(e_2 - p)}\,\frac{1}{1 - m\sin^2\varphi}$; for $p = e_2$ it is $\frac{1 - n\sin^2\varphi}{e_1 - e_2}$ and
    /// $\int\frac{\sin^2\varphi}{\Delta} = \frac{F - E}{k^2}$. $\Pi$ is used only where its characteristic times $\sin^2\varphi$ is at most 1; the part beyond is reached
    /// from the other end $e_4$ with the roots in reverse order (same $k$, opposite sign).</para>
    /// <para><b>Complex pairs.</b> See <see cref="MoebiusForm"/> (one root and a pair, two roots and a pair) and <see cref="PairsForm"/> (two pairs).</para>
    /// </remarks>
    private sealed record RootForm((Rational? From, Rational? To)[] Intervals, Primitive Terms, string Substitution)
    {
        // the integral over the whole line, where the two ends are not the same value
        public Expression? WholeLine { get; init; }

        public Expression At(Expression x) => Terms.At(x).Tidy();

        public Expression? Value(Rational? at, int side) => Terms.Value(at, side);

        public bool Covers(Rational? a, Rational? b) => Intervals.Any(i =>
            (i.From is not { } from || a is { } av && av >= from) && (i.To is not { } to || b is { } bv && bv <= to));
    }

    // the amplitude as a function of x; its value at a point or at infinity (null, side -1 or 1): an angle or a number of quarter periods;
    // Square is sin² φ there where it is rational (null: unknown)
    private sealed record Amplitude(Func<Expression, Expression> Phi, Func<Rational?, int, (Expression? Phi, int Quarters)> End, Func<Rational?, Rational>? Square = null);

    /// <summary>A primitive: $\sum c\,F$ or $E$, $\sum c\,\Pi$, elementary transcendental terms and $\sqrt P\,W(x)$ with algebraic $W$.</summary>
    private sealed class Primitive(Polynomial<Rational> P, Expression modulus)
    {
        private readonly List<(Expression Coefficient, bool Second, Expression? N, Rational? Characteristic, Amplitude Amp)> legendre = [];
        private readonly List<(Expression Coefficient, Func<Expression, Expression> At, Func<Rational?, int, Expression?> Value)> elementary = [];
        // Lambda2: the coefficient of 1/x² of W at infinity (the 1/x terms cancel where the integral converges)
        private readonly List<(Expression Coefficient, Func<Expression, Expression> W, Expression Lambda2)> algebraic = [];

        public Expression Modulus => modulus;

        public bool OnlyFirstKind => elementary.Count == 0 && algebraic.Count == 0 && legendre.All(t => !t.Second && t.N is null);

        public bool HasThirdKind => elementary.Count > 0 || legendre.Any(t => t.N is not null);

        private static bool IsZero(Expression e) => e is ConstantExpression { Value.IsZero: true };

        public void Add(Expression coefficient, Amplitude amp, bool second = false, Expression? n = null, Rational? characteristic = null)
        {
            coefficient = coefficient.Tidy();
            if (IsZero(coefficient))
            {
                return;
            }

            var i = legendre.FindIndex(t => t.Amp == amp && t.Second == second && Equals(t.N, n));
            if (i < 0)
            {
                legendre.Add((coefficient, second, n, characteristic, amp));
            }
            else
            {
                var sum = (legendre[i].Coefficient + coefficient).Tidy();
                legendre[i] = legendre[i] with { Coefficient = sum };
                if (IsZero(sum))
                {
                    legendre.RemoveAt(i);
                }
            }
        }

        public void AddElementary(Expression coefficient, Func<Expression, Expression> at, Func<Rational?, int, Expression?> value)
        {
            coefficient = coefficient.Tidy();
            if (!IsZero(coefficient))
            {
                elementary.Add((coefficient, at, value));
            }
        }

        public void AddAlgebraic(Expression coefficient, Func<Expression, Expression> w, Expression lambda2)
        {
            coefficient = coefficient.Tidy();
            if (!IsZero(coefficient))
            {
                algebraic.Add((coefficient, w, lambda2));
            }
        }

        private Expression Root(Expression x) => Expression.Sqrt(P.ToExpression(Expression.Variable("_x_"))).Substitute("_x_", x);

        public Expression At(Expression x)
        {
            Expression sum = Expression.Constant(Rational.Zero);
            foreach (var (c, second, n, _, amp) in legendre)
            {
                var phi = amp.Phi(x);
                sum += c * (n is not null ? EllPi(n, phi, modulus) : second ? EllE(phi, modulus) : EllF(phi, modulus));
            }

            foreach (var (c, at, _) in elementary)
            {
                sum += c * at(x);
            }

            if (algebraic.Count > 0)
            {
                Expression w = Expression.Constant(Rational.Zero);
                foreach (var (c, at, _) in algebraic)
                {
                    w += c * at(x);
                }

                sum += Root(x) * w;
            }

            return sum;
        }

        // the limit at a point or at infinity (null, side -1 or 1) of an integral that converges there; null if it cannot be given
        public Expression? Value(Rational? at, int side)
        {
            Expression sum = Expression.Constant(Rational.Zero);
            foreach (var (c, second, n, characteristic, amp) in legendre)
            {
                if (n is not null && characteristic is { } m && amp.Square is { } square && m * square(at) >= 1)
                {
                    return null;
                }

                var (phi, quarters) = amp.End(at, side);
                if (phi is null && quarters == 0)
                {
                    continue;
                }

                sum += c * (n is not null
                    ? phi is not null ? EllPi(n, phi, modulus) : quarters * EllPi(n, (Expression.Pi / 2).Tidy(), modulus)
                    : phi is not null ? second ? EllE(phi, modulus) : EllF(phi, modulus)
                    : quarters * Expression.Function(second ? "elliptice" : "elliptick", modulus));
            }

            foreach (var (c, _, value) in elementary)
            {
                if (value(at, side) is not { } v)
                {
                    return null;
                }

                sum += c * v;
            }

            if (at is { } t)
            {
                // at a root of P the algebraic terms vanish: together with the others they are bounded there, and each of them is √(x - t) times a Laurent series
                if (!Horner(P, t).IsZero)
                {
                    var point = Expression.Constant(t);
                    foreach (var (c, w, _) in algebraic)
                    {
                        sum += c * w(point) * Root(point);
                    }
                }
            }
            else if (P.Degree == 4)
            {
                // √P W → √a Σλ₂; for a cubic √P W is a half-integer power and its finite limit is 0
                foreach (var (c, _, lambda2) in algebraic)
                {
                    sum += c * lambda2 * Expression.Sqrt(Expression.Constant(P[4]));
                }
            }

            return sum.Tidy();
        }
    }

    private static Rational Horner(Polynomial<Rational> P, Rational at)
    {
        var v = P[P.Degree];
        for (int i = P.Degree - 1; i >= 0; i--)
        {
            v = v * at + P[i];
        }

        return v;
    }

    // the Taylor coefficients of the polynomial c₀ + c₁x + … at p
    private static Rational[] Shift(IReadOnlyList<Rational> c, Rational p)
    {
        var b = c.ToArray();
        for (int i = 0; i < b.Length; i++)
        {
            for (int j = b.Length - 2; j >= i; j--)
            {
                b[j] += p * b[j + 1];
            }
        }

        return b;
    }

    private static Rational[] Coefficients(Polynomial<Rational> P) => Enumerable.Range(0, P.Degree + 1).Select(i => P[i]).ToArray();

    // f = (N/D)/√P, D monic with rational roots only; Principal[p][k - 1] is the coefficient of (x - p)^-k
    private sealed record RootRational(Polynomial<Rational> P, Rational[] N, Rational[] D, SortedDictionary<Rational, Rational[]> Principal, List<Rational> Quotient)
    {
        public IEnumerable<Rational> Poles => Principal.Keys;
    }

    private const int MaxRootDegree = 16;

    // R(x) P^(h/2) with a square-free cubic or quartic P and odd h; null for every other integrand
    private static RootRational? RootIntegrand(Expression f, string x)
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
        if (!Walk(f, 1) || int.IsEvenInteger(halves) || Math.Abs(halves) > 5)
        {
            return null;
        }

        var P = pn.Scale(1 / pd[0]);
        if (PolyMath.Gcd(P, P.Derivative()).Degree > 0)
        {
            return null;
        }

        // R P^(h/2) = R P^((h+1)/2) / √P
        for (int j = halves; j > -1; j -= 2)
        {
            rest *= P.ToExpression(Expression.Variable(x));
        }

        for (int j = halves; j < -1; j += 2)
        {
            rest /= P.ToExpression(Expression.Variable(x));
        }

        if (!RationalFunctions.TryParse(rest.Tidy(), x, out var an, out var ad) || an.Degree > MaxRootDegree || ad.Degree > MaxRootDegree)
        {
            return null;
        }

        var lead = ad[ad.Degree];
        var N = Coefficients(an).Select(c => c / lead).ToArray();
        var D = Coefficients(ad).Select(c => c / lead).ToArray();

        // the roots of D with their multiplicities
        var multiplicity = new SortedDictionary<Rational, int>();
        var rem = D.ToList();
        var candidates = ad.Degree == 0 ? [] : ad.RationalRoots().Distinct().ToList();
        foreach (var p in candidates)
        {
            while (rem.Count > 1)
            {
                var (q, r) = Divide(rem, p);
                if (!r.IsZero)
                {
                    break;
                }

                rem = q;
                multiplicity[p] = multiplicity.GetValueOrDefault(p) + 1;
            }
        }

        if (rem.Count != 1)
        {
            return null;
        }

        // polynomial quotient
        var remainder = N.ToList();
        var quotient = Enumerable.Repeat(Rational.Zero, Math.Max(0, N.Length - D.Length + 1)).ToList();
        for (int i = remainder.Count - D.Length; i >= 0; i--)
        {
            var c = remainder[i + D.Length - 1];
            quotient[i] = c;
            for (int j = 0; j < D.Length; j++)
            {
                remainder[i + j] -= c * D[j];
            }
        }

        var principal = new SortedDictionary<Rational, Rational[]>();
        foreach (var (p, m) in multiplicity)
        {
            var num = Shift(N, p);
            var den = Shift(D, p);
            var series = new Rational[m];
            for (int j = 0; j < m; j++)
            {
                var v = j < num.Length ? num[j] : Rational.Zero;
                for (int i = 0; i < j; i++)
                {
                    v -= m + j - i < den.Length ? series[i] * den[m + j - i] : Rational.Zero;
                }

                series[j] = v / den[m];
            }

            principal[p] = series.Reverse().ToArray();
        }

        return new RootRational(P, N, D, principal, quotient);

        static (List<Rational> Quotient, Rational Remainder) Divide(List<Rational> c, Rational p)
        {
            var q = new Rational[c.Count - 1];
            var carry = c[^1];
            for (int i = c.Count - 2; i >= 0; i--)
            {
                q[i] = carry;
                carry = c[i] + p * carry;
            }

            return (q.ToList(), carry);
        }
    }

    /// <summary>
    /// The reduction modulo derivatives: $\frac{R}{\sqrt P} = \frac{\lambda_0 + \lambda_1x + \lambda_2x^2 + \sum_p\frac{c_p}{x - p}}{\sqrt P} + (\sqrt P\,W)'$,
    /// $\lambda_2 = 0$ for a cubic, simple poles $p$ with $P(p) \ne 0$. It uses $(x^m\sqrt P)' = \frac{mx^{m-1}P + x^mP'/2}{\sqrt P}$ for powers and, with
    /// $P = \sum_j b_j(x - p)^j$, $\left(\frac{\sqrt P}{(x - p)^m}\right)' = \sum_j b_j\left(\frac j2 - m\right)\frac{(x - p)^{j - m - 1}}{\sqrt P}$ for poles
    /// (at a root of $P$, where $b_0 = 0$, even the simple pole is removed).
    /// </summary>
    private sealed class ReducedRoot
    {
        public Rational L0, L1, L2;
        public SortedDictionary<Rational, Rational> Simple = [];
        // W = Σ WPower[m] x^m + Σ WPole[(p, k)] (x - p)^-k
        public Dictionary<int, Rational> WPower = [];
        public Dictionary<(Rational P, int K), Rational> WPole = [];

        public static ReducedRoot Of(RootRational f)
        {
            var result = new ReducedRoot();
            var P = Coefficients(f.P);
            int degree = f.P.Degree;
            var poly = new List<Rational>(f.Quotient);
            void AddPower(int power, Rational value)
            {
                while (poly.Count <= power)
                {
                    poly.Add(Rational.Zero);
                }

                poly[power] += value;
            }

            foreach (var (p, principal) in f.Principal)
            {
                var c = principal.ToArray();
                var b = Shift(P, p);
                var atRoot = b[0].IsZero;
                for (int k = c.Length; k >= (atRoot ? 1 : 2); k--)
                {
                    if (c[k - 1].IsZero)
                    {
                        continue;
                    }

                    int m = atRoot ? k : k - 1;
                    int first = atRoot ? 1 : 0;
                    var alpha = c[k - 1] / (b[first] * new Rational(first - 2 * m, 2));
                    result.WPole[(p, m)] = result.WPole.GetValueOrDefault((p, m)) + alpha;
                    for (int j = first; j <= degree; j++)
                    {
                        var beta = alpha * b[j] * new Rational(j - 2 * m, 2);
                        int e = j - m - 1;
                        if (e < 0)
                        {
                            c[-e - 1] -= beta;
                        }
                        else
                        {
                            // -β (x - p)^e
                            var power = new Rational[e + 1];
                            power[e] = -beta;
                            var expanded = Shift(power, -p);
                            for (int i = 0; i <= e; i++)
                            {
                                AddPower(i, expanded[i]);
                            }
                        }
                    }
                }

                if (!atRoot && c.Length > 0 && !c[0].IsZero)
                {
                    result.Simple[p] = c[0];
                }
            }

            for (int n = poly.Count - 1; n >= degree - 1; n--)
            {
                if (poly[n].IsZero)
                {
                    continue;
                }

                int m = n - degree + 1;
                var alpha = poly[n] / (P[degree] * (m + new Rational(degree, 2)));
                result.WPower[m] = result.WPower.GetValueOrDefault(m) + alpha;
                for (int j = 0; j <= degree; j++)
                {
                    // α (m x^(m-1) P + x^m P'/2)
                    if (j + m - 1 >= 0)
                    {
                        poly[j + m - 1] -= alpha * P[j] * (m + new Rational(j, 2));
                    }
                }
            }

            result.L0 = poly.Count > 0 ? poly[0] : Rational.Zero;
            result.L1 = poly.Count > 1 ? poly[1] : Rational.Zero;
            result.L2 = poly.Count > 2 ? poly[2] : Rational.Zero;
            return result;
        }

        public ReducedRoot Copy() => new()
        {
            L0 = L0,
            L1 = L1,
            L2 = L2,
            Simple = new(Simple),
            WPower = new(WPower),
            WPole = new(WPole),
        };

        // x² through 1, x and 1/(x - r) at a root r of the quartic: (√P/(x - r))' = (-b₁/2 /(x - r) + b₃/2 (x - r) + b₄ (x - r)²)/√P
        public ReducedRoot WithoutSquare(Polynomial<Rational> P, Rational r)
        {
            var result = Copy();
            if (L2.IsZero)
            {
                return result;
            }

            var b = Shift(Coefficients(P), r);
            var half = new Rational(1, 2);
            var scale = L2 / b[4];
            result.L2 = Rational.Zero;
            result.WPole[(r, 1)] = result.WPole.GetValueOrDefault((r, 1)) + scale;
            result.Simple[r] = result.Simple.GetValueOrDefault(r) + scale * b[1] * half;
            result.L1 += L2 * 2 * r - scale * b[3] * half;
            result.L0 += scale * b[3] * half * r - L2 * r * r;
            return result;
        }

        // the terms √P W of the reduction
        public void AddAlgebraic(Primitive terms)
        {
            foreach (var (m, c) in WPower.OrderBy(t => t.Key).Where(t => !t.Value.IsZero))
            {
                terms.AddAlgebraic(Expression.Constant(c), v => Expression.Pow(v, Expression.Constant(m)), Expression.Constant(Rational.Zero));
            }

            foreach (var ((p, k), c) in WPole.OrderBy(t => t.Key).Where(t => !t.Value.IsZero))
            {
                var lambda2 = k == 1 ? p : k == 2 ? Rational.One : Rational.Zero;
                terms.AddAlgebraic(Expression.Constant(c),
                    v => k == 1 ? 1 / (v - Expression.Constant(p)) : Expression.Pow(v - Expression.Constant(p), Expression.Constant(-k)),
                    Expression.Constant(lambda2));
            }
        }
    }

    private static Expression Constant(Rational v) => Expression.Constant(v);

    private static (Expression? Phi, int Quarters) Angle(Expression phi) =>
        phi is ConstantExpression { Value.IsZero: true } ? (null, 0) : (phi, 0);

    // the amplitude arcsin √q for q in [0, 1]
    private static (Expression? Phi, int Quarters) Sine(Rational q) =>
        q.IsZero ? (null, 0) : q.IsOne ? (null, 1) : (Expression.Asin(Expression.Sqrt(Constant(q))).Tidy(), 0);

    private static string Latex(Rational v) => LatexFormatter.Format(v);

    // the intervals between consecutive cuts inside (from, to)
    private static List<(Rational? From, Rational? To)> Cut((Rational? From, Rational? To) i, IEnumerable<Rational> cuts)
    {
        var pieces = new List<(Rational?, Rational?)>();
        var from = i.From;
        foreach (var c in cuts.Order().Where(c => (i.From is not { } l || c > l) && (i.To is not { } u || c < u)))
        {
            pieces.Add((from, c));
            from = c;
        }

        pieces.Add((from, i.To));
        return pieces;
    }

    // A component of P > 0 is one interval or, through infinity, the two unbounded ones (upper one first). Its pieces between the poles
    // are the forms, the outer pieces first; the two outer ones are one form where the builder allows it.
    private static List<RootForm> Assemble(List<(Rational? From, Rational? To)[]> components, IEnumerable<Rational> poles,
        Func<int, (Rational? From, Rational? To)[], RootForm?> build)
    {
        var forms = new List<RootForm>();
        var cuts = poles.ToList();
        for (int c = 0; c < components.Count; c++)
        {
            var pieces = components[c].Select(i => Cut(i, cuts)).ToList();
            foreach (var p in pieces)
            {
                // outer pieces first
                if (p[^1].To is null)
                {
                    p.Reverse();
                }
            }

            if (pieces.Count == 2)
            {
                if (build(c, [pieces[0][0], pieces[1][0]]) is { } joined)
                {
                    forms.Add(joined);
                    pieces[0].RemoveAt(0);
                    pieces[1].RemoveAt(0);
                }
            }

            foreach (var i in pieces.SelectMany(p => p))
            {
                if (build(c, [i]) is { } form)
                {
                    forms.Add(form);
                }
            }
        }

        return forms;
    }

    // the forms of the integrand, the default (an unbounded interval, or else the upper one) first
    private static List<RootForm> RootForms(RootRational f)
    {
        var P = f.P;
        var reduced = ReducedRoot.Of(f);
        var roots = P.RationalRoots().Distinct().OrderDescending().ToList();
        var a = P[P.Degree];
        var poles = f.Poles.ToList();
        if (P.Degree == 4)
        {
            if (roots.Count == 4)
            {
                return FourRoots(P, reduced, roots, poles);
            }

            var factors = Quiet(() => PolynomialRoots.FactorSquarefree(P)).Select(t => t.Factor).ToList();
            var quadratics = factors.Where(q => q.Degree == 2).Select(q => (B: q[1] / q[2], C: q[0] / q[2])).ToList();
            if (quadratics.Any(q => q.B * q.B - 4 * q.C >= 0))
            {
                return [];
            }

            if (roots.Count == 2 && quadratics is [var (b, c)])
            {
                return TwoRootsAndPair(P, reduced, roots[0], roots[1], b, c, poles);
            }

            return roots.Count == 0 && a > 0 ? TwoPairs(P, reduced, factors, quadratics, poles) : [];
        }

        if (roots.Count == 3)
        {
            return ThreeRoots(P, reduced, roots, poles);
        }

        if (roots.Count != 1)
        {
            return [];
        }

        var r = roots[0];
        var (b1, c1) = (P[2] / a + r, P[1] / a + r * (P[2] / a + r));
        return b1 * b1 - 4 * c1 >= 0 ? [] : OneRootAndPair(P, reduced, r, b1, c1, poles);
    }

    private static List<RootForm> FourRoots(Polynomial<Rational> P, ReducedRoot reduced, List<Rational> roots, List<Rational> poles)
    {
        var a = P[4];
        var (r1, r2, r3, r4) = (roots[0], roots[1], roots[2], roots[3]);
        // a component from e1 to e4 (in the direction in which φ grows) with the outer roots e2, e3
        var components = new List<(Rational E1, Rational E2, Rational E3, Rational E4, (Rational? From, Rational? To)[] Intervals)>();
        if (a > 0)
        {
            components.Add((r1, r2, r3, r4, [(r1, null), (null, r4)]));
            components.Add((r3, r4, r1, r2, [(r3, r2)]));
        }
        else
        {
            components.Add((r2, r3, r4, r1, [(r2, r1)]));
            components.Add((r4, r1, r2, r3, [(r4, r3)]));
        }

        return Assemble(components.Select(c => c.Intervals).ToList(), poles, (index, intervals) =>
        {
            var (e1, e2, e3, e4, _) = components[index];
            var red = reduced.WithoutSquare(P, e2);
            if (intervals.Length == 2 && !red.L1.IsZero)
            {
                return null;
            }

            var k2 = (e2 - e3) * (e1 - e4) / ((e1 - e3) * (e2 - e4));
            var terms = new Primitive(P, Expression.Sqrt(Constant(k2)).Tidy());
            var coefficient = (Constant(2) / Expression.Sqrt(Constant(a * (e1 - e3) * (e2 - e4)))).Tidy();
            var ends = intervals.SelectMany(i => new[] { i.From, i.To }).ToList();

            // direction -1: the roots in reverse order, so that φ grows against x
            var forward = Forward(e1, e2, e4);
            var backward = Forward(e4, e3, e1);
            string substitution = "";
            Amplitude Forward(Rational f1, Rational f2, Rational f4)
            {
                var alpha = (f2 - f4) / (f1 - f4);
                Rational Square(Rational? t) => t is { } v ? alpha * (v - f1) / (v - f2) : alpha;
                return new Amplitude(v => Expression.Asin(Expression.Sqrt((Constant(alpha) * (v - Constant(f1)) / (v - Constant(f2))).Tidy())),
                    (t, _) => Sine(Square(t)), Square);
            }

            string Name(int direction)
            {
                var (f1, f2, f4) = direction > 0 ? (e1, e2, e4) : (e4, e3, e1);
                return $@"\sin^2\varphi = \frac{{{Latex((f2 - f4) / (f1 - f4))}\,(x - ({Latex(f1)}))}}{{x - ({Latex(f2)})}},\; k^2 = {Latex(k2)}";
            }

            // ∫ with characteristic n: the direction in which Π stays finite on the intervals
            void Third(Rational? pole, Rational coefficientOfIntegral)
            {
                foreach (var direction in new[] { 1, -1 })
                {
                    var (f1, f2, f3, f4) = direction > 0 ? (e1, e2, e3, e4) : (e4, e3, e2, e1);
                    var amp = direction > 0 ? forward : backward;
                    var n = (f1 - f4) / (f2 - f4);
                    var d = f1 - f2;
                    var kappa = (Constant(direction * coefficientOfIntegral) * coefficient).Tidy();
                    var m = pole is { } p ? n * (f2 - p) / (f1 - p) : n;
                    if (ends.Any(t => m * amp.Square!(t) > 1))
                    {
                        continue;
                    }

                    var (first, third) = pole is { } q
                        ? (1 / (f2 - q), -d / ((f1 - q) * (f2 - q)))
                        : (f2, d);
                    terms.Add(kappa * Constant(first), amp);
                    terms.Add(kappa * Constant(third), amp, n: Constant(m), characteristic: m);
                    substitution = $@"{Name(direction)},\; n = {Latex(m)}";
                    return;
                }

                throw new NotSupportedException();
            }

            try
            {
                terms.Add(Constant(red.L0) * coefficient, forward);
                if (!red.L1.IsZero)
                {
                    Third(null, red.L1);
                }

                foreach (var (p, c) in red.Simple.Where(t => !t.Value.IsZero))
                {
                    if (p == e2 || p == e3)
                    {
                        // 1/(x - f₂) = (1 - n sin²φ)/(f₁ - f₂) and ∫ sin²φ/Δ = (F - E)/k²
                        var direction = p == e2 ? 1 : -1;
                        var (f1, f4) = direction > 0 ? (e1, e4) : (e4, e1);
                        var amp = direction > 0 ? forward : backward;
                        var n = (f1 - f4) / (p - f4);
                        var kappa = (Constant(direction * c / (f1 - p)) * coefficient).Tidy();
                        terms.Add(kappa * Constant(1 - n / k2), amp);
                        terms.Add(kappa * Constant(n / k2), amp, second: true);
                    }
                    else if (p == e1 || p == e4)
                    {
                        return null;
                    }
                    else
                    {
                        Third(p, c);
                    }
                }
            }
            catch (NotSupportedException)
            {
                return null;
            }

            red.AddAlgebraic(terms);
            return new RootForm(intervals, terms, substitution.Length > 0 ? substitution : Name(1));
        });
    }

    private static List<RootForm> ThreeRoots(Polynomial<Rational> P, ReducedRoot reduced, List<Rational> roots, List<Rational> poles)
    {
        var a = P[3];
        int sigma = a > 0 ? 1 : -1;
        var (e1, e2, e3) = a > 0 ? (roots[0], roots[1], roots[2]) : (roots[2], roots[1], roots[0]);
        var k2 = (e2 - e3) / (e1 - e3);
        var modulus = Expression.Sqrt(Constant(k2)).Tidy();
        var scale = (Constant(2 * sigma) / Expression.Sqrt(Constant(a * (e1 - e3)))).Tidy();

        List<(Rational? From, Rational? To)[]> components =
            [[a > 0 ? (e1, null) : (null, e1)], [a > 0 ? (e3, e2) : (e2, e3)]];
        return Assemble(components, poles, (index, intervals) =>
        {
            var terms = new Primitive(P, modulus);
            var ends = intervals.SelectMany(i => new[] { i.From, i.To }).ToList();
            bool unbounded = index == 0;
            Amplitude Make(Func<Expression, Expression> square, Func<Rational?, Rational> at) =>
                new(v => Expression.Asin(Expression.Sqrt(square(v).Tidy())), (t, _) => Sine(at(t)), at);

            // the substitution of the polynomial terms
            var main = unbounded
                ? Make(v => Constant(e1 - e3) / (v - Constant(e3)), t => t is { } v ? (e1 - e3) / (v - e3) : Rational.Zero)
                : Make(v => (v - Constant(e3)) / Constant(e2 - e3), t => (t!.Value - e3) / (e2 - e3));
            var kappa = unbounded ? (-scale).Tidy() : scale;
            var substitution = unbounded
                ? $@"\sin^2\varphi = \frac{{{Latex(e1 - e3)}}}{{x - ({Latex(e3)})}},\; k^2 = {Latex(k2)}"
                : $@"\sin^2\varphi = \frac{{x - ({Latex(e3)})}}{{{Latex(e2 - e3)}}},\; k^2 = {Latex(k2)}";

            terms.Add(kappa * Constant(reduced.L0 + reduced.L1 * e1), main);
            terms.Add(kappa * Constant(-reduced.L1 * (e1 - e3)), main, second: true);
            if (unbounded && !reduced.L1.IsZero)
            {
                terms.AddAlgebraic(Constant(2 * reduced.L1 / a), v => 1 / (v - Constant(e3)), Constant(Rational.Zero));
            }

            // the second substitution, from the other end of the interval
            var other = unbounded
                ? Make(v => (v - Constant(e1)) / (v - Constant(e2)), t => t is { } v ? (v - e1) / (v - e2) : Rational.One)
                : Make(v => Constant((e1 - e3) / (e2 - e3)) * (v - Constant(e2)) / (v - Constant(e1)), t => (e1 - e3) * (t!.Value - e2) / ((e2 - e3) * (t.Value - e1)));
            bool Finite(Rational m, Amplitude amp) => ends.All(t => m * amp.Square!(t) <= 1);

            foreach (var (p, c) in reduced.Simple.Where(t => !t.Value.IsZero))
            {
                var m = unbounded ? (p - e3) / (e1 - e3) : (e2 - e3) / (p - e3);
                if (Finite(m, main))
                {
                    var k = kappa * Constant(c);
                    if (unbounded)
                    {
                        terms.Add(k * Constant(-1 / (p - e3)), main);
                        terms.Add(k * Constant(1 / (p - e3)), main, n: Constant(m), characteristic: m);
                    }
                    else
                    {
                        terms.Add(k * Constant(1 / (e3 - p)), main, n: Constant(m), characteristic: m);
                    }
                }
                else
                {
                    var (first, third, characteristic) = unbounded
                        ? (1 / (e2 - p), (e2 - e1) / ((e1 - p) * (e2 - p)), (e2 - p) / (e1 - p))
                        : (1 / (e1 - p), (e1 - e2) / ((e2 - p) * (e1 - p)), k2 * (e1 - p) / (e2 - p));
                    if (!Finite(characteristic, other))
                    {
                        return null;
                    }

                    var k = (-kappa * Constant(c)).Tidy();
                    terms.Add(k * Constant(first), other);
                    terms.Add(k * Constant(third), other, n: Constant(characteristic), characteristic: characteristic);
                }
            }

            reduced.AddAlgebraic(terms);
            return new RootForm(intervals, terms, substitution);
        });
    }

    private static string Interval((Rational? From, Rational? To) i) =>
        $@"({(i.From is { } a ? Latex(a) : @"-\infty")}, {(i.To is { } b ? Latex(b) : @"\infty")})";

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
            return RootIntegrand(f, x) is { } g && RootForms(g) is [var form, ..]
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
        if (RootIntegrand(f, x) is not { } g || RootForms(g).FirstOrDefault(h => h.Covers(a, b)) is not { } form)
        {
            return null;
        }

        // a third-kind integrand may still be elementary (symmetric or pseudo-elliptic): keep that antiderivative. Only tried for cubics
        // and four rational roots with simple poles: otherwise the search for an elementary one can take minutes, and the elliptic form is as correct
        if (form.Terms.HasThirdKind && g.Principal.Values.All(c => c.Length == 1) && (g.P.Degree == 3 || g.P.RationalRoots().Distinct().Count() == 4) && Quiet(() => TryIntegrate(f, x)) is { } elementary && !HasEllipticFunction(elementary))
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

    internal static bool HasEllipticFunction(Expression e) =>
        e is FunctionExpression { FunctionName: var name } && name.StartsWith("Elliptic", StringComparison.OrdinalIgnoreCase)
        || e.GetChildren().Any(HasEllipticFunction);

    private static bool NoRealRoot(Polynomial<Rational> P)
    {
        // Cauchy's bound
        var bound = Coefficients(P).Max(c => Rational.Abs(c / P[P.Degree])) + 1;
        return Polynomial.CountRoots(P.SturmSequence(), -bound, bound) == 0;
    }

    /// <summary>
    /// Whether $\int_a^b$ (<c>null</c>: infinity) over $R(x)P(x)^{h/2}$ diverges, decided from the integrand alone, with $[a, b]$ in the closure of
    /// an interval where $P \gt 0$: a pole $p \in [a, b]$ of the reduced $R/\sqrt P$ (no principal value), or an infinite end where $R/\sqrt P$ decays
    /// no faster than $1/x$.
    /// </summary>
    internal static bool EllipticDiverges(Expression f, string x, Rational? a, Rational? b)
    {
        if (RootIntegrand(f, x) is not { } g || g.N.Length == 1 && g.N[0].IsZero)
        {
            return false;
        }

        var (P, roots) = (g.P, g.P.RationalRoots().Distinct().OrderDescending().ToList());
        var lead = P[P.Degree];
        // the intervals where P > 0; only for radicands whose real roots are all rational
        var pair = P.Degree - roots.Count == 2;
        if (pair && roots.Count == 1)
        {
            var (s, t) = (P[2] / lead + roots[0], P[1] / lead + roots[0] * (P[2] / lead + roots[0]));
            pair = s * s - 4 * t < 0;
        }
        else if (pair)
        {
            pair = Quiet(() => PolynomialRoots.FactorSquarefree(P)).Any(q => q.Factor.Degree == 2 && q.Factor[1] * q.Factor[1] < 4 * q.Factor[0] * q.Factor[2]);
        }

        (Rational? From, Rational? To)[] positive = (P.Degree, roots.Count) switch
        {
            (4, 4) => lead > 0 ? [(roots[0], null), (null, roots[3]), (roots[2], roots[1])] : [(roots[1], roots[0]), (roots[3], roots[2])],
            (4, 2) when pair => lead > 0 ? [(roots[0], null), (null, roots[1])] : [(roots[1], roots[0])],
            (4, 0) when lead > 0 && NoRealRoot(P) => [(null, null)],
            (3, 3) => lead > 0 ? [(roots[0], null), (roots[2], roots[1])] : [(null, roots[2]), (roots[1], roots[0])],
            (3, 1) when pair => [lead > 0 ? (roots[0], null) : (null, roots[0])],
            _ => [],
        };
        if (!positive.Any(i => (i.From is not { } from || a is { } l && l >= from) && (i.To is not { } to || b is { } u && u <= to)))
        {
            return false;
        }

        if (g.Poles.Any(p => (a is null || a <= p) && (b is null || p <= b)))
        {
            return true;
        }

        return (a is null || b is null) && 2 * (g.N.Length - g.D.Length) >= P.Degree - 2;
    }

    /// <summary>The elliptic antiderivative that is valid on $[a, b]$, or <c>null</c> if the integrand is not one of the forms at the roots.</summary>
    internal static Expression? EllipticOnInterval(Expression f, string x, Rational a, Rational b) =>
        FormCovering(f.Tidy(), x, Rational.Min(a, b), Rational.Max(a, b)) is { } form ? RootAntiderivative(form, x) : null;

    /// <summary>
    /// $\int_a^b$ with $[a, b]$ (<c>null</c>: infinity) inside the closure of one interval where $P \gt 0$, from the values of the antiderivative at the ends;
    /// <c>null</c> for other integrands and where the integral diverges.
    /// </summary>
    internal static Expression? EllipticDefinite(Expression f, string x, Rational? a, Rational? b)
    {
        if (EllipticDiverges(f, x, a, b) || FormCovering(f, x, a, b) is not { } form)
        {
            return null;
        }

        Expression? value = a is null && b is null && form.WholeLine is { } whole ? whole
            : form.Value(b, 1) is { } upper && form.Value(a, -1) is { } lower ? (upper - lower).Tidy() : null;
        if (value is null)
        {
            return null;
        }

        RootAntiderivative(form, x);
        Steps.AddFormula("Values at the ends", $@"\int = {value.ToLatex()}");
        return value;
    }
}
