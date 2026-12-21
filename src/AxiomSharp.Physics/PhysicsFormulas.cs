namespace AxiomSharp.Physics;

/// <summary>
/// A catalogue of elementary physical laws as <see cref="PhysicalFormula"/>s: kinematics, Newton's laws, work, energy and
/// power, oscillations, the ideal gas law, Ohm's and Kirchhoff's laws and the thin lens. Every formula knows the SI
/// unit and dimension of its variables and can be solved exactly for each variable that appears linearly (or, where noted,
/// as a root).
/// </summary>
/// <remarks>
/// Symbols and sign conventions are stated in each member's summary. All formulas are written for SI base and
/// derived units (m, kg, s, A, K, mol); convert other units first with <c>AxiomSharp.Units</c>.
/// </remarks>
public static partial class PhysicsFormulas
{

    private static PhysicalVariable Var(string name, string symbol, string quantity, string unit, Rational? value = null)
        => new(name, symbol, quantity, unit, value);

    private static Expression X(string name) => Expression.Variable(name);

    private static Expression Half => new Rational(1, 2);

    private static Expression Sq(Expression e) => Expression.Pow(e, 2);

    private static Expression Sqrt(Expression e) => Expression.Sqrt(e);

    private static Dictionary<string, Expression> Solutions(params (string Name, Expression Expr)[] items)
        => items.ToDictionary(i => i.Name, i => i.Expr, StringComparer.Ordinal);

    // Shared variable descriptions
    private static readonly PhysicalVariable Distance = Var("s", "s", "displacement", "m");
    private static readonly PhysicalVariable Time = Var("t", "t", "time", "s");
    private static readonly PhysicalVariable Velocity = Var("v", "v", "velocity", "m/s");
    private static readonly PhysicalVariable InitialVelocity = Var("v0", "v_0", "initial velocity", "m/s");
    private static readonly PhysicalVariable Acceleration = Var("a", "a", "acceleration", "m/s^2");
    private static readonly PhysicalVariable Mass = Var("m", "m", "mass", "kg");
    private static readonly PhysicalVariable Force = Var("F", "F", "force", "N");
    private static readonly PhysicalVariable Energy = Var("E", "E", "energy", "J");
    private static readonly PhysicalVariable Gravity = Var("g", "g", "gravitational acceleration", "m/s^2", PhysicalConstants.StandardGravity);

    /// <summary>Kinematics: motion without regard to its cause.</summary>
    public static class Kinematics
    {
        /// <summary>Uniform motion $s = v\,t$.</summary>
        public static PhysicalFormula UniformMotion { get; } = new("Uniform motion", "Kinematics",
            X("s"), X("v") * X("t"),
            [Distance, Velocity, Time],
            Solutions(("v", X("s") / X("t")), ("t", X("s") / X("v"))));

        /// <summary>Velocity under constant acceleration $v = v_0 + a\,t$.</summary>
        public static PhysicalFormula VelocityTime { get; } = new("Velocity under constant acceleration", "Kinematics",
            X("v"), X("v0") + X("a") * X("t"),
            [Velocity, InitialVelocity, Acceleration, Time],
            Solutions(
                ("v0", X("v") - X("a") * X("t")),
                ("a", (X("v") - X("v0")) / X("t")),
                ("t", (X("v") - X("v0")) / X("a"))));

        /// <summary>Displacement under constant acceleration $s = v_0 t + \tfrac12 a t^2$ (rearranged for $s$, $v_0$, $a$; the two roots for $t$ come from <see cref="PhysicalFormula.SolveAll(string, EvaluationContext)"/>).</summary>
        public static PhysicalFormula Displacement { get; } = new("Displacement under constant acceleration", "Kinematics",
            X("s"), X("v0") * X("t") + Half * X("a") * Sq(X("t")),
            [Distance, InitialVelocity, Acceleration, Time],
            Solutions(
                ("v0", (X("s") - Half * X("a") * Sq(X("t"))) / X("t")),
                ("a", 2 * (X("s") - X("v0") * X("t")) / Sq(X("t")))));

