namespace AxiomSharp.Physics;

public static partial class PhysicsFormulas
{
    // Dimensions used by the formulas of this file

    private static readonly Expression TwoPi = 2 * Expression.Pi;

    /// <summary>Rotation of rigid bodies about a fixed axis.</summary>
    public static class Rotation
    {
        private static readonly PhysicalVariable Omega = Var("omega", @"\omega", "angular velocity", "rad/s");
        private static readonly PhysicalVariable Inertia = Var("I", "I", "moment of inertia", "kg m^2");
        private static readonly PhysicalVariable Radius = Var("r", "r", "radius", "m");

        /// <summary>Circumferential speed of a point at radius $r$, $v = \omega\,r$.</summary>
        public static PhysicalFormula AngularVelocity { get; } = new("Angular velocity", "Rotation",
            X("v"), X("omega") * X("r"),
            [Velocity, Omega, Radius],
            Solutions(("omega", X("v") / X("r")), ("r", X("v") / X("omega"))));

        /// <summary>Angular velocity of a uniform rotation with frequency $f$, $\omega = 2\pi f$.</summary>
        public static PhysicalFormula AngularFrequency { get; } = new("Angular frequency", "Rotation",
            X("omega"), TwoPi * X("f"),
            [Omega, Var("f", "f", "rotational frequency", "Hz")],
            Solutions(("f", X("omega") / TwoPi)));

        /// <summary>Moment of inertia of a point mass at distance $r$ from the axis, $I = m\,r^2$.</summary>
        public static PhysicalFormula PointMassInertia { get; } = new("Moment of inertia of a point mass", "Rotation",
            X("I"), X("m") * Sq(X("r")),
            [Inertia, Mass, Radius],
            Solutions(("m", X("I") / Sq(X("r"))), ("r", Sqrt(X("I") / X("m")))));

        /// <summary>Parallel axis theorem $I = I_S + m\,d^2$ ($I_S$ about the parallel axis through the centre of mass, distance $d$).</summary>
        public static PhysicalFormula ParallelAxis { get; } = new("Parallel axis theorem", "Rotation",
            X("I"), X("I_S") + X("m") * Sq(X("d")),
            [Inertia, Var("I_S", "I_S", "moment of inertia about the centre of mass", "kg m^2"), Mass,
             Var("d", "d", "distance of the axes", "m")],
            Solutions(
                ("I_S", X("I") - X("m") * Sq(X("d"))),
                ("m", (X("I") - X("I_S")) / Sq(X("d"))),
                ("d", Sqrt((X("I") - X("I_S")) / X("m")))));

        /// <summary>Rotational kinetic energy $E = \tfrac12 I\omega^2$.</summary>
        public static PhysicalFormula RotationalEnergy { get; } = new("Rotational kinetic energy", "Rotation",
            X("E"), Half * X("I") * Sq(X("omega")),
            [Energy, Inertia, Omega],
            Solutions(("I", 2 * X("E") / Sq(X("omega"))), ("omega", Sqrt(2 * X("E") / X("I")))));

        /// <summary>Angular momentum about a fixed axis, $L = I\,\omega$.</summary>
        public static PhysicalFormula AngularMomentum { get; } = new("Angular momentum", "Rotation",
            X("L"), X("I") * X("omega"),
            [Var("L", "L", "angular momentum", "kg m^2/s"), Inertia, Omega],
            Solutions(("I", X("L") / X("omega")), ("omega", X("L") / X("I"))));

        /// <summary>Equation of motion of a rotation, $\tau = I\,\alpha$ (torque, angular acceleration).</summary>
        public static PhysicalFormula SecondLaw { get; } = new("Second law for rotation", "Rotation",
            X("tau"), X("I") * X("alpha"),
            [Var("tau", @"\tau", "torque", "N m"), Inertia,
             Var("alpha", @"\alpha", "angular acceleration", "rad/s^2")],
            Solutions(("I", X("tau") / X("alpha")), ("alpha", X("tau") / X("I"))));

        /// <summary>Power of a torque, $P = \tau\,\omega$.</summary>
        public static PhysicalFormula RotationalPower { get; } = new("Rotational power", "Rotation",
            X("P"), X("tau") * X("omega"),
            [Var("P", "P", "power", "W"), Var("tau", @"\tau", "torque", "N m"), Omega],
            Solutions(("tau", X("P") / X("omega")), ("omega", X("P") / X("tau"))));
    }

