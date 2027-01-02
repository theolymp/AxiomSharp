#nullable enable

using System.Collections.Immutable;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Core.Solving;

/// <summary>
/// Solves equations $f(x) = 0$ in which the variable occurs only inside one function application $u = F(g(x))$ (the same
/// kernel everywhere): substitute $t = u$, solve $h(t) = 0$ ($h$ a polynomial, or a fraction whose numerator is solved and whose
/// poles are discarded), then invert $F$ for every root $t_i$
/// and solve $g(x) = F^{-1}(t_i)$ recursively.
/// </summary>
/// <remarks>
/// The inverses (real solutions, $k \in \mathbb{Z}$):
/// $e^{g} = c \iff g = \ln c$ ($c \gt 0$), $\ln g = c \iff g = e^{c}$, $a^{g} = c \iff g = \ln c / \ln a$ ($a \gt 0$, $a \ne 1$, $c \gt 0$),
/// $g^{p/q} = c \iff g = c^{q/p}$ (for even $q$ only $c \ge 0$),
/// $\sin g = c \iff g = \arcsin c + 2k\pi \ \vee\ g = \pi - \arcsin c + 2k\pi$ ($|c| \le 1$),
/// $\cos g = c \iff g = \pm\arccos c + 2k\pi$ ($|c| \le 1$), $\tan g = c \iff g = \arctan c + k\pi$.
/// Roots $t_i$ that are numbers outside the range of $F$ are discarded.
/// </remarks>
internal static partial class FunctionInversion
{
    /// <summary>The integer parameter of periodic solutions.</summary>
    public static string PeriodParameter => PeriodIndex.Name;

    internal sealed record Outcome(ImmutableArray<Expression> Roots, SolutionMethod Method, bool IsExact, ImmutableArray<string> Steps, bool Periodic)
    {
        /// <summary>The families describe the real roots only for $k \ge 0$.</summary>
        public bool Restricted { get; init; }

        /// <summary>Conditions on parameters (and on $k$) under which the roots are real.</summary>
        public ImmutableArray<Requirement> Requirements { get; init; } = [];

        /// <summary>The conditions of each root, including $k \ge 0$ for a root that was renumbered.</summary>
        public ImmutableDictionary<Expression, ImmutableArray<Requirement>> Owners { get; init; }
            = ImmutableDictionary<Expression, ImmutableArray<Requirement>>.Empty;
    }

    // the conditions of each root while the roots are collected
    private sealed class RootConditions
    {
        private readonly Dictionary<Expression, List<Requirement>> _own = [];

        // a root that is reached twice keeps all conditions (which suffices), none if one way needs none
        public void Add(Expression root, List<Requirement> conditions)
        {
            if (!_own.TryGetValue(root, out var known))
            {
                _own[root] = [.. conditions.Distinct()];
            }
            else if (known.Count == 0 || conditions.Count == 0)
            {
                known.Clear();
            }
            else
            {
                known.AddRange([.. conditions.Where(c => !known.Contains(c))]);
            }
        }

        public ImmutableDictionary<Expression, ImmutableArray<Requirement>> ToImmutable()
            => _own.Where(p => p.Value.Count > 0).ToImmutableDictionary(p => p.Key, p => p.Value.ToImmutableArray());
    }

    private static Requirement NonNegativeIndex()
        => new(Expression.Variable(PeriodParameter) >= Expression.Constant(Rational.Zero), "the variable is real");

    private static readonly HashSet<string> Invertible = ["exp", "log", "ln", "sin", "cos", "tan", "cot", "sec", "csc"];

    private static SolutionMethod InverseMethod(FunctionKernel? kind) => kind switch
    {
        FunctionKernel.Trigonometric => SolutionMethod.InverseTrigonometricFunction,
        FunctionKernel.Exponential => SolutionMethod.InverseExponentialFunction,
        FunctionKernel.Logarithmic => SolutionMethod.InverseLogarithm,
        FunctionKernel.Power => SolutionMethod.InversePower,
        _ => SolutionMethod.InverseFunction,
    };

