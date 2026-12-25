using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Solving;

namespace AxiomSharp.Calculus;

public static partial class ImproperIntegrals
{
    /// <summary>
    /// Dirichlet test for $\int^{\pm\infty} g(x)\,\sin(p(x))\,dx$ (or $\cos$) with a polynomial phase $p$ when no comparison test
    /// decides.
    /// </summary>
    /// <remarks>
    /// With $x = \pm s$ the integrand is written as $g_0(s)\,\operatorname{trig}(p(s))$ with a polynomial $p$ of degree $\ge 1$ and a
    /// factor $g_0$ free of oscillating factors. For large $s$, $p$ is strictly monotone and $u = p(s)$ is a substitution:
    /// $\int g_0\operatorname{trig}(p)\,ds = \int h\,\operatorname{trig}(u)\,du$ with $h = g_0/p'$ as a function of $s$. $h$ is
    /// eventually monotone if its derivative has a non-vanishing leading term $c\,s^{k}$ or is built from factors of known
    /// eventual sign (constants, polynomials, $\ln$ of a growing argument, $e^{(\cdot)}$, roots, and sums of powers and logarithms
    /// decided by their dominant term).
    /// <list type="bullet">
    /// <item>If $h \to 0$: $\bigl|\int_{u_0}^{U}\operatorname{trig}\,du\bigr| \le 2$ is bounded, so the integral converges
    /// (Dirichlet test), for example $\int^\infty\sin x^{2}\,dx$ ($h = 1/(2s)$) and $\int^\infty\frac{\sin x}{\ln x}\,dx$.</item>
    /// <item>If $h \to L \ne 0$ or $|h| \to \infty$: over each half period of $\operatorname{trig}(u)$ the integral has modulus
    /// at least $2\min|h| \ge c \gt 0$, so the Cauchy criterion fails and the integral diverges.</item>
    /// </list>
    /// </remarks>
    private static ImproperIntegralResult? Dirichlet(Expression f, string x, int critical, Rational regular)
    {
        const string s = "s⁣";
        var sv = Expression.Variable(s);
        var g = f.Substitute(x, critical * sv).Tidy();
        if (!TrySplitOscillation(g, s, out var g0, out var phase, out var isSin))
        {
            return null;
        }

        var dp = phase.Derivative();
        var h = phase.Degree == 1 ? (g0 / Expression.Constant(dp[0])).Tidy() : (g0 / dp.ToExpression(sv)).Tidy();

        var limit = Antiderivatives.Quiet(() => LimitAlgebra.Compute(h, s, Approach.Infinity(1)));
        if (!IsEventuallyMonotone(h, s))
        {
            return null;
        }

        var trig = $"\\{(isSin ? "sin" : "cos")}({phase.ToExpression(sv).ToLatex()})";
        if (limit.IsZero)
        {
            Steps.AddFormula("Dirichlet test: conditionally convergent",
                $"u = {phase.ToExpression(sv).ToLatex()}:\\ \\Big|\\int_{{u_0}}^{{U}} \\{(isSin ? "sin" : "cos")} u\\,du\\Big| \\le 2,\\quad h(s) = \\frac{{g_0}}{{p'}} = {h.ToLatex()} \\to 0 \\text{{ monotonically}}",
                "Dirichlet test");
            var value = OscillatoryTail(g0, s, phase, isSin, critical * regular);
            if (value is { } v)
            {
                Steps.AddValue("Numerical value of the piece (sum over half periods, Wynn epsilon)", "I", v, approximate: true);
            }

            return new(Convergence.Convergent, null, value, "Dirichlet test (bounded oscillating factor times a monotone null function)");
        }
        if ((limit.IsFinite && !limit.IsZero) || limit.IsInfinite)
        {
            Steps.AddFormula("Cauchy criterion fails",
                $"h(s) = {h.ToLatex()} \\not\\to 0 \\text{{ (eventually monotone)}}: \\Big|\\int_{{\\text{{half period}}}} h\\,{trig}\\,du\\Big| \\ge c \\gt 0",
                "Cauchy criterion");
            return new(Convergence.Divergent, null, null, "the integral over each half period does not tend to 0 (Cauchy criterion)");
        }
        return null;
    }

