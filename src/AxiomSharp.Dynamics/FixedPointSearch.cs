namespace AxiomSharp.Dynamics;

// All real solutions of "every rate vanishes" by equivalent steps (factors, common factors, linear elimination, zeros of
// sine and cosine); what remains goes to the general solver, whose status is passed on.
internal sealed class FixedPointSearch
{
    private const int MaxBranches = 200;
    private const int MaxLinear = 5;

    private int _branches;

    public SolutionStatus Status { get; private set; } = SolutionStatus.Complete;

    public List<Found> Results { get; } = [];

    internal sealed record Found(
        ImmutableDictionary<VariableExpression, Expression> Values,
        ImmutableList<Condition> Conditions,
        ImmutableList<VariableExpression> Parameters,
        ImmutableList<Expression> Equations,
        ImmutableList<VariableExpression> Free,
        bool IsExact);

    public void Run(IEnumerable<Expression> rates, IReadOnlyList<VariableExpression> states)
    {
        List<Expression> equations = [.. rates];
        _taken = [.. equations.SelectMany(e => e.GetVariables()), .. states.Select(x => x.Name)];
        Solve(equations, [.. states], new Found(ImmutableDictionary<VariableExpression, Expression>.Empty, [], [], [], [], true));
    }

    private HashSet<string> _taken = [];

    // k, k_2, ... without the names of the system
    private string ParameterName(int index)
    {
        for (int i = 1; ; i++)
        {
            var name = i == 1 ? "k" : $"k_{i}";
            if (!_taken.Contains(name) && index-- == 0)
            {
                return name;
            }
        }
    }

    private void Incomplete() => Status = SolutionStatus.Partial;

    private static bool Uses(Expression e, VariableExpression x) => e.GetVariables().Contains(x.Name);

    private static Condition NonZero(Expression e) => new Condition.Relation(e, RelationKind.NotEqual, Proof.Zero);

    private void Solve(List<Expression> equations, List<VariableExpression> unknowns, Found state)
    {
        if (++_branches > MaxBranches)
        {
            Incomplete();
            return;
        }

        var frame = new Frame(equations);
        var open = new List<(Expression E, MultivariatePolynomial<Rational>? P)>();
        foreach (var f in equations)
        {
            var q = frame.Quotient(f);
            var g = q is { } r ? frame.Back(r.Num).Simplify() : f.Simplify();
            if (g is ConstantExpression { Value.IsZero: true })
            {
                continue;
            }

            if (unknowns.Any(x => Uses(g, x)))
            {
                open.Add((g, q?.Num));
                continue;
            }

            // no unknown left: contradiction, generically or provably
            var sign = Proof.Sign(g);
            if (sign == 0)
            {
                continue;
            }

            if (sign is null)
            {
                if (g.GetVariables().Count > 0 && frame.Atoms.Count == 0)
                {
                    // the branch is empty unless the letters make this vanish
                    state = state with { Conditions = state.Conditions.Add(NonZero(g)) };
                    _excluded.Add(NonZero(g));
                }
                else
                {
                    Incomplete();
                }
            }

            return;
        }

        if (open.Count == 0)
        {
            Results.Add(state with { Free = [.. unknowns] });
            return;
        }

        if (Combine(open, unknowns, frame, state) || Factors(open, unknowns, frame, state) || CommonFactor(open, unknowns, frame, state) || Linear(open, unknowns, frame, state)
            || Eliminate(open, unknowns, frame, state) || Quadratic(open, unknowns, frame, state) || Waves(open, unknowns, state))
        {
            return;
        }

        var occurring = unknowns.Where(x => open.Any(f => Uses(f.E, x))).ToList();
        var free = unknowns.Except(occurring).ToList();
        if (open.Count < occurring.Count)
        {
            // fewer equations than unknowns: the fixed points form a set, described by its equations
            Results.Add(state with { Equations = [.. open.Select(f => f.E)], Free = [.. unknowns] });
            return;
        }

        General([.. open.Select(f => f.E)], occurring, free, state);
    }

    // conditions under which whole branches are empty
    private readonly List<Condition> _excluded = [];

