using System.Numerics;
using AxiomSharp.Core.Algebra;

namespace AxiomSharp.Calculus.Risch;

/// <summary>The algorithm cannot decide the integral (unsupported input or a case that is not implemented).</summary>
internal sealed class RischUndecidedException(string reason) : Exception(reason);

/// <summary>The integral was proven not to be elementary.</summary>
internal sealed class RischNonElementaryException(string reason) : Exception(reason);

/// <summary>Element of a field (instance arithmetic so that the element carries its context).</summary>
internal interface IRischField<T> where T : class, IRischField<T>
{
    T Add(T other);
    T Sub(T other);
    T Mul(T other);
    T Div(T other);
    T Neg();
    bool IsZero { get; }
    T Zero { get; }
    T One { get; }
    T FromRational(Rational q);
}

/// <summary>
/// A Risch coefficient field as the domain of the Core <see cref="Polynomial{T}"/>: the elements carry their own
/// context (tower level, quadratic extension), so the domain only holds a zero to start from. All instances are equal,
/// as the algorithm combines polynomials built from different zero instances of the same field.
/// </summary>
internal sealed class RischDomain<T>(T zero) : ICoefficientRing<T> where T : class, IRischField<T>
{
    public T Zero { get; } = zero;
    public T One => Zero.One;
    public T Add(T a, T b) => a.Add(b);
    public T Subtract(T a, T b) => a.Sub(b);
    public T Multiply(T a, T b) => a.Mul(b);
    public T Negate(T a) => a.Neg();
    public bool IsZero(T a) => a.IsZero;
    public bool AreEqual(T a, T b) => a.Sub(b).IsZero;
    public bool IsField => true;
    public long Characteristic => 0;
    /// <summary>Elements are fractions and extension pairs, not canonical: hash codes do not look at coefficients.</summary>
    public bool IsCanonical => false;

    public bool TryInverse(T a, out T inverse)
    {
        inverse = a.IsZero ? Zero : One.Div(a);
        return !a.IsZero;
    }

    public override bool Equals(object? obj) => obj is RischDomain<T>;
    public override int GetHashCode() => typeof(T).GetHashCode();
}

/// <summary>
/// Risch-only polynomial helpers over the Core type: construction from a field zero, the gcd family without recording
/// the inner Euclidean steps (the integrator records its own), and the shifts by $t^k$ used in exponential extensions.
/// </summary>
internal static class RischPoly
{
    public static Polynomial<T> Of<T>(T zero, IEnumerable<T> coefficients) where T : class, IRischField<T>
        => Polynomial<T>.Create(new RischDomain<T>(zero), coefficients);

    public static Polynomial<T> Const<T>(T c) where T : class, IRischField<T> => Of(c.Zero, [c]);

    public static Polynomial<T> Monomial<T>(T c, int k) where T : class, IRischField<T>
        => Polynomial<T>.MonomialOver(new RischDomain<T>(c.Zero), c, k);

    public static Polynomial<T> Gcd<T>(Polynomial<T> a, Polynomial<T> b)
    {
        using var _ = Steps.Suppress();
        return PolyMath.Gcd(a, b);
    }

    /// <summary>$s, t, g$ with $s a + t b = g = \gcd(a, b)$ (monic).</summary>
    public static (Polynomial<T> S, Polynomial<T> T, Polynomial<T> G) ExtGcd<T>(Polynomial<T> a, Polynomial<T> b)
    {
        using var _ = Steps.Suppress();
        var (g, s, t) = PolyMath.ExtendedGcd(a, b);
        return (s, t, g);
    }

    /// <summary>$s, t$ with $s a + t b = c$ and $\deg s &lt; \deg b$; undecided if $\gcd(a, b) \nmid c$.</summary>
    public static (Polynomial<T> S, Polynomial<T> T) Diophantine<T>(Polynomial<T> a, Polynomial<T> b, Polynomial<T> c)
    {
        using var _ = Steps.Suppress();
        return PolyMath.Diophantine(a, b, c) ?? throw new RischUndecidedException("Diophantine equation without solution");
    }

