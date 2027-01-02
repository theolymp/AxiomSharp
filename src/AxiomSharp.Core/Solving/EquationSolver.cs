using System.Collections.Immutable;
using System.Threading;
using System.Threading.Tasks;
using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Core.Solving;

/// <summary>
/// Advanced equation solving system with backtracking and transformation rules
/// </summary>
public partial class EquationSolver
{
    private readonly Dictionary<string, ISolutionMethod> _solutionMethods;

    /// <summary>
    /// Creates a solver with the default solution methods.
    /// </summary>
    public EquationSolver()
    {
        _solutionMethods = InitializeSolutionMethods();
    }

    /// <summary>
    /// Result of equation solving
    /// </summary>
    /// <param name="Solutions">The solutions as expressions; empty if none was found</param>
    /// <param name="Method">The method that produced them; <see cref="SolutionMethod.None"/> if none was found</param>
    /// <param name="IsExact"><c>true</c> if the solutions are exact, <c>false</c> if numerical</param>
    /// <param name="TransformationSteps">Descriptions of the steps taken</param>
    /// <param name="Conditions">Optional conditions under which the solutions are valid</param>
    public partial record SolutionResult(
        ImmutableArray<Expression> Solutions,
        SolutionMethod Method,
        bool IsExact,
        ImmutableArray<string> TransformationSteps,
        ImmutableDictionary<string, Expression>? Conditions = null
    )
    {
        private readonly string? _description;

        /// <summary>
        /// The integers that number the members of periodic solutions, such as $k$ in $\frac\pi4 + k\pi$: each stands for
        /// every integer that meets the <see cref="Requirements"/>. The letter is $k$, or another one if the equation
        /// uses $k$ itself. Empty for finitely many solutions.
        /// </summary>
        public ImmutableArray<VariableExpression> Parameters =>
        [
            .. (Conditions ?? ImmutableDictionary<string, Expression>.Empty)
                .Where(c => c.Value is FunctionExpression { FunctionName: "integer", Argument: VariableExpression v } && v.Name == c.Key)
                .Select(c => (VariableExpression)((FunctionExpression)c.Value).Argument),
        ];

        /// <summary>
        /// <c>true</c> if it is proven that there is no solution. An empty <see cref="Solutions"/> without this proves
        /// nothing: no method decided the equation, the search was not complete, or the roots have no closed form
        /// (<see cref="SolutionMethod.RootsIsolated"/>). <see cref="ToString"/> writes such a list as <c>[?]</c>.
        /// </summary>
        public bool HasNoSolution => Solutions.IsDefaultOrEmpty && (IsExact || IsComplete) && Method != SolutionMethod.Identity;

        /// <summary>The solutions with the method and what they need, e.g. <c>[1, 2] (Quadratic formula)</c>.</summary>
        public override string ToString()
        {
            var shown = Solutions.IsDefaultOrEmpty && !HasNoSolution && Method != SolutionMethod.Identity ? "?"
                : string.Join(", ", Solutions.IsDefault ? [] : Solutions.Take(8));
            var more = Solutions is { IsDefault: false, Length: > 8 } ? $", ... ({Solutions.Length} in total)" : string.Empty;
            var needs = Requirements.IsDefaultOrEmpty ? string.Empty : " if " + string.Join(", ", Requirements);
            return $"[{shown}{more}] ({Description}{(IsExact ? string.Empty : ", approximate")}){needs}";
        }

        /// <summary>The method as readable text, with the parts that the enum does not carry, such as the name of a registered method.</summary>
        public string Description
        {
            get => _description ?? Method.Describe();
            init => _description = value;
        }

        /// <summary>
        /// What the solutions need in order to be valid: denominators that must not vanish, arguments of roots and
        /// logarithms, and the domain and guards of the variable expressed in the remaining symbols
        /// ($y = 1/x$ solved for $x$: $x = 1/y$ requires $y \ne 0$). Conditions already guaranteed by the known ranges
        /// of the symbols are left out. Empty for solutions that need nothing.
        /// </summary>
        public ImmutableArray<Requirement> Requirements { get; init; } = ImmutableArray<Requirement>.Empty;

        /// <summary>
        /// The conditions of <see cref="Requirements"/> that each solution needs, keyed by the solution. Read them through
        /// <see cref="RequirementsOf"/>.
        /// </summary>
        public ImmutableDictionary<Expression, ImmutableArray<Requirement>> SolutionRequirements { get; init; }
            = ImmutableDictionary<Expression, ImmutableArray<Requirement>>.Empty;

        /// <summary>
        /// What one of the <see cref="Solutions"/> needs in order to be valid: with $\sin x^2 = a$ the condition on the
        /// radicand of exactly this family. Empty if it needs nothing.
        /// </summary>
        public ImmutableArray<Requirement> RequirementsOf(Expression solution)
            => SolutionRequirements.TryGetValue(solution, out var own) ? own : [];

        /// <summary>Solutions found but discarded because they violate the domain or a required guard of the variable, with the reason.</summary>
        public ImmutableArray<DiscardedSolution> Discarded { get; init; } = ImmutableArray<DiscardedSolution>.Empty;

        /// <summary><c>true</c> if the interval Newton method proved that there are no other real solutions; <c>false</c> says nothing.</summary>
        public bool IsComplete { get; init; }

        /// <summary>Plausibility warnings: solutions that violate an <c>Expect</c> guard (they are kept).</summary>
        public ImmutableArray<string> Warnings { get; init; } = ImmutableArray<string>.Empty;
    }

    /// <summary>A solution that was found but is not allowed.</summary>
    /// <param name="Solution">The solution.</param>
    /// <param name="Reason">Why it was discarded, for example <c>x &gt; 0 (lengths are non-negative)</c>.</param>
    public sealed record DiscardedSolution(Expression Solution, string Reason);

    /// <summary>
    /// Solution goal specification
    /// </summary>
    public enum SolutionGoal
    {
        /// <summary>Isolate variable on one side</summary>
        IsolateVariable,
        /// <summary>Express in factored form</summary>
        FactoredForm,
        /// <summary>Express in standard form</summary>
        StandardForm,
        /// <summary>Find numerical solution</summary>
        NumericalSolution,
        /// <summary>Find all solutions (including complex)</summary>
        AllSolutions
    }

    /// <summary>
    /// Solve a single equation for a variable
    /// </summary>
    public SolutionResult Solve(Expression equation, string variable,
        SolutionGoal goal = SolutionGoal.IsolateVariable)
    {
        return SolveAsync(equation, variable, goal, CancellationToken.None).GetAwaiter().GetResult();
    }

    /// <summary>
    /// Solves $f = 0$ for the variable <b>object</b>: solutions outside the variable's domain or violating its required
    /// guards are discarded, and the conditions the solutions need are reported in
    /// <see cref="SolutionResult.Requirements"/> (see <see cref="Assumptions"/>).
    /// </summary>
    public SolutionResult Solve(Expression equation, VariableExpression variable, SolutionGoal goal = SolutionGoal.IsolateVariable)
        => SolveAsync(equation, variable.Name, goal, CancellationToken.None, variable.Symbol).GetAwaiter().GetResult();

    /// <summary>
    /// Async version of equation solving with cancellation support.
    /// </summary>
    public Task<SolutionResult> SolveAsync(Expression equation, string variable,
        SolutionGoal goal = SolutionGoal.IsolateVariable, CancellationToken cancellationToken = default)
        => SolveAsync(equation, variable, goal, cancellationToken, null);

    /// <summary>Async version of <see cref="Solve(Expression, VariableExpression, SolutionGoal)"/> with cancellation support.</summary>
    public Task<SolutionResult> SolveAsync(Expression equation, VariableExpression variable,
        SolutionGoal goal = SolutionGoal.IsolateVariable, CancellationToken cancellationToken = default)
        => SolveAsync(equation, variable.Name, goal, cancellationToken, variable.Symbol);

