namespace AxiomSharp.Circuits;

/// <summary>What is given at a bus.</summary>
public enum BusKind
{
    /// <summary>Voltage magnitude and angle zero; supplies whatever balances the grid.</summary>
    Slack,

    /// <summary>Active power fed in and voltage magnitude (PV bus).</summary>
    Generator,

    /// <summary>Active and reactive power drawn (PQ bus); zero for a junction.</summary>
    Load,
}

/// <summary>
/// A bus of a grid; buses are identified by the object itself. Voltages are line voltages and powers three-phase totals when
/// the line impedances are per phase; for a single-phase circuit they are the voltage and power of the circuit and the
/// impedances those of the loop.
/// </summary>
public sealed class GridBus
{
    private GridBus(BusKind kind, Rational active, Rational reactive, Rational voltage) =>
        (Kind, P, Q, V) = (kind, active, reactive, voltage);

    /// <summary>What is given.</summary>
    public BusKind Kind { get; }

    internal Rational P { get; }

    internal Rational Q { get; }

    internal Rational V { get; }

    /// <summary>The slack bus with its voltage; plain numbers are volts.</summary>
    public static GridBus Slack(Si<ElectricPotential> voltage) => new(BusKind.Slack, 0, 0, PowerNumbers.Positive(voltage, "slack voltage"));

    /// <summary>A generator that holds its voltage and feeds in the active power; watts and volts.</summary>
    public static GridBus Generator(Si<Power> active, Si<ElectricPotential> voltage) =>
        new(BusKind.Generator, PowerNumbers.Number(active, "generator power"), 0, PowerNumbers.Positive(voltage, "generator voltage"));

    /// <summary>A consumer drawing active and inductive reactive power (negative: feeding in); watts and var.</summary>
    public static GridBus Load(Si<Power> active, Si<Power> reactive = default) =>
        new(BusKind.Load, PowerNumbers.Number(active, "load power"),
            reactive.ValueOrNull is null ? Rational.Zero : PowerNumbers.Number(reactive, "reactive load"), 0);

    /// <summary>A node without consumption.</summary>
    public static GridBus Junction() => new(BusKind.Load, 0, 0, 0);

    /// <inheritdoc/>
    public override string ToString() => Kind switch
    {
        BusKind.Slack => $"slack {V} V",
        BusKind.Generator => $"generator {P} W at {V} V",
        _ => $"load {P} W, {Q} var",
    };
}

/// <summary>A line between two buses with its series impedance; shunt capacitance is not modelled.</summary>
public sealed class GridLine
{
    /// <summary>A line; the impedance is a resistance and reactance in ohms.</summary>
    public GridLine(GridBus from, GridBus to, ComplexImpedance impedance)
    {
        ArgumentNullException.ThrowIfNull(from);
        ArgumentNullException.ThrowIfNull(to);
        if (ReferenceEquals(from, to))
        {
            throw new ArgumentException($"The line would connect the bus ({from}) with itself.", nameof(to));
        }

        (R, X) = LoadFlow.Parts(impedance);
        (From, To, Impedance) = (from, to, impedance);
    }

    /// <summary>The first bus.</summary>
    public GridBus From { get; }

    /// <summary>The second bus.</summary>
    public GridBus To { get; }

    /// <summary>The series impedance.</summary>
    public ComplexImpedance Impedance { get; }

    internal Rational R { get; }

    internal Rational X { get; }
}

/// <summary>The outcome of Newton's method.</summary>
public enum LoadFlowStatus
{
    /// <summary>Not computed (the default value).</summary>
    Undetermined,

    /// <summary>The residual is below the tolerance. Other solutions may exist.</summary>
    Converged,

    /// <summary>The iteration did not find a solution; this does not prove that none exists.</summary>
    NotConverged,

    /// <summary>The Jacobian is singular at an iterate, as at the limit of the transferable power.</summary>
    Singular,
}

/// <summary>The voltage and power of a bus; values rounded to the requested digits.</summary>
/// <param name="Voltage">The voltage magnitude.</param>
/// <param name="Angle">The angle against the slack bus.</param>
/// <param name="Phasor">Real and imaginary part of the voltage.</param>
/// <param name="ActivePower">The power fed into the grid (negative for a consumer).</param>
/// <param name="ReactivePower">The reactive power fed into the grid.</param>
public sealed record BusState(SiResult<ElectricPotential> Voltage, SiResult<Angle> Angle, ComplexExpression Phasor,
    SiResult<Power> ActivePower, SiResult<Power> ReactivePower);

