#nullable enable

using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using Expression = AxiomSharp.Core.Expressions.Expression;

namespace AxiomSharp.Core.Compilation;

/// <summary>Operations of the instruction tape. Which number types have kernels for them is decided when the tape is bound.</summary>
internal enum Op : byte
{
    Nop, Param, Const,
    Add, Sub, Mul, Div, Neg,
    Pow, RootPow, EvenPow, Square, Cube, Reciprocal, Sqrt, Cbrt,
    Abs, Sign, Floor, Ceiling, Kronecker,
    Exp, Log, Log10, Log2,
    Sin, Cos, Tan, Cot, Sec, Csc, Asin, Acos, Atan, Acot,
    Sinh, Cosh, Tanh, Coth, Sech, Csch, Asinh, Acosh, Atanh,
    MulAdd, MulSub, NegMulAdd, Fma, Fms, Fnma, Call,
}

/// <summary>
/// One value of the tape. <c>A</c>, <c>B</c>, <c>C</c> are earlier values, except: Param and Const (<c>A</c> = index),
/// Call (<c>B</c> = function) and RootPow (<c>C</c> = 1 for an odd numerator).
/// </summary>
internal record struct Node(Op Op, int A = 0, int B = 0, int C = 0)
{
    public readonly int Arity => Op switch
    {
        Op.Nop or Op.Param or Op.Const => 0,
        Op.Add or Op.Sub or Op.Mul or Op.Div or Op.Pow or Op.RootPow or Op.EvenPow => 2,
        Op.MulAdd or Op.MulSub or Op.NegMulAdd or Op.Fma or Op.Fms or Op.Fnma => 3,
        _ => 1,
    };
}

/// <summary>
/// The expression lowered to a list of values in evaluation order (every operand stands before its user), independent of
/// the number type: constants are exact reals and are rounded when the tape is bound to a type.
/// </summary>
internal sealed class NumericTape
{
    private readonly ImmutableArray<Symbol> _parameterSymbols;
    private readonly ImmutableArray<string> _parameterNames;
    private readonly EvaluationContext _context;
    private readonly Dictionary<Expression, Item> _done = new(ReferenceEqualityComparer.Instance);
    private readonly Dictionary<Node, int> _numbered = [];
    private readonly Dictionary<Rational, int> _rationalConstants = [];
    private readonly Dictionary<string, int> _functionIndex = new(StringComparer.Ordinal);

    public List<Node> Nodes { get; } = [];

    /// <summary>The constants, addressed by <c>Node.A</c> of a Const node.</summary>
    public List<Real> Constants { get; } = [];

    /// <summary>The functions without built-in operation, addressed by <c>Node.B</c> of a Call node.</summary>
    public List<string> Functions { get; } = [];

    public int[] Outputs { get; }

    public ImmutableArray<string> ParameterNames => _parameterNames;

    // A foldable item has an exact value and gets a value number only when an operation that runs at call time uses it.
    private sealed class Item
    {
        public int Id = -1;
        public Real? Exact;
        public double Approximate;
        public int Depth;
    }

    // Deeper lazy reals are not built (their evaluation recurses); such constant parts are computed at call time.
    private const int MaxLazyDepth = 100;

    private readonly Func<string, bool> _hasNumeric;

    public NumericTape(IReadOnlyList<Expression> outputs, IReadOnlyList<Expression> parameters, EvaluationContext context,
        Func<string, bool> hasNumeric)
    {
        _hasNumeric = hasNumeric;
        _context = context;
        _parameterNames = [.. parameters.Select(Binding.NameOf)];
        _parameterSymbols = [.. parameters.Select(Binding.SymbolOf)];
        for (int i = 0; i < _parameterSymbols.Length; i++)
        {
            if (_parameterSymbols.IndexOf(_parameterSymbols[i]) != i)
            {
                throw new ArgumentException($"The parameter {_parameterNames[i]} is listed twice.", nameof(parameters));
            }

            Nodes.Add(new Node(Op.Param, i));
        }

        Outputs = new int[outputs.Count];
        for (int i = 0; i < outputs.Count; i++)
        {
            ArgumentNullException.ThrowIfNull(outputs[i]);
            Outputs[i] = Use(Lower(outputs[i]));
        }
    }

