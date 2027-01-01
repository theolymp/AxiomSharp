namespace AxiomSharp.Physics;

public sealed partial class PhysicalFormula
{
    private const string UnknownMark = "__unknown";

    /// <summary>The law rearranged for <paramref name="unknown"/>, as <see cref="SolveFor(string)"/>.</summary>
    /// <exception cref="ArgumentException">The variable is not one of the formula, or it cannot be isolated.</exception>
    public Expression SolveFor(PhysicalVariable unknown)
    {
        Own(unknown);
        return SolveFor(unknown.Name);
    }

    /// <summary>
    /// Solves for <paramref name="unknown"/> from known values given with their variables,
    /// <c>ohm.Solve(voltage, resistance.Is(5.Ohms()), current.Is(3.Amperes()))</c>. The result is exact: the values are inserted
    /// into the rearranged law, irrational values such as $\pi$ stay symbolic and letters are allowed as values.
    /// </summary>
    /// <remarks>
    /// Constants such as $g$ take their exact default unless a value is given. Without letters the result is checked in the law
    /// itself, so that a value without a real solution (a negative period) is refused. With letters the result holds where the
    /// law and its rearrangement are defined, for the principal branch of roots. Steps are recorded inside <c>Steps.Capture</c>.
    /// </remarks>
    /// <exception cref="ArgumentException">A variable is not one of the formula, a value is missing or given twice, or there
    /// is no or more than one real solution.</exception>
    public SiResult<TKind> Solve<TKind>(PhysicalVariable<TKind> unknown, params ReadOnlySpan<KnownValue> known)
        where TKind : ISiKind
        => new(SolveExact(unknown, known));

    /// <summary>Solves for a variable without a unit; see <see cref="Solve{TKind}(PhysicalVariable{TKind}, ReadOnlySpan{KnownValue})"/>.</summary>
    public Expression Solve(DimensionlessVariable unknown, params ReadOnlySpan<KnownValue> known) => SolveExact(unknown, known);

    /// <summary>
    /// All real values of <paramref name="unknown"/> that satisfy the law, exact, in ascending order when there are no letters:
    /// $t = \frac{-v_0 \pm \sqrt{v_0^2 + 2as}}{a}$ in $s = v_0 t + \tfrac12 a t^2$.
    /// </summary>
    /// <remarks>
    /// Polynomial, rational and radical equations of degree two or less in the unknown give all roots; with letters both roots
    /// of a quadratic are returned, real where the radicand is not negative. An unknown inside a transcendental function gives
    /// the principal solution only, as <see cref="SolveAll(string, EvaluationContext)"/> does.
    /// </remarks>
    /// <exception cref="ArgumentException">A value is missing, the law reduces to an identity or a contradiction, or the
    /// equation is of higher degree.</exception>
    public IReadOnlyList<SiResult<TKind>> SolveAll<TKind>(PhysicalVariable<TKind> unknown, params ReadOnlySpan<KnownValue> known)
        where TKind : ISiKind
        => [.. AllExact(unknown, Values(unknown, known)).Select(v => new SiResult<TKind>(v))];

    /// <summary>All real values of a variable without a unit.</summary>
    public IReadOnlyList<Expression> SolveAll(DimensionlessVariable unknown, params ReadOnlySpan<KnownValue> known)
        => AllExact(unknown, Values(unknown, known));

    /// <summary>
    /// The value of a variable for values given by variable object: <c>law.Solve(h, (v, 14), (g, 49.Over(5)))</c>. The numbers
    /// are in the units of the variables.
    /// </summary>
    /// <exception cref="ArgumentException">A variable is not one of this formula, given twice or the unknown.</exception>
    public Rational Solve(PhysicalVariable unknown, params ReadOnlySpan<(PhysicalVariable Variable, Rational Value)> known) =>
        Solve(unknown.Name, EvaluationContext.Of(Bindings(unknown, known)));

