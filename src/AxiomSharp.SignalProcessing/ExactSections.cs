using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.SignalProcessing;

/// <summary>One section $(b_0 + b_1 z^{-1} + \dots)/(a_0 + a_1 z^{-1} + \dots)$ of a filter with exact coefficients.</summary>
/// <param name="Numerator">The coefficients $b_k$ in ascending powers of $z^{-1}$.</param>
/// <param name="Denominator">The coefficients $a_k$ in ascending powers of $z^{-1}$; $a_0 \ne 0$ but in general not 1.</param>
public sealed partial record FilterSection(IReadOnlyList<Expression> Numerator, IReadOnlyList<Expression> Denominator);

/// <summary>A filter $H(z) = G \prod_k H_k(z)$ as a gain and sections whose coefficients are exact expressions in radicals and cosines.</summary>
/// <param name="Gain">The real factor $G$.</param>
/// <param name="Sections">The sections $H_k$.</param>
public sealed partial record FilterSections(Expression Gain, IReadOnlyList<FilterSection> Sections)
{
    /// <summary>The conditions on the letters under which the sections are valid, such as <c>f &gt; 0</c>; empty for numbers.</summary>
    public IReadOnlyList<string> Requirements { get; init; } = [];

    /// <summary>
    /// The filter with every coefficient evaluated and the sections multiplied out. The coefficients keep at least
    /// <paramref name="digits"/> decimals, and more where small values or poles close to the unit circle need them.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">Digits outside 1 to 500.</exception>
    public DigitalFilter ToFilter(int digits = RationalMath.DefaultDigits)
    {
        Precise.CheckDigits(digits);
        return AnalogPrototype.ToFilter(Evaluate, digits, digits + 40);
    }

    private (Rational Gain, IEnumerable<(Rational[] B, Rational[] A)> Sections) Evaluate(int work)
    {
        // the nested radicals of the coefficients repeat: compiled as one group, every repeated subexpression is evaluated once
        Expression[] all = [Gain, .. Sections.SelectMany(s => s.Numerator.Concat(s.Denominator))];
        var compiled = CompiledExpression.CompileGroup(all, EvaluationContext.Empty.WithDigits(work));
        Rational[] arguments = [];
        int next = 0;
        var gain = compiled[next++].InvokeShared(arguments);
        var sections = Sections.Select(s => (Values(s.Numerator), Values(s.Denominator))).ToArray();
        return (gain, sections);

        Rational[] Values(IReadOnlyList<Expression> coefficients) =>
            [.. coefficients.Select(_ => RationalMath.Round(compiled[next++].InvokeShared(arguments), work))];
    }
}

/// <summary>The bilinear map of analog prototype sections to filter sections, with rational pre-warped edges (not public API).</summary>
internal static class SectionTransform
{
    // a prototype section: coefficients in ascending powers of s; the numerator degree does not exceed the denominator degree
    internal sealed record Analog(Expression[] Numerator, Expression[] Denominator);

    // s = (1 - w)/(t (1 + w)) for the low-pass, s = t (1 + w)/(1 - w) for the high-pass, with w = z^-1
    public static FilterSections LowHigh(Expression gain, IReadOnlyList<Analog> prototype, int order, Rational t, bool highPass)
    {
        Chebyshev.Check(order, Butterworth.MaxOrder, t);
        Rational[] difference = [1, -1];
        Rational[] sum = [t, t];
        return Map(gain, prototype, highPass ? sum : difference, highPass ? difference : sum);
    }

    // s = q/(B r) for the band-pass, s = B r/q for the band-stop, with q = (1-w)^2 + t1 t2 (1+w)^2, r = 1 - w^2 and B = t2 - t1
    public static FilterSections Band(Expression gain, IReadOnlyList<Analog> prototype, int order, Rational lower, Rational upper, bool stop)
    {
        Chebyshev.Check(order, Butterworth.MaxOrder, lower);
        Chebyshev.Check(order, Butterworth.MaxOrder, upper);
        if (!(lower < upper))
        {
            throw new ArgumentOutOfRangeException(nameof(lower), lower, "The edges must satisfy t1 < t2.");
        }

        var width = upper - lower;
        var square = lower * upper;
        Rational[] q = [1 + square, 2 * square - 2, 1 + square];
        Rational[] r = [width, 0, -width];
        return Map(gain, prototype, stop ? r : q, stop ? q : r);
    }

    // sum c_i N^i D^(n - i) over sum d_i N^i D^(n - i), with n the denominator degree and s = N/D
    private static FilterSections Map(Expression gain, IReadOnlyList<Analog> prototype, Rational[] n, Rational[] d)
    {
        var sections = new List<FilterSection>(prototype.Count);
        foreach (var section in prototype)
        {
            int degree = section.Denominator.Length - 1;
            var basis = new Rational[degree + 1][];
            for (int i = 0; i <= degree; i++)
            {
                Rational[] product = [1];
                for (int j = 0; j < degree; j++)
                {
                    product = Chebyshev.Product(product, j < i ? n : d);
                }

                basis[i] = product;
            }

            Expression[] Combine(Expression[] coefficients) =>
            [
                .. Enumerable.Range(0, basis[0].Length).Select(power =>
                {
                    Expression value = 0;
                    for (int i = 0; i < coefficients.Length; i++)
                    {
                        if (!basis[i][power].IsZero)
                        {
                            value += coefficients[i] * basis[i][power];
                        }
                    }

                    return value;
                }),
            ];

            sections.Add(new FilterSection(Combine(section.Numerator), Combine(section.Denominator)));
        }

        return new FilterSections(gain, sections);
    }
}
