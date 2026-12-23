#nullable enable

using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Solving;

namespace AxiomSharp.Core.NumberSystems;

/// <summary>
/// The algebraic number field $K = \mathbb{Q}(\theta) \cong \mathbb{Q}[x]/(f)$ for a monic irreducible polynomial $f$ of degree
/// $n$ with rational coefficients: every element is uniquely $c_0 + c_1\theta + \dots + c_{n-1}\theta^{n-1}$ with rational $c_k$.
/// </summary>
/// <remarks>
/// <para>Sums are taken coefficientwise; a product is reduced modulo $f$ with $\theta^n = -(a_0 + a_1\theta + \dots + a_{n-1}\theta^{n-1})$
/// (precomputed table of $\theta^k \bmod f$ for $n \le k \le 2n - 2$). The reciprocal of $g(\theta) \ne 0$ comes from the extended
/// Euclidean algorithm: $\gcd(g, f) = 1$ for an irreducible $f$, so $u g + v f = 1$ and $1/g(\theta) = u(\theta)$.</para>
/// <para>If $f$ is not irreducible, $\mathbb{Q}[x]/(f)$ is not a field and the inversion of a zero divisor throws
/// <see cref="ArithmeticException"/> (callers can use this to detect a reducible modulus).</para>
/// <para>The element $\theta$ stands for any root of $f$ at the same time; <see cref="NumberFieldElement.Evaluate(ComplexOf{Rational})"/> picks one
/// concrete (possibly approximate) root $\rho$ and maps $g(\theta) \mapsto g(\rho)$, which is a field homomorphism for every root.</para>
/// </remarks>
public sealed class NumberField : IEquatable<NumberField>
{
    private readonly Rational[] _f;          // monic, ascending, length n + 1
    private readonly Rational[][] _powers;   // theta^(n+k) mod f for k = 0..n-2, each of length n

    /// <summary>Creates $\mathbb{Q}[x]/(f)$; the coefficients are ascending and are made monic.</summary>
    /// <exception cref="ArgumentException">The degree is less than 1.</exception>
    public NumberField(IReadOnlyList<Rational> modulus)
    {
        int len = modulus.Count;
        while (len > 0 && modulus[len - 1].IsZero)
        {
            len--;
        }

        if (len < 2)
        {
            throw new ArgumentException("The defining polynomial must have degree at least 1.", nameof(modulus));
        }

        var lead = modulus[len - 1];
        _f = new Rational[len];
        for (int k = 0; k < len; k++)
        {
            _f[k] = modulus[k] / lead;
        }

        Degree = len - 1;
        int n = Degree;
        _powers = new Rational[Math.Max(0, n - 1)][];
        // theta^n = -(f_0 + ... + f_{n-1} theta^{n-1})
        var current = new Rational[n];
        for (int k = 0; k < n; k++)
        {
            current[k] = -_f[k];
        }

        for (int k = 0; k < n - 1; k++)
        {
            _powers[k] = current;
            // multiply by theta: shift up and reduce the overflow
            var next = new Rational[n];
            var top = current[n - 1];
            next[0] = -top * _f[0];
            for (int j = 1; j < n; j++)
            {
                next[j] = current[j - 1] - top * _f[j];
            }

            current = next;
        }
    }

    /// <summary>Degree $n = [K : \mathbb{Q}]$.</summary>
    public int Degree { get; }

    /// <summary>The monic defining polynomial $f$, ascending coefficients.</summary>
    public IReadOnlyList<Rational> Modulus => _f;

    /// <summary>The generator $\theta$ (a root of $f$).</summary>
    public NumberFieldElement Generator
    {
        get
        {
            var c = Zeros();
            if (Degree == 1)
            {
                c[0] = -_f[0];
            }
            else
            {
                c[1] = Rational.One;
            }

            return new NumberFieldElement(this, c);
        }
    }

    /// <summary>$0$.</summary>
    public NumberFieldElement Zero => new(this, Zeros());

    /// <summary>$1$.</summary>
    public NumberFieldElement One => FromRational(Rational.One);

    /// <summary>The rational number <paramref name="r"/> as an element of $K$.</summary>
    public NumberFieldElement FromRational(Rational r)
    {
        var c = Zeros();
        c[0] = r;
        return new NumberFieldElement(this, c);
    }

    /// <summary>The element $\sum_k c_k \theta^k$ (any number of coefficients; reduced modulo $f$).</summary>
    public NumberFieldElement FromPolynomial(IReadOnlyList<Rational> coefficients)
    {
        var c = Zeros();
        for (int k = 0; k < coefficients.Count; k++)
        {
            AddPower(c, k, coefficients[k]);
        }

        return new NumberFieldElement(this, c);
    }