    public static T Resultant<T>(Polynomial<T> a, Polynomial<T> b)
    {
        using var _ = Steps.Suppress();
        return PolyMath.Resultant(a, b);
    }

    extension<T>(Polynomial<T> p) where T : class, IRischField<T>
    {
        /// <summary>Order of vanishing at $t = 0$ (number of leading zero coefficients); 0 for the zero polynomial.</summary>
        public int Order
        {
            get
            {
                var c = p.Coefficients;
                int k = 0;
                while (k < c.Length && c[k].IsZero)
                {
                    k++;
                }

                return k == c.Length ? 0 : k;
            }
        }

        /// <summary>Multiplies by $t^k$.</summary>
        public Polynomial<T> Shift(int k)
            => p.IsZero || k == 0 ? p : Polynomial<T>.Create(p.Domain, Enumerable.Repeat(p.Domain.Zero, k).Concat(p.Coefficients));

        /// <summary>Divides by $t^k$ (the low coefficients must vanish).</summary>
        public Polynomial<T> Unshift(int k) => k == 0 ? p : Polynomial<T>.Create(p.Domain, p.Coefficients.Skip(k));

        /// <summary>Square-free decomposition (Yun) of the monic associate; empty for constants and zero.</summary>
        public IReadOnlyList<FactorPower<Polynomial<T>>> SquareFree()
        {
            if (p.Degree < 1)
            {
                return [];
            }

            using var _ = Steps.Suppress();
            return PolyMath.SquarefreeDecomposition(p);
        }

        /// <summary>Maps the coefficients into the field of <paramref name="zero"/>.</summary>
        public Polynomial<TOut> Map<TOut>(TOut zero, Func<T, TOut> f) where TOut : class, IRischField<TOut>
            => p.Map(f, new RischDomain<TOut>(zero));
    }
}

internal enum RischExtensionKind { Variable, Logarithm, Exponential, Tangent }

/// <summary>Level $L$ of the tower: $t_L = x$, $\ln u$, $\exp\theta$ or $\tan u$ ($D t = u'(1 + t^2)$, eta = $u'$) with $D t_L$ given by <see cref="Eta"/>.</summary>
internal sealed class RischExtension(RischExtensionKind kind, TowerElement? argument, TowerElement eta, Expression generator)
{
    public RischExtensionKind Kind { get; } = kind;
    /// <summary>$u$ for $\ln u$, $\theta$ for $\exp\theta$ (level $L-1$).</summary>
    public TowerElement? Argument { get; } = argument;
    /// <summary>$Du/u$ for a logarithm, $D\theta$ for an exponential, 1 for $x$ (level $L-1$).</summary>
    public TowerElement Eta { get; } = eta;
    public Expression Generator { get; } = generator;
}

/// <summary>The differential field $K_n = \mathbb{Q}(x, t_2, \dots, t_n)$ with $D = d/dx$.</summary>
internal sealed class RischTower
{
    private readonly List<TowerElement> _zeros = [];
    private readonly List<TowerElement> _ones = [];
    private long _budget = 400_000;

    public RischTower(string variable, IReadOnlyList<string>? parameters = null)
    {
        Variable = variable;
        Parameters = parameters ?? [];
        if (Parameters.Count > 0)
        {
            Ring = new MultivariatePolynomialRing([.. Parameters]);
        }

        ParamValues = [.. Parameters.Select(_ => Rational.One)];
        _zeros.Add(TowerElement.Constant(this, Rational.Zero));
        _ones.Add(TowerElement.Constant(this, Rational.One));
        Add(new RischExtension(RischExtensionKind.Variable, null, _ones[0], Expression.Variable(variable)));
    }

