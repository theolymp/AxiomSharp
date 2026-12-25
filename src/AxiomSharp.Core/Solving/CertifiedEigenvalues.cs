using System.Collections.Immutable;
using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Core.Solving;

/// <summary>An eigenvalue with proven bounds.</summary>
/// <param name="Index">$n = 1, 2, \dots$ in increasing order; no eigenvalue is skipped.</param>
/// <param name="Lower">$\lambda_n \ge$ <paramref name="Lower"/>.</param>
/// <param name="Upper">$\lambda_n \le$ <paramref name="Upper"/>.</param>
/// <param name="Eigenfunction">Approximate values of the eigenfunction with the largest absolute value 1 (not certified).</param>
public sealed record EigenvalueEnclosure(int Index, Rational Lower, Rational Upper, ImmutableArray<(double X, double Y)> Eigenfunction)
{
    /// <summary>The middle of the bounds.</summary>
    public Rational Eigenvalue => (Lower + Upper) / 2;

    /// <summary>$|\lambda_n - \tilde\lambda_n| \le$ this number for the middle $\tilde\lambda_n$.</summary>
    public Rational ErrorBound => (Upper - Lower) / 2;

    /// <summary>
    /// Proven bounds of the eigenfunction at the nodes of the integration: the solution with $y(a) = \beta_0$, $y'(a) = -\alpha_0$ (not scaled), for every $\lambda$
    /// between <see cref="Lower"/> and <see cref="Upper"/>, so also for $\lambda_n$. Empty when the left end is singular.
    /// </summary>
    public ImmutableArray<(double X, double Lower, double Upper)> EigenfunctionBounds { get; init; } = [];

    /// <inheritdoc/>
    public override string ToString() => $"λ_{Index} = {Eigenvalue.ToDouble():G12} ± {ErrorBound.ToDouble():G2}";
}

/// <summary>
/// Certified eigenvalues of regular Sturm-Liouville problems $-(p\,y')' - q\,y = \lambda\,r\,y$ on $[a, b]$ with variable coefficients $p, r \gt 0$, $q$ and the
/// conditions $\alpha_0 y(a) + \beta_0 y'(a) = 0$, $\alpha_1 y(b) + \beta_1 y'(b) = 0$.
/// </summary>
/// <remarks>
/// <para><b>Count.</b> With $y = \rho\sin\theta$, $p y' = \rho\cos\theta$ the angle $\theta(b; \lambda)$ increases strictly with $\lambda$ and passes the multiples of $\pi$ only
/// upwards. So the number of eigenvalues below $\lambda$ is $N(\lambda) = m + [\varphi \gt \theta_b]$, where $m$ is the number of zeros of $y$ in $(a, b]$, $\varphi$ the angle at
/// $b$ modulo $\pi$ and $\theta_b \in (0, \pi]$ the angle of the right condition.</para>
/// <para><b>Integration.</b> The system $u' = v/p$, $v' = -(q + \lambda r)u$ is integrated with Taylor polynomials in outward rounded interval arithmetic. The remainder is the
/// next Taylor coefficient over the whole step, with $|u|, |v|$ bounded by Gronwall's inequality. The error set is carried in a rotating frame, so it does not grow with the rotation
/// of the solution. Two zeros are at least $\pi/\sqrt{\max\frac1p \cdot \max(q + \lambda r)}$ apart (Sturm's comparison theorem); the steps are shorter, so the signs at the
/// nodes give the exact number of zeros.</para>
/// <para><b>Singular ends.</b> Where $p$ vanishes or $q$ has a pole (Bessel, Legendre) the smaller solution $t^s(1 + \dots)$ is enclosed by its series on a first short interval,
/// and the steps grow geometrically from there. A solution from a singular right end gives the angle $\theta_b$ for its last short interval, in which it has no zero.</para>
/// <para><b>Bisection.</b> $N(\lambda) \lt n$ proves $\lambda_n \ge \lambda$ and $N(\lambda) \ge n$ proves $\lambda_n \lt \lambda$.</para>
/// </remarks>
public static class CertifiedEigenvalues
{
    private const int Order = 18;

    /// <summary>The first <paramref name="count"/> eigenvalues. The bounds are as narrow as <paramref name="tolerance"/> or as double precision allows.</summary>
    /// <param name="p">$p(x) \gt 0$.</param>
    /// <param name="q">$q(x)$.</param>
    /// <param name="r">$r(x) \gt 0$.</param>
    /// <param name="x">The name of the variable.</param>
    /// <param name="from">$a$, a number such as 0 or $\pi$, or <c>null</c> for $-\infty$.</param>
    /// <param name="to">$b \gt a$, or <c>null</c> for $+\infty$.</param>
    /// <param name="left">$(\alpha_0, \beta_0)$, or <c>null</c> for the smaller (bounded) solution at a singular end.</param>
    /// <param name="right">$(\alpha_1, \beta_1)$, or <c>null</c> as on the left.</param>
    /// <param name="count">How many eigenvalues.</param>
    /// <param name="tolerance">The wanted error bound, relative for $|\lambda| \gt 1$.</param>
    /// <remarks>
    /// <para><b>Infinite ends.</b> An infinite end takes no condition (<c>null</c>): the eigenfunctions are the square-integrable solutions. The interval is cut at $\pm L$.
    /// With the condition $y = 0$ at the cut the quadratic form $\int p\,y'^2 - q\,y^2$ is restricted to fewer functions, so by the min-max principle every eigenvalue
    /// of the cut problem lies above the one of the whole problem. With $y' = 0$ at the cut (no condition in the form) the problem splits into the cut interval and the
    /// outer part, and on the outer part the form is at least $m \int r\,y^2$ when $p \gt 0$ and $-q \ge m\,r$ there. So when $-q - m\,r \gt 0$ is proven outside
    /// (exactly, by Sturm sequences, for polynomial coefficients) with $m$ above the upper bound, the eigenvalues of the cut problem with $y' = 0$ are lower bounds and
    /// all of them are eigenvalues below the essential spectrum. Coefficients that are no polynomials are proven positive outside by interval arithmetic on $[L, X]$ and on
    /// the tail $[X, \infty]$. When $-q/r$ stays bounded (continuous spectrum), $m$ is a proven lower bound of it beyond the cut and only the eigenvalues below $m$ are
    /// returned, possibly fewer than <paramref name="count"/>. $L$ doubles until both enclosures are as narrow as the tolerance.</para>
    /// <para><b>Close to a continuous spectrum.</b> With a continuous spectrum the cut problem is first solved with the
    /// square-integrable solution beyond each cut in place of a boundary condition (the cuts with $y = 0$ and $y' = 0$ are the fallback): its slope $p\,y'/y$ there lies in $[-\sqrt{p_2 Q_2}, -\sqrt{p_1 Q_1}]$ for the
    /// bounds of $p$ and $Q = -q - \lambda r \gt 0$ on the tail (a Riccati comparison), and the count below $\lambda$ follows as at a singular end. It is certified at the
    /// largest $\lambda^*$ below the floor of $-q/r$ where the signs are decided; eigenvalues between $\lambda^*$ and the continuous spectrum, and ones embedded in it,
    /// are not reported.</para>
    /// </remarks>
    /// <exception cref="NotSupportedException">A coefficient is not smooth on $[a, b]$, or $p$ or $r$ is not proven positive, or a singular end is no regular singular point with rational coefficients;
    /// at an infinite end: positivity of $p$, $r$ or of $-q - m\,r$ is not proven.</exception>
    public static IReadOnlyList<EigenvalueEnclosure> SturmLiouville(Expression p, Expression q, Expression r, string x, Expression? from, Expression? to,
        (Rational Value, Rational Derivative)? left, (Rational Value, Rational Derivative)? right, int count = 3, double tolerance = 1e-9)
    {
        foreach (var e in new[] { p, q, r })
        {
            ArgumentNullException.ThrowIfNull(e);
        }

        if (from is null || to is null)
        {
            return Unbounded(p, q, r, x, from, to, from is null ? null : left, to is null ? null : right, count, tolerance);
        }

        ArgumentException.ThrowIfNullOrEmpty(x);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(count);
        if (!(tolerance > 0))
        {
            throw new ArgumentOutOfRangeException(nameof(tolerance));
        }

        if (left is { Value.IsZero: true, Derivative.IsZero: true } || right is { Value.IsZero: true, Derivative.IsZero: true })
        {
            throw new ArgumentException("A boundary condition has α = β = 0.");
        }

        if (from.GetVariables().Count > 0 || to.GetVariables().Count > 0)
        {
            throw new ArgumentException("The ends of the interval must be numbers.");
        }

        if (new[] { p, q, r }.SelectMany(e => e.GetVariables()).Any(v => v != x))
        {
            throw new ArgumentException($"The coefficients may contain {x} only.");
        }

        return new Problem(p, q, r, x, from, to, left, right).Solve(count, tolerance);
    }

