using System.Collections.Immutable;
using System.Numerics;
using AxiomSharp.Calculus;
using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Core.Solving;

namespace AxiomSharp.SignalProcessing;

/// <summary>
/// A causal linear time-invariant digital filter with rational coefficients, given by its transfer function in $z^{-1}$:
/// $$H(z) = \frac{b_0 + b_1 z^{-1} + \dots + b_M z^{-M}}{1 + a_1 z^{-1} + \dots + a_N z^{-N}}$$
/// which is the difference equation $y[n] = \sum_k b_k\,x[n-k] - \sum_{k \ge 1} a_k\,y[n-k]$.
/// </summary>
/// <remarks>
/// Common factors of numerator and denominator cancel exactly and $a_0$ is normalised to 1. Both polynomials are stored in
/// $w = z^{-1}$ with ascending powers, so <c>b[k]</c> multiplies $x[n-k]$. Series connection is <c>f * g</c>, parallel connection <c>f + g</c>.
/// </remarks>
public sealed partial class DigitalFilter : IEquatable<DigitalFilter>, IMathFormattable
{
    /// <summary>The largest numerator or denominator degree accepted.</summary>
    public const int MaxOrder = 64;

    /// <summary>The numerator $b_0 + b_1 w + \dots$ in $w = z^{-1}$.</summary>
    public Polynomial<Rational> Numerator { get; }

    /// <summary>The denominator $1 + a_1 w + \dots$ in $w = z^{-1}$ (constant term 1).</summary>
    public Polynomial<Rational> Denominator { get; }

    /// <summary>Creates $B(w)/A(w)$ in $w = z^{-1}$, cancels common factors exactly and normalises $a_0 = 1$.</summary>
    /// <exception cref="DivideByZeroException">$A = 0$.</exception>
    /// <exception cref="ArgumentException">$a_0 = 0$ (not causal), or a degree above <see cref="MaxOrder"/>.</exception>
    public DigitalFilter(Polynomial<Rational> numerator, Polynomial<Rational> denominator) : this(numerator, denominator, true) { }

    private DigitalFilter(Polynomial<Rational> numerator, Polynomial<Rational> denominator, bool reduce)
    {
        ArgumentNullException.ThrowIfNull(numerator);
        ArgumentNullException.ThrowIfNull(denominator);
        if (denominator.IsZero)
        {
            throw new DivideByZeroException("The denominator of a digital filter must not be zero.");
        }

        if (numerator.Degree > MaxOrder || denominator.Degree > MaxOrder)
        {
            throw new ArgumentException($"The degrees are limited to {MaxOrder}.");
        }

        if (denominator[0].IsZero)
        {
            throw new ArgumentException("The first denominator coefficient a0 must not be zero (the filter would not be causal).", nameof(denominator));
        }

        if (reduce && !numerator.IsZero)
        {
            Polynomial<Rational> g;
            using (Steps.Suppress())
            {
                g = PolyMath.Gcd(numerator, denominator);
            }

            if (!g.IsConstant)
            {
                Steps.AddFormula("Cancel the common factor", g.ToLatex("w"));
                numerator /= g;
                denominator /= g;
            }
        }
        var a0 = denominator[0];
        Numerator = numerator.IsZero ? numerator : numerator.Scale(Rational.One / a0);
        Denominator = denominator.Scale(Rational.One / a0);
    }

    // coefficients of a high-precision design: no cancellation (the Euclidean algorithm would only blow them up)
    internal static DigitalFilter Unreduced(Polynomial<Rational> numerator, Polynomial<Rational> denominator) => new(numerator, denominator, false);

    /// <summary>
    /// Creates a filter from the coefficients of the difference equation (ascending powers of $z^{-1}$):
    /// <c>DigitalFilter.Of([1, 1], [2])</c> is $y[n] = (x[n] + x[n-1])/2$.
    /// </summary>
    public static DigitalFilter Of(ReadOnlySpan<Rational> b, ReadOnlySpan<Rational> a) => new(Polynomial.Of(b), Polynomial.Of(a));

    /// <summary>A finite impulse response filter $y[n] = \sum_k b_k\,x[n-k]$.</summary>
    public static DigitalFilter Fir(params ReadOnlySpan<Rational> b) => new(Polynomial.Of(b), Polynomial.Of(1));

    /// <summary>The moving-average filter $y[n] = \frac{1}{W}\sum_{k=0}^{W-1} x[n-k]$ (also with $W$ up to the order limit).</summary>
    public static DigitalFilter MovingAverage(int window)
    {
        if (window < 1 || window > MaxOrder + 1)
        {
            throw new ArgumentOutOfRangeException(nameof(window), window, $"The window must be between 1 and {MaxOrder + 1}.");
        }

        return Fir([.. Enumerable.Repeat(new Rational(1, window), window)]);
    }

