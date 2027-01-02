namespace AxiomSharp.Dynamics;

public sealed partial class IteratedMap
{
    private sealed class Collector
    {
        public SolutionStatus Status = SolutionStatus.Complete;
        public List<PeriodicOrbit> Orbits { get; } = [];
        public List<FixedSet> Sets { get; } = [];
        public List<Condition> Conditions { get; } = [];
        public Expression? Equation;
        public bool EveryPoint;

        public void Require(Expression left, RelationKind kind)
        {
            var condition = new Condition.Relation(left, kind, Proof.Zero);
            if (!Conditions.Contains(condition))
            {
                Conditions.Add(condition);
            }
        }
    }

    /// <summary>
    /// The orbits of minimal period <paramref name="period"/>, found from $f^n(x) = x$ without the points of smaller periods.
    /// </summary>
    /// <remarks>
    /// One state and rational numbers as coefficients: complete, every point is exact (a fraction, square roots or
    /// <c>RootOf</c>). One state with letters: solved for period 1 and where the reduced equation has degree at most 2.
    /// A map built from $|u|$ with rational numbers, such as the tent map $1 - 2|x|$, is affine on finitely many intervals
    /// with rational ends: on each one $f^n(x) = x$ is a linear equation, so the search is complete with fractions as points.
    /// </remarks>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="period"/> is smaller than 1.</exception>
    /// <exception cref="NotSupportedException">The degree of $f^n$ would exceed 64.</exception>
    public PeriodicOrbitSet PeriodicOrbits(int period)
    {
        var found = new Collector();
        using (Steps.Suppress())
        {
            var iterates = Iterates(period);
            if (Dimension != 1 || (!Scalar(iterates, found) && !PiecewiseAffine(period, found, iterates)))
            {
                System(iterates, found);
            }
        }

        var status = found.Status == SolutionStatus.Partial && found.Orbits.Count + found.Sets.Count == 0 ? SolutionStatus.Unknown : found.Status;
        return new PeriodicOrbitSet(period, status, [.. found.Orbits], [.. found.Sets], [.. found.Conditions], found.Equation, found.EveryPoint);
    }

    // the reduced equation of a rational map with one state; false if the map is not rational in the state
    private bool Scalar(List<Expression[]> iterates, Collector found)
    {
        var x = States[0];
        int n = iterates.Count;
        var differences = iterates.Select(f => f[0] - x).ToList();
        var frame = new Frame(differences);
        if (frame.Atoms.Any(a => a.GetVariables().Contains(x.Name)))
        {
            return false;
        }

        var variables = frame.Ring.Variables.ToList();
        int v = variables.IndexOf(x.Name);
        var numerators = new MultivariatePolynomial<Rational>[n];
        for (int d = 0; d < n; d++)
        {
            if (frame.Quotient(differences[d]) is not { } q)
            {
                return false;
            }

            numerators[d] = q.Num;
        }

        var divisors = Enumerable.Range(1, n - 1).Where(d => n % d == 0).ToList();
        var reduced = numerators[n - 1];
        if (reduced.IsZero)
        {
            found.EveryPoint = !divisors.Any(d => numerators[d - 1].IsZero);
            found.Equation = Proof.Zero;
            return true;
        }

        if (divisors.Any(d => numerators[d - 1].IsZero))
        {
            return true;
        }

        int InState(MultivariatePolynomial<Rational> p) => v < 0 || p.IsZero ? 0 : p.Terms.Max(t => t.Monomial.Exponents[v]);
        foreach (var d in divisors)
        {
            while (MultivariateGcd.Gcd(reduced, numerators[d - 1]) is { } gcd && InState(gcd) > 0
                && MultivariateGcd.DivideExact(reduced, gcd) is { } rest)
            {
                reduced = rest;
            }
        }

        // the coefficients by the power of the state, without their common factor
        int degree = InState(reduced);
        var coefficients = Enumerable.Range(0, degree + 1).Select(k => frame.Ring.Create(reduced.Terms
            .Where(t => (v < 0 ? 0 : t.Monomial.Exponents[v]) == k)
            .Select(t => (new Monomial([.. t.Monomial.Exponents.Select((e, i) => i == v ? 0 : e)]), t.Coefficient)))).ToArray();
        var content = coefficients.Where(c => !c.IsZero).Aggregate((a, b) => MultivariateGcd.Gcd(a, b) ?? frame.Ring.One);
        if (!content.IsConstant)
        {
            if (Proof.Sign(frame.Back(content)) is null)
            {
                found.Require(frame.Back(content).Simplify(), RelationKind.NotEqual);
            }

            coefficients = [.. coefficients.Select(c => c.IsZero ? c : MultivariateGcd.DivideExact(c, content)!)];
            reduced = MultivariateGcd.DivideExact(reduced, content)!;
        }

        found.Equation = frame.Back(reduced).Simplify();
        if (degree == 0)
        {
            return true;
        }

        bool numbers = frame.Atoms.Count == 0 && coefficients.All(c => c.IsConstant);
        if (numbers)
        {
            Rationals([.. coefficients.Select(c => c.IsZero ? Rational.Zero : c.LeadingCoefficient)], iterates, found);
        }
        else
        {
            // for fixed points the factor x of the equation is a root of its own
            int zeros = n == 1 ? Array.FindIndex(coefficients, c => !c.IsZero) : 0;
            var rest = coefficients[zeros..];
            if (rest.Length > 3)
            {
                if (n == 1)
                {
                    return false;
                }

                found.Status = SolutionStatus.Partial;
                return true;
            }

            if (zeros > 0)
            {
                Add([Point(Proof.Zero)], [], iterates, found, null);
            }

            if (rest.Length > 1)
            {
                Quadratic(rest, frame, iterates, found);
            }
        }

        return true;
    }

