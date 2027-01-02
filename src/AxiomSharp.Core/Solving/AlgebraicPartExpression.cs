using System.Collections.Immutable;
using System.Numerics;
using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using Expression = AxiomSharp.Core.Expressions.Expression;

namespace AxiomSharp.Core.Solving;

/// <summary>
/// The real or imaginary part of $r(\theta) = \sum_j c_j\theta^j$ for a root $\theta = \operatorname{RootOf}(f, k)$ (<see cref="RootOfExpression"/>)
/// with rational $c_j$: an exact real number, written $\operatorname{Re} r(\theta)$ or $\operatorname{Im} r(\theta)$, whose value is available to
/// any accuracy.
/// </summary>
/// <remarks>
/// It describes the poles and residues of rational functions at the roots of irreducible factors without a solution formula
/// (<c>ComplexAnalysis.ResidueCalculus.Residues</c>). Evaluating approximates $\theta$ (<see cref="RootOfExpression.Approximate"/>) with
/// enough guard digits for the powers up to the degree of $f$ and sums the polynomial in complex rational arithmetic.
/// </remarks>
public sealed record AlgebraicPartExpression : FunctionExpression
{
    /// <summary>$\operatorname{Re}$ (or, with <paramref name="imaginary"/>, $\operatorname{Im}$) of $\sum_j c_j\theta^j$.</summary>
    public AlgebraicPartExpression(RootOfExpression root, IReadOnlyList<Rational> coefficients, bool imaginary)
        : base(imaginary ? "Im" : "Re", global::AxiomSharp.Core.Algebra.Polynomial.Of([.. coefficients]).ToExpression(root))
    {
        Theta = root;
        Coefficients = [.. coefficients];
        IsImaginaryPart = imaginary;
    }

    /// <summary>The root $\theta$.</summary>
    public RootOfExpression Theta { get; }

    /// <summary>The coefficients $c_0, c_1, \dots$ of $r$.</summary>
    public ImmutableArray<Rational> Coefficients { get; }

    /// <summary>True for the imaginary part.</summary>
    public bool IsImaginaryPart { get; }

    /// <inheritdoc/>
    public override Rational Evaluate(IReadOnlyDictionary<string, Rational> variables)
    {
        int digits = EvaluationContext.For(variables).Digits;
        int guard = digits + 10 + 2 * Theta.Degree + Coefficients.Sum(c => (int)Math.Ceiling(BigInteger.Log10(BigInteger.Abs(c.Numerator) + 1)));
        var theta = Theta.Approximate(guard).Value;
        var sum = ComplexOf<Rational>.Zero;
        for (int j = Coefficients.Length - 1; j >= 0; j--)
        {
            sum = sum * theta + new ComplexOf<Rational>(Coefficients[j], Rational.Zero);
            sum = new(RationalMath.Round(sum.Re, guard), RationalMath.Round(sum.Im, guard));
        }
        return RationalMath.Round(IsImaginaryPart ? sum.Im : sum.Re, digits + 2);
    }

    internal override Ball EvaluateBall(in BallState state) => new(Evaluate(state.Variables), BallEvaluator.Target(state.Digits + 1));

    /// <summary>A real number: no variables.</summary>
    public override ImmutableHashSet<string> GetVariables() => [];

    /// <inheritdoc/>
    public override bool IsConstant => true;

    /// <inheritdoc/>
    protected override Expression SimplifyInternal() => this;

    /// <inheritdoc/>
    public override IReadOnlyList<Expression> GetChildren() => [];

    /// <inheritdoc/>
    public override Expression WithChildren(IReadOnlyList<Expression> children) => this;

    /// <inheritdoc/>
    public bool Equals(AlgebraicPartExpression? other) =>
        other is not null && IsImaginaryPart == other.IsImaginaryPart && Theta.Equals(other.Theta) && Coefficients.SequenceEqual(other.Coefficients);

    /// <inheritdoc/>
    public override int GetHashCode() => Coefficients.Aggregate(HashCode.Combine(Theta, IsImaginaryPart), (h, c) => HashCode.Combine(h, c));
}
