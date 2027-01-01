using System.Numerics;
using AxiomSharp.Core.Solving;

namespace AxiomSharp.Calculus;

/// <summary>Decision about an improper integral or an infinite series.</summary>
public enum Convergence
{
    /// <summary>Proven convergent.</summary>
    Convergent,
    /// <summary>Proven divergent.</summary>
    Divergent,
    /// <summary>None of the available tests decides.</summary>
    Undecided,
}

/// <summary>Result of an improper integral.</summary>
/// <param name="Convergence">The decision.</param>
/// <param name="Exact">The exact value (limits of an antiderivative), if known.</param>
/// <param name="Value">The value: exact (40 digits) if <see cref="Exact"/> is set, otherwise a numerical approximation; <c>null</c> if divergent or undecided.</param>
/// <param name="Reason">The test that decided, in words.</param>
public sealed partial record ImproperIntegralResult(Convergence Convergence, Expression? Exact, Rational? Value, string Reason)
{
    /// <summary>True if the integral converges.</summary>
    public bool Converges => Convergence == Convergence.Convergent;
    /// <summary>What the letters must satisfy for the value, for example $a \ne b$; what domains and assumptions guarantee is left out.</summary>
    public System.Collections.Immutable.ImmutableArray<Requirement> Requirements { get; init; } = [];
    /// <summary>True if the value is exact.</summary>
    public bool IsExact => Exact is not null;
}

public static partial class ImproperIntegrals
{
    /// <summary>
    /// $\int_a^b f(x)\,dx$ with $a = -\infty$ (<paramref name="lower"/> = <c>null</c>), $b = +\infty$ (<paramref name="upper"/> =
    /// <c>null</c>) and/or points where $f$ is unbounded (end points or excluded points inside). The interval is split so that
    /// each piece has one critical end; the integral converges if and only if every piece does.
    /// </summary>
    /// <remarks>
    /// <para>A piece $\int_c^{b} f\,dx$ with critical end $b$ is decided rigorously:</para>
    /// <list type="number">
    /// <item>If an antiderivative $F$ is known: $\int_c^b f\,dx = \lim_{x\to b} F(x) - F(c)$; the piece converges if and only if
    /// the limit (algebra of limits) is finite, and diverges if it is infinite or does not exist.</item>
    /// <item>Otherwise by comparison with $p$-integrals: $\int_1^\infty x^{-p}\,dx$ converges exactly for $p \gt 1$, and
    /// $\int_0^1 t^{-p}\,dt$ exactly for $p \lt 1$. If $f \sim c\,x^{-p}$ (leading term, $c \ne 0$) the limit comparison test
    /// decides; otherwise $\lim x^{p}|f| \lt \infty$ for some $p \gt 1$ ($t^{q}|f|$, $q \lt 1$, at a finite point) proves absolute
    /// convergence, and $\lim x f \ne 0$ ($\lim t f \ne 0$) proves divergence.</item>
    /// </list>
    /// <para>Further letters are allowed: $\int_0^\infty e^{-ax}dx = \frac1a$ for a symbol $a$ with the domain $a \gt 0$ or under such an assumption. Then <see cref="ImproperIntegralResult.Value"/>
    /// is <c>null</c>, and the integral is undecided if a sign is missing.</para>
    /// <para>A convergent integral without known antiderivative is evaluated numerically to about 15 digits by the rule of
    /// <see cref="Quadrature(Expression, Expression, Rational?, Rational?, int)"/> (then <see cref="ImproperIntegralResult.Exact"/>
    /// is <c>null</c>). If its step sizes do not agree, <see cref="ImproperIntegralResult.Value"/> is <c>null</c> too. At an infinite end, sums, products and natural powers of sines and cosines with polynomial phases are rewritten
    /// into single oscillations: convergent if every term is, divergent if exactly one term diverges and all others converge.</para>
    /// </remarks>
    public static ImproperIntegralResult Evaluate(Expression f, Expression variable, Rational? lower, Rational? upper)
    {
        var result = EvaluateByRules(f, variable, lower, upper);
        return result.Exact is null && result.Convergence != Convergence.Divergent && lower is null && upper is null
            && ByResidues(f.Tidy(), VariableNames.Of(variable)) is { } residues ? residues : result;
    }

