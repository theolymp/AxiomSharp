using System.Collections.Immutable;
using System.Numerics;
using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Core.Solving;

/// <summary>A real root $x_0$ whose existence and uniqueness in $[\text{Lower}, \text{Upper}]$ is proved.</summary>
/// <param name="Value">The root, rounded to 40 digits unless it is rational.</param>
/// <param name="Multiplicity">The order $m$: $f(x_0) = \dots = f^{(m-1)}(x_0) = 0 \ne f^{(m)}(x_0)$.</param>
/// <param name="Exact">The root in closed form, such as $\frac{\pi}{6}$ or $\sqrt 2$, if a simple one was found and proved.</param>
/// <param name="Lower">Lower end of the proved enclosure.</param>
/// <param name="Upper">Upper end of the proved enclosure.</param>
public sealed record RealRoot(Rational Value, int Multiplicity, Expression? Exact, Rational Lower, Rational Upper)
{
    /// <summary>The closed form, or the rounded value.</summary>
    public Expression ToExpression() => Exact ?? ConstantExpression.Approximately(Value);

    // the closed form among the solutions of an exact method that is the proved root, or null
    internal static Expression? Match(IEnumerable<Expression> solutions, RealRoot root)
        => solutions.FirstOrDefault(s => s is not ConstantExpression && s.GetVariables().IsEmpty
            && Rational.Abs(s.Evaluate(40) - root.Value) < new Rational(1, System.Numerics.BigInteger.Pow(10, 28)));

    // the correctly rounded double
    private static double Nearest(Rational v)
        => double.Parse(Rational.Round(v * Rational.Pow(10, 40)).Numerator + "e-40", System.Globalization.CultureInfo.InvariantCulture);

    /// <inheritdoc/>
    public override string ToString() => (Exact?.ToString() ?? "≈ " + Nearest(Value).ToString("R", System.Globalization.CultureInfo.InvariantCulture)) + (Multiplicity > 1 ? $" (multiplicity {Multiplicity})" : "");
}

/// <summary>A range in which neither the presence nor the absence of a root could be proved; <c>null</c> stands for an infinite end.</summary>
/// <param name="Lower">Lower end.</param>
/// <param name="Upper">Upper end.</param>
public readonly record struct UndecidedRange(Rational? Lower, Rational? Upper);

/// <summary>The proved real roots of a function together with the ranges that stayed open.</summary>
/// <param name="Roots">The roots in ascending order.</param>
/// <param name="Undecided">The ranges that may hold further roots; empty if the list of roots is proved to be complete.</param>
public sealed record RealRootSet(ImmutableArray<RealRoot> Roots, ImmutableArray<UndecidedRange> Undecided)
{
    /// <summary><c>true</c> if it is proved that there are no other roots in the range that was searched.</summary>
    public bool IsComplete => Undecided.IsEmpty;

    /// <inheritdoc/>
    public override string ToString() => "{" + string.Join(", ", Roots) + "}" + (IsComplete ? "" : " and possibly others");
}

/// <summary>
/// All real roots of a function with a proof: interval arithmetic excludes ranges without a root, and the interval Newton method proves
/// existence and uniqueness where there is one.
/// </summary>
/// <remarks>
/// <para><b>Exclusion.</b> If the enclosure of $f(X)$ does not contain $0$, there is no root in $X$. The enclosure uses the Taylor form
/// $f(X) \subseteq f(m) + f'(m)(X-m) + \tfrac12 f''(X)(X-m)^2$, whose error falls with the square of the width.</para>
/// <para><b>Existence and uniqueness.</b> If $0 \notin f'(X)$, $f$ is strictly monotone on $X$: opposite signs at the ends prove exactly one root,
/// equal signs none. The step $N(X) = m - f(m)/f'(X)$ contains every root in $X$ and shrinks it quadratically.</para>
/// <para><b>Multiple roots.</b> No finite accuracy can prove that a value is exactly $0$. Therefore simple closed forms $c$ are tried; if
/// $f(c), \dots, f^{(m-1)}(c)$ simplify to $0$ and $0 \notin f^{(m)}(X)$, $c$ is the only root in $X$, of order $m$.</para>
/// <para><b>Unbounded ranges.</b> On $[a, \infty)$ there is no root if $f^{(n)}$ has one sign there and $f(a), \dots, f^{(n-1)}(a)$ have the same one.</para>
/// </remarks>
public static class CertifiedRoots
{
    /// <summary>All real roots of $f$ on the whole line.</summary>
    /// <exception cref="NotSupportedException">No interval arithmetic is known for a function in $f$, or $f$ has other variables.</exception>
    /// <exception cref="ArgumentException">$f$ is $0$ everywhere.</exception>
    public static RealRootSet Find(Expression f, Expression x) => Find(f, x, null, null);

    /// <summary>All real roots of $f$ in $[a, b]$; <c>null</c> stands for an infinite end.</summary>
    /// <exception cref="NotSupportedException">No interval arithmetic is known for a function in $f$, or $f$ has other variables.</exception>
    /// <exception cref="ArgumentException">$f$ is $0$ everywhere, or $a > b$.</exception>
    public static RealRootSet Find(Expression f, Expression x, Rational? a, Rational? b)
    {
        ArgumentNullException.ThrowIfNull(f);
        return SymbolIsolation.Run([f], x as VariableExpression ?? throw new ArgumentException("A variable is needed.", nameof(x)),
            (e, name) => Find(e[0], name, a, b),
            static (r, restore, _) => r with { Roots = [.. r.Roots.Select(q => q with { Exact = q.Exact is { } s ? restore(s) : null })] });
    }

    internal static RealRootSet Find(Expression f, string x, Rational? a = null, Rational? b = null)
    {
        if (a > b)
        {
            throw new ArgumentException("The lower end must not be above the upper end.", nameof(a));
        }

        if (Approximation.In(f))
        {
            // the roots belong to the rounded numbers, so none of them is an exact value of the equation as meant
            var computed = Find(Approximation.Strip(f), x, a, b);
            return computed with { Roots = [.. computed.Roots.Select(r => r with { Exact = null })] };
        }

        if (f.GetVariables().Remove(x) is { IsEmpty: false } others)
        {
            throw new NotSupportedException($"Other variables than {x}: {string.Join(", ", others)}.");
        }

        RealRootSet result;
        using (Steps.Suppress())
        {
            result = new Search(f, x, a, b).Run();
        }

        Steps.Add(result.IsComplete ? $"Interval Newton method: {result} are all real roots" : $"Interval Newton method: {result}", rule: "certified roots");
        return result;
    }