    internal Rational[] Zeros()
    {
        var c = new Rational[Degree];
        Array.Fill(c, Rational.Zero);
        return c;
    }

    /// <summary>Adds $s\,\theta^k$ (reduced) to <paramref name="acc"/>.</summary>
    internal void AddPower(Rational[] acc, int k, Rational s)
    {
        if (s.IsZero)
        {
            return;
        }

        int n = Degree;
        if (k < n) { acc[k] += s; return; }
        if (k <= 2 * n - 2)
        {
            var row = _powers[k - n];
            for (int j = 0; j < n; j++)
            {
                if (!row[j].IsZero)
                {
                    acc[j] += s * row[j];
                }
            }

            return;
        }
        // general k: reduce theta^k by square-and-multiply on elements
        var p = new NumberFieldElement(this, Generator.Coefficients.ToArray()).Pow(k);
        for (int j = 0; j < n; j++)
        {
            acc[j] += s * p.CoefficientAt(j);
        }
    }

    internal Rational[] Multiply(Rational[] a, Rational[] b)
    {
        int n = Degree;
        var full = new Rational[2 * n - 1];
        Array.Fill(full, Rational.Zero);
        for (int i = 0; i < n; i++)
        {
            if (a[i].IsZero)
            {
                continue;
            }

            for (int j = 0; j < n; j++)
            {
                if (!b[j].IsZero)
                {
                    full[i + j] += a[i] * b[j];
                }
            }
        }
        var r = new Rational[n];
        Array.Copy(full, r, n);
        for (int k = n; k < full.Length; k++)
        {
            AddPower(r, k, full[k]);
        }

        return r;
    }

    /// <summary>$g^{-1} \bmod f$ by the extended Euclidean algorithm.</summary>
    internal Rational[] Inverse(Rational[] g)
    {
        var f = Polynomial.Of(_f);
        var a = Polynomial.Of(g);
        if (a.IsZero)
        {
            throw new DivideByZeroException("Division by zero in a number field.");
        }
        // invariant: r0 = s0 * a (mod f), r1 = s1 * a (mod f)
        Polynomial<Rational> r0 = f, r1 = a, s0 = Polynomial.Of(), s1 = Polynomial.Of(1);
        while (!r1.IsZero)
        {
            var (q, rem) = r0.DivRem(r1);
            (r0, r1) = (r1, rem);
            (s0, s1) = (s1, s0 - q * s1);
        }
        if (!r0.IsConstant)
        {
            throw new ArithmeticException("The element is a zero divisor: the defining polynomial is not irreducible.");
        }

        var inv = s0.Scale(Rational.One / r0.LeadingCoefficient) % f;
        var c = Zeros();
        for (int k = 0; k < inv.Coefficients.Length; k++)
        {
            c[k] = inv.Coefficients[k];
        }

        return c;
    }

    /// <inheritdoc />
    public bool Equals(NumberField? other) => other is not null && (ReferenceEquals(this, other) || _f.AsSpan().SequenceEqual(other._f));

    /// <inheritdoc />
    public override bool Equals(object? obj) => Equals(obj as NumberField);

    /// <inheritdoc />
    public override int GetHashCode() => HashCode.Combine(Degree, _f[0]);

    /// <inheritdoc />
    public override string ToString() => $"Q[x]/({Polynomial.Of(_f).ToExpression(Expressions.Expression.Variable("x"))})";
}

