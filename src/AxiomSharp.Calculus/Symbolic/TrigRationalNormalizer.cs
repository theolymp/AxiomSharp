using System.Numerics;

namespace AxiomSharp.Calculus;

/// <summary>
/// Normal form for the expressions that occur in vector analysis: rational functions whose "atoms" are
/// variables, $\pi$, $\sin u$, $\cos u$, roots $b^{1/q}$ and opaque function calls.
/// </summary>
/// <remarks>
/// <para>An expression is expanded into a quotient of two (Laurent) polynomials in the atoms with exact rational
/// coefficients. Products of the same atom are collected, $\cos^2 u$ is replaced by $1-\sin^2 u$ (a unique normal
/// form modulo $\sin^2 u+\cos^2 u=1$), $(b^{1/q})^q$ by $b$, $\tan$, $\cot$, $\sec$, $\csc$ by quotients of $\sin$
/// and $\cos$, and $\sin$, $\cos$ at rational multiples of $\pi/4$ and $\pi/6$ by their exact values.
/// A denominator that is a single term is moved into the numerator (negative exponents); a denominator with
/// several terms is cancelled when it divides the numerator exactly.</para>
/// <para>Every rewrite is an identity wherever the original expression is defined; the only domain change is the
/// cancellation of common factors ($x/x = 1$).</para>
/// </remarks>
internal sealed class TrigRationalNormalizer
{
    private enum Kind { Pi, Variable, Root, Function, Sin, Cos }

    private sealed class Atom
    {
        public required Kind Kind;
        public required Expression Expression;   // the atom itself (for Root: the base)
        public int Partner = -1;                 // sin <-> cos of the same argument
        public int Q = 1;                        // root index
        public Poly? BasePoly;                   // polynomial base of a root (for (b^{1/q})^q = b)
        public string SortKey = "";
    }

    private static readonly Rational NegOne = new(-1);
    private bool _eliminateSine;
    private readonly List<Atom> _atoms = [];
    private readonly Dictionary<Expression, int> _plain = [];
    private readonly Dictionary<Expression, int> _sin = [];
    private readonly Dictionary<(Expression, int), int> _roots = [];

    /// <summary>Returns the normal form of <paramref name="e"/> as an expression.</summary>
    public static Expression Normalize(Expression e) => Normalize(e, eliminateSine: false);

    /// <summary>Returns the normal form of <paramref name="e"/>; with <paramref name="eliminateSine"/> the powers
    /// $\sin^2 u$ are replaced by $1-\cos^2 u$ instead of the other way round (useful for odd powers of $\sin$ under an integral).</summary>
    public static Expression Normalize(Expression e, bool eliminateSine)
    {
        ArgumentNullException.ThrowIfNull(e);
        try
        {
            var n = new TrigRationalNormalizer { _eliminateSine = eliminateSine };
            return n.ToExpression(n.ToForm(e));
        }
        catch (Exception ex) when (ex is DivideByZeroException or InvalidOperationException or OverflowException)
        {
            return e.Tidy();
        }
    }

    /// <summary>True when <paramref name="e"/> normalizes to the constant 0 (exact), or – if the normal form is not
    /// the zero constant – when the probabilistic test of <see cref="SymbolicIdentity"/> says so.</summary>
    public static bool IsZero(Expression e)
    {
        var n = Normalize(e);
        if (n is ConstantExpression c)
        {
            return c.Value.IsZero;
        }

        return SymbolicIdentity.IsZero(n);
    }