    /// <summary>
    /// Whether $f$ is continuous on $[a, b]$, proved with interval arithmetic: <c>true</c> if every piece of a subdivision has an
    /// enclosure of $f$ that is finite and continuous, <c>false</c> if $f$ is not defined at a point of $[a, b]$ (division by $0$,
    /// a logarithm of $0$, ...; the point is returned as <paramref name="gap"/>), <c>null</c> if neither could be shown.
    /// </summary>
    /// <remarks>Used before the fundamental theorem $\int_a^b f\,dx = F(b) - F(a)$, which needs $f$ continuous on $[a, b]$.</remarks>
    public static bool? IsContinuousOn(Expression f, Expression x, Rational a, Rational b, out Rational? gap)
        => IsContinuousOn(f, x, a, b, out gap, out _);

    // place: the gap for a message, "= sqrt(2)" where the root is known exactly and "≈ 1.133" where it is not
    internal static bool? IsContinuousOn(Expression f, Expression x, Rational a, Rational b, out Rational? gap, out string? place)
    {
        ArgumentNullException.ThrowIfNull(f);
        gap = null;
        place = null;
        if (x is not VariableExpression v)
        {
            throw new ArgumentException("A variable is needed.", nameof(x));
        }

        if (a > b)
        {
            (a, b) = (b, a);
        }

        if (Pole(f, v, a, b) is { } pole)
        {
            var known = pole.Exact is ConstantExpression c ? c.Value : (Rational?)null;
            gap = known ?? pole.Value;
            place = pole.Exact is { } closed ? (known is { } number ? Place(number) : $"= {Readable(closed)}") : Approximately(pole.Value);
            return false;
        }

        var work = new Stack<(Rational Lo, Rational Hi, int Depth)>();
        work.Push((a, b, 0));
        bool decided = true;
        while (work.Count > 0)
        {
            var (lo, hi, depth) = work.Pop();
            IntervalJet? j;
            try { j = IntervalJet.Of(f, v.Name, new Bounds(Bounds.Around(lo).Lo, Bounds.Around(hi).Hi), 0); }
            catch (NotSupportedException) { return null; }
            if (j is { Smooth: true } && j[0].IsFinite)
            {
                continue;
            }

            if (depth >= 40)
            {
                // a tiny piece that is not proved continuous: a point where f is not defined decides it
                foreach (var t in new[] { lo, (lo + hi) / 2, hi, Simplest(lo, hi) })
                {
                    if (!Defined(f, v.Name, t)) { gap = t; place = Place(t); return false; }
                }

                decided = false;
                continue;
            }
            var mid = (lo + hi) / 2;
            work.Push((mid, hi, depth + 1));
            work.Push((lo, mid, depth + 1));
            if (work.Count > 4000)
            {
                return null;
            }
        }
        return decided ? true : null;
    }

    // f = N/D (also tan = sin/cos, ...) with a proved root of D in [a, b] at which N is proved not to vanish: a pole
    private static RealRoot? Pole(Expression f, VariableExpression x, Rational a, Rational b)
    {
        // a pole stays one under a constant factor and next to a term that is continuous, hence bounded
        switch (f)
        {
            case NegateExpression minus:
                return Pole(minus.Operand, x, a, b);
            case MultiplyExpression { Left: ConstantExpression { Value.IsZero: false } } scaled:
                return Pole(scaled.Right, x, a, b);
            case MultiplyExpression { Right: ConstantExpression { Value.IsZero: false } } scaled:
                return Pole(scaled.Left, x, a, b);
            case AddExpression or SubtractExpression:
                var terms = f.GetChildren().ToArray();
                foreach (var (one, other) in new[] { (terms[0], terms[1]), (terms[1], terms[0]) })
                {
                    if (Pole(one, x, a, b) is { } found && IsContinuousOn(other, x, a, b, out _) == true)
                    {
                        return found;
                    }
                }

                return null;
        }

        var (n, d) = f switch
        {
            DivideExpression q => (q.Left, q.Right),
            FunctionExpression { FunctionName: KnownFunctions.Tan or KnownFunctions.Sec } t => (Expression.Function("sin", t.Argument), Expression.Function("cos", t.Argument)),
            FunctionExpression { FunctionName: KnownFunctions.Cot or KnownFunctions.Csc } t => (Expression.Function("cos", t.Argument), Expression.Function("sin", t.Argument)),
            _ => (null!, null!),
        };
        if (d is null || d.IsConstant)
        {
            return null;
        }

        try
        {
            foreach (var r in Find(d, x.Name, a, b).Roots)
            {
                if (IntervalJet.Of(n, x.Name, new Bounds(Bounds.Around(r.Lower).Lo, Bounds.Around(r.Upper).Hi), 0) is { Smooth: true } j && !j[0].HasZero)
                {
                    return r;
                }
            }
        }
        catch (Exception e) when (e is NotSupportedException or ArgumentException) { }
        return null;
    }

    // a rational as it is if it is short enough to read
    private static string Place(Rational t)
        => $"{t}" is { Length: <= 20 } text ? $"= {text}" : Approximately(t);

    // pi/2 and 2*pi/3 read better than 1/2 * pi and 2/3 * pi
    private static string Readable(Expression root)
    {
        var text = System.Text.RegularExpressions.Regex.Replace($"{root}", @"(?<![\d/^])1/(\d+) \* pi(?![\w^])", "pi/$1");
        return System.Text.RegularExpressions.Regex.Replace(text, @"(?<![\d/^])(\d+)/(\d+) \* pi(?![\w^])", "$1*pi/$2");
    }

    private static string Approximately(Rational t)
        => "≈ " + t.ToDouble().ToString("G4", System.Globalization.CultureInfo.InvariantCulture);

