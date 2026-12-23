using System.Numerics;
using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Solving;

namespace AxiomSharp.Calculus;

public static partial class ComplexAnalysis
{
    /// <summary>A term $c_n (z - z_0)^n$ of a Laurent series.</summary>
    /// <param name="Power">$n$ (negative for the principal part).</param>
    /// <param name="Coefficient">$c_n$, exact.</param>
    public sealed record LaurentTerm(int Power, ComplexExpression Coefficient);

    /// <summary>
    /// The Laurent series $\sum_n c_n (z - z_0)^n$ of a rational function in the annulus
    /// $r_1 \lt |z - z_0| \lt r_2$, truncated to the powers <see cref="MinPower"/> … <see cref="MaxPower"/>.
    /// </summary>
    /// <param name="Center">$z_0$.</param>
    /// <param name="InnerRadius">$r_1$ (0 for a punctured disk).</param>
    /// <param name="OuterRadius">$r_2$, or <c>null</c> for $\infty$.</param>
    /// <param name="MinPower">Lowest power computed.</param>
    /// <param name="MaxPower">Highest power computed.</param>
    /// <param name="Terms">The non-zero terms in increasing order of the power.</param>
    /// <param name="PrincipalPartIsFinite">True if only finitely many negative powers occur (no pole lies inside the inner circle
    /// other than at $z_0$); then the computed principal part is complete when <see cref="MinPower"/> is low enough.</param>
    /// <param name="AlgebraicCenter">The exact centre when it was given as an algebraic number ($\mathbb{Q}(\sqrt d, i)$); <see cref="Center"/> is
    /// then a rational approximation.</param>
    public sealed record LaurentSeries(ComplexOf<Rational> Center, Expression InnerRadius, Expression? OuterRadius, int MinPower, int MaxPower,
        IReadOnlyList<LaurentTerm> Terms, bool PrincipalPartIsFinite, AlgebraicNumber? AlgebraicCenter = null)
    {
        /// <summary>The coefficient $c_n$ ($0$ if it is not among the computed terms).</summary>
        public ComplexExpression Coefficient(int n)
        {
            if (n < MinPower || n > MaxPower)
            {
                throw new ArgumentOutOfRangeException(nameof(n), "The power was not computed.");
            }

            return Terms.FirstOrDefault(t => t.Power == n)?.Coefficient ?? ComplexExpression.FromReal(Expression.Constant(Rational.Zero));
        }

        /// <summary>The truncated series as an expression in <paramref name="z"/> (with the variable <c>i</c> as imaginary unit).</summary>
        public Expression ToExpression(Expression z)
        {
            var c0 = AlgebraicCenter ?? AlgebraicNumber.Of(Center);
            var w = c0.IsZero ? z : (z - c0.ToExpression()).Tidy();
            var i = Expression.Variable("i");
            Expression sum = Expression.Constant(Rational.Zero);
            foreach (var t in Terms)
            {
                var c = t.Coefficient.Real.Tidy().IsZero ? t.Coefficient.Imaginary * i
                    : t.Coefficient.Imaginary.Tidy().IsZero ? t.Coefficient.Real : t.Coefficient.Real + t.Coefficient.Imaginary * i;
                sum += t.Power == 0 ? c : c * Expression.Pow(w, Expression.Constant(t.Power));
            }
            return sum.Tidy();
        }
    }

    /// <summary>Kind of a point $z_0$ for a function $f$.</summary>
    public enum SingularityKind
    {
        /// <summary>$f$ is holomorphic at $z_0$.</summary>
        Regular,
        /// <summary>$f$ is undefined at $z_0$ but bounded near it; it extends holomorphically ($c_n = 0$ for $n \lt 0$).</summary>
        Removable,
        /// <summary>Pole of order $m$: $c_{-m} \ne 0$, $c_n = 0$ for $n \lt -m$; $|f| \to \infty$.</summary>
        Pole,
        /// <summary>Essential singularity: infinitely many $c_n \ne 0$ with $n \lt 0$ (for example $e^{1/z}$ at $0$).</summary>
        Essential,
        /// <summary>Branch point of a multivalued function (for example $\sqrt z$, $\ln z$ at $0$): not an isolated singularity.</summary>
        BranchPoint,
        /// <summary>The analysis could not decide.</summary>
        Unknown,
    }

