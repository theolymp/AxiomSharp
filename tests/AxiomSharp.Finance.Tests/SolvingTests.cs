using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Finance.Tests;

public class SolvingTests
{
    // 1000 borrowed at 10 % per month, two payments: A = 1000 * 1.21 / (1.1 + 1) = 1210 / 2.1
    private static Financing Small() => new()
    {
        Price = 1000.Euros(),
        DownPayment = 0.Euros(),
        Commission = Commission.None,
        Residual = Residual.None,
        Term = 2.Months(),
        Rate = 10.Percent().Per(CalendarPeriod.Month),
    };

    // K = 30000 - 5000 + 900, i = 3.9 % / 12, n = 48
    private static Financing Car() => new()
    {
        Price = 30_000.Euros(),
        DownPayment = 5_000.Euros(),
        Commission = 3.Percent().OfPrice().Financed(),
        Residual = 12_000.Euros(),
        Term = 48.Months(),
        Rate = 3.9m.Percent().NominalPerYear(CalendarPeriod.Month),
    };

    private static readonly FinancingQuantity[] MoneyQuantities =
        [FinancingQuantity.Price, FinancingQuantity.DownPayment, FinancingQuantity.Commission, FinancingQuantity.Residual, FinancingQuantity.Payment];

    [Fact]
    public void PaymentByHand()
    {
        var plan = Small().Solve();

        Assert.Equal(FinancingQuantity.Payment, plan.Solved);
        Assert.Equal(new Rational(12100, 21), plan.Payment.Value);
        Assert.True(plan.IsExact && plan.Payment.IsExact);
        Assert.Equal("≈576.19 EUR", plan.Payment.ToString());
    }

    [Fact]
    public void PaymentByRecursionOfTheBalance()
    {
        var plan = Car().Solve();

        Rational balance = 25_900, i = new Rational(39, 12_000);
        for (int k = 0; k < 48; k++)
        {
            balance = balance * (1 + i) - plan.Payment.Value;
        }
        Assert.Equal((Rational)12_000, balance);
        Assert.Equal((Rational)900, plan.Commission.Value);
        Assert.Equal((Rational)25_900, plan.FinancedAmount.Value);
    }

    [Fact]
    public void EveryMoneyQuantityComesBack()
    {
        // a solved commission is an amount, so the given one is an amount too
        var offer = Car() with { Commission = 900.Euros().Financed() };
        var payment = offer.Solve().Payment;
        var full = offer with { Payment = payment };
        foreach (var quantity in MoneyQuantities)
        {
            var plan = full.Without(quantity).Solve();

            Assert.True(plan.IsExact, quantity.ToString());
            Assert.Equal(
                ((Rational)30_000, (Rational)5_000, (Rational)900, (Rational)12_000, payment.Value),
                (plan.Price.Value, plan.DownPayment.Value, plan.Commission.Value, plan.Residual.Value, plan.Payment.Value));
        }
    }

    [Fact]
    public void TermAndRateComeBackExactly()
    {
        var full = Car() with { Payment = Car().Solve().Payment };

        var term = full.Without(FinancingQuantity.Term).Solve();
        Assert.True(term.IsExact);
        Assert.Equal((Rational)48, term.Periods);
        Assert.Equal(48.Months(), term.Term);

        var rate = full.Without(FinancingQuantity.Rate).Solve();
        Assert.True(rate.IsExact);
        Assert.Equal(new Rational(13, 4000), rate.RatePerPeriod.Fraction);
        Assert.Equal(new Rational(39, 1000), rate.NominalAnnualRate.Fraction);
    }

    [Fact]
    public void ZeroRate()
    {
        var offer = Small() with { Rate = 0.Percent().Per(CalendarPeriod.Month), Term = 4.Months(), Residual = 200.Euros() };
        var plan = offer.Solve();
        Assert.Equal((Rational)200, plan.Payment.Value);

        var back = offer with { Payment = plan.Payment };
        Assert.Equal((Rational)4, back.Without(FinancingQuantity.Term).Solve().Periods);
        Assert.Equal((Rational)0, back.Without(FinancingQuantity.Rate).Solve().RatePerPeriod.Fraction);
        Assert.Equal((Rational)1000, back.Without(FinancingQuantity.Price).Solve().Price.Value);
    }