    private static bool Defined(Expression f, string x, Rational t)
    {
        try { return IntervalJet.Of(f, x, Bounds.Around(t), 0) is { } j && j[0].IsFinite; }
        catch (NotSupportedException) { return true; }
        catch (ArithmeticException) { return false; }
    }

    /// <summary>The sign of $f$ at a rational point where it is not 0; <c>null</c> if $f$ is not defined there.</summary>
    /// <exception cref="NotSupportedException">The sign is not decided.</exception>
    internal static int? SignAt(Expression f, string x, Rational t)
    {
        if (IntervalJet.Of(f, x, Bounds.Around(t), 0) is not { } j)
        {
            return null;
        }

        return j.Smooth && j[0].Sign != 0 ? j[0].Sign : throw new NotSupportedException($"The sign of '{f}' at {x} = {t} is not decided.");
    }

    /// <summary>Whether $f$ is defined at the point; <c>null</c> if that is not decided.</summary>
    internal static bool? DefinedAt(Expression f, string x, RealRoot c) => new Search(f, x, null, null).Defined(c);

    /// <summary>The fraction with the smallest denominator in $[lo, hi]$.</summary>
    internal static Rational Simplest(Rational lo, Rational hi)
    {
        if (lo.IsNegative && !hi.IsNegative || lo.IsZero)
        {
            return Rational.Zero;
        }

        if (hi.IsNegative)
        {
            return -Simplest(-hi, -lo);
        }

        var floor = Rational.Floor(lo);
        if (floor == lo)
        {
            return floor;
        }

        return floor + 1 <= hi ? floor + 1 : floor + Rational.One / Simplest(Rational.One / (hi - floor), Rational.One / (lo - floor));
    }

    private sealed class Search(Expression f, string x, Rational? a, Rational? b)
    {
        private const int MaxBoxes = 12_000;
        private const double Grid = 1.0371;                      // no round numbers as cuts: roots are often round
        private readonly record struct Hit(Bounds Box, int Order, Expression? Exact, Bounds Alone);

        private Expression _g = f;
        private List<Hit> _hits = [];
        private List<Bounds> _open = [], _cleared = [];
        private int _boxes;

        public RealRootSet Run()
        {
            var lo = a is { } p ? Wider(Bounds.Around(p).Lo, -1) : double.NegativeInfinity;
            var hi = b is { } q ? Wider(Bounds.Around(q).Hi, 1) : double.PositiveInfinity;
            var all = new List<Hit>();
            var open = new List<Bounds>();
            var factors = new List<(Expression G, int Order)>();
            Split(Numerator(f), 1, factors);
            foreach (var (g, order) in factors)
            {
                (_g, _hits, _open, _cleared, _boxes) = (g, [], [], [], 0);
                Cover(lo, hi);
                foreach (var h in _hits)
                {
                    // the other factors and the denominators must be defined there
                    var valid = Valid(f, h);
                    if (valid is null)
                    {
                        open.Add(h.Box);
                    }

                    if (valid == true)
                    {
                        all.Add(h with { Order = h.Order * order });
                    }
                }
                open.AddRange(_open);
            }

            // the same root in two factors
            all.Sort((s, t) => s.Box.Lo.CompareTo(t.Box.Lo));
            for (int i = all.Count - 1; i > 0; i--)
            {
                if (all[i - 1].Box.Meet(all[i].Box) is null)
                {
                    continue;
                }

                if (all[i].Exact is { } s && all[i - 1].Exact is { } t)
                {
                    if (!(s - t).Simplify().IsZero)
                    {
                        continue;
                    }

                    all[i - 1] = all[i - 1] with { Order = all[i - 1].Order + all[i].Order };
                }
                else
                {
                    open.Add(all[i - 1].Box.Hull(all[i].Box));
                    all.RemoveAt(i--);
                    if (i < 0)
                    {
                        break;
                    }
                }
                all.RemoveAt(Math.Max(i, 0));
            }

            var roots = new List<RealRoot>();
            foreach (var h in all)
            {
                var root = Finish(h);
                if (Inside(root, h) is not { } inside)
                {
                    open.Add(h.Box);
                }
                else if (inside)
                {
                    roots.Add(root);
                }
            }
            return new([.. roots.OrderBy(r => r.Value)], [.. Merge(open)]);
        }

        private static double Wider(double v, int direction) => v + direction * 1e-9 * Math.Max(1, Math.Abs(v));

        // f = N/D: poles would be boxes without an enclosure, and the roots of f are the roots of N where f is defined
        private Expression Numerator(Expression e) => HasPole(e) ? Fraction(e).N.Simplify() : e;

        private bool HasPole(Expression e) => e.GetVariables().Contains(x) && (e switch
        {
            DivideExpression d when d.Right.GetVariables().Contains(x) => true,
            PowerExpression { Exponent: ConstantExpression { Value: { IsInteger: true, IsNegative: true } } } => true,
            FunctionExpression { FunctionName: KnownFunctions.Tan or KnownFunctions.Cot or KnownFunctions.Sec or KnownFunctions.Csc } => true,
            FunctionExpression => false,
            _ => e.GetChildren().Any(HasPole)
        });

