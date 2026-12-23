#nullable enable

using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Core.Algebra;

/// <summary>
/// A formal power series $f = \sum_{n \ge 0} f_n x^n$ over a coefficient domain, with lazily computed, memoised
/// coefficients (a <see cref="LazySequence{T}"/>). Sums, products and quotients are again lazy: asking for $f_n$
/// computes exactly the coefficients it needs.
/// </summary>
/// <remarks>
/// <para>Arithmetic over any ring: $(f g)_n = \sum_{k=0}^{n} f_k g_{n-k}$ (Cauchy product). The reciprocal needs a unit
/// $f_0$: $g_0 = f_0^{-1}$, $g_n = -f_0^{-1} \sum_{k=1}^{n} f_k g_{n-k}$.</para>
/// <para>Over a field of characteristic zero (division by $n$): derivative and integral, and the transcendental
/// functions as solutions of their differential equations: $g = e^{f}$ with $f_0 = 0$ from $g' = f' g$, i.e.
/// $n g_n = \sum_{k=1}^{n} k f_k g_{n-k}$; $\ln f = \int f'/f$ with $f_0 = 1$; $g = \sqrt{f}$ with $f_0 = 1$ from
/// $g^2 = f$, i.e. $2 g_n = f_n - \sum_{k=1}^{n-1} g_k g_{n-k}$.</para>
/// <para>Recursive definitions such as $C = 1 + x C^2$ (the Catalan numbers) are solved by <see cref="Fix"/>; they are
/// well defined when coefficient $n$ of the right-hand side uses only coefficients below $n$ of $C$.</para>
/// </remarks>
/// <typeparam name="T">The coefficient type.</typeparam>
public sealed class PowerSeries<T> : IMathFormattable
{
    /// <summary>How many terms <see cref="ToString()"/> and <see cref="ToLatex()"/> show.</summary>
    public const int DisplayTerms = 6;

    /// <summary>The coefficient domain.</summary>
    public ICoefficientRing<T> Domain { get; }

    /// <summary>The coefficients $f_0, f_1, \dots$ (lazy, memoised).</summary>
    public LazySequence<T> Coefficients { get; }

    private PowerSeries(ICoefficientRing<T> domain, LazySequence<T> coefficients)
    {
        Domain = domain;
        Coefficients = coefficients;
    }

    /// <summary>The coefficient $f_n$ of $x^n$.</summary>
    public T this[int n] => Coefficients[n];

    /// <summary>The series with coefficient $f_n$ = <paramref name="coefficient"/>$(n, f_0 \dots f_{n-1})$.</summary>
    public static PowerSeries<T> Create(ICoefficientRing<T> domain, Func<int, ReadOnlySpan<T>, T> coefficient) =>
        new(domain, new LazySequence<T>(coefficient));

    /// <summary>The series with coefficient $f_n$ = <paramref name="coefficient"/>$(n)$.</summary>
    public static PowerSeries<T> Create(ICoefficientRing<T> domain, Func<int, T> coefficient) =>
        new(domain, new LazySequence<T>(coefficient));

    /// <summary>A polynomial as a series (all higher coefficients zero).</summary>
    public static PowerSeries<T> FromPolynomial(Polynomial<T> p) => Create(p.Domain, n => p[n]);

    /// <summary>The constant series $c$ over <paramref name="domain"/>.</summary>
    public static PowerSeries<T> ConstantOver(ICoefficientRing<T> domain, T c) =>
        Create(domain, n => n == 0 ? c : domain.Zero);

    /// <summary>
    /// The solution of $f = F(f)$, where coefficient $n$ of $F(f)$ may use only $f_0 \dots f_{n-1}$ (for example
    /// $F(f) = 1 + x f^2$). A coefficient that depends on itself throws <see cref="InvalidOperationException"/>.
    /// </summary>
    public static PowerSeries<T> Fix(ICoefficientRing<T> domain, Func<PowerSeries<T>, PowerSeries<T>> equation)
    {
        PowerSeries<T>? rhs = null;
        var f = Create(domain, n => rhs![n]);
        rhs = equation(f);
        return f;
    }

    /// <summary>The polynomial $f_0 + f_1 x + \dots + f_d x^d$.</summary>
    public Polynomial<T> Truncate(int degree) => Polynomial<T>.Create(Domain, Coefficients.Terms(degree + 1));

    /// <summary>The constant $c$ over the same domain.</summary>
    public PowerSeries<T> Constant(T c) => ConstantOver(Domain, c);

    /// <summary>$f + g$.</summary>
    public static PowerSeries<T> operator +(PowerSeries<T> f, PowerSeries<T> g) =>
        Create(f.Domain, n => f.Domain.Add(f[n], g[n]));

