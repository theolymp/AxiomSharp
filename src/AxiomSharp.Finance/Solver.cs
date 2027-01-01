namespace AxiomSharp.Finance;

internal static class FinancingSolver
{
    private const int MaxDigits = 200;

    public static FinancingPlan Solve(Financing f, int digits)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(digits, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(digits, MaxDigits);
        var missing = f.Missing;
        if (missing.Count == 0)
        {
            throw Overdetermined(f, digits);
        }
        if (missing.Count > 1)
        {
            throw new FinancingException(FinancingError.Underdetermined,
                $"Left out: {string.Join(", ", missing)}. Given: {string.Join(", ", Enum.GetValues<FinancingQuantity>().Where(f.IsGiven))}. "
                + "Only one quantity can be solved for; two are related by Relation(x); a term that is meant to be zero must be said.");
        }

        var unknown = missing[0];
        CheckPayments(f.Term, f.PaymentEvery);
        bool exact = InputsExact(f);
        int working = digits + 20;
        Rational q = 1;
        if (f.Rate is { } rate)
        {
            (q, bool exactRate) = Model.Growth(rate, f.PaymentEvery, working);
            exact &= exactRate;
        }
        int n = f.Term is { } term ? term.Months / (int)f.PaymentEvery : 0;
        Rational w = f.Timing == PaymentTiming.Advance ? q : 1;
        Steps.AddFormula("Balance after the last period, with financed amount K, growth factor q, payment A and residual value R",
            f.Timing == PaymentTiming.Arrears ? @"K q^n - A\,\frac{q^n-1}{q-1} = R" : @"K q^n - A q\,\frac{q^n-1}{q-1} = R");

        return unknown switch
        {
            FinancingQuantity.Term => SolveTerm(f, q, w, exact, digits),
            FinancingQuantity.Rate => SolveRate(f, n, exact, digits),
            _ => SolveMoney(f, unknown, q, w, n, exact, digits),
        };
    }

    public static bool InputsExact(Financing f)
        => new[] { f.Price, f.DownPayment, f.Fees, f.Payment, f.Commission?.Amount, f.Residual?.Amount }.All(m => m is null || m.IsExact)
           && (f.Commission?.Share?.IsExact ?? true) && (f.Residual?.Share?.Share.IsExact ?? true);

    public static void CheckPayments(LoanTerm? term, CalendarPeriod every)
    {
        if (term is not null && term.Months % (int)every != 0)
        {
            throw new FinancingException(FinancingError.NoSolution,
                $"A term of {term} is not a whole number of payments every {InterestRate.Name(every)}.");
        }
    }

    private static FinancingException Overdetermined(Financing f, int digits)
    {
        var plan = Solve(f with { Payment = null }, digits);
        var fits = plan.Payment.IsExact && f.Payment!.IsExact ? plan.Payment.Value == f.Payment.Value
            : Rational.Abs(plan.Payment.Value - f.Payment!.Value) < Tolerance(digits);
        return new(FinancingError.Overdetermined, "All seven quantities are given, nothing is left to solve. "
            + (fits ? "They agree with each other. " : $"They contradict each other: the other six give a payment of {plan.Payment}, not {f.Payment}. ")
            + "Leave out the one that shall be found.");
    }

    private static Rational Tolerance(int digits) => new(1, BigInteger.Pow(10, Math.Max(digits - 5, 1)));

