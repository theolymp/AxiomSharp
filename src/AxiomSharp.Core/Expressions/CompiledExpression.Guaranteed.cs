#nullable enable

using System.Collections.Concurrent;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Core.Expressions;

// Compiled trees with rounded steps: each closure gives a value with a bound of its error, as Expression.EvaluateBall does.
// Most calls are accurate enough after one run; the others continue in BallEvaluator with more digits.
public sealed partial class CompiledExpression
{
    // + - * /, negation and integer powers of numbers: every step is exact
    private bool ExactOnly(Expression expression, Dictionary<string, int> index)
    {
        var open = new Stack<Expression>();
        var seen = new HashSet<Expression>(ReferenceEqualityComparer.Instance);
        open.Push(expression);
        while (open.TryPop(out var e))
        {
            if (!seen.Add(e))
            {
                continue;
            }

            var t = e.GetType();
            if (t == typeof(AddExpression) || t == typeof(SubtractExpression) || t == typeof(MultiplyExpression)
                || t == typeof(DivideExpression))
            {
                open.Push(((BinaryExpression)e).Left);
                open.Push(((BinaryExpression)e).Right);
            }
            else if (t == typeof(PowerExpression) && ((PowerExpression)e).Right is ConstantExpression { Value.IsInteger: true } k
                && k.Value.Numerator >= int.MinValue && k.Value.Numerator <= int.MaxValue)
            {
                open.Push(((PowerExpression)e).Left);
            }
            else if (t == typeof(NegateExpression))
            {
                open.Push(((NegateExpression)e).Operand);
            }
            else if (e is not (ConstantExpression or VariableExpression)
                || e is VariableExpression { Name: "π" } && !index.ContainsKey("π"))
            {
                return false;
            }
        }

        return true;
    }

    // the context with the arguments bound, for the evaluation through the expression
    private EvaluationContext Bind(Dictionary<string, int> index, Rational[] arguments)
    {
        var bound = _context;
        foreach (var (name, i) in index)
        {
            bound = bound.With(name, arguments[i]);
        }

        if (_symbolIndex is not null)
        {
            foreach (var (symbol, i) in _symbolIndex)
            {
                bound = bound.With(symbol, arguments[i]);
            }
        }

        return bound;
    }

    private Func<Rational[], Rational> Guaranteed(Expression expression, Dictionary<string, int> index)
    {
        Rational Full(Rational[] a) => BallEvaluator.Evaluate(expression, Bind(index, a));

        int digits = _context.Digits;
        // a factor that is switched off decides whether the other one is evaluated at all
        if (digits > RationalMath.MaxDigits - 100 || HasSwitch(expression))
        {
            return Full;
        }

        var body = new BallCompiler(this, index, new BallState(_context, digits, digits)).Build(expression);
        var target = BallEvaluator.Target(digits);
        return a =>
        {
            var ball = body(a);
            // a bound without a proof is not worth a second run for a few bits, as in BallEvaluator.Refine
            return ball.Error <= target || (!ball.IsUnknown && (ball.IsOpaque || !ball.IsProved) && ball.Error <= target + 10)
                ? ball.Value
                : Full(a);
        };
    }

    private static bool HasSwitch(Expression expression)
    {
        var open = new Stack<Expression>();
        var seen = new HashSet<Expression>(ReferenceEqualityComparer.Instance);
        open.Push(expression);
        while (open.TryPop(out var e))
        {
            if (!seen.Add(e))
            {
                continue;
            }

            if (e is FunctionExpression f && (f.FunctionName.Equals("heaviside", StringComparison.OrdinalIgnoreCase)
                || f.FunctionName.Equals("step", StringComparison.OrdinalIgnoreCase)))
            {
                return true;
            }

            foreach (var child in e.GetChildren())
            {
                open.Push(child);
            }
        }

        return false;
    }

    private sealed record BallMemo(Rational[] Arguments, Ball Value);

    // closures of one compilation
    private sealed class BallCompiler(CompiledExpression owner, Dictionary<string, int> index, BallState state)
    {
        private readonly Dictionary<Expression, Func<Rational[], Ball>> _shared = [];

        public Func<Rational[], Ball> Build(Expression e)
        {
            if (owner._sharing is not { } sharing || !sharing.Shared.Contains(e))
            {
                return Node(e);
            }

            if (!_shared.TryGetValue(e, out var once))
            {
                _shared[e] = once = Remember(Node(e));
            }

            return once;
        }