    private Item Lower(Expression root)
    {
        // post-order without recursion: long chains are as deep as they are long
        var open = new Stack<Expression>();
        open.Push(root);
        while (open.TryPeek(out var e))
        {
            if (_done.ContainsKey(e))
            {
                open.Pop();
                continue;
            }

            var (first, second) = Children(e);
            bool ready = true;
            if (second is not null && !_done.ContainsKey(second))
            {
                open.Push(second);
                ready = false;
            }

            if (first is not null && !_done.ContainsKey(first))
            {
                open.Push(first);
                ready = false;
            }

            if (ready)
            {
                open.Pop();
                _done[e] = Build(e, first is null ? null : _done[first], second is null ? null : _done[second]);
            }
        }

        return _done[root];
    }

    private (Expression?, Expression?) Children(Expression e)
    {
        var t = e.GetType();
        if (t == typeof(AddExpression) || t == typeof(SubtractExpression) || t == typeof(MultiplyExpression)
            || t == typeof(DivideExpression) || t == typeof(PowerExpression))
        {
            var b = (BinaryExpression)e;
            return (b.Left, b.Right);
        }

        if (t == typeof(NegateExpression))
        {
            return (((NegateExpression)e).Operand, null);
        }

        if (t == typeof(FunctionExpression))
        {
            var f = (FunctionExpression)e;
            return IsNamedConstant(f) ? (null, null) : (f.Argument, null);
        }

        return (null, null);
    }

    private bool IsNamedConstant(FunctionExpression f)
        => f.FunctionName.ToLowerInvariant() is "pi" or "e" && _context.IsBuiltIn(f.FunctionName);

    private int Use(Item item)
    {
        if (item.Id < 0)
        {
            item.Id = Constant(item.Exact!);
        }

        return item.Id;
    }

    private int Constant(Real value)
    {
        if (value.TryGetRational(out var q))
        {
            if (!_rationalConstants.TryGetValue(q, out var known))
            {
                _rationalConstants[q] = known = AddConstant(value);
            }

            return known;
        }

        return AddConstant(value);
    }

    private int AddConstant(Real value)
    {
        Constants.Add(value);
        Nodes.Add(new Node(Op.Const, Constants.Count - 1));
        return Nodes.Count - 1;
    }

    private Item Emit(Node node)
    {
        if (!_numbered.TryGetValue(node, out var id))
        {
            Nodes.Add(node);
            _numbered[node] = id = Nodes.Count - 1;
        }

        return new Item { Id = id };
    }

    private Item Emit(Op op, int a) => Emit(new Node(op, a));

    private Item Emit(Op op, int a, int b) => Emit(new Node(op, a, b));

    private static Item Leaf(Real value, double approximate) => new() { Exact = value, Approximate = approximate };

    private static Item Leaf(Rational value) => Leaf(Real.Of(value), value.ToDouble());

    // The exact value of an operation on foldable operands; null if there is none, then IEEE arithmetic decides at call time.
    private static Item? Fold(Func<Real> exact, double approximate, int depth)
    {
        try
        {
            var value = exact();
            bool rational = value.TryGetRational(out var q);
            if (!rational && depth >= MaxLazyDepth)
            {
                return null;
            }

            if (!rational)
            {
                _ = value.Enclose(64);  // errors of a lazy value show only when it is approximated
            }

            return new Item { Exact = value, Approximate = rational ? q.ToDouble() : approximate, Depth = rational ? 0 : depth };
        }
        catch (Exception e) when (e is ArithmeticException or ArgumentException or NotSupportedException or InvalidOperationException)
        {
            return null;
        }
    }

    private Item Build(Expression e, Item? first, Item? second)
    {
        switch (e)
        {
            case ConstantExpression c:
                return Leaf(c.Value);
            case VariableExpression v:
                return Variable(v);
        }

        var t = e.GetType();
        if (t == typeof(AddExpression))
        {
            return Arithmetic(Op.Add, first!, second!);
        }

        if (t == typeof(SubtractExpression))
        {
            return Arithmetic(Op.Sub, first!, second!);
        }

        if (t == typeof(MultiplyExpression))
        {
            return Arithmetic(Op.Mul, first!, second!);
        }

        if (t == typeof(DivideExpression))
        {
            return Arithmetic(Op.Div, first!, second!);
        }

        if (t == typeof(NegateExpression))
        {
            if (first!.Exact is { } x && Fold(() => -x, -first.Approximate, first.Depth + 1) is { } folded)
            {
                return folded;
            }

            return Emit(Op.Neg, Use(first));
        }

        if (t == typeof(PowerExpression))
        {
            return Power(first!, second!);
        }

        if (t == typeof(FunctionExpression))
        {
            return Function((FunctionExpression)e, first);
        }

        return Other(e);
    }

