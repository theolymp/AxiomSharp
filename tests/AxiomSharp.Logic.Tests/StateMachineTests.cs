using AxiomSharp.Logic;
using FluentAssertions;
using Xunit;

namespace AxiomSharp.Logic.Tests;

public class StateMachineTests
{
    private enum Door { Closed, Opening, Open, Closing }

    private enum Key { Push, Done }

    // Mealy machine that reports 1 after reading two ones in a row, with a redundant copy of one state and an unreachable one
    private static StateMachine<int, int, bool> Pairs() => StateMachine.Mealy(0,
        (0, 0, 0, false), (0, 1, 1, false),
        (1, 0, 0, false), (1, 1, 2, true),
        (2, 0, 0, false), (2, 1, 1, true),
        (3, 0, 0, false), (3, 1, 3, false));

    private static IEnumerable<int[]> Words(int length) =>
        length == 0 ? [[]] : Words(length - 1).SelectMany(w => new[] { 0, 1 }.Select(b => w.Append(b).ToArray()));

    [Fact]
    public void MinimizationKeepsTheBehaviour()
    {
        var machine = Pairs();
        var minimal = machine.Minimize();

        // states 1 and 2 give the same outputs for every word, 3 is never entered
        minimal.Machine.States.Should().HaveCount(2);
        minimal.Unreachable.ToArray().Should().Equal(3);
        minimal.Representative(2).Should().Be(minimal.Representative(1));
        foreach (var word in Words(6))
        {
            minimal.Machine.Run(word).Outputs.Should().Equal(machine.Run(word).Outputs);
        }

        machine.Compare(minimal.Machine).Equivalent.Should().BeTrue();
    }

    [Fact]
    public void CompareGivesAShortestDistinguishingWord()
    {
        var machine = Pairs();
        var other = StateMachine.Mealy(0,
            (0, 0, 0, false), (0, 1, 1, false),
            (1, 0, 0, false), (1, 1, 2, true),
            (2, 0, 0, false), (2, 1, 2, false));

        var comparison = machine.Compare(other);

        comparison.Equivalent.Should().BeFalse();
        int shortest = Enumerable.Range(1, 6).First(n => Words(n).Any(w => !machine.Run(w).Outputs.SequenceEqual(other.Run(w).Outputs)));
        comparison.Word.Should().HaveCount(shortest);
        machine.Run([.. comparison.Word]).Outputs.Should().NotEqual(other.Run([.. comparison.Word]).Outputs);
        machine.DistinguishingWord(0, 1)!.Value.ToArray().Should().Equal(1);
        machine.DistinguishingWord(1, 2).Should().BeNull();
    }

    [Theory]
    [InlineData(StateEncoding.Binary, FlipFlop.D)]
    [InlineData(StateEncoding.Gray, FlipFlop.T)]
    [InlineData(StateEncoding.OneHot, FlipFlop.Jk)]
    public void EquationsGiveTheNextStateAndOutput(StateEncoding encoding, FlipFlop flipFlop)
    {
        var door = StateMachine.Moore(Door.Closed,
            [(Door.Closed, false), (Door.Opening, true), (Door.Open, false), (Door.Closing, true)],
            (Door.Closed, Key.Push, Door.Opening), (Door.Closed, Key.Done, Door.Closed),
            (Door.Opening, Key.Push, Door.Closing), (Door.Opening, Key.Done, Door.Open),
            (Door.Open, Key.Push, Door.Closing), (Door.Open, Key.Done, Door.Open),
            (Door.Closing, Key.Push, Door.Opening), (Door.Closing, Key.Done, Door.Closed));

        var equations = door.Equations(encoding, flipFlop);

        foreach (var state in door.States)
        {
            foreach (var key in door.Inputs)
            {
                var values = equations.StateBits.Zip(equations.Code(state))
                    .Concat(equations.InputBits.Zip(equations.InputCode(key)))
                    .ToDictionary(p => p.First.Name, p => p.Second == '1');
                var next = string.Concat(equations.Bits.Select(b =>
                {
                    bool q = values[b.Bit.Name], input = b.Input.Evaluate(values);
                    bool result = flipFlop switch
                    {
                        FlipFlop.D => input,
                        FlipFlop.T => q ^ input,
                        _ => (input && !q) || (!b.K!.Evaluate(values) && q),
                    };
                    b.Next.Evaluate(values).Should().Be(result);
                    return result ? '1' : '0';
                }));
                next.Should().Be(equations.Code(door.Next(state, key)));
                string.Concat(equations.Outputs.Select(o => o.Evaluate(values) ? '1' : '0'))
                    .Should().Be(equations.OutputCode(door.Output(state)));
            }
        }

        equations.UnusedCodes.Length.Should().Be((1 << equations.Bits.Length) - 4);
    }

    [Fact]
    public void MisuseNamesTheStateAndInput()
    {
        var missing = () => StateMachine.Mealy(0, (0, 0, 0, false), (0, 1, 1, false), (1, 0, 0, false));
        missing.Should().Throw<ArgumentException>().WithMessage("*1*");
        var unknown = () => Pairs().Next(7, 0);
        unknown.Should().Throw<ArgumentException>().WithMessage("*7*");
    }

    [Fact]
    public void TheDiagramNamesTheStates() => Pairs().ToSvg(o => o is int i ? $"s{i}" : o.ToString()!).Should().Contain(">s2<").And.StartWith("<svg");
}