    /// <summary>Classification of a point.</summary>
    /// <param name="Kind">The kind.</param>
    /// <param name="Order">Pole order for <see cref="SingularityKind.Pole"/>; for <see cref="SingularityKind.Regular"/> and
    /// <see cref="SingularityKind.Removable"/> the order of the zero of (the continuation of) $f$ at $z_0$ (0 if $f(z_0) \ne 0$,
    /// <see cref="int.MaxValue"/> for $f \equiv 0$); otherwise 0.</param>
    /// <param name="IsExact">True if decided by exact polynomial arithmetic; false if a derivative value was compared with
    /// zero numerically (30 digits, tolerance $10^{-20}$).</param>
    public sealed record SingularityClassification(SingularityKind Kind, int Order, bool IsExact);

    /// <summary>Typed-variable form of the overload that takes the variable by name.</summary>
    public static LaurentSeries Laurent(Expression f, VariableExpression z, ComplexOf<Rational> center, int minPower, int maxPower, Rational? radius = null)
        => SymbolIsolation.Distinct(f, z, (e, name) => Laurent(e, name, center, minPower, maxPower, radius));

    /// <summary>
    /// Laurent series of a rational function $f = P/Q$ (rational coefficients) around $z_0$ in the annulus that contains the
    /// circle $|z - z_0| = \rho$ (<paramref name="radius"/>; default: the punctured disk $0 \lt |z - z_0| \lt r$ around $z_0$).
    /// </summary>
    /// <remarks>
    /// <para>$f$ is decomposed into partial fractions, $f = q(z) + \sum_p\sum_{k=1}^{m_p}\frac{A_{p,k}}{(z - p)^k}$, with the
    /// exact poles $p$ (in $\mathbb{Q}(\sqrt d, i)$). With $w = z - z_0$ and $\delta = p - z_0$ each fraction is expanded by the
    /// binomial series, in powers of $w/\delta$ for poles outside the circle and of $\delta/w$ for poles inside:</para>
    /// $$ \frac{1}{(w - \delta)^k} = (-1)^k\sum_{n\ge0}\binom{n + k - 1}{k - 1}\frac{w^n}{\delta^{n+k}} \quad (|w| \lt |\delta|), \qquad
    /// \frac{1}{(w - \delta)^k} = \sum_{n\ge0}\binom{n + k - 1}{k - 1}\frac{\delta^{n}}{w^{n+k}} \quad (|w| \gt |\delta|). $$
    /// <para>The annulus is bounded by the distances of the poles nearest to the circle.</para>
    /// </remarks>
    /// <exception cref="ArgumentException">If a pole lies on the circle $|z - z_0| = \rho$.</exception>
    /// <exception cref="NotSupportedException">If $f$ is not rational or the denominator has unsupported irreducible factors.</exception>
    public static LaurentSeries Laurent(Expression f, string z, ComplexOf<Rational> center, int minPower, int maxPower, Rational? radius = null)
        => LaurentAt(f, z, AlgebraicNumber.Of(center), minPower, maxPower, radius) with { AlgebraicCenter = null };

    /// <summary>Typed-variable form of the overload that takes the variable by name.</summary>
    public static LaurentSeries LaurentAt(Expression f, VariableExpression z, AlgebraicNumber center, int minPower, int maxPower, Rational? radius = null)
        => SymbolIsolation.Distinct(f, z, (e, name) => LaurentAt(e, name, center, minPower, maxPower, radius));

