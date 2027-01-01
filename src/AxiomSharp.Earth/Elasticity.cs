namespace AxiomSharp.Earth;

/// <summary>An isotropic elastic rock: bulk modulus $K$, shear modulus $G$ and density $\rho$, with its two wave speeds.</summary>
public sealed record ElasticMedium
{
    private ElasticMedium(Expression bulk, Expression shear, Expression density, Expression p, Expression s)
        => (BulkModulus, ShearModulus, Density, PSpeed, SSpeed) = (new(bulk), new(shear), new(density), new(p), new(s));

    /// <summary>$K$.</summary>
    public SiResult<Pressure> BulkModulus { get; }

    /// <summary>$G$; 0 for a liquid.</summary>
    public SiResult<Pressure> ShearModulus { get; }

    /// <summary>$\rho$ in kg/m³.</summary>
    public SiResult<MassDensity> Density { get; }

    /// <summary>$v_P = \sqrt{(K + 4G/3)/\rho}$.</summary>
    public SiResult<Speed> PSpeed { get; }

    /// <summary>$v_S = \sqrt{G/\rho}$.</summary>
    public SiResult<Speed> SSpeed { get; }

    /// <summary>Poisson's ratio $\nu = (3K - 2G)/(2(3K + G))$.</summary>
    public Expression PoissonRatio =>
        ((3 * BulkModulus.Value - 2 * ShearModulus.Value) / (2 * (3 * BulkModulus.Value + ShearModulus.Value))).Simplify();

    /// <summary>The rock with its moduli.</summary>
    public static ElasticMedium FromModuli(Si<Pressure> bulk, Si<Pressure> shear, Si<MassDensity> density)
    {
        var k = Inputs.Positive(bulk.Value, "bulk modulus");
        var g = Inputs.NotNegative(shear.Value, "shear modulus");
        var rho = Inputs.Positive(density.Value, "density");
        return new(k, g, rho, Fn.Sqrt(((k + 4 * g / 3) / rho).Simplify()).Simplify(), Fn.Sqrt((g / rho).Simplify()).Simplify());
    }

    /// <summary>The rock with its wave speeds: $G = \rho v_S^2$, $K = \rho (v_P^2 - 4 v_S^2/3)$.</summary>
    public static ElasticMedium FromSpeeds(Si<Speed> pSpeed, Si<Speed> sSpeed, Si<MassDensity> density)
    {
        var p = Inputs.Positive(pSpeed.Value, "P speed");
        var s = Inputs.NotNegative(sSpeed.Value, "S speed");
        var rho = Inputs.Positive(density.Value, "density");
        var bulk = Inputs.Positive(rho * (p * p - 4 * s * s / 3), "bulk modulus of these speeds");
        return new(bulk, (rho * s * s).Simplify(), rho, p, s);
    }

    /// <summary>Poisson's ratio from the speeds alone, $\nu = \frac{r^2 - 2}{2(r^2 - 1)}$ with $r = v_P/v_S$.</summary>
    public static Expression PoissonFromSpeeds(Si<Speed> pSpeed, Si<Speed> sSpeed)
    {
        var p = Inputs.Positive(pSpeed.Value, "P speed");
        var s = Inputs.Positive(sSpeed.Value, "S speed");
        Inputs.Positive(3 * p * p - 4 * s * s, "bulk modulus of these speeds");
        var r2 = (p * p / (s * s)).Simplify();
        return ((r2 - 2) / (2 * (r2 - 1))).Simplify();
    }

    /// <summary>The ratio $v_P/v_S = \sqrt{2(1-\nu)/(1-2\nu)}$ for a Poisson ratio in $(-1, 1/2)$.</summary>
    public static Expression SpeedRatio(Expression poisson)
    {
        ArgumentNullException.ThrowIfNull(poisson);
        Inputs.Positive(1 - 2 * poisson, "difference 1 - 2 nu (nu < 1/2)");
        Inputs.Positive(1 + poisson, "sum 1 + nu (nu > -1)");
        return Fn.Sqrt((2 * (1 - poisson) / (1 - 2 * poisson)).Simplify()).Simplify();
    }
}