    /// <summary>
    /// If <paramref name="e"/> normalizes to a single term $c\,\prod a_k^{2m_k}$ with a perfect-square coefficient
    /// $c\ge 0$, returns $\sqrt{c}\prod a_k^{m_k}$ (the root that is positive where all atoms are positive);
    /// otherwise <c>null</c>.
    /// </summary>
    public static Expression? MonomialSquareRoot(Expression e)
    {
        try
        {
            var n = new TrigRationalNormalizer();
            var f = n.ToForm(e);
            if (!f.D.IsOne || f.N.Terms.Count != 1)
            {
                return null;
            }

            var (m, c) = f.N.Terms.First();
            if (c.IsNegative || ExactRoot(c, 2) is not { } rc)
            {
                return null;
            }

            var half = new (int, int)[m.F.Length];
            for (int i = 0; i < m.F.Length; i++)
            {
                if (m.F[i].E % 2 != 0)
                {
                    return null;
                }

                half[i] = (m.F[i].A, m.F[i].E / 2);
            }
            return n.ToExpression(new Form(Poly.Term(new Mono(half), rc), Poly.One));
        }
        catch (Exception ex) when (ex is DivideByZeroException or InvalidOperationException or OverflowException)
        {
            return null;
        }
    }

    #region Monomials and polynomials

    private readonly struct Mono : IEquatable<Mono>
    {
        public readonly (int A, int E)[] F;   // sorted by atom, no zero exponents
        public static readonly Mono One = new([]);
        public Mono((int A, int E)[] f) => F = f;

        public int Exp(int atom)
        {
            foreach (var (a, e) in F)
            {
                if (a == atom)
                {
                    return e;
                }
            }

            return 0;
        }

        public Mono With(int atom, int exp)
        {
            var list = new List<(int, int)>(F.Length + 1);
            bool done = false;
            foreach (var (a, e) in F)
            {
                if (a == atom) { if (exp != 0) { list.Add((a, exp)); } done = true; }
                else if (!done && a > atom) { if (exp != 0) { list.Add((atom, exp)); } list.Add((a, e)); done = true; }
                else
                {
                    list.Add((a, e));
                }
            }
            if (!done && exp != 0)
            {
                list.Add((atom, exp));
            }

            return new Mono([.. list]);
        }

        public static Mono operator *(Mono x, Mono y)
        {
            var list = new List<(int, int)>(x.F.Length + y.F.Length);
            int i = 0, j = 0;
            while (i < x.F.Length || j < y.F.Length)
            {
                if (j >= y.F.Length || (i < x.F.Length && x.F[i].A < y.F[j].A))
                {
                    list.Add(x.F[i++]);
                }
                else if (i >= x.F.Length || y.F[j].A < x.F[i].A)
                {
                    list.Add(y.F[j++]);
                }
                else
                {
                    var e = x.F[i].E + y.F[j].E;
                    if (e != 0)
                    {
                        list.Add((x.F[i].A, e));
                    }

                    i++; j++;
                }
            }
            return new Mono([.. list]);
        }

        public Mono Pow(int n) => n == 0 ? One : new Mono([.. F.Select(t => (t.A, t.E * n))]);

        /// <summary>Lexicographic order on exponent vectors (compatible with multiplication).</summary>
        public static int Compare(Mono x, Mono y)
        {
            int i = 0, j = 0;
            while (i < x.F.Length || j < y.F.Length)
            {
                int ax = i < x.F.Length ? x.F[i].A : int.MaxValue, ay = j < y.F.Length ? y.F[j].A : int.MaxValue;
                int ex, ey;
                if (ax == ay) { ex = x.F[i].E; ey = y.F[j].E; i++; j++; }
                else if (ax < ay) { ex = x.F[i].E; ey = 0; i++; }
                else { ex = 0; ey = y.F[j].E; j++; }
                if (ex != ey)
                {
                    return ex.CompareTo(ey);
                }
            }
            return 0;
        }

        public bool Equals(Mono other) => F.AsSpan().SequenceEqual(other.F);
        public override bool Equals(object? obj) => obj is Mono m && Equals(m);
        public override int GetHashCode()
        {
            var h = new HashCode();
            foreach (var t in F)
            {
                h.Add(t);
            }

            return h.ToHashCode();
        }
    }

