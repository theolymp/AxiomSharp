#nullable enable

using System.Collections.Immutable;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Core.Solving;

/// <summary>
/// A word problem or engineering task as an object: equations, the knowledge around them (guards with reasons) and
/// one or several unknowns to find. The method is chosen by the kind of the equations; <see cref="Solver"/> has short forms. <see cref="Solve()"/> returns the solutions with the guards and assumptions that were used and a
/// worked solution that reads like a mathematician's ("<c>x = -3</c> violates <c>x ≥ 0</c> (lengths are non-negative)").
/// </summary>
/// <remarks>
/// <code>
/// var scope = new SymbolScope();
/// scope.Length(out var side);                         // non-negative by default
/// var area = new Problem("Square with area 9")
///     .Equation(side * side, 9)
///     .Solve();                                       // side = 3; side = -3 is discarded (lengths are non-negative)
/// </code>
/// Guards given to the problem apply to it only (they are ambient while solving); guards on a symbol belong to the
/// symbol everywhere. Strengths: <see cref="GuardStrength.Require"/> discards, <see cref="GuardStrength.Assume"/> is
/// used and reported, <see cref="GuardStrength.Expect"/> only warns.
/// </remarks>
public sealed class Problem
{
    private readonly List<Expression> _equations = [];
    private readonly List<Guard> _guards = [];
    private VariableList _unknowns = VariableList.Empty;
    private (Expression Function, bool IsMaximum)? _objective;

    /// <summary>Creates a problem with an optional title (first line of the worked solution).</summary>
    public Problem(string? title = null) => Title = title;

    /// <summary>The title.</summary>
    public string? Title { get; }

    /// <summary>The equations, each in the form $f = 0$.</summary>
    public IReadOnlyList<Expression> Equations => _equations;

    /// <summary>The guards of the problem (guards on symbols are not listed here).</summary>
    public IReadOnlyList<Guard> Guards => _guards;

    /// <summary>The unknowns set with <see cref="Find"/>; empty if not set.</summary>
    public VariableList Unknowns => _unknowns;

    /// <summary>Adds the equation $lhs = rhs$.</summary>
    public Problem Equation(Expression lhs, Expression rhs)
    {
        _equations.Add(rhs.IsZero ? lhs : lhs - rhs);
        return this;
    }

    /// <summary>Adds the equation $f = 0$.</summary>
    public Problem Equation(Expression zero)
    {
        _equations.Add(zero);
        return this;
    }

    /// <summary>
    /// Sets the unknowns to solve for: <c>Find(x)</c>, <c>Find(x, y)</c>. Default: the only symbol of the equations.
    /// All other symbols are parameters.
    /// </summary>
    public Problem Find(params VariableList unknowns)
    {
        ArgumentNullException.ThrowIfNull(unknowns);
        _unknowns = unknowns;
        return this;
    }

    /// <summary>Looks for the points at which the expression is smallest, among all points that satisfy the equations and conditions.</summary>
    public Problem Minimize(Expression objective)
    {
        ArgumentNullException.ThrowIfNull(objective);
        _objective = (objective, false);
        return this;
    }

    /// <summary>Looks for the points at which the expression is largest, among all points that satisfy the equations and conditions.</summary>
    public Problem Maximize(Expression objective)
    {
        ArgumentNullException.ThrowIfNull(objective);
        _objective = (objective, true);
        return this;
    }

    /// <summary>Adds a guard to the problem.</summary>
    public Problem Guard(Condition condition, string reason, GuardStrength strength = GuardStrength.Require)
    {
        _guards.Add(new Guard(condition, reason, strength));
        return this;
    }

    /// <summary>Adds a <see cref="GuardStrength.Require"/> guard: solutions violating it are discarded.</summary>
    public Problem Require(Condition condition, string reason = "") => Guard(condition, reason, GuardStrength.Require);

    /// <summary>Adds an <see cref="GuardStrength.Assume"/> guard: used for solving and reported.</summary>
    public Problem Assume(Condition condition, string reason = "") => Guard(condition, reason, GuardStrength.Assume);

    /// <summary>Adds an <see cref="GuardStrength.Expect"/> guard: a plausibility check that only warns.</summary>
    public Problem Expect(Condition condition, string reason = "") => Guard(condition, reason, GuardStrength.Expect);

