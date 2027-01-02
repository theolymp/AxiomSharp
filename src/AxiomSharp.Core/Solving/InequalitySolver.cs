#nullable enable

using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Core.Solving;

/// <summary>The relation of an inequality $f \mathrel{R} g$.</summary>
public enum InequalityKind
{
    /// <summary>$f &lt; g$</summary>
    Less,
    /// <summary>$f \le g$</summary>
    LessOrEqual,
    /// <summary>$f &gt; g$</summary>
    Greater,
    /// <summary>$f \ge g$</summary>
    GreaterOrEqual,
    /// <summary>$f \ne g$</summary>
    NotEqual,
}

/// <summary>An inequality $f \mathrel{R} g$ in one variable, e.g. <c>new Inequality(x * x, InequalityKind.Less, 4)</c>.</summary>
/// <param name="Left">Left-hand side $f$.</param>
/// <param name="Kind">The relation $R$.</param>
/// <param name="Right">Right-hand side $g$.</param>
public sealed record Inequality(Expression Left, InequalityKind Kind, Expression Right) : IMathFormattable
{
    /// <summary>The same statement as a <see cref="Condition"/> (what the relational operators on expressions build).</summary>
    public Condition ToCondition() => new Condition.Relation(Left, Kind switch
    {
        InequalityKind.Less => RelationKind.Less,
        InequalityKind.LessOrEqual => RelationKind.LessOrEqual,
        InequalityKind.Greater => RelationKind.Greater,
        InequalityKind.GreaterOrEqual => RelationKind.GreaterOrEqual,
        _ => RelationKind.NotEqual,
    }, Right);

    /// <summary>Solves the inequality for the variable: <c>ineq.Solve(x)</c> (see <see cref="InequalitySolver"/>).</summary>
    public InequalityResult Solve(Expression variable, EvaluationContext? context = null)
        => InequalitySolver.Solve(this, variable, context);

    /// <summary><c>true</c> exactly when the inequality is closed and provably holds (see <see cref="Condition.Decide"/>).</summary>
    public static bool operator true(Inequality? operand) => operand?.ToCondition().Decide() == true;

    /// <summary><c>true</c> exactly when the inequality is closed and provably fails.</summary>
    public static bool operator false(Inequality? operand) => operand?.ToCondition().Decide() == false;

    /// <summary>Plain text, e.g. <c>x &lt; 4</c>.</summary>
    public override string ToString() => $"{Left} {InequalitySolver.Symbol(Kind)} {Right}";

    /// <summary>LaTeX, e.g. <c>x^{2} \le 4</c>.</summary>
    public string ToLatex() => $"{Left.ToLatex()} {InequalitySolver.LatexSymbol(Kind)} {Right.ToLatex()}";
}

/// <summary>Solution of an inequality or a system of inequalities.</summary>
/// <param name="Solution">The solution set as a union of disjoint intervals.</param>
/// <param name="IsExact"><c>true</c> if every endpoint is exact (roots of irreducible factors of degree $\ge 5$ are exact
/// <see cref="RootOfExpression"/> values); <c>false</c> if some endpoint is a numerical approximation
/// (root of a polynomial without solution formula, or an irrational coefficient that had to be approximated).</param>
/// <param name="Method">The methods used, combined.</param>
/// <param name="Steps">The worked solution as text (the same steps are reported through <see cref="Expressions.Steps"/>).</param>
public sealed record InequalityResult(IntervalSet Solution, bool IsExact, InequalityMethod Method, ImmutableArray<string> Steps)
{
    private readonly string? _description;

    /// <summary>The solutions as intervals.</summary>
    /// <exception cref="InvalidOperationException">There are infinitely many solutions in <see cref="Families"/>, which no
    /// finite union of intervals can hold.</exception>
    public IntervalSet Solution
    {
        get => !Families.IsDefaultOrEmpty
            ? throw new InvalidOperationException($"There are infinitely many solutions, read {nameof(Families)}: {this}")
            : Mixture is not null
                ? throw new InvalidOperationException($"The solutions are partly periodic, read {nameof(Mixture)}: {this}")
                : Periodic is not null
                    ? throw new InvalidOperationException($"The solutions repeat periodically, read {nameof(Periodic)}: {this}")
                    : Shifted is not null
                        ? throw new InvalidOperationException($"The solutions repeat periodically from a shift with letters, read {nameof(Shifted)}: {this}")
                        : Parametric is not null
                            ? throw new InvalidOperationException($"The solutions depend on the letters, read {nameof(Parametric)}: {this}")
                            : field;
        init;
    } = Solution;

    /// <summary>
    /// The solutions of an equation with infinitely many of them, such as $\tfrac\pi6 + 2k\pi$ and
    /// $\tfrac{5\pi}6 + 2k\pi$ for $\sin x = \tfrac12$: every integer value of the parameter $k$ that meets the
    /// <see cref="Requirements"/> gives a solution. Empty otherwise.
    /// </summary>
    public ImmutableArray<Expression> Families { get; init; } = [];

    /// <summary>
    /// The integers that number the members of the <see cref="Families"/> or the repetitions of the periodic part. The
    /// letter is $k$, or another one if the problem uses $k$ itself. Empty for a finite union of intervals.
    /// </summary>
    public ImmutableArray<VariableExpression> Parameters
    {
        get => !_parameters.IsDefaultOrEmpty ? _parameters : Periodic is { } periodic ? [periodic.Index]
            : Shifted is { } moved ? [moved.Index] : Parametric is { } cases ? [cases.Index] : Mixture is { } mixed ? [mixed.Repeating.Index] : [];
        init => _parameters = value;
    }

    private readonly ImmutableArray<VariableExpression> _parameters;

    /// <summary>
    /// The solutions of an inequality that repeat with a period, such as $\sin x \gt \tfrac12$: a union of intervals and all
    /// their shifts. <c>null</c> if the solutions are a finite union of intervals (<see cref="Solution"/>).
    /// </summary>
    public PeriodicIntervalSet? Periodic { get; init; }

    /// <summary>
    /// A periodic set joined or cut with intervals that do not repeat, as for <c>sin(x) = 0 | x &gt; 3</c>.
    /// <c>null</c> otherwise.
    /// </summary>
    public PeriodicMixture? Mixture { get; init; }

    /// <summary>
    /// The solutions of an inequality with letters in the shift of its trigonometric functions, as for
    /// <c>sin(x - k) &gt; 0</c>: a periodic set moved by an expression in the letters. <c>null</c> otherwise.
    /// </summary>
    public ShiftedPeriodicSet? Shifted { get; init; }

    /// <summary>
    /// Solutions whose description depends on letters: cases by the sign of a letter in front of the variable or by the
    /// difference of two shifts, or intervals numbered by an integer next to bounds. <c>null</c> otherwise.
    /// </summary>
    public ParametricPeriodicSet? Parametric { get; init; }

    // for callers that can only work with finitely many intervals
    internal IntervalSet FiniteSolution => Periodic is null && Mixture is null && Shifted is null && Parametric is null ? Solution
        : throw new NotSupportedException($"There are infinitely many intervals of solutions: {this}");

    /// <summary>What the parameter of the <see cref="Families"/> has to fulfil, such as $k \ge 0$.</summary>
    public ImmutableArray<Requirement> Requirements { get; init; } = [];

    /// <summary>The methods as readable text, in the order of their use.</summary>
    public string Description
    {
        get => _description ?? Method.Describe();
        init => _description = value;
    }

    /// <summary>Whether $x$ satisfies the inequality.</summary>
    /// <exception cref="InvalidOperationException">The set depends on letters (<see cref="Shifted"/>, <see cref="Parametric"/>), which need values first.</exception>
    public bool Contains(Rational x) => Mixture?.Contains(x) ?? Periodic?.Contains(x) ?? Solution.Contains(x);

    /// <inheritdoc/>
    public override string ToString()
    {
        if (Families.IsDefaultOrEmpty)
        {
            var set = Mixture?.ToString() ?? Periodic?.ToString() ?? Shifted?.ToString() ?? Parametric?.ToString() ?? Solution.ToString();
            return Shifted is null || Requirements.IsEmpty ? set : $"{set} if {string.Join(", ", Requirements)}";
        }

        string where = string.Concat(Requirements.Select(q => $", {q.Condition}"));
        var letters = Parameters.Select(p => p.Name).Order(StringComparer.Ordinal);
        return $"{{{string.Join(", ", Families)} : {string.Join(", ", letters)} ∈ ℤ{where}}}";
    }
}

/// <summary>
/// Exact solution of real inequalities in one variable: polynomial and rational inequalities (sign chart over the exact
/// real roots and poles), absolute values (case split), square roots (domain condition and squaring of non-negative
/// sides) and systems (intersection of the solution sets). Irrational endpoints stay symbolic (<c>sqrt</c>, Cardano,
/// trigonometric form, RootOf for irreducible factors of degree $\ge 5$); only roots of reducible high-degree factors that are not
/// proven irreducible are approximated (then
/// <see cref="InequalityResult.IsExact"/> is <c>false</c>).
/// </summary>
public static partial class InequalitySolver
{
    /// <summary>Solves $f \mathrel{R} g$ for the variable.</summary>
    /// <exception cref="NotSupportedException">The inequality contains other variables, a function without interval arithmetic, or infinitely many sign changes.</exception>
    public static InequalityResult Solve(Expression lhs, InequalityKind kind, Expression rhs, Expression variable, EvaluationContext? context = null)
        => SolveSystem([new Inequality(lhs, kind, rhs)], variable, context);