    private sealed class Poly
    {
        public readonly Dictionary<Mono, Rational> Terms;
        public Poly(Dictionary<Mono, Rational> terms) => Terms = terms;

        public static Poly Zero => new([]);
        public static Poly One => Constant(Rational.One);
        public static Poly Constant(Rational c) => c.IsZero ? Zero : new(new() { [Mono.One] = c });
        public static Poly Term(Mono m, Rational c) => c.IsZero ? Zero : new(new() { [m] = c });

        public bool IsZero => Terms.Count == 0;
        public bool IsOne => Terms.Count == 1 && Terms.TryGetValue(Mono.One, out var c) && c.IsOne;

        public bool IsConstant(out Rational c)
        {
            if (Terms.Count == 0) { c = Rational.Zero; return true; }
            if (Terms.Count == 1 && Terms.TryGetValue(Mono.One, out c))
            {
                return true;
            }

            c = Rational.Zero;
            return false;
        }

        public static void AddTo(Dictionary<Mono, Rational> d, Mono m, Rational c)
        {
            if (c.IsZero)
            {
                return;
            }

            if (d.TryGetValue(m, out var old))
            {
                var s = old + c;
                if (s.IsZero)
                {
                    d.Remove(m);
                }
                else
                {
                    d[m] = s;
                }
            }
            else
            {
                d[m] = c;
            }
        }

        public static Poly operator +(Poly x, Poly y)
        {
            var d = new Dictionary<Mono, Rational>(x.Terms);
            foreach (var (m, c) in y.Terms)
            {
                AddTo(d, m, c);
            }

            return new(d);
        }

        public Poly Scale(Rational k)
        {
            if (k.IsZero)
            {
                return Zero;
            }

            var d = new Dictionary<Mono, Rational>(Terms.Count);
            foreach (var (m, c) in Terms)
            {
                d[m] = c * k;
            }

            return new(d);
        }

        public Poly MulTerm(Mono mono, Rational k)
        {
            if (k.IsZero)
            {
                return Zero;
            }

            var d = new Dictionary<Mono, Rational>(Terms.Count);
            foreach (var (m, c) in Terms)
            {
                AddTo(d, m * mono, c * k);
            }

            return new(d);
        }

        public static Poly operator *(Poly x, Poly y)
        {
            var d = new Dictionary<Mono, Rational>();
            foreach (var (m1, c1) in x.Terms)
            {
                foreach (var (m2, c2) in y.Terms)
                {
                    AddTo(d, m1 * m2, c1 * c2);
                }
            }

            return new(d);
        }

        public (Mono M, Rational C) Leading()
        {
            var best = Terms.First();
            foreach (var kv in Terms)
            {
                if (Mono.Compare(kv.Key, best.Key) > 0)
                {
                    best = kv;
                }
            }

            return (best.Key, best.Value);
        }

        public bool SameAs(Poly other)
        {
            if (Terms.Count != other.Terms.Count)
            {
                return false;
            }

            foreach (var (m, c) in Terms)
            {
                if (!other.Terms.TryGetValue(m, out var c2) || c2 != c)
                {
                    return false;
                }
            }

            return true;
        }
    }

    private readonly record struct Form(Poly N, Poly D);

    #endregion

    #region Reduction

    private Poly Reduce(Poly p)
    {
        var result = new Dictionary<Mono, Rational>();
        var work = new Stack<(Mono, Rational)>();
        foreach (var (m, c) in p.Terms)
        {
            work.Push((m, c));
        }

        int guard = 0;
        while (work.Count > 0)
        {
            if (++guard > 200_000)
            {
                throw new InvalidOperationException("Normal form does not terminate.");
            }

            var (m, c) = work.Pop();
            if (TryRewrite(m, out var rewritten))
            {
                foreach (var (m2, c2) in rewritten.Terms)
                {
                    work.Push((m2, c * c2));
                }
            }
            else
            {
                Poly.AddTo(result, m, c);
            }
        }
        return new Poly(result);
    }

