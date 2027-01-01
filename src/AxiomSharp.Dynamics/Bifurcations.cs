namespace AxiomSharp.Dynamics;

public sealed partial class DynamicalSystem
{
    private const int MaxBifurcationDimension = 6;

    /// <summary>
    /// The fold, transcritical, pitchfork and Hopf bifurcations of the fixed points in <paramref name="parameter"/>: the
    /// fixed point equations are solved together with $\det J = 0$ and, for two states, with $\operatorname{tr} J = 0$, with
    /// the parameter as an unknown; every solution is checked for its non-degeneracy and transversality conditions.
    /// Other parameters stay letters.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Only local bifurcations of fixed points are found; fixed points that leave to infinity, bifurcations of periodic orbits
    /// and homoclinic orbits are not. Hopf bifurcations are found for two states only.
    /// </para>
    /// </remarks>
    /// <exception cref="ArgumentException">The letter is not a parameter of the system.</exception>
    /// <exception cref="NotSupportedException">The system has more than six states.</exception>
    public BifurcationSet Bifurcations(VariableExpression parameter) => Bifurcations(parameter, SolverOptions.Default);

    /// <summary>
    /// The bifurcations with a <see cref="SolverOptions.WorkLimit"/> and cancellation. A reached limit ends the search for
    /// critical points: <see cref="BifurcationSet.Gaps"/> names it and the status is not <see cref="SolutionStatus.Complete"/>.
    /// </summary>
    /// <exception cref="ArgumentException">The letter is not a parameter of the system.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The work limit is not positive.</exception>
    /// <exception cref="NotSupportedException">The system has more than six states.</exception>
    /// <exception cref="OperationCanceledException">The token was cancelled.</exception>
    public BifurcationSet Bifurcations(VariableExpression parameter, SolverOptions options, CancellationToken cancellationToken = default)
    {
        var budget = WorkBudget.For(options, cancellationToken);
        ArgumentNullException.ThrowIfNull(parameter);
        var r = Parameters.FirstOrDefault(p => p.Symbol == parameter.Symbol)
            ?? throw new ArgumentException($"{parameter} is not a parameter of the system.", nameof(parameter));
        if (Dimension > MaxBifurcationDimension)
        {
            throw new NotSupportedException($"Bifurcations are analysed for at most {MaxBifurcationDimension} states.");
        }

        var candidates = new List<Bifurcation>();
        var conditions = new List<Condition>();
        var gaps = new List<string>();
        using (Steps.Suppress())
        {
            var jacobian = Jacobian;
            var entries = new Expression[Dimension, Dimension];
            for (int i = 0; i < Dimension; i++)
            {
                for (int j = 0; j < Dimension; j++)
                {
                    entries[i, j] = jacobian[i, j];
                }
            }

            Search(CriticalEigenvalues.Zero, Proof.Normal(FixedPoint.Laplace(entries)), r, budget, candidates, conditions, gaps);
            if (Dimension == 2)
            {
                Search(CriticalEigenvalues.ImaginaryPair, Proof.Normal(entries[0, 0] + entries[1, 1]), r, budget, candidates, conditions, gaps);
            }
            else if (Dimension > 2)
            {
                gaps.Add("Hopf bifurcations with three or more states are not supported: they need a centre manifold reduction");
            }
        }

        cancellationToken.ThrowIfCancellationRequested();
        if (budget?.Reached is { } reached)
        {
            gaps.Add($"Not all critical points were searched: {reached}");
        }

        var status = gaps.Count == 0 ? SolutionStatus.Complete
            : candidates.Count > 0 ? SolutionStatus.Partial : SolutionStatus.Unknown;
        return new BifurcationSet(status, [.. candidates], [.. conditions.Distinct()], [.. gaps.Distinct()]);
    }

