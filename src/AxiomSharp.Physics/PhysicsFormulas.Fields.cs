namespace AxiomSharp.Physics;

public static partial class PhysicsFormulas
{
    // Dimensions used by the formulas of this file

    private static readonly Expression TwoPi = 2 * Expression.Pi;

    /// <summary>Rotation of rigid bodies about a fixed axis.</summary>
    public static class Rotation
    {

        /// <summary>Circumferential speed of a point at radius $r$, $v = \omega\,r$.</summary>
        public static PhysicalFormula AngularVelocity { get; } = new("Angular velocity", "Rotation",
            X("v"), X("omega") * X("r"),
            [PhysicsVariables.Velocity, PhysicsVariables.AngularVelocity, PhysicsVariables.Radius],
            Solutions(("omega", X("v") / X("r")), ("r", X("v") / X("omega"))));

        /// <summary>Angular velocity of a uniform rotation with frequency $f$, $\omega = 2\pi f$.</summary>
        public static PhysicalFormula AngularFrequency { get; } = new("Angular frequency", "Rotation",
            X("omega"), TwoPi * X("f"),
            [PhysicsVariables.AngularVelocity, PhysicsVariables.RotationalFrequency],
            Solutions(("f", X("omega") / TwoPi)));

        /// <summary>Moment of inertia of a point mass at distance $r$ from the axis, $I = m\,r^2$.</summary>
        public static PhysicalFormula PointMassInertia { get; } = new("Moment of inertia of a point mass", "Rotation",
            X("I"), X("m") * Sq(X("r")),
            [PhysicsVariables.MomentOfInertia, PhysicsVariables.Mass, PhysicsVariables.Radius],
            Solutions(("m", X("I") / Sq(X("r"))), ("r", Sqrt(X("I") / X("m")))));

        /// <summary>Parallel axis theorem $I = I_S + m\,d^2$ ($I_S$ about the parallel axis through the centre of mass, distance $d$).</summary>
        public static PhysicalFormula ParallelAxis { get; } = new("Parallel axis theorem", "Rotation",
            X("I"), X("I_S") + X("m") * Sq(X("d")),
            [PhysicsVariables.MomentOfInertia, PhysicsVariables.CentreOfMassInertia, PhysicsVariables.Mass,
             PhysicsVariables.AxisDistance],
            Solutions(
                ("I_S", X("I") - X("m") * Sq(X("d"))),
                ("m", (X("I") - X("I_S")) / Sq(X("d"))),
                ("d", Sqrt((X("I") - X("I_S")) / X("m")))));

        /// <summary>Rotational kinetic energy $E = \tfrac12 I\omega^2$.</summary>
        public static PhysicalFormula RotationalEnergy { get; } = new("Rotational kinetic energy", "Rotation",
            X("E"), Half * X("I") * Sq(X("omega")),
            [PhysicsVariables.Energy, PhysicsVariables.MomentOfInertia, PhysicsVariables.AngularVelocity],
            Solutions(("I", 2 * X("E") / Sq(X("omega"))), ("omega", Sqrt(2 * X("E") / X("I")))));

        /// <summary>Angular momentum about a fixed axis, $L = I\,\omega$.</summary>
        public static PhysicalFormula AngularMomentum { get; } = new("Angular momentum", "Rotation",
            X("L"), X("I") * X("omega"),
            [PhysicsVariables.AngularMomentum, PhysicsVariables.MomentOfInertia, PhysicsVariables.AngularVelocity],
            Solutions(("I", X("L") / X("omega")), ("omega", X("L") / X("I"))));

        /// <summary>Equation of motion of a rotation, $\tau = I\,\alpha$ (torque, angular acceleration).</summary>
        public static PhysicalFormula SecondLaw { get; } = new("Second law for rotation", "Rotation",
            X("tau"), X("I") * X("alpha"),
            [PhysicsVariables.Torque, PhysicsVariables.MomentOfInertia,
             PhysicsVariables.AngularAcceleration],
            Solutions(("I", X("tau") / X("alpha")), ("alpha", X("tau") / X("I"))));

