using AxiomSharp.Core.Solving;

namespace AxiomSharp.Chemistry;

// polynomials in one unknown with coefficients that may contain letters, ascending
internal static class Polynomials
{
    public static Expression[] Product(Expression[] a, Expression[] b)
    {
        var result = Enumerable.Repeat((Expression)0, a.Length + b.Length - 1).ToArray();
        for (var i = 0; i < a.Length; i++)
        {
            for (var j = 0; j < b.Length; j++)
            {
                result[i + j] += a[i] * b[j];
            }
        }

        return result;
    }

    public static Expression[] Sum(Expression[] a, Expression[] b) =>
        [.. Enumerable.Range(0, Math.Max(a.Length, b.Length))
            .Select(i => (i < a.Length ? a[i] : 0) + (i < b.Length ? b[i] : 0))];

    public static Expression[] Times(Expression factor, Expression[] a) => [.. a.Select(c => factor * c)];

    // tidied, without leading coefficients that are zero
    public static Expression[] Tidy(Expression[] a)
    {
        var result = a.Select(c => c.Tidy()).ToList();
        while (result.Count > 0 && ChemistryMath.Sign(result[^1]) == 0)
        {
            result.RemoveAt(result.Count - 1);
        }

        return [.. result];
    }

    public static bool IsNumeric(Expression[] a) => a.All(c => c is ConstantExpression);

    // the one root in [low, high] (high null: no upper end) of a polynomial with rational coefficients
    public static Expression Root(Expression[] a, Rational low, Rational? high)
    {
        Rational[] coefficients = [.. a.Select(c => ((ConstantExpression)c).Value)];
        var found = new List<Expression>();
        foreach (var factor in PolynomialRoots.Factor(coefficients).Factors)
        {
            Rational[] f = [.. factor.Factor.Coefficients];
            if (f.Length < 2)
            {
                continue;
            }

            var exact = PolynomialRoots.RootsOfFactor(factor);
            if (exact.All(r => r.IsExact))
            {
                found.AddRange(exact.Where(r => r.IsReal && Inside(r.Real)).Select(r => r.Value));
            }
            else
            {
                found.AddRange(RootOfExpression.AllRoots(f)
                    .Where(r => r.IsReal && Inside(r.Approximate(60).Value.Re)).Select(r => (Expression)r));
            }
        }

        return found.Count == 1
            ? found[0]
            : throw new InvalidOperationException($"{found.Count} roots lie in the physical range.");

        bool Inside(Rational x) => x >= low && (high is null || x <= high);
    }

    // the root at which the polynomial increases, for linear and quadratic polynomials with letters
    public static Expression IncreasingRoot(Expression[] a) => a.Length switch
    {
        2 => (-a[0] / a[1]).Tidy(),
        3 => (-2 * a[0] / (a[1] + Fn.Sqrt((a[1] * a[1] - 4 * a[2] * a[0]).Tidy()))).Tidy(),
        _ => throw new NotSupportedException(
            $"The equation has degree {a.Length - 1}: with letters only degrees 1 and 2 are solved. Put numbers in."),
    };
}
