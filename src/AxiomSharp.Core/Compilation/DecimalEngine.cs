#nullable enable

using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Core.Compilation;

/// <summary>
/// Interpreter for <see cref="decimal"/>: arithmetic, integer powers, <c>abs</c> and <c>sign</c>. Overflow and division by
/// zero throw, as decimal arithmetic does.
/// </summary>
internal sealed class DecimalEngine : NumericEngine<decimal>
{
    private const int MaxStackRegisters = 256;

    [ThreadStatic]
    private static decimal[]? _registers;

    private readonly Node[] _nodes;
    private readonly decimal[] _values;    // of the Const nodes
    private readonly int[] _exponents;     // of the power nodes
    private readonly int[] _outputs;
    private readonly int _parameters;

    public DecimalEngine(NumericTape tape)
    {
        _nodes = [.. tape.Nodes];
        _values = new decimal[_nodes.Length];
        _exponents = new int[_nodes.Length];
        _outputs = tape.Outputs;
        _parameters = tape.ParameterNames.Length;
        for (int i = 0; i < _nodes.Length; i++)
        {
            var node = _nodes[i];
            switch (node.Op)
            {
                case Op.Param or Op.Add or Op.Sub or Op.Mul or Op.Div or Op.Neg or Op.Square or Op.Cube or Op.Reciprocal
                    or Op.Abs or Op.Sign:
                    break;
                case Op.Const:
                    // an exponent is read exactly below; rounding it must not fail for its size
                    if (!IsOnlyAnExponent(tape, i))
                    {
                        _values[i] = Round(tape.Constants[node.A]);
                    }

                    break;
                case Op.Pow or Op.RootPow or Op.EvenPow:
                    _exponents[i] = IntegerExponent(tape, node.B);
                    break;
                default:
                    throw Unsupported(Name(node.Op));
            }
        }
    }

    public override bool IsCompiled => false;

    public override void KeepInterpreted()
    {
    }

    // nothing is built, and a trial call with zeros could divide by zero
    public override void Prepare()
    {
    }

    public override void FlushSubnormals(Span<decimal> values)
    {
    }

    public override void Run(ReadOnlySpan<decimal> arguments, Span<decimal> results)
    {
        var r = _nodes.Length <= MaxStackRegisters ? stackalloc decimal[_nodes.Length] : Registers();
        arguments[.._parameters].CopyTo(r);
        Evaluate(r);
        for (int k = 0; k < _outputs.Length; k++)
        {
            results[k] = r[_outputs[k]];
        }
    }

    public override decimal Run(decimal first) => Single([first]);

    public override decimal Run(decimal first, decimal second) => Single([first, second]);

    public override decimal Run(decimal first, decimal second, decimal third) => Single([first, second, third]);

    public override void RunBlock(ReadOnlySpan<decimal> inputs, ReadOnlySpan<decimal> fixedArguments, Span<decimal> outputs,
        int count, int stride)
    {
        var r = _nodes.Length <= MaxStackRegisters ? stackalloc decimal[_nodes.Length] : Registers();
        for (int i = 0; i < count; i++)
        {
            // all arguments are read before any result is written, so a plane may be computed in place
            for (int k = 0; k < _parameters; k++)
            {
                r[k] = fixedArguments.IsEmpty || k == 0 ? inputs[(k * stride) + i] : fixedArguments[k - 1];
            }

            Evaluate(r);
            for (int k = 0; k < _outputs.Length; k++)
            {
                outputs[(k * stride) + i] = r[_outputs[k]];
            }
        }
    }

    private decimal Single(ReadOnlySpan<decimal> arguments)
    {
        decimal result = 0;
        Run(arguments, new Span<decimal>(ref result));
        return result;
    }

    private Span<decimal> Registers()
    {
        if (_registers is null || _registers.Length < _nodes.Length)
        {
            _registers = new decimal[_nodes.Length];
        }

        return _registers.AsSpan(0, _nodes.Length);
    }

    // the first registers are the parameters, and every node only reads earlier ones
    private void Evaluate(Span<decimal> r)
    {
        for (int i = _parameters; i < _nodes.Length; i++)
        {
            var (op, a, b, _) = _nodes[i];
            r[i] = op switch
            {
                Op.Const => _values[i],
                Op.Add => r[a] + r[b],
                Op.Sub => r[a] - r[b],
                Op.Mul => r[a] * r[b],
                Op.Div => r[a] / r[b],
                Op.Neg => -r[a],
                Op.Square => r[a] * r[a],
                Op.Cube => r[a] * r[a] * r[a],
                Op.Reciprocal => decimal.One / r[a],
                Op.Abs => Math.Abs(r[a]),
                Op.Sign => Math.Sign(r[a]),
                _ => Power(r[a], _exponents[i]),
            };
        }
    }

    // repeated squaring; a negative exponent is the reciprocal of the positive power
    private static decimal Power(decimal x, int n)
    {
        decimal result = 1;
        for (int rest = Math.Abs(n); rest != 0;)
        {
            if ((rest & 1) != 0)
            {
                result *= x;
            }

            if ((rest >>= 1) != 0)
            {
                x *= x;
            }
        }

        return n < 0 ? decimal.One / result : result;
    }

    // the nearest decimal, rounded once from the exact value
    private static decimal Round(Real value)
    {
        if (value.TryGetRational(out var q))
        {
            return q.ToDecimal();
        }

        Real.Iv iv = default;
        for (int bits = 128; bits <= 2400; bits *= 2)
        {
            iv = value.Enclose(bits);
            var low = iv.Lo.ToDecimal();
            if (low == iv.Hi.ToDecimal())
            {
                return low;
            }
        }

        // still on a rounding boundary (or zero) after 2400 bits
        return ((iv.Lo + iv.Hi) / 2).ToDecimal();
    }

    private static bool IsOnlyAnExponent(NumericTape tape, int constant)
    {
        bool exponent = false;
        foreach (var node in tape.Nodes)
        {
            bool power = node.Op is Op.Pow or Op.RootPow or Op.EvenPow;
            if (node.Arity >= 1 && node.A == constant)
            {
                return false;
            }

            if (node.Arity >= 2 && node.B == constant)
            {
                if (!power)
                {
                    return false;
                }

                exponent = true;
            }
        }

        return exponent && !tape.Outputs.Contains(constant);
    }

    private static int IntegerExponent(NumericTape tape, int node)
        => tape.Nodes[node] is { Op: Op.Const } constant && tape.Constants[constant.A].TryGetRational(out var q) && q.IsInteger
            && q.Numerator >= -int.MaxValue && q.Numerator <= int.MaxValue
            ? (int)q.Numerator
            : throw Unsupported("a power whose exponent is not a constant integer of at most 31 bits");

    private static string Name(Op op) => op switch
    {
        Op.Log => "ln",
        Op.Log2 => "log2",
        Op.Log10 => "log10",
        Op.Asin => "arcsin",
        Op.Acos => "arccos",
        Op.Atan => "arctan",
        Op.Acot => "arccot",
        Op.Asinh => "arsinh",
        Op.Acosh => "arcosh",
        Op.Atanh => "artanh",
        _ => op.ToString().ToLowerInvariant(),
    };

    private static NotSupportedException Unsupported(string what) => new(
        $"Compile<decimal> does not support {what}: only + - * /, integer powers, abs and sign. Use double, or Compile(...) for exact results with digits.");
}