    // the solutions of "every rate and the critical expression vanish" in the states and the parameter
    private void Search(CriticalEigenvalues critical, Expression extra, VariableExpression r, WorkBudget? budget,
        List<Bifurcation> candidates, List<Condition> conditions, List<string> gaps)
    {
        var search = new FixedPointSearch();
        WorkBudget.Run(budget, () => search.Run([.. _rates, extra], [.. States, r]));
        conditions.AddRange(search.Excluded);
        if (search.Status != SolutionStatus.Complete)
        {
            gaps.Add("the critical fixed points are not all found in closed form");
        }

        foreach (var found in search.Results)
        {
            // the search clears denominators: what lies outside the domain is no fixed point and nothing is inserted there
            if (Defined(found) is not { } defined)
            {
                continue;
            }

            if (found.Equations.Count > 0 || found.Free.Count > 0 || found.Parameters.Count > 0 || !found.IsExact
                || !found.Values.ContainsKey(r))
            {
                // a vanishing trace for every parameter value is no crossing of the imaginary axis
                if (critical == CriticalEigenvalues.ImaginaryPair && !found.Values.ContainsKey(r)
                    && Proof.IsZero(At(extra, found.Values)))
                {
                    continue;
                }

                gaps.Add("there are critical fixed points that are not isolated or not exact");
                continue;
            }

            var value = found.Values[r];
            if (value.GetVariables().Overlaps(States.Select(s => s.Name).Append(r.Name)))
            {
                gaps.Add("there are critical fixed points that are not isolated or not exact");
                continue;
            }

            var signs = _rates.Append(extra).Select(f => At(f, found.Values)).Select(f => Proof.IsZero(f) ? 0 : Proof.Sign(f)).ToList();
            if (signs.Any(s => s is 1 or -1))
            {
                continue;
            }

            if (signs.Any(s => s is null))
            {
                gaps.Add($"it is not proved that {r} = {value} gives a critical fixed point");
                continue;
            }

            if (Restrict(r, value, defined) is not { } restricted)
            {
                continue;
            }

            var point = found.Values.Remove(r);
            if (candidates.Any(c => c.Critical == critical && Proof.IsZero(c.Value - value) && point.All(p => Proof.IsZero(c[p.Key] - p.Value))))
            {
                continue;
            }

            var candidate = new Bifurcation(critical, value, point, restricted);
            var values = found.Values;
            if (!_rates.All(f => SmoothInAll(f, values, r)))
            {
                candidate.Reason = "the right-hand sides are not known to be differentiable there";
                candidates.Add(candidate);
            }
            else if (critical == CriticalEigenvalues.Zero ? ZeroEigenvalue(candidate, values, r) : ImaginaryPair(candidate, values, r))
            {
                candidates.Add(candidate);
            }
        }
    }

    // the value must lie in the domain of the parameter
    private static ImmutableArray<Condition>? Restrict(VariableExpression r, Expression value, ImmutableArray<Condition> conditions)
    {
        int wanted = Assumptions.IsPositive(r) ? 1 : Assumptions.IsNegative(r) ? -1 : 0;
        if (wanted == 0)
        {
            return conditions;
        }

        return Proof.Sign(value) is { } sign
            ? sign == wanted ? conditions : null
            : [.. conditions, new Condition.Relation(value, wanted > 0 ? RelationKind.Greater : RelationKind.Less, Proof.Zero)];
    }

    // differentiable in the states and in the parameter
    private bool SmoothInAll(Expression f, IImmutableDictionary<VariableExpression, Expression> values, VariableExpression r)
        => Proof.Domain(f) is { } parts && parts.All(p =>
        {
            bool varies = p.Part.GetVariables().Overlaps(States.Select(x => x.Name).Append(r.Name));
            return Proof.Sign(At(p.Part, values)) switch
            {
                1 => true,
                -1 => p.Kind is DomainKind.NonZero or DomainKind.Kink,
                0 => false,
                _ => p.Kind is DomainKind.NonZero or DomainKind.Positive || !varies,
            };
        });

    private static int? Decide(Expression e) => Proof.IsZero(e) ? 0 : Proof.Sign(e);

    private static Expression Value(Expression e, IImmutableDictionary<VariableExpression, Expression> values)
        => Proof.Normal(At(e, values));

    private static Expression Sum(IEnumerable<Expression> terms)
        => Proof.Normal(terms.Aggregate(Proof.Zero, (a, b) => a + b));

    private static Expression Dot(Expression[] a, Expression[] b) => Sum(a.Select((x, i) => x * b[i]));

