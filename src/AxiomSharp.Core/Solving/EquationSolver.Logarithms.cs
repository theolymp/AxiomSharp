using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Core.Simplification;

namespace AxiomSharp.Core.Solving;

public partial class EquationSolver
{
    private sealed record LogTerm(Rational Coefficient, Expression Argument);

    // Coefficient · Factor · [ln Argument] / [ln Base]; Base zero: no denominator
    private sealed record ConstantPart(Rational Coefficient, Expression? Factor, Rational Base, Rational? Argument);

    /// <summary>
    /// Equations in logarithms of polynomials. Monomial arguments $u_i = c_i x^{n_i}$ use $\ln u_i = \ln|c_i| + n_i t$ with
    /// $t = \ln|x|$ on each sign of $x$ on which every $u_i$ is positive. Otherwise a linear combination
    /// $\sum n_i \ln u_i = K$ becomes $\prod u_i^{n_i} = e^{K}$ with every $u_i > 0$. <c>null</c>: not of this form.
    /// </summary>
    private static SolutionResult? SolveLogarithms(Expression f, string variable)
    {
        var logarithms = new List<Expression>();
        Find(f);
        if (logarithms.Count == 0)
        {
            return null;
        }

        return MonomialLogarithms(f, variable, logarithms) ?? CombinedLogarithms(f, variable);

        void Find(Expression e)
        {
            if (e is FunctionExpression { FunctionName: KnownFunctions.Ln or "log" } && e.GetVariables().Contains(variable))
            {
                if (!logarithms.Contains(e))
                {
                    logarithms.Add(e);
                }

                return;
            }

            foreach (var child in e.GetChildren())
            {
                Find(child);
            }
        }
    }

    // ln(c x^n) = ln|c| + n ln|x| where c x^n > 0
    private static SolutionResult? MonomialLogarithms(Expression f, string variable, List<Expression> logarithms)
    {
        var monomials = new List<(Expression Node, Rational C, int N)>();
        foreach (var node in logarithms)
        {
            if (FunctionInversion.RationalPolynomial(((FunctionExpression)node).Argument, variable) is not { Count: 1 } p)
            {
                return null;
            }

            var (n, c) = p.Single();
            if (n == 0)
            {
                return null;
            }

            monomials.Add((node, c, n));
        }

        var t = "t";
        while (f.GetVariables().Contains(t))
        {
            t += "1";
        }

        var tVar = Expression.Variable(t);
        var steps = new List<string>();
        void Add(string description, Expression? e = null, string? rule = null)
        {
            steps.Add(new DerivationStep(description, e, rule).ToString());
            Steps.Add(description, e, rule);
        }

        var roots = new List<Expression>();
        bool exact = true;
        foreach (int sign in new[] { 1, -1 })
        {
            if (monomials.Any(m => (sign < 0 && m.N % 2 != 0 ? -m.C : m.C) <= Rational.Zero))
            {
                continue;                      // one of the arguments is not positive for this sign of the variable
            }

            var h = f;
            foreach (var (node, c, n) in monomials)
            {
                var size = Rational.Abs(c);
                Expression image = Expression.Constant(new Rational(n)) * tVar;
                if (size != Rational.One)
                {
                    image = Expression.Log(Expression.Constant(size)) + image;
                }

                h = ReplaceAll(h, node, image);
            }

            if (h.GetVariables().Contains(variable) || AsFraction(h, t) is not { } fraction
                || PolynomialSolver.Coefficients(fraction.Numerator, t) is not { } coefficients
                || !coefficients.Any(k => k.Key > 0 && !k.Value.Simplify().IsZero)
                || FunctionInversion.SolveForReals(fraction.Numerator, t) is not { } outcome)
            {
                return null;
            }

            var side = sign > 0 ? $"{variable} > 0" : $"{variable} < 0";
            Add($"For {side}: ln(c {variable}^n) = ln|c| + n {t} with {t} = ln|{variable}|", fraction.Numerator, "logarithm of a power");
            exact &= outcome.IsExact;
            foreach (var value in outcome.Roots)
            {
                if (fraction.Denominator is { } d && IsZeroAt(d, t, value) is var pole && pole != false)
                {
                    if (pole is null)
                    {
                        return null;
                    }

                    continue;
                }

                Expression x = Expression.Exp(value.Simplify()).Simplify();
                roots.Add(sign > 0 ? x : (-x).Simplify());
            }
        }

        return new SolutionResult([.. roots.Distinct()], SolutionMethod.LogarithmIdentities, exact, [.. steps]);
    }