    // h' has a non-vanishing leading term or consists of factors of known eventual sign
    private static bool IsEventuallyMonotone(Expression h, string s)
    {
        Expression derivative;
        try { derivative = Antiderivatives.Quiet(() => h.Differentiate(s)).Tidy(); }
        catch (Exception e) when (e is NotSupportedException or ArgumentException or InvalidOperationException) { return false; }
        return !derivative.DependsOn(s)
               || (LimitAlgebra.Leading(derivative, s) is { } lead && lead.Approx != Rational.Zero)
               || EventualSign(derivative, s) != 0;
    }

    /// <summary>
    /// Eventual sign ($s \to \infty$) of products, quotients and powers of factors with a known sign: constants, polynomials,
    /// $\ln u$ with $u \to \infty$, $e^{(\cdot)}$, roots of positive factors; a sum whose terms all have the same sign or whose
    /// dominant term is known (<see cref="Dominant"/>). 0 if unknown.
    /// </summary>
    private static int EventualSign(Expression e, string s)
    {
        if (!e.DependsOn(s))
        {
            return e.Tidy() is ConstantExpression c ? c.Value.Numerator.Sign : 0;
        }

        if (Polynomial.TryFrom(e, s, out var poly))
        {
            return poly.LeadingCoefficient.Numerator.Sign;
        }

        switch (e)
        {
            case NegateExpression n: return -EventualSign(n.Operand, s);
            case MultiplyExpression m: return EventualSign(m.Left, s) * EventualSign(m.Right, s);
            case DivideExpression d: return EventualSign(d.Left, s) * EventualSign(d.Right, s);
            case AddExpression a:
                {
                    int l = EventualSign(a.Left, s), r = EventualSign(a.Right, s);
                    return l == r && l != 0 ? l : Dominant(e, s)?.Sign ?? 0;
                }
            case SubtractExpression sb:
                {
                    int l = EventualSign(sb.Left, s), r = -EventualSign(sb.Right, s);
                    return l == r && l != 0 ? l : Dominant(e, s)?.Sign ?? 0;
                }
            case PowerExpression { Base: FunctionExpression { FunctionName: "e" } }: return 1;
            case PowerExpression pw when pw.Exponent is ConstantExpression ce:
                {
                    int b = EventualSign(pw.Base, s);
                    if (b > 0)
                    {
                        return 1;
                    }

                    if (b < 0 && ce.Value.IsInteger)
                    {
                        return ce.Value.Numerator.IsEven ? 1 : -1;
                    }

                    return 0;
                }
            case FunctionExpression { FunctionName: "exp" }: return 1;
            case FunctionExpression { FunctionName: "ln" or "log" } fl:
                {
                    var l = Antiderivatives.Quiet(() => LimitAlgebra.Compute(fl.Argument, s, Approach.Infinity(1)));
                    return l.Kind == LimitKind.PlusInfinity ? 1 : 0;
                }
            default: return 0;
        }
    }

    // e = c s^P (ln s)^Q (1 + o(1)) for s -> infinity; Value is c where it is known exactly
    private readonly record struct Growth(int Sign, Rational? Value, Rational P, Rational Q);