        private (Expression N, Expression? D) Fraction(Expression e)
        {
            if (!HasPole(e))
            {
                return (e, null);
            }

            static Expression? Times(Expression? p, Expression? q) => p is null ? q : q is null ? p : p * q;
            (Expression, Expression?) Sum(Expression l, Expression r, bool minus)
            {
                var (n, d) = Fraction(l);
                var (m, c) = Fraction(r);
                if (d is not null && d.Equals(c))
                {
                    return (minus ? n - m : n + m, d);
                }

                var (left, right) = (c is null ? n : n * c, d is null ? m : m * d);
                return (minus ? left - right : left + right, Times(d, c));
            }
            switch (e)
            {
                case NegateExpression n: { var (p, q) = Fraction(n.Operand); return (-p, q); }
                case AddExpression s: return Sum(s.Left, s.Right, false);
                case SubtractExpression s: return Sum(s.Left, s.Right, true);
                case MultiplyExpression m: { var ((n, d), (o, c)) = (Fraction(m.Left), Fraction(m.Right)); return (n * o, Times(d, c)); }
                case DivideExpression q: { var ((n, d), (o, c)) = (Fraction(q.Left), Fraction(q.Right)); return (Times(n, c)!, Times(d, o)); }
                case PowerExpression { Exponent: ConstantExpression { Value: { IsInteger: true } k } } p:
                    {
                        var (n, d) = Fraction(p.Base);
                        var size = Rational.Abs(k);
                        var (up, down) = (Expression.Pow(n, size), d is null ? null : Expression.Pow(d, size));
                        return k.IsNegative ? (down ?? Expression.Constant(Rational.One), up) : (up, down);
                    }
                case FunctionExpression t when t.FunctionName is KnownFunctions.Tan or KnownFunctions.Cot or KnownFunctions.Sec or KnownFunctions.Csc:
                    {
                        var (sin, cos) = (Expression.Sin(t.Argument), Expression.Cos(t.Argument));
                        var one = Expression.Constant(Rational.One);
                        return t.FunctionName switch { "tan" => (sin, cos), "cot" => (cos, sin), "sec" => (one, cos), _ => (one, sin) };
                    }
                default: return (e, null);
            }
        }

        // product, quotient and power: the roots of the parts; square-free parts of polynomials
        /// <summary>For $e = a F(u) + b$ with an inverse function $F$ whose zeros of $e$ interval rules cannot settle (at an end
        /// of the domain of $F$, or next to the pole of arcsch), the equivalent equation in $u$; a null argument means no root.</summary>
        private (Expression? Argument, bool)? Inverted(Expression e)
        {
            if (Affine(e) is not { } affine || affine.Scale.Simplify().IsZero)
            {
                return null;
            }

            var (g, scale, shift) = affine;
            var c = (-shift / scale).Simplify();
            var u = g.Argument;
            bool Is(Expression value) => (c - value).Simplify().IsZero;
            var one = Expression.Constant(Rational.One);
            switch (g.FunctionName)
            {
                // arcsch u = c exactly where u = csch c, for c != 0; 0 is not a value of arcsch
                case KnownFunctions.Acsch or "acsch" or "arccsch":
                    if (c.IsZero)
                    {
                        return (null, true);
                    }

                    return c is ConstantExpression ? (u - Expression.Function(KnownFunctions.Csch, c), true) : null;
                case KnownFunctions.Acos or "arccos":
                    return c.IsZero ? (u - one, true) : Is(Expression.Pi) ? (u + one, true) : null;
                case KnownFunctions.Asin or "arcsin":
                    return Is(Expression.Pi / 2) ? (u - one, true) : Is(-Expression.Pi / 2) ? (u + one, true) : null;
                default:
                    return null;
            }
        }

        // e = scale F(u) + shift with scale and shift free of x
        private (FunctionExpression F, Expression Scale, Expression Shift)? Affine(Expression e)
        {
            var zero = Expression.Constant(Rational.Zero);
            bool Free(Expression k) => !k.GetVariables().Contains(x);
            switch (e)
            {
                case FunctionExpression f when !Free(f.Argument): return (f, Expression.Constant(Rational.One), zero);
                case NegateExpression n when Affine(n.Operand) is { } a: return (a.F, -a.Scale, -a.Shift);
                case AddExpression s when Free(s.Right) && Affine(s.Left) is { } a: return (a.F, a.Scale, a.Shift + s.Right);
                case AddExpression s when Free(s.Left) && Affine(s.Right) is { } a: return (a.F, a.Scale, a.Shift + s.Left);
                case SubtractExpression s when Free(s.Right) && Affine(s.Left) is { } a: return (a.F, a.Scale, a.Shift - s.Right);
                case SubtractExpression s when Free(s.Left) && Affine(s.Right) is { } a: return (a.F, -a.Scale, s.Left - a.Shift);
                case MultiplyExpression m when Free(m.Left) && Affine(m.Right) is { } a: return (a.F, m.Left * a.Scale, m.Left * a.Shift);
                case MultiplyExpression m when Free(m.Right) && Affine(m.Left) is { } a: return (a.F, a.Scale * m.Right, a.Shift * m.Right);
                case DivideExpression d when Free(d.Right) && Affine(d.Left) is { } a: return (a.F, a.Scale / d.Right, a.Shift / d.Right);
                default: return null;
            }
        }

        private void Split(Expression e, int order, List<(Expression, int)> parts)
        {
            if (!e.GetVariables().Contains(x))
            {
                if (e.Simplify().IsZero)
                {
                    throw new ArgumentException("The function is 0 everywhere.");
                }

                return;
            }
            if (Inverted(e) is { } inverted)
            {
                if (inverted.Argument is { } rest)
                {
                    Split(rest, order, parts);
                }

                return;
            }
            switch (e)
            {
                case NegateExpression n: Split(n.Operand, order, parts); return;
                case MultiplyExpression m: Split(m.Left, order, parts); Split(m.Right, order, parts); return;
                case DivideExpression d: Split(d.Left, order, parts); return;
                case PowerExpression { Exponent: ConstantExpression { Value: { IsInteger: true, IsNegative: false } k } } p when k > 0 && k < 1000: Split(p.Base, order * (int)k.Numerator, parts); return;
                case PowerExpression { Exponent: ConstantExpression { Value.IsNegative: true } }: return;
                case FunctionExpression { FunctionName: KnownFunctions.Exp }: return;
                // the only zero of these is at u = 1, the end of their domain, where no interval rule can prove it
                case FunctionExpression { FunctionName: KnownFunctions.Acosh or "acosh" or "arccosh" or KnownFunctions.Asech or "asech" or "arcsech" or KnownFunctions.Asec or "arcsec" } one:
                    Split(one.Argument - Expression.Constant(Rational.One), order, parts);
                    return;
                // arcsec u is 0 only at u = 1, the end of its domain, and arccsc is never 0
                case FunctionExpression { FunctionName: KnownFunctions.Acsc or "arccsc" }: return;
                // 1/u is never 0 and artanh vanishes nowhere outside [-1, 1]
                case FunctionExpression { FunctionName: KnownFunctions.Acoth or "acoth" or "arccoth" }: return;
            }
            if (Polynomial.TryFrom(e, x, out var p1))
            {
                if (p1.IsZero)
                {
                    throw new ArgumentException("The function is 0 everywhere.");
                }
                // Yun: f = product of a_i^i with square-free a_i
                var df = p1.Derivative();
                var g = Polynomial.QuietGcd(p1, df);
                if (g.Degree >= 1)
                {
                    var c = p1.DivRem(g).Quotient;
                    var d = df.DivRem(g).Quotient - c.Derivative();
                    for (int i = 1; c.Degree >= 1; i++)
                    {
                        var s = Polynomial.QuietGcd(c, d);
                        if (s.Degree >= 1)
                        {
                            parts.Add((s.ToExpression(x), order * i));
                        }

                        c = c.DivRem(s).Quotient;
                        d = d.DivRem(s).Quotient - c.Derivative();
                    }
                    return;
                }
            }
            parts.Add((e, order));
        }