    private static FinancingPlan SolveMoney(Financing f, FinancingQuantity unknown, Rational q, Rational w, int n, bool exact, int digits)
    {
        var power = Model.Power(q, n);
        var sum = Model.Sum(q, n, power);
        Rational Remainder(Amounts a) => a.Principal * power - a.Payment * w * sum - a.Residual;

        var at0 = Model.Evaluate(f, (unknown, 0));
        var at1 = Model.Evaluate(f, (unknown, 1));
        Rational f0 = Remainder(at0), slope = Remainder(at1) - f0;
        if (slope.IsZero)
        {
            throw f0.IsZero
                ? new FinancingException(FinancingError.AnyValue, $"Every value of {unknown} fits these terms: they do not determine it.")
                : new FinancingException(FinancingError.NoSolution, $"No value of {unknown} fits: it does not influence the balance, which does not close.");
        }

        var x = -f0 / slope;
        if (!exact && Rational.Abs(x) < Tolerance(digits))
        {
            x = 0;
        }
        var amounts = Model.Evaluate(f, (unknown, x));
        var currency = Currency(f);
        var value = new Money(x, currency, exact);
        if (x.IsNegative || unknown == FinancingQuantity.Price && x.IsZero)
        {
            throw new FinancingException(FinancingError.NoSolution, $"The terms would need a {unknown} of {value}, which is not admissible.");
        }
        CheckPrincipal(amounts, currency, exact);

        Expression formula = Expression.Constant(x);
        if (!exact && f.Rate is { } rate)
        {
            var growth = Model.GrowthExpression(rate, f.PaymentEvery);
            Expression pn = Expression.Pow(growth, n);
            var sn = q == 1 ? Expression.Constant(n) : (pn - 1) / (growth - 1);
            var wq = f.Timing == PaymentTiming.Advance ? growth : Expression.Constant(1);
            Expression Balance(Rational principal, Rational payment, Rational residual) => principal * pn - payment * (wq * sn) - residual;
            formula = -Balance(at0.Principal, at0.Payment, at0.Residual)
                      / Balance(at1.Principal - at0.Principal, at1.Payment - at0.Payment, at1.Residual - at0.Residual);
        }
        Steps.AddFormula($"Solve for {unknown}: the balance is linear in it",
            $"{unknown.ToString().ToLowerInvariant()[..1]} = {LatexFormatter.Format(x)}", approximate: !exact);
        return new(f, unknown, amounts, currency, q, n, n, f.Rate!, exact, formula, digits);
    }

    private static FinancingPlan SolveTerm(Financing f, Rational q, Rational w, bool exact, int digits)
    {
        var a = Model.Evaluate(f);
        var currency = Currency(f);
        CheckPrincipal(a, currency, exact);
        Rational payment = a.Payment * w, i = q - 1, principal = a.Principal, residual = a.Residual;
        var paymentText = new Money(a.Payment, currency);
        FinancingException Never() => new(FinancingError.NoSolution,
            $"No finite term exists: with a payment of {paymentText} the balance of {new Money(principal, currency)} never becomes "
            + $"the residual value of {new Money(residual, currency)}"
            + (i > 0 && payment <= principal * i ? " (the payment does not exceed the interest)." : "."));
        FinancingException Any() => new(FinancingError.AnyValue,
            $"Every term fits: the payment of {paymentText} is exactly the interest and the balance stays at the residual value.");

        Rational periods;
        Expression formula;
        bool exactPeriods = exact;
        int count;
        int limit = LoanTerm.MaxMonths / (int)f.PaymentEvery;
        if (i.IsZero)
        {
            if (payment.IsZero)
            {
                throw principal == residual ? Any() : Never();
            }
            periods = (principal - residual) / payment;
            if (periods <= 0)
            {
                throw Never();
            }
            count = Rational.Ceiling(periods) > limit ? limit + 1 : (int)Rational.Ceiling(periods).Numerator;
            formula = Expression.Constant(periods);
        }
        else
        {
            Rational numerator = payment - residual * i, denominator = payment - principal * i;
            if (denominator.IsZero)
            {
                throw numerator.IsZero ? Any() : Never();
            }
            var ratio = numerator / denominator;
            if (ratio <= 0 || ratio == 1 || ratio > 1 != i > 0)
            {
                throw Never();
            }
            var approx = RationalMath.Ln(ratio, digits + 20) / RationalMath.Ln(q, digits + 20);
            if (approx > limit + 1)
            {
                count = limit + 1;
                periods = approx;
            }
            else
            {
                var nearest = (int)Rational.Round(approx, MidpointRounding.AwayFromZero).Numerator;
                var power = Model.Power(q, nearest);
                bool whole = exact ? power == ratio : Rational.Abs(approx - nearest) < Tolerance(digits);
                periods = whole ? nearest : approx;
                exactPeriods = exact && whole;
                // the next whole number: q^k passes the ratio exactly when k passes the number of periods
                count = whole || (i > 0 ? power > ratio : power < ratio) ? nearest : nearest + 1;
            }
            formula = exactPeriods ? Expression.Constant(periods)
                : Fn.Ln(Expression.Constant(ratio)) / Fn.Ln(Model.GrowthExpression(f.Rate!, f.PaymentEvery));
        }

        if (count > limit)
        {
            throw new FinancingException(FinancingError.BeyondLimits,
                $"The term is about {Format.Fixed(periods, 1, out _)} payments, more than the {LoanTerm.MaxMonths} months handled here.");
        }
        Steps.AddFormula("Solve for the number of payments",
            i.IsZero ? @"n = \frac{K-R}{A}" : @"n = \frac{\ln\frac{A w - R(q-1)}{A w - K(q-1)}}{\ln q}");
        Steps.AddValue("Number of payments", "n", periods, approximate: !exactPeriods);
        return new(f, FinancingQuantity.Term, a, currency, q, periods, count, f.Rate!, exactPeriods, formula, digits);
    }

