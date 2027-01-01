using AxiomSharp.Core.Expressions;
namespace AxiomSharp.Optics;

/// <summary>A refractive index $\tilde n = n + i\kappa$; $\kappa \ge 0$ describes absorption (time factor $e^{-i\omega t}$).</summary>
public readonly record struct RefractiveIndex
{
    private readonly Expression? _n;
    private readonly Expression? _k;

    /// <summary>The index <paramref name="n"/> with the extinction coefficient <paramref name="extinction"/>.</summary>
    public RefractiveIndex(Expression n, Expression? extinction = null)
    {
        OpticsMath.NotNegative(n, nameof(n));
        var k = extinction is null ? null : OpticsMath.NotNegative(extinction, nameof(extinction));
        if (OpticsMath.IsZero(n) && (k is null || OpticsMath.IsZero(k)))
        {
            throw new ArgumentOutOfRangeException(nameof(n), "An index is not zero.");
        }

        (_n, _k) = (n, k);
    }

    /// <summary>The real part $n$ (1 for the default value).</summary>
    public Expression N => _n ?? 1;

    /// <summary>The extinction coefficient $\kappa$.</summary>
    public Expression Extinction => _k ?? 0;

    /// <summary>True without absorption.</summary>
    public bool IsTransparent => _k is null || OpticsMath.IsZero(_k);

    internal ComplexExpression Complex => new(N, Extinction);

    /// <summary>A real index.</summary>
    public static implicit operator RefractiveIndex(Expression n) => new(n);

    /// <summary>A real index.</summary>
    public static implicit operator RefractiveIndex(int n) => new(n);

    /// <summary>A real index.</summary>
    public static implicit operator RefractiveIndex(Rational n) => new(Expression.Constant(n));

    /// <inheritdoc/>
    public override string ToString() => IsTransparent ? $"{N}" : $"{N} + i {ExpressionText.Factor(Extinction)}";
}