        // ---- covering the range -----------------------------------------------------------------------------------

        private void Cover(double lo, double hi)
        {
            // the part beyond the last proved tail is cut into pieces that grow by the factor 2, nearest to 0 first
            var pieces = new List<Bounds>();
            double right = hi, left = lo;
            if (double.IsInfinity(hi))
            {
                right = Tail(1, lo);
            }

            if (double.IsInfinity(lo))
            {
                left = -Tail(-1, -hi);
            }

            if (left >= right)
            {
                if (left > right)
                {
                    (left, right) = (right, left);
                }
                else
                {
                    return;
                }
            }
            var cuts = new List<double> { left, right };
            for (double c = Grid; c < Math.Max(Math.Abs(left), Math.Abs(right)); c *= 2)
            {
                cuts.AddRange([c, -c]);
            }

            cuts.Add(-0.0371);
            var inner = cuts.Where(c => c >= left && c <= right).Distinct().Order().ToList();
            for (int i = 1; i < inner.Count; i++)
            {
                pieces.Add(new(inner[i - 1], inner[i]));
            }

            foreach (var piece in pieces.OrderBy(p => p.Abs().Lo))
            {
                Box(piece);
            }
        }

        // the smallest bound beyond which no root exists; otherwise the rest is open and the search ends at 16
        private double Tail(int side, double start)
        {
            for (int k = 0; k <= 40; k++)
            {
                double c = Grid * Math.ScaleB(1, k);
                if (c <= start)
                {
                    continue;
                }

                if (NoRootBeyond(side, c))
                {
                    return c;
                }
            }
            double end = Math.Max(16 * Grid, double.IsFinite(start) ? 2 * start : 0);
            _open.Add(side > 0 ? new(end, double.PositiveInfinity) : new(double.NegativeInfinity, -end));
            return end;
        }

        private bool NoRootBeyond(int side, double c)
        {
            const int Order = 8;
            var T = side > 0 ? new Bounds(c, double.PositiveInfinity) : new(double.NegativeInfinity, -c);
            if (IntervalJet.Of(_g, x, T, Order) is not { } j || j[0].Sign != 0)
            {
                return true;
            }

            if (!j.Smooth || IntervalJet.Of(_g, x, new(side * c, side * c), Order) is not { } at)
            {
                return false;
            }

            int sign = at[0].Sign;
            if (sign == 0)
            {
                return false;
            }

            // a limit 0 that is not attained, as of acot: f keeps the weak sign and is monotone there. An analytic function
            // that is not constant has no flat stretch at 0, and a monotone one could not leave it again.
            if ((sign > 0 ? j[0].Lo >= 0 : j[0].Hi <= 0) && (j[1].Hi <= 0 || j[1].Lo >= 0))
            {
                return true;
            }

            for (int n = 1; n <= Order; n++)
            {
                // derivatives in the direction away from 0
                int s = side < 0 && n % 2 == 1 ? -1 : 1;
                var d = j[n];
                if (s * sign > 0 ? d.Lo >= 0 : d.Hi <= 0)
                {
                    return true;
                }

                var v = at[n];
                if (!(s * sign > 0 ? v.Lo >= 0 : v.Hi <= 0))
                {
                    return false;
                }
            }
            return false;
        }

        // ---- one box ----------------------------------------------------------------------------------------------

        private void Box(Bounds start)
        {
            var stack = new Stack<Bounds>([start]);
            while (stack.TryPop(out var X))
            {
                WorkBudget.Current?.Charge(SearchStage.Search, 16);
                if (Clip(X) is not { } clipped)
                {
                    continue;
                }

                if (clipped.Count > 1) { foreach (var part in clipped) { stack.Push(part); } continue; }
                X = clipped[0];
                if (++_boxes > MaxBoxes) { _open.Add(X); continue; }
                if (IntervalJet.Of(_g, x, X, 2) is not { } j || j[0].Sign != 0)
                {
                    continue;
                }

                double scale = Math.Max(1, Math.Max(Math.Abs(X.Lo), Math.Abs(X.Hi)));
                bool noisy = false;
                if (j.Smooth)
                {
                    if (Excluded(X, j, out var slope, out noisy))
                    {
                        continue;
                    }

                    if (slope.Sign != 0 && Monotone(X, slope))
                    {
                        continue;
                    }
                }
                if (X.Width < 1e-3 * scale && Multiple(X))
                {
                    continue;
                }

                if (noisy || X.Width < 1e-11 * scale) { _open.Add(X); continue; }
                double cut = X.Lo + 0.4876 * X.Width;
                stack.Push(new(cut, X.Hi));
                stack.Push(new(X.Lo, cut));
            }
        }

        private List<Bounds>? Clip(Bounds X)
        {
            List<Bounds> parts = [X];
            foreach (var c in _cleared)
            {
                if (X.Meet(c) is null)
                {
                    continue;
                }

                parts = [.. parts.SelectMany(p => p.Meet(c) is null ? [p] : new[] { new Bounds(p.Lo, c.Lo), new Bounds(c.Hi, p.Hi) }.Where(q => q.Lo < q.Hi))];
            }
            return parts.Count == 0 ? null : parts;
        }

