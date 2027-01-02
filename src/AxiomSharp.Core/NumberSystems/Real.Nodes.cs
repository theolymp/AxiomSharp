#nullable enable

using System.Numerics;
using AxiomSharp.Core.Solving;
using Expression = AxiomSharp.Core.Expressions.Expression;

namespace AxiomSharp.Core.NumberSystems;

// Lazy forms of Real (everything that is not a rational or a surd sum) and the elementary functions that build them.
public abstract partial class Real
{
    private abstract class LazyReal : Real
    {
        public abstract Expression ToExpr();
    }

    private sealed class PiNode : LazyReal
    {
        public static readonly PiNode Instance = new();

        private protected override Iv Compute(int bits)
        {
            int d = Digits(bits);
            var v = RationalMath.Pi(d);
            var e = Eps(d);
            return Round(v - e, v + e, bits + 2);
        }

        public override Expression ToExpr() => Expression.Pi;
    }

    private sealed class ENode : LazyReal
    {
        public static readonly ENode Instance = new();

        private protected override Iv Compute(int bits)
        {
            int d = Digits(bits);
            var v = RationalMath.E(d);
            var e = Eps(d);
            return Round(v - e, v + e, bits + 2);
        }

        public override Expression ToExpr() => Expression.E;
    }

    // a real root of a polynomial with rational coefficients
    private sealed class RootOfNode(RootOfExpression root) : LazyReal
    {
        public RootOfExpression Definition { get; } = root;

        private protected override Iv Compute(int bits)
        {
            var (value, error) = Definition.Approximate(Digits(bits));
            return Round(value.Re - error, value.Re + error, bits + 2);
        }

        public override Expression ToExpr() => Definition;
    }

    private sealed class NegNode(Real a) : LazyReal
    {
        public Real A { get; } = a;

        private protected override Iv Compute(int bits)
        {
            var iv = A.Enclose(bits);
            return new(-iv.Hi, -iv.Lo);
        }

        public override Expression ToExpr() => -A.ToExpression();
    }

    private sealed class AddNode(Real a, Real b) : LazyReal
    {
        public Real A { get; } = a;
        public Real B { get; } = b;

        private protected override Iv Compute(int bits)
        {
            var x = A.Enclose(bits + 2);
            var y = B.Enclose(bits + 2);
            return Round(x.Lo + y.Lo, x.Hi + y.Hi, bits + 2);
        }

        public override Expression ToExpr() => A.ToExpression() + B.ToExpression();
    }

    private sealed class MulNode(Real a, Real b) : LazyReal
    {
        public Real A { get; } = a;
        public Real B { get; } = b;

        private protected override Iv Compute(int bits)
        {
            int ma = MagBits(A.Enclose(8));
            int mb = MagBits(B.Enclose(8));
            var x = A.Enclose(bits + mb + 3);
            var y = B.Enclose(bits + ma + 3);
            var p1 = x.Lo * y.Lo;
            var p2 = x.Lo * y.Hi;
            var p3 = x.Hi * y.Lo;
            var p4 = x.Hi * y.Hi;
            var lo = Mn(Mn(p1, p2), Mn(p3, p4));
            var hi = Mx(Mx(p1, p2), Mx(p3, p4));
            return Round(lo, hi, bits + 2);
        }

        public override Expression ToExpr()
            => A is RationalReal { Q.IsInteger: false } q
                ? Expression.Constant(q.Q.Numerator) * B.ToExpression() / Expression.Constant(q.Q.Denominator)
                : A.ToExpression() * B.ToExpression();
    }

    private sealed class InvNode(Real a) : LazyReal
    {
        public Real A { get; } = a;

        private protected override Iv Compute(int bits)
        {
            // the sign is decided first: an algebraic divisor may need more digits than the cut-off
            int cut = CutoffBits;
            int b = bits + 8;
            var first = A.Enclose(b);
            if (first.Lo.Numerator.Sign <= 0 && first.Hi.Numerator.Sign >= 0)
            {
                int? sign = SignWithin(A, cut);
                if (sign == 0)
                {
                    throw new DivideByZeroException("The divisor is zero.");
                }

                if (sign is not null)
                {
                    cut = MaxProofBits + 64;
                }
            }
            Iv c;
            while (true)
            {
                c = A.Enclose(b);
                if (c.Lo.Numerator.Sign > 0 || c.Hi.Numerator.Sign < 0)
                {
                    break;
                }

                if (b >= cut)
                {
                    throw new DivideByZeroException($"The divisor cannot be distinguished from zero within {ComparisonDigits} digits.");
                }

                b = Math.Min(b * 2, cut);
            }
            var min = Mn(Rational.Abs(c.Lo), Rational.Abs(c.Hi));
            int need = bits + 2 * InvMagBits(min) + 3;
            if (need > b)
            {
                c = A.Enclose(need);
                if (c.Lo.Numerator.Sign <= 0 && c.Hi.Numerator.Sign >= 0)
                {
                    throw new DivideByZeroException("The divisor cannot be distinguished from zero.");
                }
            }
            return Round(c.Hi.Reciprocal(), c.Lo.Reciprocal(), bits + 2);
        }

        public override Expression ToExpr() => Expression.Constant(Rational.One) / A.ToExpression();
    }

    // monotone increasing functions on an interval, evaluated at both end points
    private abstract class MonotoneNode(Real a) : LazyReal
    {
        public Real A { get; } = a;

        protected abstract Rational F(Rational x, int digits);

        protected virtual Rational Domain(Rational x) => x;

        protected virtual int GuardHint(Iv arg) => 8;

        private protected override Iv Compute(int bits)
        {
            int guard = GuardHint(A.Enclose(16));
            return Refine(bits, guard, cb =>
            {
                var c = A.Enclose(cb);
                int d = Digits(bits + 2);
                var e = Eps(d);
                var lo = F(Domain(c.Lo), d) - e;
                var hi = F(Domain(c.Hi), d) + e;
                return Round(lo, hi, bits + 2);
            });
        }
    }