    /// <summary>Typed-variable form of the overload that takes the variable by name.</summary>
    public static InequalityResult Solve(Expression lhs, InequalityKind kind, Expression rhs, VariableExpression variable, EvaluationContext? context = null)
        => Solve(lhs, kind, rhs, (Expression)variable, context);

    /// <summary>Solves $f \mathrel{R} g$ for the variable with the given name.</summary>
    /// <exception cref="NotSupportedException">The inequality contains other variables, a function without interval arithmetic, or infinitely many sign changes.</exception>
    public static InequalityResult Solve(Expression lhs, InequalityKind kind, Expression rhs, string variable, EvaluationContext? context = null)
        => SolveSystem([new Inequality(lhs, kind, rhs)], variable, context);

    /// <summary>Solves the inequality for the variable.</summary>
    public static InequalityResult Solve(Inequality inequality, Expression variable, EvaluationContext? context = null)
        => SolveSystem([inequality], variable, context);

    /// <summary>Solves a system of inequalities: the intersection of the individual solution sets.</summary>
    public static InequalityResult SolveSystem(IEnumerable<Inequality> inequalities, Expression variable, EvaluationContext? context = null)
    {
        if (variable is not VariableExpression v)
        {
            return WithDomain(SolveSystem(inequalities, Binding.NameOf(variable), context), variable);
        }

        ArgumentNullException.ThrowIfNull(inequalities);
        var list = inequalities.ToList();
        InequalityResult Restricted(List<Inequality> all) => WithDomain(SymbolIsolation.Distinct([.. all.SelectMany(q => new[] { q.Left, q.Right })], [v],
            (e, x) => SolveSystem(all.Select((q, i) => q with { Left = e[2 * i], Right = e[2 * i + 1] }), x[0].Name, context)), variable);

        try
        {
            return Restricted(list);
        }
        catch (NotSupportedException) when (DomainBounds(v) is { Count: > 0 })
        {
            // the domain may be the bound the inequalities lack: solved again with it as part of the system
            try
            {
                return Restricted([.. list, .. DomainBounds(v)]);
            }
            catch (NotSupportedException)
            {
            }

            throw;
        }
    }

    private static List<Inequality> DomainBounds(VariableExpression v)
    {
        var bounds = new List<Inequality>();
        if (!Assumptions.Active || Assumptions.DomainOf(v.Symbol).Range is not { IsAll: false, Intervals: [var range] })
        {
            return bounds;
        }

        if (range.Lower is { } low)
        {
            bounds.Add(new Inequality(v, range.LowerClosed ? InequalityKind.GreaterOrEqual : InequalityKind.Greater, low));
        }

        if (range.Upper is { } high)
        {
            bounds.Add(new Inequality(v, range.UpperClosed ? InequalityKind.LessOrEqual : InequalityKind.Less, high));
        }

        return bounds;
    }

    // The variable object knows its domain: restrict the solution set to the real intervals of the known domain.
    // (Integer and rational domains are not applied: the result is a set of real intervals.)
    private static InequalityResult WithDomain(InequalityResult result, Expression variable)
    {
        if (!Assumptions.Active || variable is not VariableExpression v)
        {
            return result;
        }

        var d = Assumptions.DomainOf(v.Symbol);
        if (d.Range.IsAll)
        {
            return result;
        }

        if (result.Mixture is { } mixture)
        {
            throw new NotSupportedException($"The solutions cannot be restricted to the domain {d} of {v}: {mixture}");
        }

        if (result.Shifted is { } moved)
        {
            throw new NotSupportedException($"The periodic solutions cannot be restricted to the domain {d} of {v}: {moved}");
        }

        if (result.Parametric is { } cases)
        {
            throw new NotSupportedException($"The solutions cannot be restricted to the domain {d} of {v}: {cases}");
        }

        if (result.Periodic is not null && d.Range.Intervals.Any(i => i.Lower is null || i.Upper is null))
        {
            throw new NotSupportedException($"The periodic solutions cannot be restricted to the domain {d} of {v}: {result.Periodic}");
        }

        var restricted = result.Periodic is { } periodic
            ? d.Range.Intervals.Aggregate(IntervalSet.Empty, (all, i) => all.Union(periodic.Intersect(i)))
            : result.Solution.Intersect(d.Range);
        Steps.AddFormula($"Restrict to the domain of {v}", $"L = {restricted.ToLatex()}", "domain check");
        return result with { Periodic = null, Solution = restricted, Steps = result.Steps.Add($"Restricted to the domain {d} of {v}: {restricted}") };
    }

    /// <summary>Typed-variable form of the overload that takes the variable by name.</summary>
    public static InequalityResult SolveSystem(IEnumerable<Inequality> inequalities, VariableExpression variable, EvaluationContext? context = null)
        => SolveSystem(inequalities, (Expression)variable, context);

    /// <summary>Solves a system of inequalities: the intersection of the individual solution sets.</summary>
    public static InequalityResult SolveSystem(IEnumerable<Inequality> inequalities, string variable, EvaluationContext? context = null)
    {
        ArgumentNullException.ThrowIfNull(inequalities);
        var list = inequalities.ToList();
        using var index = PeriodIndex.Enter(list.SelectMany(i => new[] { i.Left, i.Right }), null, variable);
        if (list.Count == 0)
        {
            throw new ArgumentException("At least one inequality is required.", nameof(inequalities));
        }

        if (SolveShifted(list, variable, context) is { } shifted)
        {
            return shifted;
        }

        if (SolveParametric(list, variable, context) is { } parametric)
        {
            return parametric;
        }

        if (SolveWaves(list, variable) is { } closed)
        {
            return closed;
        }

        try
        {
            return SolveBounded(list, variable, context);
        }
        catch (NotSupportedException)
        {
            if (SolvePeriodic(list, variable, context) is { } periodic)
            {
                return periodic;
            }

            var sides = list.SelectMany(q => new[] { q.Left, q.Right }).ToList();
            if ((LetterReason(sides, variable) + PeriodReason(sides, variable)) is { Length: > 0 } reason)
            {
                throw new NotSupportedException($"Cannot solve for {variable}.{reason}");
            }

            throw;
        }
    }

    // finitely many intervals
    // period: the one of the inequalities when a window of a periodic problem is solved
    private static InequalityResult SolveBounded(List<Inequality> list, string variable, EvaluationContext? context, Expression? period = null)
    {
        if (list.Any(q => Approximation.In(q.Left) || Approximation.In(q.Right)))
        {
            var computed = SolveSystem(list.Select(q => q with { Left = Approximation.Strip(q.Left), Right = Approximation.Strip(q.Right) }), variable, context);
            if (computed.Periodic is not null)
            {
                return computed with { IsExact = false };
            }

            return computed with
            {
                IsExact = false,
                Solution = IntervalSet.Of(computed.Solution.Intervals.Select(i => i with
                {
                    Lower = i.Lower is { } low ? Approximation.Result(low) : null,
                    Upper = i.Upper is { } high ? Approximation.Result(high) : null,
                })),
            };
        }

        list = [.. list.Select(Unstep).SelectMany(ArcCosinePositive)];
        var run = new Run(variable, context ?? EvaluationContext.Empty) { Period = period };
        var result = IntervalSet.All;
        // inequalities with other functions come last: their roots are needed only where the others hold
        foreach (int k in Enumerable.Range(0, list.Count).OrderBy(k => run.HasTranscendental(list[k].Left - list[k].Right)))
        {
            var q = list[k];
            if (result.IsEmpty)
            {
                break;
            }

            run.Range = (result.Intervals[0].Lower is { } low ? RealOrder.Value(low) - s_margin : null, result.Intervals[^1].Upper is { } high ? RealOrder.Value(high) + s_margin : null);
            run.Known = result;
            using (list.Count > 1 ? run.Section($"Inequality {k + 1}: {q}") : null)
            {
                var f = Mute(() => (q.Left - q.Right).Simplify());
                run.Add("Move all terms to one side", $"{Mute(() => f.ToLatex())} {LatexSymbol(q.Kind)} 0", "equivalent transformation");
                var s = run.SolveCore(Mute(() => AsQuotients(f)), q.Kind);
                // simplifying may remove a part that is not defined everywhere, as in ln x - ln x
                foreach (var part in DefinitionOfEquation.Parts(q.Left - q.Right, real: true))
                {
                    if (DefinitionOfEquation.Lost(f, part.Node) && part.Node.GetVariables().Contains(run.Variable))
                    {
                        var condition = Mute(() => part.Condition.Left.Simplify());
                        run.Add("Keep where the expression as written is defined", $"{Mute(() => condition.ToLatex())} {LatexSymbol(part.Condition.Kind)} 0", "domain");
                        s = s.Intersect(run.SolveCore(condition, part.Condition.Kind));
                    }
                }

                run.Add("Solution set", $"L = {s.ToLatex()}");
                result = result.Intersect(s);
            }
        }
        if (list.Count > 1)
        {
            run.Add("Intersect the solution sets of all inequalities", $"L = {result.ToLatex()}", "system of inequalities");
        }

        return new InequalityResult(result, run.Exact, run.Methods.Aggregate(InequalityMethod.None, (all, m) => all | m), [.. run.Lines])
        { Description = string.Join(", ", run.Methods.Select(m => m.Describe())) };
    }

