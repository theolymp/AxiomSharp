namespace AxiomSharp.Physics;

/// <summary>
/// Physical laws between vector quantities: force, momentum, torque, angular momentum, work, the Lorentz force and
/// Coulomb's law. Every method checks the dimensions of its arguments, computes exactly with
/// <see cref="VectorQuantity"/> components and reports the law and the result through <see cref="Steps"/>.
/// </summary>
/// <remarks>
/// The Coulomb constant $k = 1/(4\pi\varepsilon_0)$ is a measured quantity since the 2019 SI revision and is therefore
/// a parameter (for example $k \approx 8.987\,551\,79\times10^{9}\ \mathrm{N\,m^2/C^2}$); pass the value appropriate
/// to your accuracy.
/// </remarks>
public static class VectorLaws
{
    private static readonly Dimensions Charge = Dimensions.ElectricChargeDimension;
    private static readonly Dimensions CoulombConstantDimension = Dimensions.ForceDimension * Dimensions.AreaDimension / Charge.Power(2);

    private static void Require(IDimensional q, Dimensions expected, string name)
    {
        var d = q.GetDimensions();
        if (d != expected)
        {
            throw new DimensionalAnalysisException($"{name} must have dimension [{expected}], got [{d}].");
        }
    }

    private static VectorQuantity Report(string law, string formula, VectorQuantity result)
    {
        if (Steps.IsRecording)
        {
            Steps.AddFormula(law, formula, rule: law);
            Steps.AddFormula($"Result in {result.Unit.Symbol}", result.ToLatex());
        }
        return result;
    }

    private static Quantity Report(string law, string formula, Quantity result, bool approximate = false)
    {
        if (Steps.IsRecording)
        {
            Steps.AddFormula(law, formula, rule: law);
            Steps.AddFormula($"Result in {result.Unit.Symbol}", result.ToLatex(), approximate: approximate);
        }
        return result;
    }

    /// <summary>Newton's second law $\vec F = m\,\vec a$.</summary>
    public static VectorQuantity Force(Quantity mass, VectorQuantity acceleration)
    {
        Require(mass, Dimensions.MassDimension, "mass");
        Require(acceleration, Dimensions.AccelerationDimension, "acceleration");
        return Report("Newton's second law", @"\vec F = m\,\vec a", mass * acceleration);
    }

    /// <summary>Resultant (net) force $\vec F = \sum_k \vec F_k$ of forces acting on one body.</summary>
    public static VectorQuantity Resultant(params VectorQuantity[] forces)
    {
        if (forces.Length == 0)
        {
            throw new ArgumentException("At least one force is required.", nameof(forces));
        }

        foreach (var f in forces)
        {
            Require(f, Dimensions.ForceDimension, "force");
        }

        var sum = forces.Skip(1).Aggregate(forces[0], (a, b) => a + b);
        return Report("Superposition of forces", @"\vec F = \sum_k \vec F_k", sum);
    }

    /// <summary>Momentum $\vec p = m\,\vec v$.</summary>
    public static VectorQuantity Momentum(Quantity mass, VectorQuantity velocity)
    {
        Require(mass, Dimensions.MassDimension, "mass");
        Require(velocity, Dimensions.SpeedDimension, "velocity");
        return Report("Momentum", @"\vec p = m\,\vec v", mass * velocity);
    }

    /// <summary>
    /// Velocity after a perfectly inelastic collision, $\vec v = \dfrac{m_1\vec v_1 + m_2\vec v_2}{m_1 + m_2}$
    /// (conservation of momentum, the bodies stick together).
    /// </summary>
    public static VectorQuantity InelasticCollision(Quantity m1, VectorQuantity v1, Quantity m2, VectorQuantity v2)
    {
        var p = Momentum(m1, v1) + Momentum(m2, v2);
        return Report("Conservation of momentum", @"\vec v = \frac{m_1\vec v_1 + m_2\vec v_2}{m_1 + m_2}", p / (m1 + m2));
    }

    /// <summary>Torque about the origin $\vec\tau = \vec r\times\vec F$ ($\vec r$ from the pivot to the point of application).</summary>
    public static VectorQuantity Torque(VectorQuantity position, VectorQuantity force)
    {
        Require(position, Dimensions.LengthDimension, "position");
        Require(force, Dimensions.ForceDimension, "force");
        return Report("Torque", @"\vec\tau = \vec r\times\vec F", position.Cross(force));
    }

    /// <summary>Angular momentum about the origin $\vec L = \vec r\times\vec p$.</summary>
    public static VectorQuantity AngularMomentum(VectorQuantity position, VectorQuantity momentum)
    {
        Require(position, Dimensions.LengthDimension, "position");
        Require(momentum, Dimensions.MomentumDimension, "momentum");
        return Report("Angular momentum", @"\vec L = \vec r\times\vec p", position.Cross(momentum));
    }