        /// <summary>
        /// Time-independent relation $v^2 = v_0^2 + 2 a s$. Solving for $v$ or $v_0$ returns the non-negative root (<see cref="PhysicalFormula.SolveAll(string, EvaluationContext)"/> returns both).
        /// </summary>
        public static PhysicalFormula VelocitySquared { get; } = new("Velocity without time", "Kinematics",
            Sq(X("v")), Sq(X("v0")) + 2 * X("a") * X("s"),
            [Velocity, InitialVelocity, Acceleration, Distance],
            Solutions(
                ("v", Sqrt(Sq(X("v0")) + 2 * X("a") * X("s"))),
                ("v0", Sqrt(Sq(X("v")) - 2 * X("a") * X("s"))),
                ("a", (Sq(X("v")) - Sq(X("v0"))) / (2 * X("s"))),
                ("s", (Sq(X("v")) - Sq(X("v0"))) / (2 * X("a")))));

        /// <summary>Centripetal acceleration $a = v^2 / r$ of uniform circular motion.</summary>
        public static PhysicalFormula CentripetalAcceleration { get; } = new("Centripetal acceleration", "Kinematics",
            X("a"), Sq(X("v")) / X("r"),
            [Acceleration, Velocity, Var("r", "r", "radius", "m")],
            Solutions(("r", Sq(X("v")) / X("a")), ("v", Sqrt(X("a") * X("r")))));
    }

    /// <summary>Newton's laws and related relations of dynamics.</summary>
    public static class Dynamics
    {
        /// <summary>Second law $F = m\,a$.</summary>
        public static PhysicalFormula NewtonSecondLaw { get; } = new("Newton's second law", "Dynamics",
            X("F"), X("m") * X("a"),
            [Force, Mass, Acceleration],
            Solutions(("m", X("F") / X("a")), ("a", X("F") / X("m"))));

        /// <summary>Third law for two interacting bodies: the force on body A equals the negative of the force on body B, $F_{AB} = -F_{BA}$.</summary>
        public static PhysicalFormula NewtonThirdLaw { get; } = new("Newton's third law", "Dynamics",
            X("F_AB"), -X("F_BA"),
            [Var("F_AB", "F_{AB}", "force of B on A", "N"), Var("F_BA", "F_{BA}", "force of A on B", "N")],
            Solutions(("F_BA", -X("F_AB"))));

        /// <summary>Momentum $p = m\,v$ (Newton's second law in its original form is $F = \dot p$).</summary>
        public static PhysicalFormula Momentum { get; } = new("Momentum", "Dynamics",
            X("p"), X("m") * X("v"),
            [Var("p", "p", "momentum", "kg m/s"), Mass, Velocity],
            Solutions(("m", X("p") / X("v")), ("v", X("p") / X("m"))));

        /// <summary>Weight force $F = m\,g$ with the standard acceleration of gravity as default for $g$.</summary>
        public static PhysicalFormula Weight { get; } = new("Weight", "Dynamics",
            X("F"), X("m") * X("g"),
            [Force, Mass, Gravity],
            Solutions(("m", X("F") / X("g")), ("g", X("F") / X("m"))));

        /// <summary>Sliding friction $F = \mu N$ (dimensionless coefficient $\mu$, normal force $N$).</summary>
        public static PhysicalFormula Friction { get; } = new("Sliding friction", "Dynamics",
            X("F"), X("mu") * X("N"),
            [Force, Var("mu", @"\mu", "friction coefficient", ""), Var("N", "N", "normal force", "N")],
            Solutions(("mu", X("F") / X("N")), ("N", X("F") / X("mu"))));
    }

    /// <summary>Work, energy and power.</summary>
    public static class WorkEnergy
    {
        /// <summary>Work of a constant force along the direction of motion, $W = F\,s$.</summary>
        public static PhysicalFormula Work { get; } = new("Work", "Mechanics",
            X("W"), X("F") * X("s"),
            [Var("W", "W", "work", "J"), Force, Distance],
            Solutions(("F", X("W") / X("s")), ("s", X("W") / X("F"))));

        /// <summary>Kinetic energy $E = \tfrac12 m v^2$.</summary>
        public static PhysicalFormula KineticEnergy { get; } = new("Kinetic energy", "Mechanics",
            X("E"), Half * X("m") * Sq(X("v")),
            [Energy, Mass, Velocity],
            Solutions(("m", 2 * X("E") / Sq(X("v"))), ("v", Sqrt(2 * X("E") / X("m")))));

        /// <summary>Potential energy in a uniform gravitational field, $E = m\,g\,h$.</summary>
        public static PhysicalFormula PotentialEnergy { get; } = new("Gravitational potential energy", "Mechanics",
            X("E"), X("m") * X("g") * X("h"),
            [Energy, Mass, Gravity, Var("h", "h", "height", "m")],
            Solutions(("m", X("E") / (X("g") * X("h"))), ("h", X("E") / (X("m") * X("g"))), ("g", X("E") / (X("m") * X("h")))));

