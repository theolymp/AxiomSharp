using System.Collections.Immutable;
using System.Runtime.InteropServices;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.LinearAlgebra;

namespace AxiomSharp.Control;

/// <summary>A matrix of transfer functions $G(s)$ ($p$ outputs by $m$ inputs) of a multi-input multi-output model.</summary>
public sealed partial class TransferMatrix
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
        {
            for (int j = 0; j < Columns; j++)
            {
                e[i, j] = _g[i, j].ToExpression(s);
            }
        }

        return new Matrix(e);
    }

    /// <summary>
    /// The Smith-McMillan form of $G(s)$: with the least common denominator $d$ and the Smith form of the polynomial matrix $dG$ with
    /// invariant factors $\lambda_i$, the diagonal entries are $\lambda_i/d = \varepsilon_i/\psi_i$ in lowest terms. It gives the finite poles and
    /// transmission zeros of the matrix with their multiplicities, exactly over $\mathbb{Q}$.
    /// </summary>
    /// <exception cref="NotSupportedException">The matrix is larger than 16 by 16.</exception>
    public SmithMcMillanForm SmithMcMillan() => SmithMcMillanForm.Of(this);

    /// <summary>The numeric matrix $G(s_0)$ at a rational point that is no pole of any entry.</summary>
    public Rational[,] Evaluate(Rational s0)
    {
        var r = new Rational[Rows, Columns];
        for (int i = 0; i < Rows; i++)
        {
            for (int j = 0; j < Columns; j++)
            {
                r[i, j] = _g[i, j].Evaluate(s0);
            }
        }

        return r;
    }

    /// <summary>The same with $\omega$ given with its unit, such as <c>10.RadiansPerSecond()</c>.</summary>
    public double[] SingularValuesAt(AngularFrequency<double> omega) =>
        SingularValuesAt(omega.AsBaseUnit());

    /// <summary>The value at a frequency in Hz, $\omega = 2\pi f$.</summary>
    public double[] SingularValuesAt(Frequency<double> frequency) =>
        SingularValuesAt(2 * Math.PI * frequency.AsBaseUnit());

    /// <summary>
    /// The singular values $\sigma_1 \ge \dots \ge \sigma_{\min(p,m)}$ of $G(j\omega)$, the gains of the model in its strongest and weakest
    /// directions. Computed in doubles: $G(j\omega)$ is embedded as the real $2p \times 2m$ matrix $\begin{bmatrix} \operatorname{Re} G &amp; -\operatorname{Im} G \\ \operatorname{Im} G &amp; \operatorname{Re} G \end{bmatrix}$,
    /// whose singular values are those of $G$ each listed twice; one-sided Jacobi rotations give them.
    /// </summary>
    /// <param name="omega">The angular frequency, finite and non-negative; at most 16 inputs and 16 outputs.</param>
    /// <exception cref="ArgumentOutOfRangeException">The frequency is negative or not finite.</exception>
    /// <exception cref="NotSupportedException">An entry has a pole at this frequency or the matrix is larger than 16 by 16.</exception>
    public double[] SingularValuesAt(double omega)
    {
        if (!double.IsFinite(omega) || omega < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(omega), "The angular frequency must be finite and non-negative.");
        }

        if (Rows > DMat.Limit || Columns > DMat.Limit)
        {
            throw new NotSupportedException($"At most {DMat.Limit} outputs and inputs are supported.");
        }

        int p = Rows, m = Columns;
        var embedded = new double[2 * p, 2 * m];
        for (int i = 0; i < p; i++)
        {
            for (int j = 0; j < m; j++)
            {
                var g = _g[i, j].ResponseAt(omega);
                if (double.IsNaN(g.Real) || double.IsInfinity(g.Real) || double.IsNaN(g.Imaginary) || double.IsInfinity(g.Imaginary))
                {
                    throw new NotSupportedException($"Entry ({i}, {j}) has a pole at omega = {omega}.");
                }

                embedded[i, j] = g.Real;
                embedded[i, j + m] = -g.Imaginary;
                embedded[i + p, j] = g.Imaginary;
                embedded[i + p, j + m] = g.Real;
            }
        }

        var doubled = DMat.SingularValues(embedded);
        return Enumerable.Range(0, Math.Min(p, m)).Select(k => doubled[2 * k]).ToArray();
    }

    /// <summary>
    /// The largest and smallest singular values of $G(j\omega)$ at <paramref name="points"/> logarithmically spaced frequencies in
    /// [<paramref name="from"/>, <paramref name="to"/>]. The maximum over the grid approximates the $\mathcal{H}_\infty$ norm from below.
    /// </summary>
    /// <param name="from">First frequency, $&gt; 0$.</param>
    /// <param name="to">Last frequency, $&gt;$ <paramref name="from"/>.</param>
    /// <param name="points">Number of samples, 2 to 10000.</param>
    public SingularValueData SingularValueResponse(double from, double to, int points)
    {
        if (!(from > 0) || !double.IsFinite(from) || !(to > from) || !double.IsFinite(to))
        {
            throw new ArgumentOutOfRangeException(nameof(from), "The frequencies must satisfy 0 < from < to.");
        }

        if (points < 2 || points > 10_000)
        {
            throw new ArgumentOutOfRangeException(nameof(points), "The number of points must be between 2 and 10000.");
        }

        var omega = new double[points];
        var max = new double[points];
        var min = new double[points];
        for (int k = 0; k < points; k++)
        {
            omega[k] = from * Math.Pow(to / from, k / (double)(points - 1));
            var sv = SingularValuesAt(omega[k]);
            max[k] = sv[0];
            min[k] = sv[^1];
        }
        return new SingularValueData(ImmutableCollectionsMarshal.AsImmutableArray(omega), ImmutableCollectionsMarshal.AsImmutableArray(max), ImmutableCollectionsMarshal.AsImmutableArray(min));
    }

    /// <inheritdoc />
    public override string ToString()
        => string.Join("; ", Enumerable.Range(0, Rows).Select(i => string.Join(", ", Enumerable.Range(0, Columns).Select(j => _g[i, j].ToString()))));
}