    /// <summary>
    /// Solves the problem for its unknowns over the reals (a single unknown with the domain <see cref="Domain.Complexes"/>
    /// keeps its complex solutions). The method follows from the problem:
    /// <list type="bullet">
    /// <item>one unknown: <see cref="EquationSolver"/>; the solutions are checked against the other equations;</item>
    /// <item>several integer unknowns and linear equations: all integer solutions, with parameters if there are infinitely many;</item>
    /// <item>several unknowns: substitution, then the registered <see cref="SystemSolvers"/> (Gröbner bases);</item>
    /// <item>no equation, one unknown: the conditions are solved, the result is <see cref="ProblemSolution.Set"/>;</item>
    /// <item>no exact method applies: Newton's method, marked with <see cref="ProblemSolution.IsExact"/> = <c>false</c>.</item>
    /// <item>an objective (<see cref="Minimize"/>, <see cref="Maximize"/>): the global optimum by the registered <see cref="SystemSolvers.Optimizers"/>.</item>
    /// </list>
    /// Solutions that violate the domain or a required guard (of the problem or of a symbol) are discarded with the reason.
    /// <see cref="ProblemSolution.Status"/> tells whether the list is complete.
    /// </summary>
    /// <exception cref="InvalidOperationException">Nothing to solve, or the unknowns cannot be determined.</exception>
    public ProblemSolution Solve() => Solve(SolverOptions.Default);

    /// <summary>
    /// Solves the problem with the given <see cref="SolverOptions"/>. With <see cref="SolverOptions.RecordSteps"/> = <c>false</c>
    /// the solutions, status, discarded points, requirements and warnings are the same as with the default options;
    /// only <see cref="ProblemSolution.Steps"/> stays empty and the worked steps are not built.
    /// </summary>
    public ProblemSolution Solve(SolverOptions options) => Solve(options, CancellationToken.None);

    /// <summary>Solves the problem; <paramref name="cancellationToken"/> stops the search.</summary>
    /// <exception cref="OperationCanceledException">The token was cancelled.</exception>
    public ProblemSolution Solve(CancellationToken cancellationToken) => Solve(SolverOptions.Default, cancellationToken);

    /// <summary>
    /// Solves the problem with the given <see cref="SolverOptions"/> and stops when <paramref name="cancellationToken"/> is
    /// cancelled. A <see cref="SolverOptions.WorkLimit"/> that is reached is not an error: the result has
    /// <see cref="ProblemSolution.Limit"/> and is not complete. Methods registered from outside and custom optimizers are
    /// not interrupted while they run.
    /// </summary>
    /// <exception cref="OperationCanceledException">The token was cancelled.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The work limit is not positive.</exception>
    public ProblemSolution Solve(SolverOptions options, CancellationToken cancellationToken)
    {
        using var index = PeriodIndex.Enter([.. _equations, _objective?.Function, .. _unknowns], _guards.Select(g => g.Condition));
        var budget = WorkBudget.For(options, cancellationToken);
        Check?.Invoke(_equations, [.. _guards.Select(g => g.Condition)], _objective?.Function);
        // without a budget of its own a solve inside another one keeps counting against the outer one
        if (budget is null)
        {
            return SolveUnchecked(options.RecordSteps);
        }

        ProblemSolution? solution = null;
        WorkBudget.Run(budget, () => solution = SolveUnchecked(options.RecordSteps));
        cancellationToken.ThrowIfCancellationRequested();
        if (budget.Reached is not { } reached)
        {
            return solution!;
        }

        // a handler may have swallowed the exception: an exhausted search is never complete
        solution ??= new ProblemSolution(this, _unknowns,
            new EquationSolver.SolutionResult([], SolutionMethod.None, false, []), [], SolutionStatus.Unknown);
        return solution with { Status = solution.Points.IsEmpty ? SolutionStatus.Unknown : SolutionStatus.Partial, Limit = reached };
    }

    /// <summary>A check before solving that throws for a meaningless problem: set by the units module once a variable carries a unit.</summary>
    internal static Action<IReadOnlyList<Expression>, IReadOnlyList<Condition>, Expression?>? Check { get; set; }