    /// <summary>$f - g$.</summary>
    public static PowerSeries<T> operator -(PowerSeries<T> f, PowerSeries<T> g) =>
        Create(f.Domain, n => f.Domain.Subtract(f[n], g[n]));

    /// <summary>$-f$.</summary>
    public static PowerSeries<T> operator -(PowerSeries<T> f) => Create(f.Domain, n => f.Domain.Negate(f[n]));

    /// <summary>The Cauchy product $f g$.</summary>
    public static PowerSeries<T> operator *(PowerSeries<T> f, PowerSeries<T> g)
    {
        var d = f.Domain;
        return Create(d, n =>
        {
            T sum = d.Zero;
            for (int k = 0; k <= n; k++)
            {
                var a = f[k];   // zero factors skip g: x·f needs only f_0 … f_(n-1), which makes Fix work
                if (!d.IsZero(a))
                {
                    sum = d.Add(sum, d.Multiply(a, g[n - k]));
                }
            }
            return sum;
        });
    }

    /// <summary>$f \cdot g^{-1}$; <paramref name="g"/> needs a unit constant term.</summary>
    public static PowerSeries<T> operator /(PowerSeries<T> f, PowerSeries<T> g) => f * g.Reciprocal();

    /// <summary>$c \cdot g^{-1}$; <paramref name="g"/> needs a unit constant term.</summary>
    public static PowerSeries<T> operator /(T c, PowerSeries<T> g) => c * g.Reciprocal();

    /// <summary>$f + c$.</summary>
    public static PowerSeries<T> operator +(PowerSeries<T> f, T c) => f + f.Constant(c);
    /// <summary>$c + f$.</summary>
    public static PowerSeries<T> operator +(T c, PowerSeries<T> f) => f.Constant(c) + f;
    /// <summary>$f - c$.</summary>
    public static PowerSeries<T> operator -(PowerSeries<T> f, T c) => f - f.Constant(c);
    /// <summary>$c - f$.</summary>
    public static PowerSeries<T> operator -(T c, PowerSeries<T> f) => f.Constant(c) - f;
    /// <summary>$c f$.</summary>
    public static PowerSeries<T> operator *(T c, PowerSeries<T> f) => Create(f.Domain, n => f.Domain.Multiply(c, f[n]));
    /// <summary>$f c$.</summary>
    public static PowerSeries<T> operator *(PowerSeries<T> f, T c) => Create(f.Domain, n => f.Domain.Multiply(f[n], c));

    /// <summary>$f^k$ for $k \ge 0$ (by squaring); negative $k$ uses the reciprocal.</summary>
    public PowerSeries<T> Pow(int k)
    {
        if (k < 0)
        {
            return Reciprocal().Pow(-k);
        }

        PowerSeries<T> result = Constant(Domain.One), b = this;
        for (; k > 0; k >>= 1)
        {
            if ((k & 1) != 0)
            {
                result *= b;
            }

            if (k > 1)
            {
                b *= b;
            }
        }
        return result;
    }

    /// <summary>$1/f$; needs a unit $f_0$.</summary>
    /// <exception cref="ArgumentException">$f_0$ is not a unit (checked when the series is built).</exception>
    public PowerSeries<T> Reciprocal()
    {
        var d = Domain;
        if (!d.TryInverse(this[0], out var inv0))
        {
            throw new ArgumentException($"The constant term {this[0]} is not a unit, so 1/f is no power series.");
        }

        var f = this;
        return Create(d, (n, g) =>
        {
            if (n == 0)
            {
                return inv0;
            }

            T sum = d.Zero;
            for (int k = 1; k <= n; k++)
            {
                sum = d.Add(sum, d.Multiply(f[k], g[n - k]));
            }

            return d.Negate(d.Multiply(inv0, sum));
        });
    }

    /// <summary>The formal derivative $f' = \sum_{n \ge 0} (n+1) f_{n+1} x^n$.</summary>
    public PowerSeries<T> Derivative()
    {
        var f = this;
        return Create(Domain, n => f.Domain.Multiply(f.FromInt(n + 1), f[n + 1]));
    }

    /// <summary>The integral $\int_0^x f = \sum_{n \ge 1} \frac{f_{n-1}}{n} x^n$ (field of characteristic zero).</summary>
    public PowerSeries<T> Integral()
    {
        var f = this;
        return Create(Domain, n => n == 0 ? f.Domain.Zero : f.Domain.Multiply(f.InverseOf(n), f[n - 1]));
    }