    // k·(sum of rational multiples of logarithms, over one common ln g or none) plus constants: one logarithm of a product.
    // With onlyNew, equations the later methods already solve are left to them.
    private static SolutionResult? CombinedLogarithms(Expression f, string variable, bool onlyNew = false)
    {
        var terms = new List<LogTerm>();
        var constants = new List<ConstantPart>();
        var denominators = new List<Expression>();
        Expression? factor = null;                      // the common constant factor k of the logarithm terms
        Rational? commonBase = null;                    // the common g of the denominators ln g; zero: none
        bool never = false;                             // a logarithm of a number that is not positive
        if (f.GetVariables().Count != 1 || !f.ContainsVariable(variable) || !Split(f, Rational.One, null, Rational.Zero) || terms.Count == 0)
        {
            return null;
        }

        var g = commonBase!.Value;
        var fractions = new List<(Expression Numerator, Expression? Denominator)>();
        foreach (var term in terms)
        {
            if (AsFraction(term.Argument, variable) is not { } u || FunctionInversion.RationalPolynomial(u.Numerator, variable) is null
                || (u.Denominator is { } d && FunctionInversion.RationalPolynomial(d, variable) is null))
            {
                return null;
            }

            fractions.Add(u);
        }

        if (onlyNew && !never && g.IsZero && factor is null)
        {
            // one logarithm, ln u - ln v, and arguments that are all polynomials without a new shape are solved elsewhere
            var distinct = terms.Select(t => t.Argument).Distinct().Count();
            if (distinct < 2 || (constants.Count == 0 && terms.Count == 2 && terms[0].Coefficient == -terms[1].Coefficient
                    && Rational.Abs(terms[0].Coefficient).IsOne))
            {
                return null;
            }
        }

        var positive = string.Join(", ", terms.Select(t => $"{t.Argument} > 0").Distinct());
        if (never)
        {
            var none = "A logarithm of a number that is not positive is not real: the equation is nowhere defined";
            Steps.Add(none, null, rule: "domain check");
            return new SolutionResult([], SolutionMethod.LogarithmIdentities, true, [none]);
        }

        // divide by k: the logarithms of x on the left, K = k_e + ln Q + E on the right
        var parts = new List<(Rational Rational, Rational Number, Rational Power, Expression? Other)>();
        foreach (var c in constants)
        {
            if (Divide(c) is not { } part)
            {
                return null;
            }

            parts.Add(part);
        }

        var scale = terms.Select(t => t.Coefficient).Concat(parts.Where(p => !p.Number.IsOne).Select(p => p.Power))
            .Aggregate(System.Numerics.BigInteger.One, (l, q) => l / System.Numerics.BigInteger.GreatestCommonDivisor(l, q.Denominator) * q.Denominator);
        Expression left = Expression.Constant(Rational.One), right = Expression.Constant(Rational.One);
        for (int i = 0; i < terms.Count; i++)
        {
            var n = terms[i].Coefficient * scale;
            if (Rational.Abs(n) > 16)
            {
                return null;
            }

            int size = (int)Rational.Abs(n).Numerator;
            var (numerator, denominator) = fractions[i];
            if (n.IsNegative)
            {
                right *= Power(numerator, size);
                if (denominator is not null) { left *= Power(denominator, size); }
            }
            else
            {
                left *= Power(numerator, size);
                if (denominator is not null) { right *= Power(denominator, size); }
            }
        }

        var number = Rational.One;
        var shift = Rational.Zero;
        Expression? exponent = null;
        foreach (var part in parts)
        {
            shift -= part.Rational * scale;                 // the constants change sides
            if (!part.Number.IsOne)
            {
                var e = -part.Power * scale;
                if (Rational.Abs(e) > 64)
                {
                    return null;
                }

                number *= Rational.Power(part.Number, (int)e.Numerator);
            }

            if (part.Other is { } other)
            {
                var scaled = Expression.Constant(new Rational(-scale)) * other;
                exponent = exponent is null ? scaled : exponent + scaled;
            }
        }

        if (!shift.IsZero)
        {
            var k = Expression.Constant(shift);
            exponent = exponent is null ? k : k + exponent;
        }

        if (!number.IsOne)
        {
            right = Expression.Constant(number) * right;
        }

        if (exponent is not null)
        {
            right *= Expression.Exp(exponent.Simplify());
        }

        left = left.Simplify();
        right = right.Simplify();
        var equation = (left - right).Expand().Simplify();
        var step = $"Combine the logarithms, ln u + ln v = ln(u v): {left} = {right}, with {positive}";
        if (equation.IsZero)
        {
            // without the conditions that another one implies: x > 0 makes x x > 0 superfluous
            var needed = DomainFilter.Prune(
            [
                .. terms.Select(t => t.Argument).Distinct()
                    .Select(u => new Requirement(u > Expression.Constant(Rational.Zero), "argument of ln")),
                .. denominators.Distinct().Select(d => new Requirement(d.NotEqualTo(Expression.Constant(Rational.Zero)), "a denominator must not vanish")),
            ]);
            var every = $"Both sides are equal: every {variable} with {string.Join(", ", needed.Select(r => r.Condition))} solves the equation";
            Steps.Add(step, equation, rule: "logarithm of a product");
            Steps.Add(every, null, rule: "identity");
            return new SolutionResult([], SolutionMethod.Identity, true, [step, every]) { Requirements = [.. needed] };
        }

        if (PolynomialSolver.Coefficients(equation, variable) is not { } coefficients)
        {
            return null;
        }

        var degree = coefficients.Where(k => !k.Value.Simplify().IsZero).Select(k => k.Key).DefaultIfEmpty(0).Max();
        if (degree == 0)
        {
            if (equation is not ConstantExpression && SignAt(equation, variable, Expression.Constant(Rational.Zero)) is null or 0)
            {
                return null;
            }

            Steps.Add(step, equation, rule: "logarithm of a product");
            return new SolutionResult([], SolutionMethod.LogarithmIdentities, true, [step, $"The difference of the sides is {equation}, never zero"]);
        }

        if ((exponent is not null && degree > 2) || FunctionInversion.SolveForReals(equation, variable) is not { } outcome)
        {
            return null;
        }

        var steps = new List<string> { step };
        Steps.Add(step, equation, rule: "logarithm of a product");
        var kept = new List<Expression>();
        foreach (var root in outcome.Roots)
        {
            string? reason = null;
            for (int i = 0; i < terms.Count && reason is null; i++)
            {
                var (numerator, denominator) = fractions[i];
                var bad = $"Discard {variable} = {root}: the argument {terms[i].Argument} of a logarithm is not positive";
                var sign = SignAt(numerator, variable, root) * (denominator is null ? 1 : SignAt(denominator, variable, root));
                if (sign is null && IsZeroAt(numerator, variable, root) != true && (denominator is null || IsZeroAt(denominator, variable, root) != true))
                {
                    return null;                       // the sign is not proved: refuse
                }

                if (sign is null or <= 0)
                {
                    reason = bad;
                }
            }

            if (reason is null)
            {
                var zeros = denominators.Select(d => IsZeroAt(d, variable, root)).ToList();
                if (zeros.Contains(true))
                {
                    reason = $"Discard {variable} = {root}: a denominator of the equation vanishes there";
                }
                else if (zeros.Contains(null))
                {
                    return null;
                }
            }

            if (reason is null)
            {
                kept.Add(root);
                continue;
            }

            steps.Add(reason);
            Steps.Add(reason, root, rule: "domain check");
        }

        return new SolutionResult([.. kept], SolutionMethod.LogarithmIdentities, outcome.IsExact, [.. steps, .. outcome.Steps]);

        static Expression Power(Expression u, int n) => n == 1 ? u : Expression.Pow(u, Expression.Constant(new Rational(n)));

        // c = r·k'·[ln q]/[ln g'], divided by k/[ln g]
        (Rational, Rational, Rational, Expression?)? Divide(ConstantPart c)
        {
            bool sameFactor = Equals(c.Factor, factor);
            var r = c.Coefficient;
            if (sameFactor)
            {
                if (c.Argument is not { } q)
                {
                    if (c.Base == g) { return (r, Rational.One, Rational.Zero, null); }              // r
                    if (c.Base.IsZero) { return (Rational.Zero, g, r, null); }                       // r ln g
                }
                else
                {
                    if (c.Base == g) { return (Rational.Zero, q, r, null); }                        // r ln q
                    if (c.Base.IsZero && LogarithmSums.Primitive(q) is var (root, m) && root == g)
                    {
                        return (r * m, Rational.One, Rational.Zero, null);                          // r ln q / ln g
                    }
                }
            }

            Expression other = Expression.Constant(r);
            if (!sameFactor && c.Factor is not null) { other *= c.Factor; }
            if (c.Argument is { } argument) { other *= Expression.Log(Expression.Constant(argument)); }
            if (!c.Base.IsZero) { other /= Expression.Log(Expression.Constant(c.Base)); }
            if (!g.IsZero) { other *= Expression.Log(Expression.Constant(g)); }
            if (!sameFactor && factor is not null) { other /= factor; }
            return (Rational.Zero, Rational.One, Rational.Zero, other);
        }

        // c·k·e/ln b, with b = 0 for no base
        bool Split(Expression e, Rational c, Expression? k, Rational b)
        {
            if (!e.GetVariables().Contains(variable))
            {
                switch (e)
                {
                    case ConstantExpression { Value: var v }:
                        if (!v.IsZero) { constants.Add(new(c * v, k, b, null)); }
                        return true;
                    case FunctionExpression { FunctionName: KnownFunctions.Ln or "log", Argument: ConstantExpression { Value: var q } }:
                        if (q <= Rational.Zero) { never = true; }
                        else if (!q.IsOne) { constants.Add(new(c, k, b, q)); }
                        return true;
                }
            }

            switch (e)
            {
                case AddExpression s: return Split(s.Left, c, k, b) && Split(s.Right, c, k, b);
                case SubtractExpression s: return Split(s.Left, c, k, b) && Split(s.Right, -c, k, b);
                case NegateExpression n: return Split(n.Operand, -c, k, b);
                case MultiplyExpression { Left: ConstantExpression { Value: var v } } m: return Split(m.Right, c * v, k, b);
                case MultiplyExpression { Right: ConstantExpression { Value: var v } } m: return Split(m.Left, c * v, k, b);
                case DivideExpression { Right: ConstantExpression { Value: { IsZero: false } v } } d: return Split(d.Left, c / v, k, b);
                case MultiplyExpression m when IsFactor(m.Left): return Split(m.Right, c, Times(k, m.Left), b);
                case MultiplyExpression m when IsFactor(m.Right): return Split(m.Left, c, Times(k, m.Right), b);
                case DivideExpression { Right: FunctionExpression { FunctionName: KnownFunctions.Ln or "log", Argument: ConstantExpression { Value: var q } } } d
                    when b.IsZero && LogarithmSums.Primitive(q) is var (root, exponent):
                    return Split(d.Left, c / exponent, k, root);
            }

            if (!e.GetVariables().Contains(variable))
            {
                if (!IsFactor(e)) { return false; }
                constants.Add(new(c, Times(k, e), b, null));
                return true;
            }

            if (e is FunctionExpression { FunctionName: KnownFunctions.Ln or "log", Argument: var u })
            {
                if (terms.Count == 0) { (factor, commonBase) = (k, b); }
                else if (!Equals(factor, k) || commonBase != b) { return false; }
                terms.Add(new(c, u));
                return true;
            }

            // x·(1/(x ln 2)) and similar: a constant where it is defined
            if (CancelledConstant(e, variable) is not { } simplified)
            {
                return false;
            }

            CollectDenominators(e);
            return Split(simplified, c, k, b);
        }

        // a constant factor that is proved to be non-zero
        bool IsFactor(Expression e) => !e.GetVariables().Contains(variable)
            && SignAt(e, variable, Expression.Constant(Rational.Zero)) is 1 or -1;

        static Expression Times(Expression? a, Expression b) => a is null ? b : a * b;

        void CollectDenominators(Expression e)
        {
            if (e is DivideExpression d && d.Right.GetVariables().Contains(variable))
            {
                denominators.Add(d.Right);
            }

            foreach (var child in e.GetChildren())
            {
                CollectDenominators(child);
            }
        }
    }

