#nullable enable

using System.Collections.Immutable;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Core.Solving;

namespace AxiomSharp.Core.Expressions;

/// <summary>The relation of a <see cref="Condition.Relation"/> condition.</summary>
public enum RelationKind
{
    /// <summary>$a &lt; b$</summary>
    Less,
    /// <summary>$a \le b$</summary>
    LessOrEqual,
    /// <summary>$a &gt; b$</summary>
    Greater,
    /// <summary>$a \ge b$</summary>
    GreaterOrEqual,
    /// <summary>$a = b$</summary>
    Equal,
    /// <summary>$a \ne b$</summary>
    NotEqual,
}

/// <summary>
/// A symbolic statement about expressions: a relation (<c>x &gt; 0</c>, <c>x.EqualTo(3)</c>) or a combination with
/// <c>&amp;</c>, <c>|</c> and <c>!</c>. Conditions are data, not C# booleans: the solver and the domain machinery can
/// analyse them (<c>v =&gt; v &gt; 100 &amp; v &lt; 200</c> is the interval $(100, 200)$).
/// </summary>
/// <remarks>
/// <code>
/// Condition c = (x > 0) &amp; (x &lt; 10);   // relational operators on Expression build conditions
/// Condition d = y.NotEqualTo(0);         // equality has no operator: EqualTo / NotEqualTo
/// bool ok = c.Holds(x.Is(3));            // evaluate with bound values
/// </code>
/// <para>Use <c>&amp;</c> and <c>|</c>; <c>&amp;&amp;</c> and <c>||</c> build the same conditions (see below).
/// <c>&gt;</c> binds tighter than <c>&amp;</c>, so <c>x &gt; 0 &amp; x &lt; 10</c> also works.</para>
/// <para><b>Truth value.</b> A <em>closed</em> condition (no free symbols) can be used as a C# condition:
/// <c>if (Expression.Pi &lt; 4)</c>, <c>if (Expression.Sqrt(2).EqualTo(Expression.Sqrt(2)))</c>. It is decided exactly where
/// possible (exact rational comparison, otherwise a numerical enclosure with a safety margin, see
/// <see cref="Decide"/>); the answer is never wrong. A condition with free symbols, or one that cannot be decided within
/// the working precision (a difference below $10^{-20}$ that is not provably zero, an undefined value such as $1/0$), is
/// neither true nor false: <c>if (c)</c> takes the else branch and <c>if (!(c))</c> does as well (use <see cref="Decide"/>
/// to tell the cases apart). There is deliberately no implicit conversion to <see cref="bool"/>: it would hijack the
/// <c>Console.WriteLine(bool)</c> and <c>StringBuilder.Append(bool)</c> overloads.
/// <c>&amp;&amp;</c> and <c>||</c> keep building conditions: a decided left operand short-circuits (to a result equivalent
/// to the full condition), everything else is combined with <c>&amp;</c> / <c>|</c>.</para>
/// <para><c>==</c> stays structural equality (a <see cref="bool"/>); the equation $a = b$ is <c>a.EqualTo(b)</c>.</para>
/// </remarks>
public abstract record Condition : IMathFormattable
{
    /// <summary>The condition that always holds.</summary>
    public static Condition True { get; } = new Constant(true);

    /// <summary>The condition that never holds.</summary>
    public static Condition False { get; } = new Constant(false);

    /// <summary>Both hold.</summary>
    public static Condition operator &(Condition a, Condition b) => And(a, b);

    /// <summary>At least one holds.</summary>
    public static Condition operator |(Condition a, Condition b) => Or(a, b);

    /// <summary>The condition does not hold.</summary>
    public static Condition operator !(Condition a) => Not(a);

    /// <summary>
    /// <c>true</c> exactly when the condition is closed and provably holds (see <see cref="Decide"/>). Together with
    /// <c>operator false</c> this enables <c>if (c)</c> and makes <c>&amp;&amp;</c> / <c>||</c> build conditions.
    /// </summary>
    public static bool operator true(Condition? operand) => operand?.Decide() == true;