/// <summary>The power and current of a line.</summary>
/// <param name="Sent">Active power entering at <see cref="GridLine.From"/>.</param>
/// <param name="Received">Active power leaving at <see cref="GridLine.To"/>.</param>
/// <param name="Current">The current magnitude $|V_f - V_t| / |Z|$ (times $1/\sqrt 3$ for a three-phase line).</param>
/// <param name="Losses">Active power lost in the line.</param>
/// <param name="ReactiveLosses">Reactive power taken by the line.</param>
public sealed record LineFlow(SiResult<Power> Sent, SiResult<Power> Received, Expression Current, SiResult<Power> Losses, SiResult<Power> ReactiveLosses);

/// <summary>The result of a load flow. Bus and line states exist only when it converged.</summary>
public sealed class LoadFlowResult
{
    private readonly Dictionary<GridBus, BusState> _buses;
    private readonly Dictionary<GridLine, LineFlow> _lines;

    internal LoadFlowResult(LoadFlowStatus status, int iterations, Rational residual, Dictionary<GridBus, BusState> buses, Dictionary<GridLine, LineFlow> lines)
    {
        (Status, Iterations, _buses, _lines) = (status, iterations, buses, lines);
        Residual = residual;
    }

    /// <summary>Converged, not converged or singular.</summary>
    public LoadFlowStatus Status { get; }

    /// <summary>The Newton steps taken.</summary>
    public int Iterations { get; }

    /// <summary>The largest power mismatch in watts (or $V^2$ mismatch in volts squared) of the returned or last iterate.</summary>
    public Rational Residual { get; }

    /// <summary>The state of a bus.</summary>
    public BusState this[GridBus bus] => Found(_buses, bus, "bus");

    /// <summary>The flow of a line.</summary>
    public LineFlow this[GridLine line] => Found(_lines, line, "line");

    private TValue Found<TKey, TValue>(Dictionary<TKey, TValue> map, TKey key, string what)
        where TKey : notnull
    {
        ArgumentNullException.ThrowIfNull(key);
        if (Status != LoadFlowStatus.Converged)
        {
            throw new InvalidOperationException($"The load flow did not converge ({Status}): there are no values.");
        }

        return map.TryGetValue(key, out var value) ? value : throw new ArgumentException($"The {what} ({key}) is not part of this grid.");
    }
}

/// <summary>Load flow of a grid of buses and lines by Newton's method in rectangular coordinates.</summary>
public static partial class LoadFlow
{
    internal static (Rational R, Rational X) Parts(ComplexImpedance impedance)
    {
        if (impedance.IsOpen)
        {
            throw new ArgumentException("An open impedance is no line.", nameof(impedance));
        }

        var r = PowerNumbers.Number((Si<ElectricResistance>)impedance.Value.Real, "line resistance");
        var x = PowerNumbers.Number((Si<ElectricResistance>)impedance.Value.Imaginary, "line reactance");
        return !r.IsZero || !x.IsZero ? (r, x) : throw new ArgumentException("A line of zero impedance is one bus, not two.", nameof(impedance));
    }

    /// <summary>Solves the grid made of the lines; the buses are those the lines join.</summary>
    public static LoadFlowResult Solve(params ReadOnlySpan<GridLine> lines) => Solve(lines, 12);

    /// <summary>Solves the grid with the wanted number of decimal places and at most so many Newton steps.</summary>
    /// <exception cref="ArgumentException">No line, not exactly one slack bus, or a bus that the slack bus does not reach.</exception>
    public static LoadFlowResult Solve(ReadOnlySpan<GridLine> lines, int digits, int maxIterations = 30)
    {
        PowerNumbers.CheckDigits(digits);
        ArgumentOutOfRangeException.ThrowIfLessThan(maxIterations, 1);
        if (lines.IsEmpty)
        {
            throw new ArgumentException("A grid needs at least one line.", nameof(lines));
        }

        var grid = new List<GridLine>();
        var index = new Dictionary<GridBus, int>();
        var buses = new List<GridBus>();
        foreach (var line in lines)
        {
            ArgumentNullException.ThrowIfNull(line, nameof(lines));
            if (grid.Contains(line))
            {
                throw new ArgumentException("A line is listed twice.", nameof(lines));
            }

            grid.Add(line);
            foreach (var bus in (ReadOnlySpan<GridBus>)[line.From, line.To])
            {
                if (index.TryAdd(bus, buses.Count))
                {
                    buses.Add(bus);
                }
            }
        }

        var slacks = buses.Where(b => b.Kind == BusKind.Slack).ToList();
        if (slacks.Count != 1)
        {
            throw new ArgumentException($"A grid needs exactly one slack bus, not {slacks.Count}.", nameof(lines));
        }

        CheckConnected(grid, index, buses.Count, index[slacks[0]]);
        return new Newton(grid, buses, index, slacks[0], digits).Run(maxIterations);
    }