    // floor, ceil and sign jump and are constant in between, so their roots are whole intervals: compared with a number they
    // are replaced by the equivalent inequality for their argument
    private static bool IsPolynomial(Expression e) => e switch
    {
        ConstantExpression or VariableExpression => true,
        AddExpression or SubtractExpression or MultiplyExpression or NegateExpression => e.GetChildren().All(IsPolynomial),
        PowerExpression { Exponent: ConstantExpression { Value: { IsInteger: true, IsNegative: false } } } p => IsPolynomial(p.Base),
        _ => false,
    };

    private static Inequality Unstep(Inequality q)
    {
        var (left, kind, right) = q;
        if (left is ConstantExpression && right is FunctionExpression)
        {
            (left, right) = (right, left);
            kind = kind switch
            {
                InequalityKind.Less => InequalityKind.Greater,
                InequalityKind.LessOrEqual => InequalityKind.GreaterOrEqual,
                InequalityKind.Greater => InequalityKind.Less,
                InequalityKind.GreaterOrEqual => InequalityKind.LessOrEqual,
                _ => kind,
            };
        }

        if (left is not FunctionExpression f || right is not ConstantExpression { Value: var c } || kind == InequalityKind.NotEqual)
        {
            return q;
        }

        Inequality Argument(InequalityKind k, Rational bound) => Unstep(new(f.Argument, k, Expression.Constant(bound)));
        bool above = kind is InequalityKind.Greater or InequalityKind.GreaterOrEqual;
        bool strict = kind is InequalityKind.Greater or InequalityKind.Less;
        // tanh and erf stay strictly between -1 and 1; of a polynomial they are defined everywhere
        if (f.FunctionName is KnownFunctions.Tanh or KnownFunctions.Erf && Rational.Abs(c) >= Rational.One && IsPolynomial(f.Argument))
        {
            var zero = Expression.Constant(Rational.Zero);
            return new(zero, above == c.IsNegative ? InequalityKind.GreaterOrEqual : InequalityKind.Greater, zero);
        }

        return f.FunctionName switch
        {
            KnownFunctions.Floor when above => Argument(InequalityKind.GreaterOrEqual, strict ? Rational.Floor(c) + 1 : Rational.Ceiling(c)),
            KnownFunctions.Floor => Argument(InequalityKind.Less, strict ? Rational.Ceiling(c) : Rational.Floor(c) + 1),
            KnownFunctions.Ceiling when above => Argument(InequalityKind.Greater, strict ? Rational.Floor(c) : Rational.Ceiling(c) - 1),
            KnownFunctions.Ceiling => Argument(InequalityKind.LessOrEqual, strict ? Rational.Ceiling(c) - 1 : Rational.Floor(c)),
            // sign takes -1, 0 and 1; a bound outside them holds everywhere or nowhere and is left to the general method
            KnownFunctions.Sign when above && (strict ? c >= 0 && c < 1 : c > 0 && c <= 1) => Argument(InequalityKind.Greater, 0),
            KnownFunctions.Sign when above && (strict ? c >= -1 && c < 0 : c > -1 && c <= 0) => Argument(InequalityKind.GreaterOrEqual, 0),
            KnownFunctions.Sign when !above && (strict ? c > -1 && c <= 0 : c >= -1 && c < 0) => Argument(InequalityKind.Less, 0),
            KnownFunctions.Sign when !above && (strict ? c > 0 && c <= 1 : c >= 0 && c < 1) => Argument(InequalityKind.LessOrEqual, 0),
            _ => q,
        };
    }

    // arccos u is 0 at u = 1 and positive everywhere else on [-1, 1]: arccos u > 0 is -1 <= u < 1, which needs no search
    // for roots of the arccosine (there may be none although the argument is not bounded, as for x/(1 + x^2))
    private static IEnumerable<Inequality> ArcCosinePositive(Inequality q)
    {
        if (q is not
            {
                Left: FunctionExpression { FunctionName: "arccos" or KnownFunctions.Acos } f,
                Right: ConstantExpression { Value.IsZero: true },
                Kind: InequalityKind.Greater or InequalityKind.GreaterOrEqual,
            }
            || IsTranscendental(f.Argument))
        {
            return [q];
        }

        return
        [
            new(f.Argument, InequalityKind.GreaterOrEqual, C(-Rational.One)),
            new(f.Argument, q.Kind == InequalityKind.Greater ? InequalityKind.Less : InequalityKind.LessOrEqual, C(Rational.One)),
        ];

        static bool IsTranscendental(Expression e)
            => e is FunctionExpression { FunctionName: not (KnownFunctions.Abs or KnownFunctions.Sqrt) } or PowerExpression { Exponent: not ConstantExpression }
                || e.GetChildren().Any(IsTranscendental);
    }

    // the roots of coth and csch are found through the quotients that define them: the poles show as denominators
    private static Expression AsQuotients(Expression e)
    {
        var children = e.GetChildren();
        if (children.Count == 0)
        {
            return e;
        }

        Expression[] replaced = [.. children.Select(AsQuotients)];
        var one = Expression.Constant(Rational.One);
        return e switch
        {
            FunctionExpression { FunctionName: KnownFunctions.Coth } => one / Expression.Function(KnownFunctions.Tanh, replaced[0]),
            FunctionExpression { FunctionName: KnownFunctions.Csch } => one / Expression.Function(KnownFunctions.Sinh, replaced[0]),
            _ => replaced.SequenceEqual(children) ? e : e.WithChildren([.. replaced]),
        };
    }

    internal static string Symbol(InequalityKind kind) => kind switch
    {
        InequalityKind.Less => "<",
        InequalityKind.LessOrEqual => "≤",
        InequalityKind.Greater => ">",
        InequalityKind.GreaterOrEqual => "≥",
        _ => "≠",
    };

    internal static string LatexSymbol(InequalityKind kind) => kind switch
    {
        InequalityKind.Less => "<",
        InequalityKind.LessOrEqual => "\\le",
        InequalityKind.Greater => ">",
        InequalityKind.GreaterOrEqual => "\\ge",
        _ => "\\ne",
    };

    private static InequalityKind Flip(InequalityKind kind) => kind switch
    {
        InequalityKind.Less => InequalityKind.Greater,
        InequalityKind.LessOrEqual => InequalityKind.GreaterOrEqual,
        InequalityKind.Greater => InequalityKind.Less,
        InequalityKind.GreaterOrEqual => InequalityKind.LessOrEqual,
        _ => InequalityKind.NotEqual,
    };

    private static T Mute<T>(Func<T> f)
    {
        using (Steps.Suppress())
        using (Simplification.RationalFunctions.Suppress())
        {
            return f();
        }
    }

    private static Expression C(Rational r) => Expression.Constant(r);
    private static readonly Rational s_margin = new(1, BigInteger.Pow(10, 30));      // for the rounding of irrational ends

    /// <summary>State of one solver run: variable, accuracy, exactness flag and the text steps.</summary>
    private sealed class Run(string variable, EvaluationContext context)
    {
        public readonly string Variable = variable;
        public readonly Expression X = Expression.Variable(variable);
        public readonly EvaluationContext Context = context;
        public readonly List<string> Lines = [];
        public readonly List<InequalityMethod> Methods = [];
        public bool Exact = true;
        private int _depth;
        private readonly Dictionary<Polynomial<Rational>, List<(Expression Formula, Rational Value)>> _rootFormulas = [];
        private readonly Dictionary<Polynomial<Rational>, Polynomial<Rational>> _withoutRationalRoots = [];

        // The source polynomial divided by its linear factors over Q, made monic (memoised per run: it is needed for every critical point).
        private Polynomial<Rational> WithoutRationalRoots(Polynomial<Rational> src)
        {
            if (_withoutRationalRoots.TryGetValue(src, out var cached))
            {
                return cached;
            }

            var r = src;
            foreach (var rr in src.RationalRoots())
            {
                r /= Polynomial.Linear(rr);
            }

            return _withoutRationalRoots[src] = r.MakeMonic();
        }

        public void Add(string description, string? latex = null, string? rule = null, bool approximate = false)
        {
            Lines.Add(new DerivationStep(description, null, rule, latex, _depth, approximate).ToString());
            if (latex is null)
            {
                Steps.Add(description, null, rule);
            }
            else
            {
                Steps.AddFormula(description, latex, rule, approximate);
            }
        }

        public void Method(InequalityMethod method)
        {
            if (!Methods.Contains(method))
            {
                Methods.Add(method);
            }
        }

        public IDisposable Section(string title)
        {
            Lines.Add(new DerivationStep(title, Depth: _depth).ToString());
            var inner = Steps.Section(title);
            _depth++;
            return new Scope(this, inner);
        }

        private sealed class Scope(Run run, IDisposable inner) : IDisposable
        {
            private bool _done;
            public void Dispose()
            {
                if (_done)
                {
                    return;
                }

                _done = true;
                run._depth--;
                inner.Dispose();
            }
        }

        private bool Has(Expression e) => e.GetVariables().Contains(Variable);

        // ---- dispatch -----------------------------------------------------------------------------