    /// <summary>
    /// The first <paramref name="count"/> eigenvalues of $-(p\,y')' - q\,y = \lambda\,r\,y$ with the periodic conditions $y(a) = y(b)$, $p(a)y'(a) = p(b)y'(b)$,
    /// counted with multiplicity (a double eigenvalue appears twice).
    /// </summary>
    /// <remarks>
    /// <para>The monodromy $M(\lambda)$ maps $(y, p y')$ at $a$ to $b$; $\det M = 1$, and $\lambda$ is an eigenvalue when $M$ has the eigenvalue 1, that is when the trace
    /// $\Delta(\lambda) = 2$. The Prüfer angle $\theta(b; \varphi)$ of the solution that starts at the angle $\varphi$ increases in $\varphi$ and in $\lambda$, and
    /// $F(\varphi) = \theta(b; \varphi) - \varphi$ has period $\pi$, so its values lie in an interval shorter than $\pi$. An eigenvalue is a $\lambda$ where an even multiple
    /// $2j\pi$ enters or leaves that interval; it contains one exactly when $\Delta \gt 2$. With the number $m$ of zeros in $(a, b)$ of the solution with $y(a) = 0$, $F(0) \in (m\pi, (m + 1)\pi)$,
    /// and the number of eigenvalues below $\lambda$ is $m$ or $m + 1$, whichever is even when $\Delta(\lambda) \gt 2$ and odd otherwise.</para>
    /// <para>Both columns of $M$ come from the same certified integration as in <see cref="SturmLiouville"/>. Near a double eigenvalue $\Delta - 2$ is of second order in
    /// $\lambda - \lambda_n$, so double precision gives bounds of about $10^{-8}$ there.</para>
    /// </remarks>
    /// <exception cref="NotSupportedException">A coefficient is not smooth on $[a, b]$, or $p$ or $r$ is not proven positive.</exception>
    public static IReadOnlyList<EigenvalueEnclosure> Periodic(Expression p, Expression q, Expression r, string x, Expression from, Expression to, int count = 3, double tolerance = 1e-9)
    {
        foreach (var e in new[] { p, q, r, from, to })
        {
            ArgumentNullException.ThrowIfNull(e);
        }

        ArgumentException.ThrowIfNullOrEmpty(x);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(count);
        if (!(tolerance > 0))
        {
            throw new ArgumentOutOfRangeException(nameof(tolerance));
        }

        if (from.GetVariables().Count > 0 || to.GetVariables().Count > 0)
        {
            throw new ArgumentException("The ends of the interval must be numbers.");
        }

        if (new[] { p, q, r }.SelectMany(e => e.GetVariables()).Any(v => v != x))
        {
            throw new ArgumentException($"The coefficients may contain {x} only.");
        }

        return new Problem(p, q, r, x, from, to, (Rational.One, Rational.Zero), (Rational.One, Rational.Zero), periodic: true).Solve(count, tolerance);
    }

