namespace AxiomSharp.Physics;

/// <summary>
/// The variables of the catalogue <see cref="PhysicsFormulas"/> as objects: a formula is solved for one of them and known values
/// are given with it, <c>u.Is(12.Volts())</c>. Variables with one letter but another meaning, such as the energy $E$ and the
/// electric field $E$, are different objects. Values are in the coherent SI unit named for each variable.
/// </summary>
public static class PhysicsVariables
{
    /// <summary>Displacement $s$ in m.</summary>
    public static PhysicalVariable<Length> Displacement { get; } = new("s", "s", "displacement", "m");

    /// <summary>Time $t$ in s.</summary>
    public static PhysicalVariable<Duration> Time { get; } = new("t", "t", "time", "s");

    /// <summary>Velocity $v$ in m/s.</summary>
    public static PhysicalVariable<Speed> Velocity { get; } = new("v", "v", "velocity", "m/s");

    /// <summary>Initial velocity $v_0$ in m/s.</summary>
    public static PhysicalVariable<Speed> InitialVelocity { get; } = new("v0", "v_0", "initial velocity", "m/s");

    /// <summary>Acceleration $a$ in m/s².</summary>
    public static PhysicalVariable<Acceleration> Acceleration { get; } = new("a", "a", "acceleration", "m/s^2");

    /// <summary>Mass $m$ in kg.</summary>
    public static PhysicalVariable<Mass> Mass { get; } = new("m", "m", "mass", "kg");

    /// <summary>Force $F$ in N.</summary>
    public static PhysicalVariable<Force> Force { get; } = new("F", "F", "force", "N");

    /// <summary>Energy $E$ in J.</summary>
    public static PhysicalVariable<Energy> Energy { get; } = new("E", "E", "energy", "J");

    /// <summary>Gravitational acceleration $g$ in m/s²; default <see cref="PhysicalConstants.StandardGravity"/>.</summary>
    public static PhysicalVariable<Acceleration> Gravity { get; } = new("g", "g", "gravitational acceleration", "m/s^2", PhysicalConstants.StandardGravity);

    /// <summary>Radius $r$ in m.</summary>
    public static PhysicalVariable<Length> Radius { get; } = new("r", "r", "radius", "m");

    /// <summary>Force of B on A $F_{AB}$ in N.</summary>
    public static PhysicalVariable<Force> ForceOfBOnA { get; } = new("F_AB", "F_{AB}", "force of B on A", "N");

    /// <summary>Force of A on B $F_{BA}$ in N.</summary>
    public static PhysicalVariable<Force> ForceOfAOnB { get; } = new("F_BA", "F_{BA}", "force of A on B", "N");

    /// <summary>Momentum $p$ in kg m/s.</summary>
    public static PhysicalVariable<Momentum> Momentum { get; } = new("p", "p", "momentum", "kg m/s");

    /// <summary>Friction coefficient $\mu$, a plain number.</summary>
    public static DimensionlessVariable FrictionCoefficient { get; } = new("mu", @"\mu", "friction coefficient");

    /// <summary>Normal force $N$ in N.</summary>
    public static PhysicalVariable<Force> NormalForce { get; } = new("N", "N", "normal force", "N");

    /// <summary>Work $W$ in J.</summary>
    public static PhysicalVariable<Energy> Work { get; } = new("W", "W", "work", "J");

    /// <summary>Height $h$ in m.</summary>
    public static PhysicalVariable<Length> Height { get; } = new("h", "h", "height", "m");

    /// <summary>Power $P$ in W.</summary>
    public static PhysicalVariable<Power> Power { get; } = new("P", "P", "power", "W");

    /// <summary>Spring constant $k$ in N/m.</summary>
    public static PhysicalVariable<Stiffness> SpringConstant { get; } = new("k", "k", "spring constant", "N/m");

    /// <summary>Elongation $x$ in m.</summary>
    public static PhysicalVariable<Length> Elongation { get; } = new("x", "x", "elongation", "m");

    /// <summary>Period $T$ in s.</summary>
    public static PhysicalVariable<Duration> Period { get; } = new("T", "T", "period", "s");

    /// <summary>Pendulum length $L$ in m.</summary>
    public static PhysicalVariable<Length> PendulumLength { get; } = new("L", "L", "pendulum length", "m");

    /// <summary>Frequency $f$ in Hz.</summary>
    public static PhysicalVariable<Frequency> Frequency { get; } = new("f", "f", "frequency", "Hz");

