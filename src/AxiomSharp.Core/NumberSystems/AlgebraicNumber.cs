#nullable enable

using AxiomSharp.Core.Expressions;
using Expression = AxiomSharp.Core.Expressions.Expression;

namespace AxiomSharp.Core.NumberSystems;

/// <summary>
/// Exact element $z = (a + b\sqrt{d}) + i\,(c + e\sqrt{d})$ of the field $\mathbb{Q}(\sqrt{d}, i)$ with rational $a, b, c, e$ and a
/// positive rational $d$ that is not a square (for $d = 1$ the surd parts are zero and $z$ lies in $\mathbb{Q}(i)$).
/// </summary>
/// <remarks>
/// <para>Every root of a quadratic with rational coefficients, and every root of a quartic that splits over such a field
/// (for example $x^4 + 1$ with roots $\tfrac{\sqrt2}{2}(\pm 1 \pm i)$), is an element of this form. Field operations are exact:
/// the product uses $(\sqrt d)^2 = d$ and $i^2 = -1$, the reciprocal multiplies by the conjugates,</para>
/// $$ \frac1z = \frac{\bar z}{z\bar z}, \qquad z\bar z = n_0 + n_1\sqrt d, \qquad \frac{1}{n_0 + n_1\sqrt d} = \frac{n_0 - n_1\sqrt d}{n_0^2 - d\,n_1^2} . $$
/// <para>Two numbers with surd parts can only be combined if they use the same $d$ (otherwise the result would leave the field).</para>
/// </remarks>
public readonly record struct AlgebraicNumber(Rational A, Rational B, Rational C, Rational E, Rational D) : IMathFormattable,
    global::AxiomSharp.Core.Algebra.IFieldElement<AlgebraicNumber>
{
    /// <summary>The rational number <paramref name="r"/>.</summary>
    public static AlgebraicNumber Of(Rational r) => new(r, Rational.Zero, Rational.Zero, Rational.Zero, Rational.One);

    /// <summary>The Gaussian rational $re + i\,im$.</summary>
    public static AlgebraicNumber Gaussian(Rational re, Rational im) => new(re, Rational.Zero, im, Rational.Zero, Rational.One);

    /// <summary>The rational complex number <paramref name="z"/>.</summary>
    public static AlgebraicNumber Of(ComplexOf<Rational> z) => Gaussian(z.Re, z.Im);

    /// <summary>$0$.</summary>
    public static AlgebraicNumber Zero => Of(Rational.Zero);

    /// <summary>$1$.</summary>
    public static AlgebraicNumber One => Of(Rational.One);

    /// <summary>$0$, the additive identity (BCL generic math).</summary>
    public static AlgebraicNumber AdditiveIdentity => Zero;

    /// <summary>$1$, the multiplicative identity (BCL generic math).</summary>
    public static AlgebraicNumber MultiplicativeIdentity => One;

    /// <summary>The imaginary unit $i$.</summary>
    public static AlgebraicNumber I => Gaussian(Rational.Zero, Rational.One);

    /// <summary>Creates the number and normalises $d$ to $1$ when there are no surd parts (so equal numbers compare equal).</summary>
    public static AlgebraicNumber Make(Rational a, Rational b, Rational c, Rational e, Rational d)
        => b.IsZero && e.IsZero ? new(a, Rational.Zero, c, Rational.Zero, Rational.One) : new(a, b, c, e, d);

    private bool HasSurd => !B.IsZero || !E.IsZero;

    /// <summary>True for $0$.</summary>
    public bool IsZero => A.IsZero && B.IsZero && C.IsZero && E.IsZero;

    /// <summary>True if the imaginary part $c + e\sqrt d$ is zero.</summary>
    public bool IsReal => C.IsZero && E.IsZero;

    /// <summary>True if the number is rational.</summary>
    public bool IsRational => IsReal && B.IsZero;

    /// <summary>True if the number lies in $\mathbb{Q}(i)$ (no surd parts).</summary>
    public bool IsGaussian => !HasSurd;

    /// <summary>Sign of the real part $a + b\sqrt d$ (exact).</summary>
    public int RealSign => SurdSign(A, B, D);

    /// <summary>Sign of the imaginary part $c + e\sqrt d$ (exact).</summary>
    public int ImaginarySign => SurdSign(C, E, D);

    /// <summary>The $d$ of the field: <c>D</c> if the number has surd parts, otherwise $1$.</summary>
    public Rational Field => HasSurd ? D : Rational.One;

    private static Rational Common(AlgebraicNumber x, AlgebraicNumber y)
    {
        if (x.HasSurd && y.HasSurd && x.D != y.D)
        {
            throw new InvalidOperationException("Algebraic numbers from different quadratic fields cannot be combined.");
        }

        return x.HasSurd ? x.D : y.HasSurd ? y.D : (x.D != Rational.One ? x.D : y.D);
    }

    /// <summary>Sum.</summary>
    public static AlgebraicNumber operator +(AlgebraicNumber x, AlgebraicNumber y)
        => Make(x.A + y.A, x.B + y.B, x.C + y.C, x.E + y.E, Common(x, y));

    /// <summary>Difference.</summary>
    public static AlgebraicNumber operator -(AlgebraicNumber x, AlgebraicNumber y)
        => Make(x.A - y.A, x.B - y.B, x.C - y.C, x.E - y.E, Common(x, y));

    /// <summary>Negation.</summary>
    public static AlgebraicNumber operator -(AlgebraicNumber x) => Make(-x.A, -x.B, -x.C, -x.E, x.D);

    /// <summary>Product, using $(\sqrt d)^2 = d$ and $i^2 = -1$.</summary>
    public static AlgebraicNumber operator *(AlgebraicNumber x, AlgebraicNumber y)
    {
        var d = Common(x, y);
        return Make(
            x.A * y.A + d * x.B * y.B - x.C * y.C - d * x.E * y.E,
            x.A * y.B + x.B * y.A - x.C * y.E - x.E * y.C,
            x.A * y.C + d * x.B * y.E + x.C * y.A + d * x.E * y.B,
            x.A * y.E + x.B * y.C + x.C * y.B + x.E * y.A,
            d);
    }

    /// <summary>Product with a rational.</summary>
    public static AlgebraicNumber operator *(Rational r, AlgebraicNumber x) => Make(r * x.A, r * x.B, r * x.C, r * x.E, x.D);

    /// <summary>Quotient.</summary>
    public static AlgebraicNumber operator /(AlgebraicNumber x, AlgebraicNumber y) => x * y.Reciprocal();

    /// <summary>A rational converts implicitly.</summary>
    public static implicit operator AlgebraicNumber(Rational r) => Of(r);

    /// <summary>An integer converts implicitly.</summary>
    public static implicit operator AlgebraicNumber(int r) => Of(new Rational(r));

    /// <summary>$1/z = \bar z / (z\bar z)$, where $z\bar z = n_0 + n_1\sqrt d$ is inverted by $(n_0 - n_1\sqrt d)/(n_0^2 - d n_1^2)$.</summary>
    /// <exception cref="DivideByZeroException">The number is zero.</exception>
    public AlgebraicNumber Reciprocal()
    {
        if (IsZero)
        {
            throw new DivideByZeroException("Division by the algebraic number 0.");
        }

        var n0 = A * A + D * B * B + C * C + D * E * E;
        var n1 = 2 * (A * B + C * E);
        var norm = n0 * n0 - D * n1 * n1;
        var inv = new AlgebraicNumber(n0 / norm, -n1 / norm, Rational.Zero, Rational.Zero, D);
        return Conjugate() * inv;
    }

    /// <summary>Complex conjugate $\bar z$.</summary>
    public AlgebraicNumber Conjugate() => Make(A, B, -C, -E, D);

    /// <summary>The field automorphism $\sqrt d \mapsto -\sqrt d$.</summary>
    public AlgebraicNumber FlipSurd() => Make(A, -B, C, -E, D);

    /// <summary>Integer power by repeated squaring (negative exponents through the reciprocal).</summary>
    public AlgebraicNumber Pow(int n)
    {
        if (n < 0)
        {
            return Reciprocal().Pow(-n);
        }

        if (n == 0)
        {
            return One with { D = D };
        }
        // No multiplication by the initial 1 and no squaring after the highest bit
        // (Make gives the same normal form as the former product 1 * b).
        AlgebraicNumber? r = null;
        var b = this;
        while (true)
        {
            if ((n & 1) == 1)
            {
                r = r is { } acc ? acc * b : Make(b.A, b.B, b.C, b.E, b.D);
            }

            n >>= 1;
            if (n == 0)
            {
                return r!.Value;
            }

            b *= b;
        }
    }

    /// <summary>Real part $a + b\sqrt d$.</summary>
    public AlgebraicNumber Re => Make(A, B, Rational.Zero, Rational.Zero, D);

    /// <summary>Imaginary part $c + e\sqrt d$.</summary>
    public AlgebraicNumber Im => Make(C, E, Rational.Zero, Rational.Zero, D);

    /// <summary>$|z|^2 = z\bar z$ (real).</summary>
    public AlgebraicNumber AbsSquared => this * Conjugate();

    /// <summary>Floating-point value (for ordering and for choosing among candidates only).</summary>
    public System.Numerics.Complex ToComplex()
    {
        var sd = Math.Sqrt(D.ToDouble());
        return new System.Numerics.Complex(A.ToDouble() + B.ToDouble() * sd, C.ToDouble() + E.ToDouble() * sd);
    }

    /// <summary>
    /// Rational approximation of the real and imaginary part, accurate to <paramref name="digits"/> decimals; a part below
    /// about $10^{-5}$ keeps <paramref name="digits"/> digits relative to its size, so only an exact zero gives 0.
    /// </summary>
    public ComplexOf<Rational> Approximate(int digits = 30)
    {
        if (!HasSurd)
        {
            return new ComplexOf<Rational>(A, C);
        }

        return new ComplexOf<Rational>(ApproximateSurd(A, B, D, digits), ApproximateSurd(C, E, D, digits));
    }

    /// <summary>$x + y\sqrt d$; the precision of the root is doubled while a cancellation against $x$ spoils the result.</summary>
    private static Rational ApproximateSurd(Rational x, Rational y, Rational d, int digits)
    {
        if (y.IsZero)
        {
            return RationalMath.RoundRelative(x, digits);
        }

        if (SurdSign(x, y, d) == 0)
        {
            return Rational.Zero;
        }

        var scale = Rational.Pow(10, Math.Max(digits, 0));
        for (int work = Math.Max(digits, 0) + 4; ; work = checked(2 * work))
        {
            // the root is off by less than 10^-work
            var value = x + y * RationalMath.Sqrt(d, work);
            var size = Rational.Abs(value);
            if (Rational.Abs(y) * scale <= (size < Rational.One ? size : Rational.One) * Rational.Pow(10, work))
            {
                return RationalMath.RoundRelative(value, digits);
            }
        }
    }

    /// <summary>Exact comparison of two real numbers of the same field (by the sign of the difference).</summary>
    public static int CompareReal(AlgebraicNumber x, AlgebraicNumber y) => (x - y).RealSign;

    /// <summary>Sign of $x + y\sqrt d$, decided exactly by comparing $x^2$ with $d y^2$.</summary>
    public static int SurdSign(Rational x, Rational y, Rational d)
    {
        int sx = x.Numerator.Sign, sy = y.Numerator.Sign;
        if (sy == 0)
        {
            return sx;
        }

        if (sx == 0 || sx == sy)
        {
            return sy;
        }

        var cmp = (x * x).CompareTo(d * y * y);
        return cmp > 0 ? sx : cmp < 0 ? sy : 0;
    }

    /// <summary>Real part as an expression $a + b\sqrt d$.</summary>
    public Expression RealExpression() => SurdExpression(A, B, D);

    /// <summary>Imaginary part as an expression $c + e\sqrt d$.</summary>
    public Expression ImaginaryExpression() => SurdExpression(C, E, D);

    /// <summary>
    /// The number as an expression: $a + b\sqrt d$ for a real number, otherwise $(a + b\sqrt d) + (c + e\sqrt d)\,i$ with the
    /// variable <c>i</c> (or <paramref name="imaginaryUnit"/>) as imaginary unit, the convention of the equation solver.
    /// </summary>
    public Expression ToExpression(Expression? imaginaryUnit = null)
    {
        var re = RealExpression();
        if (IsReal)
        {
            return re;
        }

        var i = imaginaryUnit ?? Expression.Variable("i");
        var im = ImaginaryExpression();
        Expression imTerm = im is ConstantExpression { Value: var v } && v.IsOne ? i
            : im is ConstantExpression { Value: var w } && w == Rational.NegativeOne ? -i
            : im * i;
        if (A.IsZero && B.IsZero)
        {
            return imTerm;
        }

        return re + imTerm;
    }

    /// <summary>$x + y\sqrt d$ as an expression (a constant if $y = 0$).</summary>
    public static Expression SurdExpression(Rational x, Rational y, Rational d)
    {
        if (y.IsZero)
        {
            return Expression.Constant(x);
        }

        var root = Expression.Sqrt(Expression.Constant(d));
        Expression surd = y.IsOne ? root : y == Rational.NegativeOne ? -root : Expression.Constant(y) * root;
        if (x.IsZero)
        {
            return surd;
        }

        return y.IsNegative
            ? Expression.Constant(x) - (y == Rational.NegativeOne ? root : Expression.Constant(-y) * root)
            : Expression.Constant(x) + surd;
    }

    private static string SurdLatex(Rational x, Rational y, Rational d)
    {
        if (y.IsZero)
        {
            return LatexFormatter.Format(x);
        }

        var abs = Rational.Abs(y);
        var root = $@"\sqrt{{{LatexFormatter.Format(d)}}}";
        var surd = abs.IsOne ? root : $"{LatexFormatter.Format(abs)}{root}";
        if (x.IsZero)
        {
            return y.IsNegative ? "-" + surd : surd;
        }

        return $"{LatexFormatter.Format(x)} {(y.IsNegative ? "-" : "+")} {surd}";
    }

    /// <summary>LaTeX of the number, with $i$ for the imaginary unit.</summary>
    public string ToLatex()
    {
        var re = SurdLatex(A, B, D);
        if (IsReal)
        {
            return re;
        }

        string im;
        if (E.IsZero)
        {
            im = C.IsOne ? "i" : C == Rational.NegativeOne ? "-i" : $@"{LatexFormatter.Format(C)}\,i";
        }
        else if (C.IsZero)
        {
            im = $@"{SurdLatex(C, E, D)}\,i";
        }
        else
        {
            im = $@"\left({SurdLatex(C, E, D)}\right) i";
        }

        if (A.IsZero && B.IsZero)
        {
            return im;
        }

        return im.StartsWith('-') ? $"{re} - {im[1..]}" : $"{re} + {im}";
    }

    /// <inheritdoc />
    public override string ToString() => ToLatex();
}
