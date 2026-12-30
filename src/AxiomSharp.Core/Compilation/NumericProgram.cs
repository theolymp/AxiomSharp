#nullable enable

using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Core.Compilation;

/// <summary>An instruction on registers; the fields have the meaning of <see cref="Node"/>.</summary>
internal readonly record struct Instruction(Op Op, int D, int A, int B, int C);

/// <summary>Instructions on a register file that starts with the constants followed by the parameters.</summary>
internal sealed record ScalarProgram<T>(Instruction[] Code, T[] Constants, int Parameters, int Registers, int[] Outputs);

/// <summary>The tape bound to an IEEE type: constants rounded, dead values removed, rewrites that keep every result.</summary>
internal static partial class NumericBinder<T>
    where T : unmanaged, IFloatingPointIeee754<T>
{
    /// <summary>The nearest value of <typeparamref name="T"/>, rounded once from the exact value.</summary>
    public static T Round(Real value)
    {
        if (value.TryGetRational(out var q))
        {
            return T.CreateChecked(q);
        }

        Real.Iv iv = default;
        for (int bits = 64; bits <= 2400; bits *= 2)
        {
            iv = value.Enclose(bits);
            var low = T.CreateChecked(iv.Lo);
            if (low == T.CreateChecked(iv.Hi))
            {
                return low;
            }
        }

        // still on a rounding boundary (or zero) after 2400 bits
        return iv.Lo <= Rational.Zero && iv.Hi >= Rational.Zero ? T.Zero : T.CreateChecked((iv.Lo + iv.Hi) / 2);
    }

    /// <summary>The nodes with the type's rewrites, and the value of every Const node.</summary>
    public static (Node[] Nodes, T[] Values, int[] Outputs) Bind(NumericTape tape, NumericCompileOptions options)
    {
        var nodes = new List<Node>(tape.Nodes.Count);
        var values = new List<T>(tape.Nodes.Count);
        var map = new int[tape.Nodes.Count];
        var constants = new Dictionary<int, int>();
        foreach (var (source, i) in tape.Nodes.Select((n, i) => (n, i)))
        {
            var node = source;
            T value = default;
            if (node.Op == Op.Const)
            {
                value = Round(tape.Constants[node.A]);
            }
            else if (node.Arity > 0)
            {
                node.A = map[node.A];
                if (node.Arity > 1)
                {
                    node.B = map[node.B];
                }
            }

            // x^(p/q) with even q has no real value for negative x, even if the rounded exponent became an integer
            if (node.Op == Op.EvenPow && !T.IsInteger(values[node.B]))
            {
                node.Op = Op.Pow;
            }

            if (node.Op == Op.Div && nodes[node.B].Op == Op.Const)
            {
                var divisor = values[node.B];
                var reciprocal = T.One / divisor;
                // for a power of two with an exact reciprocal both forms are the same rounded value of x / divisor
                if (T.IsFinite(reciprocal) && T.IsFinite(divisor) && divisor != T.Zero
                    && (options.ReciprocalDivision || T.ScaleB(T.One, T.ILogB(divisor)) == T.Abs(divisor)))
                {
                    node = new Node(Op.Mul, node.A, Add(nodes, values, new Node(Op.Const), reciprocal));
                }
            }

            map[i] = Add(nodes, values, node, value);
        }

        return ([.. nodes], [.. values], [.. tape.Outputs.Select(o => map[o])]);

        static int Add(List<Node> nodes, List<T> values, Node node, T value)
        {
            nodes.Add(node);
            values.Add(value);
            return nodes.Count - 1;
        }
    }

    /// <summary>Removes values that no output needs and fuses a product with the following sum.</summary>
    /// <param name="nodes">The values; changed in place.</param>
    /// <param name="outputs">The values that are results.</param>
    /// <param name="varies">True for a value that differs from sample to sample (all of them for single calls).</param>
    /// <param name="relaxed">True to contract a product and a sum into a fused multiply-add.</param>
    public static void Optimize(Node[] nodes, int[] outputs, bool[]? varies, bool relaxed)
    {
        var uses = new int[nodes.Length];
        foreach (var o in outputs)
        {
            uses[o]++;
        }

        for (int i = nodes.Length - 1; i >= 0; i--)
        {
            if (uses[i] == 0 && nodes[i].Op != Op.Param)
            {
                nodes[i] = default;
                continue;
            }

            var n = nodes[i];
            if (n.Arity > 0)
            {
                uses[n.A]++;
            }

            if (n.Arity > 1)
            {
                uses[n.B]++;
            }
        }

        for (int i = 0; i < nodes.Length; i++)
        {
            var n = nodes[i];
            if (n.Op is not (Op.Add or Op.Sub))
            {
                continue;
            }

            // a product used only here, and not a once-per-block value inside a per-sample sum
            bool Product(int k) => nodes[k].Op == Op.Mul && uses[k] == 1 && (varies is null || varies[k] == varies[i]);
            int product = Product(n.A) ? n.A : Product(n.B) ? n.B : -1;
            if (product < 0)
            {
                continue;
            }

            var p = nodes[product];
            var op = n.Op == Op.Add ? (relaxed ? Op.Fma : Op.MulAdd)
                : product == n.A ? (relaxed ? Op.Fms : Op.MulSub)
                : (relaxed ? Op.Fnma : Op.NegMulAdd);
            nodes[i] = new Node(op, p.A, p.B, product == n.A ? n.B : n.A);
            nodes[product] = default;
        }
    }

    /// <summary>The program for single calls: registers are reused as soon as their value is not needed any more.</summary>
    public static ScalarProgram<T> Scalar(NumericTape tape, NumericCompileOptions options)
    {
        var (nodes, values, outputs) = Bind(tape, options);
        Optimize(nodes, outputs, null, options.FusedMultiplyAdd);
        int parameters = tape.ParameterNames.Length;
        var constants = new List<T>();
        var register = new int[nodes.Length];
        for (int i = 0; i < nodes.Length; i++)
        {
            if (nodes[i].Op == Op.Const)
            {
                register[i] = constants.Count;
                constants.Add(values[i]);
            }
        }

        for (int i = 0; i < parameters; i++)
        {
            register[i] = constants.Count + i;
        }

        var allocator = new RegisterAllocator(nodes, outputs, constants.Count + parameters);
        var code = new List<Instruction>(nodes.Length);
        for (int i = 0; i < nodes.Length; i++)
        {
            var n = nodes[i];
            if (n.Op is Op.Nop or Op.Const or Op.Param)
            {
                continue;
            }

            int a = register[n.A];
            int b = n.Op == Op.Call ? n.B : n.Arity > 1 ? register[n.B] : 0;
            int c = n.Arity > 2 ? register[n.C] : n.Op == Op.RootPow ? n.C : 0;
            allocator.Release(i);
            register[i] = allocator.Take(i);
            code.Add(new Instruction(n.Op, register[i], a, b, c));
        }

        return new ScalarProgram<T>([.. code], [.. constants], parameters, allocator.Count, [.. outputs.Select(o => register[o])]);
    }
}

