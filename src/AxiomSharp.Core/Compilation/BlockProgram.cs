#nullable enable

namespace AxiomSharp.Core.Compilation;

/// <summary>Where a per-sample instruction reads from.</summary>
internal enum Source : byte
{
    None, Buffer, Input, Uniform,
}

internal readonly record struct Operand(Source Source, int Index);

/// <summary>A per-sample instruction: <c>D</c> is a buffer; <c>Extra</c> as <c>Node</c> B or C.</summary>
internal readonly record struct BlockInstruction(Op Op, int D, Operand A, Operand B, Operand C, int Extra);

/// <summary>
/// A program for blocks: values that do not change within a block are computed once by <see cref="Prologue"/> (register =
/// node number), the others chunk by chunk into buffers.
/// </summary>
internal sealed record BlockProgram<T>(
    (int Register, T Value)[] Constants,
    int[] FixedParameters,
    Instruction[] Prologue,
    int Scalars,
    BlockInstruction[] Code,
    int Buffers,
    Operand[] Outputs);

internal static partial class NumericBinder<T>
{
    /// <summary>The block program for the parameters marked in <paramref name="varying"/>.</summary>
    public static BlockProgram<T> Block(NumericTape tape, NumericCompileOptions options, bool[] varying)
    {
        var (nodes, values, outputs) = Bind(tape, options);
        var varies = new bool[nodes.Length];
        for (int i = 0; i < nodes.Length; i++)
        {
            var n = nodes[i];
            varies[i] = n.Op == Op.Param ? varying[n.A]
                : (n.Arity > 0 && varies[n.A]) || (n.Arity > 1 && varies[n.B]);
        }

        Optimize(nodes, outputs, varies, options.FusedMultiplyAdd);
        // With several outputs an input passed through is copied first: its place may be the first output's.
        var copies = new Dictionary<int, int>();
        if (outputs.Length > 1)
        {
            var list = new List<Node>(nodes);
            var flags = new List<bool>(varies);
            for (int k = 0; k < outputs.Length; k++)
            {
                if (nodes[outputs[k]].Op == Op.Param && varies[outputs[k]])
                {
                    if (!copies.TryGetValue(outputs[k], out var copy))
                    {
                        copies[outputs[k]] = copy = list.Count;
                        list.Add(new Node(Op.Nop, outputs[k]));
                        flags.Add(true);
                    }

                    outputs[k] = copy;
                }
            }

            nodes = [.. list];
            varies = [.. flags];
        }

        var copyNodes = new HashSet<int>(copies.Values);
        var operands = new Operand[nodes.Length];
        var constants = new List<(int, T)>();
        var fixedParameters = new List<int>();
        var prologue = new List<Instruction>();
        var lastUse = new int[nodes.Length];
        for (int i = 0; i < nodes.Length; i++)
        {
            var n = nodes[i];
            int arity = copyNodes.Contains(i) ? 1 : n.Arity;
            if (arity > 0)
            {
                lastUse[n.A] = i;
            }

            if (arity > 1)
            {
                lastUse[n.B] = i;
            }

            if (arity > 2)
            {
                lastUse[n.C] = i;
            }
        }

        foreach (var o in outputs)
        {
            lastUse[o] = int.MaxValue;
        }

        var code = new List<BlockInstruction>();
        var free = new Stack<int>();
        int buffers = 0;
        int Take() => free.TryPop(out var b) ? b : buffers++;

        for (int i = 0; i < nodes.Length; i++)
        {
            var n = nodes[i];
            bool copy = copyNodes.Contains(i);
            if (n.Op == Op.Nop && !copy)
            {
                continue;
            }

            if (n.Op == Op.Const)
            {
                operands[i] = new(Source.Uniform, i);
                constants.Add((i, values[i]));
                continue;
            }

            if (n.Op == Op.Param)
            {
                operands[i] = varies[i] ? new(Source.Input, n.A) : new(Source.Uniform, i);
                if (!varies[i])
                {
                    fixedParameters.Add(i);
                }

                continue;
            }

            if (!varies[i])
            {
                operands[i] = new(Source.Uniform, i);
                prologue.Add(new Instruction(n.Op, i, n.A, n.B, n.C));
                continue;
            }

            int arity = copy ? 1 : n.Arity;
            var a = operands[n.A];
            var b = arity > 1 ? operands[n.B] : default;
            var c = arity > 2 ? operands[n.C] : default;

            // the result is taken before the operands are given back: no instruction writes into what it still reads
            int d = Take();
            operands[i] = new(Source.Buffer, d);
            int extra = n.Op == Op.Call ? n.B : n.Op == Op.RootPow ? n.C : 0;
            code.Add(new BlockInstruction(n.Op, d, a, b, c, extra));

            var released = new HashSet<int>();
            void Release(int value)
            {
                if (lastUse[value] == i && operands[value].Source == Source.Buffer && released.Add(value))
                {
                    free.Push(operands[value].Index);
                }
            }

            if (arity > 0)
            {
                Release(n.A);
            }

            if (arity > 1)
            {
                Release(n.B);
            }

            if (arity > 2)
            {
                Release(n.C);
            }
        }

        return new BlockProgram<T>([.. constants], [.. fixedParameters], [.. prologue], nodes.Length, [.. code], buffers,
            [.. outputs.Select(o => operands[o])]);
    }
}