    public string Variable { get; }
    /// <summary>Symbolic constants (letters other than the variable): the constant field is $\mathbb{Q}$ of these.</summary>
    public IReadOnlyList<string> Parameters { get; }
    public MultivariatePolynomialRing<Rational>? Ring { get; }
    /// <summary>Values of the parameters used by <see cref="TowerElement.Evaluate"/> (sampling only).</summary>
    public Rational[] ParamValues { get; set; }
    public List<RischExtension> Extensions { get; } = [];
    public int Top => Extensions.Count;

    public RischExtension this[int level] => Extensions[level - 1];

    public void Add(RischExtension e)
    {
        Extensions.Add(e);
        int L = Extensions.Count;
        var z = _zeros[L - 1];
        _zeros.Add(TowerElement.Raw(this, L, RischPoly.Of(z, []), RischPoly.Of(z, [_ones[L - 1]])));
        _ones.Add(TowerElement.Raw(this, L, RischPoly.Of(z, [_ones[L - 1]]), RischPoly.Of(z, [_ones[L - 1]])));
    }

    public TowerElement Zero(int level) => _zeros[level];
    public TowerElement One(int level) => _ones[level];

    public void Tick(int cost = 1)
    {
        _budget -= cost;
        if (_budget < 0)
        {
            throw new RischUndecidedException("The computation exceeded the work limit.");
        }
    }

    /// <summary>The generator $t_L$ as an element of level $L$.</summary>
    public TowerElement T(int level)
    {
        var z = Zero(level - 1);
        return TowerElement.Raw(this, level, RischPoly.Monomial(One(level - 1), 1), RischPoly.Of(z, [One(level - 1)]));
    }

    /// <summary>$D t_L$ as a polynomial in $t_L$ over $K_{L-1}$.</summary>
    public Polynomial<TowerElement> DT(int level)
    {
        var e = this[level];
        var eta = e.Eta.ToLevel(level - 1);
        if (e.Kind == RischExtensionKind.Tangent)
        {
            return RischPoly.Of(eta.Zero, [eta, eta.Zero, eta]); // eta (1 + t^2)
        }

        return e.Kind == RischExtensionKind.Exponential
            ? RischPoly.Monomial(eta, 1)
            : RischPoly.Const(eta);
    }

    /// <summary>Derivation of a polynomial in $t_L$: $\sum D(a_i)t^i + p'(t)\,Dt$.</summary>
    public Polynomial<TowerElement> D(Polynomial<TowerElement> p, int level)
    {
        if (p.IsZero)
        {
            return p;
        }

        var coeff = RischPoly.Of(p.Domain.Zero, p.Coefficients.Select(c => c.Derivative()));
        return (coeff + (p.Derivative() * DT(level)));
    }
}

/// <summary>
/// Element of $K_L$: a rational number for $L = 0$, otherwise a reduced fraction $N(t_L)/D(t_L)$ of polynomials over
/// $K_{L-1}$ with monic $D$.
/// </summary>
internal sealed class TowerElement : IRischField<TowerElement>
{
    private TowerElement(RischTower tower, int level, Param q, Polynomial<TowerElement>? n, Polynomial<TowerElement>? d)
    {
        Tower = tower; Level = level; Q = q; Num = n; Den = d;
    }

    public RischTower Tower { get; }
    public int Level { get; }
    public Param Q { get; }
    public Polynomial<TowerElement>? Num { get; }
    public Polynomial<TowerElement>? Den { get; }

    public static TowerElement Constant(RischTower tower, Rational q) => new(tower, 0, Param.Of(q), null, null);

    public static TowerElement Constant(RischTower tower, Param q) => new(tower, 0, q, null, null);

    internal static TowerElement Raw(RischTower tower, int level, Polynomial<TowerElement> n, Polynomial<TowerElement> d)
        => new(tower, level, Param.Zero, n, d);

