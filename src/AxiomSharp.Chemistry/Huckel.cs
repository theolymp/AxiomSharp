using System.Numerics;
using AxiomSharp.Core.Solving;
using AxiomSharp.Physics;

namespace AxiomSharp.Chemistry;

/// <summary>Whether the $4n+2$ rule speaks about a molecule and what it says.</summary>
public enum HuckelRule
{
    /// <summary>The $\pi$ system is not a single ring, or has an odd number of electrons or $4n+1$, $4n+3$ of them.</summary>
    NotApplicable,

    /// <summary>A ring with $4n+2$ electrons.</summary>
    Aromatic,

    /// <summary>A ring with $4n$ electrons.</summary>
    Antiaromatic,
}

/// <summary>
/// An atom of a $\pi$ system: its Coulomb integral is $\alpha + h\beta$ and it gives a number of electrons. Identity is the
/// object. Values of $h$ and $k$ for hetero atoms are the caller's.
/// </summary>
public sealed class PiAtom
{
    private PiAtom(Rational h, int electrons, string name) => (H, Electrons, Name) = (h, electrons, name);

    /// <summary>The shift $h$ of the Coulomb integral in units of $\beta$.</summary>
    public Rational H { get; }

    /// <summary>Electrons given to the $\pi$ system (0, 1 or 2).</summary>
    public int Electrons { get; }

    /// <summary>A label.</summary>
    public string Name { get; }

    /// <summary>A carbon atom: $h=0$, one electron.</summary>
    [CapturesName]
    public static PiAtom Carbon(string? name = null) => new(Rational.Zero, 1, name ?? "C");

    /// <summary>A hetero atom with its shift and electrons.</summary>
    [CapturesName]
    public static PiAtom Hetero(Rational h, int electrons, string? name = null)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(electrons);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(electrons, 2);
        return new(h, electrons, name ?? "X");
    }

    /// <summary>A bond with resonance integral $k\beta$.</summary>
    public PiBond Bond(PiAtom other, Rational k) => new(this, other, k);

    /// <summary>A bond with $k=1$.</summary>
    public static PiBond operator -(PiAtom first, PiAtom second) => new(first, second, Rational.One);

    /// <inheritdoc/>
    public override string ToString() => Name;
}

/// <summary>A bond between two atoms of a $\pi$ system.</summary>
public sealed record PiBond(PiAtom First, PiAtom Second, Rational K);

/// <summary>A molecular orbital level $E = \alpha + x\beta$ (with $\beta&lt;0$ a larger $x$ is lower in energy).</summary>
/// <param name="X">The number $x$; if not exact, the centre of an interval.</param>
/// <param name="ErrorBound">Zero for an exact level, else the certified half width.</param>
/// <param name="Degeneracy">How many orbitals share the level.</param>
/// <param name="Electrons">How many electrons occupy it.</param>
/// <param name="Unpaired">Unpaired electrons by Hund's rule.</param>
public sealed record OrbitalLevel(Expression X, Rational ErrorBound, int Degeneracy, int Electrons, int Unpaired)
{
    /// <summary>Whether <see cref="X"/> is the exact value.</summary>
    public bool IsExact => ErrorBound.IsZero;

    /// <summary>The energy $\alpha + x\beta$.</summary>
    public Expression Energy => (Expression.Variable("alpha") + X * Expression.Variable("beta")).Simplify();
}

/// <summary>A value of a Hückel calculation: exact, or rounded from high-precision level values.</summary>
/// <param name="Value">The value.</param>
/// <param name="IsExact">Whether the value is exact.</param>
/// <param name="ErrorBound">Zero for an exact value, a certified bound for a rounded energy, <c>null</c> if no bound is proved.</param>
public sealed record HuckelValue(Expression Value, bool IsExact, Rational? ErrorBound)
{
    /// <inheritdoc />
    public override string ToString() => IsExact ? $"{Value}" : ErrorBound is null ? $"{Value} (rounded)" : $"{Value} (rounded, certified error bound)";
}

/// <summary>A molecule as the graph of its $\pi$ system.</summary>
public sealed class PiSystem
{
    /// <summary>The largest number of atoms.</summary>
    public const int MaximumAtoms = 40;