    /// <summary>Typed-variable form of the overload that takes the variable by name.</summary>
    public static FunctionKernel? KernelKind(Expression f, VariableExpression variable)
        => KernelKind(f, variable.Name);

    /// <summary>Kind of the single kernel of <paramref name="f"/> (<see cref="FunctionKernel"/>), or null.</summary>
    public static FunctionKernel? KernelKind(Expression f, string variable)
    {
        var kernel = FindKernel(f, variable);
        return kernel switch
        {
            FunctionExpression { FunctionName: KnownFunctions.Exp } => FunctionKernel.Exponential,
            PowerExpression p when p.Exponent.GetVariables().Contains(variable) => FunctionKernel.Exponential,
            FunctionExpression { FunctionName: "log" or KnownFunctions.Ln } => FunctionKernel.Logarithmic,
            FunctionExpression
            {
                FunctionName: KnownFunctions.Sin or KnownFunctions.Cos or KnownFunctions.Tan
                or KnownFunctions.Cot or KnownFunctions.Sec or KnownFunctions.Csc
            } => FunctionKernel.Trigonometric,
            PowerExpression => FunctionKernel.Power,
            FunctionExpression g when ArcName(g.FunctionName) is not null => FunctionKernel.ArcOrArea,
            _ => null,
        };
    }

    /// <summary>Typed-variable form of the overload that takes the variable by name.</summary>

    public static Outcome? Solve(Expression f, VariableExpression variable, int depth = 0)

        => Solve(f, variable.Name, depth);