        /// <summary>Solution set of $f \mathrel{R} 0$.</summary>
        public IntervalSet SolveCore(Expression f, InequalityKind kind)
        {
            var others = f.GetVariables().Remove(Variable);
            if (!others.IsEmpty)
            {
                throw new NotSupportedException($"The inequality contains other variables than '{Variable}': {string.Join(", ", others)}.");
            }

            if (SolveLogarithmOfQuotient(f, kind) is { } compared)
            {
                return compared;
            }

            if (HasTranscendental(f))
            {
                return SolveByRoots(f, kind);
            }

            if (Find(f, e => e is FunctionExpression { FunctionName: KnownFunctions.Abs } a && Has(a.Argument)) is FunctionExpression abs)
            {
                return SolveAbs(f, kind, abs);
            }

            f = RootPowers(f);
            if (Find(f, e => SqrtArgument(e) is { } u && Has(u)) is { } root)
            {
                return SolveSqrt(f, kind, root, SqrtArgument(root)!);
            }

            return SolveRational(f, kind);
        }

        /// <summary>
        /// $a \log_b u + c \mathrel{R} 0$ with constants $a \ne 0$, $c$ and an argument that is not a polynomial: the logarithm
        /// increases, so this compares $u$ with $b^{-c/a}$ where $u \gt 0$ (reversed for $a \lt 0$). <c>null</c> for other shapes.
        /// </summary>
        private IntervalSet? SolveLogarithmOfQuotient(Expression f, InequalityKind kind)
        {
            const string t = "\u2063t";
            if (Find(f, e => e is FunctionExpression { FunctionName: KnownFunctions.Ln or KnownFunctions.Log2 or KnownFunctions.Log10 } l && Has(l.Argument))
                    is not FunctionExpression log
                || PolynomialSolver.Coefficients(log.Argument, Variable) is not null)
            {
                return null;
            }

            var replaced = Replace(f, log, Expression.Variable(t));
            if (Has(replaced) || PolynomialSolver.Coefficients(replaced, t) is not { } coefficients
                || coefficients.Any(c => c.Key > 1 && !c.Value.IsZero) || !coefficients.TryGetValue(1, out var a)
                || EquationSolver.SignOfConstant(a) is not { } sign || sign == 0)
            {
                return null;
            }

            var exponent = Mute(() => (-coefficients.GetValueOrDefault(0, C(0)) / a).Simplify());
            // a base b leaves 1/(1/ln b) here, and e^(ln b) is exactly b
            if (exponent is DivideExpression { Left: ConstantExpression { Value.IsOne: true }, Right: DivideExpression { Left: ConstantExpression { Value.IsOne: true }, Right: var reciprocal } })
            {
                exponent = reciprocal;
            }
            Expression? @base = log.FunctionName == KnownFunctions.Log2 ? C(2) : log.FunctionName == KnownFunctions.Log10 ? C(10) : null;
            var bound = exponent.IsZero ? C(1) : Mute(() => (@base is null ? Expression.Exp(exponent) : Expression.Pow(@base, exponent)).Simplify());
            var relation = sign < 0 ? Flip(kind) : kind;
            Method(InequalityMethod.MonotoneSubstitution);
            Add("The logarithm increases: compare the arguments where the argument is positive",
                $"{Mute(() => log.Argument.ToLatex())} {LatexSymbol(relation)} {Mute(() => bound.ToLatex())}", "monotonicity");
            return SolveCore(Mute(() => (log.Argument - bound).Simplify()), relation)
                .Intersect(SolveCore(log.Argument, InequalityKind.Greater));
        }

        private IntervalSet SolveEqual(Expression f) => SolveCore(f, InequalityKind.LessOrEqual).Intersect(SolveCore(f, InequalityKind.GreaterOrEqual));

        private static Expression? Find(Expression e, Func<Expression, bool> predicate)
        {
            if (predicate(e))
            {
                return e;
            }

            foreach (var child in e.GetChildren())
            {
                if (Find(child, predicate) is { } hit)
                {
                    return hit;
                }
            }

            return null;
        }

        private static Expression Replace(Expression e, Expression target, Expression replacement)
        {
            if (e.Equals(target))
            {
                return replacement;
            }

            var children = e.GetChildren();
            if (children.Count == 0)
            {
                return e;
            }

            return e.WithChildren([.. children.Select(c => Replace(c, target, replacement))]);
        }

        // u^(k/2) with odd k (x^(-1/2) from 1/sqrt(x), x^(3/2)) as the k-th power of the square root of u
        private Expression RootPowers(Expression e)
        {
            var children = e.GetChildren();
            if (children.Count == 0)
            {
                return e;
            }

            var r = e.WithChildren([.. children.Select(RootPowers)]);
            return r is PowerExpression { Exponent: ConstantExpression { Value: var p } } pw && p.Denominator == 2 && p.Numerator != 1 && Has(pw.Base)
                ? new PowerExpression(new PowerExpression(pw.Base, C(new Rational(1, 2))), C(p.Numerator))
                : r;
        }

        private static Expression? SqrtArgument(Expression e) => e switch
        {
            PowerExpression { Exponent: ConstantExpression { Value: var p } } pw when p == new Rational(1, 2) => pw.Base,
            FunctionExpression { FunctionName: KnownFunctions.Sqrt } fn => fn.Argument,
            _ => null,
        };

        // ---- absolute values ----------------------------------------------------------------------

        private IntervalSet SolveAbs(Expression f, InequalityKind kind, FunctionExpression abs)
        {
            Method(InequalityMethod.CaseSplit);
            var u = abs.Argument;
            var uTex = Mute(() => u.ToLatex());
            Add("Split into cases by the sign of the argument", $"|{uTex}| = {uTex} \\text{{ for }} {uTex} \\ge 0, \\quad |{uTex}| = -({uTex}) \\text{{ for }} {uTex} < 0", "definition of the absolute value");
            IntervalSet Case(InequalityKind regionKind, Expression replacement, string title)
            {
                using (Section(title))
                {
                    var region = SolveCore(u, regionKind);
                    var g = Mute(() => Replace(f, abs, replacement).Simplify());
                    Add("Inequality without this absolute value", $"{Mute(() => g.ToLatex())} {LatexSymbol(kind)} 0");
                    var s = region.Intersect(SolveCore(g, kind));
                    Add("Solutions in this case", s.ToLatex());
                    return s;
                }
            }
            var result = Case(InequalityKind.GreaterOrEqual, u, $"Case {u} ≥ 0").Union(Case(InequalityKind.Less, -u, $"Case {u} < 0"));
            Add("Union of both cases", result.ToLatex());
            return result;
        }

        // ---- square roots -------------------------------------------------------------------------

        private IntervalSet SolveSqrt(Expression f, InequalityKind kind, Expression root, Expression u)
        {
            Method(InequalityMethod.Squaring);
            const string s = "\u2063s";
            var fs = Mute(() => Replace(f, root, Expression.Variable(s)));
            var coeffs = PolynomialSolver.Coefficients(fs, s);
            if (coeffs is null)
            {
                if (EquationSolver.AsFraction(fs, s) is { Denominator: { } denominator } fraction)
                {
                    return SolveRootFraction(fs, s, fraction.Numerator, denominator, kind, root, u);
                }

                throw new NotSupportedException($"The square root {root} occurs in a form that cannot be isolated (e.g. inside another function).");
            }
            // f = A + B sqrt(u): even powers of s are powers of u, odd powers contribute to B.
            Expression a = C(0), b = C(0);
            foreach (var (k, c) in coeffs)
            {
                int half = k / 2;                                   // floor(k/2): s^k = u^half * s^(k mod 2)
                var uPower = half == 0 ? (Expression)C(1) : Expression.Pow(u, C(half));
                if (k % 2 == 0)
                {
                    a = a + c * uPower;
                }
                else
                {
                    b = b + c * uPower;
                }
            }
            a = Mute(() => a.Simplify());
            b = Mute(() => b.Simplify());
            var uTex = Mute(() => u.ToLatex());
            Add("Domain of the square root", $"{uTex} \\ge 0", "domain");
            var domain = SolveCore(u, InequalityKind.GreaterOrEqual);
            Add("Domain", $"D = {domain.ToLatex()}");

            if (b is ConstantExpression { Value: var bv })
            {
                if (bv.IsZero)
                {
                    return domain.Intersect(SolveCore(a, kind));
                }

                var g = Mute(() => (-a / b).Simplify());
                var k2 = bv.IsNegative ? Flip(kind) : kind;
                if (bv != Rational.One)
                {
                    Add(bv.IsNegative ? "Divide by the negative factor (the relation is reversed)" : "Divide by the positive factor",
                        $"\\sqrt{{{uTex}}} {LatexSymbol(k2)} {Mute(() => g.ToLatex())}");
                }

                return domain.Intersect(RootVersus(u, k2, g));
            }

            // B depends on the variable: split by its sign instead of dividing by it.
            var bTex = Mute(() => b.ToLatex());
            IntervalSet BySign(InequalityKind signKind, InequalityKind rel, string title)
            {
                using (Section(title))
                {
                    var region = SolveCore(b, signKind);
                    var g = Mute(() => (-a / b).Simplify());
                    return region.Intersect(RootVersus(u, rel, g));
                }
            }
            var pos = BySign(InequalityKind.Greater, kind, $"Case {b} > 0");
            var neg = BySign(InequalityKind.Less, Flip(kind), $"Case {b} < 0");
            IntervalSet zero;
            using (Section($"Case {b} = 0"))
            {
                zero = SolveEqual(b).Intersect(SolveCore(a, kind));
            }

            Add($"Union of the cases for the sign of {bTex}", null);
            return domain.Intersect(pos.Union(neg).Union(zero));
        }