    private static void CheckConnected(List<GridLine> grid, Dictionary<GridBus, int> index, int count, int start)
    {
        var reached = new bool[count];
        reached[start] = true;
        for (bool more = true; more;)
        {
            more = false;
            foreach (var line in grid)
            {
                int a = index[line.From], b = index[line.To];
                if (reached[a] != reached[b])
                {
                    reached[a] = reached[b] = more = true;
                }
            }
        }

        if (reached.Contains(false))
        {
            throw new ArgumentException("A bus is not connected to the slack bus.");
        }
    }

    private sealed class Newton
    {
        private readonly List<GridLine> _lines;
        private readonly List<GridBus> _buses;
        private readonly Dictionary<GridBus, int> _index;
        private readonly int _digits, _work, _slack;
        private readonly Rational[,] _g, _b;
        private readonly Rational[] _e, _f;
        private readonly int[] _free;

        public Newton(List<GridLine> lines, List<GridBus> buses, Dictionary<GridBus, int> index, GridBus slack, int digits)
        {
            (_lines, _buses, _index, _digits, _work, _slack) = (lines, buses, index, digits, digits + 24, index[slack]);
            int n = buses.Count;
            _g = new Rational[n, n];
            _b = new Rational[n, n];
            foreach (var line in lines)
            {
                var norm = line.R * line.R + line.X * line.X;
                Rational g = line.R / norm, b = -line.X / norm;
                int i = index[line.From], j = index[line.To];
                _g[i, i] += g;
                _g[j, j] += g;
                _g[i, j] -= g;
                _g[j, i] -= g;
                _b[i, i] += b;
                _b[j, j] += b;
                _b[i, j] -= b;
                _b[j, i] -= b;
            }

            _e = new Rational[n];
            _f = new Rational[n];
            for (int i = 0; i < n; i++)
            {
                _e[i] = buses[i].Kind == BusKind.Load ? slack.V : buses[i].V;
            }

            _free = [.. Enumerable.Range(0, n).Where(i => i != _slack)];
        }

        // the current into the grid at bus i: sum of Y V
        private (Rational Re, Rational Im) Current(int i)
        {
            Rational re = 0, im = 0;
            for (int j = 0; j < _buses.Count; j++)
            {
                re += _g[i, j] * _e[j] - _b[i, j] * _f[j];
                im += _g[i, j] * _f[j] + _b[i, j] * _e[j];
            }

            return (re, im);
        }

        // S = V conj(I)
        private (Rational P, Rational Q) Power(int i)
        {
            var (a, b) = Current(i);
            return (_e[i] * a + _f[i] * b, _f[i] * a - _e[i] * b);
        }

        private Rational[] Mismatch()
        {
            var result = new Rational[2 * _free.Length];
            for (int k = 0; k < _free.Length; k++)
            {
                int i = _free[k];
                var bus = _buses[i];
                var (p, q) = Power(i);
                bool load = bus.Kind == BusKind.Load;
                result[2 * k] = p - (load ? -bus.P : bus.P);
                result[2 * k + 1] = load ? q + bus.Q : _e[i] * _e[i] + _f[i] * _f[i] - bus.V * bus.V;
            }

            return result;
        }

        private Rational[,] Jacobian()
        {
            int m = 2 * _free.Length;
            var result = new Rational[m, m + 1];
            for (int row = 0; row < _free.Length; row++)
            {
                int i = _free[row];
                var (a, b) = Current(i);
                bool load = _buses[i].Kind == BusKind.Load;
                for (int column = 0; column < _free.Length; column++)
                {
                    int j = _free[column];
                    Rational g = _g[i, j], s = _b[i, j];
                    Rational pe = _e[i] * g + _f[i] * s, pf = _f[i] * g - _e[i] * s;
                    Rational qe = _f[i] * g - _e[i] * s, qf = -_f[i] * s - _e[i] * g;
                    if (i == j)
                    {
                        pe += a;
                        pf += b;
                        qe -= b;
                        qf += a;
                    }

                    result[2 * row, 2 * column] = pe;
                    result[2 * row, 2 * column + 1] = pf;
                    if (load)
                    {
                        result[2 * row + 1, 2 * column] = qe;
                        result[2 * row + 1, 2 * column + 1] = qf;
                    }
                    else if (i == j)
                    {
                        result[2 * row + 1, 2 * column] = 2 * _e[i];
                        result[2 * row + 1, 2 * column + 1] = 2 * _f[i];
                    }
                }
            }

            return result;
        }

        private static Rational Largest(Rational[] values)
        {
            Rational largest = 0;
            foreach (var value in values)
            {
                var size = Rational.Abs(value);
                largest = size > largest ? size : largest;
            }

            return largest;
        }