    public static Outcome? Solve(Expression f, string variable, int depth = 0)
    {
        if (depth > 8)
        {
            return null;
        }

        var kernel = FindKernel(f, variable);
        // u^v with the variable in both (x^x) has no inverse by logarithms alone
        if (kernel is null || kernel is PowerExpression power
            && power.Base.GetVariables().Contains(variable) && power.Exponent.GetVariables().Contains(variable))
        {
            return null;
        }

        var steps = new List<string>();
        void Add(string description, Expression? e = null, string? rule = null)
        {
            steps.Add(new DerivationStep(description, e, rule).ToString());
            Steps.Add(description, e, rule);
        }

        // h(t) = f with the kernel replaced by t
        var t = FreshName(f, "t");
        var tVar = Expression.Variable(t);
        var h = Replace(f, kernel, tVar);
        if (h.GetVariables().Contains(variable))
        {
            return null;
        }

        Add($"Substitute {t} = {kernel}", h, "substitution");
        var outer = PolynomialSolver.Solve(h, t);
        Expression? denominator = null;
        if (outer is null)
        {
            // rational in t: the numerator vanishes, and roots at which the denominator vanishes are poles
            if (EquationSolver.AsFraction(h, t) is not ({ } numerator, { } below)
                || PolynomialSolver.Coefficients(numerator, t) is not { } coefficients
                || !coefficients.Any(c => c.Key > 0 && !c.Value.Simplify().IsZero)
                || PolynomialSolver.Solve(numerator.Simplify(), t) is not { } cleared)
            {
                return null;
            }

            (outer, denominator) = (cleared, below);
            Add($"Clear the denominators: the numerator in {t} must vanish", numerator.Simplify(), "clear denominators");
        }

        bool exact = outer.IsExact, periodic = false, restricted = false;
        var roots = new List<Expression>();
        var requirements = new List<Requirement>();
        var owners = new RootConditions();
        foreach (var c in outer.Roots)
        {
            if (c.GetVariables().Contains("i"))
            {
                continue;      // complex value of the kernel: no real solution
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
            if (kernel is FunctionExpression arc && ArcName(arc.FunctionName) is { } name)
            {
                if (InArcRange(name, c, requirements) is not { } inside)
                {
                    return null;
                }

                if (!inside)
                {
                    Add($"{c} is not a value of {name}: no solution", null, "range");
                    continue;
                }
            }

            var inner = Invert(kernel, c, variable, Add, requirements, ref periodic);
            var shared = requirements.GetRange(first, requirements.Count - first);
            foreach (var (g, value) in inner)
            {
                // solve g(x) = value: a polynomial in x, or another kernel
                if (InvertInner(g, value, variable, Add, ref exact, ref periodic, ref restricted, requirements, owners, shared, depth) is not { } found)
                {
                    return null;
                }

                roots.AddRange(found);
            }
        }
        var distinct = roots.Select(SignInNumerator).Distinct().ToImmutableArray();
        var kind = KernelKind(f, variable);
        Add(distinct.IsEmpty ? "No real solution" : $"Solutions of the {kind?.ToString().ToLowerInvariant() ?? "function"} equation", null, "inverse function");
        return new Outcome(distinct, InverseMethod(kind), exact, [.. steps], periodic)
        { Restricted = restricted, Requirements = [.. requirements.Distinct()], Owners = owners.ToImmutable() };
    }

    // a / (-k) is written (-a) / k
    private static Expression SignInNumerator(Expression root)
        => root is DivideExpression { Right: NegateExpression below } quotient
            ? (-quotient.Left).Simplify() / below.Operand
            : root;

    /// <summary>
    /// The real roots of a polynomial equation. A quadratic with transcendental coefficients and a negative discriminant has
    /// none, although its formula contains no imaginary unit.
    /// </summary>
    internal static PolynomialSolver.Outcome? SolveForReals(Expression equation, string variable)
    {
        if (PolynomialSolver.Solve(equation, variable) is not { } outcome)
        {
            return null;
        }

        return HasNegativeDiscriminant(equation, variable)
            ? outcome with { Roots = [] }
            : outcome with { Roots = [.. outcome.Roots.Where(r => !r.GetVariables().Contains("i"))] };
    }

    internal static bool HasNegativeDiscriminant(Expression equation, string variable)
    {
        if (PolynomialSolver.Coefficients(equation.Simplify(), variable) is not { } c
            || c.Where(k => k.Key > 2).Any(k => !k.Value.Simplify().IsZero) || !c.ContainsKey(2))
        {
            return false;
        }

        try
        {
            Rational At(int k) => c.TryGetValue(k, out var e) ? e.Evaluate(60) : Rational.Zero;
            return !At(2).IsZero && (At(1) * At(1) - 4 * At(2) * At(0)).IsNegative;
        }
        catch (Exception ex) when (ex is ArithmeticException or ArgumentException or InvalidOperationException or KeyNotFoundException)
        {
            return false;       // the coefficients contain a parameter such as the period index
        }
    }

    // g with F(g) = c, as pairs (g, F^-1(c)) – several for periodic functions
    private static List<(Expression G, Expression Value)> Invert(Expression kernel, Expression c, string variable,
        Action<string, Expression?, string?> add, List<Requirement> requirements, ref bool periodic)
    {
        var result = new List<(Expression, Expression)>();
        Rational? numeric = TryNumber(c);
        var k = Expression.Variable(PeriodParameter);
        var pi = Expression.Pi;
        switch (kernel)
        {
            case FunctionExpression { Argument: var g } arc when ArcName(arc.FunctionName) is { } name:
                var undone = UndoArc(name, c);
                add($"Apply the inverse of {name}: {g} = {undone}", null, "inverse function");
                result.Add((g, undone));
                break;
            case FunctionExpression { FunctionName: KnownFunctions.Exp, Argument: var g }:
                if (numeric is { } ce && ce.Numerator.Sign <= 0) { add($"e^u = {c} has no real solution", null, "range"); break; }
                add($"Take the logarithm: {g} = ln({c})", null, "logarithm");
                result.Add((g, Expression.Log(c)));
                break;
            case FunctionExpression { FunctionName: "log" or KnownFunctions.Ln, Argument: var g }:
                add($"Exponentiate: {g} = e^({c})", null, "exponential");
                result.Add((g, Expression.Exp(c)));
                break;
            case FunctionExpression { FunctionName: KnownFunctions.Sin, Argument: var g }:
                if (numeric is { } cs && Rational.Abs(cs) > 1) { add($"|sin u| <= 1: sin u = {c} has no solution", null, "range"); break; }
                add($"sin u = {c}: u = arcsin({c}) + 2{PeriodParameter} pi or u = pi - arcsin({c}) + 2{PeriodParameter} pi", null, "arcsine");
                periodic = true;
                RequireUnitInterval(c, "sine", requirements);
                var asin = Expression.Function("arcsin", c);
                result.Add((g, asin + 2 * k * pi));
                if (numeric is not { } one || Rational.Abs(one) != 1)
                {
                    result.Add((g, pi - asin + 2 * k * pi));
                }

                break;
            case FunctionExpression { FunctionName: KnownFunctions.Cos, Argument: var g }:
                if (numeric is { } cc && Rational.Abs(cc) > 1) { add($"|cos u| <= 1: cos u = {c} has no solution", null, "range"); break; }
                add($"cos u = {c}: u = ± arccos({c}) + 2{PeriodParameter} pi", null, "arccosine");
                periodic = true;
                RequireUnitInterval(c, "cosine", requirements);
                var acos = Expression.Function("arccos", c);
                result.Add((g, acos + 2 * k * pi));
                if (numeric is not { } edge || Rational.Abs(edge) != 1)
                {
                    result.Add((g, -acos + 2 * k * pi));
                }

                break;
            case FunctionExpression { FunctionName: KnownFunctions.Tan, Argument: var g }:
                add($"tan u = {c}: u = arctan({c}) + {PeriodParameter} pi", null, "arctangent");
                periodic = true;
                result.Add((g, Expression.Function("arctan", c) + k * pi));
                break;
            case FunctionExpression { FunctionName: KnownFunctions.Cot, Argument: var g }:
                // cot u = c and tan u = 1/c agree for c != 0, and cot u = 0 is cos u = 0; with letters pi/2 - arctan(c) holds for all c
                add($"cot u = {c}: u = arccot({c}) + {PeriodParameter} pi", null, "arccotangent");
                periodic = true;
                result.Add((g, (c.Simplify().IsZero ? pi / 2
                    : c.GetVariables().IsEmpty ? Expression.Function("arctan", (1 / c).Simplify())
                    : pi / 2 - Expression.Function("arctan", c)) + k * pi));
                break;
            case FunctionExpression { FunctionName: KnownFunctions.Sec or KnownFunctions.Csc, Argument: var g } reciprocal:
                if (c.Simplify().IsZero) { add($"1/u is never 0: no solution", null, "range"); break; }
                if (HasParameter(c))
                {
                    requirements.Add(new Requirement(new Condition.Relation(c, RelationKind.NotEqual, Expression.Constant(Rational.Zero)), "it is a reciprocal"));
                }

                return Invert(Expression.Function(reciprocal.FunctionName == KnownFunctions.Sec ? KnownFunctions.Cos : KnownFunctions.Sin, g),
                    (1 / c).Simplify(), variable, add, requirements, ref periodic);
            case PowerExpression { Base: var a, Exponent: var g } when g.GetVariables().Contains(variable):
                {
                    var av = TryNumber(a);
                    if (av is not { } base0 || base0.Numerator.Sign <= 0 || base0 == Rational.One)
                    {
                        break;
                    }

                    if (numeric is { } cp && cp.Numerator.Sign <= 0) { add($"a^u = {c} has no real solution", null, "range"); break; }
                    add($"Take the logarithm: {g} = ln({c}) / ln({a})", null, "logarithm");
                    result.Add((g, c.Simplify() is ConstantExpression { Value: var exactValue } && ExactLogarithm(exactValue, base0) is { } q
                        ? Expression.Constant(new Rational(q))
                        : Expression.Log(c) / Expression.Log(a)));
                    break;
                }
            case PowerExpression { Base: var g, Exponent: ConstantExpression { Value: var e } }:
                {
                    // g^(p/q) = c  =>  g = c^(q/p); for even q the power is a non-negative root
                    if (!e.Denominator.IsEven || numeric is not { } cn || cn.Numerator.Sign >= 0)
                    {
                        if (e.Denominator.IsEven && HasParameter(c))
                        {
                            requirements.Add(new Requirement(c >= Expression.Constant(Rational.Zero), "an even root is never negative"));
                        }

                        add($"Raise to the power {Rational.One / e}: {g} = ({c})^({Rational.One / e})", null, "power");
                        var inverse = Rational.One / e;
                        // only an exact constant: 'numeric' of a surd is an approximation, and its integer powers would pass as exact
                        var value = c.Simplify() is ConstantExpression { Value: var exactC } && TryExactPower(exactC, inverse) is { } ev ? (Expression)new ConstantExpression(ev) : Expression.Pow(c, new ConstantExpression(inverse));
                        result.Add((g, value));
                        // even numerator: g^(2m/q) = c also for g = -c^(q/p)
                        if (e.Numerator.IsEven && (numeric is not { } z || !z.IsZero))
                        {
                            result.Add((g, -value));
                        }
                    }
                    else
                    {
                        add($"A root is never negative: no solution for {c}", null, "range");
                    }

                    break;
                }
        }
        return result;
    }

    private static bool HasParameter(Expression e) => e.GetVariables().Any(v => v != PeriodParameter && v != "i");

    // sin and cos take only values in [-1, 1]; numbers outside are discarded before this
    private static void RequireUnitInterval(Expression c, string name, List<Requirement> requirements)
    {
        if (HasParameter(c))
        {
            requirements.Add(new Requirement(c >= Expression.Constant(Rational.NegativeOne), $"the {name} is at least -1"));
            requirements.Add(new Requirement(c <= Expression.Constant(Rational.One), $"the {name} is at most 1"));
        }
    }

    // c^r if it is rational (RationalMath.Pow is exact for perfect powers): checked by (c^r)^d = c^n for r = n/d
    private static Rational? TryExactPower(Rational c, Rational r)
    {
        if (BigInteger.Abs(r.Numerator) > 64 || r.Denominator > 64)
        {
            return null;
        }

        try
        {
            var value = RationalMath.Pow(c, r, 40);
            return Rational.Pow(value, (int)r.Denominator) == Rational.Pow(c, (int)r.Numerator) ? value : null;
        }
        catch (Exception ex) when (ex is ArithmeticException or ArgumentException) { return null; }
    }

    private static Rational? TryNumber(Expression e)
    {
        if (!e.GetVariables().IsEmpty)
        {
            return null;
        }

        try { return e.Evaluate(EvaluationContext.Empty.WithDigits(30)); }
        catch (Exception ex) when (ex is ArithmeticException or ArgumentException or InvalidOperationException or NotSupportedException or KeyNotFoundException) { return null; }
    }

    // The single kernel (function application or non-polynomial power) containing the variable, or null if there is none,
    // several different ones, or the variable also occurs outside it.
    private static Expression? FindKernel(Expression f, string variable)
    {
        Expression? kernel = null;
        bool ok = true;
        Visit(f);
        return ok ? kernel : null;

        void Visit(Expression e)
        {
            if (!ok || !e.GetVariables().Contains(variable))
            {
                return;
            }

            bool isKernel = e switch
            {
                FunctionExpression fe => Invertible.Contains(fe.FunctionName) || ArcName(fe.FunctionName) is not null,
                PowerExpression p => p.Exponent.GetVariables().Contains(variable)
                                     || p.Exponent is ConstantExpression { Value: var q } && !q.IsInteger,
                _ => false,
            };
            if (isKernel)
            {
                if (kernel is null)
                {
                    kernel = e;
                }
                else if (!kernel.Equals(e))
                {
                    ok = false;
                }

                return;
            }
            if (e is VariableExpression || e is FunctionExpression) { ok = false; return; }   // bare variable or unknown function
            foreach (var c in e.GetChildren())
            {
                Visit(c);
            }
        }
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

        var mapped = children.Select(c => Replace(c, target, replacement)).ToList();
        return mapped.SequenceEqual(children) ? e : e.WithChildren(mapped);
    }

    private static string FreshName(Expression f, string name)
    {
        var used = f.GetVariables();
        if (!used.Contains(name) && name != PeriodParameter)
        {
            return name;
        }

        for (int i = 1; ; i++)
        {
            if (!used.Contains(name + i))
            {
                return name + i;
            }
        }
    }
}