        // noisy: the rounding errors of f(m) alone hide the sign, smaller boxes would not help
        private bool Excluded(Bounds X, IntervalJet j, out Bounds slope, out bool noisy)
        {
            (slope, noisy) = (j[1], false);
            double m = X.Middle;
            if (IntervalJet.Of(_g, x, new(m, m), 1) is not { } at)
            {
                return false;
            }

            var h = X - new Bounds(m, m);
            var second = new Bounds(2, 2) * j[2];
            slope = slope.Meet(at[1] + second * h) ?? slope;
            var taylor = at[0] + at[1] * h + j[2] * h.Pow(2);
            noisy = at[0].HasZero && taylor.Width < 2 * at[0].Width;
            return (at[0] + slope * h).Sign != 0 || taylor.Sign != 0;
        }

        private Bounds? At(double v) => IntervalJet.Of(_g, x, new(v, v), 0) is { } j ? j[0] : null;

        // f is strictly monotone on X: true if the box is settled
        private bool Monotone(Bounds X, Bounds slope)
        {
            for (int attempt = 0; attempt < 4; attempt++)
            {
                if (At(X.Lo) is not { } l || At(X.Hi) is not { } r)
                {
                    return false;
                }

                if (l.Sign * r.Sign > 0)
                {
                    return true;
                }

                if (l.Sign * r.Sign < 0)
                {
                    var box = Shrink(X, slope);
                    Add(new(box, 1, Closed(box, X), X));
                    return true;
                }
                // a root at an end or very close to it: go beyond it
                double d = 0.3 * X.Width;
                X = new(l.Sign == 0 ? X.Lo - d : X.Lo, r.Sign == 0 ? X.Hi + d : X.Hi);
                if (IntervalJet.Of(_g, x, X, 2) is not { Smooth: true } j)
                {
                    return false;
                }

                Excluded(X, j, out slope, out _);
                if (slope.Sign == 0)
                {
                    return false;
                }
            }
            return false;
        }

        // boxes overlap, so a root can be met twice: it is the only one in the range of the first proof
        private void Add(Hit hit)
        {
            _cleared.Add(hit.Alone);
            if (!_hits.Any(h => h.Alone.Contains(hit.Box)))
            {
                _hits.Add(hit);
            }
        }

        private Bounds Shrink(Bounds X, Bounds slope)
        {
            for (int i = 0; i < 100; i++)
            {
                double m = X.Middle;
                if (m <= X.Lo || m >= X.Hi || At(m) is not { } v)
                {
                    break;
                }

                var next = (new Bounds(m, m) - v * slope.Reciprocal()!.Value).Meet(X) ?? X;
                if (next.Width > 0.6 * X.Width)
                {
                    if (v.Sign == 0)
                    {
                        break;
                    }

                    next = v.Sign == slope.Sign ? new(X.Lo, m) : new(m, X.Hi);
                }
                X = next;
                if (IntervalJet.Of(_g, x, X, 1) is { } j && j[1].Meet(slope) is { } s)
                {
                    slope = s;
                }
            }
            return X;
        }

        // ---- closed forms -----------------------------------------------------------------------------------------

        private Expression Derivative(int n)
        {
            var d = _g;
            for (int i = 0; i < n; i++)
            {
                d = (EquationSolver.Derivative(d, x) ?? throw new NotSupportedException()).Simplify();
            }

            return d;
        }

        private bool IsZeroAt(Expression e, Expression c)
        {
            try
            {
                var value = e.Substitute(x, c).Simplify();
                return value.IsZero || value is not ConstantExpression && value.ToReal() is { IsExact: true, IsZero: true };
            }
            catch (Exception ex) when (ex is ArithmeticException or ArgumentException or InvalidOperationException or NotSupportedException) { return false; }
        }

        private static IEnumerable<(Expression C, Bounds Box)> Candidates(Bounds X)
        {
            if (!X.IsFinite)
            {
                yield break;
            }

            Rational lo = Bounds.Exact(X.Lo)!.Value, hi = Bounds.Exact(X.Hi)!.Value;
            var r = Simplest(lo, hi);
            if (r.Denominator <= 1000)
            {
                yield return (Expression.Constant(r), Bounds.Around(r));
            }

            (Expression, Bounds)? Form(Bounds image, int limit, Func<Rational, Expression> form)
            {
                if (!image.IsFinite)
                {
                    return null;
                }

                var k = Simplest(Bounds.Exact(image.Lo)!.Value, Bounds.Exact(image.Hi)!.Value);
                if (k.IsZero || k.Denominator > limit || BigInteger.Abs(k.Numerator) > 10_000)
                {
                    return null;
                }

                var e = form(k).Simplify();
                return IntervalJet.Of(e, "", Bounds.Zero, 0) is { } j ? (e, j[0]) : null;
            }
            if (Form(X * Bounds.Pi.Reciprocal()!.Value, 24, k => Expression.Constant(k) * Expression.Pi) is { } pi)
            {
                yield return pi;
            }

            if (X.Sign != 0)
            {
                if (Form(X.Pow(2), 100, k => X.Sign > 0 ? Expression.Sqrt(Expression.Constant(k)) : -Expression.Sqrt(Expression.Constant(k))) is { } root)
                {
                    yield return root;
                }

                if (Math.Abs(X.Lo) < 30 && Form(X.Monotone(Bounds.ExpAt), 24, k => Expression.Log(Expression.Constant(k))) is { } ln)
                {
                    yield return ln;
                }

                if (X.Lo > 0 && Form(X.Monotone(Bounds.LnAt), 12, k => Expression.Exp(Expression.Constant(k))) is { } exp)
                {
                    yield return exp;
                }
            }
        }

        // a closed form of the root in the box; it is the only one in the range, so a zero there must be this root
        private Expression? Closed(Bounds X, Bounds range)
        {
            foreach (var (c, box) in Candidates(X))
            {
                if (range.Contains(box) && IntervalJet.Of(_g, x, box, 0) is { } at && at[0].HasZero && IsZeroAt(_g, c))
                {
                    return c;
                }
            }

            return null;
        }

