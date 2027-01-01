using System.Runtime.CompilerServices;
namespace AxiomSharp.Physics;

/// <summary>
/// A variable of a physical formula: its name in the expression, its LaTeX symbol, the physical quantity, its unit
/// and, for constants such as $g$ or $R$, an exact default value.
/// </summary>
/// <remarks>
/// The dimension follows from the unit. <see cref="Variable"/> is a variable of its own (not the shared one of the name)
/// that carries the unit, so the unit-aware solver and <c>Evaluate</c> with quantities check every formula built from it.
/// The variables of the catalogue are the objects of <see cref="PhysicsVariables"/>: a <see cref="PhysicalVariable{TKind}"/> says
/// what it measures, so that <c>u.Is(12.Volts())</c> does not take a current.
/// </remarks>
/// <param name="Name">Name of the variable in the expression (<c>"v0"</c>).</param>
/// <param name="Symbol">LaTeX symbol (<c>"v_0"</c>).</param>
/// <param name="Quantity">Name of the physical quantity (<c>"initial velocity"</c>).</param>
/// <param name="Unit">The unit (<see cref="PhysicalUnit.One"/> for dimensionless variables).</param>
/// <param name="DefaultValue">Exact value used when the caller does not bind the variable (physical constants), otherwise <c>null</c>.</param>
public record PhysicalVariable(
    string Name, string Symbol, string Quantity, PhysicalUnit Unit, Rational? DefaultValue = null)
{
    /// <summary>A variable with its unit written as text (<c>"m/s"</c>, <c>"kg*m^2"</c>); empty text means dimensionless.</summary>
    public PhysicalVariable(string name, string symbol, string quantity, string unit, Rational? defaultValue = null)
        : this(name, symbol, quantity, string.IsNullOrWhiteSpace(unit) ? PhysicalUnit.One : PhysicalUnit.Parse(unit), defaultValue) { }

    /// <summary>Dimension of the variable in the SI base dimensions, taken from <see cref="Unit"/>.</summary>
    public Dimensions Dimensions => Unit.Dimensions;

    /// <summary>The variable itself, with <see cref="Symbol"/> as its LaTeX form and <see cref="Unit"/> declared.</summary>
    public VariableExpression Variable { get; } = Declare(Name, Symbol, Unit);

    /// <summary>The unit symbol, or <c>"1"</c> for a dimensionless variable.</summary>
    public string UnitSymbol => Unit.Dimensions.IsDimensionless && Unit.Factor == Rational.One ? "1" : Unit.Symbol;

    private static VariableExpression Declare(string name, string symbol, PhysicalUnit unit)
    {
        // the symbol's own LaTeX (v0 gives v_{0}) unless the description asks for another one (mu gives \mu either way)
        var plain = new VariableExpression(AxiomSharp.Core.Expressions.Symbol.Create(name));
        static string Bare(string s) => s.Replace("{", "").Replace("}", "").Replace(" ", "");
        var variable = Bare(plain.ToLatex()) == Bare(symbol) ? plain : new VariableExpression(AxiomSharp.Core.Expressions.Symbol.Create(name, latex: symbol));
        AxiomSharp.Units.Solving.DeclaredUnits.Declare(variable.Symbol, unit);
        return variable;
    }

    /// <summary>The variable with its dimensions, for the Buckingham pi theorem.</summary>
    public static implicit operator AxiomSharp.Units.Core.DimensionalVariable(PhysicalVariable variable) =>
        new(variable.Name, variable.Unit.Dimensions);

    /// <summary>The variable as an expression, so a description can stand in a formula.</summary>
    public static implicit operator Expression(PhysicalVariable variable) => variable.Variable;

    /// <summary>The whole number times the variable, which keeps its unit.</summary>
    public static Expression operator *(int k, PhysicalVariable variable) => Expression.Constant(new Rational(k)) * variable.Variable;

    /// <summary>The variable times the whole number, which keeps its unit.</summary>
    public static Expression operator *(PhysicalVariable variable, int k) => variable.Variable * Expression.Constant(new Rational(k));

    /// <summary>The whole number divided by the variable, which keeps its unit.</summary>
    public static Expression operator /(int k, PhysicalVariable variable) => Expression.Constant(new Rational(k)) / variable.Variable;

    /// <summary>The variable divided by the whole number, which keeps its unit.</summary>
    public static Expression operator /(PhysicalVariable variable, int k) => variable.Variable / Expression.Constant(new Rational(k));

    /// <summary>The rational number times the variable, which keeps its unit.</summary>
    public static Expression operator *(Rational k, PhysicalVariable variable) => Expression.Constant(k) * variable.Variable;

    /// <summary>The variable times the rational number, which keeps its unit.</summary>
    public static Expression operator *(PhysicalVariable variable, Rational k) => variable.Variable * Expression.Constant(k);

    /// <summary>The rational number divided by the variable, which keeps its unit.</summary>
    public static Expression operator /(Rational k, PhysicalVariable variable) => Expression.Constant(k) / variable.Variable;

    /// <summary>The variable divided by the rational number, which keeps its unit.</summary>
    public static Expression operator /(PhysicalVariable variable, Rational k) => variable.Variable / Expression.Constant(k);

    /// <summary>The decimal number times the variable, which keeps its unit.</summary>
    public static Expression operator *(decimal k, PhysicalVariable variable) => (Expression)k * variable.Variable;

    /// <summary>The variable times the decimal number, which keeps its unit.</summary>
    public static Expression operator *(PhysicalVariable variable, decimal k) => variable.Variable * (Expression)k;

    /// <summary>The decimal number divided by the variable, which keeps its unit.</summary>
    public static Expression operator /(decimal k, PhysicalVariable variable) => (Expression)k / variable.Variable;

    /// <summary>The variable divided by the decimal number, which keeps its unit.</summary>
    public static Expression operator /(PhysicalVariable variable, decimal k) => variable.Variable / (Expression)k;
}

