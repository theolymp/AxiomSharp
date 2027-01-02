# Finance (AxiomSharp.Finance)

Financing that is solved in every direction: a loan or a purchase paid in instalments, with down payment, commission and
residual value. Whatever you leave out is what gets solved. Package and namespace are `AxiomSharp.Finance`.

This is mathematics, not financial advice.

## State an offer

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/FinanceExamples.cs#Offer)]

`Financing` is what you know, `FinancingPlan` is the answer. They are different types, so `offer.Payment` is always
something you stated (or `null`) and `plan.Payment` is always a value of the solved financing; `plan.Solved` names the
quantity that was left out, and the printed plan marks it.

Seven quantities describe a financing: price, down payment, commission, residual value, payment, term and rate. All must be
stated or left out. Nothing is assumed to be zero: "no down payment" is `DownPayment = 0.Euros()`, "no commission" is
`Commission.None`, "nothing left at the end" is `Residual.None`. Only the optional `Fees` count as none when not given,
and payments are monthly and at the end of each period unless `PaymentEvery` and `Timing` say otherwise; the printed offer
shows both.

## Solve in every direction

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/FinanceExamples.cs#Directions)]

With financed amount $K$ = price $-$ down payment $+$ fees $+$ financed commission, payment $A$, residual value $R$,
growth factor $q = 1 + i$ per period and $n$ periods, payments at the end of each period satisfy

$$R = K q^n - A\,\frac{q^n-1}{q-1},$$

and payments in advance replace $A$ by $A q$. For $i = 0$ this is $R = K - nA$.

- Price, down payment, commission, residual value and payment enter linearly and are exact.
- The term is $n = \ln\frac{A - Ri}{A - Ki} / \ln q$. A whole number is found exactly; otherwise the term is not whole,
  the plan has one more payment than whole periods and the last one is smaller. A payment that does not exceed the
  interest has no finite term.
- The rate is the root of a polynomial in $q$. With amounts that are not negative its coefficients change sign at most
  once, so there is at most one rate above $-100\,\%$ (rule of signs). A rational root is returned exactly; otherwise the
  rate is isolated to `digits` decimal places (1 to 200, default 30) and marked as not exact.

To find the largest price or the smallest down payment that keeps the payment within a limit, solve with the limit as
the payment: both depend monotonically on it.

## Exact values

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/FinanceExamples.cs#Exactness)]

Amounts are `Money`: a `Rational` value with a `Currency`. Nothing is rounded unless you ask (`Rounded`, or a rounded
schedule). A value that is not exact says so (`IsExact`) and prints with `≈`, and so does an exact value that the two
decimals of the text cannot show. Adding or comparing two currencies throws; so does an offer that mixes them.

Rates say what they are: `NominalPerYear(compounded)`, `EffectivePerYear()` or `Per(period)`. They are never converted
silently. An effective yearly rate with monthly payments needs a twelfth root, so those results are approximate.
`Percent()` exists for `int`, `long`, `decimal` and `Rational`. `3.9.Percent()` does not compile, because the `double`
3.9 is not 39/10: write `3.9m.Percent()`. A share known as a fraction, such as a third, is made with
`Percentage.FromFraction`:

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/FinanceExamples.cs#PercentageFromFraction)]

## Commission and residual value

A commission is a share (`OfPrice()`, `OfNetAmount()` for price less down payment, `OfFinancedAmount()` including the
commission itself) or an amount, and it is always `Financed()` or `PaidUpfront()`. A residual value is an amount, a
share of the price, or `Residual.FinancedAmount` (interest only).

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/FinanceExamples.cs#Variants)]

## Two unknowns

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/FinanceExamples.cs#Relation)]

Two left-out quantities give a relation: an equation, a formula where one exists, a function to plot and the whole plan
at any point. In formulas a rate stands for the nominal yearly rate as a fraction, compounded once per payment period, and
a term is counted in months.

## Schedule and totals

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/FinanceExamples.cs#Schedule)]

Without a rounding rule the rows are the exact values. With one, financed amount, residual value, payment and interest of
every row are rounded to the smallest unit of the currency and the last payment takes up the difference, so the principal
parts add up exactly. `TotalPaid` is the down payment, an upfront commission, all payments and the residual value;
`TotalCost` is what is paid above the price.

## Comparison and worked steps

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/FinanceExamples.cs#Comparison)]

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/FinanceExamples.cs#Steps)]

## Formatting amounts

`ToString()` is independent of the culture. The format `N` adds digit groups and the decimal separator of a culture, `F`
only the separator; the places are those of the currency, and `≈` marks a text that is not the exact amount.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/MoneyFormatExamples.cs#MoneyFormat)]

## Errors

A `FinancingException` carries a `FinancingError` and a message that names the quantities: more than one quantity left
out (`Underdetermined`), nothing left out (`Overdetermined`, the message says whether the values agree), no solution
(for example a negative price or no finite term), any value being a solution, or a term beyond 1200 months.

## Limitations and known issues

- One rate for the whole term, equal payments at equal intervals, the term a whole number of months from 1 to 1200. No
  changing rates, special repayments, payment holidays or calendar dates.
- A solved commission is always a financed one: an upfront commission does not enter the equation.
- A solved or given rate is the rate of the financed amount; an upfront commission is not part of it.
- A solved rate that is not rational has no expression (`plan.Value` is `null`).
- Results with a solved term that is not whole, an irrational rate or a root of the yearly growth factor are approximations.
- Totals and comparisons add up the amounts paid; they are not discounted to a common date.
- A relation takes `Rate` and at most one other quantity; `Relation(x)` needs exactly two left out.
- No taxes and no legal or regulatory figures of any kind are computed.
