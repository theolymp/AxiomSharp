using System.Collections;
using System.Text;

namespace AxiomSharp.Finance;

/// <summary>Solved financings side by side. Sums are not discounted: a payment later counts as much as one today.</summary>
public sealed class FinancingComparison : IReadOnlyList<FinancingPlan>
{
    private readonly FinancingPlan[] _plans;

    private FinancingComparison(FinancingPlan[] plans) => _plans = plans;

    /// <summary>Compares plans of one currency.</summary>
    public static FinancingComparison Of(params IReadOnlyList<FinancingPlan> plans)
    {
        ArgumentNullException.ThrowIfNull(plans);
        if (plans.Count < 2)
        {
            throw new ArgumentException("A comparison needs at least two plans.", nameof(plans));
        }
        if (plans.Any(p => p.Price.Currency != plans[0].Price.Currency))
        {
            throw new ArgumentException("Plans of different currencies cannot be compared.", nameof(plans));
        }
        return new([.. plans]);
    }

    /// <summary>The plan with the smallest <see cref="FinancingPlan.TotalPaid"/>; the first one of equals.</summary>
    public FinancingPlan LowestTotalPaid => _plans.MinBy(p => p.TotalPaid.Value)!;

    /// <summary>The plan with the smallest payment per period; the first one of equals.</summary>
    public FinancingPlan LowestPayment => _plans.MinBy(p => p.Payment.Value)!;

    /// <summary>The number of plans.</summary>
    public int Count => _plans.Length;

    /// <summary>The plan at <paramref name="index"/>.</summary>
    public FinancingPlan this[int index] => _plans[index];

    /// <inheritdoc/>
    public IEnumerator<FinancingPlan> GetEnumerator() => ((IEnumerable<FinancingPlan>)_plans).GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => _plans.GetEnumerator();

    /// <summary>A table with one column per plan.</summary>
    public override string ToString()
    {
        var text = new StringBuilder();
        void Row(string name, Func<FinancingPlan, int, string> cell)
            => text.Append(name).Append(" | ").AppendJoin(" | ", _plans.Select(cell)).AppendLine();
        Row("offer", (p, k) => p.Offer.Title ?? $"offer {k + 1}");
        Row("price", (p, _) => p.Price.ToString());
        Row("down payment", (p, _) => p.DownPayment.ToString());
        Row("commission", (p, _) => p.Commission.ToString());
        Row("financed", (p, _) => p.FinancedAmount.ToString());
        Row("payments", (p, _) => $"{p.PaymentCount} x {p.Payment} every {InterestRate.Name(p.Offer.PaymentEvery)}");
        Row("residual", (p, _) => p.Residual.ToString());
        Row("interest", (p, _) => p.Schedule().TotalInterest.ToString());
        Row("total paid", (p, _) => p.TotalPaid.ToString());
        Row("cost above price", (p, _) => p.TotalCost.ToString());
        return text.ToString().TrimEnd();
    }
}