/// <summary>An element $c_0 + c_1\theta + \dots + c_{n-1}\theta^{n-1}$ of a <see cref="NumberField"/> (exact, immutable).</summary>
public readonly struct NumberFieldElement : IEquatable<NumberFieldElement>
{
    private readonly Rational[] _c;

    internal NumberFieldElement(NumberField field, Rational[] coefficients)
    {
        Field = field;
        _c = coefficients;
    }

    /// <summary>The field the element belongs to.</summary>
    public NumberField Field { get; }

    /// <summary>The coefficients $c_0, \dots, c_{n-1}$ in the power basis $1, \theta, \dots, \theta^{n-1}$.</summary>
    public IReadOnlyList<Rational> Coefficients => _c;

    internal Rational CoefficientAt(int k) => _c[k];

    /// <summary>True for $0$.</summary>
    public bool IsZero => _c.All(x => x.IsZero);

    /// <summary>True if the element is rational (only $c_0$ non-zero).</summary>
    public bool IsRational => _c.Skip(1).All(x => x.IsZero);

    /// <summary>The rational value of a rational element.</summary>
    /// <exception cref="InvalidOperationException">The element is not rational.</exception>
    public Rational ToRational() => IsRational ? _c[0] : throw new InvalidOperationException("The number-field element is not rational.");

    private static NumberField Common(NumberFieldElement x, NumberFieldElement y)
        => x.Field.Equals(y.Field) ? x.Field : throw new InvalidOperationException("Elements of different number fields cannot be combined.");

    /// <summary>Sum.</summary>
    public static NumberFieldElement operator +(NumberFieldElement x, NumberFieldElement y)
    {
        var f = Common(x, y);
        var r = new Rational[f.Degree];
        for (int k = 0; k < r.Length; k++)
        {
            r[k] = x._c[k] + y._c[k];
        }

        return new(f, r);
    }

    /// <summary>Difference.</summary>
    public static NumberFieldElement operator -(NumberFieldElement x, NumberFieldElement y)
    {
        var f = Common(x, y);
        var r = new Rational[f.Degree];
        for (int k = 0; k < r.Length; k++)
        {
            r[k] = x._c[k] - y._c[k];
        }

        return new(f, r);
    }

    /// <summary>Negation.</summary>
    public static NumberFieldElement operator -(NumberFieldElement x) => new(x.Field, [.. x._c.Select(c => -c)]);

    /// <summary>Product (reduced modulo the defining polynomial).</summary>
    public static NumberFieldElement operator *(NumberFieldElement x, NumberFieldElement y) => new(Common(x, y), x.Field.Multiply(x._c, y._c));

    /// <summary>Product with a rational.</summary>
    public static NumberFieldElement operator *(Rational r, NumberFieldElement x) => new(x.Field, [.. x._c.Select(c => r * c)]);

    /// <summary>Quotient.</summary>
    /// <exception cref="DivideByZeroException">The divisor is zero.</exception>
    public static NumberFieldElement operator /(NumberFieldElement x, NumberFieldElement y) => x * y.Reciprocal();

    /// <summary>$1/x$ by the extended Euclidean algorithm.</summary>
    /// <exception cref="DivideByZeroException">The element is zero.</exception>
    /// <exception cref="ArithmeticException">The element is a zero divisor (reducible modulus).</exception>
    public NumberFieldElement Reciprocal() => new(Field, Field.Inverse(_c));

    /// <summary>Integer power by repeated squaring.</summary>
    public NumberFieldElement Pow(int k)
    {
        if (k < 0)
        {
            return Reciprocal().Pow(-k);
        }

        var result = Field.One;
        var b = this;
        while (k > 0)
        {
            if ((k & 1) == 1)
            {
                result *= b;
            }

            k >>= 1;
            if (k > 0)
            {
                b *= b;
            }
        }
        return result;
    }

    /// <summary>The value $g(\rho)$ at a concrete root $\rho$ of the defining polynomial (Horner's scheme, exact rational complex arithmetic).</summary>
    public ComplexOf<Rational> Evaluate(ComplexOf<Rational> root)
    {
        var acc = ComplexOf<Rational>.Zero;
        for (int k = _c.Length - 1; k >= 0; k--)
        {
            acc = acc * root + new ComplexOf<Rational>(_c[k]);
        }

        return acc;
    }

    /// <inheritdoc />
    public bool Equals(NumberFieldElement other) => Field.Equals(other.Field) && _c.AsSpan().SequenceEqual(other._c);

    /// <inheritdoc />
    public override bool Equals(object? obj) => obj is NumberFieldElement e && Equals(e);

    /// <inheritdoc />
    public override int GetHashCode() => _c.Aggregate(Field.Degree, (h, c) => HashCode.Combine(h, c));

    /// <summary>Equality.</summary>
    public static bool operator ==(NumberFieldElement x, NumberFieldElement y) => x.Equals(y);

    /// <summary>Inequality.</summary>
    public static bool operator !=(NumberFieldElement x, NumberFieldElement y) => !x.Equals(y);

    /// <summary>The element as a polynomial in <c>θ</c>.</summary>
    public override string ToString()
    {
        var terms = new List<string>();
        for (int k = 0; k < _c.Length; k++)
        {
            if (_c[k].IsZero)
            {
                continue;
            }

            terms.Add(k == 0 ? _c[k].ToString() : k == 1 ? $"{_c[k]}·θ" : $"{_c[k]}·θ^{k}");
        }
        return terms.Count == 0 ? "0" : string.Join(" + ", terms);
    }
}
