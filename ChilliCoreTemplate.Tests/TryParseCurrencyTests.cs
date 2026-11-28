using ChilliCoreTemplate.Models;
using System.Globalization;
using Xunit;

namespace ChilliCoreTemplate.Tests;

public class TryParseCurrencyTests
{
    [Theory]
    [InlineData("$89.17", 89.17)]
    [InlineData("$ 89.17", 89.17)]
    [InlineData("AUD 1,234.56", 1234.56)]
    [InlineData("(89.17)", -89.17)]
    [InlineData("-$1,000.00", -1000.00)]
    [InlineData("  2,500  ", 2500)]
    public void TryParseCurrency_Parses_Valid_Currency_Strings_Using_Default_Culture(string input, decimal expected)
    {
        var ok = CommonLibrary.TryParseCurrency(input, out var value);
        Assert.True(ok);
        Assert.Equal(expected, value);
    }

    [Theory]
    [InlineData("", false)]
    [InlineData("   ", false)]
    [InlineData(null, false)]
    [InlineData("abc", false)]
    [InlineData("$abc", false)]
    public void TryParseCurrency_ReturnsFalse_For_Invalid_Inputs(string input, bool expectedOk)
    {
        var ok = CommonLibrary.TryParseCurrency(input, out var value);
        Assert.Equal(expectedOk, ok);
        Assert.Equal(0m, value);
    }

    [Fact]
    public void TryParseCurrency_Respects_Culture_Decimal_And_Group_Separators_frFR()
    {
        // In fr-FR, decimal separator is ',' and thousands separator is ' '
        var culture = new CultureInfo("fr-FR");

        // Provide an input that includes typical fr-FR formatting and a currency symbol.
        var ok = CommonLibrary.TryParseCurrency("€ 1 234,56", out var value, culture);
        Assert.True(ok);
        Assert.Equal(1234.56m, value);
    }

    [Fact]
    public void TryParseCurrency_Handles_Parentheses_As_Negative_With_Culture()
    {
        var culture = new CultureInfo("en-AU");
        var ok = CommonLibrary.TryParseCurrency("($2,345.00)", out var value, culture);
        Assert.True(ok);
        Assert.Equal(-2345.00m, value);
    }
}
