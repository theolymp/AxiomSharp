#nullable enable

using System.Collections.Immutable;
using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using BigInteger = System.Numerics.BigInteger;

namespace AxiomSharp.Core.Solving;

internal static partial class FunctionInversion
{
    private const int MaxAngleMultiple = 8;

    // a set of angles u: Value + 2k pi, or Value + k pi when Half
    private sealed record AngleFamily(Expression Value, bool Half);

    /// <summary>
    /// Equations that are rational in $\sin n u$, $\cos n u$, $\tan n u$ for integers $n$ and one polynomial $u$: the multiple
    /// angles are expanded in $s = \sin u$, $c = \cos u$ (Chebyshev recurrence), $c^2 = 1 - s^2$ leaves $A(s) + c\,B(s) = 0$,
    /// which is factored or, if it does not factor, squared with the sign of $c = -A/B$ kept. Zeros of denominators are
    /// discarded. Arguments $n_i u + c_i$ with constants $c_i$ are first written with $\sin n_i u$ and $\cos n_i u$ through the
    /// addition theorems; coefficients that are then irrational are handled for one function alone, $\sin u$ and $\cos u$
    /// linearly, or degree two through $2u$. <c>null</c>: not of this form.
    /// </summary>
    public static Outcome? SolveAngles(Expression f, string variable)
    {
        var nodes = Occurrences(f, variable, e => e is FunctionExpression { FunctionName: KnownFunctions.Sin or KnownFunctions.Cos or KnownFunctions.Tan });
        if (nodes.Count == 0)
        {
            return null;
        }

        List<Expression> arguments = [.. nodes.Cast<FunctionExpression>().Select(n => n.Argument)];
        Expression?[] shifts = new Expression?[nodes.Count];
        var common = CommonAngle(arguments, f, variable);
        if (common is null && SplitShifts(arguments, variable) is var (variableParts, constants))
        {
            (common, shifts) = (CommonAngle(variableParts, f, variable), constants);
        }

        if (common is null && LetterAngle(arguments, f, variable) is var (angle, angleMultiples, angleShifts))
        {
            (common, shifts) = ((angle, angleMultiples), angleShifts);
        }

        if (common is not var (u, multiples))
        {
            return null;
        }

        var sName = FreshName(f, "s");
        var cName = FreshName(f, "c");
        var s = Expression.Variable(sName);
        var c = Expression.Variable(cName);
        var h = f;
        var poles = new List<Expression>();
        for (int i = 0; i < nodes.Count; i++)
        {
            var name = ((FunctionExpression)nodes[i]).FunctionName;
            var (sine, cosine) = MultipleAngle(multiples[i], s, c);
            if (shifts[i] is { } shift)
            {
                var sinShift = Expression.Sin(shift).Simplify();
                var cosShift = Expression.Cos(shift).Simplify();
                (sine, cosine) = ((sine * cosShift + cosine * sinShift).Simplify(), (cosine * cosShift - sine * sinShift).Simplify());
            }

            if (name == "tan")
            {
                poles.Add(cosine);
            }

            h = Replace(h, nodes[i], name == "sin" ? sine : name == "cos" ? cosine : sine / cosine);
        }

        if (h.GetVariables().Contains(variable))
        {
            return null;
        }

        EquationSolver.CollectDenominators(h, sName, poles);
        EquationSolver.CollectDenominators(h, cName, poles);
        if (EquationSolver.AsFraction(h, sName, cName) is not { } fraction
            || Monomials(fraction.Numerator, sName, cName) is not { } monomials)
        {
            return null;
        }

        var steps = new List<string>();
        void Add(string description, Expression? e = null, string? rule = null)
        {
            steps.Add(new DerivationStep(description, e, rule).ToString());
            Steps.Add(description, e, rule);
        }

        if (multiples.Any(n => Math.Abs(n) != 1))
        {
            Add($"Multiple angle formulas with u = {u}: sin 2u = 2 sin u cos u, cos 2u = cos^2 u - sin^2 u, and the recurrence "
                + "f((n+1)u) = 2 cos u f(nu) - f((n-1)u)", null, "multiple angle");
        }

        if (shifts.Any(shift => shift is not null))
        {
            Add($"Addition theorem with u = {u}: sin(v + c) = sin v cos c + cos v sin c and cos(v + c) = cos v cos c - sin v sin c "
                + "for the constant shifts " + string.Join(", ", shifts.OfType<Expression>().Distinct()), null, "addition theorem");
            if (monomials.Count == 0 && poles.Count == 0)
            {
                Add("Both sides agree for every angle", null, "identity");
                return new Outcome([], SolutionMethod.Identity, true, [.. steps], false);
            }
        }

        Add($"Write {sName} = sin({u}), {cName} = cos({u})", fraction.Numerator, "substitution");

        bool exact = true;
        if (AngleFamilies(monomials, sName, cName, Add, ref exact) is not { } families)
        {
            return null;
        }

        var allowed = new List<AngleFamily>();
        foreach (var family in families)
        {
            bool first = IsPole(poles, sName, cName, family.Value);
            bool second = family.Half && IsPole(poles, sName, cName, family.Value + Expression.Pi);
            if (first && (!family.Half || second))
            {
                Add($"Discard u = {family.Value}: a denominator of the equation vanishes there", family.Value, "domain check");
            }
            else if (first)
            {
                allowed.Add(new((family.Value + Expression.Pi).Simplify(), false));
            }
            else
            {
                allowed.Add(second ? family with { Half = false } : family);
            }
        }

        var roots = new List<Expression>();
        var k = Expression.Variable(PeriodParameter);
        bool periodic = allowed.Count > 0, restricted = false;
        var requirements = new List<Requirement>();
        var owners = new RootConditions();
        foreach (var family in allowed)
        {
            var value = family.Value + (family.Half ? k * Expression.Pi : 2 * k * Expression.Pi);
            if (InvertInner(u, value.Simplify(), variable, Add, ref exact, ref periodic, ref restricted, requirements, owners, []) is not { } inner)
            {
                return null;
            }

            roots.AddRange(inner);
        }

        var distinct = roots.Distinct().ToImmutableArray();
        Add(distinct.IsEmpty ? "No real solution" : "Solutions of the trigonometric equation", null, "inverse function");
        return new Outcome(distinct, SolutionMethod.InverseTrigonometricFunction, exact, [.. steps], periodic)
        { Restricted = restricted, Requirements = [.. requirements.Distinct()], Owners = owners.ToImmutable() };
    }

