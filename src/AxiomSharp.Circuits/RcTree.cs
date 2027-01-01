using AxiomSharp.Core.Expressions;
using AxiomSharp.Units.Quantities;
using System.Collections;
using System.Numerics;
using System.Runtime.CompilerServices;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Circuits;

/// <summary>A piece of a wire: a resistance from <see cref="Parent"/> to <see cref="Node"/> and a capacitance at the node.</summary>
/// <param name="Node">The new node.</param>
/// <param name="Parent">The node it hangs on.</param>
/// <param name="Resistance">The series resistance.</param>
/// <param name="Capacitance">The capacitance from the node to ground.</param>
public sealed record RcSection(string Node, string Parent, Expression Resistance, Expression Capacitance)
{
    /// <summary>A section between nodes: <c>new RcSection(a, vin, 1.Kiloohms(), 2.Picofarads())</c>.</summary>
    /// <param name="node">The new node.</param>
    /// <param name="parent">The node it hangs on; the ground node is not part of the wire.</param>
    /// <param name="resistance">A resistance; a plain number means ohms.</param>
    /// <param name="capacitance">A capacitance; a plain number means farads.</param>
    public RcSection(CircuitNode node, CircuitNode parent, Si<ElectricResistance> resistance, Si<Capacitance> capacitance)
        : this(Wire(node), Wire(parent), resistance.Value, capacitance.Value)
    {
    }

    private static string Wire(CircuitNode node) => node.IsGround
        ? throw new ArgumentException("The ground node is not a node of the wire: the capacitances already lead to it.", nameof(node))
        : node.Name;
}

/// <summary>
/// A tree of RC sections driven at its root, the model of an on-chip or board net:
/// <c>RcTree tree = [new("a", "in", R, C), new("b", "a", R, C)];</c>. The root is the parent that is no node; the parents are
/// given before their children.
/// </summary>
[CollectionBuilder(typeof(RcTree), nameof(Create))]
public sealed class RcTree : IEnumerable<RcSection>
{
    private const int MaxDigits = 100, MaxStiffness = 2000;

    private readonly ImmutableArray<RcSection> _sections;
    private readonly int[] _parents;    // -1: the root

    private RcTree(ImmutableArray<RcSection> sections)
    {
        if (sections.IsEmpty)
        {
            throw new ArgumentException("A tree needs at least one section.", nameof(sections));
        }

        var index = new Dictionary<string, int>(StringComparer.Ordinal);
        Root = sections[0].Parent;
        _parents = new int[sections.Length];
        for (int i = 0; i < sections.Length; i++)
        {
            var section = sections[i];
            _parents[i] = section.Parent == Root ? -1 : index.TryGetValue(section.Parent, out int p) ? p
                : throw new ArgumentException($"The parent {section.Parent} of {section.Node} is not defined before it.", nameof(sections));
            if (section.Node == Root || section.Node is "0" or "gnd" || !index.TryAdd(section.Node, i))
            {
                throw new ArgumentException($"{section.Node} cannot be a new node of the tree.", nameof(sections));
            }

            if (section.Resistance is ConstantExpression { Value: var r } && r <= Rational.Zero
                || section.Capacitance is ConstantExpression { Value: var c } && c.IsNegative)
            {
                throw new ArgumentException($"Resistances are positive and capacitances not negative ({section.Node}).", nameof(sections));
            }
        }

        _sections = sections;
    }

    /// <summary>The driving point.</summary>
    public string Root { get; }

    /// <summary>The tree with the given sections (used by collection expressions).</summary>
    public static RcTree Create(ReadOnlySpan<RcSection> sections) => new(sections.ToImmutableArray());

    /// <summary>The tree with one more section.</summary>
    public static RcTree operator +(RcTree tree, RcSection section)
    {
        ArgumentNullException.ThrowIfNull(tree);
        return new(tree._sections.Add(section));
    }

    private int Index(string node)
    {
        int i = _sections.Select(s => s.Node).ToList().IndexOf(node);
        return i >= 0 ? i : throw new ArgumentException($"There is no node {node}.", nameof(node));
    }