    /// <summary>Waves and acoustics.</summary>
    public static class Waves
    {
        private static readonly PhysicalVariable WaveSpeed = Var("c", "c", "wave speed", "m/s");
        private static readonly PhysicalVariable Wavelength = Var("lambda", @"\lambda", "wavelength", "m");
        private static readonly PhysicalVariable Freq = Var("f", "f", "frequency", "Hz");
        private static readonly PhysicalVariable Received = Var("f_r", "f_r", "received frequency", "Hz");

        /// <summary>Phase velocity $c = \lambda f$.</summary>
        public static PhysicalFormula PhaseVelocity { get; } = new("Phase velocity", "Waves",
            X("c"), X("lambda") * X("f"),
            [WaveSpeed, Wavelength, Freq],
            Solutions(("lambda", X("c") / X("f")), ("f", X("c") / X("lambda"))));

        /// <summary>Angular wave number $k = 2\pi/\lambda$.</summary>
        public static PhysicalFormula WaveNumber { get; } = new("Wave number", "Waves",
            X("k"), TwoPi / X("lambda"),
            [Var("k", "k", "wave number", "rad/m"), Wavelength],
            Solutions(("lambda", TwoPi / X("k"))));

        /// <summary>Speed of a transverse wave on a string with tension $F$ and linear density $\mu$, $c = \sqrt{F/\mu}$.</summary>
        public static PhysicalFormula StringWaveSpeed { get; } = new("Wave speed on a string", "Waves",
            X("c"), Sqrt(X("F") / X("mu")),
            [WaveSpeed, Force, Var("mu", @"\mu", "linear density", "kg/m")],
            Solutions(("F", X("mu") * Sq(X("c"))), ("mu", X("F") / Sq(X("c")))));

        /// <summary>
        /// Doppler effect for a source approaching a resting observer with speed $v_s$, $f_r = f\,\dfrac{c}{c - v_s}$
        /// ($v_s &lt; 0$: receding source).
        /// </summary>
        public static PhysicalFormula DopplerMovingSource { get; } = new("Doppler effect, moving source", "Waves",
            X("f_r"), X("f") * X("c") / (X("c") - X("v_s")),
            [Received, Freq, WaveSpeed, Var("v_s", "v_s", "speed of the source", "m/s")],
            Solutions(
                ("f", X("f_r") * (X("c") - X("v_s")) / X("c")),
                ("v_s", X("c") - X("f") * X("c") / X("f_r")),
                ("c", X("f_r") * X("v_s") / (X("f_r") - X("f")))));

        /// <summary>
        /// Doppler effect for an observer approaching a resting source with speed $v_o$, $f_r = f\,\dfrac{c + v_o}{c}$.
        /// </summary>
        public static PhysicalFormula DopplerMovingObserver { get; } = new("Doppler effect, moving observer", "Waves",
            X("f_r"), X("f") * (X("c") + X("v_o")) / X("c"),
            [Received, Freq, WaveSpeed, Var("v_o", "v_o", "speed of the observer", "m/s")],
            Solutions(
                ("f", X("f_r") * X("c") / (X("c") + X("v_o"))),
                ("v_o", X("c") * (X("f_r") - X("f")) / X("f")),
                ("c", X("f") * X("v_o") / (X("f_r") - X("f")))));

        /// <summary>Intensity of a point source radiating the power $P$ uniformly, $I = \dfrac{P}{4\pi r^2}$.</summary>
        public static PhysicalFormula SphericalIntensity { get; } = new("Intensity of a spherical wave", "Waves",
            X("I"), X("P") / (2 * TwoPi * Sq(X("r"))),
            [Var("I", "I", "intensity", "W/m^2"),
             Var("P", "P", "power", "W"), Var("r", "r", "distance", "m")],
            Solutions(("P", 2 * TwoPi * Sq(X("r")) * X("I")), ("r", Sqrt(X("P") / (2 * TwoPi * X("I"))))));
    }

