#nullable enable

using System.Collections.Immutable;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Text;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Core.Algebra;

/// <summary>
/// A dense univariate polynomial $p = \sum_{k=0}^{n} p_k x^k$ over a coefficient domain
/// (<see cref="ICoefficientRing{T}"/>), immutable, with coefficients stored lowest degree first and trimmed
/// (the leading coefficient is non-zero; the zero polynomial has no coefficients and degree $-1$).
/// </summary>
/// <remarks>
/// <para>
/// The domain is a value, so the same type serves static witnesses (<c>Polynomial.Of(1, -3, 2)</c> is over
/// $\mathbb{Q}$) and structures chosen at run time ($\mathbb{Z}/n$, number fields, the levels of a differential tower).
/// Arithmetic needs both operands over the same domain (the same instance or equal domains).
/// </para>
/// <para>
/// Equality is coefficient-wise through <see cref="ICoefficientRing{T}.AreEqual"/>; the polynomial carries no variable
/// name, formatting takes one (<c>p.ToLatex("t")</c>). Division $a = q\,b + r$ (<c>/</c>, <c>%</c>) needs a unit as
/// leading coefficient of $b$; gcd, resultant and square-free decomposition live in <see cref="PolyMath"/>.
/// </para>
/// </remarks>
/// <typeparam name="T">The coefficient type.</typeparam>
public sealed class Polynomial<T> : IEquatable<Polynomial<T>>, IMathFormattable
{
    private Polynomial(ICoefficientRing<T> domain, ImmutableArray<T> coefficients)
    {
        Domain = domain;
        Coefficients = coefficients;
    }

    /// <summary>The coefficient domain.</summary>
    public ICoefficientRing<T> Domain { get; }

    // Per-instance cache of domain-specific derived data (integer form and Sturm sequence over Q).
    internal object? DerivedCache;

    /// <summary>The coefficients $p_0, \dots, p_n$, lowest degree first, without trailing zeros.</summary>
    public ImmutableArray<T> Coefficients { get; }

    /// <summary>The degree $n$; $-1$ for the zero polynomial.</summary>
    public int Degree => Coefficients.Length - 1;

    /// <summary>True for the zero polynomial.</summary>
    public bool IsZero => Coefficients.Length == 0;

    /// <summary>True for constants (including zero).</summary>
    public bool IsConstant => Coefficients.Length <= 1;

    /// <summary>The coefficient of a constant polynomial (retraction $R[x] \to R$).</summary>
    public bool TryRetract(out T value)
    {
        value = this[0];
        return IsConstant;
    }

    /// <summary>The coefficient of a constant polynomial (retraction $R[x] \to R$).</summary>
    /// <exception cref="InvalidCastException">The polynomial has degree $\ge 1$.</exception>
    public T Retract() => IsConstant ? this[0] : throw new InvalidCastException($"{this} is not constant.");

    /// <summary>The leading coefficient $p_n$; zero for the zero polynomial.</summary>
    public T LeadingCoefficient => IsZero ? Domain.Zero : Coefficients[^1];

    /// <summary>True if the leading coefficient is $1$.</summary>
    public bool IsMonic => !IsZero && Domain.AreEqual(Coefficients[^1], Domain.One);

    /// <summary>The coefficient $p_k$; zero outside $0 \le k \le n$.</summary>
    public T this[int k] => k >= 0 && k < Coefficients.Length ? Coefficients[k] : Domain.Zero;

    /// <summary>The polynomial with the given coefficients (lowest degree first) over <paramref name="domain"/>; trailing zeros are dropped.</summary>
    public static Polynomial<T> Create(ICoefficientRing<T> domain, ReadOnlySpan<T> coefficients)
    {
        ArgumentNullException.ThrowIfNull(domain);
        int n = coefficients.Length;
        while (n > 0 && domain.IsZero(coefficients[n - 1]))
        {
            n--;
        }

        return new(domain, ImmutableArray.Create(coefficients[..n]));
    }