    private bool TryRewrite(Mono m, out Poly replacement)
    {
        foreach (var (a, e) in m.F)
        {
            var atom = _atoms[a];
            if (atom.Kind == (_eliminateSine ? Kind.Sin : Kind.Cos) && e >= 2)
            {
                // cos^2 = 1 - sin^2 (or sin^2 = 1 - cos^2)
                var rest = m.With(a, e - 2);
                var d = new Dictionary<Mono, Rational>();
                Poly.AddTo(d, rest, Rational.One);
                var s = atom.Partner;
                Poly.AddTo(d, rest.With(s, rest.Exp(s) + 2), NegOne);
                replacement = new Poly(d);
                return true;
            }
            if (atom.Kind == Kind.Root && atom.BasePoly is { } bp && Math.Abs(e) >= atom.Q)
            {
                if (e > 0)
                {
                    replacement = bp.MulTerm(m.With(a, e - atom.Q), Rational.One);
                    return true;
                }
                if (bp.Terms.Count == 1)
                {
                    var (bm, bc) = bp.Terms.First();
                    replacement = Poly.Term(m.With(a, e + atom.Q) * bm.Pow(-1), bc.Reciprocal());
                    return true;
                }
            }
        }
        replacement = Poly.Zero;
        return false;
    }

    private Form Make(Poly n, Poly d)
    {
        n = Reduce(n);
        d = Reduce(d);
        if (d.IsZero)
        {
            throw new DivideByZeroException();
        }

        if (n.IsZero)
        {
            return new Form(Poly.Zero, Poly.One);
        }

        if (d.Terms.Count == 1)
        {
            var (m, c) = d.Terms.First();
            return new Form(Reduce(n.MulTerm(m.Pow(-1), c.Reciprocal())), Poly.One);
        }
        // Normalize the denominator: no negative exponents, minimal exponents zero, leading coefficient 1.
        var shift = new Dictionary<int, int>();
        foreach (var mono in d.Terms.Keys)
        {
            foreach (var (a, e) in mono.F)
            {
                shift[a] = Math.Min(shift.GetValueOrDefault(a, int.MaxValue), e);
            }
        }

        foreach (var a in shift.Keys.ToList())
        {
            int count = 0;
            foreach (var mono in d.Terms.Keys)
            {
                if (mono.Exp(a) != 0)
                {
                    count++;
                }
            }

            if (count < d.Terms.Count)
            {
                shift[a] = Math.Min(shift[a], 0);
            }
        }
        var sm = new Mono([.. shift.Where(kv => kv.Value != 0).OrderBy(kv => kv.Key).Select(kv => (kv.Key, -kv.Value))]);
        var lc = d.Leading().C.Reciprocal();
        d = Reduce(d.MulTerm(sm, lc));
        n = Reduce(n.MulTerm(sm, lc));
        if (TryDivide(n, d, out var q))
        {
            return new Form(q, Poly.One);
        }

        return new Form(n, d);
    }

    private bool TryDivide(Poly n, Poly d, out Poly quotient)
    {
        var q = new Dictionary<Mono, Rational>();
        var rem = n;
        var (dm, dc) = d.Leading();
        int limit = 20 + 6 * (n.Terms.Count + 1) * (d.Terms.Count + 1);
        for (int i = 0; i < limit; i++)
        {
            if (rem.IsZero) { quotient = new Poly(q); return true; }
            if (rem.Terms.Count > limit)
            {
                break;
            }

            var (lm, lcf) = rem.Leading();
            var tm = lm * dm.Pow(-1);
            var tc = lcf / dc;
            Poly.AddTo(q, tm, tc);
            rem = Reduce(rem + d.MulTerm(tm, -tc));
        }
        quotient = Poly.Zero;
        return false;
    }

    private Form Add(Form x, Form y)
        => x.D.SameAs(y.D) ? Make(x.N + y.N, x.D) : Make(x.N * y.D + y.N * x.D, x.D * y.D);