    /// <summary>Electrostatics: charges, fields and capacitors.</summary>
    public static class Electrostatics
    {
        private static readonly PhysicalVariable Charge = Var("q", "q", "charge", "C");
        private static readonly PhysicalVariable Field = Var("E", "E", "electric field strength", "V/m");
        private static readonly PhysicalVariable Voltage = Var("U", "U", "voltage", "V");
        private static readonly PhysicalVariable Capacitance = Var("C", "C", "capacitance", "F");
        private static readonly PhysicalVariable Distance = Var("d", "d", "distance", "m");

        /// <summary>
        /// Coulomb's law for the magnitude of the force between two point charges, $F = k\,\dfrac{q_1 q_2}{r^2}$.
        /// The Coulomb constant $k = 1/(4\pi\varepsilon_0)$ is measured, so it has no default value.
        /// </summary>
        public static PhysicalFormula Coulomb { get; } = new("Coulomb's law", "Electrostatics",
            X("F"), X("k") * X("q1") * X("q2") / Sq(X("r")),
            [Force, Var("k", "k", "Coulomb constant", "N m^2/C^2"),
             Var("q1", "q_1", "charge 1", "C"), Var("q2", "q_2", "charge 2", "C"),
             Var("r", "r", "distance", "m")],
            Solutions(
                ("k", X("F") * Sq(X("r")) / (X("q1") * X("q2"))),
                ("q1", X("F") * Sq(X("r")) / (X("k") * X("q2"))),
                ("q2", X("F") * Sq(X("r")) / (X("k") * X("q1"))),
                ("r", Sqrt(X("k") * X("q1") * X("q2") / X("F")))));

        /// <summary>Definition of the electric field strength, $E = F / q$.</summary>
        public static PhysicalFormula FieldStrength { get; } = new("Electric field strength", "Electrostatics",
            X("E"), X("F") / X("q"),
            [Field, Force, Charge],
            Solutions(("F", X("E") * X("q")), ("q", X("F") / X("E"))));

        /// <summary>Homogeneous field between two plates at voltage $U$ and distance $d$, $E = U / d$.</summary>
        public static PhysicalFormula UniformField { get; } = new("Homogeneous electric field", "Electrostatics",
            X("E"), X("U") / X("d"),
            [Field, Voltage, Distance],
            Solutions(("U", X("E") * X("d")), ("d", X("U") / X("E"))));

        /// <summary>Charge of a capacitor, $Q = C\,U$.</summary>
        public static PhysicalFormula CapacitorCharge { get; } = new("Capacitor charge", "Electrostatics",
            X("Q"), X("C") * X("U"),
            [Var("Q", "Q", "charge", "C"), Capacitance, Voltage],
            Solutions(("C", X("Q") / X("U")), ("U", X("Q") / X("C"))));

        /// <summary>
        /// Parallel-plate capacitor $C = \varepsilon_0\varepsilon_r\,\dfrac{A}{d}$ (vacuum permittivity $\varepsilon_0$, measured,
        /// no default; relative permittivity $\varepsilon_r$).
        /// </summary>
        public static PhysicalFormula PlateCapacitor { get; } = new("Parallel-plate capacitor", "Electrostatics",
            X("C"), X("eps0") * X("eps_r") * X("A") / X("d"),
            [Capacitance, Var("eps0", @"\varepsilon_0", "vacuum permittivity", "F/m"),
             Var("eps_r", @"\varepsilon_r", "relative permittivity", ""),
             Var("A", "A", "plate area", "m^2"), Distance],
            Solutions(
                ("eps0", X("C") * X("d") / (X("eps_r") * X("A"))),
                ("eps_r", X("C") * X("d") / (X("eps0") * X("A"))),
                ("A", X("C") * X("d") / (X("eps0") * X("eps_r"))),
                ("d", X("eps0") * X("eps_r") * X("A") / X("C"))));

        /// <summary>Energy stored in a capacitor, $W = \tfrac12 C U^2$.</summary>
        public static PhysicalFormula CapacitorEnergy { get; } = new("Energy of a capacitor", "Electrostatics",
            X("W"), Half * X("C") * Sq(X("U")),
            [Var("W", "W", "energy", "J"), Capacitance, Voltage],
            Solutions(("C", 2 * X("W") / Sq(X("U"))), ("U", Sqrt(2 * X("W") / X("C")))));