    /// <summary>A system from its bonds.</summary>
    /// <exception cref="ArgumentException">No bond, a bond of an atom to itself, a bond given twice or too many atoms.</exception>
    public PiSystem(params ReadOnlySpan<PiBond> bonds)
    {
        Bonds = [.. bonds];
        if (Bonds.IsEmpty)
        {
            throw new ArgumentException("A system needs at least one bond.", nameof(bonds));
        }

        var seen = new HashSet<(PiAtom, PiAtom)>();
        var atoms = new List<PiAtom>();
        foreach (var bond in Bonds)
        {
            ArgumentNullException.ThrowIfNull(bond, nameof(bonds));
            ArgumentNullException.ThrowIfNull(bond.First, nameof(bonds));
            ArgumentNullException.ThrowIfNull(bond.Second, nameof(bonds));
            if (bond.First == bond.Second)
            {
                throw new ArgumentException($"{bond.First} is bonded to itself.", nameof(bonds));
            }

            if (!seen.Add((bond.First, bond.Second)) || seen.Contains((bond.Second, bond.First)))
            {
                throw new ArgumentException($"The bond {bond.First}-{bond.Second} is given twice.", nameof(bonds));
            }

            foreach (var atom in new[] { bond.First, bond.Second })
            {
                if (!atoms.Contains(atom))
                {
                    atoms.Add(atom);
                }
            }
        }

        if (atoms.Count > MaximumAtoms)
        {
            throw new ArgumentException($"More than {MaximumAtoms} atoms.", nameof(bonds));
        }

        Atoms = [.. atoms];
    }

    /// <summary>The atoms in the order of their first appearance.</summary>
    public ImmutableArray<PiAtom> Atoms { get; }

    /// <summary>The bonds.</summary>
    public ImmutableArray<PiBond> Bonds { get; }

    /// <summary>A chain of carbon atoms.</summary>
    public static PiSystem Chain(int atoms)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(atoms, 2);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(atoms, MaximumAtoms);
        var c = Enumerable.Range(1, atoms).Select(i => PiAtom.Carbon($"C{i}")).ToArray();
        return new(Enumerable.Range(0, atoms - 1).Select(i => c[i] - c[i + 1]).ToArray());
    }

    /// <summary>A ring of carbon atoms.</summary>
    public static PiSystem Ring(int atoms)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(atoms, 3);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(atoms, MaximumAtoms);
        var c = Enumerable.Range(1, atoms).Select(i => PiAtom.Carbon($"C{i}")).ToArray();
        return new(Enumerable.Range(0, atoms).Select(i => c[i] - c[(i + 1) % atoms]).ToArray());
    }

    /// <summary>Solves the system with the given charge (positive: electrons removed).</summary>
    public HuckelSolution Solve(int charge = 0)
    {
        var electrons = Atoms.Sum(a => a.Electrons) - charge;
        if (electrons < 0 || electrons > 2 * Atoms.Length)
        {
            throw new ArgumentOutOfRangeException(nameof(charge), $"{electrons} electrons do not fit into {Atoms.Length} orbitals.");
        }

        return new HuckelSolution(this, charge, electrons);
    }

    internal Rational[,] Matrix()
    {
        var n = Atoms.Length;
        var h = new Rational[n, n];
        for (var i = 0; i < n; i++)
        {
            for (var j = 0; j < n; j++)
            {
                h[i, j] = i == j ? Atoms[i].H : Rational.Zero;
            }
        }

        foreach (var bond in Bonds)
        {
            var (i, j) = (Atoms.IndexOf(bond.First), Atoms.IndexOf(bond.Second));
            h[i, j] = h[j, i] = bond.K;
        }

        return h;
    }

    /// <inheritdoc />
    public override string ToString() => $"pi system of {Bonds.SelectMany(b => new[] { b.First, b.Second }).Distinct().Count()} atoms and {Bonds.Length} bonds";
}

/// <summary>Levels, occupation, densities and bond orders of a $\pi$ system.</summary>
public sealed class HuckelSolution
{
    private readonly ImmutableArray<PolynomialRoot> _roots;
    private readonly Rational[,] _h;
    private Expression[,]? _density;
    private bool _densityExact;