    /// <summary>The reduced fraction $n/d$ at level <paramref name="level"/>.</summary>
    public static TowerElement Make(RischTower tower, int level, Polynomial<TowerElement> n, Polynomial<TowerElement> d)
    {
        if (d.IsZero)
        {
            throw new DivideByZeroException();
        }

        if (n.IsZero)
        {
            return tower.Zero(level);
        }

        tower.Tick(n.Degree + d.Degree + 1);
        if (d.Degree > 0)
        {
            var g = RischPoly.Gcd(n, d);
            if (g.Degree > 0)
            {
                n = (n / g);
                d = (d / g);
            }
        }
        var lc = d.LeadingCoefficient;
        if (!lc.Sub(lc.One).IsZero)
        {
            var inv = lc.One.Div(lc);
            n = n.Scale(inv);
            d = d.Scale(inv);
        }
        return new TowerElement(tower, level, Param.Zero, n, d);
    }

    public static TowerElement FromPoly(Polynomial<TowerElement> p, int level, RischTower tower)
        => Make(tower, level, p, RischPoly.Of(tower.Zero(level - 1), [tower.One(level - 1)]));

    public TowerElement Zero => Tower.Zero(Level);
    public TowerElement One => Tower.One(Level);
    public TowerElement FromRational(Rational q) => Constant(Tower, q).ToLevel(Level);

    public bool IsZero => Level == 0 ? Q.IsZero : Num!.IsZero;

    /// <summary><c>true</c> if the fraction has denominator 1.</summary>
    public bool IsPolynomial => Level == 0 || Den!.Degree == 0;

    /// <summary>Lifts to a higher level or lowers to a lower one (throws if the element depends on a dropped generator).</summary>
    public TowerElement ToLevel(int level)
    {
        var e = this;
        while (e.Level < level)
        {
            var z = Tower.Zero(e.Level);
            e = new TowerElement(Tower, e.Level + 1, Param.Zero,
                e.IsZero ? RischPoly.Of(z, []) : RischPoly.Of(z, [e]),
                RischPoly.Of(z, [Tower.One(e.Level)]));
        }
        while (e.Level > level)
        {
            if (e.Num!.Degree > 0 || e.Den!.Degree > 0)
            {
                throw new InvalidOperationException("The element depends on a generator above the requested level.");
            }

            e = e.IsZero ? Tower.Zero(e.Level - 1) : e.Num[0].Div(e.Den[0]);
        }
        return e;
    }

    /// <summary>The lowest level on which the element lives.</summary>
    public int MinimalLevel
    {
        get
        {
            var e = this;
            while (e.Level > 0 && e.Num!.Degree <= 0 && e.Den!.Degree == 0)
            {
                e = e.ToLevel(e.Level - 1);
            }

            return e.Level;
        }
    }

    /// <summary><c>true</c> if the element is a rational constant.</summary>
    public bool IsRational(out Rational value)
    {
        value = Rational.Zero;
        if (MinimalLevel != 0)
        {
            return false;
        }

        return ToLevel(0).Q.IsRational(out value);
    }

    /// <summary><c>true</c> if the element lies in the constant field $\mathbb{Q}(\text{parameters})$.</summary>
    public bool IsConstant(out Param value)
    {
        value = Param.Zero;
        if (MinimalLevel != 0)
        {
            return false;
        }

        value = ToLevel(0).Q;
        return true;
    }

    private static (TowerElement, TowerElement) Same(TowerElement a, TowerElement b)
    {
        int L = Math.Max(a.Level, b.Level);
        return (a.ToLevel(L), b.ToLevel(L));
    }

    public TowerElement Add(TowerElement other)
    {
        var (a, b) = Same(this, other);
        if (a.Level == 0)
        {
            return Constant(Tower, a.Q.Add(b.Q));
        }

        if (a.IsZero)
        {
            return b;
        }

        if (b.IsZero)
        {
            return a;
        }

        if (a.Den!.Degree == 0 && b.Den!.Degree == 0)
        {
            return Make(Tower, a.Level, (a.Num! + (b.Num!)), a.Den);
        }

        var g = RischPoly.Gcd(a.Den, b.Den!);
        var ad = (a.Den / g);
        var bd = (b.Den! / g);
        return Make(Tower, a.Level, ((a.Num! * bd) + (b.Num! * ad)), (a.Den * bd));
    }