        /// <summary>Capacitors in parallel, $C = C_1 + C_2$.</summary>
        public static PhysicalFormula ParallelCapacitance { get; } = new("Capacitors in parallel", "Electrostatics",
            X("C"), X("C1") + X("C2"),
            [Capacitance, Var("C1", "C_1", "capacitance 1", "F"), Var("C2", "C_2", "capacitance 2", "F")],
            Solutions(("C1", X("C") - X("C2")), ("C2", X("C") - X("C1"))));

        /// <summary>Capacitors in series, $C = \dfrac{C_1 C_2}{C_1 + C_2}$ (that is, $1/C = 1/C_1 + 1/C_2$).</summary>
        public static PhysicalFormula SeriesCapacitance { get; } = new("Capacitors in series", "Electrostatics",
            X("C"), X("C1") * X("C2") / (X("C1") + X("C2")),
            [Capacitance, Var("C1", "C_1", "capacitance 1", "F"), Var("C2", "C_2", "capacitance 2", "F")],
            Solutions(("C1", X("C") * X("C2") / (X("C2") - X("C"))), ("C2", X("C") * X("C1") / (X("C1") - X("C")))));
    }

    /// <summary>Magnetism and electromagnetic induction.</summary>
    public static class Magnetism
    {
        private static readonly PhysicalVariable B = Var("B", "B", "magnetic flux density", "T");
        private static readonly PhysicalVariable Current = Var("I", "I", "current", "A");
        private static readonly PhysicalVariable Length = Var("l", "l", "conductor length", "m");
        private static readonly PhysicalVariable Turns = Var("N", "N", "number of turns", "");

        /// <summary>Magnitude of the magnetic force on a charge moving perpendicular to the field, $F = q\,v\,B$.</summary>
        public static PhysicalFormula LorentzForce { get; } = new("Lorentz force (perpendicular)", "Magnetism",
            X("F"), X("q") * X("v") * X("B"),
            [Force, Var("q", "q", "charge", "C"), Velocity, B],
            Solutions(("q", X("F") / (X("v") * X("B"))), ("v", X("F") / (X("q") * X("B"))), ("B", X("F") / (X("q") * X("v")))));

        /// <summary>Force on a straight conductor perpendicular to the field, $F = B\,I\,l$.</summary>
        public static PhysicalFormula ForceOnConductor { get; } = new("Force on a conductor", "Magnetism",
            X("F"), X("B") * X("I") * X("l"),
            [Force, B, Current, Length],
            Solutions(("B", X("F") / (X("I") * X("l"))), ("I", X("F") / (X("B") * X("l"))), ("l", X("F") / (X("B") * X("I")))));

        /// <summary>Magnetic flux through a plane area perpendicular to a homogeneous field, $\Phi = B\,A$.</summary>
        public static PhysicalFormula MagneticFlux { get; } = new("Magnetic flux", "Magnetism",
            X("Phi"), X("B") * X("A"),
            [Var("Phi", @"\Phi", "magnetic flux", "Wb"), B, Var("A", "A", "area", "m^2")],
            Solutions(("B", X("Phi") / X("A")), ("A", X("Phi") / X("B"))));

        /// <summary>
        /// Faraday's law of induction for a uniform change of flux (magnitude), $U = N\,\dfrac{\Delta\Phi}{\Delta t}$.
        /// </summary>
        public static PhysicalFormula Induction { get; } = new("Law of induction", "Magnetism",
            X("U"), X("N") * X("dPhi") / X("dt"),
            [Var("U", "U", "induced voltage", "V"), Turns,
             Var("dPhi", @"\Delta\Phi", "change of flux", "Wb"), Var("dt", @"\Delta t", "time interval", "s")],
            Solutions(("N", X("U") * X("dt") / X("dPhi")), ("dPhi", X("U") * X("dt") / X("N")), ("dt", X("N") * X("dPhi") / X("U"))));

        /// <summary>
        /// Field inside a long solenoid, $B = \mu_0\,\dfrac{N I}{l}$ (vacuum permeability $\mu_0$, measured, no default).
        /// </summary>
        public static PhysicalFormula Solenoid { get; } = new("Field of a long solenoid", "Magnetism",
            X("B"), X("mu0") * X("N") * X("I") / X("l"),
            [B, Var("mu0", @"\mu_0", "vacuum permeability", "N/A^2"), Turns, Current, Var("l", "l", "length of the coil", "m")],
            Solutions(
                ("mu0", X("B") * X("l") / (X("N") * X("I"))),
                ("N", X("B") * X("l") / (X("mu0") * X("I"))),
                ("I", X("B") * X("l") / (X("mu0") * X("N"))),
                ("l", X("mu0") * X("N") * X("I") / X("B"))));