    private const int Digits = 60;

    // beyond this degree the factorisation over Q is neither complete nor fast
    private const int MaxFactorDegree = 16;

    private void Rationals(Rational[] coefficients, List<Expression[]> iterates, Collector found)
    {
        if (coefficients.Length - 1 > MaxFactorDegree)
        {
            found.Status = SolutionStatus.Partial;
            return;
        }

        var roots = RealRoots(coefficients, out bool complete);
        if (!complete)
        {
            found.Status = SolutionStatus.Partial;
        }

        if (roots.Count == 0)
        {
            return;
        }

        // the map permutes the roots: an approximation of the image selects one of them
        var separation = Rational.One;
        for (int i = 1; i < roots.Count; i++)
        {
            separation = Rational.Min(separation, roots[i].Approximation - roots[i - 1].Approximation);
        }

        var done = new bool[roots.Count];
        for (int start = 0; start < roots.Count; start++)
        {
            if (done[start])
            {
                continue;
            }

            var indices = new List<int> { start };
            done[start] = true;
            while (indices.Count < iterates.Count)
            {
                var at = new Dictionary<string, Rational> { [States[0].Name] = roots[indices[^1]].Approximation };
                var image = Exact(_next[0], at);
                int next = Enumerable.Range(0, roots.Count).MinBy(i => Rational.Abs(roots[i].Approximation - image));
                if (done[next] || Rational.Abs(roots[next].Approximation - image) * 4 > separation)
                {
                    found.Status = SolutionStatus.Partial;
                    break;
                }

                done[next] = true;
                indices.Add(next);
            }

            if (indices.Count == iterates.Count)
            {
                Add([.. indices.Select(i => Point(roots[i].Value))], [], iterates, found, roots[start].Factor);
            }
        }
    }

    private ImmutableDictionary<VariableExpression, Expression> Point(Expression value)
        => ImmutableDictionary<VariableExpression, Expression>.Empty.Add(States[0], value);

