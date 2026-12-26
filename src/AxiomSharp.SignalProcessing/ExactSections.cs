using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.SignalProcessing;

/// <summary>One section $(b_0 + b_1 z^{-1} + \dots)/(a_0 + a_1 z^{-1} + \dots)$ of a filter with exact coefficients.</summary>
/// <param name="Numerator">The coefficients $b_k$ in ascending powers of $z^{-1}$.</param>
/// <param name="Denominator">The coefficients $a_k$ in ascending powers of $z^{-1}$; $a_0 \ne 0$ but in general not 1.</param>
public sealed record FilterSection(IReadOnlyList<Expression> Numerator, IReadOnlyList<Expression> Denominator);

/// <summary>A filter $H(z) = G \prod_k H_k(z)$ as a gain and sections whose coefficients are exact expressions in radicals and cosines.</summary>
/// <param name="Gain">The real factor $G$.</param>
/// <param name="Sections">The sections $H_k$.</param>
public sealed record FilterSections(Expression Gain, IReadOnlyList<FilterSection> Sections)
{
    /// <summary>The filter with every coefficient evaluated and the sections multiplied out, to about <paramref name="digits"/> decimals.</summary>
    /// <exception cref="ArgumentOutOfRangeException">Digits outside 1 to 500.</exception>
    public DigitalFilter ToFilter(int digits = RationalMath.DefaultDigits)
    {
        Precise.CheckDigits(digits);
        // guard digits for the cancellation in the product of the sections
        var context = EvaluationContext.Empty.WithDigits(digits + 20);
        Rational[] numerator = [Gain.Evaluate(context)];
        Rational[] denominator = [1];
        foreach (var section in Sections)
        {
            numerator = Product(numerator, [.. section.Numerator.Select(c => c.Evaluate(context))]);
            denominator = Product(denominator, [.. section.Denominator.Select(c => c.Evaluate(context))]);
        }

        var lead = denominator[0];
        return new DigitalFilter(
            Polynomial.Of([.. numerator.Select(v => RationalMath.Round(v / lead, digits))]),
            Polynomial.Of([.. denominator.Select(v => RationalMath.Round(v / lead, digits))]));
    }

    private static Rational[] Product(Rational[] x, Rational[] y)
    {
        var product = new Rational[x.Length + y.Length - 1];
        Array.Fill(product, Rational.Zero);
        for (int i = 0; i < x.Length; i++)
        {
            for (int j = 0; j < y.Length; j++)
            {
                product[i + j] += x[i] * y[j];
            }
        }

        return product;
    }
}