    internal ProblemSolution SolveUnchecked(bool recordSteps = true)
    {
        if (_equations.Count == 0 && _guards.Count == 0 && _objective is null)
        {
            throw new InvalidOperationException("The problem has no equation, no condition and no objective.");
        }

        var symbols = _equations.SelectMany(e => e.GetSymbols()).Concat(_equations.Count == 0 || _objective is not null ? _guards.SelectMany(g => g.Condition.Symbols) : [])
            .Concat(_objective is { } goal ? goal.Function.GetSymbols() : []).Distinct().ToList();
        var unknowns = _unknowns.Count > 0 ? _unknowns
            : symbols.Count == 1 ? VariableList.Of(new VariableExpression(symbols[0]))
            : throw new InvalidOperationException("Name the unknowns with Find(x, ...): the problem contains " + symbols.Count + " symbols.");
        // unknowns that only the conditions mention, and yes-or-no unknowns, need a method that sees equations and conditions together
        bool joint = false;
        if (_equations.Count > 0 && _objective is null && unknowns.Count > 1)
        {
            joint = unknowns.Any(x => x.Domain.Equals(Domain.Binary) || !symbols.Contains(x.Symbol));
            symbols.AddRange(_guards.SelectMany(g => g.Condition.Symbols));
        }
        if (SymbolIsolation.Renaming.For(symbols.Concat(_guards.SelectMany(g => g.Condition.Symbols)), unknowns) is { } names)
        {
            return SolveRenamed(names, unknowns, recordSteps);
        }

        foreach (var x in unknowns)
        {
            if (!symbols.Contains(x.Symbol))
            {
                throw new InvalidOperationException($"The unknown {x} does not occur in the {(_objective is not null ? "problem" : _equations.Count == 0 ? "conditions" : "equations")}.");
            }
        }

        Func<ProblemSolution> body = () =>
        {
            if (Title is not null)
            {
                Steps.Add(Title);
            }

            foreach (var e in _equations)
            {
                Steps.Add("Equation", e, "given");
            }

            foreach (var x in unknowns)
            {
                foreach (var g in x.Guards)
                {
                    Steps.Add($"Knowledge about {x}: {g.Condition} ({g.Reason}) [{g.Strength}]", rule: "guard");
                }

                if (!x.Domain.IsDynamic)
                {
                    Steps.Add($"{x} ∈ {x.Domain}", rule: "domain");
                }
            }
            foreach (var g in _guards)
            {
                Steps.Add($"Problem knowledge: {g.Condition} ({g.Reason}) [{g.Strength}]", rule: "guard");
            }

            if (_objective is { } o)
            {
                return Optimize(unknowns, o.Function, o.IsMaximum);
            }

            if (_equations.Count == 0 || joint)
            {
                return SolveConditions(unknowns);
            }

            var scopes = _guards.Select(Assumptions.Push).ToList();
            try { return unknowns.Count == 1 ? SolveSingle(unknowns[0]) : SolveSeveral(unknowns); }
            finally
            {
                foreach (var s in Enumerable.Reverse(scopes))
                {
                    s.Dispose();
                }
            }
        };
        if (recordSteps)
        {
            var captured = Steps.Capture(body);
            return captured.Value with { Steps = captured.Steps };
        }
        // no derivation: the helpers find no recording and skip the step text
        ProblemSolution quiet;
        using (Steps.Suppress())
        {
            quiet = body();
        }

        return quiet with { Steps = new Derivation() };
    }

    // the methods identify variables by name: solves the problem with one symbol per name and translates the answer
    private ProblemSolution SolveRenamed(SymbolIsolation.Renaming names, VariableList unknowns, bool recordSteps)
    {
        var renamed = new Problem(Title) { _unknowns = VariableList.Of([.. unknowns.Select(names.Forward)]) };
        renamed._equations.AddRange(_equations.Select(names.Forward));
        renamed._guards.AddRange(_guards.Select(names.Forward));
        if (_objective is { } o)
        {
            renamed._objective = (names.Forward(o.Function), o.IsMaximum);
        }

        var r = names.Run(() => renamed.SolveUnchecked(recordSteps));
        return r with
        {
            Problem = this,
            Unknowns = unknowns,
            Value = r.Value is null ? null : names.Back(r.Value),
            Points = [.. r.Points.Select(Point)],
            DiscardedPoints = [.. r.DiscardedPoints.Select(d => d with { Point = Point(d.Point) })],
            Result = r.Result with
            {
                Solutions = [.. r.Result.Solutions.Select(names.Back)],
                Conditions = r.Result.Conditions?.ToImmutableDictionary(c => c.Key, c => names.Back(c.Value)),
                Requirements = [.. r.Result.Requirements.Select(q => q with { Condition = names.Back(q.Condition) })],
                SolutionRequirements = r.Result.SolutionRequirements.ToImmutableDictionary(p => names.Back(p.Key),
                    p => p.Value.Select(q => q with { Condition = names.Back(q.Condition) }).ToImmutableArray()),
                Discarded = [.. r.Result.Discarded.Select(d => d with { Solution = names.Back(d.Solution) })],
            },
        };

        SolutionPoint Point(SolutionPoint p) => new(p.Unknowns.Select(names.Back), p.Values.Select(names.Back), p.IsExact)
        {
            Parameters = p.Parameters,
            Member = p.Member is { } member ? n => Point(member(n)) : null,
        };
    }

