using System.Collections.Immutable;
using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Core.Solving;

namespace AxiomSharp.Control;

/// <summary>The Smith-McMillan form $M(s) = U(s)\,G(s)\,V(s)$ of a transfer matrix with unimodular polynomial matrices $U$, $V$.</summary>
/// <remarks>
/// The first <see cref="Rank"/> diagonal entries are $\varepsilon_i/\psi_i$ with monic coprime polynomials, $\varepsilon_i \mid \varepsilon_{i+1}$ and
/// $\psi_{i+1} \mid \psi_i$; all other entries of $M$ are zero. Poles and zeros at infinity are not counted.
/// </remarks>
public sealed class SmithMcMillanForm
{
    private const int Limit = 16;

    private SmithMcMillanForm(ImmutableArray<TransferFunction> diagonal)
    {
        Diagonal = diagonal;
        var poles = Polynomial.Of(1);
        var zeros = Polynomial.Of(1);
        foreach (var entry in diagonal)
        {
            poles *= entry.Denominator;
            zeros *= entry.Numerator;
        }

        PolePolynomial = poles;
        ZeroPolynomial = zeros;
    }

    /// <summary>The nonzero diagonal entries $\varepsilon_i/\psi_i$, one per unit of normal rank.</summary>
    public ImmutableArray<TransferFunction> Diagonal { get; }

    /// <summary>The normal rank of $G(s)$.</summary>
    public int Rank => Diagonal.Length;

    /// <summary>The monic pole polynomial $\prod\psi_i$.</summary>
    public Polynomial<Rational> PolePolynomial { get; }

    /// <summary>The monic zero polynomial $\prod\varepsilon_i$.</summary>
    public Polynomial<Rational> ZeroPolynomial { get; }

    /// <summary>The McMillan degree: the degree of the pole polynomial, the order of a minimal realization of a proper $G$.</summary>
    public int McMillanDegree => PolePolynomial.Degree;

    /// <summary>The finite poles of the matrix with multiplicity.</summary>
    public ImmutableArray<PolynomialRoot> Poles => PolePolynomial.IsConstant ? [] : PolynomialRoots.Roots(PolePolynomial.Coefficients);

    /// <summary>The finite transmission zeros with multiplicity; a zero may sit at the same point as a pole.</summary>
    public ImmutableArray<PolynomialRoot> Zeros => ZeroPolynomial.IsConstant ? [] : PolynomialRoots.Roots(ZeroPolynomial.Coefficients);

    /// <inheritdoc />
    public override string ToString() => $"diag({string.Join(", ", Diagonal)})";

    internal static SmithMcMillanForm Of(TransferMatrix g)
    {
        int rows = g.Rows, columns = g.Columns;
        if (rows > Limit || columns > Limit)
        {
            throw new NotSupportedException($"At most {Limit} outputs and inputs are supported.");
        }

        var diagonal = ImmutableArray.CreateBuilder<TransferFunction>();
        using (Steps.Suppress())
        {
            var d = Polynomial.Of(1);
            for (int i = 0; i < rows; i++)
            {
                for (int j = 0; j < columns; j++)
                {
                    var q = g[i, j].Denominator;
                    d = d / PolyMath.Gcd(d, q) * q;
                }
            }

            var n = new Polynomial<Rational>[rows, columns];
            for (int i = 0; i < rows; i++)
            {
                for (int j = 0; j < columns; j++)
                {
                    n[i, j] = g[i, j].Numerator * (d / g[i, j].Denominator);
                }
            }

            foreach (var factor in InvariantFactors(n))
            {
                diagonal.Add(new TransferFunction(factor, d));
            }
        }

        var form = new SmithMcMillanForm(diagonal.ToImmutable());
        Steps.AddFormula("Smith-McMillan form", $"M(s) = \\operatorname{{diag}}\\left({string.Join(", ", form.Diagonal.Select(e => e.ToLatex()))}\\right)");
        return form;
    }

    // Monic invariant factors of a polynomial matrix, by Euclidean row and column elimination; the matrix is overwritten.
    private static List<Polynomial<Rational>> InvariantFactors(Polynomial<Rational>[,] a)
    {
        int rows = a.GetLength(0), columns = a.GetLength(1);
        var factors = new List<Polynomial<Rational>>();
        for (int t = 0; t < Math.Min(rows, columns); t++)
        {
            while (true)
            {
                // move a nonzero entry of least degree to the pivot position
                int pi = -1, pj = -1;
                for (int i = t; i < rows; i++)
                {
                    for (int j = t; j < columns; j++)
                    {
                        if (!a[i, j].IsZero && (pi < 0 || a[i, j].Degree < a[pi, pj].Degree))
                        {
                            (pi, pj) = (i, j);
                        }
                    }
                }

                if (pi < 0)
                {
                    return factors;
                }

                for (int j = 0; j < columns; j++)
                {
                    (a[t, j], a[pi, j]) = (a[pi, j], a[t, j]);
                }

                for (int i = 0; i < rows; i++)
                {
                    (a[i, t], a[i, pj]) = (a[i, pj], a[i, t]);
                }

                var inverse = Rational.One / a[t, t].LeadingCoefficient;
                for (int j = t; j < columns; j++)
                {
                    a[t, j] = a[t, j].Scale(inverse);
                }

                var pivot = a[t, t];
                bool remainder = false;
                for (int i = t + 1; i < rows; i++)
                {
                    var q = a[i, t] / pivot;
                    for (int j = t; j < columns; j++)
                    {
                        a[i, j] -= q * a[t, j];
                    }

                    remainder |= !a[i, t].IsZero;
                }

                for (int j = t + 1; j < columns; j++)
                {
                    var q = a[t, j] / pivot;
                    for (int i = t; i < rows; i++)
                    {
                        a[i, j] -= q * a[i, t];
                    }

                    remainder |= !a[t, j].IsZero;
                }

                if (remainder)
                {
                    continue;
                }

                // the pivot must divide the rest; otherwise bring the offending row into the pivot row
                int bad = -1;
                for (int i = t + 1; bad < 0 && i < rows; i++)
                {
                    for (int j = t + 1; j < columns; j++)
                    {
                        if (!(a[i, j] % pivot).IsZero)
                        {
                            bad = i;
                            break;
                        }
                    }
                }

                if (bad < 0)
                {
                    factors.Add(pivot);
                    break;
                }

                for (int j = t; j < columns; j++)
                {
                    a[t, j] += a[bad, j];
                }
            }
        }

        return factors;
    }
}
