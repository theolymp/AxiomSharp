#nullable enable

using System.Collections.Immutable;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Core.Solving;

internal static partial class FunctionInversion
{
    private const int MaxSubstitutionDegree = 32;

    private sealed record Substitution(Expression Kernel, Expression Numerator, Expression? Denominator, string T);

    /// <summary>
    /// Equations that are rational in one function $u = F(g(x))$ only after an identity: powers of one base
    /// ($4^x = (2^x)^2$, $e^{2x+1} = e\,(e^x)^2$, $e^{-x} = 1/e^x$, hyperbolic functions through $e^{\pm g}$), $\cos^2 g = 1 - \sin^2 g$ and $1/\cos^2 g = 1 + \tan^2 g$.
    /// Solves $N(u) = 0$, discards the roots at which the denominator vanishes and inverts $F$. <c>null</c>: not of this form.
    /// </summary>
    public static Outcome? SolveSubstituted(Expression f, string variable)
    {
        var exponential = Hyperbolic(f, variable);
        if ((Exponentials(exponential, variable) ?? Trigonometric(f, variable)) is not { } s)
        {
            return null;
        }

        var (kernel, numerator, denominator, t) = s;
        if (PolynomialSolver.Coefficients(numerator, t) is not { } coefficients
            || !coefficients.Any(c => c.Key > 0 && !c.Value.Simplify().IsZero)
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

        if (!ReferenceEquals(exponential, f))
        {
            Add("Write sinh u = (e^u - e^-u)/2, cosh u = (e^u + e^-u)/2, tanh u = sinh u / cosh u", exponential, "hyperbolic functions");
        }

        Add($"Substitute {t} = {kernel}", denominator is null ? numerator : numerator / denominator, "substitution");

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

            if (denominator is not null && EquationSolver.IsZeroAt(denominator, t, c) is var pole && pole != false)
            {
                if (pole is null)
                {
                    return null;
                }

                Add($"Discard {t} = {c}: a denominator of the equation vanishes there", c, "domain check");
                continue;
            }

            int first = requirements.Count;
            var pairs = Invert(kernel, c, variable, Add, requirements, ref periodic);
            var shared = requirements.GetRange(first, requirements.Count - first);
            foreach (var (g, value) in pairs)
            {
                if (InvertInner(g, value, variable, Add, ref exact, ref periodic, ref restricted, requirements, owners, shared) is not { } inner)
                {
                    return null;
                }

                roots.AddRange(inner);
            }
        }

        var distinct = roots.Distinct().ToImmutableArray();
        var kind = kernel is FunctionExpression { FunctionName: KnownFunctions.Sin or KnownFunctions.Cos or KnownFunctions.Tan } ? FunctionKernel.Trigonometric : FunctionKernel.Exponential;
        Add(distinct.IsEmpty ? "No real solution" : $"Solutions of the {kind.ToString().ToLowerInvariant()} equation", null, "inverse function");
        return new Outcome(distinct, InverseMethod(kind), exact, [.. steps], periodic)
        { Restricted = restricted, Requirements = [.. requirements.Distinct()], Owners = owners.ToImmutable() };
    }

    // the occurrences of the functions accepted by 'matches' that contain the variable, outermost only
    private static List<Expression> Occurrences(Expression f, string variable, Func<Expression, bool> matches)
    {
        var found = new List<Expression>();
        Visit(f);
        return found;

        void Visit(Expression e)
        {
            if (!e.GetVariables().Contains(variable))
            {
                return;
            }

            if (matches(e))
            {
                if (!found.Contains(e))
                {
                    found.Add(e);
                }

                return;
            }

            foreach (var c in e.GetChildren())
            {
                Visit(c);
            }
        }
    }