    private ProblemSolution SolveSingle(VariableExpression unknown)
    {
        var first = new EquationSolver().Solve(_equations[0], unknown);
        var status = SystemDispatch.IsDecided(_equations[0], unknown.Name) ? SolutionStatus.Complete
            : first.Solutions.IsEmpty && first.Discarded.IsEmpty ? SolutionStatus.Unknown : SolutionStatus.Partial;
        if (first.Method == SolutionMethod.Identity)
        {
            // 0 = 0 says nothing: the other equations decide, or every value is a solution
            var rest = new Problem();
            foreach (var e in _equations.Skip(1))
            {
                rest.Equation(e);
            }

            if (rest._equations.Count > 0 && rest._equations.Any(e => e.GetSymbols().Contains(unknown.Symbol)))
            {
                return rest.SolveSingleOf(this, unknown);
            }

            return new ProblemSolution(this, VariableList.Of(unknown), first, [new SolutionPoint([unknown], [unknown])], SolutionStatus.Complete);
        }
        if (first.IsComplete)
        {
            status = SolutionStatus.Complete;
        }

        if (status != SolutionStatus.Complete && _equations.Count == 1 && Certified(unknown, first.Solutions) is { } proved)
        {
            return proved;
        }

        if (status == SolutionStatus.Unknown)
        {
            // the guards are applied by the filter for points
            var numeric = SystemDispatch.Numerically(_equations, [unknown]);
            if (!numeric.IsEmpty)
            {
                return Filter(VariableList.Of(unknown), new(numeric, SolutionStatus.Partial, SolutionMethod.NewtonIteration));
            }
        }

        var solutions = first.Solutions;
        var dropped = new List<EquationSolver.DiscardedSolution>(first.Discarded);
        if (unknown.Domain.IsDynamic || unknown.Domain.IsReal)
        {
            dropped.AddRange(solutions.Where(s => !SystemDispatch.IsReal(s, _equations[0])).Select(s => new EquationSolver.DiscardedSolution(s, "not real")));
            solutions = [.. solutions.Where(s => SystemDispatch.IsReal(s, _equations[0]))];
        }
        foreach (var other in _equations.Skip(1))
        {
            var keep = ImmutableArray.CreateBuilder<Expression>();
            foreach (var s in solutions)
            {
                bool holds;
                using (Steps.Record())
                {
                    holds = other.Substitute(unknown.Name, s).Simplify().IsZero;
                }

                if (holds)
                {
                    keep.Add(s);
                }
                else
                {
                    dropped.Add(new(s, "does not satisfy another equation of the problem"));
                }
            }
            solutions = keep.ToImmutable();
        }
        // a condition such as 0 < x < 4 leaves finitely many periods
        var requirements = first.Requirements;
        var owned = first.SolutionRequirements;
        var families = solutions.Where(IsPeriodic).ToList();
        if (families.Count > 0)
        {
            var members = families.Select(f => Members(unknown, f)).ToList();
            if (members.All(m => m is not null))
            {
                // the members of a family need what the family needs, except for the index
                for (int i = 0; i < families.Count; i++)
                {
                    foreach (var (_, value) in members[i]!)
                    {
                        owned = owned.SetItem(value, [.. first.RequirementsOf(families[i])
                            .Where(r => !r.Condition.Symbols.Any(s => s.Name == FunctionInversion.PeriodParameter))]);
                    }
                }
                solutions = [.. solutions.Where(s => !IsPeriodic(s)).Concat(members.SelectMany(m => m!).OrderBy(m => m.Number).Select(m => m.Value))];
                requirements = [.. requirements.Where(r => !r.Condition.Symbols.Any(s => s.Name == FunctionInversion.PeriodParameter))];
                foreach (var s in solutions)
                {
                    Steps.Add($"Within the conditions: {unknown} = {s}", rule: "period");
                }
            }
            requirements = [.. requirements.Where(r => r.Condition.Symbols.Count > 0 || !IsTrue(r.Condition))];
        }
        var result = first with { Solutions = solutions, Discarded = [.. dropped], Requirements = requirements, SolutionRequirements = owned };
        return new ProblemSolution(this, VariableList.Of(unknown), result,
            [.. solutions.Select(s => Periodic(unknown, s, first.IsExact))], status);
    }

    // all real roots within the conditions, by interval arithmetic; null if that proves nothing new
    private ProblemSolution? Certified(VariableExpression unknown, ImmutableArray<Expression> known)
    {
        if (!unknown.Domain.IsDynamic && !unknown.Domain.IsReal || known.Any(IsPeriodic))
        {
            return null;
        }

        var (low, high) = Limits(unknown, Conditions(unknown));
        if (low > high)
        {
            return null;
        }

        RealRootSet found;
        // the limits are rounded: take a little more, the filter applies the conditions themselves
        try { found = CertifiedRoots.Find(_equations[0], unknown, low - Tolerance, high + Tolerance); }
        catch (Exception e) when (e is NotSupportedException or ArgumentException) { return null; }
        if (!found.IsComplete && (!known.IsEmpty || found.Roots.IsEmpty))
        {
            return null;
        }

        return Filter(VariableList.Of(unknown), new(
            [.. found.Roots.Select(r => new SolutionPoint([unknown], [Known(r)], r.Exact is not null || known.Contains(Known(r))))],
            found.IsComplete ? SolutionStatus.Complete : SolutionStatus.Partial, SolutionMethod.IntervalNewton));

        // the closed form of another method, if there is one for this root
        Expression Known(RealRoot root) => root.Exact ?? known.FirstOrDefault(k => k.GetVariables().IsEmpty && SystemDispatch.IsReal(k, _equations[0])
            && Rational.Abs(k.Evaluate(40) - root.Value) < new Rational(1, System.Numerics.BigInteger.Pow(10, 28))) ?? root.ToExpression();
    }