    /// <summary>
    /// Laurent series around an algebraic centre $z_0 \in \mathbb{Q}(\sqrt d, i)$, for example at the pole $z_0 = \sqrt2$ of
    /// $1/(z^2 - 2)$ (same method as <see cref="Laurent(Expression, string, ComplexOf{Rational}, int, int, Rational?)"/>; the exact centre is
    /// <see cref="LaurentSeries.AlgebraicCenter"/>).
    /// </summary>
    /// <exception cref="NotSupportedException">If a pole lies in a different quadratic field $\mathbb{Q}(\sqrt{d'}, i)$ than the centre,
    /// or for the cases of the Gaussian-rational overload.</exception>
    public static LaurentSeries LaurentAt(Expression f, string z, AlgebraicNumber center, int minPower, int maxPower, Rational? radius = null)
    {
        if (minPower > maxPower)
        {
            throw new ArgumentException("minPower must not exceed maxPower.");
        }

        if (radius is { } r0 && !r0.IsPositive)
        {
            throw new ArgumentOutOfRangeException(nameof(radius), "The radius must be positive.");
        }

        var (num, den) = LaurentAnalysis.ParseRational(f, z);
        var c = center;
        List<LaurentAnalysis.PoleInfo> poles;
        try { poles = LaurentAnalysis.Poles(num, den, c); }
        catch (InvalidOperationException e) { throw new NotSupportedException("A pole lies in a different quadratic field than the centre.", e); }
        Steps.AddFormula("Function", $"f({z}) = {f.ToLatex()}");

        // inside / outside of the circle |w| = ρ
        var inside = new List<LaurentAnalysis.PoleInfo>();
        var outside = new List<LaurentAnalysis.PoleInfo>();
        foreach (var p in poles)
        {
            if (p.AtCenter) { inside.Add(p); continue; }
            if (radius is not { } rho) { outside.Add(p); continue; }
            int sign = AlgebraicNumber.SurdSign(p.DistanceSquared.A - rho * rho, p.DistanceSquared.B, p.DistanceSquared.D);
            if (sign == 0)
            {
                throw new ArgumentException($"The pole {p.Location.ToLatex()} lies on the circle |z - z_0| = ρ.");
            }

            (sign < 0 ? inside : outside).Add(p);
        }
        var innerPole = inside.Where(p => !p.AtCenter).OrderByDescending(p => p.Approximation).FirstOrDefault();
        var outerPole = outside.OrderBy(p => p.Approximation).FirstOrDefault();
        Expression inner = innerPole?.Distance ?? Expression.Constant(Rational.Zero);
        Expression? outer = outerPole?.Distance;
        if (Steps.IsRecording)
        {
            Steps.AddFormula("Annulus of convergence",
                $"{inner.ToLatex()} \\lt |{z} - z_0| \\lt {(outer is null ? "\\infty" : outer.ToLatex())}, \\quad z_0 = {c.ToLatex()}", "Laurent series");
        }

        var acc = new Dictionary<int, LaurentAnalysis.Accumulator>();
        LaurentAnalysis.Accumulator At(int n) => acc.TryGetValue(n, out var a) ? a : acc[n] = new LaurentAnalysis.Accumulator();

        // polynomial part q(z0 + w) = Σ_k (Σ_j q_j C(j,k) z0^{j-k}) w^k
        var quotient = num.DivRem(den).Quotient;
        for (int k = Math.Max(0, minPower); k <= Math.Min(quotient.Degree, maxPower); k++)
        {
            var s = AlgebraicNumber.Zero;
            var cp = AlgebraicNumber.One;
            for (int j = k; j <= quotient.Degree; j++)
            {
                s += (quotient[j] * (Rational)Binomial(j, k)) * cp;
                cp *= c;
            }
            At(k).Add(s);
        }

        foreach (var p in poles)
        {
            int m = p.Multiplicity;
            var g = AlgebraicRoots.PrincipalPart(num, den, p.Location, m);
            bool isInside = inside.Contains(p);
            if (Steps.IsRecording)
            {
                var parts = string.Join(" + ", Enumerable.Range(1, m).Select(k => $"\\frac{{{g[m - k].ToLatex()}}}{{({z} - {p.Location.ToLatex()})^{{{k}}}}}"));
                Steps.AddFormula(p.AtCenter ? "Pole at the centre (principal part)" : isInside ? "Pole inside the circle: expand in powers of δ/w" : "Pole outside the circle: expand in powers of w/δ",
                    parts, "partial fractions");
            }
            for (int k = 1; k <= m; k++)
            {
                var a = g[m - k];
                if (a.IsZero)
                {
                    continue;
                }

                if (p.AtCenter)
                {
                    if (-k >= minPower && -k <= maxPower)
                    {
                        At(-k).Add(a);
                    }

                    continue;
                }
                var delta = p.Delta;
                if (isInside)
                {
                    // Σ_n C(n+k-1,k-1) δ^n w^{-n-k}: power j = -n-k
                    for (int j = Math.Min(-k, maxPower); j >= minPower; j--)
                    {
                        int n = -j - k;
                        At(j).Add((Rational)Binomial(n + k - 1, k - 1) * (Pow(delta, n) * a));
                    }
                }
                else
                {
                    // (-1)^k Σ_n C(n+k-1,k-1) δ^{-(n+k)} w^n
                    var inv = delta.Reciprocal();
                    for (int n = Math.Max(0, minPower); n <= maxPower; n++)
                    {
                        Rational coeff = (k % 2 == 0 ? 1 : -1) * (Rational)Binomial(n + k - 1, k - 1);
                        At(n).Add(coeff * (Pow(inv, n + k) * a));
                    }
                }
            }
        }

        var terms = acc.OrderBy(kv => kv.Key)
            .Select(kv => new LaurentTerm(kv.Key, kv.Value.ToExpression()))
            .Where(t => !(t.Coefficient.Real.IsZero && t.Coefficient.Imaginary.IsZero))
            .ToList();
        bool finite = inside.All(p => p.AtCenter);
        var series = new LaurentSeries(c.IsGaussian ? new ComplexOf<Rational>(c.A, c.C) : c.Approximate(), inner, outer, minPower, maxPower, terms, finite, c);
        if (Steps.IsRecording)
        {
            Steps.AddFormula("Laurent series", $"f = {series.ToExpression(Expression.Variable(z)).ToLatex()} + \\dots", "Laurent series");
        }

        return series;
    }