    /// <summary>
    /// $\int_{-\infty}^{\infty} R(x)\cos ax\,dx$ and with $\sin ax$ for a rational $a \ne 0$ and a rational function $R = P/Q$ with
    /// $\deg Q \gt \deg P$ and no real zero of $Q$: convergent (Dirichlet's test), by Jordan's lemma the real or imaginary part of
    /// $\int R(x)e^{iax}dx$.
    /// </summary>
    private static ImproperIntegralResult? ByResidues(Expression f, string x)
    {
        var numerator = new List<Expression>();
        var denominator = new List<Expression>();
        FunctionExpression? wave = null;
        bool Walk(Expression e, bool below)
        {
            switch (e)
            {
                case MultiplyExpression m: return Walk(m.Left, below) && Walk(m.Right, below);
                case DivideExpression d: return Walk(d.Left, below) && Walk(d.Right, !below);
                case FunctionExpression g when g.FunctionName is KnownFunctions.Cos or KnownFunctions.Sin && g.Argument.DependsOn(x):
                    if (below || wave is not null) { return false; }
                    wave = g;
                    return true;
                default: (below ? denominator : numerator).Add(e); return true;
            }
        }

        if (!Walk(f, false) || wave is null)
        {
            return null;
        }

        Expression one = Expression.Constant(Rational.One);
        var rational = numerator.Aggregate(one, (a, b) => a * b) / denominator.Aggregate(one, (a, b) => a * b);
        if (!RationalFunctions.TryParse(rational.Tidy(), x, out var p, out var q) || q.Degree <= p.Degree
            || !RationalFunctions.TryParse(wave.Argument, x, out var ap, out var aq) || aq.Degree != 0 || ap.Degree != 1 || !ap[0].IsZero)
        {
            return null;
        }

        var frequency = ap[1] / aq[0];
        using (Steps.Suppress())
        {
            if (PolynomialRoots.Factor(q.Coefficients).Factors.Any(factor => RootOfExpression.AllRoots(factor.Factor.Coefficients).Any(r => r.IsReal)))
            {
                return null;
            }
        }

        try
        {
            var both = ComplexAnalysis.ResidueCalculus.FourierIntegral(rational.Tidy(), x, frequency);
            var exact = (wave.FunctionName == KnownFunctions.Cos ? both.Real : both.Imaginary).Tidy();
            if (LimitAlgebra.Approximate(exact) is not { } value)
            {
                return null;
            }

            const string why = "rational function times a sine or cosine: residues and Jordan's lemma";
            Steps.AddFormula("Value", $"\\int = {exact.ToLatex()}", why);
            return new(Convergence.Convergent, exact, value, why);
        }
        catch (NotSupportedException)
        {
            return null;
        }
    }

