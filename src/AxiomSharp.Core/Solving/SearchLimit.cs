#nullable enable
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Core.Solving;

/// <summary>The part of a search that was running when its work limit was reached.</summary>
public enum SearchStage
{
    /// <summary>No stage; not a value a reached limit reports.</summary>
    None,

    /// <summary>Elimination: Gröbner bases, resultants and the linear algebra behind them.</summary>
    Elimination,

    /// <summary>Greatest common divisors and factorisation of polynomials.</summary>
    Factorisation,

    /// <summary>Isolation and refinement of the roots of polynomials.</summary>
    RootIsolation,

    /// <summary>Numerical, certified and integer search.</summary>
    Search,
}

/// <summary>
/// A work limit that was reached: the search was not finished, so nothing is said about solutions that were not reported.
/// </summary>
/// <param name="Stage">The part of the search that was running.</param>
/// <param name="Limit">The limit of <see cref="SolverOptions.WorkLimit"/>.</param>
public sealed record SearchLimit(SearchStage Stage, long Limit)
{
    /// <summary>What was not searched, as readable text.</summary>
    public override string ToString() => $"work limit {Limit} reached during " + Stage switch
    {
        SearchStage.Elimination => "elimination",
        SearchStage.Factorisation => "factorisation",
        SearchStage.RootIsolation => "root isolation",
        _ => "the search for solutions",
    } + "; the search was not finished";
}

// Thrown when the work limit of the running search is used up. It derives from Exception directly, so that the handlers for
// "this method does not apply" (ArgumentException, NotSupportedException, ...) let it through.
internal sealed class SearchLimitException(SearchStage stage, long limit) : Exception(new SearchLimit(stage, limit).ToString())
{
    public SearchStage Stage { get; } = stage;
}

// The deterministic work counter and the cancellation token of the search that runs in this asynchronous flow. Kernels read
// Current once and charge before an operation; without a budget nothing is counted. Once used up, every further charge throws,
// so a handler that swallows the exception cannot let the search go on.
internal sealed class WorkBudget(long? limit, CancellationToken token)
{
    private static readonly AsyncLocal<WorkBudget?> Ambient = new();
    private long _spent;

    public static WorkBudget? Current => Ambient.Value;

    public long? Limit { get; } = limit;

    public SearchStage Exhausted { get; private set; }

    // the budget a public entry asks for; null if it asks for neither a limit nor cancellation
    public static WorkBudget? For(SolverOptions options, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(options);
        if (options.WorkLimit is <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(options), options.WorkLimit, "The work limit must be positive.");
        }

        token.ThrowIfCancellationRequested();
        return options.WorkLimit is null && !token.CanBeCanceled ? null : new WorkBudget(options.WorkLimit, token);
    }

    // runs a search under the budget; a reached limit ends it, what it found so far stays
    public static void Run(WorkBudget? budget, Action search)
    {
        if (budget is null)
        {
            search();
            return;
        }

        using (Enter(budget))
        {
            try
            {
                search();
            }
            catch (SearchLimitException)
            {
            }
        }
    }

    public SearchLimit? Reached => Exhausted == SearchStage.None ? null : new SearchLimit(Exhausted, Limit!.Value);

    public static Scope Enter(WorkBudget budget)
    {
        var scope = new Scope(Ambient.Value);
        Ambient.Value = budget;
        return scope;
    }

    public void Charge(SearchStage stage, long units)
    {
        token.ThrowIfCancellationRequested();
        if (Limit is not { } max)
        {
            return;
        }

        if (Exhausted == SearchStage.None)
        {
            _spent += units;
            if (_spent <= max)
            {
                return;
            }

            Exhausted = stage;
        }

        throw new SearchLimitException(Exhausted, max);
    }

    // the size of a number in machine words, at least 1
    public static int Words(Rational r)
        => r.TryGetWords(out _, out _) ? 1 : 1 + (int)((r.Numerator.GetBitLength() + r.Denominator.GetBitLength()) / 64);

    // coefficients of another type count as one word
    public static int Words<T>(T value) => value is Rational r ? Words(r) : 1;

    public readonly struct Scope(WorkBudget? previous) : IDisposable
    {
        public void Dispose() => Ambient.Value = previous;
    }
}
