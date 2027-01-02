using AxiomSharp.Logic;

namespace AxiomSharp.Circuits;

/// <summary>
/// A state machine in hardware: a network of gates for the flip-flop inputs and the outputs, and one register per state bit.
/// </summary>
/// <remarks>
/// <para>
/// All registers start at 0 and have D inputs; T and JK flip-flops are a D register with the gates
/// $D = Q \oplus T$ and $D = J\bar Q \lor \bar K Q$. A state bit whose value in the code of the initial state is 1 (one-hot)
/// is stored inverted, so that 0 in all registers is the initial state.
/// </para>
/// <para>The synthesis is checked for every state and input against the machine before it is returned.</para>
/// </remarks>
public sealed class SequentialDesign<TState, TInput, TOutput>
    where TState : notnull
    where TInput : notnull
    where TOutput : notnull
{
    private readonly bool[] _inverted;

    internal SequentialDesign(StateMachine<TState, TInput, TOutput> machine, StateEquations<TState, TInput, TOutput> equations)
    {
        (Machine, Equations) = (machine, equations);
        var initial = equations.Code(machine.InitialState);
        _inverted = [.. initial.Select(c => c == '1')];
        InputNets = [.. equations.InputBits.Select(b => Net.New(b.Name))];
        OutputNets = [.. equations.OutputBits.Select(b => Net.New(b.Name))];
        var registerNets = equations.Bits.Select(b => Net.New("r" + b.Bit.Name[1..])).ToArray();
        var dataNets = equations.Bits.Select(b => Net.New("d" + b.Bit.Name[1..])).ToArray();
        var stateNets = equations.Bits.Select((b, i) => _inverted[i] ? Net.New(b.Bit.Name) : registerNets[i]).ToArray();

        // the equations read the state bits; the network reads the nets that carry them
        var nets = new Dictionary<string, BooleanExpression>(StringComparer.Ordinal);
        for (int i = 0; i < stateNets.Length; i++)
        {
            nets[equations.Bits[i].Bit.Name] = stateNets[i] == registerNets[i] ? BooleanExpression.Variable(registerNets[i].Name) : BooleanExpression.Variable(stateNets[i].Name);
        }

        foreach (var input in InputNets)
        {
            nets[input.Name] = input;
        }

        var gates = new List<Gate>();
        void Drive(BooleanExpression function, BooleanVariable net) => gates.AddRange(GateNetwork.From(Rename(function, nets), net, 0).Gates);
        for (int i = 0; i < stateNets.Length; i++)
        {
            var bit = equations.Bits[i];
            if (_inverted[i])
            {
                gates.Add(new Gate(stateNets[i], !registerNets[i], 0));
            }

            BooleanExpression q = bit.Bit;
            var data = equations.FlipFlop switch
            {
                FlipFlop.D => bit.Input,
                FlipFlop.T => q ^ bit.Input,
                _ => (bit.Input & !q) | (!bit.K! & q),
            };
            Drive(_inverted[i] ? (!data).Simplify() : data.Simplify(), dataNets[i]);
        }

        for (int i = 0; i < OutputNets.Length; i++)
        {
            Drive(equations.Outputs[i], OutputNets[i]);
        }

        Network = GateNetwork.Create([.. gates]);
        Registers = [.. registerNets.Select((r, i) => new Register(r.Name, dataNets[i], r))];
        Verify();
    }

    /// <summary>The machine that was synthesised.</summary>
    public StateMachine<TState, TInput, TOutput> Machine { get; }

    /// <summary>Codes and equations, with the unused codes.</summary>
    public StateEquations<TState, TInput, TOutput> Equations { get; }

    /// <summary>The combinational part: from the register outputs and inputs to the register inputs and outputs.</summary>
    public GateNetwork Network { get; }

    /// <summary>One register per state bit, most significant first.</summary>
    public ImmutableArray<Register> Registers { get; }

    /// <summary>The input nets, most significant bit first.</summary>
    public ImmutableArray<BooleanVariable> InputNets { get; }

    /// <summary>The output nets, most significant bit first.</summary>
    public ImmutableArray<BooleanVariable> OutputNets { get; }

    /// <summary>
    /// Clocks the gate network and the registers through an input word, starting with all registers 0, and gives the output codes:
    /// those before each clock edge and, for a Moore machine, the one after the last edge.
    /// </summary>
    public ImmutableArray<string> Simulate(params ReadOnlySpan<TInput> word)
    {
        var registers = new bool[Registers.Length];
        var outputs = ImmutableArray.CreateBuilder<string>();
        foreach (var input in word)
        {
            var values = Settle(registers, Equations.InputCode(input));
            outputs.Add(Bits(OutputNets.Select(n => values[n.Name])));
            registers = [.. Registers.Select(r => values[r.Data])];
        }

        if (Machine.Kind == StateMachineKind.Moore)
        {
            var values = Settle(registers, Equations.InputCode(Machine.Inputs[0]));
            outputs.Add(Bits(OutputNets.Select(n => values[n.Name])));
        }

        return outputs.ToImmutable();
    }

    /// <summary>The design as a Verilog module with clock and registers.</summary>
    /// <param name="options">Further options; registers and outputs are set by the design. A synchronous reset port,
    /// <c>rst</c> unless named otherwise, brings the machine into its initial state.</param>
    public ExportedCode ToVerilog(HdlOptions? options = null) => Network.ToVerilog(Options(options));

    /// <summary>The design as a VHDL entity with clock and registers.</summary>
    public ExportedCode ToVhdl(HdlOptions? options = null) => Network.ToVhdl(Options(options));

    private HdlOptions Options(HdlOptions? options) => (options ?? new()) with
    {
        Registers = Registers,
        Reset = options?.Reset ?? "rst",
        Outputs = [.. OutputNets.Select(n => n.Name)],
    };

    private static string Bits(IEnumerable<bool> bits) => new([.. bits.Select(b => b ? '1' : '0')]);

    private Dictionary<string, bool> Settle(bool[] registers, string inputCode)
    {
        var inputs = new Dictionary<string, bool>(StringComparer.Ordinal);
        for (int i = 0; i < registers.Length; i++)
        {
            inputs[Registers[i].Output] = registers[i];
        }

        for (int i = 0; i < InputNets.Length; i++)
        {
            inputs[InputNets[i].Name] = inputCode[i] == '1';
        }

        return Network.SettledValues(inputs);
    }

    private void Verify()
    {
        foreach (var state in Machine.States)
        {
            var registers = Equations.Code(state).Select((c, i) => (c == '1') ^ _inverted[i]).ToArray();
            foreach (var input in Machine.Inputs)
            {
                var values = Settle(registers, Equations.InputCode(input));
                var next = Bits(Registers.Select((r, i) => values[r.Data] ^ _inverted[i]));
                var output = Bits(OutputNets.Select(n => values[n.Name]));
                if (next != Equations.Code(Machine.Next(state, input)) || output != Equations.OutputCode(Machine.Output(state, input)))
                {
                    throw new InvalidOperationException($"The synthesised network differs from the machine at state {state} and input {input}.");
                }
            }
        }
    }

    private static BooleanExpression Rename(BooleanExpression e, Dictionary<string, BooleanExpression> nets) => e switch
    {
        BooleanVariable v => nets[v.Name],
        NotExpression n => !Rename(n.Operand, nets),
        AndExpression a => Rename(a.Left, nets) & Rename(a.Right, nets),
        OrExpression o => Rename(o.Left, nets) | Rename(o.Right, nets),
        XorExpression x => Rename(x.Left, nets) ^ Rename(x.Right, nets),
        _ => e,
    };
}

/// <summary>Synthesis of state machines into gates and registers.</summary>
public static class StateMachineSynthesis
{
    /// <summary>
    /// The machine as gates and registers: <c>var design = machine.Synthesize(StateEncoding.Gray, FlipFlop.Jk);</c>.
    /// </summary>
    /// <exception cref="NotSupportedException">State and input bits together exceed 12.</exception>
    public static SequentialDesign<TState, TInput, TOutput> Synthesize<TState, TInput, TOutput>(
        this StateMachine<TState, TInput, TOutput> machine, StateEncoding encoding = StateEncoding.Binary, FlipFlop flipFlop = FlipFlop.D)
        where TState : notnull
        where TInput : notnull
        where TOutput : notnull
    {
        ArgumentNullException.ThrowIfNull(machine);
        return new(machine, machine.Equations(encoding, flipFlop));
    }
}
