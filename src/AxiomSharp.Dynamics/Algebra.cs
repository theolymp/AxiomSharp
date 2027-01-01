namespace AxiomSharp.Dynamics;

// Quotients of polynomials in the variables of some expressions. Every part that is no polynomial (sin x, sqrt 2, pi) is an
// atom, i.e. a further variable. A numerator 0 proves identity; a numerator other than 0 proves nothing about atoms.
internal sealed class Frame
{
    private const string Prefix = "__atom";
    private readonly List<Expression> _atoms = [];
    private readonly MultivariatePolynomialRing _ring;
    private readonly Dictionary<string, VariableExpression> _variables = [];

    public Frame(params IEnumerable<Expression> expressions)
    {
        var names = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var e in expressions)
        {
            Collect(e, names);
        }

        _ring = new MultivariatePolynomialRing([.. names, .. _atoms.Select((_, i) => Prefix + i)]);
    }

    public MultivariatePolynomialRing Ring => _ring;

    public IReadOnlyList<Expression> Atoms => _atoms;

    public string AtomName(int index) => Prefix + index;

    private void Collect(Expression e, SortedSet<string> names)
    {
        switch (e)
        {
            case ConstantExpression: break;
            case VariableExpression v: names.Add(v.Name); _variables.TryAdd(v.Name, v); break;
            case AddExpression a: Collect(a.Left, names); Collect(a.Right, names); break;
            case SubtractExpression s: Collect(s.Left, names); Collect(s.Right, names); break;
            case MultiplyExpression m: Collect(m.Left, names); Collect(m.Right, names); break;
            case DivideExpression d: Collect(d.Left, names); Collect(d.Right, names); break;
            case NegateExpression n: Collect(n.Operand, names); break;
            case PowerExpression p when IntegerExponent(p) is not null: Collect(p.Base, names); break;
            default:
                if (Radicand(e) is { } radicand)
                {
                    Collect(radicand, names);
                }

                if (!_atoms.Contains(e))
                {
                    _atoms.Add(e);
                }

                break;
        }
    }

    /// <summary>u if the expression is the square root of u.</summary>
    public static Expression? Radicand(Expression e) => e switch
    {
        FunctionExpression { FunctionName: "sqrt" } f => f.Argument,
        PowerExpression { Exponent: ConstantExpression { Value: var k } } p when k == new Rational(1, 2) => p.Base,
        _ => null,
    };

    // sqrt(u)^2 = u
    private MultivariatePolynomial<Rational> Reduce(MultivariatePolynomial<Rational> p)
    {
        for (int i = _atoms.Count - 1; i >= 0; i--)
        {
            if (Radicand(_atoms[i]) is not { } u || Read(u) is not { } q || !q.Den.IsConstant || q.Den.IsZero)
            {
                continue;
            }

            int v = _ring.Variables.ToList().IndexOf(Prefix + i);
            if (!p.Terms.Any(t => t.Monomial.Exponents[v] > 1))
            {
                continue;
            }

            var radicand = q.Num * _ring.Constant(q.Den.LeadingCoefficient.Reciprocal());
            var sum = _ring.Zero;
            foreach (var t in p.Terms)
            {
                int power = t.Monomial.Exponents[v];
                var term = _ring.Create([(new Monomial([.. t.Monomial.Exponents.Select((e, k) => k == v ? power % 2 : e)]), t.Coefficient)]);
                for (int j = 0; j < power / 2; j++)
                {
                    term *= radicand;
                }

                sum += term;
            }

            p = sum;
        }

        return p;
    }

    private static int? IntegerExponent(PowerExpression p)
        => p.Exponent is ConstantExpression { Value: { IsInteger: true } q } && Rational.Abs(q) <= 32 ? (int)q.Numerator : null;

    /// <summary>The quotient in lowest terms; null if it divides by zero or is too large.</summary>
    public (MultivariatePolynomial<Rational> Num, MultivariatePolynomial<Rational> Den)? Quotient(Expression e)
    {
        if (Read(e) is not { } q)
        {
            return null;
        }

        q = (Reduce(q.Num), Reduce(q.Den));
        if (q.Den.IsZero)
        {
            return null;
        }

        if (q.Num.IsZero)
        {
            return (q.Num, _ring.One);
        }

        if (!q.Den.IsConstant && MultivariateGcd.Gcd(q.Num, q.Den) is { IsConstant: false } g
            && MultivariateGcd.DivideExact(q.Num, g) is { } num && MultivariateGcd.DivideExact(q.Den, g) is { } den)
        {
            q = (num, den);
        }

        if (q.Den.IsConstant)
        {
            var inverse = _ring.Constant(q.Den.LeadingCoefficient.Reciprocal());
            q = (q.Num * inverse, _ring.One);
        }

        return q;
    }

    private (MultivariatePolynomial<Rational> Num, MultivariatePolynomial<Rational> Den)? Read(Expression e)
    {
        switch (e)
        {
            case ConstantExpression c: return (_ring.Constant(c.Value), _ring.One);
            case VariableExpression v: return (_ring.Variable(v.Name), _ring.One);
            case NegateExpression n:
                return Read(n.Operand) is { } o ? (-o.Num, o.Den) : null;
            case AddExpression a:
                return Read(a.Left) is { } al && Read(a.Right) is { } ar ? Sum(al, ar) : null;
            case SubtractExpression s:
                return Read(s.Left) is { } sl && Read(s.Right) is { } sr ? Sum(sl, (-sr.Num, sr.Den)) : null;
            case MultiplyExpression m:
                return Read(m.Left) is { } ml && Read(m.Right) is { } mr ? Product(ml, mr) : null;
            case DivideExpression d:
                return Read(d.Left) is { } dl && Read(d.Right) is { } dr && !dr.Num.IsZero ? Product(dl, (dr.Den, dr.Num)) : null;
            case PowerExpression p when IntegerExponent(p) is { } k:
                {
                    if (Read(p.Base) is not { } b || (k < 0 && b.Num.IsZero))
                    {
                        return null;
                    }

                    if (k < 0)
                    {
                        b = (b.Den, b.Num);
                    }

                    (MultivariatePolynomial<Rational> Num, MultivariatePolynomial<Rational> Den) r = (_ring.One, _ring.One);
                    for (int i = 0; i < Math.Abs(k); i++)
                    {
                        if (Product(r, b) is not { } next)
                        {
                            return null;
                        }

                        r = next;
                    }

                    return r;
                }
            default:
                return (_ring.Variable(Prefix + _atoms.IndexOf(e)), _ring.One);
        }
    }

    private static (MultivariatePolynomial<Rational>, MultivariatePolynomial<Rational>)? Product(
        (MultivariatePolynomial<Rational> Num, MultivariatePolynomial<Rational> Den) a,
        (MultivariatePolynomial<Rational> Num, MultivariatePolynomial<Rational> Den) b)
        => (long)a.Num.Terms.Count * b.Num.Terms.Count > 40_000 || (long)a.Den.Terms.Count * b.Den.Terms.Count > 40_000
            ? null : (a.Num * b.Num, a.Den * b.Den);

    private static (MultivariatePolynomial<Rational>, MultivariatePolynomial<Rational>)? Sum(
        (MultivariatePolynomial<Rational> Num, MultivariatePolynomial<Rational> Den) a,
        (MultivariatePolynomial<Rational> Num, MultivariatePolynomial<Rational> Den) b)
    {
        if (a.Den.Equals(b.Den))
        {
            return (a.Num + b.Num, a.Den);
        }

        return Product((a.Num, a.Den), (b.Den, b.Den)) is { } l && Product((b.Num, b.Den), (a.Den, a.Den)) is { } r
            ? (l.Item1 + r.Item1, l.Item2) : null;
    }

    public Expression Back(MultivariatePolynomial<Rational> p)
    {
        // ToExpression creates variables from names: put back the symbols of the input, with their domains
        var e = p.ToExpression();
        foreach (var name in e.GetVariables().ToList())
        {
            if (_variables.TryGetValue(name, out var v))
            {
                e = e.Substitute(name, v);
            }
        }

        for (int i = 0; i < _atoms.Count; i++)
        {
            e = e.Substitute(Prefix + i, _atoms[i]);
        }

        return e;
    }
}