    private Item Variable(VariableExpression v)
    {
        for (int i = 0; i < _parameterSymbols.Length; i++)
        {
            if (_parameterSymbols[i] == v.Symbol)
            {
                return new Item { Id = i };
            }
        }

        if (!Symbol.HasHomonyms && _parameterNames.IndexOf(v.Name) is var byName && byName >= 0)
        {
            return new Item { Id = byName };
        }

        if (v.Name == "π" && !_context.ContainsKey(v.Name) && !_context.TryGetSymbol(v.Symbol, out _))
        {
            return Leaf(Real.Pi, Math.PI);
        }

        if (_context.TryGetSymbol(v.Symbol, out var value) || _context.TryGetValue(v.Symbol.ToString(), out value))
        {
            return Leaf(value);
        }

        throw new ArgumentException($"Variable(s) {v.Symbol} are neither parameters nor bound in the context.");
    }

    private Item Arithmetic(Op op, Item left, Item right)
    {
        if (left.Exact is { } a && right.Exact is { } b)
        {
            double x = left.Approximate, y = right.Approximate;
            var folded = Fold(() => op switch { Op.Add => a + b, Op.Sub => a - b, Op.Mul => a * b, _ => a / b },
                op switch { Op.Add => x + y, Op.Sub => x - y, Op.Mul => x * y, _ => x / y }, Math.Max(left.Depth, right.Depth) + 1);
            if (folded is not null)
            {
                return folded;
            }
        }

        return Emit(op, Use(left), Use(right));
    }

    private Item Power(Item @base, Item exponent)
    {
        if (@base.Exact is { } a && exponent.Exact is { } b
            // huge powers are not expanded exactly
            && (Math.Abs(exponent.Approximate) <= 10_000 || Math.Abs(@base.Approximate) == 1)
            && Fold(() => Real.Pow(a, b), Math.Pow(@base.Approximate, exponent.Approximate),
                Math.Max(@base.Depth, exponent.Depth) + 1) is { } folded)
        {
            return folded;
        }

        if (exponent.Exact is { } k && k.TryGetRational(out var q))
        {
            if (q.IsZero)
            {
                return Leaf(Rational.One);
            }

            var id = Use(@base);
            if (q == Rational.One)
            {
                return new Item { Id = id };
            }

            if (q.IsInteger && BigInteger.Abs(q.Numerator) <= 32)
            {
                return IntegerPower(id, (int)q.Numerator);
            }

            if (q == Rational.Half)
            {
                return Emit(Op.Sqrt, id);
            }

            if (q.Denominator.IsEven)
            {
                return Emit(Op.EvenPow, id, Use(exponent));
            }

            if (q.Numerator.IsOne && q.Denominator == 3)
            {
                return Emit(Op.Cbrt, id);
            }

            // odd root: the real branch, sign from the numerator
            return Emit(new Node(Op.RootPow, id, Use(exponent), q.Numerator.IsEven ? 0 : 1));
        }

        if (ReferenceEquals(@base.Exact, Real.E))
        {
            return Emit(Op.Exp, Use(exponent));
        }

        return Emit(Op.Pow, Use(@base), Use(exponent));
    }

    // repeated squaring; a negative exponent is the reciprocal of the positive power
    private Item IntegerPower(int x, int n)
    {
        int m = Math.Abs(n);
        int result;
        if (m == 3)
        {
            result = Emit(Op.Cube, x).Id;
        }
        else
        {
            result = -1;
            for (int power = x, rest = m; ; power = Emit(Op.Square, power).Id)
            {
                if ((rest & 1) != 0)
                {
                    result = result < 0 ? power : Emit(Op.Mul, result, power).Id;
                }

                if ((rest >>= 1) == 0)
                {
                    break;
                }
            }
        }

        return n < 0 ? Emit(Op.Reciprocal, result) : new Item { Id = result };
    }

