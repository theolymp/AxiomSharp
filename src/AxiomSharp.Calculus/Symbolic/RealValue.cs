using System.Numerics;
using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Solving;

namespace AxiomSharp.Calculus;

internal static class VariableNames
{
    /// <summary>The name of a variable given as an expression.</summary>
    public static string Of(Expression variable) => variable is VariableExpression v
        ? v.Name
        : throw new ArgumentException($"'{variable}' is not a variable.", nameof(variable));
}

/// <summary>
/// A real number as an exact expression (rational, quadratic surd $a + b\sqrt d$, Cardano form, multiple of $\pi$, …)
/// together with an approximation to 40 digits. Numerically isolated roots of polynomials without a solution formula have
/// <see cref="IsExact"/> = <c>false</c>; their <see cref="Value"/> is then the approximation.
/// </summary>
/// <param name="Value">The number as an expression without variables.</param>
/// <param name="Approximation">Rational approximation (exact if <see cref="Value"/> is rational).</param>
/// <param name="IsExact">True if <see cref="Value"/> is the exact number.</param>
public sealed record RealValue(Expression Value, Rational Approximation, bool IsExact) : IComparable<RealValue>, IMathFormattable
{
    internal AlgebraicNumber? Algebraic { get; init; }

    /// <summary>True if the number is rational (then <see cref="Approximation"/> is exact).</summary>
    public bool IsRational => IsExact && Value is ConstantExpression;

    /// <summary>The rational value, or <c>null</c> if the number is irrational or approximate.</summary>
    public Rational? RationalValue => IsRational ? ((ConstantExpression)Value).Value : null;

    /// <summary>A rational number.</summary>
    public static RealValue Of(Rational r) => new(Expression.Constant(r), r, true) { Algebraic = AlgebraicNumber.Of(r) };

    /// <summary>An exact number given as an expression without variables (approximated to 40 digits).</summary>
    /// <exception cref="ArgumentException">The expression contains variables or cannot be evaluated.</exception>
    public static RealValue Of(Expression value)
    {
        ArgumentNullException.ThrowIfNull(value);
        var t = value.Tidy();
        if (t is ConstantExpression c)
        {
            return Of(c.Value);
        }

        var a = LimitAlgebra.Approximate(t) ?? throw new ArgumentException($"'{value}' is not a real number.", nameof(value));
        return new RealValue(t, a, true);
    }

    internal static RealValue FromAlgebraic(AlgebraicNumber z)
    {
        if (z.IsRational)
        {
            return Of(z.A);
        }

        var approx = z.A + z.B * RationalMath.Sqrt(z.D, 45);
        return new RealValue(z.RealExpression().Tidy(), RationalMath.Round(approx, 42), true) { Algebraic = z };
    }

    internal static RealValue Approximate(Rational approximation) => new(Expression.Constant(approximation), approximation, false);

    /// <summary>Sign of the number (decided exactly for rational numbers and quadratic surds).</summary>
    public int Sign => Algebraic is { } z ? z.RealSign : Rational.Abs(Approximation) < LimitAlgebra.ZeroTolerance ? 0 : Approximation.Numerator.Sign;

    /// <summary>Orders by value (numbers closer than $10^{-30}$ compare equal).</summary>
    public int CompareTo(RealValue? other)
    {
        if (other is null)
        {
            return 1;
        }

        if (Algebraic is { } a && other.Algebraic is { } b && (a.IsRational || b.IsRational || a.D == b.D))
        {
            return (a - b).RealSign;
        }

        var d = Approximation - other.Approximation;
        return Rational.Abs(d) < LimitAlgebra.ZeroTolerance ? 0 : d.Numerator.Sign;
    }

    /// <summary>True if both numbers are equal (see <see cref="CompareTo"/>).</summary>
    public bool SameAs(RealValue other) => CompareTo(other) == 0;

    /// <summary>LaTeX of the exact value (with $\approx$ for an approximation).</summary>
    public string ToLatex() => IsExact && ExpressionTidy.Size(Value) <= 40
        ? Value.ToLatex()
        : $"\\approx {Approximation.ToDouble().ToString("G12", System.Globalization.CultureInfo.InvariantCulture)}";

    /// <inheritdoc/>
    public override string ToString() => IsExact ? Value.ToString() : $"≈{RationalMath.Round(Approximation, 12).ToDouble()}";
}

/// <summary>Exact real roots of polynomials, evaluation at exact points, and sample points of intervals.</summary>
internal static class RealNumbers
{
    private static readonly EvaluationContext Ctx = EvaluationContext.Empty.WithDigits(45);