    // Dirichlet and Neumann conditions at the cuts ±L enclose the eigenvalues when -q - m r > 0 is proven outside (see the remarks of SturmLiouville)
    private static IReadOnlyList<EigenvalueEnclosure> Unbounded(Expression p, Expression q, Expression r, string x, Expression? from, Expression? to,
        (Rational, Rational)? left, (Rational, Rational)? right, int count, double tolerance)
    {
        ArgumentException.ThrowIfNullOrEmpty(x);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(count);
        if (!(tolerance > 0))
        {
            throw new ArgumentOutOfRangeException(nameof(tolerance));
        }

        Polynomial<Rational>? Poly(Expression e) => Polynomial.TryFrom(e.Simplify(), x, out var poly) ? poly : null;
        var (pp, qq, rr) = (Poly(p), Poly(q), Poly(r));
        bool polynomial = pp is not null && qq is not null && rr is not null;
        double End(Expression? e) => e is null ? double.NaN : IntervalJet.Of(e, x, Bounds.Zero, 0) is { } j && j[0].IsFinite ? j[0].Middle : throw new ArgumentException("The ends of the interval must be numbers.");
        var (a, b) = (End(from), End(to));
        var mirror = Polynomial.Of([Rational.Zero, -Rational.One]);
        // f > 0 on [c, ∞) (side 1) or on (-∞, -c] (side -1)
        static bool Positive(Polynomial<Rational> f, Rational c)
        {
            if (f.IsZero || f.SignAt(c) <= 0 || f[f.Degree].Sign() <= 0)
            {
                return false;
            }

            if (f.Degree == 0)
            {
                return true;
            }

            var bound = (c > f.RootBound() ? c : f.RootBound()) + 1;
            return Polynomial.CountRoots(f.SturmSequence(), c, bound) == 0;
        }
        bool Outside(Polynomial<Rational> f, Rational cut) =>
            (from is not null || Positive(f.Compose(mirror), cut)) && (to is not null || Positive(f, cut));
        // other coefficients: f > 0 on [c, ∞) by interval arithmetic on [c, X] (bisected) and on the tail [X, ∞]
        bool Beyond(Expression f, double c)
        {
            bool Pos(double lo, double hi, int depth) => IntervalJet.Of(f, x, new Bounds(lo, hi), 0) is { } j && j[0].Lo > 0
                || depth > 0 && double.IsFinite(hi) && Pos(lo, (lo + hi) / 2, depth - 1) && Pos((lo + hi) / 2, hi, depth - 1);
            for (double X = c; X < 1e12; X *= 2)
            {
                if (Pos(X, double.PositiveInfinity, 0))
                {
                    return X == c || Pos(c, X, 14);
                }
            }

            return false;
        }
        var v = Expression.Variable(x);
        bool OutsideOf(Expression f, Rational cut) =>
            (from is not null || Beyond(f.Substitute(x, -v), cut.ToDouble())) && (to is not null || Beyond(f, cut.ToDouble()));
        // a lower bound of -q/r beyond the cut: the essential spectrum lies above it
        double Floor(Rational cut)
        {
            double Side(Expression f) => IntervalJet.Of(f, x, new Bounds(cut.ToDouble(), double.PositiveInfinity), 0) is { } j ? j[0].Lo : double.NegativeInfinity;
            var ratio = -q / r;
            return Math.Min(from is null ? Side(ratio.Substitute(x, -v)) : double.PositiveInfinity, to is null ? Side(ratio) : double.PositiveInfinity);
        }

        IReadOnlyList<EigenvalueEnclosure>? best = null;
        bool continuous = false;
        for (int length = 4; length <= 64; length *= 2)
        {
            if ((from is not null && a >= length / 2) || (to is not null && b <= -length / 2))
            {
                continue;
            }

            var (lo, hi) = (from ?? Expression.Constant(-length), to ?? Expression.Constant(length));
            var (dirichlet, neumann) = ((Rational.One, Rational.Zero), (Rational.Zero, Rational.One));
            IReadOnlyList<EigenvalueEnclosure> upper, lower;
            try
            {
                upper = new Problem(p, q, r, x, lo, hi, from is null ? dirichlet : left, to is null ? dirichlet : right).Solve(count, tolerance);
                lower = new Problem(p, q, r, x, lo, hi, from is null ? neumann : left, to is null ? neumann : right).Solve(count, tolerance);
            }
            catch (NotSupportedException) when (best is not null) { break; }
            var m = upper[^1].Upper + 1;
            int found = count;
            bool positive = polynomial ? Outside(pp!, length) && Outside(rr!, length) : OutsideOf(p, length) && OutsideOf(r, length);
            if (!positive)
            {
                continue;
            }

            if (!(polynomial ? Outside(-qq! - rr!.Scale(m), length) : OutsideOf(-q - Expression.Constant(m) * r, length)))
            {
                {
                    // continuous spectrum: only the eigenvalues below a proven floor m of -q/r are discrete
                    // the decaying solution beyond the cut encloses eigenvalues close to the continuous spectrum as well; the cuts with y = 0 and y' = 0 are the fallback
                    if (!continuous && NearContinuum(p, q, r, x, from, to, left, right, count, tolerance) is { } near)
                    {
                        return near;
                    }

                    continuous = true;
                    var floor = Floor(length);
                    if (!double.IsFinite(floor))
                    {
                        continue;
                    }

                    m = Rational.FromDouble(floor) - new Rational(1, 1 << 20);
                    if (!OutsideOf(-q - Expression.Constant(m) * r, length))
                    {
                        continue;
                    }

                    found = upper.Count(u => u.Upper < m);
                    // the ones below m are as narrow as wanted: eigenvalues closer to the continuous spectrum are not reported
                    if (found > 0 && upper.Take(found).Select((u, i) => (u.Upper - lower[i].Lower).ToDouble() <= 2 * tolerance * Math.Max(1, Math.Abs(u.Upper.ToDouble()))).All(b => b))
                    {
                        best = [.. upper.Take(found).Select((u, i) => new EigenvalueEnclosure(u.Index, lower[i].Lower < u.Upper ? lower[i].Lower : u.Upper, u.Upper, u.Eigenfunction))];
                        break;
                    }
                }
            }
            best = [.. upper.Take(found).Select((u, i) => new EigenvalueEnclosure(u.Index, lower[i].Lower < u.Upper ? lower[i].Lower : u.Upper, u.Upper, u.Eigenfunction))];
            if (found == count && best.All(e => (e.Upper - e.Lower).ToDouble() <= 2 * tolerance * Math.Max(1, Math.Abs(e.Eigenvalue.ToDouble()))))
            {
                break;
            }
        }
        return best ?? throw new NotSupportedException("-q - m r > 0 is not proven at the infinite ends (or p, r are not positive there): no discrete eigenvalues are proven.");
    }

    // the cut interval with the square-integrable solutions beyond the cuts, enclosed by the Riccati comparison of Tail; L grows while the result improves
    private static IReadOnlyList<EigenvalueEnclosure>? NearContinuum(Expression p, Expression q, Expression r, string x, Expression? from, Expression? to,
        (Rational, Rational)? left, (Rational, Rational)? right, int count, double tolerance)
    {
        var v = Expression.Variable(x);
        bool Narrow(IReadOnlyList<EigenvalueEnclosure> found) => found.All(e => (e.Upper - e.Lower).ToDouble() <= 2 * tolerance * Math.Max(1, Math.Abs(e.Eigenvalue.ToDouble())));
        IReadOnlyList<EigenvalueEnclosure>? best = null;
        foreach (int length in new[] { 8, 16, 32 })
        {
            var (lo, hi) = (from ?? Expression.Constant(-length), to ?? Expression.Constant(length));
            static double At(Expression e) => IntervalJet.Of(e, "t__", Bounds.Zero, 0) is { } j && j[0].IsFinite ? j[0].Middle : double.NaN;
            if (!(At(lo) < At(hi)))
            {
                continue;
            }

            var leftTail = from is null ? Tail.Of(p.Substitute(x, -v), q.Substitute(x, -v), r.Substitute(x, -v), x, length) : null;
            var rightTail = to is null ? Tail.Of(p, q, r, x, length) : null;
            if ((from is null && leftTail is null) || (to is null && rightTail is null))
            {
                continue;
            }

            double limit = Math.Min(leftTail?.Floor ?? double.PositiveInfinity, rightTail?.Floor ?? double.PositiveInfinity);
            IReadOnlyList<EigenvalueEnclosure> found;
            // a narrow result is only replaced by one with more eigenvalues: the longest cut stops once there cannot be more below the limit
            int enough = length == 32 && best is not null && Narrow(best) ? best.Count : 0;
            try { found = new Problem(p, q, r, x, lo, hi, left, right, leftTail: leftTail, rightTail: rightTail).Solve(count, tolerance, limit, enough); }
            catch (NotSupportedException) { continue; }
            bool same = best is not null && found.Count == best.Count;
            if (best is null || found.Count > best.Count || (same && Narrow(found) && !Narrow(best)))
            {
                best = found;
            }
            // a longer cut adds nothing when the count stays and the bounds are narrow
            if ((found.Count == count || same) && Narrow(found))
            {
                break;
            }
        }
        return best;
    }

