using System.Runtime.CompilerServices;
using AxiomSharp.Logic;

namespace AxiomSharp.Circuits;

/// <summary>
/// The nets of gate networks. A net is a <see cref="BooleanVariable"/>, so it takes part in formulas with <c>!</c>, <c>&amp;</c>
/// and <c>|</c> in their logical meaning. Every created net is its own: two different nets of one name cannot meet in a network.
/// </summary>
public static class Net
{
    /// <summary>A new net: <c>var a = Net.New();</c> names it after the variable.</summary>
    /// <param name="name">The name; left out, the name of the C# variable is used.</param>
    /// <exception cref="ArgumentException">There is no name, neither given nor captured.</exception>
    [CapturesName]
    public static BooleanVariable New(string? name = null)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException("A net needs a name: write var a = Net.New(); or pass the name.", nameof(name));
        }

        return new BooleanVariable(name) { Identity = new object() };
    }

    // the name of the variable in "out var a"
    internal static BooleanVariable Declare(string? declaration)
    {
        var name = declaration?.Split(' ', StringSplitOptions.RemoveEmptyEntries)[^1];
        return name is { Length: > 0 } && name != "_" && name.All(c => char.IsLetterOrDigit(c) || c is '_' or '@')
            ? New(name.TrimStart('@'))
            : throw new ArgumentException($"Declare the net as a variable (out var x), not as {declaration}.");
    }

    // records the created net behind a name; two different ones are refused
    internal static void Register(Dictionary<string, object> identities, BooleanVariable net)
    {
        if (net.Identity is { } identity && !identities.TryAdd(net.Name, identity) && !ReferenceEquals(identities[net.Name], identity))
        {
            throw new ArgumentException($"Two different nets are named {net.Name}: rename one of them or use the same net.");
        }
    }

    internal static void Collect(Dictionary<string, object> identities, BooleanExpression expression)
    {
        switch (expression)
        {
            case BooleanVariable v: Register(identities, v); break;
            case AndExpression a: Collect(identities, a.Left); Collect(identities, a.Right); break;
            case OrExpression o: Collect(identities, o.Left); Collect(identities, o.Right); break;
            case NotExpression n: Collect(identities, n.Operand); break;
            case XorExpression x: Collect(identities, x.Left); Collect(identities, x.Right); break;
            case ImpliesExpression i: Collect(identities, i.Antecedent); Collect(identities, i.Consequent); break;
            case IffExpression i: Collect(identities, i.Left); Collect(identities, i.Right); break;
        }
    }
}

public sealed partial class GateNetwork
{
    /// <summary>
    /// Declares nets named after their C# variables: <c>GateNetwork.Nets(out var a, out var b);</c>.
    /// </summary>
    public static void Nets(
        out BooleanVariable net1,
        [CallerArgumentExpression(nameof(net1))] string? declaration1 = null)
    {
        net1 = Net.Declare(declaration1);
    }

    /// <summary>Declares 2 nets, see <see cref="Nets(out BooleanVariable, string?)"/>.</summary>
    public static void Nets(
        out BooleanVariable net1, out BooleanVariable net2,
        [CallerArgumentExpression(nameof(net1))] string? declaration1 = null,
        [CallerArgumentExpression(nameof(net2))] string? declaration2 = null)
    {
        net1 = Net.Declare(declaration1);
        net2 = Net.Declare(declaration2);
    }

    /// <summary>Declares 3 nets, see <see cref="Nets(out BooleanVariable, string?)"/>.</summary>
    public static void Nets(
        out BooleanVariable net1, out BooleanVariable net2, out BooleanVariable net3,
        [CallerArgumentExpression(nameof(net1))] string? declaration1 = null,
        [CallerArgumentExpression(nameof(net2))] string? declaration2 = null,
        [CallerArgumentExpression(nameof(net3))] string? declaration3 = null)
    {
        net1 = Net.Declare(declaration1);
        net2 = Net.Declare(declaration2);
        net3 = Net.Declare(declaration3);
    }

    /// <summary>Declares 4 nets, see <see cref="Nets(out BooleanVariable, string?)"/>.</summary>
    public static void Nets(
        out BooleanVariable net1, out BooleanVariable net2, out BooleanVariable net3, out BooleanVariable net4,
        [CallerArgumentExpression(nameof(net1))] string? declaration1 = null,
        [CallerArgumentExpression(nameof(net2))] string? declaration2 = null,
        [CallerArgumentExpression(nameof(net3))] string? declaration3 = null,
        [CallerArgumentExpression(nameof(net4))] string? declaration4 = null)
    {
        net1 = Net.Declare(declaration1);
        net2 = Net.Declare(declaration2);
        net3 = Net.Declare(declaration3);
        net4 = Net.Declare(declaration4);
    }

