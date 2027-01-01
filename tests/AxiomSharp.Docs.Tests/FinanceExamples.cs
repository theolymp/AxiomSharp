using AxiomSharp.Finance;

namespace AxiomSharp.Docs.Tests;

public class FinanceExamples
{
    private static Financing CarOffer()
    {
        #region Offer
        var offer = new Financing
        {
            Price = 30_000.Euros(),
            DownPayment = 5_000.Euros(),
            Commission = 3.Percent().OfPrice().Financed(),
            Residual = 12_000.Euros(),
            Term = 48.Months(),
            Rate = 3.9m.Percent().NominalPerYear(CalendarPeriod.Month),
        };
        var plan = offer.Solve();            // Payment was left out, so plan.Payment is solved
        #endregion

        Assert.Equal(FinancingQuantity.Payment, plan.Solved);
        Assert.Equal("≈352.23 EUR", plan.Payment.ToString());
        Assert.Equal((Rational)900, plan.Commission.Value);
        return offer;
    }

    [Fact]
    public void Offer() => CarOffer();

    [Fact]
    public void EveryDirection()
    {
        var offer = CarOffer();

        #region Directions
        var down = (offer with { DownPayment = null, Payment = 300.Euros() }).Solve().DownPayment;
        var price = (offer with { Price = null, Payment = 300.Euros() }).Solve().Price;
        var residual = (offer with { Residual = null, Payment = 300.Euros() }).Solve().Residual;
        var commission = (offer with { Commission = null, Payment = 360.Euros() }).Solve().Commission;
        var term = (offer with { Term = null, Payment = 400.Euros() }).Solve().Periods;
        var rate = (offer with { Rate = null, Payment = 360.Euros() }).Solve().NominalAnnualRate;
        #endregion

        Assert.Equal("≈7317.67 EUR", down.ToString());
        Assert.Equal("≈27749.83 EUR", price.ToString());
        Assert.Equal("≈14708.27 EUR", residual.ToString());
        Assert.Equal(1244.93, commission.Value.ToDouble(), 1.0);
        Assert.Equal(41.20, term.ToDouble(), 0.01);
        Assert.Equal(0.0438, rate.Fraction.ToDouble(), 0.0001);
    }

    [Fact]
    public void Exactness()
    {
        #region Exactness
        var loan = new Financing
        {
            Price = 1000.Euros(),
            DownPayment = 0.Euros(),
            Commission = Commission.None,
            Residual = Residual.None,
            Term = 2.Months(),
            Rate = 10.Percent().Per(CalendarPeriod.Month),
        };
        Rational payment = loan.Solve().Payment.Value;       // 12100/21, not 576.19
        #endregion

        Assert.Equal(new Rational(12100, 21), payment);
    }

    [Fact]
    public void TwoUnknowns()
    {
        var offer = CarOffer();

        #region Relation
        var relation = (offer with { DownPayment = null }).Relation(x: FinancingQuantity.DownPayment);
        var formula = relation.Expression;                    // payment as a formula in the down payment
        Rational at8000 = relation.Function(8_000);           // one point of the curve
        var plan = relation.At(8_000.Euros());                // the whole financing there
        #endregion

        Assert.NotNull(formula);
        Assert.Equal(at8000, plan.Payment.Value);
        Assert.True(at8000 < (offer with { }).Solve().Payment.Value);
    }

    [Fact]
    public void AdvanceAndInterestOnly()
    {
        var offer = CarOffer();

        #region Variants
        var inAdvance = (offer with { Timing = PaymentTiming.Advance }).Solve();
        var interestOnly = (offer with { Residual = Residual.FinancedAmount }).Solve();
        var upfront = (offer with { Commission = 3.Percent().OfPrice().PaidUpfront() }).Solve();
        #endregion

        Assert.True(inAdvance.Payment < offer.Solve().Payment);
        Assert.Equal(25_900 * new Rational(39, 12_000), interestOnly.Payment.Value);
        Assert.Equal((Rational)25_000, upfront.FinancedAmount.Value);
    }

    [Fact]
    public void Schedule()
    {
        var offer = CarOffer();

        #region Schedule
        var plan = offer.Solve();
        var schedule = plan.Schedule(MidpointRounding.AwayFromZero);   // cents; the last payment takes the difference
        RepaymentRow last = schedule[^1];
        var balances = schedule.Select(row => row.Balance);            // the balance curve
        #endregion

        Assert.Equal(48, schedule.Count);
        Assert.Equal("12000.00 EUR", last.Balance.ToString());
        Assert.Equal(48, balances.Count());
        Assert.Equal(13_900, schedule.TotalPrincipal.Value);
    }

    [Fact]
    public void Comparison()
    {
        var offer = CarOffer();

        #region Comparison
        var bank = offer.Solve();
        var dealer = (offer with
        {
            Commission = Commission.None,
            Rate = 5.9m.Percent().NominalPerYear(CalendarPeriod.Month),
        }).Solve();
        var comparison = FinancingComparison.Of(bank, dealer);
        var cheaper = comparison.LowestTotalPaid;
        #endregion

        Assert.Same(bank, cheaper);
        Assert.Equal(17_000 + 48 * bank.Payment.Value, cheaper.TotalPaid.Value);
    }

    [Fact]
    public void WorkedSteps()
    {
        var offer = CarOffer();

        #region Steps
        var (plan, steps) = Steps.Capture(() => offer.Solve());
        string latex = plan.ToLatex();
        #endregion

        Assert.NotEmpty(steps);
        Assert.Contains(@"\frac{q^{48}-1}{q-1}", latex);
    }

    [Fact]
    public void PercentageFromFraction()
    {
        #region PercentageFromFraction
        var third = Percentage.FromFraction(new Rational(1, 3));   // ≈33.3333 %, kept exact
        #endregion

        Assert.Equal(new Rational(1, 3), third.Fraction);
        Assert.True(third.IsExact);
    }
}
