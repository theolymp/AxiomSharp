using System.Numerics;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Quantum;

namespace AxiomSharp.Quantum.Tests;

public class StabilizerTests
{
    [Fact]
    public void StabilizerAgreesWithTheStateVector()
    {
        var random = new Random(11);
        for (var trial = 0; trial < 150; trial++)
        {
            var n = 1 + trial % 5;
            var circuit = new QuantumCircuit(n);
            for (var g = 0; g < 25; g++)
            {
                var q = random.Next(n);
                var r = n == 1 ? q : (q + 1 + random.Next(n - 1)) % n;
                switch (random.Next(n == 1 ? 6 : 9))
                {
                    case 0: circuit.H(q); break;
                    case 1: circuit.S(q); break;
                    case 2: circuit.Add(QuantumGate.S.Adjoint(), q); break;
                    case 3: circuit.X(q); break;
                    case 4: circuit.Y(q); break;
                    case 5: circuit.Z(q); break;
                    case 6: circuit.Cnot(q, r); break;
                    case 7: circuit.Cz(q, r); break;
                    default: circuit.Swap(q, r); break;
                }
            }

            var vector = circuit.Run();
            var tableau = new StabilizerState(n).Apply(circuit);
            for (var i = 0; i < 1 << n; i++)
            {
                var bits = Convert.ToString(i, 2).PadLeft(n, '0');
                Assert.Equal(vector.ExactProbability(i), CyclotomicNumber.Of(tableau.Probability(bits)));
            }

            // Every stabilizer fixes the state vector.
            foreach (var s in tableau.Stabilizers)
            {
                var image = vector;
                for (var q = 0; q < n; q++)
                {
                    if (s[q] != 'I') { image = image.Apply(s[q] == 'X' ? QuantumGate.X : s[q] == 'Y' ? QuantumGate.Y : QuantumGate.Z, q); }
                }

                for (var i = 0; i < 1 << n; i++) { Assert.Equal(vector[i], s.IsNegative ? -image[i] : image[i]); }
            }
        }

        var t = new QuantumCircuit(1).T(0);
        Assert.Throws<NotSupportedException>(() => new StabilizerState(1).Apply(t));
    }

    [Fact]
    public void LargeGhzState()
    {
        var state = new StabilizerState(200).H(0);
        for (var q = 1; q < 200; q++) { state.Cnot(q - 1, q); }
        Assert.Equal(new Rational(1, 2), state.Probability(new string('1', 200)));
        Assert.Equal(Rational.Zero, state.Probability("1" + new string('0', 199)));
        var bit = state.Measure(0, new Random(1));
        Assert.Equal(Rational.One, state.ProbabilityOfQubit(199, bit));
    }

    [Fact]
    public void CodesCorrectSingleErrors()
    {
        foreach (var code in new[] { StabilizerCode.BitFlip3, StabilizerCode.Perfect5, StabilizerCode.Steane7 })
        {
            Assert.All(code.Generators, g => Assert.All(code.Generators, h => Assert.True(g.CommutesWith(h))));
            Assert.All(code.Generators, g => Assert.True(g.CommutesWith(code.LogicalX) && g.CommutesWith(code.LogicalZ)));
            Assert.False(code.LogicalX.CommutesWith(code.LogicalZ));
            var errors = code == StabilizerCode.BitFlip3 ? "X" : "XYZ";
            for (var logical = 0; logical <= 1; logical++)
            {
                foreach (var pauli in errors)
                {
                    for (var q = 0; q < code.NumQubits; q++)
                    {
                        var error = PauliString.On(code.NumQubits, q, pauli);
                        var state = code.Encode(logical).Apply(error);
                        var syndrome = code.MeasureSyndrome(state);
                        Assert.Equal(code.Syndrome(error), syndrome);
                        state.Apply(code.Correction(syndrome)!);
                        Assert.Equal(logical == 0 ? 1 : -1, state.Expectation(code.LogicalZ));
                        Assert.All(code.Generators, g => Assert.Equal(1, state.Expectation(g)));
                    }
                }
            }
        }
    }

    [Fact]
    public void PauliTextAllowsOneSign()
    {
        Assert.False(PauliString.Parse("+X").IsNegative);
        Assert.True(PauliString.Parse("-X").IsNegative);
        foreach (var text in new[] { "+-X", "--X", "++X", "-+X", "iX", "-iX", "-", "" })
        {
            Assert.ThrowsAny<ArgumentException>(() => PauliString.Parse(text));
        }
    }

    [Fact]
    public void SyndromeOfAStateOutsideTheCodeIsSampledAndProjected()
    {
        // |000000...> is not a code state of the Steane code: the X-type generators have random outcomes.
        var code = StabilizerCode.Steane7;
        var seen = new HashSet<string>();
        for (var seed = 0; seed < 64; seed++)
        {
            var state = new StabilizerState(7);
            var syndrome = code.MeasureSyndrome(state, new Random(seed));
            seen.Add(syndrome);
            Assert.EndsWith("000", syndrome);
            for (var i = 0; i < code.Generators.Count; i++)
            {
                Assert.Equal(syndrome[i] == '0' ? 1 : -1, state.Expectation(code.Generators[i]));
            }
        }

        Assert.True(seen.Count > 4);
    }
}