    /// <summary>
    /// Creates a filter from rational floating-point coefficients (each rounded to a nearby rational, no cancellation), for results of numeric designs.
    /// </summary>
    public static DigitalFilter FromApproximation(ReadOnlySpan<double> b, ReadOnlySpan<double> a, double tolerance = 1e-14)
    {
        if (!(tolerance > 0 && tolerance < 1))
        {
            throw new ArgumentOutOfRangeException(nameof(tolerance));
        }

        Rational[] Convert(ReadOnlySpan<double> c)
        {
            var r = new Rational[c.Length];
            for (int i = 0; i < r.Length; i++)
            {
                if (!double.IsFinite(c[i]))
                {
                    throw new ArgumentException("The coefficients must be finite.");
                }

                r[i] = Rational.FromDouble(c[i], tolerance);
            }
            return r;
        }
        return new DigitalFilter(Polynomial.Of(Convert(b)), Polynomial.Of(Convert(a)), false);
    }

    /// <summary>
    /// Reads a rational function of $z$ (positive powers, such as <c>z / (z - 1/2)</c>) as the transfer function $H(z)$.
    /// </summary>
    /// <exception cref="ArgumentException">Not a rational function of $z$ with rational coefficients, or not causal ($\deg$ numerator &gt; $\deg$ denominator).</exception>
    public static DigitalFilter From(Expression expression, VariableExpression z)
    {
        ArgumentNullException.ThrowIfNull(expression);
        ArgumentNullException.ThrowIfNull(z);
        if (!RationalFunctions.TryParse(expression, z, out var n, out var d))
        {
            throw new ArgumentException($"{expression} is not a rational function of {z.Name} with rational coefficients.", nameof(expression));
        }

        if (d.IsZero || n.Degree > d.Degree)
        {
            throw new ArgumentException("A causal filter needs deg numerator <= deg denominator.", nameof(expression));
        }

        int m = d.Degree;
        if (m > MaxOrder)
        {
            throw new ArgumentException($"The degrees are limited to {MaxOrder}.", nameof(expression));
        }
        // multiply numerator and denominator by z^-m: the coefficient of z^(m-k) becomes the coefficient of w^k
        var b = new Rational[m + 1];
        var a = new Rational[m + 1];
        for (int k = 0; k <= m; k++) { b[k] = n[m - k]; a[k] = d[m - k]; }
        Steps.AddFormula("Transfer function in z^-1", $"H(z) = {expression.ToLatex()}");
        return new DigitalFilter(Polynomial.Of(b), Polynomial.Of(a));
    }

    /// <summary>Reads a rational function of the variable named <c>z</c>.</summary>
    public static DigitalFilter From(Expression expression) => From(expression, Expression.Variable("z"));

    /// <summary>The order $\max(\deg B, \deg A)$ (the number of delay elements; the number of poles in the $z$-plane).</summary>
    public int Order => Math.Max(Numerator.IsZero ? 0 : Numerator.Degree, Denominator.Degree);

    /// <summary>Whether the filter has a finite impulse response (the denominator is 1).</summary>
    public bool IsFir => Denominator.IsConstant;

    /// <summary>The DC gain $H(1) = B(1)/A(1)$, or <c>null</c> when $z = 1$ is a pole.</summary>
    public Rational? DcGain => Denominator.Evaluate(Rational.One).IsZero ? null : Numerator.Evaluate(Rational.One) / Denominator.Evaluate(Rational.One);

    // coefficients of z^m B(1/z) or z^m A(1/z) in ascending powers of z
    private static Rational[] InZ(Polynomial<Rational> p, int m)
    {
        var c = new Rational[m + 1];
        for (int j = 0; j <= m; j++)
        {
            c[j] = p[m - j];
        }

        return c;
    }

    /// <summary>The characteristic polynomial $z^N A(z^{-1})$ of the poles in $z$ (ascending powers), $N$ = <see cref="Order"/>.</summary>
    public Polynomial<Rational> PolePolynomial => Polynomial.Of(InZ(Denominator, Order));

    /// <summary>The numerator $z^N B(z^{-1})$ in $z$ (ascending powers).</summary>
    public Polynomial<Rational> ZeroPolynomial => Polynomial.Of(InZ(Numerator, Order));

    /// <summary>The poles in the $z$-plane (roots of <see cref="PolePolynomial"/>), exact where possible.</summary>
    public ImmutableArray<PolynomialRoot> Poles => Order == 0 ? [] : PolynomialRoots.Roots(PolePolynomial.Coefficients);

    /// <summary>The zeros in the $z$-plane, with multiplicity (zeros at the origin included).</summary>
    public ImmutableArray<PolynomialRoot> Zeros => Numerator.IsZero || Order == 0 ? [] : PolynomialRoots.Roots(ZeroPolynomial.Coefficients);

    /// <summary>The Jury stability test of the pole polynomial.</summary>
    public JuryResult Jury() => SignalProcessing.Jury.Analyze(PolePolynomial);