    /// <summary>
    /// The real roots of <paramref name="p"/> with multiplicities, sorted: rational roots and roots of irreducible quadratic
    /// (and some quartic) factors exactly as surds, roots of cubic and quartic factors in the exact Cardano/trigonometric form
    /// of the equation solver, other roots isolated with a Sturm sequence and refined by bisection (inexact).
    /// </summary>
    public static List<(RealValue Root, int Multiplicity)> RealRoots(Polynomial<Rational> p)
    {
        var result = new List<(RealValue, int)>();
        if (p.Degree < 1)
        {
            return result;
        }

        foreach (var (factor, m) in AlgebraicRoots.SquareFree(p))
        {
            var (rational, rest) = factor.RationalRootsWithMultiplicity();
            foreach (var (r, _) in rational)
            {
                result.Add((RealValue.Of(r), m));
            }

            if (rest.Degree < 1)
            {
                continue;
            }

            var algebraic = rest.Degree <= 12 ? AlgebraicRoots.Of(rest) : null;
            if (algebraic is not null)
            {
                foreach (var root in algebraic.Where(z => z.Value.IsReal))
                {
                    result.Add((RealValue.FromAlgebraic(root.Value), m));
                }

                continue;
            }
            var isolated = Isolate(rest.MakeMonic());
            var formulas = rest.Degree <= 4 ? SolverRoots(rest) : [];
            foreach (var approx in isolated)
            {
                var exact = formulas.FirstOrDefault(f => Rational.Abs(f.Approximation - approx) < new Rational(1, BigInteger.Pow(10, 25)));
                result.Add((exact ?? RealValue.Approximate(approx), m));
            }
        }
        result.Sort((a, b) => a.Item1.CompareTo(b.Item1));
        return result;
    }

    private static List<RealValue> SolverRoots(Polynomial<Rational> p)
    {
        var list = new List<RealValue>();
        try
        {
            var x = Expression.Variable("x");
            var solutions = Antiderivatives.Quiet(() => new AxiomSharp.Core.Solving.EquationSolver().Solve(p.ToExpression(x), "x"));
            foreach (var s in solutions.Solutions)
            {
                if (s.GetVariables().Count > 0)
                {
                    continue;
                }

                if (LimitAlgebra.Approximate(s) is { } a)
                {
                    list.Add(new RealValue(s, a, true));
                }
            }
        }
        catch (Exception e) when (e is ArithmeticException or ArgumentException or NotSupportedException or InvalidOperationException)
        {
        }
        return list;
    }

    /// <summary>Real roots of a square-free polynomial, isolated with a Sturm sequence and refined to 42 digits.</summary>
    internal static List<Rational> Isolate(Polynomial<Rational> p)
    {
        var sturm = new List<Polynomial<Rational>> { p, p.Derivative() };
        while (!sturm[^1].IsZero && sturm[^1].Degree > 0)
        {
            var r = sturm[^2].DivRem(sturm[^1]).Remainder;
            if (r.IsZero)
            {
                break;
            }

            sturm.Add(-r);
        }
        int Changes(Rational t)
        {
            int changes = 0, last = 0;
            foreach (var s in sturm)
            {
                int sign = s.Evaluate(t).Numerator.Sign;
                if (sign == 0)
                {
                    continue;
                }

                if (last != 0 && sign != last)
                {
                    changes++;
                }

                last = sign;
            }
            return changes;
        }
        var bound = 1 + p.Coefficients.Take(p.Degree).Select(c => Rational.Abs(c / p.LeadingCoefficient)).DefaultIfEmpty(Rational.Zero).Max();
        var roots = new List<Rational>();
        var stack = new Stack<(Rational Lo, Rational Hi)>();
        stack.Push((-bound, bound));
        while (stack.Count > 0)
        {
            var (lo, hi) = stack.Pop();
            int n = Changes(lo) - Changes(hi);   // roots in (lo, hi]
            if (n == 0)
            {
                continue;
            }

            if (n == 1)
            {
                roots.Add(Refine(p, lo, hi));
                continue;
            }
            var mid = (lo + hi) / 2;
            stack.Push((lo, mid));
            stack.Push((mid, hi));
        }
        roots.Sort();
        return roots;
    }