    /// <summary>Pressure $p$ in Pa.</summary>
    public static PhysicalVariable<Pressure> Pressure { get; } = new("p", "p", "pressure", "Pa");

    /// <summary>Volume $V$ in m³.</summary>
    public static PhysicalVariable<Volume> Volume { get; } = new("V", "V", "volume", "m^3");

    /// <summary>Amount of substance $n$ in mol.</summary>
    public static PhysicalVariable<AmountOfSubstance> Amount { get; } = new("n", "n", "amount of substance", "mol");

    /// <summary>Molar gas constant $R$ in J/(mol K); default <see cref="PhysicalConstants.GasConstant"/>.</summary>
    public static PhysicalVariable<MolarHeatCapacity> GasConstant { get; } = new("R", "R", "molar gas constant", "J/(mol K)", PhysicalConstants.GasConstant);

    /// <summary>Temperature $T$ in K.</summary>
    public static PhysicalVariable<Temperature> Temperature { get; } = new("T", "T", "temperature", "K");

    /// <summary>Voltage $U$ in V.</summary>
    public static PhysicalVariable<ElectricPotential> Voltage { get; } = new("U", "U", "voltage", "V");

    /// <summary>Current $I$ in A.</summary>
    public static PhysicalVariable<ElectricCurrent> Current { get; } = new("I", "I", "current", "A");

    /// <summary>Resistance $R$ in ohm.</summary>
    public static PhysicalVariable<ElectricResistance> Resistance { get; } = new("R", "R", "resistance", "ohm");

    /// <summary>Charge $Q$ in C.</summary>
    public static PhysicalVariable<ElectricCharge> Charge { get; } = new("Q", "Q", "charge", "C");

    /// <summary>Branch current 1 $I_1$ in A.</summary>
    public static PhysicalVariable<ElectricCurrent> BranchCurrent1 { get; } = new("I1", "I_1", "branch current 1", "A");

    /// <summary>Branch current 2 $I_2$ in A.</summary>
    public static PhysicalVariable<ElectricCurrent> BranchCurrent2 { get; } = new("I2", "I_2", "branch current 2", "A");

    /// <summary>Voltage across element 1 $U_1$ in V.</summary>
    public static PhysicalVariable<ElectricPotential> Voltage1 { get; } = new("U1", "U_1", "voltage across element 1", "V");

    /// <summary>Voltage across element 2 $U_2$ in V.</summary>
    public static PhysicalVariable<ElectricPotential> Voltage2 { get; } = new("U2", "U_2", "voltage across element 2", "V");

    /// <summary>Resistance 1 $R_1$ in ohm.</summary>
    public static PhysicalVariable<ElectricResistance> Resistance1 { get; } = new("R1", "R_1", "resistance 1", "ohm");

    /// <summary>Resistance 2 $R_2$ in ohm.</summary>
    public static PhysicalVariable<ElectricResistance> Resistance2 { get; } = new("R2", "R_2", "resistance 2", "ohm");

    /// <summary>Focal length $f$ in m.</summary>
    public static PhysicalVariable<Length> FocalLength { get; } = new("f", "f", "focal length", "m");

    /// <summary>Object distance $d_o$ in m.</summary>
    public static PhysicalVariable<Length> ObjectDistance { get; } = new("d_o", "d_o", "object distance", "m");

    /// <summary>Image distance $d_i$ in m.</summary>
    public static PhysicalVariable<Length> ImageDistance { get; } = new("d_i", "d_i", "image distance", "m");

    /// <summary>Magnification $M$, a plain number.</summary>
    public static DimensionlessVariable Magnification { get; } = new("M", "M", "magnification");

    /// <summary>Refractive index 1 $n_1$, a plain number.</summary>
    public static DimensionlessVariable RefractiveIndex1 { get; } = new("n1", "n_1", "refractive index 1");

    /// <summary>Refractive index 2 $n_2$, a plain number.</summary>
    public static DimensionlessVariable RefractiveIndex2 { get; } = new("n2", "n_2", "refractive index 2");

    /// <summary>Angle of incidence $\theta_1$ in rad.</summary>
    public static PhysicalVariable<Angle> AngleOfIncidence { get; } = new("theta1", @"\theta_1", "angle of incidence", "rad");

    /// <summary>Angle of refraction $\theta_2$ in rad.</summary>
    public static PhysicalVariable<Angle> AngleOfRefraction { get; } = new("theta2", @"\theta_2", "angle of refraction", "rad");

