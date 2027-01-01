using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace AxiomSharp.Finance.Tests;

public class MisuseTests
{
    private static Financing Offer() => new()
    {
        Price = 1000.Euros(),
        DownPayment = 0.Euros(),
        Commission = Commission.None,
        Residual = Residual.None,
        Term = 2.Months(),
        Rate = 10.Percent().Per(CalendarPeriod.Month),
    };

    private static void Fails(FinancingError error, string text, Action action)
    {
        var e = Assert.Throws<FinancingException>(action);
        Assert.Equal(error, e.Error);
        Assert.Contains(text, e.Message);
    }

    [Fact]
    public void NothingIsAssumedToBeZero()
        => Fails(FinancingError.Underdetermined, "Left out: DownPayment, Payment",
            () => (Offer() with { DownPayment = null }).Solve());

    [Fact]
    public void AllGivenIsAnError()
    {
        var payment = Offer().Solve().Payment;
        Fails(FinancingError.Overdetermined, "They agree", () => (Offer() with { Payment = payment }).Solve());
        Fails(FinancingError.Overdetermined, "contradict each other", () => (Offer() with { Payment = 1.Euros() }).Solve());
    }

    [Fact]
    public void NoFiniteTerm()
    {
        // the interest of the first month is 100
        Fails(FinancingError.NoSolution, "does not exceed the interest", () => (Offer() with { Term = null, Payment = 90.Euros() }).Solve());
        Fails(FinancingError.NoSolution, "No finite term",
            () => (Offer() with { Term = null, Payment = 100.Euros() }).Solve());
        Fails(FinancingError.AnyValue, "Every term", () => (Offer() with { Term = null, Payment = 100.Euros(), Residual = Residual.FinancedAmount }).Solve());
        Fails(FinancingError.BeyondLimits, "1200", () => (Offer() with { Term = null, Rate = 0.01m.Percent().Per(CalendarPeriod.Month), Payment = 0.5m.Euros() }).Solve());
    }

    [Fact]
    public void ImpossibleValues()
    {
        Fails(FinancingError.NoSolution, "not admissible", () => (Offer() with { Payment = 900.Euros(), DownPayment = null }).Solve());
        Fails(FinancingError.NoSolution, "Nothing is financed", () => (Offer() with { DownPayment = 1000.Euros() }).Solve());
        Fails(FinancingError.NoSolution, "No rate", () => (Offer() with { Rate = null, Payment = 0.Euros() }).Solve());
        Fails(FinancingError.NoSolution, "No rate", () => (Offer() with { Rate = null, Payment = 2000.Euros(), Timing = PaymentTiming.Advance }).Solve());
        Fails(FinancingError.AnyValue, "Every rate",
            () => (Offer() with { Rate = null, Term = 1.Months(), Payment = 1000.Euros(), Timing = PaymentTiming.Advance }).Solve());
        Fails(FinancingError.NoSolution, "not a whole number", () => (Offer() with { PaymentEvery = CalendarPeriod.Year }).Solve());
    }

    [Fact]
    public void BadInputsAreRejectedWhereTheyAreWritten()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new Financing { Price = 0.Euros() });
        Assert.Throws<ArgumentOutOfRangeException>(() => new Financing { DownPayment = (-1).Euros() });
        Assert.Throws<ArgumentOutOfRangeException>(() => new Financing { Residual = (-1).Euros() });
        Assert.Throws<ArgumentOutOfRangeException>(() => (-1).Percent().OfPrice().Financed());
        Assert.Throws<ArgumentOutOfRangeException>(() => 0.Months());
        Assert.Throws<ArgumentOutOfRangeException>(() => 101.Years());
        Assert.Throws<ArgumentOutOfRangeException>(() => (-1200).Percent().NominalPerYear(CalendarPeriod.Month));
        Assert.Throws<ArgumentOutOfRangeException>(() => 5.Percent().NominalPerYear(default));
        Assert.Throws<ArgumentOutOfRangeException>(() => Offer() with { Timing = default });
        var e = Assert.Throws<ArgumentException>(() => Offer() with { DownPayment = 5.UsDollars() });
        Assert.Contains("different currencies", e.Message);
        Assert.Throws<InvalidOperationException>(() => 5.Euros() + 5.UsDollars());
        Assert.Throws<InvalidOperationException>(() => 5.Euros() < 5.Pounds());
        Assert.Throws<ArgumentException>(() => FinancingComparison.Of(Offer().Solve()));
    }

    [Fact]
    public void RelationNeedsExactlyTwo()
    {
        Fails(FinancingError.Overdetermined, "exactly two", () => Offer().Relation(FinancingQuantity.Payment));
        Fails(FinancingError.Underdetermined, "exactly two", () => (Offer() with { DownPayment = null, Price = null }).Relation(FinancingQuantity.Price));
        Fails(FinancingError.Overdetermined, "one of them Rate", () => (Offer() with { DownPayment = null }).Relation(FinancingQuantity.Rate));
        var relation = (Offer() with { DownPayment = null }).Relation(FinancingQuantity.DownPayment);
        Assert.Throws<InvalidOperationException>(() => relation.At(2.Months()));
    }

    [Fact]
    public void ApproximateValuesSayso()
    {
        var amount = (Offer() with { Rate = 10.Percent().EffectivePerYear() }).Solve().Payment;
        Assert.False(amount.IsExact);
        Assert.StartsWith("≈", amount.ToString());
        Assert.False((amount + 1.Euros()).IsExact);
    }

    [Theory]
    [InlineData("3.Percent()", null)]
    [InlineData("3.9m.Percent()", null)]
    [InlineData("3.9.Percent()", "CS1929")]
    [InlineData("30.5.Euros()", "CS1929")]
    [InlineData("Currency.Euro.Amount(30.5)", "CS0619")]
    [InlineData("Currency.Euro.Amount(30)", null)]
    [InlineData("new Financing { Price = 30000 }", "CS0029")]
    [InlineData("new Financing { Term = 48 }", "CS0029")]
    [InlineData("new Financing { Rate = 3.Percent() }", "CS0029")]
    [InlineData("new Financing { Commission = 3.Percent().OfPrice() }", "CS0029")]
    [InlineData("new Financing { Commission = 500.Euros() }", "CS0029")]
    [InlineData("new Financing { Commission = 3.Percent().OfPrice().Financed() }", null)]
    [InlineData("new Financing { Residual = 40.Percent().OfPrice() }", null)]
    [InlineData("new Financing { Residual = 40.Percent().OfNetAmount() }", "CS0029")]
    [InlineData("new Financing { Residual = 40.Percent() }", "CS0029")]
    [InlineData("1.Euros() + 1", "CS0019")]
    [InlineData("1.Euros() * 1.1", "CS0019")]
    public void WhatCompiles(string expression, string? error)
    {
        var code = $$"""
            using AxiomSharp.Finance;
            static class Sample
            {
                static object Run() => {{expression}};
            }
            """;
        var references = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator)
            .Select(path => MetadataReference.CreateFromFile(path));
        var compilation = CSharpCompilation.Create("sample", [CSharpSyntaxTree.ParseText(code)], references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));

        var errors = compilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).Select(d => d.Id).Distinct();

        Assert.Equal(error is null ? [] : [error], errors);
    }
}