    // the real roots of a square-free or not square-free polynomial with rational coefficients, ascending
    internal static List<(Expression Value, Rational Approximation, Polynomial<Rational> Factor)> RealRoots(IReadOnlyList<Rational> coefficients, out bool complete)
    {
        complete = true;
        var result = new List<(Expression, Rational, Polynomial<Rational>)>();
        var context = EvaluationContext.Empty.WithDigits(Digits);
        foreach (var factor in PolynomialRoots.Factor(coefficients).Factors)
        {
            complete &= factor.IsIrreducible;
            var real = PolynomialRoots.RootsOfFactor(factor, context).Where(z => z.IsReal).OrderBy(z => z.Real).ToList();
            for (int k = 0; k < real.Count; k++)
            {
                var value = real[k].IsExact ? Proof.Tidy(real[k].Value) : new RootOfExpression(factor.Factor.Coefficients, k);
                result.Add((value, real[k].Real, factor.Factor));
            }
        }

        result.Sort((a, b) => a.Item2.CompareTo(b.Item2));
        return result;
    }

    // a x^2 + b x + c with letters; a monomial square is taken out of the discriminant
    private void Quadratic(MultivariatePolynomial<Rational>[] coefficients, Frame frame, List<Expression[]> iterates, Collector found)
    {
        var x = States[0];
        var ring = frame.Ring;
        if (coefficients[^1].LeadingCoefficient.Numerator.Sign < 0)
        {
            coefficients = [.. coefficients.Select(c => -c)];
        }

        var lead = frame.Back(coefficients[^1]).Simplify();
        if (Proof.Sign(lead) is null)
        {
            found.Require(lead, RelationKind.NotEqual);
        }

        // the orbits found here divide by the leading coefficient
        var conditions = new List<Condition>();
        if (Proof.Sign(lead) is null)
        {
            conditions.Add(new Condition.Relation(lead, RelationKind.NotEqual, Proof.Zero));
        }

        var values = new List<Expression>();
        Expression? radicand = null;
        if (coefficients.Length == 2)
        {
            values.Add(Proof.Normal(-frame.Back(coefficients[0]) / lead));
        }
        else
        {
            var (c, b, a) = (coefficients[0], coefficients[1], coefficients[2]);
            var discriminant = b * b - ring.Constant(4) * a * c;
            if (discriminant.IsZero)
            {
                // for n > 1 a double root is a point of a smaller period
                if (iterates.Count == 1)
                {
                    Add([Point(Proof.Normal(-frame.Back(b) / (Expression.Constant(new Rational(2)) * lead)))], conditions, iterates, found, null);
                }

                return;
            }

            var lowest = Enumerable.Range(0, ring.Variables.Count).Select(i => discriminant.Terms.Min(t => t.Monomial.Exponents[i]) / 2).ToArray();
            var outside = ring.Create([(new Monomial([.. lowest]), Rational.One)]);
            var rest = MultivariateGcd.DivideExact(discriminant, outside * outside)!;
            var two = Expression.Constant(new Rational(2));
            var centre = Proof.Normal(-frame.Back(b) / (two * lead));
            var scale = Proof.Normal(frame.Back(outside) / (two * lead));
            Expression root;
            if (FixedPointSearch.SquareRoot(rest, ring) is { } square)
            {
                root = frame.Back(square);
            }
            else
            {
                radicand = frame.Back(rest).Simplify();
                var sign = Proof.Sign(radicand);
                if (sign < 0)
                {
                    return;
                }

                root = Proof.Tidy(Fn.Sqrt(radicand));
                if (sign is null)
                {
                    conditions.Add(new Condition.Relation(radicand, RelationKind.GreaterOrEqual, Proof.Zero));
                }
            }

            var offset = (scale * root).Simplify();
            values.Add((centre - offset).Simplify());
            values.Add((centre + offset).Simplify());
        }

        // the minimal period: f^d(p) != p, taken together for the whole orbit
        foreach (var d in Enumerable.Range(1, iterates.Count - 1).Where(d => iterates.Count % d == 0))
        {
            var product = values.Select(p => Compose(iterates[d - 1][0] - x, [p])).Aggregate((a, b) => a * b);
            var norm = Proof.Normal(product);
            var normFrame = new Frame(norm);
            if (normFrame.Quotient(norm) is { } q)
            {
                norm = normFrame.Back(q.Num).Simplify();
            }

            if (Proof.IsZero(norm))
            {
                return;
            }

            if (Proof.Sign(norm) is null)
            {
                // the discriminant itself: then "at least 0" becomes "greater than 0"
                int weak = radicand is not null && Proof.Normal(norm / radicand) is ConstantExpression
                    ? conditions.FindIndex(c => c is Condition.Relation { Kind: RelationKind.GreaterOrEqual })
                    : -1;
                if (weak >= 0)
                {
                    conditions[weak] = new Condition.Relation(radicand!, RelationKind.Greater, Proof.Zero);
                }
                else
                {
                    conditions.Add(new Condition.Relation(norm, RelationKind.NotEqual, Proof.Zero));
                }
            }
        }

        if (values.Count != iterates.Count)
        {
            // one root and period n > 1 cannot be an orbit
            if (values.Count == 1 && iterates.Count > 1)
            {
                return;
            }

            if (values.Count < iterates.Count)
            {
                found.Status = SolutionStatus.Partial;
                return;
            }

            // two roots for period 1: two orbits
            foreach (var value in values)
            {
                Add([Point(value)], conditions, iterates, found, null);
            }

            return;
        }

        Add([.. values.Select(Point)], conditions, iterates, found, null);
    }