    /// <summary>An exponential $a^{g}$ with a constant base: <c>Base</c> is <c>null</c> for $e$, otherwise a positive rational other than 1.</summary>
    internal static (Rational? Base, Expression Exponent)? AsExponential(Expression e, string variable)
    {
        switch (e)
        {
            case FunctionExpression { FunctionName: KnownFunctions.Exp, Argument: var g } when g.GetVariables().Contains(variable):
                return (null, g);
            case PowerExpression { Base: FunctionExpression { FunctionName: "e" }, Exponent: var g } when g.GetVariables().Contains(variable):
                return (null, g);
            case PowerExpression { Base: var a, Exponent: var g } when g.GetVariables().Contains(variable) && a.GetVariables().IsEmpty
                && a.Simplify() is ConstantExpression { Value: var r } && r.Numerator.Sign > 0 && r != Rational.One:
                return (r, g);
            default: return null;
        }
    }

    /// <summary>The exponent of $e^{g}$ or $a^{g}$ with a positive constant $a$; <c>null</c> for anything else.</summary>
    internal static Expression? AsExponentialOfAnything(Expression e) => e switch
    {
        FunctionExpression { FunctionName: KnownFunctions.Exp, Argument: var g } => g,
        PowerExpression { Base: FunctionExpression { FunctionName: "e" }, Exponent: var g } => g,
        PowerExpression { Base: ConstantExpression { Value.Numerator.Sign: > 0 }, Exponent: var g } when g is not ConstantExpression => g,
        _ => null,
    };

    /// <summary>Writes $a = r^m$ with $r \gt 1$ that is no perfect power of a rational.</summary>
    internal static (Rational Root, int Multiplicity) PrimitiveBase(Rational a)
    {
        int sign = 1;
        if (a < Rational.One)
        {
            a = Rational.One / a;
            sign = -1;
        }

        for (int k = 64; k > 1; k--)
        {
            if (TryExactPower(a, new Rational(1, k)) is { } r)
            {
                return (r, sign * k);
            }
        }

        return (a, sign);
    }

    /// <summary>The integer $q$ with $r^q = c$, or <c>null</c>.</summary>
    internal static int? ExactLogarithm(Rational c, Rational r)
    {
        if (c.Numerator.Sign <= 0 || r.Numerator.Sign <= 0 || r == Rational.One)
        {
            return null;
        }

        if (r < Rational.One)
        {
            return -ExactLogarithm(c, Rational.One / r);
        }

        int sign = c < Rational.One ? -1 : 1;
        var target = sign < 0 ? Rational.One / c : c;
        var power = Rational.One;
        for (int q = 0; q <= 4096; q++, power *= r)
        {
            if (power >= target)
            {
                return power == target ? sign * q : null;
            }
        }

        return null;
    }

    /// <summary>The coefficients of a polynomial in the variable with rational coefficients, or <c>null</c>.</summary>
    internal static Dictionary<int, Rational>? RationalPolynomial(Expression g, string variable)
    {
        if (PolynomialSolver.Coefficients(g, variable) is not { } coefficients)
        {
            return null;
        }

        var result = new Dictionary<int, Rational>();
        foreach (var (degree, c) in coefficients)
        {
            if (c.Simplify() is not ConstantExpression { Value: var value })
            {
                return null;
            }

            if (!value.IsZero)
            {
                result[degree] = value;
            }
        }

        return result;
    }

    private static Expression? VariableNode(Expression e, string variable) => e is VariableExpression v && v.Name == variable ? e
        : e.GetChildren().Select(c => VariableNode(c, variable)).FirstOrDefault(found => found is not null);

    // sinh, cosh and tanh of the variable through e^g and e^-g; f itself if there is none
    private static Expression Hyperbolic(Expression f, string variable)
    {
        foreach (var node in Occurrences(f, variable, e => e is FunctionExpression { FunctionName: KnownFunctions.Sinh or KnownFunctions.Cosh or KnownFunctions.Tanh }))
        {
            var (name, g) = (((FunctionExpression)node).FunctionName, ((FunctionExpression)node).Argument);
            Expression up = Expression.Exp(g), down = Expression.Exp((-g).Simplify());
            var two = Expression.Constant(new Rational(2));
            f = Replace(f, node, name switch
            {
                "sinh" => (up - down) / two,
                "cosh" => (up + down) / two,
                _ => (up - down) / (up + down),
            });
        }

        return f;
    }