    // x = x0 + 2k pi: one point for every integer k
    private SolutionPoint Periodic(VariableExpression unknown, Expression value, bool isExact)
    {
        string name = FunctionInversion.PeriodParameter;
        if (!IsPeriodic(value))
        {
            return new([unknown], [value], isExact);
        }

        var k = new VariableExpression(Symbol.Create(name, domain: Domain.Integers));
        return new([unknown], [value.Substitute(name, k)], isExact) { Parameters = [k] };
    }

    private bool IsPeriodic(Expression value)
        => value.GetVariables().Contains(FunctionInversion.PeriodParameter) && !_equations.Any(e => e.GetVariables().Contains(FunctionInversion.PeriodParameter));

    private const int MaxPeriods = 1000;
    private static readonly Rational Tolerance = new(1, System.Numerics.BigInteger.Pow(10, 30));

    // the members of x = a + b k that satisfy domain and conditions; null if those do not give a lower and an upper bound
    private List<(Expression Value, Rational Number)>? Members(VariableExpression unknown, Expression family)
    {
        if (family.GetVariables().Count() > 1)
        {
            return null;
        }

        var conditions = Conditions(unknown);
        if (conditions.Any(c => c.Symbols.Any(s => s != unknown.Symbol)))
        {
            return null;
        }

        var (low, high) = Limits(unknown, conditions);
        if (low is not { } from || high is not { } to)
        {
            return null;
        }

        if (from > to)
        {
            return [];
        }

        Expression At(System.Numerics.BigInteger k) => family.Substitute(FunctionInversion.PeriodParameter, Expression.Constant(new Rational(k))).Simplify();
        var start = At(0).Evaluate(40);
        var period = At(1).Evaluate(40) - start;
        if (period.IsZero)
        {
            return null;
        }

        var (one, two) = ((from - start) / period, (to - start) / period);
        var (first, last) = (Rational.Floor(one < two ? one : two), Rational.Ceiling(one < two ? two : one));
        if (last - first > MaxPeriods)
        {
            return null;
        }

        var result = new List<(Expression, Rational)>();
        for (var k = first.Numerator; k <= last.Numerator; k++)
        {
            var value = At(k);
            if (conditions.All(c => IsTrue(c.Substitute(unknown, value))))
            {
                result.Add((value, value.Evaluate(40)));
            }
        }
        return result;
    }

    private List<Condition> Conditions(VariableExpression unknown)
    {
        var conditions = Required(VariableList.Of(unknown)).ToList();
        if (!unknown.Domain.IsDynamic)
        {
            conditions.Add(unknown.Domain.ToCondition(unknown));
        }

        return conditions;
    }

    // the largest lower and the smallest upper limit stated by the conditions
    private static (Rational? Low, Rational? High) Limits(VariableExpression unknown, List<Condition> conditions)
    {
        Rational? low = null, high = null;
        foreach (var c in conditions)
        {
            Bounds(c);
        }

        return (low, high);

        void Bounds(Condition condition)
        {
            if (condition is Condition.Conjunction both) { Bounds(both.Left); Bounds(both.Right); return; }
            if (condition is not Condition.Relation r)
            {
                return;
            }

            var (bound, isLeft) = r.Left.Equals(unknown) ? (r.Right, true) : r.Right.Equals(unknown) ? (r.Left, false) : (null, false);
            if (bound is null || bound.GetSymbols().Count > 0)
            {
                return;
            }

            bool upper = r.Kind is RelationKind.Less or RelationKind.LessOrEqual, lower = r.Kind is RelationKind.Greater or RelationKind.GreaterOrEqual;
            if (!upper && !lower)
            {
                return;
            }

            var b = bound.Evaluate(40);
            if (upper == isLeft)
            {
                high = high is { } h && h < b ? h : b;
            }
            else
            {
                low = low is { } l && l > b ? l : b;
            }
        }
    }

    // a condition without variables; values that agree to 30 digits count as equal
    private static bool IsTrue(Condition condition)
    {
        switch (condition)
        {
            case Condition.Conjunction c: return IsTrue(c.Left) && IsTrue(c.Right);
            case Condition.Disjunction d: return IsTrue(d.Left) || IsTrue(d.Right);
            case Condition.Negation n: return !IsTrue(n.Operand);
            case Condition.Constant k: return k.Value;
            case Condition.Relation r:
                var difference = r.Left.Evaluate(40) - r.Right.Evaluate(40);
                int sign = Rational.Abs(difference) < Tolerance ? 0 : difference.Numerator.Sign;
                return r.Kind switch
                {
                    RelationKind.Equal => sign == 0,
                    RelationKind.NotEqual => sign != 0,
                    RelationKind.Less => sign < 0,
                    RelationKind.LessOrEqual => sign <= 0,
                    RelationKind.Greater => sign > 0,
                    _ => sign >= 0,
                };
            default: return false;
        }
    }

    private ProblemSolution SolveSingleOf(Problem original, VariableExpression unknown) => SolveSingle(unknown) with { Problem = original };