    private async Task<SolutionResult> SolveAsync(Expression equation, string variable, SolutionGoal goal, CancellationToken cancellationToken, Symbol? symbol)
    {
        using var index = PeriodIndex.Enter([equation], null, variable);
        if (Approximation.In(equation))
        {
            return Approximated(await SolveAsync(Approximation.Strip(equation), variable, goal, cancellationToken, symbol).ConfigureAwait(false));
        }

        // "f - 0", as a condition f = 0 hands it over, is f: the methods that look for a product would miss it
        if (equation is SubtractExpression { Right: ConstantExpression { IsApproximate: false, Value.IsZero: true } } difference)
        {
            equation = difference.Left;
        }

        equation = LogarithmBases.Natural(equation, variable);
        // several functions of which some are cot, sec or csc: sin and cos, which have the same domain, say the same
        if (FunctionInversion.KernelKind(equation, variable) is null)
        {
            equation = WithSineAndCosine(equation, variable);
        }

        var symbols = equation.GetSymbols();
        symbol ??= SymbolIsolation.Meant(symbols, variable).Symbol;
        SolutionResult result;
        if (SymbolIsolation.Renaming.For(symbols, [new VariableExpression(symbol)]) is { } names)
        {
            // other symbols of the same name are parameters
            result = names.Run(() => Solved(names.Forward(equation)).GetAwaiter().GetResult());
            result = result with
            {
                Solutions = [.. result.Solutions.Select(names.Back)],
                Conditions = result.Conditions?.ToImmutableDictionary(c => c.Key, c => names.Back(c.Value)),
                Requirements = [.. result.Requirements.Select(q => q with { Condition = names.Back(q.Condition) })],
                SolutionRequirements = result.SolutionRequirements.ToImmutableDictionary(p => names.Back(p.Key),
                    p => p.Value.Select(q => q with { Condition = names.Back(q.Condition) }).ToImmutableArray()),
            };
        }
        else
        {
            result = await Solved(equation).ConfigureAwait(false);
        }

        var solved = SolutionForms.Apply(DomainFilter.Apply(equation, variable, symbol, result));
        return solved is { IsExact: false, Solutions.IsEmpty: true } or { Method: SolutionMethod.AbsoluteValueCases, IsComplete: false }
            ? Piecewise(equation, new VariableExpression(symbol)) ?? solved : solved;

        async Task<SolutionResult> Solved(Expression e)
            => ExcludePoles(e, variable, await SolveCoreAsync(e, variable, goal, cancellationToken).ConfigureAwait(false));
    }

    private static Expression WithSineAndCosine(Expression e, string variable)
    {
        var children = e.GetChildren();
        if (children.Count == 0)
        {
            return e;
        }

        var mapped = children.Select(c => WithSineAndCosine(c, variable)).ToList();
        var rebuilt = mapped.SequenceEqual(children) ? e : e.WithChildren(mapped);
        return rebuilt is FunctionExpression { Argument: var u } f && u.GetVariables().Contains(variable)
            ? f.FunctionName switch
            {
                KnownFunctions.Cot => Fn.Cos(u) / Fn.Sin(u),
                KnownFunctions.Sec => 1 / Fn.Cos(u),
                KnownFunctions.Csc => 1 / Fn.Sin(u),
                _ => rebuilt,
            }
            : rebuilt;
    }

    // what no method decided may still be a step, absolute value or reciprocal wave equation, as conditions solve it
    private static SolutionResult? Piecewise(Expression equation, VariableExpression x)
    {
        if (!equation.GetVariables().SetEquals([x.Name]))
        {
            return null;
        }

        InequalityResult? pieces;
        try { pieces = PiecewiseConditions.Solve(equation, x); }
        catch (Exception e) when (e is NotSupportedException or ArgumentException) { return null; }

        if (pieces is not { IsExact: true, Periodic: null })
        {
            return null;
        }

        ImmutableArray<string> steps = [pieces.Description];
        if (!pieces.Families.IsDefaultOrEmpty)
        {
            return new SolutionResult(pieces.Families, SolutionMethod.InverseFunction, true, steps) { Requirements = pieces.Requirements, IsComplete = true };
        }

        var intervals = pieces.Solution.Intervals;
        if (intervals.All(i => i.Lower is { } low && low.Equals(i.Upper)))
        {
            return new SolutionResult([.. intervals.Select(i => i.Lower!)], SolutionMethod.InverseFunction, true, steps) { IsComplete = true };
        }

        // every number of one interval, apart from single points: an identity under its bounds; wider gaps have no such form
        var bounds = new List<Requirement>();
        for (var i = 1; i < intervals.Length; i++)
        {
            if (intervals[i - 1].Upper is not { } gap || !gap.Equals(intervals[i].Lower))
            {
                return null;
            }

            bounds.Add(new(new Condition.Relation(x, RelationKind.NotEqual, gap), "the equation is not fulfilled or not defined here"));
        }

        var (first, last) = (intervals[0], intervals[^1]);
        if (first.Lower is { } from)
        {
            bounds.Add(new(new Condition.Relation(x, first.LowerClosed ? RelationKind.GreaterOrEqual : RelationKind.Greater, from), "the equation holds from here"));
        }

        if (last.Upper is { } to)
        {
            bounds.Add(new(new Condition.Relation(x, last.UpperClosed ? RelationKind.LessOrEqual : RelationKind.Less, to), "the equation holds up to here"));
        }

        return new SolutionResult([], SolutionMethod.Identity, true, steps) { Requirements = [.. bounds], IsComplete = true };
    }

    /// <summary>
    /// Removes rational solutions at which a denominator of the original equation vanishes: cancelling a common factor,
    /// $\frac{x^2-1}{x-1} = x + 1$, or multiplying by a denominator can produce such extraneous roots.
    /// </summary>
    private static SolutionResult ExcludePoles(Expression equation, string variable, SolutionResult result)
    {
        var denominators = new List<Expression>();
        CollectDenominators(equation, variable, denominators);
        if (denominators.Count == 0 || result.Solutions.IsEmpty)
        {
            return result;
        }

        var solutions = ImmutableArray.CreateBuilder<Expression>(result.Solutions.Length);
        foreach (var s in result.Solutions)
        {
            bool pole = false, undecided = false;
            foreach (var d in denominators)
            {
                var zero = IsZeroAt(d, variable, s);
                pole |= zero == true;
                undecided |= zero is null;
            }

            if (pole)
            {
                continue;
            }

            if (undecided)
            {
                return UndecidedPole(variable, s, result);
            }

            solutions.Add(s);
        }

        var kept = solutions.ToImmutable();
        if (kept.Length == result.Solutions.Length)
        {
            return result;
        }

        foreach (var removed in result.Solutions.Except(kept))
        {
            Steps.Add($"Discard {variable} = {removed}: a denominator of the equation vanishes there", removed, rule: "domain check");
        }

        return result with { Solutions = kept, TransformationSteps = result.TransformationSteps.Add("Discarded solutions at poles of the equation") };
    }

    /// <summary>
    /// Rational equation with denominators $D_1, \dots, D_k$ that contain the variable ($y - 1/x$, $a/x + b = 0$,
    /// $\frac1x + \frac1{x+1} = 1$): multiplies by the product $D_1 \cdots D_k$, or by the least common multiple if it has a
    /// smaller degree (rational coefficients only); every term cancels its own denominator. Then it solves the resulting polynomial equation. Solutions at which some $D_i$ vanishes are discarded
    /// by <see cref="ExcludePoles"/>; symbolic ones are reported as requirements of the domain filter.
    /// Returns <c>null</c> if the equation has no such denominator or the cleared form is not a polynomial.
    /// </summary>
    private static SolutionResult? TryClearDenominator(Expression equation, string variable)
    {
        var all = new List<Expression>();
        CollectDenominators(equation, variable, all);
        var distinct = all.Distinct().ToList();
        if (distinct.Count == 0)
        {
            return null;
        }

        bool nested = distinct.Any(d => ContainsDenominator(d, variable));
        var lcm = nested ? null : SmallerCommonMultiple(distinct, variable);
        var cofactors = lcm ?? new Cofactors(distinct, d => ProductExcept(distinct, d));
        var cleared = nested ? null : ClearDenominators(equation, cofactors, variable);
        if (cleared is null)
        {
            return TryCombineFractions(equation, variable);
        }

        var outcome = PolynomialSolver.Solve(cleared, variable);
        if (outcome is null)
        {
            return null;
        }

        var what = distinct.Count == 1 ? $"the denominator {distinct[0]}"
            : lcm is not null ? $"the least common denominator {lcm.Of(null)}"
            : $"the product of the denominators {string.Join(" · ", distinct.Select(d => $"({d})"))}";
        var step = $"Multiply the equation by {what}: {cleared} = 0";
        Steps.Add($"Multiply the equation by {what}", cleared, rule: "clear denominators");
        return new SolutionResult(outcome.Roots, outcome.Method, outcome.IsExact, outcome.Steps.Insert(0, step));
    }