    /// <summary>All real values of a variable for values given by variable object.</summary>
    /// <exception cref="ArgumentException">A variable is not one of this formula, given twice or the unknown.</exception>
    public IReadOnlyList<Rational> SolveAll(PhysicalVariable unknown, params ReadOnlySpan<(PhysicalVariable Variable, Rational Value)> known) =>
        SolveAll(unknown.Name, EvaluationContext.Of(Bindings(unknown, known)));

    private Binding[] Bindings(PhysicalVariable unknown, ReadOnlySpan<(PhysicalVariable Variable, Rational Value)> known)
    {
        Own(unknown);
        var bindings = new Binding[known.Length];
        var seen = new HashSet<PhysicalVariable>(ReferenceEqualityComparer.Instance) { unknown };
        for (int i = 0; i < known.Length; i++)
        {
            var (variable, value) = known[i];
            Own(variable);
            bindings[i] = seen.Add(variable)
                ? new Binding(variable.Name, value)
                : throw new ArgumentException($"The {variable.Quantity} '{variable.Name}' of '{Name}' is the unknown or given twice.", nameof(known));
        }

        return bindings;
    }

    // ---- the typed forms ----

    // the variable objects of this formula only: the letter alone does not say what is meant
    private void Own(PhysicalVariable variable)
    {
        ArgumentNullException.ThrowIfNull(variable);
        foreach (var own in Variables)
        {
            if (ReferenceEquals(own, variable))
            {
                return;
            }
        }

        throw new ArgumentException($"The {variable.Quantity} '{variable.Name}' is not a variable of '{Name}'; its variables are "
            + string.Join(", ", Variables.Select(v => $"{v.Name} ({v.Quantity})")) + ".", nameof(variable));
    }

    private Dictionary<string, Expression> Values(PhysicalVariable unknown, ReadOnlySpan<KnownValue> known)
    {
        Own(unknown);
        var values = new Dictionary<string, Expression>(StringComparer.Ordinal);
        foreach (var k in known)
        {
            var v = k.Variable;
            Own(v);
            if (ReferenceEquals(v, unknown))
            {
                throw new ArgumentException($"The {v.Quantity} '{v.Name}' is the unknown of '{Name}': it cannot have a given value.", nameof(known));
            }

            if (!values.TryAdd(v.Name, k.Value))
            {
                throw new ArgumentException($"The {v.Quantity} '{v.Name}' of '{Name}' is given twice.", nameof(known));
            }
        }

        foreach (var v in Variables)
        {
            if (v.DefaultValue is { } d && !ReferenceEquals(v, unknown))
            {
                values.TryAdd(v.Name, Expression.Constant(d));
            }
        }

        return values;
    }

    private void Require(Expression e, string unknown, Dictionary<string, Expression> values)
    {
        var missing = e.GetVariables().Where(n => n != unknown && !values.ContainsKey(n)).OrderBy(n => n, StringComparer.Ordinal).ToList();
        if (missing.Count > 0)
        {
            throw new ArgumentException($"To solve '{Name}' for {unknown} the value(s) of {string.Join(", ", missing)} are required.");
        }
    }

    // all values at once: a letter in one value must not be taken for a variable of the formula
    private Expression Insert(Expression e, Dictionary<string, Expression> values, PhysicalVariable? unknown = null)
    {
        if (unknown is not null)
        {
            e = e.Substitute(unknown.Variable, Expression.Variable(UnknownMark));
        }

        var names = e.GetVariables().Where(values.ContainsKey).ToList();
        foreach (var name in names)
        {
            e = e.Substitute(Variable(name).Variable, Expression.Variable("__" + name));
        }

        foreach (var name in names)
        {
            e = e.Substitute(Expression.Variable("__" + name), values[name]);
        }

        return e;
    }

    private static bool IsZero(Expression e)
    {
        var simple = e.Simplify();
        if (simple is ConstantExpression { Value: var c })
        {
            return c.IsZero;
        }

        // an irrational zero that Simplify does not see
        return simple.GetVariables().IsEmpty && Rational.Abs(simple.Evaluate(60)) < new Rational(1, BigInteger.Pow(10, 50));
    }