    private static Rational Refine(Polynomial<Rational> p, Rational lo, Rational hi)
    {
        if (p.Evaluate(hi).IsZero)
        {
            return hi;
        }

        var eps = new Rational(1, BigInteger.Pow(10, 42));
        int slo = p.Evaluate(lo).Numerator.Sign;
        while (hi - lo > eps)
        {
            var mid = RationalMath.Round((lo + hi) / 2, 50);
            int s = p.Evaluate(mid).Numerator.Sign;
            if (s == 0)
            {
                return mid;
            }

            if (s == slo)
            {
                lo = mid;
            }
            else
            {
                hi = mid;
            }
        }
        return RationalMath.Round((lo + hi) / 2, 42);
    }

    /// <summary>Typed-variable form of the overload that takes the variable by name.</summary>
    public static RealValue? At(Expression g, VariableExpression x, RealValue p)
        => At(g, x.Name, p);

    /// <summary>
    /// $g(p)$: exactly in $\mathbb{Q}(\sqrt d)$ for a rational function $g$ at a surd point, otherwise by substituting the exact
    /// value and tidying (approximated to 40 digits). <c>null</c> if $g$ is not defined at $p$.
    /// </summary>
    public static RealValue? At(Expression g, string x, RealValue p)
    {
        if (p.Algebraic is { } z && RationalFunctions.TryParse(g, x, out var num, out var den))
        {
            var dv = AlgebraicRoots.Evaluate(den, z);
            if (dv.IsZero)
            {
                return null;
            }

            return RealValue.FromAlgebraic(AlgebraicRoots.Evaluate(num, z) / dv);
        }
        Expression e;
        try { e = g.Substitute(x, p.Value).Tidy(); }
        catch (Exception ex) when (ex is ArithmeticException or ArgumentException) { return null; }
        if (e is not ConstantExpression && p.IsExact)
        {
            var n = TrigRationalNormalizer.Normalize(e);
            if (ExpressionTidy.Size(n) < ExpressionTidy.Size(e))
            {
                e = n;
            }
        }
        if (e is ConstantExpression c)
        {
            return p.IsExact ? RealValue.Of(c.Value) : RealValue.Approximate(c.Value);
        }

        Rational a;
        try { a = g.Evaluate(Ctx.With(x, p.Approximation)); }
        catch (Exception ex) when (ex is ArithmeticException or ArgumentException or NotSupportedException or KeyNotFoundException or InvalidOperationException) { return null; }
        if (p.IsExact && LimitAlgebra.Approximate(e) is { } exactApprox)
        {
            a = exactApprox;
        }

        return p.IsExact ? new RealValue(e, a, true) : RealValue.Approximate(a);
    }

    /// <summary>Typed-variable form of the overload that takes the variable by name.</summary>
    public static Rational? ValueAt(Expression g, VariableExpression x, Rational t)
        => ValueAt(g, x.Name, t);

    /// <summary>$g(t)$ to 45 digits, or <c>null</c> if $g$ is not defined at $t$.</summary>
    public static Rational? ValueAt(Expression g, string x, Rational t)
    {
        try { return g.Evaluate(Ctx.With(x, t)); }
        catch (Exception ex) when (ex is ArithmeticException or ArgumentException or NotSupportedException or KeyNotFoundException or InvalidOperationException) { return null; }
    }

    /// <summary>The simplest rational number (smallest denominator, then numerator) strictly between <paramref name="lo"/> and
    /// <paramref name="hi"/>; an end point <c>null</c> means $\mp\infty$.</summary>
    public static Rational Between(Rational? lo, Rational? hi)
    {
        if (lo is null && hi is null)
        {
            return Rational.Zero;
        }

        if (lo is null)
        {
            return hi!.Value > Rational.Zero ? Rational.Zero : Rational.Floor(hi.Value) - 1;
        }

        if (hi is null)
        {
            return lo.Value < Rational.Zero ? Rational.Zero : Rational.Floor(lo.Value) + 1;
        }

        return Simplest(lo.Value, hi.Value);
    }

    // Stern–Brocot search for the simplest rational in the open interval (a, b)
    private static Rational Simplest(Rational a, Rational b)
    {
        if (a >= b)
        {
            throw new ArgumentException("Empty interval.");
        }

        if (a < Rational.Zero && b > Rational.Zero)
        {
            return Rational.Zero;
        }

        if (b <= Rational.Zero)
        {
            return -Simplest(-b, -a);
        }

        var fl = Rational.Floor(a);
        if (fl + 1 < b)
        {
            return fl + 1;
        }

        var fa = a - fl;
        var fb = b - fl;   // 0 <= fa < fb <= 1
        if (fa.IsZero)
        {
            return fl + 1 / (Rational.Floor(1 / fb) + 1);
        }

        return fl + 1 / Simplest(1 / fb, 1 / fa);
    }
}