    // the roots of g(x) = value: the variable itself, a polynomial, or another function of the variable. 'shared' are the
    // conditions that led to this equation; with those added here they are recorded in 'owners' for every root
    private static List<Expression>? InvertInner(Expression g, Expression value, string variable,
        Action<string, Expression?, string?> add, ref bool exact, ref bool periodic, ref bool restricted,
        List<Requirement> requirements, RootConditions owners, List<Requirement> shared, int depth = 0)
    {
        if (g is VariableExpression v && v.Name == variable)
        {
            var root = value.Simplify();
            owners.Add(root, shared);
            return [root];
        }

        var mine = new List<Requirement>(shared);
        if (value.GetVariables().Contains(PeriodParameter))
        {
            bool renumbered = false;
            int first = requirements.Count;
            if (RestrictFamily(g, value, variable, add, requirements, ref renumbered) is not { } limited)
            {
                return null;
            }

            value = limited;
            restricted |= renumbered;
            mine.AddRange(requirements.GetRange(first, requirements.Count - first));
            if (renumbered)
            {
                mine.Add(NonNegativeIndex());
            }
        }

        // r/x^2 = v gives x = ±sqrt(r/v); a family was renumbered so that r/v > 0
        if (ReciprocalSquare(g, variable) is { } r && !HasParameter(value))
        {
            if (!value.GetVariables().Contains(PeriodParameter) && EquationSolver.SignOfConstant(value) is not { } sign)
            {
                return null;
            }

            if (!value.GetVariables().Contains(PeriodParameter) && EquationSolver.SignOfConstant(value) != (r.IsNegative ? -1 : 1))
            {
                return [];
            }

            var positive = Expression.Sqrt(Expression.Constant(r) / value).Simplify();
            var negative = (-positive).Simplify();
            owners.Add(positive, mine);
            owners.Add(negative, mine);
            add($"{g} = {value}: {variable} = ±{positive}", null, "square root");
            return [positive, negative];
        }

        var equation = (g - value).Simplify();
        if (SolveForReals(equation, variable) is { } poly)
        {
            exact &= poly.IsExact;
            var solved = value.GetVariables().Contains(PeriodParameter) ? [.. poly.Roots.Select(PlainSum)] : poly.Roots.ToList();
            foreach (var root in solved)
            {
                owners.Add(root, mine);
            }

            return solved;
        }

        if (Solve(equation, variable, depth + 1) is not { } nested)
        {
            return null;
        }

        exact &= nested.IsExact;
        periodic |= nested.Periodic;
        restricted |= nested.Restricted;
        requirements.AddRange(nested.Requirements);
        foreach (var root in nested.Roots)
        {
            owners.Add(root, [.. mine, .. nested.Owners.GetValueOrDefault(root, [])]);
        }

        return [.. nested.Roots];
    }