        /// <summary>
        /// $\frac{N}{D} \mathrel{R} 0$ with the square root (the variable <paramref name="s"/> in <paramref name="fs"/>) in the denominator:
        /// $N \mathrel{R} 0$ where $D \gt 0$ and the reversed relation where $D \lt 0$. The zeros of every (also nested) denominator of
        /// <paramref name="fs"/> are excluded.
        /// </summary>
        private IntervalSet SolveRootFraction(Expression fs, string s, Expression numerator, Expression denominator, InequalityKind kind, Expression root, Expression u)
        {
            Expression Back(Expression e) => Mute(() => Replace(e, Expression.Variable(s), root));
            var (n, d) = (Back(numerator), Back(denominator));
            Add("Write as one fraction", $"\\frac{{{Mute(() => n.ToLatex())}}}{{{Mute(() => d.ToLatex())}}} {LatexSymbol(kind)} 0");
            IntervalSet Case(InequalityKind sign, InequalityKind rel, string title)
            {
                using (Section(title))
                {
                    return SolveCore(d, sign).Intersect(SolveCore(n, rel));
                }
            }
            var result = Case(InequalityKind.Greater, kind, $"Case {d} > 0").Union(Case(InequalityKind.Less, Flip(kind), $"Case {d} < 0"))
                .Intersect(SolveCore(u, InequalityKind.GreaterOrEqual));
            var poles = new List<Expression>();
            EquationSolver.CollectDenominators(fs, s, poles);
            foreach (var pole in poles.Distinct())
            {
                if (EquationSolver.AsFraction(pole, s) is { } p)
                {
                    result = result.Intersect(SolveCore(Back(p.Numerator), InequalityKind.NotEqual));
                }
            }

            Add("Union of both cases inside the domain", result.ToLatex());
            return result;
        }

        /// <summary>Solution set of $\sqrt u \mathrel{R} g$ (inside the domain $u \ge 0$, which the caller intersects).</summary>
        private IntervalSet RootVersus(Expression u, InequalityKind kind, Expression g)
        {
            var uTex = Mute(() => u.ToLatex());
            var gTex = Mute(() => g.ToLatex());
            var squared = Mute(() => (u - g * g).Simplify());
            switch (kind)
            {
                case InequalityKind.Less:
                case InequalityKind.LessOrEqual:
                    {
                        bool strict = kind == InequalityKind.Less;
                        Add(strict ? "A square root is less than g only if g > 0; then both sides are non-negative and may be squared"
                                   : "A square root is at most g only if g ≥ 0; then both sides are non-negative and may be squared",
                            $"\\sqrt{{{uTex}}} {LatexSymbol(kind)} {gTex} \\iff {gTex} {(strict ? ">" : "\\ge")} 0 \\ \\wedge\\ {uTex} {LatexSymbol(kind)} \\left({gTex}\\right)^{{2}}", "squaring");
                        var positive = SolveCore(g, strict ? InequalityKind.Greater : InequalityKind.GreaterOrEqual);
                        return positive.Intersect(SolveCore(squared, kind));
                    }
                case InequalityKind.Greater:
                case InequalityKind.GreaterOrEqual:
                    {
                        Add("Where g < 0 the inequality holds on the whole domain; where g ≥ 0 both sides are non-negative and may be squared",
                            $"\\sqrt{{{uTex}}} {LatexSymbol(kind)} {gTex} \\iff {gTex} < 0 \\ \\vee\\ \\left({gTex} \\ge 0 \\ \\wedge\\ {uTex} {LatexSymbol(kind)} \\left({gTex}\\right)^{{2}}\\right)", "squaring");
                        var negative = SolveCore(g, InequalityKind.Less);
                        var nonNegative = SolveCore(g, InequalityKind.GreaterOrEqual);
                        return negative.Union(nonNegative.Intersect(SolveCore(squared, kind)));
                    }
                default:
                    Add("√u ≠ g means √u < g or √u > g", null);
                    return RootVersus(u, InequalityKind.Less, g).Union(RootVersus(u, InequalityKind.Greater, g));
            }
        }

        // ---- other functions: sign chart between proved roots --------------------------------------

        /// <summary>The range to which the other inequalities of the system restrict the variable.</summary>
        public (Rational? Low, Rational? High) Range;

        // where the inequalities solved before hold
        public IntervalSet Known = IntervalSet.All;

        public Expression? Period { get; init; }

        private bool OutsideKnown(RealRoot? left, RealRoot? right)
        {
            if (Known.IsEmpty)
            {
                return false;
            }

            // an end of the known set that is itself a root: between it and the margin of the search no sign is needed
            if (left is null && right is { Exact: not null } first && Known.Intervals[0].Lower is { } low)
            {
                return RealOrder.Compare(first.ToExpression(), low) <= 0;
            }

            return right is null && left is { Exact: not null } last && Known.Intervals[^1].Upper is { } high
                && RealOrder.Compare(last.ToExpression(), high) >= 0;
        }

        private readonly Dictionary<string, ImmutableArray<Expression>> _solutions = new(StringComparer.Ordinal);

        public bool HasTranscendental(Expression f)
            => Find(f, e => Has(e) && e is FunctionExpression { FunctionName: not ("abs" or "sqrt") } or PowerExpression { Exponent: not ConstantExpression }) is { } hit && Has(hit);

        // Between neighbouring roots, poles and ends of the domain a continuous function keeps its sign, so one test point decides
        private IntervalSet SolveByRoots(Expression f, InequalityKind kind)
        {
            Method(InequalityMethod.CertifiedSignChart);
            var cuts = new List<RealRoot>();
            var zeros = Cuts(f, "Roots");
            foreach (var (g, name) in Borders(f))
            {
                Cuts(g, name);
            }

            cuts = [.. cuts.OrderBy(c => c.Value)];
            for (int i = cuts.Count - 1; i > 0; i--)
            {
                if (RealOrder.Compare(cuts[i].ToExpression(), cuts[i - 1].ToExpression()) == 0)
                {
                    cuts.RemoveAt(i);
                }
            }

            var parts = new List<RealInterval>();
            for (int i = 0; i <= cuts.Count; i++)
            {
                RealRoot? left = i > 0 ? cuts[i - 1] : null, right = i < cuts.Count ? cuts[i] : null;
                var low = left?.Upper ?? Range.Low;
                var high = right?.Lower ?? Range.High;
                if (low >= high || OutsideKnown(left, right))
                {
                    continue;
                }

                var t = low is { } p ? high is { } q ? Mute(() => CertifiedRoots.Simplest(p + (q - p) / 4, q - (q - p) / 4)) : Rational.Floor(p) + 1 : high is { } h ? Rational.Ceiling(h) - 1 : Rational.Zero;
                if (Mute(() => CertifiedRoots.SignAt(f, Variable, t)) is not { } sign) { Add($"Test point {Variable} = {t}: not defined"); continue; }
                Add($"Test point {Variable} = {t}: f {(sign < 0 ? "<" : ">")} 0", null, "sign chart");
                if (Holds(sign))
                {
                    parts.Add(new(left?.ToExpression(), false, right?.ToExpression(), false));
                }
            }
            foreach (var c in cuts)
            {
                bool zero = zeros.Any(z => ReferenceEquals(z, c) || RealOrder.Compare(z.ToExpression(), c.ToExpression()) == 0);
                int sign = 0;
                if (!zero)
                {
                    bool outside = false;
                    var there = Mute(() => AtBranchPoints(f, c.ToExpression(), ref outside));
                    if (outside)
                    {
                        continue;
                    }

                    if (Mute(() => CertifiedRoots.DefinedAt(there, Variable, c)) is not { } defined)
                    {
                        throw new NotSupportedException($"It is not decided whether '{f}' is defined at {Variable} = {c}.");
                    }

                    if (!defined)
                    {
                        continue;
                    }

                    sign = Mute(() => BallEvaluator.Sign(there.Substitute(Variable, c.ToExpression()), compared: true)) switch
                    {
                        NumberSign.Positive => 1,
                        NumberSign.Negative => -1,
                        NumberSign.Zero => 0,
                        _ => throw new NotSupportedException($"The sign of '{f}' at {Variable} = {c} is not decided."),
                    };
                }
                if (Holds(sign))
                {
                    parts.Add(RealInterval.Point(c.ToExpression()));
                }
            }
            return IntervalSet.Of(parts);

            bool Holds(int sign) => kind switch
            {
                InequalityKind.Less => sign < 0,
                InequalityKind.LessOrEqual => sign <= 0,
                InequalityKind.Greater => sign > 0,
                InequalityKind.GreaterOrEqual => sign >= 0,
                _ => sign != 0
            };

            ImmutableArray<RealRoot> Cuts(Expression g, string name)
            {
                RealRootSet found;
                try { found = Mute(() => CertifiedRoots.Find(g, Variable, Range.Low, Range.High)); }
                catch (ArgumentException) { throw new NotSupportedException($"'{g}' is 0 everywhere."); }
                if (!found.IsComplete)
                {
                    throw new NotSupportedException($"The real roots of '{g}' are not all proved (there may be infinitely many); add inequalities that bound {Variable} from below and from above.");
                }

                var roots = found.Roots.Select(root => root.Exact is null && Formula(g, root) is { } e ? root with { Exact = e } : root).ToImmutableArray();
                if (roots.Any(root => root.Exact is null))
                {
                    Exact = false;
                }

                Add($"{name}: {g} = 0 for {Variable} ∈ {found with { Roots = roots }}", null, "interval Newton method", roots.Any(root => root.Exact is null));
                cuts.AddRange(roots);
                return roots;
            }

            Expression? Formula(Expression g, RealRoot root)
            {
                // on a window of a periodic problem many waves per period have no closed form worth the search
                if (Period is not null && Oscillations(g, Variable, Period, factors: true) > MaxFormulaDegree)
                {
                    return null;
                }

                try
                {
                    // the equation is solved once for all its roots
                    var key = ExpressionText.Key(g);
                    if (!_solutions.TryGetValue(key, out var solutions))
                    {
                        _solutions[key] = solutions = ImmutableArray<Expression>.Empty;
                        _solutions[key] = solutions = [.. Mute(() => new EquationSolver().Solve(g, Variable)).Solutions];
                    }

                    return RealRoot.Match(solutions, root) ?? RealRoot.Match([.. solutions.Select(s => Member(s, root.Value)).OfType<Expression>()], root);
                }
                catch (Exception ex) when (ex is ArithmeticException or ArgumentException or InvalidOperationException or NotSupportedException or KeyNotFoundException) { return null; }
            }
        }

