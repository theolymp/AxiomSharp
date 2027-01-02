using AxiomSharp.Physics;
using System.Numerics;

namespace AxiomSharp.Chemistry;

/// <summary>The Miller index $(hkl)$ of a family of lattice planes.</summary>
public readonly record struct MillerIndex(int H, int K, int L)
{
    /// <inheritdoc/>
    public override string ToString() => $"({H} {K} {L})";
}

/// <summary>A lattice direction $[uvw]$.</summary>
public readonly record struct DirectionIndex(int U, int V, int W)
{
    /// <inheritdoc/>
    public override string ToString() => $"[{U} {V} {W}]";
}

/// <summary>An angle with its exact cosine.</summary>
public sealed record CrystalAngle(Expression Cosine, SiResult<Angle> Angle);

/// <summary>
/// A lattice given by its metric tensor $g_{ij} = \vec a_i\cdot\vec a_j$ in m², from cell lengths and the cosines of the cell
/// angles.
/// </summary>
public sealed class CrystalLattice
{
    private readonly Rational[,] _g, _inverse;

    private CrystalLattice(Si<Length> a, Si<Length> b, Si<Length> c, Rational cosAlpha, Rational cosBeta, Rational cosGamma)
    {
        var (x, y, z) = (Length(a, nameof(a)), Length(b, nameof(b)), Length(c, nameof(c)));
        var (bc, ca, ab) = (y * z * cosAlpha, z * x * cosBeta, x * y * cosGamma);
        _g = new[,] { { x * x, ab, ca }, { ab, y * y, bc }, { ca, bc, z * z } };
        var det = Determinant(_g);
        if (Rational.Abs(cosAlpha) >= Rational.One || Rational.Abs(cosBeta) >= Rational.One || Rational.Abs(cosGamma) >= Rational.One || det <= Rational.Zero)
        {
            throw new ArgumentException("The angles do not form a cell.", nameof(cosAlpha));
        }

        _inverse = new Rational[3, 3];
        for (var i = 0; i < 3; i++)
        {
            for (var j = 0; j < 3; j++)
            {
                _inverse[i, j] = (_g[(j + 1) % 3, (i + 1) % 3] * _g[(j + 2) % 3, (i + 2) % 3]
                    - _g[(j + 1) % 3, (i + 2) % 3] * _g[(j + 2) % 3, (i + 1) % 3]) / det;
            }
        }

        SquaredVolume = det;
    }

    private static Rational Length(Si<Length> value, string name)
        => value.ValueOrNull?.Simplify() is ConstantExpression { Value: var v } && v > Rational.Zero
            ? v : throw new ArgumentException($"The cell length {name} must be a positive number.", name);

    private static Rational Determinant(Rational[,] g)
        => g[0, 0] * (g[1, 1] * g[2, 2] - g[1, 2] * g[2, 1]) - g[0, 1] * (g[1, 0] * g[2, 2] - g[1, 2] * g[2, 0])
            + g[0, 2] * (g[1, 0] * g[2, 1] - g[1, 1] * g[2, 0]);

    /// <summary>A cubic cell; plain numbers mean metres.</summary>
    public static CrystalLattice Cubic(Si<Length> a) => new(a, a, a, 0, 0, 0);

    /// <summary>A tetragonal cell.</summary>
    public static CrystalLattice Tetragonal(Si<Length> a, Si<Length> c) => new(a, a, c, 0, 0, 0);

    /// <summary>An orthorhombic cell.</summary>
    public static CrystalLattice Orthorhombic(Si<Length> a, Si<Length> b, Si<Length> c) => new(a, b, c, 0, 0, 0);

    /// <summary>A hexagonal cell, $\gamma = 120^\circ$.</summary>
    public static CrystalLattice Hexagonal(Si<Length> a, Si<Length> c) => new(a, a, c, 0, 0, new Rational(-1, 2));

    /// <summary>A monoclinic cell with $\cos\beta$.</summary>
    public static CrystalLattice Monoclinic(Si<Length> a, Si<Length> b, Si<Length> c, Rational cosBeta) => new(a, b, c, 0, cosBeta, 0);

    /// <summary>A general cell.</summary>
    public static CrystalLattice Triclinic(Si<Length> a, Si<Length> b, Si<Length> c, Rational cosAlpha, Rational cosBeta, Rational cosGamma)
        => new(a, b, c, cosAlpha, cosBeta, cosGamma);