    // Nested denominators, 1/(1 + 1/x) or (1/x)/(x+1), and products or powers of fractions: writes the equation as one fraction N/D
    // and solves N = 0; the poles of every denominator are excluded afterwards like those of the cleared form.
    private static SolutionResult? TryCombineFractions(Expression equation, string variable)
    {
        if (AsFraction(equation, variable) is not { } f || PolynomialSolver.Solve(f.Numerator, variable) is not { } outcome)
        {
            return null;
        }

        Steps.Add("Combine the fractions; the numerator must vanish", f.Numerator, rule: "clear denominators");
        return new SolutionResult(outcome.Roots, outcome.Method, outcome.IsExact,
            outcome.Steps.Insert(0, $"Combine the fractions; the numerator must vanish: {f.Numerator} = 0"));
    }

    // e = N/D without divisions by the variable in N and D (D null = 1); null for a function of a fraction or a large power
    internal static (Expression Numerator, Expression? Denominator)? AsFraction(Expression e, string variable, string? second = null)
    {
        if (!ContainsDenominator(e, variable) && (second is null || !ContainsDenominator(e, second)))
        {
            return (e, null);
        }

        switch (e)
        {
            case AddExpression a: return Sum(a.Left, a.Right, (l, r) => l + r);
            case SubtractExpression s: return Sum(s.Left, s.Right, (l, r) => l - r);
            case NegateExpression n: return AsFraction(n.Operand, variable, second) is { } o ? (-o.Numerator, o.Denominator) : null;
            case MultiplyExpression m when AsFraction(m.Left, variable, second) is { } l && AsFraction(m.Right, variable, second) is { } r:
                return (l.Numerator * r.Numerator, Product(l.Denominator, r.Denominator));
            case DivideExpression d when AsFraction(d.Left, variable, second) is { } l && AsFraction(d.Right, variable, second) is { } r:
                return (Times(l.Numerator, r.Denominator), Product(l.Denominator, r.Numerator));
            case PowerExpression { Exponent: ConstantExpression { Value: { IsInteger: true } k } } p
                when Rational.Abs(k) <= 16 && AsFraction(p.Base, variable, second) is { } b:
                var exponent = Expression.Constant(Rational.Abs(k));
                var (num, den) = (new PowerExpression(b.Numerator, exponent), b.Denominator is null ? null : new PowerExpression(b.Denominator, exponent));
                return k.IsNegative ? (den ?? Expression.Constant(Rational.One), num) : (num, den);
            default: return null;
        }

        static Expression? Product(Expression? a, Expression? b) => a is null ? b : Times(a, b);

        (Expression, Expression?)? Sum(Expression left, Expression right, Func<Expression, Expression, Expression> op)
        {
            if (AsFraction(left, variable, second) is not { } l || AsFraction(right, variable, second) is not { } r)
            {
                return null;
            }

            return Equals(l.Denominator, r.Denominator)
                ? (op(l.Numerator, r.Numerator), l.Denominator)
                : (op(Times(l.Numerator, r.Denominator), Times(r.Numerator, l.Denominator)), Product(l.Denominator, r.Denominator));
        }
    }

    // A common multiple M of the denominators: Of(d) = M/d and Of(null) = M (null = 1)
    private sealed record Cofactors(IReadOnlyList<Expression> Denominators, Func<Expression?, Expression?> Of);

    // The lcm of denominators in Q[x] or, with letters, in Q[x, a, b, ...]; null if it has the degree of their product (the factored product is kept then)
    // or if a denominator is no such polynomial
    private static Cofactors? SmallerCommonMultiple(IReadOnlyList<Expression> ds, string variable)
    {
        if (ds.Count < 2)
        {
            return null;
        }

        var polynomials = new Dictionary<Expression, Polynomial<Rational>>();
        foreach (var d in ds)
        {
            if (!Polynomial.TryFrom(d, variable, out var p))
            {
                return SymbolicCommonMultiple(ds, variable);
            }

            if (p.IsZero)
            {
                return null;
            }

            polynomials[d] = p;
        }
        var lcm = polynomials.Values.Aggregate(PolyMath.Lcm);
        if (lcm.Degree >= polynomials.Values.Sum(p => p.Degree))
        {
            return null;
        }

        var x = FindVariable(ds[0])!;                               // the node of the equation, so that its symbol is kept
        return new Cofactors(ds, d => (d is null ? lcm : lcm.DivRem(polynomials[d]).Quotient).ToExpression(x));

        Expression? FindVariable(Expression e) => e is VariableExpression v && v.Name == variable ? e
            : e.GetChildren().Select(FindVariable).FirstOrDefault(found => found is not null);
    }

    private static Cofactors? SymbolicCommonMultiple(IReadOnlyList<Expression> ds, string variable)
    {
        var letters = new Dictionary<string, Expression>();         // the nodes of the equation, so that their symbols are kept
        if (!ds.All(Collect))
        {
            return null;
        }

        var ring = new MultivariatePolynomialRing(MonomialOrder.Lex, [variable, .. letters.Keys.Where(n => n != variable).Order(StringComparer.Ordinal)]);
        var polynomials = new Dictionary<Expression, MultivariatePolynomial<Rational>>();
        MultivariatePolynomial<Rational>? lcm = null;
        foreach (var d in ds)
        {
            if (MultivariateGcd.FromExpression(ring, d) is not { IsZero: false } p)
            {
                return null;
            }

            polynomials[d] = p;
            if (lcm is null) { lcm = p; continue; }
            if (MultivariateGcd.Gcd(lcm, p) is not { } g || MultivariateGcd.DivideExact(p, g) is not { } rest)
            {
                return null;
            }

            lcm *= rest;
        }
        if (lcm!.DegreeIn(0) >= polynomials.Values.Sum(p => p.DegreeIn(0)))
        {
            return null;
        }

        var multiple = Back(lcm);
        var of = new Dictionary<Expression, Expression>();
        foreach (var (d, p) in polynomials)
        {
            if (MultivariateGcd.DivideExact(lcm, p) is not { } q)
            {
                return null;
            }

            of[d] = Back(q);
        }
        return new Cofactors(ds, d => d is null ? multiple : of[d]);

        // false if two different symbols share a name
        bool Collect(Expression e) => e is VariableExpression v ? letters.TryAdd(v.Name, v) || letters[v.Name].Equals(v) : e.GetChildren().All(Collect);

        Expression Back(MultivariatePolynomial<Rational> p)
            => letters.Aggregate(p.ToExpression(), (e, letter) => e.Substitute(Expression.Variable(letter.Key), letter.Value));
    }

    // e * (common multiple of the denominators) with every division by one of them cancelled term by term;
    // null if some term has a denominator in the variable that is nested in another one
    private static Expression? ClearDenominators(Expression e, Cofactors ds, string variable)
    {
        switch (e)
        {
            case AddExpression a: return Join(ClearDenominators(a.Left, ds, variable), ClearDenominators(a.Right, ds, variable), (l, r) => l + r);
            case SubtractExpression s: return Join(ClearDenominators(s.Left, ds, variable), ClearDenominators(s.Right, ds, variable), (l, r) => l - r);
            case NegateExpression n: return ClearDenominators(n.Operand, ds, variable) is { } o ? -o : null;
            case DivideExpression dv when ds.Denominators.Contains(dv.Right):
                return ContainsDenominator(dv.Left, variable) ? null : Times(dv.Left, ds.Of(dv.Right));
            case DivideExpression dv when dv.Right.GetVariables().Contains(variable): return null;
            case DivideExpression dv when ContainsDenominator(dv.Left, variable):
                return ClearDenominators(dv.Left, ds, variable) is { } q ? q / dv.Right : null;
            case PowerExpression { Exponent: ConstantExpression { Value: var k } } p when ds.Denominators.Contains(p.Base) && k == new Rational(-1):
                return ds.Of(p.Base) ?? Expression.Constant(Rational.One);
            case MultiplyExpression m when ContainsDenominator(m, variable):
                if (!ContainsDenominator(m.Left, variable))
                {
                    return ClearDenominators(m.Right, ds, variable) is { } r ? m.Left * r : null;
                }

                if (!ContainsDenominator(m.Right, variable))
                {
                    return ClearDenominators(m.Left, ds, variable) is { } l ? l * m.Right : null;
                }

                return null;
            default:
                return ContainsDenominator(e, variable) ? null : Times(e, ds.Of(null));
        }
    }

    private static Expression Times(Expression e, Expression? factor) => factor is null ? e : e * factor;

    private static Expression? ProductExcept(IReadOnlyList<Expression> ds, Expression? skip)
    {
        Expression? product = null;
        bool skipped = skip is null;
        foreach (var d in ds)
        {
            if (!skipped && d.Equals(skip)) { skipped = true; continue; }
            product = product is null ? d : product * d;
        }
        return product;
    }