    public IReadOnlyList<Condition> Excluded => _excluded;

    private static List<Expression> Replace(List<(Expression E, MultivariatePolynomial<Rational>? P)> open, int i, Expression by)
        => [.. open.Select((f, j) => j == i ? by : f.E)];

    // f + c g = 0 and g = 0 are equivalent to f = 0 and g = 0: use it where a rational c lowers the degree in the unknowns
    private bool Combine(List<(Expression E, MultivariatePolynomial<Rational>? P)> open, List<VariableExpression> unknowns, Frame frame, Found state)
    {
        var variables = frame.Ring.Variables.ToList();
        var indices = unknowns.Select(x => variables.IndexOf(x.Name)).Where(v => v >= 0).ToArray();
        var hidden = frame.Atoms.Select((a, i) => (a, v: variables.IndexOf(frame.AtomName(i))))
            .Where(t => unknowns.Any(x => Uses(t.a, x))).Select(t => t.v).ToArray();
        int Degree(MultivariatePolynomial<Rational> p)
            => p.Terms.Max(t => indices.Sum(v => t.Monomial.Exponents[v]) + 1000 * hidden.Sum(v => t.Monomial.Exponents[v]));

        for (int i = 0; i < open.Count; i++)
        {
            for (int j = 0; j < open.Count; j++)
            {
                if (i == j || open[i].P is not { } a || open[j].P is not { } b || a.Terms.Count == 0 || b.Terms.Count == 0)
                {
                    continue;
                }

                foreach (var (monomial, coefficient) in b.Terms)
                {
                    var match = a.Terms.Where(t => t.Monomial.Exponents.SequenceEqual(monomial.Exponents)).ToList();
                    if (match.Count == 0)
                    {
                        continue;
                    }

                    var q = a - frame.Ring.Constant(match[0].Coefficient / coefficient) * b;
                    if (q.IsZero || (q.Terms.Count <= a.Terms.Count && Degree(q) < Degree(a)))
                    {
                        Solve(Replace(open, i, frame.Back(q).Simplify()), unknowns, state);
                        return true;
                    }
                }
            }
        }

        return false;
    }

    // dividing by d: the list is complete only where d does not vanish
    private Found Divide(Found state, Expression d, Frame frame)
    {
        if (Proof.Sign(d) is not null)
        {
            return state;
        }

        // c a^2 b != 0 means a != 0 and b != 0
        var parts = new List<Expression> { d };
        if (frame.Quotient(d) is { } q && q.Den.IsConstant && q.Num.Terms.Count == 1)
        {
            parts = [.. q.Num.Terms.First().Monomial.Exponents.Select((e, v) => (e, v)).Where(t => t.e > 0)
                .Select(t => frame.Back(frame.Ring.Variable(t.v))).Where(f => Proof.Sign(f) is null)];
        }

        foreach (var part in parts)
        {
            var condition = NonZero(part);
            _excluded.Add(condition);
            if (!state.Conditions.Contains(condition))
            {
                state = state with { Conditions = state.Conditions.Add(condition) };
            }
        }

        return state;
    }