    private static ImproperIntegralResult EvaluateByRules(Expression f, Expression variable, Rational? lower, Rational? upper)
    {
        ArgumentNullException.ThrowIfNull(f);
        var x = VariableNames.Of(variable);
        f = f.Tidy();
        if (lower is { } l0 && upper is { } u0 && l0 >= u0)
        {
            throw new ArgumentException("The lower bound must be below the upper bound.");
        }

        Steps.AddFormula("Improper integral", $"\\int_{{{Bound(lower, -1)}}}^{{{Bound(upper, 1)}}} {f.ToLatex()}\\,d{x}");

        if (f.GetVariables().Any(v => v != x))
        {
            return WithLetters(f, x, lower, upper);
        }

        if (Known(f, x, lower, upper) is { } known)
        {
            return known;
        }

        if (Antiderivatives.Quiet(() => Antiderivatives.EllipticDiverges(f, x, lower, upper)))
        {
            const string why = "the integrand behaves like a multiple of 1/x at infinity or of 1/(x - p) at its pole";
            Steps.Add("The integral diverges", null, why);
            return new(Convergence.Divergent, null, null, why);
        }

        // (A + Bx)/√P between roots of P or up to infinity: the values of F and E at the ends
        if (Antiderivatives.Quiet(() => Antiderivatives.EllipticDefinite(f, x, lower, upper)) is { } elliptic && LimitAlgebra.Approximate(elliptic) is { } number)
        {
            Steps.AddFormula("Value", $"\\int = {elliptic.ToLatex()}");
            return new(Convergence.Convergent, elliptic, number, "elliptic integral at the roots of the radicand");
        }

        if (InnerSingularities(f, variable, lower, upper) is not { } inner)
        {
            return new(Convergence.Undecided, null, null, "irrational singular point inside the interval");
        }

        var cuts = new List<Rational?> { lower };
        cuts.AddRange(inner.Select(r => (Rational?)r));
        cuts.Add(upper);
        if (inner.Count > 0)
        {
            Steps.AddFormula("Split at the singular points inside", string.Join(", ", inner.Select(r => $"{x} = {LatexFormatter.Format(r)}")), "additivity");
        }

        // x^n e^(ax) sin bx: the form with one term per power has limits that the algebra of limits finds
        var F = Antiderivatives.Quiet(() => Antiderivatives.DampedOscillation(f, x) ?? Antiderivatives.TryIntegrate(f, x) ?? Antiderivatives.TryIntegrate(PolynomialSystems.Normal(f), x));
        if (F is not null)
        {
            Steps.AddFormula("Antiderivative", $"F({x}) = {F.ToLatex()}", "antiderivative");
        }

        Expression total = Expression.Constant(Rational.Zero);
        Rational approx = Rational.Zero;
        Rational moduli = Rational.Zero;
        bool valued = true;                 // false once a numerical piece has no verified value
        bool exact = true;
        var reasons = new List<string>();
        for (int k = 0; k + 1 < cuts.Count; k++)
        {
            if (F is not null && WholePiece(F, x, cuts[k], cuts[k + 1]) is { } whole)
            {
                reasons.Add(whole.Reason);
                if (whole.Convergence == Convergence.Divergent)
                {
                    Steps.Add("A piece diverges, so the integral diverges", null, whole.Reason);
                    return whole;
                }
                total += whole.Exact!;
                approx += whole.Value!.Value;
                moduli += Rational.Abs(whole.Value!.Value);
                continue;
            }
            var a = cuts[k];
            var b = cuts[k + 1];
            var mid = RealNumbers.Between(a, b);
            foreach (var (from, to, critical) in new[] { (a, (Rational?)mid, -1), ((Rational?)mid, b, 1) })
            {
                var piece = Piece(f, F, x, from, to, critical);
                reasons.Add(piece.Reason);
                if (piece.Convergence == Convergence.Divergent)
                {
                    Steps.Add("A piece diverges, so the integral diverges", null, piece.Reason);
                    return new(Convergence.Divergent, null, null, piece.Reason);
                }
                if (piece.Convergence == Convergence.Undecided)
                {
                    return piece;
                }

                if (piece.Exact is { } pe)
                {
                    total += pe;
                }
                else
                {
                    exact = false;
                }

                if (piece.Value is { } pv)
                {
                    approx += pv;
                    moduli += Rational.Abs(pv);
                }
                else
                {
                    valued = false;
                }
            }
        }
        var t = PolynomialSystems.Normal(total);
        if (exact && LimitAlgebra.Approximate(t) is { } tv)
        {
            Steps.AddFormula("Value", $"\\int = {t.ToLatex()}");
            return new(Convergence.Convergent, t, tv, string.Join("; ", reasons.Distinct()));
        }
        if (lower is { IsZero: true } && upper is null && ReciprocalOdd(f, x))
        {
            Steps.AddFormula("Substitute x = 1/u: the integral equals its own negative",
                $"\\int_0^\\infty f({x})\\,d{x} = \\int_0^\\infty f(1/u)\\,u^{{-2}}\\,du = -\\int_0^\\infty f(u)\\,du = 0", "substitution x = 1/u");
            return new(Convergence.Convergent, Expression.Constant(Rational.Zero), Rational.Zero, string.Join("; ", reasons.Distinct().Append("substitution x = 1/u")));
        }
        if (!valued)
        {
            Steps.Add("Convergent; no numerical value could be verified", null);
            return new(Convergence.Convergent, null, null, string.Join("; ", reasons.Distinct().Append("no verified numerical value")));
        }

        // pieces that cancel leave their rounding errors: the whole interval once more with more digits
        Rational? sum = Rational.Abs(approx) > moduli * Tenth(2) ? RationalMath.RoundRelative(approx, ValueDigits)
            : AfterCancellation(f, variable, lower, upper, moduli);
        if (sum is { } value)
        {
            Steps.AddValue("Value (numerical)", "I", value, approximate: true);
        }

        return new(Convergence.Convergent, null, sum, string.Join("; ", reasons.Distinct()));
    }

