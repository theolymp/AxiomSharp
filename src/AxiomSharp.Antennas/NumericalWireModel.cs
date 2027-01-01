using System.Numerics;

namespace AxiomSharp.Antennas;

/// <summary>A straight wire parallel to the $z$ axis; all lengths in wavelengths.</summary>
/// <param name="Length">The length $L$.</param>
/// <param name="Radius">The radius $a$.</param>
public sealed record ParallelWire(Rational Length, Rational Radius)
{
    /// <summary>The $x$ coordinate of the centre.</summary>
    public Rational X { get; init; }

    /// <summary>The $y$ coordinate of the centre.</summary>
    public Rational Y { get; init; }

    /// <summary>The $z$ coordinate of the centre.</summary>
    public Rational Z { get; init; }

    /// <summary>The voltage of a gap generator at the centre; null for a passive wire.</summary>
    public Rational? Voltage { get; init; }

    /// <summary>A wire whose length and radius are given with their units; a plain wavelength is in metres.</summary>
    public static ParallelWire Of(PhysicalLength length, PhysicalLength radius, Si<LengthKind> wavelength)
    {
        var metres = Wavelengths.Of(wavelength);
        return new(Wavelengths.Number(length, metres, positive: true, nameof(length)),
            Wavelengths.Number(radius, metres, positive: true, nameof(radius)));
    }

    /// <summary>The same with the wavelength (a length) or the frequency given as a <see cref="Quantity"/>; its unit decides.</summary>
    /// <exception cref="ArgumentException">The unit is neither a length nor a frequency.</exception>
    public static ParallelWire Of(PhysicalLength length, PhysicalLength radius, Quantity wavelengthOrFrequency) =>
        Wavelengths.IsFrequency(wavelengthOrFrequency, nameof(wavelengthOrFrequency))
            ? Of(length, radius, (Si<FrequencyKind>)wavelengthOrFrequency)
            : Of(length, radius, (Si<LengthKind>)wavelengthOrFrequency);

    /// <summary>A wire whose length and radius are given with their units; a plain frequency is in hertz (vacuum).</summary>
    public static ParallelWire Of(PhysicalLength length, PhysicalLength radius, Si<FrequencyKind> frequency) =>
        Of(length, radius, (Si<LengthKind>)Wavelengths.OfFrequency(frequency));

    /// <summary>The same wire with its centre at the given point; a plain wavelength is in metres.</summary>
    public ParallelWire At(PhysicalLength x, PhysicalLength y, PhysicalLength z, Si<LengthKind> wavelength)
    {
        var metres = Wavelengths.Of(wavelength);
        return this with
        {
            X = Wavelengths.Number(x, metres, positive: false, nameof(x)),
            Y = Wavelengths.Number(y, metres, positive: false, nameof(y)),
            Z = Wavelengths.Number(z, metres, positive: false, nameof(z)),
        };
    }

    /// <summary>The same with the wavelength (a length) or the frequency given as a <see cref="Quantity"/>; its unit decides.</summary>
    /// <exception cref="ArgumentException">The unit is neither a length nor a frequency.</exception>
    public ParallelWire At(PhysicalLength x, PhysicalLength y, PhysicalLength z, Quantity wavelengthOrFrequency) =>
        Wavelengths.IsFrequency(wavelengthOrFrequency, nameof(wavelengthOrFrequency))
            ? At(x, y, z, (Si<FrequencyKind>)wavelengthOrFrequency)
            : At(x, y, z, (Si<LengthKind>)wavelengthOrFrequency);

    /// <summary>The same wire with its centre at the given point; a plain frequency is in hertz (vacuum).</summary>
    public ParallelWire At(PhysicalLength x, PhysicalLength y, PhysicalLength z, Si<FrequencyKind> frequency) =>
        At(x, y, z, (Si<LengthKind>)Wavelengths.OfFrequency(frequency));

    /// <summary>The same wire with a gap generator of this voltage at the centre (a plain number: volts).</summary>
    public ParallelWire Driven(Si<PotentialKind> voltage)
    {
        var given = voltage.ValueOrNull ?? throw new ArgumentNullException(nameof(voltage));
        return given is ConstantExpression { Value: var v }
            ? this with { Voltage = v }
            : throw new ArgumentException($"A number is needed, not {given}.", nameof(voltage));
    }
}