        /// <summary>Average power $P = W / t$.</summary>
        public static PhysicalFormula Power { get; } = new("Power", "Mechanics",
            X("P"), X("W") / X("t"),
            [Var("P", "P", "power", "W"), Var("W", "W", "work", "J"), Time],
            Solutions(("W", X("P") * X("t")), ("t", X("W") / X("P"))));

        /// <summary>Power of a force at constant velocity along the force, $P = F\,v$.</summary>
        public static PhysicalFormula MechanicalPower { get; } = new("Mechanical power", "Mechanics",
            X("P"), X("F") * X("v"),
            [Var("P", "P", "power", "W"), Force, Velocity],
            Solutions(("F", X("P") / X("v")), ("v", X("P") / X("F"))));
    }

    /// <summary>Oscillations.</summary>
    public static class Oscillations
    {
        /// <summary>Hooke's law $F = -k\,x$ for the restoring force of a spring.</summary>
        public static PhysicalFormula Hooke { get; } = new("Hooke's law", "Oscillations",
            X("F"), -X("k") * X("x"),
            [Force, Var("k", "k", "spring constant", "N/m"), Var("x", "x", "elongation", "m")],
            Solutions(("k", -X("F") / X("x")), ("x", -X("F") / X("k"))));

        /// <summary>Period of a mass on a spring, $T = 2\pi\sqrt{m/k}$.</summary>
        public static PhysicalFormula SpringPeriod { get; } = new("Period of a spring oscillator", "Oscillations",
            X("T"), 2 * Expression.Pi * Sqrt(X("m") / X("k")),
            [Var("T", "T", "period", "s"), Mass, Var("k", "k", "spring constant", "N/m")],
            Solutions(
                ("m", X("k") * Sq(X("T")) / (4 * Sq(Expression.Pi))),
                ("k", 4 * Sq(Expression.Pi) * X("m") / Sq(X("T")))));

        /// <summary>Period of a mathematical pendulum for small angles, $T = 2\pi\sqrt{L/g}$.</summary>
        public static PhysicalFormula PendulumPeriod { get; } = new("Period of a pendulum", "Oscillations",
            X("T"), 2 * Expression.Pi * Sqrt(X("L") / X("g")),
            [Var("T", "T", "period", "s"), Var("L", "L", "pendulum length", "m"), Gravity],
            Solutions(
                ("L", X("g") * Sq(X("T")) / (4 * Sq(Expression.Pi))),
                ("g", 4 * Sq(Expression.Pi) * X("L") / Sq(X("T")))));

        /// <summary>Frequency and period, $f = 1/T$.</summary>
        public static PhysicalFormula Frequency { get; } = new("Frequency", "Oscillations",
            X("f"), 1 / X("T"),
            [Var("f", "f", "frequency", "Hz"), Var("T", "T", "period", "s")],
            Solutions(("T", 1 / X("f"))));
    }

    /// <summary>Thermodynamics.</summary>
    public static partial class Thermodynamics
    {
        /// <summary>
        /// Ideal gas law $p\,V = n\,R\,T$ with the exact molar gas constant $R = N_A k_B$ as default for $R$.
        /// </summary>
        public static PhysicalFormula IdealGas { get; } = new("Ideal gas law", "Thermodynamics",
            X("p") * X("V"), X("n") * X("R") * X("T"),
            [
                Var("p", "p", "pressure", "Pa"),
                Var("V", "V", "volume", "m^3"),
                Var("n", "n", "amount of substance", "mol"),
                Var("R", "R", "molar gas constant", "J/(mol K)",
                    PhysicalConstants.GasConstant),
                Var("T", "T", "temperature", "K"),
            ],
            Solutions(
                ("p", X("n") * X("R") * X("T") / X("V")),
                ("V", X("n") * X("R") * X("T") / X("p")),
                ("n", X("p") * X("V") / (X("R") * X("T"))),
                ("T", X("p") * X("V") / (X("n") * X("R")))));
    }

    /// <summary>Electricity: Ohm's and Kirchhoff's laws.</summary>
    public static class Electricity
    {
        private static readonly PhysicalVariable Voltage = Var("U", "U", "voltage", "V");
        private static readonly PhysicalVariable Current = Var("I", "I", "current", "A");
        private static readonly PhysicalVariable Resistance = Var("R", "R", "resistance", "ohm");

