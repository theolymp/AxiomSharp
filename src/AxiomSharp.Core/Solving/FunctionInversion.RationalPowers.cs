#nullable enable

using System.Collections.Immutable;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Core.Solving;

internal static partial class FunctionInversion
{
    /// <summary>
    /// Equations that are rational in $t = \sqrt[n]{p(x)}$: every radical is a power $p^{k/n}$ of the same polynomial $p$
    /// ($x^{2/3} - x^{1/3} = 1$, $\sqrt x + \sqrt[3]x = 2$ with $t = x^{1/6}$). If $x$ also occurs outside the radicals, $p = c x + d$ with a
    /// rational $c$ is needed, and $x = (t^n - d)/c$ is put in ($a/(x + \sqrt x) = 1$ becomes $t^2 + t = a$). Solves the polynomial in $t$, discards
    /// poles and, for even $n$, negative $t$, and inverts $t$. Letters are allowed; conditions on them are reported.
    /// <c>null</c>: not of this form.
    /// </summary>
    public static Outcome? SolveRationalPowers(Expression f, string variable)
    {
        var radicals = Occurrences(f, variable, e => e is PowerExpression { Exponent: ConstantExpression { Value.IsInteger: false } });
        if (radicals.Count == 0 || radicals[0] is not PowerExpression { Base: var p } || PolynomialSolver.Coefficients(p, variable) is not { } inner)
        {
            return null;
        }

        int n = 1;
        var exponents = new List<Rational>();
        foreach (var radical in radicals)
        {
            var (b, e) = ((PowerExpression)radical, ((ConstantExpression)((PowerExpression)radical).Exponent).Value);
            if (!b.Base.Equals(p) || e.Denominator > MaxIndexProduct)
            {
                return null;
            }

            int q = (int)e.Denominator;
            n *= q / (int)System.Numerics.BigInteger.GreatestCommonDivisor(n, q);
            exponents.Add(e);
        }

        if (n > MaxIndexProduct)
        {
            return null;
        }

        string t = FreshName(f, "t");
        var unknown = Expression.Variable(t);
        var h = f;
        for (int i = 0; i < radicals.Count; i++)
        {
            h = Replace(h, radicals[i], Expression.Pow(unknown, exponents[i] * n));
        }

        if (h.GetVariables().Contains(variable))
        {
            if (inner.Any(c => c.Key > 1 && !c.Value.Simplify().IsZero) || !inner.TryGetValue(1, out var slope)
                || slope.Simplify() is not ConstantExpression { Value: { IsZero: false } c1 })
            {
                return null;
            }

            var shift = inner.TryGetValue(0, out var c0) ? c0 : Expression.Constant(Rational.Zero);
            h = Replace(h, VariableNode(h, variable)!, ((Expression.Pow(unknown, new Rational(n)) - shift) / Expression.Constant(c1)).Simplify());
        }

        if (EquationSolver.AsFraction(h, t) is not ({ } numerator, var denominator)
            || PolynomialSolver.Coefficients(numerator, t) is not { } coefficients
            || !coefficients.Any(c => c.Key > 0 && !c.Value.Simplify().IsZero)
            || coefficients.Keys.Max() > MaxSubstitutionDegree
            || PolynomialSolver.Solve(numerator, t) is not { } outer)
        {
            return null;
        }

        var steps = new List<string>();
        void Add(string description, Expression? e = null, string? rule = null)
        {
            steps.Add(new DerivationStep(description, e, rule).ToString());
            Steps.Add(description, e, rule);
        }

        var kernel = new PowerExpression(p, new ConstantExpression(new Rational(1, n)));
        Add($"Substitute {t} = {kernel}", h, "substitution");

        bool exact = outer.IsExact, periodic = false, restricted = false;
        var roots = new List<Expression>();
        var requirements = new List<Requirement>();
        var owners = new RootConditions();
        foreach (var c in outer.Roots)
        {
            if (c.GetVariables().Contains("i"))
            {
                continue;
            }

            if (!HasParameter(c) && TryNumber(c) is null)
            {
                return null;                        // the sign decides whether it is a root
            }

            int first = requirements.Count;
            if (denominator is not null)
            {
                if (EquationSolver.IsZeroAt(denominator, t, c) is var pole && pole != false)
                {
                    if (pole is null)
                    {
                        return null;
                    }

                    Add($"Discard {t} = {c}: a denominator of the equation vanishes there", c, "domain check");
                    continue;
                }

                var value = denominator.Substitute(t, c).Simplify();
                if (HasParameter(value))
                {
                    requirements.Add(new Requirement(value.NotEqualTo(Expression.Constant(Rational.Zero)), "a denominator must not vanish"));
                }
            }

            var pairs = Invert(kernel, c, variable, Add, requirements, ref periodic);
            var shared = requirements.GetRange(first, requirements.Count - first);
            foreach (var (g, value) in pairs)
            {
                if (InvertInner(g, value, variable, Add, ref exact, ref periodic, ref restricted, requirements, owners, shared) is not { } found)
                {
                    return null;
                }

                roots.AddRange(found);
            }
        }

        var distinct = roots.Distinct().ToImmutableArray();
        Add(distinct.IsEmpty ? "No real solution" : "Solutions of the radical equation", null, "radical equation");
        return new Outcome(distinct, SolutionMethod.RadicalEquation, exact, [.. steps], periodic)
        { Restricted = restricted, Requirements = [.. requirements.Distinct()], Owners = owners.ToImmutable() };
    }
}