    // A u^2 + B u + C = 0 with a discriminant that is a square: two linear factors, no root of a square
    private bool Quadratic(List<(Expression E, MultivariatePolynomial<Rational>? P)> open, List<VariableExpression> unknowns, Frame frame, Found state)
    {
        var variables = frame.Ring.Variables.ToList();
        for (int i = 0; i < open.Count; i++)
        {
            foreach (var u in unknowns)
            {
                int v = variables.IndexOf(u.Name);
                if (v < 0 || open[i].P is not { } p || p.Terms.Count == 0 || frame.Atoms.Count > 0 || p.Terms.Max(t => t.Monomial.Exponents[v]) != 2)
                {
                    continue;
                }

                MultivariatePolynomial<Rational> Part(int degree) => frame.Ring.Create(p.Terms.Where(t => t.Monomial.Exponents[v] == degree)
                    .Select(t => (new Monomial([.. t.Monomial.Exponents.Select((e, k) => k == v ? 0 : e)]), t.Coefficient)));
                var (a, b, c) = (Part(2), Part(1), Part(0));
                var (lead, linear) = (frame.Back(a).Simplify(), frame.Back(b).Simplify());
                if (unknowns.Any(x => Uses(lead, x) || Uses(linear, x) || Uses(frame.Back(c), x))
                    || SquareRoot(b * b - frame.Ring.Constant(4) * a * c, frame.Ring) is not { } root || Proof.Sign(lead) is 0)
                {
                    continue;
                }

                var next = Divide(state, lead, frame);
                var others = open.Where((_, k) => k != i).Select(f => f.E).ToList();
                foreach (var sign in root.IsZero ? [1] : new[] { -1, 1 })
                {
                    var numerator = sign > 0 ? root - b : -root - b;
                    var value = Proof.Normal(frame.Back(numerator) / (Expression.Constant(new Rational(2)) * lead));
                    Solve([.. others.Select(f => f.Substitute(u.Name, value))], [.. unknowns.Where(x => x.Symbol != u.Symbol)], Assign(next, u, value));
                }

                return true;
            }
        }

        return false;
    }

    // the polynomial whose square is p, term by term in lexicographic order; null if p is no square
    internal static MultivariatePolynomial<Rational>? SquareRoot(MultivariatePolynomial<Rational> p, MultivariatePolynomialRing ring)
    {
        var order = Comparer<IEnumerable<int>>.Create((x, y) => x.Zip(y, (s, t) => s.CompareTo(t)).FirstOrDefault(c => c != 0));
        var root = ring.Zero;
        var rest = p;
        for (int step = 0; !rest.IsZero; step++)
        {
            if (step > p.Terms.Count + 8)
            {
                return null;
            }

            var (monomial, coefficient) = rest.Terms.MaxBy(t => (IEnumerable<int>)t.Monomial.Exponents, order);
            MultivariatePolynomial<Rational> term;
            if (root.IsZero)
            {
                if (coefficient.Numerator.Sign < 0 || monomial.Exponents.Any(e => e % 2 != 0)
                    || Exact(coefficient.Numerator) is not { } n || Exact(coefficient.Denominator) is not { } d)
                {
                    return null;
                }

                term = ring.Create([(new Monomial([.. monomial.Exponents.Select(e => e / 2)]), new Rational(n, d))]);
            }
            else
            {
                var (head, first) = root.Terms.MaxBy(t => (IEnumerable<int>)t.Monomial.Exponents, order);
                var exponents = monomial.Exponents.Select((e, k) => e - head.Exponents[k]).ToArray();
                if (exponents.Any(e => e < 0))
                {
                    return null;
                }

                term = ring.Create([(new Monomial([.. exponents]), coefficient / (first * 2))]);
            }

            rest -= term * (root + root + term);
            root += term;
        }

        return root;

        static BigInteger? Exact(BigInteger n)
        {
            if (n < 2)
            {
                return n;
            }

            var x = (BigInteger)1 << (int)((n.GetBitLength() / 2) + 1);
            while ((x + (n / x)) / 2 is var y && y < x)
            {
                x = y;
            }

            return x * x == n ? x : null;
        }
    }

    // f g = 0 is f = 0 or g = 0
    private bool Factors(List<(Expression E, MultivariatePolynomial<Rational>? P)> open, List<VariableExpression> unknowns, Frame frame, Found state)
    {
        for (int i = 0; i < open.Count; i++)
        {
            if (open[i].P is not { } p || p.Terms.Count == 0)
            {
                continue;
            }

            var lowest = Enumerable.Range(0, frame.Ring.Variables.Count).Select(v => p.Terms.Min(t => t.Monomial.Exponents[v])).ToArray();
            if (lowest.All(e => e == 0))
            {
                continue;
            }

            var rest = frame.Ring.Create(p.Terms.Select(t => (new Monomial([.. t.Monomial.Exponents.Select((e, v) => e - lowest[v])]), t.Coefficient)));
            var factors = lowest.Select((e, v) => (e, v)).Where(t => t.e > 0).Select(t => frame.Back(frame.Ring.Variable(t.v))).ToList();
            if (!rest.IsConstant)
            {
                factors.Add(frame.Back(rest).Simplify());
            }

            // a single factor that is the equation itself leads nowhere
            if (factors.Count == 1 && rest.IsConstant && lowest.Sum() == 1)
            {
                continue;
            }

            foreach (var g in factors)
            {
                Solve(Replace(open, i, g), unknowns, state);
            }

            return true;
        }

        return false;
    }