        /// <summary>Ohm's law $U = R\,I$.</summary>
        public static PhysicalFormula Ohm { get; } = new("Ohm's law", "Electricity",
            X("U"), X("R") * X("I"),
            [Voltage, Resistance, Current],
            Solutions(("R", X("U") / X("I")), ("I", X("U") / X("R"))));

        /// <summary>Electric power $P = U\,I$.</summary>
        public static PhysicalFormula ElectricPower { get; } = new("Electric power", "Electricity",
            X("P"), X("U") * X("I"),
            [Var("P", "P", "power", "W"), Voltage, Current],
            Solutions(("U", X("P") / X("I")), ("I", X("P") / X("U"))));

        /// <summary>Charge $Q = I\,t$.</summary>
        public static PhysicalFormula Charge { get; } = new("Electric charge", "Electricity",
            X("Q"), X("I") * X("t"),
            [Var("Q", "Q", "charge", "C"), Current, Time],
            Solutions(("I", X("Q") / X("t")), ("t", X("Q") / X("I"))));

        /// <summary>
        /// Kirchhoff's current law at a node with one incoming and two outgoing branches, $I = I_1 + I_2$
        /// (the algebraic sum of the currents at a node is zero).
        /// </summary>
        public static PhysicalFormula KirchhoffCurrent { get; } = new("Kirchhoff's current law", "Electricity",
            X("I"), X("I1") + X("I2"),
            [Current, Var("I1", "I_1", "branch current 1", "A"), Var("I2", "I_2", "branch current 2", "A")],
            Solutions(("I1", X("I") - X("I2")), ("I2", X("I") - X("I1"))));

        /// <summary>
        /// Kirchhoff's voltage law for a loop with a source $U$ and two series elements, $U = U_1 + U_2$
        /// (the algebraic sum of the voltages around a loop is zero).
        /// </summary>
        public static PhysicalFormula KirchhoffVoltage { get; } = new("Kirchhoff's voltage law", "Electricity",
            X("U"), X("U1") + X("U2"),
            [Voltage, Var("U1", "U_1", "voltage across element 1", "V"), Var("U2", "U_2", "voltage across element 2", "V")],
            Solutions(("U1", X("U") - X("U2")), ("U2", X("U") - X("U1"))));

        /// <summary>Series connection $R = R_1 + R_2$.</summary>
        public static PhysicalFormula SeriesResistance { get; } = new("Resistors in series", "Electricity",
            X("R"), X("R1") + X("R2"),
            [Resistance, Var("R1", "R_1", "resistance 1", "ohm"), Var("R2", "R_2", "resistance 2", "ohm")],
            Solutions(("R1", X("R") - X("R2")), ("R2", X("R") - X("R1"))));

        /// <summary>Parallel connection $R = \dfrac{R_1 R_2}{R_1 + R_2}$ (that is, $1/R = 1/R_1 + 1/R_2$).</summary>
        public static PhysicalFormula ParallelResistance { get; } = new("Resistors in parallel", "Electricity",
            X("R"), X("R1") * X("R2") / (X("R1") + X("R2")),
            [Resistance, Var("R1", "R_1", "resistance 1", "ohm"), Var("R2", "R_2", "resistance 2", "ohm")],
            Solutions(("R1", X("R") * X("R2") / (X("R2") - X("R"))), ("R2", X("R") * X("R1") / (X("R1") - X("R")))));
    }

    /// <summary>Geometrical optics.</summary>
    public static partial class Optics
    {
        /// <summary>
        /// Thin lens equation $\dfrac1f = \dfrac1{d_o} + \dfrac1{d_i}$ (real-is-positive convention: object distance $d_o$,
        /// image distance $d_i$, focal length $f$).
        /// </summary>
        public static PhysicalFormula ThinLens { get; } = new("Thin lens equation", "Optics",
            1 / X("f"), 1 / X("d_o") + 1 / X("d_i"),
            [
                Var("f", "f", "focal length", "m"),
                Var("d_o", "d_o", "object distance", "m"),
                Var("d_i", "d_i", "image distance", "m"),
            ],
            Solutions(
                ("f", X("d_o") * X("d_i") / (X("d_o") + X("d_i"))),
                ("d_o", X("f") * X("d_i") / (X("d_i") - X("f"))),
                ("d_i", X("f") * X("d_o") / (X("d_o") - X("f")))));