    private static Expression? Join(Expression? l, Expression? r, Func<Expression, Expression, Expression> op) => l is null || r is null ? null : op(l, r);

    private static bool ContainsDenominator(Expression e, string variable)
    {
        var found = new List<Expression>();
        CollectDenominators(e, variable, found);
        return found.Count > 0;
    }

    internal static void CollectDenominators(Expression e, string variable, List<Expression> into)
    {
        if (e is DivideExpression d && d.Right.GetVariables().Contains(variable))
        {
            into.Add(d.Right);
        }

        if (e is PowerExpression { Exponent: ConstantExpression { Value: var k } } p && k.Numerator.Sign < 0 && p.Base.GetVariables().Contains(variable))
        {
            into.Add(p.Base);
        }

        foreach (var c in e.GetChildren())
        {
            CollectDenominators(c, variable, into);
        }
    }

    // Whether the solution is a pole: true if the denominator is 0 or not defined there, false if it is not 0, null if
    // that is not decided (the caller must then neither keep nor drop the solution). A value that the exact tests do not
    // decide counts as 0 when it evaluates to less than 1e-30 at 60 digits: the denominator is a polynomial with exact
    // coefficients, so a genuine non-zero value at an algebraic number of moderate height is far above that bound.
    internal static bool? IsZeroAt(Expression denominator, string variable, Expression value)
    {
        try
        {
            var at = denominator.Substitute(variable, value).Simplify();
            if (at.IsZero)
            {
                return true;
            }

            if (value is ConstantExpression || at.GetVariables().Count > 0)
            {
                // symbolic: only the exact tests; ln(0), for one, is not a number and so no 0, but still not defined
                return at is not ConstantExpression && UndefinedAt(denominator, variable, value);
            }

            try
            {
                var real = at.ToReal();                              // exact for surds (sqrt2^2 - 2 = 0)
                if (real.IsExact)
                {
                    return real.IsZero;
                }

                if (NumberSystems.Real.TryCompare(real, NumberSystems.Real.Zero, 100, out int sign))
                {
                    return sign == 0;
                }
            }
            catch (NotSupportedException) { }                       // no Real form: numeric test below
            return BallEvaluator.Sign(at) switch
            {
                NumberSign.Zero => true,
                NumberSign.Positive or NumberSign.Negative => false,
                _ => null,
            };
        }
        catch (DivideByZeroException) { return true; }              // a division by 0 inside the denominator
        catch (Exception ex) when (ex is ArithmeticException or ArgumentException or InvalidOperationException or NotSupportedException)
        {
            return UndefinedAt(denominator, variable, value) ? true : null;
        }
    }

    // some part of the denominator, such as ln(x - 1) at x = 1, is certainly not defined at the value
    private static bool UndefinedAt(Expression denominator, string variable, Expression value)
    {
        foreach (var part in DefinitionOfEquation.Parts(denominator, real: false))
        {
            try
            {
                if (part.Condition.Left.Substitute(variable, value).Simplify().IsZero)
                {
                    return true;
                }
            }
            catch (DivideByZeroException) { return true; }
            catch (Exception ex) when (ex is ArithmeticException or ArgumentException or InvalidOperationException or NotSupportedException) { }
        }

        return false;
    }

    // what remains when it is not decided whether a solution is a pole: nothing is claimed
    private static SolutionResult UndecidedPole(string variable, Expression solution, SolutionResult result)
    {
        var why = $"Whether a denominator of the equation vanishes at {variable} = {solution} is not decided";
        Steps.Add(why, solution, rule: "domain check");
        return new SolutionResult([], SolutionMethod.None, false, result.TransformationSteps.Add(why)) { IsComplete = false };
    }

    private async Task<SolutionResult> SolveCoreAsync(Expression equation, string variable, SolutionGoal goal, CancellationToken cancellationToken)
    {
        var steps = new List<string>();

        cancellationToken.ThrowIfCancellationRequested();

        // Try direct algebraic methods first
        if (await TryDirectSolutionAsync(equation, variable, cancellationToken) is var (success, directResult) && success)
        {
            return directResult;
        }

        cancellationToken.ThrowIfCancellationRequested();

        // Rational equations such as y = 1/x: multiply by the denominator and solve the polynomial that remains.
        if (TryClearDenominator(NormalizeEquation(equation), variable) is { } cleared)
        {
            return cleared;
        }

        cancellationToken.ThrowIfCancellationRequested();

        // A polynomial in one logarithm with a base: substitute it, so that the base does not end up in exp(sqrt(...)).
        if (await SolveInBaseLogarithmAsync(NormalizeEquation(equation), variable, goal, cancellationToken).ConfigureAwait(false) is { } inBase)
        {
            return inBase;
        }

        // Absolute values: |u| = u where u >= 0 and -u where u < 0, solve both equations and keep the roots in their own half.
        if (await SolveAbsoluteValueAsync(NormalizeEquation(equation), variable, goal, cancellationToken) is { } split)
        {
            return split;
        }

        // Logarithms with a base, several logarithms or a constant that is not real: one logarithm, then the domain check.
        if (CombinedLogarithms(NormalizeEquation(equation), variable, onlyNew: true) is { } combined)
        {
            return combined;
        }

        cancellationToken.ThrowIfCancellationRequested();

        // What a function can reach: erf(x) = 1 and e^(1/x) = 1 have no solution.
        if (SolveByRange(NormalizeEquation(equation), variable) is { } bounded)
        {
            return bounded;
        }

        // Equations with a single invertible function of the variable (exp, ln, sin, cos, tan, a^g, g^(p/q)):
        // substitution and the inverse function.
        if (FunctionInversion.KernelKind(NormalizeEquation(equation), variable) is not null)
        {
            var inverted = SolutionMethods.Inversion(NormalizeEquation(equation), variable);
            if (inverted.Method is >= SolutionMethod.InverseTrigonometricFunction and <= SolutionMethod.InverseFunction)
            {
                return inverted;
            }
        }

        // Exponentials on both sides, ln f = ln g, and equations in one function after a power or trigonometric identity.
        if (SolveEqualSides(NormalizeEquation(equation), variable) is { } sides)
        {
            return sides;
        }

        if (FunctionInversion.SolveSubstituted(NormalizeEquation(equation), variable) is { } substituted)
        {
            return SolutionMethods.Result(substituted);
        }

        // Several multiples of one angle, or sine and cosine that the Pythagorean identity alone cannot separate.
        if (FunctionInversion.SolveAngles(NormalizeEquation(equation), variable) is { } angles)
        {
            return SolutionMethods.Result(angles);
        }

        // Two waves of equal amplitude in different linear arguments: equal sines or cosines.
        if (FunctionInversion.SolveTwoWaves(NormalizeEquation(equation), variable) is { } waves)
        {
            return SolutionMethods.Result(waves);
        }

        // Logarithms of powers and sums of logarithms.
        if (SolveLogarithms(NormalizeEquation(equation), variable) is { } logarithms)
        {
            return logarithms;
        }

        // One radical, also of a function of the variable: isolate it, raise to the power and discard extraneous roots.
        if (FunctionInversion.SolveRadical(NormalizeEquation(equation), variable) is { } radical)
        {
            return SolutionMethods.Result(radical);
        }

        // Several powers p^(k/n) of one polynomial, or letters next to them: rational in t = p^(1/n).
        if (FunctionInversion.SolveRationalPowers(NormalizeEquation(equation), variable) is { } powers)
        {
            return SolutionMethods.Result(powers);
        }

        // x sin x = 0: the union over the factors of a product.
        if (await SolvePeriodicProductAsync(NormalizeEquation(equation), variable, cancellationToken).ConfigureAwait(false) is { } product)
        {
            return product;
        }

        // Mixed equations such as sin x = x: all real roots by interval arithmetic, if each has a closed form.
        if (SolveMixedTranscendental(NormalizeEquation(equation), variable, allowNumerical: false) is { } unique)
        {
            return unique;
        }

        // x e^x = c and its relatives: exact solutions with the real branches of the Lambert W function.
        if (goal != SolutionGoal.NumericalSolution && SolveLambertW(NormalizeEquation(equation), variable) is { } lambert)
        {
            return lambert;
        }

        // Fractions such as 1/(ln x + ln(x + 1)) = 1: the numerator, which has no denominators, with the methods above.
        if (await SolveNumeratorAsync(NormalizeEquation(equation), variable, cancellationToken) is { } fraction)
        {
            return fraction;
        }

        cancellationToken.ThrowIfCancellationRequested();

        // All real roots by interval arithmetic without closed forms: certified values for a numerical goal, otherwise the
        // isolating intervals, so that an empty list is never read as "there is none".
        if (goal == SolutionGoal.IsolateVariable
            && SolveMixedTranscendental(NormalizeEquation(equation), variable, allowNumerical: true) is { Solutions.IsEmpty: false } isolated)
        {
            return isolated with
            {
                Solutions = [],
                Method = SolutionMethod.RootsIsolated,
                Description = isolated.IsComplete ? "Roots exist but have no closed form and are not listed"
                    : "Roots exist but have no closed form and are not listed, and there may be more",
                IsExact = false,
                IsComplete = false,
                TransformationSteps = isolated.TransformationSteps.Add("The roots exist but have no closed form; SolutionGoal.NumericalSolution gives their values"),
            };
        }

        // Fall back to numerical methods if exact solution not found
        if (goal == SolutionGoal.NumericalSolution || goal == SolutionGoal.AllSolutions)
        {
            return SolveMixedTranscendental(NormalizeEquation(equation), variable, allowNumerical: true)
                   ?? await SolveNumericallyAsync(equation, variable, cancellationToken);
        }

        steps.Add("Undecided: no method applies, which does not show that there is no solution");
        return new SolutionResult(
            ImmutableArray<Expression>.Empty,
            SolutionMethod.None,
            false,
            steps.ToImmutableArray()
        )
        { Description = "No solution found" };
    }