    private Form Mul(Form x, Form y) => Make(x.N * y.N, x.D * y.D);

    private Form Div(Form x, Form y)
    {
        if (y.N.IsZero)
        {
            throw new DivideByZeroException();
        }

        return Make(x.N * y.D, x.D * y.N);
    }

    private Form Pow(Form x, int n)
    {
        if (n < 0)
        {
            return Pow(Div(Const(Rational.One), x), -n);
        }

        var r = Const(Rational.One);
        for (int i = 0; i < n; i++)
        {
            r = Mul(r, x);
        }

        return r;
    }

    private static Form Const(Rational c) => new(Poly.Constant(c), Poly.One);
    private static Form FromAtom(int id, int exp = 1) => new(Poly.Term(Mono.One.With(id, exp), Rational.One), Poly.One);

    #endregion

    #region Expression -> form

    private Form ToForm(Expression e)
    {
        switch (e)
        {
            case ConstantExpression c: return Const(c.Value);
            case VariableExpression v: return FromAtom(PlainAtom(v, Kind.Variable));
            case AddExpression a: return Add(ToForm(a.Left), ToForm(a.Right));
            case SubtractExpression s: return Add(ToForm(s.Left), Negate(ToForm(s.Right)));
            case MultiplyExpression m: return Mul(ToForm(m.Left), ToForm(m.Right));
            case DivideExpression d: return Div(ToForm(d.Left), ToForm(d.Right));
            case NegateExpression n: return Negate(ToForm(n.Operand));
            case PowerExpression p when p.Exponent.Tidy() is ConstantExpression k:
                return PowerOf(ToForm(p.Base), k.Value);
            case PowerExpression p:
                return Opaque(Expression.Pow(ToExpression(ToForm(p.Base)), ToExpression(ToForm(p.Exponent))));
            case MultiArgFunctionExpression:
                return Opaque(e);
            case FunctionExpression special when special.GetType() != typeof(FunctionExpression):   // RootOf, sums over roots
                return Opaque(special);
            case FunctionExpression f:
                return FunctionForm(f);
            default:
                return Opaque(e);
        }
    }

    private static Form Negate(Form f) => new(f.N.Scale(NegOne), f.D);

    private Form Opaque(Expression e)
    {
        var t = e.Tidy();
        if (t is ConstantExpression c)
        {
            return Const(c.Value);
        }

        return FromAtom(PlainAtom(t, Kind.Function));
    }

    private int PlainAtom(Expression e, Kind kind)
    {
        if (_plain.TryGetValue(e, out var id))
        {
            return id;
        }

        id = _atoms.Count;
        _atoms.Add(new Atom { Kind = kind, Expression = e, SortKey = SortKeyOf(kind, e) });
        _plain[e] = id;
        return id;
    }

    private static string SortKeyOf(Kind kind, Expression e) => kind switch
    {
        Kind.Pi => "0",
        Kind.Variable => "1" + ((VariableExpression)e).Name,
        Kind.Root => "2" + e,
        _ => "3" + e,
    };

    private Form PowerOf(Form b, Rational k)
    {
        if (k.Denominator.IsOne)
        {
            return Pow(b, (int)k.Numerator);
        }

        int q = (int)k.Denominator, p = (int)k.Numerator;
        if (b.N.IsZero)
        {
            return k.IsNegative ? throw new DivideByZeroException() : Const(Rational.Zero);
        }

        if (b.D.IsOne && b.N.IsConstant(out var c) && !c.IsNegative && ExactRoot(c, q) is { } r)
        {
            return Pow(Const(r), p);
        }

        var baseExpr = ToExpression(b);
        var key = (baseExpr, q);
        if (!_roots.TryGetValue(key, out var id))
        {
            id = _atoms.Count;
            _atoms.Add(new Atom
            {
                Kind = Kind.Root,
                Expression = baseExpr,
                Q = q,
                BasePoly = b.D.IsOne ? b.N : null,
                SortKey = SortKeyOf(Kind.Root, baseExpr),
            });
            _roots[key] = id;
        }
        return Make(Poly.Term(Mono.One.With(id, p), Rational.One), Poly.One);
    }

