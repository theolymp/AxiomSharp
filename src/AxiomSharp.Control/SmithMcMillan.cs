using System.Collections.Immutable;
using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Core.Solving;

namespace AxiomSharp.Control;

/// <summary>The Smith-McMillan form $M(s) = U(s)\,G(s)\,V(s)$ of a transfer matrix with unimodular polynomial matrices $U$, $V$.</summary>
/// <remarks>
/// The first <see cref="Rank"/> diagonal entries are $\varepsilon_i/\psi_i$ with monic coprime polynomials, $\varepsilon_i \mid \varepsilon_{i+1}$ and
/// $\psi_{i+1} \mid \psi_i$; all other entries of $M$ are zero. The behaviour for $s\to\infty$ is not visible in $M$; see <see cref="OrdersAtInfinity"/>.
/// </remarks>
public sealed class SmithMcMillanForm
{
    private const int Limit = 16;

    private readonly Lazy<(TransferMatrix Left, TransferMatrix Right)> _transformations;
    private readonly Lazy<ImmutableArray<int>> _orders;

    private SmithMcMillanForm(TransferMatrix g, ImmutableArray<TransferFunction> diagonal)
    {
        _transformations = new(() => Transformations(g));
        _orders = new(() => Orders(g));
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

    /// <summary>The square polynomial matrix $U(s)$ of $M = UGV$, whose determinant is a nonzero number. It is not unique.</summary>
    public TransferMatrix Left => _transformations.Value.Left;

    /// <summary>The square polynomial matrix $V(s)$ of $M = UGV$, whose determinant is a nonzero number. It is not unique.</summary>
    public TransferMatrix Right => _transformations.Value.Right;

    /// <summary>
    /// The orders $k_1 \le k_2 \le \dots$ at infinity, one per unit of normal rank: with proper transformations that stay invertible at infinity, $G$ becomes
    /// $\operatorname{diag}(s^{-k_i})$. A positive order is a zero at infinity of this multiplicity, a negative one a pole.
    /// </summary>
    public ImmutableArray<int> OrdersAtInfinity => _orders.Value;

    /// <summary>The number of zeros at infinity with multiplicity.</summary>
    public int ZerosAtInfinity => OrdersAtInfinity.Where(k => k > 0).Sum();

    /// <summary>The number of poles at infinity with multiplicity, 0 exactly for a proper matrix.</summary>
    public int PolesAtInfinity => -OrdersAtInfinity.Where(k => k < 0).Sum();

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
            var (n, d) = CommonDenominator(g);
            foreach (var factor in InvariantFactors(n))
            {
                diagonal.Add(new TransferFunction(factor, d));
            }
        }

        var form = new SmithMcMillanForm(g, diagonal.ToImmutable());
        Steps.AddFormula("Smith-McMillan form", $"M(s) = \\operatorname{{diag}}\\left({string.Join(", ", form.Diagonal.Select(e => e.ToLatex()))}\\right)");
        return form;
    }

    // G = N/d with the least common denominator d
    private static (Polynomial<Rational>[,] N, Polynomial<Rational> D) CommonDenominator(TransferMatrix g)
    {
        var d = Polynomial.Of(1);
        for (int i = 0; i < g.Rows; i++)
        {
            for (int j = 0; j < g.Columns; j++)
            {
                var q = g[i, j].Denominator;
                d = d / PolyMath.Gcd(d, q) * q;
            }
        }

        var n = new Polynomial<Rational>[g.Rows, g.Columns];
        for (int i = 0; i < g.Rows; i++)
        {
            for (int j = 0; j < g.Columns; j++)
            {
                n[i, j] = g[i, j].Numerator * (d / g[i, j].Denominator);
            }
        }

        return (n, d);
    }

    private static (TransferMatrix Left, TransferMatrix Right) Transformations(TransferMatrix g)
    {
        using (Steps.Suppress())
        {
            var (u, v) = (Identity(g.Rows), Identity(g.Columns));
            InvariantFactors(CommonDenominator(g).N, u, v);
            return (Wrap(u), Wrap(v));
        }

        static Polynomial<Rational>[,] Identity(int n)
        {
            var m = new Polynomial<Rational>[n, n];
            for (int i = 0; i < n; i++)
            {
                for (int j = 0; j < n; j++)
                {
                    m[i, j] = Polynomial.Of(i == j ? Rational.One : Rational.Zero);
                }
            }

            return m;
        }

        static TransferMatrix Wrap(Polynomial<Rational>[,] m)
        {
            int n = m.GetLength(0);
            var entries = new TransferFunction[n, n];
            for (int i = 0; i < n; i++)
            {
                for (int j = 0; j < n; j++)
                {
                    entries[i, j] = new TransferFunction(m[i, j], Polynomial.Of(1));
                }
            }

            return TransferMatrix.Of(entries);
        }
    }

    // the powers of w in the Smith-McMillan form of G(1/w)
    private static ImmutableArray<int> Orders(TransferMatrix g)
    {
        using (Steps.Suppress())
        {
            var reversed = new TransferFunction[g.Rows, g.Columns];
            for (int i = 0; i < g.Rows; i++)
            {
                for (int j = 0; j < g.Columns; j++)
                {
                    var (p, q) = (g[i, j].Numerator, g[i, j].Denominator);
                    int n = Math.Max(p.Degree, q.Degree);
                    reversed[i, j] = p.IsZero ? g[i, j] : new TransferFunction(Reverse(p, n), Reverse(q, n));
                }
            }

            return [.. Of(TransferMatrix.Of(reversed)).Diagonal.Select(e => Valuation(e.Numerator) - Valuation(e.Denominator))];
        }

        static Polynomial<Rational> Reverse(Polynomial<Rational> p, int n)
            => Polynomial.Of([.. Enumerable.Range(0, n + 1).Select(k => p[n - k])]);

        static int Valuation(Polynomial<Rational> p)
        {
            int k = 0;
            while (p[k].IsZero)
            {
                k++;
            }

            return k;
        }
    }

    // Monic invariant factors of a polynomial matrix, by Euclidean row and column elimination; the matrix is overwritten.
    // The row operations are also applied to u and the column operations to v.
    private static List<Polynomial<Rational>> InvariantFactors(
        Polynomial<Rational>[,] a, Polynomial<Rational>[,]? u = null, Polynomial<Rational>[,]? v = null)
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

                for (int j = 0; u is not null && j < rows; j++)
                {
                    (u[t, j], u[pi, j]) = (u[pi, j], u[t, j]);
                }

                for (int i = 0; i < rows; i++)
                {
                    (a[i, t], a[i, pj]) = (a[i, pj], a[i, t]);
                }

                for (int i = 0; v is not null && i < columns; i++)
                {
                    (v[i, t], v[i, pj]) = (v[i, pj], v[i, t]);
                }

                var inverse = Rational.One / a[t, t].LeadingCoefficient;
                for (int j = t; j < columns; j++)
                {
                    a[t, j] = a[t, j].Scale(inverse);
                }

                for (int j = 0; u is not null && j < rows; j++)
                {
                    u[t, j] = u[t, j].Scale(inverse);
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

                    for (int j = 0; u is not null && j < rows; j++)
                    {
                        u[i, j] -= q * u[t, j];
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

                    for (int i = 0; v is not null && i < columns; i++)
                    {
                        v[i, j] -= q * v[i, t];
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

                for (int j = 0; u is not null && j < rows; j++)
                {
                    u[t, j] += u[bad, j];
                }
            }
        }

        return factors;
    }
}