    /// <summary>Declares 5 nets, see <see cref="Nets(out BooleanVariable, string?)"/>.</summary>
    public static void Nets(
        out BooleanVariable net1, out BooleanVariable net2, out BooleanVariable net3, out BooleanVariable net4, out BooleanVariable net5,
        [CallerArgumentExpression(nameof(net1))] string? declaration1 = null,
        [CallerArgumentExpression(nameof(net2))] string? declaration2 = null,
        [CallerArgumentExpression(nameof(net3))] string? declaration3 = null,
        [CallerArgumentExpression(nameof(net4))] string? declaration4 = null,
        [CallerArgumentExpression(nameof(net5))] string? declaration5 = null)
    {
        net1 = Net.Declare(declaration1);
        net2 = Net.Declare(declaration2);
        net3 = Net.Declare(declaration3);
        net4 = Net.Declare(declaration4);
        net5 = Net.Declare(declaration5);
    }

    /// <summary>Declares 6 nets, see <see cref="Nets(out BooleanVariable, string?)"/>.</summary>
    public static void Nets(
        out BooleanVariable net1, out BooleanVariable net2, out BooleanVariable net3, out BooleanVariable net4, out BooleanVariable net5, out BooleanVariable net6,
        [CallerArgumentExpression(nameof(net1))] string? declaration1 = null,
        [CallerArgumentExpression(nameof(net2))] string? declaration2 = null,
        [CallerArgumentExpression(nameof(net3))] string? declaration3 = null,
        [CallerArgumentExpression(nameof(net4))] string? declaration4 = null,
        [CallerArgumentExpression(nameof(net5))] string? declaration5 = null,
        [CallerArgumentExpression(nameof(net6))] string? declaration6 = null)
    {
        net1 = Net.Declare(declaration1);
        net2 = Net.Declare(declaration2);
        net3 = Net.Declare(declaration3);
        net4 = Net.Declare(declaration4);
        net5 = Net.Declare(declaration5);
        net6 = Net.Declare(declaration6);
    }

    /// <summary>Declares 7 nets, see <see cref="Nets(out BooleanVariable, string?)"/>.</summary>
    public static void Nets(
        out BooleanVariable net1, out BooleanVariable net2, out BooleanVariable net3, out BooleanVariable net4, out BooleanVariable net5, out BooleanVariable net6, out BooleanVariable net7,
        [CallerArgumentExpression(nameof(net1))] string? declaration1 = null,
        [CallerArgumentExpression(nameof(net2))] string? declaration2 = null,
        [CallerArgumentExpression(nameof(net3))] string? declaration3 = null,
        [CallerArgumentExpression(nameof(net4))] string? declaration4 = null,
        [CallerArgumentExpression(nameof(net5))] string? declaration5 = null,
        [CallerArgumentExpression(nameof(net6))] string? declaration6 = null,
        [CallerArgumentExpression(nameof(net7))] string? declaration7 = null)
    {
        net1 = Net.Declare(declaration1);
        net2 = Net.Declare(declaration2);
        net3 = Net.Declare(declaration3);
        net4 = Net.Declare(declaration4);
        net5 = Net.Declare(declaration5);
        net6 = Net.Declare(declaration6);
        net7 = Net.Declare(declaration7);
    }

    /// <summary>Declares 8 nets, see <see cref="Nets(out BooleanVariable, string?)"/>.</summary>
    public static void Nets(
        out BooleanVariable net1, out BooleanVariable net2, out BooleanVariable net3, out BooleanVariable net4, out BooleanVariable net5, out BooleanVariable net6, out BooleanVariable net7, out BooleanVariable net8,
        [CallerArgumentExpression(nameof(net1))] string? declaration1 = null,
        [CallerArgumentExpression(nameof(net2))] string? declaration2 = null,
        [CallerArgumentExpression(nameof(net3))] string? declaration3 = null,
        [CallerArgumentExpression(nameof(net4))] string? declaration4 = null,
        [CallerArgumentExpression(nameof(net5))] string? declaration5 = null,
        [CallerArgumentExpression(nameof(net6))] string? declaration6 = null,
        [CallerArgumentExpression(nameof(net7))] string? declaration7 = null,
        [CallerArgumentExpression(nameof(net8))] string? declaration8 = null)
    {
        net1 = Net.Declare(declaration1);
        net2 = Net.Declare(declaration2);
        net3 = Net.Declare(declaration3);
        net4 = Net.Declare(declaration4);
        net5 = Net.Declare(declaration5);
        net6 = Net.Declare(declaration6);
        net7 = Net.Declare(declaration7);
        net8 = Net.Declare(declaration8);
    }
}
