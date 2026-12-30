#nullable enable

using System.Buffers;
using System.Numerics.Tensors;

namespace AxiomSharp.Core.Compilation;

internal sealed partial class IeeeEngine<T>
{
    // Buffers of this many samples stay in the first-level cache.
    private const int Chunk = 256;

    private BlockProgram<T>? _allVarying;
    private BlockProgram<T>? _firstVarying;

    public override void RunBlock(ReadOnlySpan<T> inputs, ReadOnlySpan<T> fixedArguments, Span<T> outputs, int count, int stride)
    {
        bool single = !fixedArguments.IsEmpty;
        var program = single ? First() : All();
        var scalars = ArrayPool<T>.Shared.Rent(program.Scalars);
        // the last buffer is scratch space
        var buffers = ArrayPool<T>.Shared.Rent((program.Buffers + 1) * Chunk);
        try
        {
            foreach (var (register, value) in program.Constants)
            {
                scalars[register] = value;
            }

            foreach (var register in program.FixedParameters)
            {
                // the fixed parameters are all but the first, and the tape starts with the parameters in order
                scalars[register] = fixedArguments[register - 1];
            }

            Execute(program.Prologue, scalars);
            var block = new Block(inputs, scalars, buffers, stride);
            for (int start = 0; start < count; start += Chunk)
            {
                block.Start = start;
                block.Length = Math.Min(Chunk, count - start);
                Execute(program, block);
                for (int k = 0; k < program.Outputs.Length; k++)
                {
                    var target = outputs.Slice((k * stride) + start, block.Length);
                    var source = program.Outputs[k];
                    if (source.Source == Source.Uniform)
                    {
                        target.Fill(scalars[source.Index]);
                    }
                    else
                    {
                        block.Read(source).CopyTo(target);
                    }
                }
            }
        }
        finally
        {
            ArrayPool<T>.Shared.Return(scalars);
            ArrayPool<T>.Shared.Return(buffers);
        }
    }

    private BlockProgram<T> All()
        => _allVarying ??= NumericBinder<T>.Block(_tape, _options, [.. Enumerable.Repeat(true, _tape.ParameterNames.Length)]);

    private BlockProgram<T> First()
        => _firstVarying ??= NumericBinder<T>.Block(_tape, _options, [.. Enumerable.Range(0, _tape.ParameterNames.Length).Select(i => i == 0)]);

    private ref struct Block(ReadOnlySpan<T> inputs, T[] scalars, T[] buffers, int stride)
    {
        private readonly ReadOnlySpan<T> _inputs = inputs;

        public int Start;
        public int Length;

        public readonly Span<T> Buffer(int index) => buffers.AsSpan(index * Chunk, Length);

        public readonly ReadOnlySpan<T> Read(Operand o)
            => o.Source == Source.Buffer ? Buffer(o.Index) : _inputs.Slice((o.Index * stride) + Start, Length);

        public static bool IsScalar(Operand o) => o.Source == Source.Uniform;

        public readonly T Scalar(Operand o) => scalars[o.Index];
    }