    /// <summary>Work of a constant force along a straight displacement, $W = \vec F\cdot\vec s$.</summary>
    public static Quantity Work(VectorQuantity force, VectorQuantity displacement)
    {
        Require(force, Dimensions.ForceDimension, "force");
        Require(displacement, Dimensions.LengthDimension, "displacement");
        return Report("Work", @"W = \vec F\cdot\vec s", force.Dot(displacement).ConvertTo(PhysicalUnit.Joule));
    }

    /// <summary>Power of a force acting on a moving body, $P = \vec F\cdot\vec v$.</summary>
    public static Quantity Power(VectorQuantity force, VectorQuantity velocity)
    {
        Require(force, Dimensions.ForceDimension, "force");
        Require(velocity, Dimensions.SpeedDimension, "velocity");
        return Report("Power", @"P = \vec F\cdot\vec v", force.Dot(velocity).ConvertTo(PhysicalUnit.Watt));
    }

    /// <summary>
    /// Lorentz force on a point charge $q$ moving with $\vec v$ in an electric field $\vec E$ and a magnetic flux density
    /// $\vec B$: $\vec F = q\,(\vec E + \vec v\times\vec B)$.
    /// </summary>
    public static VectorQuantity LorentzForce(Quantity charge, VectorQuantity electricField, VectorQuantity velocity, VectorQuantity magneticField)
    {
        Require(charge, Charge, "charge");
        Require(electricField, Dimensions.ElectricFieldDimension, "electric field");
        Require(velocity, Dimensions.SpeedDimension, "velocity");
        Require(magneticField, Dimensions.MagneticFluxDensityDimension, "magnetic flux density");
        if (Steps.IsRecording)
        {
            Steps.AddFormula("Velocity cross magnetic flux density", $@"\vec v\times\vec B = {velocity.Cross(magneticField).ToLatex()}", rule: "vector product");
        }

        return Report("Lorentz force", @"\vec F = q\,(\vec E + \vec v\times\vec B)", charge * (electricField + velocity.Cross(magneticField)));
    }

    /// <summary>Force on a straight conductor of length vector $\vec l$ carrying current $I$ in a field $\vec B$: $\vec F = I\,\vec l\times\vec B$.</summary>
    public static VectorQuantity ForceOnConductor(Quantity current, VectorQuantity length, VectorQuantity magneticField)
    {
        Require(current, Dimensions.ElectricCurrentDimension, "current");
        Require(length, Dimensions.LengthDimension, "length");
        Require(magneticField, Dimensions.MagneticFluxDensityDimension, "magnetic flux density");
        return Report("Force on a current-carrying conductor", @"\vec F = I\,\vec l\times\vec B", current * length.Cross(magneticField));
    }

    /// <summary>
    /// Coulomb force exerted by charge $q_1$ at the origin on charge $q_2$ at position $\vec r$:
    /// $\vec F = k\,\dfrac{q_1 q_2}{|\vec r|^3}\,\vec r$ (repulsive for equal signs). Exact when $|\vec r|$ is rational.
    /// </summary>
    public static VectorQuantity CoulombForce(Quantity q1, Quantity q2, VectorQuantity position, Quantity coulombConstant, EvaluationContext? context = null)
    {
        Require(q1, Charge, "charge q1");
        Require(q2, Charge, "charge q2");
        Require(position, Dimensions.LengthDimension, "position");
        Require(coulombConstant, CoulombConstantDimension, "Coulomb constant");
        var r = position.Magnitude(context);
        var f = coulombConstant * q1 * q2 / r.Pow(3) * position;
        return Report("Coulomb's law", @"\vec F = k\,\frac{q_1 q_2}{|\vec r|^3}\,\vec r", f);
    }

    /// <summary>
    /// Electric field of a point charge $q$ at the origin, at position $\vec r$: $\vec E = k\,\dfrac{q}{|\vec r|^3}\,\vec r$.
    /// </summary>
    public static VectorQuantity PointChargeField(Quantity charge, VectorQuantity position, Quantity coulombConstant, EvaluationContext? context = null)
    {
        Require(charge, Charge, "charge");
        Require(position, Dimensions.LengthDimension, "position");
        Require(coulombConstant, CoulombConstantDimension, "Coulomb constant");
        var r = position.Magnitude(context);
        var e = coulombConstant * charge / r.Pow(3) * position;
        return Report("Field of a point charge", @"\vec E = k\,\frac{q}{|\vec r|^3}\,\vec r", e);
    }