    private sealed class SqrtNode(Real a) : MonotoneNode(a)
    {
        protected override Rational F(Rational x, int digits) => RationalMath.Sqrt(x, digits);
        protected override Rational Domain(Rational x) => x.IsNegative ? Rational.Zero : x;

        private protected override Iv Compute(int bits)
        {
            var iv = base.Compute(bits);
            return iv.Lo.IsNegative ? new(Rational.Zero, iv.Hi) : iv;
        }

        public override Expression ToExpr() => Expression.Sqrt(A.ToExpression());
    }

    private sealed class RootNode(Real a, int k) : MonotoneNode(a)
    {
        public int K { get; } = k;
        protected override Rational F(Rational x, int digits) => RationalMath.Root(x, K, digits);
        protected override Rational Domain(Rational x) => K % 2 == 0 && x.IsNegative ? Rational.Zero : x;
        public override Expression ToExpr() => Expression.Pow(A.ToExpression(), Expression.Constant(new Rational(1, K)));
    }

    private sealed class ExpNode(Real a) : MonotoneNode(a)
    {
        protected override Rational F(Rational x, int digits) => RationalMath.Exp(x, digits);
        protected override int GuardHint(Iv arg) => 8 + (int)Math.Max(0, Math.Ceiling(arg.Hi.ToDouble() * 1.4427)) + 4;

        private protected override Iv Compute(int bits)
        {
            var iv = base.Compute(bits);
            return iv.Lo.Numerator.Sign < 0 ? new(Rational.Zero, iv.Hi) : iv;
        }

        public override Expression ToExpr() => Expression.Exp(A.ToExpression());
    }

    private sealed class LnNode(Real a) : MonotoneNode(a)
    {
        protected override Rational F(Rational x, int digits) => RationalMath.Ln(x, digits);

        protected override Rational Domain(Rational x)
            => x.Numerator.Sign > 0 ? x : throw new ArgumentOutOfRangeException(nameof(x), "The logarithm needs a positive argument that is provably positive at this precision.");

        protected override int GuardHint(Iv arg) => 8 + (arg.Lo.Numerator.Sign > 0 ? InvMagBits(arg.Lo) : 8);
        public override Expression ToExpr() => Expression.Log(A.ToExpression());
    }

    // W_0 increases and W_-1 decreases; an end of the enclosure below -1/e is moved to the branch point
    private sealed class LambertNode(Real a, bool lower) : LazyReal
    {
        private protected override Iv Compute(int bits) => Refine(bits, 8, cb =>
        {
            var c = a.Enclose(cb);
            int d = Digits(bits + 2);
            var e = Eps(d);
            var left = RationalMath.Lambert(c.Lo, d, lower, clamp: true);
            var right = RationalMath.Lambert(c.Hi, d, lower, clamp: false);
            return lower ? Round(right - e, left + e, bits + 2) : Round(left - e, right + e, bits + 2);
        });

        public override Expression ToExpr() => lower ? Expression.LambertWm1(a.ToExpression()) : Expression.LambertW(a.ToExpression());
    }

    // Li_s increases on (-inf, 1] for s >= 2; an end of the enclosure above 1 is moved to the branch point
    private sealed class PolyLogNode(int order, Real a) : MonotoneNode(a)
    {
        private static ArgumentOutOfRangeException NoRealValue(Real x) =>
            new(nameof(x), "The polylogarithm has real values only for x <= 1.");

        protected override Rational F(Rational x, int digits) => RationalMath.PolyLog(order, x, digits);

        protected override Rational Domain(Rational x) => x > Rational.One ? Rational.One : x;

        private protected override Iv Compute(int bits)
        {
            if (A.Enclose(bits + 8).Lo > Rational.One)
            {
                throw NoRealValue(A);
            }

            return base.Compute(bits);
        }

        public override Expression ToExpr() => Expression.PolyLog(order, A.ToExpression());
    }

    // smooth bounded functions with Lipschitz constant 1
    private abstract class LipschitzNode(Real a, bool bounded) : LazyReal
    {
        public Real A { get; } = a;

        protected abstract Rational F(Rational x, int digits);

        private protected override Iv Compute(int bits)
        {
            var c = A.Enclose(bits + 4);
            int d = Digits(bits + 4);
            var mid = (c.Lo + c.Hi) / 2;
            var rad = (c.Hi - c.Lo) / 2 + Eps(d);
            var v = F(mid, d);
            Rational lo = v - rad, hi = v + rad;
            if (bounded)
            {
                if (lo < Rational.NegativeOne)
                {
                    lo = Rational.NegativeOne;
                }

                if (hi > Rational.One)
                {
                    hi = Rational.One;
                }
            }
            return Round(lo, hi, bits + 2);
        }
    }

    private sealed class SinNode(Real a) : LipschitzNode(a, true)
    {
        protected override Rational F(Rational x, int digits) => RationalMath.Sin(x, digits);
        public override Expression ToExpr() => Expression.Sin(A.ToExpression());
    }

    private sealed class CosNode(Real a) : LipschitzNode(a, true)
    {
        protected override Rational F(Rational x, int digits) => RationalMath.Cos(x, digits);
        public override Expression ToExpr() => Expression.Cos(A.ToExpression());
    }

    // |tanh'| <= 1
    private sealed class TanhNode(Real a) : LipschitzNode(a, true)
    {
        protected override Rational F(Rational x, int digits) => RationalMath.Tanh(x, digits);
        public override Expression ToExpr() => Expression.Tanh(A.ToExpression());
    }

    private sealed class AtanNode(Real a) : LipschitzNode(a, false)
    {
        protected override Rational F(Rational x, int digits) => RationalMath.Atan(x, digits);
        public override Expression ToExpr() => Expression.Atan(A.ToExpression());
    }

    #region Functions

    /// <summary>Principal branch $W_0$ of the Lambert $W$ function for $x \ge -1/e$.</summary>
    public static Real LambertW(Real x)
    {
        ArgumentNullException.ThrowIfNull(x);
        return x is RationalReal { Q.IsZero: true } ? x : new LambertNode(x, lower: false);
    }

