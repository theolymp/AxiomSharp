using System.Numerics;
using AxiomSharp.AlgebraicStructures;
using AxiomSharp.Core.Algebra;

namespace AxiomSharp.Calculus.Risch;

using Poly = MultivariatePolynomial<Rational>;

/// <summary>
/// The parallel Risch method (Risch and Norman) for mixtures of $x$, exponentials, logarithms, trigonometric functions, inverse functions and square roots. All of them
/// are variables $g_i$ of one polynomial ring over $\mathbb Q$ with their derivatives $g_i'$ and the relations $\sin^2 = 1 - \cos^2$ and $y^2 = q$ for $y = \sqrt q$. The
/// integral is sought in the form $\frac{\sum_k a_k m_k}{W} + \sum_j b_j \ln p_j$ with monomials $m_k$ of bounded degree, a denominator $W$ from the factors of the
/// integrand, and constants $a_k$, $b_j$ that solve a linear system.
/// </summary>
/// <remarks>
/// A solution is an antiderivative; no solution proves nothing in general. For $\sum_k R_k(x)\,e^{ik\theta(x)}$ with a polynomial $\theta$ and rational $R_k$ the form is
/// complete: by Liouville's theorem each part with $k \ne 0$ needs $z' + ik\theta' z = R_k$ with a rational $z$, whose denominator and degree are bounded as in the
/// ansatz. Then no solution proves that the integral is not elementary, for example $\int\frac{\sin x}{x}\,dx$ and $\int\sin x^2\,dx$.
/// </remarks>
internal sealed class ParallelRisch
{
    private const int MaxUnknowns = 160;

    private sealed record Generator(string Name, Expression Value, Expression Derivative);
    private readonly record struct Fraction(Poly N, Poly D);

    private readonly string _x;
    private readonly List<Generator> _generators = [];
    private readonly Dictionary<Expression, Expression> _written = [];        // function -> expression in generator names
    private readonly Dictionary<int, Expression> _squares = [];               // index of y -> y²
    private readonly List<(int Sine, int Cosine, Expression Argument)> _angles = [];
    private readonly List<int> _exponentials = [];
    private MultivariatePolynomialRing<Rational> _ring = null!;
    private Dictionary<int, Poly> _relations = null!;
    private Fraction[] _derivatives = null!;

    private ParallelRisch(string x) => _x = x;

    public static RischResult Integrate(Expression f, string x)
    {
        try { return new ParallelRisch(x).Run(f) ?? new(RischOutcome.Undecided, null, "The parallel Risch method found no antiderivative."); }
        catch (Exception e) when (e is NotSupportedException or ArithmeticException or RischUndecidedException) { return new(RischOutcome.Undecided, null, e.Message); }
    }

    private static NotSupportedException No(Expression e) => new($"{e} is not covered.");

    private static IEnumerable<Expression> Nodes(Expression e) => e.GetChildren().SelectMany(Nodes).Prepend(e);

    private Expression Variable(int index) => Expression.Variable(_generators[index].Name);

    private int Add(Expression value, Expression derivative)
    {
        _generators.Add(new($"g_{_generators.Count}", value, derivative));
        return _generators.Count - 1;
    }

    // ---- the ring ---------------------------------------------------------------------------------------

    private List<(Expression Base, Func<Expression, int> Multiple, HashSet<Expression> Members)> Groups(IEnumerable<Expression> arguments)
    {
        var groups = new List<List<Expression>>();
        foreach (var a in arguments.Distinct())
        {
            var home = groups.FirstOrDefault(g => Rationalization.CommonArgument([.. g, a], _x) is not null);
            if (home is null)
            {
                groups.Add([a]);
            }
            else
            {
                home.Add(a);
            }
        }
        return [.. groups.Select(g => Rationalization.CommonArgument(g, _x) is var (b, m) ? (b, m, g.ToHashSet()) : throw No(g[0]))];
    }