    private static FinancingPlan SolveRate(Financing f, int n, bool exact, int digits)
    {
        var a = Model.Evaluate(f);
        var currency = Currency(f);
        CheckPrincipal(a, currency, exact);
        bool advance = f.Timing == PaymentTiming.Advance;
        Rational first = advance ? a.Principal - a.Payment : a.Principal;
        if (advance && first.IsZero && a.Residual.IsZero && n == 1)
        {
            throw new FinancingException(FinancingError.AnyValue, "Every rate fits: the single payment in advance repays the whole amount at once.");
        }
        // Coefficients of the polynomial in q, highest first: one positive one, all others at most zero.
        // Descartes' rule of signs then gives exactly one positive root if there is a negative one, and none otherwise.
        bool hasNegative = a.Residual > 0 || a.Payment > 0 && (!advance || n > 1);
        if (first <= 0 || !hasNegative)
        {
            throw new FinancingException(FinancingError.NoSolution,
                $"No rate above -100 % repays {new Money(a.Principal, currency)} with these payments and this residual value.");
        }

        int Sign(Rational q)
        {
            var power = Model.Power(q, n);
            var value = a.Principal * power - a.Payment * (advance ? q : 1) * Model.Sum(q, n, power) - a.Residual;
            return value.IsZero ? 0 : value.IsNegative ? -1 : 1;
        }

        var scale = BigInteger.Pow(10, digits + 3);
        BigInteger low = 0, high = 2 * scale;
        while (Sign(new Rational(high, scale)) < 0)
        {
            high *= 2;
            if (high > 1_000_000 * scale)
            {
                throw new FinancingException(FinancingError.BeyondLimits, "The rate per period is above 100 000 000 %.");
            }
        }

        Rational? root = null;
        while (high - low > 1 && root is null)
        {
            var middle = (low + high) / 2;
            var sign = Sign(new Rational(middle, scale));
            if (sign == 0)
            {
                root = new Rational(middle, scale);
            }
            else if (sign < 0)
            {
                low = middle;
            }
            else
            {
                high = middle;
            }
        }
        if (root is null)
        {
            var simplest = Simplest(new Rational(low, scale), new Rational(high, scale));
            if (simplest > 0 && Sign(simplest) == 0)
            {
                root = simplest;
            }
        }
        bool exactRoot = root is not null && exact;
        var q = root ?? new Rational(low + high, 2 * scale);
        var rate = new Percentage(q - 1, exactRoot).Per(f.PaymentEvery);
        Steps.Add("The cash flows change sign once, so by Descartes' rule of signs exactly one growth factor q > 0 solves the equation");
        Steps.AddValue("Growth factor per payment period, isolated by bisection", "q", q, approximate: !exactRoot);
        return new(f, FinancingQuantity.Rate, a, currency, q, n, n, rate, exactRoot,
            exactRoot ? Expression.Constant(q - 1) : null, digits);
    }

    /// <summary>The fraction with the smallest denominator in $[low, high]$, $0 \le low \le high$.</summary>
    private static Rational Simplest(Rational low, Rational high)
    {
        var ceiling = Rational.Ceiling(low);
        if (ceiling <= high)
        {
            return ceiling;
        }
        var floor = Rational.Floor(low);
        return floor + 1 / Simplest(1 / (high - floor), 1 / (low - floor));
    }

    private static void CheckPrincipal(Amounts a, Currency currency, bool exact)
    {
        if (a.Principal <= 0)
        {
            throw new FinancingException(FinancingError.NoSolution,
                $"Nothing is financed: the amount would be {new Money(a.Principal, currency, exact)}.");
        }
    }

    private static Currency Currency(Financing f)
        => (f.Price ?? f.DownPayment ?? f.Payment ?? f.Residual?.Amount ?? f.Commission?.Amount ?? f.Fees)!.Currency;
}
