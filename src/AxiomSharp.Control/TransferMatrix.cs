using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.LinearAlgebra;

namespace AxiomSharp.Control;

/// <summary>A matrix of transfer functions $G(s)$ ($p$ outputs by $m$ inputs) of a multi-input multi-output model.</summary>
public sealed class TransferMatrix
{
    private readonly TransferFunction[,] _g;

    internal TransferMatrix(TransferFunction[,] entries) => _g = entries;

    /// <summary>The number of outputs $p$.</summary>
    public int Rows => _g.GetLength(0);

    /// <summary>The number of inputs $m$.</summary>
    public int Columns => _g.GetLength(1);

    /// <summary>The transfer function from input <paramref name="input"/> to output <paramref name="output"/>.</summary>
    public TransferFunction this[int output, int input] => _g[output, input];

    /// <summary>The matrix of expressions in <paramref name="s"/>.</summary>
    public Matrix ToMatrix(VariableExpression s)
    {
        var e = new Expression[Rows, Columns];
        for (int i = 0; i < Rows; i++)
            for (int j = 0; j < Columns; j++) e[i, j] = _g[i, j].ToExpression(s);
        return new Matrix(e);
    }

    /// <summary>The numeric matrix $G(s_0)$ at a rational point that is no pole of any entry.</summary>
    public Rational[,] Evaluate(Rational s0)
    {
        var r = new Rational[Rows, Columns];
        for (int i = 0; i < Rows; i++)
            for (int j = 0; j < Columns; j++) r[i, j] = _g[i, j].Evaluate(s0);
        return r;
    }

    /// <inheritdoc />
    public override string ToString()
        => string.Join("; ", Enumerable.Range(0, Rows).Select(i => string.Join(", ", Enumerable.Range(0, Columns).Select(j => _g[i, j].ToString()))));
}