    // checks that the map is defined along the orbit, then classifies
    private void Add(ImmutableArray<ImmutableDictionary<VariableExpression, Expression>> points, IEnumerable<Condition> given,
        List<Expression[]> iterates, Collector found, Polynomial<Rational>? factor)
    {
        var conditions = given.ToList();
        foreach (var point in points)
        {
            var at = new FixedPointSearch.Found(point, [], [], [], [], true);
            if (_shifted.Defined(at) is not { } defined)
            {
                return;
            }

            conditions.AddRange(defined);
        }

        var orbit = new PeriodicOrbit(points, [.. conditions.Distinct()]);
        Classify(orbit, iterates, factor);
        found.Orbits.Add(orbit);
    }

    // several states, or maps that are not rational: the equations f^n(x) = x
    private void System(List<Expression[]> iterates, Collector found)
    {
        int n = iterates.Count;
        var divisors = Enumerable.Range(1, n - 1).Where(d => n % d == 0).ToList();
        bool Identity(int d) => iterates[d - 1].Select((f, i) => f - States[i]).All(Proof.IsZero);
        if (Identity(n))
        {
            found.EveryPoint = !divisors.Any(Identity);
            return;
        }

        if (divisors.Any(Identity))
        {
            return;
        }

        if (n > 1 && Dimension == 1)
        {
            found.Status = SolutionStatus.Partial;
            return;
        }

        var search = new FixedPointSearch();
        search.Run(iterates[n - 1].Select((f, i) => f - States[i]), States);
        found.Status = search.Status;
        foreach (var condition in search.Excluded.Distinct())
        {
            found.Conditions.Add(condition);
        }

        foreach (var result in search.Results)
        {
            if (result.Parameters.Count > 0 || !result.IsExact)
            {
                found.Status = SolutionStatus.Partial;
                continue;
            }

            if (result.Equations.Count > 0 || result.Free.Count > 0)
            {
                if (n == 1 && _shifted.Defined(result) is { } defined)
                {
                    found.Sets.Add(new FixedSet(result.Values, result.Free, result.Equations, defined));
                }
                else if (n > 1)
                {
                    found.Status = SolutionStatus.Partial;
                }

                continue;
            }

            Orbit(result, iterates, found);
        }
    }