    private Rational SquaredVolume { get; }

    /// <summary>The volume of the cell in m³.</summary>
    public Expression Volume => Fn.Sqrt(Expression.Constant(SquaredVolume)).Simplify();

    /// <summary>The metric tensor in m².</summary>
    public Rational Metric(int row, int column) => _g[row, column];

    /// <summary>The metric of the reciprocal lattice, $g^{-1}$, in m⁻² (without the factor $2\pi$).</summary>
    public Rational ReciprocalMetric(int row, int column) => _inverse[row, column];

    private static Rational Form(Rational[,] g, ReadOnlySpan<int> a, ReadOnlySpan<int> b)
    {
        var sum = Rational.Zero;
        for (var i = 0; i < 3; i++)
        {
            for (var j = 0; j < 3; j++)
            {
                sum += g[i, j] * a[i] * b[j];
            }
        }

        return sum;
    }

    internal Rational InverseSquaredSpacing(MillerIndex plane)
        => plane == default ? throw new ArgumentException("(0 0 0) is no plane.", nameof(plane))
            : Form(_inverse, [plane.H, plane.K, plane.L], [plane.H, plane.K, plane.L]);

    /// <summary>The distance of neighbouring planes $d = 1/\sqrt{h^T g^{-1} h}$.</summary>
    public SiResult<Length> PlaneSpacing(MillerIndex plane)
    {
        var d = Fn.Sqrt(Expression.Constant(InverseSquaredSpacing(plane).Reciprocal())).Simplify();
        Steps.Add($"spacing of {plane}: 1/d^2 = h^T G^-1 h", d, "reciprocal lattice");
        return new(d);
    }

    private static CrystalAngle AngleOf(Rational[,] g, ReadOnlySpan<int> a, ReadOnlySpan<int> b)
    {
        var norm = Form(g, a, a) * Form(g, b, b);
        if (norm.IsZero)
        {
            throw new ArgumentException("A zero index has no angle.", nameof(a));
        }

        var product = Form(g, a, b);
        var cos = product * product == norm ? Expression.Constant(product.IsNegative ? -1 : 1)
            : (Expression.Constant(product) / Fn.Sqrt(Expression.Constant(norm))).Simplify();
        return new(cos, new(Fn.Acos(cos).Simplify()));
    }

    /// <summary>The angle between the normals of two planes.</summary>
    public CrystalAngle AngleBetween(MillerIndex first, MillerIndex second)
        => AngleOf(_inverse, [first.H, first.K, first.L], [second.H, second.K, second.L]);

    /// <summary>The angle between two directions.</summary>
    public CrystalAngle AngleBetween(DirectionIndex first, DirectionIndex second)
        => AngleOf(_g, [first.U, first.V, first.W], [second.U, second.V, second.W]);

    /// <summary>The direction that lies in both planes, with coprime indices.</summary>
    /// <exception cref="ArgumentException">The planes are parallel.</exception>
    public static DirectionIndex ZoneAxis(MillerIndex first, MillerIndex second)
    {
        var u = checked(first.K * second.L - first.L * second.K);
        var v = checked(first.L * second.H - first.H * second.L);
        var w = checked(first.H * second.K - first.K * second.H);
        var g = (int)BigInteger.GreatestCommonDivisor(BigInteger.GreatestCommonDivisor(u, v), w);
        return g == 0 ? throw new ArgumentException("Parallel planes have no zone axis.", nameof(second)) : new(u / g, v / g, w / g);
    }

    /// <inheritdoc />
    public override string ToString() => $"lattice with metric [{_g[0, 0]}, {_g[0, 1]}, {_g[0, 2]}; {_g[1, 0]}, {_g[1, 1]}, {_g[1, 2]}; {_g[2, 0]}, {_g[2, 1]}, {_g[2, 2]}] m^2";
}

/// <summary>A kind of atom with its scattering factor, taken as a constant. No factors are shipped.</summary>
public sealed class Scatterer
{
    private Scatterer(Rational factor, string name) => (Factor, Name) = (factor, name);

    /// <summary>The scattering factor.</summary>
    public Rational Factor { get; }

    /// <summary>A label.</summary>
    public string Name { get; }

    /// <summary>A scatterer with a factor.</summary>
    [CapturesName]
    public static Scatterer Of(Rational factor, string? name = null) => new(factor, name ?? "atom");

