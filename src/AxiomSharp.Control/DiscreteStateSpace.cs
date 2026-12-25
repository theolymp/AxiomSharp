using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Core.Expressions;
using AxiomSharp.LinearAlgebra;
using AxiomSharp.SignalProcessing;

namespace AxiomSharp.Control;

/// <summary>
/// A discrete-time linear state-space model $x_{k+1} = A x_k + B u_k$, $y_k = C x_k + D u_k$ with sample time $T_s$.
/// </summary>
/// <remarks>The matrices are exact; <see cref="IsExact"/> is <c>false</c> when they are rational approximations of a matrix exponential.</remarks>
public sealed class DiscreteStateSpace
{
    private readonly StateSpace _model;

    /// <summary>The state matrix $A$.</summary>
    public Matrix A => _model.A;

    /// <summary>The input matrix $B$.</summary>
    public Matrix B => _model.B;

    /// <summary>The output matrix $C$.</summary>
    public Matrix C => _model.C;

    /// <summary>The feed-through matrix $D$.</summary>
    public Matrix D => _model.D;

    /// <summary>The sample time $T_s > 0$.</summary>
    public Rational SampleTime { get; }

    /// <summary>Whether the matrices are exact (a zero-order hold of a nilpotent $A$, or a Tustin transform) rather than a rational approximation.</summary>
    public bool IsExact { get; }

    /// <summary>Creates the model; the shapes follow <see cref="StateSpace"/>.</summary>
    public DiscreteStateSpace(Matrix a, Matrix b, Matrix c, Matrix d, Rational sampleTime, bool isExact = true)
    {
        if (!(sampleTime > Rational.Zero))
        {
            throw new ArgumentException("The sample time must be positive.", nameof(sampleTime));
        }

        _model = new StateSpace(a, b, c, d);
        SampleTime = sampleTime;
        IsExact = isExact;
    }

    /// <summary>The number of states.</summary>
    public int States => _model.States;

    /// <summary>The number of inputs.</summary>
    public int Inputs => _model.Inputs;

    /// <summary>The number of outputs.</summary>
    public int Outputs => _model.Outputs;

    /// <summary>Whether $[B\ AB\ \dots\ A^{n-1}B]$ has rank $n$.</summary>
    public bool IsControllable => _model.IsControllable;

    /// <summary>Whether $[C;\ CA;\ \dots;\ CA^{n-1}]$ has rank $n$.</summary>
    public bool IsObservable => _model.IsObservable;

    /// <summary>The characteristic polynomial $\det(zI - A)$.</summary>
    public Polynomial<Rational> CharacteristicPolynomial => _model.CharacteristicPolynomial;

    /// <summary>The Jury test of the characteristic polynomial.</summary>
    public JuryResult Jury() => SignalProcessing.Jury.Analyze(CharacteristicPolynomial);

    /// <summary>Whether all eigenvalues of $A$ lie strictly inside the unit circle (exact, Jury).</summary>
    public bool IsStable => States == 0 || Jury().IsStable;

    /// <summary>The transfer function $H(z) = C(zI - A)^{-1}B + D$ of a single-input single-output model.</summary>
    public DiscreteTransferFunction ToTransferFunction()
    {
        var g = _model.ToTransferFunction();
        return new DiscreteTransferFunction(g.Numerator, g.Denominator, SampleTime);
    }

    /// <summary>The DC gain $C(I-A)^{-1}B + D$ of a single-input single-output model, or <c>null</c> when $1$ is an eigenvalue.</summary>
    public Rational? DcGain => ToTransferFunction().DcGain;

    /// <summary>
    /// Simulates a single-input single-output model from the state <paramref name="x0"/> over the input samples: returns the outputs
    /// $y_k = C x_k + D u_k$ by the recursion $x_{k+1} = A x_k + B u_k$.
    /// </summary>
    public Rational[] Simulate(IReadOnlyList<Rational> x0, IReadOnlyList<Rational> input)
    {
        ArgumentNullException.ThrowIfNull(x0); ArgumentNullException.ThrowIfNull(input);
        if (Inputs != 1 || Outputs != 1)
        {
            throw new NotSupportedException("Only single-input single-output models are simulated.");
        }

        if (x0.Count != States)
        {
            throw new ArgumentException("The initial state needs one entry per state.", nameof(x0));
        }

        if (input.Count > DiscreteTransferFunction.MaxSamples)
        {
            throw new ArgumentException("Too many samples.", nameof(input));
        }

        RMat.CheckSize(States, nameof(x0));
        var a = RMat.From(A); var b = RMat.From(B); var c = RMat.From(C); var d = RMat.From(D)[0, 0];
        int n = States;
        var x = x0.ToArray();
        var y = new Rational[input.Count];
        for (int k = 0; k < y.Length; k++)
        {
            Rational v = d * input[k];
            for (int i = 0; i < n; i++)
            {
                v += c[0, i] * x[i];
            }

            y[k] = v;
            var next = new Rational[n];
            for (int i = 0; i < n; i++)
            {
                Rational s = b[i, 0] * input[k];
                for (int j = 0; j < n; j++)
                {
                    s += a[i, j] * x[j];
                }

                next[i] = s;
            }
            x = next;
        }
        return y;
    }