    // follows a solution of f^n(x) = x and checks its minimal period
    private void Orbit(FixedPointSearch.Found solution, List<Expression[]> iterates, Collector found)
    {
        int n = iterates.Count;
        var points = new List<ImmutableDictionary<VariableExpression, Expression>> { solution.Values };
        var conditions = solution.Conditions.ToList();
        bool Same(IImmutableDictionary<VariableExpression, Expression> a, IImmutableDictionary<VariableExpression, Expression> b)
            => States.All(x => Proof.IsZero(a[x] - b[x]));

        if (found.Orbits.Any(o => o.Points.Any(p => Same(p, solution.Values))))
        {
            return;
        }

        // step by step: the search clears denominators, so a solution or an image of it may be a pole
        bool Defined(IImmutableDictionary<VariableExpression, Expression> p)
            => _shifted.Defined(new FixedPointSearch.Found(p.ToImmutableDictionary(), [], [], [], [], true)) is not null;

        for (int k = 1; k < n; k++)
        {
            if (!Defined(points[^1]))
            {
                return;
            }

            var next = States.Select((x, i) => (x, value: Proof.Tidy(Proof.Normal(DynamicalSystem.At(_next[i], points[^1])))))
                .ToImmutableDictionary(p => p.x, p => p.value);
            points.Add(next);
        }

        if (!Defined(points[^1]))
        {
            return;
        }

        foreach (var x in States)
        {
            if (!Proof.IsZero(DynamicalSystem.At(iterates[n - 1][IndexOf(x)], solution.Values) - solution.Values[x]))
            {
                found.Status = SolutionStatus.Partial;
                return;
            }
        }

        foreach (var d in Enumerable.Range(1, n - 1).Where(d => n % d == 0))
        {
            var differences = States.Select(x => Proof.Normal(points[d][x] - points[0][x])).Where(e => !Proof.IsZero(e)).ToList();
            if (differences.Count == 0)
            {
                return;
            }

            if (!differences.Any(e => Proof.Sign(e) is 1 or -1))
            {
                conditions.Add(new Condition.Relation(differences[0], RelationKind.NotEqual, Proof.Zero));
            }
        }

        Add([.. points], conditions, iterates, found, null);
    }

    private void Classify(PeriodicOrbit orbit, List<Expression[]> iterates, Polynomial<Rational>? factor)
    {
        if (!orbit.Points.All(p => _next.All(f => _shifted.SmoothAt(f, p))))
        {
            orbit.Reason = "the map is not known to be differentiable along the orbit";
            return;
        }

        int m = Dimension;
        Expression[,]? product = null;
        var derivative = new Expression[m, m];
        for (int r = 0; r < m; r++)
        {
            for (int c = 0; c < m; c++)
            {
                derivative[r, c] = Proof.Normal(_next[r].Differentiate(States[c]));
            }
        }

        foreach (var point in orbit.Points)
        {
            var j = new Expression[m, m];
            for (int r = 0; r < m; r++)
            {
                for (int c = 0; c < m; c++)
                {
                    j[r, c] = DynamicalSystem.At(derivative[r, c], point).Simplify();
                }
            }

            if (product is null)
            {
                product = j;
                continue;
            }

            var next = new Expression[m, m];
            for (int r = 0; r < m; r++)
            {
                for (int c = 0; c < m; c++)
                {
                    next[r, c] = Enumerable.Range(0, m).Select(i => j[r, i] * product[i, c]).Aggregate((a, b) => a + b).Simplify();
                }
            }

            product = next;
        }

        var matrix = new Expression[m, m];
        for (int r = 0; r < m; r++)
        {
            for (int c = 0; c < m; c++)
            {
                matrix[r, c] = Proof.Normal(product![r, c]);
            }
        }

        if (m == 1 && factor is not null && Reduced(iterates, factor) is { } rational)
        {
            matrix[0, 0] = Expression.Constant(rational);
        }

        orbit.Jacobian = new Matrix<Expression>(matrix);
        if (m == 1)
        {
            One(orbit, matrix[0, 0]);
        }
        else if (m == 2)
        {
            Two(orbit, matrix);
        }
        else
        {
            orbit.Reason = "more than two states are not classified";
        }
    }