    /// <summary>Counterpart of the <c>true</c> operator: <c>true</c> exactly when the condition is closed and provably fails.</summary>
    public static bool operator false(Condition? operand) => operand?.Decide() == false;

    /// <summary>
    /// The truth value of the condition if it has one: <c>true</c> or <c>false</c> for a closed condition that can be
    /// decided, otherwise <c>null</c> (free symbols, undefined values, or a difference that is too close to zero to
    /// separate from rounding).
    /// </summary>
    /// <remarks>
    /// A relation $a \mathrel{R} b$ without symbols is first decided through <see cref="NumberSystems.Real"/>: exact
    /// forms (rationals and surd sums, so $\sqrt2\cdot\sqrt2 = 2$ holds) compare exactly, other values by rigorous
    /// enclosures up to 100 digits. If that fails (a function without a <c>Real</c> form, or enclosures that do not
    /// separate), the difference $a - b$ is evaluated with a bound of its error and more digits, up to 2000, until the
    /// bound excludes 0 or $a = b$ is proved; else the relation is undecidable here.
    /// </remarks>
    public bool? Decide() => DecideCore();

    internal abstract bool? DecideCore();

    /// <summary>Both hold (constants are folded).</summary>
    public static Condition And(Condition a, Condition b) => (a, b) switch
    {
        (Constant { Value: true }, _) => b,
        (_, Constant { Value: true }) => a,
        (Constant { Value: false }, _) or (_, Constant { Value: false }) => False,
        _ when a.Equals(b) => a,
        _ => new Conjunction(a, b),
    };

    /// <summary>At least one holds (constants are folded).</summary>
    public static Condition Or(Condition a, Condition b) => (a, b) switch
    {
        (Constant { Value: false }, _) => b,
        (_, Constant { Value: false }) => a,
        (Constant { Value: true }, _) or (_, Constant { Value: true }) => True,
        _ when a.Equals(b) => a,
        _ => new Disjunction(a, b),
    };

    /// <summary>No two of the values are equal: <c>Condition.AllDifferent(x, y, z)</c>, <c>Condition.AllDifferent(row)</c>.</summary>
    public static Condition AllDifferent(params Expression[] values)
    {
        ArgumentNullException.ThrowIfNull(values);
        var result = True;
        for (int i = 1; i < values.Length; i++)
        {
            for (int j = 0; j < i; j++)
            {
                result &= values[j].NotEqualTo(values[i]);
            }
        }

        return result;
    }

    /// <summary>No two of the values are equal: <c>Condition.AllDifferent(queens.Select((q, row) =&gt; q + row))</c>.</summary>
    public static Condition AllDifferent(IEnumerable<Expression> values) => AllDifferent([.. values]);

    /// <summary>$a \Rightarrow b$, written as $\lnot a \lor b$.</summary>
    public Condition Implies(Condition other) => Or(Not(this), other);

    /// <summary>$a \Rightarrow b$ for a yes-or-no variable $b$.</summary>
    public Condition Implies(VariableExpression other) => Implies(other.IsTrue());

    /// <summary>$a \Leftrightarrow b$: both hold or neither does.</summary>
    public Condition IsEquivalentTo(Condition other) => And(Implies(other), other.Implies(this));

    /// <summary>Negation; a relation is negated by flipping its operator.</summary>
    public static Condition Not(Condition a) => a switch
    {
        Constant c => c.Value ? False : True,
        Negation n => n.Operand,
        Relation r => r with { Kind = Flip(r.Kind) },
        _ => new Negation(a),
    };

    /// <summary>Evaluates the condition with the given values (all symbols must be bound).</summary>
    /// <exception cref="AccuracyException">Two sides differ by so little that neither a sign nor equality can be proved.</exception>
    public bool Holds(params ReadOnlySpan<Binding> bindings) => Holds(EvaluationContext.Of(bindings));

    /// <summary>Evaluates the condition with values by name.</summary>
    public abstract bool Holds(IReadOnlyDictionary<string, Rational> values);