    /// <summary>
    /// The coefficients on $[c, \infty)$, where the equation reads $(p\,y')' = Q\,y$ with $Q = -q - \lambda r$. If $0 \lt Q_1 \le Q \le Q_2$ and $0 \lt p_1 \le p \le p_2$
    /// there, the square-integrable solution has no zero on $[c, \infty)$ and $s = p\,y'/y$ stays in $[-\sqrt{p_2 Q_2}, -\sqrt{p_1 Q_1}]$: by $s' = Q - s^2/p$ a value above
    /// $-\sqrt{p_1 Q_1}$ makes $s$ increase until $y$ grows exponentially, and a value below $-\sqrt{p_2 Q_2}$ makes it fall to $-\infty$ at a zero of $y$, after which
    /// $(p\,y')' = Q\,y$ lets $|y|$ grow at least linearly.
    /// </summary>
    private sealed class Tail
    {
        private readonly Bounds[] _q, _r;
        private double _p1, _p2;

        /// <summary>A proven lower bound of $-q/r$ on $[c, \infty)$: the bound above $\lambda$ for which $Q_1 \gt 0$ can hold.</summary>
        public double Floor { get; private init; }

        private Tail(Bounds[] q, Bounds[] r) => (_q, _r) = (q, r);

        public static Tail? Of(Expression p, Expression q, Expression r, string x, double c)
        {
            // [c, c + 1], ..., [c + 7, c + 8] and [c + 8, ∞]: the hull of the pieces is tighter than one interval
            var pieces = Enumerable.Range(0, 9).Select(i => new Bounds(c + i, i == 8 ? double.PositiveInfinity : c + i + 1)).ToArray();
            Bounds[]? Ranges(Expression f)
            {
                var result = new Bounds[pieces.Length];
                for (int i = 0; i < pieces.Length; i++)
                {
                    if (IntervalJet.Of(f, x, pieces[i], 0) is { } j && j[0].IsFinite)
                    {
                        result[i] = j[0];
                    }
                    else
                    {
                        return null;
                    }
                }

                return result;
            }
            if (Ranges(p) is not { } pp || Ranges(q) is not { } qq || Ranges(r) is not { } rr)
            {
                return null;
            }

            double p1 = pp.Min(b => b.Lo), p2 = pp.Max(b => b.Hi);
            if (!(p1 > 0) || rr.Min(b => b.Lo) <= 0)
            {
                return null;
            }

            double floor = qq.Zip(rr, (a, b) => (-a * b.Reciprocal()!.Value).Lo).Min();
            return double.IsFinite(floor) ? new Tail(qq, rr) { _p1 = p1, _p2 = p2, Floor = floor } : null;
        }

        /// <summary>Bounds of $-p\,y'/y$ at $c$ for the square-integrable solution, or <c>null</c> if $Q_1 \gt 0$ is not proven.</summary>
        public Bounds? Slope(double lambda)
        {
            var l = new Bounds(lambda, lambda);
            double q1 = double.PositiveInfinity, q2 = double.NegativeInfinity;
            for (int i = 0; i < _q.Length; i++)
            {
                var b = -_q[i] - l * _r[i];
                (q1, q2) = (Math.Min(q1, b.Lo), Math.Max(q2, b.Hi));
            }
            if (!(q1 > 0) || !double.IsFinite(q2))
            {
                return null;
            }

            double low = (new Bounds(_p1, _p1) * new Bounds(q1, q1)).Lo, high = (new Bounds(_p2, _p2) * new Bounds(q2, q2)).Hi;
            return low > 0 ? new Bounds(Bounds.RootAt(low, 2).Lo, Bounds.RootAt(high, 2).Hi) : null;
        }
    }

    // the coefficients on one step: Taylor coefficients at the left node and over the whole step
    private sealed record Step(double At, double Width, Bounds[] A, Bounds[] Q, Bounds[] R, Bounds[] WideA, Bounds[] WideQ, Bounds[] WideR);

    private sealed class Problem
    {
        private readonly Expression _a, _q, _r;                       // 1/P with P = p/L², q and r as functions of t in [0, 1]
        private readonly Bounds _length;
        private readonly (Rational Value, Rational Derivative) _left, _right;
        private readonly SingularEnd? _first, _last;
        private readonly Tail? _leftTail, _rightTail;
        private readonly Dictionary<(int, int, int), Step[]> _steps = [];
        private readonly double _from, _to;
        private readonly bool _periodic;
        private const string T = "t__";

        public Problem(Expression p, Expression q, Expression r, string x, Expression from, Expression to, (Rational, Rational)? left, (Rational, Rational)? right, bool periodic = false,
            Tail? leftTail = null, Tail? rightTail = null)
        {
            (_periodic, _leftTail, _rightTail) = (periodic, leftTail, rightTail);
            var length = (to - from).Simplify();
            var at = from + length * Expression.Variable(T);
            Expression Moved(Expression e) => e.Substitute(x, at);
            (_a, _q, _r, _left, _right) = (length * length / Moved(p), Moved(q), Moved(r), left ?? default, right ?? default);
            _length = Constant(length);
            if (_length.Sign <= 0)
            {
                throw new ArgumentException("The interval must have a positive length.");
            }

            (_from, _to) = (Constant(from).Middle, Constant(to).Middle);
            var back = to - length * Expression.Variable(T);
            SingularEnd? End(Expression u, bool given)
            {
                Expression On(Expression e) => e.Substitute(x, u);
                var end = SingularEnd.Of(On(p) / (length * length), On(q), On(r), T);
                if (end is null && !given)
                {
                    throw new ArgumentException("A boundary condition has α = β = 0 (allowed at singular ends only).");
                }

                if (end is not null && given)
                {
                    throw new NotSupportedException("An end of the interval is singular (p vanishes or a coefficient has a pole): only the bounded solution is supported there, without a boundary condition.");
                }

                return end;
            }
            (_first, _last) = (leftTail is null ? End(at, left is not null) : null, rightTail is null ? End(back, right is not null) : null);
        }