    public TowerElement Neg() => Level == 0 ? Constant(Tower, Q.Neg()) : new TowerElement(Tower, Level, Param.Zero, (-Num!), Den);

    public TowerElement Sub(TowerElement other) => Add(other.Neg());

    public TowerElement Mul(TowerElement other)
    {
        var (a, b) = Same(this, other);
        if (a.Level == 0)
        {
            return Constant(Tower, a.Q.Mul(b.Q));
        }

        if (a.IsZero || b.IsZero)
        {
            return Tower.Zero(a.Level);
        }

        if (a.Den!.Degree == 0 && b.Den!.Degree == 0)
        {
            return Make(Tower, a.Level, (a.Num! * (b.Num!)), a.Den);
        }

        return Make(Tower, a.Level, (a.Num! * (b.Num!)), (a.Den * (b.Den!)));
    }

    public TowerElement Inverse()
    {
        if (IsZero)
        {
            throw new DivideByZeroException();
        }

        return Level == 0 ? Constant(Tower, Q.Inverse()) : Make(Tower, Level, Den!, Num!);
    }

    public TowerElement Div(TowerElement other) => Mul(other.Inverse());

    public TowerElement Pow(int k)
    {
        if (k < 0)
        {
            return Inverse().Pow(-k);
        }

        var r = One;
        for (int i = 0; i < k; i++)
        {
            r = r.Mul(this);
        }

        return r;
    }

    public TowerElement Scale(Rational q) => Mul(Constant(Tower, q));

    public TowerElement Scale(Param q) => Mul(Constant(Tower, q));

    /// <summary>The derivation $D = d/dx$ extended to the tower.</summary>
    public TowerElement Derivative()
    {
        if (Level == 0)
        {
            return Tower.Zero(0);
        }

        var dn = Tower.D(Num!, Level);
        if (Den!.Degree == 0)
        {
            return Make(Tower, Level, dn, Den);
        }

        var dd = Tower.D(Den, Level);
        return Make(Tower, Level, ((dn * Den) - (Num! * dd)), (Den * Den));
    }

    /// <summary>Value at a point $(x, t_2, \dots)$ treating the generators as independent symbols.</summary>
    public Rational Evaluate(Rational[] point)
    {
        if (Level == 0)
        {
            return Q.Evaluate(Tower.ParamValues);
        }

        var t = point[Level - 1];
        Rational Ev(Polynomial<TowerElement> p)
        {
            var r = Rational.Zero;
            for (int i = p.Degree; i >= 0; i--)
            {
                r = r * t + p[i].Evaluate(point);
            }

            return r;
        }
        var d = Ev(Den!);
        if (d.IsZero)
        {
            throw new DivideByZeroException();
        }

        return Ev(Num!) / d;
    }

    /// <summary>The element as an expression in the generators.</summary>
    public Expression ToExpression()
    {
        if (Level == 0)
        {
            return Q.ToExpression();
        }

        var gen = Tower[Level].Generator;
        var n = PolyToExpression(Num!, gen);
        if (Den!.Degree == 0)
        {
            return n;
        }

        return n / PolyToExpression(Den, gen);
    }

    internal static Expression PolyToExpression(Polynomial<TowerElement> p, Expression gen)
    {
        Expression? r = null;
        for (int i = p.Degree; i >= 0; i--)
        {
            if (p[i].IsZero)
            {
                continue;
            }

            var c = p[i].ToExpression();
            Expression term = i == 0 ? c : (i == 1 ? gen : Expression.Pow(gen, Expression.Constant(i)));
            if (i > 0 && !(c is ConstantExpression { Value.IsOne: true }))
            {
                term = c * term;
            }

            r = r is null ? term : r + term;
        }
        return r ?? Expression.Constant(Rational.Zero);
    }