    /// <summary>Typed-variable form of the overload that takes the variable by name.</summary>
    public static SingularityClassification ClassifySingularity(Expression f, VariableExpression z, ComplexOf<Rational> point)
        => SymbolIsolation.Distinct(f, z, (e, name) => ClassifySingularity(e, name, point));

    /// <summary>
    /// Classifies the point $z_0$ for $f$: regular, removable singularity, pole (with its order), essential singularity
    /// or branch point.
    /// </summary>
    /// <remarks>
    /// <para>Rational functions are decided exactly: the order of $f = P/Q$ at $z_0$ is the multiplicity of $z_0$ as a root
    /// of $P$ minus that as a root of $Q$, and a point where a denominator of the given expression vanishes while this
    /// order is $\ge 0$ is removable. Other expressions are analysed structurally: orders add under products and subtract
    /// under quotients; an entire transcendental function ($e^{w}$, $\sin$, $\cos$, $\sinh$, $\cosh$) of an argument with a
    /// pole has an essential singularity ($e^{1/z} = \sum_n \frac{1}{n!\,z^{n}}$); $\sqrt w$, $w^{p/q}$ and $\ln w$ have a branch
    /// point where $w$ has a zero or pole. When two summands of equal order may cancel (as in $e^{z} - 1$ or $\sin z - z$),
    /// the order of the analytic sum is the index of its first non-zero Taylor coefficient $f^{(k)}(z_0)$, evaluated
    /// numerically (then <see cref="SingularityClassification.IsExact"/> is false).</para>
    /// </remarks>
    public static SingularityClassification ClassifySingularity(Expression f, string z, ComplexOf<Rational> point)
    {
        ArgumentNullException.ThrowIfNull(f);
        var analysis = new LaurentAnalysis.Classifier(z, point);
        var info = analysis.Analyze(f);
        SingularityClassification result = info.Kind switch
        {
            LaurentAnalysis.InfoKind.Zero => new(info.Undefined ? SingularityKind.Removable : SingularityKind.Regular, int.MaxValue, analysis.Exact),
            LaurentAnalysis.InfoKind.Meromorphic when info.Order < 0 => new(SingularityKind.Pole, -info.Order, analysis.Exact),
            LaurentAnalysis.InfoKind.Meromorphic => new(info.Undefined ? SingularityKind.Removable : SingularityKind.Regular, info.Order, analysis.Exact),
            LaurentAnalysis.InfoKind.Essential => new(SingularityKind.Essential, 0, analysis.Exact),
            LaurentAnalysis.InfoKind.Branch => new(SingularityKind.BranchPoint, 0, analysis.Exact),
            _ => new(SingularityKind.Unknown, 0, false),
        };
        if (Steps.IsRecording)
        {
            Steps.Add(result.Kind switch
            {
                SingularityKind.Pole => $"Pole of order {result.Order} at z0 = {point}",
                SingularityKind.Removable => $"Removable singularity at z0 = {point} (the continuation has a zero of order {result.Order})",
                SingularityKind.Regular => $"f is holomorphic at z0 = {point} (zero of order {result.Order})",
                SingularityKind.Essential => $"Essential singularity at z0 = {point}: an entire transcendental function of an argument with a pole",
                SingularityKind.BranchPoint => $"Branch point at z0 = {point}",
                _ => "The kind of the point could not be decided",
            });
        }

        return result;
    }