    /// <summary>An atom of this kind at fractional coordinates.</summary>
    public BasisAtom At(Rational x, Rational y, Rational z) => new(this, x, y, z);

    /// <inheritdoc />
    public override string ToString() => $"{Name} (factor {Factor})";
}

/// <summary>An atom of the basis at fractional coordinates of the cell.</summary>
public sealed record BasisAtom(Scatterer Kind, Rational X, Rational Y, Rational Z);

/// <summary>Whether a reflection appears.</summary>
public enum ReflectionStatus
{
    /// <summary>The wavelength is too long for this spacing ($\sin\theta > 1$).</summary>
    OutOfRange,

    /// <summary>The structure factor is zero.</summary>
    Extinct,

    /// <summary>The reflection appears.</summary>
    Allowed,
}

/// <summary>Bragg's law for one plane family.</summary>
/// <param name="Status">Whether the reflection appears.</param>
/// <param name="SineTheta">$n\lambda/(2d)$.</param>
/// <param name="TwoTheta">The deflection $2\theta$, <c>null</c> if out of range.</param>
/// <param name="StructureFactor">$F_{hkl}$ of order $n$, exact.</param>
public sealed record BraggReflection(ReflectionStatus Status, Expression SineTheta, SiResult<Angle>? TwoTheta, CyclotomicNumber StructureFactor)
{
    /// <inheritdoc />
    public override string ToString() => $"{Status}: sin theta = {SineTheta}" + (TwoTheta is null ? "" : $", 2 theta = {TwoTheta}") + $", F = {StructureFactor}";
}

/// <summary>A line of a powder pattern.</summary>
/// <param name="Plane">One of the planes of the line.</param>
/// <param name="TwoThetaDegrees">$2\theta$ in degrees, rounded.</param>
/// <param name="SquaredFactor">$|F|^2$, exact.</param>
/// <param name="Multiplicity">How many index triples give this spacing and this $|F|^2$.</param>
public sealed record DiffractionLine(MillerIndex Plane, Rational TwoThetaDegrees, CyclotomicNumber SquaredFactor, int Multiplicity);

/// <summary>A lattice with a basis.</summary>
public sealed class Crystal
{
    /// <summary>A crystal; the denominators of the coordinates have a common multiple of at most 720.</summary>
    public Crystal(CrystalLattice lattice, params ReadOnlySpan<BasisAtom> basis)
    {
        ArgumentNullException.ThrowIfNull(lattice);
        if (basis.IsEmpty)
        {
            throw new ArgumentException("A crystal needs at least one atom.", nameof(basis));
        }

        Lattice = lattice;
        Basis = [.. basis];
        var n = BigInteger.One;
        foreach (var atom in Basis)
        {
            ArgumentNullException.ThrowIfNull(atom, nameof(basis));
            ArgumentNullException.ThrowIfNull(atom.Kind, nameof(basis));
            foreach (var x in new[] { atom.X, atom.Y, atom.Z })
            {
                n = n / BigInteger.GreatestCommonDivisor(n, x.Denominator) * x.Denominator;
                if (n > 720)
                {
                    throw new ArgumentException("The common denominator of the coordinates is above 720.", nameof(basis));
                }
            }
        }

        _period = (int)n;
    }

    private readonly int _period;

    /// <summary>The lattice.</summary>
    public CrystalLattice Lattice { get; }

    /// <summary>The atoms of the cell.</summary>
    public ImmutableArray<BasisAtom> Basis { get; }

    /// <summary>$F_{hkl} = \sum_j f_j\,e^{2\pi i(hx_j+ky_j+lz_j)}$, exact.</summary>
    public CyclotomicNumber StructureFactor(MillerIndex plane)
    {
        var weights = new Rational[_period];
        Array.Fill(weights, Rational.Zero);
        foreach (var atom in Basis)
        {
            var phase = (plane.H * atom.X + plane.K * atom.Y + plane.L * atom.Z) * _period;
            var k = (int)(((phase.Numerator % _period) + _period) % _period);
            weights[k] += atom.Kind.Factor;
        }

        return CyclotomicNumber.SumOfRootsOfUnity(weights);
    }