/// <summary>Linear-scan register allocation over the values of a tape.</summary>
internal sealed class RegisterAllocator
{
    private readonly Node[] _nodes;
    private readonly int[] _lastUse;
    private readonly int[] _assigned;
    private readonly Stack<int> _free = new();

    public RegisterAllocator(Node[] nodes, int[] outputs, int first)
    {
        _nodes = nodes;
        Count = first;
        _lastUse = new int[nodes.Length];
        _assigned = new int[nodes.Length];
        Array.Fill(_assigned, -1);
        for (int i = 0; i < nodes.Length; i++)
        {
            var n = nodes[i];
            if (n.Arity > 0)
            {
                _lastUse[n.A] = i;
            }

            if (n.Arity > 1)
            {
                _lastUse[n.B] = i;
            }

            if (n.Arity > 2)
            {
                _lastUse[n.C] = i;
            }
        }

        foreach (var o in outputs)
        {
            _lastUse[o] = int.MaxValue;
        }
    }

    public int Count { get; private set; }

    public int Take(int value) => _assigned[value] = _free.TryPop(out var r) ? r : Count++;

    /// <summary>Gives back the registers whose values are used for the last time by the instruction at <paramref name="at"/>.</summary>
    public void Release(int at)
    {
        var n = _nodes[at];
        if (n.Arity > 0)
        {
            Release(n.A, at);
        }

        if (n.Arity > 1)
        {
            Release(n.B, at);
        }

        if (n.Arity > 2)
        {
            Release(n.C, at);
        }
    }

    private void Release(int value, int at)
    {
        if (_lastUse[value] == at && _assigned[value] >= 0)
        {
            _free.Push(_assigned[value]);
            _assigned[value] = -1;
        }
    }
}
