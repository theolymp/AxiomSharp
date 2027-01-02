using AxiomSharp.Core.Solving;

namespace AxiomSharp.Chemistry;

/// <summary>The kind of a symmetry operation.</summary>
public enum SymmetryKind
{
    /// <summary>The identity $E$.</summary>
    Identity,

    /// <summary>A rotation $C_n$.</summary>
    Rotation,

    /// <summary>The inversion $i$.</summary>
    Inversion,

    /// <summary>A mirror plane $\sigma$.</summary>
    Reflection,

    /// <summary>A rotation followed by a mirror perpendicular to its axis, $S_n$.</summary>
    Rotoreflection,
}

/// <summary>An orthogonal $3\times3$ matrix with exact entries in $\mathbb{Q}(\sqrt d)$.</summary>
public sealed class SymmetryOperation : IEquatable<SymmetryOperation>
{
    private readonly ImmutableArray<AlgebraicNumber> _m;

    private SymmetryOperation(ImmutableArray<AlgebraicNumber> entries) => _m = entries;

    /// <summary>The entry in row and column.</summary>
    public AlgebraicNumber this[int row, int column]
        => (uint)row < 3 && (uint)column < 3 ? _m[3 * row + column] : throw new ArgumentOutOfRangeException(nameof(row));

    private static SymmetryOperation Build(Func<int, int, AlgebraicNumber> entry)
        => new([.. Enumerable.Range(0, 9).Select(k => entry(k / 3, k % 3))]);

    /// <summary>$E$.</summary>
    public static SymmetryOperation Identity { get; } = Build((i, j) => i == j ? 1 : 0);

    /// <summary>$i$.</summary>
    public static SymmetryOperation Inversion { get; } = Build((i, j) => i == j ? -1 : 0);

    /// <summary>An operation from nine entries row by row.</summary>
    /// <exception cref="ArgumentException">The matrix is not real and orthogonal.</exception>
    public static SymmetryOperation FromRows(params ReadOnlySpan<AlgebraicNumber> entries)
    {
        if (entries.Length != 9)
        {
            throw new ArgumentException("A matrix has nine entries.", nameof(entries));
        }

        var m = new SymmetryOperation([.. entries]);
        return m._m.All(e => e.IsReal) && (m.Transpose() * m).Equals(Identity)
            ? m : throw new ArgumentException("The matrix is not real and orthogonal.", nameof(entries));
    }

    /// <summary>The mirror through the origin with the normal $(x,y,z)$.</summary>
    public static SymmetryOperation Reflection(Rational x, Rational y, Rational z)
    {
        var (n, square) = Axis(x, y, z);
        return Build((i, j) => (i == j ? Rational.One : Rational.Zero) - 2 * n[i] * n[j] / square);
    }

    /// <summary>The rotation by $360^\circ\cdot k/n$ about the axis $(x,y,z)$ for $n\in\{1,2,3,4,6\}$.</summary>
    /// <exception cref="ArgumentOutOfRangeException">Another $n$; use <see cref="FromRows"/> for those.</exception>
    public static SymmetryOperation Rotation(Rational x, Rational y, Rational z, int order, int times = 1)
    {
        var (n, square) = Axis(x, y, z);
        var (cos, sinSquared) = order switch
        {
            1 => (Rational.One, Rational.Zero),
            2 => (-Rational.One, Rational.Zero),
            3 => (new Rational(-1, 2), new Rational(3, 4)),
            4 => (Rational.Zero, Rational.One),
            6 => (new Rational(1, 2), new Rational(3, 4)),
            _ => throw new ArgumentOutOfRangeException(nameof(order), $"An axis of order {order} is not built in (1, 2, 3, 4, 6)."),
        };

        // sin(theta)/|axis| = sqrt(sin^2/|axis|^2) = k sqrt(d)
        AlgebraicNumber sine = 0;
        if (!sinSquared.IsZero)
        {
            var (k, d) = PolynomialRoots.SqrtParts(sinSquared / square);
            sine = d == Rational.One ? AlgebraicNumber.Of(k) : AlgebraicNumber.Make(0, k, 0, 0, d);
        }

        var step = Build((i, j) =>
        {
            var cross = (i, j) switch { (0, 1) => -n[2], (0, 2) => n[1], (1, 0) => n[2], (1, 2) => -n[0], (2, 0) => -n[1], (2, 1) => n[0], _ => Rational.Zero };
            AlgebraicNumber rest = (i == j ? cos : Rational.Zero) + (Rational.One - cos) * n[i] * n[j] / square;
            return cross.IsZero ? rest : rest + sine * AlgebraicNumber.Of(cross);
        });
        var result = Identity;
        for (var t = ((times % order) + order) % order; t > 0; t--)
        {
            result *= step;
        }

        return result;
    }

    /// <summary>$S_n$: the rotation followed by the mirror perpendicular to the axis.</summary>
    public static SymmetryOperation ImproperRotation(Rational x, Rational y, Rational z, int order)
        => Reflection(x, y, z) * Rotation(x, y, z, order);