    /// <summary>The polynomial with the given coefficients over <paramref name="domain"/>.</summary>
    public static Polynomial<T> Create(ICoefficientRing<T> domain, IEnumerable<T> coefficients)
        => Create(domain, coefficients.ToArray().AsSpan());

    // Takes ownership of a fresh array (no copy when nothing is trimmed).
    internal static Polynomial<T> Own(ICoefficientRing<T> domain, T[] coefficients)
    {
        int n = coefficients.Length;
        while (n > 0 && domain.IsZero(coefficients[n - 1]))
        {
            n--;
        }

        if (n < coefficients.Length)
        {
            Array.Resize(ref coefficients, n);
        }

        return new(domain, ImmutableCollectionsMarshal.AsImmutableArray(coefficients));
    }

    /// <summary>The zero polynomial over <paramref name="domain"/>.</summary>
    public static Polynomial<T> ZeroOver(ICoefficientRing<T> domain) => new(domain, []);

    /// <summary>The constant $c$ over <paramref name="domain"/>.</summary>
    public static Polynomial<T> ConstantOver(ICoefficientRing<T> domain, T c) => Create(domain, [c]);

    /// <summary>The monomial $c\,x^k$ over <paramref name="domain"/>.</summary>
    public static Polynomial<T> MonomialOver(ICoefficientRing<T> domain, T c, int k)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(k);
        if (domain.IsZero(c))
        {
            return ZeroOver(domain);
        }

