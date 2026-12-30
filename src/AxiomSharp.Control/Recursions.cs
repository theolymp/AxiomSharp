using System.Numerics;
using AxiomSharp.Core.Compilation;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.SignalProcessing;

namespace AxiomSharp.Control;

/// <summary>Real-time recursions of discrete-time models.</summary>
public static class ModelRecursions
{
    /// <summary>
    /// The transfer function $G(z)$ as a compiled recursion in transposed direct form II, zero initial state; the exact
    /// coefficients are rounded once to <typeparamref name="T"/>. $G$ must be proper.
    /// </summary>
    public static CompiledRecursion<T> ToRecursion<T>(this DiscreteTransferFunction transferFunction, NumericCompileOptions? options = null)
        where T : INumber<T>
    {
        ArgumentNullException.ThrowIfNull(transferFunction);
        if (!transferFunction.IsProper)
        {
            throw new ArgumentException("An improper transfer function needs future inputs and has no recursion.", nameof(transferFunction));
        }

        // descending powers of z become ascending powers of z^-1
        int order = transferFunction.Denominator.Degree;
        Rational[] b = [.. Enumerable.Range(0, order + 1).Select(i => transferFunction.Numerator[order - i])];
        Rational[] a = [.. Enumerable.Range(0, order + 1).Select(i => transferFunction.Denominator[order - i])];
        return DigitalFilter.Of(b, a).ToRecursion<T>(options);
    }

    /// <summary>
    /// The model $x_{n+1} = A x_n + B u_n$, $y_n = C x_n + D u_n$ as a compiled recursion with one input per column of $B$
    /// and one output per row of $C$; the exact matrix entries are rounded once to <typeparamref name="T"/>.
    /// </summary>
    /// <param name="model">The discrete-time model.</param>
    /// <param name="initialState">The state $x_0$; zero when omitted.</param>
    /// <param name="options">The compile options.</param>
    public static CompiledRecursion<T> ToRecursion<T>(this DiscreteStateSpace model, IReadOnlyList<Rational>? initialState = null,
        NumericCompileOptions? options = null)
        where T : INumber<T>
    {
        ArgumentNullException.ThrowIfNull(model);
        if (initialState is not null && initialState.Count != model.States)
        {
            throw new ArgumentException("The initial state needs one entry per state.", nameof(initialState));
        }

        Expression[] x = Variables("x", model.States);
        Expression[] u = Variables("u", model.Inputs);
        var states = x.Select((s, i) => (State: s, Next: Row(model.A, model.B, i))).ToList();
        var outputs = Enumerable.Range(0, model.Outputs).Select(i => Row(model.C, model.D, i)).ToList();
        var initial = initialState?.Select((value, i) => new Binding($"x{i + 1}", value)).ToList();
        return CompiledRecursion.Create<T>(u, states, outputs, initial: initial, options: options);

        static Expression[] Variables(string name, int count) =>
            [.. Enumerable.Range(1, count).Select(i => (Expression)Expression.Variable($"{name}{i}"))];

        Expression Row(LinearAlgebra.Matrix state, LinearAlgebra.Matrix input, int row)
        {
            Expression sum = 0;
            for (int j = 0; j < x.Length; j++)
            {
                sum += state[row, j] * x[j];
            }

            for (int j = 0; j < u.Length; j++)
            {
                sum += input[row, j] * u[j];
            }

            return sum;
        }
    }
}