/// <summary>
/// A physical law $L = R$ as a pair of <see cref="Expression"/>s together with the SI unit and dimension of every variable,
/// and a rearrangement of the law for each variable that can be solved for.
/// </summary>
/// <remarks>
/// <para>
/// All arithmetic is exact: <see cref="Solve(string, EvaluationContext)"/> returns a <see cref="Rational"/>
/// whenever the rearranged law contains only rational operations; roots, $\pi$ and trigonometric functions are
/// approximated to the digits of the <see cref="EvaluationContext"/> as everywhere in the library.
/// </para>
/// <para>
/// Wrap a call of <see cref="Solve(string, EvaluationContext)"/> in <c>Steps.Capture</c> to obtain the derivation:
/// the law, its rearrangement for the unknown, the substitution of the known values and the result with its unit.
/// </para>
/// </remarks>
public sealed partial class PhysicalFormula : IMathFormattable
{
    private readonly IReadOnlyDictionary<string, Expression> _solutions;
    private readonly IReadOnlyDictionary<string, PhysicalVariable> _variables;

    /// <summary>
    /// A formula whose rearrangements are given by variable object:
    /// <c>new PhysicalFormula("fall", "kinematics", v * v, 2 * g.Variable * h, [v, g, h], [(h, v * v / (g.Variable * 2))])</c>.
    /// </summary>
    /// <exception cref="ArgumentException">A rearrangement is for a variable that is not in <paramref name="variables"/>, or given twice.</exception>
    [OverloadResolutionPriority(-1)]
    public PhysicalFormula(string name, string area, Expression left, Expression right,
        IEnumerable<PhysicalVariable> variables, IEnumerable<(PhysicalVariable Unknown, Expression Solution)> rearrangements)
        : this(name, area, left, right, variables, (IReadOnlyDictionary<string, Expression>?)null)
    {
        ArgumentNullException.ThrowIfNull(rearrangements);
        var all = new Dictionary<string, Expression>(_solutions, StringComparer.Ordinal);
        var given = new HashSet<PhysicalVariable>(ReferenceEqualityComparer.Instance);
        foreach (var (unknown, solution) in rearrangements)
        {
            Own(unknown);
            all[unknown.Name] = given.Add(unknown)
                ? Described(solution)
                : throw new ArgumentException($"'{unknown.Name}' has two rearrangements.", nameof(rearrangements));
        }

        _solutions = all;
    }

    /// <summary>Creates a formula; <paramref name="solutions"/> maps a variable name to the rearranged right-hand side.</summary>
    public PhysicalFormula(string name, string area, Expression left, Expression right,
        IEnumerable<PhysicalVariable> variables, IReadOnlyDictionary<string, Expression>? solutions = null)
    {
        Name = name;
        Area = area;
        Variables = [.. variables];
        _variables = Variables.ToDictionary(v => v.Name, StringComparer.Ordinal);
        Left = left = Described(left);
        Right = right = Described(right);
        if (solutions is not null)
        {
            solutions = solutions.ToDictionary(s => s.Key, s => Described(s.Value), StringComparer.Ordinal);
        }

        var all = new Dictionary<string, Expression>(StringComparer.Ordinal);
        if (left is VariableExpression lv)
        {
            all[lv.Name] = right;
        }

        if (solutions is not null)
        {
            foreach (var (k, v) in solutions)
            {
                all[k] = v;
            }
        }

        _solutions = all;

        foreach (var used in left.GetVariables().Union(right.GetVariables()))
        {
            if (!_variables.ContainsKey(used))
            {
                throw new ArgumentException($"Variable '{used}' of formula '{name}' has no PhysicalVariable description.");
            }
        }
    }

