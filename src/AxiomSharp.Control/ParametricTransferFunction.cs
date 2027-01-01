using AxiomSharp.AlgebraicStructures;
using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Control;

/// <summary>
/// A transfer function $N/D$ in $s$ whose coefficients are polynomials in symbolic parameters, in lowest terms over $\mathbb{Q}$.
/// </summary>
/// <remarks>
/// <para>
/// Numerator and denominator are polynomials in $s$ and the parameters; their greatest common divisor is cancelled. The results hold for
/// all parameter values at which the denominator does not vanish identically and no further common factor appears: a particular value can
/// make $N$ and $D$ share a root (<see cref="At"/> cancels it) or lower the degree of $D$.
/// </para>
/// <para>As with <see cref="TransferFunction"/>, a cancelled factor is gone: stability is that of the input-output behaviour.</para>
/// </remarks>
public sealed partial class ParametricTransferFunction : IEquatable<ParametricTransferFunction>
{
    private readonly string _s;

    // the objects of s and the parameters in the order of the ring: a name alone is not the variable of a captured name
    private readonly VariableExpression[] _variables;

    // lexicographic ring with s first, so that equal fractions have equal pairs (the leading coefficient of D is 1)
    private readonly MultivariatePolynomial<Rational> _n;
    private readonly MultivariatePolynomial<Rational> _d;

    /// <summary>Creates $N/D$; every variable other than <paramref name="s"/> is a parameter.</summary>
    /// <exception cref="ArgumentException">$N$ or $D$ is not a polynomial with rational coefficients, or $D = 0$.</exception>
    public ParametricTransferFunction(Expression numerator, Expression denominator, VariableExpression s)
    {
        ArgumentNullException.ThrowIfNull(numerator);
        ArgumentNullException.ThrowIfNull(denominator);
        ArgumentNullException.ThrowIfNull(s);
        _s = s.Name;
        SymbolIsolation.RequireDistinctNames([s, numerator, denominator]);
        var letters = numerator.GetSymbols().Concat(denominator.GetSymbols()).Where(v => v.ToString() != _s).Distinct()
            .OrderBy(v => v.ToString(), StringComparer.Ordinal).Select(v => new VariableExpression(v));
        _variables = [s, .. letters];
        var ring = new MultivariatePolynomialRing(MonomialOrder.Lex, VariableList.Of(_variables));
        var n = ring.TryFromExpression(numerator) ?? throw new ArgumentException("The numerator is not a polynomial.", nameof(numerator));
        var d = ring.TryFromExpression(denominator) ?? throw new ArgumentException("The denominator is not a polynomial.", nameof(denominator));
        if (d.IsZero)
        {
            throw new ArgumentException("The denominator must not be zero.", nameof(denominator));
        }

        if (n.IsZero)
        {
            d = ring.One;
        }
        else
        {
            var g = MultivariatePolynomials.Gcd(n, d);
            if (!g.IsConstant)
            {
                Steps.Add($"Cancel the common factor {g.ToExpression()}", rule: "cancel common factor");
                n = MultivariatePolynomials.DivideExact(n, g);
                d = MultivariatePolynomials.DivideExact(d, g);
            }
        }

        var lead = d.LeadingCoefficient;
        _n = n * (Rational.One / lead);
        _d = d * (Rational.One / lead);
    }

    /// <summary>A transfer function with rational coefficients as a parametric one in <paramref name="s"/>.</summary>
    public static ParametricTransferFunction Of(TransferFunction g, VariableExpression s)
    {
        ArgumentNullException.ThrowIfNull(g);
        ArgumentNullException.ThrowIfNull(s);
        return new(g.Numerator.ToExpression(s), g.Denominator.ToExpression(s), s);
    }

    /// <summary>The numerator $N$.</summary>
    public Expression Numerator => _n.ToExpression();

    /// <summary>The denominator $D$, the characteristic polynomial.</summary>
    public Expression Denominator => _d.ToExpression();

    /// <summary>The Laplace variable.</summary>
    public VariableExpression Variable => _variables[0];

    private ParametricTransferFunction With(Expression numerator, Expression denominator) => new(numerator, denominator, Variable);

    private ParametricTransferFunction Same(ParametricTransferFunction other)
    {
        ArgumentNullException.ThrowIfNull(other);
        return other._s == _s ? other : throw new ArgumentException("Both transfer functions need the same variable s.");
    }

    /// <summary>The series connection.</summary>
    public static ParametricTransferFunction operator *(ParametricTransferFunction g, ParametricTransferFunction h)
    {
        ArgumentNullException.ThrowIfNull(g);
        h = g.Same(h);
        return g.With(g.Numerator * h.Numerator, g.Denominator * h.Denominator);
    }

    /// <summary>The series connection with a gain, a number or an expression in the parameters.</summary>
    public static ParametricTransferFunction operator *(Expression k, ParametricTransferFunction g)
    {
        ArgumentNullException.ThrowIfNull(g);
        return g.With(k * g.Numerator, g.Denominator);
    }

    /// <summary>The parallel connection.</summary>
    public static ParametricTransferFunction operator +(ParametricTransferFunction g, ParametricTransferFunction h)
    {
        ArgumentNullException.ThrowIfNull(g);
        h = g.Same(h);
        return g.With((g.Numerator * h.Denominator) + (h.Numerator * g.Denominator), g.Denominator * h.Denominator);
    }

    /// <summary>The difference of two parallel branches.</summary>
    public static ParametricTransferFunction operator -(ParametricTransferFunction g, ParametricTransferFunction h)
    {
        ArgumentNullException.ThrowIfNull(g);
        h = g.Same(h);
        return g.With((g.Numerator * h.Denominator) - (h.Numerator * g.Denominator), g.Denominator * h.Denominator);
    }