        private static Bounds Constant(Expression e) => IntervalJet.Of(e, T, Bounds.Zero, 0) is { } j && j[0].IsFinite ? j[0] : throw new NotSupportedException($"No bounds for {e}.");

        private static Bounds[] Jet(Expression e, Bounds over)
        {
            var j = IntervalJet.Of(e, T, over, Order);
            return j is { Smooth: true } && j.C.All(c => c.IsFinite) ? j.C : throw new NotSupportedException($"{e.Substitute(T, Expression.Variable("t"))} is not proven smooth on the interval.");
        }

        // j, k: the singular intervals are [0, 2^-j] and [1 - 2^-k, 1] (0: regular end)
        private Step[] Steps(int n, int j, int k)
        {
            if (_steps.TryGetValue((n, j, k), out var known))
            {
                return known;
            }
            // n is a power of 2: all nodes are exact
            var nodes = new List<double>();
            void Half(int singular, Func<double, double> place)
            {
                if (singular == 0) { for (int i = 0; i < n / 2; i++) { nodes.Add(place((double)i / n)); } return; }
                for (int b = 2; b <= singular; b++)                    // the block [2^-b, 2^(1-b)], steps at most 1/8 of the distance to the singular end
                {
                    double low = Math.ScaleB(1, -b);
                    int parts = Math.Max(8, n >> b);
                    for (int i = 0; i < parts; i++)
                    {
                        nodes.Add(place(low + low * i / parts));
                    }
                }
            }
            Half(j, t => t);
            Half(k, t => 1 - t);
            nodes.Add(0.5);
            nodes.Sort();
            var result = new Step[nodes.Count - 1];
            for (int i = 0; i < result.Length; i++)
            {
                double h = nodes[i + 1] - nodes[i];
                var (point, wide) = (new Bounds(nodes[i], nodes[i]), new Bounds(nodes[i], nodes[i + 1]));
                result[i] = new(nodes[i], h, Jet(_a, point), Jet(_q, point), Jet(_r, point), Jet(_a, wide), Jet(_q, wide), Jet(_r, wide));
                if (result[i].WideA[0].Sign <= 0)
                {
                    throw new NotSupportedException("p is not proven positive on the interval.");
                }

                if (result[i].WideR[0].Sign <= 0)
                {
                    throw new NotSupportedException("r is not proven positive on the interval.");
                }
            }
            return _steps[(n, j, k)] = result;
        }

        // coefficients that vary strongly need shorter steps before anything is proven about them
        private int Start()
        {
            for (int n = 16; ; n *= 2)
            {
                try { Steps(n, _first is null ? 0 : 3, _last is null ? 0 : 3); return n; }
                catch (NotSupportedException) when (n < 256) { }
            }
        }

        // limit: the count is used below it only (the bottom of a continuous spectrum); enough: the list is empty unless more than these lie below it
        public IReadOnlyList<EigenvalueEnclosure> Solve(int count, double tolerance, double limit = double.PositiveInfinity, int enough = 0)
        {
            int least = Start();
            int decided = least;                                               // the mesh that gave the last count
            int? N(double lambda)
            {
                if (Ends(lambda, out var first, out var last) is not var (j, k))
                {
                    return null;
                }

                Step[]? Usable(int n) => Steps(n, j, k) is var steps && Short(steps, lambda) ? steps : null;
                int? On(Step[] steps) => _periodic ? Periodic(lambda, steps) : Count(lambda, steps, first, last);
                // A few shorter meshes help where a sign is open: the first three short ones are tried. A certified count does not
                // depend on the mesh, so the one of the last success goes first if it is among them; near an eigenvalue the coarser ones fail.
                int tried = 0;
                if (decided > least)
                {
                    int coarser = 0;
                    for (int n = least; n < decided && coarser < 3; n *= 2)
                    {
                        coarser += Usable(n) is null ? 0 : 1;
                    }

                    if (coarser < 3 && Usable(decided) is { } steps)
                    {
                        if (On(steps) is { } c)
                        {
                            return c;
                        }

                        tried = decided;
                    }
                }

                for (int n = least, tries = 0; n <= 4096 && tries < 3; n *= 2)
                {
                    if (Usable(n) is not { } steps)
                    {
                        continue;
                    }

                    tries++;
                    if (n != tried && On(steps) is { } c)
                    {
                        decided = n;
                        return c;
                    }
                }
                return null;
            }
            // a value with a certified count in the middle part of an interval
            (double At, int Below)? Inside(double lo, double hi)
            {
                foreach (double part in new[] { 0.5, 0.375, 0.625, 0.25, 0.75, 0.125, 0.875 })
                {
                    double at = lo + (hi - lo) * part;
                    if (at <= lo || at >= hi)
                    {
                        return null;
                    }

                    if (N(at) is { } c)
                    {
                        return (at, c);
                    }
                }
                return null;
            }

            var known = new SortedDictionary<double, int>();
            if (double.IsFinite(limit))
            {
                // the largest λ* < limit with a certified count: eigenvalues between λ* and the limit stay undecided
                (double At, int Below)? top = null;
                for (int k = 2; k <= 52; k++)
                {
                    double at = limit - Math.ScaleB(Math.Max(1, Math.Abs(limit)), -k);
                    if (at >= limit)
                    {
                        break;
                    }

                    if (N(at) is { } c)
                    {
                        top = (at, c);
                    }
                    else if (top is not null)
                    {
                        break;
                    }
                }
                if (top is not var (atTop, below))
                {
                    throw new NotSupportedException("No count below the continuous spectrum is proven.");
                }

                count = Math.Min(count, below);
                if (count <= enough)
                {
                    return [];
                }

                known[atTop] = below;
            }
            for (double step = 1, at = 0; ; at -= step, step *= 2)
            {
                if (N(at) is { } c)
                {
                    known[at] = c; if (c == 0)
                    {
                        break;
                    }
                }
                if (step > 1e9)
                {
                    throw new NotSupportedException("No lower bound of the spectrum was found.");
                }
            }
            for (double step = 1, at = known.Keys.Last() + 1; known.Values.Max() < count; at += step, step *= 2)
            {
                if (N(at) is { } c)
                {
                    known[at] = c;
                }

                if (step > 1e9)
                {
                    throw new NotSupportedException("The eigenvalues are too large for double precision.");
                }
            }

            var result = new List<EigenvalueEnclosure>();
            for (int n = 1; n <= count; n++)
            {
                while (true)
                {
                    double lo = known.Where(k => k.Value < n).Max(k => k.Key), hi = known.Where(k => k.Value >= n).Min(k => k.Key);
                    if (hi - lo <= 2 * tolerance * Math.Max(1, Math.Min(Math.Abs(lo), Math.Abs(hi))) || Inside(lo, hi) is not var (at, below))
                    {
                        result.Add(new(n, Bounds.Exact(lo)!.Value, Bounds.Exact(hi)!.Value, Samples(lo + (hi - lo) / 2, least)) { EigenfunctionBounds = _periodic ? [] : Tube(lo, hi, least) });
                        break;
                    }
                    known[at] = below;
                }
            }
            return result;
        }