    // N/D = 0 with a numerator N that is not a polynomial. The caller discards the poles, which it can decide only for numbers,
    // so solutions with letters (periodic families, parameters) are not accepted.
    private async Task<SolutionResult?> SolveNumeratorAsync(Expression equation, string variable, CancellationToken cancellationToken)
    {
        if (AsFraction(equation, variable) is not ({ } numerator, not null) || !numerator.GetVariables().Contains(variable))
        {
            return null;
        }

        Steps.Add("Combine the fractions; the numerator must vanish", numerator, rule: "clear denominators");
        var result = await SolveCoreAsync(numerator, variable, SolutionGoal.IsolateVariable, cancellationToken).ConfigureAwait(false);
        return result.IsExact && result.Solutions.All(s => s.GetVariables().IsEmpty)
            ? result with { TransformationSteps = result.TransformationSteps.Insert(0, $"Combine the fractions; the numerator must vanish: {numerator} = 0") }
            : null;
    }

    /// <summary>
    /// Equation with an absolute value $|u|$ of an expression of the variable ($|x - 2| = x$): $|u| = u$ for $u \ge 0$ and $|u| = -u$ for
    /// $u \lt 0$. Both equations are solved and each root is kept only if $u$ has the sign that its branch assumed
    /// ($|x - 2| = x$: $x - 2 = x$ has no root, $2 - x = x$ gives $x = 1$ with $x - 2 = -1 \lt 0$, so $x = 1$). Nested absolute values
    /// split one at a time. <c>null</c> if the equation has none, has other symbols, or a branch has roots that are not numbers.
    /// </summary>
    private async Task<SolutionResult?> SolveAbsoluteValueAsync(Expression equation, string variable, SolutionGoal goal, CancellationToken cancellationToken)
    {
        if (!equation.GetVariables().SetEquals([variable]))
        {
            return null;
        }

        FunctionExpression? abs = null;
        void Find(Expression e)
        {
            if (abs is not null)
            {
                return;
            }

            if (e is FunctionExpression { FunctionName: KnownFunctions.Abs } f && f.Argument.GetVariables().Contains(variable)) { abs = f; return; }
            foreach (var c in e.GetChildren())
            {
                Find(c);
            }
        }
        Find(equation);
        if (abs is null)
        {
            // sqrt(x^2 - 4x + 4) simplifies to |x - 2|
            var simplified = equation.Simplify();
            if (simplified.Equals(equation))
            {
                return null;
            }

            Find(simplified);
            if (abs is null)
            {
                return null;
            }

            equation = simplified;
        }
        var u = abs.Argument;
        static Expression Replace(Expression e, Expression target, Expression replacement)
        {
            if (e.Equals(target))
            {
                return replacement;
            }

            var children = e.GetChildren();
            return children.Count == 0 ? e : e.WithChildren([.. children.Select(c => Replace(c, target, replacement))]);
        }
        var found = new List<Expression>();
        var steps = new List<string>();
        bool exact = true;
        foreach (var positive in new[] { true, false })
        {
            var branch = Replace(equation, abs, positive ? u : -u).Simplify();
            var inner = await SolveCoreAsync(branch, variable, goal, cancellationToken).ConfigureAwait(false);
            exact &= inner.IsExact;
            foreach (var root in inner.Solutions)
            {
                if (!root.IsConstant)
                {
                    return null;
                }

                if (SignAt(u, variable, root) is not { } sign)
                {
                    return null;
                }

                if (positive ? sign < 0 : sign > 0)
                {
                    Steps.Add($"Discard {variable} = {root}: {u} has the wrong sign there", root, rule: "absolute value branch");
                    continue;
                }
                var same = found.ConvertAll(f => f.Equals(root) ? NumberSign.Zero : BallEvaluator.Sign(f - root));
                if (same.Contains(NumberSign.Undecided))
                {
                    return null;                                 // two roots that are not told apart
                }

                if (!same.Contains(NumberSign.Zero))
                {
                    found.Add(root);
                }
            }
            steps.Add(positive ? $"Case {u} >= 0: |{u}| = {u}" : $"Case {u} < 0: |{u}| = -({u})");
        }
        if (found.Count == 0 && !exact)
        {
            return null;
        }

        return new SolutionResult([.. found], SolutionMethod.AbsoluteValueCases, exact, [.. steps]);
    }

    // sign of u at the root: exact through Real where possible, else by evaluation; null if undecided
    internal static int? SignAt(Expression u, string variable, Expression root)
    {
        var at = u.Substitute(variable, root);
        try
        {
            var real = at.ToReal();
            if (NumberSystems.Real.TryCompare(real, NumberSystems.Real.Zero, 100, out int sign))
            {
                return sign;
            }
        }
        catch (Exception ex) when (ex is ArithmeticException or ArgumentException or InvalidOperationException or NotSupportedException) { }
        return BallEvaluator.Sign(at) switch
        {
            NumberSign.Positive => 1,
            NumberSign.Negative => -1,
            NumberSign.Zero => 0,
            _ => null,
        };
    }

    /// <summary>
    /// Solves a system of equations for the variable <b>objects</b>. The solutions are one tuple, aligned with
    /// <paramref name="variables"/>. If a value is outside the domain of its variable or violates a required guard, the
    /// whole tuple is discarded and the reason is listed in <see cref="SolutionResult.Discarded"/>; the conditions the
    /// tuple needs are listed in <see cref="SolutionResult.Requirements"/>. A non-linear system follows one branch of
    /// the substitution, so another, allowed branch is not searched after a discard.
    /// </summary>
    public SolutionResult SolveSystem(Expression[] equations, VariableList variables)
    {
        using var index = PeriodIndex.Enter([.. equations, .. variables]);
        var result = SymbolIsolation.Distinct(equations, [.. variables], (e, v) => SolveSystemByName(e, [.. v.Select(u => u.Name)]), static (r, back) => r with
        {
            Solutions = [.. r.Solutions.Select(back)],
            Conditions = r.Conditions?.ToImmutableDictionary(c => c.Key, c => back(c.Value)),
            Requirements = [.. r.Requirements.Select(q => q.Condition is Condition.Relation c ? q with { Condition = c with { Left = back(c.Left), Right = back(c.Right) } } : q)],
        });
        return DomainFilter.ApplyToTuple(equations, [.. variables.Select(v => v.Symbol)], result);
    }

    /// <summary>
    /// Solves a system for variables given by name: <c>SolveSystem(eqs, ["x", "y"])</c>. A name means the symbol of that
    /// name in the equations; its domain and guards apply as in <see cref="SolveSystem(Expression[], VariableList)"/>.
    /// </summary>
    public SolutionResult SolveSystem(Expression[] equations, string[] variables)
    {
        using var index = PeriodIndex.Enter(equations, null, variables);
        var result = SolveSystemByName(equations, variables);
        var symbols = equations.SelectMany(e => e.GetSymbols()).Distinct().ToList();
        return DomainFilter.ApplyToTuple(equations, [.. variables.Select(n => SymbolIsolation.Meant(symbols, n).Symbol)], result);
    }