    private static BigInteger Binomial(int n, int k)
    {
        if (k < 0 || k > n)
        {
            return BigInteger.Zero;
        }

        BigInteger r = 1;
        for (int i = 1; i <= k; i++)
        {
            r = r * (n - k + i) / i;
        }

        return r;
    }

    private static AlgebraicNumber Pow(AlgebraicNumber b, int n)
    {
        var r = AlgebraicNumber.One;
        for (int e = n; e > 0; e >>= 1, b *= b)
        {
            if ((e & 1) == 1)
            {
                r *= b;
            }
        }

        return r;
    }
}

/// <summary>Helpers for Laurent series, radii and the classification of singular points.</summary>
internal static class LaurentAnalysis
{
    internal sealed record PoleInfo(AlgebraicNumber Location, int Multiplicity, AlgebraicNumber Delta, AlgebraicNumber DistanceSquared,
        Expression Distance, Rational Approximation, bool AtCenter);

    /// <summary>Typed-variable form of the overload that takes the variable by name.</summary>

    public static (Polynomial<Rational> Num, Polynomial<Rational> Den) ParseRational(Expression f, VariableExpression z)

        => ParseRational(f, z.Name);


    public static (Polynomial<Rational> Num, Polynomial<Rational> Den) ParseRational(Expression f, string z)
    {
        if (!RationalFunctions.TryParse(f, z, out var num, out var den))
        {
            throw new NotSupportedException("The function must be a rational function with rational coefficients.");
        }

        return (num, den);
    }

    public static List<PoleInfo> Poles(Polynomial<Rational> num, Polynomial<Rational> den, ComplexOf<Rational> center)
        => Poles(num, den, AlgebraicNumber.Of(center));

