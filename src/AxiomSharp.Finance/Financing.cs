namespace AxiomSharp.Finance;

/// <summary>A quantity of a financing that can be solved for.</summary>
public enum FinancingQuantity
{
    /// <summary>The price of the object.</summary>
    Price = 1,
    /// <summary>The down payment.</summary>
    DownPayment = 2,
    /// <summary>The commission (a solved commission is financed).</summary>
    Commission = 3,
    /// <summary>What is still owed after the last period.</summary>
    Residual = 4,
    /// <summary>The payment per period.</summary>
    Payment = 5,
    /// <summary>The length.</summary>
    Term = 6,
    /// <summary>The interest rate.</summary>
    Rate = 7,
}

/// <summary>When in each period a payment is made.</summary>
public enum PaymentTiming
{
    /// <summary>At the end of each period.</summary>
    Arrears = 1,
    /// <summary>At the beginning of each period.</summary>
    Advance = 2,
}

/// <summary>
/// The terms of a financing as they are known. Seven quantities describe it: price, down payment, commission,
/// residual value, payment, term and rate. Each must be stated or is what is looked for: nothing is assumed to be
/// zero (write <c>0.Euros()</c>, <see cref="Finance.Commission.None"/>, <see cref="Finance.Residual.None"/>).
/// </summary>
/// <remarks>
/// With financed amount $K$ = price − down payment + fees (+ financed commission), growth factor $q = 1+i$ per
/// payment period, $n$ payments $A$ and residual value $R$:
/// $$R = K q^n - A\,w\,\frac{q^n-1}{q-1},$$
/// with $w = 1$ for payments at the end of a period and $w = q$ for payments at its beginning; for $q = 1$ the fraction is $n$.
/// <see cref="Solve"/> needs exactly one quantity to be left out; with two left out <see cref="Relation"/> relates them.
/// </remarks>
public sealed record Financing
{
    private readonly Money? _price, _downPayment, _payment, _fees;
    private readonly Commission? _commission;
    private readonly Residual? _residual;
    private readonly CalendarPeriod _paymentEvery = CalendarPeriod.Month;
    private readonly PaymentTiming _timing = PaymentTiming.Arrears;

    /// <summary>A label for output.</summary>
    public string? Title { get; init; }

    /// <summary>The price of the object.</summary>
    public Money? Price
    {
        get => _price;
        init => _price = Checked(value, "price", mustBePositive: true);
    }

    /// <summary>The down payment, paid at the start.</summary>
    public Money? DownPayment
    {
        get => _downPayment;
        init => _downPayment = Checked(value, "down payment");
    }

    /// <summary>Further fixed costs that are added to the loan; not mentioned means there are none. Not solvable.</summary>
    public Money? Fees
    {
        get => _fees;
        init => _fees = Checked(value, "fees");
    }

    /// <summary>The commission.</summary>
    public Commission? Commission
    {
        get => _commission;
        init
        {
            Checked(value?.Amount, "commission");
            _commission = value;
        }
    }

    /// <summary>What is still owed after the last period.</summary>
    public Residual? Residual
    {
        get => _residual;
        init
        {
            Checked(value?.Amount, "residual value");
            _residual = value;
        }
    }

    /// <summary>The payment per period.</summary>
    public Money? Payment
    {
        get => _payment;
        init => _payment = Checked(value, "payment");
    }

    /// <summary>The length of the financing.</summary>
    public LoanTerm? Term { get; init; }

    /// <summary>The interest rate with its meaning.</summary>
    public InterestRate? Rate { get; init; }

    /// <summary>The distance between payments; a month unless said otherwise.</summary>
    public CalendarPeriod PaymentEvery
    {
        get => _paymentEvery;
        init => _paymentEvery = Enum.IsDefined(value) ? value : throw new ArgumentOutOfRangeException(nameof(value), value, "Not a calendar period.");
    }

    /// <summary>Payments at the end of each period (the default) or at its beginning.</summary>
    public PaymentTiming Timing
    {
        get => _timing;
        init => _timing = Enum.IsDefined(value) ? value : throw new ArgumentOutOfRangeException(nameof(value), value, "Not a payment timing.");
    }

    /// <summary>The quantities that are left out.</summary>
    public IReadOnlyList<FinancingQuantity> Missing => [.. Enum.GetValues<FinancingQuantity>().Where(x => !IsGiven(x))];