    /// <summary>Name of the law (<c>"Newton's second law"</c>).</summary>
    public string Name { get; }

    /// <summary>Branch of physics (<c>"Mechanics"</c>).</summary>
    public string Area { get; }

    /// <summary>Left-hand side of the law.</summary>
    public Expression Left { get; }

    /// <summary>Right-hand side of the law.</summary>
    public Expression Right { get; }

    /// <summary>All variables with units and dimensions.</summary>
    public IReadOnlyList<PhysicalVariable> Variables { get; }

    // a variable written by its name becomes the described variable, which carries the unit
    private Expression Described(Expression e)
    {
        foreach (var v in Variables)
        {
            if (e.GetVariables().Contains(v.Name))
            {
                e = e.Substitute(Expression.Variable(v.Name), v.Variable);
            }
        }

        return e;
    }

    /// <summary>
    /// Names of the variables with a listed rearrangement. <see cref="SolveFor(string)"/> also isolates every other variable that
    /// occurs exactly once, and <see cref="SolveAll(string, EvaluationContext)"/> handles polynomial, rational and radical
    /// equations in any variable.
    /// </summary>
    public IReadOnlyCollection<string> Solvable => _solutions.Keys.ToList();

    /// <summary>The variable description for <paramref name="name"/>.</summary>
    public PhysicalVariable Variable(string name) => _variables.TryGetValue(name, out var v)
        ? v : throw new ArgumentException($"Formula '{Name}' has no variable '{name}'.", nameof(name));

    /// <summary>The law as LaTeX: <c>F = m a</c>.</summary>
    public string ToLatex() => $"{Latex(Left)} = {Latex(Right)}";

    private static string Latex(Expression e) => e.ToLatex();

    /// <summary>
    /// The law rearranged for <paramref name="unknown"/>: <c>m = F / a</c> returns the expression $F / a$.
    /// </summary>
    /// <remarks>
    /// A listed rearrangement is returned as stored. Otherwise the unknown is isolated if it occurs exactly once: the
    /// outermost operation around it is undone on both sides (subtract a summand, divide by a factor, raise to the reciprocal
    /// power, apply the inverse function), so $T = 2\pi\sqrt{L/g}$ gives $L = \left(\tfrac{T}{2\pi}\right)^2 g$. Even powers
    /// and trigonometric functions are inverted on the principal branch (non-negative root, $\arcsin$, ...); use
    /// <see cref="SolveAll(string, EvaluationContext)"/> for all real solutions.
    /// </remarks>
    /// <exception cref="ArgumentException">The law has no such variable, or the unknown occurs more than once and has no
    /// listed rearrangement.</exception>
    public Expression SolveFor(string unknown)
    {
        Variable(unknown);
        if (_solutions.TryGetValue(unknown, out var e))
        {
            return e;
        }

        return EquationSolving.Isolate(Left, Right, unknown) is { } isolated
            ? EquationSolving.TrySimplify(isolated)
            : throw new ArgumentException($"'{Formatted(unknown)}' cannot be isolated in '{Name}' (it occurs more than once or inside an operation without inverse); listed: {string.Join(", ", _solutions.Keys)}. Use SolveAll for numerical values.", nameof(unknown));
    }

    private string Formatted(string name) => name;

    /// <summary>Solves for <paramref name="unknown"/> from the known values (constants like $g$ or $R$ default to their exact value).</summary>
    public Rational Solve(string unknown, params ReadOnlySpan<Binding> known)
        => Solve(unknown, EvaluationContext.Of(known));