    private RischResult? Run(Expression f)
    {
        var x = Expression.Variable(_x);
        f = Antiderivatives.Quiet(() => f.Tidy());
        _written[x] = Variable(Add(x, Expression.Constant(1)));
        foreach (var (angle, multiple, members) in Groups(Nodes(f).Where(e => Rationalization.IsTrigonometric(e) && e.DependsOn(_x)).Select(e => ((FunctionExpression)e).Argument)))
        {
            var slope = angle.Differentiate(_x).Tidy();
            int s = Add(Expression.Sin(angle), slope * Expression.Cos(angle)), c = Add(Expression.Cos(angle), -slope * Expression.Sin(angle));
            _angles.Add((s, c, angle));
            foreach (var a in members.Append(angle))
            {
                int k = a.Equals(angle) ? 1 : multiple(a);
                Expression sn = Expression.Constant(0), cs = Expression.Constant(1);
                for (int i = 0; i < Math.Abs(k); i++)
                {
                    (sn, cs) = (sn * Variable(c) + cs * Variable(s), cs * Variable(c) - sn * Variable(s));
                }

                if (k < 0)
                {
                    sn = -sn;
                }

                (_written[Expression.Sin(a)], _written[Expression.Cos(a)]) = (sn, cs);
                (_written[Expression.Function("tan", a)], _written[Expression.Function("cot", a)]) = (sn / cs, cs / sn);
                (_written[Expression.Function("sec", a)], _written[Expression.Function("csc", a)]) = (1 / cs, 1 / sn);
            }
        }
        foreach (var (theta, multiple, members) in Groups(Nodes(f).OfType<FunctionExpression>().Where(e => e.FunctionName is KnownFunctions.Exp or KnownFunctions.Sinh or KnownFunctions.Cosh or KnownFunctions.Tanh && e.DependsOn(_x)).Select(e => e.Argument)))
        {
            int g = Add(Expression.Exp(theta), theta.Differentiate(_x).Tidy() * Expression.Exp(theta));
            _exponentials.Add(g);
            foreach (var a in members.Append(theta))
            {
                var p = Expression.Pow(Variable(g), a.Equals(theta) ? 1 : multiple(a));
                _written[Expression.Exp(a)] = p;
                _written[Expression.Sinh(a)] = (p - 1 / p) / 2;
                _written[Expression.Cosh(a)] = (p + 1 / p) / 2;
                _written[Expression.Function("tanh", a)] = (p * p - 1) / (p * p + 1);
            }
        }
        // writing the integrand and the derivatives may add logarithms, inverse functions and roots
        var integrand = Write(f);
        var derivatives = new List<Expression>();
        for (int i = 0; i < _generators.Count; i++)
        {
            derivatives.Add(Write(_generators[i].Derivative));
        }

        if (_generators.Count > 7)
        {
            return null;
        }

        _ring = new MultivariatePolynomialRing([.. _generators.Select(g => g.Name)]);
        _relations = [];
        foreach (var (s, c, _) in _angles)
        {
            _relations[s] = _ring.One - _ring.Variable(c) * _ring.Variable(c);
        }

        foreach (var (y, square) in _squares)
        {
            var q = Parse(square);
            _relations[y] = q.D.IsConstant ? q.N * q.D.LeadingCoefficient.Reciprocal() : throw No(square);
        }
        _derivatives = [.. derivatives.Select(Parse)];
        return Solve(f, Parse(integrand));
    }