    public override string ToString() => ToExpression().Tidy().ToString();
}

/// <summary>Element $c_0 + c_1\alpha$ of $K(\alpha)$ with $\alpha^2 + p\alpha + q = 0$ irreducible over $K$.</summary>
internal sealed class QuadraticElement(TowerElement c0, TowerElement c1, Rational p, Rational q) : IRischField<QuadraticElement>
{
    public TowerElement C0 { get; } = c0;
    public TowerElement C1 { get; } = c1;
    public Rational P { get; } = p;
    public Rational Qc { get; } = q;

    private QuadraticElement With(TowerElement a, TowerElement b) => new(a, b, P, Qc);

    public QuadraticElement Add(QuadraticElement o) => With(C0.Add(o.C0), C1.Add(o.C1));
    public QuadraticElement Sub(QuadraticElement o) => With(C0.Sub(o.C0), C1.Sub(o.C1));
    public QuadraticElement Neg() => With(C0.Neg(), C1.Neg());

    public QuadraticElement Mul(QuadraticElement o)
    {
        var a1b1 = C1.Mul(o.C1);
        return With(C0.Mul(o.C0).Sub(a1b1.Scale(Qc)), C0.Mul(o.C1).Add(C1.Mul(o.C0)).Sub(a1b1.Scale(P)));
    }

    public QuadraticElement Div(QuadraticElement o)
    {
        // (a0 + a1 α)^{-1} = (a0 - p a1 - a1 α) / (a0² - p a0 a1 + q a1²)
        var n = o.C0.Mul(o.C0).Sub(o.C0.Mul(o.C1).Scale(P)).Add(o.C1.Mul(o.C1).Scale(Qc));
        var inv = With(o.C0.Sub(o.C1.Scale(P)).Div(n), o.C1.Neg().Div(n));
        return Mul(inv);
    }

    public bool IsZero => C0.IsZero && C1.IsZero;
    public QuadraticElement Zero => With(C0.Zero, C0.Zero);
    public QuadraticElement One => With(C0.One, C0.Zero);
    public QuadraticElement FromRational(Rational r) => With(C0.FromRational(r), C0.Zero);
}

/// <summary>
/// Element $c_0 + c_1\alpha$ of $F(\alpha)$ with $\alpha^2 + p\alpha + q = 0$ irreducible over the field $F$ (constants $p, q \in F$);
/// nests, for example $K(\sqrt d)(\alpha)$.
/// </summary>
internal sealed class Ext2<T>(T c0, T c1, T p, T q) : IRischField<Ext2<T>> where T : class, IRischField<T>
{
    public T C0 { get; } = c0;
    public T C1 { get; } = c1;
    public T P { get; } = p;
    public T Qc { get; } = q;

    public Ext2<T> With(T a, T b) => new(a, b, P, Qc);

    public Ext2<T> Add(Ext2<T> o) => With(C0.Add(o.C0), C1.Add(o.C1));
    public Ext2<T> Sub(Ext2<T> o) => With(C0.Sub(o.C0), C1.Sub(o.C1));
    public Ext2<T> Neg() => With(C0.Neg(), C1.Neg());

    public Ext2<T> Mul(Ext2<T> o)
    {
        var a1b1 = C1.Mul(o.C1);
        return With(C0.Mul(o.C0).Sub(a1b1.Mul(Qc)), C0.Mul(o.C1).Add(C1.Mul(o.C0)).Sub(a1b1.Mul(P)));
    }

    public Ext2<T> Div(Ext2<T> o)
    {
        var n = o.C0.Mul(o.C0).Sub(o.C0.Mul(o.C1).Mul(P)).Add(o.C1.Mul(o.C1).Mul(Qc));
        return Mul(With(o.C0.Sub(o.C1.Mul(P)).Div(n), o.C1.Neg().Div(n)));
    }