    private bool CommonFactor(List<(Expression E, MultivariatePolynomial<Rational>? P)> open, List<VariableExpression> unknowns, Frame frame, Found state)
    {
        for (int i = 0; i < open.Count; i++)
        {
            for (int j = i + 1; j < open.Count; j++)
            {
                if (open[i].P is not { } a || open[j].P is not { } b || MultivariateGcd.Gcd(a, b) is not { IsConstant: false } gcd
                    || frame.Back(gcd) is var g && !unknowns.Any(x => Uses(g, x))
                    || MultivariateGcd.DivideExact(a, gcd) is not { } first || MultivariateGcd.DivideExact(b, gcd) is not { } second)
                {
                    continue;
                }

                var others = open.Where((_, k) => k != i && k != j).Select(f => f.E).ToList();
                if (first.IsConstant && second.IsConstant)
                {
                    Solve([.. others, open[i].E], unknowns, state);
                    return true;
                }

                Solve([.. others, frame.Back(gcd).Simplify()], unknowns, state);
                Solve([.. others, frame.Back(first).Simplify(), frame.Back(second).Simplify()], unknowns, state);
                return true;
            }
        }

        return false;
    }

    // the coefficient of x in p, if p has degree 1 in x and the coefficient contains no unknown
    private static MultivariatePolynomial<Rational>? Coefficient(MultivariatePolynomial<Rational> p, VariableExpression x, Frame frame,
        List<VariableExpression> unknowns)
    {
        int v = frame.Ring.Variables.ToList().IndexOf(x.Name);
        if (v < 0 || frame.Atoms.Any(a => Uses(a, x)) || p.Terms.Count == 0 || p.Terms.Max(t => t.Monomial.Exponents[v]) != 1)
        {
            return null;
        }

        var a = frame.Ring.Create(p.Terms.Where(t => t.Monomial.Exponents[v] == 1)
            .Select(t => (new Monomial([.. t.Monomial.Exponents.Select((e, k) => k == v ? 0 : e)]), t.Coefficient)));
        var back = frame.Back(a);
        return unknowns.Any(u => Uses(back, u)) ? null : a;
    }

    // as many linear equations as unknowns: Cramer's rule
    private bool Linear(List<(Expression E, MultivariatePolynomial<Rational>? P)> open, List<VariableExpression> unknowns, Frame frame, Found state)
    {
        int n = unknowns.Count;
        if (n < 2 || n > MaxLinear || open.Count != n || open.Any(f => f.P is null) || frame.Atoms.Any(a => unknowns.Any(x => Uses(a, x))))
        {
            return false;
        }

        var indices = unknowns.Select(x => frame.Ring.Variables.ToList().IndexOf(x.Name)).ToArray();
        if (indices.Any(v => v < 0) || open.Any(f => f.P!.Terms.Any(t => indices.Sum(v => t.Monomial.Exponents[v]) > 1)))
        {
            return false;
        }

        var matrix = new MultivariatePolynomial<Rational>[n, n];
        var right = new MultivariatePolynomial<Rational>[n];
        for (int i = 0; i < n; i++)
        {
            var p = open[i].P!;
            MultivariatePolynomial<Rational> Part(int v) => frame.Ring.Create(p.Terms
                .Where(t => v < 0 ? indices.All(k => t.Monomial.Exponents[k] == 0) : t.Monomial.Exponents[v] == 1)
                .Select(t => (new Monomial([.. t.Monomial.Exponents.Select((e, k) => k == v ? 0 : e)]), t.Coefficient)));
            for (int j = 0; j < n; j++)
            {
                matrix[i, j] = Part(indices[j]);
            }

            right[i] = -Part(-1);
        }

        var det = Determinant(matrix, frame.Ring);
        if (det.IsZero)
        {
            return false;
        }

        var d = frame.Back(det).Simplify();
        var sign = Proof.Sign(d);
        if (sign is 0 || (sign is null && frame.Atoms.Count > 0))
        {
            return false;
        }

        var next = Divide(state, d, frame);
        for (int j = 0; j < n; j++)
        {
            var column = (MultivariatePolynomial<Rational>[,])matrix.Clone();
            for (int i = 0; i < n; i++)
            {
                column[i, j] = right[i];
            }

            next = Assign(next, unknowns[j], Proof.Normal(frame.Back(Determinant(column, frame.Ring)) / d));
        }

        Results.Add(next);
        return true;
    }