    private Item Function(FunctionExpression f, Item? argument)
    {
        var name = f.FunctionName.ToLowerInvariant();
        bool builtIn = _context.IsBuiltIn(name);
        if (argument is null)
        {
            return name == "pi" ? Leaf(Real.Pi, Math.PI) : Leaf(Real.E, Math.E);
        }

        bool numeric = _hasNumeric(name);
        if (builtIn && !numeric && OfReciprocal(name) is { } of)
        {
            // arcoth x = artanh(1/x) and its relatives: the reciprocal first, then the function itself
            var reciprocal = argument.Exact is { } value && !value.IsZero && Fold(() => Real.One / value, 1 / argument.Approximate, argument.Depth + 1) is { } inverted
                ? inverted
                : Emit(Op.Reciprocal, Use(argument));
            return Function(new FunctionExpression(of, f.Argument), reciprocal);
        }

        if (builtIn && !numeric && Operation(name) is { } op)
        {
            if (argument.Exact is { } x && op != Op.Kronecker && Math.Abs(argument.Approximate) <= (op is Op.Sin or Op.Cos or Op.Tan ? 1e30 : 10_000)
                && Fold(() => Real.Apply(name, x), Approximate(op, argument.Approximate), argument.Depth + 1) is { } folded)
            {
                return folded;
            }

            return Emit(op, Use(argument));
        }

        if (!numeric)
        {
            // without a floating-point version only a constant part can be compiled
            return argument.Exact is not null ? Other(f)
                : throw new NotSupportedException($"The function '{name}' has no floating-point version for this type.");
        }

        if (!_functionIndex.TryGetValue(name, out var index))
        {
            _functionIndex[name] = index = Functions.Count;
            Functions.Add(name);
        }

        return Emit(Op.Call, Use(argument), index);
    }

    // the function g with f(x) = g(1/x)
    private static string? OfReciprocal(string name) => name switch
    {
        "arcoth" or "acoth" or "arccoth" => "artanh",
        "arsech" or "asech" or "arcsech" => "arcosh",
        "arcsch" or "acsch" or "arccsch" => "arsinh",
        "asec" or "arcsec" => "arccos",
        "acsc" or "arccsc" => "arcsin",
        _ => null,
    };

    private static Op? Operation(string name) => name switch
    {
        "sqrt" => Op.Sqrt,
        "cbrt" => Op.Cbrt,
        "abs" => Op.Abs,
        "sign" or "sgn" => Op.Sign,
        "floor" => Op.Floor,
        "ceil" or "ceiling" => Op.Ceiling,
        "kronecker" => Op.Kronecker,
        "exp" => Op.Exp,
        "ln" or "log" => Op.Log,
        "log10" or "lg" => Op.Log10,
        "log2" or "ld" or "lb" => Op.Log2,
        "sin" => Op.Sin,
        "cos" => Op.Cos,
        "tan" => Op.Tan,
        "cot" => Op.Cot,
        "sec" => Op.Sec,
        "csc" => Op.Csc,
        "arcsin" or "asin" => Op.Asin,
        "arccos" or "acos" => Op.Acos,
        "arctan" or "atan" => Op.Atan,
        "arccot" or "acot" => Op.Acot,
        "sinh" => Op.Sinh,
        "cosh" => Op.Cosh,
        "tanh" => Op.Tanh,
        "coth" => Op.Coth,
        "sech" => Op.Sech,
        "csch" => Op.Csch,
        "arsinh" or "asinh" or "arcsinh" => Op.Asinh,
        "arcosh" or "acosh" or "arccosh" => Op.Acosh,
        "artanh" or "atanh" or "arctanh" => Op.Atanh,
        _ => null,
    };

    // Only for the decision whether a constant part is worth folding.
    private static double Approximate(Op op, double x) => op switch
    {
        Op.Sqrt => Math.Sqrt(x),
        Op.Cbrt => Math.Cbrt(x),
        Op.Abs => Math.Abs(x),
        Op.Exp => Math.Exp(x),
        Op.Log => Math.Log(x),
        Op.Sinh => Math.Sinh(x),
        Op.Cosh => Math.Cosh(x),
        _ => x,
    };

    // A node without operation of its own: it has to be a constant.
    private Item Other(Expression e)
    {
        if (e.GetVariables().Count != 0)
        {
            throw new NotSupportedException($"A {e.GetType().Name} with variables cannot be compiled to floating point: {e}");
        }

        if (Fold(() => Real.FromExpression(e), 0, 1) is { } folded)
        {
            return folded;
        }

        try
        {
            return Leaf(e.Evaluate(_context.WithDigits(Math.Max(_context.Digits, 40))));
        }
        catch (Exception error) when (error is ArithmeticException or ArgumentException or InvalidOperationException)
        {
            throw new NotSupportedException($"The constant {e} has no floating-point value: {error.Message}", error);
        }
    }
}
