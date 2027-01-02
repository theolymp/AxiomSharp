namespace AxiomSharp.Circuits;

/// <summary>
/// The symmetrical components of three phasors, with $a = -\tfrac12 + j\tfrac{\sqrt3}{2}$:
/// $X_0 = (X_1 + X_2 + X_3)/3$, $X_+ = (X_1 + a X_2 + a^2 X_3)/3$, $X_- = (X_1 + a^2 X_2 + a X_3)/3$.
/// </summary>
/// <param name="Zero">The zero sequence: equal in all phases.</param>
/// <param name="Positive">The positive sequence: phases in the order 1, 2, 3.</param>
/// <param name="Negative">The negative sequence: phases in the order 1, 3, 2.</param>
public sealed record SymmetricalComponents(ComplexExpression Zero, ComplexExpression Positive, ComplexExpression Negative)
{
    /// <summary>Decomposes three phase quantities.</summary>
    public static SymmetricalComponents Of(ComplexExpression x1, ComplexExpression x2, ComplexExpression x3)
    {
        var field = Field(x1, x2, x3);
        var a = ThreePhaseMath.Rotation(field);
        var a2 = a.Conjugate();
        Complex u = field.Of(x1), v = field.Of(x2), w = field.Of(x3);
        var third = new Complex(field.Of(new Rational(1, 3)), field.Zero);
        ComplexExpression Third(Complex b, Complex c) => field.Expr(field.Mul(field.Add(field.Add(u, b), c), third));
        return new(Third(v, w), Third(field.Mul(a, v), field.Mul(a2, w)), Third(field.Mul(a2, v), field.Mul(a, w)));
    }

    /// <summary>The phase quantities again: $X_1 = X_0 + X_+ + X_-$, $X_2 = X_0 + a^2 X_+ + a X_-$, $X_3 = X_0 + a X_+ + a^2 X_-$.</summary>
    public (ComplexExpression First, ComplexExpression Second, ComplexExpression Third) ToPhases()
    {
        var field = Field(Zero, Positive, Negative);
        var a = ThreePhaseMath.Rotation(field);
        var a2 = a.Conjugate();
        Complex z = field.Of(Zero), p = field.Of(Positive), n = field.Of(Negative);
        ComplexExpression Sum(Complex b, Complex c) => field.Expr(field.Add(field.Add(z, b), c));
        return (Sum(p, n), Sum(field.Mul(a2, p), field.Mul(a, n)), Sum(field.Mul(a, p), field.Mul(a2, n)));
    }

    /// <summary>The degree of unbalance $|X_-| / |X_+|$; null when there is no positive sequence.</summary>
    public Expression? NegativeUnbalance => Relative(Negative);

    /// <summary>$|X_0| / |X_+|$; null when there is no positive sequence.</summary>
    public Expression? ZeroUnbalance => Relative(Zero);

    private Expression? Relative(ComplexExpression part)
    {
        var field = Field(part, Positive, Positive);
        var below = field.SquaredAbs(field.Of(Positive));
        return below.IsZero ? null : Expression.Sqrt(field.Expr(field.Div(field.SquaredAbs(field.Of(part)), below))).Simplify();
    }

    private static ExactField Field(ComplexExpression x, ComplexExpression y, ComplexExpression z)
    {
        ArgumentNullException.ThrowIfNull(x);
        ArgumentNullException.ThrowIfNull(y);
        ArgumentNullException.ThrowIfNull(z);
        return new([x.Real, x.Imaginary, y.Real, y.Imaginary, z.Real, z.Imaginary], 3);
    }
}
