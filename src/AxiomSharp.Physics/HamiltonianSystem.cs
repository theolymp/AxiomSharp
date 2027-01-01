using AxiomSharp.Calculus;

namespace AxiomSharp.Physics;

/// <summary>A system in canonical variables $(q, p)$ with the Hamiltonian $H(t, q, p)$.</summary>
public sealed partial record HamiltonianSystem
{
    internal ImmutableArray<Expression> Masses { get; init; } = [];

    /// <summary>Time <c>t</c>.</summary>
    public required VariableExpression Time { get; init; }

    /// <summary>The coordinates $q_i$.</summary>
    public required ImmutableArray<VariableExpression> Coordinates { get; init; }

    /// <summary>The momenta $p_i$ (<c>p_q</c> for the coordinate <c>q</c>).</summary>
    public required ImmutableArray<VariableExpression> Momenta { get; init; }

    /// <summary>The Hamiltonian.</summary>
    public required Expression Hamiltonian { get; init; }

    internal bool ByObjects { get; init; }

    /// <summary>The momentum variable of a coordinate: <c>system.Momentum(a)</c>.</summary>
    /// <exception cref="ArgumentException">The variable is not a coordinate of this system.</exception>
    public VariableExpression Momentum(VariableExpression coordinate) => Momenta[CoordinateVariables.IndexOf(Coordinates, coordinate)];

    /// <summary>The canonical equations: $\dot q_i = \partial H/\partial p_i$ for all $i$, then $\dot p_i = -\partial H/\partial q_i$.</summary>
    public ImmutableArray<Expression> CanonicalEquations()
        => [.. Momenta.Select(p => MechanicalSystem.Simple(MechanicalSystem.Partial(Hamiltonian, p))),
            .. Coordinates.Select(q => MechanicalSystem.Simple(-MechanicalSystem.Partial(Hamiltonian, q)))];

    /// <summary>The Poisson bracket $\{f, g\} = \sum_i \frac{\partial f}{\partial q_i}\frac{\partial g}{\partial p_i} - \frac{\partial f}{\partial p_i}\frac{\partial g}{\partial q_i}$.</summary>
    public Expression PoissonBracket(Expression f, Expression g)
    {
        ArgumentNullException.ThrowIfNull(f);
        ArgumentNullException.ThrowIfNull(g);
        if (ByObjects)
        {
            Mechanics.RequireDistinct([Time, .. Coordinates, .. Momenta], [Hamiltonian, f, g]);
        }

        Expression sum = MechanicalSystem.Zero;
        for (int i = 0; i < Coordinates.Length; i++)
        {
            sum += MechanicalSystem.Partial(f, Coordinates[i]) * MechanicalSystem.Partial(g, Momenta[i])
                - MechanicalSystem.Partial(f, Momenta[i]) * MechanicalSystem.Partial(g, Coordinates[i]);
        }

        return MechanicalSystem.Simple(sum);
    }

    /// <summary>$\frac{df}{dt} = \{f, H\} + \frac{\partial f}{\partial t}$ along the motion.</summary>
    public Expression TimeDerivative(Expression f)
        => MechanicalSystem.Simple(PoissonBracket(f, Hamiltonian) + MechanicalSystem.Partial(f, Time));

    /// <summary>True if $f$ is constant along every motion.</summary>
    public bool IsConserved(Expression f)
    {
        var rate = TimeDerivative(f);
        using (Steps.Suppress())
        {
            return SymbolicIdentity.IsZero(rate);
        }
    }

    /// <summary>Momenta of cyclic coordinates, and $H$ if it does not depend on time.</summary>
    public ImmutableArray<FirstIntegral> ConservedQuantities()
    {
        var found = ImmutableArray.CreateBuilder<FirstIntegral>();
        for (int i = 0; i < Coordinates.Length; i++)
        {
            if (!Hamiltonian.DependsOn(Coordinates[i].Name))
            {
                found.Add(new FirstIntegral(Momenta[i], $"{Coordinates[i].Name} is cyclic: its momentum is constant"));
            }
        }

        if (!Hamiltonian.DependsOn(Time.Name))
        {
            found.Add(new FirstIntegral(Hamiltonian, "H does not depend on time"));
        }

        return found.ToImmutable();
    }
}
