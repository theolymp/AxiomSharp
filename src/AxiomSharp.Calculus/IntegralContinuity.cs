using AxiomSharp.Core.Solving;

namespace AxiomSharp.Calculus;

/// <summary>
/// What the fundamental theorem needs for $\int_a^b f(x)\,dx = F(b) - F(a)$, see <see cref="DefiniteIntegral.Continuity"/>.
/// </summary>
/// <param name="Requirements">The conditions on the letters under which $f$ is continuous on $[a, b]$. If
/// <paramref name="IsDecided"/> is false, a requirement whose reason says so still contains the integration variable: it
/// has to hold for every value between the limits.</param>
/// <param name="IsDecided">False if continuity could not be analyzed completely.</param>
public sealed partial record IntegralContinuity(ImmutableArray<Requirement> Requirements, bool IsDecided)
{
    internal static readonly IntegralContinuity Proven = new([], true);
}

// continuity of an integrand with letters (or with limits with letters) on the interval between the limits
internal sealed class ContinuityAnalysis
{
    private readonly Expression _f;
    private readonly VariableExpression _x;
    private readonly Expression _a;
    private readonly Expression _b;
    private readonly (Rational Low, Rational High)? _numbers;
    private readonly List<Requirement> _requirements = [];
    private bool _decided = true;

    private ContinuityAnalysis(Expression f, VariableExpression x, Expression a, Expression b)
    {
        (_f, _x, _a, _b) = (f, x, a, b);
        if (a is ConstantExpression { Value: var p } && b is ConstantExpression { Value: var q })
        {
            _numbers = p <= q ? (p, q) : (q, p);
        }
    }

    private string Interval => _numbers is { } n ? $"[{n.Low}, {n.High}]" : $"the interval between {_a} and {_b}";

    /// <exception cref="ArgumentException">$f$ is certainly not continuous between the limits.</exception>
    public static IntegralContinuity Of(Expression f, VariableExpression x, Expression a, Expression b)
    {
        if (a.Equals(b))
        {
            return IntegralContinuity.Proven;
        }

        using (Steps.Suppress())
        {
            // a factor that cancels, as in (t^2 - k^2)/(t - k), leaves a removable gap which does not change the integral
            var g = f.Simplify();
            var analysis = new ContinuityAnalysis(g, x, a, b);
            foreach (var part in DefinitionOfEquation.Parts(g, real: true))
            {
                if (analysis.HasVariable(part.Condition.Left))
                {
                    analysis.Part(part);
                }
            }

            analysis.Unknown(g);
            return new([.. DomainFilter.Prune(analysis._requirements)], analysis._decided);
        }
    }

    private bool HasVariable(Expression e) => e.GetVariables().Contains(_x.Name);

    private void Part(DefinitionOfEquation.Part part)
    {
        var u = part.Condition.Left;
        var kind = part.Condition.Kind;
        if (kind == InequalityKind.NotEqual)
        {
            NonZero(u, part);
            return;
        }

        if (kind is not (InequalityKind.Greater or InequalityKind.GreaterOrEqual))
        {
            Open(part);
            return;
        }

        bool strict = kind == InequalityKind.Greater;
        if (Linear(u) is var (p, q))
        {
            Positive(u, p, q, strict);
        }
        else if (!(strict ? Assumptions.IsPositive(u) : Assumptions.IsNonNegative(u)))
        {
            Open(part);
        }
    }

    // u != 0 for every x between the limits
    private void NonZero(Expression u, DefinitionOfEquation.Part part)
    {
        if (!HasVariable(u))
        {
            return;
        }

        switch (u)
        {
            case MultiplyExpression m:
                NonZero(m.Left, part);
                NonZero(m.Right, part);
                return;
            case NegateExpression n:
                NonZero(n.Operand, part);
                return;
            case DivideExpression d:
                NonZero(d.Left, part);
                return;
            case PowerExpression { Exponent: ConstantExpression { Value: var k } } power when !k.IsNegative && !k.IsZero:
                NonZero(power.Base, part);
                return;
        }

        if (Linear(u) is var (p, q))
        {
            if (p.IsZero)
            {
                return;
            }

            if (p is ConstantExpression)
            {
                var root = (-q / p).Simplify();
                var outside = _numbers is { } n
                    ? (root < Number(n.Low)) | (root > Number(n.High))
                    : ((root < _a) & (root < _b)) | ((root > _a) & (root > _b));
                Require(outside, root);
            }
            else
            {
                Expression lower = At(u, _a), upper = At(u, _b);
                Require(((lower > 0) & (upper > 0)) | ((lower < 0) & (upper < 0)), null);
            }

            return;
        }

        if (Assumptions.IsNonZero(u))
        {
            return;
        }

        if (u.GetVariables().Remove(_x.Name).IsEmpty && Roots(u))
        {
            return;
        }

        Open(part);
    }

