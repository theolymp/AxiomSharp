using System.Collections.Immutable;
using AxiomSharp.Calculus;
using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Core.Solving;

namespace AxiomSharp.Control;

/// <summary>
/// A continuous-time transfer function $G(s) = N(s)/D(s)$ with rational coefficients, always in lowest terms and with a monic denominator.
/// </summary>
/// <remarks>
/// Series connection is <c>g * h</c>, parallel connection <c>g + h</c>, and <c>g.Feedback(h)</c> is the closed loop
/// $G/(1 + GH)$ (negative feedback). Poles and zeros come from the exact root machinery of <see cref="PolynomialRoots"/>.
/// </remarks>
public sealed partial class TransferFunction : IEquatable<TransferFunction>, IMathFormattable
{
    /// <summary>The numerator polynomial $N(s)$.</summary>
    public Polynomial<Rational> Numerator { get; }

    /// <summary>The monic denominator polynomial $D(s)$.</summary>
    public Polynomial<Rational> Denominator { get; }

    /// <summary>Creates $N/D$ and cancels the common factors exactly (Euclid's algorithm), making $D$ monic.</summary>
    /// <exception cref="DivideByZeroException">$D = 0$.</exception>
    public TransferFunction(Polynomial<Rational> numerator, Polynomial<Rational> denominator)
    {
        ArgumentNullException.ThrowIfNull(numerator);
        ArgumentNullException.ThrowIfNull(denominator);
        if (denominator.IsZero)
        {
            throw new DivideByZeroException("The denominator of a transfer function must not be zero.");
        }

        if (numerator.IsZero) { Numerator = numerator; Denominator = Polynomial.Of(1); return; }
        Polynomial<Rational> g;
        using (Steps.Suppress())
        {
            g = PolyMath.Gcd(numerator, denominator);
        }

        if (!g.IsConstant)
        {
            Steps.AddFormula("Cancel the common factor", g.ToLatex("s"));
            numerator /= g;
            denominator /= g;
        }
        var lc = denominator.LeadingCoefficient;
        Numerator = numerator.Scale(Rational.One / lc);
        Denominator = denominator.Scale(Rational.One / lc);
    }

    /// <summary>
    /// Creates a transfer function from coefficients in descending powers of $s$, the way control texts write them:
    /// <c>TransferFunction.Of([1, 1], [1, 3, 2])</c> is $(s+1)/(s^2+3s+2) = 1/(s+2)$.
    /// </summary>
    public static TransferFunction Of(ReadOnlySpan<Rational> numerator, ReadOnlySpan<Rational> denominator)
        => new(Descending(numerator), Descending(denominator));

    private static Polynomial<Rational> Descending(ReadOnlySpan<Rational> c)
    {
        var asc = new Rational[c.Length];
        for (int i = 0; i < c.Length; i++)
        {
            asc[c.Length - 1 - i] = c[i];
        }

        return Polynomial.Of(asc);
    }

    /// <summary>A static gain $k$ (the transfer function $k/1$).</summary>
    public static TransferFunction Gain(Rational k) => new(Polynomial.Of(k), Polynomial.Of(1));

    /// <summary>Reads a rational function of the variable <paramref name="s"/> (such as <c>(s + 1) / (s * s + 3 * s + 2)</c>) as a transfer function.</summary>
    /// <exception cref="ArgumentException">The expression is not a quotient of polynomials in $s$ with rational coefficients.</exception>
    public static TransferFunction From(Expression expression, VariableExpression s)
    {
        ArgumentNullException.ThrowIfNull(expression);
        if (!RationalFunctions.TryParse(expression, s, out var n, out var d))
        {
            throw new ArgumentException($"{expression} is not a rational function of {s.Name} with rational coefficients.", nameof(expression));
        }

        Steps.AddFormula("Transfer function", $"G({s.Name}) = {expression.ToLatex()}");
        return new TransferFunction(n, d);
    }

    /// <summary>Reads a rational function of the variable named <c>s</c>.</summary>
    public static TransferFunction From(Expression expression) => From(expression, Expression.Variable("s"));

    /// <summary>The order $n = \deg D$ (the number of poles).</summary>
    public int Order => Denominator.Degree;

    /// <summary>The relative degree $\deg D - \deg N$ (for the zero function the order itself).</summary>
    public int RelativeDegree => Numerator.IsZero ? Order : Denominator.Degree - Numerator.Degree;

    /// <summary>Whether $\deg N \le \deg D$.</summary>
    public bool IsProper => RelativeDegree >= 0;

    /// <summary>Whether $\deg N &lt; \deg D$.</summary>
    public bool IsStrictlyProper => RelativeDegree > 0;

    /// <summary>The poles (roots of $D$) with multiplicity, exact where the root machinery has an exact form, sorted by real part.</summary>
    public ImmutableArray<PolynomialRoot> Poles => Denominator.IsConstant ? [] : PolynomialRoots.Roots(Denominator.Coefficients);