        /// <summary>Energy stored in an inductor, $W = \tfrac12 L I^2$.</summary>
        public static PhysicalFormula InductorEnergy { get; } = new("Energy of an inductor", "Magnetism",
            X("W"), Half * X("L") * Sq(X("I")),
            [Var("W", "W", "energy", "J"), Var("L", "L", "inductance", "H"), Current],
            Solutions(("L", 2 * X("W") / Sq(X("I"))), ("I", Sqrt(2 * X("W") / X("L")))));
    }

    public static partial class Thermodynamics
    {
        private static readonly PhysicalVariable DeltaT = Var("dT", @"\Delta T", "temperature difference", "K");
        private static readonly PhysicalVariable Heat = Var("Q", "Q", "heat", "J");

        /// <summary>Heat for a temperature change without phase transition, $Q = m\,c\,\Delta T$ (specific heat capacity $c$).</summary>
        public static PhysicalFormula SensibleHeat { get; } = new("Heat capacity", "Thermodynamics",
            X("Q"), X("m") * X("c") * X("dT"),
            [Heat, Mass, Var("c", "c", "specific heat capacity", "J/(kg K)"), DeltaT],
            Solutions(("m", X("Q") / (X("c") * X("dT"))), ("c", X("Q") / (X("m") * X("dT"))), ("dT", X("Q") / (X("m") * X("c")))));

        /// <summary>Linear thermal expansion $\Delta l = \alpha\,l_0\,\Delta T$.</summary>
        public static PhysicalFormula LinearExpansion { get; } = new("Linear thermal expansion", "Thermodynamics",
            X("dl"), X("alpha") * X("l0") * X("dT"),
            [Var("dl", @"\Delta l", "change of length", "m"),
             Var("alpha", @"\alpha", "linear expansion coefficient", "1/K"),
             Var("l0", "l_0", "initial length", "m"), DeltaT],
            Solutions(("alpha", X("dl") / (X("l0") * X("dT"))), ("l0", X("dl") / (X("alpha") * X("dT"))), ("dT", X("dl") / (X("alpha") * X("l0")))));

        /// <summary>First law of thermodynamics $\Delta U = Q - W$ (heat added $Q$, work done by the system $W$).</summary>
        public static PhysicalFormula FirstLaw { get; } = new("First law of thermodynamics", "Thermodynamics",
            X("dU"), X("Q") - X("W"),
            [Var("dU", @"\Delta U", "change of internal energy", "J"), Heat,
             Var("W", "W", "work done by the system", "J")],
            Solutions(("Q", X("dU") + X("W")), ("W", X("Q") - X("dU"))));

        /// <summary>Efficiency of a reversible (Carnot) heat engine, $\eta = 1 - T_c/T_h$.</summary>
        public static PhysicalFormula CarnotEfficiency { get; } = new("Carnot efficiency", "Thermodynamics",
            X("eta"), 1 - X("T_c") / X("T_h"),
            [Var("eta", @"\eta", "efficiency", ""),
             Var("T_c", "T_c", "temperature of the cold reservoir", "K"),
             Var("T_h", "T_h", "temperature of the hot reservoir", "K")],
            Solutions(("T_c", X("T_h") * (1 - X("eta"))), ("T_h", X("T_c") / (1 - X("eta")))));

        /// <summary>Steady heat conduction through a plane wall, $P = \lambda\,A\,\dfrac{\Delta T}{d}$ (thermal conductivity $\lambda$).</summary>
        public static PhysicalFormula HeatConduction { get; } = new("Heat conduction", "Thermodynamics",
            X("P"), X("lambda") * X("A") * X("dT") / X("d"),
            [Var("P", "P", "heat flow", "W"),
             Var("lambda", @"\lambda", "thermal conductivity", "W/(m K)"),
             Var("A", "A", "area", "m^2"), DeltaT, Var("d", "d", "wall thickness", "m")],
            Solutions(
                ("lambda", X("P") * X("d") / (X("A") * X("dT"))),
                ("A", X("P") * X("d") / (X("lambda") * X("dT"))),
                ("dT", X("P") * X("d") / (X("lambda") * X("A"))),
                ("d", X("lambda") * X("A") * X("dT") / X("P"))));

