using System.Collections;
using System.Text;

namespace AxiomSharp.Finance;

/// <summary>One period of a repayment schedule.</summary>
/// <param name="Number">The period, from 1.</param>
/// <param name="Payment">What is paid: interest and repayment.</param>
/// <param name="Interest">The interest of the period.</param>
/// <param name="Principal">The repayment: payment less interest.</param>
/// <param name="Balance">What is owed after the period.</param>
public sealed record RepaymentRow(int Number, Money Payment, Money Interest, Money Principal, Money Balance);

/// <summary>
/// The periods of a financing. The sums are exact: the repayments add up to the financed amount less the residual value,
/// the payments to the repayments plus the interest.
/// </summary>
public sealed class RepaymentSchedule : IReadOnlyList<RepaymentRow>
{
    private readonly RepaymentRow[] _rows;

    internal RepaymentSchedule(FinancingPlan plan, Rational q, MidpointRounding? rounding, bool exact, int digits)
    {
        var currency = plan.Payment.Currency;
        var unit = (Rational)BigInteger.Pow(10, currency.Decimals);
        Rational Round(Rational x) => rounding is { } mode ? Rational.Round(x * unit, mode) / unit
            : exact ? x : RationalMath.Round(x, digits);
        Money Make(Rational x) => new(x, currency, exact);

        bool advance = plan.Offer.Timing == PaymentTiming.Advance;
        Rational i = q - 1, balance = rounding is null ? plan.FinancedAmount.Value : Round(plan.FinancedAmount.Value), regular = Round(plan.Payment.Value), residual = Round(plan.Residual.Value);
        Rational payments = 0, interests = 0;
        _rows = new RepaymentRow[plan.PaymentCount];
        for (int t = 0; t < _rows.Length; t++)
        {
            bool last = t == _rows.Length - 1;
            Rational payment, interest, next;
            if (advance)
            {
                payment = last ? Round(balance - residual / q) : regular;
                interest = last ? residual - (balance - payment) : Round((balance - payment) * i);
                next = balance - payment + interest;
            }
            else
            {
                interest = Round(balance * i);
                payment = last ? balance + interest - residual : regular;
                next = balance + interest - payment;
            }
            if (payment.IsNegative && (exact || rounding is not null || Rational.Abs(payment) > new Rational(1, BigInteger.Pow(10, digits - 10))))
            {
                throw new FinancingException(FinancingError.NoSolution,
                    $"The loan is repaid before period {t + 1}: the payments of {plan.Payment} are too large for this term and residual value.");
            }
            _rows[t] = new(t + 1, Make(payment), Make(interest), Make(payment - interest), Make(next));
            payments += payment;
            interests += interest;
            balance = next;
        }
        TotalPayments = Make(payments);
        TotalInterest = Make(interests);
        TotalPrincipal = Make(payments - interests);
    }

    /// <summary>All payments.</summary>
    public Money TotalPayments { get; }

    /// <summary>All interest.</summary>
    public Money TotalInterest { get; }

    /// <summary>All repayments.</summary>
    public Money TotalPrincipal { get; }

    /// <summary>The number of periods.</summary>
    public int Count => _rows.Length;

    /// <summary>The period at <paramref name="index"/>, from 0.</summary>
    public RepaymentRow this[int index] => _rows[index];

    /// <inheritdoc/>
    public IEnumerator<RepaymentRow> GetEnumerator() => ((IEnumerable<RepaymentRow>)_rows).GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => _rows.GetEnumerator();

    /// <summary>A table of all periods with the sums.</summary>
    public override string ToString()
    {
        var text = new StringBuilder("period | payment | interest | principal | balance");
        foreach (var r in _rows)
        {
            text.AppendLine().Append(System.Globalization.CultureInfo.InvariantCulture, $"{r.Number} | {r.Payment} | {r.Interest} | {r.Principal} | {r.Balance}");
        }
        return text.AppendLine().Append(System.Globalization.CultureInfo.InvariantCulture, $"sum | {TotalPayments} | {TotalInterest} | {TotalPrincipal} |").ToString();
    }
}
