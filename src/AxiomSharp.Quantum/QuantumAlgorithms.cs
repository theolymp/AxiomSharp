using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Quantum;

/// <summary>
/// Small quantum algorithms, simulated exactly on the state vector. All results are exact rationals or exact states.
/// </summary>
public static partial class QuantumAlgorithms
{
    /// <summary>Uniform superposition $H^{\otimes n}|0\ldots0\rangle$.</summary>
    public static QuantumState UniformSuperposition(int numQubits)
    {
        var s = QuantumState.Zero(numQubits);
        for (var q = 0; q < numQubits; q++)
        {
            s = s.Apply(QuantumGate.H, q);
        }

        return s;
    }

    private static QuantumState PhaseOracle(QuantumState s, Func<int, bool> f)
    {
        var a = s.Amplitudes.Select((x, i) => f(i) ? -x : x);
        return new QuantumState(a);
    }

    /// <summary>
    /// Deutsch–Jozsa: for $f:\{0,1\}^n\to\{0,1\}$ promised constant or balanced, simulates
    /// $H^{\otimes n}\,O_f\,H^{\otimes n}|0\rangle$ with the phase oracle $O_f|x\rangle = (-1)^{f(x)}|x\rangle$.
    /// The amplitude of $|0\ldots0\rangle$ is $\frac1{2^n}\sum_x(-1)^{f(x)}$, i.e. $\pm1$ (constant) or $0$ (balanced).
    /// </summary>
    /// <returns>Whether $f$ is constant, and the exact probability of measuring $|0\ldots0\rangle$ (1 or 0).</returns>
    /// <exception cref="ArgumentException"><paramref name="f"/> violates the promise.</exception>
    public static (bool IsConstant, Rational ProbabilityAllZero) DeutschJozsa(Func<int, bool> f, int numBits)
    {
        var ones = Enumerable.Range(0, 1 << numBits).Count(f);
        if (ones != 0 && ones != 1 << numBits && ones != 1 << (numBits - 1))
        {
            throw new ArgumentException("f must be constant or balanced.");
        }

        var s = PhaseOracle(UniformSuperposition(numBits), f);
        for (var q = 0; q < numBits; q++)
        {
            s = s.Apply(QuantumGate.H, q);
        }

        var p = s.Probability(0);
        Steps.Add($"Probability of |0...0> after the interference is {p}");
        return (p.IsOne, p);
    }

    /// <summary>
    /// Bernstein–Vazirani: finds the hidden string $s$ of $f(x) = s\cdot x \bmod 2$ with one oracle call; the final state is exactly $|s\rangle$.
    /// </summary>
    public static int BernsteinVazirani(int secret, int numBits)
    {
        if (secret < 0 || secret >= 1 << numBits)
        {
            throw new ArgumentOutOfRangeException(nameof(secret));
        }

        var s = PhaseOracle(UniformSuperposition(numBits), x => (System.Numerics.BitOperations.PopCount((uint)(x & secret)) & 1) == 1);
        for (var q = 0; q < numBits; q++)
        {
            s = s.Apply(QuantumGate.H, q);
        }

        for (var i = 0; i < s.Dimension; i++)
        {
            if (s.Probability(i).IsOne)
            {
                return i;
            }
        }

        throw new InvalidOperationException("Unexpected: the final state is not a basis state.");
    }

    /// <summary>Optimal number of Grover iterations $\lfloor \tfrac\pi4\sqrt{N/M}\rfloor$ for $M$ marked items among $N = 2^n$.</summary>
    public static int GroverIterations(int numQubits, int marked)
        => (int)Math.Floor(Math.PI / 4 * Math.Sqrt((double)(1 << numQubits) / marked));

    /// <summary>
    /// Grover search: starts in the uniform superposition and applies <paramref name="iterations"/> times the oracle
    /// $|x\rangle \mapsto (-1)^{f(x)}|x\rangle$ followed by the diffusion $2|s\rangle\langle s| - I$ ($a_i \mapsto 2\bar a - a_i$, $\bar a$ = mean amplitude).
    /// For $N = 4$ and one marked item a single iteration yields the marked state with probability exactly 1.
    /// </summary>
    public static QuantumState Grover(Func<int, bool> marked, int numQubits, int? iterations = null)
    {
        var count = Enumerable.Range(0, 1 << numQubits).Count(marked);
        if (count == 0)
        {
            throw new ArgumentException("No marked element.");
        }

        var k = iterations ?? GroverIterations(numQubits, count);
        var s = UniformSuperposition(numQubits);
        var n = new Rational(s.Dimension);
        for (var it = 0; it < k; it++)
        {
            s = PhaseOracle(s, marked);
            var mean = s.Amplitudes.Aggregate(CyclotomicNumber.Zero, (acc, x) => acc + x) * CyclotomicNumber.Of(Rational.One / n);
            s = new QuantumState(s.Amplitudes.Select(x => 2 * mean - x));
            Steps.Add($"Grover iteration {it + 1} done");
        }
        return s;
    }

    /// <summary>
    /// Quantum phase estimation: for an eigenstate $|\psi\rangle$ of $U$ with $U|\psi\rangle = e^{2\pi i\varphi}|\psi\rangle$ and $t$
    /// counting qubits, $H^{\otimes t}$ on $|0\rangle^{\otimes t}$, the controlled powers $U^{2^{t-1-k}}$ (counting qubit $k$, qubit $0$ most
    /// significant) and the inverse QFT give the counting register
    /// $$ \frac1{2^t}\sum_{x}\sum_{y=0}^{2^t-1} e^{2\pi i y(\varphi - x/2^t)}\,|x\rangle . $$
    /// If $2^t\varphi$ is an integer the outcome $x = 2^t\varphi$ has probability exactly $1$. Simulated exactly on the state vector.
    /// </summary>
    /// <param name="unitary">The unitary $U$.</param>
    /// <param name="eigenstate">The target register state (an eigenstate of $U$ for the textbook guarantee; any state is allowed).</param>
    /// <param name="countingQubits">Number $t$ of counting qubits.</param>
    /// <returns>The final state ($t$ counting qubits first) and the exact probability of each counting outcome $x$.</returns>
    public static (QuantumState State, CyclotomicNumber[] OutcomeProbabilities) PhaseEstimation(QuantumGate unitary, QuantumState eigenstate, int countingQubits)
    {
        if (countingQubits < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(countingQubits));
        }

        if (eigenstate.NumQubits != unitary.NumQubits)
        {
            throw new ArgumentException("The eigenstate must have as many qubits as the unitary.");
        }

        int t = countingQubits, m = unitary.NumQubits;
        var s = UniformSuperposition(t).TensorProduct(eigenstate);
        var target = Enumerable.Range(t, m).ToArray();
        var power = unitary;                                  // U^(2^(t-1-k)) for k = t-1 down to 0
        for (var k = t - 1; k >= 0; k--)
        {
            s = s.Apply(power.Controlled(), [k, .. target]);
            Steps.Add($"Controlled U^(2^{t - 1 - k}) with control qubit {k}");
            if (k > 0)
            {
                power = QuantumGate.Compose(power, power);
            }
        }
        s = s.Apply(QuantumGate.Qft(t).Adjoint(), Enumerable.Range(0, t).ToArray());
        Steps.Add("Inverse QFT on the counting register");
        var probabilities = new CyclotomicNumber[1 << t];
        Array.Fill(probabilities, CyclotomicNumber.Zero);
        for (var i = 0; i < s.Dimension; i++)
        {
            probabilities[i >> m] += s[i].AbsSquared;
        }

        return (s, probabilities);
    }
}