    // sides closer than this are compared by the proved sign of their difference
    private protected static readonly Rational Close = new(1, System.Numerics.BigInteger.Pow(10, 25));

    /// <summary>The symbols the condition mentions.</summary>
    public IReadOnlyList<Symbol> Symbols
    {
        get
        {
            var set = new List<Symbol>();
            Collect(set);
            return set;
        }
    }

    internal abstract void Collect(List<Symbol> into);

    /// <summary>Substitutes an expression for a variable (by name) in every relation.</summary>
    public abstract Condition Substitute(string variable, Expression replacement);

    /// <summary>Replaces a typed variable by <paramref name="replacement"/>.</summary>
    public Condition Substitute(VariableExpression variable, Expression replacement) => Substitute(variable.Name, replacement);

    /// <summary>Replaces symbols by identity.</summary>
    internal Condition ReplaceSymbols(IReadOnlyDictionary<Symbol, Expression> map) => this switch
    {
        Relation r => r with { Left = r.Left.ReplaceSymbols(map), Right = r.Right.ReplaceSymbols(map) },
        Conjunction c => And(c.Left.ReplaceSymbols(map), c.Right.ReplaceSymbols(map)),
        Disjunction d => Or(d.Left.ReplaceSymbols(map), d.Right.ReplaceSymbols(map)),
        Negation n => Not(n.Operand.ReplaceSymbols(map)),
        _ => this,
    };

    /// <summary>
    /// Decides the condition where it is determined by the known ranges of its symbols (declared domains, guards and
    /// ambient assumptions, see <see cref="Assumptions"/>): <see cref="True"/> or <see cref="False"/> when proven,
    /// otherwise a simplified condition (<c>1/y &gt; 0</c> becomes <c>y &gt; 0</c>).
    /// </summary>
    public abstract Condition Simplify();

    /// <summary>The condition in LaTeX.</summary>
    public abstract string ToLatex();

    /// <summary>Plain text, e.g. <c>x &gt; 0 ∧ y ≠ 0</c>.</summary>
    public sealed override string ToString() => SymbolNaming.Run(Format);

    internal abstract string Format();

    internal static RelationKind Flip(RelationKind k) => k switch
    {
        RelationKind.Less => RelationKind.GreaterOrEqual,
        RelationKind.LessOrEqual => RelationKind.Greater,
        RelationKind.Greater => RelationKind.LessOrEqual,
        RelationKind.GreaterOrEqual => RelationKind.Less,
        RelationKind.Equal => RelationKind.NotEqual,
        _ => RelationKind.Equal,
    };

    internal static string Sign(RelationKind k) => k switch
    {
        RelationKind.Less => "<",
        RelationKind.LessOrEqual => "≤",
        RelationKind.Greater => ">",
        RelationKind.GreaterOrEqual => "≥",
        RelationKind.Equal => "=",
        _ => "≠",
    };

    internal static string LatexSign(RelationKind k) => k switch
    {
        RelationKind.Less => "<",
        RelationKind.LessOrEqual => "\\le",
        RelationKind.Greater => ">",
        RelationKind.GreaterOrEqual => "\\ge",
        RelationKind.Equal => "=",
        _ => "\\ne",
    };

    /// <summary>
    /// The solution set of a condition in one variable as real intervals, or <c>null</c> if it mentions other symbols
    /// or cannot be reduced.
    /// </summary>
    /// <param name="variable">The variable.</param>
    public IntervalSet? ToIntervals(VariableExpression variable)
    {
        try { return Intervals(variable); }
        catch (Exception ex) when (ex is NotSupportedException or ArgumentException or InvalidOperationException) { return null; }
    }

    internal abstract IntervalSet? Intervals(VariableExpression variable);