    /// <summary>Angular velocity $\omega$ in rad/s.</summary>
    public static PhysicalVariable<AngularFrequency> AngularVelocity { get; } = new("omega", @"\omega", "angular velocity", "rad/s");

    /// <summary>Moment of inertia $I$ in kg m².</summary>
    public static PhysicalVariable<RotationalInertia> MomentOfInertia { get; } = new("I", "I", "moment of inertia", "kg m^2");

    /// <summary>Rotational frequency $f$ in Hz.</summary>
    public static PhysicalVariable<Frequency> RotationalFrequency { get; } = new("f", "f", "rotational frequency", "Hz");

    /// <summary>Moment of inertia about the centre of mass $I_S$ in kg m².</summary>
    public static PhysicalVariable<RotationalInertia> CentreOfMassInertia { get; } = new("I_S", "I_S", "moment of inertia about the centre of mass", "kg m^2");

    /// <summary>Distance of the axes $d$ in m.</summary>
    public static PhysicalVariable<Length> AxisDistance { get; } = new("d", "d", "distance of the axes", "m");

    /// <summary>Angular momentum $L$ in kg m²/s.</summary>
    public static PhysicalVariable<RotationalMomentum> AngularMomentum { get; } = new("L", "L", "angular momentum", "kg m^2/s");

    /// <summary>Torque $\tau$ in N m.</summary>
    public static PhysicalVariable<Torque> Torque { get; } = new("tau", @"\tau", "torque", "N m");

    /// <summary>Angular acceleration $\alpha$ in rad/s².</summary>
    public static PhysicalVariable<AngularAcceleration> AngularAcceleration { get; } = new("alpha", @"\alpha", "angular acceleration", "rad/s^2");

    /// <summary>Wave speed $c$ in m/s.</summary>
    public static PhysicalVariable<Speed> WaveSpeed { get; } = new("c", "c", "wave speed", "m/s");

    /// <summary>Wavelength $\lambda$ in m.</summary>
    public static PhysicalVariable<Length> Wavelength { get; } = new("lambda", @"\lambda", "wavelength", "m");

    /// <summary>Received frequency $f_r$ in Hz.</summary>
    public static PhysicalVariable<Frequency> ReceivedFrequency { get; } = new("f_r", "f_r", "received frequency", "Hz");

    /// <summary>Wave number $k$ in rad/m.</summary>
    public static PhysicalVariable<Wavenumber> WaveNumber { get; } = new("k", "k", "wave number", "rad/m");

    /// <summary>Linear density $\mu$ in kg/m.</summary>
    public static PhysicalVariable<LinearDensity> LinearDensity { get; } = new("mu", @"\mu", "linear density", "kg/m");

    /// <summary>Speed of the source $v_s$ in m/s.</summary>
    public static PhysicalVariable<Speed> SourceSpeed { get; } = new("v_s", "v_s", "speed of the source", "m/s");

    /// <summary>Speed of the observer $v_o$ in m/s.</summary>
    public static PhysicalVariable<Speed> ObserverSpeed { get; } = new("v_o", "v_o", "speed of the observer", "m/s");

    /// <summary>Intensity $I$ in W/m².</summary>
    public static PhysicalVariable<Intensity> Intensity { get; } = new("I", "I", "intensity", "W/m^2");

    /// <summary>Distance $r$ in m.</summary>
    public static PhysicalVariable<Length> RadialDistance { get; } = new("r", "r", "distance", "m");

    /// <summary>Charge $q$ in C.</summary>
    public static PhysicalVariable<ElectricCharge> PointCharge { get; } = new("q", "q", "charge", "C");

    /// <summary>Electric field strength $E$ in V/m.</summary>
    public static PhysicalVariable<ElectricFieldStrength> ElectricField { get; } = new("E", "E", "electric field strength", "V/m");

    /// <summary>Distance $d$ in m.</summary>
    public static PhysicalVariable<Length> PlateDistance { get; } = new("d", "d", "distance", "m");

    /// <summary>Capacitance $C$ in F.</summary>
    public static PhysicalVariable<Capacitance> Capacitance { get; } = new("C", "C", "capacitance", "F");

    /// <summary>Coulomb constant $k$ in N m²/C².</summary>
    public static PhysicalVariable<ElectricForceConstant> CoulombConstant { get; } = new("k", "k", "Coulomb constant", "N m^2/C^2");

    /// <summary>Charge 1 $q_1$ in C.</summary>
    public static PhysicalVariable<ElectricCharge> Charge1 { get; } = new("q1", "q_1", "charge 1", "C");