// what a part of a right-hand side must satisfy
internal enum DomainKind
{
    NonZero,   // denominators
    Positive,  // logarithms
    Root,      // even roots: defined if not negative, smooth if positive
    Kink,      // absolute values: always defined, smooth if not zero
}

// Zero tests and signs that are proofs: null means not proved.
internal static class Proof
{
    public static Expression Zero => Expression.Constant(Rational.Zero);

    /// <summary>The expression as a cancelled quotient of polynomials; the expression itself if that fails.</summary>
    public static Expression Normal(Expression e)
    {
        using (Steps.Suppress())
        {
            var s = e.Simplify();
            var frame = new Frame(s);
            if (frame.Quotient(s) is not { } q)
            {
                return s;
            }

            var num = frame.Back(q.Num);
            return (q.Den.IsConstant ? num : num / frame.Back(q.Den)).Simplify();
        }
    }

    public static bool IsZero(Expression e) => Normal(e) is ConstantExpression { Value.IsZero: true };

    /// <summary>The value with square roots written as sqrt of an expanded radicand without square factors.</summary>
    public static Expression Tidy(Expression e)
        => Roots(e) is var tidy && ReferenceEquals(tidy, e) ? e : Normal(tidy);

    private static Expression Roots(Expression e)
    {
        if (Frame.Radicand(e) is { } u)
        {
            var radicand = Normal(Roots(u));
            var frame = new Frame(radicand);
            if (frame.Quotient(radicand) is not { } q || !q.Den.IsConstant || q.Num.IsZero)
            {
                return Fn.Sqrt(radicand);
            }

            var coefficients = q.Num.Terms.Select(t => t.Coefficient).ToList();
            var numerator = coefficients.Select(c => BigInteger.Abs(c.Numerator)).Aggregate(BigInteger.GreatestCommonDivisor);
            var denominator = coefficients.Select(c => c.Denominator).Aggregate((x, y) => x / BigInteger.GreatestCommonDivisor(x, y) * y);
            var factor = new Rational(SquarePart(numerator), SquarePart(denominator));
            if (factor == Rational.One)
            {
                return Fn.Sqrt(radicand);
            }

            var rest = frame.Back(q.Num * frame.Ring.Constant((factor * factor).Reciprocal())).Simplify();
            var root = rest is ConstantExpression { Value: var one } && one == Rational.One ? null : Fn.Sqrt(rest);
            return root is null ? Expression.Constant(factor) : Expression.Constant(factor) * root;
        }

        return e switch
        {
            NegateExpression n when Roots(n.Operand) is var o && !ReferenceEquals(o, n.Operand) => -o,
            AddExpression x when Pair(x.Left, x.Right) is { } p => p.L + p.R,
            SubtractExpression x when Pair(x.Left, x.Right) is { } p => p.L - p.R,
            MultiplyExpression x when Pair(x.Left, x.Right) is { } p => p.L * p.R,
            DivideExpression x when Pair(x.Left, x.Right) is { } p => p.L / p.R,
            PowerExpression x when Pair(x.Base, x.Exponent) is { } p => Expression.Pow(p.L, p.R),
            _ => e,
        };

        static (Expression L, Expression R)? Pair(Expression left, Expression right)
        {
            var (l, r) = (Roots(left), Roots(right));
            return ReferenceEquals(l, left) && ReferenceEquals(r, right) ? null : (l, r);
        }
    }