    internal HuckelSolution(PiSystem system, int charge, int electrons)
    {
        (System, Charge, Electrons) = (system, charge, electrons);
        _h = system.Matrix();
        _roots = [.. HuckelRoots.Solve(_h, CharacteristicPolynomial(_h)).OrderByDescending(r => r.Real)];
        var left = electrons;
        var levels = ImmutableArray.CreateBuilder<OrbitalLevel>(_roots.Length);
        foreach (var root in _roots)
        {
            var g = root.Multiplicity;
            var n = Math.Min(left, 2 * g);
            left -= n;
            var x = root.Exact is { } exact ? exact.ToExpression() : Expression.Constant(root.Real);
            levels.Add(new(x, root.Exact is null ? root.ErrorBound : Rational.Zero, g, n, Math.Min(n, 2 * g - n)));
        }

        Levels = levels.MoveToImmutable();
        Steps.Add("Hueckel: the levels are the roots of det(H - x I), filled from the largest x", Levels[0].X, "molecular orbitals");
    }

    /// <summary>The molecule.</summary>
    public PiSystem System { get; }

    /// <summary>The charge.</summary>
    public int Charge { get; }

    /// <summary>Number of $\pi$ electrons.</summary>
    public int Electrons { get; }

    /// <summary>The levels, lowest energy (largest $x$) first.</summary>
    public ImmutableArray<OrbitalLevel> Levels { get; }

    /// <summary>Unpaired electrons.</summary>
    public int Unpaired => Levels.Sum(l => l.Unpaired);

    /// <summary>The highest occupied level, or <c>null</c>.</summary>
    public OrbitalLevel? Homo => Levels.LastOrDefault(l => l.Electrons > 0);

    /// <summary>The lowest empty level, or <c>null</c>.</summary>
    public OrbitalLevel? Lumo => Levels.FirstOrDefault(l => l.Electrons == 0);

    /// <summary>The sum $X$ of the occupied $x$: the $\pi$ energy is $n\alpha + X\beta$.</summary>
    public HuckelValue TotalX => new(Levels.Aggregate((Expression)0, (s, l) => s + l.Electrons * l.X).Simplify(),
        Levels.All(l => l.Electrons == 0 || l.IsExact),
        Levels.Aggregate(Rational.Zero, (s, l) => s + new Rational(l.Electrons) * l.ErrorBound));

    /// <summary>The $\pi$ energy $n\alpha + X\beta$.</summary>
    public Expression Energy => (Electrons * Expression.Variable("alpha") + TotalX.Value * Expression.Variable("beta")).Simplify();

    /// <summary>
    /// The delocalisation energy in units of $\beta$: $X$ minus the value $n$ of localised double bonds; <c>null</c> unless the
    /// molecule is a neutral hydrocarbon with all $k=1$ that has a structure with alternating double bonds on every atom.
    /// </summary>
    public HuckelValue? DelocalisationX
    {
        get
        {
            if (Charge != 0 || System.Atoms.Any(a => !a.H.IsZero || a.Electrons != 1) || System.Bonds.Any(b => b.K != Rational.One)
                || !Matched(0, []))
            {
                return null;
            }

            var total = TotalX;
            return total with { Value = (total.Value - Electrons).Simplify() };
        }
    }

    /// <summary>The $4n+2$ rule for a single ring.</summary>
    public HuckelRule Rule
    {
        get
        {
            var n = System.Atoms.Length;
            if (System.Bonds.Length != n || System.Atoms.Any(a => System.Bonds.Count(b => b.First == a || b.Second == a) != 2) || !Connected())
            {
                return HuckelRule.NotApplicable;
            }

            return (Electrons % 4) switch
            {
                2 => HuckelRule.Aromatic,
                0 when Electrons > 0 => HuckelRule.Antiaromatic,
                _ => HuckelRule.NotApplicable,
            };
        }
    }

    /// <summary>The net charge on an atom: its electrons minus its electron density.</summary>
    public HuckelValue AtomCharge(PiAtom atom)
    {
        var i = Index(atom);
        var density = Density();
        return new((atom.Electrons - density[i, i]).Simplify(), _densityExact, _densityExact ? Rational.Zero : null);
    }