    [Fact]
    public void NegativeRate()
    {
        // q = 9/10: 1000 q^2 = A (q + 1), A = 810 / 1.9
        var offer = Small() with { Rate = (-10).Percent().Per(CalendarPeriod.Month) };
        var payment = offer.Solve().Payment;
        Assert.Equal(new Rational(8100, 19), payment.Value);

        var back = offer with { Payment = payment };
        Assert.Equal(new Rational(-1, 10), back.Without(FinancingQuantity.Rate).Solve().RatePerPeriod.Fraction);
        Assert.Equal((Rational)2, back.Without(FinancingQuantity.Term).Solve().Periods);
    }

    [Fact]
    public void OnePaymentAndInterestOnly()
    {
        Assert.Equal((Rational)1100, (Small() with { Term = 1.Months() }).Solve().Payment.Value);

        var interestOnly = Small() with { Residual = Residual.FinancedAmount };
        var plan = interestOnly.Solve();
        Assert.Equal((Rational)100, plan.Payment.Value);
        Assert.Equal((Rational)1000, plan.Residual.Value);
        Assert.Equal((Rational)1000, (Small() with { Residual = 1000.Euros() }).Solve().Residual.Value);
    }

    [Fact]
    public void PaymentsInAdvanceAreSmallerByTheGrowthFactor()
    {
        var advance = (Small() with { Timing = PaymentTiming.Advance }).Solve().Payment;
        Assert.Equal(Small().Solve().Payment.Value / new Rational(11, 10), advance.Value);

        var back = Small() with { Timing = PaymentTiming.Advance, Payment = advance };
        Assert.Equal(new Rational(1, 10), back.Without(FinancingQuantity.Rate).Solve().RatePerPeriod.Fraction);
        Assert.Equal((Rational)2, back.Without(FinancingQuantity.Term).Solve().Periods);
    }

    [Theory]
    [InlineData(CommissionBase.NetAmount, false, 100, 1000)]
    [InlineData(CommissionBase.NetAmount, true, 100, 1100)]
    [InlineData(CommissionBase.Price, true, 200, 1200)]
    // c = 10 % of K, K = 1000 + c, so K = 1000 / 0.9
    [InlineData(CommissionBase.FinancedAmount, true, -1, -1)]
    public void CommissionKinds(CommissionBase basis, bool financed, int commission, int principal)
    {
        var share = basis switch
        {
            CommissionBase.Price => (Func<bool, Commission>)(f => f ? 10.Percent().OfPrice().Financed() : 10.Percent().OfPrice().PaidUpfront()),
            CommissionBase.NetAmount => f => f ? 10.Percent().OfNetAmount().Financed() : 10.Percent().OfNetAmount().PaidUpfront(),
            _ => f => f ? 10.Percent().OfFinancedAmount().Financed() : 10.Percent().OfFinancedAmount().PaidUpfront(),
        };
        var plan = (Small() with { Price = 2000.Euros(), DownPayment = 1000.Euros(), Commission = share(financed) }).Solve();

        Assert.Equal(commission < 0 ? new Rational(1000, 9) : commission, plan.Commission.Value);
        Assert.Equal(principal < 0 ? new Rational(10000, 9) : principal, plan.FinancedAmount.Value);
    }

    [Fact]
    public void SolvedTermThatIsNotWhole()
    {
        var plan = (Small() with { Term = null, Payment = 400.Euros() }).Solve();

        // n = ln(400 / 300) / ln 1.1 = 3.018...
        Assert.False(plan.IsExact);
        Assert.Equal(4, plan.PaymentCount);
        double periods = plan.Periods.ToDouble();
        Assert.Equal(Math.Log(4.0 / 3) / Math.Log(1.1), periods, 1e-12);
        var schedule = plan.Schedule();
        Assert.Equal((Rational)0, schedule[3].Balance.Value);
        // 1000 -> 700 -> 370 -> 7; the last payment is 7 * 1.1
        Assert.Equal(new Rational(77, 10), schedule[3].Payment.Value);
    }