        /// <summary>Power of a torque, $P = \tau\,\omega$.</summary>
        public static PhysicalFormula RotationalPower { get; } = new("Rotational power", "Rotation",
            X("P"), X("tau") * X("omega"),
            [PhysicsVariables.Power, PhysicsVariables.Torque, PhysicsVariables.AngularVelocity],
            Solutions(("tau", X("P") / X("omega")), ("omega", X("P") / X("tau"))));
    }

    /// <summary>Waves and acoustics.</summary>
    public static class Waves
    {

        /// <summary>Phase velocity $c = \lambda f$.</summary>
        public static PhysicalFormula PhaseVelocity { get; } = new("Phase velocity", "Waves",
            X("c"), X("lambda") * X("f"),
            [PhysicsVariables.WaveSpeed, PhysicsVariables.Wavelength, PhysicsVariables.Frequency],
            Solutions(("lambda", X("c") / X("f")), ("f", X("c") / X("lambda"))));

        /// <summary>Angular wave number $k = 2\pi/\lambda$.</summary>
        public static PhysicalFormula WaveNumber { get; } = new("Wave number", "Waves",
            X("k"), TwoPi / X("lambda"),
            [PhysicsVariables.WaveNumber, PhysicsVariables.Wavelength],
            Solutions(("lambda", TwoPi / X("k"))));

        /// <summary>Speed of a transverse wave on a string with tension $F$ and linear density $\mu$, $c = \sqrt{F/\mu}$.</summary>
        public static PhysicalFormula StringWaveSpeed { get; } = new("Wave speed on a string", "Waves",
            X("c"), Sqrt(X("F") / X("mu")),
            [PhysicsVariables.WaveSpeed, PhysicsVariables.Force, PhysicsVariables.LinearDensity],
            Solutions(("F", X("mu") * Sq(X("c"))), ("mu", X("F") / Sq(X("c")))));

        /// <summary>
        /// Doppler effect for a source approaching a resting observer with speed $v_s$, $f_r = f\,\dfrac{c}{c - v_s}$
        /// ($v_s &lt; 0$: receding source).
        /// </summary>
        public static PhysicalFormula DopplerMovingSource { get; } = new("Doppler effect, moving source", "Waves",
            X("f_r"), X("f") * X("c") / (X("c") - X("v_s")),
            [PhysicsVariables.ReceivedFrequency, PhysicsVariables.Frequency, PhysicsVariables.WaveSpeed, PhysicsVariables.SourceSpeed],
            Solutions(
                ("f", X("f_r") * (X("c") - X("v_s")) / X("c")),
                ("v_s", X("c") - X("f") * X("c") / X("f_r")),
                ("c", X("f_r") * X("v_s") / (X("f_r") - X("f")))));

        /// <summary>
        /// Doppler effect for an observer approaching a resting source with speed $v_o$, $f_r = f\,\dfrac{c + v_o}{c}$.
        /// </summary>
        public static PhysicalFormula DopplerMovingObserver { get; } = new("Doppler effect, moving observer", "Waves",
            X("f_r"), X("f") * (X("c") + X("v_o")) / X("c"),
            [PhysicsVariables.ReceivedFrequency, PhysicsVariables.Frequency, PhysicsVariables.WaveSpeed, PhysicsVariables.ObserverSpeed],
            Solutions(
                ("f", X("f_r") * X("c") / (X("c") + X("v_o"))),
                ("v_o", X("c") * (X("f_r") - X("f")) / X("f")),
                ("c", X("f") * X("v_o") / (X("f_r") - X("f")))));

        /// <summary>Intensity of a point source radiating the power $P$ uniformly, $I = \dfrac{P}{4\pi r^2}$.</summary>
        public static PhysicalFormula SphericalIntensity { get; } = new("Intensity of a spherical wave", "Waves",
            X("I"), X("P") / (2 * TwoPi * Sq(X("r"))),
            [PhysicsVariables.Intensity,
             PhysicsVariables.Power, PhysicsVariables.RadialDistance],
            Solutions(("P", 2 * TwoPi * Sq(X("r")) * X("I")), ("r", Sqrt(X("P") / (2 * TwoPi * X("I"))))));
    }

