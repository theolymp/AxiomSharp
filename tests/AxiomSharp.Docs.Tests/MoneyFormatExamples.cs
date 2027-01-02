using System.Globalization;
using AxiomSharp.Finance;

namespace AxiomSharp.Docs.Tests;

/// <summary>Samples on the formats of money (docs/modules/finance.md).</summary>
public class MoneyFormatExamples
{
    [Fact]
    public void MoneyFormat()
    {
        #region MoneyFormat
        var price = 12_345_678.5m.Euros();
        var german = CultureInfo.GetCultureInfo("de-DE");

        string plain = price.ToString();                // 12345678.50 EUR
        string grouped = price.ToString("N", german);   // 12.345.678,50 EUR
        #endregion

        Assert.Equal("12345678.50 EUR", plain);
        Assert.Equal("12.345.678,50 EUR", grouped);
    }
}