    // a family of a linear argument comes out as -(-k - 2n pi) or c (-k - 2n pi), with a slope also as a quotient of such:
    // multiply the constant into the terms
    private static Expression PlainSum(Expression root)
    {
        if (root is DivideExpression quotient)
        {
            bool negated = quotient.Right is NegateExpression;
            var divisor = negated ? ((NegateExpression)quotient.Right).Operand : quotient.Right;
            var dividend = quotient.Left;
            if (negated && dividend is NegateExpression { Operand: AddExpression or SubtractExpression } inner)
            {
                // -(a) / -b = a / b
                return inner.Operand / divisor;
            }

            var plain = PlainSum(dividend);
            return ReferenceEquals(plain, dividend) ? root : plain / quotient.Right;
        }

        bool nested = root is NegateExpression { Operand: AddExpression or SubtractExpression }
            or MultiplyExpression { Left: ConstantExpression, Right: AddExpression or SubtractExpression };
        if (!nested)
        {
            return root;
        }

        var terms = new List<(Rational Factor, Expression Term)>();
        Collect(root, Rational.One);
        Expression? sum = null;
        foreach (var (factor, term) in terms)
        {
            var size = factor.IsNegative ? -factor : factor;
            var part = size == Rational.One ? term : (Expression.Constant(size) * term).Simplify();
            sum = sum is null
                ? factor.IsNegative ? -part : part
                : factor.IsNegative ? sum - part : sum + part;
        }

        return sum ?? root;

        void Collect(Expression e, Rational factor)
        {
            switch (e)
            {
                case NegateExpression negate:
                    Collect(negate.Operand, -factor);
                    break;
                case AddExpression add:
                    Collect(add.Left, factor);
                    Collect(add.Right, factor);
                    break;
                case SubtractExpression subtract:
                    Collect(subtract.Left, factor);
                    Collect(subtract.Right, -factor);
                    break;
                case MultiplyExpression { Left: ConstantExpression { Value: var c } } product:
                    Collect(product.Right, factor * c);
                    break;
                default:
                    terms.Add((factor, e));
                    break;
            }
        }
    }

    // every argument as a polynomial in the variable with rational coefficients plus a constant; null: not possible or no constant
    private static (List<Expression> Variable, Expression?[] Constants)? SplitShifts(List<Expression> arguments, string variable)
    {
        var parts = new List<Expression>();
        var constants = new Expression?[arguments.Count];
        for (int i = 0; i < arguments.Count; i++)
        {
            if (PolynomialSolver.Coefficients(arguments[i], variable) is not { } coefficients)
            {
                return null;
            }

            Expression? part = null;
            foreach (var (degree, coefficient) in coefficients.OrderByDescending(kv => kv.Key))
            {
                var value = coefficient.Simplify();
                if (degree == 0)
                {
                    if (!value.IsZero)
                    {
                        if (!value.GetVariables().IsEmpty || ValueOf(value) is null)
                        {
                            return null;
                        }

                        constants[i] = value;
                    }

                    continue;
                }

                var x = Expression.Variable(variable);
                var term = value * (degree == 1 ? x : Expression.Pow(x, Expression.Constant(new Rational(degree))));
                part = part is null ? term : part + term;
            }

            if (part is null)
            {
                return null;
            }

            parts.Add(part.Simplify());
        }

        return constants.All(c => c is null) ? null : (parts, constants);
    }