    /// <summary>Lower real branch $W_{-1}$ of the Lambert $W$ function for $-1/e \le x \lt 0$.</summary>
    public static Real LambertWm1(Real x)
    {
        ArgumentNullException.ThrowIfNull(x);
        return new LambertNode(x, lower: true);
    }

    /// <summary>
    /// The polylogarithm $\operatorname{Li}_s(x)=\sum_{k\ge1}x^k/k^s$ of integer order for real $x\le1$ ($x\lt1$ for $s\le1$).
    /// $s=1$ is $-\ln(1-x)$ and $s\le0$ is the rational function $x A_n(x)/(1-x)^{n+1}$ with $n=-s$ and the Eulerian polynomial $A_n$,
    /// both composed from the other operations; $s\ge2$ is enclosed with <see cref="RationalMath.PolyLog"/> to the precision asked for.
    /// An argument that cannot be told apart from $1$ is taken as $1$.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">$x\gt1$, $x=1$ with $s\le1$, or $s$ outside $-100\ldots1000$.</exception>
    public static Real PolyLog(int order, Real x)
    {
        ArgumentNullException.ThrowIfNull(x);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(order, 1000);
        ArgumentOutOfRangeException.ThrowIfLessThan(order, -100);
        var rest = One - x;
        var sign = TrySignCore(rest);
        if (sign < 0 || (sign == 0 && order <= 1))
        {
            throw new ArgumentOutOfRangeException(nameof(x), "The polylogarithm has real values only for x <= 1 (x < 1 for orders below 2).");
        }

        if (x is RationalReal { Q.IsZero: true })
        {
            return Zero;
        }

        if (order >= 2)
        {
            return new PolyLogNode(order, x);
        }

        if (order == 1)
        {
            return -Ln(rest);
        }

        if (order == 0)
        {
            return x / rest;
        }

        var row = RationalMath.EulerianNumbers(-order);
        var value = Zero;
        for (int m = row.Length - 1; m >= 0; m--)
        {
            value = value * x + Of(new Rational(row[m]));
        }

        return x * value / Pow(rest, 1 - order);
    }

    private static readonly Rational s_half = Rational.Half;

    /// <summary>$\sqrt{x}$. Exact for rationals ($\sqrt8 = 2\sqrt2$) and for denestable $\sqrt{a+b\sqrt d}$; negative arguments throw <see cref="ArgumentOutOfRangeException"/>.</summary>
    public static Real Sqrt(Real x)
    {
        ArgumentNullException.ThrowIfNull(x);
        var sign = TrySignCore(x);
        if (sign < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(x), "The square root of a negative real number is not real.");
        }

