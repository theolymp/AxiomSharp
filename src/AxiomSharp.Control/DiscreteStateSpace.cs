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
public sealed partial class DiscreteStateSpace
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

    /// <summary>The same with the times given with their unit, such as <c>100.Milliseconds()</c>.</summary>
    public DiscreteStateSpace(Matrix a, Matrix b, Matrix c, Matrix d, DurationValue sampleTime, bool isExact = true)
        : this(a, b, c, d, sampleTime.Seconds, isExact)
    {
    }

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
    /// <exception cref="NotSupportedException">The model has several inputs or outputs; give one input vector per instant then.</exception>
    public Rational[] Simulate(IReadOnlyList<Rational> x0, IReadOnlyList<Rational> input)
    {
        ArgumentNullException.ThrowIfNull(x0); ArgumentNullException.ThrowIfNull(input);
        if (Inputs != 1 || Outputs != 1)
        {
            throw new NotSupportedException("A scalar input sequence needs a single-input single-output model; give one input vector per instant.");
        }

        return [.. Simulate(x0, [.. input.Select(u => (IReadOnlyList<Rational>)[u])]).Select(y => y[0])];
    }

    /// <summary>
    /// Simulates a model with any number of inputs and outputs from the state <paramref name="x0"/>: <paramref name="inputs"/>[k] is the
    /// input vector $u_k$, the result [k] the output vector $y_k = C x_k + D u_k$, by $x_{k+1} = A x_k + B u_k$, exactly. For a lifted model
    /// (<see cref="Lift"/>) each vector is the stacked block of one slow period.
    /// </summary>
    /// <exception cref="ArgumentException">A vector has the wrong length or there are too many samples.</exception>
    public Rational[][] Simulate(IReadOnlyList<Rational> x0, IReadOnlyList<IReadOnlyList<Rational>> inputs)
    {
        ArgumentNullException.ThrowIfNull(x0); ArgumentNullException.ThrowIfNull(inputs);
        if (x0.Count != States)
        {
            throw new ArgumentException("The initial state needs one entry per state.", nameof(x0));
        }

        if (inputs.Count > DiscreteTransferFunction.MaxSamples)
        {
            throw new ArgumentException("Too many samples.", nameof(inputs));
        }

        if (inputs.Any(u => u is null || u.Count != Inputs))
        {
            throw new ArgumentException("Every input vector needs one entry per input.", nameof(inputs));
        }

        var a = RMat.From(A); var b = RMat.From(B); var c = RMat.From(C); var d = RMat.From(D);
        var x = new Rational[States, 1];
        for (int i = 0; i < States; i++)
        {
            x[i, 0] = x0[i];
        }

        var y = new Rational[inputs.Count][];
        var u = new Rational[Inputs, 1];
        for (int k = 0; k < y.Length; k++)
        {
            for (int j = 0; j < Inputs; j++)
            {
                u[j, 0] = inputs[k][j];
            }

            var v = RMat.Add(RMat.Mul(c, x), RMat.Mul(d, u));
            y[k] = [.. v.Cast<Rational>()];
            x = RMat.Add(RMat.Mul(a, x), RMat.Mul(b, u));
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
            Put(lb, ab[factor - 1 - k], 0, k * m);
            Put(lc, ca[k], k * p, 0);
            Put(ld, d, k * p, k * m);
            for (int l = 0; l < k; l++)
            {
                Put(ld, RMat.Mul(c, ab[k - l - 1]), k * p, l * m);
            }
        }

        Steps.Add($"Lifting over {factor} periods: A' = A^{factor}, inputs and outputs of one slow period stacked");
        return new DiscreteStateSpace(RMat.ToMatrix(power), RMat.ToMatrix(lb), RMat.ToMatrix(lc), RMat.ToMatrix(ld), SampleTime * factor, IsExact);
    }
}