    public static List<PoleInfo> Poles(Polynomial<Rational> num, Polynomial<Rational> den, AlgebraicNumber c)
    {
        var roots = AlgebraicRoots.Of(den)
            ?? throw new NotSupportedException("The denominator has an irreducible factor whose roots are not supported (only rational roots, quadratic factors and quartic factors with roots in Q(√d, i)).");
        var list = new List<PoleInfo>();
        foreach (var root in roots)
        {
            var delta = root.Value - c;
            var d2 = delta.AbsSquared;
            Expression dist = d2.B.IsZero && PolynomialRoots.IsSquare(d2.A, out var r)
                ? Expression.Constant(r)
                : Expression.Sqrt(AlgebraicNumber.SurdExpression(d2.A, d2.B, d2.D)).Tidy();
            var approx = RationalMath.Sqrt(d2.A + d2.B * RationalMath.Sqrt(d2.D, 40), 40);
            list.Add(new PoleInfo(root.Value, root.Multiplicity, delta, d2, dist, approx, delta.IsZero));
        }
        return list;
    }

    /// <summary>Typed-variable form of the overload that takes the variable by name.</summary>

    public static List<PoleInfo> PoleDistances(Expression f, VariableExpression z, ComplexOf<Rational> center)

        => PoleDistances(f, z.Name, center);


    public static List<PoleInfo> PoleDistances(Expression f, string z, ComplexOf<Rational> center)
    {
        var (num, den) = ParseRational(f, z);
        return Poles(num, den, center);
    }

    /// <summary>Sum of algebraic numbers from possibly different fields $\mathbb{Q}(\sqrt d, i)$.</summary>
    internal sealed class Accumulator
    {
        private readonly List<AlgebraicNumber> _parts = [];

        public void Add(AlgebraicNumber x)
        {
            if (x.IsZero)
            {
                return;
            }

            for (int i = 0; i < _parts.Count; i++)
            {
                if (_parts[i].IsGaussian || x.IsGaussian || _parts[i].D == x.D)
                {
                    _parts[i] += x;
                    return;
                }
            }

            _parts.Add(x);
        }

        public ComplexExpression ToExpression()
        {
            Expression re = Expression.Constant(Rational.Zero), im = Expression.Constant(Rational.Zero);
            foreach (var p in _parts.Where(p => !p.IsZero))
            {
                re += p.RealExpression();
                im += p.ImaginaryExpression();
            }
            return new ComplexExpression(re.Tidy(), im.Tidy());
        }
    }

    internal enum InfoKind { Zero, Meromorphic, Essential, Branch, Unknown }

    internal readonly record struct Info(InfoKind Kind, int Order, bool Undefined)
    {
        public static Info Mero(int order, bool undefined) => new(InfoKind.Meromorphic, order, undefined);
        public static readonly Info Unknown = new(InfoKind.Unknown, 0, true);
        public bool IsMero => Kind == InfoKind.Meromorphic;
        public bool Analytic => Kind == InfoKind.Zero || (Kind == InfoKind.Meromorphic && Order >= 0 && !Undefined);
    }

    internal sealed class Classifier(string z, ComplexOf<Rational> point)
    {
        private readonly AlgebraicNumber _p = AlgebraicNumber.Of(point);
        private static readonly Rational Tol = new(1, BigInteger.Pow(10, 20));

        public bool Exact { get; private set; } = true;

        private int Multiplicity(Polynomial<Rational> p)
        {
            int m = 0;
            var d = p;
            while (!d.IsZero && d.Degree >= 0 && AlgebraicRoots.Evaluate(d, _p).IsZero) { m++; d = d.Derivative(); }
            return m;
        }

        /// <summary>True if the expression (rational in z) vanishes at the point.</summary>
        private bool VanishesRational(Expression e, out bool parsed)
        {
            parsed = RationalFunctions.TryParse(e, z, out var n, out var d);
            if (!parsed)
            {
                return false;
            }

            return n.IsZero || Multiplicity(n) > Multiplicity(d);
        }