    // 0 if the terms cancel down to the noise of 40 digits, as for an odd integrand; null if too few digits are left
    private static Rational? AfterCancellation(Expression f, Expression variable, Rational? lower, Rational? upper, Rational moduli)
    {
        const int digits = 40;
        try
        {
            var value = Antiderivatives.Quiet(() => Quadrature(f, variable, lower, upper, digits));
            return value.IsZero ? value
                : Rational.Abs(value) < moduli * Tenth(digits - ValueDigits) ? null
                : RationalMath.RoundRelative(value, ValueDigits);
        }
        catch (Exception e) when (e is ArithmeticException or ArgumentException or NotSupportedException)
        {
            return null;
        }
    }

    // critical points inside: excluded points of the domain, ascending; null if one of them is irrational
    private static List<Rational>? InnerSingularities(Expression f, Expression variable, Rational? lower, Rational? upper)
    {
        var domain = Antiderivatives.Quiet(() => CurveAnalysis.Domain(f, variable));
        var inner = new List<Rational>();
        foreach (var i in domain.Intervals)
        {
            foreach (var e in new[] { i.Lower, i.Upper })
            {
                if (e is not null && LimitAlgebra.Approximate(e) is { } v && (lower is null || v > lower) && (upper is null || v < upper)
                    && (e is ConstantExpression ? !domain.Contains(v) : Excluded(domain, v)) && !inner.Contains(v))
                {
                    if (e is not ConstantExpression)
                    {
                        return null;
                    }

                    inner.Add(v);
                }
            }
        }

        inner.Sort();
        return inner;
    }

    // an irrational end point such as pi/2 cannot be tested with domain.Contains (only its approximation is known): it is
    // excluded unless some interval of the domain is closed there
    private static bool Excluded(IntervalSet domain, Rational point)
    {
        bool At(Expression? end) => end is not null && LimitAlgebra.Approximate(end) is { } w
            && Rational.Abs(w - point) < new Rational(1, BigInteger.Pow(10, 25));
        return !domain.Intervals.Any(i => i.LowerClosed && At(i.Lower) || i.UpperClosed && At(i.Upper));
    }

    // ∫_a^b f = lim_{x→b^-} F - lim_{x→a^+} F when f is continuous on (a, b); null if a limit is not decided
    private static ImproperIntegralResult? WholePiece(Expression F, string x, Rational? a, Rational? b)
    {
        var la = Antiderivatives.Quiet(() => LimitAlgebra.Compute(F, x, a is { } av ? Approach.Right(av) : Approach.Infinity(-1)));
        var lb = Antiderivatives.Quiet(() => LimitAlgebra.Compute(F, x, b is { } bv ? Approach.Left(bv) : Approach.Infinity(1)));
        foreach (var (l, bound, side) in new[] { (la, a, -1), (lb, b, 1) })
        {
            if (l.Kind is LimitKind.PlusInfinity or LimitKind.MinusInfinity or LimitKind.Oscillates)
            {
                Steps.AddFormula(l.IsInfinite ? "The antiderivative is unbounded" : "The antiderivative has no limit",
                    $"\\lim_{{{x} \\to {EndLatex(bound, side)}}} F({x}) = {(l.Kind == LimitKind.PlusInfinity ? "\\infty" : l.Kind == LimitKind.MinusInfinity ? "-\\infty" : "\\text{does not exist}")}", "fundamental theorem");
                return new(Convergence.Divergent, null, null, l.IsInfinite ? "infinite limit of the antiderivative" : "the antiderivative oscillates");
            }
        }
        if (!la.IsFinite || !lb.IsFinite)
        {
            return null;
        }

        var value = PolynomialSystems.Normal(lb.Value! - la.Value!);
        if (LimitAlgebra.Approximate(value) is not { } v)
        {
            return null;
        }

        Steps.AddFormula("Limits of the antiderivative",
            $"\\int_{{{Bound(a, -1)}}}^{{{Bound(b, 1)}}} = \\lim_{{{x} \\to {EndLatex(b, 1)}}} F - \\lim_{{{x} \\to {EndLatex(a, -1)}}} F = {lb.Value!.ToLatex()} - {la.Value!.ToLatex()} = {value.ToLatex()}", "fundamental theorem");
        return new(Convergence.Convergent, value, v, "finite limits of the antiderivative");
    }