    private static (Rational[] N, Rational Square) Axis(Rational x, Rational y, Rational z)
    {
        var square = x * x + y * y + z * z;
        return square.IsZero ? throw new ArgumentException("The axis is the zero vector.", nameof(x)) : ([x, y, z], square);
    }

    private SymmetryOperation Transpose() => Build((i, j) => this[j, i]);

    /// <summary>First <paramref name="right"/>, then <paramref name="left"/>.</summary>
    public static SymmetryOperation operator *(SymmetryOperation left, SymmetryOperation right)
    {
        ArgumentNullException.ThrowIfNull(left);
        ArgumentNullException.ThrowIfNull(right);
        return Build((i, j) => left[i, 0] * right[0, j] + left[i, 1] * right[1, j] + left[i, 2] * right[2, j]);
    }

    /// <summary>The inverse, the transpose.</summary>
    public SymmetryOperation Inverse => Transpose();

    /// <summary>$+1$ for rotations, $-1$ for the rest.</summary>
    public int Determinant => (this[0, 0] * (this[1, 1] * this[2, 2] - this[1, 2] * this[2, 1])
        - this[0, 1] * (this[1, 0] * this[2, 2] - this[1, 2] * this[2, 0])
        + this[0, 2] * (this[1, 0] * this[2, 1] - this[1, 1] * this[2, 0])).RealSign;

    /// <summary>The smallest $k$ with $M^k = E$.</summary>
    /// <exception cref="InvalidOperationException">No such $k$ up to 120.</exception>
    public int Order
    {
        get
        {
            var power = this;
            for (var k = 1; k <= 120; k++)
            {
                if (power.Equals(Identity))
                {
                    return k;
                }

                power *= this;
            }

            throw new InvalidOperationException("The operation has no order up to 120.");
        }
    }

    /// <summary>The kind, from determinant and trace.</summary>
    public SymmetryKind Kind
    {
        get
        {
            if (Determinant > 0)
            {
                return Equals(Identity) ? SymmetryKind.Identity : SymmetryKind.Rotation;
            }

            return Equals(Inversion) ? SymmetryKind.Inversion
                : this[0, 0] + this[1, 1] + this[2, 2] == AlgebraicNumber.Of(Rational.One) ? SymmetryKind.Reflection : SymmetryKind.Rotoreflection;
        }
    }

    /// <inheritdoc/>
    public bool Equals(SymmetryOperation? other) => other is not null && _m.AsSpan().SequenceEqual(other._m.AsSpan());

    /// <inheritdoc/>
    public override bool Equals(object? obj) => Equals(obj as SymmetryOperation);

    /// <inheritdoc/>
    public override int GetHashCode() => _m.Aggregate(0, (h, e) => HashCode.Combine(h, e));

    /// <inheritdoc/>
    public override string ToString() => $"{Kind} of order {Order}";
}

/// <summary>A point of a finite set; only points with equal labels may be mapped onto each other.</summary>
public sealed record LabelledPoint(AlgebraicNumber X, AlgebraicNumber Y, AlgebraicNumber Z, object? Label = null);

/// <summary>A finite group of symmetry operations about the origin.</summary>
public sealed class PointGroup
{
    /// <summary>The largest order.</summary>
    public const int MaximumOrder = 240;

    private ImmutableArray<ImmutableArray<SymmetryOperation>> _classes;

    private PointGroup(ImmutableArray<SymmetryOperation> elements) => Elements = elements;

    /// <summary>The operations, the identity first.</summary>
    public ImmutableArray<SymmetryOperation> Elements { get; }

    /// <summary>The number of operations.</summary>
    public int Order => Elements.Length;

    /// <summary>The group generated by operations.</summary>
    /// <exception cref="InvalidOperationException">More than <see cref="MaximumOrder"/> operations.</exception>
    public static PointGroup Generate(params ReadOnlySpan<SymmetryOperation> generators)
    {
        var list = new List<SymmetryOperation> { SymmetryOperation.Identity };
        var seen = new HashSet<SymmetryOperation>(list);
        SymmetryOperation[] g = [.. generators];
        for (var k = 0; k < list.Count; k++)
        {
            foreach (var generator in g)
            {
                var next = generator * list[k];
                if (seen.Add(next))
                {
                    list.Add(next);
                    if (list.Count > MaximumOrder)
                    {
                        throw new InvalidOperationException($"The generators give more than {MaximumOrder} operations.");
                    }
                }
            }
        }

        return new([.. list]);
    }

    /// <summary>The conjugacy classes, the class of the identity first.</summary>
    public ImmutableArray<ImmutableArray<SymmetryOperation>> ConjugacyClasses
    {
        get
        {
            if (_classes.IsDefault)
            {
                var done = new HashSet<SymmetryOperation>();
                var classes = ImmutableArray.CreateBuilder<ImmutableArray<SymmetryOperation>>();
                foreach (var a in Elements)
                {
                    if (done.Contains(a))
                    {
                        continue;
                    }

                    var members = Elements.Select(g => g * a * g.Inverse).Distinct().ToImmutableArray();
                    done.UnionWith(members);
                    classes.Add(members);
                }

                _classes = classes.ToImmutable();
            }

            return _classes;
        }
    }

