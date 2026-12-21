namespace AxiomSharp.Calculus;

public static partial class ComplexAnalysis
{
    /// <summary>Typed-variable form of the overload that takes the variable by name.</summary>
    public static LaurentSeries LaurentAtInfinity(Expression f, VariableExpression z, int minPower, int maxPower)
        => SymbolIsolation.Distinct(f, z, (e, name) => LaurentAtInfinity(e, name, minPower, maxPower));

    /// <summary>
    /// Laurent series of a rational function at $\infty$: the expansion $\sum_n c_n z^n$ valid for $|z| \gt R$, $R$ the largest
    /// modulus of a pole (the outermost annulus around $0$). It has finitely many positive powers (the polynomial part) and
    /// $c_{-1}$ is minus the residue at $\infty$.
    /// </summary>
    /// <remarks>
    /// Equivalent to <see cref="Laurent"/> around $0$ with a radius beyond every pole: each partial fraction is expanded in
    /// powers of $\delta/z$, $\frac{1}{(z - \delta)^k} = \sum_{n\ge0}\binom{n+k-1}{k-1}\frac{\delta^n}{z^{n+k}}$.
    /// </remarks>
    public static LaurentSeries LaurentAtInfinity(Expression f, string z, int minPower, int maxPower)
    {
        ArgumentNullException.ThrowIfNull(f);
        var poles = LaurentAnalysis.PoleDistances(f, z, ComplexOf<Rational>.Zero);
        var radius = poles.Count == 0 ? Rational.One : Rational.Floor(poles.Max(p => p.Approximation)) + 1;
        Steps.Add("Expansion at infinity: the annulus |z| > R outside all poles");
        return Laurent(f, z, ComplexOf<Rational>.Zero, minPower, maxPower, radius);
    }

    /// <summary>Typed-variable form of the overload that takes the variable by name.</summary>
    public static SingularityClassification ClassifySingularityAtInfinity(Expression f, VariableExpression z)
        => SymbolIsolation.Distinct(f, z, (e, name) => ClassifySingularityAtInfinity(e, name));

    /// <summary>
    /// Classifies the point $\infty$ for $f$ through $g(w) = f(1/w)$ at $w = 0$: $f$ is regular at $\infty$ (with a zero of order $k$
    /// when $f \sim c z^{-k}$), has a pole of order $m$ ($f \sim c z^m$), an essential singularity (for example $e^z$, $\sin z$) or a
    /// branch point (for example $\sqrt z$, $\ln z$).
    /// </summary>
    /// <remarks>A removable singularity of $g$ at $0$ (which every expression in $1/w$ formally has) counts as regular at $\infty$.</remarks>
    public static SingularityClassification ClassifySingularityAtInfinity(Expression f, string z)
    {
        ArgumentNullException.ThrowIfNull(f);
        var w = z == "w" ? "w₁" : "w";
        var g = f.Substitute(z, 1 / Expression.Variable(w)).Tidy();
        Steps.AddFormula("Point at infinity", $"g({w}) = f(1/{w}) = {g.ToLatex()}", "z = 1/w");
        var r = ClassifySingularity(g, w, ComplexOf<Rational>.Zero);
        return r.Kind == SingularityKind.Removable ? r with { Kind = SingularityKind.Regular } : r;
    }
}
