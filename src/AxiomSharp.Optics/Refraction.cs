namespace AxiomSharp.Optics;

/// <summary>
/// Refraction at a plane interface from the index $n_1$ to $n_2$, angles in radians measured from the normal:
/// $n_1 \sin\theta_1 = n_2 \sin\theta_2$.
/// </summary>
public static class Refraction
{
    /// <summary>$\sin\theta_2 = (n_1/n_2)\sin\theta_1$.</summary>
    public static Expression SinRefracted(Expression n1, Expression n2, Expression sinIncidence)
    {
        OpticsMath.Positive(n1, nameof(n1));
        OpticsMath.Positive(n2, nameof(n2));
        ArgumentNullException.ThrowIfNull(sinIncidence);
        return (n1 * sinIncidence / n2).Tidy();
    }

    /// <summary>The refracted angle $\theta_2 = \arcsin((n_1/n_2)\sin\theta_1)$; with letters it holds while the argument is at most 1.</summary>
    /// <exception cref="InvalidOperationException">Total internal reflection.</exception>
    public static Expression Angle(Expression n1, Expression n2, Expression incidence)
    {
        ArgumentNullException.ThrowIfNull(incidence);
        var sine = SinRefracted(n1, n2, OpticsMath.CosSin(OpticsMath.QuarterRange(incidence, nameof(incidence))).Sin);
        if (IsTotal(sine))
        {
            throw new InvalidOperationException($"Total internal reflection: sin of the refracted angle would be {sine}; there is no refracted ray.");
        }

        Steps.Add("Sine of the refracted angle", sine, rule: "Snell");
        return Fn.Asin(sine).Tidy();
    }

    internal static bool IsTotal(Expression sine) => OpticsMath.Decided((OpticsMath.Square(sine) - 1).Tidy()) > 0;

    /// <summary>$\theta_c = \arcsin(n_2/n_1)$, only towards a thinner medium.</summary>
    /// <exception cref="InvalidOperationException">$n_2 \ge n_1$.</exception>
    public static Expression CriticalAngle(Expression n1, Expression n2)
    {
        OpticsMath.Positive(n1, nameof(n1));
        OpticsMath.Positive(n2, nameof(n2));
        return OpticsMath.Sign((n1 - n2).Tidy()) is 0 or -1
            ? throw new InvalidOperationException("Total internal reflection needs n1 > n2; there is no critical angle.")
            : Fn.Asin((n2 / n1).Tidy()).Tidy();
    }

    /// <summary>$\theta_B = \arctan(n_2/n_1)$: the reflected light has no p component.</summary>
    public static Expression BrewsterAngle(Expression n1, Expression n2) =>
        Fn.Atan((OpticsMath.Positive(n2, nameof(n2)) / OpticsMath.Positive(n1, nameof(n1))).Tidy()).Tidy();
}

/// <summary>A prism of apex angle $\alpha$ and index $n$ in a medium of index 1.</summary>
public static class Prism
{
    /// <summary>
    /// The deflection for the angle of incidence $\theta$:
    /// $\delta = \theta + \arcsin\big(\sin\alpha\sqrt{n^2 - \sin^2\theta} - \cos\alpha\sin\theta\big) - \alpha$.
    /// </summary>
    /// <exception cref="InvalidOperationException">The ray is totally reflected at the second face.</exception>
    public static Expression Deviation(Expression n, Expression apex, Expression incidence)
    {
        OpticsMath.Positive(n, nameof(n));
        Apex(apex);
        var s = OpticsMath.CosSin(OpticsMath.QuarterRange(incidence, nameof(incidence))).Sin;
        var inside = (OpticsMath.Square(n) - OpticsMath.Square(s)).Tidy();
        if (OpticsMath.Decided(inside) < 0)
        {
            throw new InvalidOperationException("Total internal reflection at the first face: the ray does not enter the prism.");
        }

        var (cos, sin) = OpticsMath.CosSin(apex);
        var exit = (sin * Expression.Sqrt(inside) - cos * s).Tidy();
        return Refraction.IsTotal(exit)
            ? throw new InvalidOperationException("Total internal reflection at the second face: the ray does not leave there.")
            : (incidence + Fn.Asin(exit) - apex).Tidy();
    }

    /// <summary>The smallest deflection, for the symmetric path: $2\arcsin(n\sin(\alpha/2)) - \alpha$.</summary>
    /// <exception cref="InvalidOperationException">$n\sin(\alpha/2) &gt; 1$.</exception>
    public static Expression MinimumDeviation(Expression n, Expression apex)
    {
        OpticsMath.Positive(n, nameof(n));
        Apex(apex);
        var s = (n * Fn.Sin(apex / 2)).Tidy();
        return Refraction.IsTotal(s)
            ? throw new InvalidOperationException("No ray passes symmetrically: n sin(apex/2) exceeds 1.")
            : (2 * Fn.Asin(s) - apex).Tidy();
    }

    /// <summary>The index from a measured minimum deflection: $n = \sin((\alpha+\delta)/2)/\sin(\alpha/2)$.</summary>
    public static Expression Index(Expression apex, Expression minimumDeviation)
    {
        Apex(apex);
        OpticsMath.NotNegative(minimumDeviation, nameof(minimumDeviation));
        if (OpticsMath.Sign((Fn.Pi - apex - minimumDeviation).Tidy()) is -1)
        {
            throw new ArgumentOutOfRangeException(nameof(minimumDeviation), "A prism deflects by at most pi - apex.");
        }

        return (Fn.Sin((apex + minimumDeviation) / 2) / Fn.Sin(apex / 2)).Tidy();
    }

    private static void Apex(Expression apex)
    {
        OpticsMath.Positive(apex, nameof(apex));
        if (OpticsMath.Sign((Fn.Pi - apex).Tidy()) is 0 or -1)
        {
            throw new ArgumentOutOfRangeException(nameof(apex), "The apex angle lies below pi.");
        }
    }
}