    // sum over j, k of d^2 f / dx_j dx_k u_j v_k, for every rate
    private Expression[] Second(IImmutableDictionary<VariableExpression, Expression> values, Expression[] u, Expression[] v)
        => [.. _rates.Select(f => Sum(States.SelectMany((x, j) =>
        {
            var first = Derivative(f, x);
            return States.Select((y, k) => Value(Derivative(first, y), values) * u[j] * v[k]).ToList();
        })))];

    private Expression[] Third(IImmutableDictionary<VariableExpression, Expression> values, Expression[] v)
        => [.. _rates.Select(f =>
        {
            Expression Along(Expression g) => Sum(States.Select((x, j) => Derivative(g, x) * v[j]));

            // v is constant: differentiate symbolically, then insert the point
            return Value(Along(Along(Along(f))), values);
        })];

    // fills in the candidate; always listed
    private bool ZeroEigenvalue(Bifurcation candidate, IImmutableDictionary<VariableExpression, Expression> values, VariableExpression r)
    {
        int n = Dimension;
        var general = Jacobian;
        var j = new Expression[n, n];
        for (int a = 0; a < n; a++)
        {
            for (int b = 0; b < n; b++)
            {
                j[a, b] = Value(general[a, b], values);
            }
        }

        // the adjugate of a matrix of rank n - 1 is the product of the right and the left null vector
        var adjugate = new Expression[n, n];
        for (int a = 0; a < n; a++)
        {
            for (int b = 0; b < n; b++)
            {
                var minor = FixedPoint.Laplace(Without(j, b, a));
                adjugate[a, b] = Proof.Normal((a + b) % 2 == 0 ? minor : -minor);
            }
        }

        var trace = Sum(Enumerable.Range(0, n).Select(i => adjugate[i, i]));
        var simple = Decide(trace);
        int k = Enumerable.Range(0, n).FirstOrDefault(i => Decide(adjugate[i, i]) is 1 or -1, -1);
        if (simple == 0)
        {
            return Conclude(candidate, FlowVerdict.Fails, "the eigenvalue 0 is not simple");
        }

        if (simple is null || k < 0)
        {
            return Conclude(candidate, FlowVerdict.Undecided, "it is not decided whether the eigenvalue 0 is simple");
        }

        Expression[] v = [.. Enumerable.Range(0, n).Select(i => Proof.Normal(adjugate[i, k] / adjugate[k, k]))];
        Expression[] w = [.. Enumerable.Range(0, n).Select(i => Proof.Normal(adjugate[k, i] / trace))];
        Expression[] fr = [.. _rates.Select(f => Value(Derivative(f, r), values))];
        var drift = Dot(w, fr);
        var quadratic = Dot(w, Second(values, v, v));
        var (first, second) = (Decide(drift), Decide(quadratic));
        if (first is null || second is null)
        {
            return Conclude(candidate, FlowVerdict.Undecided, $"the sign of {(first is null ? drift : quadratic)} is not known");
        }

        candidate.Coefficient = quadratic;
        if (first != 0)
        {
            candidate.Transversality = drift;
            if (second == 0)
            {
                return Conclude(candidate, FlowVerdict.Fails, "the parameter unfolds the point, but the quadratic term vanishes: no fold");
            }

            candidate.Side = first * second < 0 ? BifurcationSide.Above : BifurcationSide.Below;
            return Conclude(candidate, FlowVerdict.Holds, "simple eigenvalue 0, transversal, quadratic term not 0", BifurcationKind.Fold);
        }

        // J h = -F_r has solutions; h_k = 0 picks one, the results do not depend on the choice
        var h = Solve(j, fr, k);
        var mixedMatrix = _rates.Select(f => States.Select(x => Value(Derivative(Derivative(f, x), r), values)).ToArray()).ToArray();
        Expression[] MixedTimes(Expression[] u) => [.. mixedMatrix.Select(row => Dot(row, u))];
        var mixed = Dot(w, [.. MixedTimes(v).Zip(Second(values, h, v), (a, b) => a + b)]);
        if (second != 0)
        {
            Expression[] frr = [.. _rates.Select(f => Value(Derivative(Derivative(f, r), r), values))];
            Expression[] two = [.. MixedTimes(h).Select(e => Expression.Constant(new Rational(2)) * e)];
            var parameterSquare = Dot(w, [.. frr.Zip(two, (a, b) => a + b).Zip(Second(values, h, h), (a, b) => a + b)]);
            var discriminant = Proof.Normal(mixed * mixed - quadratic * parameterSquare);
            candidate.Transversality = discriminant;
            return Decide(discriminant) switch
            {
                1 => Conclude(candidate, FlowVerdict.Holds, "simple eigenvalue 0, two branches cross", BifurcationKind.Transcritical),
                -1 => Conclude(candidate, FlowVerdict.Fails, "the point is isolated: no branches of fixed points cross"),
                0 => Conclude(candidate, FlowVerdict.Fails, "the branches of fixed points do not cross transversally"),
                _ => Conclude(candidate, FlowVerdict.Undecided, $"the sign of {discriminant} is not known"),
            };
        }

        var z = Solve(j, Second(values, v, v), k);
        Expression[] third = [.. Third(values, v).Zip(Second(values, v, z), (a, b) => a + Expression.Constant(new Rational(3)) * b)];
        var cubic = Dot(w, third);
        candidate.Transversality = mixed;
        candidate.Coefficient = cubic;
        var (slope, sign) = (Decide(mixed), Decide(cubic));
        if (slope == 0)
        {
            return Conclude(candidate, FlowVerdict.Fails, "the eigenvalue does not cross 0 transversally");
        }

        if (sign == 0)
        {
            return Conclude(candidate, FlowVerdict.Fails, "the quadratic and the cubic term vanish: no generic pitchfork");
        }

        if (slope is null || sign is null)
        {
            return Conclude(candidate, FlowVerdict.Undecided, $"the sign of {(slope is null ? mixed : cubic)} is not known");
        }

        candidate.Criticality = sign < 0 ? Dynamics.Criticality.Supercritical : Dynamics.Criticality.Subcritical;
        candidate.Side = slope * sign < 0 ? BifurcationSide.Above : BifurcationSide.Below;
        return Conclude(candidate, FlowVerdict.Holds, "simple eigenvalue 0, transversal, no quadratic term, cubic term not 0",
            BifurcationKind.Pitchfork);
    }

