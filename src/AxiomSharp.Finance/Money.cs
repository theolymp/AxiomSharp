namespace AxiomSharp.Finance;

/// <summary>A currency: its code and the number of decimal places of its smallest unit.</summary>
public sealed record Currency
{
    /// <summary>Creates a currency. <paramref name="decimals"/> is the number of places of the smallest unit (2 for cents).</summary>
    public Currency(string code, int decimals = 2)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(code);
        ArgumentOutOfRangeException.ThrowIfNegative(decimals);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(decimals, 8);
        Code = code;
        Decimals = decimals;
    }

    /// <summary>The code, for example <c>EUR</c>.</summary>
    public string Code { get; }

    /// <summary>Decimal places of the smallest unit.</summary>
    public int Decimals { get; }

    /// <summary>Euro.</summary>
    public static Currency Euro { get; } = new("EUR");

    /// <summary>US dollar.</summary>
    public static Currency UsDollar { get; } = new("USD");

    /// <summary>Pound sterling.</summary>
    public static Currency Pound { get; } = new("GBP");

    /// <summary>Swiss franc.</summary>
    public static Currency SwissFranc { get; } = new("CHF");

    /// <summary>An amount of this currency.</summary>
    public Money Amount(Rational amount) => new(amount, this);

    /// <summary>A whole amount of this currency.</summary>
    public Money Amount(long amount) => new(amount, this);

    /// <summary>An amount of this currency, exactly as written.</summary>
    public Money Amount(decimal amount) => new(amount, this);

    /// <summary>A binary floating-point number is not an amount of money: write <c>19.99m</c> or a <see cref="Rational"/>.</summary>
    [Obsolete("A double is not an exact amount of money: use a decimal (19.99m) or a Rational.", true)]
    public Money Amount(double amount) => throw new NotSupportedException();

    /// <inheritdoc/>
    public override string ToString() => Code;
}

/// <summary>
/// An amount of money in a <see cref="Currency"/>. The amount is a <see cref="Rational"/>; <see cref="IsExact"/> is
/// <c>false</c> if it is an approximation (an irrational rate or a solved rate or term entered it). Amounts of different
/// currencies cannot be added or compared.
/// </summary>
public sealed record Money : IComparable<Money>, IFormattable
{
    internal Money(Rational amount, Currency currency, bool isExact = true)
    {
        ArgumentNullException.ThrowIfNull(currency);
        Value = amount;
        Currency = currency;
        IsExact = isExact;
    }

    /// <summary>The amount in units of the currency.</summary>
    public Rational Value { get; }

    /// <summary>The currency.</summary>
    public Currency Currency { get; }

    /// <summary><c>false</c> if <see cref="Value"/> is an approximation.</summary>
    public bool IsExact { get; }

    /// <summary>The amount rounded to the smallest unit of the currency: an explicit rounding.</summary>
    public Money Rounded(MidpointRounding mode)
    {
        var scale = (Rational)BigInteger.Pow(10, Currency.Decimals);
        return new(Rational.Round(Value * scale, mode) / scale, Currency, IsExact);
    }

    /// <summary>The sum.</summary>
    /// <exception cref="InvalidOperationException">Different currencies.</exception>
    public static Money operator +(Money a, Money b) => new(a.Value + Same(a, b).Value, a.Currency, a.IsExact && b.IsExact);

    /// <summary>The difference.</summary>
    /// <exception cref="InvalidOperationException">Different currencies.</exception>
    public static Money operator -(Money a, Money b) => new(a.Value - Same(a, b).Value, a.Currency, a.IsExact && b.IsExact);

    /// <summary>The negated amount.</summary>
    public static Money operator -(Money a)
    {
        ArgumentNullException.ThrowIfNull(a);
        return new(-a.Value, a.Currency, a.IsExact);
    }

    /// <summary>Order of amounts of one currency.</summary>
    public static bool operator <(Money a, Money b) => a.CompareTo(b) < 0;

    /// <summary>Order of amounts of one currency.</summary>
    public static bool operator >(Money a, Money b) => a.CompareTo(b) > 0;

    /// <summary>Order of amounts of one currency.</summary>
    public static bool operator <=(Money a, Money b) => a.CompareTo(b) <= 0;

    /// <summary>Order of amounts of one currency.</summary>
    public static bool operator >=(Money a, Money b) => a.CompareTo(b) >= 0;

    /// <inheritdoc/>
    public int CompareTo(Money? other) => other is null ? 1 : Value.CompareTo(Same(this, other).Value);

    private static Money Same(Money a, Money b)
    {
        ArgumentNullException.ThrowIfNull(a);
        ArgumentNullException.ThrowIfNull(b);
        return a.Currency == b.Currency ? b
            : throw new InvalidOperationException($"{a} and {b} are amounts of different currencies; convert one of them first.");
    }

    /// <summary>
    /// The amount with the places of the currency, for example <c>1234.50 EUR</c>. A leading <c>≈</c> says that the text
    /// is not the exact amount: the value has more places, or is itself approximate.
    /// </summary>
    public override string ToString()
    {
        var text = Format.Fixed(Value, Currency.Decimals, out bool cut);
        return $"{(cut || !IsExact ? "≈" : "")}{text} {Currency.Code}";
    }