        // the steps for λ with the enclosures at the singular ends
        private Step[]? Mesh(int n, double lambda, out (Bounds U, Bounds V)? first, out (Bounds U, Bounds V)? last)
            => Ends(lambda, out first, out last) is var (j, k) ? Steps(n, j, k) : null;

        // the enclosures at both ends and the lengths of the singular intervals, the same for every mesh
        private (int J, int K)? Ends(double lambda, out (Bounds U, Bounds V)? first, out (Bounds U, Bounds V)? last)
        {
            static int Find(SingularEnd? end, double lambda, out (Bounds U, Bounds V)? value)
            {
                value = null;
                if (end is null)
                {
                    return 0;
                }

                for (int b = 3; b <= 30; b++)
                {
                    if ((value = end.At(Math.ScaleB(1, -b), lambda)) is not null)
                    {
                        return b;
                    }
                }

                return -1;
            }
            int j = Find(_first, lambda, out first), k = Find(_last, lambda, out last);
            // beyond a cut to an infinite end: y = 1 and v = p y'/L with the slope of the square-integrable solution (its sign changes with the direction on the right)
            var scale = _length.Reciprocal()!.Value;
            if (_leftTail is not null)
            {
                first = _leftTail.Slope(lambda) is { } s ? (Bounds.One, s * scale) : null;
            }

            if (_rightTail is not null)
            {
                last = _rightTail.Slope(lambda) is { } s ? (Bounds.One, s * scale) : null;
            }

            if ((_leftTail is not null && first is null) || (_rightTail is not null && last is null))
            {
                return null;
            }

            return j < 0 || k < 0 ? null : (j, k);
        }

        // at most one zero in two neighbouring steps
        private static bool Short(Step[] steps, double lambda, double limit = 3.1)
        {
            var l = new Bounds(lambda, lambda);
            double before = 0, a0 = 0, q0 = 0;
            foreach (var s in steps)
            {
                double a = s.WideA[0].Hi, q = (s.WideQ[0] + l * s.WideR[0]).Abs().Hi;
                if (Math.Sqrt(Math.Max(a, a0) * Math.Max(q, q0)) * (s.Width + before) > limit || Math.Sqrt(a * Math.Max(q, 1e-3)) * s.Width > 1.6)
                {
                    return false;
                }

                (before, a0, q0) = (s.Width, a, q);
            }
            return true;
        }

        private static double Scale(Step[] steps, double lambda)
        {
            double a = 0, q = 0;
            var l = new Bounds(lambda, lambda);
            foreach (var s in steps)
            {
                a = Math.Max(a, s.WideA[0].Hi);
                var c = (s.WideQ[0] + l * s.WideR[0]).Abs();
                q = Math.Max(q, c.Hi);
            }
            q = Math.Max(q, 1e-3);
            return Math.Sqrt(q / a);
        }

        /// <summary>$N(\lambda)$, or <c>null</c> if a sign is open.</summary>
        private int? Count(double lambda, Step[] steps, (Bounds U, Bounds V)? first, (Bounds U, Bounds V)? last)
        {
            double ratio = Scale(steps, lambda);
            var (u0, v0, sign) = Initial(first);
            var state = new Frame(u0, v0 * new Bounds(1 / ratio, 1 / ratio).Widened());
            int zeros = 0, open = 0;
            foreach (var s in steps)
            {
                state = state.Times(Matrix(s, lambda, ratio));
                int next = state.U.Sign;
                if (next == 0) { if (++open > 1) { return null; } continue; }
                if (next != sign)
                {
                    zeros++;
                }

                (sign, open) = (next, 0);
            }
            if (open > 0)
            {
                return null;
            }

            if (last is var (ub, vb))
            {
                // the solution from the right end is positive: cot φ < cot θ_b = p y_b'/y_b, where the derivative changes its sign with the direction
                var d = state.V * new Bounds(ratio, ratio) + vb * ub.Reciprocal()!.Value * state.U;
                return d.Sign == 0 ? null : d.Sign != sign ? zeros + 1 : zeros;
            }
            if (_right.Derivative.IsZero)
            {
                return zeros;
            }
            // cot φ = p y'/y < -α₁p/β₁, that is v + (α₁ p/(β₁ L)) u has the sign of -u; p/L = L P
            var end = IntervalJet.Of(_a, T, Bounds.One, 0)![0].Reciprocal()!.Value;
            var w = state.V * new Bounds(ratio, ratio) + Bounds.Around(_right.Value / _right.Derivative) * _length * end * state.U;
            return w.Sign == 0 ? null : w.Sign != sign ? zeros + 1 : zeros;
        }

        /// <summary>The number of periodic eigenvalues below $\lambda$ from the trace of the monodromy and the zeros of the solution with $y(a) = 0$, or <c>null</c>.</summary>
        private int? Periodic(double lambda, Step[] steps)
        {
            double ratio = Scale(steps, lambda);
            var (one, two) = (new Frame(Bounds.One, Bounds.Zero), new Frame(Bounds.Zero, Bounds.One));
            int zeros = 0, sign = 1, open = 0;
            foreach (var s in steps)
            {
                var m = Matrix(s, lambda, ratio);
                (one, two) = (one.Times(m), two.Times(m));
                int next = two.U.Sign;
                if (next == 0) { if (++open > 1) { return null; } continue; }
                if (next != sign)
                {
                    zeros++;
                }

                (sign, open) = (next, 0);
            }
            if (open > 0)
            {
                return null;
            }
            // the trace does not change under the scaling (u, v/ratio)
            var trace = one.U.Times2(one.Shift) + two.V.Times2(two.Shift) - new Bounds(2, 2);
            if (trace.Sign == 0)
            {
                return null;
            }

            return (zeros % 2 == 0) == (trace.Sign > 0) ? zeros : zeros + 1;
        }