    private Expression Write(Expression e)
    {
        if (!e.DependsOn(_x))
        {
            return e is ConstantExpression || Nodes(e).All(n => n is ConstantExpression or BinaryExpression or NegateExpression) && e.Tidy() is ConstantExpression ? e.Tidy() : throw No(e);
        }

        if (_written.TryGetValue(e, out var known))
        {
            return known;
        }

        switch (e)
        {
            case AddExpression or SubtractExpression or MultiplyExpression or DivideExpression or NegateExpression:
                return e.WithChildren([.. e.GetChildren().Select(Write)]);
            case PowerExpression { Exponent: ConstantExpression { Value: var k } } p:
                if (k.IsInteger)
                {
                    return BigInteger.Abs(k.Numerator) <= 24 ? Expression.Pow(Write(p.Base), p.Exponent) : throw No(e);
                }

                if (k.Denominator != 2 || BigInteger.Abs(k.Numerator) > 9)
                {
                    throw No(e);
                }

                int m = (int)BigInteger.Divide(k.Numerator - (k.IsNegative ? -1 : 1), 2);                      // y^(2m ± 1)
                var root = Expression.Sqrt(p.Base);
                if (!_written.TryGetValue(root, out var y))
                {
                    var square = Write(p.Base);
                    int g = Add(root, p.Base.Differentiate(_x).Tidy() / (2 * p.Base) * root);
                    _squares[g] = square;
                    _written[root] = y = Variable(g);
                }
                var even = Expression.Pow(Write(p.Base), m);
                return k.IsNegative ? even * y / Write(p.Base) : even * y;
            case FunctionExpression { FunctionName: KnownFunctions.Sqrt } r: return Write(Expression.Pow(r.Argument, Expression.Constant(new Rational(1, 2))));
            case FunctionExpression { FunctionName: KnownFunctions.Ln or "log" or "arctan" or KnownFunctions.Atan or "arcsin" or "arccos" or KnownFunctions.Asinh or KnownFunctions.Atanh } fn when fn.GetType() == typeof(FunctionExpression):
                {
                    int g = Add(fn, fn.Differentiate(_x).Tidy());
                    return _written[fn] = Variable(g);
                }
            default: throw No(e);
        }
    }

    private Poly Reduce(Poly p)
    {
        foreach (var (g, square) in _relations.Reverse())                                                       // later roots may contain earlier generators
        {
            while (p.DegreeIn(g) >= 2)
            {
                var low = _ring.Create(p.Terms.Where(t => t.Monomial[g] < 2));
                var high = _ring.Create(p.Terms.Where(t => t.Monomial[g] >= 2).Select(t => (new Monomial([.. Enumerable.Range(0, _generators.Count).Select(i => t.Monomial[i] - (i == g ? 2 : 0))]), t.Coefficient)));
                p = low + high * square;
            }
        }

        return p;
    }

    private Fraction Of(Poly n, Poly d)
    {
        (n, d) = (Reduce(n), Reduce(d));
        if (d.IsZero)
        {
            throw new DivideByZeroException();
        }
        // a root in the denominator: multiply with the conjugate
        foreach (int y in _squares.Keys.Reverse())
        {
            if (d.DegreeIn(y) == 1)
            {
                var conjugate = _ring.Create(d.Terms.Select(t => (t.Monomial, t.Monomial[y] == 1 ? -t.Coefficient : t.Coefficient)));
                (n, d) = (Reduce(n * conjugate), Reduce(d * conjugate));
            }
        }

        if (n.IsZero)
        {
            return new(n, _ring.One);
        }

        var g = MultivariatePolynomials.Gcd(n, d);
        return g.IsConstant ? new(n, d) : new(MultivariatePolynomials.DivideExact(n, g), MultivariatePolynomials.DivideExact(d, g));
    }

    private Fraction Parse(Expression e)
    {
        Fraction Both(BinaryExpression b, Func<Fraction, Fraction, Fraction> f) => f(Parse(b.Left), Parse(b.Right));
        switch (e)
        {
            case ConstantExpression c: return new(_ring.Constant(c.Value), _ring.One);
            case VariableExpression v: return new(_ring.Variable(v.Name), _ring.One);
            case NegateExpression n: var i = Parse(n.Operand); return new(-i.N, i.D);
            case AddExpression a: return Both(a, (p, q) => Of(p.N * q.D + q.N * p.D, p.D * q.D));
            case SubtractExpression s: return Both(s, (p, q) => Of(p.N * q.D - q.N * p.D, p.D * q.D));
            case MultiplyExpression m: return Both(m, (p, q) => Of(p.N * q.N, p.D * q.D));
            case DivideExpression d: return Both(d, (p, q) => Of(p.N * q.D, p.D * q.N));
            case PowerExpression { Exponent: ConstantExpression { Value: var k } } p:
                var b = Parse(p.Base);
                int r = (int)k.Numerator;
                return r >= 0 ? Of(b.N.Power(r), b.D.Power(r)) : Of(b.D.Power(-r), b.N.Power(-r));
            default: throw No(e);
        }
    }