    /// <summary>The $\pi$ bond order of two bonded atoms.</summary>
    public HuckelValue BondOrder(PiAtom first, PiAtom second)
    {
        var (i, j) = (Index(first), Index(second));
        if (i == j || _h[i, j].IsZero && !System.Bonds.Any(b => (b.First == first && b.Second == second) || (b.First == second && b.Second == first)))
        {
            throw new ArgumentException($"{first} and {second} are not bonded.");
        }

        var density = Density();
        return new(density[i, j], _densityExact, _densityExact ? Rational.Zero : null);
    }

    /// <summary>The level scheme as SVG.</summary>
    public string ToSvg()
    {
        var x = Levels.Select(l => SvgCanvas.Number(l.X)).ToArray();
        var (top, bottom) = (x.Max() + 0.3, x.Min() - 0.3);
        // energy upwards: beta is negative, so plot -x
        var svg = new SvgCanvas(0, 10, -top, -bottom, 360, 400);
        svg.Line(0, 0, 10, 0, "#999", dashed: true);
        svg.Text(10, 0, "alpha", "#999", "end");
        for (var k = 0; k < Levels.Length; k++)
        {
            var level = Levels[k];
            var width = 10.0 / (level.Degeneracy + 1);
            for (var o = 0; o < level.Degeneracy; o++)
            {
                var centre = width * (o + 1);
                svg.Line(centre - 0.35 * width, -x[k], centre + 0.35 * width, -x[k]);
                var here = level.Electrons / level.Degeneracy + (o < level.Electrons % level.Degeneracy ? 1 : 0);
                if (level.Electrons > level.Degeneracy)
                {
                    here = o < level.Electrons - level.Degeneracy ? 2 : 1;
                }

                for (var e = 0; e < here; e++)
                {
                    svg.Circle(centre + (here == 2 ? (e - 0.5) * 0.3 : 0), -x[k], 3, "#d62728", pixels: true, filled: true);
                }
            }

            svg.Text(0, -x[k], x[k].ToString("0.###", global::System.Globalization.CultureInfo.InvariantCulture));
        }

        return svg.ToString();
    }

    private int Index(PiAtom atom)
    {
        var i = System.Atoms.IndexOf(atom ?? throw new ArgumentNullException(nameof(atom)));
        return i >= 0 ? i : throw new ArgumentException($"{atom} is not part of this system.", nameof(atom));
    }

    private bool Connected()
    {
        var reached = new HashSet<PiAtom> { System.Atoms[0] };
        var grew = true;
        while (grew)
        {
            grew = false;
            foreach (var bond in System.Bonds)
            {
                if (reached.Contains(bond.First) != reached.Contains(bond.Second))
                {
                    reached.Add(bond.First);
                    reached.Add(bond.Second);
                    grew = true;
                }
            }
        }

        return reached.Count == System.Atoms.Length;
    }

    private bool Matched(long used, HashSet<long> failed)
    {
        var n = System.Atoms.Length;
        var first = BitOperations.TrailingZeroCount(~used);
        if (first >= n)
        {
            return true;
        }

        if (failed.Contains(used))
        {
            return false;
        }

        var atom = System.Atoms[first];
        foreach (var bond in System.Bonds.Where(b => b.First == atom || b.Second == atom))
        {
            var other = System.Atoms.IndexOf(bond.First == atom ? bond.Second : bond.First);
            if ((used & (1L << other)) == 0 && Matched(used | (1L << first) | (1L << other), failed))
            {
                return true;
            }
        }

        failed.Add(used);
        return false;
    }

