using System.Globalization;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Finance.Tests;

public class MoneyFormatTests
{
    [Fact]
    public void GroupsFollowTheCulture()
    {
        var german = new CultureInfo("de-DE");
        var indian = new CultureInfo("en-IN");
        var amount = 12_345_678.5m.Euros();

        Assert.Equal("12345678.50 EUR", amount.ToString());
        Assert.Equal("12345678.50 EUR", amount.ToString("G", german));
        Assert.Equal("12.345.678,50 EUR", amount.ToString("N", german));
        Assert.Equal("12345678,50 EUR", amount.ToString("F", german));
        Assert.Equal("1,23,45,678.50 EUR", amount.ToString("N", indian));
        Assert.Equal("-1,000.00 EUR", (-1000).Euros().ToString("N", CultureInfo.InvariantCulture));
        Assert.Equal("≈0.33 EUR", new Rational(1, 3).Euros().ToString("N", CultureInfo.InvariantCulture));
        Assert.Equal("100.00 EUR", string.Format(CultureInfo.InvariantCulture, "{0:N}", 100.Euros()));
        Assert.Throws<FormatException>(() => amount.ToString("X", german));
    }
}