    // the multiplier if it is the same rational number at all roots of the factor
    private Rational? Reduced(List<Expression[]> iterates, Polynomial<Rational> factor)
    {
        var x = States[0];
        var derivative = Proof.Normal(iterates[^1][0].Differentiate(x));
        var frame = new Frame(derivative);
        if (frame.Atoms.Count > 0 || frame.Quotient(derivative) is not { } q)
        {
            return null;
        }

        Polynomial<Rational> Univariate(MultivariatePolynomial<Rational> p)
        {
            var c = new Rational[p.IsZero ? 1 : p.Terms.Max(t => t.Monomial.Exponents.Sum()) + 1];
            Array.Fill(c, Rational.Zero);
            foreach (var t in p.Terms)
            {
                c[t.Monomial.Exponents.Sum()] = t.Coefficient;
            }

            return Polynomial.Of(c) % factor;
        }

        var (num, den) = (Univariate(q.Num), Univariate(q.Den));
        if (den.IsZero)
        {
            return null;
        }

        if (num.IsZero)
        {
            return Rational.Zero;
        }

        var ratio = num.LeadingCoefficient / den.LeadingCoefficient;
        var difference = num - (Polynomial.Of([ratio]) * den);
        return difference.IsZero ? ratio : null;
    }

    private static void One(PeriodicOrbit orbit, Expression multiplier)
    {
        orbit.Multiplier = multiplier;
        orbit.Multipliers = [new Eigenvalue(multiplier, Proof.Zero)];
        var one = Expression.Constant(Rational.One);
        var (below, above) = (one - multiplier, one + multiplier);
        if (Proof.IsZero(below) || Proof.IsZero(above))
        {
            (orbit.Stability, orbit.Reason) = (FixedPointStability.Undecided,
                $"the multiplier is {(Proof.IsZero(below) ? "1" : "-1")}: linearisation does not decide");
            return;
        }

        var (low, high) = (Proof.Sign(below), Proof.Sign(above));
        (orbit.Stability, orbit.Reason) = (low, high) switch
        {
            (1, 1) => (FixedPointStability.AsymptoticallyStable, "the multiplier has modulus smaller than 1"),
            (-1, _) or (_, -1) => (FixedPointStability.Unstable, "the multiplier has modulus larger than 1"),
            _ when Proof.Sign(multiplier * multiplier - one) == 1 => (FixedPointStability.Unstable, "the multiplier has modulus larger than 1"),
            _ => (FixedPointStability.Undecided, $"it is not known whether the multiplier {multiplier} has modulus smaller than 1"),
        };
    }

    // Jury: both eigenvalues lie inside the unit circle iff p(1) > 0, p(-1) > 0 and det < 1 for p(s) = s^2 - tr s + det
    private static void Two(PeriodicOrbit orbit, Expression[,] j)
    {
        var trace = Proof.Normal(j[0, 0] + j[1, 1]);
        var det = Proof.Normal(j[0, 0] * j[1, 1] - j[0, 1] * j[1, 0]);
        var discriminant = Proof.Normal(trace * trace - Expression.Constant(new Rational(4)) * det);
        var half = Expression.Constant(new Rational(1, 2));
        var sign = Proof.Sign(discriminant);
        if (sign >= 0)
        {
            var root = Proof.Tidy(Fn.Sqrt(discriminant).Simplify());
            orbit.Multipliers = [new((half * (trace - root)).Simplify(), Proof.Zero), new((half * (trace + root)).Simplify(), Proof.Zero)];
        }
        else if (sign < 0)
        {
            var real = Proof.Normal(half * trace);
            var imaginary = (half * Proof.Tidy(Fn.Sqrt(Proof.Normal(-discriminant)).Simplify())).Simplify();
            orbit.Multipliers = [new(real, (-imaginary).Simplify()), new(real, imaginary)];
        }

        var one = Expression.Constant(Rational.One);
        var (plus, minus, size) = (Proof.Sign(one - trace + det), Proof.Sign(one + trace + det), Proof.Sign(one - det));
        if (plus == 1 && minus == 1 && size == 1)
        {
            (orbit.Stability, orbit.Reason) = (FixedPointStability.AsymptoticallyStable, "both multipliers have modulus smaller than 1 (Jury)");
        }
        else if (plus == -1 || minus == -1 || size == -1 || Proof.Sign(one + det) == -1)
        {
            (orbit.Stability, orbit.Reason) = (FixedPointStability.Unstable, "a multiplier has modulus larger than 1 (Jury)");
        }
        else
        {
            orbit.Reason = $"not decided: trace {trace}, determinant {det}";
        }
    }
}