    [Fact]
    public void SolvedRateWithoutRationalValue()
    {
        // 1000 q^2 = 600 q + 600: q = (3 + sqrt(69)) / 10
        var plan = (Small() with { Rate = null, Payment = 600.Euros() }).Solve(50);

        Assert.False(plan.IsExact);
        Assert.Null(plan.Value);
        Assert.False(plan.RatePerPeriod.IsExact);
        var expected = (3 + RationalMath.Sqrt(69, 60)) / 10 - 1;
        Assert.True(Rational.Abs(plan.RatePerPeriod.Fraction - expected) < new Rational(1, System.Numerics.BigInteger.Pow(10, 50)));
    }

    [Fact]
    public void EffectiveRateWithMonthlyPaymentsIsApproximate()
    {
        var offer = Small() with { Term = 12.Months(), Rate = 12.Percent().EffectivePerYear() };
        var plan = offer.Solve();

        Assert.False(plan.IsExact);
        Assert.False(plan.Payment.IsExact);
        Assert.True(plan.Price.IsExact);
        double q = Math.Pow(1.12, 1.0 / 12), power = Math.Pow(q, 12);
        Assert.Equal(1000 * power * (q - 1) / (power - 1), plan.Payment.Value.ToDouble(), 1e-9);
        // the expression is the same number
        Assert.Equal(plan.Payment.Value.ToDouble(), plan.Value!.Evaluate().ToDouble(), 1e-12);

        var down = (offer with { Payment = plan.Payment, DownPayment = null }).Solve();
        Assert.Equal((Rational)0, down.DownPayment.Value);
        var term = (offer with { Payment = plan.Payment, Term = null }).Solve();
        Assert.Equal((Rational)12, term.Periods);
        Assert.False(term.IsExact);
    }

    [Fact]
    public void YearlyRateWithYearlyPaymentsIsExact()
    {
        var plan = (Small() with { Term = 2.Years(), PaymentEvery = CalendarPeriod.Year, Rate = 10.Percent().EffectivePerYear() }).Solve();
        Assert.Equal(new Rational(12100, 21), plan.Payment.Value);
        Assert.True(plan.IsExact);
    }

    [Fact]
    public void LargestDigitsAndLongestTerm()
    {
        var plan = (Car() with { Rate = null, Payment = 400.Euros() }).Solve(200);
        var check = Car() with { Rate = plan.Rate, Payment = null };
        Assert.Equal(400.0, check.Solve().Payment.Value.ToDouble(), 1e-9);
        Assert.Throws<ArgumentOutOfRangeException>(() => Car().Solve(201));
        Assert.Throws<ArgumentOutOfRangeException>(() => Car().Solve(0));

        var longest = (Car() with { Term = LoanTerm.OfMonths(1200), Rate = null, Payment = 100.Euros() }).Solve();
        Assert.Equal(1200, longest.PaymentCount);
    }

    [Fact]
    public void RoundedScheduleAddsUpExactly()
    {
        foreach (var timing in Enum.GetValues<PaymentTiming>())
        {
            var plan = (Car() with { Timing = timing }).Solve();
            var schedule = plan.Schedule(MidpointRounding.AwayFromZero);

            Assert.Equal(48, schedule.Count);
            Assert.Equal(plan.Residual.Value, schedule[47].Balance.Value);
            Assert.Equal(plan.FinancedAmount.Value - plan.Residual.Value, schedule.Aggregate(Rational.Zero, (sum, r) => sum + r.Principal.Value));
            Assert.Equal(schedule.TotalPayments.Value, schedule.TotalInterest.Value + schedule.TotalPrincipal.Value);
            Assert.All(schedule, r => Assert.True((r.Payment.Value * 100).IsInteger && (r.Interest.Value * 100).IsInteger));
            Assert.Equal(plan.Payment.Rounded(MidpointRounding.AwayFromZero), schedule[0].Payment);
            // the last payment takes up the rounding, less than a unit per period with interest
            Assert.True(Rational.Abs(schedule[47].Payment.Value - schedule[0].Payment.Value) < 1);
        }
    }

    [Fact]
    public void ExactScheduleEndsAtTheResidual()
    {
        var schedule = Car().Solve().Schedule();
        Assert.Equal((Rational)12_000, schedule[47].Balance.Value);
        Assert.Equal(Car().Solve().Payment, schedule[47].Payment);
    }