    private ProblemSolution SolveSeveral(VariableList unknowns) => Filter(unknowns,
        SystemDispatch.Solve(_equations, unknowns, Required(unknowns)));

    private List<Condition> Required(VariableList unknowns)
        => [.. unknowns.SelectMany(x => x.Guards).Concat(_guards).Where(g => g.Strength != GuardStrength.Expect).Select(g => g.Condition).Distinct()];

    // Domains and guards for points: violated ones discard, undecided ones (parameters, free unknowns) become requirements
    private ProblemSolution Filter(VariableList unknowns, SystemDispatch.Outcome outcome)
    {
        var kept = ImmutableArray.CreateBuilder<SolutionPoint>();
        var discarded = ImmutableArray.CreateBuilder<DiscardedPoint>();
        var requirements = new List<Requirement>();
        var warnings = new List<string>();
        var guards = unknowns.SelectMany(x => x.Guards).Concat(_guards).ToList();
        foreach (var p in outcome.Points)
        {
            if (p.Member is not null) { kept.Add(p); continue; }       // the method has applied domains and conditions
            var open = new List<Requirement>();
            string? why = null;
            foreach (var x in unknowns)
            {
                if (x.Domain.IsDynamic || p[x].Equals(x))
                {
                    continue;
                }

                if (p[x].GetVariables().IsEmpty ? !Contains(x.Domain, p[x], p.IsExact) : false)
                {
                    why ??= $"{x} ∈ {x.Domain}";
                }
                else if (!p[x].GetVariables().IsEmpty)
                {
                    if (Reduce(p, x.Domain.ToCondition(x)) is not Condition.Constant { Value: true } and var bounds)
                    {
                        open.Add(new(bounds, $"{x} ∈ {x.Domain}"));
                    }
                    // not expressible as a condition; the integer method gives only integers
                    if (x.Domain.IsInteger && !p[x].GetSymbols().All(s => s.Domain.IsInteger))
                    {
                        warnings.Add($"{x} = {p[x]} must be an integer");
                    }
                }
            }
            foreach (var g in guards)
            {
                string text = g.Reason.Length == 0 ? g.Condition.ToString() : $"{g.Condition} ({g.Reason})";
                var c = Reduce(p, g.Condition);
                if (g.Strength == GuardStrength.Expect)
                {
                    if (c is Condition.Constant { Value: false })
                    {
                        warnings.Add($"{p}: expected {text}");
                    }
                }
                else if (c is Condition.Constant { Value: false })
                {
                    why ??= text;
                }
                else if (c is not Condition.Constant)
                {
                    open.Add(new(c, g.Reason));
                }
            }
            foreach (var v in p.Values)
            {
                foreach (var r in v.DefinitionConditions(true))
                {
                    if (r.Condition.Simplify() is var c and not Condition.Constant { Value: true })
                    {
                        open.Add(new(c, r.Reason));
                    }
                }
            }

            if (why is null)
            {
                kept.Add(p);
                requirements.AddRange(open.Where(r => !requirements.Contains(r)));
            }
            else
            {
                discarded.Add(new(p, why));
                Steps.Add($"Discard {p}: violates {why}", rule: "domain check");
            }
        }
        foreach (var r in requirements)
        {
            Steps.Add($"Condition: {r}", rule: "domain check");
        }

        bool exact = outcome.Points.All(p => p.IsExact);
        var single = unknowns.Count == 1;
        var result = new EquationSolver.SolutionResult(single ? [.. kept.Select(p => p.Values[0])] : [], outcome.Method, exact, [])
        {
            Description = outcome.Description ?? outcome.Method.Describe(),
            Requirements = [.. requirements],
            Warnings = [.. warnings],
            Discarded = single ? [.. discarded.Select(d => new EquationSolver.DiscardedSolution(d.Point.Values[0], d.Reason))] : [],
        };
        return new ProblemSolution(this, unknowns, result, kept.ToImmutable(), outcome.Status) { DiscardedPoints = discarded.ToImmutable() };
    }

    private static Condition Reduce(SolutionPoint p, Condition condition)
    {
        using (Assumptions.Suspend())
        {
            var c = p.Substitute(condition);
            if (c is Condition.Constant || c.Symbols.Count > 0)
            {
                return c;
            }

            try { return c.Holds() ? Condition.True : Condition.False; }
            catch (Exception ex) when (ex is ArithmeticException or ArgumentException or InvalidOperationException or NotSupportedException) { return c; }
        }
    }

    private static bool Contains(Domain domain, Expression value, bool isExact)
    {
        if (value is ConstantExpression c && isExact)
        {
            return domain.Contains(c.Value);
        }

        if (isExact && domain.Set <= NumberSet.Rational)
        {
            return false;      // irrational
        }

        return (isExact || !domain.IsInteger) && domain.Range.Contains(value.Evaluate(40));
    }