    private static MultivariatePolynomial<Rational> Determinant(MultivariatePolynomial<Rational>[,] m, MultivariatePolynomialRing ring)
    {
        int n = m.GetLength(0);
        MultivariatePolynomial<Rational> Minor(int row, int columns)
        {
            if (row == n)
            {
                return ring.One;
            }

            var sum = ring.Zero;
            bool negative = false;
            for (int j = 0; j < n; j++)
            {
                if ((columns & (1 << j)) == 0)
                {
                    continue;
                }

                if (!m[row, j].IsZero)
                {
                    var term = m[row, j] * Minor(row + 1, columns & ~(1 << j));
                    sum = negative ? sum - term : sum + term;
                }

                negative = !negative;
            }

            return sum;
        }

        return Minor(0, (1 << n) - 1);
    }

    private static Found Assign(Found state, VariableExpression x, Expression value)
    {
        var values = state.Values.ToDictionary(p => p.Key, p => p.Value);
        foreach (var (key, old) in values.ToList())
        {
            if (Uses(old, x))
            {
                values[key] = Proof.Normal(old.Substitute(x.Name, value));
            }
        }

        values[x] = value;
        return state with { Values = values.ToImmutableDictionary() };
    }

    // a u + r = 0 with a free of unknowns: u = -r / a
    private bool Eliminate(List<(Expression E, MultivariatePolynomial<Rational>? P)> open, List<VariableExpression> unknowns, Frame frame, Found state)
    {
        var choices = from i in Enumerable.Range(0, open.Count)
                      where open[i].P is not null
                      from x in unknowns
                      let a = Coefficient(open[i].P!, x, frame, unknowns)
                      where a is not null
                      orderby a.IsConstant ? 0 : 1, unknowns.Count(u => Uses(open[i].E, u))
                      select (i, x, a);
        foreach (var (i, x, a) in choices)
        {
            var leading = frame.Back(a).Simplify();
            var sign = Proof.Sign(leading);
            if (sign is 0 || (sign is null && frame.Atoms.Count > 0))
            {
                continue;
            }

            var p = open[i].P!;
            var rest = p - a * frame.Ring.Variable(x.Name);
            var value = Proof.Normal(-frame.Back(rest) / leading);
            var next = Divide(state, leading, frame);
            var others = open.Where((_, k) => k != i).Select(f => f.E.Substitute(x.Name, value)).ToList();
            Solve(others, [.. unknowns.Where(u => u.Symbol != x.Symbol)], Assign(next, x, value));
            return true;
        }

        return false;
    }