        // the only root in X, of order m >= 2, or a root at the border of the domain
        private bool Multiple(Bounds X)
        {
            const int Order = 6;
            var wide = new Bounds(X.Lo - 0.5 * X.Width, X.Hi + 0.5 * X.Width);
            foreach (var (c, box) in Candidates(wide))
            {
                if (!wide.Contains(box) || IntervalJet.Of(_g, x, box, 0) is not { } at || !at[0].HasZero || !IsZeroAt(_g, c))
                {
                    continue;
                }

                if (IntervalJet.Of(_g, x, wide, Order) is { Smooth: true } j)
                {
                    for (int m = 1; m <= Order; m++)
                    {
                        if (j[m].Sign != 0)
                        {
                            return Accept(m);
                        }

                        try
                        {
                            if (!IsZeroAt(Derivative(m), c))
                            {
                                break;
                            }
                        }
                        catch (NotSupportedException) { break; }
                    }
                    continue;
                }
                // the domain begins or ends at c: strictly monotone where it is defined, so c is the only root
                if (Trend(_g, wide) is 1 or -1)
                {
                    return Accept(1);
                }

                // no points on one side, strictly monotone on the other
                if (c is not ConstantExpression { Value: var v } || Bounds.Around(v) is not { Width: 0 } point)
                {
                    continue;
                }

                Bounds before = new(wide.Lo, point.Lo), after = new(point.Hi, wide.Hi);
                if (Alone(before, 1) && Alone(after, -1))
                {
                    return Accept(1);
                }

                bool Accept(int order)
                {
                    Add(new(box, order, c, wide));
                    return true;
                }
                bool Alone(Bounds side, int direction)
                    => IntervalJet.Of(_g, x, side, 1) is { Smooth: true } s && s[1].Sign != 0 || Outside(_g, side, c, direction);
            }
            return false;
        }

        // 1 (-1) if e is strictly increasing (decreasing) at the points of the box where it is defined, 0 if it is free of
        // x, null if neither is proved. A composition of monotone functions is monotone on its domain, whatever the shape
        // of the domain, and so is a sum of terms of one direction: the derivative may be unbounded at an end of the domain.
        private int? Trend(Expression e, Bounds box)
        {
            if (!e.GetVariables().Contains(x))
            {
                return 0;
            }

            if (IntervalJet.Of(e, x, box, 1) is { Smooth: true } j && j[1].Sign != 0)
            {
                return j[1].Sign;
            }

            return e switch
            {
                VariableExpression => 1,
                NegateExpression n => -Trend(n.Operand, box),
                AddExpression s => Both(Trend(s.Left, box), Trend(s.Right, box)),
                SubtractExpression s => Both(Trend(s.Left, box), -Trend(s.Right, box)),
                MultiplyExpression { Left: ConstantExpression { IsApproximate: false } k } m => k.Value.IsZero ? null : k.Value.Numerator.Sign * Trend(m.Right, box),
                MultiplyExpression { Right: ConstantExpression { IsApproximate: false } k } m => k.Value.IsZero ? null : k.Value.Numerator.Sign * Trend(m.Left, box),
                DivideExpression { Right: ConstantExpression { IsApproximate: false } k } d => k.Value.IsZero ? null : k.Value.Numerator.Sign * Trend(d.Left, box),
                PowerExpression { Exponent: ConstantExpression { IsApproximate: false, Value: { IsInteger: false, Denominator.IsEven: true } k } } p
                    => k.Numerator.Sign * Trend(p.Base, box),
                FunctionExpression
                {
                    FunctionName: KnownFunctions.Sqrt or KnownFunctions.Ln or "log" or KnownFunctions.Log10 or KnownFunctions.Log2
                        or KnownFunctions.Exp or KnownFunctions.Acosh or "acosh" or "arccosh" or KnownFunctions.Asin or "asin"
                        or KnownFunctions.Atan or "atan" or KnownFunctions.Asinh or "asinh" or KnownFunctions.Atanh or "atanh"
                } f => Trend(f.Argument, box),
                FunctionExpression { FunctionName: KnownFunctions.Asech or "asech" or "arcsech" or KnownFunctions.Acos or "acos" } f
                    => -Trend(f.Argument, box),
                _ => null
            };

            static int? Both(int? l, int? r) => l == 0 ? r : r == 0 || l == r ? l : null;
        }

        // an argument of a root or logarithm that is 0 at c and negative on this side of it
        private bool Outside(Expression e, Bounds side, Expression c, int direction)
        {
            var u = e switch
            {
                FunctionExpression { FunctionName: KnownFunctions.Sqrt or KnownFunctions.Ln or "log" or KnownFunctions.Log10 or KnownFunctions.Log2 } fn => fn.Argument,
                PowerExpression { Exponent: ConstantExpression { Value: { IsInteger: false, Denominator.IsEven: true } } } p => p.Base,
                _ => null
            };
            if (u is not null && u.GetVariables().Contains(x) && IntervalJet.Of(u, x, side, 1) is { Smooth: true } j && j[1].Sign == direction && IsZeroAt(u, c))
            {
                return true;
            }

            return e.GetChildren().Any(child => Outside(child, side, c, direction));
        }

        // ---- results ----------------------------------------------------------------------------------------------

        public bool? Defined(RealRoot c)
        {
            var box = new Bounds(Bounds.Around(c.Lower).Lo, Bounds.Around(c.Upper).Hi);
            return Valid(f, new(box, 1, c.Exact, box));
        }