    // what was computed from numbers marked as approximations is not exact
    private static SolutionResult Approximated(SolutionResult r)
        => r with { Solutions = [.. r.Solutions.Select(Approximation.Result)], IsExact = false };

    private SolutionResult SolveSystemByName(Expression[] equations, string[] variables)
    {
        if (equations.Any(Approximation.In))
        {
            return Approximated(SolveSystemByName([.. equations.Select(Approximation.Strip)], variables));
        }

        if (equations.Length != variables.Length)
        {
            throw new ArgumentException("Number of equations must match number of variables");
        }

        // Check if system is linear
        if (IsLinearSystem(equations, variables))
        {
            return SolveLinearSystem(equations, variables);
        }

        // Try substitution method for nonlinear systems
        if (equations.Length == 2)
        {
            return SolveBySubstitution(equations, variables);
        }

        // Try elimination method
        return SolveByElimination(equations, variables);
    }

    #region Direct Solution Methods

    private bool TryDirectSolution(Expression equation, string variable, out SolutionResult result)
    {
        result = null!;

        // f(x) = 0 with f a polynomial: exact solution formulas (linear, quadratic, cubic, quartic, rational roots).
        var outcome = PolynomialSolver.Solve(NormalizeEquation(equation), variable);
        if (outcome is null)
        {
            return false;
        }

        result = new SolutionResult(outcome.Roots, outcome.Method, outcome.IsExact, outcome.Steps);
        return true;
    }

    private Task<(bool Success, SolutionResult Result)> TryDirectSolutionAsync(Expression equation, string variable, CancellationToken cancellationToken = default)
    {
        // For CPU-bound work that's not too intensive, avoid Task.Run overhead
        cancellationToken.ThrowIfCancellationRequested();
        // Completes synchronously: a Task.Yield here would push the synchronous Solve (which blocks on this task)
        // through a thread-pool hop for every equation.
        var success = TryDirectSolution(equation, variable, out var result);
        return Task.FromResult((success, result));
    }

    private static Expression NormalizeEquation(Expression equation)
    {
        // Convert equation to f(x) = 0 form
        // For now, assume equation is already in the form f(x) = 0
        // In the future, we could parse equals expressions differently
        return equation;
    }

    #endregion

    #region System Solving

    private bool IsLinearSystem(Expression[] equations, string[] variables)
    {
        foreach (var eq in equations)
        {
            var normalized = NormalizeEquation(eq);

            // Check if equation is linear in all variables
            foreach (var var in variables)
            {
                var degree = GetDegreeIn(normalized, var);
                if (degree > 1)
                {
                    return false;
                }
                // a term like x*y is nonlinear although each variable alone has degree 1
                var linearCoefficient = PolynomialSolver.Coefficients(normalized, var)?.GetValueOrDefault(1);
                if (linearCoefficient is not null && variables.Any(other => other != var && linearCoefficient.GetVariables().Contains(other)))
                {
                    return false;
                }
            }
        }
        return true;
    }

    private SolutionResult SolveLinearSystem(Expression[] equations, string[] variables)
    {
        // Convert to matrix form Ax = b
        var n = equations.Length;
        var A = new Expression[n, n];
        var b = new Expression[n];

        for (int i = 0; i < n; i++)
        {
            var eq = NormalizeEquation(equations[i]);
            var coeffs = CollectSystemCoefficients(eq, variables);

            for (int j = 0; j < n; j++)
            {
                A[i, j] = coeffs.GetValueOrDefault(variables[j], Expression.Constant(Rational.Zero));
            }

            b[i] = -coeffs.GetValueOrDefault("constant", Expression.Constant(Rational.Zero));
        }

        // Solve using Gaussian elimination
        var solutions = GaussianElimination(A, b, variables);

        return new SolutionResult(
            solutions,
            solutions.IsEmpty ? SolutionMethod.SingularSystem : SolutionMethod.GaussianElimination,
            true,
            ImmutableArray<string>.Empty
        );
    }

    // One equation is solved for one unknown and put into the other. Which pair can be isolated depends on the equations
    // (ln x + ln y = 3 next to x - y = 2 starts with the second), so all four are tried, the first equation and unknown first.
    private SolutionResult SolveBySubstitution(Expression[] equations, string[] variables)
    {
        foreach (var (equation, unknown) in new[] { (0, 0), (1, 0), (0, 1), (1, 1) })
        {
            var first = Solve(equations[equation], variables[unknown], SolutionGoal.IsolateVariable);
            if (!first.IsExact)
            {
                continue;
            }

            foreach (var isolated in first.Solutions)
            {
                var second = Solve(SubstituteVariable(equations[1 - equation], variables[unknown], isolated),
                    variables[1 - unknown], SolutionGoal.IsolateVariable);
                if (!second.IsExact)
                {
                    continue;
                }

                foreach (var value in second.Solutions)
                {
                    var values = new Expression[2];
                    values[1 - unknown] = value.Simplify();
                    values[unknown] = SubstituteVariable(isolated, variables[1 - unknown], value).Simplify();
                    if (!Refuted(equations, variables, values))
                    {
                        return new SolutionResult([.. values], SolutionMethod.Substitution, true, ImmutableArray<string>.Empty) { Description = "Substitution method" };
                    }
                }
            }
        }

        return new SolutionResult(ImmutableArray<Expression>.Empty, SolutionMethod.SubstitutionFailed, false,
            ["Undecided: no equation could be solved for one unknown and substituted into the other"]);
    }

    // whether the values are proven not to solve the system, or to leave the domain of one of its equations
    private static bool Refuted(Expression[] equations, string[] variables, Expression[] values)
    {
        var map = new Dictionary<Symbol, Expression>();
        foreach (var symbol in equations.SelectMany(e => e.GetSymbols()))
        {
            int i = Array.IndexOf(variables, new VariableExpression(symbol).Name);
            if (i >= 0)
            {
                map[symbol] = values[i];
            }
        }

        return equations.Any(e => DefinitionOfEquation.Parts(e, real: values.All(v => SystemDispatch.IsReal(v, e)))
                .Any(p => DomainFilter.Holds(p, map).Holds == false)
            || e.ReplaceSymbols(map) is var residual && residual.GetVariables().IsEmpty && SignOfConstant(residual) is 1 or -1);
    }

    private SolutionResult SolveByElimination(Expression[] equations, string[] variables)
    {
        // Try to eliminate variables one by one
        var currentEquations = equations.ToList();
        var solutions = new Dictionary<string, Expression>();

        for (int i = variables.Length - 1; i >= 0; i--)
        {
            var varToEliminate = variables[i];

            // Find equation easiest to solve for this variable
            var easiestIndex = FindEasiestEquationFor(currentEquations, varToEliminate);

            if (easiestIndex < 0)
            {
                break;
            }

            var equation = currentEquations[easiestIndex];
            var solution = Solve(equation, varToEliminate, SolutionGoal.IsolateVariable);

            if (solution.Solutions.IsEmpty)
            {
                break;
            }

            solutions[varToEliminate] = solution.Solutions[0];

            // Substitute into other equations
            currentEquations.RemoveAt(easiestIndex);
            for (int j = 0; j < currentEquations.Count; j++)
            {
                currentEquations[j] = SubstituteVariable(currentEquations[j], varToEliminate,
                                                        solution.Solutions[0]);
            }
        }

        if (solutions.Count == variables.Length)
        {
            var solutionArray = variables.Select(v => solutions[v]).ToImmutableArray();
            return new SolutionResult(
                solutionArray,
                SolutionMethod.Elimination,
                true,
                ImmutableArray<string>.Empty
            );
        }

        return new SolutionResult(
            ImmutableArray<Expression>.Empty,
            SolutionMethod.EliminationFailed,
            false,
            ImmutableArray<string>.Empty
        );
    }

    #endregion

    #region Numerical Methods

    private SolutionResult SolveNumerically(Expression equation, string variable)
    {
        // Secant method x_{n+1} = x_n - f(x_n) (x_n - x_{n-1}) / (f(x_n) - f(x_{n-1})) from several starting points;
        // iterates are rounded to 40 digits, a root is accepted when the step is below 10^-25 and |f| below 10^-20.
        var expr = NormalizeEquation(equation);
        var context = EvaluationContext.Empty.WithDigits(40);
        var startingPoints = new[] { 0, 1, -1, 10, -10 };
        var solutions = new List<Rational>();
        foreach (var x0 in startingPoints)
        {
            var root = Secant(expr, variable, new Rational(x0), new Rational(x0) + new Rational(1, 1000), context);
            if (root is { } r && !solutions.Any(s => Rational.Abs(s - r) < new Rational(1, 1_000_000_000_000L)))
            {
                solutions.Add(r);
            }
        }
        solutions.Sort();
        return new SolutionResult(
            [.. solutions.Select(s => (Expression)ConstantExpression.Approximately(RationalMath.Round(s, 20)))],
            SolutionMethod.SecantMethod,
            false,
            ImmutableArray<string>.Empty
        );
    }