    private (OptimizationOutcome Outcome, IProblemOptimizer Method)? Minimum(VariableList unknowns, Expression objective)
    {
        var conditions = Required(unknowns);
        var known = unknowns.Symbols.ToHashSet();
        if (!_equations.Append(objective).SelectMany(e => e.GetSymbols()).Concat(conditions.SelectMany(c => c.Symbols)).All(known.Contains))
        {
            return null;   // parameters
        }

        foreach (var method in SystemSolvers.Optimizers)
        {
            if (SystemDispatch.Attempt(() => method.TryMinimize(objective, _equations, conditions, unknowns)) is { } outcome)
            {
                return (outcome, method);
            }
        }

        return null;
    }

    private ProblemSolution Optimize(VariableList unknowns, Expression function, bool isMaximum)
    {
        Steps.Add(isMaximum ? "Maximise; equivalently minimise the negative" : "Minimise", function, "objective");
        if (Minimum(unknowns, isMaximum ? -function : function) is not var (outcome, method))
        {
            return new ProblemSolution(this, unknowns, new([], SolutionMethod.None, false, []), [], SolutionStatus.Unknown);
        }

        Expression? value = null;
        if (outcome.Value is { } v)
        {
            using (Steps.Suppress())
            {
                value = (isMaximum ? -v : v).Simplify();
            }
        }

        Steps.Add(outcome.Kind switch
        {
            OptimumKind.Attained => $"{(isMaximum ? "Maximum" : "Minimum")} {value} at {string.Join("; ", outcome.Points)}",
            OptimumKind.NotAttained => $"The {(isMaximum ? "upper" : "lower")} bound {value} is not attained",
            OptimumKind.Unbounded => "The objective is unbounded",
            _ => "No point satisfies the equations and conditions",
        }, value, "result");
        var result = new EquationSolver.SolutionResult(unknowns.Count == 1 ? [.. outcome.Points.Select(p => p.Values[0])] : [], method.Method, outcome.Points.All(p => p.IsExact), []) { Description = method.Name };
        return new ProblemSolution(this, unknowns, result, outcome.Points, SolutionStatus.Complete) { Optimum = outcome.Kind, Value = value };
    }

    private ProblemSolution SolveConditions(VariableList unknowns)
    {
        var required = _guards.Where(g => g.Strength != GuardStrength.Expect).Select(g => g.Condition).ToList();
        if (unknowns.Count == 1 && required.Count > 0)
        {
            var condition = required.Aggregate(Condition.And);
            try
            {
                var r = condition.Solve(unknowns[0]);
                var set = r.Solution;
                var domain = Assumptions.DomainOf(unknowns[0]);
                if (domain.IsReal && !domain.IsDynamic)
                {
                    set = set.Intersect(domain.Range);
                }

                foreach (var s in r.Steps)
                {
                    Steps.Add(s);
                }

                Steps.Add($"Solution set: {set}");
                return new ProblemSolution(this, unknowns, new([], SolutionMethod.InequalitySolver, r.IsExact, r.Steps) { Description = r.Description }, [], r.IsExact ? SolutionStatus.Complete : SolutionStatus.Partial) { Set = set };
            }
            catch (NotSupportedException) { }
        }
        if (unknowns.Count > 1 && Minimum(unknowns, Expression.Constant(0)) is var (found, method))
        {
            // any objective will do: a constant one asks for one allowed point
            if (!found.HasAllPoints && found.Points.Length > 0 && unknowns.Count <= MaxDecisions && unknowns.All(x => x.Domain.Equals(Domain.Binary)))
            {
                return AllDecisions(unknowns, found.Points[0], method);
            }

            Steps.Add(found.Points.IsEmpty ? "No point satisfies all conditions" : found.HasAllPoints ? $"The conditions hold at {found.Points.Length} point(s) only"
                : $"The conditions hold for example at {found.Points[0]}", rule: "feasibility");
            return new ProblemSolution(this, unknowns, new([], method.Method, true, []) { Description = method.Name }, found.Points, found.Points.IsEmpty || found.HasAllPoints ? SolutionStatus.Complete : SolutionStatus.Partial);
        }
        return new ProblemSolution(this, unknowns, new([], SolutionMethod.None, false, []), [], SolutionStatus.Unknown);
    }

    private const int MaxDecisions = 12, MaxPoints = 64;

    // yes-or-no unknowns only: exclude each solution and search again
    private ProblemSolution AllDecisions(VariableList unknowns, SolutionPoint first, IProblemOptimizer method)
    {
        var rest = new Problem();
        rest._equations.AddRange(_equations);
        rest._guards.AddRange(_guards);
        var points = new List<SolutionPoint> { first };
        var status = SolutionStatus.Partial;
        using (Steps.Suppress())
        {
            while (points.Count < MaxPoints)
            {
                var last = points[^1];
                rest.Require(unknowns.Select(x => x.NotEqualTo(last[x])).Aggregate(Condition.Or));
                if (rest.Minimum(unknowns, Expression.Constant(0)) is not var (next, _))
                {
                    break;
                }

                if (next.Points.IsEmpty) { status = SolutionStatus.Complete; break; }
                points.Add(next.Points[0]);
            }
        }

        foreach (var p in points)
        {
            Steps.Add($"Solution {p}", rule: "feasibility");
        }

        if (status == SolutionStatus.Complete)
        {
            Steps.Add("Without these solutions the conditions contradict each other, so there are no others", rule: "completeness");
        }

        return new ProblemSolution(this, unknowns, new([], method.Method, true, []) { Description = method.Name }, [.. points.OrderByDescending(p => string.Concat(p.Values.Select(v => ExpressionText.Key(v))), StringComparer.Ordinal)], status);
    }
}