        public Info Analyze(Expression e)
        {
            var vars = e.GetVariables();
            if (!vars.Contains(z))
            {
                return e.Tidy() is ConstantExpression { Value.IsZero: true } ? new Info(InfoKind.Zero, 0, false) : Info.Mero(0, false);
            }

            if (RationalFunctions.TryParse(e, z, out var num, out var den))
            {
                bool undefined = HasVanishingDenominator(e);
                if (num.IsZero)
                {
                    return new Info(InfoKind.Zero, 0, undefined);
                }

                int order = Multiplicity(num) - Multiplicity(den);
                return Info.Mero(order, undefined || order < 0);
            }

            switch (e)
            {
                case NegateExpression n: return Analyze(n.Operand);
                case MultiplyExpression m: return Product(Analyze(m.Left), Analyze(m.Right), false);
                case DivideExpression d: return Product(Analyze(d.Left), Analyze(d.Right), true);
                case AddExpression a: return Sum(e, Analyze(a.Left), Analyze(a.Right));
                case SubtractExpression s: return Sum(e, Analyze(s.Left), Analyze(s.Right));
                case PowerExpression { Exponent: ConstantExpression { Value: var k } } p:
                    {
                        var b = Analyze(p.Base);
                        if (k.IsInteger && BigInteger.Abs(k.Numerator) <= 1000)
                        {
                            int n = (int)k.Numerator;
                            return b.Kind switch
                            {
                                InfoKind.Meromorphic => Info.Mero(n * b.Order, b.Undefined || (n < 0 && b.Order > 0)),
                                InfoKind.Zero when n > 0 => b,
                                InfoKind.Essential when n != 0 => b,
                                _ => Info.Unknown,
                            };
                        }
                        if (b.IsMero && b.Order == 0 && !b.Undefined)
                        {
                            return TaylorOrder(e);
                        }

                        if (b.IsMero && b.Order != 0 || b.Kind == InfoKind.Zero)
                        {
                            return new Info(InfoKind.Branch, 0, true);
                        }

                        return Info.Unknown;
                    }
                case FunctionExpression f:
                    {
                        string name = f.FunctionName.ToLowerInvariant();
                        switch (name)
                        {
                            case "tan": return Analyze(Expression.Sin(f.Argument) / Expression.Cos(f.Argument));
                            case "cot": return Analyze(Expression.Cos(f.Argument) / Expression.Sin(f.Argument));
                            case "sec": return Analyze(1 / Expression.Cos(f.Argument));
                            case "csc": return Analyze(1 / Expression.Sin(f.Argument));
                            case "tanh": return Analyze(Expression.Sinh(f.Argument) / Expression.Cosh(f.Argument));
                            case "sqrt": return Analyze(Expression.Pow(f.Argument, Expression.Constant(new Rational(1, 2))));
                        }
                        var h = Analyze(f.Argument);
                        bool entire = name is "exp" or "sin" or "cos" or "sinh" or "cosh";
                        if (entire)
                        {
                            if (h.Kind == InfoKind.Essential || (h.IsMero && h.Order < 0))
                            {
                                return new Info(InfoKind.Essential, 0, true);
                            }

                            if (h.Analytic)
                            {
                                return TaylorOrder(e);
                            }

                            return Info.Unknown;
                        }
                        if (name is "ln" or "log")
                        {
                            if (h.IsMero && h.Order == 0 && !h.Undefined)
                            {
                                return TaylorOrder(e);
                            }

                            if (h.IsMero || h.Kind == InfoKind.Zero)
                            {
                                return new Info(InfoKind.Branch, 0, true);
                            }

                            return Info.Unknown;
                        }
                        if (h.Analytic)
                        {
                            return TaylorOrder(e);
                        }

                        return Info.Unknown;
                    }
            }
            return Info.Unknown;
        }

        private bool HasVanishingDenominator(Expression e) => e switch
        {
            DivideExpression d => VanishesRational(d.Right, out _) || HasVanishingDenominator(d.Left) || HasVanishingDenominator(d.Right),
            PowerExpression { Exponent: ConstantExpression { Value: var k } } p when k.IsNegative
                => VanishesRational(p.Base, out _) || HasVanishingDenominator(p.Base),
            BinaryExpression b => HasVanishingDenominator(b.Left) || HasVanishingDenominator(b.Right),
            NegateExpression n => HasVanishingDenominator(n.Operand),
            _ => false,
        };