        // The last value together with the argument array it belongs to (one reference, so concurrent calls cannot mix them up).
        private static Func<Rational[], Ball> Remember(Func<Rational[], Ball> body)
        {
            BallMemo? memo = null;
            return a =>
            {
                var last = Volatile.Read(ref memo);
                if (last is not null && ReferenceEquals(last.Arguments, a))
                {
                    return last.Value;
                }

                var value = body(a);
                Volatile.Write(ref memo, new BallMemo(a, value));
                return value;
            };
        }

        // Values of a function by exact argument, up to a bound that keeps the memory of a long run small.
        private static Func<Rational[], Ball> Cached(Func<Ball, Ball> function, Func<Rational[], Ball> argument)
        {
            const int Capacity = 4096;
            var values = new ConcurrentDictionary<Rational, Ball>();
            int count = 0;
            return a =>
            {
                var x = argument(a);
                if (!x.IsExact || x.Flags != BallFlags.None)
                {
                    return function(x);
                }

                if (values.TryGetValue(x.Value, out var known))
                {
                    return known;
                }

                var value = function(x);
                if (Volatile.Read(ref count) < Capacity && values.TryAdd(x.Value, value))
                {
                    Interlocked.Increment(ref count);
                }

                return value;
            };
        }

        private Func<Rational[], Ball> Parameter(int i) => a => Ball.Exact(a[i]);

        private Func<Rational[], Ball> Node(Expression e)
        {
            switch (e)
            {
                case VariableExpression v when owner._symbolIndex is not null && owner._symbolIndex.TryGetValue(v.Symbol, out var si):
                    return Parameter(si);
                case VariableExpression v when (owner._symbolIndex is null || !Symbol.HasHomonyms) && index.TryGetValue(v.Name, out var i):
                    return Parameter(i);
                case ConstantExpression or VariableExpression:
                    var known = e.EvaluateBall(state);
                    return _ => known;
            }

            var t = e.GetType();
            if (t == typeof(AddExpression) || t == typeof(SubtractExpression) || t == typeof(MultiplyExpression)
                || t == typeof(DivideExpression))
            {
                return Chain((BinaryExpression)e);
            }

            if (t == typeof(NegateExpression))
            {
                var operand = Build(((NegateExpression)e).Operand);
                return a =>
                {
                    var x = operand(a);
                    return x with { Value = -x.Value };
                };
            }

            var working = state;
            if (t == typeof(PowerExpression))
            {
                var power = (PowerExpression)e;
                var @base = Build(power.Left);
                var exponent = Build(power.Right);
                return a => BallEvaluator.Power(power.Left, @base(a), exponent(a), working);
            }

            if (t == typeof(FunctionExpression) && !EvaluationContext.IsLambert(((FunctionExpression)e).FunctionName))
            {
                var f = (FunctionExpression)e;
                var argument = Build(f.Argument);
                var name = f.FunctionName;
                Func<Ball, Ball> apply = x => BallFunctions.Apply(name, f.Argument, x, working);
                return owner._cacheFunctions && working.Context.IsBuiltIn(name) ? Cached(apply, argument) : a => apply(argument(a));
            }

            // other node types through the normal API with the parameters bound
            return a => e.EvaluateBall(new BallState(owner.Bind(index, a), working.Digits, working.Requested));
        }

        // The left spine of +, -, *, / becomes one loop, so neither compiling nor calling a long sum recurses per term.
        private Func<Rational[], Ball> Chain(BinaryExpression root)
        {
            var spine = new List<BinaryExpression>();
            Expression node = root;
            while (node.GetType() is var type && (type == typeof(AddExpression) || type == typeof(SubtractExpression)
                || type == typeof(MultiplyExpression) || type == typeof(DivideExpression))
                && (ReferenceEquals(node, root) || owner._sharing?.Shared.Contains(node) != true))
            {
                spine.Add((BinaryExpression)node);
                node = ((BinaryExpression)node).Left;
            }

            var first = Build(node);
            var steps = new (BinaryExpression Node, Func<Rational[], Ball> Right)[spine.Count];
            for (int i = 0; i < steps.Length; i++)
            {
                var binary = spine[spine.Count - 1 - i];
                steps[i] = (binary, Build(binary.Right));
            }

            var working = state;
            return a =>
            {
                var value = first(a);
                foreach (var (binary, right) in steps)
                {
                    var r = right(a);
                    value = binary switch
                    {
                        AddExpression => BallEvaluator.Sum(value, r, negate: false),
                        SubtractExpression => BallEvaluator.Sum(value, r, negate: true),
                        MultiplyExpression => BallEvaluator.Product(value, r),
                        _ => BallEvaluator.Quotient(value, BallEvaluator.Checked(binary.Right, r, working)),
                    };
                }

                return value;
            };
        }
    }
}
