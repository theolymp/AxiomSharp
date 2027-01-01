namespace AxiomSharp.Finance;

/// <summary>A calendar period; the value is its length in months.</summary>
public enum CalendarPeriod
{
    /// <summary>One month.</summary>
    Month = 1,
    /// <summary>Three months.</summary>
    Quarter = 3,
    /// <summary>Six months.</summary>
    HalfYear = 6,
    /// <summary>Twelve months.</summary>
    Year = 12,
}

/// <summary>A length of a financing, in whole months: <c>48.Months()</c>, <c>4.Years()</c>.</summary>
public sealed record LoanTerm
{
    /// <summary>The longest term: 1200 months.</summary>
    public const int MaxMonths = 1200;

    private LoanTerm(int months)
    {
        if (months < 1 || months > MaxMonths)
        {
            throw new ArgumentOutOfRangeException(nameof(months), months, $"A term has 1 to {MaxMonths} months.");
        }
        Months = months;
    }

    /// <summary>The number of months.</summary>
    public int Months { get; }

    /// <summary>A term of the given number of months.</summary>
    public static LoanTerm OfMonths(int months) => new(months);

    /// <inheritdoc/>
    public override string ToString() => Months == 1 ? "1 month" : $"{Months} months";
}

/// <summary>A share such as 3.9 %. Made by <c>Percent()</c> or <see cref="FromFraction"/>: a plain number is never read as a rate.</summary>
public sealed record Percentage
{
    internal Percentage(Rational fraction, bool isExact = true)
    {
        Fraction = fraction;
        IsExact = isExact;
    }

    /// <summary>The share given as an exact fraction: <c>Percentage.FromFraction(new Rational(1, 3))</c> is a third, ≈33.3333 %.</summary>
    public static Percentage FromFraction(Rational fraction) => new(fraction);

    /// <summary>The share as a fraction: 3.9 % is 39/1000.</summary>
    public Rational Fraction { get; }

    /// <summary><c>false</c> if <see cref="Fraction"/> is an approximation.</summary>
    public bool IsExact { get; }

    /// <summary>
    /// A nominal rate per year, compounded every <paramref name="compounded"/>: each such period bears the rate divided
    /// by the number of periods in a year.
    /// </summary>
    public InterestRate NominalPerYear(CalendarPeriod compounded) => new(RateKind.Nominal, this, compounded);

    /// <summary>An effective rate per year: a balance grows by exactly this share in twelve months.</summary>
    public InterestRate EffectivePerYear() => new(RateKind.Effective, this, CalendarPeriod.Year);

    /// <summary>A rate for one <paramref name="period"/>.</summary>
    public InterestRate Per(CalendarPeriod period) => new(RateKind.PerPeriod, this, period);

    /// <summary>The share of the price of the object.</summary>
    public PriceShare OfPrice() => new(this);

    /// <summary>The share of price minus down payment plus fees: what is borrowed before the commission.</summary>
    public LoanShare OfNetAmount() => new(this, CommissionBase.NetAmount);

    /// <summary>The share of the whole financed amount, which contains the commission itself if the commission is financed.</summary>
    public LoanShare OfFinancedAmount() => new(this, CommissionBase.FinancedAmount);

    /// <summary>The percentage with up to four places; <c>≈</c> marks a rounded or approximate value.</summary>
    public override string ToString()
    {
        var text = Format.Fixed(Fraction * 100, 4, out bool cut).TrimEnd('0').TrimEnd('.');
        return $"{(cut || !IsExact ? "≈" : "")}{text} %";
    }
}

/// <summary><c>Percent()</c> on exact numbers. There is none for <c>double</c>: write <c>3.9m.Percent()</c>.</summary>
public static class PercentShortForms
{
    extension(int v)
    {
        /// <summary><c>v</c> hundredths.</summary>
        public Percentage Percent() => new(new Rational(v, 100));
    }

    extension(long v)
    {
        /// <summary><c>v</c> hundredths.</summary>
        public Percentage Percent() => new((Rational)v / 100);
    }

    extension(decimal v)
    {
        /// <summary><c>v</c> hundredths, exactly as written.</summary>
        public Percentage Percent() => new((Rational)v / 100);
    }

    extension(Rational v)
    {
        /// <summary><c>v</c> hundredths.</summary>
        public Percentage Percent() => new(v / 100);
    }

    extension(int months)
    {
        /// <summary>A term of this many months.</summary>
        public LoanTerm Months() => LoanTerm.OfMonths(months);
        /// <summary>A term of this many years of twelve months.</summary>
        public LoanTerm Years() => LoanTerm.OfMonths(checked(months * 12));
    }
}

/// <summary>What the number of an <see cref="InterestRate"/> means.</summary>
public enum RateKind
{
    /// <summary>Nominal per year, compounded per period.</summary>
    Nominal = 1,
    /// <summary>Effective per year.</summary>
    Effective = 2,
    /// <summary>For one period.</summary>
    PerPeriod = 3,
}

/// <summary>An interest rate with its meaning; made from a <see cref="Percentage"/>.</summary>
public sealed record InterestRate
{
    internal InterestRate(RateKind kind, Percentage rate, CalendarPeriod period)
    {
        if (!Enum.IsDefined(period))
        {
            throw new ArgumentOutOfRangeException(nameof(period), period, "Not a calendar period.");
        }
        Kind = kind;
        Rate = rate;
        Period = period;
        if (GrowthBase.Base <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(rate), $"{this} takes away the whole balance or more: a rate must be above -100 % per period.");
        }
    }

    /// <summary>The kind.</summary>
    public RateKind Kind { get; }

    /// <summary>The number.</summary>
    public Percentage Rate { get; }

    /// <summary>The compounding period (nominal), the year (effective) or the period of the rate.</summary>
    public CalendarPeriod Period { get; }

    /// <summary>A balance grows by the factor <c>Base</c> in every <c>Months</c> months.</summary>
    internal (Rational Base, int Months) GrowthBase => Kind == RateKind.Nominal
        ? (1 + Rate.Fraction * (int)Period / 12, (int)Period)
        : (1 + Rate.Fraction, (int)Period);

    /// <inheritdoc/>
    public override string ToString() => Kind switch
    {
        RateKind.Nominal => $"{Rate} nominal per year, compounded every {Name(Period)}",
        RateKind.Effective => $"{Rate} effective per year",
        _ => $"{Rate} per {Name(Period)}",
    };

    internal static string Name(CalendarPeriod p) => p switch
    {
        CalendarPeriod.Month => "month",
        CalendarPeriod.Quarter => "quarter",
        CalendarPeriod.HalfYear => "half year",
        _ => "year",
    };
}
