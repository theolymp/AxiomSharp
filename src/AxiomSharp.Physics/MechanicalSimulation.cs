using AxiomSharp.Units.Quantities;
using System.Numerics;
using AxiomSharp.Calculus;
using AxiomSharp.Core.Compilation;

namespace AxiomSharp.Physics;

public sealed partial record MechanicalSystem
{
    /// <summary>
    /// A fixed-step simulator with the step as a duration: <c>system.Simulate(1.Milliseconds(), g.Is(10)).Start((a, 2.0)).Run(1000)</c>.
    /// Every letter needs a value, a number in coherent SI units.
    /// </summary>
    public MechanicalSimulator<T> Simulate<T>(Duration<T> step, params ReadOnlySpan<Binding> parameters) where T : INumber<T>
        => Simulate(step.Seconds, parameters);

    /// <summary>
    /// A fixed-step simulator: <c>system.Simulate(0.01, m.Is(1), l.Is(1), g.Is(10)).Start((a, 1.0)).Run(1000)</c>.
    /// The step is in seconds. Every letter needs a value, a number in coherent SI units. Without constraints $L$ must be quadratic in the velocities.
    /// </summary>
    public MechanicalSimulator<T> Simulate<T>(T step, params ReadOnlySpan<Binding> parameters) where T : INumber<T>
    {
        using var quiet = Steps.Suppress();
        var context = EvaluationContext.Of(parameters);
        MechanicalSystem.RequireMasses(Masses, context);
        Expression[] arguments = [Time, .. Coordinates, .. Velocities];
        Expression[] positions = [Time, .. Coordinates];
        CompiledFunction<T> Compile(IReadOnlyList<Expression> outputs, Expression[] inputs) => CompiledFunction.Create<T>(outputs, inputs, context);
        var energy = Compile([Energy], arguments);
        if (Constraints.Length > 0 && Contacts.Length > 0)
        {
            throw new NotSupportedException("Contacts together with constraints are not supported: use coordinates without constraints.");
        }

        if (Constraints.Length > 0)
        {
            // [M, -Gᵀ; G, 0] (a, λ) = (right side), row by row from the residuals of the equations of motion
            var lambda = MultiplierVariables;
            Expression[] unknowns = [.. Accelerations, .. lambda];
            List<Expression> equations = [.. EquationsOfMotion().Equations, .. ConstraintAccelerations()];
            var matrix = new List<Expression>();
            var right = new List<Expression>();
            foreach (var equation in equations)
            {
                Expression free = equation;
                foreach (var u in unknowns)
                {
                    var name = ((VariableExpression)u).Name;
                    matrix.Add(Partial(equation, (VariableExpression)u));
                    free = free.Substitute(name, Zero);
                }

                right.Add((-free).Tidy());
            }

            List<Expression> violations = [.. Constraints];
            violations.AddRange(Constraints.Select(c => Total(c, [.. Accelerations.Select(_ => (Expression)Zero)])));
            return new MechanicalSimulator<T>(step, MechanicalSimulator<T>.Kind.Constrained, N, Constraints.Length, false,
                Compile(matrix, arguments), Compile(right, arguments), energy, Compile(violations, arguments), Coordinates, Velocities);
        }

        var (mass, linear, _) = Quadratic();
        var massList = new List<Expression>();
        foreach (var m in mass)
        {
            massList.Add(m);
        }

        var force = new Expression[2 * N];
        for (int i = 0; i < N; i++)
        {
            force[i] = Zero;
            force[N + i] = (Partial(Lagrangian, Coordinates[i]) + Applied(i)).Tidy();
        }

        bool separable = massList.All(m => !m.DependsOn(Time.Name) && !Coordinates.Any(q => m.DependsOn(q.Name)))
            && linear.All(b => b.IsZero)
            && force.All(f => !Velocities.Any(v => f.DependsOn(v.Name)));
        var run = new MechanicalSimulator<T>(step, MechanicalSimulator<T>.Kind.Lagrangian, N, 0, separable,
            Compile([.. massList, .. linear], positions), Compile(force, arguments), energy, null, Coordinates, Velocities);
        // per contact: gap, its gradient, its time derivative, restitution and rest speed
        return run.WithContacts(Contacts, [.. Contacts.Select(c => Compile(
            [c.Gap, .. Coordinates.Select(q => Partial(c.Gap, q)), Partial(c.Gap, Time), c.Restitution, c.RestSpeed], positions))]);
    }
}

public sealed partial record HamiltonianSystem
{
    /// <summary>A fixed-step symplectic simulator with the step as a duration.</summary>
    public MechanicalSimulator<T> Simulate<T>(Duration<T> step, params ReadOnlySpan<Binding> parameters) where T : INumber<T>
        => Simulate(step.Seconds, parameters);

    /// <summary>A fixed-step symplectic simulator; the step is in seconds, <c>Start</c> takes coordinates and momenta. Every letter needs a value.</summary>
    public MechanicalSimulator<T> Simulate<T>(T step, params ReadOnlySpan<Binding> parameters) where T : INumber<T>
    {
        using var quiet = Steps.Suppress();
        var context = EvaluationContext.Of(parameters);
        MechanicalSystem.RequireMasses(Masses, context);
        Expression[] arguments = [Time, .. Coordinates, .. Momenta];
        Expression[] force = [.. Momenta.Select(p => MechanicalSystem.Partial(Hamiltonian, p)),
            .. Coordinates.Select(q => MechanicalSystem.Partial(Hamiltonian, q))];
        int n = Coordinates.Length;
        bool separable = !force.Take(n).Any(e => e.DependsOn(Time.Name) || Coordinates.Any(q => e.DependsOn(q.Name)))
            && !force.Skip(n).Any(e => Momenta.Any(p => e.DependsOn(p.Name)));
        return new MechanicalSimulator<T>(step, MechanicalSimulator<T>.Kind.Hamiltonian, n, 0, separable, null,
            CompiledFunction.Create<T>(force, arguments, context), CompiledFunction.Create<T>([Hamiltonian], arguments, context), null, Coordinates, Momenta);
    }
}
