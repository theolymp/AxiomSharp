namespace AxiomSharp.Finance;

/// <summary>The balance equation $K q^n - A\,w\,s_n - R = 0$; $K$, $A$ and $R$ are affine in the money quantities.</summary>
internal static class Model
{
    public static bool IsMoney(FinancingQuantity q) => q is not (FinancingQuantity.Term or FinancingQuantity.Rate);

    /// <summary>The amounts that enter the equation when the <paramref name="free"/> money quantities take the given values.</summary>
    public static Amounts Evaluate(Financing f, params ReadOnlySpan<(FinancingQuantity Quantity, Rational Value)> free)
    {
        Rational price = f.Price?.Value ?? 0, down = f.DownPayment?.Value ?? 0, payment = f.Payment?.Value ?? 0;
        Rational? solvedCommission = null, solvedResidual = null;
        foreach (var (quantity, value) in free)
        {
            switch (quantity)
            {
                case FinancingQuantity.Price: price = value; break;
                case FinancingQuantity.DownPayment: down = value; break;
                case FinancingQuantity.Payment: payment = value; break;
                case FinancingQuantity.Commission: solvedCommission = value; break;
                case FinancingQuantity.Residual: solvedResidual = value; break;
            }
        }

        var net = price - down + (f.Fees?.Value ?? 0);
        Rational commission = 0;
        bool financed = true;
        if (solvedCommission is { } c)
        {
            commission = c;
        }
        else if (f.Commission is { IsNone: false } k)
        {
            financed = k.IsFinanced;
            commission = k.Amount?.Value ?? k.Share!.Fraction * k.Basis switch
            {
                CommissionBase.Price => price,
                CommissionBase.NetAmount => net,
                _ => financed ? net / (1 - k.Share.Fraction) : net,
            };
        }

        var principal = net + (financed ? commission : 0);
        var residual = solvedResidual ?? (f.Residual is not { } r ? 0
            : r.Amount?.Value ?? (r.Share is { } s ? s.Share.Fraction * price : r.IsFinancedAmount ? principal : 0));
        return new(price, down, commission, financed, principal, payment, residual);
    }

    /// <summary>$q^n$ by repeated squaring.</summary>
    public static Rational Power(Rational q, int n)
    {
        Rational result = 1;
        for (; n > 0; n >>= 1, q = n > 0 ? q * q : q)
        {
            if ((n & 1) != 0)
            {
                result *= q;
            }
        }
        return result;
    }

    /// <summary>$s_n = 1 + q + \dots + q^{n-1}$.</summary>
    public static Rational Sum(Rational q, int n, Rational power) => q == 1 ? n : (power - 1) / (q - 1);

    /// <summary>The growth factor of one payment period, and whether it is exact.</summary>
    public static (Rational Q, bool IsExact) Growth(InterestRate rate, CalendarPeriod every, int digits)
    {
        var (@base, months) = rate.GrowthBase;
        var exponent = new Rational((int)every, months);
        var raised = Power(@base, (int)exponent.Numerator);
        int root = (int)exponent.Denominator;
        if (root == 1)
        {
            return (raised, rate.Rate.IsExact);
        }
        var q = RationalMath.Root(raised, root, digits);
        return (q, rate.Rate.IsExact && Power(q, root) == raised);
    }

    /// <summary>The growth factor of one payment period as an expression in the base of the rate.</summary>
    public static Expression GrowthExpression(InterestRate rate, CalendarPeriod every)
    {
        var (@base, months) = rate.GrowthBase;
        var exponent = new Rational((int)every, months);
        return exponent == 1 ? Expression.Constant(@base) : Expression.Pow(@base, exponent);
    }
}

internal readonly record struct Amounts(Rational Price, Rational DownPayment, Rational Commission, bool CommissionFinanced,
    Rational Principal, Rational Payment, Rational Residual);
