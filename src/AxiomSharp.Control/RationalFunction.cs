using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Control;

/// <summary>A quotient of two polynomials over $\mathbb{Q}$ in one parameter (the gain $K$ or the Routh symbol $\varepsilon$), always in lowest terms.</summary>
internal readonly struct Rf
{
    public Polynomial<Rational> Num { get; }
    public Polynomial<Rational> Den { get; }

    private Rf(Polynomial<Rational> num, Polynomial<Rational> den, bool reduced)
    {
        if (!reduced && !num.IsZero)
        {
            Polynomial<Rational> g;
            using (Steps.Suppress())
            {
                g = PolyMath.Gcd(num, den);
            }

            if (!g.IsConstant) { num /= g; den /= g; }
        }
        if (num.IsZero)
        {
            den = Polynomial.Of(1);
        }
        // monic denominator, so equal quotients have equal representations
        var lc = den.LeadingCoefficient;
        if (!lc.IsOne) { num = num.Scale(Rational.One / lc); den = den.Scale(Rational.One / lc); }
        Num = num;
        Den = den;
    }

    public Rf(Polynomial<Rational> num, Polynomial<Rational> den) : this(num, den, false) { }

    public static Rf Of(Rational c) => new(Polynomial.Of(c), Polynomial.Of(1), true);
    public static Rf Parameter { get; } = new(Polynomial.X, Polynomial.Of(1), true);
    public static Rf Zero { get; } = Of(Rational.Zero);

    public bool IsZero => Num.IsZero;
    public bool IsConstant => Num.IsConstant && Den.IsConstant;

    public static Rf operator +(Rf a, Rf b) => new(a.Num * b.Den + b.Num * a.Den, a.Den * b.Den);
    public static Rf operator -(Rf a, Rf b) => new(a.Num * b.Den - b.Num * a.Den, a.Den * b.Den);
    public static Rf operator *(Rf a, Rf b) => new(a.Num * b.Num, a.Den * b.Den);
    public static Rf operator /(Rf a, Rf b) => b.IsZero ? throw new DivideByZeroException() : new(a.Num * b.Den, a.Den * b.Num);

    /// <summary>The sign of the quotient for a small positive parameter (limit $\varepsilon \to 0^{+}$): the sign of the lowest non-zero coefficient of each part.</summary>
    public int SignAtZeroPlus()
    {
        if (IsZero)
        {
            return 0;
        }

        return Lowest(Num) * Lowest(Den);

        static int Lowest(Polynomial<Rational> p)
        {
            for (int k = 0; k <= p.Degree; k++)
            {
                if (!p[k].IsZero)
                {
                    return p[k].IsNegative ? -1 : 1;
                }
            }

            return 0;
        }
    }

    public Expression ToExpression(string variable)
    {
        var v = Expression.Variable(variable);
        var n = Num.ToExpression(v);
        return Den.IsConstant && Den[0].IsOne ? n : n / Den.ToExpression(v);
    }
}