    // false if the point is no candidate: a determinant that is not positive excludes an imaginary pair
    private bool ImaginaryPair(Bifurcation candidate, IImmutableDictionary<VariableExpression, Expression> values, VariableExpression r)
    {
        var (x, y) = (States[0], States[1]);
        var (p, q) = (_rates[0], _rates[1]);
        var a = Value(Derivative(p, x), values);
        var b = Value(Derivative(p, y), values);
        var c = Value(Derivative(q, x), values);
        var d = Value(Derivative(q, y), values);
        var det = Proof.Normal(a * d - b * c);
        switch (Decide(det))
        {
            case 0 or -1: return false;
            case null: return Conclude(candidate, FlowVerdict.Undecided, $"the sign of the determinant {det} is not known");
        }

        candidate.Frequency = Proof.Tidy(Proof.Normal(Fn.Sqrt(det)));

        // along the branch of fixed points J (x', y') = -F_r; the real part of the pair is half the trace
        Expression[] fr = [Value(Derivative(p, r), values), Value(Derivative(q, r), values)];
        Expression[] speed = [Proof.Normal((b * fr[1] - d * fr[0]) / det), Proof.Normal((c * fr[0] - a * fr[1]) / det)];
        var trace = Proof.Normal(Derivative(p, x) + Derivative(q, y));
        var alpha = Proof.Normal(Expression.Constant(new Rational(1, 2))
            * (Value(Derivative(trace, r), values) + Value(Derivative(trace, x), values) * speed[0]
                + Value(Derivative(trace, y), values) * speed[1]));
        candidate.Transversality = alpha;

        // b c < -a^2 gives b != 0, so u = dx, s = -(a dx + b dy) are coordinates with u' = s + f, s' = -det u + g
        if (Decide(b) is not (1 or -1))
        {
            return Conclude(candidate, FlowVerdict.Undecided, $"the sign of {b} is not known");
        }

        var lyapunov = Lyapunov(values, a, b, det);
        candidate.Coefficient = lyapunov;
        var (crossing, sign) = (Decide(alpha), Decide(lyapunov));
        if (crossing == 0)
        {
            return Conclude(candidate, FlowVerdict.Fails, "the pair does not cross the imaginary axis transversally");
        }

        if (sign == 0)
        {
            return Conclude(candidate, FlowVerdict.Undecided, "the first Lyapunov coefficient vanishes: higher terms decide, no generic Hopf");
        }

        if (crossing is null || sign is null)
        {
            return Conclude(candidate, FlowVerdict.Undecided, $"the sign of {(crossing is null ? alpha : lyapunov)} is not known");
        }

        candidate.Criticality = sign < 0 ? Dynamics.Criticality.Supercritical : Dynamics.Criticality.Subcritical;
        candidate.Side = crossing * sign < 0 ? BifurcationSide.Above : BifurcationSide.Below;
        return Conclude(candidate, FlowVerdict.Holds, "determinant positive, trace 0, transversal, Lyapunov coefficient not 0",
            BifurcationKind.Hopf);
    }