    /// <summary>
    /// The amount in a format, always with the places of the currency and the <c>≈</c> mark of <see cref="ToString()"/>:
    /// <c>G</c> (default) as <see cref="ToString()"/>, independent of the culture; <c>F</c> with the decimal separator and
    /// negative sign of the culture; <c>N</c> in addition with digit groups: <c>$"{30_000.Euros():N}"</c>.
    /// </summary>
    /// <exception cref="FormatException">Another format.</exception>
    public string ToString(string? format, IFormatProvider? formatProvider = null)
    {
        if (format is null or "" or "G")
        {
            return ToString();
        }

        bool groups = format is "N";
        if (!groups && format is not "F")
        {
            throw new FormatException($"Unknown format '{format}' for an amount of money; use G, F or N.");
        }

        var culture = System.Globalization.NumberFormatInfo.GetInstance(formatProvider);
        var text = Format.Fixed(Value, Currency.Decimals, out bool cut);
        bool negative = text.StartsWith('-');
        var parts = text.TrimStart('-').Split('.');
        var whole = groups ? Format.Grouped(parts[0], culture.NumberGroupSizes, culture.NumberGroupSeparator) : parts[0];
        var number = parts.Length == 1 ? whole : whole + culture.NumberDecimalSeparator + parts[1];
        return $"{(cut || !IsExact ? "≈" : "")}{(negative ? culture.NegativeSign : "")}{number} {Currency.Code}";
    }
}

/// <summary>Amounts of money from exact numbers: <c>30_000.Euros()</c>, <c>19.99m.UsDollars()</c>. There is no form for <c>double</c>.</summary>
public static class MoneyShortForms
{
    extension(int v)
    {
        /// <summary>Euros.</summary>
        public Money Euros() => Currency.Euro.Amount(v);
        /// <summary>US dollars.</summary>
        public Money UsDollars() => Currency.UsDollar.Amount(v);
        /// <summary>Pounds sterling.</summary>
        public Money Pounds() => Currency.Pound.Amount(v);
        /// <summary>Swiss francs.</summary>
        public Money SwissFrancs() => Currency.SwissFranc.Amount(v);
    }

    extension(long v)
    {
        /// <summary>Euros.</summary>
        public Money Euros() => Currency.Euro.Amount(v);
        /// <summary>US dollars.</summary>
        public Money UsDollars() => Currency.UsDollar.Amount(v);
        /// <summary>Pounds sterling.</summary>
        public Money Pounds() => Currency.Pound.Amount(v);
        /// <summary>Swiss francs.</summary>
        public Money SwissFrancs() => Currency.SwissFranc.Amount(v);
    }

    extension(decimal v)
    {
        /// <summary>Euros.</summary>
        public Money Euros() => Currency.Euro.Amount(v);
        /// <summary>US dollars.</summary>
        public Money UsDollars() => Currency.UsDollar.Amount(v);
        /// <summary>Pounds sterling.</summary>
        public Money Pounds() => Currency.Pound.Amount(v);
        /// <summary>Swiss francs.</summary>
        public Money SwissFrancs() => Currency.SwissFranc.Amount(v);
    }

    extension(Rational v)
    {
        /// <summary>Euros.</summary>
        public Money Euros() => Currency.Euro.Amount(v);
        /// <summary>US dollars.</summary>
        public Money UsDollars() => Currency.UsDollar.Amount(v);
        /// <summary>Pounds sterling.</summary>
        public Money Pounds() => Currency.Pound.Amount(v);
        /// <summary>Swiss francs.</summary>
        public Money SwissFrancs() => Currency.SwissFranc.Amount(v);
    }
}

internal static class Format
{
    /// <summary>Digit groups from the right; the last size repeats, a size of 0 ends the grouping.</summary>
    public static string Grouped(string digits, int[] sizes, string separator)
    {
        var groups = new List<string>();
        int end = digits.Length;
        for (int i = 0; sizes.Length > 0; i++)
        {
            int size = sizes[Math.Min(i, sizes.Length - 1)];
            if (size == 0 || end <= size)
            {
                break;
            }

            groups.Add(digits[(end - size)..end]);
            end -= size;
        }

        groups.Add(digits[..end]);
        groups.Reverse();
        return string.Join(separator, groups);
    }

    /// <summary>Decimal text with a fixed number of places, rounded half away from zero; no floating point.</summary>
    public static string Fixed(Rational value, int places, out bool cut)
    {
        var scale = BigInteger.Pow(10, places);
        var scaled = value * scale;
        var rounded = Rational.Round(scaled, MidpointRounding.AwayFromZero);
        cut = rounded != scaled;
        var digits = BigInteger.Abs(rounded.Numerator).ToString(System.Globalization.CultureInfo.InvariantCulture).PadLeft(places + 1, '0');
        var sign = rounded.Numerator.Sign < 0 ? "-" : "";
        return places == 0 ? sign + digits : $"{sign}{digits[..^places]}.{digits[^places..]}";
    }
}