    // division by zero and roots of negative numbers, before a simplification could cancel them
    private void CheckDefined(Expression e)
    {
        try
        {
            if (e is DivideExpression && IsZero(e.GetChildren()[1]))
            {
                throw new ArgumentException($"'{Name}' divides by zero with these values ({e}).");
            }

            foreach (var child in e.GetChildren())
            {
                CheckDefined(child);
            }

            if (e.GetVariables().IsEmpty && e.GetChildren().Count > 0)
            {
                e.Evaluate(EvaluationContext.Empty);
            }
        }
        catch (Exception ex) when (ex is ArithmeticException or ArgumentOutOfRangeException or InvalidOperationException)
        {
            throw new ArgumentException($"'{Name}' has no real value for {e} with these values.", ex);
        }
    }

    // the law at a value without letters; both sides compared relatively at 60 digits
    private static bool Holds(Expression left, Expression right, Expression value)
    {
        try
        {
            var mark = Expression.Variable(UnknownMark);
            var l = left.Substitute(mark, value).Evaluate(60);
            var r = right.Substitute(mark, value).Evaluate(60);
            var scale = Rational.Abs(l) > Rational.Abs(r) ? Rational.Abs(l) : Rational.Abs(r);
            return Rational.Abs(l - r) <= scale * new Rational(1, BigInteger.Pow(10, 20))
                || Rational.Abs(l - r) <= new Rational(1, BigInteger.Pow(10, 50));
        }
        catch (Exception ex) when (ex is ArithmeticException or ArgumentException or InvalidOperationException)
        {
            return false;
        }
    }

    private Expression SolveExact(PhysicalVariable unknown, ReadOnlySpan<KnownValue> known)
    {
        var values = Values(unknown, known);
        var name = unknown.Name;
        if (!_solutions.ContainsKey(name))
        {
            var roots = AllExact(unknown, values);
            return roots.Count == 1
                ? roots[0]
                : throw new ArgumentException(roots.Count == 0
                    ? $"'{Name}' has no real solution for {name} with these values."
                    : $"'{Name}' has {roots.Count} real solutions for {name} ({string.Join(", ", roots)}); use SolveAll.", nameof(unknown));
        }

        Expression rearranged, inserted, value;
        using (Steps.Suppress())
        {
            rearranged = SolveFor(name);
            Require(rearranged, name, values);
            inserted = Insert(rearranged, values);
            CheckDefined(inserted);
            value = inserted.Simplify();

            // the law itself decides whether the principal branch is a solution
            var left = Insert(Left, values, unknown);
            var right = Insert(Right, values, unknown);
            if (value.GetVariables().IsEmpty && left.GetVariables().Union(right.GetVariables()).All(n => n == UnknownMark) && !Holds(left, right, value))
            {
                throw new ArgumentException($"'{Name}' has no real solution for {name} with these values.", nameof(unknown));
            }
        }

        if (Steps.IsRecording)
        {
            Steps.AddFormula($"{Name} ({Area})", ToLatex(), rule: Name);
            Steps.AddFormula($"Solve for {unknown.Quantity}", $"{unknown.Symbol} = {Latex(rearranged)}", rule: "rearrange the law");
            RecordValues(rearranged, values, unknown, $"{unknown.Symbol} = {inserted.ToLatex()}");
            RecordResult(unknown, [value]);
        }

        return value;
    }

    private void RecordValues(Expression of, Dictionary<string, Expression> values, PhysicalVariable unknown, string latex)
    {
        var used = of.GetVariables().Where(n => n != unknown.Name && values.ContainsKey(n)).OrderBy(n => n, StringComparer.Ordinal);
        Steps.AddFormula("Insert the known values (" + string.Join(", ", used.Select(n => $"{n} in {UnitOrOne(Variable(n))}")) + ")",
            latex, rule: "substitution");
    }