    // The coefficient a of r' = a r^3 for u' = -w v + f, v' = w u + g with s = w v, written so that only D = w^2 occurs:
    // 16 a = f_uuu + D f_uss + G_uus + D G_sss + f_us (f_uu + D f_ss) + D f_ss G_ss - (G_us (G_uu + D G_ss) + f_uu G_uu) / D,
    // where u' = -s + f and s' = D u + G.
    private Expression Lyapunov(IImmutableDictionary<VariableExpression, Expression> values, Expression a, Expression b, Expression det)
    {
        var (x, y) = (States[0], States[1]);
        var (p, q) = (_rates[0], _rates[1]);

        // d/du at fixed s and d/ds at fixed u, for x = x0 + u, y = y0 - (a u + s) / b
        Expression Du(Expression e) => Derivative(e, x) - a / b * Derivative(e, y);
        Expression Ds(Expression e) => -1 / b * Derivative(e, y);
        Expression At0(Expression e) => Value(e, values);

        var f = p;
        var g = -(a * p + b * q);
        var (fu, fs, gu, gs) = (Proof.Normal(Du(f)), Proof.Normal(Ds(f)), Proof.Normal(Du(g)), Proof.Normal(Ds(g)));
        var (fuu, fus, fss) = (Proof.Normal(Du(fu)), Proof.Normal(Ds(fu)), Proof.Normal(Ds(fs)));
        var (guu, gus, gss) = (Proof.Normal(Du(gu)), Proof.Normal(Ds(gu)), Proof.Normal(Ds(gs)));
        var (fuuu, fuss, guus, gsss) = (At0(Du(fuu)), At0(Du(fss)), At0(Ds(guu)), At0(Ds(gss)));
        var (huu, hus, hss, kuu, kus, kss) = (At0(fuu), At0(fus), At0(fss), At0(guu), At0(gus), At0(gss));
        var sum = fuuu + det * fuss + guus + det * gsss + hus * (huu + det * hss) + det * hss * kss
            - (kus * (kuu + det * kss) + huu * kuu) / det;
        return Proof.Normal(sum / Expression.Constant(new Rational(16)));
    }

    private static bool Conclude(Bifurcation candidate, FlowVerdict verdict, string reason, BifurcationKind kind = BifurcationKind.Undecided)
    {
        (candidate.Verdict, candidate.Reason, candidate.Kind) = (verdict, reason, kind);
        return true;
    }

    private static Expression[,] Without(Expression[,] m, int row, int column)
    {
        int n = m.GetLength(0) - 1;
        var result = new Expression[n, n];
        for (int r = 0; r < n; r++)
        {
            for (int c = 0; c < n; c++)
            {
                result[r, c] = m[r < row ? r : r + 1, c < column ? c : c + 1];
            }
        }

        return result;
    }

    // a solution of J h = -right with h_k = 0, where J without row and column k is regular
    private static Expression[] Solve(Expression[,] j, Expression[] right, int k)
    {
        var minor = Without(j, k, k);
        int n = minor.GetLength(0);
        var det = FixedPoint.Laplace(minor);
        var h = new Expression[n + 1];
        h[k] = Proof.Zero;
        for (int c = 0; c < n; c++)
        {
            var replaced = (Expression[,])minor.Clone();
            for (int r = 0; r < n; r++)
            {
                replaced[r, c] = -right[r < k ? r : r + 1];
            }

            h[c < k ? c : c + 1] = Proof.Normal(FixedPoint.Laplace(replaced) / det);
        }

        return h;
    }
}