        /// <summary>Isothermal change of an ideal gas (Boyle's law), $p_1 V_1 = p_2 V_2$.</summary>
        public static PhysicalFormula Isothermal { get; } = new("Isothermal process", "Thermodynamics",
            X("p1") * X("V1"), X("p2") * X("V2"),
            [Var("p1", "p_1", "initial pressure", "Pa"), Var("V1", "V_1", "initial volume", "m^3"),
             Var("p2", "p_2", "final pressure", "Pa"), Var("V2", "V_2", "final volume", "m^3")],
            Solutions(
                ("p1", X("p2") * X("V2") / X("V1")), ("V1", X("p2") * X("V2") / X("p1")),
                ("p2", X("p1") * X("V1") / X("V2")), ("V2", X("p1") * X("V1") / X("p2"))));
    }

    public static partial class Optics
    {
        private static readonly PhysicalVariable Lambda = Var("lambda", @"\lambda", "wavelength", "m");
        private static readonly PhysicalVariable PlanckH = Var("h", "h", "Planck constant", "J s", PhysicalConstants.Planck);

        /// <summary>Refractive index $n = c / v$ with the exact speed of light as default for $c$.</summary>
        public static PhysicalFormula RefractiveIndex { get; } = new("Refractive index", "Optics",
            X("n"), X("c") / X("v"),
            [Var("n", "n", "refractive index", ""),
             Var("c", "c", "speed of light in vacuum", "m/s", PhysicalConstants.SpeedOfLight),
             Var("v", "v", "speed of light in the medium", "m/s")],
            Solutions(("v", X("c") / X("n"))));

        /// <summary>Refractive power of a lens, $D = 1/f$ (in dioptre, $1\ \mathrm{dpt} = 1\ \mathrm{m^{-1}}$).</summary>
        public static PhysicalFormula LensPower { get; } = new("Refractive power", "Optics",
            X("D"), 1 / X("f"),
            [Var("D", "D", "refractive power", "1/m"), Var("f", "f", "focal length", "m")],
            Solutions(("f", 1 / X("D"))));

        /// <summary>Focal length of a spherical mirror with radius of curvature $R$ (paraxial rays), $f = R/2$.</summary>
        public static PhysicalFormula MirrorFocalLength { get; } = new("Focal length of a spherical mirror", "Optics",
            X("f"), X("R") / 2,
            [Var("f", "f", "focal length", "m"), Var("R", "R", "radius of curvature", "m")],
            Solutions(("R", 2 * X("f"))));

        /// <summary>Photon energy $E = h\,f$ with the exact Planck constant as default for $h$.</summary>
        public static PhysicalFormula PhotonEnergy { get; } = new("Photon energy", "Optics",
            X("E"), X("h") * X("f"),
            [Energy, PlanckH, Var("f", "f", "frequency", "Hz")],
            Solutions(("f", X("E") / X("h"))));

        /// <summary>Matter wavelength $\lambda = h / p$ of a particle with momentum $p$.</summary>
        public static PhysicalFormula MatterWavelength { get; } = new("Matter wavelength", "Optics",
            X("lambda"), X("h") / X("p"),
            [Lambda, PlanckH, Var("p", "p", "momentum", "kg m/s")],
            Solutions(("p", X("h") / X("lambda"))));

        /// <summary>
        /// Diffraction grating maxima $d\sin\theta = m\,\lambda$ (grating period $d$, order $m$, angle in radian).
        /// </summary>
        public static PhysicalFormula Grating { get; } = new("Diffraction grating", "Optics",
            X("d") * Expression.Sin(X("theta")), X("m") * X("lambda"),
            [Var("d", "d", "grating period", "m"), Var("theta", @"\theta", "diffraction angle", "rad"),
             Var("m", "m", "diffraction order", ""), Lambda],
            Solutions(
                ("lambda", X("d") * Expression.Sin(X("theta")) / X("m")),
                ("d", X("m") * X("lambda") / Expression.Sin(X("theta"))),
                ("theta", Expression.Function("arcsin", X("m") * X("lambda") / X("d")))));
    }
}