    /// <summary>$e^f$ for $f_0 = 0$ (field of characteristic zero).</summary>
    public PowerSeries<T> Exp()
    {
        RequireConstant(Domain.Zero, "exp");
        var (d, f) = (Domain, this);
        return Create(d, (n, g) =>
        {
            if (n == 0)
            {
                return d.One;
            }

            T sum = d.Zero;
            for (int k = 1; k <= n; k++)
            {
                sum = d.Add(sum, d.Multiply(d.Multiply(f.FromInt(k), f[k]), g[n - k]));
            }

            return d.Multiply(f.InverseOf(n), sum);
        });
    }

    /// <summary>$\ln f$ for $f_0 = 1$ (field of characteristic zero).</summary>
    public PowerSeries<T> Log()
    {
        RequireConstant(Domain.One, "log");
        return (Derivative() * Reciprocal()).Integral();
    }

    /// <summary>$\sqrt{f}$ with constant term $1$, for $f_0 = 1$ (field of characteristic zero).</summary>
    public PowerSeries<T> Sqrt()
    {
        RequireConstant(Domain.One, "sqrt");
        var (d, f) = (Domain, this);
        return Create(d, (n, g) =>
        {
            if (n == 0)
            {
                return d.One;
            }

            T sum = f[n];
            for (int k = 1; k < n; k++)
            {
                sum = d.Subtract(sum, d.Multiply(g[k], g[n - k]));
            }

            return d.Multiply(f.InverseOf(2), sum);
        });
    }

    /// <summary>The first <see cref="DisplayTerms"/> terms and the order term, e.g. <c>1 + x + 1/2 x^2 + … + O(x^6)</c>.</summary>
    public override string ToString() => Format(latex: false);

    /// <inheritdoc/>
    public string ToLatex() => Format(latex: true);

    // ascending powers (series convention), each term formatted as a monomial of Polynomial<T>
    private string Format(bool latex)
    {
        var text = new System.Text.StringBuilder();
        for (int n = 0; n < DisplayTerms; n++)
        {
            if (Domain.IsZero(this[n]))
            {
                continue;
            }

            var monomial = Polynomial<T>.MonomialOver(Domain, this[n], n);
            string term = latex ? monomial.ToLatex() : monomial.ToString();
            text.Append(text.Length == 0 ? term : term.StartsWith('-') ? $" - {term[1..]}" : $" + {term}");
        }
        string order = latex ? $"O(x^{{{DisplayTerms}}})" : $"O(x^{DisplayTerms})";
        return text.Length == 0 ? order : $"{text} + {order}";
    }

    private void RequireConstant(T expected, string function)
    {
        if (!Domain.AreEqual(this[0], expected))
        {
            throw new ArgumentException($"{function} of a power series needs the constant term {expected}, not {this[0]}.");
        }
    }

    // n·1 by doubling, and its inverse (fails in characteristic dividing n)
    private T FromInt(int n)
    {
        var d = Domain;
        T result = d.Zero, b = d.One;
        for (; n > 0; n >>= 1)
        {
            if ((n & 1) != 0)
            {
                result = d.Add(result, b);
            }

            b = d.Add(b, b);
        }
        return result;
    }

    private T InverseOf(int n) => Domain.TryInverse(FromInt(n), out var inv)
        ? inv
        : throw new InvalidOperationException($"{n} is not invertible in the coefficient domain (division by n needs characteristic 0).");
}

/// <summary>Short forms for power series over $\mathbb{Q}$.</summary>
public static class PowerSeries
{
    private static ICoefficientRing<Rational> Q => WitnessField<Rational, FieldOf<Rational>>.Instance;

    /// <summary>The variable $x$ as a series over $\mathbb{Q}$.</summary>
    public static PowerSeries<Rational> X => PowerSeries<Rational>.Create(Q, n => n == 1 ? Rational.One : Rational.Zero);

    /// <summary>The series $\sum_n c(n)\,x^n$ over $\mathbb{Q}$.</summary>
    public static PowerSeries<Rational> Of(Func<int, Rational> coefficient) => PowerSeries<Rational>.Create(Q, coefficient);

    /// <summary>The polynomial $c_0 + c_1 x + \dots$ as a series over $\mathbb{Q}$.</summary>
    public static PowerSeries<Rational> Of(params ReadOnlySpan<Rational> coefficients) =>
        PowerSeries<Rational>.FromPolynomial(Polynomial.Of(coefficients));

    /// <summary>The solution of $f = F(f)$ over $\mathbb{Q}$, see <see cref="PowerSeries{T}.Fix"/>.</summary>
    public static PowerSeries<Rational> Fix(Func<PowerSeries<Rational>, PowerSeries<Rational>> equation) =>
        PowerSeries<Rational>.Fix(Q, equation);

    /// <summary>The variable $x$ as a series over <paramref name="domain"/>.</summary>
    public static PowerSeries<T> XOver<T>(ICoefficientRing<T> domain) =>
        PowerSeries<T>.Create(domain, n => n == 1 ? domain.One : domain.Zero);
}