    /// <summary>Charge 2 $q_2$ in C.</summary>
    public static PhysicalVariable<ElectricCharge> Charge2 { get; } = new("q2", "q_2", "charge 2", "C");

    /// <summary>Vacuum permittivity $\varepsilon_0$ in F/m.</summary>
    public static PhysicalVariable<Permittivity> VacuumPermittivity { get; } = new("eps0", @"\varepsilon_0", "vacuum permittivity", "F/m");

    /// <summary>Relative permittivity $\varepsilon_r$, a plain number.</summary>
    public static DimensionlessVariable RelativePermittivity { get; } = new("eps_r", @"\varepsilon_r", "relative permittivity");

    /// <summary>Area $A$ in m².</summary>
    public static PhysicalVariable<Area> Area { get; } = new("A", "A", "area", "m^2");

    /// <summary>Plate area $A$ in m².</summary>
    public static PhysicalVariable<Area> PlateArea { get; } = new("A", "A", "plate area", "m^2");

    /// <summary>Energy $W$ in J.</summary>
    public static PhysicalVariable<Energy> StoredEnergy { get; } = new("W", "W", "energy", "J");

    /// <summary>Capacitance 1 $C_1$ in F.</summary>
    public static PhysicalVariable<Capacitance> Capacitance1 { get; } = new("C1", "C_1", "capacitance 1", "F");

    /// <summary>Capacitance 2 $C_2$ in F.</summary>
    public static PhysicalVariable<Capacitance> Capacitance2 { get; } = new("C2", "C_2", "capacitance 2", "F");

    /// <summary>Magnetic flux density $B$ in T.</summary>
    public static PhysicalVariable<MagneticFluxDensity> MagneticFluxDensity { get; } = new("B", "B", "magnetic flux density", "T");

    /// <summary>Conductor length $l$ in m.</summary>
    public static PhysicalVariable<Length> ConductorLength { get; } = new("l", "l", "conductor length", "m");

    /// <summary>Number of turns $N$, a plain number.</summary>
    public static DimensionlessVariable Turns { get; } = new("N", "N", "number of turns");

    /// <summary>Magnetic flux $\Phi$ in Wb.</summary>
    public static PhysicalVariable<MagneticFlux> MagneticFlux { get; } = new("Phi", @"\Phi", "magnetic flux", "Wb");

    /// <summary>Induced voltage $U$ in V.</summary>
    public static PhysicalVariable<ElectricPotential> InducedVoltage { get; } = new("U", "U", "induced voltage", "V");

    /// <summary>Change of flux $\Delta\Phi$ in Wb.</summary>
    public static PhysicalVariable<MagneticFlux> FluxChange { get; } = new("dPhi", @"\Delta\Phi", "change of flux", "Wb");

    /// <summary>Time interval $\Delta t$ in s.</summary>
    public static PhysicalVariable<Duration> TimeInterval { get; } = new("dt", @"\Delta t", "time interval", "s");

    /// <summary>Vacuum permeability $\mu_0$ in N/A².</summary>
    public static PhysicalVariable<Permeability> VacuumPermeability { get; } = new("mu0", @"\mu_0", "vacuum permeability", "N/A^2");

    /// <summary>Length of the coil $l$ in m.</summary>
    public static PhysicalVariable<Length> CoilLength { get; } = new("l", "l", "length of the coil", "m");

    /// <summary>Inductance $L$ in H.</summary>
    public static PhysicalVariable<Inductance> Inductance { get; } = new("L", "L", "inductance", "H");

    /// <summary>Temperature difference $\Delta T$ in K.</summary>
    public static PhysicalVariable<TemperatureInterval> TemperatureDifference { get; } = new("dT", @"\Delta T", "temperature difference", "K");

    /// <summary>Heat $Q$ in J.</summary>
    public static PhysicalVariable<Energy> Heat { get; } = new("Q", "Q", "heat", "J");

    /// <summary>Specific heat capacity $c$ in J/(kg K).</summary>
    public static PhysicalVariable<SpecificHeatCapacity> SpecificHeatCapacity { get; } = new("c", "c", "specific heat capacity", "J/(kg K)");

    /// <summary>Change of length $\Delta l$ in m.</summary>
    public static PhysicalVariable<Length> LengthChange { get; } = new("dl", @"\Delta l", "change of length", "m");

    /// <summary>Linear expansion coefficient $\alpha$ in 1/K.</summary>
    public static PhysicalVariable<ExpansionCoefficient> ExpansionCoefficient { get; } = new("alpha", @"\alpha", "linear expansion coefficient", "1/K");