        var a = new T[k + 1];
        Array.Fill(a, domain.Zero);
        a[k] = c;
        return new(domain, ImmutableCollectionsMarshal.AsImmutableArray(a));
    }

    /// <summary>The zero polynomial over this domain.</summary>
    public Polynomial<T> Zero => ZeroOver(Domain);

    /// <summary>The constant $1$ over this domain.</summary>
    public Polynomial<T> One => ConstantOver(Domain, Domain.One);

    /// <summary>The constant $c$ over this domain.</summary>
    public Polynomial<T> Constant(T c) => ConstantOver(Domain, c);

    /// <summary>The value $p(v)$ by Horner's scheme.</summary>
    public T Evaluate(T value)
    {
        var d = Domain;
        var result = d.Zero;
        for (int k = Degree; k >= 0; k--)
        {
            result = d.Add(d.Multiply(result, value), Coefficients[k]);
        }

        return result;
    }

    /// <summary>The formal derivative $p' = \sum_k k\,p_k x^{k-1}$ ($k\,p_k$ is the $k$-fold sum, so it is valid in every characteristic).</summary>
    public Polynomial<T> Derivative()
    {
        if (Degree < 1)
        {
            return Zero;
        }

        var c = new T[Degree];
        for (int k = 1; k <= Degree; k++)
        {
            c[k - 1] = PolyMath.Times(Domain, k, Coefficients[k]);
        }

        return Own(Domain, c);
    }

    /// <summary>The composition $p(q(x))$ by Horner's scheme.</summary>
    public Polynomial<T> Compose(Polynomial<T> q)
    {
        RequireSameDomain(this, q);
        var result = Zero;
        for (int k = Degree; k >= 0; k--)
        {
            result = result * q + Constant(Coefficients[k]);
        }

        return result;
    }

    /// <summary>$c \cdot p$.</summary>
    public Polynomial<T> Scale(T c)
    {
        var d = Domain;
        var r = new T[Coefficients.Length];
        for (int i = 0; i < r.Length; i++)
        {
            r[i] = d.Multiply(c, Coefficients[i]);
        }

        return Own(d, r);
    }

    /// <summary>$p / \operatorname{lc}(p)$; the zero polynomial stays zero. Throws if the leading coefficient is not a unit.</summary>
    public Polynomial<T> MakeMonic()
    {
        if (IsZero || IsMonic)
        {
            return this;
        }

        if (!Domain.TryInverse(LeadingCoefficient, out var inv))
        {
            throw new ArgumentException($"The leading coefficient {LeadingCoefficient} is not a unit.");
        }

        return Scale(inv);
    }

    /// <summary>$p^k$ by repeated squaring ($k \ge 0$).</summary>
    public Polynomial<T> Pow(int k)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(k, nameof(k));
        var result = One;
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

    /// <summary>
    /// Long division $p = q\,b + r$ with $\deg r &lt; \deg b$. Throws <see cref="DivideByZeroException"/> for $b = 0$ and
    /// <see cref="ArgumentException"/> if the leading coefficient of $b$ is not a unit.
    /// </summary>
    public (Polynomial<T> Quotient, Polynomial<T> Remainder) DivRem(Polynomial<T> divisor)
    {
        RequireSameDomain(this, divisor);
        if (divisor.IsZero)
        {
            throw new DivideByZeroException("Division by the zero polynomial.");
        }

        if (!Domain.TryInverse(divisor.LeadingCoefficient, out var inv))
        {
            throw new ArgumentException($"The leading coefficient {divisor.LeadingCoefficient} of the divisor is not a unit.", nameof(divisor));
        }

        var (q, r) = Domain is IPolynomialKernels<T> kernels
            ? kernels.DivRemByUnit(Coefficients.AsSpan(), divisor.Coefficients.AsSpan(), inv)
            : PolyMath.DivRemByUnit(Coefficients.AsSpan(), divisor.Coefficients.AsSpan(), inv, Domain);
        return (Own(Domain, q), Own(Domain, r));
    }

    /// <summary>The polynomial with every coefficient mapped into another domain.</summary>
    public Polynomial<TOut> Map<TOut>(Func<T, TOut> map, ICoefficientRing<TOut> domain)
    {
        var r = new TOut[Coefficients.Length];
        for (int i = 0; i < r.Length; i++)
        {
            r[i] = map(Coefficients[i]);
        }

        return Polynomial<TOut>.Own(domain, r);
    }

    /// <summary>$p + q$.</summary>
    public static Polynomial<T> operator +(Polynomial<T> p, Polynomial<T> q)
    {
        RequireSameDomain(p, q);
        var d = p.Domain;
        int n = Math.Max(p.Coefficients.Length, q.Coefficients.Length);
        var c = new T[n];
        for (int i = 0; i < n; i++)
        {
            c[i] = i >= p.Coefficients.Length ? q.Coefficients[i] : i >= q.Coefficients.Length ? p.Coefficients[i] : d.Add(p.Coefficients[i], q.Coefficients[i]);
        }

        return Own(d, c);
    }

    /// <summary>$p - q$.</summary>
    public static Polynomial<T> operator -(Polynomial<T> p, Polynomial<T> q)
    {
        RequireSameDomain(p, q);
        var d = p.Domain;
        int n = Math.Max(p.Coefficients.Length, q.Coefficients.Length);
        var c = new T[n];
        for (int i = 0; i < n; i++)
        {
            c[i] = i >= p.Coefficients.Length ? d.Negate(q.Coefficients[i]) : i >= q.Coefficients.Length ? p.Coefficients[i] : d.Subtract(p.Coefficients[i], q.Coefficients[i]);
        }

        return Own(d, c);
    }

    /// <summary>$-p$.</summary>
    public static Polynomial<T> operator -(Polynomial<T> p)
    {
        var c = new T[p.Coefficients.Length];
        for (int i = 0; i < c.Length; i++)
        {
            c[i] = p.Domain.Negate(p.Coefficients[i]);
        }

        return Own(p.Domain, c);
    }

    /// <summary>$p \cdot q$ (schoolbook below <see cref="PolyMath.KaratsubaThreshold"/> coefficients, Karatsuba above).</summary>
    public static Polynomial<T> operator *(Polynomial<T> p, Polynomial<T> q)
    {
        RequireSameDomain(p, q);
        if (p.IsZero || q.IsZero)
        {
            return p.Zero;
        }

        return Own(p.Domain, p.Domain is IPolynomialKernels<T> kernels
            ? kernels.Multiply(p.Coefficients.AsSpan(), q.Coefficients.AsSpan())
            : PolyMath.Multiply(p.Coefficients.AsSpan(), q.Coefficients.AsSpan(), p.Domain));
    }

    /// <summary>$p + c$.</summary>
    public static Polynomial<T> operator +(Polynomial<T> p, T c) => p + p.Constant(c);

    /// <summary>$c + p$.</summary>
    public static Polynomial<T> operator +(T c, Polynomial<T> p) => p.Constant(c) + p;

    /// <summary>$p - c$.</summary>
    public static Polynomial<T> operator -(Polynomial<T> p, T c) => p - p.Constant(c);

    /// <summary>$c - p$.</summary>
    public static Polynomial<T> operator -(T c, Polynomial<T> p) => p.Constant(c) - p;

    /// <summary>$c \cdot p$.</summary>
    public static Polynomial<T> operator *(T c, Polynomial<T> p) => p.Scale(c);

    /// <summary>$p \cdot c$.</summary>
    public static Polynomial<T> operator *(Polynomial<T> p, T c) => p.Scale(c);

    /// <summary>The quotient of the long division (see <see cref="DivRem"/>).</summary>
    public static Polynomial<T> operator /(Polynomial<T> p, Polynomial<T> q) => p.DivRem(q).Quotient;

    /// <summary>The remainder of the long division (see <see cref="DivRem"/>).</summary>
    public static Polynomial<T> operator %(Polynomial<T> p, Polynomial<T> q) => p.DivRem(q).Remainder;

    /// <summary>True if the domains agree and the coefficients are equal in the domain.</summary>
    public bool Equals(Polynomial<T>? other)
    {
        if (other is null)
        {
            return false;
        }

        if (ReferenceEquals(this, other))
        {
            return true;
        }

        if (!SameDomain(Domain, other.Domain) || Coefficients.Length != other.Coefficients.Length)
        {
            return false;
        }

        for (int i = 0; i < Coefficients.Length; i++)
        {
            if (!Domain.AreEqual(Coefficients[i], other.Coefficients[i]))
            {
                return false;
            }
        }

        return true;
    }

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is Polynomial<T> p && Equals(p);

    /// <summary>The hash of the coefficients over canonical domains, else only of the degree.</summary>
    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(Degree);
        if (Domain.IsCanonical)
        {
            foreach (var c in Coefficients)
            {
                hash.Add(c);
            }
        }

        return hash.ToHashCode();
    }

    /// <summary>Equality (see <see cref="Equals(Polynomial{T})"/>).</summary>
    public static bool operator ==(Polynomial<T>? left, Polynomial<T>? right) => left is null ? right is null : left.Equals(right);

    /// <summary>Inequality.</summary>
    public static bool operator !=(Polynomial<T>? left, Polynomial<T>? right) => !(left == right);

    /// <summary>The polynomial in the variable $x$, highest degree first, e.g. <c>x^2 - 3x + 2</c>.</summary>
    public override string ToString() => Format("x", latex: false);

    /// <summary>The polynomial in the given variable.</summary>
    public string ToString(string variable) => Format(variable, latex: false);

    /// <summary>The polynomial as LaTeX in the variable $x$.</summary>
    public string ToLatex() => Format("x", latex: true);

    /// <summary>The polynomial as LaTeX in the given variable.</summary>
    public string ToLatex(string variable) => Format(variable, latex: true);

    private string Format(string variable, bool latex)
    {
        if (IsZero)
        {
            return "0";
        }

        var d = Domain;
        var formatter = d as ICoefficientFormatter<T>;
        var sb = new StringBuilder();
        for (int k = Degree; k >= 0; k--)
        {
            var c = Coefficients[k];
            if (d.IsZero(c))
            {
                continue;
            }

            bool negative = formatter?.IsNegative(c) ?? IsNegative(c);
            var magnitude = negative ? d.Negate(c) : c;
            if (sb.Length == 0)
            {
                sb.Append(negative ? "-" : "");
            }
            else
            {
                sb.Append(negative ? " - " : " + ");
            }

            string power = k == 0 ? "" : k == 1 ? variable : latex ? $"{variable}^{{{k}}}" : $"{variable}^{k}";
            if (k > 0 && d.AreEqual(magnitude, d.One)) { sb.Append(power); continue; }
            bool compound;
            string text = formatter is not null ? formatter.Format(magnitude, latex, out compound) : FormatCoefficient(magnitude, latex, out compound);
            if (k > 0 && compound)
            {
                text = latex ? $@"\left({text}\right)" : $"({text})";
            }

            sb.Append(text);
            if (k > 0)
            {
                sb.Append(latex ? " " : "").Append(power);
            }
        }
        return sb.ToString();
    }

    internal static bool IsNegative(T c) => c switch
    {
        Rational r => r < 0,
        double x => x < 0,
        decimal m => m < 0,
        int i => i < 0,
        long l => l < 0,
        BigInteger b => b.Sign < 0,
        _ => false,
    };

    internal static string FormatCoefficient(T c, bool latex, out bool compound)
    {
        string text;
        switch (c)
        {
            case Rational r:
                text = latex ? LatexFormatter.Format(r) : r.ToString();
                compound = !latex && !r.IsInteger;
                return text;
            case IMathFormattable m when latex:
                text = m.ToLatex();
                break;
            default:
                text = c?.ToString() ?? "";
                break;
        }
        // an expression such as a^2 needs brackets before the power of the variable, too
        compound = text.Contains(' ') || text.Contains('/') || (c is Expressions.Expression && text.Contains('^'));
        return text;
    }

    internal static bool SameDomain(ICoefficientRing<T> a, ICoefficientRing<T> b) => ReferenceEquals(a, b) || a.Equals(b);

    internal static void RequireSameDomain(Polynomial<T> p, Polynomial<T> q)
    {
        if (!SameDomain(p.Domain, q.Domain))
        {
            throw new ArgumentException($"The polynomials are over different coefficient domains ({p.Domain} and {q.Domain}).");
        }
    }
}