    /// <summary>
    /// Solves the condition for the variable: the solution set as intervals (an equation gives its points), with the
    /// worked steps. <c>(x * x &lt; 4).Solve(x)</c> is $(-2, 2)$, <c>(x * x).EqualTo(4).Solve(x)</c> is $\{-2, 2\}$.
    /// The result is restricted to the domain and guards of the variable (see <see cref="InequalitySolver"/>).
    /// For $f = 0$ with the full <see cref="EquationSolver.SolutionResult"/> use <c>f.Solve(x)</c>.
    /// </summary>
    /// <exception cref="NotSupportedException">The condition cannot be reduced to one variable or is not supported by the solvers.</exception>
    public InequalityResult Solve(Expression variableExpression)
    {
        var variable = Expression.Var(variableExpression);
        using var index = PeriodIndex.Enter([variable], [this]);
        switch (this)
        {
            case Relation { Kind: RelationKind.Equal } eq:
                {
                    if (PiecewiseConditions.Solve(eq.Left - eq.Right, variable) is { } pieces)
                    {
                        return pieces;
                    }

                    var r = new EquationSolver().Solve(eq.Left - eq.Right, variable);
                    if (r.Method == SolutionMethod.Identity)
                    {
                        // both sides agree wherever they are defined; "at least" gives exactly that set
                        return InequalitySolver.Solve(eq.Left, InequalityKind.GreaterOrEqual, eq.Right, variable);
                    }

                    var given = (eq.Left - eq.Right).GetVariables();
                    // the solver also lists complex roots; only real ones belong to the solution set
                    ImmutableArray<Expression> real = [.. r.Solutions.Where(s => SystemDispatch.IsReal(s, eq.Left - eq.Right))];
                    if (real.Length < r.Solutions.Length
                        && r.Solutions.Except(real).Any(s => s.GetVariables().Any(v => v != "i" && v != variable.Name)))
                    {
                        throw new NotSupportedException($"Whether the solutions of '{eq}' are real depends on the letters in it.");
                    }

                    if (real.Any(s => !s.GetVariables().Except(given).IsEmpty))
                    {
                        // an integer parameter: infinitely many solutions, which are no union of finitely many intervals
                        return new InequalityResult(IntervalSet.Empty, r.IsExact, InequalityMethod.EquationSolver, r.TransformationSteps)
                        {
                            Description = r.Description,
                            Families = real,
                            Parameters = r.Parameters,
                            Requirements = r.Requirements,
                        };
                    }

                    if (!r.IsComplete && !SystemDispatch.IsDecided(eq.Left - eq.Right, variable.Name) && Proved(eq.Left - eq.Right, variable) is { } found)
                    {
                        // a proved root that an inverse function gives exactly is written that way
                        var roots = found.Roots.Select(p => p.Exact is null && RealRoot.Match(r.Solutions, p) is { } e ? p with { Exact = e } : p).ToList();
                        return new InequalityResult(IntervalSet.Points(roots.Select(p => p.ToExpression())), roots.All(p => p.Exact is not null), InequalityMethod.IntervalNewton, []);
                    }

                    // the empty set only with a proof: a solver that found nothing does not show that there is nothing
                    if (r.Solutions.IsEmpty && !r.IsExact)
                    {
                        throw new NotSupportedException($"The solutions of '{eq}' are not known: no method decided the equation (there may be infinitely many).");
                    }

                    return new InequalityResult(IntervalSet.Points(real), r.IsExact, InequalityMethod.EquationSolver, r.TransformationSteps) { Description = r.Description };
                }
            case Relation rel:
                return InequalitySolver.Solve(rel.Left, rel.Inequality, rel.Right, variable);
            default:
                // all conditions at once: one can bound the range in which the roots of another are searched
                var all = new List<Inequality>();
                if (Flatten(this))
                {
                    try { return InequalitySolver.SolveSystem(all, variable); }
                    catch (NotSupportedException) when (Periodic(this, variable))
                    {
                        // sin x > 1/2 and x > 0: the side that repeats and the bounds, each on its own. A side that cannot be
                        // solved alone leaves the reason for the whole system
                        try
                        {
                            if (PeriodicConditions.Combine(this, variable, mixed: true) is { } cut)
                            {
                                return cut;
                            }
                        }
                        catch (NotSupportedException)
                        {
                        }

                        throw;
                    }
                }

                // gamma(x) = c on x > 0: convexity gives the number of roots, which the equation on the whole line does not
                if (this is Conjunction conjunction && GammaEquation.Solve(conjunction, variable) is { } gamma)
                {
                    return gamma;
                }

                // periodic parts have no intervals: combined at once, so that no side is solved a second time
                if (Periodic(this, variable) && PeriodicConditions.Combine(this, variable) is { } repeating)
                {
                    return repeating;
                }

                return ToIntervals(variable) is { } set
                    ? new InequalityResult(set, true, InequalityMethod.ConditionCombination, [])
                    : PeriodicConditions.Combine(this, variable, mixed: true) ?? throw new NotSupportedException($"Cannot solve '{this}' for {variable}.{Letters(this, variable)}{InequalitySolver.LetterReason(Sides(this), variable.Name)}{InequalitySolver.PeriodReason(Sides(this), variable.Name)}");

                bool Flatten(Condition c)
                {
                    if (c is Conjunction both)
                    {
                        return Flatten(both.Left) && Flatten(both.Right);
                    }

                    if (c is not Relation { Kind: not RelationKind.Equal } r)
                    {
                        return false;
                    }

                    all.Add(new(r.Left, r.Inequality, r.Right));
                    return true;
                }
        }
    }