        // whether f is defined at the root; null if that cannot be decided
        private bool? Valid(Expression e, Hit h)
        {
            if (!e.GetVariables().Contains(x))
            {
                return true;
            }

            bool? result = true;
            foreach (var child in e.GetChildren())
            {
                var v = Valid(child, h);
                if (v == false)
                {
                    return false;
                }

                result = v is null ? null : result;
            }
            if (e is FunctionExpression { FunctionName: KnownFunctions.Asech } s)
            {
                // 0 < u <= 1
                var above = Holds((s.Argument, false, true), h);
                var below = Holds((Expression.Constant(Rational.One) - s.Argument, true, true), h);
                return above == false || below == false ? false : above is null || below is null ? null : result;
            }

            var square = (Expression u) => u * u - Expression.Constant(Rational.One);
            var (u, zeroAllowed, positive) = e switch
            {
                FunctionExpression { FunctionName: KnownFunctions.Asin or "arcsin" or KnownFunctions.Acos or "arccos" } g => (-square(g.Argument), true, true),
                FunctionExpression { FunctionName: KnownFunctions.Acosh or "acosh" or "arccosh" } g => (g.Argument - Expression.Constant(Rational.One), true, true),
                FunctionExpression { FunctionName: KnownFunctions.Atanh or "atanh" or "arctanh" } g => (-square(g.Argument), false, true),
                FunctionExpression { FunctionName: KnownFunctions.Acoth } g => (square(g.Argument), false, true),
                FunctionExpression { FunctionName: KnownFunctions.Asec or KnownFunctions.Acsc } g => (square(g.Argument), true, true),
                FunctionExpression { FunctionName: KnownFunctions.Coth or KnownFunctions.Csch or KnownFunctions.Acsch } g => (g.Argument, false, false),
                DivideExpression d => (d.Right, false, false),
                PowerExpression { Exponent: ConstantExpression { Value: var k } } p when k.IsInteger => k.IsNegative ? (p.Base, false, false) : (null, true, false),
                PowerExpression p => (p.Base, p.Exponent is ConstantExpression { Value.IsNegative: false }, true),
                FunctionExpression { FunctionName: KnownFunctions.Sqrt } r => (r.Argument, true, true),
                FunctionExpression { FunctionName: KnownFunctions.Ln or "log" or KnownFunctions.Log10 or KnownFunctions.Log2 } l => (l.Argument, false, true),
                FunctionExpression { FunctionName: KnownFunctions.Tan or KnownFunctions.Sec } t => (Expression.Cos(t.Argument), false, false),
                FunctionExpression { FunctionName: KnownFunctions.Cot or KnownFunctions.Csc } t => (Expression.Sin(t.Argument), false, false),
                _ => ((Expression?)null, true, false)
            };
            if (u is null)
            {
                if (e is FunctionExpression && (IntervalJet.Of(e, x, h.Box, 0) is not { } j || !j.Smooth))
                {
                    return null;
                }

                return result;
            }

            return Holds((u, zeroAllowed, positive), h) is { } holds ? holds ? result : false : null;
        }

        // u != 0, or u > 0 and u >= 0 where positive, at the root
        private bool? Holds((Expression U, bool ZeroAllowed, bool Positive) condition, Hit h)
        {
            var (u, zeroAllowed, positive) = condition;
            if (IntervalJet.Of(u, x, h.Box, 0) is not { } at)
            {
                return false;
            }

            if (at[0].Sign != 0)
            {
                return !(positive && at[0].Sign < 0);
            }

            return h.Exact is { } c && IsZeroAt(u, c) ? zeroAllowed : null;
        }

        private RealRoot Finish(Hit h)
        {
            var (lo, hi) = (Bounds.Exact(h.Box.Lo)!.Value, Bounds.Exact(h.Box.Hi)!.Value);
            if (h.Exact is ConstantExpression { Value: var r })
            {
                return new(r, h.Order, h.Exact, r, r);
            }

            if (h.Exact is { } e)
            {
                return new(RationalMath.Round(e.Evaluate(45), 40), h.Order, e, lo, hi);
            }
            // Newton steps in higher precision; the slope from the enclosure is accurate to about 15 digits
            var v = (lo + hi) / 2;
            foreach (var (g, _) in Parts())
            {
                if (IntervalJet.Of(g, x, h.Box, 1) is not { } j || !j[0].HasZero || j[1].Sign == 0)
                {
                    continue;
                }

                var slope = Bounds.Exact(j[1].Middle)!.Value;
                try
                {
                    var context = EvaluationContext.Empty.WithDigits(55);
                    for (int i = 0; i < 4; i++)
                    {
                        var next = RationalMath.Round(v - g.Evaluate(context.With(x, v)) / slope, 50);
                        if (next < lo || next > hi)
                        {
                            break;
                        }

                        v = next;
                    }
                }
                catch (Exception ex) when (ex is ArithmeticException or ArgumentException or NotSupportedException or KeyNotFoundException) { }
                break;
            }
            return new(Clamp(RationalMath.Round(v, 40), lo, hi), h.Order, null, lo, hi);
        }

        private static Rational Clamp(Rational v, Rational lo, Rational hi) => v < lo ? lo : v > hi ? hi : v;

        private List<(Expression G, int)> Parts()
        {
            var parts = new List<(Expression, int)>();
            Split(Numerator(f), 1, parts);
            return parts;
        }

        // whether the root lies in [a, b]; null if it is too close to an end
        private bool? Inside(RealRoot root, Hit h)
        {
            bool? result = true;
            foreach (var (end, side) in new[] { (a, 1), (b, -1) })
            {
                if (end is not { } e)
                {
                    continue;
                }

                if (root.Exact is { } exact)
                {
                    if (side * RealOrder.Compare(exact, Expression.Constant(e)) < 0)
                    {
                        return false;
                    }
                }
                else if (side > 0 ? root.Upper < e : root.Lower > e)
                {
                    return false;
                }
                else if (root.Lower <= e && e <= root.Upper)
                {
                    result = null;
                }
            }
            return result;
        }

        private IEnumerable<UndecidedRange> Merge(List<Bounds> open)
        {
            Bounds? last = null;
            foreach (var X in open.OrderBy(o => o.Lo))
            {
                if (last is { } l && X.Lo <= l.Hi + 1e-9 * Math.Max(1, Math.Abs(l.Hi))) { last = l.Hull(X); continue; }
                if (last is { } done && Range(done) is { } r)
                {
                    yield return r;
                }

                last = X;
            }
            if (last is { } end && Range(end) is { } s)
            {
                yield return s;
            }
        }

        private UndecidedRange? Range(Bounds X)
        {
            Rational? lo = Bounds.Exact(X.Lo), hi = Bounds.Exact(X.Hi);
            if (a is { } p)
            {
                if (hi < p)
                {
                    return null;
                }

                if (lo is null || lo < p)
                {
                    lo = p;
                }
            }
            if (b is { } q)
            {
                if (lo > q)
                {
                    return null;
                }

                if (hi is null || hi > q)
                {
                    hi = q;
                }
            }
            return new(lo, hi);
        }
    }
}
