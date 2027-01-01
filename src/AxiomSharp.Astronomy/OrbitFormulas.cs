using AxiomSharp.Physics;
using AxiomSharp.Units.Quantities;

namespace AxiomSharp.Astronomy;

/// <summary>The variables of <see cref="OrbitFormulas"/>.</summary>
public static class OrbitVariables
{
    /// <summary>The gravitational parameter $\mu$ of the central body.</summary>
    public static PhysicalVariable<GravitationalParameter> Mu { get; } = new("mu", @"\mu", "gravitational parameter");

    /// <summary>The distance $r$ from the central body.</summary>
    public static PhysicalVariable<Length> Radius { get; } = new("r", "r", "distance");

    /// <summary>The semi-major axis $a$.</summary>
    public static PhysicalVariable<Length> SemiMajorAxis { get; } = new("a", "a", "semi-major axis");

    /// <summary>The periapsis distance $q$.</summary>
    public static PhysicalVariable<Length> PeriapsisDistance { get; } = new("q", "q", "periapsis distance");

    /// <summary>The apoapsis distance $Q$.</summary>
    public static PhysicalVariable<Length> ApoapsisDistance { get; } = new("Q", "Q", "apoapsis distance");

    /// <summary>The speed $v$.</summary>
    public static PhysicalVariable<Speed> Speed { get; } = new("v", "v", "orbital speed");

    /// <summary>The period $T$.</summary>
    public static PhysicalVariable<Duration> Period { get; } = new("T", "T", "period");

    /// <summary>The energy per mass $\varepsilon$.</summary>
    public static PhysicalVariable<SpecificEnergy> Energy { get; } = new("eps", @"\varepsilon", "specific energy");

    /// <summary>The angular momentum per mass $h$.</summary>
    public static PhysicalVariable<SpecificAngularMomentum> AngularMomentum { get; } = new("h", "h", "specific angular momentum");

    /// <summary>The eccentricity $e$.</summary>
    public static DimensionlessVariable Eccentricity { get; } = new("e", "e", "eccentricity");

    /// <summary>The change of speed $\Delta v$ that a rocket reaches.</summary>
    public static PhysicalVariable<Speed> DeltaV { get; } = new("dv", @"\Delta v", "change of speed");

    /// <summary>The effective exhaust speed $v_e$.</summary>
    public static PhysicalVariable<Speed> ExhaustSpeed { get; } = new("ve", "v_e", "exhaust speed");

    /// <summary>The mass ratio $R = m_0/m_1$, mass with propellant over mass after the burn.</summary>
    public static DimensionlessVariable MassRatio { get; } = new("R", "R", "mass ratio");
}

/// <summary>
/// The equations of an orbit as formulas that solve for any one of their quantities:
/// <c>OrbitFormulas.ThirdLaw.Solve(OrbitVariables.SemiMajorAxis, ...)</c>. They are algebraic relations and do not check
/// that the values belong to a possible orbit; <see cref="Orbit"/> does.
/// </summary>
public static class OrbitFormulas
{
    private const string Area = "Orbits";

    private static VariableExpression X(PhysicalVariable variable) => Expression.Variable(variable.Name);

    private static Expression Sq(Expression e) => Expression.Pow(e, 2);

    private static PhysicalFormula Formula(string name, Expression left, Expression right, PhysicalVariable[] variables,
        params (PhysicalVariable Name, Expression Value)[] solutions)
        => new(name, Area, left, right, variables, solutions.ToDictionary(s => s.Name.Name, s => s.Value, StringComparer.Ordinal));

    private static Expression V => X(OrbitVariables.Speed);
    private static Expression Mu => X(OrbitVariables.Mu);
    private static Expression R => X(OrbitVariables.Radius);
    private static Expression A => X(OrbitVariables.SemiMajorAxis);
    private static Expression Q => X(OrbitVariables.PeriapsisDistance);
    private static Expression Apo => X(OrbitVariables.ApoapsisDistance);
    private static Expression E => X(OrbitVariables.Eccentricity);
    private static Expression T => X(OrbitVariables.Period);
    private static Expression Eps => X(OrbitVariables.Energy);
    private static Expression H => X(OrbitVariables.AngularMomentum);

    /// <summary>The vis-viva law $v = \sqrt{\mu(2/r - 1/a)}$.</summary>
    public static PhysicalFormula VisViva { get; } = Formula("vis-viva law", X(OrbitVariables.Speed), Expression.Sqrt(Mu * (2 / R - 1 / A)),
        [OrbitVariables.Speed, OrbitVariables.Mu, OrbitVariables.Radius, OrbitVariables.SemiMajorAxis],
        (OrbitVariables.Mu, Sq(V) / (2 / R - 1 / A)),
        (OrbitVariables.Radius, 2 / (Sq(V) / Mu + 1 / A)),
        (OrbitVariables.SemiMajorAxis, 1 / (2 / R - Sq(V) / Mu)));