    // a factor without letters that is not linear: its real roots, one condition each
    private bool Roots(Expression u)
    {
        var one = Expression.Constant(Rational.One);
        try
        {
            if (_numbers is { } n)
            {
                var continuous = CertifiedRoots.IsContinuousOn(one / u, _x, n.Low, n.High, out _, out var place);
                return continuous == false ? throw Outside($"{_x.Name} {place}") : continuous == true;
            }

            var roots = CertifiedRoots.Find(u, _x.Name);
            if (!roots.IsComplete || roots.Roots.Any(r => r.Exact is null))
            {
                return false;
            }

            foreach (var root in roots.Roots.Select(r => r.Exact!))
            {
                Require(((root < _a) & (root < _b)) | ((root > _a) & (root > _b)), root);
            }

            return true;
        }
        catch (NotSupportedException)
        {
            return false;
        }
    }

    // u = p x + q > 0 (>= 0) at both ends is u > 0 everywhere between them
    private void Positive(Expression u, Expression p, Expression q, bool strict)
    {
        if (p.IsZero)
        {
            return;
        }

        if (p is ConstantExpression { Value: var slope })
        {
            var root = (-q / p).Simplify();
            var end = slope.IsNegative ? _numbers?.High : _numbers?.Low;
            IEnumerable<Expression> ends = end is { } only ? [Number(only)] : [_a, _b];
            foreach (var e in ends)
            {
                var condition = (slope.IsNegative, strict) switch
                {
                    (false, true) => root < e,
                    (false, false) => root <= e,
                    (true, true) => root > e,
                    (true, false) => root >= e,
                };
                Require(condition, root);
            }

            return;
        }

        foreach (var e in new[] { _a, _b })
        {
            var value = At(u, e);
            Require(strict ? value > 0 : value >= 0, null);
        }
    }

    // functions and powers of x for which no condition above speaks
    private void Unknown(Expression e)
    {
        if (!HasVariable(e))
        {
            return;
        }

        bool covered = e switch
        {
            VariableExpression or AddExpression or SubtractExpression or MultiplyExpression or DivideExpression or NegateExpression => true,
            PowerExpression { Exponent: ConstantExpression } => true,
            PowerExpression power => Assumptions.IsPositive(power.Base),
            FunctionExpression f => f.FunctionName.ToLowerInvariant() is "sin" or "cos" or "tan" or "cot" or "sec" or "csc" or "exp"
                or "sinh" or "cosh" or "tanh" or "arsinh" or "arcosh" or "artanh" or "arctan" or "atan" or "arcsin" or "asin"
                or "arccos" or "acos" or "abs" or "sqrt" or "ln" or "log" or "log10" or "lg" or "log2" or "ld" or "lb"
                or "lambertw" or "lambertwm",
            _ => false,
        };
        if (!covered)
        {
            _decided = false;
            return;
        }

        foreach (var child in e.GetChildren())
        {
            Unknown(child);
        }
    }

    private void Open(DefinitionOfEquation.Part part)
    {
        _decided = false;
        _requirements.Add(new(part.Condition.ToCondition(), $"continuity not decided: must hold for every {_x.Name} in {Interval}"));
    }

    private void Require(Condition condition, Expression? root)
    {
        var simplified = condition.Simplify();
        if (simplified is Condition.Constant { Value: true })
        {
            return;
        }

        if (simplified is Condition.Constant { Value: false })
        {
            throw Outside(root is null ? "a point" : $"{_x.Name} = {root}");
        }

        if (simplified.Symbols is [var symbol] && simplified.ToIntervals(new VariableExpression(symbol)) is { } set)
        {
            var known = Assumptions.DomainOf(symbol).Range;
            var allowed = known.Intersect(set);
            if (allowed.IsEmpty)
            {
                throw Outside(root is null ? "a point" : $"{_x.Name} = {root}");
            }

            if (allowed.Equals(known))
            {
                return;
            }
        }

        _requirements.Add(new(simplified, $"continuity on {Interval}"));
    }

    private ArgumentException Outside(string point)
        => new($"The integrand {_f} is not defined at {point} in {Interval}: the integral is improper (see ImproperIntegrals).");

    private static Expression Number(Rational value) => Expression.Constant(value);

    private Expression At(Expression u, Expression bound) => u.SubstituteVariable(_x, bound).Simplify();

    // u = p x + q with p and q free of x
    private (Expression P, Expression Q)? Linear(Expression u)
    {
        try
        {
            var p = u.Differentiate(_x).Simplify();
            return HasVariable(p) ? null : (p, At(u, Expression.Constant(Rational.Zero)));
        }
        catch (Exception e) when (e is NotSupportedException or ArithmeticException or ArgumentException)
        {
            return null;
        }
    }
}
