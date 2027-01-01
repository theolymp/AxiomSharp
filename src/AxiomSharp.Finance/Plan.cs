namespace AxiomSharp.Finance;

/// <summary>
/// A solved financing: every quantity has a value here, and <see cref="Solved"/> says which one was found.
/// The given terms stay in <see cref="Offer"/>.
/// </summary>
public sealed class FinancingPlan : IMathFormattable
{
    private readonly Rational _q;
    private readonly int _digits;

    internal FinancingPlan(Financing offer, FinancingQuantity solved, Amounts a, Currency currency, Rational q,
        Rational periods, int count, InterestRate rate, bool isExact, Expression? value, int digits)
    {
        (Offer, Solved, _q, Periods, PaymentCount, Rate, IsExact, Value, _digits) = (offer, solved, q, periods, count, rate, isExact, value, digits);
        // an amount is approximate if an input is, or if it follows from an approximate solved amount
        bool inputs = FinancingSolver.InputsExact(offer);
        Amounts at0 = default, at1 = default;
        if (Model.IsMoney(solved))
        {
            (at0, at1) = (Model.Evaluate(offer, (solved, 0)), Model.Evaluate(offer, (solved, 1)));
        }
        Money Make(Func<Amounts, Rational> part) => new(part(a), currency, inputs && (isExact || part(at0) == part(at1)));
        Price = Make(x => x.Price);
        DownPayment = Make(x => x.DownPayment);
        Commission = Make(x => x.Commission);
        CommissionIsFinanced = a.CommissionFinanced;
        FinancedAmount = Make(x => x.Principal);
        Payment = Make(x => x.Payment);
        Residual = Make(x => x.Residual);
    }

    /// <summary>The terms as given.</summary>
    public Financing Offer { get; }

    /// <summary>The quantity that was found.</summary>
    public FinancingQuantity Solved { get; }

    /// <summary><c>false</c> if the solved quantity is an approximation.</summary>
    public bool IsExact { get; }

    /// <summary>
    /// The solved quantity as an exact expression: a money amount, the number of payments or the rate per period.
    /// <c>null</c> for a rate without a rational value, which has no closed form.
    /// </summary>
    public Expression? Value { get; }

    /// <summary>The price.</summary>
    public Money Price { get; }

    /// <summary>The down payment.</summary>
    public Money DownPayment { get; }

    /// <summary>The commission as an amount.</summary>
    public Money Commission { get; }

    /// <summary>Whether the commission is part of the loan.</summary>
    public bool CommissionIsFinanced { get; }

    /// <summary>The amount of the loan.</summary>
    public Money FinancedAmount { get; }

    /// <summary>The payment per period.</summary>
    public Money Payment { get; }

    /// <summary>What is still owed after the last period.</summary>
    public Money Residual { get; }

    /// <summary>The number of payments; not a whole number for most solved terms.</summary>
    public Rational Periods { get; }

    /// <summary>The number of payments of the schedule: <see cref="Periods"/> rounded up, the last one taking up the difference.</summary>
    public int PaymentCount { get; }

    /// <summary>The term of the schedule.</summary>
    public LoanTerm Term => LoanTerm.OfMonths(PaymentCount * (int)Offer.PaymentEvery);

    /// <summary>The given rate, or the solved rate per payment period.</summary>
    public InterestRate Rate { get; }

    /// <summary>The rate per payment period.</summary>
    public Percentage RatePerPeriod => new(_q - 1, RatesAreExact);

    /// <summary>The rate per period times the number of periods in a year.</summary>
    public Percentage NominalAnnualRate => new((_q - 1) * 12 / (int)Offer.PaymentEvery, RatesAreExact);

    /// <summary>The growth in a year when the interest compounds every payment period: $q^{m} - 1$. Costs are not in it.</summary>
    public Percentage CompoundedAnnualRate => new(Model.Power(_q, 12 / (int)Offer.PaymentEvery) - 1, RatesAreExact);