    private async Task<SolutionResult> SolveNumericallyAsync(Expression equation, string variable, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return await Task.FromResult(SolveNumerically(equation, variable)).ConfigureAwait(false);
    }

    private static Rational? Secant(Expression f, string variable, Rational a, Rational b, EvaluationContext context, int maxIterations = 200)
    {
        var step = new Rational(1, BigInteger.Pow(10, 25));
        var small = new Rational(1, BigInteger.Pow(10, 20));
        try
        {
            var fa = f.Evaluate(context.With(variable, a));
            var fb = f.Evaluate(context.With(variable, b));
            for (int i = 0; i < maxIterations; i++)
            {
                if (fb.IsZero)
                {
                    return b;
                }

                if (fb == fa)
                {
                    return null;
                }

                var c = RationalMath.Round(b - fb * (b - a) / (fb - fa), 40);
                (a, fa) = (b, fb);
                b = c;
                fb = f.Evaluate(context.With(variable, b));
                if (Rational.Abs(b - a) < step && Rational.Abs(fb) < small)
                {
                    return b;
                }
            }
        }
        catch (Exception ex) when (ex is ArithmeticException or ArgumentException or InvalidOperationException or NotSupportedException)
        {
        }
        return null;
    }

    #endregion

    #region Helper Methods

    private static Dictionary<int, Expression> CollectCoefficients(Expression expr, string variable,
        int maxDegree)
    {
        var coefficients = PolynomialSolver.Coefficients(expr, variable);
        if (coefficients is null || coefficients.Keys.Any(k => k > maxDegree))
        {
            return new Dictionary<int, Expression>();
        }

        return coefficients;
    }

    /// <summary>Coefficients of a system equation that is linear in all variables: the coefficient of each variable and the constant term (key "constant").</summary>
    private static Dictionary<string, Expression> CollectSystemCoefficients(Expression expr,
        string[] variables)
    {
        var coefficients = new Dictionary<string, Expression>();
        var rest = expr;
        foreach (var variable in variables)
        {
            var poly = PolynomialSolver.Coefficients(expr, variable) ?? new Dictionary<int, Expression>();
            coefficients[variable] = poly.GetValueOrDefault(1, Expression.Constant(Rational.Zero));
        }

        var constant = expr;
        foreach (var variable in variables)
        {
            constant = SubstituteVariable(constant, variable, Expression.Constant(Rational.Zero));
        }

        coefficients["constant"] = constant.Simplify();
        return coefficients;
    }

    private static int GetDegreeIn(Expression expr, string variable) => PolynomialSolver.Degree(expr, variable);

    private static bool TryFactorPolynomial(Expression expr, string variable, out Expression[] factors)
    {
        factors = Array.Empty<Expression>();
        return false;
    }

    private static int FindEasiestEquationFor(List<Expression> equations, string variable)
    {
        // Find equation with lowest degree in variable
        var minDegree = int.MaxValue;
        var bestIndex = -1;

        for (int i = 0; i < equations.Count; i++)
        {
            var degree = GetDegreeIn(equations[i], variable);
            if (degree < minDegree && degree > 0)
            {
                minDegree = degree;
                bestIndex = i;
            }
        }

        return bestIndex;
    }

    private static ImmutableArray<Expression> GaussianElimination(Expression[,] A, Expression[] b,
        string[] variables)
    {
        var n = variables.Length;
        var m = new Expression[n, n + 1];
        for (int i = 0; i < n; i++)
        {
            for (int j = 0; j < n; j++)
            {
                m[i, j] = A[i, j].Simplify();
            }

            m[i, n] = b[i].Simplify();
        }

        // Gauss-Jordan elimination with exact (simplified) arithmetic; a missing pivot means the system
        // is singular (no or infinitely many solutions) and yields no solutions.
        for (int col = 0; col < n; col++)
        {
            int pivotRow = -1;
            for (int r = col; r < n; r++)
            {
                if (!m[r, col].IsZero) { pivotRow = r; break; }
            }

            if (pivotRow < 0)
            {
                return ImmutableArray<Expression>.Empty;
            }

            if (pivotRow != col)
            {
                for (int j = 0; j <= n; j++)
                {
                    (m[col, j], m[pivotRow, j]) = (m[pivotRow, j], m[col, j]);
                }
            }

            var pivot = m[col, col];
            Steps.Add($"Pivot in column {col + 1}: row {col + 1} divided by the pivot", pivot, "Gauss-Jordan elimination");
            for (int j = col; j <= n; j++)
            {
                m[col, j] = (m[col, j] / pivot).Simplify();
            }

            for (int r = 0; r < n; r++)
            {
                if (r == col || m[r, col].IsZero)
                {
                    continue;
                }

                var factor = m[r, col];
                for (int j = col; j <= n; j++)
                {
                    m[r, j] = (m[r, j] - factor * m[col, j]).Simplify();
                }
            }
        }

        var solutions = new Expression[n];
        for (int i = 0; i < n; i++)
        {
            solutions[i] = m[i, n];
        }

        return solutions.ToImmutableArray();
    }

    /// <summary>
    /// Substitute a variable with a replacement expression
    /// </summary>
    private static Expression SubstituteVariable(Expression expr, string variable, Expression replacement)
    {
        return expr switch
        {
            VariableExpression v when v.Name == variable => replacement,
            VariableExpression v => v,
            ConstantExpression c => c,
            AddExpression add => SubstituteVariable(add.Left, variable, replacement) +
                                SubstituteVariable(add.Right, variable, replacement),
            SubtractExpression sub => SubstituteVariable(sub.Left, variable, replacement) -
                                     SubstituteVariable(sub.Right, variable, replacement),
            MultiplyExpression mul => SubstituteVariable(mul.Left, variable, replacement) *
                                     SubstituteVariable(mul.Right, variable, replacement),
            DivideExpression div => SubstituteVariable(div.Left, variable, replacement) /
                                   SubstituteVariable(div.Right, variable, replacement),
            PowerExpression pow => Expression.Pow(
                SubstituteVariable(pow.Base, variable, replacement),
                SubstituteVariable(pow.Exponent, variable, replacement)),
            NegateExpression neg => -SubstituteVariable(neg.Operand, variable, replacement),
            FunctionExpression func when func.GetType() != typeof(FunctionExpression) => func.WithChildren([.. func.GetChildren().Select(c => SubstituteVariable(c, variable, replacement))]),
            FunctionExpression func => new FunctionExpression(func.FunctionName,
                                                             SubstituteVariable(func.Argument, variable, replacement)),
            _ => expr
        };
    }

    private Dictionary<string, ISolutionMethod> InitializeSolutionMethods()
    {
        return new Dictionary<string, ISolutionMethod>
        {
            ["linear"] = new LinearSolutionMethod(),
            ["quadratic"] = new QuadraticSolutionMethod(),
            ["polynomial"] = new PolynomialSolutionMethod(),
            ["trigonometric"] = new TrigonometricSolutionMethod(),
            ["exponential"] = new ExponentialSolutionMethod(),
            ["logarithmic"] = new LogarithmicSolutionMethod()
        };
    }

    #endregion
}

/// <summary>
/// A solution method for one class of equations $f(x) = 0$; <see cref="EquationSolver"/> tries them in turn.
/// </summary>
public interface ISolutionMethod
{
    /// <summary>
    /// Returns <c>true</c> if this method handles the equation.
    /// </summary>
    bool CanSolve(Expression equation, string variable);
    /// <summary>
    /// Solves the equation $f(x)=0$ for <paramref name="variable"/>.
    /// </summary>
    EquationSolver.SolutionResult Solve(Expression equation, string variable);
}

/// <summary>Shared implementation of the solution methods.</summary>
internal static class SolutionMethods
{
    public static int? Degree(Expression equation, string variable)
    {
        var coefficients = PolynomialSolver.Coefficients(equation.Simplify(), variable) ?? PolynomialSolver.Coefficients(equation, variable);
        if (coefficients is null)
        {
            return null;
        }

        var nonZero = coefficients.Where(kv => !kv.Value.IsZero).Select(kv => kv.Key).ToList();
        return nonZero.Count == 0 ? 0 : nonZero.Max();
    }