    // every a^g as c r^d (r^U)^n with one base r and one polynomial U
    private static Substitution? Exponentials(Expression f, string variable)
    {
        var nodes = Occurrences(f, variable, e => AsExponential(e, variable) is not null);
        if (nodes.Count == 0)
        {
            return null;
        }

        var terms = new List<(Expression Node, Dictionary<int, Rational> Part, Rational Shift)>();
        Rational? root = null;
        for (int i = 0; i < nodes.Count; i++)
        {
            var (a, g) = AsExponential(nodes[i], variable)!.Value;
            var (r, m) = a is { } value ? PrimitiveBase(value) : (Rational.Zero, 1);
            Rational? own = a is null ? null : r;
            if (i > 0 && own != root || RationalPolynomial(g, variable) is not { } p)
            {
                return null;
            }

            root = own;
            var shift = p.GetValueOrDefault(0) * m;
            var part = p.Where(kv => kv.Key > 0).ToDictionary(kv => kv.Key, kv => kv.Value * m);
            if (part.Count == 0)
            {
                return null;
            }

            terms.Add((nodes[i], part, shift));
        }

        // all non-constant parts are rational multiples q_i of the first one; its unit is gcd(q_i)
        var first = terms[0].Part;
        int lead = first.Keys.Max();
        var direction = first[lead].IsNegative ? first.ToDictionary(kv => kv.Key, kv => -kv.Value) : first;
        var multiples = new List<Rational>();
        foreach (var (_, part, _) in terms)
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

            multiples.Add(q);
        }

        var denominator = multiples.Aggregate(System.Numerics.BigInteger.One, (l, q) => l / System.Numerics.BigInteger.GreatestCommonDivisor(l, q.Denominator) * q.Denominator);
        var numerator = multiples.Aggregate(System.Numerics.BigInteger.Zero, (d, q) => System.Numerics.BigInteger.GreatestCommonDivisor(d, (q * denominator).Numerator));
        var unit = new Rational(numerator, denominator);

        var x = VariableNode(f, variable)!;
        Expression? u = null;
        foreach (var (degree, c) in direction.OrderByDescending(kv => kv.Key))
        {
            var coefficient = c * unit;
            var monomial = degree == 1 ? x : Expression.Pow(x, Expression.Constant(new Rational(degree)));
            var term = coefficient == Rational.One ? monomial : Expression.Constant(coefficient) * monomial;
            u = u is null ? term : u + term;
        }

        var kernel = root is { } b ? Expression.Pow(Expression.Constant(b), u!) : Expression.Exp(u!);
        var t = FreshName(f, "t");
        var tVar = Expression.Variable(t);
        var h = f;
        for (int i = 0; i < terms.Count; i++)
        {
            var n = multiples[i] / unit;
            if (Rational.Abs(n) > MaxSubstitutionDegree)
            {
                return null;
            }

            int degree = (int)n.Numerator;
            var shift = terms[i].Shift;
            Expression? factor = shift.IsZero ? null
                : root is { } r
                    ? shift.IsInteger && Rational.Abs(shift) <= 1024 ? Expression.Constant(Rational.Pow(r, (int)shift.Numerator))
                        : Expression.Pow(Expression.Constant(r), Expression.Constant(shift))
                    : Expression.Exp(Expression.Constant(shift));
            var size = Math.Abs(degree);
            var power = size == 1 ? tVar : Expression.Pow(tVar, Expression.Constant(new Rational(size)));
            Expression replacement = degree > 0
                ? factor is null ? power : factor * power
                : (factor ?? Expression.Constant(Rational.One)) / power;
            h = Replace(h, terms[i].Node, replacement);
        }

        if (h.GetVariables().Contains(variable) || EquationSolver.AsFraction(h, t) is not { } fraction)
        {
            return null;
        }