/// <summary>
/// A <b>numerical</b> method of moments for thin, straight, parallel, perfectly conducting wires in free space. Results are
/// double precision approximations of a discretised model; no error bound is claimed.
/// </summary>
/// <remarks>
/// <para>
/// Basis and test functions (Galerkin) are piecewise sinusoids $\sin k(h-|z-z_i|)/\sin kh$ on segments of length $h$,
/// $k = 2\pi$. The field of such a current is known in closed form,
/// $$E_z = -\frac{j\eta}{4\pi \sin kh}\Big(\frac{e^{-jkR_1}}{R_1} + \frac{e^{-jkR_3}}{R_3}
/// - 2\cos kh\,\frac{e^{-jkR_2}}{R_2}\Big),$$
/// with $R_{1,2,3}$ the distances to the two ends and the centre. The kernel is the reduced one: on the same wire the
/// distance to the axis is taken as the radius, between wires as the distance of the axes.
/// </para>
/// </remarks>
public sealed class NumericalWireModel
{
    private const double K = 2 * Math.PI;
    private const double Eta = 376.730313412;   // as Antenna.VacuumImpedance
    private const int Order = 32;
    private static readonly (double Node, double Weight)[] Gauss = Legendre(Order);

    /// <summary>The largest number of unknowns.</summary>
    public const int MaxUnknowns = 600;

    private readonly (double X, double Y, double Z, double H, double Radius)[] _basis;
    private readonly Complex[] _current;
    private readonly double _extent;
    private readonly double _power;

    /// <summary>Solves the currents.</summary>
    /// <param name="wires">The wires, at least one with a voltage.</param>
    /// <param name="segments">The even number of segments of every wire.</param>
    /// <exception cref="ArgumentException">A limit of the model is violated.</exception>
    public NumericalWireModel(IEnumerable<ParallelWire> wires, int segments = 20)
    {
        ArgumentNullException.ThrowIfNull(wires);
        Wires = [.. wires];
        Segments = segments;
        Validate();

        int per = segments - 1;
        _basis = new (double, double, double, double, double)[Wires.Length * per];
        for (int w = 0; w < Wires.Length; w++)
        {
            var wire = Wires[w];
            double h = (wire.Length / segments).ToDouble();
            for (int i = 0; i < per; i++)
            {
                double z = wire.Z.ToDouble() + ((i + 1 - (segments / 2)) * h);
                _basis[(w * per) + i] = (wire.X.ToDouble(), wire.Y.ToDouble(), z, h, wire.Radius.ToDouble());
            }
        }

        _extent = _basis.Max(b => Math.Max(Math.Abs(b.X), Math.Max(Math.Abs(b.Y), Math.Abs(b.Z))));
        var matrix = new Complex[_basis.Length, _basis.Length];
        for (int m = 0; m < _basis.Length; m++)
        {
            for (int n = 0; n < _basis.Length; n++)
            {
                matrix[m, n] = Coupling(m, n, m / per == n / per);
            }
        }

        var voltage = new Complex[_basis.Length];
        for (int w = 0; w < Wires.Length; w++)
        {
            if (Wires[w].Voltage is { } v)
            {
                voltage[(w * per) + (segments / 2) - 1] = v.ToDouble();
            }
        }

        _current = Solve(matrix, voltage);
        _power = voltage.Zip(_current, (v, i) => 0.5 * (v * Complex.Conjugate(i)).Real).Sum();
    }

    /// <summary>The wires.</summary>
    public ImmutableArray<ParallelWire> Wires { get; }

    /// <summary>Segments per wire.</summary>
    public int Segments { get; }