    [Fact]
    public void Relation()
    {
        var offer = Car() with { DownPayment = null };
        var relation = offer.Relation(FinancingQuantity.DownPayment);

        Assert.Equal(FinancingQuantity.Payment, relation.Y);
        var at = relation.At(5_000.Euros()).Payment.Value;
        Assert.Equal(Car().Solve().Payment.Value, at);
        Assert.Equal(at, relation.Function(5_000));
        Assert.Equal(at, relation.Expression!.Evaluate((relation.XVariable.Name, 5_000)));
        Assert.Equal((Rational)0, relation.Equation.Evaluate((relation.XVariable.Name, 5_000), (relation.YVariable.Name, at)));
    }

    [Theory]
    [InlineData(FinancingQuantity.Price, FinancingQuantity.DownPayment)]
    [InlineData(FinancingQuantity.DownPayment, FinancingQuantity.Term)]
    [InlineData(FinancingQuantity.Payment, FinancingQuantity.Rate)]
    [InlineData(FinancingQuantity.Term, FinancingQuantity.Payment)]
    [InlineData(FinancingQuantity.Rate, FinancingQuantity.Payment)]
    public void RelationFormulasAgreeWithTheSolver(FinancingQuantity x, FinancingQuantity y)
    {
        var full = Car() with { Commission = 900.Euros().Financed(), Payment = Car().Solve().Payment };
        var relation = full.Without(x).Without(y).Relation(x);
        Rational value = x switch
        {
            FinancingQuantity.Price => 30_000,
            FinancingQuantity.DownPayment => 5_000,
            FinancingQuantity.Payment => full.Payment!.Value,
            FinancingQuantity.Term => 48,
            _ => new Rational(39, 1000),
        };
        var solved = relation.Function(value);

        if (relation.Expression is { } formula)
        {
            Assert.Equal(solved.ToDouble(), formula.Evaluate((relation.XVariable.Name, value)).ToDouble(), 1e-8);
        }
        Assert.Equal(y == FinancingQuantity.Rate, relation.Expression is null);
        Assert.Equal(0.0, relation.Equation.Evaluate((relation.XVariable.Name, value), (relation.YVariable.Name, solved)).ToDouble(), 1e-6);
    }

    [Fact]
    public void Comparison()
    {
        var car = Car().Solve();
        var cash = (Car() with { Commission = Commission.None, Rate = 5.9m.Percent().NominalPerYear(CalendarPeriod.Month) }).Solve();
        var comparison = FinancingComparison.Of(car, cash);

        var expected = car.TotalPaid.Value < cash.TotalPaid.Value ? car : cash;
        Assert.Same(expected, comparison.LowestTotalPaid);
        // down payment + 48 payments + residual
        Assert.Equal(17_000 + 48 * car.Payment.Value, car.TotalPaid.Value);
        Assert.Equal(car.TotalPaid.Value - 30_000, car.TotalCost.Value);
        Assert.Contains("total paid", comparison.ToString());
    }

    [Fact]
    public void StepsAndText()
    {
        var recorded = Steps.Capture(() => Car().Solve());

        Assert.NotEmpty(recorded.Steps);
        var text = recorded.Value.ToString();
        Assert.Contains("<- solved", text);
        Assert.Contains("3.9 % nominal per year", text);
        Assert.Contains(@"\frac{q^{48}-1}{q-1}", recorded.Value.ToLatex());
        Assert.Contains("down payment: ?", (Car() with { DownPayment = null }).ToString());
    }

    [Fact]
    public void ACopyOfTheInterestOnlyResidualStaysInterestOnly()
    {
        var copy = Residual.FinancedAmount with { };

        Assert.Equal(Residual.FinancedAmount, copy);
        Assert.NotEqual(Residual.None, copy);
        // interest only: 1 % of 1000 every month, and the loan is still owed at the end
        var plan = new Financing
        {
            Price = 1000.Euros(),
            DownPayment = 0.Euros(),
            Commission = Commission.None,
            Residual = copy,
            Term = 12.Months(),
            Rate = 1.Percent().Per(CalendarPeriod.Month),
        }.Solve();
        Assert.Equal(10.Euros(), plan.Payment);
        Assert.Equal(1000.Euros(), plan.Residual);
    }
}
