using System.ComponentModel;

namespace AxiomSharp.Circuits;

/// <summary>
/// A node of a circuit, given by its name. A string converts implicitly; <c>"0"</c> and <c>"gnd"</c> (any case) are
/// <see cref="Ground"/>, the node of potential 0 against which every node voltage is measured.
/// </summary>
public readonly record struct CircuitNode
{
    private readonly string? _name;

    /// <summary>The node with the given name.</summary>
    /// <exception cref="ArgumentException">The name is empty.</exception>
    public CircuitNode(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        _name = name == "0" || string.Equals(name, "gnd", StringComparison.OrdinalIgnoreCase) ? null : name;
    }

    /// <summary>The reference node of potential 0.</summary>
    public static CircuitNode Ground => default;

    /// <summary>The name; <c>"0"</c> for ground.</summary>
    public string Name => _name ?? "0";

    /// <summary>Whether this is the ground node.</summary>
    public bool IsGround => _name is null;

    /// <summary>The node with this name.</summary>
    public static implicit operator CircuitNode(string name) => new(name);

    private const string NoStrings = "Strings are not chained: declare the node with Circuit.Nodes.";

    /// <summary>Joins two nodes, or starts a chain with them; see <see cref="Link"/>.</summary>
    public static Chain operator &(CircuitNode left, CircuitNode right) => (Link)left & (Link)right;

    /// <summary>Joins two nodes, the same as <c>&amp;</c>.</summary>
    public static Chain operator *(CircuitNode left, CircuitNode right) => (Link)left & (Link)right;

    /// <summary>A chain from this node through the links, see <see cref="Link.Plug"/>.</summary>
    public Chain Plug(Link next, params ReadOnlySpan<Link> more) => ((Link)this).Plug(next, more);

    /// <summary>Not a chain: a string is converted to a node only where one is asked for.</summary>
    [EditorBrowsable(EditorBrowsableState.Never)]
    [Obsolete(NoStrings, error: true)]
    public static Chain operator &(string left, CircuitNode right) => throw new NotSupportedException();

    /// <summary>Not a chain: a string is converted to a node only where one is asked for.</summary>
    [EditorBrowsable(EditorBrowsableState.Never)]
    [Obsolete(NoStrings, error: true)]
    public static Chain operator &(CircuitNode left, string right) => throw new NotSupportedException();

    /// <summary>Not a chain: a string is converted to a node only where one is asked for.</summary>
    [EditorBrowsable(EditorBrowsableState.Never)]
    [Obsolete(NoStrings, error: true)]
    public static Chain operator *(string left, CircuitNode right) => throw new NotSupportedException();

    /// <summary>Not a chain: a string is converted to a node only where one is asked for.</summary>
    [EditorBrowsable(EditorBrowsableState.Never)]
    [Obsolete(NoStrings, error: true)]
    public static Chain operator *(CircuitNode left, string right) => throw new NotSupportedException();

    /// <inheritdoc />
    public override string ToString() => Name;
}