    private void Validate()
    {
        if (Wires.Length == 0 || Wires.All(w => w.Voltage is null || w.Voltage.Value.IsZero))
        {
            throw new ArgumentException("At least one wire needs a voltage.", "wires");
        }

        if (Segments < 2 || Segments % 2 != 0 || (long)Wires.Length * (Segments - 1) > MaxUnknowns)
        {
            throw new ArgumentException($"An even number of segments and at most {MaxUnknowns} unknowns.", "segments");
        }

        for (int i = 0; i < Wires.Length; i++)
        {
            var w = Wires[i];
            ArgumentNullException.ThrowIfNull(w, "wires");
            var h = w.Length / Segments;
            if (w.Radius <= Rational.Zero || w.Radius > new Rational(1, 100))
            {
                throw new ArgumentException("A radius lies in (0, 0.01] wavelengths.", "wires");
            }

            if (h < 2 * w.Radius || h < new Rational(1, 1000) || h > new Rational(1, 4))
            {
                throw new ArgumentException(
                    "A segment is at least two radii and 0.001 wavelengths and at most a quarter wavelength long.", "segments");
            }

            if (Rational.Abs(w.X) > 20 || Rational.Abs(w.Y) > 20 || Rational.Abs(w.Z) > 20)
            {
                throw new ArgumentException("Wires lie within 20 wavelengths of the origin.", "wires");
            }

            for (int j = 0; j < i; j++)
            {
                var v = Wires[j];
                var (dx, dy) = (w.X - v.X, w.Y - v.Y);
                var near = 4 * Rational.Max(w.Radius, v.Radius);
                if ((dx * dx) + (dy * dy) < near * near)
                {
                    throw new ArgumentException("The axes of two wires are at least four radii apart.", "wires");
                }
            }
        }
    }

    // Z_mn = -<I_m, E_z of I_n>
    private Complex Coupling(int m, int n, bool sameWire)
    {
        var test = _basis[m];
        var source = _basis[n];
        double dx = test.X - source.X, dy = test.Y - source.Y;
        double rho = sameWire ? source.Radius : Math.Sqrt((dx * dx) + (dy * dy));
        Complex sum = Integral(test, source.Z - source.H, rho) + Integral(test, source.Z + source.H, rho)
            - (2 * Math.Cos(K * source.H) * Integral(test, source.Z, rho));
        return Complex.ImaginaryOne * (Eta / (4 * Math.PI * Math.Sin(K * source.H))) * sum;
    }

    // the integral of I_m(z) exp(-jkR)/R with z - z0 = rho sinh t, so that dz/R = dt
    private static Complex Integral((double X, double Y, double Z, double H, double Radius) test, double z0, double rho)
    {
        Complex sum = 0;
        double sine = Math.Sin(K * test.H);
        foreach (var (from, to) in new[] { (test.Z - test.H, test.Z), (test.Z, test.Z + test.H) })
        {
            double a = Math.Asinh((from - z0) / rho), b = Math.Asinh((to - z0) / rho);
            double mid = (a + b) / 2, half = (b - a) / 2;
            foreach (var (node, weight) in Gauss)
            {
                double t = mid + (half * node);
                double z = z0 + (rho * Math.Sinh(t));
                double current = Math.Sin(K * (test.H - Math.Abs(z - test.Z))) / sine;
                sum += half * weight * current * Complex.FromPolarCoordinates(1, -K * rho * Math.Cosh(t));
            }
        }

        return sum;
    }

    private static (double, double)[] Legendre(int n)
    {
        var result = new (double, double)[n];
        for (int i = 0; i < n; i++)
        {
            double x = Math.Cos(Math.PI * (i + 0.75) / (n + 0.5)), derivative = 0;
            for (int step = 0; step < 100; step++)
            {
                double p0 = 1, p1 = x;
                for (int k = 2; k <= n; k++)
                {
                    (p0, p1) = (p1, (((2 * k) - 1) * x * p1 - ((k - 1) * p0)) / k);
                }

                derivative = n * ((x * p1) - p0) / ((x * x) - 1);
                double dx = p1 / derivative;
                x -= dx;
                if (Math.Abs(dx) < 1e-15)
                {
                    break;
                }
            }

            result[i] = (x, 2 / ((1 - (x * x)) * derivative * derivative));
        }

        return result;
    }

    private static Complex[] Solve(Complex[,] a, Complex[] b)
    {
        int n = b.Length;
        var x = (Complex[])b.Clone();
        for (int column = 0; column < n; column++)
        {
            int pivot = column;
            for (int row = column + 1; row < n; row++)
            {
                if (a[row, column].Magnitude > a[pivot, column].Magnitude)
                {
                    pivot = row;
                }
            }

            if (a[pivot, column] == Complex.Zero)
            {
                throw new ArgumentException("The system is singular.", "wires");
            }

            if (pivot != column)
            {
                for (int j = column; j < n; j++)
                {
                    (a[pivot, j], a[column, j]) = (a[column, j], a[pivot, j]);
                }

                (x[pivot], x[column]) = (x[column], x[pivot]);
            }

            for (int row = column + 1; row < n; row++)
            {
                var factor = a[row, column] / a[column, column];
                for (int j = column + 1; j < n; j++)
                {
                    a[row, j] -= factor * a[column, j];
                }

                x[row] -= factor * x[column];
            }
        }

        for (int row = n - 1; row >= 0; row--)
        {
            for (int j = row + 1; j < n; j++)
            {
                x[row] -= a[row, j] * x[j];
            }

            x[row] /= a[row, row];
        }

        return x;
    }