    /// <summary>Electrostatics: charges, fields and capacitors.</summary>
    public static class Electrostatics
    {

        /// <summary>
        /// Coulomb's law for the magnitude of the force between two point charges, $F = k\,\dfrac{q_1 q_2}{r^2}$.
        /// The Coulomb constant $k = 1/(4\pi\varepsilon_0)$ is measured, so it has no default value.
        /// </summary>
        public static PhysicalFormula Coulomb { get; } = new("Coulomb's law", "Electrostatics",
            X("F"), X("k") * X("q1") * X("q2") / Sq(X("r")),
            [PhysicsVariables.Force, PhysicsVariables.CoulombConstant,
             PhysicsVariables.Charge1, PhysicsVariables.Charge2,
             PhysicsVariables.RadialDistance],
            Solutions(
                ("k", X("F") * Sq(X("r")) / (X("q1") * X("q2"))),
                ("q1", X("F") * Sq(X("r")) / (X("k") * X("q2"))),
                ("q2", X("F") * Sq(X("r")) / (X("k") * X("q1"))),
                ("r", Sqrt(X("k") * X("q1") * X("q2") / X("F")))));

        /// <summary>Definition of the electric field strength, $E = F / q$.</summary>
        public static PhysicalFormula FieldStrength { get; } = new("Electric field strength", "Electrostatics",
            X("E"), X("F") / X("q"),
            [PhysicsVariables.ElectricField, PhysicsVariables.Force, PhysicsVariables.PointCharge],
            Solutions(("F", X("E") * X("q")), ("q", X("F") / X("E"))));

        /// <summary>Homogeneous field between two plates at voltage $U$ and distance $d$, $E = U / d$.</summary>
        public static PhysicalFormula UniformField { get; } = new("Homogeneous electric field", "Electrostatics",
            X("E"), X("U") / X("d"),
            [PhysicsVariables.ElectricField, PhysicsVariables.Voltage, PhysicsVariables.PlateDistance],
            Solutions(("U", X("E") * X("d")), ("d", X("U") / X("E"))));

        /// <summary>Charge of a capacitor, $Q = C\,U$.</summary>
        public static PhysicalFormula CapacitorCharge { get; } = new("Capacitor charge", "Electrostatics",
            X("Q"), X("C") * X("U"),
            [PhysicsVariables.Charge, PhysicsVariables.Capacitance, PhysicsVariables.Voltage],
            Solutions(("C", X("Q") / X("U")), ("U", X("Q") / X("C"))));

        /// <summary>
        /// Parallel-plate capacitor $C = \varepsilon_0\varepsilon_r\,\dfrac{A}{d}$ (vacuum permittivity $\varepsilon_0$, measured,
        /// no default; relative permittivity $\varepsilon_r$).
        /// </summary>
        public static PhysicalFormula PlateCapacitor { get; } = new("Parallel-plate capacitor", "Electrostatics",
            X("C"), X("eps0") * X("eps_r") * X("A") / X("d"),
            [PhysicsVariables.Capacitance, PhysicsVariables.VacuumPermittivity,
             PhysicsVariables.RelativePermittivity,
             PhysicsVariables.PlateArea, PhysicsVariables.PlateDistance],
            Solutions(
                ("eps0", X("C") * X("d") / (X("eps_r") * X("A"))),
                ("eps_r", X("C") * X("d") / (X("eps0") * X("A"))),
                ("A", X("C") * X("d") / (X("eps0") * X("eps_r"))),
                ("d", X("eps0") * X("eps_r") * X("A") / X("C"))));

        /// <summary>Energy stored in a capacitor, $W = \tfrac12 C U^2$.</summary>
        public static PhysicalFormula CapacitorEnergy { get; } = new("Energy of a capacitor", "Electrostatics",
            X("W"), Half * X("C") * Sq(X("U")),
            [PhysicsVariables.StoredEnergy, PhysicsVariables.Capacitance, PhysicsVariables.Voltage],
            Solutions(("C", 2 * X("W") / Sq(X("U"))), ("U", Sqrt(2 * X("W") / X("C")))));

