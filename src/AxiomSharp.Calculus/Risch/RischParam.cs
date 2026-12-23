using System.Numerics;
using AxiomSharp.Core.Algebra;

namespace AxiomSharp.Calculus.Risch;

/// <summary>
/// Element of the constant field $\mathbb{Q}(p_1, \dots, p_k)$ of the Risch tower: a rational number, or a reduced fraction of
/// multivariate polynomials in the symbolic parameters (gcd cancelled, denominator monic), so equality with zero is exact.
/// </summary>
internal sealed class Param
{
    private readonly Rational _q;
    private readonly MultivariatePolynomial<Rational>? _n, _d;

    private Param(Rational q) { _q = q; }
    private Param(MultivariatePolynomial<Rational> n, MultivariatePolynomial<Rational> d) { _n = n; _d = d; }

    public static readonly Param Zero = new(Rational.Zero);
    public static readonly Param One = new(Rational.One);

    public static Param Of(Rational q) => q.IsZero ? Zero : q.IsOne ? One : new Param(q);

    /// <summary>The parameter <paramref name="name"/> of <paramref name="ring"/>.</summary>
    public static Param Variable(MultivariatePolynomialRing<Rational> ring, string name) => Of(ring.Variable(name), ring.One);

    public static Param Of(MultivariatePolynomial<Rational> n, MultivariatePolynomial<Rational> d)
    {
        if (d.IsZero)
        {
            throw new DivideByZeroException();
        }

        if (n.IsZero)
        {
            return Zero;
        }

        if (!n.IsConstant || !d.IsConstant)
        {
            var g = MultivariateGcd.Gcd(n, d) ?? throw new RischUndecidedException("A parameter expression is too large.");
            if (!g.IsConstant)
            {
                n = MultivariateGcd.DivideExact(n, g) ?? throw new RischUndecidedException("A parameter expression is too large.");
                d = MultivariateGcd.DivideExact(d, g) ?? throw new RischUndecidedException("A parameter expression is too large.");
            }
        }
        var inv = Rational.One / d.LeadingCoefficient;
        n *= inv;
        d *= inv;
        if (n.IsConstant && d.IsConstant)
        {
            return Of(n.LeadingCoefficient / d.LeadingCoefficient);
        }

        return new Param(n, d);
    }

    public bool IsZero => _n is null ? _q.IsZero : false;

    public bool IsRational(out Rational q)
    {
        q = _q;
        return _n is null;
    }

    private MultivariatePolynomialRing<Rational> Ring => _n!.Ring;

    private (MultivariatePolynomial<Rational> N, MultivariatePolynomial<Rational> D) Lift(MultivariatePolynomialRing<Rational> ring)
        => _n is null ? (ring.Constant(_q), ring.One) : (_n, _d!);

    public Param Add(Param o)
    {
        if (_n is null && o._n is null)
        {
            return Of(_q + o._q);
        }

        if (IsZero)
        {
            return o;
        }

        if (o.IsZero)
        {
            return this;
        }

        var ring = _n is not null ? Ring : o.Ring;
        var (an, ad) = Lift(ring);
        var (bn, bd) = o.Lift(ring);
        return ad.Equals(bd) ? Of(an + bn, ad) : Of(an * bd + bn * ad, ad * bd);
    }

    public Param Neg() => _n is null ? Of(-_q) : new Param(-_n, _d!);

    public Param Sub(Param o) => Add(o.Neg());

    public Param Mul(Param o)
    {
        if (_n is null && o._n is null)
        {
            return Of(_q * o._q);
        }

        if (IsZero || o.IsZero)
        {
            return Zero;
        }

        var ring = _n is not null ? Ring : o.Ring;
        var (an, ad) = Lift(ring);
        var (bn, bd) = o.Lift(ring);
        return Of(an * bn, ad * bd);
    }

    public Param Inverse()
    {
        if (_n is null)
        {
            return Of(1 / _q);
        }

        return Of(_d!, _n);
    }

    public Param Div(Param o) => Mul(o.Inverse());

    /// <summary>The value at the parameters (in ring order) set to <paramref name="values"/>.</summary>
    public Rational Evaluate(IReadOnlyList<Rational> values)
    {
        if (_n is null)
        {
            return _q;
        }

        var names = Ring.Variables;
        var point = new (string, Rational)[names.Count];
        for (int i = 0; i < point.Length; i++)
        {
            point[i] = (names[i], values[i]);
        }

        var d = _d!.ValueAt(point);
        if (d.IsZero)
        {
            throw new DivideByZeroException();
        }

        return _n.ValueAt(point) / d;
    }

    public Expression ToExpression()
    {
        if (_n is null)
        {
            return Expression.Constant(_q);
        }

        var n = _n.ToExpression();
        return _d!.IsConstant && _d.LeadingCoefficient.IsOne ? n : n / _d.ToExpression();
    }

    /// <summary>$s$ with $s^2$ equal to this element, if one exists in the field (perfect squares of fractions of polynomials).</summary>
    public Param? Sqrt()
    {
        if (_n is null)
        {
            return RationalSqrt(_q) is { } r ? Of(r) : null;
        }

        var n = PolySqrt(_n);
        var d = PolySqrt(_d!);
        return n is null || d is null ? null : Of(n, d);
    }

    private static Rational? RationalSqrt(Rational q)
    {
        if (q.IsNegative)
        {
            return null;
        }

        var n = ISqrt(q.Numerator);
        var d = ISqrt(q.Denominator);
        return n * n == q.Numerator && d * d == q.Denominator ? new Rational(n, d) : null;
    }

    private static BigInteger ISqrt(BigInteger v)
    {
        if (v < 2)
        {
            return v;
        }

        var x = (BigInteger)Math.Sqrt((double)v);
        while (x * x > v)
        {
            x--;
        }

        while ((x + 1) * (x + 1) <= v)
        {
            x++;
        }

        return x;
    }

    // p = k s² with k a rational square: every factor of s contains a variable v, so s = gcd(p, dp/dv) up to a constant
    private static MultivariatePolynomial<Rational>? PolySqrt(MultivariatePolynomial<Rational> p)
    {
        var ring = p.Ring;
        if (p.IsConstant)
        {
            return RationalSqrt(p.LeadingCoefficient) is { } c ? ring.Constant(c) : null;
        }

        var (lead, k) = p.Terms[0];
        var r = RationalSqrt(k);
        if (r is null)
        {
            return null;
        }

        int nv = ring.Variables.Count;
        if (Enumerable.Range(0, nv).Any(i => lead[i] % 2 != 0))
        {
            return null;
        }

        for (int v = 0; v < nv; v++)
        {
            if (p.DegreeIn(v) == 0)
            {
                continue;
            }

            var dp = ring.Create(p.Terms.Where(t => t.Monomial[v] > 0).Select(t =>
                (new Monomial([.. Enumerable.Range(0, nv).Select(i => t.Monomial[i] - (i == v ? 1 : 0))]), t.Coefficient * t.Monomial[v])));
            if (MultivariateGcd.Gcd(p, dp) is not { } s || s.IsConstant)
            {
                continue;
            }

            if ((s * s * k).Equals(p))
            {
                return s * r.Value;
            }
        }
        return null;
    }
}