    // names the letters of a condition that could not be solved
    // the sides of all relations of a condition
    private static IEnumerable<Expression> Sides(Condition c) => c switch
    {
        Conjunction and => Sides(and.Left).Concat(Sides(and.Right)),
        Disjunction or => Sides(or.Left).Concat(Sides(or.Right)),
        Relation r => [r.Left, r.Right],
        _ => [],
    };

    private static string Letters(Condition c, VariableExpression variable)
    {
        var symbols = new List<Symbol>();
        c.Collect(symbols);
        var names = symbols.Where(s => s != variable.Symbol && s.Name is not null).Select(s => s.Name!).Distinct().Order(StringComparer.Ordinal).ToList();
        return names.Count == 0 ? string.Empty : $" It contains the letter{(names.Count == 1 ? string.Empty : "s")} {string.Join(", ", names)}.";
    }

    // whether a trigonometric function of the variable occurs in the condition
    private static bool Periodic(Condition c, VariableExpression variable)
    {
        return c switch
        {
            Conjunction and => Periodic(and.Left, variable) || Periodic(and.Right, variable),
            Disjunction or => Periodic(or.Left, variable) || Periodic(or.Right, variable),
            Relation r => Waves(r.Left) || Waves(r.Right),
            _ => false,
        };

        bool Waves(Expression e)
            => (e is FunctionExpression
            {
                FunctionName: KnownFunctions.Sin or KnownFunctions.Cos or KnownFunctions.Tan or KnownFunctions.Cot
                    or KnownFunctions.Sec or KnownFunctions.Csc,
            } wave && wave.Argument.GetVariables().Contains(variable.Name))
            || e.GetChildren().Any(Waves);
    }

    // all real roots of an equation that no exact method decides, or null
    private static RealRootSet? Proved(Expression f, VariableExpression variable)
    {
        try { return CertifiedRoots.Find(f, variable) is { IsComplete: true } found ? found : null; }
        catch (Exception e) when (e is NotSupportedException or ArgumentException) { return null; }
    }

    /// <summary>A constant condition.</summary>
    public sealed record Constant(bool Value) : Condition
    {
        /// <inheritdoc/>
        public override bool Holds(IReadOnlyDictionary<string, Rational> values) => Value;
        internal override void Collect(List<Symbol> into) { }
        internal override bool? DecideCore() => Value;
        /// <inheritdoc/>
        public override Condition Substitute(string variable, Expression replacement) => this;
        /// <inheritdoc/>
        public override Condition Simplify() => this;
        /// <inheritdoc/>
        public override string ToLatex() => Value ? "\\top" : "\\bot";
        internal override string Format() => Value ? "true" : "false";
        internal override IntervalSet? Intervals(VariableExpression variable) => Value ? IntervalSet.All : IntervalSet.Empty;
    }

