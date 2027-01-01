using AxiomSharp.Logic;

namespace AxiomSharp.Circuits;

/// <summary>A unit of time of a hardware description; the value is the power of ten of a second.</summary>
public enum HdlTimeUnit
{
    /// <summary>$10^{-15}$ s.</summary>
    Femtoseconds = -15,

    /// <summary>$10^{-12}$ s.</summary>
    Picoseconds = -12,

    /// <summary>$10^{-9}$ s.</summary>
    Nanoseconds = -9,

    /// <summary>$10^{-6}$ s.</summary>
    Microseconds = -6,

    /// <summary>$10^{-3}$ s.</summary>
    Milliseconds = -3,

    /// <summary>One second.</summary>
    Seconds = 0,
}

/// <summary>Settings of the Verilog and VHDL export of gate networks, see <c>GateNetwork.ToVerilog</c>.</summary>
public sealed partial record HdlOptions
{
    /// <summary>The name of the module or entity.</summary>
    public string ModuleName { get; init; } = "circuit";

    /// <summary>
    /// <see langword="false"/> (default): the synthesizable form without any delay. <see langword="true"/>: the simulation form with
    /// the delays of the gates and the clock-to-output delays of the registers.
    /// </summary>
    public bool Delays { get; init; }

    /// <summary>The unit of one time step of the model.</summary>
    public HdlTimeUnit Unit { get; init; } = HdlTimeUnit.Nanoseconds;

    /// <summary>
    /// The resolution of the simulation: every delay and every stimulus time must be a whole multiple of it. It must not be coarser
    /// than <see cref="Unit"/>; a test bench needs one decade below it, so it cannot use femtoseconds.
    /// </summary>
    public HdlTimeUnit Precision { get; init; } = HdlTimeUnit.Picoseconds;

    /// <summary>Inertial (default) or transport delay.</summary>
    public DelayModel Model { get; init; }

    /// <summary>Largest (default) or smallest delays of the ranges.</summary>
    public DelayCorner Corner { get; init; }

    /// <summary>Edge triggered registers on a common rising clock edge; their power-up value is 0.</summary>
    public ImmutableArray<Register> Registers { get; init; } = [];

    /// <summary>The clock port of a design with registers.</summary>
    public string Clock { get; init; } = "clk";

    /// <summary>A synchronous reset port that sets all registers to 0; <see langword="null"/> (default) for none.</summary>
    public string? Reset { get; init; }

    /// <summary>
    /// The nets that become output ports; empty (default) for the driven nets that no gate reads, or all driven nets when there is no
    /// such net.
    /// </summary>
    public ImmutableArray<string> Outputs { get; init; } = [];

    /// <summary>For a test bench with delays: the last time that is checked; needed for a run that never comes to rest.</summary>
    public Expression? Until { get; init; }

    /// <summary>For a test bench with registers: the clock period in time steps; <see langword="null"/> chooses one that is long enough.</summary>
    public Expression? ClockPeriod { get; init; }

    /// <summary>For a test bench with registers: the number of clock cycles; <see langword="null"/> follows the stimuli.</summary>
    public int? Cycles { get; init; }

    // the times given as durations (Until, ClockPeriod)
    internal ImmutableList<Expression> TimeSources { get; init; } = [];

    /// <summary>The options with the end of the test bench as a duration.</summary>
    public HdlOptions StopAt(TimeValue time) => this with { Until = time.Seconds, TimeSources = TimeSources.Add(time.Seconds) };

    /// <summary>The options with the clock period as a duration.</summary>
    public HdlOptions WithClockPeriod(TimeValue period) =>
        this with { ClockPeriod = period.Seconds, TimeSources = TimeSources.Add(period.Seconds) };
}
