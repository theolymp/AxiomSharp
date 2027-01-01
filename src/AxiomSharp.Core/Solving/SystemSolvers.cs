#nullable enable

using System.Collections.Immutable;
using System.Runtime.CompilerServices;
using AxiomSharp.Core.Expressions;

namespace AxiomSharp.Core.Solving;

/// <summary>The result of one method for a system of equations.</summary>
/// <param name="Points">The real solutions.</param>
/// <param name="IsComplete"><c>true</c> if every real solution is listed.</param>
public sealed partial record SystemOutcome(ImmutableArray<SolutionPoint> Points, bool IsComplete);

/// <summary>
/// A method for systems of equations that <see cref="Problem"/> can use. Modules announce theirs with
/// <see cref="SystemSolvers.Register(ISystemSolver)"/>; Core does not depend on them.
/// </summary>
public interface ISystemSolver
{
    /// <summary>The name shown as <see cref="ProblemSolution.Method"/>.</summary>
    string Name { get; }

    /// <summary>The method reported for a solution; <see cref="SolutionMethod.Registered"/> for a method of another assembly.</summary>
    SolutionMethod Method => SolutionMethod.Registered;

    /// <summary>Solves $f_1 = \dots = f_m = 0$ over the reals, or returns <c>null</c> if the method does not apply to this system.</summary>
    SystemOutcome? TrySolve(IReadOnlyList<Expression> equations, IReadOnlyList<VariableExpression> unknowns);
}

/// <summary>The registered methods for systems of equations and for optima, in the order in which they are tried.</summary>
public static class SystemSolvers
{
    private static ImmutableArray<ISystemSolver> _solvers = [];
    private static ImmutableArray<IProblemOptimizer> _optimizers = [new OneVariableOptimizer(), new FiniteOptimizer(), new IntegerSearchOptimizer(), new PolynomialOptimizer(), new InvariantOptimizer()];
    private static readonly Lazy<bool> Modules = new(LoadModules);

    /// <summary>The registered methods.</summary>
    public static ImmutableArray<ISystemSolver> All
    {
        get
        {
            _ = Modules.Value;
            return _solvers;
        }
    }

    /// <summary>Adds a method; a method of the same type is added only once.</summary>
    public static void Register(ISystemSolver solver)
    {
        ArgumentNullException.ThrowIfNull(solver);
        ImmutableInterlocked.Update(ref _solvers, (list, s) => list.Any(o => o.GetType() == s.GetType()) ? list : list.Add(s), solver);
    }

    /// <summary>The registered optimization methods.</summary>
    public static ImmutableArray<IProblemOptimizer> Optimizers
    {
        get
        {
            _ = Modules.Value;
            return _optimizers;
        }
    }

    /// <summary>Adds an optimization method; a method of the same type is added only once.</summary>
    public static void Register(IProblemOptimizer optimizer)
    {
        ArgumentNullException.ThrowIfNull(optimizer);
        ImmutableInterlocked.Update(ref _optimizers, (list, s) => list.Any(o => o.GetType() == s.GetType()) ? list : list.Add(s), optimizer);
    }

    // A referenced module is loaded by the runtime only when one of its types is used. Its methods should be available
    // without that, so the known modules are asked for by name; they register themselves in their module initializers.
    private static bool LoadModules()
    {
        // literal names, so that trimming keeps the types
        Run(Type.GetType("AxiomSharp.AlgebraicStructures.GroebnerSystemSolver, AxiomSharp.AlgebraicStructures", throwOnError: false));
        Run(Type.GetType("AxiomSharp.Optimization.LinearProblemOptimizer, AxiomSharp.Optimization", throwOnError: false));
        return true;

        static void Run(Type? type)
        {
            if (type is not null)
            {
                RuntimeHelpers.RunModuleConstructor(type.Module.ModuleHandle);
            }
        }
    }
}