        private static Info Product(Info a, Info b, bool divide)
        {
            bool undefined = a.Undefined || b.Undefined;
            if (divide && b.Kind == InfoKind.Zero)
            {
                return Info.Unknown;
            }

            if (a.Kind == InfoKind.Zero || (!divide && b.Kind == InfoKind.Zero))
            {
                return a.Kind is InfoKind.Zero or InfoKind.Meromorphic && b.Kind is InfoKind.Zero or InfoKind.Meromorphic
                    ? new Info(InfoKind.Zero, 0, undefined || (divide && b.Order > 0)) : Info.Unknown;
            }

            if (a.Kind is InfoKind.Unknown or InfoKind.Branch || b.Kind is InfoKind.Unknown or InfoKind.Branch)
            {
                return a.Kind == InfoKind.Branch && b.IsMero || b.Kind == InfoKind.Branch && a.IsMero ? new Info(InfoKind.Branch, 0, true) : Info.Unknown;
            }

            if (a.Kind == InfoKind.Essential || b.Kind == InfoKind.Essential)
            {
                return a.Kind == InfoKind.Essential && b.Kind == InfoKind.Essential ? Info.Unknown : new Info(InfoKind.Essential, 0, true);
            }

            int order = divide ? a.Order - b.Order : a.Order + b.Order;
            return Info.Mero(order, undefined || (divide && b.Order > 0) || order < 0);
        }

        private Info Sum(Expression e, Info a, Info b)
        {
            if (a.Kind == InfoKind.Zero)
            {
                return b with { Undefined = a.Undefined || b.Undefined };
            }

            if (b.Kind == InfoKind.Zero)
            {
                return a with { Undefined = a.Undefined || b.Undefined };
            }

            if (a.Kind == InfoKind.Unknown || b.Kind == InfoKind.Unknown)
            {
                return Info.Unknown;
            }

            if (a.Kind == InfoKind.Branch || b.Kind == InfoKind.Branch)
            {
                return a.Kind == InfoKind.Branch && b.Kind == InfoKind.Branch ? Info.Unknown : new Info(InfoKind.Branch, 0, true);
            }

            if (a.Kind == InfoKind.Essential || b.Kind == InfoKind.Essential)
            {
                return a.Kind == InfoKind.Essential && b.Kind == InfoKind.Essential ? Info.Unknown : new Info(InfoKind.Essential, 0, true);
            }

            bool undefined = a.Undefined || b.Undefined;
            if (a.Order != b.Order) { int o = Math.Min(a.Order, b.Order); return Info.Mero(o, undefined || o < 0); }
            if (a.Order >= 0 && !undefined)
            {
                return TaylorOrder(e);
            }

            return Info.Unknown;
        }

        /// <summary>Order of the zero of an expression holomorphic at the point: first k with f^(k)(z0) ≠ 0.</summary>
        private Info TaylorOrder(Expression e)
        {
            Exact = false;
            var d = e;
            for (int k = 0; k <= 10; k++)
            {
                if (k > 0)
                {
                    d = d.Differentiate(z).Tidy();
                }

                ComplexOf<Rational> value;
                try
                {
                    if (point.Im.IsZero && !d.GetVariables().Contains("i"))
                    {
                        value = new ComplexOf<Rational>(d.Evaluate(EvaluationContext.Empty.WithDigits(30).With(z, point.Re)));
                    }
                    else
                    {
                        value = ComplexAnalysis.ComplexFunction.FromExpression(d, z, "__x", "__y").Evaluate(point, EvaluationContext.Empty.WithDigits(30));
                    }
                }
                catch (Exception ex) when (ex is ArithmeticException or ArgumentException or NotSupportedException or KeyNotFoundException)
                {
                    return Info.Unknown;
                }
                if (Rational.Abs(value.Re) > Tol || Rational.Abs(value.Im) > Tol)
                {
                    return Info.Mero(k, false);
                }
            }
            return Info.Unknown;
        }
    }
}