    // Faddeev-LeVerrier: coefficients of det(x I - H), constant term first
    private static Rational[] CharacteristicPolynomial(Rational[,] h)
    {
        var n = h.GetLength(0);
        var c = new Rational[n + 1];
        c[n] = Rational.One;
        var m = new Rational[n, n];
        for (var i = 0; i < n; i++)
        {
            for (var j = 0; j < n; j++)
            {
                m[i, j] = Rational.Zero;
            }
        }

        for (var k = 1; k <= n; k++)
        {
            for (var i = 0; i < n; i++)
            {
                m[i, i] += c[n - k + 1];
            }

            var product = new Rational[n, n];
            var trace = Rational.Zero;
            for (var i = 0; i < n; i++)
            {
                for (var j = 0; j < n; j++)
                {
                    var sum = Rational.Zero;
                    for (var l = 0; l < n; l++)
                    {
                        if (!h[i, l].IsZero)
                        {
                            sum += h[i, l] * m[l, j];
                        }
                    }

                    product[i, j] = sum;
                }

                trace += product[i, i];
            }

            m = product;
            c[n - k] = -trace / new Rational(k);
        }

        return c;
    }

    private Expression[,] Density()
    {
        if (_density is not null)
        {
            return _density;
        }

        // exact if every level is an algebraic number of one common square root
        var radicands = _roots.Where(r => r.Exact is { IsRational: false }).Select(r => r.Exact!.Value.D).Distinct().Count();
        _densityExact = _roots.All(r => r.Exact is not null) && radicands <= 1;
        var n = System.Atoms.Length;
        var result = new Expression[n, n];
        if (_densityExact)
        {
            var values = _roots.Select(r => r.Exact!.Value).ToArray();
            var sum = Density(values, AlgebraicNumber.Of(Rational.Zero), r => AlgebraicNumber.Of(r), (a, b) => a + b, (a, b) => a - b, (a, b) => a * b, (a, b) => a / b);
            for (var i = 0; i < n * n; i++)
            {
                result[i / n, i % n] = sum[i / n, i % n].ToExpression();
            }
        }
        else
        {
            var weights = Levels.Select(l => new Rational(l.Electrons, l.Degeneracy)).ToArray();
            var sum = HuckelRoots.Interpolated(_h, _roots, weights);
            for (var i = 0; i < n * n; i++)
            {
                result[i / n, i % n] = Expression.Constant(sum[i / n, i % n]);
            }
        }

        return _density = result;
    }

    // sum over the occupied levels of (electrons per orbital) times the Lagrange projector onto the eigenspace
    private T[,] Density<T>(T[] values, T zero, Func<Rational, T> of, Func<T, T, T> add, Func<T, T, T> subtract, Func<T, T, T> multiply, Func<T, T, T> divide)
    {
        var n = System.Atoms.Length;
        var total = new T[n, n];
        for (var i = 0; i < n * n; i++)
        {
            total[i / n, i % n] = zero;
        }

        for (var k = 0; k < values.Length; k++)
        {
            if (Levels[k].Electrons == 0)
            {
                continue;
            }

            var projector = new T[n, n];
            for (var i = 0; i < n * n; i++)
            {
                projector[i / n, i % n] = of(i / n == i % n ? Rational.One : Rational.Zero);
            }

            var denominator = of(Rational.One);
            for (var o = 0; o < values.Length; o++)
            {
                if (o == k)
                {
                    continue;
                }

                denominator = multiply(denominator, subtract(values[k], values[o]));
                var next = new T[n, n];
                for (var i = 0; i < n; i++)
                {
                    for (var j = 0; j < n; j++)
                    {
                        var sum = subtract(zero, multiply(values[o], projector[i, j]));
                        for (var l = 0; l < n; l++)
                        {
                            if (!_h[i, l].IsZero)
                            {
                                sum = add(sum, multiply(of(_h[i, l]), projector[l, j]));
                            }
                        }

                        next[i, j] = sum;
                    }
                }

                projector = next;
            }

            var factor = divide(of(new Rational(Levels[k].Electrons, Levels[k].Degeneracy)), denominator);
            for (var i = 0; i < n * n; i++)
            {
                total[i / n, i % n] = add(total[i / n, i % n], multiply(factor, projector[i / n, i % n]));
            }
        }

        return total;
    }

    /// <inheritdoc />
    public override string ToString() => $"charge {Charge}, {Electrons} electrons; x = {string.Join(", ", Levels.Select(l => l.Degeneracy == 1 ? $"{l.X}" : $"{l.X} ({l.Degeneracy} times)"))}";
}