    /// <summary>
    /// Dominant term of sums, products and quotients of powers and logarithms: of two terms $s^{p}(\ln s)^{q}$ the one with the
    /// lexicographically larger $(p, q)$ dominates. <c>null</c> if it cannot be proven, for example when the leading terms cancel.
    /// </summary>
    private static Growth? Dominant(Expression e, string s)
    {
        static Growth Exact(Rational c, Rational p, Rational q) => new(c.Numerator.Sign, c, p, q);
        if (!e.DependsOn(s))
        {
            return e.Tidy() is ConstantExpression { Value: var c } && !c.IsZero ? Exact(c, Rational.Zero, Rational.Zero) : null;
        }

        if (RationalFunctions.TryParse(e, s, out var num, out var den))
        {
            return num.IsZero ? null : Exact(num.LeadingCoefficient / den.LeadingCoefficient, num.Degree - den.Degree, Rational.Zero);
        }

        switch (e)
        {
            case NegateExpression n when Dominant(n.Operand, s) is { } a:
                return new(-a.Sign, -a.Value, a.P, a.Q);
            case MultiplyExpression m when m.GetType() == typeof(MultiplyExpression) && Dominant(m.Left, s) is { } a && Dominant(m.Right, s) is { } b:
                return new(a.Sign * b.Sign, a.Value * b.Value, a.P + b.P, a.Q + b.Q);
            case DivideExpression d when d.GetType() == typeof(DivideExpression) && Dominant(d.Left, s) is { } a && Dominant(d.Right, s) is { } b:
                return new(a.Sign * b.Sign, a.Value / b.Value, a.P - b.P, a.Q - b.Q);
            case AddExpression or SubtractExpression when e.GetType() == typeof(AddExpression) || e.GetType() == typeof(SubtractExpression):
                {
                    var sum = (BinaryExpression)e;
                    if (Dominant(sum.Left, s) is not { } a || Dominant(sum.Right, s) is not { } b)
                    {
                        return null;
                    }

                    if (e is SubtractExpression)
                    {
                        b = new(-b.Sign, -b.Value, b.P, b.Q);
                    }

                    if (a.P != b.P || a.Q != b.Q)
                    {
                        return a.P > b.P || a.P == b.P && a.Q > b.Q ? a : b;
                    }

                    if (a.Value is { } l && b.Value is { } r)
                    {
                        return (l + r).IsZero ? null : Exact(l + r, a.P, a.Q);
                    }

                    return a.Sign == b.Sign ? new(a.Sign, null, a.P, a.Q) : null;
                }
            case PowerExpression { Exponent: ConstantExpression { Value: var r } } pw when pw.GetType() == typeof(PowerExpression)
                && Rational.Abs(r) < 64 && Dominant(pw.Base, s) is { } a:
                {
                    if (r.IsInteger)
                    {
                        int n = (int)r.Numerator;
                        return new(n % 2 == 0 ? 1 : a.Sign, a.Value is { } c ? Rational.Pow(c, n) : null, a.P * r, a.Q * r);
                    }

                    return a.Sign > 0 ? new(1, a.Value == Rational.One ? Rational.One : null, a.P * r, a.Q * r) : null;
                }
            case FunctionExpression { FunctionName: "sqrt" } f when Dominant(f.Argument, s) is { Sign: > 0 } a:
                return new(1, a.Value == Rational.One ? Rational.One : null, a.P / 2, a.Q / 2);
            // u ~ c s^p (ln s)^q with c > 0 and p != 0: ln u ~ p ln s
            case FunctionExpression { FunctionName: "ln" } f when f.GetType() == typeof(FunctionExpression)
                && Dominant(f.Argument, s) is { Sign: > 0 } a && !a.P.IsZero:
                return Exact(a.P, Rational.Zero, Rational.One);
        }

        return null;
    }