    private bool RatesAreExact => Solved == FinancingQuantity.Rate ? IsExact
        : Model.Growth(Rate, Offer.PaymentEvery, _digits + 20).IsExact;

    /// <summary>
    /// The repayment schedule. Without <paramref name="rounding"/> every value is computed exactly from the terms;
    /// with it, financed amount, residual value, payment and interest of each period are rounded to the smallest unit of the
    /// currency and the last payment takes up the difference, so that the columns add up exactly.
    /// </summary>
    public RepaymentSchedule Schedule(MidpointRounding? rounding = null)
    {
        bool exact = RatesAreExact && Payment.IsExact && FinancedAmount.IsExact && Residual.IsExact;
        return new(this, _q, rounding, exact, _digits + 20);
    }

    /// <summary>Everything paid: down payment, commission paid upfront, all payments and the residual value.</summary>
    public Money TotalPaid => DownPayment + (CommissionIsFinanced ? new Money(0, Payment.Currency) : Commission) + Schedule().TotalPayments + Residual;

    /// <summary><see cref="TotalPaid"/> less the price: interest, commission and fees, without any discounting.</summary>
    public Money TotalCost => TotalPaid - Price;

    /// <inheritdoc/>
    public string ToLatex()
    {
        var w = Offer.Timing == PaymentTiming.Advance ? @"\,q" : "";
        static string F(Money m) => m.IsExact ? LatexFormatter.Format(m.Value) : Format.Fixed(m.Value, m.Currency.Decimals, out _) + @"\ldots";
        var q = LatexFormatter.Format(_q);
        var n = Periods.IsInteger ? Periods.ToString() : "n";
        return _q == 1
            ? $@"{F(FinancedAmount)} - {F(Payment)} \cdot {n} = {F(Residual)}"
            : $@"{F(FinancedAmount)} \cdot q^{{{n}}} - {F(Payment)}{w} \cdot \frac{{q^{{{n}}}-1}}{{q-1}} = {F(Residual)},\quad q = {(RatesAreExact ? q : Format.Fixed(_q, 10, out _) + @"\ldots")}";
    }

    /// <summary>The offer with every value, the solved one marked.</summary>
    public override string ToString()
    {
        string Mark(FinancingQuantity quantity) => quantity == Solved ? "   <- solved" : "";
        var rate = Solved == FinancingQuantity.Rate
            ? $"{RatePerPeriod} per {InterestRate.Name(Offer.PaymentEvery)} ({NominalAnnualRate} nominal per year)"
            : Rate.ToString();
        var term = Periods.IsInteger ? Term.ToString()
            : $"≈{Format.Fixed(Periods, 2, out _)} payments, scheduled as {Term} with a different last payment";
        return string.Join(Environment.NewLine,
        [
            .. Offer.Title is null ? [] : new[] { Offer.Title },
            $"price:        {Price}{Mark(FinancingQuantity.Price)}",
            $"down payment: {DownPayment}{Mark(FinancingQuantity.DownPayment)}",
            $"commission:   {(Commission.Value.IsZero ? "none" : $"{Commission}, {(CommissionIsFinanced ? "financed" : "paid upfront")}")}{Mark(FinancingQuantity.Commission)}",
            $"fees:         {Offer.Fees?.ToString() ?? "none"}",
            $"financed:     {FinancedAmount}",
            $"rate:         {rate}{Mark(FinancingQuantity.Rate)}",
            $"term:         {term}{Mark(FinancingQuantity.Term)}",
            $"payment:      {Payment}, every {InterestRate.Name(Offer.PaymentEvery)}, at the {(Offer.Timing == PaymentTiming.Arrears ? "end" : "beginning")}{Mark(FinancingQuantity.Payment)}",
            $"residual:     {Residual}{Mark(FinancingQuantity.Residual)}",
        ]);
    }
}