        /// <summary>Lateral magnification of a thin lens, $m = -d_i / d_o$ (negative: inverted image).</summary>
        public static PhysicalFormula Magnification { get; } = new("Lens magnification", "Optics",
            X("M"), -X("d_i") / X("d_o"),
            [
                Var("M", "M", "magnification", ""),
                Var("d_o", "d_o", "object distance", "m"),
                Var("d_i", "d_i", "image distance", "m"),
            ],
            Solutions(("d_i", -X("M") * X("d_o")), ("d_o", -X("d_i") / X("M"))));

        /// <summary>
        /// Snell's law of refraction $n_1\sin\theta_1 = n_2\sin\theta_2$ (angles in radian). Sine values of rational angles
        /// are irrational, so results are approximated to the digits of the evaluation context.
        /// </summary>
        public static PhysicalFormula Snell { get; } = new("Snell's law", "Optics",
            X("n1") * Expression.Sin(X("theta1")), X("n2") * Expression.Sin(X("theta2")),
            [
                Var("n1", "n_1", "refractive index 1", ""),
                Var("n2", "n_2", "refractive index 2", ""),
                Var("theta1", @"\theta_1", "angle of incidence", "rad"),
                Var("theta2", @"\theta_2", "angle of refraction", "rad"),
            ],
            Solutions(
                ("n2", X("n1") * Expression.Sin(X("theta1")) / Expression.Sin(X("theta2"))),
                ("n1", X("n2") * Expression.Sin(X("theta2")) / Expression.Sin(X("theta1"))),
                ("theta2", Expression.Function("arcsin", X("n1") * Expression.Sin(X("theta1")) / X("n2")))));
    }

    /// <summary>Every formula of the catalogue.</summary>
    public static IReadOnlyList<PhysicalFormula> All => AllFormulas.Value;

    // Lazy: the nested catalogues read the shared variable descriptions of this class, so they must not be touched
    // from this class's static initializer.
    private static readonly Lazy<IReadOnlyList<PhysicalFormula>> AllFormulas = new(() =>
    [
        Kinematics.UniformMotion, Kinematics.VelocityTime, Kinematics.Displacement, Kinematics.VelocitySquared, Kinematics.CentripetalAcceleration,
        Dynamics.NewtonSecondLaw, Dynamics.NewtonThirdLaw, Dynamics.Momentum, Dynamics.Weight, Dynamics.Friction,
        WorkEnergy.Work, WorkEnergy.KineticEnergy, WorkEnergy.PotentialEnergy, WorkEnergy.Power, WorkEnergy.MechanicalPower,
        Oscillations.Hooke, Oscillations.SpringPeriod, Oscillations.PendulumPeriod, Oscillations.Frequency,
        Thermodynamics.IdealGas,
        Electricity.Ohm, Electricity.ElectricPower, Electricity.Charge, Electricity.KirchhoffCurrent, Electricity.KirchhoffVoltage,
        Electricity.SeriesResistance, Electricity.ParallelResistance,
        Optics.ThinLens, Optics.Magnification, Optics.Snell,
        Rotation.AngularVelocity, Rotation.AngularFrequency, Rotation.PointMassInertia, Rotation.ParallelAxis,
        Rotation.RotationalEnergy, Rotation.AngularMomentum, Rotation.SecondLaw, Rotation.RotationalPower,
        Waves.PhaseVelocity, Waves.WaveNumber, Waves.StringWaveSpeed, Waves.DopplerMovingSource, Waves.DopplerMovingObserver,
        Waves.SphericalIntensity,
        Electrostatics.Coulomb, Electrostatics.FieldStrength, Electrostatics.UniformField, Electrostatics.CapacitorCharge,
        Electrostatics.PlateCapacitor, Electrostatics.CapacitorEnergy, Electrostatics.ParallelCapacitance, Electrostatics.SeriesCapacitance,
        Magnetism.LorentzForce, Magnetism.ForceOnConductor, Magnetism.MagneticFlux, Magnetism.Induction, Magnetism.Solenoid,
        Magnetism.InductorEnergy,
        Thermodynamics.SensibleHeat, Thermodynamics.LinearExpansion, Thermodynamics.FirstLaw, Thermodynamics.CarnotEfficiency,
        Thermodynamics.HeatConduction, Thermodynamics.Isothermal,
        Optics.RefractiveIndex, Optics.LensPower, Optics.MirrorFocalLength, Optics.PhotonEnergy, Optics.MatterWavelength, Optics.Grating,
    ]);
}
