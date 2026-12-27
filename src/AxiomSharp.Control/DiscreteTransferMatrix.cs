using System.Collections.Immutable;
using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Core.Solving;
using AxiomSharp.LinearAlgebra;

namespace AxiomSharp.Control;

/// <summary>A matrix of discrete transfer functions $H(z)$ (outputs by inputs) with a common sample time, the discrete <see cref="TransferMatrix"/>.</summary>
public sealed partial class DiscreteTransferMatrix : IEquatable<DiscreteTransferMatrix>
{
    // the entries read as functions of z
    private readonly TransferMatrix _g;

    internal DiscreteTransferMatrix(TransferMatrix g, Rational sampleTime) => (_g, SampleTime) = (g, sampleTime);

    /// <summary>The sample time $T_s$.</summary>
    public Rational SampleTime { get; }

    /// <summary>The number of outputs.</summary>
    public int Rows => _g.Rows;

    /// <summary>The number of inputs.</summary>
    public int Columns => _g.Columns;

    /// <summary>The transfer function from input <paramref name="input"/> to output <paramref name="output"/>.</summary>
    public DiscreteTransferFunction this[int output, int input]
        => new(_g[output, input].Numerator, _g[output, input].Denominator, SampleTime);

    /// <summary>The matrix of expressions in <paramref name="z"/>.</summary>
    public Matrix ToMatrix(VariableExpression z) => _g.ToMatrix(z);

    /// <summary>The numeric matrix $H(z_0)$ at a rational point that is no pole of any entry; $H(1)$ is the DC gain.</summary>
    public Rational[,] Evaluate(Rational z0) => _g.Evaluate(z0);

    /// <summary>Whether every pole of every entry lies strictly inside the unit circle (exact, Jury).</summary>
    public bool IsStable
    {
        get
        {
            for (int i = 0; i < Rows; i++)
            {
                for (int j = 0; j < Columns; j++)
                {
                    if (!this[i, j].IsStable)
                    {
                        return false;
                    }
                }
            }

            return true;
        }
    }

    /// <summary>A minimal state-space realization, exact; see <see cref="TransferMatrix.ToStateSpace"/>.</summary>
    /// <exception cref="ArgumentException">An entry is improper, or the companion blocks need more than 32 states.</exception>
    /// <exception cref="NotSupportedException">The matrix is constant (a model without states).</exception>
    public DiscreteStateSpace ToStateSpace()
    {
        var m = _g.ToStateSpace();
        return new(m.A, m.B, m.C, m.D, SampleTime);
    }

    /// <summary>The finite poles with their multiplicities, from the Smith–McMillan form (at most 16 inputs and outputs).</summary>
    public ImmutableArray<PolynomialRoot> Poles => _g.Poles;

    /// <summary>The finite transmission zeros with their multiplicities, from the Smith–McMillan form (at most 16 inputs and outputs).</summary>
    public ImmutableArray<PolynomialRoot> TransmissionZeros => _g.TransmissionZeros;

    /// <summary>
    /// The closed loop $(I + HF)^{-1}H$ ($(I - HF)^{-1}H$ for positive feedback) with the feedback path <paramref name="feedback"/> $F$, or unity
    /// feedback without it; see <see cref="TransferMatrix.Feedback"/>.
    /// </summary>
    /// <exception cref="ArgumentException">The sizes or sample times do not fit.</exception>
    /// <exception cref="InvalidOperationException">The loop has no solution.</exception>
    public DiscreteTransferMatrix Feedback(DiscreteTransferMatrix? feedback = null, bool positive = false)
    {
        if (feedback is not null && feedback.SampleTime != SampleTime)
        {
            throw new ArgumentException("Both blocks must have the same sample time.", nameof(feedback));
        }

        return new DiscreteTransferMatrix(_g.Feedback(feedback?._g, positive), SampleTime);
    }

    /// <summary><see cref="TransferMatrix.AdditiveDecomposition"/> with the unit circle: all poles of the first part lie inside it.</summary>
    /// <exception cref="InvalidOperationException">An entry is improper.</exception>
    public (DiscreteTransferMatrix Stable, DiscreteTransferMatrix NotStable) AdditiveDecomposition()
    {
        var (stable, rest) = _g.AdditiveDecompositionBy(Schur);
        return (new(stable, SampleTime), new(rest, SampleTime));
    }

    /// <summary>
    /// The common-denominator Routh approximation of <see cref="TransferMatrix.ReduceOrder"/> through $z = (1+s)/(1-s)$. A stable matrix
    /// stays stable; poles on or outside the unit circle are split off, kept exactly and counted in <paramref name="order"/>.
    /// </summary>
    /// <exception cref="InvalidOperationException">An entry is improper, or <paramref name="order"/> does not exceed the degree of the kept part.</exception>
    public DiscreteTransferMatrix ReduceOrder(int order)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(order, 1);
        var (good, rest) = _g.AdditiveDecompositionBy(Schur);
        Polynomial<Rational> d = TransferMatrix.Common(good), kept = TransferMatrix.Common(rest);
        if (order >= d.Degree + kept.Degree)
        {
            return this;
        }

        if (order <= kept.Degree)
        {
            throw new InvalidOperationException(
                $"The part that is not stable has a denominator of degree {kept.Degree} and is kept, so the order must be larger than that.");
        }

        var entries = new TransferFunction[Rows, Columns];
        for (int i = 0; i < Rows; i++)
        {
            for (int j = 0; j < Columns; j++)
            {
                entries[i, j] = new DiscreteTransferFunction(good[i, j].Numerator, good[i, j].Denominator, SampleTime).ToHalfPlane();
            }
        }

        var half = TransferMatrix.Of(entries);
        var reduced = TransferMatrix.Approximate(half, TransferMatrix.Common(half), order - kept.Degree);
        var u = Polynomial.Of(-Rational.One, Rational.One);
        var v = Polynomial.Of(Rational.One, Rational.One);
        var back = new TransferFunction[Rows, Columns];
        for (int i = 0; i < Rows; i++)
        {
            for (int j = 0; j < Columns; j++)
            {
                var g = reduced[i, j];
                int n = g.Order;
                back[i, j] = new TransferFunction(
                    TransferFunction.SubstituteFraction(g.Numerator, n, u, v), TransferFunction.SubstituteFraction(g.Denominator, n, u, v)) + rest[i, j];
            }
        }

        return new(TransferMatrix.Of(back), SampleTime);
    }

    private bool Schur(Polynomial<Rational> f) => new DiscreteTransferFunction(Polynomial.Of(Rational.One), f, SampleTime).IsStable;

    /// <inheritdoc />
    public bool Equals(DiscreteTransferMatrix? other) => other is not null && SampleTime == other.SampleTime && _g == other._g;

    /// <inheritdoc />
    public override bool Equals(object? obj) => Equals(obj as DiscreteTransferMatrix);

    /// <inheritdoc />
    public override int GetHashCode() => HashCode.Combine(_g, SampleTime);

    /// <summary>Equality of sample time, size and entries.</summary>
    public static bool operator ==(DiscreteTransferMatrix? a, DiscreteTransferMatrix? b) => a is null ? b is null : a.Equals(b);

    /// <summary>Negation of <c>==</c>.</summary>
    public static bool operator !=(DiscreteTransferMatrix? a, DiscreteTransferMatrix? b) => !(a == b);

    /// <inheritdoc />
    public override string ToString() => _g.ToString();
}