    private static void RecordResult(PhysicalVariable unknown, IReadOnlyList<Expression> roots)
    {
        var unit = UnitOrOne(unknown);
        var suffix = unit != "1" ? $@"\,\text{{{unit}}}" : "";
        Steps.AddFormula(roots.Count == 0 ? "No real solution" : $"Result in {unit}",
            roots.Count == 0 ? @"\text{no real root}" : string.Join(@",\quad ", roots.Select(r => $"{unknown.Symbol} = {r.ToLatex()}{suffix}")));
    }

    private List<Expression> AllExact(PhysicalVariable unknown, Dictionary<string, Expression> values)
    {
        List<Expression> roots;
        Expression left, right;
        using (Steps.Suppress())
        {
            (roots, left, right) = Roots(unknown, values);
        }

        if (Steps.IsRecording)
        {
            var name = unknown.Name;
            Steps.AddFormula($"{Name} ({Area})", ToLatex(), rule: Name);
            var mark = Expression.Variable(UnknownMark);
            var shown = Expression.Variable(name);
            RecordValues(Left - Right, values, unknown,
                $"{left.Substitute(mark, shown).ToLatex()} = {right.Substitute(mark, shown).ToLatex()}");
            RecordResult(unknown, roots);
        }

        return roots;
    }

    private (List<Expression> Roots, Expression Left, Expression Right) Roots(PhysicalVariable unknown, Dictionary<string, Expression> values)
    {
        var name = unknown.Name;
        Require(Left - Right, name, values);
        var left = Insert(Left, values, unknown);
        var right = Insert(Right, values, unknown);
        CheckDefined(left);
        CheckDefined(right);
        var equation = left - right;

        var fraction = Fraction(equation);
        bool radicals = false;
        if (fraction is null && EquationSolving.EliminateRadicals(equation, UnknownMark) is { } eliminated)
        {
            fraction = Fraction(eliminated);
            radicals = fraction is not null;
        }

        List<Expression> roots;
        if (fraction is var (numerator, denominator))
        {
            int degree = numerator.Length - 1;
            while (degree > 0 && IsZero(numerator[degree]))
            {
                degree--;
            }

            if (degree == 0)
            {
                throw new ArgumentException(IsZero(numerator[0])
                    ? $"'{Name}' holds for every {name} with these values."
                    : $"'{Name}' has no solution for {name} with these values.", nameof(unknown));
            }

            if (degree > 2)
            {
                throw new ArgumentException($"'{Name}' has degree {degree} in {name}: use SolveAll(\"{name}\", ...) for numerical roots.", nameof(unknown));
            }

            roots = degree == 1
                ? [(-numerator[0] / numerator[1]).Simplify()]
                : Quadratic(numerator[0], numerator[1], numerator[2]);
            roots.RemoveAll(r => IsZero(Horner(denominator, r)));
        }
        else if (EquationSolving.Isolate(left, right, UnknownMark) is { } isolated)
        {
            roots = [];
            try
            {
                CheckDefined(isolated);
                roots.Add(isolated.Simplify());
            }
            catch (ArgumentException)
            {
                // such as the arcsine of a number outside [-1, 1]: no real solution
            }
        }
        else
        {
            throw new ArgumentException($"'{Name}' is not an algebraic equation in {name}, and {name} occurs more than once inside a function.", nameof(unknown));
        }

        bool letters = equation.GetVariables().Any(n => n != UnknownMark);
        if (!letters)
        {
            roots.RemoveAll(r => !Holds(left, right, r));
            roots = [.. roots.OrderBy(r => r.Evaluate(60))];
        }
        else if (radicals && roots.Count > 1)
        {
            throw new ArgumentException($"'{Name}': with letters the roots for {name} under a radical cannot be checked; give numbers.", nameof(unknown));
        }

        return (roots, left, right);
    }