    /// <summary>Kepler's third law $T = 2\pi\sqrt{a^3/\mu}$.</summary>
    public static PhysicalFormula ThirdLaw { get; } = Formula("Kepler's third law", X(OrbitVariables.Period),
        2 * Expression.Pi * Expression.Sqrt(Expression.Pow(A, 3) / Mu),
        [OrbitVariables.Period, OrbitVariables.Mu, OrbitVariables.SemiMajorAxis],
        (OrbitVariables.SemiMajorAxis, Fn.Cbrt(Mu * Sq(T) / (4 * Sq(Expression.Pi)))),
        (OrbitVariables.Mu, 4 * Sq(Expression.Pi) * Expression.Pow(A, 3) / Sq(T)));

    /// <summary>The energy of an orbit, $\varepsilon = -\mu/(2a)$.</summary>
    public static PhysicalFormula Energy { get; } = Formula("orbital energy", X(OrbitVariables.Energy), -Mu / (2 * A),
        [OrbitVariables.Energy, OrbitVariables.Mu, OrbitVariables.SemiMajorAxis],
        (OrbitVariables.Mu, -2 * Eps * A), (OrbitVariables.SemiMajorAxis, -Mu / (2 * Eps)));

    /// <summary>The periapsis distance $q = a(1-e)$.</summary>
    public static PhysicalFormula Periapsis { get; } = Formula("periapsis distance", X(OrbitVariables.PeriapsisDistance), A * (1 - E),
        [OrbitVariables.PeriapsisDistance, OrbitVariables.SemiMajorAxis, OrbitVariables.Eccentricity],
        (OrbitVariables.SemiMajorAxis, Q / (1 - E)), (OrbitVariables.Eccentricity, 1 - Q / A));

    /// <summary>The apoapsis distance $Q = a(1+e)$ of an ellipse.</summary>
    public static PhysicalFormula Apoapsis { get; } = Formula("apoapsis distance", X(OrbitVariables.ApoapsisDistance), A * (1 + E),
        [OrbitVariables.ApoapsisDistance, OrbitVariables.SemiMajorAxis, OrbitVariables.Eccentricity],
        (OrbitVariables.SemiMajorAxis, Apo / (1 + E)), (OrbitVariables.Eccentricity, Apo / A - 1));

    /// <summary>The angular momentum $h = \sqrt{\mu q(1+e)}$.</summary>
    public static PhysicalFormula AngularMomentum { get; } = Formula("angular momentum of an orbit", X(OrbitVariables.AngularMomentum),
        Expression.Sqrt(Mu * Q * (1 + E)),
        [OrbitVariables.AngularMomentum, OrbitVariables.Mu, OrbitVariables.PeriapsisDistance, OrbitVariables.Eccentricity],
        (OrbitVariables.Mu, Sq(H) / (Q * (1 + E))), (OrbitVariables.PeriapsisDistance, Sq(H) / (Mu * (1 + E))),
        (OrbitVariables.Eccentricity, Sq(H) / (Mu * Q) - 1));

    /// <summary>The speed of a circular orbit, $v = \sqrt{\mu/r}$.</summary>
    public static PhysicalFormula CircularSpeed { get; } = Formula("circular orbit speed", X(OrbitVariables.Speed), Expression.Sqrt(Mu / R),
        [OrbitVariables.Speed, OrbitVariables.Mu, OrbitVariables.Radius],
        (OrbitVariables.Mu, Sq(V) * R), (OrbitVariables.Radius, Mu / Sq(V)));

    /// <summary>The escape speed $v = \sqrt{2\mu/r}$.</summary>
    public static PhysicalFormula EscapeSpeed { get; } = Formula("escape speed", X(OrbitVariables.Speed), Expression.Sqrt(2 * Mu / R),
        [OrbitVariables.Speed, OrbitVariables.Mu, OrbitVariables.Radius],
        (OrbitVariables.Mu, Sq(V) * R / 2), (OrbitVariables.Radius, 2 * Mu / Sq(V)));

    /// <summary>The rocket equation $\Delta v = v_e\ln R$ with the mass ratio $R = m_0/m_1$.</summary>
    public static PhysicalFormula Rocket { get; } = Formula("rocket equation", X(OrbitVariables.DeltaV),
        X(OrbitVariables.ExhaustSpeed) * Fn.Ln(X(OrbitVariables.MassRatio)),
        [OrbitVariables.DeltaV, OrbitVariables.ExhaustSpeed, OrbitVariables.MassRatio],
        (OrbitVariables.ExhaustSpeed, X(OrbitVariables.DeltaV) / Fn.Ln(X(OrbitVariables.MassRatio))),
        (OrbitVariables.MassRatio, Fn.Exp(X(OrbitVariables.DeltaV) / X(OrbitVariables.ExhaustSpeed))));
}