    private HashSet<int> PathTo(int node)
    {
        var path = new HashSet<int>();
        for (int i = node; i >= 0; i = _parents[i])
        {
            path.Add(i);
        }

        return path;
    }

    /// <summary>The Elmore delay of a node in seconds (an estimate), see <see cref="ElmoreDelay(string)"/>.</summary>
    public Expression ElmoreDelay(CircuitNode node) => ElmoreDelay(node.Name);

    /// <summary>The time in seconds at which the node reaches half the step, see <see cref="CrossingTime(string, Rational, int)"/>.</summary>
    public Rational HalfTime(CircuitNode node, int digits = 20) => HalfTime(node.Name, digits);

    /// <summary>The time in seconds at which the node reaches the fraction, see <see cref="CrossingTime(string, Rational, int)"/>.</summary>
    public Rational CrossingTime(CircuitNode node, Rational fraction, int digits = 20) => CrossingTime(node.Name, fraction, digits);

    /// <summary>
    /// The Elmore delay $T_i = \sum_k R_{ik} C_k$ with the resistance $R_{ik}$ that the paths to $i$ and to $k$ share: the first
    /// moment of the impulse response. It is an <b>estimate</b> of the delay, not the time at which a threshold is reached; for a
    /// step it is never smaller than the time to 50 %.
    /// </summary>
    public Expression ElmoreDelay(string node)
    {
        var path = PathTo(Index(node));
        Expression? sum = null;
        var terms = new List<string>();
        for (int k = 0; k < _sections.Length; k++)
        {
            var shared = PathTo(k).Where(path.Contains).Order().Select(i => _sections[i].Resistance).ToList();
            var resistance = shared.Count == 0 ? null : shared.Aggregate((a, b) => a + b);
            if (resistance is not null)
            {
                var term = resistance * _sections[k].Capacitance;
                sum = sum is null ? term : sum + term;
                terms.Add($"\\left({resistance.Simplify().ToLatex()}\\right) \\cdot {_sections[k].Capacitance.ToLatex()}");
            }
        }

        var delay = sum!.Simplify();
        if (Steps.IsRecording)
        {
            Steps.AddFormula($"Elmore delay of {node} (an estimate)", $"T = {string.Join(" + ", terms)} = {delay.ToLatex()}");
        }

        return delay;
    }

    /// <summary>The tree as a circuit with the voltage source <c>U</c> between the root and ground, resistors <c>R_node</c> and
    /// capacitors <c>C_node</c>.</summary>
    public Circuit ToCircuit(Si<ElectricPotential> source)
    {
        Circuit circuit = [new VoltageSource("U", Root, "0", source)];
        foreach (var s in _sections)
        {
            circuit += new Resistor($"R_{s.Node}", s.Parent, s.Node, s.Resistance);
            circuit += new Capacitor($"C_{s.Node}", s.Node, "0", s.Capacitance);
        }

        return circuit;
    }

    /// <summary>The time at which the step response reaches half the step, see <see cref="CrossingTime(string, Rational, int)"/>.</summary>
    public Rational HalfTime(string node, int digits = 20) => CrossingTime(node, new Rational(1, 2), digits);