    public static EquationSolver.SolutionResult Polynomial(Expression equation, string variable)
    {
        using var index = PeriodIndex.Enter([equation], null, variable);
        var outcome = PolynomialSolver.Solve(equation, variable);
        return outcome is null
            ? new EquationSolver.SolutionResult([], SolutionMethod.NotAPolynomial, false, [])
            : new EquationSolver.SolutionResult(outcome.Roots, outcome.Method, outcome.IsExact, outcome.Steps);
    }

    public static EquationSolver.SolutionResult Inversion(Expression equation, string variable)
    {
        using var index = PeriodIndex.Enter([equation], null, variable);
        var outcome = FunctionInversion.Solve(equation, variable);
        if (outcome is null)
        {
            return new EquationSolver.SolutionResult([], SolutionMethod.NoInvertibleFunction, false, []);
        }

        return Result(outcome);
    }

    public static EquationSolver.SolutionResult Result(FunctionInversion.Outcome outcome)
    {
        var k = FunctionInversion.PeriodParameter;
        var conditions = outcome.Periodic
            ? ImmutableDictionary<string, Expression>.Empty.Add(k, new FunctionExpression("integer", Expression.Variable(k)))
            : null;
        var (roots, owners) = outcome.Periodic && !outcome.Restricted && !outcome.Requirements.Any(q => Mentions(q.Condition))
            && !outcome.Owners.Values.Any(own => own.Any(q => Mentions(q.Condition)))
            ? Increasing(outcome.Roots, outcome.Owners)
            : (outcome.Roots, outcome.Owners);
        var result = new EquationSolver.SolutionResult(roots, outcome.Method, outcome.IsExact, outcome.Steps, conditions);
        ImmutableArray<Requirement> requirements = outcome.Restricted
            ? [new Requirement(Expression.Variable(k) >= Expression.Constant(Rational.Zero), "the variable is real"), .. outcome.Requirements]
            : outcome.Requirements;
        return requirements.IsEmpty ? result : result with { Requirements = requirements, SolutionRequirements = owners };

        static bool Mentions(Condition condition) => condition is not Condition.Relation r
            || r.Left.GetVariables().Contains(FunctionInversion.PeriodParameter) || r.Right.GetVariables().Contains(FunctionInversion.PeriodParameter);
    }

    // k runs through all integers, so a family that falls with k is the same set with -k in the place of k
    private static (ImmutableArray<Expression>, ImmutableDictionary<Expression, ImmutableArray<Requirement>>) Increasing(
        ImmutableArray<Expression> roots, ImmutableDictionary<Expression, ImmutableArray<Requirement>> owners)
    {
        var k = FunctionInversion.PeriodParameter;
        var turned = ImmutableArray.CreateBuilder<Expression>(roots.Length);
        foreach (var root in roots)
        {
            var next = root;
            if (root.GetVariables().Contains(k))
            {
                var slope = (At(Rational.One) - At(Rational.Zero)).Expand().Simplify();
                if (slope.GetVariables().IsEmpty && EquationSolver.SignOfConstant(slope) == -1
                    && (root - At(Rational.Zero) - slope * Expression.Variable(k)).Expand().Simplify().IsZero)
                {
                    next = root.Substitute(k, -Expression.Variable(k)).Simplify();
                    if (owners.TryGetValue(root, out var own))
                    {
                        owners = owners.Remove(root).SetItem(next, own);
                    }
                }
            }

            turned.Add(next);

            Expression At(Rational value) => root.Substitute(k, Expression.Constant(value)).Simplify();
        }

        return (turned.MoveToImmutable(), owners);
    }
}

/// <summary>Linear equations $a x + b = 0$ ($a \ne 0$): $x = -b/a$.</summary>
public class LinearSolutionMethod : ISolutionMethod
{
    /// <summary>Returns <c>true</c> for a polynomial of degree 1 in the variable.</summary>
    public bool CanSolve(Expression equation, string variable) => SolutionMethods.Degree(equation, variable) == 1;

    /// <summary>Solves $a x + b = 0$: $x = -b/a$.</summary>
    public EquationSolver.SolutionResult Solve(Expression equation, string variable) => SolutionMethods.Polynomial(equation, variable);
}

/// <summary>Quadratic equations $a x^2 + b x + c = 0$ ($a \ne 0$): $x = \frac{-b \pm \sqrt{b^2 - 4ac}}{2a}$.</summary>
public class QuadraticSolutionMethod : ISolutionMethod
{
    /// <summary>Returns <c>true</c> for a polynomial of degree 2 in the variable.</summary>
    public bool CanSolve(Expression equation, string variable) => SolutionMethods.Degree(equation, variable) == 2;

    /// <summary>Solves with the quadratic formula (complex roots use the variable <c>i</c>).</summary>
    public EquationSolver.SolutionResult Solve(Expression equation, string variable) => SolutionMethods.Polynomial(equation, variable);
}

/// <summary>
/// Polynomial equations of any degree: solution formulas up to degree 4, rational roots and factorisation above
/// (roots of irreducible factors of degree $\ge 5$ are exact <see cref="RootOfExpression"/> values).
/// </summary>
public class PolynomialSolutionMethod : ISolutionMethod
{
    /// <summary>Returns <c>true</c> for a polynomial of degree at least 1 in the variable.</summary>
    public bool CanSolve(Expression equation, string variable) => SolutionMethods.Degree(equation, variable) >= 1;

    /// <summary>Solves the polynomial equation.</summary>
    public EquationSolver.SolutionResult Solve(Expression equation, string variable) => SolutionMethods.Polynomial(equation, variable);
}

/// <summary>
/// Trigonometric equations in which the variable occurs only in one $\sin g$, $\cos g$ or $\tan g$ (e.g.
/// $2\sin^2 x - \sin x - 1 = 0$): substitute $t = \sin g$, solve for $t$, then
/// $g = \arcsin t + 2k\pi$ or $g = \pi - \arcsin t + 2k\pi$ ($\cos$: $\pm\arccos t + 2k\pi$, $\tan$: $\arctan t + k\pi$) with
/// the integer parameter $k$ (<c>Conditions["k"]</c> is <c>integer(k)</c>).
/// </summary>
public class TrigonometricSolutionMethod : ISolutionMethod
{
    /// <summary>Returns <c>true</c> if the variable occurs only inside one trigonometric function application.</summary>
    public bool CanSolve(Expression equation, string variable) => FunctionInversion.KernelKind(equation, variable) == FunctionKernel.Trigonometric;

    /// <summary>Solves by substitution and the inverse trigonometric functions.</summary>
    public EquationSolver.SolutionResult Solve(Expression equation, string variable) => SolutionMethods.Inversion(equation, variable);
}

/// <summary>
/// Exponential equations in which the variable occurs only in one $e^{g}$ or $a^{g}$ (e.g. $e^{2x} - 3 = 0$,
/// $4^x - 3 \cdot 4^x \ldots$): substitute $t = e^{g}$, solve for $t$, keep the positive roots and take logarithms,
/// $g = \ln t$ (or $\ln t / \ln a$).
/// </summary>
public class ExponentialSolutionMethod : ISolutionMethod
{
    /// <summary>Returns <c>true</c> if the variable occurs only inside one exponential.</summary>
    public bool CanSolve(Expression equation, string variable) => FunctionInversion.KernelKind(equation, variable) == FunctionKernel.Exponential;

    /// <summary>Solves by substitution and logarithms.</summary>
    public EquationSolver.SolutionResult Solve(Expression equation, string variable) => SolutionMethods.Inversion(equation, variable);
}

/// <summary>
/// Logarithmic equations in which the variable occurs only in one $\ln g$ (e.g. $\ln^2 x - 1 = 0$): substitute
/// $t = \ln g$, solve for $t$, then $g = e^{t}$.
/// </summary>
public class LogarithmicSolutionMethod : ISolutionMethod
{
    /// <summary>Returns <c>true</c> if the variable occurs only inside one logarithm.</summary>
    public bool CanSolve(Expression equation, string variable) => FunctionInversion.KernelKind(equation, variable) == FunctionKernel.Logarithmic;

    /// <summary>Solves by substitution and exponentiation.</summary>
    public EquationSolver.SolutionResult Solve(Expression equation, string variable) => SolutionMethods.Inversion(equation, variable);
}