    // ---- the linear system ------------------------------------------------------------------------------

    private Poly Partial(Poly p, int g) => _ring.Create(p.Terms.Where(t => t.Monomial[g] > 0)
        .Select(t => (new Monomial([.. Enumerable.Range(0, _generators.Count).Select(i => t.Monomial[i] - (i == g ? 1 : 0))]), t.Coefficient * t.Monomial[g])));

    private RischResult? Solve(Expression original, Fraction f)
    {
        // the case in which the form is complete: one polynomial angle and denominators in x only
        bool complete = _generators.Count == 3 && _angles.Count == 1 && f.D.DegreeIn(1) <= 0 && f.D.DegreeIn(2) <= 0 && Polynomial.TryFrom(_angles[0].Argument, _x, out _);
        Expression rest = Expression.Constant(0);
        if (complete)
        {
            // the mean over the angle is rational and integrated on its own: mean of cos^(2m) = (2m choose m)/4^m
            var mean = _ring.Zero;
            foreach (var (monomial, coefficient) in f.N.Terms)
            {
                if (monomial[1] % 2 == 1 || monomial[2] % 2 == 1)
                {
                    continue;
                }

                var value = coefficient;
                for (int k = 1; k <= monomial[2] / 2; k++)
                {
                    value *= new Rational(2 * k - 1, 2 * k);
                }

                mean += _ring.Create([(new Monomial([monomial[0], 0, 0]), value)]);
            }
            if (!mean.IsZero)
            {
                var part = (Back(mean) / Back(f.D)).Tidy();
                if (Antiderivatives.Quiet(() => Antiderivatives.TryIntegrate(part, _x)) is not { } F)
                {
                    return null;
                }

                rest = F;
                f = Of(f.N - mean, f.D);
            }
            if (f.N.IsZero)
            {
                return null;
            }
        }

        var q = _derivatives.Aggregate(_ring.One, (l, d) => MultivariatePolynomials.Lcm(l, d.D));
        var slopes = _derivatives.Select(d => d.N * MultivariatePolynomials.DivideExact(q, d.D)).ToArray();
        Poly D(Poly p) => Reduce(Enumerable.Range(0, slopes.Length).Where(i => p.DegreeIn(i) > 0).Aggregate(_ring.Zero, (s, i) => s + Partial(p, i) * slopes[i]));   // q p'

        bool Uses(Poly p, IEnumerable<int> generators) => generators.Any(g => p.DegreeIn(g) > 0);
        var trig = _angles.SelectMany(a => new[] { a.Sine, a.Cosine }).ToList();
        var W = _ring.One;
        var logs = new List<Poly>();
        foreach (var (p, m) in Factors(f.D))
        {
            // sines, cosines and exponentials can vanish or grow to the same order as their derivatives
            bool special = Uses(p, trig) || _exponentials.Any(g => p.Equals(_ring.Variable(g)));
            W *= p.Power(special ? m : m - 1);
            logs.Add(p);
        }
        if (!complete)
        {
            logs.AddRange(Factors(q).Select(p => p.Factor));
            logs.AddRange(trig.Select(g => _ring.Variable(g)));
            logs.AddRange(_angles.SelectMany(a => new[] { _ring.One + _ring.Variable(a.Cosine), _ring.One + _ring.Variable(a.Sine) }));
        }
        else
        {
            logs.Clear();
        }

        logs = [.. logs.Where(p => !_exponentials.Any(g => p.Equals(_ring.Variable(g)))).DistinctBy(p => ExpressionText.Key(p))];

        // degrees of the numerator
        int angleDegree = trig.Count == 0 ? 0 : f.N.Terms.Max(t => trig.Sum(g => t.Monomial[g])) + (W.IsConstant ? 0 : W.Terms.Max(t => trig.Sum(g => t.Monomial[g])));
        var bounds = Enumerable.Range(0, _generators.Count).Select(g =>
        {
            int grow = f.N.DegreeIn(g) - Math.Max(f.D.DegreeIn(g), 0) + Math.Max(W.DegreeIn(g), 0);
            return _relations.ContainsKey(g) ? 1 : trig.Contains(g) ? angleDegree : _exponentials.Contains(g) ? Math.Max(grow, Math.Max(W.DegreeIn(g), 0)) : Math.Max(grow, Math.Max(W.DegreeIn(g), 0)) + 1;
        }).ToArray();
        var monomials = new List<int[]> { new int[bounds.Length] };
        for (int g = 0; g < bounds.Length; g++)
        {
            monomials = [.. monomials.SelectMany(m => Enumerable.Range(0, bounds[g] + 1).Select(k => { var c = (int[])m.Clone(); c[g] = k; return c; })).Where(m => trig.Sum(t => m[t]) <= angleDegree)];
            if (monomials.Count > MaxUnknowns)
            {
                return null;
            }
        }

        // everything over q · K with K = lcm(W², denominator of f, the arguments of the logarithms)
        var K = logs.Aggregate(MultivariatePolynomials.Lcm(W * W, f.D), MultivariatePolynomials.Lcm);
        var (outer, slope) = (MultivariatePolynomials.DivideExact(K, W * W), D(W));
        var basis = monomials.Select(m => _ring.Create([(new Monomial(m), Rational.One)])).ToList();
        var columns = basis.Select(m => Reduce((D(m) * W - m * slope) * outer)).Concat(logs.Select(p => Reduce(D(p) * MultivariatePolynomials.DivideExact(K, p)))).ToList();
        var target = Reduce(f.N * q * MultivariatePolynomials.DivideExact(K, f.D));
        var rows = new Dictionary<string, (Rational[] Row, int Index)>();
        var right = new List<Rational>();
        var matrix = new List<Rational[]>();
        Rational[] Row(Monomial m)
        {
            var key = string.Join(",", Enumerable.Range(0, bounds.Length).Select(i => m[i]));
            if (rows.TryGetValue(key, out var r))
            {
                return r.Row;
            }

            var row = new Rational[columns.Count];
            Array.Fill(row, Rational.Zero);
            rows[key] = (row, matrix.Count);
            matrix.Add(row);
            right.Add(Rational.Zero);
            return row;
        }
        for (int j = 0; j < columns.Count; j++)
        {
            foreach (var (m, c) in columns[j].Terms)
            {
                Row(m)[j] = c;
            }
        }

        foreach (var (m, c) in target.Terms)
        {
            Row(m);
            right[rows[string.Join(",", Enumerable.Range(0, bounds.Length).Select(i => m[i]))].Index] = c;
        }
        if (RischLinear.Solve(matrix, right, columns.Count) is not { } a)
        {
            return complete ? new(RischOutcome.NotElementary, null, "z' + ikθ'z = R has no rational solution z (Liouville's theorem).") : null;
        }

        var numerator = basis.Select((m, i) => m * a[i]).Aggregate(_ring.Zero, (s, m) => s + m);
        var algebraic = Of(numerator, W);
        var result = rest + Terms(algebraic);
        for (int j = 0; j < logs.Count; j++)
        {
            if (!a[basis.Count + j].IsZero)
            {
                result += a[basis.Count + j] * Expression.Ln(Expression.Abs(Back(logs[j])));
            }
        }

        result = result.Tidy();
        if (!Antiderivatives.Verify(result, original, _x))
        {
            return null;
        }

        Steps.AddFormula("Elementary antiderivative (parallel Risch method)", $"\\int {original.ToLatex()}\\,d{_x} = {result.ToLatex()} + C", "linear system");
        return new(RischOutcome.Elementary, result, "Elementary.");
    }

    private static IEnumerable<(Poly Factor, int Multiplicity)> Factors(Poly p) => p.IsConstant ? [] : MultivariatePolynomials.Factor(p).Factors.Select(f => (f.Factor, f.Multiplicity));

    private Expression Terms(Fraction f)
    {
        if (f.N.IsZero)
        {
            return Expression.Constant(0);
        }

        return f.D.IsConstant ? Back(f.N * f.D.LeadingCoefficient.Reciprocal()) : Back(f.N) / Back(f.D);
    }

    private Expression Back(Poly p) => _generators.Aggregate(p.ToExpression(), (e, g) => e.Substitute(g.Name, g.Value)).Tidy();
}
