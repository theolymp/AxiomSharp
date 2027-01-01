namespace AxiomSharp.Finance;

/// <summary>
/// A financing with two quantities left out: <see cref="Y"/> as it depends on <see cref="X"/>.
/// In the formulas a money quantity is its amount, the term is in months and the rate is the nominal rate per year as a
/// fraction, compounded every payment period.
/// </summary>
public sealed class FinancingRelation
{
    private readonly int _digits;

    internal FinancingRelation(Financing offer, FinancingQuantity x, int digits)
    {
        var missing = offer.Missing;
        if (missing.Count != 2 || !missing.Contains(x))
        {
            throw new FinancingException(missing.Count > 2 ? FinancingError.Underdetermined : FinancingError.Overdetermined,
                $"A relation needs exactly two quantities left out, one of them {x}; left out: {(missing.Count == 0 ? "none" : string.Join(", ", missing))}.");
        }
        ArgumentOutOfRangeException.ThrowIfLessThan(digits, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(digits, 200);
        FinancingSolver.CheckPayments(offer.Term, offer.PaymentEvery);
        (Offer, X, Y, _digits) = (offer, x, missing[0] == x ? missing[1] : missing[0], digits);
        XVariable = Variable(X);
        YVariable = Variable(Y);
        (Equation, Expression) = Build();
    }

    /// <summary>The terms with the two quantities left out.</summary>
    public Financing Offer { get; }

    /// <summary>The free quantity.</summary>
    public FinancingQuantity X { get; }

    /// <summary>The quantity that follows.</summary>
    public FinancingQuantity Y { get; }

    /// <summary>The symbol of <see cref="X"/> in the formulas.</summary>
    public VariableExpression XVariable { get; }

    /// <summary>The symbol of <see cref="Y"/> in the formulas.</summary>
    public VariableExpression YVariable { get; }

    /// <summary>The balance equation in both symbols: the relation is <c>Equation = 0</c>.</summary>
    public Expression Equation { get; }

    /// <summary>
    /// <see cref="Y"/> as a formula in <see cref="XVariable"/>; <c>null</c> for a rate, which has no closed form, and for a
    /// term or rate that would follow from a rate or term. A formula with a rate in it does not hold at the rate zero
    /// (take <see cref="Function"/> there), and the term is the exact number of months, not rounded up.
    /// </summary>
    public Expression? Expression { get; }

    /// <summary>The solved financing for an amount of a money quantity.</summary>
    public FinancingPlan At(Money x)
    {
        ArgumentNullException.ThrowIfNull(x);
        return (X switch
        {
            FinancingQuantity.Price => Offer with { Price = x },
            FinancingQuantity.DownPayment => Offer with { DownPayment = x },
            FinancingQuantity.Commission => Offer with { Commission = x.Financed() },
            FinancingQuantity.Residual => Offer with { Residual = x },
            FinancingQuantity.Payment => Offer with { Payment = x },
            _ => throw new InvalidOperationException($"The free quantity is {X}, not an amount of money."),
        }).Solve(_digits);
    }

    /// <summary>The solved financing for a term.</summary>
    public FinancingPlan At(LoanTerm x) => X == FinancingQuantity.Term
        ? (Offer with { Term = x ?? throw new ArgumentNullException(nameof(x)) }).Solve(_digits)
        : throw new InvalidOperationException($"The free quantity is {X}, not the term.");

    /// <summary>The solved financing for a rate.</summary>
    public FinancingPlan At(InterestRate x) => X == FinancingQuantity.Rate
        ? (Offer with { Rate = x ?? throw new ArgumentNullException(nameof(x)) }).Solve(_digits)
        : throw new InvalidOperationException($"The free quantity is {X}, not the rate.");

    /// <summary>
    /// <see cref="Y"/> for a value of <see cref="X"/>, both as numbers in the units of the formulas; for plots. A commission
    /// is the financed amount, a term must be a whole number of months.
    /// </summary>
    public Rational Function(Rational x)
    {
        var plan = X switch
        {
            FinancingQuantity.Term => At(LoanTerm.OfMonths(x.IsInteger ? (int)x.Numerator
                : throw new ArgumentOutOfRangeException(nameof(x), x, "A term is a whole number of months."))),
            FinancingQuantity.Rate => At(new Percentage(x).NominalPerYear(Offer.PaymentEvery)),
            _ => At(new Money(x, Currency)),
        };
        return Y switch
        {
            FinancingQuantity.Price => plan.Price.Value,
            FinancingQuantity.DownPayment => plan.DownPayment.Value,
            FinancingQuantity.Commission => plan.Commission.Value,
            FinancingQuantity.Residual => plan.Residual.Value,
            FinancingQuantity.Payment => plan.Payment.Value,
            FinancingQuantity.Term => plan.Periods * (int)Offer.PaymentEvery,
            _ => plan.NominalAnnualRate.Fraction,
        };
    }

    private Currency Currency => (Offer.Price ?? Offer.DownPayment ?? Offer.Payment ?? Offer.Residual?.Amount
        ?? Offer.Commission?.Amount ?? Offer.Fees)!.Currency;

    private static VariableExpression Variable(FinancingQuantity q) => new(q switch
    {
        FinancingQuantity.Price => "price",
        FinancingQuantity.DownPayment => "down",
        FinancingQuantity.Commission => "commission",
        FinancingQuantity.Residual => "residual",
        FinancingQuantity.Payment => "payment",
        FinancingQuantity.Term => "months",
        _ => "rate",
    });

    private (Expression Equation, Expression? Solved) Build()
    {
        var money = new[] { X, Y }.Where(Model.IsMoney).ToArray();
        var at0 = Model.Evaluate(Offer, [.. money.Select(m => (m, Rational.Zero))]);
        var steps = money.Select((m, k) => (Quantity: m,
            At: Model.Evaluate(Offer, [.. money.Select((o, j) => (o, j == k ? Rational.One : Rational.Zero))]))).ToArray();

        Expression Affine(Func<Amounts, Rational> part, FinancingQuantity? skip)
        {
            Expression sum = part(at0);
            foreach (var (quantity, at) in steps)
            {
                var slope = part(at) - part(at0);
                if (quantity != skip && !slope.IsZero)
                {
                    Expression symbol = quantity == X ? XVariable : YVariable;
                    Expression term = slope == 1 ? symbol : slope * symbol;
                    sum = sum is ConstantExpression { Value.IsZero: true } ? term : sum + term;
                }
            }
            return sum;
        }

        int every = (int)Offer.PaymentEvery;
        Expression months = X == FinancingQuantity.Term ? XVariable : Y == FinancingQuantity.Term ? YVariable : Offer.Term!.Months;
        var n = months / every;
        Expression q = Offer.Rate is { } rate ? Model.GrowthExpression(rate, Offer.PaymentEvery)
            : 1 + (X == FinancingQuantity.Rate ? XVariable : (Expression)YVariable) * new Rational(every, 12);
        bool zeroRate = Offer.Rate is { Rate.Fraction.IsZero: true };
        var power = Core.Expressions.Expression.Pow(q, n);
        var sum = zeroRate ? n : (power - 1) / (q - 1);
        var w = Offer.Timing == PaymentTiming.Advance ? q : 1;

        Expression Balance(FinancingQuantity? skip) => Affine(a => a.Principal, skip) * power
            - Affine(a => a.Payment, skip) * (w * sum) - Affine(a => a.Residual, skip);

        var equation = Balance(null);
        Expression? solved = null;
        if (Model.IsMoney(Y))
        {
            var k = Array.FindIndex(steps, s => s.Quantity == Y);
            var at = steps[k].At;
            var coefficient = (at.Principal - at0.Principal) * power - (at.Payment - at0.Payment) * (w * sum) - (at.Residual - at0.Residual);
            solved = coefficient.Simplify() is ConstantExpression { Value.IsZero: true } ? null : (-Balance(Y) / coefficient).Simplify();
        }
        else if (Y == FinancingQuantity.Term && X != FinancingQuantity.Rate)
        {
            var principal = Affine(a => a.Principal, null);
            var payment = Affine(a => a.Payment, null) * w;
            var residual = Affine(a => a.Residual, null);
            solved = zeroRate ? every * (principal - residual) / payment
                : every * Fn.Ln((payment - residual * (q - 1)) / (payment - principal * (q - 1))) / Fn.Ln(q);
        }
        return (equation, solved);
    }
}