    // the largest s with s^2 dividing n, by trial division up to a bound
    private static BigInteger SquarePart(BigInteger n)
    {
        BigInteger result = 1;
        for (int d = 2; d <= 10_000 && (BigInteger)d * d <= n; d++)
        {
            while (n % (d * d) == 0)
            {
                n /= d * d;
                result *= d;
            }
        }

        return result;
    }

    public static int? Sign(Expression e)
    {
        var n = Normal(e);
        if (n is ConstantExpression { Value: var q })
        {
            return q.Numerator.Sign;
        }

        return SignOf(n, 0);
    }

    private static int? SignOf(Expression e, int depth)
    {
        if (depth > 24)
        {
            return null;
        }

        switch (e)
        {
            case ConstantExpression c: return c.Value.Numerator.Sign;
            case NegateExpression n: return -SignOf(n.Operand, depth + 1);
            case MultiplyExpression m when SignOf(m.Left, depth + 1) is { } a && SignOf(m.Right, depth + 1) is { } b: return a * b;
            case DivideExpression d when SignOf(d.Left, depth + 1) is { } a && SignOf(d.Right, depth + 1) is { } b && b != 0: return a * b;
        }

        if (Assumptions.IsPositive(e))
        {
            return 1;
        }

        if (Assumptions.IsNegative(e))
        {
            return -1;
        }

        if (e.GetVariables().Count > 0)
        {
            return null;
        }

        try { return e.ToReal().TrySign(200, out var sign) ? sign : null; }
        catch (Exception x) when (x is NotSupportedException or ArithmeticException or ArgumentException or InvalidOperationException) { return null; }
    }