        public LoadFlowResult Run(int maxIterations)
        {
            var tolerance = new Rational(1, System.Numerics.BigInteger.Pow(10, _digits + 2));
            var singular = new Rational(1, System.Numerics.BigInteger.Pow(10, _work - 6));
            var mismatch = Mismatch();
            var residual = Largest(mismatch);
            int step = 0;
            for (; residual > tolerance; step++)
            {
                if (step == maxIterations)
                {
                    return Failed(LoadFlowStatus.NotConverged, step, residual);
                }

                var matrix = Jacobian();
                int m = mismatch.Length;
                for (int i = 0; i < m; i++)
                {
                    matrix[i, m] = -mismatch[i];
                }

                if (!Eliminate(matrix, m, singular))
                {
                    return Failed(LoadFlowStatus.Singular, step, residual);
                }

                for (int k = 0; k < _free.Length; k++)
                {
                    _e[_free[k]] = RationalMath.Round(_e[_free[k]] + matrix[2 * k, m], _work);
                    _f[_free[k]] = RationalMath.Round(_f[_free[k]] + matrix[2 * k + 1, m], _work);
                }

                mismatch = Mismatch();
                residual = Largest(mismatch);
                if (Steps.IsRecording)
                {
                    Steps.AddValue($"Newton step {step + 1}, largest mismatch", "\\varepsilon", RationalMath.Round(residual, _digits), approximate: true);
                }

                // a voltage far beyond the slack voltage: the iteration runs away
                var limit = _buses[_slack].V * 1000;
                if (_e.Any(v => Rational.Abs(v) > limit) || _f.Any(v => Rational.Abs(v) > limit))
                {
                    return Failed(LoadFlowStatus.NotConverged, step + 1, residual);
                }
            }

            return Converged(step, residual);
        }

        // Gauss-Jordan with the largest pivot; the solution ends up in the last column
        private bool Eliminate(Rational[,] matrix, int m, Rational singular)
        {
            for (int column = 0; column < m; column++)
            {
                int pivot = column;
                for (int row = column + 1; row < m; row++)
                {
                    if (Rational.Abs(matrix[row, column]) > Rational.Abs(matrix[pivot, column]))
                    {
                        pivot = row;
                    }
                }

                if (Rational.Abs(matrix[pivot, column]) <= singular)
                {
                    return false;
                }

                for (int k = 0; k <= m; k++)
                {
                    (matrix[column, k], matrix[pivot, k]) = (matrix[pivot, k], matrix[column, k]);
                }

                var inverse = RationalMath.Round(1 / matrix[column, column], _work + 12);
                for (int k = column + 1; k <= m; k++)
                {
                    matrix[column, k] = RationalMath.Round(matrix[column, k] * inverse, _work + 6);
                }

                for (int row = 0; row < m; row++)
                {
                    if (row == column || matrix[row, column].IsZero)
                    {
                        continue;
                    }

                    var factor = matrix[row, column];
                    for (int k = column + 1; k <= m; k++)
                    {
                        matrix[row, k] = RationalMath.Round(matrix[row, k] - factor * matrix[column, k], _work + 6);
                    }
                }
            }

            return true;
        }

        private static LoadFlowResult Failed(LoadFlowStatus status, int iterations, Rational residual) =>
            new(status, iterations, residual, [], []);

        private LoadFlowResult Converged(int iterations, Rational residual)
        {
            Expression R(Rational x) => PowerNumbers.Rounded(x, _digits);
            var buses = new Dictionary<GridBus, BusState>();
            for (int i = 0; i < _buses.Count; i++)
            {
                var (p, q) = Power(i);
                var magnitude = RationalMath.Sqrt(_e[i] * _e[i] + _f[i] * _f[i], _digits + 6);
                var angle = RationalMath.Atan2(_f[i], _e[i], _digits + 6);
                buses.Add(_buses[i], new(new(R(magnitude)), new(R(angle)), new(R(_e[i]), R(_f[i])), new(R(p)), new(R(q))));
            }

            var lines = new Dictionary<GridLine, LineFlow>();
            foreach (var line in _lines)
            {
                int i = _index[line.From], j = _index[line.To];
                Rational de = _e[i] - _e[j], df = _f[i] - _f[j];
                var drop = de * de + df * df;
                var norm = line.R * line.R + line.X * line.X;

                // I = (Vf - Vt)/Z and S = V conj(I)
                Rational ire = (de * line.R + df * line.X) / norm, iim = (df * line.R - de * line.X) / norm;
                var sent = _e[i] * ire + _f[i] * iim;
                var received = _e[j] * ire + _f[j] * iim;
                lines.Add(line, new(new(R(sent)), new(R(received)), R(RationalMath.Sqrt(drop / norm, _digits + 6)),
                    new(R(drop / norm * line.R)), new(R(drop / norm * line.X))));
            }

            return new(LoadFlowStatus.Converged, iterations, residual, buses, lines);
        }
    }
}