    /// <summary>Writes $g = g_0\cdot\sin(p(s))$ or $g_0\cdot\cos(p(s))$ with a polynomial $p$ and exactly one oscillating factor.</summary>
    private static bool TrySplitOscillation(Expression g, string s, out Expression g0, out Polynomial<Rational> phase, out bool isSin)
    {
        g0 = Expression.Constant(Rational.One);
        phase = Polynomial.Of();
        isSin = false;
        var numerator = new List<Expression>();
        var denominator = new List<Expression>();
        void Walk(Expression e, bool top)
        {
            switch (e)
            {
                case MultiplyExpression m when m.GetType() == typeof(MultiplyExpression): Walk(m.Left, top); Walk(m.Right, top); break;
                case DivideExpression d when d.GetType() == typeof(DivideExpression): Walk(d.Left, top); Walk(d.Right, !top); break;
                case NegateExpression n: (top ? numerator : denominator).Add(Expression.Constant(Rational.NegativeOne)); Walk(n.Operand, top); break;
                default: (top ? numerator : denominator).Add(e); break;
            }
        }
        Walk(g, true);
        int index = -1;
        for (int i = 0; i < numerator.Count; i++)
        {
            if (numerator[i] is FunctionExpression { FunctionName: "sin" or "cos" } fe && fe.Argument.DependsOn(s))
            {
                if (index >= 0)
                {
                    return false;
                }

                index = i;
            }
        }

        if (index < 0)
        {
            return false;
        }

        var trig = (FunctionExpression)numerator[index];
        if (!Polynomial.TryFrom(trig.Argument, s, out var p) || p.Degree < 1 || p.Degree > 8)
        {
            return false;
        }

        phase = p;
        isSin = trig.FunctionName == "sin";
        Expression rest = Expression.Constant(Rational.One);
        for (int i = 0; i < numerator.Count; i++)
        {
            if (i != index)
            {
                rest *= numerator[i];
            }
        }

        foreach (var d in denominator)
        {
            rest /= d;
        }

        g0 = rest.Tidy();
        bool Oscillates(Expression e) => e switch
        {
            FunctionExpression { FunctionName: "sin" or "cos" or "tan" or "sec" or "csc" or "cot" } fe => fe.Argument.DependsOn(s),
            FunctionExpression fe => Oscillates(fe.Argument),
            BinaryExpression b => Oscillates(b.Left) || Oscillates(b.Right),
            NegateExpression n => Oscillates(n.Operand),
            _ => false,
        };
        return !Oscillates(g0);
    }

    /// <summary>
    /// $\int_{s_0}^{\infty} g_0(s)\,\operatorname{trig}(p(s))\,ds$ (floating point, about 10–12 digits): beyond the last turning point
    /// of $p$ (Cauchy bound of the roots of $p'$) the integrals between consecutive zeros $p(z_k) + b = k\pi$ of the oscillating
    /// factor (20-point Gauss–Legendre rule, twice on each piece) form an eventually alternating series whose limit is
    /// extrapolated with Wynn's $\varepsilon$ algorithm.
    /// </summary>
    private static Rational? OscillatoryTail(Expression g0, string s, Polynomial<Rational> phase, bool isSin, Rational start)
    {
        var compiled = g0.Compile(EvaluationContext.Empty.WithDigits(20), s);
        var pc = phase.Coefficients.Select(c => c.ToDouble()).ToArray();
        double shift = isSin ? 0 : Math.PI / 2;                                         // cos u = sin(u + π/2)
        double Phi(double v) { double r = 0; for (int i = pc.Length - 1; i >= 0; i--) { r = r * v + pc[i]; } return r + shift; }
        double G(double v)
        {
            try { return compiled.Invoke(Rational.FromDouble(v, Math.Max(Math.Abs(v) * 1e-17, 1e-300))).ToDouble() * Math.Sin(Phi(v)); }
            catch (Exception e) when (e is ArithmeticException or ArgumentException or NotSupportedException or OverflowException) { return double.NaN; }
        }
        var (nodes, weights) = GaussLegendre20();
        double Segment(double lo, double hi)
        {
            double sum = 0;
            foreach (var (l, h) in new[] { (lo, (lo + hi) / 2), ((lo + hi) / 2, hi) })
            {
                double c = (l + h) / 2, r = (h - l) / 2;
                for (int i = 0; i < nodes.Length; i++)
                {
                    sum += weights[i] * G(c + r * nodes[i]) * r;
                }
            }
            return sum;
        }
        double s0 = start.ToDouble();
        var dp = phase.Derivative();
        double bound = 1;
        for (int i = 0; i < dp.Degree; i++)
        {
            bound = Math.Max(bound, 1 + Math.Abs(dp[i].ToDouble() / dp.LeadingCoefficient.ToDouble()));
        }

        double s1 = phase.Degree == 1 ? s0 : Math.Max(s0, bound);
        double total = 0;
        if (s1 > s0)
        {
            int pieces = (int)Math.Min(20_000, 8 + 4 * Math.Abs(Phi(s1) - Phi(s0)) / Math.PI);
            double w = (s1 - s0) / pieces;
            for (int i = 0; i < pieces; i++)
            {
                total += Segment(s0 + i * w, s0 + (i + 1) * w);
            }
        }
        int dir = Math.Sign(dp.LeadingCoefficient.ToDouble());                                     // direction of the phase for s → ∞
        double Next(double from, double target)
        {
            // the zero of Φ(z) = target after 'from' (Φ strictly monotone there): bracket, then bisection
            double lo = from, step = Math.Max(1e-9 * Math.Max(1, Math.Abs(from)), 0.5 * Math.Abs(target - Phi(from)) / Math.Max(1e-300, Math.Abs(DerivAt(from)))), hi = from + step;
            int guard = 0;
            while (dir * (Phi(hi) - target) < 0 && guard++ < 200) { lo = hi; step *= 2; hi = from + step; }
            for (int it = 0; it < 200 && hi - lo > 1e-15 * Math.Max(1, Math.Abs(hi)); it++)
            {
                double mid = (lo + hi) / 2;
                if (dir * (Phi(mid) - target) < 0)
                {
                    lo = mid;
                }
                else
                {
                    hi = mid;
                }
            }
            return (lo + hi) / 2;
        }
        double DerivAt(double v) { double r = 0; for (int i = dp.Degree; i >= 0; i--) { r = r * v + dp[i].ToDouble(); } return r; }
        double m = dir > 0 ? Math.Floor(Phi(s1) / Math.PI) + 1 : Math.Ceiling(Phi(s1) / Math.PI) - 1;
        double z = Next(s1, m * Math.PI);
        total += Segment(s1, z);
        const int terms = 60;
        var partial = new double[terms];
        for (int k = 0; k < terms; k++)
        {
            m += dir;
            double z2 = Next(z, m * Math.PI);
            total += Segment(z, z2);
            partial[k] = total;
            z = z2;
        }
        if (partial.Any(double.IsNaN))
        {
            return null;
        }

        var value = WynnEpsilon(partial);
        return double.IsFinite(value) ? Rational.FromDouble(value, 1e-15) : null;
    }