    /// <summary>A relation <c>Left ⋈ Right</c>.</summary>
    public sealed record Relation(Expression Left, RelationKind Kind, Expression Right) : Condition
    {
        /// <inheritdoc/>
        public override bool Holds(IReadOnlyDictionary<string, Rational> values)
        {
            var (left, right) = (Left.Evaluate(values), Right.Evaluate(values));
            int c = left.CompareTo(right);
            // values this close may differ by rounding only, or be rounded to one number although they differ
            if (Rational.Abs(left - right) <= Close && !(Left.TryExact(values, 0, out _) && Right.TryExact(values, 0, out _)))
            {
                c = BallEvaluator.Sign(Left - Right, values, compared: true) switch
                {
                    NumberSign.Positive => 1,
                    NumberSign.Negative => -1,
                    NumberSign.Zero => 0,
                    _ => throw new AccuracyException($"It is not decided whether '{this}' holds: the sides are not told apart."),
                };
            }

            return Kind switch
            {
                RelationKind.Less => c < 0,
                RelationKind.LessOrEqual => c <= 0,
                RelationKind.Greater => c > 0,
                RelationKind.GreaterOrEqual => c >= 0,
                RelationKind.Equal => c == 0,
                _ => c != 0,
            };
        }

        internal override bool? DecideCore() => RelationDecision.Decide(this);

        internal override void Collect(List<Symbol> into)
        {
            foreach (var s in Left.GetSymbols().Concat(Right.GetSymbols()))
            {
                if (!into.Contains(s))
                {
                    into.Add(s);
                }
            }
        }

        /// <inheritdoc/>
        public override Condition Substitute(string variable, Expression replacement)
            => this with { Left = Left.Substitute(variable, replacement), Right = Right.Substitute(variable, replacement) };

        /// <inheritdoc/>
        public override Condition Simplify() => ConditionAnalysis.SimplifyRelation(this);

        /// <inheritdoc/>
        public override string ToLatex() => SymbolNaming.Run(() => $"{Left.ToLatex()} {LatexSign(Kind)} {Right.ToLatex()}");
        internal override string Format() => $"{Left} {Sign(Kind)} {Right}";

        internal InequalityKind Inequality => Kind switch
        {
            RelationKind.Less => InequalityKind.Less,
            RelationKind.LessOrEqual => InequalityKind.LessOrEqual,
            RelationKind.Greater => InequalityKind.Greater,
            RelationKind.GreaterOrEqual => InequalityKind.GreaterOrEqual,
            _ => InequalityKind.NotEqual,
        };

        internal override IntervalSet? Intervals(VariableExpression variable)
        {
            var symbols = new List<Symbol>();
            Collect(symbols);
            if (symbols.Any(s => s != variable.Symbol))
            {
                return null;
            }

            if (Kind == RelationKind.Equal)
            {
                using (Steps.Suppress())
                {
                    if (PiecewiseConditions.Solve(Left - Right, variable) is { } pieces)
                    {
                        return pieces.Families.IsDefaultOrEmpty ? pieces.Solution : null;
                    }

                    var sol = new EquationSolver().Solve(Left - Right, variable.Name);
                    if (sol.Method == SolutionMethod.Identity)
                    {
                        var everywhere = InequalitySolver.Solve(Left, InequalityKind.GreaterOrEqual, Right, Binding.NameOf(variable));
                        return everywhere.Periodic is null && everywhere.Mixture is null && everywhere.Shifted is null ? everywhere.Solution : null;
                    }

                    if (!sol.IsComplete && !SystemDispatch.IsDecided(Left - Right, variable.Name))
                    {
                        return Proved(Left - Right, variable) is { } found ? IntervalSet.Points(found.Roots.Select(p => p.ToExpression())) : null;
                    }

                    return sol.Solutions.All(s => s.IsConstant) && (!sol.Solutions.IsEmpty || sol.IsExact) ? IntervalSet.Points(sol.Solutions) : null;
                }
            }
            // By name: the symbol-based overload restricts the result to the domain of the variable, which is computed
            // from its guards through this method again (endless recursion while the guard cache is still empty).
            using (Steps.Suppress())
            {
                var solved = InequalitySolver.Solve(Left, Inequality, Right, Binding.NameOf(variable));
                return solved.Periodic is null && solved.Mixture is null && solved.Shifted is null ? solved.Solution : null;
            }
        }
    }