    private void Execute(BlockProgram<T> program, Block block)
    {
        foreach (ref readonly var i in program.Code.AsSpan())
        {
            var d = block.Buffer(i.D);
            switch (i.Op)
            {
                case Op.Add:
                    Add(block, i.A, i.B, d);
                    break;
                case Op.Mul:
                    Multiply(block, i.A, i.B, d);
                    break;
                case Op.Sub:
                    if (Block.IsScalar(i.A))
                    {
                        TensorPrimitives.Subtract(block.Scalar(i.A), block.Read(i.B), d);
                    }
                    else if (Block.IsScalar(i.B))
                    {
                        TensorPrimitives.Subtract(block.Read(i.A), block.Scalar(i.B), d);
                    }
                    else
                    {
                        TensorPrimitives.Subtract(block.Read(i.A), block.Read(i.B), d);
                    }

                    break;
                case Op.Div:
                    if (Block.IsScalar(i.A))
                    {
                        TensorPrimitives.Divide(block.Scalar(i.A), block.Read(i.B), d);
                    }
                    else if (Block.IsScalar(i.B))
                    {
                        TensorPrimitives.Divide(block.Read(i.A), block.Scalar(i.B), d);
                    }
                    else
                    {
                        TensorPrimitives.Divide(block.Read(i.A), block.Read(i.B), d);
                    }

                    break;
                case Op.MulAdd:
                    MultiplyAdd(block, i.A, i.B, i.C, d);
                    break;
                case Op.MulSub:
                    Multiply(block, i.A, i.B, d);
                    if (Block.IsScalar(i.C))
                    {
                        TensorPrimitives.Subtract(d, block.Scalar(i.C), d);
                    }
                    else
                    {
                        TensorPrimitives.Subtract(d, block.Read(i.C), d);
                    }

                    break;
                case Op.NegMulAdd:
                    Multiply(block, i.A, i.B, d);
                    if (Block.IsScalar(i.C))
                    {
                        TensorPrimitives.Subtract(block.Scalar(i.C), d, d);
                    }
                    else
                    {
                        TensorPrimitives.Subtract(block.Read(i.C), d, d);
                    }

                    break;
                case Op.Fma or Op.Fms or Op.Fnma:
                    Fused(block, i, d, block.Buffer(program.Buffers));
                    break;
                case Op.Neg:
                    TensorPrimitives.Negate(block.Read(i.A), d);
                    break;
                case Op.Square:
                    TensorPrimitives.Multiply(block.Read(i.A), block.Read(i.A), d);
                    break;
                case Op.Cube:
                    TensorPrimitives.Multiply(block.Read(i.A), block.Read(i.A), d);
                    TensorPrimitives.Multiply(d, block.Read(i.A), d);
                    break;
                case Op.Reciprocal:
                    TensorPrimitives.Divide(T.One, block.Read(i.A), d);
                    break;
                case Op.Pow:
                    Power(block, i.A, i.B, d);
                    break;
                case Op.RootPow:
                    TensorPrimitives.Abs(block.Read(i.A), d);
                    TensorPrimitives.Pow(d, block.Scalar(i.B), d);
                    if (i.Extra != 0)
                    {
                        TensorPrimitives.CopySign(d, block.Read(i.A), d);
                    }

                    break;
                case Op.EvenPow:
                    var bases = block.Read(i.A);
                    var exponent = block.Scalar(i.B);
                    for (int k = 0; k < d.Length; k++)
                    {
                        d[k] = EvenPow(bases[k], exponent);
                    }

                    break;
                case Op.Call:
                    var arguments = block.Read(i.A);
                    var (function, blockFunction) = _functions[i.Extra];
                    if (blockFunction is not null)
                    {
                        blockFunction(arguments, d);
                        break;
                    }

                    for (int k = 0; k < d.Length; k++)
                    {
                        d[k] = function(arguments[k]);
                    }

                    break;
                case Op.Nop:
                    block.Read(i.A).CopyTo(d);
                    break;
                default:
                    UnaryBlock(i.Op, block.Read(i.A), d);
                    break;
            }
        }
    }

    // A varying result has at least one varying operand; the two-operand kernels want the span first.
    private static void Add(in Block block, Operand a, Operand b, Span<T> d)
    {
        if (Block.IsScalar(a))
        {
            (a, b) = (b, a);
        }

        if (Block.IsScalar(b))
        {
            TensorPrimitives.Add(block.Read(a), block.Scalar(b), d);
        }
        else
        {
            TensorPrimitives.Add(block.Read(a), block.Read(b), d);
        }
    }

    private static void Multiply(in Block block, Operand a, Operand b, Span<T> d)
    {
        if (Block.IsScalar(a))
        {
            (a, b) = (b, a);
        }

        if (Block.IsScalar(b))
        {
            TensorPrimitives.Multiply(block.Read(a), block.Scalar(b), d);
        }
        else
        {
            TensorPrimitives.Multiply(block.Read(a), block.Read(b), d);
        }
    }

    // two rounded operations, in one pass where a kernel exists
    private static void MultiplyAdd(in Block block, Operand a, Operand b, Operand c, Span<T> d)
    {
        if (Block.IsScalar(a))
        {
            (a, b) = (b, a);
        }

        var x = block.Read(a);
        if (!Block.IsScalar(b))
        {
            if (Block.IsScalar(c))
            {
                TensorPrimitives.MultiplyAdd(x, block.Read(b), block.Scalar(c), d);
            }
            else
            {
                TensorPrimitives.MultiplyAdd(x, block.Read(b), block.Read(c), d);
            }
        }
        else if (!Block.IsScalar(c))
        {
            TensorPrimitives.MultiplyAdd(x, block.Scalar(b), block.Read(c), d);
        }
        else
        {
            TensorPrimitives.Multiply(x, block.Scalar(b), d);
            TensorPrimitives.Add(d, block.Scalar(c), d);
        }
    }