    /// <summary>
    /// The time at which the node reaches <paramref name="fraction"/> of a step at the root (all capacitors empty at first), to
    /// <paramref name="digits"/> significant digits. It is transcendental in general, so the result is a rational approximation.
    /// </summary>
    /// <param name="node">The node.</param>
    /// <param name="fraction">Between 0 and 1.</param>
    /// <param name="digits">1 to 100.</param>
    /// <exception cref="InvalidOperationException">A value is a letter or a capacitance is zero.</exception>
    /// <exception cref="NotSupportedException">The time constants differ too much for the series that is used.</exception>
    public Rational CrossingTime(string node, Rational fraction, int digits = 20)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(digits, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(digits, MaxDigits);
        if (fraction <= Rational.Zero || fraction >= Rational.One)
        {
            throw new ArgumentOutOfRangeException(nameof(fraction), "The fraction lies between 0 and 1.");
        }

        int target = Index(node), n = _sections.Length;
        static Rational Number(Expression e) => e is ConstantExpression { Value: var v } && v > Rational.Zero ? v
            : throw new InvalidOperationException($"The crossing time needs positive numbers, not {e}.");

        var r = _sections.Select(s => Number(s.Resistance.Simplify())).ToArray();
        var c = _sections.Select(s => Number(s.Capacitance.Simplify())).ToArray();

        // e' = A e for the missing voltage e = 1 - v; P = I + A / lambda has no negative entry
        var diagonal = new Rational[n];
        for (int k = 0; k < n; k++)
        {
            diagonal[k] += Rational.One / (r[k] * c[k]);
            if (_parents[k] >= 0)
            {
                diagonal[_parents[k]] += Rational.One / (r[k] * c[_parents[k]]);
            }
        }

        var lambda = diagonal.Max();
        int bits = (4 * digits) + 128;
        var one = BigInteger.One << bits;
        BigInteger Fixed(Rational x) => (x.Numerator << bits) / x.Denominator;
        var stay = diagonal.Select(d => Fixed(Rational.One - (d / lambda))).ToArray();
        var up = Enumerable.Range(0, n).Select(k => _parents[k] < 0 ? BigInteger.Zero : Fixed(Rational.One / (r[k] * c[k] * lambda))).ToArray();
        var down = Enumerable.Range(0, n)
            .Select(k => _parents[k] < 0 ? BigInteger.Zero : Fixed(Rational.One / (r[k] * c[_parents[k]] * lambda))).ToArray();

        var power = Enumerable.Repeat(one, n).ToArray();    // P^m 1
        var moments = new List<BigInteger> { one };
        BigInteger Moment(int m)
        {
            while (moments.Count <= m)
            {
                var next = new BigInteger[n];
                for (int k = 0; k < n; k++)
                {
                    next[k] += stay[k] * power[k];
                    int p = _parents[k];
                    if (p >= 0)
                    {
                        next[k] += up[k] * power[p];
                        next[p] += down[k] * power[k];
                    }
                }

                for (int k = 0; k < n; k++)
                {
                    power[k] = next[k] >> bits;
                }

                moments.Add(power[target]);
            }

            return moments[m];
        }

        // e(t) = sum x^m/m! (P^m 1) / sum x^m/m! with x = lambda t: positive terms only
        var missing = Fixed(Rational.One - fraction);
        bool Above(Rational t)
        {
            var x = lambda * t;
            if (x > new Rational(MaxStiffness))
            {
                throw new NotSupportedException($"The time constants differ by more than the factor {MaxStiffness}.");
            }

            var scaled = Fixed(x);
            BigInteger term = one, weighted = one, total = one;
            var twice = x + x;
            for (int m = 1; ; m++)
            {
                term = (term * scaled / m) >> bits;
                weighted += (term * Moment(m)) >> bits;
                total += term;
                if (term <= total >> bits - 8 && new Rational(m) > twice)
                {
                    break;
                }
            }

            return (weighted << bits) / total > missing;
        }

        Rational low = Rational.Zero, high = Rational.One / lambda;
        while (Above(high))
        {
            (low, high) = (high, high + high);
        }

        var tolerance = Rational.One / new Rational(BigInteger.Pow(10, digits), BigInteger.One);
        while (low.IsZero || high - low > low * tolerance)
        {
            var middle = (low + high) / new Rational(2);
            if (Above(middle))
            {
                low = middle;
            }
            else
            {
                high = middle;
            }
        }

        return (low + high) / new Rational(2);
    }

    /// <inheritdoc/>
    public IEnumerator<RcSection> GetEnumerator() => ((IEnumerable<RcSection>)_sections).GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    /// <inheritdoc/>
    public override string ToString() => string.Join("; ", _sections.Select(s => $"{s.Parent} -{ExpressionText.Factor(s.Resistance)}- {s.Node} ({s.Capacitance})"));
}