    /// <summary>
    /// True if the expression is proved not to vanish identically in the states: a coefficient of its numerator, as a
    /// polynomial in the states, is proved to be non-zero.
    /// </summary>
    public static bool IsNotIdenticallyZero(Expression e, IReadOnlyList<VariableExpression> states)
    {
        var n = Normal(e);
        var frame = new Frame(n);
        if (frame.Quotient(n) is not { } q || q.Num.IsZero)
        {
            return false;
        }

        // atoms that depend on a state are not independent of the states: decide at sample points
        if (frame.Atoms.Any(a => states.Any(x => a.GetVariables().Contains(x.Name))))
        {
            return Enumerable.Range(1, 3).Any(i =>
            {
                var at = n;
                for (int j = 0; j < states.Count; j++)
                {
                    at = at.Substitute(states[j].Name, Expression.Constant(new Rational(2 * i + 3 * j + 1, 7)));
                }

                return Sign(at) is 1 or -1;
            });
        }

        var indices = states.Select(x => frame.Ring.Variables.ToList().IndexOf(x.Name)).Where(i => i >= 0).ToHashSet();
        return q.Num.Terms
            .GroupBy(t => string.Join(",", t.Monomial.Exponents.Where((_, i) => indices.Contains(i))))
            .Any(group =>
            {
                var coefficient = frame.Ring.Create(group.Select(t =>
                    (new Monomial([.. t.Monomial.Exponents.Select((p, i) => indices.Contains(i) ? 0 : p)]), t.Coefficient)));
                return Sign(frame.Back(coefficient)) is 1 or -1;
            });
    }

    /// <summary>
    /// What has to be shown for the expression to be real and smooth near a point of it: the parts that must be positive
    /// (logarithms, roots) and the parts that must not vanish (denominators). Null if a function is not known to be smooth.
    /// </summary>
    public static List<(Expression Part, DomainKind Kind)>? Domain(Expression e)
    {
        var result = new List<(Expression, DomainKind)>();
        return Walk(e) ? result : null;

        bool Walk(Expression g)
        {
            switch (g)
            {
                case ConstantExpression or VariableExpression: return true;
                case DivideExpression d:
                    if (d.Right is not ConstantExpression { Value.IsZero: false })
                    {
                        result.Add((d.Right, DomainKind.NonZero));
                    }

                    return Walk(d.Left) && Walk(d.Right);
                case PowerExpression p:
                    if (p.Exponent is ConstantExpression { Value: var k })
                    {
                        if (!k.IsInteger)
                        {
                            result.Add((p.Base, k.IsNegative ? DomainKind.Positive : DomainKind.Root));
                        }
                        else if (k.IsNegative)
                        {
                            result.Add((p.Base, DomainKind.NonZero));
                        }
                    }
                    else
                    {
                        result.Add((p.Base, DomainKind.Positive));
                    }

                    return Walk(p.Base) && Walk(p.Exponent);
                case FunctionExpression f:
                    switch (f.FunctionName)
                    {
                        case "ln" or "log": result.Add((f.Argument, DomainKind.Positive)); break;
                        case "sqrt": result.Add((f.Argument, DomainKind.Root)); break;
                        case "abs": result.Add((f.Argument, DomainKind.Kink)); break;
                        case "tan": result.Add((Fn.Cos(f.Argument), DomainKind.NonZero)); break;
                        case "sin" or "cos" or "exp" or "sinh" or "cosh" or "tanh" or "atan": break;
                        default: return false;
                    }

                    return Walk(f.Argument);
                default:
                    var children = g.GetChildren().ToList();
                    return (children.Count > 0 || g.GetVariables().Count == 0) && children.All(Walk);
            }
        }
    }
}