    /// <summary>Whether all poles lie strictly inside the unit circle (BIBO stable; exact, by the Jury criterion in its fraction-free Schur-Cohn form).</summary>
    public bool IsStable => Order == 0 || SignalProcessing.Jury.AllRootsInside(PolePolynomial.Coefficients.ToArray());

    /// <summary>$H(z)$ as an expression in <paramref name="z"/> with negative powers: $B(z^{-1})/A(z^{-1})$.</summary>
    public Expression ToExpression(VariableExpression z)
    {
        ArgumentNullException.ThrowIfNull(z);
        Expression Side(Polynomial<Rational> p)
        {
            Expression sum = Expression.Constant(Rational.Zero);
            for (int k = 0; k <= p.Degree; k++)
            {
                if (!p[k].IsZero)
                {
                    sum += k == 0 ? Expression.Constant(p[k]) : p[k] * Expression.Pow(z, Expression.Constant(new Rational(-k)));
                }
            }

            return sum;
        }
        return Denominator.IsConstant ? Side(Numerator) : Side(Numerator) / Side(Denominator);
    }

    /// <summary>$H(z)$ as an expression in the variable named <c>z</c>.</summary>
    public Expression ToExpression() => ToExpression(Expression.Variable("z"));

    // H(z) with positive powers (multiplied through by z^N), for the inverse z-transform
    private Expression PositiveForm(VariableExpression z)
    {
        var den = PolePolynomial.ToExpression(z);
        return ZeroPolynomial.ToExpression(z) / den;
    }

    /// <summary>
    /// The difference equation as text, for example <c>y[n] = 1/2 x[n] + 1/2 x[n-1]</c>.
    /// </summary>
    public string DifferenceEquation()
    {
        var parts = new List<(Rational C, string Term)>();
        for (int k = 0; k <= Numerator.Degree; k++)
        {
            if (!Numerator[k].IsZero)
            {
                parts.Add((Numerator[k], k == 0 ? "x[n]" : $"x[n-{k}]"));
            }
        }

        for (int k = 1; k <= Denominator.Degree; k++)
        {
            if (!Denominator[k].IsZero)
            {
                parts.Add((-Denominator[k], $"y[n-{k}]"));
            }
        }

        if (parts.Count == 0)
        {
            return "y[n] = 0";
        }

        var sb = new System.Text.StringBuilder("y[n] =");
        for (int i = 0; i < parts.Count; i++)
        {
            var (c, term) = parts[i];
            sb.Append(c.IsNegative ? " - " : i == 0 ? " " : " + ");
            var abs = Rational.Abs(c);
            sb.Append(abs.IsOne ? term : $"{abs} {term}");
        }
        return sb.ToString();
    }

    /// <summary>The series connection $F\,G$.</summary>
    public static DigitalFilter operator *(DigitalFilter f, DigitalFilter g)
    {
        ArgumentNullException.ThrowIfNull(f);
        ArgumentNullException.ThrowIfNull(g);
        return new(f.Numerator * g.Numerator, f.Denominator * g.Denominator);
    }

    /// <summary>The parallel connection $F + G$.</summary>
    public static DigitalFilter operator +(DigitalFilter f, DigitalFilter g)
    {
        ArgumentNullException.ThrowIfNull(f);
        ArgumentNullException.ThrowIfNull(g);
        return new(f.Numerator * g.Denominator + g.Numerator * f.Denominator, f.Denominator * g.Denominator);
    }

    /// <summary>The filter scaled by a constant gain.</summary>
    public static DigitalFilter operator *(Rational k, DigitalFilter f)
    {
        ArgumentNullException.ThrowIfNull(f);
        return new(f.Numerator.Scale(k), f.Denominator);
    }

    /// <inheritdoc />
    public bool Equals(DigitalFilter? other) => other is not null && Numerator == other.Numerator && Denominator == other.Denominator;

    /// <inheritdoc />
    public override bool Equals(object? obj) => Equals(obj as DigitalFilter);

    /// <inheritdoc />
    public override int GetHashCode() => HashCode.Combine(Numerator, Denominator);

    /// <summary>Equality of the reduced representations.</summary>
    public static bool operator ==(DigitalFilter? a, DigitalFilter? b) => a is null ? b is null : a.Equals(b);

    /// <summary>Negation of <c>==</c>.</summary>
    public static bool operator !=(DigitalFilter? a, DigitalFilter? b) => !(a == b);

    /// <inheritdoc />
    public override string ToString() => IsFir ? Numerator.ToString("w") : $"({Numerator.ToString("w")}) / ({Denominator.ToString("w")})  (w = z^-1)";

    /// <summary>LaTeX of $H(z) = B(z^{-1})/A(z^{-1})$ (the right-hand side).</summary>
    public string ToLatex() => ToExpression().ToLatex();
}