    /// <summary>Both operands hold.</summary>
    public sealed record Conjunction(Condition Left, Condition Right) : Condition
    {
        /// <inheritdoc/>
        public override bool Holds(IReadOnlyDictionary<string, Rational> values) => Left.Holds(values) && Right.Holds(values);
        internal override void Collect(List<Symbol> into) { Left.Collect(into); Right.Collect(into); }
        internal override bool? DecideCore()
        {
            var (a, b) = (Left.DecideCore(), Right.DecideCore());
            return a == false || b == false ? false : a == true && b == true ? true : null;
        }
        /// <inheritdoc/>
        public override Condition Substitute(string variable, Expression replacement) => And(Left.Substitute(variable, replacement), Right.Substitute(variable, replacement));
        /// <inheritdoc/>
        public override Condition Simplify() => And(Left.Simplify(), Right.Simplify());
        /// <inheritdoc/>
        public override string ToLatex() => $"{Left.ToLatex()} \\land {Right.ToLatex()}";
        internal override string Format() => $"{Left.Format()} ∧ {Right.Format()}";
        internal override IntervalSet? Intervals(VariableExpression variable)
            => Left.Intervals(variable) is { } a && Right.Intervals(variable) is { } b ? a.Intersect(b) : null;
    }

    /// <summary>At least one operand holds.</summary>
    public sealed record Disjunction(Condition Left, Condition Right) : Condition
    {
        /// <inheritdoc/>
        public override bool Holds(IReadOnlyDictionary<string, Rational> values) => Left.Holds(values) || Right.Holds(values);
        internal override void Collect(List<Symbol> into) { Left.Collect(into); Right.Collect(into); }
        internal override bool? DecideCore()
        {
            var (a, b) = (Left.DecideCore(), Right.DecideCore());
            return a == true || b == true ? true : a == false && b == false ? false : null;
        }
        /// <inheritdoc/>
        public override Condition Substitute(string variable, Expression replacement) => Or(Left.Substitute(variable, replacement), Right.Substitute(variable, replacement));
        /// <inheritdoc/>
        public override Condition Simplify() => Or(Left.Simplify(), Right.Simplify());
        /// <inheritdoc/>
        public override string ToLatex() => $"{Left.ToLatex()} \\lor {Right.ToLatex()}";
        internal override string Format() => $"({Left.Format()}) ∨ ({Right.Format()})";
        internal override IntervalSet? Intervals(VariableExpression variable)
            => Left.Intervals(variable) is { } a && Right.Intervals(variable) is { } b ? a.Union(b) : null;
    }

    /// <summary>The operand does not hold (relations are negated by flipping the operator instead).</summary>
    public sealed record Negation(Condition Operand) : Condition
    {
        /// <inheritdoc/>
        public override bool Holds(IReadOnlyDictionary<string, Rational> values) => !Operand.Holds(values);
        internal override void Collect(List<Symbol> into) => Operand.Collect(into);
        internal override bool? DecideCore() => !Operand.DecideCore();
        /// <inheritdoc/>
        public override Condition Substitute(string variable, Expression replacement) => Not(Operand.Substitute(variable, replacement));
        /// <inheritdoc/>
        public override Condition Simplify() => Not(Operand.Simplify());
        /// <inheritdoc/>
        public override string ToLatex() => $"\\lnot ({Operand.ToLatex()})";
        internal override string Format() => $"¬({Operand.Format()})";
        internal override IntervalSet? Intervals(VariableExpression variable) => Operand.Intervals(variable)?.Complement();
    }
}