    /// <summary>
    /// Solves for <paramref name="unknown"/>. The <paramref name="context"/> supplies the known values and the
    /// accuracy (<see cref="EvaluationContext.Digits"/>) for irrational results; defaults of constants fill the gaps.
    /// Records the steps when called inside <c>Steps.Capture</c>.
    /// </summary>
    /// <exception cref="ArgumentException">The unknown cannot be isolated, or a required value is missing.</exception>
    public Rational Solve(string unknown, EvaluationContext context)
    {
        Variable(unknown);
        if (!_solutions.ContainsKey(unknown))
        {
            // No listed rearrangement: solve the law as a polynomial equation in the unknown.
            var roots = SolveAll(unknown, context);
            return roots.Count == 1
                ? roots[0]
                : throw new ArgumentException(roots.Count == 0
                    ? $"'{Name}' has no real solution for {unknown} with these values."
                    : $"'{Name}' has {roots.Count} real solutions for {unknown} ({string.Join(", ", roots.Select(r => r.ToDouble().ToString("G6", System.Globalization.CultureInfo.InvariantCulture)))}); use SolveAll.",
                    nameof(unknown));
        }
        var rearranged = SolveFor(unknown);
        var ctx = context;
        foreach (var v in Variables)
        {
            if (v.DefaultValue is { } d && !ctx.ContainsKey(v.Name) && v.Name != unknown)
            {
                ctx = ctx.With(v.Name, d);
            }
        }

        var missing = rearranged.GetVariables().Where(n => !ctx.ContainsKey(n)).OrderBy(n => n, StringComparer.Ordinal).ToList();
        if (missing.Count > 0)
        {
            throw new ArgumentException($"To solve '{Name}' for {unknown} the value(s) of {string.Join(", ", missing)} are required.");
        }

        if (Steps.IsRecording)
        {
            Steps.AddFormula($"{Name} ({Area})", ToLatex(), rule: Name);
            Steps.AddFormula($"Solve for {Variable(unknown).Quantity}", $"{Variable(unknown).Symbol} = {Latex(rearranged)}", rule: "rearrange the law");
            var bound = ctx.Where(kv => rearranged.GetVariables().Contains(kv.Key)).OrderBy(kv => kv.Key, StringComparer.Ordinal).ToList();
            var substituted = rearranged.Substitute([.. bound.Select(kv => new Binding(kv.Key, kv.Value))]);
            Steps.AddFormula("Insert the known values (" + string.Join(", ",
                bound.Select(kv => $"{kv.Key} in {UnitOrOne(Variable(kv.Key))}")) + ")",
                $"{Variable(unknown).Symbol} = {substituted.ToLatex()}", rule: "substitution");
        }

        var value = rearranged.Evaluate(ctx);

        if (Steps.IsRecording)
        {
            var unit = UnitOrOne(Variable(unknown));
            Steps.AddFormula($"Result in {unit}",
                $"{Variable(unknown).Symbol} = {LatexFormatter.Format(value)}" + (unit != "1" ? $@"\,\text{{{unit}}}" : ""),
                approximate: !IsExact(rearranged));
        }
        return value;
    }

    /// <summary>All real solutions for <paramref name="unknown"/> (see <see cref="SolveAll(string, EvaluationContext)"/>).</summary>
    public IReadOnlyList<Rational> SolveAll(string unknown, params ReadOnlySpan<Binding> known)
        => SolveAll(unknown, EvaluationContext.Of(known));