    // arguments q_i (a x + h) + r_i with rational q_i, a slope a and a shift h that may contain letters (they are the same
    // for every argument) and real constants r_i without letters: the angle is u = unit (a x + h), the constants are shifts
    private static (Expression U, List<int> Multiples, Expression?[] Shifts)? LetterAngle(List<Expression> arguments, Expression f, string variable)
    {
        var slopes = new List<Expression>();
        var letters = new List<Expression>();
        var numbers = new List<Expression>();
        foreach (var argument in arguments)
        {
            if (LinearWithLetters(argument, variable) is not var (slope, letter, number))
            {
                return null;
            }

            slopes.Add(slope);
            letters.Add(letter);
            numbers.Add(number);
        }

        if (slopes.All(a => a.GetVariables().IsEmpty) && letters.All(h => h.IsZero))
        {
            return null;
        }

        var (first, shift) = (slopes[0], letters[0]);
        if (first is ConstantExpression { Value.IsNegative: true } or NegateExpression)
        {
            (first, shift) = ((-first).Simplify(), (-shift).Simplify());
        }

        var ratios = new List<Rational>();
        for (int i = 0; i < arguments.Count; i++)
        {
            if ((slopes[i] / first).Simplify() is not ConstantExpression { Value: var q }
                || !(slopes[i] - q * first).Expand().Simplify().IsZero
                || !(letters[i] - q * shift).Expand().Simplify().IsZero)
            {
                return null;
            }

            ratios.Add(q);
        }

        var denominator = ratios.Aggregate(BigInteger.One, (l, q) => l / BigInteger.GreatestCommonDivisor(l, q.Denominator) * q.Denominator);
        var numerator = ratios.Aggregate(BigInteger.Zero, (d, q) => BigInteger.GreatestCommonDivisor(d, (q * denominator).Numerator));
        var unit = new Rational(numerator, denominator);
        if (ratios.Any(q => Rational.Abs(q / unit) > MaxAngleMultiple))
        {
            return null;
        }

        var x = VariableNode(f, variable)!;
        var u = (Expression.Constant(unit) * first * x + Expression.Constant(unit) * shift).Simplify();
        return (u, [.. ratios.Select(q => (int)(q / unit).Numerator)], [.. numbers.Select(r => r.IsZero ? null : r)]);
    }

    // argument = slope x + letter + number: the slope may contain letters, 'letter' is the part of the constant term with
    // letters and 'number' the part without; null: not linear in the variable or not real for all real values of the letters
    internal static (Expression Slope, Expression Letter, Expression Number)? LinearWithLetters(Expression argument, string variable)
    {
        if (PolynomialSolver.Coefficients(argument, variable) is not { } coefficients || coefficients.Keys.Any(d => d > 1)
            || !coefficients.TryGetValue(1, out var slope) || !IsRealForRealLetters(slope = slope.Simplify()) || slope.IsZero)
        {
            return null;
        }

        Expression letter = Expression.Constant(Rational.Zero), number = Expression.Constant(Rational.Zero);
        foreach (var (term, negated) in Terms(coefficients.GetValueOrDefault(0, Expression.Constant(Rational.Zero)).Simplify().Expand().Simplify(), false))
        {
            var signed = negated ? -term : term;
            if (term.GetVariables().IsEmpty)
            {
                number += signed;
            }
            else
            {
                letter += signed;
            }
        }

        (letter, number) = (letter.Simplify(), number.Simplify());
        return IsRealForRealLetters(letter) && (number.IsZero || ValueOf(number) is not null) ? (slope, letter, number) : null;

        static IEnumerable<(Expression Term, bool Negated)> Terms(Expression e, bool negated) => e switch
        {
            AddExpression add => Terms(add.Left, negated).Concat(Terms(add.Right, negated)),
            SubtractExpression subtract => Terms(subtract.Left, negated).Concat(Terms(subtract.Right, !negated)),
            NegateExpression negate => Terms(negate.Operand, !negated),
            _ => [(e, negated)],
        };
    }

    // arithmetic in real letters and real constants, which is real wherever it is defined
    private static bool IsRealForRealLetters(Expression e) => e.GetVariables().IsEmpty
        ? ValueOf(e) is not null
        : e switch
        {
            VariableExpression v => v.Name != "i",
            AddExpression or SubtractExpression or MultiplyExpression or DivideExpression or NegateExpression => e.GetChildren().All(IsRealForRealLetters),
            PowerExpression { Exponent: ConstantExpression { Value.IsInteger: true } } p => IsRealForRealLetters(p.Base),
            FunctionExpression { FunctionName: KnownFunctions.Sin or KnownFunctions.Cos or KnownFunctions.Exp } g => IsRealForRealLetters(g.Argument),
            _ => false,
        };

