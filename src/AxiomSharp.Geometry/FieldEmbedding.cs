namespace AxiomSharp.Geometry;

/// <summary>
/// A real embedding $K \to \mathbb{R}$, $\theta \mapsto \rho$, of a number field $K = \mathbb{Q}(\theta)$ that the exact principal-axis
/// computations of conics and quadrics run in: $K = \mathbb{Q}$ for rational eigenvalues, $K = \mathbb{Q}(\sqrt d)$ (with
/// $\theta = \sqrt d$) for the roots of a quadratic factor of the characteristic polynomial, and
/// $K = \mathbb{Q}[x]/(f)$ (with $\theta = \lambda$ itself) for a root of an irreducible cubic $f$. Elements are added, multiplied
/// and divided exactly in $K$; only the final values are mapped to expressions.
/// </summary>
internal sealed class FieldEmbedding
{
    private readonly Rational _d;                 // quadratic: theta = sqrt(d)
    private readonly Expression? _root;           // cubic: closed form of rho
    private readonly Rational _approx;            // cubic: approximation of rho
    private readonly Expression[]? _powers;

    private FieldEmbedding(NumberField field, Rational d, Expression? root, Rational approx)
    {
        Field = field;
        _d = d;
        _root = root;
        _approx = approx;
        if (root is not null)
        {
            _powers = new Expression[field.Degree];
            _powers[0] = Expression.Constant(Rational.One);
            for (int k = 1; k < field.Degree; k++)
            {
                _powers[k] = (_powers[k - 1] * root).Simplify();
            }
        }
    }

    /// <summary>The field $K$.</summary>
    internal NumberField Field { get; }

    /// <summary>True for $K = \mathbb{Q}$.</summary>
    internal bool IsRational => Field.Degree == 1;

    /// <summary>$\mathbb{Q} = \mathbb{Q}[x]/(x)$.</summary>
    internal static FieldEmbedding Rationals { get; } = new(new NumberField([Rational.Zero, Rational.One]), Rational.Zero, null, Rational.Zero);

    /// <summary>$\mathbb{Q}(\sqrt d) = \mathbb{Q}[x]/(x^2 - d)$ with $\theta \mapsto +\sqrt d$ ($d &gt; 0$ not a square).</summary>
    internal static FieldEmbedding Quadratic(Rational d) => new(new NumberField([-d, Rational.Zero, Rational.One]), d, null, Rational.Zero);

    /// <summary>$K = \mathbb{Q}[x]/(f)$ with $\theta \mapsto \rho$, a real root given in closed form and approximately.</summary>
    internal static FieldEmbedding AtRoot(NumberField field, Expression root, Rational approximation) => new(field, Rational.Zero, root, approximation);

    /// <summary>The element $a + b\sqrt d$ of $\mathbb{Q}(\sqrt d)$ (or the rational $a$).</summary>
    internal NumberFieldElement Of(AlgebraicNumber z) => IsRational ? Field.FromRational(z.A) : Field.FromPolynomial([z.A, z.B]);

    /// <summary>The rational $r$ as an element of $K$.</summary>
    internal NumberFieldElement Of(Rational r) => Field.FromRational(r);

    /// <summary>The value $g(\rho)$ as an exact expression.</summary>
    internal Expression ToExpression(NumberFieldElement g)
    {
        var c = g.Coefficients;
        if (g.IsRational)
        {
            return Expression.Constant(c[0]);
        }

        if (_powers is null)
        {
            return AlgebraicNumber.SurdExpression(c[0], c[1], _d);
        }

        Expression sum = Expression.Constant(c[0]);
        for (int k = 1; k < c.Count; k++)
        {
            if (!c[k].IsZero)
            {
                sum = sum + Expression.Constant(c[k]) * _powers[k];
            }
        }

        return sum.Simplify();
    }

    /// <summary>Rational approximation of $g(\rho)$.</summary>
    internal Rational Approximate(NumberFieldElement g, int digits = 40)
    {
        var c = g.Coefficients;
        if (g.IsRational)
        {
            return c[0];
        }

        if (_powers is null)
        {
            return c[0] + c[1] * RationalMath.Sqrt(_d, digits);
        }

        var value = Rational.Zero;
        for (int k = c.Count - 1; k >= 0; k--)
        {
            value = value * _approx + c[k];
        }

        return value;
    }

    /// <summary>Sign of $g(\rho)$: exact in $\mathbb{Q}(\sqrt d)$ (compare $a^2$ with $d b^2$), from the approximation for a cubic root.</summary>
    internal int Sign(NumberFieldElement g)
    {
        var c = g.Coefficients;
        if (g.IsRational)
        {
            return c[0].Numerator.Sign;
        }

        if (_powers is null)
        {
            return AlgebraicNumber.SurdSign(c[0], c[1], _d);
        }

        return Approximate(g).Numerator.Sign;
    }

    /// <summary>$|g|$.</summary>
    internal NumberFieldElement Abs(NumberFieldElement g) => Sign(g) < 0 ? -g : g;

    /// <summary>The LaTeX of $g(\rho)$.</summary>
    internal string ToLatex(NumberFieldElement g) => ToExpression(g).ToLatex();

    /// <summary>
    /// $\sqrt{g(\rho)}$ for $g(\rho) \ge 0$: a constant for a rational square, $\sqrt r$ for another rational; in $\mathbb{Q}(\sqrt d)$
    /// denested, $\sqrt{a + b\sqrt d} = \sqrt u + \operatorname{sgn}(b)\sqrt v$ with $u, v = (a \pm c)/2$, exactly when
    /// $a^2 - b^2 d = c^2$ is a rational square (squaring gives $u + v = a$ and $4uv = b^2 d$); otherwise the nested root.
    /// </summary>
    internal Expression Sqrt(NumberFieldElement g)
    {
        if (Sign(g) < 0)
        {
            throw new ArgumentException("Square root of a negative number is not real.", nameof(g));
        }

        var coefficients = g.Coefficients;
        if (g.IsRational)
        {
            return RationalLinear.SqrtOf(coefficients[0]);
        }

        if (_powers is null)
        {
            Rational a = coefficients[0], b = coefficients[1];
            var c2 = a * a - b * b * _d;
            if (!c2.IsNegative)
            {
                var c = RationalMath.Sqrt(c2);
                if (c * c == c2)
                {
                    var u = (a + c) / 2;
                    var v = (a - c) / 2;     // u >= v >= 0 since a > 0 and c <= a
                    var su = RationalLinear.SqrtOf(u);
                    Expression result = v.IsZero ? su : b.IsNegative ? su - RationalLinear.SqrtOf(v) : su + RationalLinear.SqrtOf(v);
                    return result.Simplify();
                }
            }
        }
        return Expression.Sqrt(ToExpression(g));
    }

    /// <summary>Dot product in $K^n$.</summary>
    internal NumberFieldElement Dot(NumberFieldElement[] u, NumberFieldElement[] v)
    {
        var s = Field.Zero;
        for (int i = 0; i < u.Length; i++)
        {
            s += u[i] * v[i];
        }

        return s;
    }
}