        /// <summary>Capacitors in parallel, $C = C_1 + C_2$.</summary>
        public static PhysicalFormula ParallelCapacitance { get; } = new("Capacitors in parallel", "Electrostatics",
            X("C"), X("C1") + X("C2"),
            [PhysicsVariables.Capacitance, PhysicsVariables.Capacitance1, PhysicsVariables.Capacitance2],
            Solutions(("C1", X("C") - X("C2")), ("C2", X("C") - X("C1"))));

        /// <summary>Capacitors in series, $C = \dfrac{C_1 C_2}{C_1 + C_2}$ (that is, $1/C = 1/C_1 + 1/C_2$).</summary>
        public static PhysicalFormula SeriesCapacitance { get; } = new("Capacitors in series", "Electrostatics",
            X("C"), X("C1") * X("C2") / (X("C1") + X("C2")),
            [PhysicsVariables.Capacitance, PhysicsVariables.Capacitance1, PhysicsVariables.Capacitance2],
            Solutions(("C1", X("C") * X("C2") / (X("C2") - X("C"))), ("C2", X("C") * X("C1") / (X("C1") - X("C")))));
    }

    /// <summary>Magnetism and electromagnetic induction.</summary>
    public static class Magnetism
    {

        /// <summary>Magnitude of the magnetic force on a charge moving perpendicular to the field, $F = q\,v\,B$.</summary>
        public static PhysicalFormula LorentzForce { get; } = new("Lorentz force (perpendicular)", "Magnetism",
            X("F"), X("q") * X("v") * X("B"),
            [PhysicsVariables.Force, PhysicsVariables.PointCharge, PhysicsVariables.Velocity, PhysicsVariables.MagneticFluxDensity],
            Solutions(("q", X("F") / (X("v") * X("B"))), ("v", X("F") / (X("q") * X("B"))), ("B", X("F") / (X("q") * X("v")))));

        /// <summary>Force on a straight conductor perpendicular to the field, $F = B\,I\,l$.</summary>
        public static PhysicalFormula ForceOnConductor { get; } = new("Force on a conductor", "Magnetism",
            X("F"), X("B") * X("I") * X("l"),
            [PhysicsVariables.Force, PhysicsVariables.MagneticFluxDensity, PhysicsVariables.Current, PhysicsVariables.ConductorLength],
            Solutions(("B", X("F") / (X("I") * X("l"))), ("I", X("F") / (X("B") * X("l"))), ("l", X("F") / (X("B") * X("I")))));

        /// <summary>Magnetic flux through a plane area perpendicular to a homogeneous field, $\Phi = B\,A$.</summary>
        public static PhysicalFormula MagneticFlux { get; } = new("Magnetic flux", "Magnetism",
            X("Phi"), X("B") * X("A"),
            [PhysicsVariables.MagneticFlux, PhysicsVariables.MagneticFluxDensity, PhysicsVariables.Area],
            Solutions(("B", X("Phi") / X("A")), ("A", X("Phi") / X("B"))));

        /// <summary>
        /// Faraday's law of induction for a uniform change of flux (magnitude), $U = N\,\dfrac{\Delta\Phi}{\Delta t}$.
        /// </summary>
        public static PhysicalFormula Induction { get; } = new("Law of induction", "Magnetism",
            X("U"), X("N") * X("dPhi") / X("dt"),
            [PhysicsVariables.InducedVoltage, PhysicsVariables.Turns,
             PhysicsVariables.FluxChange, PhysicsVariables.TimeInterval],
            Solutions(("N", X("U") * X("dt") / X("dPhi")), ("dPhi", X("U") * X("dt") / X("N")), ("dt", X("N") * X("dPhi") / X("U"))));