    // arguments n_i u with integers n_i and one polynomial u with rational coefficients
    private static (Expression U, List<int> Multiples)? CommonAngle(List<Expression> arguments, Expression f, string variable)
    {
        var parts = new List<Dictionary<int, Rational>>();
        foreach (var argument in arguments)
        {
            if (RationalPolynomial(argument, variable) is not { } p || !p.Keys.Any(d => d > 0))
            {
                return null;
            }

            parts.Add(p);
        }

        var first = parts[0];
        int lead = first.Keys.Max();
        var direction = first[lead].IsNegative ? first.ToDictionary(kv => kv.Key, kv => -kv.Value) : first;
        var ratios = new List<Rational>();
        foreach (var part in parts)
        {
            if (part.Count != direction.Count || !part.TryGetValue(lead, out var top))
            {
                return null;
            }

            var q = top / direction[lead];
            if (direction.Any(kv => !part.TryGetValue(kv.Key, out var c) || c != kv.Value * q))
            {
                return null;
            }

            ratios.Add(q);
        }

        var denominator = ratios.Aggregate(BigInteger.One, (l, q) => l / BigInteger.GreatestCommonDivisor(l, q.Denominator) * q.Denominator);
        var numerator = ratios.Aggregate(BigInteger.Zero, (d, q) => BigInteger.GreatestCommonDivisor(d, (q * denominator).Numerator));
        var unit = new Rational(numerator, denominator);
        var multiples = new List<int>();
        foreach (var q in ratios)
        {
            var n = q / unit;
            if (Rational.Abs(n) > MaxAngleMultiple)
            {
                return null;
            }

            multiples.Add((int)n.Numerator);
        }

        var x = VariableNode(f, variable)!;
        Expression? u = null;
        foreach (var (degree, coefficient) in direction.OrderByDescending(kv => kv.Key))
        {
            var scaled = coefficient * unit;
            Expression monomial = degree == 0 ? Expression.Constant(Rational.One)
                : degree == 1 ? x : Expression.Pow(x, Expression.Constant(new Rational(degree)));
            var term = degree == 0 ? Expression.Constant(scaled) : scaled == Rational.One ? monomial : Expression.Constant(scaled) * monomial;
            u = u is null ? term : u + term;
        }

        return (u!, multiples);
    }

    // (sin nu, cos nu) as polynomials in s = sin u and c = cos u
    private static (Expression Sine, Expression Cosine) MultipleAngle(int n, Expression s, Expression c)
    {
        Expression zero = Expression.Constant(Rational.Zero), one = Expression.Constant(Rational.One);
        var (previousSin, previousCos, sin, cos) = (zero, one, s, c);
        for (int i = 2; i <= Math.Abs(n); i++)
        {
            (previousSin, previousCos, sin, cos) =
                (sin, cos, (2 * c * sin - previousSin).Expand().Simplify(), (2 * c * cos - previousCos).Expand().Simplify());
        }

        return n < 0 ? ((-sin).Simplify(), cos) : (sin, cos);
    }

    // p as the sum of q_ij c^i s^j with constants q_ij, keyed (i, j)
    private static Dictionary<(int C, int S), Expression>? Monomials(Expression p, string sName, string cName)
    {
        if (PolynomialSolver.Coefficients(p, cName) is not { } byCosine)
        {
            return null;
        }

        var result = new Dictionary<(int, int), Expression>();
        foreach (var (i, coefficient) in byCosine)
        {
            if (PolynomialSolver.Coefficients(coefficient, sName) is not { } bySine)
            {
                return null;
            }

            foreach (var (j, q) in bySine)
            {
                var value = q.Simplify();
                if (i > MaxSubstitutionDegree || j > MaxSubstitutionDegree || !value.GetVariables().IsEmpty)
                {
                    return null;
                }

                if (!IsNegligible(value))
                {
                    result[(i, j)] = value;
                }
            }
        }

        return result;
    }