    private static void Fused(in Block block, in BlockInstruction i, Span<T> d, Span<T> scratch)
    {
        var (a, b) = Block.IsScalar(i.A) ? (i.B, i.A) : (i.A, i.B);
        ReadOnlySpan<T> x = block.Read(a);
        ReadOnlySpan<T> y;
        if (Block.IsScalar(b))
        {
            scratch.Fill(block.Scalar(b));
            y = scratch;
        }
        else
        {
            y = block.Read(b);
        }

        // d takes the addend, with the sign that turns every variant into a * b + d
        if (Block.IsScalar(i.C))
        {
            d.Fill(block.Scalar(i.C));
        }
        else
        {
            block.Read(i.C).CopyTo(d);
        }

        if (i.Op == Op.Fms)
        {
            TensorPrimitives.Negate(d, d);
        }

        if (i.Op == Op.Fnma)
        {
            // c - a * b = -(a * b - c), exactly, as rounding to nearest is symmetric
            TensorPrimitives.Negate(d, d);
        }

        TensorPrimitives.FusedMultiplyAdd(x, y, d, d);
        if (i.Op == Op.Fnma)
        {
            TensorPrimitives.Negate(d, d);
        }
    }

    private static void Power(in Block block, Operand a, Operand b, Span<T> d)
    {
        if (Block.IsScalar(a))
        {
            TensorPrimitives.Pow(block.Scalar(a), block.Read(b), d);
        }
        else if (Block.IsScalar(b))
        {
            TensorPrimitives.Pow(block.Read(a), block.Scalar(b), d);
        }
        else
        {
            TensorPrimitives.Pow(block.Read(a), block.Read(b), d);
        }
    }

    private static void UnaryBlock(Op op, ReadOnlySpan<T> x, Span<T> d)
    {
        switch (op)
        {
            case Op.Sqrt: TensorPrimitives.Sqrt(x, d); break;
            case Op.Cbrt: TensorPrimitives.Cbrt(x, d); break;
            case Op.Abs: TensorPrimitives.Abs(x, d); break;
            case Op.Floor: TensorPrimitives.Floor(x, d); break;
            case Op.Ceiling: TensorPrimitives.Ceiling(x, d); break;
            case Op.Exp: TensorPrimitives.Exp(x, d); break;
            case Op.Log: TensorPrimitives.Log(x, d); break;
            case Op.Log10: TensorPrimitives.Log10(x, d); break;
            case Op.Log2: TensorPrimitives.Log2(x, d); break;
            case Op.Sin: TensorPrimitives.Sin(x, d); break;
            case Op.Cos: TensorPrimitives.Cos(x, d); break;
            case Op.Tan: TensorPrimitives.Tan(x, d); break;
            case Op.Cot: TensorPrimitives.Tan(x, d); TensorPrimitives.Divide(T.One, d, d); break;
            case Op.Sec: TensorPrimitives.Cos(x, d); TensorPrimitives.Divide(T.One, d, d); break;
            case Op.Csc: TensorPrimitives.Sin(x, d); TensorPrimitives.Divide(T.One, d, d); break;
            case Op.Asin: TensorPrimitives.Asin(x, d); break;
            case Op.Acos: TensorPrimitives.Acos(x, d); break;
            case Op.Atan: TensorPrimitives.Atan(x, d); break;
            case Op.Sinh: TensorPrimitives.Sinh(x, d); break;
            case Op.Cosh: TensorPrimitives.Cosh(x, d); break;
            case Op.Tanh: TensorPrimitives.Tanh(x, d); break;
            case Op.Coth: TensorPrimitives.Tanh(x, d); TensorPrimitives.Divide(T.One, d, d); break;
            case Op.Sech: TensorPrimitives.Cosh(x, d); TensorPrimitives.Divide(T.One, d, d); break;
            case Op.Csch: TensorPrimitives.Sinh(x, d); TensorPrimitives.Divide(T.One, d, d); break;
            case Op.Asinh: TensorPrimitives.Asinh(x, d); break;
            case Op.Acosh: TensorPrimitives.Acosh(x, d); break;
            case Op.Atanh: TensorPrimitives.Atanh(x, d); break;
            default:
                for (int k = 0; k < d.Length; k++)
                {
                    d[k] = Unary(op, x[k]);
                }

                break;
        }
    }
}