    public bool IsZero => C0.IsZero && C1.IsZero;
    public Ext2<T> Zero => With(C0.Zero, C0.Zero);
    public Ext2<T> One => With(C0.One, C0.Zero);
    public Ext2<T> FromRational(Rational r) => With(C0.FromRational(r), C0.Zero);
}

/// <summary>Exact linear algebra over $\mathbb{Q}$.</summary>
internal static class RischLinear
{
    /// <summary>One solution of $A x = b$ over the constant field (free unknowns set to 0), or <c>null</c> if the system is inconsistent.</summary>
    public static Param[]? Solve(List<Param[]> rows, List<Param> rhs, int unknowns)
    {
        int m = rows.Count;
        var a = new Param[m][];
        for (int i = 0; i < m; i++)
        {
            a[i] = new Param[unknowns + 1];
            for (int j = 0; j < unknowns; j++)
            {
                a[i][j] = rows[i][j];
            }

            a[i][unknowns] = rhs[i];
        }
        var pivotCol = new List<int>();
        int r = 0;
        for (int c = 0; c < unknowns && r < m; c++)
        {
            int p = -1;
            for (int i = r; i < m; i++)
            {
                if (!a[i][c].IsZero) { p = i; break; }
            }

            if (p < 0)
            {
                continue;
            }

            (a[r], a[p]) = (a[p], a[r]);
            var inv = a[r][c].Inverse();
            for (int j = c; j <= unknowns; j++)
            {
                a[r][j] = a[r][j].Mul(inv);
            }

            for (int i = 0; i < m; i++)
            {
                if (i == r || a[i][c].IsZero)
                {
                    continue;
                }

                var f = a[i][c];
                for (int j = c; j <= unknowns; j++)
                {
                    a[i][j] = a[i][j].Sub(f.Mul(a[r][j]));
                }
            }
            pivotCol.Add(c);
            r++;
        }
        for (int i = r; i < m; i++)
        {
            if (!a[i][unknowns].IsZero)
            {
                return null;
            }
        }

        var x = new Param[unknowns];
        Array.Fill(x, Param.Zero);
        for (int i = 0; i < pivotCol.Count; i++)
        {
            x[pivotCol[i]] = a[i][unknowns];
        }

        return x;
    }

    /// <summary>One solution of $A x = b$ (free unknowns set to 0), or <c>null</c> if the system is inconsistent.</summary>
    public static Rational[]? Solve(List<Rational[]> rows, List<Rational> rhs, int unknowns)
    {
        int m = rows.Count;
        var a = new Rational[m][];
        for (int i = 0; i < m; i++)
        {
            a[i] = new Rational[unknowns + 1];
            for (int j = 0; j < unknowns; j++)
            {
                a[i][j] = rows[i][j];
            }

            a[i][unknowns] = rhs[i];
        }
        var pivotCol = new List<int>();
        int r = 0;
        for (int c = 0; c < unknowns && r < m; c++)
        {
            int p = -1;
            for (int i = r; i < m; i++)
            {
                if (!a[i][c].IsZero) { p = i; break; }
            }

            if (p < 0)
            {
                continue;
            }

            (a[r], a[p]) = (a[p], a[r]);
            var inv = 1 / a[r][c];
            for (int j = c; j <= unknowns; j++)
            {
                a[r][j] *= inv;
            }

            for (int i = 0; i < m; i++)
            {
                if (i == r || a[i][c].IsZero)
                {
                    continue;
                }

                var f = a[i][c];
                for (int j = c; j <= unknowns; j++)
                {
                    a[i][j] -= f * a[r][j];
                }
            }
            pivotCol.Add(c);
            r++;
        }
        for (int i = r; i < m; i++)
        {
            if (!a[i][unknowns].IsZero)
            {
                return null;
            }
        }

        var x = new Rational[unknowns];
        Array.Fill(x, Rational.Zero);
        for (int i = 0; i < pivotCol.Count; i++)
        {
            x[pivotCol[i]] = a[i][unknowns];
        }

        return x;
    }
}