    /// <summary>The zeros (roots of $N$) with multiplicity.</summary>
    public ImmutableArray<PolynomialRoot> Zeros => Numerator.IsZero || Numerator.IsConstant ? [] : PolynomialRoots.Roots(Numerator.Coefficients);

    /// <summary>The DC gain $G(0) = N(0)/D(0)$, or <c>null</c> when $s = 0$ is a pole.</summary>
    public Rational? DcGain => Denominator[0].IsZero ? null : Numerator[0] / Denominator[0];

    /// <summary>The value $G(s_0)$ at a rational point that is not a pole.</summary>
    public Rational Evaluate(Rational s0)
    {
        var d = Denominator.Evaluate(s0);
        return d.IsZero ? throw new DivideByZeroException($"{s0} is a pole.") : Numerator.Evaluate(s0) / d;
    }

    /// <summary>$G(s)$ as an expression in <paramref name="s"/>.</summary>
    public Expression ToExpression(VariableExpression s)
        => Denominator.IsConstant ? Numerator.ToExpression(s) : Numerator.ToExpression(s) / Denominator.ToExpression(s);

    /// <summary>$G(s)$ as an expression in the variable named <c>s</c>.</summary>
    public Expression ToExpression() => ToExpression(Expression.Variable("s"));

    /// <summary>The series connection $G\,H$.</summary>
    public static TransferFunction operator *(TransferFunction g, TransferFunction h)
        => new(g.Numerator * h.Numerator, g.Denominator * h.Denominator);

    /// <summary>The series connection with a static gain.</summary>
    public static TransferFunction operator *(Rational k, TransferFunction g) => new(g.Numerator.Scale(k), g.Denominator);

    /// <summary>The series connection with a static gain.</summary>
    public static TransferFunction operator *(TransferFunction g, Rational k) => k * g;

    /// <summary>The parallel connection $G + H$.</summary>
    public static TransferFunction operator +(TransferFunction g, TransferFunction h)
        => new(g.Numerator * h.Denominator + h.Numerator * g.Denominator, g.Denominator * h.Denominator);

    /// <summary>The difference $G - H$.</summary>
    public static TransferFunction operator -(TransferFunction g, TransferFunction h)
        => new(g.Numerator * h.Denominator - h.Numerator * g.Denominator, g.Denominator * h.Denominator);

    /// <summary>The negative $-G$.</summary>
    public static TransferFunction operator -(TransferFunction g) => new(-g.Numerator, g.Denominator);

    /// <summary>The quotient $G/H$ (the series connection with the inverse of $H$).</summary>
    /// <exception cref="DivideByZeroException">$H = 0$.</exception>
    public static TransferFunction operator /(TransferFunction g, TransferFunction h)
        => h.Numerator.IsZero ? throw new DivideByZeroException("Division by the zero transfer function.")
            : new(g.Numerator * h.Denominator, g.Denominator * h.Numerator);

    /// <summary>
    /// The closed loop of the forward path $G$ and the feedback path <paramref name="h"/>:
    /// $\dfrac{G}{1 + GH}$ for negative feedback (default), $\dfrac{G}{1 - GH}$ for positive feedback.
    /// </summary>
    /// <param name="h">The transfer function in the feedback path; omit it for unity feedback.</param>
    /// <param name="positive">Positive instead of negative feedback.</param>
    public TransferFunction Feedback(TransferFunction? h = null, bool positive = false)
    {
        h ??= Gain(Rational.One);
        var loop = Numerator * h.Numerator;
        var denominator = Denominator * h.Denominator + (positive ? -loop : loop);
        Steps.AddFormula("Closed loop", positive ? @"\frac{G}{1 - G H}" : @"\frac{G}{1 + G H}");
        return new TransferFunction(Numerator * h.Denominator, denominator);
    }

    /// <inheritdoc />
    public bool Equals(TransferFunction? other) => other is not null && Numerator == other.Numerator && Denominator == other.Denominator;

    /// <inheritdoc />
    public override bool Equals(object? obj) => Equals(obj as TransferFunction);

    /// <inheritdoc />
    public override int GetHashCode() => HashCode.Combine(Numerator, Denominator);

    /// <summary>Equality of the reduced representations (equal functions are equal objects).</summary>
    public static bool operator ==(TransferFunction? a, TransferFunction? b) => a is null ? b is null : a.Equals(b);

    /// <summary>Negation of <c>==</c>.</summary>
    public static bool operator !=(TransferFunction? a, TransferFunction? b) => !(a == b);

    /// <inheritdoc />
    public override string ToString() => Denominator.IsConstant ? Numerator.ToString("s") : $"({Numerator.ToString("s")}) / ({Denominator.ToString("s")})";

    /// <summary>LaTeX of $G(s) = N(s)/D(s)$ (the right-hand side only).</summary>
    public string ToLatex() => Denominator.IsConstant ? Numerator.ToLatex("s") : $"\\frac{{{Numerator.ToLatex("s")}}}{{{Denominator.ToLatex("s")}}}";
}