    private static Rational Result(double value) => Rational.FromShortestDecimal(value);

    private static double Radians(Si<AngleKind> angle, string name)
    {
        var value = Wavelengths.Angle(angle, name);
        return value.GetVariables().Count == 0
            ? value.Evaluate(EvaluationContext.Empty.WithDigits(30)).ToDouble()
            : throw new ArgumentException($"A number is needed, not {value}.", name);
    }

    private void CheckWire(int wire)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(wire);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(wire, Wires.Length);
    }

    /// <summary>The current at the nodes of a wire from bottom to top, the zero ends included: real and imaginary part.</summary>
    public ImmutableArray<(Rational Real, Rational Imaginary)> Currents(int wire = 0)
    {
        CheckWire(wire);
        int per = Segments - 1;
        var zero = (Rational.Zero, Rational.Zero);
        return [zero, .. _current.Skip(wire * per).Take(per).Select(c => (Result(c.Real), Result(c.Imaginary))), zero];
    }

    /// <summary>The impedance $V/I$ at the gap of a driven wire, in ohms (with the other generators acting).</summary>
    public (Rational Resistance, Rational Reactance) InputImpedance(int wire = 0)
    {
        CheckWire(wire);
        if (Wires[wire].Voltage is not { } v || v.IsZero)
        {
            throw new InvalidOperationException("The wire has no generator.");
        }

        var z = v.ToDouble() / _current[(wire * (Segments - 1)) + (Segments / 2) - 1];
        return (Result(z.Real), Result(z.Imaginary));
    }

    // radiation intensity U = eta |sum|^2 / (32 pi^2) in W per steradian, for peak phasors
    private double Intensity(double cos, double phi)
    {
        double sin = Math.Sqrt(Math.Max(0, 1 - (cos * cos)));
        if (sin < 1e-9)
        {
            return 0;
        }

        double ux = sin * Math.Cos(phi), uy = sin * Math.Sin(phi);
        Complex sum = 0;
        for (int n = 0; n < _basis.Length; n++)
        {
            var (x, y, z, h, _) = _basis[n];
            double shape = 2 * (Math.Cos(K * h * cos) - Math.Cos(K * h)) / (Math.Sin(K * h) * sin);
            sum += _current[n] * shape * Complex.FromPolarCoordinates(1, K * ((x * ux) + (y * uy) + (z * cos)));
        }

        double magnitude = sum.Magnitude;
        return Eta * magnitude * magnitude / (32 * Math.PI * Math.PI);
    }

    /// <summary>
    /// The gain $4\pi U/P_{in}$ (a plain ratio, lossless wires) in the direction $(\theta, \varphi)$ in radians.
    /// </summary>
    public Rational Gain(Si<AngleKind> theta, Si<AngleKind> phi)
    {
        double t = Radians(theta, nameof(theta)), p = Radians(phi, nameof(phi));
        double cos = Math.Cos(t);
        return Result(4 * Math.PI * Intensity(cos, Math.Sin(t) < 0 ? p + Math.PI : p) / _power);
    }

    /// <summary>
    /// The radiated power integrated over the sphere divided by the power fed in; 1 up to the error of the discretisation
    /// and of the reduced kernel. A value far from 1 means that the result is not to be trusted.
    /// </summary>
    public Rational RadiatedFraction()
    {
        int order = 48 + (int)(16 * _extent);
        double total = 0;
        foreach (var (node, weight) in Legendre(order))
        {
            double ring = 0;
            for (int i = 0; i < 2 * order; i++)
            {
                ring += Intensity(node, Math.PI * i / order);
            }

            total += weight * ring * Math.PI / order;
        }

        return Result(total / _power);
    }
}