    // sin(q u) = 0, cos(q u) = 0, tan(q u) = 0 and exp(...) = 0: every solution is known
    private bool Waves(List<(Expression E, MultivariatePolynomial<Rational>? P)> open, List<VariableExpression> unknowns, Found state)
    {
        for (int i = 0; i < open.Count; i++)
        {
            var e = open[i].E;
            while (true)
            {
                if (e is NegateExpression n)
                {
                    e = n.Operand;
                }
                else if (e is MultiplyExpression { Left: ConstantExpression { Value.IsZero: false } } l)
                {
                    e = l.Right;
                }
                else if (e is MultiplyExpression { Right: ConstantExpression { Value.IsZero: false } } r)
                {
                    e = r.Left;
                }
                else
                {
                    break;
                }
            }

            if (e is not FunctionExpression f)
            {
                continue;
            }

            if (f.FunctionName == "exp")
            {
                return true;
            }

            var used = unknowns.Where(x => Uses(f.Argument, x)).ToList();
            if (f.FunctionName is not ("sin" or "cos" or "tan") || used is not [var u]
                || f.Argument.GetVariables().Count != 1
                || Proof.Normal(f.Argument / u) is not ConstantExpression { Value.IsZero: false, Value: var q })
            {
                continue;
            }

            var k = new VariableExpression(Symbol.Create(ParameterName(state.Parameters.Count), domain: AxiomSharp.Core.Expressions.Domain.Integers));
            Expression half = f.FunctionName == "cos" ? Expression.Constant(new Rational(1, 2)) : Proof.Zero;
            var multiple = f.FunctionName == "cos" ? k + half : (Expression)k;
            var value = (Expression.Constant(q.Reciprocal()) * multiple * Expression.Pi).Simplify();
            var others = open.Where((_, j) => j != i).Select(g => g.E.Substitute(u.Name, value)).ToList();
            var next = Assign(state, u, value);
            Solve(others, [.. unknowns.Where(x => x.Symbol != u.Symbol)], next with { Parameters = next.Parameters.Add(k) });
            return true;
        }

        return false;
    }

    private void General(List<Expression> equations, List<VariableExpression> unknowns, List<VariableExpression> free, Found state)
    {
        var problem = new Problem();
        foreach (var f in equations)
        {
            problem.Equation(f);
        }

        ProblemSolution solution;
        try
        {
            using (Steps.Suppress())
            {
                solution = problem.Find(VariableList.Of([.. unknowns])).Solve(new SolverOptions { RecordSteps = false });
            }
        }
        catch (Exception x) when (x is NotSupportedException or ArithmeticException or ArgumentException or InvalidOperationException)
        {
            Status = SolutionStatus.Partial;
            return;
        }

        if (solution.Status != SolutionStatus.Complete)
        {
            Incomplete();
        }

        foreach (var point in solution.Points)
        {
            var next = state;
            foreach (var x in unknowns)
            {
                var value = point.IsExact ? Proof.Tidy(point[x]) : point[x];
                if (value.Equals(x))
                {
                    free = [.. free, x];
                }
                else
                {
                    next = Assign(next, x, value);
                }
            }

            var conditions = next.Conditions;
            foreach (var r in solution.Result.Requirements)
            {
                conditions = conditions.Add(r.Condition);
            }

            foreach (var radicand in Radicands(unknowns.Where(next.Values.ContainsKey).Select(x => next.Values[x])).Distinct().ToList())
            {
                if (Proof.Sign(radicand) is null)
                {
                    conditions = conditions.Add(new Condition.Relation(radicand, RelationKind.GreaterOrEqual, Proof.Zero));
                }
                else if (Proof.Sign(radicand) < 0)
                {
                    Incomplete();
                    conditions = null!;
                    break;
                }
            }

            if (conditions is null)
            {
                continue;
            }

            Results.Add(next with
            {
                Conditions = conditions,
                Parameters = next.Parameters.AddRange(point.Parameters),
                Free = [.. free],
                IsExact = next.IsExact && point.IsExact,
            });
        }
    }

    // arguments of even roots of letters: the value is real only if they are not negative
    private static IEnumerable<Expression> Radicands(IEnumerable<Expression> values)
    {
        var queue = new Stack<Expression>(values);
        while (queue.TryPop(out var e))
        {
            if (e is PowerExpression { Exponent: ConstantExpression { Value: var k } } p && !k.IsInteger && k.Denominator.IsEven
                && p.Base.GetVariables().Count > 0)
            {
                yield return p.Base;
            }

            if (e is FunctionExpression { FunctionName: "sqrt" } f && f.Argument.GetVariables().Count > 0)
            {
                yield return f.Argument;
            }

            foreach (var child in e.GetChildren())
            {
                queue.Push(child);
            }
        }
    }
}