    private static List<AngleFamily>? AngleFamilies(Dictionary<(int C, int S), Expression> monomials, string sName, string cName,
        Action<string, Expression?, string?> add, ref bool exact)
    {
        if (monomials.ContainsKey((0, 1)) && monomials.ContainsKey((1, 0)) && monomials.Keys.All(m => m.C + m.S <= 1))
        {
            return AmplitudePhase(monomials[(0, 1)], monomials[(1, 0)],
                monomials.TryGetValue((0, 0), out var constant) ? (-constant).Simplify() : Expression.Constant(Rational.Zero), add);
        }

        var rational = new List<(int C, int S, Rational Q)>();
        foreach (var ((i, j), q) in monomials)
        {
            if (q is not ConstantExpression { Value: var value })
            {
                return IrrationalFamilies(monomials, sName, cName, add, ref exact);
            }

            rational.Add((i, j, value));
        }

        // A + C B with C^2 = 1 - t^2 where t is the 'other' function
        (Polynomial<Rational> A, Polynomial<Rational> B) Reduce(bool keepSine)
        {
            var t = Polynomial.X;
            var square = Polynomial.Of(Rational.One) - t * t;
            var a = Polynomial.Of(Rational.Zero);
            var b = Polynomial.Of(Rational.Zero);
            foreach (var (i, j, q) in rational)
            {
                var (kept, removed) = keepSine ? (j, i) : (i, j);
                var term = (t.Pow(kept) * square.Pow(removed / 2)).Scale(q);
                if (removed % 2 == 0) { a += term; }
                else { b += term; }
            }

            return (a, b);
        }

        var (a, b) = Reduce(keepSine: true);                  // A(s) + c B(s)
        var (a2, b2) = Reduce(keepSine: false);               // A(c) + s B(c)
        var result = new List<AngleFamily>();
        if (a.IsZero && b.IsZero)
        {
            return null;                                      // holds for every angle
        }

        bool ok = true, allExact = exact;
        if (b.IsZero) { add("Only the sine remains", a.ToExpression(sName), "Pythagorean identity"); Sine(a, 0); }
        else if (b2.IsZero) { add("Only the cosine remains", a2.ToExpression(cName), "Pythagorean identity"); Cosine(a2); }
        else if (a2.IsZero) { add($"{sName} is a factor: {sName} = 0 or the cofactor vanishes", b2.ToExpression(cName), "factor"); Sine(Polynomial.X, 0); Cosine(b2); }
        else if (a.IsZero) { add($"{cName} is a factor: {cName} = 0 or the cofactor vanishes", b.ToExpression(sName), "factor"); Cosine(Polynomial.X); Sine(b, 0); }
        else
        {
            var gcd = Polynomial.QuietGcd(a, b);
            if (gcd.Degree > 0)
            {
                add($"Common factor of the sine part and the cosine part: {gcd.ToExpression(sName)} = 0 or the cofactor vanishes", null, "factor");
                Sine(gcd, 0);
                a /= gcd;
                b /= gcd;
            }

            if (a.IsZero)
            {
                Cosine(Polynomial.X);
            }
            else if (a.Degree == 0 && b.Degree == 0)
            {
                Cosine(Polynomial.X + a[0] / b[0]);
            }
            else if (!b.IsZero)
            {
                var square = a * a - (Polynomial.Of(Rational.One) - Polynomial.X * Polynomial.X) * b * b;
                add($"Isolate {cName} = -A/B and square with {cName}^2 = 1 - {sName}^2; the sign of -A/B fixes the branch",
                    square.ToExpression(sName), "Pythagorean identity");
                Squared(square, a, b);
            }
        }

        exact = allExact;
        return ok ? Merge(result) : null;

        // the real roots in [-1, 1], with the sign of 1 - |root| (0: |root| = 1)
        List<(Expression Root, Rational Value)> Roots(Polynomial<Rational> p)
        {
            var found = new List<(Expression, Rational)>();
            if (p.Degree <= 0)
            {
                return found;
            }

            if (PolynomialSolver.Solve(p.ToExpression("t"), "t") is not { } outcome)
            {
                ok = false;
                return found;
            }

            allExact &= outcome.IsExact;
            var seen = new List<Rational>();
            int real = 0;
            foreach (var root in outcome.Roots.Where(r => !r.GetVariables().Contains("i")))
            {
                if (ValueOf(root) is not { } value)
                {
                    ok = false;
                    return found;
                }

                if (seen.Any(other => Rational.Abs(other - value) < Negligible))
                {
                    continue;
                }

                seen.Add(value);
                real++;
                if (Rational.Abs(value) <= Rational.One + Negligible)
                {
                    found.Add((root, value));
                }
            }

            // no real root may be lost to a formula with complex intermediate values
            var bound = p.RootBound() + 1;
            var squareFree = p / Polynomial.QuietGcd(p, p.Derivative());
            ok &= real == Polynomial.CountRoots(squareFree.SturmSequence(), -bound, bound);
            return found;
        }

        void Sine(Polynomial<Rational> p, int cosineSign)
        {
            foreach (var (root, value) in Roots(p))
            {
                SineRoot(root, value, cosineSign);
            }
        }

        void SineRoot(Expression root, Rational value, int cosineSign)
        {
            var asin = Expression.Function("arcsin", root).Simplify();
            add($"sin u = {root}", null, "arcsine");
            if (cosineSign >= 0 || Rational.Abs(Rational.Abs(value) - 1) < Negligible)
            {
                result.Add(new(asin, false));
            }

            if (cosineSign <= 0 && Rational.Abs(Rational.Abs(value) - 1) >= Negligible)
            {
                result.Add(new((Expression.Pi - asin).Simplify(), false));
            }
        }

        void Cosine(Polynomial<Rational> p)
        {
            foreach (var (root, value) in Roots(p))
            {
                var acos = Expression.Function("arccos", root).Simplify();
                add($"cos u = {root}", null, "arccosine");
                result.Add(new(acos, false));
                if (Rational.Abs(Rational.Abs(value) - 1) >= Negligible)
                {
                    result.Add(new((-acos).Simplify(), false));
                }
            }
        }

        void Squared(Polynomial<Rational> square, Polynomial<Rational> a1, Polynomial<Rational> b1)
        {
            foreach (var (root, value) in Roots(square))
            {
                var product = -(Value(a1, value) * Value(b1, value));
                int sign = Rational.Abs(product) < Negligible ? 0 : product.IsNegative ? -1 : 1;
                SineRoot(root, value, sign);
            }
        }

        static Rational Value(Polynomial<Rational> p, Rational x)
        {
            var sum = Rational.Zero;
            for (int i = p.Degree; i >= 0; i--)
            {
                sum = sum * x + p[i];
            }

            return sum;
        }
    }