    /// <summary>Wynn's $\varepsilon$ algorithm: the last even-column entry of the table built from the partial sums.</summary>
    private static double WynnEpsilon(double[] partial)
    {
        int n = partial.Length;
        var previous = new double[n + 1];                         // ε_{-1} = 0
        var current = (double[])partial.Clone();                  // ε_0 = S_k
        double best = partial[^1];
        for (int column = 1; column < n; column++)
        {
            var next = new double[n - column];
            for (int k = 0; k < next.Length; k++)
            {
                double diff = current[k + 1] - current[k];
                if (diff == 0 || !double.IsFinite(diff))
                {
                    return best;
                }

                next[k] = previous[k + 1] + 1 / diff;
            }
            previous = current;
            current = next;
            if (column % 2 == 0 && current.Length > 0 && double.IsFinite(current[^1]))
            {
                best = current[^1];
            }

            if (current.Length < 2)
            {
                break;
            }
        }
        return best;
    }

    private static (double[] Nodes, double[] Weights) GaussLegendre20()
    {
        const int n = 20;
        var x = new double[n];
        var w = new double[n];
        for (int i = 0; i < n; i++)
        {
            double z = Math.Cos(Math.PI * (i + 0.75) / (n + 0.5)), dp = 0;
            for (int it = 0; it < 100; it++)
            {
                double p0 = 1, p1 = z;                            // three-term recurrence of the Legendre polynomials
                for (int k = 2; k <= n; k++)
                {
                    (p0, p1) = (p1, ((2 * k - 1) * z * p1 - (k - 1) * p0) / k);
                }

                dp = n * (z * p1 - p0) / (z * z - 1);
                double dz = p1 / dp;
                z -= dz;
                if (Math.Abs(dz) < 1e-16)
                {
                    break;
                }
            }
            x[i] = z;
            w[i] = 2 / ((1 - z * z) * dp * dp);
        }
        return (x, w);
    }
}