        /// <summary>
        /// Field inside a long solenoid, $B = \mu_0\,\dfrac{N I}{l}$ (vacuum permeability $\mu_0$, measured, no default).
        /// </summary>
        public static PhysicalFormula Solenoid { get; } = new("Field of a long solenoid", "Magnetism",
            X("B"), X("mu0") * X("N") * X("I") / X("l"),
            [PhysicsVariables.MagneticFluxDensity, PhysicsVariables.VacuumPermeability, PhysicsVariables.Turns, PhysicsVariables.Current, PhysicsVariables.CoilLength],
            Solutions(
                ("mu0", X("B") * X("l") / (X("N") * X("I"))),
                ("N", X("B") * X("l") / (X("mu0") * X("I"))),
                ("I", X("B") * X("l") / (X("mu0") * X("N"))),
                ("l", X("mu0") * X("N") * X("I") / X("B"))));

        /// <summary>Energy stored in an inductor, $W = \tfrac12 L I^2$.</summary>
        public static PhysicalFormula InductorEnergy { get; } = new("Energy of an inductor", "Magnetism",
            X("W"), Half * X("L") * Sq(X("I")),
            [PhysicsVariables.StoredEnergy, PhysicsVariables.Inductance, PhysicsVariables.Current],
            Solutions(("L", 2 * X("W") / Sq(X("I"))), ("I", Sqrt(2 * X("W") / X("L")))));
    }

    public static partial class Thermodynamics
    {

        /// <summary>Heat for a temperature change without phase transition, $Q = m\,c\,\Delta T$ (specific heat capacity $c$).</summary>
        public static PhysicalFormula SensibleHeat { get; } = new("Heat capacity", "Thermodynamics",
            X("Q"), X("m") * X("c") * X("dT"),
            [PhysicsVariables.Heat, PhysicsVariables.Mass, PhysicsVariables.SpecificHeatCapacity, PhysicsVariables.TemperatureDifference],
            Solutions(("m", X("Q") / (X("c") * X("dT"))), ("c", X("Q") / (X("m") * X("dT"))), ("dT", X("Q") / (X("m") * X("c")))));

        /// <summary>Linear thermal expansion $\Delta l = \alpha\,l_0\,\Delta T$.</summary>
        public static PhysicalFormula LinearExpansion { get; } = new("Linear thermal expansion", "Thermodynamics",
            X("dl"), X("alpha") * X("l0") * X("dT"),
            [PhysicsVariables.LengthChange,
             PhysicsVariables.ExpansionCoefficient,
             PhysicsVariables.InitialLength, PhysicsVariables.TemperatureDifference],
            Solutions(("alpha", X("dl") / (X("l0") * X("dT"))), ("l0", X("dl") / (X("alpha") * X("dT"))), ("dT", X("dl") / (X("alpha") * X("l0")))));

        /// <summary>First law of thermodynamics $\Delta U = Q - W$ (heat added $Q$, work done by the system $W$).</summary>
        public static PhysicalFormula FirstLaw { get; } = new("First law of thermodynamics", "Thermodynamics",
            X("dU"), X("Q") - X("W"),
            [PhysicsVariables.InternalEnergyChange, PhysicsVariables.Heat,
             PhysicsVariables.WorkBySystem],
            Solutions(("Q", X("dU") + X("W")), ("W", X("Q") - X("dU"))));

        /// <summary>Efficiency of a reversible (Carnot) heat engine, $\eta = 1 - T_c/T_h$.</summary>
        public static PhysicalFormula CarnotEfficiency { get; } = new("Carnot efficiency", "Thermodynamics",
            X("eta"), 1 - X("T_c") / X("T_h"),
            [PhysicsVariables.Efficiency,
             PhysicsVariables.ColdTemperature,
             PhysicsVariables.HotTemperature],
            Solutions(("T_c", X("T_h") * (1 - X("eta"))), ("T_h", X("T_c") / (1 - X("eta")))));

        /// <summary>Steady heat conduction through a plane wall, $P = \lambda\,A\,\dfrac{\Delta T}{d}$ (thermal conductivity $\lambda$).</summary>
        public static PhysicalFormula HeatConduction { get; } = new("Heat conduction", "Thermodynamics",
            X("P"), X("lambda") * X("A") * X("dT") / X("d"),
            [PhysicsVariables.HeatFlow,
             PhysicsVariables.ThermalConductivity,
             PhysicsVariables.Area, PhysicsVariables.TemperatureDifference, PhysicsVariables.WallThickness],
            Solutions(
                ("lambda", X("P") * X("d") / (X("A") * X("dT"))),
                ("A", X("P") * X("d") / (X("lambda") * X("dT"))),
                ("dT", X("P") * X("d") / (X("lambda") * X("A"))),
                ("d", X("lambda") * X("A") * X("dT") / X("P"))));

