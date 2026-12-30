using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Core.Solving;

public partial class EquationSolver
{
    private sealed record LogTerm(Rational Coefficient, Expression Argument);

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
                if (fraction.Denominator is { } d && IsZeroAt(d, t, value))
                {
                    continue;
                }

                Expression x = Expression.Exp(value.Simplify()).Simplify();
                roots.Add(sign > 0 ? x : (-x).Simplify());
            }
        }

        return new SolutionResult([.. roots.Distinct()], "Logarithm identities", exact, [.. steps]);
    }

    // sum of rational multiples of logarithms plus a constant: one logarithm of a product
    private static SolutionResult? CombinedLogarithms(Expression f, string variable)
    {
        var terms = new List<LogTerm>();
        var constants = new List<(Rational Coefficient, Expression? Value)>();
        if (!Split(f, Rational.One) || terms.Count == 0 || terms.Any(t => FunctionInversion.RationalPolynomial(t.Argument, variable) is null))
        {
            return null;
        }

        var scale = terms.Select(t => t.Coefficient).Concat(constants.Where(c => c.Value is not null).Select(c => c.Coefficient))
            .Aggregate(System.Numerics.BigInteger.One, (l, q) => l / System.Numerics.BigInteger.GreatestCommonDivisor(l, q.Denominator) * q.Denominator);
        Expression left = Expression.Constant(Rational.One), right = Expression.Constant(Rational.One);
        foreach (var (coefficient, argument) in terms.Select(t => (t.Coefficient, t.Argument))
                     .Concat(constants.Where(c => c.Value is not null).Select(c => (c.Coefficient, c.Value!))))
        {
            var n = coefficient * scale;
            if (Rational.Abs(n) > 16)
            {
                return null;
            }

            int size = (int)Rational.Abs(n).Numerator;
            var power = size == 1 ? argument : Expression.Pow(argument, Expression.Constant(new Rational(size)));
            if (n.IsNegative) { right *= power; }
            else { left *= power; }
        }

        // the constant summands K move into the right-hand side as e^(-K)
        var shift = constants.Where(c => c.Value is null).Aggregate(Rational.Zero, (s, c) => s + c.Coefficient) * scale;
        if (!shift.IsZero)
        {
            right *= Expression.Exp(Expression.Constant(-shift));
        }

        left = left.Simplify();
        right = right.Simplify();
        var equation = (left - right).Expand().Simplify();
        if (PolynomialSolver.Coefficients(equation, variable) is not { } coefficients)
        {
            return null;
        }

        var degree = coefficients.Where(k => !k.Value.Simplify().IsZero).Select(k => k.Key).DefaultIfEmpty(0).Max();
        if (degree == 0 || (!shift.IsZero && degree > 2) || FunctionInversion.SolveForReals(equation, variable) is not { } outcome)
        {
            return null;
        }

        var positive = string.Join(", ", terms.Select(t => $"{t.Argument} > 0").Distinct());
        var step = $"Combine the logarithms, ln u + ln v = ln(u v): {left} = {right}, with {positive}";
        var steps = new List<string> { step };
        Steps.Add(step, equation, rule: "logarithm of a product");
        var kept = new List<Expression>();
        foreach (var root in outcome.Roots)
        {
            var signs = terms.Select(t => (t.Argument, Sign: SignAt(t.Argument, variable, root))).ToList();
            if (signs.FirstOrDefault(s => s.Sign is <= 0) is { Argument: { } bad })
            {
                var reason = $"Discard {variable} = {root}: the argument {bad} of a logarithm is not positive";
                steps.Add(reason);
                Steps.Add(reason, root, rule: "domain check");
                continue;
            }

            if (signs.Any(s => s.Sign is null))
            {
                return null;
            }

            kept.Add(root);
        }

        return new SolutionResult([.. kept], "Logarithm identities", outcome.IsExact, [.. steps, .. outcome.Steps]);

        bool Split(Expression e, Rational c)
        {
            if (!e.GetVariables().Contains(variable))
            {
                // ln q with a positive rational q is a factor, a rational number a summand
                switch (e)
                {
                    case ConstantExpression { Value: var k }: constants.Add((c * k, null)); return true;
                    case FunctionExpression { FunctionName: KnownFunctions.Ln or "log", Argument: ConstantExpression { Value: var q } } when q > Rational.Zero:
                        constants.Add((c, Expression.Constant(q))); return true;
                }
            }

            switch (e)
            {
                case AddExpression s: return Split(s.Left, c) && Split(s.Right, c);
                case SubtractExpression s: return Split(s.Left, c) && Split(s.Right, -c);
                case NegateExpression n: return Split(n.Operand, -c);
                case MultiplyExpression { Left: ConstantExpression { Value: var k } } m: return Split(m.Right, c * k);
                case MultiplyExpression { Right: ConstantExpression { Value: var k } } m: return Split(m.Left, c * k);
                case DivideExpression { Right: ConstantExpression { Value: { IsZero: false } k } } d: return Split(d.Left, c / k);
                case FunctionExpression { FunctionName: KnownFunctions.Ln or "log", Argument: var u }: terms.Add(new(c, u)); return true;
                default: return false;
            }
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