    private static bool IsNegligible(Expression e)
        => e.IsZero || (e is not ConstantExpression && ValueOf(e) is { } v && Rational.Abs(v) < Negligible);

    // irrational coefficients: one function alone, or degree two through the double angle
    private static List<AngleFamily>? IrrationalFamilies(Dictionary<(int C, int S), Expression> monomials, string sName, string cName,
        Action<string, Expression?, string?> add, ref bool exact)
    {
        Expression zero = Expression.Constant(Rational.Zero);
        Expression Get(int i, int j) => monomials.TryGetValue((i, j), out var q) ? q : zero;

        if (monomials.Keys.All(m => m.C + m.S <= 1))
        {
            bool cosine = monomials.ContainsKey((1, 0));
            var coefficient = cosine ? Get(1, 0) : Get(0, 1);
            if (coefficient.IsZero)
            {
                add($"{Get(0, 0)} = 0 is false: no angle solves the equation", null, "range");
                return [];
            }

            var ratio = (-Get(0, 0) / coefficient).Simplify();
            if (ValueOf(ratio) is not { } value)
            {
                return null;
            }

            if (Rational.Abs(value) > Rational.One + Negligible)
            {
                add($"{(cosine ? "cos" : "sin")} u = {ratio} is outside [-1, 1]", ratio, "range");
                return [];
            }

            bool extremal = Rational.Abs(Rational.Abs(value) - 1) < Negligible;
            var inverse = Expression.Function(cosine ? "arccos" : "arcsin", ratio).Simplify();
            add($"{(cosine ? "cos" : "sin")} u = {ratio}", null, cosine ? "arccosine" : "arcsine");
            List<AngleFamily> found = [new(inverse, false)];
            if (!extremal)
            {
                found.Add(new(cosine ? (-inverse).Simplify() : (Expression.Pi - inverse).Simplify(), false));
            }

            return Merge(found);
        }

        if (!monomials.Keys.All(m => m.C + m.S is 0 or 2))
        {
            return null;
        }

        Expression two = Expression.Constant(new Rational(2));
        var reduced = new Dictionary<(int C, int S), Expression>();
        foreach (var (key, q) in new[]
        {
            ((0, 1), (Get(1, 1) / two).Simplify()),
            ((1, 0), ((Get(2, 0) - Get(0, 2)) / two).Simplify()),
            ((0, 0), ((Get(2, 0) + Get(0, 2)) / two + Get(0, 0)).Simplify()),
        })
        {
            if (!IsNegligible(q))
            {
                reduced[key] = q;
            }
        }

        if (reduced.Count == 0)
        {
            return null;                                      // holds for every angle
        }

        add("Double angle with v = 2u: sin^2 u = (1 - cos v)/2, sin u cos u = (sin v)/2, cos^2 u = (1 + cos v)/2",
            null, "multiple angle");
        if (AngleFamilies(reduced, sName, cName, add, ref exact) is not { } doubled)
        {
            return null;
        }

        var result = new List<AngleFamily>();
        foreach (var family in doubled)
        {
            result.Add(new((family.Value / two).Simplify(), true));
            if (family.Half)
            {
                result.Add(new(((family.Value + Expression.Pi) / two).Simplify(), true));
            }
        }

        return result;
    }

