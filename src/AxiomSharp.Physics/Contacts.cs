namespace AxiomSharp.Physics;

/// <summary>
/// A one-sided contact of a mechanical system: the gap $g(t, q) \ge 0$ and Newton's restitution $e$. The simulator locates the
/// instant where $g$ reaches zero inside a step and maps the velocities by $\dot g^+ = -e\,\dot g^-$ with an impulse along
/// $\nabla g$, the ideal (frictionless) impact. Add it with <see cref="MechanicalSystem.WithContact(Contact)"/>.
/// Contacts are told apart by the object.
/// </summary>
public sealed class Contact
{
    /// <summary>A contact with gap <paramref name="gap"/> and restitution <paramref name="restitution"/>.</summary>
    /// <param name="gap">Zero at contact, positive apart; a formula in time, coordinates and parameters.</param>
    /// <param name="restitution">$e \in [0, 1]$, a number or parameter.</param>
    /// <param name="restSpeed">
    /// When a rebound would be slower than this (in gap units per second), the bodies stay in contact. Zero (the default) never
    /// stops a bounce; with $e &lt; 1$ under a pressing force the run then ends at the accumulation of impacts with an exception.
    /// </param>
    /// <exception cref="ArgumentOutOfRangeException">A numeric restitution outside $[0, 1]$ or a negative rest speed.</exception>
    public Contact(Expression gap, Expression restitution, Si<Speed> restSpeed = default)
    {
        ArgumentNullException.ThrowIfNull(gap);
        Gap = gap;
        Restitution = CollisionValues.Restitution(restitution);
        RestSpeed = restSpeed.ValueOrNull?.Simplify() ?? 0;
        if (CollisionValues.Number(RestSpeed) is { } v && v < Rational.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(restSpeed), "The rest speed must not be negative.");
        }
    }

    /// <summary>An elastic contact, $e = 1$.</summary>
    public static Contact Elastic(Expression gap) => new(gap, 1);

    /// <summary>A perfectly inelastic contact, $e = 0$: the bodies stay together until forces part them.</summary>
    public static Contact Inelastic(Expression gap) => new(gap, 0);

    /// <summary>The gap $g$.</summary>
    public Expression Gap { get; }

    /// <summary>The coefficient of restitution $e$.</summary>
    public Expression Restitution { get; }

    /// <summary>The rebound speed below which the contact comes to rest.</summary>
    public Expression RestSpeed { get; }

    /// <inheritdoc/>
    public override string ToString() => $"{Gap} >= 0 (e = {Restitution})";
}

public sealed partial record MechanicalSystem
{
    /// <summary>The system with a contact; several are processed in the order they were added.</summary>
    public MechanicalSystem WithContact(Contact contact)
    {
        ArgumentNullException.ThrowIfNull(contact);
        return Contacts.Contains(contact)
            ? throw new ArgumentException($"The contact {contact} is already part of the system.", nameof(contact))
            : (this with { Contacts = Contacts.Add(contact) }).Verified();
    }
}
