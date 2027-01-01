#nullable enable

using System.Collections.Immutable;
using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Core.Solving;
using AxiomSharp.LinearAlgebra;

namespace AxiomSharp.Control;

public sealed partial class TransferMatrix
{
    /// <summary>The same with $\omega$ given with its unit (rad/s); a frequency in Hz does not fit, since $2\pi f$ is not rational.</summary>
    public ImmutableArray<Rational> SingularValuesAt(AngularValue omega, int digits) =>
        SingularValuesAt(omega.RadiansPerSecond, digits);

    /// <summary>
    /// The singular values of $G(j\omega)$, largest first, to about <paramref name="digits"/> decimal places: square roots of
    /// the roots of the exact characteristic polynomial of $M^{T}M$, $M$ the real embedding of $G(j\omega)$.
    /// </summary>
    public ImmutableArray<Rational> SingularValuesAt(Rational omega, int digits)
    {
        if (Rows > DMat.Limit || Columns > DMat.Limit)
        {
            throw new NotSupportedException($"At most {DMat.Limit} outputs and inputs are supported.");
        }

        int p = Rows, m = Columns;
        var embedded = new Rational[2 * p, 2 * m];
        for (int i = 0; i < p; i++)
        {
            for (int j = 0; j < m; j++)
            {
                var g = _g[i, j].FrequencyResponseAt(omega);
                embedded[i, j] = g.Re;
                embedded[i, j + m] = -g.Im;
                embedded[i + p, j] = g.Im;
                embedded[i + p, j + m] = g.Re;
            }
        }

        var gram = RMat.Mul(RMat.Transpose(embedded), embedded);
        var roots = PolynomialRoots.Roots(RMat.CharPoly(gram).Coefficients, EvaluationContext.Empty.WithDigits(2 * digits + 4));

        // every singular value occurs twice in the real embedding
        var all = roots.SelectMany(r => Enumerable.Repeat(r.Real, r.Multiplicity)).OrderByDescending(x => x).ToArray();
        return
        [
            .. Enumerable.Range(0, Math.Min(p, m))
                .Select(k => all[2 * k] > Rational.Zero ? RationalMath.Sqrt(all[2 * k], digits) : Rational.Zero),
        ];
    }

    /// <summary>Largest and smallest singular values on a logarithmic frequency grid, to about <paramref name="digits"/> decimal places.</summary>
    public ExactSingularValueData SingularValueResponse(Rational from, Rational to, int points, int digits)
    {
        var w = TransferFunction.ExactLogSpace(from, to, points, digits);
        var sv = w.Select(o => SingularValuesAt(o, digits)).ToArray();
        return new ExactSingularValueData(w, [.. sv.Select(s => s[0])], [.. sv.Select(s => s[^1])]);
    }
}