        // the eigenvector of the monodromy for the eigenvalue 1 (any vector at a double eigenvalue)
        private static (double U, double V) Start(Step[] steps, double lambda, double ratio)
        {
            var (m00, m01, m10, m11) = (1.0, 0.0, 0.0, 1.0);
            foreach (var s in steps)
            {
                var m = Matrix(s, lambda, ratio);
                (m00, m01, m10, m11) = (m[0, 0].Middle * m00 + m[0, 1].Middle * m10, m[0, 0].Middle * m01 + m[0, 1].Middle * m11,
                    m[1, 0].Middle * m00 + m[1, 1].Middle * m10, m[1, 0].Middle * m01 + m[1, 1].Middle * m11);
            }
            var (a, b) = Math.Abs(m00 - 1) + Math.Abs(m01) >= Math.Abs(m10) + Math.Abs(m11 - 1) ? (m00 - 1, m01) : (m10, m11 - 1);
            double size = Math.Abs(a) + Math.Abs(b), scale = Math.Abs(m00) + Math.Abs(m01) + Math.Abs(m10) + Math.Abs(m11);
            return size <= 1e-6 * scale ? (1, 0) : (-b, a);
        }

        private (Bounds U, Bounds V, int Sign) Initial((Bounds U, Bounds V)? first)
        {
            if (first is var (u, v))
            {
                return (u, v, 1);
            }
            // y(a) = β₀, y'(a) = -α₀; v = p y'/L
            var start = IntervalJet.Of(_a, T, Bounds.Zero, 0)![0].Reciprocal()!.Value;
            return (Bounds.Around(_left.Derivative), -Bounds.Around(_left.Value) * _length * start, !_left.Derivative.IsZero ? _left.Derivative.Sign() : -_left.Value.Sign());
        }

        // the matrix that maps (u, v/ratio) at the left node to the right node
        private static Bounds[,] Matrix(Step s, double lambda, double ratio) => Matrix(s, new Bounds(lambda, lambda), ratio);

        private static Bounds[,] Matrix(Step s, Bounds l, double ratio)
        {
            var (q, wide) = (new Bounds[Order + 1], new Bounds[Order + 1]);
            for (int k = 0; k <= Order; k++)
            {
                (q[k], wide[k]) = (s.Q[k] + l * s.R[k], s.WideQ[k] + l * s.WideR[k]);
            }

            var h = new Bounds(s.Width, s.Width);
            var (up, down) = (new Bounds(ratio, ratio), new Bounds(ratio, ratio).Reciprocal()!.Value);
            // |u|, |v|/c <= e^(h sqrt(A Q)) for c = sqrt(Q/A), by Gronwall
            double most = Math.Max(wide[0].Abs().Hi, 1e-3), a = s.WideA[0].Hi;
            double c = Math.Sqrt(most / a) * (1 + 1e-9), growth = Math.Exp(s.Width * Math.Max(a * c, most / c) * (1 + 1e-9)) * (1 + 1e-9);
            var m = new Bounds[2, 2];
            for (int j = 0; j < 2; j++)
            {
                var (u, v) = Series(s.A, q, j == 0 ? Bounds.One : Bounds.Zero, j == 0 ? Bounds.Zero : Bounds.One, Order - 1);
                double bu = j == 0 ? growth : growth / c * (1 + 1e-9), bv = j == 0 ? growth * c * (1 + 1e-9) : growth;
                var (ru, rv) = Envelope(s.WideA, wide, bu, bv);
                var (x, y) = (Around(ru), Around(rv));
                for (int k = Order - 1; k >= 0; k--)
                {
                    (x, y) = (u[k] + h * x, v[k] + h * y);
                }

                (m[0, j], m[1, j]) = j == 0 ? (x, y * down) : (x * up, y);
            }
            return m;
        }

        // Taylor coefficients of u' = a v, v' = -q u
        private static (Bounds[] U, Bounds[] V) Series(Bounds[] a, Bounds[] q, Bounds u0, Bounds v0, int order)
        {
            var (u, v) = (new Bounds[order + 1], new Bounds[order + 1]);
            (u[0], v[0]) = (u0, v0);
            for (int k = 0; k < order; k++)
            {
                var (x, y) = (Bounds.Zero, Bounds.Zero);
                for (int i = 0; i <= k; i++)
                {
                    (x, y) = (x + a[i] * v[k - i], y + q[i] * u[k - i]);
                }

                (u[k + 1], v[k + 1]) = (x * Inverse[k], -y * Inverse[k]);
            }
            return (u, v);
        }

        // enclosures of 1/(k + 1)
        private static readonly Bounds[] Inverse = [.. Enumerable.Range(1, Order).Select(k => new Bounds(k, k).Reciprocal()!.Value)];

        private static Bounds Around(double magnitude) => magnitude == 0 ? Bounds.Zero : new(-magnitude, magnitude);

        // The last Taylor coefficients of Series(a, q, [-u0, u0], [-v0, v0], Order). Symmetric initial values give symmetric coefficients, so their
        // magnitudes suffice: every operation rounds as the interval operation does at its upper end, with a fraction of the work.
        private static (double U, double V) Envelope(Bounds[] a, Bounds[] q, double u0, double v0)
        {
            Span<double> u = stackalloc double[Order + 1], v = stackalloc double[Order + 1];
            Span<double> sizeA = stackalloc double[Order], sizeQ = stackalloc double[Order];
            (u[0], v[0]) = (u0, v0);
            for (int k = 0; k < Order; k++)
            {
                (sizeA[k], sizeQ[k]) = (Size(a[k]), Size(q[k]));
                double x = 0, y = 0;
                for (int i = 0; i <= k; i++)
                {
                    (x, y) = (Add(x, Product(sizeA[i], v[k - i])), Add(y, Product(sizeQ[i], u[k - i])));
                }

                // the reciprocal of k + 1 is never exactly 1, so the product is always rounded up
                (u[k + 1], v[k + 1]) = (x == 0 ? 0 : Math.BitIncrement(x * Inverse[k].Hi), y == 0 ? 0 : Math.BitIncrement(y * Inverse[k].Hi));
            }
            return (u[Order], v[Order]);

            static double Add(double x, double y) => x == 0 ? y : y == 0 ? x : Math.BitIncrement(x + y);
            // the largest magnitude; negative for [1, 1], which multiplies without rounding
            static double Size(Bounds b) => b.Lo == 1 && b.Hi == 1 ? -1 : Math.Max(Math.Abs(b.Lo), Math.Abs(b.Hi));
            static double Product(double size, double m) => size == 0 || m == 0 ? 0 : size < 0 ? m : Math.BitIncrement(size * m);
        }