    /// <summary>
    /// All real values of <paramref name="unknown"/> that satisfy the law for the known values, in ascending order.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The known values (and the defaults of constants) are inserted into $L - R = 0$. If the result is a polynomial
    /// $\sum_k c_k u^k$ with rational coefficients in the unknown $u$, all its real roots are returned: exact when they are
    /// rational, otherwise accurate to <c>context.Digits</c> digits (exact quadratic and quartic formulas, certified numerical
    /// roots beyond). This covers unknowns without a listed rearrangement, such as the time in $s = v_0 t + \tfrac12 a t^2$
    /// (two roots), and both signs of $v$ in $v^2 = v_0^2 + 2as$. If the unknown occurs in a denominator, $L - R$ is written as
    /// $N(u)/D(u)$, the roots of $N$ are returned and those with $D(u) = 0$ (poles) discarded.
    /// </para>
    /// <para>
    /// If the unknown enters under roots, $L - R$ is first freed of them (radical elimination): a radical
    /// $y = B(u)^{1/n}$ is isolated and both sides are raised to the power $n$, which for a square root means
    /// $c_0 + c_1\sqrt{B} = 0 \Rightarrow c_0^2 - c_1^2 B = 0$; this is repeated for further and nested radicals. The
    /// resulting polynomial equation is solved as above, and since raising to a power can add solutions, every candidate is
    /// inserted into the original law and kept only if both sides agree (exactly for rational values, otherwise to the working
    /// accuracy). If the unknown occurs once inside a function ($e^{x}$, $\ln x$, $\sin x$, ...) without a listed
    /// rearrangement, it is isolated with the inverse function (principal branch).
    /// </para>
    /// </remarks>
    /// <exception cref="ArgumentException">A value is missing, the law reduces to an identity or a contradiction, or the
    /// unknown occurs more than once inside a transcendental function.</exception>
    public IReadOnlyList<Rational> SolveAll(string unknown, EvaluationContext context)
    {
        var target = Variable(unknown);
        var ctx = context;
        foreach (var v in Variables)
        {
            if (v.DefaultValue is { } d && !ctx.ContainsKey(v.Name) && v.Name != unknown)
            {
                ctx = ctx.With(v.Name, d);
            }
        }

        var equation = Left - Right;
        var missing = equation.GetVariables().Where(n => n != unknown && !ctx.ContainsKey(n)).OrderBy(n => n, StringComparer.Ordinal).ToList();
        if (missing.Count > 0)
        {
            throw new ArgumentException($"To solve '{Name}' for {unknown} the value(s) of {string.Join(", ", missing)} are required.");
        }

        var bindings = equation.GetVariables().Where(n => n != unknown).OrderBy(n => n, StringComparer.Ordinal)
            .Select(n => new Binding(n, ctx[n])).ToArray();
        var substituted = equation.Substitute(bindings);

        // Unknowns under roots: eliminate the radicals, solve the polynomial and check the candidates afterwards.
        var sides = (Left: Left.Substitute(bindings), Right: Right.Substitute(bindings));
        bool spuriousPossible = false;
        if (RationalFunction(substituted, unknown, ctx) is null && !IsPolynomial(substituted, unknown))
        {
            if (EquationSolving.EliminateRadicals(substituted, unknown) is { } eliminated)
            {
                if (Steps.IsRecording)
                {
                    Steps.AddFormula($"{Name} ({Area})", ToLatex(), rule: Name);
                    Steps.AddFormula($"Insert the known values; {target.Symbol} occurs under a root", $"{sides.Left.ToLatex()} = {sides.Right.ToLatex()}",
                        rule: "substitution");
                }
                substituted = eliminated;
                spuriousPossible = true;
            }
            else if (_solutions.ContainsKey(unknown))
            {
                return [Solve(unknown, context)];
            }
            else if (EquationSolving.Isolate(sides.Left, sides.Right, unknown) is { } isolated)
            {
                if (Steps.IsRecording)
                {
                    Steps.AddFormula($"Isolate {target.Symbol} with inverse operations", $"{target.Symbol} = {isolated.ToLatex()}", rule: "inverse function");
                }

                Rational value;
                try { value = isolated.Evaluate(ctx); }
                catch (ArgumentOutOfRangeException) { return []; } // e.g. arcsin of a number outside [-1, 1]: no real solution
                return Satisfies(sides, unknown, value, ctx) ? [value] : [];
            }
            else
            {
                throw new ArgumentException($"'{Name}' is not an algebraic equation in {unknown}, and {unknown} occurs more than once inside a function.", nameof(unknown));
            }
        }

        ImmutableArray<Rational> coefficients;
        Rational[]? denominator = null;
        if (RationalFunction(substituted, unknown, ctx) is var (num, den) && den.Length > 1)
        {
            // A rational function N(u)/D(u): solve N(u) = 0 and discard the zeros of D (poles). This is done before any
            // simplification, which would cancel common factors of N and D together with their poles.
            coefficients = [.. num];
            denominator = den;
            if (Steps.IsRecording)
            {
                Steps.Add($"{target.Symbol} occurs in a denominator: multiply by it and exclude its zeros", rule: "clear denominators");
            }
        }
        else if (spuriousPossible && RationalFunction(substituted, unknown, ctx) is var (pn, pd))
        {
            // the polynomial after radical elimination (its constants, such as pi, are evaluated to the working digits)
            coefficients = [.. pn.Select(c => c / pd[0])];
        }
        else
        {
            try
            {
                coefficients = PolynomialRoots.CoefficientsOf(substituted, unknown);
            }
            catch (ArgumentException)
            {
                if (_solutions.ContainsKey(unknown))
                {
                    return [Solve(unknown, context)];
                }

                throw new ArgumentException($"'{Name}' cannot be reduced to a polynomial equation in {unknown}.", nameof(unknown));
            }
        }
        int degree = coefficients.Length - 1;
        while (degree > 0 && coefficients[degree].IsZero)
        {
            degree--;
        }

        if (degree == 0)
        {
            throw new ArgumentException(coefficients[0].IsZero
                ? $"'{Name}' holds for every {unknown} with these values."
                : $"'{Name}' has no solution for {unknown} with these values.", nameof(unknown));
        }

        if (Steps.IsRecording)
        {
            Steps.AddFormula($"{Name} ({Area})", ToLatex(), rule: Name);
            Steps.AddFormula($"Insert the known values: a polynomial equation of degree {degree} in {target.Symbol}",
                $"{substituted.ToLatex()} = 0", rule: "substitution");
        }

        var roots = PolynomialRoots.Roots(coefficients.Take(degree + 1).ToArray(), ctx)
            .Where(r => r.IsReal)
            .Select(r => r.Real)
            .Distinct()
            .Order()
            .ToList();
        if (denominator is not null)
        {
            var tolerance = new Rational(1, BigInteger.Pow(10, Math.Max(10, ctx.Digits / 2)));
            roots.RemoveAll(r => Rational.Abs(Horner(denominator, r)) < tolerance);
        }
        if (spuriousPossible)
        {
            var spurious = roots.Where(r => !Satisfies(sides, unknown, r, ctx)).ToList();
            roots.RemoveAll(spurious.Contains);
            if (Steps.IsRecording)
            {
                Steps.Add(spurious.Count == 0
                    ? "Check in the original law: every candidate satisfies it"
                    : "Check in the original law: discard " + string.Join(", ", spurious.Select(r => $"{target.Symbol} = {LatexFormatter.Format(r)}"))
                      + " (introduced by raising to a power)", rule: "check for spurious solutions");
            }
        }

        if (Steps.IsRecording)
        {
            Steps.AddFormula(roots.Count == 0 ? "No real solution" : $"Real solution(s) in {UnitOrOne(target)}",
                roots.Count == 0 ? @"\text{no real root}" : string.Join(@",\quad ", roots.Select(r => $"{target.Symbol} = {LatexFormatter.Format(r)}")),
                rule: "roots of a polynomial");
        }

        return roots;
    }