    private static string EndLatex(Rational? r, int side) => r is { } v ? LatexFormatter.Format(v) + (side > 0 ? "^-" : "^+") : side > 0 ? "\\infty" : "-\\infty";

    private static string Bound(Rational? r, int sign) => r is { } v ? LatexFormatter.Format(v) : sign < 0 ? "-\\infty" : "\\infty";

    // ∫_from^to f with the critical end at `to` (critical = 1) or `from` (critical = -1); the other end is a regular point
    private static ImproperIntegralResult Piece(Expression f, Expression? F, string x, Rational? from, Rational? to, int critical)
    {
        var end = critical > 0 ? to : from;
        var regular = (critical > 0 ? from : to)!.Value;
        var approach = end is { } e ? new Approach(e, -critical) : Approach.Infinity(critical);
        var endTex = end is { } ev ? LatexFormatter.Format(ev) + (critical > 0 ? "^-" : "^+") : critical > 0 ? "\\infty" : "-\\infty";

        // a regular end point: f has a finite limit there and the integral is proper
        bool proper = end is not null && Antiderivatives.Quiet(() => LimitAlgebra.Compute(f, x, approach)) is { IsFinite: true };

        if (F is not null)
        {
            var lim = Antiderivatives.Quiet(() => LimitAlgebra.Compute(F, x, approach));
            var Fr = RealNumbers.ValueAt(F, x, regular) is not null ? F.Substitute(x, Expression.Constant(regular)).Tidy() : null;
            if (Fr is not null && lim.Kind != LimitKind.Unknown && lim.Kind != LimitKind.Bounded)
            {
                if (lim.IsFinite)
                {
                    var value = (critical > 0 ? lim.Value! - Fr : Fr - lim.Value!).Tidy();
                    Steps.AddFormula("Limit of the antiderivative", $"\\lim_{{{x} \\to {endTex}}} F({x}) = {lim.Value!.ToLatex()}", "fundamental theorem");
                    if (LimitAlgebra.Approximate(value) is { } v)
                    {
                        return new(Convergence.Convergent, value, v, proper ? "proper integral" : "finite limit of the antiderivative");
                    }
                }
                else
                {
                    Steps.AddFormula(lim.IsInfinite ? "The antiderivative is unbounded" : "The antiderivative has no limit",
                        $"\\lim_{{{x} \\to {endTex}}} F({x}) = {(lim.Kind == LimitKind.PlusInfinity ? "\\infty" : lim.Kind == LimitKind.MinusInfinity ? "-\\infty" : "\\text{does not exist}")}", "fundamental theorem");
                    return new(Convergence.Divergent, null, null, lim.IsInfinite ? "infinite limit of the antiderivative" : "the antiderivative oscillates");
                }
            }
        }
        if (proper)
        {
            return new(Convergence.Convergent, null, Estimate(f, x, from, to), "proper integral");
        }

        var decision = Compare(f, x, end, critical);
        if (decision.Convergence == Convergence.Undecided && end is null && Dirichlet(f, x, critical) is { } oscillating)
        {
            if (oscillating.Convergence != Convergence.Convergent)
            {
                return oscillating;
            }

            decision = oscillating;
        }
        // several oscillating factors: also where a comparison decides, the value comes from the rewritten terms
        else if (end is null && decision.Convergence != Convergence.Divergent && Rewritten(f, x, critical, regular) is { } rewritten)
        {
            return rewritten;
        }

        if (decision.Convergence != Convergence.Convergent)
        {
            return decision;
        }

        var numeric = Estimate(f, x, from, to);
        if (numeric is { } nv)
        {
            Steps.AddValue("Numerical value of the piece (double-exponential quadrature)", "I", nv, approximate: true);
        }

        return new(Convergence.Convergent, null, numeric, decision.Reason);
    }

    // the value of a piece to ValueDigits digits by the rules of Quadrature; null if the step sizes do not agree or if
    // cancellation leaves nothing that can be told from rounding
    private static Rational? Estimate(Expression f, string x, Rational? a, Rational? b)
    {
        try
        {
            var nodes = new NodeTable { Finest = ValueLevels };
            var (value, scale) = PieceSum(f, x, a, b, ValueDigits, nodes);
            if (scale.IsZero)
            {
                return Rational.Zero;
            }

            int lost = value.IsZero ? ValueDigits : Math.Max(0, Magnitude(scale) - Magnitude(value));
            if (lost > 2)
            {
                // a small value next to large terms: once more with the places that the cancellation costs
                int extra = Math.Min(lost, 2 * ValueDigits) + 5;
                (value, scale) = PieceSum(f, x, a, b, ValueDigits + extra, nodes);
                if (value.IsZero || Magnitude(scale) - Magnitude(value) > extra)
                {
                    return null;
                }
            }

            return RationalMath.RoundRelative(value, ValueDigits);
        }
        catch (Exception e) when (e is ArithmeticException or ArgumentException or NotSupportedException)
        {
            return null;
        }
    }