        // the solution from the left end for all λ in [lo, hi] at once: its enclosure at the nodes
        private ImmutableArray<(double X, double Lower, double Upper)> Tube(double lo, double hi, int least)
        {
            if (_first is not null || _leftTail is not null)
            {
                return [];
            }

            double middle = lo + (hi - lo) / 2;
            int n = least;
            while (n < 4096 && (Mesh(n, middle, out _, out _) is not { } m0 || !Short(m0, middle, 1.2)))
            {
                n *= 2;
            }

            var steps = Mesh(n, middle, out _, out _)!;
            double ratio = Scale(steps, middle);
            var (u0, v0, _) = Initial(null);
            var state = new Frame(u0, v0 * new Bounds(1 / ratio, 1 / ratio).Widened());
            var l = new Bounds(lo, hi);
            double X(double t) => _from + (_to - _from) * t;
            var values = new List<(double, double, double)> { (_from, u0.Lo, u0.Hi) };
            foreach (var s in steps)
            {
                state = state.Times(Matrix(s, l, ratio));
                var u = state.U;
                values.Add((X(s.At + s.Width), u.Lo, u.Hi));
            }
            return [.. values];
        }

        private ImmutableArray<(double X, double Y)> Samples(double lambda, int least)
        {
            int n = least;
            while (n < 4096 && (Mesh(n, lambda, out _, out _) is not { } m0 || !Short(m0, lambda, 1.2)))
            {
                n *= 2;
            }

            var steps = Mesh(n, lambda, out var first, out var last)!;
            double ratio = Scale(steps, lambda);
            var (u0, v0, _) = Initial(first);
            double u = u0.Middle, v = v0.Middle / ratio;
            if (_periodic)
            {
                (u, v) = Start(steps, lambda, ratio);
            }

            double X(double t) => _from + (_to - _from) * t;
            // y(0) : y(h) = 0 or 1 : u(h), with the common factor h^s left out
            var values = new List<(double X, double Y)> { (_from, _first is null ? u : _first.Exponent.IsZero ? 1 : 0) };
            if (_first is not null)
            {
                values.Add((X(steps[0].At), u));
            }

            foreach (var s in steps)
            {
                var m = Matrix(s, lambda, ratio);
                (u, v) = (m[0, 0].Middle * u + m[0, 1].Middle * v, m[1, 0].Middle * u + m[1, 1].Middle * v);
                values.Add((X(s.At + s.Width), u));
            }
            if (_last is not null)
            {
                values.Add((_to, _last.Exponent.IsZero ? u / last!.Value.U.Middle : 0));
            }

            double peak = values.MaxBy(p => Math.Abs(p.Y)).Y;
            return [.. values.Select(p => (p.X, p.Y / peak))];
        }
    }

    /// <summary>The set $c + Be$ with a centre $c$, a nearly orthogonal matrix $B$ and a small box $e$.</summary>
    private sealed class Frame
    {
        private readonly double _c0, _c1, _b00, _b01, _b10, _b11;
        private readonly Bounds _e0, _e1;

        /// <summary>The set is $2^{Shift}$ times the one given by <see cref="U"/> and <see cref="V"/>.</summary>
        public int Shift { get; private init; }

        public Frame(Bounds u, Bounds v)
        {
            (_c0, _c1) = (u.Middle, v.Middle);
            (_b00, _b01, _b10, _b11) = (1, 0, 0, 1);
            (_e0, _e1) = (u - P(_c0), v - P(_c1));
        }

        private Frame(double c0, double c1, double b00, double b01, double b10, double b11, Bounds e0, Bounds e1)
            => (_c0, _c1, _b00, _b01, _b10, _b11, _e0, _e1) = (c0, c1, b00, b01, b10, b11, e0, e1);

        private static Bounds P(double d) => new(d, d);

        public Bounds U => P(_c0) + P(_b00) * _e0 + P(_b01) * _e1;
        public Bounds V => P(_c1) + P(_b10) * _e0 + P(_b11) * _e1;

        public Frame Times(Bounds[,] m)
        {
            var (x, y) = (m[0, 0] * P(_c0) + m[0, 1] * P(_c1), m[1, 0] * P(_c0) + m[1, 1] * P(_c1));
            var (g00, g01) = (m[0, 0] * P(_b00) + m[0, 1] * P(_b10), m[0, 0] * P(_b01) + m[0, 1] * P(_b11));
            var (g10, g11) = (m[1, 0] * P(_b00) + m[1, 1] * P(_b10), m[1, 0] * P(_b01) + m[1, 1] * P(_b11));
            // the first axis follows the longer edge of the image of the box
            double first = Math.Max(Math.Abs(g00.Middle), Math.Abs(g10.Middle)) * _e0.Width, second = Math.Max(Math.Abs(g01.Middle), Math.Abs(g11.Middle)) * _e1.Width;
            var (d0, d1) = first >= second ? (g00.Middle, g10.Middle) : (g01.Middle, g11.Middle);
            double size = Math.Sqrt(d0 * d0 + d1 * d1);
            if (!(size > 0) || !double.IsFinite(size))
            {
                (d0, d1, size) = (1, 0, 1);
            }

            var (c, s) = (d0 / size, d1 / size);
            // B = [[c, -s], [s, c]] with the exact inverse [[c, s], [-s, c]]/(c² + s²)
            var det = (P(c) * P(c) + P(s) * P(s)).Reciprocal()!.Value;
            var (c0, c1) = (x.Middle, y.Middle);
            var (r0, r1) = (x - P(c0), y - P(c1));
            Bounds Row(Bounds k0, Bounds k1) => det * ((k0 * g00 + k1 * g10) * E0 + (k0 * g01 + k1 * g11) * E1 + k0 * r0 + k1 * r1);
            var (e0, e1) = (Row(P(c), P(s)), Row(P(-s), P(c)));
            // the size of the solution does not matter: an exact power of 2
            double largest = Math.Max(Math.Abs(c0), Math.Abs(c1));
            int shift = Shift;
            if (largest is > 1e30 or < 1e-30 and > 0)
            {
                double k = Math.ScaleB(1, -Math.ILogB(largest));
                (c0, c1, e0, e1, shift) = (c0 * k, c1 * k, e0 * P(k), e1 * P(k), shift + Math.ILogB(largest));
            }
            return new(c0, c1, c, -s, s, c, e0, e1) { Shift = shift };
        }

        private Bounds E0 => _e0;
        private Bounds E1 => _e1;
    }

    private static Bounds Widened(this Bounds b) => new(Math.BitDecrement(b.Lo), Math.BitIncrement(b.Hi));

    // b·2^e, widened by one unit where the scaling may round (subnormal results)
    private static Bounds Times2(this Bounds b, int e) => new Bounds(Math.ScaleB(b.Lo, e), Math.ScaleB(b.Hi, e)).Widened();

    private static int Sign(this Rational r) => r.IsZero ? 0 : r.IsNegative ? -1 : 1;
}
