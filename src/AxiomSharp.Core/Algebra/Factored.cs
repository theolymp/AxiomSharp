#nullable enable

namespace AxiomSharp.Core.Algebra;

/// <summary>One factor $f$ with its multiplicity $m$ in a factorisation ($f^m$).</summary>
/// <typeparam name="R">The domain of the factors (a polynomial type, an integer type, …).</typeparam>
/// <param name="Factor">The (normalised, e.g. monic) factor.</param>
/// <param name="Multiplicity">Its multiplicity $m \ge 1$.</param>
/// <param name="IsIrreducible">
/// True if the factor is proven irreducible (prime); false for the parts of a square-free decomposition and for factors a
/// search limit left unproven.
/// </param>
public sealed record FactorPower<R>(R Factor, int Multiplicity, bool IsIrreducible = false)
{
    /// <summary>Deconstructs into factor and multiplicity: <c>foreach (var (f, m) in factored.Factors)</c>.</summary>
    public void Deconstruct(out R factor, out int multiplicity) => (factor, multiplicity) = (Factor, Multiplicity);
}

/// <summary>
/// A factorisation $a = u \cdot f_1^{m_1} \cdots f_k^{m_k}$ of an element of $R$ with a unit $u$ (the normalising
/// constant: the leading coefficient of a polynomial, the sign of an integer) and normalised factors $f_i$.
/// </summary>
/// <typeparam name="R">The domain of the factors, e.g. <c>Polynomial&lt;Rational&gt;</c>.</typeparam>
/// <typeparam name="U">The type of the unit, e.g. <c>Rational</c> for polynomials over $\mathbb{Q}$.</typeparam>
/// <param name="Unit">The unit $u$.</param>
/// <param name="Factors">The factors with multiplicities, in a canonical order (polynomials: by degree and coefficients).</param>
/// <param name="IsComplete">
/// True if every listed factor is proven irreducible. False if a search limit was reached: then a listed factor with
/// <see cref="FactorPower{R}.IsIrreducible"/> false may still be reducible (see the module documentation).
/// </param>
public sealed record Factored<R, U>(U Unit, IReadOnlyList<FactorPower<R>> Factors, bool IsComplete = true)
{
    /// <summary>Text such as <c>2 (x - 1)^2 (x^2 + 1)</c>.</summary>
    public override string ToString()
        => string.Join(" ", new[] { Unit?.ToString() ?? "" }.Concat(
            Factors.Select(f => "(" + f.Factor + ")" + (f.Multiplicity > 1 ? "^" + f.Multiplicity : ""))));
}

/// <summary>Polynomial members of <see cref="FactorPower{R}"/> and <see cref="Factored{R, U}"/>.</summary>
public static class PolynomialFactoredExtensions
{
    extension<T>(FactorPower<Polynomial<T>> power)
    {
        /// <summary>The degree of the factor.</summary>
        public int Degree => power.Factor.Degree;
    }

    extension<T>(Factored<Polynomial<T>, T> factorization)
    {
        /// <summary>Multiplies the factorisation out again over <paramref name="domain"/>: $c \prod f_i^{m_i}$ (a check of the result).</summary>
        public Polynomial<T> Expand(ICoefficientRing<T> domain)
        {
            var result = Polynomial<T>.ConstantOver(domain, factorization.Unit);
            foreach (var f in factorization.Factors)
            {
                result *= f.Factor.Pow(f.Multiplicity);
            }

            return result;
        }
    }
}