    /// <summary>Superposition of the fields of several point charges $(q_k, \vec r_k)$ at the point $\vec x$: $\vec E = \sum_k k\,q_k\,\dfrac{\vec x - \vec r_k}{|\vec x - \vec r_k|^3}$.</summary>
    [System.Runtime.CompilerServices.OverloadResolutionPriority(1)]
    public static VectorQuantity FieldOfCharges(VectorQuantity point, Quantity coulombConstant, EvaluationContext? context, params (Quantity Charge, VectorQuantity Position)[] charges)
    {
        if (charges.Length == 0)
        {
            throw new ArgumentException("At least one charge is required.", nameof(charges));
        }

        VectorQuantity? sum = null;
        using (Steps.Section("Fields of the single charges"))
        {
            foreach (var (q, r) in charges)
            {
                var e = PointChargeField(q, point - r, coulombConstant, context);
                sum = sum is null ? e : sum + e;
            }
        }

        return Report("Superposition of electric fields", @"\vec E = \sum_k \vec E_k", sum!);
    }

    // Parameters with their unit: a typed quantity such as 2.Kilograms(), or a plain number in the coherent SI unit.

    private static Quantity Exact<TKind>(Si<TKind> value, string name)
        where TKind : ISiKind
    {
        var e = (value.ValueOrNull ?? throw new ArgumentNullException(name, $"No {TKind.Name} was given for {name}.")).Simplify();
        return e is ConstantExpression { Value: var number }
            ? Quantity.FromSI(number, TKind.Dimensions)
            : throw new ArgumentException($"{name} must be a rational number, got {e}: the vector laws compute with exact numbers.", name);
    }

    /// <summary>Newton's second law $\vec F = m\,\vec a$; a plain number is in kg.</summary>
    public static VectorQuantity Force(Si<Mass> mass, VectorQuantity acceleration) => Force(Exact(mass, nameof(mass)), acceleration);

    /// <summary>Momentum $\vec p = m\,\vec v$; a plain number is in kg.</summary>
    public static VectorQuantity Momentum(Si<Mass> mass, VectorQuantity velocity) => Momentum(Exact(mass, nameof(mass)), velocity);

    /// <summary>Velocity after a perfectly inelastic collision; plain numbers are in kg.</summary>
    public static VectorQuantity InelasticCollision(Si<Mass> m1, VectorQuantity v1, Si<Mass> m2, VectorQuantity v2)
        => InelasticCollision(Exact(m1, nameof(m1)), v1, Exact(m2, nameof(m2)), v2);

    /// <summary>Lorentz force $\vec F = q\,(\vec E + \vec v\times\vec B)$; a plain number is in C.</summary>
    public static VectorQuantity LorentzForce(Si<ElectricCharge> charge, VectorQuantity electricField, VectorQuantity velocity, VectorQuantity magneticField)
        => LorentzForce(Exact(charge, nameof(charge)), electricField, velocity, magneticField);

    /// <summary>Force on a conductor $\vec F = I\,\vec l\times\vec B$; a plain number is in A.</summary>
    public static VectorQuantity ForceOnConductor(Si<ElectricCurrent> current, VectorQuantity length, VectorQuantity magneticField)
        => ForceOnConductor(Exact(current, nameof(current)), length, magneticField);

    /// <summary>Coulomb's law; plain numbers are in C, the constant in N m^2/C^2.</summary>
    public static VectorQuantity CoulombForce(Si<ElectricCharge> q1, Si<ElectricCharge> q2, VectorQuantity position,
        Si<ElectricForceConstant> coulombConstant, EvaluationContext? context = null)
        => CoulombForce(Exact(q1, nameof(q1)), Exact(q2, nameof(q2)), position, Exact(coulombConstant, nameof(coulombConstant)), context);

    /// <summary>Field of a point charge; a plain number is in C, the constant in N m^2/C^2.</summary>
    public static VectorQuantity PointChargeField(Si<ElectricCharge> charge, VectorQuantity position,
        Si<ElectricForceConstant> coulombConstant, EvaluationContext? context = null)
        => PointChargeField(Exact(charge, nameof(charge)), position, Exact(coulombConstant, nameof(coulombConstant)), context);

    /// <summary>Superposed field of point charges; plain numbers are in C, the constant in N m^2/C^2.</summary>
    public static VectorQuantity FieldOfCharges(VectorQuantity point, Si<ElectricForceConstant> coulombConstant, EvaluationContext? context,
        params (Si<ElectricCharge> Charge, VectorQuantity Position)[] charges)
        => FieldOfCharges(point, Exact(coulombConstant, nameof(coulombConstant)), context,
            [.. charges.Select(c => (Exact(c.Charge, "charge"), c.Position))]);
}