    /// <summary>All operations about the centroid that map the points onto points with the same label.</summary>
    /// <exception cref="ArgumentException">Two equal points, or all points on a line (the group is then infinite).</exception>
    public static PointGroup Of(params ReadOnlySpan<LabelledPoint> points)
    {
        if (points.IsEmpty)
        {
            throw new ArgumentException("There are no points.", nameof(points));
        }

        var given = points.ToArray();
        AlgebraicNumber count = given.Length;
        var centre = new[]
        {
            given.Aggregate((AlgebraicNumber)0, (s, p) => s + p.X) / count,
            given.Aggregate((AlgebraicNumber)0, (s, p) => s + p.Y) / count,
            given.Aggregate((AlgebraicNumber)0, (s, p) => s + p.Z) / count,
        };
        var set = given.Select(p => (V: new[] { p.X - centre[0], p.Y - centre[1], p.Z - centre[2] }, p.Label)).ToArray();

        static AlgebraicNumber Dot(AlgebraicNumber[] a, AlgebraicNumber[] b) => a[0] * b[0] + a[1] * b[1] + a[2] * b[2];
        static AlgebraicNumber[] Cross(AlgebraicNumber[] a, AlgebraicNumber[] b) =>
            [a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0]];
        static bool Zero(AlgebraicNumber[] v) => v.All(c => c.IsZero);
        int Find(AlgebraicNumber[] v) => Array.FindIndex(set, p => p.V[0] == v[0] && p.V[1] == v[1] && p.V[2] == v[2]);

        for (var i = 0; i < set.Length; i++)
        {
            if (Find(set[i].V) != i)
            {
                throw new ArgumentException("Two points coincide.", nameof(points));
            }
        }

        var first = Array.FindIndex(set, p => !Zero(p.V));
        var second = first < 0 ? -1 : Array.FindIndex(set, p => !Zero(Cross(set[first].V, p.V)));
        if (second < 0)
        {
            throw new ArgumentException("All points lie on a line: the symmetry group is infinite.", nameof(points));
        }

        var (a1, a2) = (set[first].V, set[second].V);
        var normal = Cross(a1, a2);
        var third = Array.FindIndex(set, p => !Dot(normal, p.V).IsZero);
        var a3 = third < 0 ? normal : set[third].V;
        var det = Dot(a1, Cross(a2, a3));
        // rows of the inverse of the matrix with columns a1, a2, a3
        var dual = new[] { Cross(a2, a3), Cross(a3, a1), Cross(a1, a2) };

        IEnumerable<AlgebraicNumber[]> Images(int index) => set.Where(p => Equals(p.Label, set[index].Label)
            && Dot(p.V, p.V) == Dot(set[index].V, set[index].V)).Select(p => p.V);

        var found = new List<SymmetryOperation>();
        var seen = new HashSet<SymmetryOperation>();
        foreach (var b1 in Images(first))
        {
            foreach (var b2 in Images(second).Where(v => Dot(v, b1) == Dot(a1, a2)))
            {
                IEnumerable<AlgebraicNumber[]> candidates = third >= 0
                    ? Images(third).Where(v => Dot(v, b1) == Dot(a3, a1) && Dot(v, b2) == Dot(a3, a2))
                    : [Cross(b1, b2), [.. Cross(b1, b2).Select(c => -c)]];
                foreach (var b3 in candidates)
                {
                    var image = new[] { b1, b2, b3 };
                    var entries = Enumerable.Range(0, 9).Select(k =>
                        (image[0][k / 3] * dual[0][k % 3] + image[1][k / 3] * dual[1][k % 3] + image[2][k / 3] * dual[2][k % 3]) / det).ToArray();
                    AlgebraicNumber[] Apply(AlgebraicNumber[] v) => [.. Enumerable.Range(0, 3).Select(r => entries[3 * r] * v[0] + entries[3 * r + 1] * v[1] + entries[3 * r + 2] * v[2])];
                    if (set.All(p => Find(Apply(p.V)) is var at and >= 0 && Equals(set[at].Label, p.Label)))
                    {
                        var operation = SymmetryOperation.FromRows(entries);
                        if (seen.Add(operation))
                        {
                            found.Add(operation);
                            if (found.Count > MaximumOrder)
                            {
                                throw new InvalidOperationException($"More than {MaximumOrder} operations.");
                            }
                        }
                    }
                }
            }
        }

        var identity = found.IndexOf(SymmetryOperation.Identity);
        (found[0], found[identity]) = (found[identity], found[0]);
        return new([.. found]);
    }

    /// <inheritdoc />
    public override string ToString() => $"group of order {Order}, {ConjugacyClasses.Length} classes: {string.Join(", ", ConjugacyClasses.Select(c => $"{c.Length} x {c[0]}"))}";
}
