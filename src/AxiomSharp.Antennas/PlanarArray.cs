namespace AxiomSharp.Antennas;

/// <summary>
/// A rectangular array in the $xy$ plane whose amplitudes and phases are products: the array factor is the product of a
/// linear array along $x$ (direction cosine $\sin\theta\cos\varphi$) and one along $y$ ($\sin\theta\sin\varphi$).
/// </summary>
/// <param name="X">The array along the $x$ axis.</param>
/// <param name="Y">The array along the $y$ axis.</param>
public sealed record PlanarArray(LinearArray X, LinearArray Y)
{
    /// <summary>The array factor at the polar angle $\theta$ (from the $z$ axis) and the azimuth $\varphi$.</summary>
    public ComplexExpression Factor(Expression theta, Expression phi)
    {
        ArgumentNullException.ThrowIfNull(theta);
        ArgumentNullException.ThrowIfNull(phi);
        return X.FactorAt(Fn.Sin(theta) * Fn.Cos(phi)) * Y.FactorAt(Fn.Sin(theta) * Fn.Sin(phi));
    }

    /// <summary>Steers the beam to $(\theta_0, \varphi_0)$ given by its direction cosines along $x$ and $y$.</summary>
    public PlanarArray SteeredTo(Expression cosX, Expression cosY) => new(X.SteeredTo(cosX), Y.SteeredTo(cosY));
}