    /// <summary>
    /// Solves for <paramref name="unknown"/> from known values given as <see cref="Quantity"/>s in any compatible unit
    /// (<c>("v", Quantity.Parse("72 km/h"))</c>). Each value is checked against the dimension of its variable and
    /// converted exactly to SI; the result is a quantity in the coherent SI unit of the unknown.
    /// </summary>
    /// <exception cref="DimensionalAnalysisException">A value has the wrong dimension.</exception>
    public Quantity SolveQuantity(string unknown, params ReadOnlySpan<(string Name, Quantity Value)> known)
        => SolveQuantity(unknown, EvaluationContext.Empty, known);

    /// <summary>
    /// As <see cref="SolveQuantity(string, ReadOnlySpan{ValueTuple{string, Quantity}})"/>, with the accuracy of
    /// <paramref name="context"/> for irrational results.
    /// </summary>
    public Quantity SolveQuantity(string unknown, EvaluationContext context, params ReadOnlySpan<(string Name, Quantity Value)> known)
    {
        var converted = new (string, IQuantityConvertible)[known.Length];
        for (int i = 0; i < known.Length; i++)
        {
            converted[i] = (known[i].Name, known[i].Value);
        }

        return SolveQuantity(unknown, context, converted);
    }

    /// <summary>
    /// Solves for <paramref name="unknown"/> from known values given as any mix of typed quantities
    /// (<c>Length&lt;T&gt;</c>, <c>Speed&lt;T&gt;</c>, ...) and untyped <see cref="Quantity"/>s. Each value is converted to
    /// its exact SI value (<see cref="IQuantityConvertible.ToQuantity"/>) and checked against the dimension of its variable.
    /// </summary>
    /// <exception cref="DimensionalAnalysisException">A value has the wrong dimension.</exception>
    public Quantity SolveQuantity(string unknown, params ReadOnlySpan<(string Name, IQuantityConvertible Value)> known)
        => SolveQuantity(unknown, EvaluationContext.Empty, known);

    /// <summary>
    /// As <see cref="SolveQuantity(string, ReadOnlySpan{ValueTuple{string, IQuantityConvertible}})"/>, with the accuracy of
    /// <paramref name="context"/> for irrational results.
    /// </summary>
    public Quantity SolveQuantity(string unknown, EvaluationContext context, params ReadOnlySpan<(string Name, IQuantityConvertible Value)> known)
    {
        var ctx = context;
        foreach (var (name, value) in known)
        {
            var v = Variable(name);
            var q = value.ToQuantity();
            if (q.Dimensions != v.Dimensions)
            {
                throw new DimensionalAnalysisException(
                    $"{v.Quantity} '{name}' must have dimension [{v.Dimensions}] ({UnitOrOne(v)}), got {q} [{q.Dimensions}].");
            }

            if (Steps.IsRecording && q.Unit.Factor != Rational.One)
            {
                Steps.AddFormula($"Convert {v.Quantity} to SI", $@"{v.Symbol} = {q.ToLatex()} = {q.ToSI().ToLatex()}", rule: "unit conversion");
            }

            ctx = ctx.With(name, q.SIValue);
        }
        var value2 = Solve(unknown, ctx);
        return Quantity.FromSI(value2, Variable(unknown).Dimensions);
    }

    /// <summary>
    /// Solves for <paramref name="unknown"/> and returns the result as the typed quantity <typeparamref name="TResult"/>
    /// (<c>formula.SolveQuantity&lt;Length&lt;Rational&gt;&gt;("s", ("v", speed), ("t", duration))</c>). The dimension of
    /// <typeparamref name="TResult"/> is checked against the unknown before anything is computed.
    /// </summary>
    /// <exception cref="DimensionalAnalysisException"><typeparamref name="TResult"/> or a known value has the wrong dimension.</exception>
    public TResult SolveQuantity<TResult>(string unknown, params ReadOnlySpan<(string Name, IQuantityConvertible Value)> known)
        where TResult : IQuantityConvertible<TResult>
        => SolveQuantity<TResult>(unknown, EvaluationContext.Empty, known);