        /// <summary>Isothermal change of an ideal gas (Boyle's law), $p_1 V_1 = p_2 V_2$.</summary>
        public static PhysicalFormula Isothermal { get; } = new("Isothermal process", "Thermodynamics",
            X("p1") * X("V1"), X("p2") * X("V2"),
            [PhysicsVariables.InitialPressure, PhysicsVariables.InitialVolume,
             PhysicsVariables.FinalPressure, PhysicsVariables.FinalVolume],
            Solutions(
                ("p1", X("p2") * X("V2") / X("V1")), ("V1", X("p2") * X("V2") / X("p1")),
                ("p2", X("p1") * X("V1") / X("V2")), ("V2", X("p1") * X("V1") / X("p2"))));
    }

    public static partial class Optics
    {

        /// <summary>Refractive index $n = c / v$ with the exact speed of light as default for $c$.</summary>
        public static PhysicalFormula RefractiveIndex { get; } = new("Refractive index", "Optics",
            X("n"), X("c") / X("v"),
            [PhysicsVariables.RefractiveIndex,
             PhysicsVariables.LightSpeed,
             PhysicsVariables.SpeedInMedium],
            Solutions(("v", X("c") / X("n"))));

        /// <summary>Refractive power of a lens, $D = 1/f$ (in dioptre, $1\ \mathrm{dpt} = 1\ \mathrm{m^{-1}}$).</summary>
        public static PhysicalFormula LensPower { get; } = new("Refractive power", "Optics",
            X("D"), 1 / X("f"),
            [PhysicsVariables.RefractivePower, PhysicsVariables.FocalLength],
            Solutions(("f", 1 / X("D"))));

        /// <summary>Focal length of a spherical mirror with radius of curvature $R$ (paraxial rays), $f = R/2$.</summary>
        public static PhysicalFormula MirrorFocalLength { get; } = new("Focal length of a spherical mirror", "Optics",
            X("f"), X("R") / 2,
            [PhysicsVariables.FocalLength, PhysicsVariables.RadiusOfCurvature],
            Solutions(("R", 2 * X("f"))));

        /// <summary>Photon energy $E = h\,f$ with the exact Planck constant as default for $h$.</summary>
        public static PhysicalFormula PhotonEnergy { get; } = new("Photon energy", "Optics",
            X("E"), X("h") * X("f"),
            [PhysicsVariables.Energy, PhysicsVariables.PlanckConstant, PhysicsVariables.Frequency],
            Solutions(("f", X("E") / X("h"))));

        /// <summary>Matter wavelength $\lambda = h / p$ of a particle with momentum $p$.</summary>
        public static PhysicalFormula MatterWavelength { get; } = new("Matter wavelength", "Optics",
            X("lambda"), X("h") / X("p"),
            [PhysicsVariables.Wavelength, PhysicsVariables.PlanckConstant, PhysicsVariables.Momentum],
            Solutions(("p", X("h") / X("lambda"))));

        /// <summary>
        /// Diffraction grating maxima $d\sin\theta = m\,\lambda$ (grating period $d$, order $m$, angle in radian).
        /// </summary>
        public static PhysicalFormula Grating { get; } = new("Diffraction grating", "Optics",
            X("d") * Expression.Sin(X("theta")), X("m") * X("lambda"),
            [PhysicsVariables.GratingPeriod, PhysicsVariables.DiffractionAngle,
             PhysicsVariables.DiffractionOrder, PhysicsVariables.Wavelength],
            Solutions(
                ("lambda", X("d") * Expression.Sin(X("theta")) / X("m")),
                ("d", X("m") * X("lambda") / Expression.Sin(X("theta"))),
                ("theta", Expression.Function("arcsin", X("m") * X("lambda") / X("d")))));
    }
}
