#nullable enable

using System.Numerics;
using AxiomSharp.Core.Algebra;

namespace AxiomSharp.Core.NumberSystems;

/// <summary>
/// A complex number $z = a + bi$ over any field <typeparamref name="T"/> of components: exact for
/// <see cref="Rational"/> (the Gaussian rationals $\mathbb{Q}(i)$), lazily exact for <see cref="Real"/>, approximate for
/// <c>double</c>.
/// </summary>
/// <remarks>
/// <para>
/// Field operations ($+ - \times \div$, unary minus) are exact whenever the component field is; the quotient uses
/// $z_1/z_2 = z_1\overline{z_2}/|z_2|^2$ with the exact $|z|^2 = a^2 + b^2$ (<see cref="NormSquared"/>).
/// The type is an <see cref="IFieldElement{TSelf}"/>, so <c>Matrix&lt;ComplexOf&lt;Rational&gt;&gt;</c> has
/// <c>Det</c>, <c>Inverse()</c>, <c>Solve</c> and <c>Rank</c>. Absolute value, argument and polar form need square roots
/// and the arctangent and exist, like roots, exponential, logarithm and the trigonometric functions, for <see cref="Real"/> and floating point
/// (extension members of <see cref="ComplexFunctions"/>). With floating-point components elimination pivots on the largest modulus with a tolerance,
/// as for <see cref="System.Numerics.Complex"/>.
/// </para>
/// <para>
/// <c>default(ComplexOf&lt;Rational&gt;)</c> equals <see cref="Zero"/> (<c>default(Rational)</c> is 0). <c>ComplexOf&lt;double&gt;</c> equality is component-wise <c>double</c> equality (NaN != NaN).
/// The type is an <c>INumberBase</c> for generic .NET code. There is no ordering, because no order of $\mathbb{C}$ is compatible with the arithmetic.
/// </para>
/// </remarks>
/// <typeparam name="T">The component field (<see cref="Rational"/>, <see cref="Real"/>, <c>double</c>, ...).</typeparam>
/// <param name="Re">The real part.</param>
/// <param name="Im">The imaginary part.</param>
public readonly partial record struct ComplexOf<T>(T Re, T Im) :
    IFieldElement<ComplexOf<T>>,
    IFormattable,
    Expressions.IMathFormattable,
    IParsable<ComplexOf<T>>
    where T : INumberBase<T>, IDivisionOperators<T, T, T>, ISubtractionOperators<T, T, T>
{
    /// <summary>$0 + 0i$.</summary>
    public static ComplexOf<T> Zero => new(T.Zero, T.Zero);

    /// <summary>$1 + 0i$.</summary>
    public static ComplexOf<T> One => new(T.One, T.Zero);

    /// <summary>The imaginary unit $i = 0 + 1i$.</summary>
    public static ComplexOf<T> I => new(T.Zero, T.One);

    /// <summary>Creates $a + 0i$.</summary>
    public ComplexOf(T re) : this(re, T.Zero) { }

    /// <inheritdoc/>
    public static ComplexOf<T> AdditiveIdentity => Zero;

    /// <inheritdoc/>
    public static ComplexOf<T> MultiplicativeIdentity => One;

    /// <summary>True for $0 + 0i$.</summary>
    public bool IsZero => T.IsZero(Re) && T.IsZero(Im);

    /// <summary>True when the imaginary part is zero.</summary>
    public bool IsReal => T.IsZero(Im);

    /// <summary>The conjugate $\overline{z} = a - bi$.</summary>
    public ComplexOf<T> Conjugate() => new(Re, T.Zero - Im);

    /// <summary>$|z|^2 = a^2 + b^2$, exact in an exact component field (no square root).</summary>
    public T NormSquared => Re * Re + Im * Im;

    /// <summary>The reciprocal $\overline{z}/|z|^2$ ($z \ne 0$).</summary>
    public ComplexOf<T> Reciprocal() => One / this;

    /// <summary>$z^n$ for any integer $n$ by repeated squaring (negative $n$ through the reciprocal; $0^0 = 1$).</summary>
    public ComplexOf<T> Pow(int n)
    {
        if (n < 0)
        {
            return Reciprocal().Pow(checked(-n));
        }

        ComplexOf<T> result = One, b = this;
        uint e = (uint)n;
        while (e != 0)
        {
            if ((e & 1) != 0)
            {
                result *= b;
            }

            e >>= 1;
            if (e != 0)
            {
                b *= b;
            }
        }
        return result;
    }

    /// <summary>$a \mapsto a + 0i$.</summary>
    public static implicit operator ComplexOf<T>(T re) => new(re, T.Zero);

    /// <summary>$n \mapsto n + 0i$.</summary>
    public static implicit operator ComplexOf<T>(int n) => new(T.CreateChecked(n), T.Zero);

    /// <summary>$z_1 + z_2$.</summary>
    public static ComplexOf<T> operator +(ComplexOf<T> a, ComplexOf<T> b) => new(a.Re + b.Re, a.Im + b.Im);

    /// <summary>$z_1 - z_2$.</summary>
    public static ComplexOf<T> operator -(ComplexOf<T> a, ComplexOf<T> b) => new(a.Re - b.Re, a.Im - b.Im);

    /// <summary>$-z$.</summary>
    public static ComplexOf<T> operator -(ComplexOf<T> a) => new(T.Zero - a.Re, T.Zero - a.Im);

    /// <summary>$z_1 z_2 = (a_1a_2 - b_1b_2) + (a_1b_2 + a_2b_1)i$.</summary>
    public static ComplexOf<T> operator *(ComplexOf<T> a, ComplexOf<T> b)
        => new(a.Re * b.Re - a.Im * b.Im, a.Re * b.Im + a.Im * b.Re);

    /// <summary>$z_1/z_2 = z_1\overline{z_2}/|z_2|^2$ ($z_2 \ne 0$).</summary>
    public static ComplexOf<T> operator /(ComplexOf<T> a, ComplexOf<T> b)
    {
        T d = b.NormSquared;
        return new((a.Re * b.Re + a.Im * b.Im) / d, (a.Im * b.Re - a.Re * b.Im) / d);
    }

    /// <summary>Formats as <c>a + bi</c>, <c>a - bi</c>, <c>a</c>, <c>bi</c> or <c>i</c> (components via their own <c>ToString</c>).</summary>
    public override string ToString() => Format(static v => v.ToString() ?? "");

    /// <inheritdoc/>
    public string ToString(string? format, IFormatProvider? formatProvider)
        => Format(v => v.ToString(format, formatProvider));

    /// <summary>LaTeX of the form <c>a + bi</c> (<see cref="Rational"/> as <c>\frac</c>, other components with their own <c>ToLatex</c>).</summary>
    public string ToLatex() => Format(static v => v switch
    {
        Rational r when !r.Denominator.IsOne
            => (r.Numerator.Sign < 0 ? "-" : "") + "\\frac{" + BigInteger.Abs(r.Numerator) + "}{" + r.Denominator + "}",
        Expressions.IMathFormattable x => x.ToLatex(),
        _ => v.ToString() ?? "",
    });

    private string Format(Func<T, string> f)
    {
        if (T.IsZero(Im))
        {
            return f(Re);
        }

        bool neg = T.IsNegative(Im);
        T abs = neg ? T.Zero - Im : Im;
        string absText = f(abs);
        string imText = abs == T.One ? "i" : (absText.Contains('+') || absText.Contains(' ') || absText.Contains('-')
            ? "(" + absText + ")i" : absText + "i");
        if (T.IsZero(Re))
        {
            return (neg ? "-" : "") + imText;
        }

        return f(Re) + (neg ? " - " : " + ") + imText;
    }

    /// <summary>Parses <c>a</c>, <c>bi</c>, <c>a+bi</c>, <c>a-bi</c> (spaces ignored; components in the component type's syntax).</summary>
    public static ComplexOf<T> Parse(string s, IFormatProvider? provider = null)
        => TryParse(s, provider, out var r) ? r : throw new FormatException($"'{s}' is not a complex number.");

    /// <summary>Tries to parse (see <see cref="Parse(string, IFormatProvider?)"/>).</summary>
    public static bool TryParse(string? s, IFormatProvider? provider, out ComplexOf<T> result)
    {
        result = Zero;
        if (s is null)
        {
            return false;
        }

        s = s.Replace(" ", "");
        if (s.Length == 0)
        {
            return false;
        }

        if (s[^1] != 'i')
        {
            if (!T.TryParse(s, provider, out var re))
            {
                return false;
            }

            result = new(re, T.Zero);
            return true;
        }
        string body = s[..^1];
        int split = -1;
        for (int k = body.Length - 1; k > 0; k--)
        {
            if ((body[k] == '+' || body[k] == '-') && body[k - 1] != 'e' && body[k - 1] != 'E') { split = k; break; }
        }

        string imText = split < 0 ? body : body[split..];
        if (imText is "" or "+")
        {
            imText = "1";
        }
        else if (imText == "-")
        {
            imText = "-1";
        }

        if (!T.TryParse(imText, provider, out var im))
        {
            return false;
        }

        T real = T.Zero;
        if (split > 0 && !T.TryParse(body[..split], provider, out real!))
        {
            return false;
        }

        result = new(real, im);
        return true;
    }
}