        // the member of a family b + pk next to the value
        private static Expression? Member(Expression family, Rational value)
        {
            string k = FunctionInversion.PeriodParameter;
            if (!family.GetVariables().Contains(k))
            {
                return null;
            }

            var first = Mute(() => family.Substitute(k, Expression.Constant(Rational.Zero)).Simplify());
            var second = Mute(() => family.Substitute(k, Expression.Constant(Rational.One)).Simplify());
            if (!first.GetVariables().IsEmpty || !second.GetVariables().IsEmpty)
            {
                return null;
            }

            var step = RealOrder.Value(second) - RealOrder.Value(first);
            return step.IsZero ? null
                : Mute(() => family.Substitute(k, Expression.Constant(Rational.Floor((value - RealOrder.Value(first)) / step + Rational.Half))).Simplify());
        }

        // W(-1/e) = -1 on both real branches, which interval arithmetic cannot decide at the irrational end of the domain;
        // W_-1 is not defined where its argument is 0
        private Expression AtBranchPoints(Expression e, Expression point, ref bool outside)
        {
            if (e is FunctionExpression { FunctionName: KnownFunctions.LambertW or KnownFunctions.LambertWm1 } w && Has(w.Argument))
            {
                var argument = w.Argument.Substitute(Variable, point).Simplify();
                if (w.FunctionName == KnownFunctions.LambertWm1 && argument.IsZero)
                {
                    outside = true;
                }
                else if ((argument + Expression.Constant(Rational.One) / Expression.E).Simplify().IsZero)
                {
                    return C(-Rational.One);
                }
            }

            var children = e.GetChildren();
            if (children.Count == 0)
            {
                return e;
            }

            var replaced = new Expression[children.Count];
            for (int i = 0; i < children.Count; i++)
            {
                replaced[i] = AtBranchPoints(children[i], point, ref outside);
            }

            return replaced.SequenceEqual(children) ? e : e.WithChildren([.. replaced]);
        }

        // functions whose roots are the poles and the ends of the domain
        private IEnumerable<(Expression G, string Name)> Borders(Expression e)
        {
            if (!Has(e))
            {
                yield break;
            }

            switch (e)
            {
                case DivideExpression d when Has(d.Right): yield return (d.Right, "Zeros of the denominator"); break;
                case PowerExpression { Exponent: ConstantExpression { Value: { IsInteger: true, IsNegative: false } } }: break;
                case PowerExpression p when Has(p.Base): yield return (p.Base, "Ends of the domain"); break;
                case FunctionExpression { FunctionName: KnownFunctions.Sqrt or KnownFunctions.Ln or "log" or KnownFunctions.Log10 or KnownFunctions.Log2 } l: yield return (l.Argument, "Ends of the domain"); break;
                case FunctionExpression { FunctionName: KnownFunctions.Tan or KnownFunctions.Sec } c: yield return (Expression.Cos(c.Argument), "Poles"); break;
                case FunctionExpression { FunctionName: KnownFunctions.Cot or KnownFunctions.Csc } s: yield return (Expression.Sin(s.Argument), "Poles"); break;
                case FunctionExpression { FunctionName: KnownFunctions.Coth or KnownFunctions.Csch or KnownFunctions.Acsch } h: yield return (h.Argument, "Poles"); break;
                case FunctionExpression { FunctionName: KnownFunctions.Acosh or "acosh" or "arccosh" } h: yield return (h.Argument - 1, "Ends of the domain"); break;
                case FunctionExpression { FunctionName: KnownFunctions.Asech } h:
                    yield return (h.Argument, "Ends of the domain");
                    yield return (h.Argument - 1, "Ends of the domain");
                    break;
                case FunctionExpression { FunctionName: KnownFunctions.Atanh or "atanh" or "arctanh" or KnownFunctions.Acoth or KnownFunctions.Asec or KnownFunctions.Acsc } a:
                    yield return (a.Argument - 1, "Ends of the domain");
                    yield return (a.Argument + 1, "Ends of the domain");
                    break;
                case FunctionExpression { FunctionName: "arcsin" or KnownFunctions.Asin or "arccos" or KnownFunctions.Acos } a:
                    yield return (a.Argument - 1, "Ends of the domain");
                    yield return (a.Argument + 1, "Ends of the domain");
                    break;
                case FunctionExpression { FunctionName: KnownFunctions.LambertW or KnownFunctions.LambertWm1 } w:
                    yield return (w.Argument + Expression.Constant(Rational.One) / Expression.E, "Ends of the domain");
                    if (w.FunctionName == KnownFunctions.LambertWm1)
                    {
                        yield return (w.Argument, "Ends of the domain");
                    }

                    break;
            }
            foreach (var child in e.GetChildren())
            {
                foreach (var border in Borders(child))
                {
                    yield return border;
                }
            }
        }

        // ---- rational functions: sign chart -------------------------------------------------------

        private IntervalSet SolveRational(Expression f, InequalityKind kind)
        {
            var conv = new Converter(this);
            var rf = conv.Convert(f);
            if (rf is null)
            {
                // a linear inequality with irrational constant coefficients: a x + b R 0 has the exact boundary -b/a
                if (TryLinearSymbolic(f, kind) is { } linear)
                {
                    return linear;
                }

                throw new NotSupportedException($"'{f}' is not a rational function of {Variable} (only polynomials, quotients, abs and square roots are supported).");
            }
            if (conv.Approximated)
            {
                if (TryLinearSymbolic(f, kind) is { } linear)
                {
                    return linear;
                }

                Exact = false;
                Add("Irrational constant coefficients are replaced by rational approximations", null, approximate: true);
            }
            var (p, q) = rf.Value;
            var excluded = conv.Excluded;
            Method(InequalityMethod.SignChart);
            var chart = SignChart(p, q, excluded, kind);
            // with rounded coefficients the ends are not those of the inequality as written
            return conv.Approximated ? IntervalSet.Of(chart.Intervals.Select(i => i with { Lower = Rounded(i.Lower), Upper = Rounded(i.Upper) })) : chart;

            Expression? Rounded(Expression? end) => end is null ? null : ConstantExpression.Approximately(RealOrder.Value(end));
        }

        private IntervalSet? TryLinearSymbolic(Expression f, InequalityKind kind)
        {
            var coeffs = Mute(() => PolynomialSolver.Coefficients(f, Variable));
            if (coeffs is null || coeffs.Keys.Any(k => k > 1) || !coeffs.ContainsKey(1))
            {
                return null;
            }

            var a = coeffs[1];
            var b = coeffs.GetValueOrDefault(0) ?? C(0);
            if (!a.GetVariables().IsEmpty || !b.GetVariables().IsEmpty)
            {
                return null;
            }

            var aValue = a.Evaluate(Context.WithDigits(60));
            if (Rational.Abs(aValue) < new Rational(BigInteger.One, BigInteger.Pow(10, 40)))
            {
                return null;
            }

            Method(InequalityMethod.Linear);
            var root = Mute(() => (-b / a).Simplify());
            var k = aValue.IsNegative ? Flip(kind) : kind;
            Add(aValue.IsNegative ? "Linear inequality a x + b R 0 with a < 0: divide by a and reverse the relation"
                                  : "Linear inequality a x + b R 0 with a > 0: divide by a",
                $"{Mute(() => X.ToLatex())} {LatexSymbol(k)} {Mute(() => root.ToLatex())}", "linear inequality");
            return k switch
            {
                InequalityKind.Less => IntervalSet.Of(RealInterval.LessThan(root)),
                InequalityKind.LessOrEqual => IntervalSet.Of(RealInterval.AtMost(root)),
                InequalityKind.Greater => IntervalSet.Of(RealInterval.GreaterThan(root)),
                InequalityKind.GreaterOrEqual => IntervalSet.Of(RealInterval.AtLeast(root)),
                _ => IntervalSet.Of(RealInterval.LessThan(root), RealInterval.GreaterThan(root)),
            };
        }