// Relational operators and equality conditions on expressions.
public abstract partial record Expression
{
    /// <summary>$a &lt; b$ as a <see cref="Condition"/>.</summary>
    public static Condition operator <(Expression a, Expression b) => new Condition.Relation(a, RelationKind.Less, b);

    /// <summary>$a &gt; b$ as a <see cref="Condition"/>.</summary>
    public static Condition operator >(Expression a, Expression b) => new Condition.Relation(a, RelationKind.Greater, b);

    /// <summary>$a \le b$ as a <see cref="Condition"/>.</summary>
    public static Condition operator <=(Expression a, Expression b) => new Condition.Relation(a, RelationKind.LessOrEqual, b);

    /// <summary>$a \ge b$ as a <see cref="Condition"/>.</summary>
    public static Condition operator >=(Expression a, Expression b) => new Condition.Relation(a, RelationKind.GreaterOrEqual, b);

    /// <summary>$a = b$ as a <see cref="Condition"/> (<c>==</c> keeps its meaning of structural equality).</summary>
    public Condition EqualTo(Expression other) => new Condition.Relation(this, RelationKind.Equal, other);

    /// <summary>$a \ne b$ as a <see cref="Condition"/>.</summary>
    public Condition NotEqualTo(Expression other) => new Condition.Relation(this, RelationKind.NotEqual, other);

    /// <summary><c>x.IsIn(1, 10)</c>: the closed interval condition $1 \le x \le 10$.</summary>
    public Condition IsIn(Expression lower, Expression upper) => (this >= lower) & (this <= upper);
}

internal static class RelationDecision
{
    public static bool? Decide(Condition.Relation r)
    {
        if (r.Left.GetSymbols().Count != 0 || r.Right.GetSymbols().Count != 0)
        {
            return null;
        }

        var exact = DecideReal(r);
        if (exact is not null)
        {
            return exact;
        }

        return BallEvaluator.Sign(r.Left - r.Right) switch
        {
            NumberSign.Positive => Compare(1, r.Kind),
            NumberSign.Negative => Compare(-1, r.Kind),
            NumberSign.Zero => Compare(0, r.Kind),
            _ => null,
        };
    }

    // three-valued truth of a condition without variables: null if a sign stays undecided
    public static bool? Truth(Condition condition) => condition switch
    {
        Condition.Conjunction c => Truth(c.Left) is var a && a == false ? false : Truth(c.Right) is var b && b == false ? false : a & b,
        Condition.Disjunction d => Truth(d.Left) is var a && a == true ? true : Truth(d.Right) is var b && b == true ? true : a | b,
        Condition.Negation n => !Truth(n.Operand),
        Condition.Constant k => k.Value,
        Condition.Relation r => Decide(r),
        _ => null,
    };

    /// <summary>
    /// Exact decision through <see cref="NumberSystems.Real"/>: exact forms (rationals, surd sums such as
    /// $\sqrt2\cdot\sqrt2$) compare exactly, other values by rigorous enclosures up to <see cref="RealDigits"/> digits.
    /// <c>null</c> when a side has no <see cref="NumberSystems.Real"/> form or the enclosures do not separate.
    /// </summary>
    private static bool? DecideReal(Condition.Relation r)
    {
        try
        {
            var (a, b) = (r.Left.ToReal(), r.Right.ToReal());
            if (a.IsExact && b.IsExact)
            {
                return Compare(a.CompareTo(b), r.Kind);
            }

            return NumberSystems.Real.TryCompare(a, b, RealDigits, out int sign) ? Compare(sign, r.Kind) : null;
        }
        catch (Exception ex) when (ex is ArithmeticException or ArgumentException or InvalidOperationException or NotSupportedException)
        {
            return null;
        }
    }

    private const int RealDigits = 100;

    private static bool Compare(int c, RelationKind k) => k switch
    {
        RelationKind.Less => c < 0,
        RelationKind.LessOrEqual => c <= 0,
        RelationKind.Greater => c > 0,
        RelationKind.GreaterOrEqual => c >= 0,
        RelationKind.Equal => c == 0,
        _ => c != 0,
    };
}