    private static List<Expression> Quadratic(Expression c, Expression b, Expression a)
    {
        bool symmetric = IsZero(b);
        var radicand = (symmetric ? -c / a : b * b - 4 * a * c).Simplify();
        int sign = 1;
        if (radicand.GetVariables().IsEmpty)
        {
            sign = IsZero(radicand) ? 0 : radicand.Evaluate(60) < Rational.Zero ? -1 : 1;
        }

        if (sign < 0)
        {
            return [];
        }

        if (sign == 0)
        {
            return [symmetric ? Expression.Constant(Rational.Zero) : (-b / (2 * a)).Simplify()];
        }

        var root = Expression.Sqrt(radicand).Simplify();
        return symmetric
            ? [(-root).Simplify(), root]
            : [((-b - root) / (2 * a)).Simplify(), ((-b + root) / (2 * a)).Simplify()];
    }

    private static Expression Horner(Expression[] c, Expression x)
    {
        var sum = c[^1];
        for (int k = c.Length - 2; k >= 0; k--)
        {
            sum = sum * x + c[k];
        }

        return sum;
    }

    // N(u)/D(u) with exact coefficients, ascending; null for roots or functions of the unknown
    private static (Expression[] Num, Expression[] Den)? Fraction(Expression e)
    {
        Expression one = Expression.Constant(Rational.One);
        if (!e.GetVariables().Contains(UnknownMark))
        {
            return ([e], [one]);
        }

        var c = e.GetChildren();
        switch (e)
        {
            case VariableExpression: return ([Expression.Constant(Rational.Zero), one], [one]);
            case NegateExpression:
                return Fraction(c[0]) is var (na, nb) ? ([.. na.Select(x => (-x).Simplify())], nb) : null;
            case AddExpression or SubtractExpression:
                {
                    if (Fraction(c[0]) is not var (a, b) || Fraction(c[1]) is not var (p, q))
                    {
                        return null;
                    }

                    var right = Product(p, b);
                    if (e is SubtractExpression)
                    {
                        right = [.. right.Select(x => -x)];
                    }

                    return (Sum(Product(a, q), right), Product(b, q));
                }
            case MultiplyExpression:
                return Fraction(c[0]) is var (ma, mb) && Fraction(c[1]) is var (mp, mq) ? (Product(ma, mp), Product(mb, mq)) : null;
            case DivideExpression:
                return Fraction(c[0]) is var (da, db) && Fraction(c[1]) is var (dp, dq) && dp.Any(x => !IsZero(x))
                    ? (Product(da, dq), Product(db, dp)) : null;
            case PowerExpression { Exponent: ConstantExpression { Value: { IsInteger: true } k } } power when BigInteger.Abs(k.Numerator) <= 4:
                {
                    if (Fraction(power.Base) is not var (a, b))
                    {
                        return null;
                    }

                    Expression[] n = [one], d = [one];
                    for (int j = 0; j < (int)BigInteger.Abs(k.Numerator); j++)
                    {
                        n = Product(n, a);
                        d = Product(d, b);
                    }

                    return k.Numerator.Sign >= 0 ? (n, d) : (d, n);
                }
            default: return null;
        }
    }

    private static Expression[] Sum(Expression[] a, Expression[] b)
    {
        var r = new Expression[Math.Max(a.Length, b.Length)];
        for (int i = 0; i < r.Length; i++)
        {
            r[i] = (i >= b.Length ? a[i] : i >= a.Length ? b[i] : a[i] + b[i]).Simplify();
        }

        return r;
    }

    private static Expression[] Product(Expression[] a, Expression[] b)
    {
        var r = new Expression[a.Length + b.Length - 1];
        for (int k = 0; k < r.Length; k++)
        {
            Expression? sum = null;
            for (int i = Math.Max(0, k - b.Length + 1); i <= Math.Min(k, a.Length - 1); i++)
            {
                var term = a[i] * b[k - i];
                sum = sum is null ? term : sum + term;
            }

            r[k] = sum!.Simplify();
        }

        return r;
    }
}