    /// <summary>Whether the quantity is stated.</summary>
    public bool IsGiven(FinancingQuantity quantity) => quantity switch
    {
        FinancingQuantity.Price => Price is not null,
        FinancingQuantity.DownPayment => DownPayment is not null,
        FinancingQuantity.Commission => Commission is not null,
        FinancingQuantity.Residual => Residual is not null,
        FinancingQuantity.Payment => Payment is not null,
        FinancingQuantity.Term => Term is not null,
        FinancingQuantity.Rate => Rate is not null,
        _ => throw new ArgumentOutOfRangeException(nameof(quantity), quantity, "Not a quantity of a financing."),
    };

    /// <summary>The same terms with <paramref name="quantity"/> left out, so that it is solved for.</summary>
    public Financing Without(FinancingQuantity quantity) => quantity switch
    {
        FinancingQuantity.Price => this with { Price = null },
        FinancingQuantity.DownPayment => this with { DownPayment = null },
        FinancingQuantity.Commission => this with { Commission = null },
        FinancingQuantity.Residual => this with { Residual = null },
        FinancingQuantity.Payment => this with { Payment = null },
        FinancingQuantity.Term => this with { Term = null },
        FinancingQuantity.Rate => this with { Rate = null },
        _ => throw new ArgumentOutOfRangeException(nameof(quantity), quantity, "Not a quantity of a financing."),
    };

    /// <summary>Solves for the one quantity that is left out.</summary>
    /// <param name="digits">Decimal places of values that are not rational (roots, logarithms, a solved rate), 1 to 200.</param>
    /// <exception cref="FinancingException">Not exactly one quantity is left out, or no such value exists.</exception>
    public FinancingPlan Solve(int digits = 30) => FinancingSolver.Solve(this, digits);

    /// <summary>
    /// Relates the two quantities that are left out: <paramref name="x"/> is the free one, the other one follows from it.
    /// </summary>
    /// <exception cref="FinancingException">Not exactly two quantities are left out, or <paramref name="x"/> is not one of them.</exception>
    public FinancingRelation Relation(FinancingQuantity x, int digits = 30) => new(this, x, digits);

    /// <inheritdoc/>
    public override string ToString() => string.Join(Environment.NewLine,
    [
        .. Title is null ? [] : new[] { Title },
        $"price:        {Price?.ToString() ?? "?"}",
        $"down payment: {DownPayment?.ToString() ?? "?"}",
        $"commission:   {Commission?.ToString() ?? "?"}",
        $"fees:         {Fees?.ToString() ?? "none"}",
        $"rate:         {Rate?.ToString() ?? "?"}",
        $"term:         {Term?.ToString() ?? "?"}",
        $"payment:      {Payment?.ToString() ?? "?"}, every {InterestRate.Name(PaymentEvery)}, at the {(Timing == PaymentTiming.Arrears ? "end" : "beginning")}",
        $"residual:     {Residual?.ToString() ?? "?"}",
    ]);

    private Money? Checked(Money? value, string name, bool mustBePositive = false)
    {
        if (value is null)
        {
            return null;
        }
        if (value.Value.IsNegative || mustBePositive && value.Value.IsZero)
        {
            throw new ArgumentOutOfRangeException(name, $"The {name} of {value} {(mustBePositive ? "is not positive" : "is negative")}.");
        }
        var other = new[] { _price, _downPayment, _fees, _payment, _commission?.Amount, _residual?.Amount }
            .FirstOrDefault(m => m is not null && m.Currency != value.Currency);
        return other is null ? value
            : throw new ArgumentException($"The {name} of {value} and the amount {other} are of different currencies.", name);
    }
}

/// <summary>Why a financing cannot be solved.</summary>
public enum FinancingError
{
    /// <summary>More quantities are left out than can be found.</summary>
    Underdetermined = 1,
    /// <summary>Nothing is left out.</summary>
    Overdetermined = 2,
    /// <summary>No admissible value exists.</summary>
    NoSolution = 3,
    /// <summary>Every value fits: the other terms do not determine the quantity.</summary>
    AnyValue = 4,
    /// <summary>The solution lies outside the limits of this module.</summary>
    BeyondLimits = 5,
}

/// <summary>A financing that cannot be solved, with the reason.</summary>
public sealed class FinancingException : InvalidOperationException
{
    internal FinancingException(FinancingError error, string message) : base(message) => Error = error;

    /// <summary>The kind of failure.</summary>
    public FinancingError Error { get; }
}