    // a sin u + b cos u = c as R sin(u + phi) = c with R = sqrt(a^2 + b^2), cos phi = a/R, sin phi = b/R
    private static List<AngleFamily>? AmplitudePhase(Expression a, Expression b, Expression c, Action<string, Expression?, string?> add)
    {
        if (ValueOf(a) is not { } av || ValueOf(b) is not { } bv || ValueOf(c) is not { } cv || av.IsZero || bv.IsZero)
        {
            return null;
        }

        var radius = Expression.Sqrt((a * a + b * b).Simplify()).Simplify();
        var atan = Expression.Function("arctan", (b / a).Simplify()).Simplify();
        var phase = !av.IsNegative ? atan : (bv.IsNegative ? atan - Expression.Pi : atan + Expression.Pi).Simplify();
        add($"a sin u + b cos u = R sin(u + phi) with R = sqrt(a^2 + b^2) = {radius}, phi = atan2(b, a) = {phase}: {ExpressionText.Factor(radius)} sin(u + {phase}) = {c}",
            null, "amplitude-phase form");

        var excess = cv * cv - av * av - bv * bv;
        if (excess > Negligible)
        {
            add($"|c| > R: {ExpressionText.Factor(radius)} sin(u + phi) = {c} has no solution", null, "range");
            return [];
        }

        var minusPhase = (-phase).Simplify();
        if (cv.IsZero)
        {
            return Merge([new(minusPhase, true)]);
        }

        var ratio = Rational.Abs(excess) < Negligible
            ? Expression.Constant(cv.IsNegative ? Rational.NegativeOne : Rational.One)
            : (c / radius).Simplify();
        var asin = Expression.Function("arcsin", ratio).Simplify();
        List<AngleFamily> families = [new((asin - phase).Simplify(), false)];
        if (Rational.Abs(excess) >= Negligible)
        {
            families.Add(new((Expression.Pi - asin - phase).Simplify(), false));
        }

        return Merge(families);
    }

    private static readonly Rational Negligible = new(1, BigInteger.Pow(10, 25));

    private static Rational? ValueOf(Expression e)
    {
        try { return e.Evaluate(EvaluationContext.Empty.WithDigits(60)); }
        catch (Exception ex) when (ex is ArithmeticException or ArgumentException or InvalidOperationException or NotSupportedException or KeyNotFoundException) { return null; }
    }

    private static bool IsPole(List<Expression> poles, string sName, string cName, Expression angle)
    {
        if (poles.Count == 0 || ValueOf(Expression.Sin(angle)) is not { } sine || ValueOf(Expression.Cos(angle)) is not { } cosine)
        {
            return false;
        }

        var at = EvaluationContext.Empty.WithDigits(60).With(sName, sine).With(cName, cosine);
        return poles.Any(p =>
        {
            try { return Rational.Abs(p.Evaluate(at)) < Negligible; }
            catch (ArithmeticException) { return true; }
        });
    }

    // equal angles once, and two angles that differ by pi as one family with the period pi
    private static List<AngleFamily> Merge(List<AngleFamily> families)
    {
        var turn = 2 * RationalMath.Pi(60);
        var values = new List<(AngleFamily Family, Rational Value)>();
        foreach (var family in families)
        {
            if (ValueOf(family.Value) is not { } value)
            {
                return families;
            }

            value -= turn * Rational.Floor(value / turn);
            if (values.All(o => !Same(o.Value, value, turn)))
            {
                values.Add((family, value));
            }
        }

        var result = new List<AngleFamily>();
        while (values.Count > 0)
        {
            var (family, value) = values[0];
            values.RemoveAt(0);
            int opposite = values.FindIndex(o => Same(o.Value, value + turn / 2, turn));
            if (opposite < 0)
            {
                result.Add(family);
                continue;
            }

            var other = values[opposite];
            values.RemoveAt(opposite);
            var pick = Rational.Abs(ValueOf(other.Family.Value) ?? turn) < Rational.Abs(ValueOf(family.Value) ?? turn) ? other.Family : family;
            result.Add(pick with { Half = true });
        }

        return result;

        static bool Same(Rational a, Rational b, Rational turn)
        {
            var d = (a - b) / turn;
            return Rational.Abs(d - Rational.Floor(d + new Rational(1, 2))) < Negligible;
        }
    }
}