        switch (x)
        {
            case RationalReal r:
                return r.Q.IsZero ? Zero : SqrtOfRational(r.Q);
            case SurdReal s:
                return DenestSqrt(s) ?? DenestRoot(s, 2) ?? DenestSquareRoot(s, 0) ?? new SqrtNode(x);
            // √(a·a) = |a| for a square kept as a product
            case MulNode m when ReferenceEquals(m.A, m.B):
                return Abs(m.A);
            default:
                return sign == 0 ? Zero : DenestNested(x) ?? DenestTower(x) ?? DenestField(x) ?? new SqrtNode(x);
        }
    }

    // sqrt(a + c sqrt d) = sqrt(u) + sqrt(v) with u,v = (a ± t)/2, t = sqrt(a^2 - c^2 d), if t is rational
    /// <summary>
    /// $\sqrt{\alpha + \beta\sqrt\gamma}$ one level deeper, with $\alpha, \beta, \gamma$ sums of square roots and $\sqrt\gamma$ not among them: when
    /// $\delta = \sqrt{\alpha^2 - \beta^2\gamma}$ is again such a sum, $\sqrt{\alpha + \beta\sqrt\gamma} = \sqrt{\frac{\alpha + \delta}{2}} + \operatorname{sgn}\beta\sqrt{\frac{\alpha - \delta}{2}}$
    /// (both sides squared agree, as $\frac{\alpha + \delta}{2}\cdot\frac{\alpha - \delta}{2} = \frac{\beta^2\gamma}{4}$), for example
    /// $\sqrt{2 + \sqrt2 + 2\sqrt{1 + \sqrt2}} = 1 + \sqrt{1 + \sqrt2}$.
    /// </summary>
    private static Real? DenestNested(Real x)
    {
        if (x is not AddNode add)
        {
            return null;
        }

        if ((Split(add.A, add.B) ?? Split(add.B, add.A)) is not var (alpha, beta, gamma))
        {
            return null;
        }

        var square = AddExact(MulExact(alpha, alpha), Negate(MulExact(MulExact(beta, beta), gamma)));
        if (square.Sign < 0)
        {
            return null;
        }

        var delta = square is RationalReal q ? (q.Q.IsZero ? Zero : SqrtOfRational(q.Q)) : DenestSquareRoot(square, 0);
        if (delta is not (RationalReal or SurdReal))
        {
            return null;
        }

        var half = Of(new Rational(1, 2));
        var (u, v) = (MulExact(AddExact(alpha, delta), half), MulExact(AddExact(alpha, Negate(delta)), half));
        if (u.Sign < 0 || v.Sign < 0)
        {
            return null;
        }

        var (r1, r2) = (Sqrt(u), Sqrt(v));
        return beta.Sign < 0 ? r1 - r2 : r1 + r2;

        // exact α and a term β√γ with exact β, γ
        static (Real, Real, Real)? Split(Real exact, Real term)
        {
            if (exact is not (RationalReal or SurdReal))
            {
                return null;
            }

            return term switch
            {
                SqrtNode { A: RationalReal or SurdReal } s => (exact, One, s.A),
                MulNode { A: RationalReal or SurdReal, B: SqrtNode { A: RationalReal or SurdReal } s } m => (exact, m.A, s.A),
                MulNode { B: RationalReal or SurdReal, A: SqrtNode { A: RationalReal or SurdReal } s } m => (exact, m.B, s.A),
                NegNode { A: SqrtNode { A: RationalReal or SurdReal } s } => (exact, Negate(One), s.A),
                _ => null,
            };
        }
    }

    /// <summary>
    /// $\sqrt{\alpha + \beta\sqrt\gamma}$ two levels deep: $\alpha, \beta, \gamma$ lie in $K(n) = \{p + q\,n\}$ for one root $n = \sqrt{\gamma_0}$ of a sum of square roots
    /// ($p, q$ sums of square roots, $n^2 = \gamma_0$). The same formula applies, with $\delta = \sqrt{\alpha^2 - \beta^2\gamma}$ taken one level lower and required to lie in $K(n)$,
    /// for example $\sqrt{2 + \sqrt{1 + \sqrt2} + 2\sqrt{1 + \sqrt{1 + \sqrt2}}} = 1 + \sqrt{1 + \sqrt{1 + \sqrt2}}$.
    /// </summary>
    private static Real? DenestTower(Real x)
    {
        var terms = new List<Real>();
        void Flatten(Real r) { if (r is AddNode a) { Flatten(a.A); Flatten(a.B); } else { terms.Add(r); } }
        Flatten(x);
        // the outer root: a term β·√γ with γ not exact
        static (Real Beta, SqrtNode Root)? Outer(Real t) => t switch
        {
            SqrtNode { A: not (RationalReal or SurdReal) } s => (One, s),
            MulNode { A: RationalReal or SurdReal, B: SqrtNode { A: not (RationalReal or SurdReal) } s } m => (m.A, s),
            MulNode { B: RationalReal or SurdReal, A: SqrtNode { A: not (RationalReal or SurdReal) } s } m => (m.B, s),
            NegNode { A: SqrtNode { A: not (RationalReal or SurdReal) } s } => (Negate(One), s),
            _ => null,
        };
        int index = terms.FindIndex(t => Outer(t) is not null);
        if (index < 0 || terms.Skip(index + 1).Any(t => Outer(t) is not null))
        {
            return null;
        }

        var (beta, root) = Outer(terms[index])!.Value;
        // the inner root n = √γ₀ with exact γ₀, found in α or γ
        SqrtNode? n = null;
        void Find(Real r)
        {
            switch (r)
            {
                case SqrtNode { A: RationalReal or SurdReal } s: n ??= s; break;
                case AddNode a: Find(a.A); Find(a.B); break;
                case MulNode m: Find(m.A); Find(m.B); break;
                case NegNode g: Find(g.A); break;
            }
        }
        foreach (var t in terms)
        {
            Find(ReferenceEquals(t, terms[index]) ? root.A : t);
        }

        if (n is null)
        {
            return null;
        }

        var g0 = n.A;
        bool Same(SqrtNode s) => s.A is RationalReal or SurdReal && AddExact(s.A, Negate(g0)) is RationalReal { Q.IsZero: true };
        // p + q·n with exact p, q
        (Real P, Real Q)? Tower(Real r) => r switch
        {
            RationalReal or SurdReal => (r, Zero),
            SqrtNode s when Same(s) => (Zero, One),
            AddNode a when Tower(a.A) is var (p1, q1) && Tower(a.B) is var (p2, q2) => (AddExact(p1, p2), AddExact(q1, q2)),
            NegNode g when Tower(g.A) is var (p, q) => (Negate(p), Negate(q)),
            MulNode m when Tower(m.A) is var (p1, q1) && Tower(m.B) is var (p2, q2) => Mul((p1, q1), (p2, q2)),
            _ => null,
        };
        (Real, Real) Mul((Real P, Real Q) a, (Real P, Real Q) b) =>
            (AddExact(MulExact(a.P, b.P), MulExact(MulExact(a.Q, b.Q), g0)), AddExact(MulExact(a.P, b.Q), MulExact(a.Q, b.P)));
        (Real, Real) Sub((Real P, Real Q) a, (Real P, Real Q) b) => (AddExact(a.P, Negate(b.P)), AddExact(a.Q, Negate(b.Q)));
        Real Back((Real P, Real Q) a) => a.Q is RationalReal { Q.IsZero: true } ? a.P : a.P + a.Q * n;
        (Real, Real) alpha = (Zero, Zero);
        for (int i = 0; i < terms.Count; i++)
        {
            if (i == index)
            {
                continue;
            }

            if (Tower(terms[i]) is not { } t)
            {
                return null;
            }

            alpha = (AddExact(alpha.Item1, t.P), AddExact(alpha.Item2, t.Q));
        }
        if (Tower(root.A) is not { } gamma)
        {
            return null;
        }

        var b = (beta, Zero);
        var square = Sub(Mul(alpha, alpha), Mul(Mul(b, b), gamma));
        var sq = Back(square);
        if (sq.Sign < 0)
        {
            return null;
        }

        var deltaReal = sq.Sign == 0 ? Zero : Sqrt(sq);
        if (Tower(deltaReal) is not { } delta)
        {
            return null;
        }

        var half = (Of(new Rational(1, 2)), Zero);
        Real u = Back(Mul(half, (AddExact(alpha.Item1, delta.P), AddExact(alpha.Item2, delta.Q)))), v = Back(Mul(half, Sub(alpha, delta)));
        if (u.Sign < 0 || v.Sign < 0)
        {
            return null;
        }

        var (r1, r2) = (Sqrt(u), Sqrt(v));
        // only a real denesting: both roots one level lower than √γ
        if (r1 is SqrtNode { A: var a1 } && Tower(a1) is null || r2 is SqrtNode { A: var a2 } && Tower(a2) is null)
        {
            return null;
        }

        return beta.Sign < 0 ? r1 - r2 : r1 + r2;
    }

    /// <summary>
    /// $\sqrt x$ for $x$ in the field $K = \mathbb{Q}(\sqrt{p_1}, \dots)(n_1, \dots, n_k)$ spanned by the square roots $n_i = \sqrt{\gamma_i}$ in $x$, each $\gamma_i$ in the field of the roots before it.
    /// An element of the field at level $j$ is $a + b\,n_j$ with $a, b$ one level lower; its root is $\sqrt{\frac{a + \delta}{2}} \pm \sqrt{\frac{a - \delta}{2}}$ with
    /// $\delta = \sqrt{a^2 - b^2\gamma_j}$ one level lower, and for $b = 0$ either the root of $a$ one level lower or $n_j$ times the root of $a/\gamma_j$.
    /// The result lies in $K$, so no new roots appear; for example $\sqrt{2 + \sqrt2 + \sqrt3 + 2\sqrt{1 + \sqrt2}\sqrt{1 + \sqrt3}} = \sqrt{1 + \sqrt2} + \sqrt{1 + \sqrt3}$.
    /// </summary>
    private static Real? DenestField(Real x)
    {
        var roots = new List<SqrtNode>();
        bool Collect(Real r)
        {
            switch (r)
            {
                case RationalReal or SurdReal: return true;
                case SqrtNode s:
                    if (!Collect(s.A))
                    {
                        return false;
                    }

                    if (!roots.Any(n => ReferenceEquals(n, s) || n.A == s.A))
                    {
                        roots.Add(s);
                    }

                    return roots.Count <= 4;
                case AddNode a: return Collect(a.A) && Collect(a.B);
                case MulNode m: return Collect(m.A) && Collect(m.B);
                case NegNode g: return Collect(g.A);
                case InvNode i: return Collect(i.A);
                default: return false;
            }
        }
        if (!Collect(x) || roots.Count == 0)
        {
            return null;
        }

        int k = roots.Count;
        var gammas = new Real[k][];
        for (int i = 0; i < k; i++)
        {
            if (Elem(roots[i].A, i) is { } g)
            {
                gammas[i] = g;
            }
            else
            {
                return null;
            }
        }

        if (Elem(x, k) is not { } e || Root(e, k) is not { } root)
        {
            return null;
        }

        var result = Back(root, k);
        return result.Sign < 0 ? -result : result;

        static bool IsZero(Real r) => r is RationalReal { Q.IsZero: true };
        static Real[] Constant(Real r, int level) { var e = new Real[1 << level]; Array.Fill(e, Zero); e[0] = r; return e; }
        // x as an element of level j, built from the first j roots
        Real[]? Elem(Real r, int j)
        {
            switch (r)
            {
                case RationalReal or SurdReal: return Constant(r, j);
                case SqrtNode s:
                    int i = roots.FindIndex(n => ReferenceEquals(n, s) || n.A == s.A);
                    if (i < 0 || i >= j)
                    {
                        return null;
                    }

                    var unit = Constant(Zero, j);
                    unit[1 << i] = One;
                    return unit;
                case AddNode a: return Elem(a.A, j) is { } p && Elem(a.B, j) is { } q ? Add(p, q) : null;
                case MulNode m: return Elem(m.A, j) is { } p2 && Elem(m.B, j) is { } q2 ? Mul(p2, q2, j) : null;
                case NegNode g: return Elem(g.A, j) is { } p3 ? Scale(p3, Negate(One)) : null;
                case InvNode v: return Elem(v.A, j) is { } p4 ? Inv(p4, j) : null;
                default: return null;
            }
        }
        static Real[] Add(Real[] p, Real[] q) => [.. p.Select((c, i) => AddExact(c, q[i]))];
        static Real[] Scale(Real[] p, Real c) => [.. p.Select(t => MulExact(t, c))];
        static (Real[] A, Real[] B) Split(Real[] p) => (p[..(p.Length / 2)], p[(p.Length / 2)..]);
        static Real[] Join(Real[] a, Real[] b) => [.. a, .. b];
        Real[] Mul(Real[] p, Real[] q, int j)
        {
            if (j == 0)
            {
                return [MulExact(p[0], q[0])];
            }

            var ((a1, b1), (a2, b2)) = (Split(p), Split(q));
            return Join(Add(Mul(a1, a2, j - 1), Mul(Mul(b1, b2, j - 1), gammas[j - 1], j - 1)), Add(Mul(a1, b2, j - 1), Mul(b1, a2, j - 1)));
        }
        Real[]? Inv(Real[] p, int j)
        {
            if (j == 0)
            {
                return p[0] switch
                {
                    RationalReal { Q.IsZero: false } q => [Of(q.Q.Reciprocal())],
                    SurdReal s when InvertSurd(s) is { } i => [i],
                    _ => null,
                };
            }

            var (a, b) = Split(p);
            var norm = Add(Mul(a, a, j - 1), Scale(Mul(Mul(b, b, j - 1), gammas[j - 1], j - 1), Negate(One)));
            return Inv(norm, j - 1) is { } n ? Join(Mul(a, n, j - 1), Scale(Mul(b, n, j - 1), Negate(One))) : null;
        }
        Real Back(Real[] p, int j)
        {
            if (j == 0)
            {
                return p[0];
            }

            var (a, b) = Split(p);
            Real low = Back(a, j - 1), high = Back(b, j - 1);
            if (IsZero(high))
            {
                return low;
            }

            bool negative = high is RationalReal { Q.Numerator.Sign: < 0 };
            if (negative)
            {
                high = Negate(high);
            }

            var term = high is RationalReal { Q.IsOne: true } ? roots[j - 1] : high * roots[j - 1];
            return IsZero(low) ? (negative ? -term : term) : negative ? low - term : low + term;
        }
        // the non-negative root of p at level j, in the same field
        Real[]? Root(Real[] p, int j)
        {
            if (j == 0)
            {
                if (p[0].Sign < 0)
                {
                    return null;
                }

                return (p[0] is RationalReal q ? (q.Q.IsZero ? Zero : SqrtOfRational(q.Q)) : DenestSquareRoot(p[0], 0)) is { } r and (RationalReal or SurdReal) ? [r] : null;
            }
            var (a, b) = Split(p);
            var zero = Constant(Zero, j - 1);
            if (b.All(IsZero))
            {
                if (Root(a, j - 1) is { } low)
                {
                    return Join(low, zero);
                }

                return Inv(gammas[j - 1], j - 1) is { } g && Root(Mul(a, g, j - 1), j - 1) is { } c ? Join(zero, c) : null;
            }
            var square = Add(Mul(a, a, j - 1), Scale(Mul(Mul(b, b, j - 1), gammas[j - 1], j - 1), Negate(One)));
            if (Back(square, j - 1).Sign < 0 || Root(square, j - 1) is not { } delta)
            {
                return null;
            }

            var half = Of(new Rational(1, 2));
            Real[] u = Scale(Add(a, delta), half), v = Scale(Add(a, Scale(delta, Negate(One))), half);
            if (Back(u, j - 1).Sign < 0 || Back(v, j - 1).Sign < 0)
            {
                return null;
            }

            if (Root(Join(u, zero), j) is not { } r1 || Root(Join(v, zero), j) is not { } r2)
            {
                return null;
            }

            return Add(r1, Back(b, j - 1).Sign < 0 ? Scale(r2, Negate(One)) : r2);
        }
    }

    private static Real? DenestSqrt(SurdReal s)
    {
        var t = s.Terms;
        if (t.Length != 2 || !t[0].D.IsOne)
        {
            return null;
        }

        var a = t[0].C;
        var c = t[1].C;
        var disc = a * a - c * c * new Rational(t[1].D);
        if (disc.Numerator.Sign < 0)
        {
            return null;
        }

        var root = SqrtOfRational(disc);
        if (root is not RationalReal rt)
        {
            return null;
        }

        var u = (a + rt.Q) / 2;
        var v = (a - rt.Q) / 2;
        if (u.Numerator.Sign < 0 || v.Numerator.Sign < 0)
        {
            return null;
        }

        var su = SqrtOfRational(u.IsZero ? Rational.One : u);
        var sv = SqrtOfRational(v.IsZero ? Rational.One : v);
        if (u.IsZero)
        {
            su = Zero;
        }

        if (v.IsZero)
        {
            sv = Zero;
        }
        // positive root: for c > 0 both terms add, for c < 0 the larger root minus the smaller one
        var res = c.Numerator.Sign > 0 ? AddExact(su, sv) : AddExact(su, Negate(sv));
        return res.Sign >= 0 ? res : Negate(res);
    }

    /// <summary>$\sqrt[3]{x}$ (real cube root, defined for negative $x$).</summary>
    public static Real Cbrt(Real x) => Root(x, 3);

    /// <summary>The real $n$-th root $\sqrt[n]{x}$, $n \ge 1$; for even $n$ a negative $x$ throws; exact for perfect powers.</summary>
    public static Real Root(Real x, int n)
    {
        ArgumentNullException.ThrowIfNull(x);
        if (n < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(n), n, "The root index must be at least 1.");
        }

        if (n == 1)
        {
            return x;
        }

        if (n == 2)
        {
            return Sqrt(x);
        }

        var sign = TrySignCore(x);
        if (sign < 0)
        {
            if (n % 2 == 0)
            {
                throw new ArgumentOutOfRangeException(nameof(x), "An even root of a negative real number is not real.");
            }

            return Negate(Root(Negate(x), n));
        }
        if (sign == 0)
        {
            return Zero;
        }

        if (x is RationalReal r)
        {
            return RootOfRational(r.Q, n);
        }

        if (x is SurdReal s && DenestRoot(s, n) is { } denested)
        {
            return denested;
        }
        // an even root over more primes: first the square root one prime at a time, then the root of half the index
        if (x is SurdReal even && n % 2 == 0 && DenestSquareRoot(even, 0) is SurdReal half)
        {
            return Root(half, n / 2);
        }

        return new RootNode(x, n);
    }

    /// <summary>The real $n$-th root, same as <see cref="Root"/>.</summary>
    public static Real RootN(Real x, int n) => Root(x, n);

    /// <summary>$\sqrt{x^2 + y^2}$.</summary>
    public static Real Hypot(Real x, Real y) => Sqrt(x * x + y * y);

    /// <summary>$x^y$: exact for integer and rational exponents of exact bases, otherwise $e^{y\ln x}$ (needs $x \gt 0$).</summary>
    public static Real Pow(Real x, Real y)
    {
        ArgumentNullException.ThrowIfNull(x);
        ArgumentNullException.ThrowIfNull(y);
        if (y is RationalReal q)
        {
            if (q.Q.IsInteger && BigInteger.Abs(q.Q.Numerator) <= int.MaxValue)
            {
                return Pow(x, (int)q.Q.Numerator);
            }

            if (q.Q.Denominator <= int.MaxValue && BigInteger.Abs(q.Q.Numerator) <= int.MaxValue)
            {
                return Pow(Root(x, (int)q.Q.Denominator), (int)q.Q.Numerator);
            }
        }
        var sx = x.Sign;
        if (sx == 0)
        {
            var sy = y.Sign;
            if (sy > 0)
            {
                return Zero;
            }

            if (sy == 0)
            {
                return One;
            }

            throw new DivideByZeroException("Zero to a negative power.");
        }
        if (sx < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(x), "A negative base needs an integer or rational exponent with odd denominator.");
        }

        if (x is RationalReal { Q.IsOne: true })
        {
            return One;
        }

        return Exp(y * Ln(x));
    }

    /// <summary>$x^n$ for an integer exponent (exact for exact bases; $x^0 = 1$; a negative power of zero throws).</summary>
    public static Real Pow(Real x, int n)
    {
        ArgumentNullException.ThrowIfNull(x);
        if (n < 0)
        {
            return Invert(Pow(x, checked(-n)));
        }

        Real result = One;
        var b = x;
        while (n > 0)
        {
            if ((n & 1) != 0)
            {
                result = result * b;
            }

            n >>= 1;
            if (n > 0)
            {
                b = b * b;
            }
        }
        return result;
    }

    /// <summary>$x^n$.</summary>
    public Real Pow(int n) => Pow(this, n);

    /// <summary>$e^x$. $e^0 = 1$, $e^1 = e$ and $e^{\ln y} = y$ are exact.</summary>
    public static Real Exp(Real x)
    {
        ArgumentNullException.ThrowIfNull(x);
        if (x is RationalReal r)
        {
            if (r.Q.IsZero)
            {
                return One;
            }

            if (r.Q.IsOne)
            {
                return E;
            }
        }
        if (x is LnNode ln)
        {
            return ln.A;
        }

        return new ExpNode(x);
    }

    /// <summary>$e^x - 1$.</summary>
    public static Real ExpM1(Real x) => Exp(x) - One;

    /// <summary>$2^x$.</summary>
    public static Real Exp2(Real x) => Pow(Of(new Rational(2)), x);

    /// <summary>$2^x - 1$.</summary>
    public static Real Exp2M1(Real x) => Exp2(x) - One;

    /// <summary>$10^x$.</summary>
    public static Real Exp10(Real x) => Pow(Of(new Rational(10)), x);

    /// <summary>$10^x - 1$.</summary>
    public static Real Exp10M1(Real x) => Exp10(x) - One;

    /// <summary>Natural logarithm $\ln x$ for $x \gt 0$ ($\ln 1 = 0$, $\ln e = 1$, $\ln e^y = y$ exact); otherwise throws <see cref="ArgumentOutOfRangeException"/>.</summary>
    public static Real Ln(Real x)
    {
        ArgumentNullException.ThrowIfNull(x);
        if (x.Sign <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(x), "The logarithm needs a positive argument.");
        }

        if (x is RationalReal { Q.IsOne: true })
        {
            return Zero;
        }

        if (x is ENode)
        {
            return One;
        }

        if (x is ExpNode e)
        {
            return e.A;
        }

        return new LnNode(x);
    }

    /// <summary>Natural logarithm, same as <see cref="Ln"/>.</summary>
    public static Real Log(Real x) => Ln(x);

    /// <summary>$\ln(1 + x)$.</summary>
    public static Real LogP1(Real x) => Ln(x + One);

    /// <summary>Logarithm to base <paramref name="newBase"/>; exact when $x$ is an integer power of the base ($\log_2 8 = 3$).</summary>
    public static Real Log(Real x, Real newBase)
    {
        if (x is RationalReal rx && newBase is RationalReal rb && rx.Q.Numerator.Sign > 0 && rb.Q.Numerator.Sign > 0 && !rb.Q.IsOne)
        {
            double approx = RationalMath.ApproximateLn(rx.Q) / RationalMath.ApproximateLn(rb.Q);
            if (double.IsFinite(approx) && Math.Abs(approx) < 10_000)
            {
                int k = (int)Math.Round(approx);
                if (Rational.Pow(rb.Q, k) == rx.Q)
                {
                    return Of(new Rational(k));
                }
            }
        }
        return Ln(x) / Ln(newBase);
    }

    /// <summary>$\log_2 x$.</summary>
    public static Real Log2(Real x) => Log(x, Of(new Rational(2)));

    /// <summary>$\log_2(1 + x)$.</summary>
    public static Real Log2P1(Real x) => Log2(x + One);

    /// <summary>$\log_{10} x$.</summary>
    public static Real Log10(Real x) => Log(x, Of(new Rational(10)));

    /// <summary>$\log_{10}(1 + x)$.</summary>
    public static Real Log10P1(Real x) => Log10(x + One);

    // r*pi detection: pi, or a rational coefficient times pi
    private static bool TryPiMultiple(Real x, out Rational r)
    {
        switch (x)
        {
            case PiNode: r = Rational.One; return true;
            case MulNode { A: RationalReal q, B: PiNode }: r = q.Q; return true;
            default: r = Rational.Zero; return false;
        }
    }

    // sin(pi r) for the angles with exact values (multiples of pi/6 and pi/4); null otherwise
    private static Real? SinPiExact(Rational r)
    {
        var m = r - new Rational(2) * Rational.Floor(r / 2); // [0, 2)
        int sign = 1;
        if (m > Rational.One) { m -= Rational.One; sign = -1; }
        if (m > s_half)
        {
            m = Rational.One - m;
        }

        Real? v = null;
        if (m.IsZero)
        {
            v = Zero;
        }
        else if (m == new Rational(1, 6))
        {
            v = Of(s_half);
        }
        else if (m == new Rational(1, 4))
        {
            v = SqrtOfRational(s_half);
        }
        else if (m == new Rational(1, 3))
        {
            v = Sqrt(Of(new Rational(3))) / Of(new Rational(2));
        }
        else if (m == s_half)
        {
            v = One;
        }

        return v is null ? null : sign < 0 ? Negate(v) : v;
    }

    /// <summary>$\sin x$; exact at rational multiples of $\pi$ with denominators 1, 2, 3, 4, 6.</summary>
    public static Real Sin(Real x)
    {
        ArgumentNullException.ThrowIfNull(x);
        if (x is RationalReal { Q.IsZero: true })
        {
            return Zero;
        }

        if (TryPiMultiple(x, out var r) && SinPiExact(r) is { } v)
        {
            return v;
        }

        if (x is NegNode n)
        {
            return Negate(Sin(n.A));
        }

        if (x is MulNode { A: RationalReal q } m && q.Q.IsNegative)
        {
            return Negate(Sin(MakeMul(Of(-q.Q), m.B)));
        }

        return new SinNode(x);
    }

    /// <summary>$\cos x$; exact at rational multiples of $\pi$ with denominators 1, 2, 3, 4, 6.</summary>
    public static Real Cos(Real x)
    {
        ArgumentNullException.ThrowIfNull(x);
        if (x is RationalReal { Q.IsZero: true })
        {
            return One;
        }

        if (TryPiMultiple(x, out var r) && SinPiExact(r + s_half) is { } v)
        {
            return v;
        }

        if (x is NegNode n)
        {
            return Cos(n.A);
        }

        if (x is MulNode { A: RationalReal q } m && q.Q.IsNegative)
        {
            return Cos(MakeMul(Of(-q.Q), m.B));
        }

        return new CosNode(x);
    }

    /// <summary>$\tan x = \sin x / \cos x$; a pole at an exact $\cos x = 0$ throws <see cref="DivideByZeroException"/>.</summary>
    public static Real Tan(Real x) => Sin(x) / Cos(x);

    /// <summary>$\sin x$ and $\cos x$.</summary>
    public static (Real Sin, Real Cos) SinCos(Real x) => (Sin(x), Cos(x));

    /// <summary>$\sin(\pi x)$.</summary>
    public static Real SinPi(Real x) => Sin(Pi * x);

    /// <summary>$\cos(\pi x)$.</summary>
    public static Real CosPi(Real x) => Cos(Pi * x);

    /// <summary>$\tan(\pi x)$.</summary>
    public static Real TanPi(Real x) => Tan(Pi * x);

    /// <summary>$\sin(\pi x)$ and $\cos(\pi x)$.</summary>
    public static (Real SinPi, Real CosPi) SinCosPi(Real x) => (SinPi(x), CosPi(x));

    /// <summary>$\arctan x$; exact for $0, \pm1, \pm\sqrt3, \pm\frac{1}{\sqrt3}$.</summary>
    public static Real Atan(Real x)
    {
        ArgumentNullException.ThrowIfNull(x);
        if (x.Sign < 0)
        {
            return Negate(Atan(Negate(x)));
        }

        if (x is RationalReal { Q.IsZero: true })
        {
            return Zero;
        }

        if (x is RationalReal { Q.IsOne: true })
        {
            return Pi / Of(new Rational(4));
        }

        if (x is SurdReal)
        {
            var s3 = Sqrt(Of(new Rational(3)));
            if (x == s3)
            {
                return Pi / Of(new Rational(3));
            }

            if (x == s3 / Of(new Rational(3)))
            {
                return Pi / Of(new Rational(6));
            }
        }
        return new AtanNode(x);
    }

    /// <summary>$\arctan(x)/\pi$.</summary>
    public static Real AtanPi(Real x) => Atan(x) / Pi;

    /// <summary>$\arcsin x$ for $|x| \le 1$ (otherwise <see cref="ArgumentOutOfRangeException"/>); exact for the angles with exact sines.</summary>
    public static Real Asin(Real x)
    {
        ArgumentNullException.ThrowIfNull(x);
        var one = One;
        if (x > one || x < NegativeOne)
        {
            throw new ArgumentOutOfRangeException(nameof(x), "arcsin is defined on [-1, 1].");
        }

        if (x.Sign < 0)
        {
            return Negate(Asin(Negate(x)));
        }

        if (x.IsExact)
        {
            if (x.Sign == 0)
            {
                return Zero;
            }

            if (x == one)
            {
                return Pi / Of(new Rational(2));
            }

            if (x == Of(s_half))
            {
                return Pi / Of(new Rational(6));
            }

            if (x == SqrtOfRational(s_half))
            {
                return Pi / Of(new Rational(4));
            }

            if (x == Sqrt(Of(new Rational(3))) / Of(new Rational(2)))
            {
                return Pi / Of(new Rational(3));
            }
        }
        return Atan(x / Sqrt(one - x * x));
    }

    /// <summary>$\arccos x = \pi/2 - \arcsin x$ for $|x| \le 1$.</summary>
    public static Real Acos(Real x) => Pi / Of(new Rational(2)) - Asin(x);

    /// <summary>$\arcsin(x)/\pi$.</summary>
    public static Real AsinPi(Real x) => Asin(x) / Pi;

    /// <summary>$\arccos(x)/\pi$.</summary>
    public static Real AcosPi(Real x) => Acos(x) / Pi;

    /// <summary>$\sinh x$.</summary>
    public static Real Sinh(Real x) => (Exp(x) - Exp(Negate(x))) / Of(new Rational(2));

    /// <summary>$\cosh x$.</summary>
    public static Real Cosh(Real x) => (Exp(x) + Exp(Negate(x))) / Of(new Rational(2));

    /// <summary>$\tanh x$.</summary>
    /// <remarks>A short argument goes through $\sinh x / \cosh x$, which keeps exact values such as $\tanh(\ln 2) = 3/5$.</remarks>
    public static Real Tanh(Real x)
    {
        ArgumentNullException.ThrowIfNull(x);
        return Rational.Abs(x.Enclose(4).Lo) > LongTanhArgument ? new TanhNode(x) : Sinh(x) / Cosh(x);
    }

    // from here on e^(2|x|) has more than a hundred digits that the quotient does not need
    private static readonly Rational LongTanhArgument = new(128);

    /// <summary>$\operatorname{arsinh} x = \ln(x + \sqrt{x^2+1})$.</summary>
    public static Real Asinh(Real x) => Ln(x + Sqrt(x * x + One));

    /// <summary>$\operatorname{arcosh} x = \ln(x + \sqrt{x^2-1})$ for $x \ge 1$.</summary>
    public static Real Acosh(Real x) => Ln(x + Sqrt(x * x - One));

    /// <summary>$\operatorname{artanh} x = \frac12\ln\frac{1+x}{1-x}$ for $|x| \lt 1$.</summary>
    public static Real Atanh(Real x) => Ln((One + x) / (One - x)) / Of(new Rational(2));

    /// <summary>Converts degrees to radians, $d\pi/180$.</summary>
    public static Real DegreesToRadians(Real degrees) => degrees * Pi / Of(new Rational(180));

    /// <summary>Converts radians to degrees, $r\cdot180/\pi$.</summary>
    public static Real RadiansToDegrees(Real radians) => radians * Of(new Rational(180)) / Pi;

    /// <summary>$|x|$.</summary>
    public static Real Abs(Real x) => x.Sign < 0 ? Negate(x) : x;

    #endregion
}