/// <summary>The outcome of <see cref="Problem.Solve()"/>.</summary>
/// <param name="Problem">The problem.</param>
/// <param name="Unknowns">The unknowns that were solved for.</param>
/// <param name="Result">The solver result for one unknown; for several unknowns it has the method, requirements and warnings.</param>
/// <param name="Points">The solutions that satisfy everything, one value per unknown.</param>
/// <param name="Status">Whether the solutions are all solutions.</param>
public sealed record ProblemSolution(Problem Problem, VariableList Unknowns, EquationSolver.SolutionResult Result,
    ImmutableArray<SolutionPoint> Points, SolutionStatus Status)
{
    /// <summary>The worked solution.</summary>
    public Derivation Steps { get; init; } = new();

    /// <summary>The work limit that stopped the search; <c>null</c> if the search ran to its end.</summary>
    public SearchLimit? Limit { get; init; }

    /// <summary>The solution set of a problem with conditions but no equation (one unknown); otherwise <c>null</c>.</summary>
    public IntervalSet? Set { get; init; }

    /// <summary>How the search for the optimum ended; <c>null</c> without an objective or if no method applies.</summary>
    public OptimumKind? Optimum { get; init; }

    /// <summary>The minimum or maximum, or the bound that is not attained.</summary>
    public Expression? Value { get; init; }

    /// <summary>The solutions for a single unknown as plain expressions.</summary>
    /// <exception cref="InvalidOperationException">Several unknowns: use <see cref="Points"/>.</exception>
    public ImmutableArray<Expression> Solutions => Unknowns.Count == 1 ? Result.Solutions
        : throw new InvalidOperationException("The problem has several unknowns: use Points.");

    /// <summary>The method that found the solutions; <see cref="SolutionMethod.None"/> if none did.</summary>
    public SolutionMethod Method => Result.Method;

    /// <summary>The method as readable text, for example the name of a registered method.</summary>
    public string Description => Result.Description;

    /// <summary><c>false</c> if a solution is a numerical approximation.</summary>
    public bool IsExact => Result.IsExact;

    /// <summary><c>true</c> if it is proven that no real solution satisfies everything.</summary>
    public bool HasNoSolution => Status == SolutionStatus.Complete && Points.IsEmpty && Set is not { IsEmpty: false } && Optimum is (null or OptimumKind.Infeasible);

    /// <summary>Solutions for a single unknown that were found but violate the domain or a guard, each with the reason.</summary>
    public ImmutableArray<EquationSolver.DiscardedSolution> Discarded => Result.Discarded;

    /// <summary>Points that were found for several unknowns but violate a domain or a guard, each with the reason.</summary>
    public ImmutableArray<DiscardedPoint> DiscardedPoints { get; init; } = [];

    /// <summary>Conditions the solutions need (parameters or free unknowns in the solutions).</summary>
    public ImmutableArray<Requirement> Requirements => Result.Requirements;

    /// <summary>What one solution needs, see <see cref="EquationSolver.SolutionResult.RequirementsOf"/>.</summary>
    public ImmutableArray<Requirement> RequirementsOf(Expression solution) => Result.RequirementsOf(solution);

    /// <summary>Plausibility warnings from <see cref="GuardStrength.Expect"/> guards.</summary>
    public ImmutableArray<string> Warnings => Result.Warnings;

    /// <summary>The only solution for a single unknown; throws if there is not exactly one.</summary>
    public Expression Single => Solutions.Single();

    /// <summary>The only point; throws if there is not exactly one.</summary>
    public SolutionPoint Point => Points.Single();

    /// <summary>The solutions, for example <c>x = 3, y = 7; x = 7, y = 3</c>.</summary>
    public override string ToString()
        => Set is { } set ? $"{Unknowns[0]} ∈ {set}"
            : Optimum is OptimumKind.Attained ? $"{string.Join("; ", Points)} with the value {(SolutionPoint.Short(Value!) is { } d ? $"≈ {d}" : Value)}"
            : Optimum is OptimumKind.NotAttained ? $"not attained, bound {Value}"
            : Optimum is OptimumKind.Unbounded ? "unbounded"
            : Points.Length > 0 ? string.Join("; ", Points) + (Status == SolutionStatus.Partial ? " (others may exist)" : "")
            : HasNoSolution ? "no solution" : Limit is { } limit ? $"unknown ({limit})" : "no solution found";
}