        /// <summary>A real critical point: an exact rational, or an irrational root isolated in $(lo, hi]$.</summary>
        private sealed class Critical
        {
            public Rational Lo, Hi;
            public bool IsRational;
            public Expression Value = C(0);
            public bool ValueExact = true;
            public int NumeratorMultiplicity;
            public bool Excluded;
            public Rational Upper => IsRational ? Lo : Hi;
        }

        private IntervalSet SignChart(Polynomial<Rational> p, Polynomial<Rational> q, List<Polynomial<Rational>> excluded, InequalityKind kind)
        {
            var x = X;
            if (p.IsZero)
            {
                Add("The expression is identically zero where it is defined", null);
            }
            var pFactors = p.SquarefreeFactorization();
            var qFactors = q.SquarefreeFactorization();
            var exFactors = excluded.SelectMany(e => e.SquarefreeFactorization()).Select(t => t.Factor).ToList();
            {
                string Factored(Rational lc, List<(Polynomial<Rational> Factor, int Multiplicity)> fs)
                {
                    if (fs.Count == 1 && lc.IsOne && fs[0].Multiplicity == 1)
                    {
                        return Mute(() => fs[0].Factor.ToExpression(x).ToLatex());
                    }

                    var parts = new List<string>();
                    if (fs.Count == 0 || !lc.IsOne)
                    {
                        parts.Add(LatexFormatter.Format(lc));
                    }

                    foreach (var (fac, m) in fs)
                    {
                        var t = Mute(() => fac.ToExpression(x).ToLatex());
                        parts.Add(m == 1 ? $"\\left({t}\\right)" : $"\\left({t}\\right)^{{{m}}}");
                    }
                    return string.Join(" \\cdot ", parts);
                }
                var num = p.IsZero ? "0" : Factored(p.LeadingCoefficient, pFactors);
                var latex = q.IsConstant && q.LeadingCoefficient.IsOne ? num : $"\\frac{{{num}}}{{{Factored(q.LeadingCoefficient, qFactors)}}}";
                Add("Factor numerator and denominator into squarefree factors", $"{latex} {LatexSymbol(kind)} 0", "squarefree factorisation");
            }

            // all critical points: roots of the squarefree part of p * q * excluded
            var all = (p.IsZero ? Polynomial.Of(1) : p) * q;
            foreach (var e in exFactors)
            {
                all *= e;
            }

            var s = all.SquarefreePart();
            var crit = new List<Critical>();
            var rationalRoots = s.RationalRoots();
            var rest = s;
            foreach (var r in rationalRoots)
            {
                rest /= Polynomial.Linear(r);
            }

            foreach (var r in rationalRoots)
            {
                crit.Add(new Critical { Lo = r, Hi = r, IsRational = true, Value = C(r) });
            }

            if (!rest.IsConstant)
            {
                var sturm = rest.SturmSequence();
                foreach (var (lo0, hi0) in rest.IsolateRoots())
                {
                    var (lo, hi) = (lo0, hi0);
                    while (rationalRoots.Any(r => r >= lo && r <= hi))
                    {
                        (lo, hi) = rest.Refine(sturm, lo, hi);
                    }

                    crit.Add(new Critical { Lo = lo, Hi = hi });
                }
            }
            crit.Sort((a, b) => a.Lo.CompareTo(b.Lo));

            bool Vanishes(Polynomial<Rational> poly, Critical c) =>
                c.IsRational ? poly.SignAt(c.Lo) == 0 : Polynomial.CountRoots(poly.SturmSequence(), c.Lo, c.Hi) > 0;

            foreach (var c in crit)
            {
                c.NumeratorMultiplicity = p.IsZero ? 0 : pFactors.Where(t => Vanishes(t.Factor, c)).Select(t => t.Multiplicity).DefaultIfEmpty(0).Max();
                c.Excluded = qFactors.Any(t => Vanishes(t.Factor, c)) || exFactors.Any(e => Vanishes(e, c));
                if (!c.IsRational)
                {
                    ResolveIrrational(c, s, rest, pFactors.Select(t => t.Factor).Concat(qFactors.Select(t => t.Factor)).Concat(exFactors));
                }
            }

            var zeros = crit.Where(c => c.NumeratorMultiplicity > 0 && !c.Excluded).ToList();
            var poles = crit.Where(c => c.Excluded).ToList();
            string List(IEnumerable<Critical> cs, bool withMultiplicity) => string.Join(", ", cs.Select(c =>
                $"{Mute(() => x.ToLatex())} {(c.ValueExact ? "=" : "\\approx")} {Mute(() => c.Value.ToLatex())}" +
                (withMultiplicity && c.NumeratorMultiplicity > 1 ? $" \\ (\\text{{multiplicity }} {c.NumeratorMultiplicity})" : "")));
            if (!p.IsZero)
            {
                Add(zeros.Count == 0 ? "The numerator has no real roots in the domain" : "Real roots of the numerator", zeros.Count == 0 ? null : List(zeros, true), "roots");
            }

            if (poles.Count > 0)
            {
                Add("Poles and points outside the domain (excluded)", List(poles, false), "domain");
            }

            foreach (var c in zeros.Where(c => c.NumeratorMultiplicity % 2 == 0))
            {
                Add($"The root {c.Value} has even multiplicity {c.NumeratorMultiplicity}: the sign does not change there", null, "multiplicity");
            }

            // test points strictly between consecutive critical points
            var tests = new List<Rational>();
            if (crit.Count == 0)
            {
                tests.Add(Rational.Zero);
            }
            else
            {
                tests.Add(Rational.Floor(crit[0].Lo) - 1);
                for (int k = 0; k + 1 < crit.Count; k++)
                {
                    tests.Add((crit[k].Upper + crit[k + 1].Lo) / 2);
                }

                tests.Add(Rational.Ceiling(crit[^1].Upper) + 1);
            }
            int SignF(Rational t) => p.SignAt(t) * q.SignAt(t);
            var gapSigns = tests.Select(SignF).ToList();

            bool Wanted(int sign) => kind switch
            {
                InequalityKind.Less => sign < 0,
                InequalityKind.LessOrEqual => sign <= 0,
                InequalityKind.Greater => sign > 0,
                InequalityKind.GreaterOrEqual => sign >= 0,
                _ => sign != 0,
            };

            Add("Sign chart (sign of each factor on the intervals between the critical points)", SignChartLatex(crit, tests, gapSigns, pFactors, qFactors, p, q), "sign chart");

            var parts = new List<RealInterval>();
            for (int k = 0; k < tests.Count; k++)
            {
                if (!Wanted(gapSigns[k]))
                {
                    continue;
                }

                Expression? lo = k == 0 ? null : crit[k - 1].Value;
                Expression? hi = k == crit.Count ? null : crit[k].Value;
                parts.Add(new RealInterval(lo, false, hi, false));
            }
            foreach (var c in crit)
            {
                if (!c.Excluded && c.NumeratorMultiplicity > 0 && Wanted(0))
                {
                    parts.Add(RealInterval.Point(c.Value));
                }
            }

            if (p.IsZero && Wanted(0))
            {
                // f = 0 wherever defined
                parts.Clear();
                for (int k = 0; k < tests.Count; k++)
                {
                    parts.Add(new RealInterval(k == 0 ? null : crit[k - 1].Value, false, k == crit.Count ? null : crit[k].Value, false));
                }
            }
            var result = IntervalSet.Of(parts);
            Add($"Collect the intervals where the sign satisfies {Symbol(kind)} 0", result.ToLatex());
            return result;
        }

        private string SignChartLatex(List<Critical> crit, List<Rational> tests, List<int> gapSigns,
            List<(Polynomial<Rational> Factor, int Multiplicity)> pFactors, List<(Polynomial<Rational> Factor, int Multiplicity)> qFactors,
            Polynomial<Rational> p, Polynomial<Rational> q)
        {
            static string Sym(int s) => s > 0 ? "+" : s < 0 ? "-" : "0";
            var cols = new List<string>();
            var x = X;
            for (int k = 0; k < tests.Count; k++)
            {
                var lo = k == 0 ? "-\\infty" : Mute(() => crit[k - 1].Value.ToLatex());
                var hi = k == crit.Count ? "\\infty" : Mute(() => crit[k].Value.ToLatex());
                cols.Add($"({lo}, {hi})");
                if (k < crit.Count)
                {
                    cols.Add(Mute(() => crit[k].Value.ToLatex()));
                }
            }
            var sb = new StringBuilder();
            sb.Append("\\begin{array}{c|").Append(new string('c', cols.Count)).Append("}\n");
            sb.Append(Mute(() => x.ToLatex())).Append(" & ").Append(string.Join(" & ", cols)).Append(" \\\\ \\hline\n");
            void Row(string label, Func<Rational, int> sign, Func<Critical, string> atPoint)
            {
                var cells = new List<string>();
                for (int k = 0; k < tests.Count; k++)
                {
                    cells.Add(Sym(sign(tests[k])));
                    if (k < crit.Count)
                    {
                        cells.Add(atPoint(crit[k]));
                    }
                }
                sb.Append(label).Append(" & ").Append(string.Join(" & ", cells)).Append(" \\\\\n");
            }
            foreach (var (fac, m) in pFactors.Concat(qFactors))
            {
                var tex = Mute(() => fac.ToExpression(x).ToLatex());
                var label = m == 1 ? tex : $"\\left({tex}\\right)^{{{m}}}";
                var power = fac.Pow(m);
                Row(label, t => power.SignAt(t), c =>
                    (c.IsRational ? fac.SignAt(c.Lo) == 0 : Polynomial.CountRoots(fac.SturmSequence(), c.Lo, c.Hi) > 0)
                        ? "0" : Sym(power.SignAt(c.IsRational ? c.Lo : c.Hi)));
            }
            Row("f", t => p.SignAt(t) * q.SignAt(t), c => c.Excluded ? "\\text{n.d.}" : "0");
            sb.Append("\\end{array}");
            return sb.ToString();
        }