    /// <summary>
    /// As <see cref="SolveQuantity{TResult}(string, ReadOnlySpan{ValueTuple{string, IQuantityConvertible}})"/>, with the
    /// accuracy of <paramref name="context"/> for irrational results.
    /// </summary>
    public TResult SolveQuantity<TResult>(string unknown, EvaluationContext context, params ReadOnlySpan<(string Name, IQuantityConvertible Value)> known)
        where TResult : IQuantityConvertible<TResult>
    {
        var target = Variable(unknown);
        if (TResult.QuantityDimensions != target.Dimensions)
        {
            throw new DimensionalAnalysisException(
                $"{target.Quantity} '{unknown}' has dimension [{target.Dimensions}] ({UnitOrOne(target)}); {typeof(TResult).Name} has [{TResult.QuantityDimensions}].");
        }

        return TResult.FromQuantity(SolveQuantity(unknown, context, known));
    }

    /// <summary>
    /// True if the substituted law holds at <paramref name="value"/>: exactly zero difference for exact evaluations, otherwise
    /// $|L - R| \le 10^{-d/2}(1 + |L| + |R|)$ with $d$ the working digits. Values outside the domain (negative radicand) fail.
    /// </summary>
    private static bool Satisfies((Expression Left, Expression Right) sides, string unknown, Rational value, EvaluationContext ctx)
    {
        try
        {
            var at = ctx.With(unknown, value);
            var l = sides.Left.Evaluate(at);
            var r = sides.Right.Evaluate(at);
            var tolerance = new Rational(1, BigInteger.Pow(10, Math.Max(8, ctx.Digits / 2)));
            return Rational.Abs(l - r) <= tolerance * (1 + Rational.Abs(l) + Rational.Abs(r));
        }
        catch (Exception ex) when (ex is ArithmeticException or ArgumentException or InvalidOperationException)
        {
            return false;
        }
    }

    private static bool IsPolynomial(Expression e, string u)
    {
        try { PolynomialRoots.CoefficientsOf(e, u); return true; }
        catch (ArgumentException) { return false; }
    }

    private static Rational Horner(IReadOnlyList<Rational> c, Rational x)
    {
        var sum = Rational.Zero;
        for (int k = c.Count - 1; k >= 0; k--)
        {
            sum = sum * x + c[k];
        }

        return sum;
    }

    /// <summary>
    /// Writes <paramref name="e"/> as a quotient $N(u)/D(u)$ of polynomials in <paramref name="u"/> with rational coefficients
    /// (ascending coefficient arrays), or <c>null</c> if it contains roots or functions of <paramref name="u"/>.
    /// </summary>
    private static (Rational[] Num, Rational[] Den)? RationalFunction(Expression e, string u, EvaluationContext ctx)
    {
        if (!e.GetVariables().Contains(u))
        {
            try { return ([e.Evaluate(ctx)], [Rational.One]); }
            catch (Exception ex) when (ex is ArithmeticException or ArgumentException or InvalidOperationException or KeyNotFoundException) { return null; }
        }
        switch (e)
        {
            case VariableExpression: return ([Rational.Zero, Rational.One], [Rational.One]);
            case NegateExpression neg:
                return RationalFunction(neg.Operand, u, ctx) is var (na, nb) ? (Scale(na, Rational.NegativeOne), nb) : null;
            case AddExpression or SubtractExpression:
                {
                    var c = e.GetChildren();
                    if (RationalFunction(c[0], u, ctx) is not var (a, b) || RationalFunction(c[1], u, ctx) is not var (p, q))
                    {
                        return null;
                    }

                    var right = Mul(p, b);
                    return (Add(Mul(a, q), e is AddExpression ? right : Scale(right, Rational.NegativeOne)), Mul(b, q));
                }
            case MultiplyExpression:
                {
                    var c = e.GetChildren();
                    return RationalFunction(c[0], u, ctx) is var (a, b) && RationalFunction(c[1], u, ctx) is var (p, q) ? (Mul(a, p), Mul(b, q)) : null;
                }
            case DivideExpression:
                {
                    var c = e.GetChildren();
                    return RationalFunction(c[0], u, ctx) is var (a, b) && RationalFunction(c[1], u, ctx) is var (p, q) && p.Any(v => !v.IsZero)
                        ? (Mul(a, q), Mul(b, p)) : null;
                }
            case PowerExpression { Exponent: ConstantExpression { Value: { IsInteger: true } k } } pw when BigInteger.Abs(k.Numerator) <= 16:
                {
                    if (RationalFunction(pw.Base, u, ctx) is not var (a, b))
                    {
                        return null;
                    }

                    Rational[] n = [Rational.One], d = [Rational.One];
                    for (int j = 0; j < (int)BigInteger.Abs(k.Numerator); j++) { n = Mul(n, a); d = Mul(d, b); }
                    return k.Numerator.Sign >= 0 ? (n, d) : (d, n);
                }
            default: return null;
        }
    }