    private Form FunctionForm(FunctionExpression f)
    {
        var name = f.FunctionName.ToLowerInvariant();
        if (name == "pi")
        {
            return FromAtom(PlainAtom(Expression.Pi, Kind.Pi));
        }

        switch (name)
        {
            case "sqrt": return PowerOf(ToForm(f.Argument), new Rational(1, 2));
            case "sin": return SinCos(ToForm(f.Argument), sine: true);
            case "cos": return SinCos(ToForm(f.Argument), sine: false);
            case "tan": { var a = ToForm(f.Argument); return Div(SinCos(a, true), SinCos(a, false)); }
            case "cot": { var a = ToForm(f.Argument); return Div(SinCos(a, false), SinCos(a, true)); }
            case "sec": return Div(Const(Rational.One), SinCos(ToForm(f.Argument), false));
            case "csc": return Div(Const(Rational.One), SinCos(ToForm(f.Argument), true));
        }
        return Opaque(new FunctionExpression(f.FunctionName, ToExpression(ToForm(f.Argument))));
    }

    private Form SinCos(Form arg, bool sine)
    {
        if (arg.N.IsZero)
        {
            return Const(sine ? Rational.Zero : Rational.One);
        }
        // Exact values at rational multiples of pi.
        if (arg.D.IsOne && arg.N.Terms.Count == 1)
        {
            var (m, c) = arg.N.Terms.First();
            if (m.F.Length == 1 && m.F[0].E == 1 && _atoms[m.F[0].A].Kind == Kind.Pi && SpecialValue(c, sine) is { } special)
            {
                return special;
            }
        }
        // Odd/even symmetry: make the leading coefficient of the argument positive.
        bool flip = false;
        if (arg.N.Leading().C.IsNegative)
        {
            arg = Negate(arg);
            flip = sine;
        }
        var argExpr = ToExpression(arg);
        if (!_sin.TryGetValue(argExpr, out var sid))
        {
            sid = _atoms.Count;
            _atoms.Add(new Atom { Kind = Kind.Sin, Expression = Expression.Sin(argExpr), SortKey = "3sin" + argExpr });
            _atoms.Add(new Atom { Kind = Kind.Cos, Expression = Expression.Cos(argExpr), SortKey = "3cos" + argExpr, Partner = sid });
            _atoms[sid].Partner = sid + 1;
            _sin[argExpr] = sid;
        }
        var r = FromAtom(sine ? sid : sid + 1);
        return flip ? Negate(r) : r;
    }

    /// <summary>sin(k pi) / cos(k pi) for k a multiple of 1/4 or 1/6.</summary>
    private Form? SpecialValue(Rational k, bool sine)
    {
        var twelve = k * 12;
        if (!twelve.Denominator.IsOne)
        {
            return null;
        }

        var n = (int)(((twelve.Numerator % 24) + 24) % 24);   // angle in units of 15 degrees, [0, 24)
        if (n % 2 != 0 && n % 3 != 0)
        {
            return null;
        }

        if (!sine)
        {
            n = ((6 - n) % 24 + 24) % 24;            // cos a = sin(pi/2 - a)
        }

        int sign = 1;
        if (n >= 12) { n -= 12; sign = -1; }                // sin(a + pi) = -sin a
        if (n > 6)
        {
            n = 12 - n;                              // sin(pi - a) = sin a
        }

        Form v = n switch
        {
            0 => Const(Rational.Zero),
            2 => Const(new Rational(1, 2)),
            3 => Mul(Const(new Rational(1, 2)), PowerOf(Const(2), new Rational(1, 2))),
            4 => Mul(Const(new Rational(1, 2)), PowerOf(Const(3), new Rational(1, 2))),
            6 => Const(Rational.One),
            _ => throw new InvalidOperationException(),
        };
        return sign < 0 ? Negate(v) : v;
    }