    /// <summary>Comparison with $p$-integrals at the critical end (see <see cref="Evaluate"/>).</summary>
    private static ImproperIntegralResult Compare(Expression f, string x, Rational? end, int critical)
    {
        // write the end as s -> +∞: at infinity x = critical·s, at a finite point x = end - critical/s (t = 1/s -> 0+)
        const string s = "s⁣";
        var sv = Expression.Variable(s);
        var g = end is null ? f.Substitute(x, critical * sv) : f.Substitute(x, Expression.Constant(end.Value) - critical / sv);
        g = g.Tidy();
        bool atInfinity = end is null;
        // at infinity: ∫ f dx ~ ∫ g ds, convergent iff g = O(s^{-p}), p > 1;
        // at a point: ∫ f dx = ∫ g(s) s^{-2} ds over s -> ∞, i.e. f ~ t^{-p} converges iff p < 1
        var h = atInfinity ? g : (g / (sv * sv)).Tidy();
        var hl = Antiderivatives.Quiet(() => LimitAlgebra.Compute(h, s, Approach.Infinity(1)));
        int sign = hl.Sign != 0 ? hl.Sign : LimitAlgebra.SampleSign(h, s, Approach.Infinity(1));
        var name = atInfinity ? "x" : "t";
        if (LimitAlgebra.Leading(h, s) is { } lead && lead.Approx != Rational.Zero)
        {
            var p = -lead.Power;
            var q = atInfinity ? p : 2 - p;   // f ~ c·t^{-q} at a finite point
            var tex = $"|f| \\sim {LatexFormatter.Format(Rational.Abs(lead.Approx))} \\cdot {name}^{{{LatexFormatter.Format(-q)}}}";
            bool converges = p > 1;
            Steps.AddFormula(converges ? "Limit comparison with a convergent p-integral" : "Limit comparison with a divergent p-integral",
                tex, atInfinity ? "p-integral: converges for p > 1" : "p-integral: converges for p < 1");
            return new(converges ? Convergence.Convergent : Convergence.Divergent, null, null,
                $"limit comparison with {name}^-{q} ({(atInfinity ? "p > 1 converges" : "p < 1 converges")})");
        }
        // logarithmic factors: |f| ~ c·s^{-p}·(ln s)^k, the Bertrand integral ∫^∞ s^{-p} (ln s)^k ds converges iff p > 1, or p = 1 and k < -1
        if (LogLeading(h, s) is { } logLead && logLead.K != 0)
        {
            var (_, power, k) = logLead;
            var p = -power;
            bool converges = p > 1 || (p == 1 && k < -1);
            var q = atInfinity ? p : 2 - p;
            var tex = $"|f| \\sim c \\cdot {name}^{{{LatexFormatter.Format(-q)}}} \\left|\\ln {name}\\right|^{{{k}}}";
            Steps.AddFormula(converges ? "Limit comparison with a convergent logarithmic p-integral" : "Limit comparison with a divergent logarithmic p-integral",
                tex, "the power decides; for the critical power the logarithm decides (converges for an exponent below -1)");
            return new(converges ? Convergence.Convergent : Convergence.Divergent, null, null,
                $"limit comparison with {name}^{-q}·|ln {name}|^{k}");
        }
        var abs = sign > 0 ? h : sign < 0 ? (-h).Tidy() : Expression.Abs(h);
        foreach (var p in new Rational[] { 2, new(3, 2), new(11, 10) })
        {
            var l = Antiderivatives.Quiet(() => LimitAlgebra.Compute(Expression.Pow(sv, Expression.Constant(p)) * abs, s, Approach.Infinity(1)));
            if (l.IsFinite)
            {
                Steps.AddFormula("Comparison test: absolutely convergent", $"\\lim s^{{{LatexFormatter.Format(p)}}}\\,|f| = {l.Value!.ToLatex()} < \\infty", "comparison with a p-integral");
                return new(Convergence.Convergent, null, null, $"comparison with s^-{p} (absolutely convergent)");
            }
        }
        var lin = Antiderivatives.Quiet(() => LimitAlgebra.Compute(sv * h, s, Approach.Infinity(1)));
        if ((lin.IsFinite && !lin.IsZero) || lin.IsInfinite)
        {
            Steps.AddFormula("Comparison test: divergent", $"\\lim s\\,f \\ne 0", "comparison with 1/s");
            return new(Convergence.Divergent, null, null, "comparison with 1/s (divergent)");
        }
        Steps.Add("No comparison test decides", null);
        return new(Convergence.Undecided, null, null, "no comparison test decides");
    }