    /// <summary>Initial length $l_0$ in m.</summary>
    public static PhysicalVariable<Length> InitialLength { get; } = new("l0", "l_0", "initial length", "m");

    /// <summary>Change of internal energy $\Delta U$ in J.</summary>
    public static PhysicalVariable<Energy> InternalEnergyChange { get; } = new("dU", @"\Delta U", "change of internal energy", "J");

    /// <summary>Work done by the system $W$ in J.</summary>
    public static PhysicalVariable<Energy> WorkBySystem { get; } = new("W", "W", "work done by the system", "J");

    /// <summary>Efficiency $\eta$, a plain number.</summary>
    public static DimensionlessVariable Efficiency { get; } = new("eta", @"\eta", "efficiency");

    /// <summary>Temperature of the cold reservoir $T_c$ in K.</summary>
    public static PhysicalVariable<Temperature> ColdTemperature { get; } = new("T_c", "T_c", "temperature of the cold reservoir", "K");

    /// <summary>Temperature of the hot reservoir $T_h$ in K.</summary>
    public static PhysicalVariable<Temperature> HotTemperature { get; } = new("T_h", "T_h", "temperature of the hot reservoir", "K");

    /// <summary>Heat flow $P$ in W.</summary>
    public static PhysicalVariable<Power> HeatFlow { get; } = new("P", "P", "heat flow", "W");

    /// <summary>Thermal conductivity $\lambda$ in W/(m K).</summary>
    public static PhysicalVariable<ThermalConductivity> ThermalConductivity { get; } = new("lambda", @"\lambda", "thermal conductivity", "W/(m K)");

    /// <summary>Wall thickness $d$ in m.</summary>
    public static PhysicalVariable<Length> WallThickness { get; } = new("d", "d", "wall thickness", "m");

    /// <summary>Initial pressure $p_1$ in Pa.</summary>
    public static PhysicalVariable<Pressure> InitialPressure { get; } = new("p1", "p_1", "initial pressure", "Pa");

    /// <summary>Initial volume $V_1$ in m³.</summary>
    public static PhysicalVariable<Volume> InitialVolume { get; } = new("V1", "V_1", "initial volume", "m^3");

    /// <summary>Final pressure $p_2$ in Pa.</summary>
    public static PhysicalVariable<Pressure> FinalPressure { get; } = new("p2", "p_2", "final pressure", "Pa");

    /// <summary>Final volume $V_2$ in m³.</summary>
    public static PhysicalVariable<Volume> FinalVolume { get; } = new("V2", "V_2", "final volume", "m^3");

    /// <summary>Refractive index $n$, a plain number.</summary>
    public static DimensionlessVariable RefractiveIndex { get; } = new("n", "n", "refractive index");

    /// <summary>Speed of light in vacuum $c$ in m/s; default <see cref="PhysicalConstants.SpeedOfLight"/>.</summary>
    public static PhysicalVariable<Speed> LightSpeed { get; } = new("c", "c", "speed of light in vacuum", "m/s", PhysicalConstants.SpeedOfLight);

    /// <summary>Speed of light in the medium $v$ in m/s.</summary>
    public static PhysicalVariable<Speed> SpeedInMedium { get; } = new("v", "v", "speed of light in the medium", "m/s");

    /// <summary>Refractive power $D$ in 1/m.</summary>
    public static PhysicalVariable<RefractivePower> RefractivePower { get; } = new("D", "D", "refractive power", "1/m");

    /// <summary>Radius of curvature $R$ in m.</summary>
    public static PhysicalVariable<Length> RadiusOfCurvature { get; } = new("R", "R", "radius of curvature", "m");

    /// <summary>Planck constant $h$ in J s; default <see cref="PhysicalConstants.Planck"/>.</summary>
    public static PhysicalVariable<PhysicalAction> PlanckConstant { get; } = new("h", "h", "Planck constant", "J s", PhysicalConstants.Planck);

    /// <summary>Grating period $d$ in m.</summary>
    public static PhysicalVariable<Length> GratingPeriod { get; } = new("d", "d", "grating period", "m");

    /// <summary>Diffraction angle $\theta$ in rad.</summary>
    public static PhysicalVariable<Angle> DiffractionAngle { get; } = new("theta", @"\theta", "diffraction angle", "rad");

    /// <summary>Diffraction order $m$, a plain number.</summary>
    public static DimensionlessVariable DiffractionOrder { get; } = new("m", "m", "diffraction order");
}