    internal static Rational? ExactRoot(Rational c, int q)
    {
        if (c.IsNegative)
        {
            return null;
        }

        var rn = IntegerRoot(c.Numerator, q);
        var rd = IntegerRoot(c.Denominator, q);
        return rn is { } a && rd is { } b ? new Rational(a, b) : null;
    }

    private static BigInteger? IntegerRoot(BigInteger n, int q)
    {
        if (q == 2)
        {
            var s = RationalMath.IntegerSqrt(n);
            return s * s == n ? s : null;
        }
        var r = (BigInteger)Math.Round(Math.Pow((double)n, 1.0 / q));
        for (var t = BigInteger.Max(0, r - 1); t <= r + 1; t++)
        {
            if (BigInteger.Pow(t, q) == n)
            {
                return t;
            }
        }

        return null;
    }

    #endregion

    #region Form -> expression

    private Expression ToExpression(Form f)
    {
        var n = PolyToExpression(f.N);
        return f.D.IsOne ? n : n / PolyToExpression(f.D);
    }

    private Expression AtomPower(int a, int e)
    {
        var atom = _atoms[a];
        if (atom.Kind == Kind.Root)
        {
            var r = new Rational(e, atom.Q);
            return r == new Rational(1, 2) ? Expression.Sqrt(atom.Expression) : Expression.Pow(atom.Expression, Expression.Constant(r));
        }
        return e == 1 ? atom.Expression : Expression.Pow(atom.Expression, Expression.Constant(e));
    }

    private Expression PolyToExpression(Poly p)
    {
        if (p.IsZero)
        {
            return Expression.Constant(Rational.Zero);
        }

        var terms = p.Terms
            .Select(kv => (Mono: kv.Key, C: kv.Value, Key: TermKey(kv.Key), Degree: kv.Key.F.Sum(t => Math.Max(t.E, 0))))
            .OrderByDescending(t => t.Degree).ThenBy(t => t.Key, StringComparer.Ordinal)
            .ToList();
        Expression? sum = null;
        foreach (var t in terms)
        {
            var magnitude = TermExpression(t.Mono, Rational.Abs(t.C));
            if (sum is null)
            {
                sum = t.C.IsNegative ? -magnitude : magnitude;
            }
            else
            {
                sum = t.C.IsNegative ? sum - magnitude : sum + magnitude;
            }
        }
        return sum!;
    }

    private string TermKey(Mono m)
        => string.Join("*", m.F.Select(t => (_atoms[t.A].SortKey, t.E)).OrderBy(t => t.SortKey, StringComparer.Ordinal).Select(t => $"{t.SortKey}^{t.E}"));

    private Expression TermExpression(Mono m, Rational c)
    {
        var factors = m.F.OrderBy(t => _atoms[t.A].SortKey, StringComparer.Ordinal).ToList();
        Expression? num = null, den = null;
        foreach (var (a, e) in factors)
        {
            if (e > 0)
            {
                num = num is null ? AtomPower(a, e) : num * AtomPower(a, e);
            }
            else
            {
                den = den is null ? AtomPower(a, -e) : den * AtomPower(a, -e);
            }
        }
        var cn = new Rational(c.Numerator, 1);
        var cd = new Rational(c.Denominator, 1);
        Expression top = num is null ? Expression.Constant(cn) : cn.IsOne ? num : Expression.Constant(cn) * num;
        if (den is null && cd.IsOne)
        {
            return top;
        }

        if (den is null)
        {
            return num is null ? Expression.Constant(c) : Expression.Constant(c) * num;
        }

        Expression bottom = cd.IsOne ? den : Expression.Constant(cd) * den;
        return top / bottom;
    }

    #endregion
}