    // a product or quotient of constants and polynomials whose polynomials cancel to a number, as constant factors alone
    private static Expression? CancelledConstant(Expression e, string variable)
    {
        Expression numerator = Expression.Constant(Rational.One), denominator = Expression.Constant(Rational.One);
        var above = new List<Expression>();
        var below = new List<Expression>();
        if (!Factors(e, false))
        {
            return null;
        }

        var top = FunctionInversion.RationalPolynomial(numerator, variable);
        var bottom = FunctionInversion.RationalPolynomial(denominator, variable);
        if (top is null || bottom is null || top.Count == 0 || bottom.Count == 0 || top.Keys.Max() != bottom.Keys.Max())
        {
            return null;
        }

        var ratio = top[top.Keys.Max()] / bottom[bottom.Keys.Max()];
        if (top.Count != bottom.Count || bottom.Any(k => !top.TryGetValue(k.Key, out var t) || t != ratio * k.Value))
        {
            return null;
        }

        Expression result = Expression.Constant(ratio);
        foreach (var factor in above)
        {
            result *= factor;
        }

        foreach (var factor in below)
        {
            result /= factor;
        }

        return result;

        bool Factors(Expression node, bool inverted)
        {
            if (!node.GetVariables().Contains(variable))
            {
                (inverted ? below : above).Add(node);
                return true;
            }

            switch (node)
            {
                case MultiplyExpression m: return Factors(m.Left, inverted) && Factors(m.Right, inverted);
                case DivideExpression d: return Factors(d.Left, inverted) && Factors(d.Right, !inverted);
                case NegateExpression n: above.Add(Expression.Constant(Rational.NegativeOne)); return Factors(n.Operand, inverted);
            }

            if (FunctionInversion.RationalPolynomial(node, variable) is null)
            {
                return false;
            }

            if (inverted) { denominator *= node; }
            else { numerator *= node; }
            return true;
        }
    }

    private static Expression ReplaceAll(Expression e, Expression target, Expression replacement)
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

        var mapped = children.Select(c => ReplaceAll(c, target, replacement)).ToList();
        return mapped.SequenceEqual(children) ? e : e.WithChildren(mapped);
    }
}