    // f(1/x)/x² = -f(x): then x = 1/u turns ∫_0^∞ f into its own negative, so a convergent integral is 0
    private static bool ReciprocalOdd(Expression f, string x)
    {
        var v = Expression.Variable(x);
        var sum = Antiderivatives.Quiet(() => PolynomialSystems.Normal(f + f.Accept(new ReciprocalSubstitution(x)) / (v * v)));
        if (sum is null || !sum.IsZero)
        {
            return false;
        }
        // guard against a symbolic slip: the identity must also hold at sample points
        foreach (var t in new Rational[] { new(1, 3), new(5, 2), new(7) })
        {
            if (RealNumbers.ValueAt(f, x, t) is not { } a || RealNumbers.ValueAt(f, x, 1 / t) is not { } b || Rational.Abs(a + b / (t * t)) > new Rational(1, 1_000_000_000))
            {
                return false;
            }
        }

        return true;
    }

    // x -> 1/x, with ln x -> -ln x so that the logarithms cancel without a separate log expansion
    private sealed class ReciprocalSubstitution(string x) : ExpressionRewriter
    {
        public override Expression VisitVariable(VariableExpression expression) => expression.Name == x ? 1 / expression : expression;

        public override Expression VisitFunction(FunctionExpression expression)
            => expression is { FunctionName: KnownFunctions.Ln, Argument: VariableExpression v } && expression.GetType() == typeof(FunctionExpression) && v.Name == x
                ? -expression
                : base.VisitFunction(expression);
    }

    /// <summary>
    /// Leading behaviour $c\,s^{p}\,(\ln s)^k$ of $e$ for $s \to +\infty$: products, quotients and integer powers of factors
    /// whose leading power term is known, and of logarithms $\ln u$ with $u \sim a\,s^{q}$, $q \ne 0$, so that $\ln u \sim q \ln s$.
    /// <c>null</c> if a factor has another form.
    /// </summary>
    private static (Rational Approx, Rational Power, int K)? LogLeading(Expression e, string s)
    {
        switch (e)
        {
            case NegateExpression n when LogLeading(n.Operand, s) is { } l: return (-l.Approx, l.Power, l.K);
            case MultiplyExpression m when m.GetType() == typeof(MultiplyExpression) && LogLeading(m.Left, s) is { } a && LogLeading(m.Right, s) is { } b:
                return (a.Approx * b.Approx, a.Power + b.Power, a.K + b.K);
            case DivideExpression d when d.GetType() == typeof(DivideExpression) && LogLeading(d.Left, s) is { } a && LogLeading(d.Right, s) is { } b && !b.Approx.IsZero:
                return (a.Approx / b.Approx, a.Power - b.Power, a.K - b.K);
            case PowerExpression { Exponent: ConstantExpression { Value: { IsInteger: true } r } } pw when pw.GetType() == typeof(PowerExpression)
                && Rational.Abs(r) < 64 && LogLeading(pw.Base, s) is { } b && !b.Approx.IsZero:
                return (Rational.Pow(b.Approx, (int)r.Numerator), b.Power * r, b.K * (int)r.Numerator);
            case FunctionExpression { FunctionName: KnownFunctions.Ln } fn when fn.GetType() == typeof(FunctionExpression) && LimitAlgebra.Leading(fn.Argument, s) is { } u && !u.Power.IsZero:
                return (u.Power, Rational.Zero, 1);
        }
        return LimitAlgebra.Leading(e, s) is { } lead && lead.Approx != Rational.Zero ? (lead.Approx, lead.Power, 0) : null;
    }
}