        return new Substitution(kernel, fraction.Numerator, fraction.Denominator, t);
    }

    // sin, cos, tan of one argument: cos^2 = 1 - sin^2, sin^2 = 1 - cos^2, cos^2 = 1 / (1 + tan^2)
    private static Substitution? Trigonometric(Expression f, string variable)
    {
        var nodes = Occurrences(f, variable, e => e is FunctionExpression { FunctionName: KnownFunctions.Sin or KnownFunctions.Cos or KnownFunctions.Tan });
        if (nodes.Count == 0)
        {
            return null;
        }

        var functions = nodes.Cast<FunctionExpression>().ToList();
        if (functions.Any(n => !n.Argument.Equals(functions[0].Argument)))
        {
            return null;
        }

        var sin = functions.FirstOrDefault(n => n.FunctionName == KnownFunctions.Sin);
        var cos = functions.FirstOrDefault(n => n.FunctionName == KnownFunctions.Cos);
        var tan = functions.FirstOrDefault(n => n.FunctionName == KnownFunctions.Tan);
        if (sin is not null && tan is not null)
        {
            return null;
        }

        if (tan is not null)
        {
            return InTermsOf(f, variable, tan, cos, static (t) => Expression.Constant(Rational.One) + t * t, reciprocal: true);
        }

        if (sin is null || cos is null)
        {
            return InTermsOf(f, variable, (sin ?? cos)!, null, null, reciprocal: false);
        }

        static Expression Complement(Expression t) => Expression.Constant(Rational.One) - t * t;
        return InTermsOf(f, variable, sin, cos, Complement, reciprocal: false)
               ?? InTermsOf(f, variable, cos, sin, Complement, reciprocal: false);
    }

    // f as N(t)/D(t) with t = kept; 'other' may only occur in even powers u^(2k), replaced by square(t)^k (or its reciprocal)
    private static Substitution? InTermsOf(Expression f, string variable, FunctionExpression kept, FunctionExpression? other,
        Func<Expression, Expression>? square, bool reciprocal)
    {
        var t = FreshName(f, "t");
        var tVar = Expression.Variable(t);
        var w = FreshName(f, "w");
        var h = Replace(f, kept, tVar);
        if (other is not null)
        {
            h = Replace(h, other, Expression.Variable(w));
        }

        if (h.GetVariables().Contains(variable))
        {
            return null;
        }

        if (EquationSolver.AsFraction(h, t, w) is not { } fraction)
        {
            return null;
        }

        var (numerator, denominator) = fraction;

        if (other is null)
        {
            return new Substitution(kept, numerator, denominator, t);
        }

        if (Eliminate(numerator) is not { } n)
        {
            return null;
        }

        if (denominator is null)
        {
            return new Substitution(kept, n, null, t);
        }

        return Eliminate(denominator) is { } d ? new Substitution(kept, n, d, t) : null;

        // replaces w^(2k) by square(t)^k; with a reciprocal square the whole polynomial is multiplied by square(t)^K > 0
        Expression? Eliminate(Expression p)
        {
            if (PolynomialSolver.Coefficients(p, w) is not { } coefficients)
            {
                return null;
            }

            var nonZero = coefficients.Where(c => !c.Value.Simplify().IsZero).ToList();
            if (nonZero.Any(c => c.Key % 2 != 0 || c.Key > MaxSubstitutionDegree))
            {
                return null;
            }

            int top = nonZero.Count == 0 ? 0 : nonZero.Max(c => c.Key) / 2;
            Expression? sum = null;
            foreach (var (degree, c) in nonZero.OrderBy(c => c.Key))
            {
                int k = reciprocal ? top - degree / 2 : degree / 2;
                var term = k == 0 ? c : c * Expression.Pow(square!(tVar), Expression.Constant(new Rational(k)));
                sum = sum is null ? term : sum + term;
            }

            return sum ?? Expression.Constant(Rational.Zero);
        }
    }
}