/// <summary>Factories for <see cref="Polynomial{T}"/> with the default domain of the coefficient type.</summary>
public static partial class Polynomial
{
    /// <summary>The polynomial $\sum_k c_k x^k$ over $\mathbb{Q}$ (coefficients lowest degree first).</summary>
    public static Polynomial<Rational> Of(params ReadOnlySpan<Rational> coefficients)
        => Polynomial<Rational>.Create(WitnessField<Rational, FieldOf<Rational>>.Instance, coefficients);

    /// <summary>The polynomial over the approximate reals (<c>double</c> with a tolerance-free zero test).</summary>
    public static Polynomial<double> Approx(params ReadOnlySpan<double> coefficients)
        => Polynomial<double>.Create(WitnessField<double, ApproxField<double>>.Instance, coefficients);

    /// <summary>The polynomial over a type that is its own field (<c>GF&lt;P7&gt;</c>, <see cref="Complex"/>, …).</summary>
    public static Polynomial<T> Of<T>(params ReadOnlySpan<T> coefficients) where T : IFieldElement<T>
        => Polynomial<T>.Create(WitnessField<T, ElementField<T>>.Instance, coefficients);

    /// <summary>The polynomial over the domain <paramref name="domain"/>.</summary>
    public static Polynomial<T> Over<T>(ICoefficientRing<T> domain, params ReadOnlySpan<T> coefficients)
        => Polynomial<T>.Create(domain, coefficients);

    /// <summary>The variable $x$ over $\mathbb{Q}$.</summary>
    public static Polynomial<Rational> X => Of(0, 1);

    /// <summary>The variable $x$ over <paramref name="domain"/>.</summary>
    public static Polynomial<T> XOver<T>(ICoefficientRing<T> domain) => Polynomial<T>.MonomialOver(domain, domain.One, 1);
}