        /// <summary>Finds the exact formula of an irrational root, or approximates it.</summary>
        /// <remarks>
        /// The isolating interval $(lo, hi]$ contains exactly one root of every source polynomial that vanishes in it.
        /// The real root formulas of the source are evaluated once (to the 60 digits that also order the interval endpoints); the interval is bisected only until
        /// exactly one formula value lies in it with a margin $\delta$ far above the evaluation error and no other value
        /// lies within $\delta$ of it. Usually the isolating interval already separates the formulas, so no bisection
        /// (with ever longer dyadic endpoints) is needed.
        /// </remarks>
        private void ResolveIrrational(Critical c, Polynomial<Rational> s, Polynomial<Rational> rest, IEnumerable<Polynomial<Rational>> sources)
        {
            var sturm = rest.SturmSequence();
            var tiny = new Rational(BigInteger.One, BigInteger.Pow(10, 25));
            var source = sources
                .Select(WithoutRationalRoots)
                .Where(src => !src.IsConstant && Polynomial.CountRoots(src.SturmSequence(), c.Lo, c.Hi) > 0)
                .OrderBy(src => src.Degree)
                .FirstOrDefault();
            if (source is not null && source.Degree <= 4)
            {
                if (!_rootFormulas.TryGetValue(source, out var candidates))
                {
                    candidates = [];
                    foreach (var cand in Mute(() => PolynomialSolver.Solve(source.ToExpression(X), Variable))?.Roots
                        .Where(r => !r.GetVariables().Contains("i") && r.GetVariables().IsEmpty) ?? [])
                    {
                        try { candidates.Add((cand, RealOrder.Value(cand))); }
                        catch (Exception ex) when (ex is ArithmeticException or ArgumentException or InvalidOperationException or NotSupportedException) { }
                    }
                    _rootFormulas[source] = candidates;
                }
                var margin = new Rational(BigInteger.One, BigInteger.Pow(10, 40));
                while (true)
                {
                    int inside = 0, near = 0;
                    Expression? hit = null;
                    foreach (var (cand, v) in candidates)
                    {
                        var av = Rational.Abs(v);
                        var delta = av > Rational.One ? margin * av : margin;
                        if (v > c.Lo - delta && v <= c.Hi + delta)
                        {
                            near++;
                        }

                        if (v > c.Lo + delta && v <= c.Hi - delta) { inside++; hit = cand; }
                    }
                    if (inside == 1 && near == 1) { c.Value = hit!; return; }
                    if (near == 0)
                    {
                        break;
                    }

                    if (c.Hi - c.Lo <= tiny)
                    {
                        // formulas closer than the margin: take the one whose value lies in the interval
                        foreach (var (cand, v) in candidates)
                        {
                            if (v > c.Lo && v <= c.Hi) { c.Value = cand; return; }
                        }

                        break;
                    }
                    (c.Lo, c.Hi) = rest.Refine(sturm, c.Lo, c.Hi);
                }
            }
            // an irreducible source of degree >= 5: the root is the exact RootOf(source, k), k = number of real roots of the
            // source up to Lo (the real roots come first in the numbering of RootOf, in increasing order)
            if (source is not null && source.Degree >= 5
                && PolynomialRoots.Factor(source.Coefficients).Factors is [{ Multiplicity: 1, IsIrreducible: true } only] && only.Degree == source.Degree)
            {
                var bound = source.RootBound();
                int k = Polynomial.CountRoots(source.SturmSequence(), -bound, c.Lo);
                c.Value = new RootOfExpression(source.Coefficients, k);
                Add($"No solution formula for this root of the irreducible {Mute(() => source.ToExpression(X).ToString())}: keep it exactly as its real root number {k + 1}",
                    $"{Mute(() => X.ToLatex())} = {Mute(() => c.Value.ToLatex())}", "RootOf");
                return;
            }
            // numerical root isolation: refine to the requested digits
            var eps = new Rational(BigInteger.One, BigInteger.Pow(10, Context.Digits + 2));
            while (c.Hi - c.Lo > eps)
            {
                (c.Lo, c.Hi) = rest.Refine(sturm, c.Lo, c.Hi);
            }

            var mid = (c.Lo + c.Hi) / 2;
            var scale = BigInteger.Pow(10, Context.Digits);
            c.Value = ConstantExpression.Approximately(Rational.Round(mid * new Rational(scale)) / new Rational(scale));
            c.ValueExact = false;
            Exact = false;
            Method(InequalityMethod.NumericalRootIsolation);
            Add($"No solution formula for this root of {Mute(() => source?.ToExpression(X).ToString() ?? s.ToExpression(X).ToString())}: isolate it with Sturm's theorem and bisection",
                $"{Mute(() => X.ToLatex())} \\approx {Mute(() => c.Value.ToLatex())}", "Sturm's theorem", approximate: true);
        }
    }

    /// <summary>Converts an expression into an unreduced quotient $P/Q$ of rational polynomials, collecting the polynomials whose zeros are excluded.</summary>
    private sealed class Converter(Run run)
    {
        public readonly List<Polynomial<Rational>> Excluded = [];
        public bool Approximated;

        public (Polynomial<Rational> P, Polynomial<Rational> Q)? Convert(Expression e)
        {
            if (!e.GetVariables().Contains(run.Variable))
            {
                var simplified = Mute(() => e.Simplify());
                if (simplified is ConstantExpression { Value: var v })
                {
                    return (Polynomial.Of(v), Polynomial.Of(1));
                }

                if (!simplified.GetVariables().IsEmpty)
                {
                    return null;
                }

                try
                {
                    var approx = simplified.Evaluate(run.Context);
                    // a value that drowns in the error of the evaluation: its sign decides, more digits give its size
                    if (Rational.Abs(approx) < new Rational(BigInteger.One, BigInteger.Pow(10, 20))
                        && BallEvaluator.Sign(simplified, run.Context, compared: true) is var sign)
                    {
                        approx = sign == NumberSign.Zero ? Rational.Zero : simplified.Evaluate(run.Context.WithDigits(600));
                        if (sign == NumberSign.Undecided || approx.IsZero != (sign == NumberSign.Zero))
                        {
                            return null;
                        }
                    }

                    Approximated = true;
                    return (Polynomial.Of(approx), Polynomial.Of(1));
                }
                catch (ArithmeticException) { return null; }
            }
            switch (e)
            {
                case VariableExpression:
                    return (Polynomial.X, Polynomial.Of(1));
                case NegateExpression n:
                    return Convert(n.Operand) is var (p, q) ? (-p, q) : null;
                case AddExpression or SubtractExpression:
                    {
                        var bin = (BinaryExpression)e;
                        if (Convert(bin.Left) is not var (a, b) || Convert(bin.Right) is not var (c, d))
                        {
                            return null;
                        }

                        bool add = e is AddExpression;
                        if (b.Equals(d))
                        {
                            return (add ? a + c : a - c, b);
                        }

                        return (add ? a * d + c * b : a * d - c * b, b * d);
                    }
                case MultiplyExpression m:
                    {
                        if (Convert(m.Left) is not var (a, b) || Convert(m.Right) is not var (c, d))
                        {
                            return null;
                        }

                        return (a * c, b * d);
                    }
                case DivideExpression dv:
                    {
                        if (Convert(dv.Left) is not var (a, b) || Convert(dv.Right) is not var (c, d))
                        {
                            return null;
                        }

                        if (c.IsZero)
                        {
                            throw new DivideByZeroException($"Division by zero in '{e}'.");
                        }

                        Excluded.Add(d);
                        return (a * d, b * c);
                    }
                case PowerExpression { Exponent: ConstantExpression { Value: var ex } } pw when ex.IsInteger && BigInteger.Abs(ex.Numerator) <= 64:
                    {
                        if (Convert(pw.Base) is not var (a, b))
                        {
                            return null;
                        }

                        int n = (int)ex.Numerator;
                        if (n >= 0)
                        {
                            return (a.Pow(n), b.Pow(n));
                        }

                        if (a.IsZero)
                        {
                            throw new DivideByZeroException($"Division by zero in '{e}'.");
                        }

                        Excluded.Add(b);
                        return (b.Pow(-n), a.Pow(-n));
                    }
                default:
                    return null;
            }
        }
    }
}
