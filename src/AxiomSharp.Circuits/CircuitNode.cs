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

    /// <inheritdoc />
    public override string ToString() => Name;
}