    /// <summary>The unit step response of a single-input single-output model from the zero state, by recursion.</summary>
    public Rational[] StepResponse(int samples)
    {
        if (samples < 0 || samples > DiscreteTransferFunction.MaxSamples)
        {
            throw new ArgumentOutOfRangeException(nameof(samples));
        }

        return Simulate([.. Enumerable.Repeat(Rational.Zero, States)], [.. Enumerable.Repeat(Rational.One, samples)]);
    }

    /// <summary>The largest factor of <see cref="Resample"/>.</summary>
    public const int MaxResampleFactor = 1000;

    /// <summary>
    /// The exact model at the sample time $N T_s$ for an input held over $N$ fast periods, read at the slow instants $k = jN$:
    /// $A' = A^N$, $B' = \sum_{i=0}^{N-1} A^i B$, $C' = C$, $D' = D$. With it a loop whose controller runs $N$ times slower than the model
    /// is analysed at the slow rate. Behaviour between the slow instants is not seen.
    /// </summary>
    /// <param name="factor">The ratio $N$, from 1 to <see cref="MaxResampleFactor"/>.</param>
    /// <exception cref="ArgumentOutOfRangeException">The factor is out of range.</exception>
    public DiscreteStateSpace Resample(int factor)
    {
        if (factor < 1 || factor > MaxResampleFactor)
        {
            throw new ArgumentOutOfRangeException(nameof(factor), $"The factor must be between 1 and {MaxResampleFactor}.");
        }

        var a = RMat.From(A);
        var term = RMat.From(B);
        var b = term;
        var power = a;
        for (int i = 1; i < factor; i++)
        {
            term = RMat.Mul(a, term);
            b = RMat.Add(b, term);
            power = RMat.Mul(a, power);
        }

        Steps.Add($"Input held over {factor} periods: A' = A^{factor}, B' = sum A^i B");
        return new DiscreteStateSpace(RMat.ToMatrix(power), RMat.ToMatrix(b), C, D, SampleTime * factor, IsExact);
    }

    /// <summary>
    /// The lifted model at the sample time $N T_s$ for an input that changes every $T_s$: the input and output of one slow period are stacked,
    /// $\bar u_j = (u_{jN}, \dots, u_{jN+N-1})$ and $\bar y_j$ likewise, and $x_{(j+1)N} = A^N x_{jN} + \bar B \bar u_j$,
    /// $\bar y_j = \bar C x_{jN} + \bar D \bar u_j$ with $\bar B = [A^{N-1}B \dots AB\ B]$, $\bar C = [C;\ CA;\ \dots;\ CA^{N-1}]$ and the block
    /// lower triangular $\bar D$ with $D$ on the diagonal and $C A^{i-l-1} B$ in block $(i, l)$, $i > l$.
    /// </summary>
    /// <param name="factor">The ratio $N \ge 1$; $N$ times the number of inputs and of outputs is at most 16.</param>
    /// <exception cref="ArgumentOutOfRangeException">The factor is out of range.</exception>
    public DiscreteStateSpace Lift(int factor)
    {
        int m = Inputs, p = Outputs, n = States;
        if (factor < 1 || factor > 16 / Math.Max(m, p))
        {
            throw new ArgumentOutOfRangeException(nameof(factor), "The factor times the number of inputs and outputs must be between 1 and 16.");
        }

        var a = RMat.From(A); var b = RMat.From(B); var c = RMat.From(C); var d = RMat.From(D);
        var ab = new Rational[factor][,];   // A^i B
        var ca = new Rational[factor][,];   // C A^i
        var power = a;
        ab[0] = b;
        ca[0] = c;
        for (int i = 1; i < factor; i++)
        {
            ab[i] = RMat.Mul(a, ab[i - 1]);
            ca[i] = RMat.Mul(ca[i - 1], a);
            power = RMat.Mul(a, power);
        }

        var lb = new Rational[n, factor * m];
        var lc = new Rational[factor * p, n];
        var ld = new Rational[factor * p, factor * m];
        for (int k = 0; k < factor; k++)
        {
            Place(lb, ab[factor - 1 - k], 0, k * m);
            Place(lc, ca[k], k * p, 0);
            Place(ld, d, k * p, k * m);
            for (int l = 0; l < k; l++)
            {
                Place(ld, RMat.Mul(c, ab[k - l - 1]), k * p, l * m);
            }
        }

        Steps.Add($"Lifting over {factor} periods: A' = A^{factor}, inputs and outputs of one slow period stacked");
        return new DiscreteStateSpace(RMat.ToMatrix(power), RMat.ToMatrix(lb), RMat.ToMatrix(lc), RMat.ToMatrix(ld), SampleTime * factor, IsExact);

        static void Place(Rational[,] target, Rational[,] block, int row, int column)
        {
            for (int i = 0; i < block.GetLength(0); i++)
            {
                for (int j = 0; j < block.GetLength(1); j++)
                {
                    target[row + i, column + j] = block[i, j];
                }
            }
        }
    }
}