    private static Rational[] Scale(Rational[] a, Rational s) => [.. a.Select(v => v * s)];

    private static Rational[] Add(Rational[] a, Rational[] b)
    {
        var r = new Rational[Math.Max(a.Length, b.Length)];
        for (int i = 0; i < r.Length; i++)
        {
            r[i] = (i < a.Length ? a[i] : Rational.Zero) + (i < b.Length ? b[i] : Rational.Zero);
        }

        return r;
    }

    private static Rational[] Mul(Rational[] a, Rational[] b)
    {
        var r = new Rational[a.Length + b.Length - 1];
        Array.Fill(r, Rational.Zero);
        for (int i = 0; i < a.Length; i++)
        {
            if (!a[i].IsZero)
            {
                for (int j = 0; j < b.Length; j++)
                {
                    r[i + j] += a[i] * b[j];
                }
            }
        }

        return r;
    }

    private static string UnitOrOne(PhysicalVariable v) => v.UnitSymbol;

    private static bool IsExact(Expression e)
    {
        if (e is FunctionExpression f && f.FunctionName is not (KnownFunctions.Abs))
        {
            return false;
        }

        if (e is PowerExpression { Right: ConstantExpression { Value.IsInteger: false } })
        {
            return false;
        }

        return e.GetChildren().All(IsExact);
    }

    /// <summary>
    /// The dimension of an expression in the SI base dimensions, or <c>null</c> if it is dimensionally inconsistent
    /// (adding quantities of different dimension, a variable power of a dimensional quantity, a transcendental
    /// function of a dimensional argument). Constant rational powers multiply the exponents ($\sqrt{\mathrm{L}} = \mathrm{L}^{1/2}$).
    /// </summary>
    public Dimensions? DimensionOf(Expression expression)
    {
        switch (expression)
        {
            case ConstantExpression:
                return Dimensions.Dimensionless;
            case VariableExpression v:
                return Variable(v.Name).Dimensions;
            case AddExpression or SubtractExpression:
                {
                    var c = expression.GetChildren();
                    var a = DimensionOf(c[0]); var b = DimensionOf(c[1]);
                    return a is not null && a == b ? a : null;
                }
            case MultiplyExpression:
                {
                    var c = expression.GetChildren();
                    var a = DimensionOf(c[0]); var b = DimensionOf(c[1]);
                    return a is null || b is null ? null : a.Value * b.Value;
                }
            case DivideExpression:
                {
                    var c = expression.GetChildren();
                    var a = DimensionOf(c[0]); var b = DimensionOf(c[1]);
                    return a is null || b is null ? null : a.Value / b.Value;
                }
            case NegateExpression:
                return DimensionOf(expression.GetChildren()[0]);
            case PowerExpression p:
                {
                    var b = DimensionOf(p.Left);
                    if (b is null || p.Right is not ConstantExpression { Value: var k })
                    {
                        return b is { IsDimensionless: true } ? b : null;
                    }

                    if (b.Value.IsDimensionless)
                    {
                        return b;
                    }

                    return b.Value.Power(k); // rational exponents: sqrt(L) has dimension L^(1/2)
                }
            case FunctionExpression f:
                {
                    var a = DimensionOf(f.Argument);
                    if (f.FunctionName == "pi")
                    {
                        return Dimensions.Dimensionless;
                    }

                    if (f.FunctionName == KnownFunctions.Abs)
                    {
                        return a;
                    }

                    return a is { IsDimensionless: true } ? a : null;
                }
            default:
                return null;
        }
    }

    /// <summary>
    /// True if both sides have the same dimension and every rearrangement has the dimension of its unknown
    /// (a check of the formula, not of numbers).
    /// </summary>
    public bool IsDimensionallyConsistent()
    {
        var l = DimensionOf(Left);
        var r = DimensionOf(Right);
        if (l is null || r is null || l != r)
        {
            return false;
        }

        foreach (var (name, expr) in _solutions)
        {
            if (DimensionOf(expr) != Variable(name).Dimensions)
            {
                return false;
            }
        }

        return true;
    }

    /// <inheritdoc/>
    public override string ToString() => $"{Name}: {Left} = {Right}";
}