    /// <summary>The reflection of a plane family; a plain wavelength means metres.</summary>
    public BraggReflection Bragg(MillerIndex plane, Si<Length> wavelength, int order = 1)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(order);
        var lambda = Wavelength(wavelength);
        var square = Lattice.InverseSquaredSpacing(plane) * lambda * lambda * order * order / 4;
        var sine = Fn.Sqrt(Expression.Constant(square)).Simplify();
        var factor = StructureFactor(new(checked(order * plane.H), checked(order * plane.K), checked(order * plane.L)));
        if (square > Rational.One)
        {
            return new(ReflectionStatus.OutOfRange, sine, null, factor);
        }

        var angle = new SiResult<Angle>((2 * Fn.Asin(sine)).Simplify());
        Steps.Add($"Bragg: sin(theta) = n lambda/(2 d) for {plane}", sine, "Bragg's law");
        return new(factor.IsZero ? ReflectionStatus.Extinct : ReflectionStatus.Allowed, sine, angle, factor);
    }

    private static Rational Wavelength(Si<Length> wavelength)
        => wavelength.ValueOrNull?.Simplify() is ConstantExpression { Value: var v } && v > Rational.Zero
            ? v : throw new ArgumentException("The wavelength must be a positive number.", nameof(wavelength));

    /// <summary>The allowed lines with $|h|,|k|,|l|\le$ <paramref name="maximumIndex"/>, by angle.</summary>
    public ImmutableArray<DiffractionLine> PowderPattern(Si<Length> wavelength, int maximumIndex = 4)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maximumIndex);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(maximumIndex, 12);
        var lambda = Wavelength(wavelength);
        var lines = new Dictionary<(Rational Square, CyclotomicNumber Factor), (MillerIndex Plane, int Count)>();
        for (var h = maximumIndex; h >= -maximumIndex; h--)
        {
            for (var k = maximumIndex; k >= -maximumIndex; k--)
            {
                for (var l = maximumIndex; l >= -maximumIndex; l--)
                {
                    var plane = new MillerIndex(h, k, l);
                    if (plane == default || Lattice.InverseSquaredSpacing(plane) * lambda * lambda > 4)
                    {
                        continue;
                    }

                    var factor = StructureFactor(plane);
                    if (factor.IsZero)
                    {
                        continue;
                    }

                    var key = (Lattice.InverseSquaredSpacing(plane), factor.AbsSquared);
                    var line = lines.TryGetValue(key, out var found) ? found : (Plane: plane, Count: 0);
                    lines[key] = (line.Plane, line.Count + 1);
                }
            }
        }

        return [.. lines.OrderBy(l => l.Key.Square).Select(l =>
        {
            var sine = Math.Min(1, Math.Sqrt((l.Key.Square * lambda * lambda / 4).ToDouble()));
            var degrees = Rational.FromDecimal((decimal)Math.Round(2 * Math.Asin(sine) * 180 / Math.PI, 6));
            return new DiffractionLine(l.Value.Plane, degrees, l.Key.Factor, l.Value.Count);
        })];
    }

    /// <summary>
    /// The powder lines as SVG: height proportional to $|F|^2$ times multiplicity. Geometric factors (Lorentz, polarisation,
    /// temperature) are not applied.
    /// </summary>
    public string DiffractionSvg(Si<Length> wavelength, int maximumIndex = 4)
    {
        var lines = PowderPattern(wavelength, maximumIndex)
            .Select(l => (X: l.TwoThetaDegrees.ToDouble(), Y: l.SquaredFactor.ToComplex().Real * l.Multiplicity, l.Plane)).ToList();
        var top = lines.Count == 0 ? 1 : lines.Max(l => l.Y);
        var svg = new SvgCanvas(0, 180, 0, top * 1.25, 640, 320);
        svg.XAxis(0, 0, 180, "2\u03b8 in degrees", 9);

        // a label that would run into the one before it goes a line higher
        var (previousX, previousY, raised) = (double.NegativeInfinity, 0.0, 0.0);
        foreach (var line in lines)
        {
            svg.Line(line.X, 0, line.X, line.Y, "#1f77b4");
            var x = svg.PixelX(line.X);
            var height = line.Y / (top * 1.25) * 240;
            var label = line.Plane.ToString();
            raised = x - previousX < label.Length * 6 && Math.Abs(height - previousY) < 13 ? raised + 13 : 0;
            (previousX, previousY) = (x, height + raised);
            svg.Text(line.X, line.Y, label, anchor: "middle", dy: -raised);
        }

        return svg.ToString();
    }

    /// <inheritdoc />
    public override string ToString() => $"crystal with {Basis.Length} atoms per cell; {Lattice}";
}
