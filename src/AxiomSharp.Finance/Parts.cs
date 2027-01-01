namespace AxiomSharp.Finance;

/// <summary>What a share of the loan refers to.</summary>
public enum CommissionBase
{
    /// <summary>A fixed amount.</summary>
    Amount = 1,
    /// <summary>A share of the price.</summary>
    Price = 2,
    /// <summary>A share of price minus down payment plus fees.</summary>
    NetAmount = 3,
    /// <summary>A share of the whole financed amount.</summary>
    FinancedAmount = 4,
}

/// <summary>A share of the price; a commission after <see cref="Financed"/> or <see cref="PaidUpfront"/>, or a residual value.</summary>
public sealed record PriceShare
{
    internal PriceShare(Percentage share) => Share = share;

    /// <summary>The share.</summary>
    public Percentage Share { get; }

    /// <summary>A commission that is added to the loan.</summary>
    public Commission Financed() => new(CommissionBase.Price, Share, null, true);

    /// <summary>A commission that is paid at once and is not part of the loan.</summary>
    public Commission PaidUpfront() => new(CommissionBase.Price, Share, null, false);
}

/// <summary>A share of the loan; a commission after <see cref="Financed"/> or <see cref="PaidUpfront"/>.</summary>
public sealed record LoanShare
{
    internal LoanShare(Percentage share, CommissionBase basis) => (Share, Basis) = (share, basis);

    /// <summary>The share.</summary>
    public Percentage Share { get; }

    /// <summary>What the share refers to.</summary>
    public CommissionBase Basis { get; }

    /// <summary>A commission that is added to the loan.</summary>
    public Commission Financed() => new(Basis, Share, null, true);

    /// <summary>A commission that is paid at once and is not part of the loan.</summary>
    public Commission PaidUpfront() => new(Basis, Share, null, false);
}

/// <summary>A commission: how large, and whether it is financed or paid at once. Both must be said.</summary>
public sealed record Commission
{
    internal Commission(CommissionBase basis, Percentage? share, Money? amount, bool isFinanced)
    {
        if (share is { Fraction: var f } && (f < 0 || basis == CommissionBase.FinancedAmount && isFinanced && f >= 1))
        {
            throw new ArgumentOutOfRangeException(nameof(share), $"A commission of {share} of this base does not exist.");
        }
        if (amount is { Value.IsNegative: true })
        {
            throw new ArgumentOutOfRangeException(nameof(amount), $"A commission of {amount} is negative.");
        }
        (Basis, Share, Amount, IsFinanced) = (basis, share, amount, isFinanced);
    }

    /// <summary>No commission.</summary>
    public static Commission None { get; } = new(CommissionBase.Amount, null, null, false);

    /// <summary>What the commission refers to.</summary>
    public CommissionBase Basis { get; }

    /// <summary>The share, for a percentage.</summary>
    public Percentage? Share { get; }

    /// <summary>The amount, for a fixed commission; <c>null</c> for a percentage and for <see cref="None"/>.</summary>
    public Money? Amount { get; }

    /// <summary>Whether the commission is added to the loan.</summary>
    public bool IsFinanced { get; }

    /// <summary>Whether this is <see cref="None"/>.</summary>
    public bool IsNone => Share is null && Amount is null;

    /// <inheritdoc/>
    public override string ToString()
    {
        if (IsNone)
        {
            return "none";
        }
        var size = Amount?.ToString() ?? $"{Share} of the " + Basis switch
        {
            CommissionBase.Price => "price",
            CommissionBase.NetAmount => "net amount",
            _ => "financed amount",
        };
        return $"{size}, {(IsFinanced ? "financed" : "paid upfront")}";
    }
}

/// <summary><c>500.Euros().Financed()</c> and <c>500.Euros().PaidUpfront()</c>.</summary>
public static class CommissionShortForms
{
    extension(Money amount)
    {
        /// <summary>A fixed commission that is added to the loan.</summary>
        public Commission Financed() => new(CommissionBase.Amount, null, amount ?? throw new ArgumentNullException(nameof(amount)), true);

        /// <summary>A fixed commission that is paid at once.</summary>
        public Commission PaidUpfront() => new(CommissionBase.Amount, null, amount ?? throw new ArgumentNullException(nameof(amount)), false);
    }
}

/// <summary>
/// What is still owed after the last period: an amount, a share of the price, or the whole financed amount
/// (only interest is paid).
/// </summary>
public sealed record Residual
{
    private Residual(Money? amount, PriceShare? share, bool isFinancedAmount = false)
    {
        if (amount is { Value.IsNegative: true } || share is { Share.Fraction.IsNegative: true })
        {
            throw new ArgumentOutOfRangeException(nameof(amount), "A residual value cannot be negative.");
        }
        (Amount, Share, IsFinancedAmount) = (amount, share, isFinancedAmount);
    }

    /// <summary>The amount, if the residual is one.</summary>
    public Money? Amount { get; }

    /// <summary>The share of the price, if the residual is one.</summary>
    public PriceShare? Share { get; }

    /// <summary>Nothing is owed at the end.</summary>
    public static Residual None { get; } = new(null, null);

    /// <summary>The whole financed amount is still owed at the end: interest only.</summary>
    public static Residual FinancedAmount { get; } = new(null, null, isFinancedAmount: true);

    internal bool IsFinancedAmount { get; }

    /// <summary>A residual of an amount.</summary>
    public static implicit operator Residual?(Money? amount) => amount is null ? null : new(amount, null);

    /// <summary>A residual of a share of the price.</summary>
    public static implicit operator Residual?(PriceShare? share) => share is null ? null : new(null, share);

    /// <inheritdoc/>
    public override string ToString() => Amount?.ToString() ?? (Share is { } s ? $"{s.Share} of the price"
        : IsFinancedAmount ? "the financed amount (interest only)" : "none");
}