    /// <summary>The closed loop $G/(1 + GH)$ ($G/(1 - GH)$ for positive feedback); unity feedback without <paramref name="feedback"/>.</summary>
    /// <exception cref="InvalidOperationException">The loop has no solution ($1 \pm GH = 0$).</exception>
    public ParametricTransferFunction Feedback(ParametricTransferFunction? feedback = null, bool positive = false)
    {
        var h = feedback is null ? With(Expression.Constant(Rational.One), Expression.Constant(Rational.One)) : Same(feedback);
        var loop = Numerator * h.Numerator;
        var open = Denominator * h.Denominator;
        var closed = positive ? open - loop : open + loop;
        var ring = new MultivariatePolynomialRing(MonomialOrder.Lex, [.. closed.GetVariables().DefaultIfEmpty(_s)]);
        if (ring.TryFromExpression(closed) is { IsZero: true })
        {
            throw new InvalidOperationException("The feedback loop has no solution.");
        }

        var result = With(Numerator * h.Denominator, closed);
        Steps.AddFormula("Closed loop", result.ToLatex());
        return result;
    }

    /// <summary>The DC gain $N(0)/D(0)$, valid for the parameter values with $D(0) \ne 0$; it is the final value of a step only for a stable model.</summary>
    /// <exception cref="NotSupportedException">$D(0)$ is identically zero: there is a pole at the origin.</exception>
    public Expression DcGain()
    {
        var d = AtOrigin(_d);
        if (d.IsZero)
        {
            throw new NotSupportedException("The transfer function has a pole at s = 0 for all parameter values.");
        }

        var n = AtOrigin(_n);
        if (n.IsZero)
        {
            return Expression.Constant(Rational.Zero);
        }

        var g = MultivariatePolynomials.Gcd(n, d);
        n = MultivariatePolynomials.DivideExact(n, g);
        d = MultivariatePolynomials.DivideExact(d, g);
        var lead = d.LeadingCoefficient;
        n *= Rational.One / lead;
        d *= Rational.One / lead;
        return d.IsConstant ? n.ToExpression() : n.ToExpression() / d.ToExpression();
    }

    /// <summary>
    /// The conditions on the parameters for all roots of the denominator to lie in the open left half-plane at its full degree in $s$, see
    /// <see cref="Routh.StabilityConditions"/>. Values that lower the degree, or make numerator and denominator share a root, are not
    /// covered by the conditions; check them with <see cref="At"/>.
    /// </summary>
    /// <exception cref="ArgumentException">The degree in $s$ is 0 or above 12.</exception>
    public HurwitzConditions StabilityConditions() => Routh.StabilityConditions(Denominator, Variable);

    /// <summary>The transfer function at rational values of all parameters.</summary>
    /// <exception cref="ArgumentException">A parameter has no value.</exception>
    /// <exception cref="InvalidOperationException">The denominator vanishes at these values.</exception>
    public TransferFunction At(params (string Name, Rational Value)[] values)
    {
        ArgumentNullException.ThrowIfNull(values);
        Polynomial<Rational> Substitute(MultivariatePolynomial<Rational> p)
        {
            var names = p.Ring.Variables;
            var map = values.ToDictionary(v => v.Name, v => v.Value);
            var coefficients = new Rational[Math.Max(p.DegreeIn(0), 0) + 1];
            foreach (var (monomial, coefficient) in p.Terms)
            {
                var term = coefficient;
                for (int i = 1; i < names.Count; i++)
                {
                    if (monomial[i] > 0)
                    {
                        var value = map.TryGetValue(names[i], out var v) ? v : throw new ArgumentException($"No value for the parameter {names[i]}.", nameof(values));
                        for (int k = 0; k < monomial[i]; k++)
                        {
                            term *= value;
                        }
                    }
                }

                coefficients[monomial[0]] += term;
            }

            return Polynomial.Of(coefficients);
        }

        var numerator = Substitute(_n);
        var denominator = Substitute(_d);
        return denominator.IsZero
            ? throw new InvalidOperationException("The denominator vanishes at these parameter values.")
            : new TransferFunction(numerator, denominator);
    }

    private static MultivariatePolynomial<Rational> AtOrigin(MultivariatePolynomial<Rational> p) =>
        p.Ring.Create(p.Terms.Where(t => t.Monomial[0] == 0).Select(t => (t.Monomial, t.Coefficient)));

    /// <summary>LaTeX $\frac{N}{D}$.</summary>
    public string ToLatex() => _d.IsConstant ? Numerator.ToLatex() : $"\\frac{{{Numerator.ToLatex()}}}{{{Denominator.ToLatex()}}}";

    /// <inheritdoc />
    public override string ToString() => _d.IsConstant ? Numerator.ToString() : $"({Numerator})/({Denominator})";

    /// <inheritdoc />
    public bool Equals(ParametricTransferFunction? other) =>
        other is not null && _s == other._s && IsZero((Numerator * other.Denominator) - (other.Numerator * Denominator));

    private bool IsZero(Expression e) =>
        new MultivariatePolynomialRing(MonomialOrder.Lex, [.. e.GetVariables().DefaultIfEmpty(_s)]).TryFromExpression(e) is { IsZero: true };

    /// <inheritdoc />
    public override bool Equals(object? obj) => Equals(obj as ParametricTransferFunction);

    /// <inheritdoc />
    public override int GetHashCode() => HashCode.Combine(_s, _d.DegreeIn(0), _n.IsZero);
}
